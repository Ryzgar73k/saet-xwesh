using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Converts every material used by the Polytope Environment_Free demo scene
    /// to URP Lit equivalents (preserving albedo, normal, colors, alpha clipping
    /// for foliage and transparency for water), fixes terrain materials and
    /// writes a report of everything that was changed.
    /// </summary>
    public static class UrpEnvironmentDemoFixer
    {
        private const string ScenePath = "Assets/Polytope Studio/Lowpoly_Demos/Environment_Free/Environment_Free.unity";
        private const string ReportPath = "Logs/urp_demo_fix.txt";

        private static readonly Dictionary<Material, Material> Converted = new Dictionary<Material, Material>();
        private static readonly StringBuilder Report = new StringBuilder();
        private static int _assignedCount;

        public static void Fix()
        {
            FixScene(ScenePath, ReportPath, true);
        }

        /// <summary>Fixes URP materials for any scene and writes a report.</summary>
        public static void FixScene(string scenePath, string reportPath, bool capture)
        {
            Converted.Clear();
            _assignedCount = 0;
            Report.Clear();

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Report.AppendLine("### " + scenePath);
            Report.AppendLine("Scene objects: " + scene.rootCount);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit)
            {
                Report.AppendLine("ERROR: URP Lit shader not found.");
                File.WriteAllText(reportPath, Report.ToString());
                return;
            }

            // 1. Every renderer in the scene (including prefab instances).
            Renderer[] renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include);
            Report.AppendLine("Renderers: " + renderers.Length);

            foreach (Renderer renderer in renderers)
            {
                if (!renderer)
                    continue;

                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material replacement = Convert(materials[i], lit, renderer);
                    if (replacement && replacement != materials[i])
                    {
                        materials[i] = replacement;
                        changed = true;
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = materials;
                    RecordOverride(renderer);
                }
            }

            // 2. Terrain uses its own material template.
            Shader terrainLit = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (terrainLit)
            {
                Terrain[] terrains = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include);
                Report.AppendLine("Terrains: " + terrains.Length);
                Material terrainMat = null;
                foreach (Terrain terrain in terrains)
                {
                    if (!terrain)
                        continue;

                    if (!terrainMat)
                        terrainMat = CreateAsset(terrainLit, "Assets/Polytope Studio/Lowpoly_Demos/Environment_Free/Helpers/URP_Terrain.mat");
                    if (terrainMat && terrain.materialTemplate != terrainMat)
                    {
                        terrain.materialTemplate = terrainMat;
                        RecordOverride(terrain);
                    }
                }
            }

            // 3. Pink default skybox / broken skybox shader.
            Material skybox = RenderSettings.skybox;
            if (skybox && skybox.shader && skybox.shader.name.IndexOf("Universal", StringComparison.Ordinal) < 0 &&
                skybox.shader.name.IndexOf("Skybox", StringComparison.Ordinal) < 0)
            {
                Material desert = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Desert_Skybox.mat");
                if (desert)
                {
                    RenderSettings.skybox = desert;
                    Report.AppendLine("Skybox: " + skybox.name + " -> " + desert.name);
                }
            }

            // 4. Lighting settings object, so GI does not keep baked pink data.
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Report.AppendLine("Material assignments changed: " + _assignedCount);
            File.WriteAllText(reportPath, Report.ToString());
            if (capture)
                CaptureDemo();
            Debug.Log("[UrpDemoFix] Done. Report: " + reportPath);
        }

        private static Material Convert(Material source, Shader lit, Renderer renderer)
        {
            if (!source)
                return null;

            if (Converted.TryGetValue(source, out Material cached))
            {
                _assignedCount++;
                return cached;
            }

            string shaderName = source.shader ? source.shader.name : "<missing>";
            if (shaderName.StartsWith("Universal Render Pipeline", StringComparison.Ordinal) ||
                shaderName.StartsWith("TextMeshPro", StringComparison.Ordinal) ||
                shaderName.StartsWith("Sprites", StringComparison.Ordinal))
            {
                Converted[source] = source;
                return source;
            }

            Material urp = CreateUrpMaterial(source, lit, shaderName, renderer);
            Converted[source] = urp;
            _assignedCount++;
            return urp;
        }

        private static Material CreateUrpMaterial(Material source, Shader lit, string shaderName, Renderer renderer)
        {
            string category = Categorize(source, shaderName);
            string sourcePath = AssetDatabase.GetAssetPath(source);
            string directory;
            if (string.IsNullOrEmpty(sourcePath) || !sourcePath.StartsWith("Assets/", StringComparison.Ordinal))
                directory = "Assets/Polytope Studio/Lowpoly_Demos/Environment_Free/Helpers/URP";
            else
                directory = Path.GetDirectoryName(sourcePath).Replace('\\', '/') + "/URP";
            string assetPath = directory + "/URP_" + Sanitize(source.name) + ".mat";

            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (!material)
            {
                material = new Material(lit);
                Directory.CreateDirectory(directory);
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else
            {
                material.shader = lit;
            }

            Texture baseMap = FindTexture(source, "_BaseTexture", "_BaseMap", "_MainTex", "_Albedo", "_BaseColorMap");
            Color baseColor = FindColor(source, "_TopColor", "_BaseColor", "_Color", "_TintColor", "_GroundColor");
            if (category == "water")
                baseColor = FindColor(source, "_ShallowColor", "_BaseColor", "_Color");

            Texture normalMap = FindTexture(source, "_NormalMapTexture", "_NormalMap", "_BumpMap", "_Normal");
            float smoothness = FindFloat(source, 0.45f, "_Smoothness", "_Glossiness", "_Smootness", "_SmoothnessMap");
            float metallic = FindFloat(source, 0.0f, "_Metallic", "_Mettalic", "_Metalness");

            SetColor(material, "_BaseColor", baseColor);
            if (baseMap)
                material.SetTexture("_BaseMap", baseMap);
            if (normalMap)
            {
                material.SetTexture("_BumpMap", normalMap);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            material.SetFloat("_Metallic", Mathf.Clamp01(metallic));

            if (category == "foliage")
            {
                material.SetFloat("_Surface", 0f);
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.45f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else if (category == "water")
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_AlphaClip", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                material.SetFloat("_Surface", 0f);
                material.SetFloat("_AlphaClip", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                material.SetFloat("_ZWrite", 1f);
                material.DisableKeyword("_ALPHATEST_ON");
                material.EnableKeyword("_SURFACE_TYPE_OPAQUE");
                material.renderQueue = (int)RenderQueue.Geometry;
            }

            EditorUtility.SetDirty(material);
            Report.AppendLine($"{(renderer ? renderer.gameObject.name : "?")} | {source.name} [{shaderName}] -> {material.name} [{category}] baseMap={(baseMap ? baseMap.name : "none")} color={baseColor}");
            return material;
        }

        private static string Categorize(Material source, string shaderName)
        {
            string key = (source.name + " " + shaderName).ToLowerInvariant();
            if (key.Contains("water"))
                return "water";
            if (key.Contains("grass") || key.Contains("leaf") || key.Contains("leaves") || key.Contains("foliage") ||
                key.Contains("flower") || key.Contains("poppy") || key.Contains("plant") || key.Contains("mushroom"))
                return "foliage";
            return "opaque";
        }

        private static Texture FindTexture(Material material, params string[] names)
        {
            foreach (string name in names)
            {
                if (material.HasProperty(name))
                {
                    Texture texture = material.GetTexture(name);
                    if (texture)
                        return texture;
                }
            }
            return null;
        }

        private static Color FindColor(Material material, params string[] names)
        {
            foreach (string name in names)
            {
                if (material.HasProperty(name))
                {
                    Color color = material.GetColor(name);
                    if (color.maxColorComponent > 0.01f || color.a > 0.01f)
                        return color;
                }
            }
            return Color.white;
        }

        private static float FindFloat(Material material, float fallback, params string[] names)
        {
            foreach (string name in names)
            {
                if (material.HasProperty(name))
                    return material.GetFloat(name);
            }
            return fallback;
        }

        private static void SetColor(Material material, string property, Color color)
        {
            if (material.HasProperty(property))
                material.SetColor(property, color);
        }

        private static Material CreateAsset(Shader shader, string path)
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing)
            {
                existing.shader = shader;
                EditorUtility.SetDirty(existing);
                return existing;
            }

            Material material = new Material(shader);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void RecordOverride(UnityEngine.Object target)
        {
            EditorUtility.SetDirty(target);
            if (PrefabUtility.IsPartOfPrefabInstance(target))
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        // ------------------------------------------------------------------
        // Verification captures
        // ------------------------------------------------------------------
        private static void CaptureDemo()
        {
            Camera camera = Camera.main;
            if (!camera)
                return;

            const string dir = "Logs/Demo";
            Directory.CreateDirectory(dir);

            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            float fov = camera.fieldOfView;

            Render(camera, position, rotation, fov, Path.Combine(dir, "Environment_Free_01.png"));

            Vector3 elevated = position + new Vector3(-18f, 14f, -18f);
            Quaternion look = Quaternion.LookRotation((position + Vector3.up * 2f - elevated).normalized, Vector3.up);
            Render(camera, elevated, look, 60f, Path.Combine(dir, "Environment_Free_02.png"));

            camera.transform.SetPositionAndRotation(position, rotation);
            camera.fieldOfView = fov;
        }

        private static void Render(Camera camera, Vector3 position, Quaternion rotation, float fov, string path)
        {
            const int width = 1280;
            const int height = 720;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.fieldOfView = fov;
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "Material";

            char[] chars = value.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                bool ascii = (chars[i] >= 'a' && chars[i] <= 'z') || (chars[i] >= 'A' && chars[i] <= 'Z') ||
                             (chars[i] >= '0' && chars[i] <= '9');
                if (!ascii && chars[i] != '_' && chars[i] != '-')
                    chars[i] = '_';
            }
            return new string(chars);
        }
    }
}
