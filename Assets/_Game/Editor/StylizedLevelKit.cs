#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FpsGame.Gameplay;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.VFX;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    public sealed class StylizedTheme
    {
        public string Prefix;
        public string MaterialFolder;

        // Faceted terrain palette (StylizedLowPolyTerrain.shader)
        public Color SandColor = new Color(0.85f, 0.64f, 0.39f);
        public Color SlopeColor = new Color(0.64f, 0.37f, 0.24f);
        public Color RockSlopeColor = new Color(0.42f, 0.32f, 0.27f);
        public Color HighRidgeColor = new Color(0.76f, 0.51f, 0.33f);
        public Color ShadowTint = new Color(0.26f, 0.19f, 0.23f, 1f);
        public Color RimColor = new Color(1.0f, 0.76f, 0.48f, 1f);
        public float RimStrength = 0.12f;

        // Sun & Fog & Trilight Ambient
        public Vector3 SunEuler = new Vector3(16f, 206f, 0f);
        public Color SunColor = new Color(1.0f, 0.78f, 0.52f);
        public float SunIntensity = 1.45f;
        public Color FogColor = new Color(0.40f, 0.32f, 0.34f);
        public float FogStart = 44f;
        public float FogEnd = 165f;
        public Color AmbientSky = new Color(0.44f, 0.38f, 0.48f);
        public Color AmbientEquator = new Color(0.54f, 0.40f, 0.36f);
        public Color AmbientGround = new Color(0.30f, 0.22f, 0.20f);

        // DesertSkybox.shader
        public Color SkyZenith = new Color(0.12f, 0.14f, 0.30f, 1f);
        public Color SkyHorizon = new Color(0.86f, 0.56f, 0.38f, 1f);
        public Color SkyGround = new Color(0.40f, 0.28f, 0.26f, 1f);
        public Color SkySunColor = new Color(1.0f, 0.86f, 0.56f, 1f);
        public Color SkyCloudTint = new Color(0.94f, 0.72f, 0.58f, 1f);
        public float SkySunSize = 0.0024f;
        public float SkySunGlow = 0.85f;
        public float SkyExposure = 0.92f;

        // 3D Stylized clouds
        public Color CloudTop = new Color(0.98f, 0.80f, 0.66f, 1f);
        public Color CloudBottom = new Color(0.68f, 0.46f, 0.48f, 1f);

        // 3-layer horizon ridge silhouettes
        public Color MountainNear = new Color(0.48f, 0.34f, 0.34f);
        public Color MountainInner = new Color(0.36f, 0.28f, 0.36f);
        public Color MountainOuter = new Color(0.26f, 0.24f, 0.35f);

        // Rocks & foliage palette
        public Color RockA = new Color(0.54f, 0.39f, 0.30f);
        public Color RockWarm = new Color(0.62f, 0.44f, 0.31f);
        public Color RockDark = new Color(0.42f, 0.33f, 0.29f);
        public Color DesertSage = new Color(0.40f, 0.41f, 0.26f);
        public Color DryGrass = new Color(0.64f, 0.52f, 0.30f);
        public Color DeadWood = new Color(0.38f, 0.29f, 0.21f);

        // Architecture & road palette
        public Color RoadColor = new Color(0.24f, 0.26f, 0.30f);
        public Color RoadShoulder = new Color(0.68f, 0.58f, 0.46f);
        public Color RoadEdgeLine = new Color(0.84f, 0.80f, 0.72f);
        public Color PathColor = new Color(0.76f, 0.65f, 0.50f);
        public Color CoverColor = new Color(0.68f, 0.67f, 0.63f);
        public Color ConcreteTrim = new Color(0.46f, 0.48f, 0.51f);
        public Color DarkSteel = new Color(0.22f, 0.25f, 0.29f);
        public Color Markings = new Color(0.96f, 0.78f, 0.30f);
        public Color Wood = new Color(0.38f, 0.27f, 0.19f);

        // Global Post-Processing
        public float BloomIntensity = 0.34f;
        public float BloomThreshold = 1.0f;
        public float VignetteIntensity = 0.20f;
        public float PostExposure = 0.12f;
        public float Contrast = 13f;
        public float Saturation = 12f;
    }

    /// <summary>
    /// Shared Option A modern stylized low-poly environment builder toolkit (extracted from Level 01 template).
    /// Always creates per-level materials under Assets/_Game/Materials/Level0X/ and never modifies shared prefab assets.
    /// </summary>
    public static class StylizedLevelKit
    {
        public const string MeshFolder = "Assets/_Game/Generated";
        public const string MilitaryPrefabs = "Assets/ThirdParty/Military_Free/Prefabs/";
        public const string NaturePrefabs = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/";
        public const string GenericRock = NaturePrefabs + "Rocks/PT_Generic_Rock_01.prefab";
        public const string RiverRockPile = NaturePrefabs + "Rocks/PT_River_Rock_Pile_02.prefab";
        public const string DeadPine = NaturePrefabs + "Trees/PT_Pine_Tree_03_dead.prefab";
        public const string DeadShrub = NaturePrefabs + "Shrubs/PT_Generic_Shrub_01_dead.prefab";
        public const string Logs = NaturePrefabs + "Trees/PT_Pine_Tree_03_logs.prefab";
        public const string Stump = NaturePrefabs + "Trees/PT_Pine_Tree_03_stump.prefab";
        public const string Grass03 = MilitaryPrefabs + "Decorations/Grass_003.prefab";
        public const string Grass08 = MilitaryPrefabs + "Decorations/Grass_008.prefab";
        public const string Cactus01 = MilitaryPrefabs + "Decorations/Cactus_001.prefab";
        public const string Cactus02 = MilitaryPrefabs + "Decorations/Cactus_002.prefab";
        public const string Tent002 = MilitaryPrefabs + "Buildings/Tent_002.prefab";
        public const string Tent010 = MilitaryPrefabs + "Buildings/Tent_010.prefab";
        public const string Tower003 = MilitaryPrefabs + "Buildings/Tower_003.prefab";
        public const string Radiostation001 = MilitaryPrefabs + "Buildings/Radiostation_001.prefab";
        public const string Barrier006 = MilitaryPrefabs + "Decorations/Barrier_006.prefab";
        public const string Barrier007 = MilitaryPrefabs + "Decorations/Barrier_007.prefab";
        public const string Barrier008 = MilitaryPrefabs + "Decorations/Barrier_008.prefab";
        public const string Hedgehog001 = MilitaryPrefabs + "Decorations/Hedgehog_001.prefab";
        public const string Box003 = MilitaryPrefabs + "Decorations/Box_003.prefab";
        public const string Box005 = MilitaryPrefabs + "Decorations/Box_005.prefab";
        public const string Barrel005 = MilitaryPrefabs + "Decorations/Barrel_005.prefab";
        public const string Tires001 = MilitaryPrefabs + "Decorations/Tires_001.prefab";
        public const string Table002 = MilitaryPrefabs + "Decorations/Table_002.prefab";
        public const string Generator004 = MilitaryPrefabs + "Vehicles/Generator_004.prefab";
        public const string Mortar001 = MilitaryPrefabs + "Decorations/Mortar_001.prefab";

        private static readonly string[] DefaultRetireNames =
        {
            "Environment", "TacticalEnv_Overhaul", "RoadDetail",
            "Vegetation_L02", "Vegetation_L03", "Vegetation_L04", "Vegetation_L05",
            "Vegetation_L06", "Vegetation_L07", "Vegetation_L08",
            "VisualStandard_L02", "VisualStandard_L03", "VisualStandard_L04",
            "VisualStandard_L05", "VisualStandard_L06", "VisualStandard_L07", "VisualStandard_L08",
            "MissionCover_L02", "MissionCover_L03", "MissionCover_L04",
            "MissionCover_L05", "MissionCover_L06", "MissionCover_L07", "MissionCover_L08"
        };

        public static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string[] parts = folderPath.Replace('\\', '/').Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        public static void RetireLegacyEnvironment(Scene scene, params string[] extraNames)
        {
            var retire = new HashSet<string>(DefaultRetireNames, StringComparer.Ordinal);
            if (extraNames != null)
                foreach (string n in extraNames)
                    if (!string.IsNullOrEmpty(n)) retire.Add(n);

            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (!go) continue;
                if (retire.Contains(go.name) ||
                    go.name.StartsWith("MissionCover_L", StringComparison.Ordinal) ||
                    go.name.StartsWith("VisualStandard_L", StringComparison.Ordinal) ||
                    go.name.StartsWith("Vegetation_", StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        public static Material FlatMat(StylizedTheme theme, string name, Color color,
            float smoothness = 0.10f, float metallic = 0f)
        {
            EnsureFolder(theme.MaterialFolder);
            string path = $"{theme.MaterialFolder}/{theme.Prefix}_{name}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP/Lit shader is missing.");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader) { name = $"{theme.Prefix}_{name}" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            mat.SetTexture("_BaseMap", null);
            mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material TerrainMat(StylizedTheme theme)
        {
            EnsureFolder(theme.MaterialFolder);
            string path = $"{theme.MaterialFolder}/{theme.Prefix}_Ground.mat";
            Shader shader = Shader.Find("MobileTacticalFPS/StylizedLowPolyTerrain");
            if (!shader) throw new InvalidOperationException("StylizedLowPolyTerrain shader is missing.");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader) { name = $"{theme.Prefix}_Ground" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetColor("_ShadowTint", theme.ShadowTint);
            mat.SetColor("_RimColor", theme.RimColor);
            mat.SetFloat("_RimStrength", theme.RimStrength);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material UnlitMat(StylizedTheme theme, string name, Color color)
        {
            EnsureFolder(theme.MaterialFolder);
            string path = $"{theme.MaterialFolder}/{theme.Prefix}_{name}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) throw new InvalidOperationException("URP/Unlit shader is missing.");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader) { name = $"{theme.Prefix}_{name}" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material SearchlightBeamMat(StylizedTheme theme, string name = "SearchlightBeam",
            Color? color = null, float intensity = 1.65f)
        {
            EnsureFolder(theme.MaterialFolder);
            string path = $"{theme.MaterialFolder}/{theme.Prefix}_{name}.mat";
            Shader shader = Shader.Find("MobileTacticalFPS/SearchlightBeam");
            if (!shader) throw new InvalidOperationException("SearchlightBeam shader is missing.");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader) { name = $"{theme.Prefix}_{name}" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            mat.SetColor("_Color", color ?? new Color(0.98f, 0.93f, 0.78f, 0.40f));
            mat.SetFloat("_Intensity", intensity);
            mat.SetFloat("_EdgeSoftness", 1.45f);
            mat.SetFloat("_DepthFade", 0.9f);
            mat.SetFloat("_NearFade", 0.03f);
            mat.SetFloat("_FarFade", 0.22f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Mesh SaveMesh(Mesh mesh, string fileName)
        {
            EnsureFolder(MeshFolder);
            string path = $"{MeshFolder}/{fileName}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        public static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 delta = b - a;
            float sqr = delta.sqrMagnitude;
            if (sqr < 0.0001f) return Vector2.Distance(point, a);
            float t = Mathf.Clamp01(Vector2.Dot(point - a, delta) / sqr);
            return Vector2.Distance(point, a + t * delta);
        }

        public static float RidgeBump(float x, float z, float cx, float cz, float rx, float rz, float height, float yawDeg = 0f)
        {
            float rad = -yawDeg * Mathf.Deg2Rad;
            float dx = x - cx, dz = z - cz;
            float lx = (dx * Mathf.Cos(rad) - dz * Mathf.Sin(rad)) / Mathf.Max(0.5f, rx);
            float lz = (dx * Mathf.Sin(rad) + dz * Mathf.Cos(rad)) / Mathf.Max(0.5f, rz);
            float d2 = lx * lx + lz * lz;
            if (d2 >= 1f) return 0f;
            float falloff = 1f - d2;
            return height * falloff * falloff;
        }

        public static float PadClearFactor(float x, float z, float cx, float cz, float innerR, float outerR)
        {
            float d = Vector2.Distance(new Vector2(x, z), new Vector2(cx, cz));
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(innerR, outerR, d));
        }

        public static float RectPlateauBlend(float x, float z, float minX, float maxX, float minZ, float maxZ, float feather)
        {
            float dx = Mathf.Max(0f, Mathf.Max(minX - x, x - maxX));
            float dz = Mathf.Max(0f, Mathf.Max(minZ - z, z - maxZ));
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            return 1f - Mathf.SmoothStep(0f, 1f, d / Mathf.Max(0.1f, feather));
        }

        public static GameObject BuildFacetedTerrain(Transform parent, StylizedTheme theme,
            float minX, float minZ, int nx, int nz, float step, Func<float, float, float> heightFn,
            string objectName = "Terrain_Continuous")
        {
            int triCount = nx * nz * 2;
            int vertCount = triCount * 3;
            if (vertCount > 65500)
                throw new InvalidOperationException($"Terrain grid {nx}x{nz} yields {vertCount} verts (>65500 16-bit index limit).");

            Vector3[] grid = new Vector3[(nx + 1) * (nz + 1)];
            for (int z = 0; z <= nz; z++)
                for (int x = 0; x <= nx; x++)
                {
                    float px = minX + x * step;
                    float pz = minZ + z * step;
                    grid[z * (nx + 1) + x] = new Vector3(px, heightFn(px, pz), pz);
                }

            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Color[] cols = new Color[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] tris = new int[vertCount];

            int cursor = 0, triIdx = 0;
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    int a = z * (nx + 1) + x, b = a + 1, c = a + nx + 1, d = c + 1;
                    EmitTerrainTri(grid[a], grid[c], grid[b], ref cursor, ref triIdx,
                        verts, norms, cols, uvs, tris, theme);
                    EmitTerrainTri(grid[b], grid[c], grid[d], ref cursor, ref triIdx,
                        verts, norms, cols, uvs, tris, theme);
                }

            Mesh mesh = new Mesh { name = $"{theme.Prefix}_PlayableTerrain" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.colors = cols;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, $"{theme.Prefix}_PlayableTerrain");

            GameObject go = new GameObject(objectName, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = TerrainMat(theme);
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static void EmitTerrainTri(Vector3 p0, Vector3 p1, Vector3 p2,
            ref int cursor, ref int triIdx,
            Vector3[] verts, Vector3[] norms, Color[] cols, Vector2[] uvs, int[] tris,
            StylizedTheme theme)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
            if (n.y < 0f) n = -n;
            Vector3 c = (p0 + p1 + p2) * (1f / 3f);

            float slope = 1f - Mathf.Clamp01(n.y);
            Color col = Color.Lerp(theme.SandColor, theme.SlopeColor, Mathf.SmoothStep(0.05f, 0.22f, slope));
            col = Color.Lerp(col, theme.RockSlopeColor, Mathf.SmoothStep(0.20f, 0.42f, slope));
            float ridgeBlend = Mathf.SmoothStep(3.8f, 10.5f, c.y) * (1f - Mathf.SmoothStep(0.24f, 0.45f, slope));
            col = Color.Lerp(col, theme.HighRidgeColor, ridgeBlend * 0.72f);

            float strata = Mathf.Sin(c.y * 2.5f) * 0.032f * Mathf.SmoothStep(0.10f, 0.28f, slope);
            col.r += strata;
            col.g += strata * 0.75f;
            col.b += strata * 0.45f;

            uint h = (uint)(triIdx * 747796405 + 2891336453);
            h = ((h >> ((int)(h >> 28) + 4)) ^ h) * 277803737u;
            h = (h >> 22) ^ h;
            float jitter = ((h & 0xFFFFu) / 65535f * 2f - 1f) * 0.030f;
            col.r = Mathf.Clamp01(col.r + jitter);
            col.g = Mathf.Clamp01(col.g + jitter);
            col.b = Mathf.Clamp01(col.b + jitter);
            col.a = 1f;

            verts[cursor] = p0; verts[cursor + 1] = p1; verts[cursor + 2] = p2;
            norms[cursor] = n; norms[cursor + 1] = n; norms[cursor + 2] = n;
            cols[cursor] = col; cols[cursor + 1] = col; cols[cursor + 2] = col;
            uvs[cursor] = new Vector2(p0.x * 0.08f, p0.z * 0.08f);
            uvs[cursor + 1] = new Vector2(p1.x * 0.08f, p1.z * 0.08f);
            uvs[cursor + 2] = new Vector2(p2.x * 0.08f, p2.z * 0.08f);
            tris[cursor] = cursor; tris[cursor + 1] = cursor + 1; tris[cursor + 2] = cursor + 2;
            cursor += 3;
            triIdx++;
        }

        public static void ConfigureLightingAndSkybox(Transform parent, StylizedTheme theme)
        {
            Light sun = null;
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l && l.type == LightType.Directional)
                {
                    sun = l;
                    break;
                }
            }
            if (!sun)
            {
                GameObject sunGo = new GameObject("Directional Light", typeof(Light));
                sun = sunGo.GetComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(theme.SunEuler);
            sun.color = theme.SunColor;
            sun.intensity = theme.SunIntensity;
            sun.shadows = LightShadows.Soft;
            EditorUtility.SetDirty(sun);

            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = theme.FogColor;
            RenderSettings.fogStartDistance = theme.FogStart;
            RenderSettings.fogEndDistance = theme.FogEnd;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = theme.AmbientSky;
            RenderSettings.ambientEquatorColor = theme.AmbientEquator;
            RenderSettings.ambientGroundColor = theme.AmbientGround;

            Shader skyShader = Shader.Find("MobileTacticalFPS/DesertSkybox");
            if (skyShader)
            {
                EnsureFolder(theme.MaterialFolder);
                string skyPath = $"{theme.MaterialFolder}/{theme.Prefix}_Skybox.mat";
                Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
                if (!skyMat)
                {
                    skyMat = new Material(skyShader) { name = $"{theme.Prefix}_Skybox" };
                    AssetDatabase.CreateAsset(skyMat, skyPath);
                }
                else if (skyMat.shader != skyShader)
                {
                    skyMat.shader = skyShader;
                }
                skyMat.SetColor("_ZenithColor", theme.SkyZenith);
                skyMat.SetColor("_HorizonColor", theme.SkyHorizon);
                skyMat.SetColor("_GroundColor", theme.SkyGround);
                skyMat.SetColor("_SunColor", theme.SkySunColor);
                skyMat.SetColor("_CloudColor", theme.SkyCloudTint);
                Vector3 sunDir = -sun.transform.forward;
                skyMat.SetVector("_SunDirection", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                skyMat.SetFloat("_SunSize", theme.SkySunSize);
                skyMat.SetFloat("_SunGlow", theme.SkySunGlow);
                skyMat.SetFloat("_Exposure", theme.SkyExposure);
                skyMat.SetFloat("_CloudCover", 0.44f);
                skyMat.SetFloat("_CloudOpacity", 0.55f);
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            // Clean old Volume objects from scene root before adding our own global profile
            foreach (Volume oldVol in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (oldVol && oldVol.isGlobal && oldVol.gameObject.name.Contains("PostProcess"))
                    UnityEngine.Object.DestroyImmediate(oldVol.gameObject);
            }

            EnsureFolder(theme.MaterialFolder);
            string profilePath = $"{theme.MaterialFolder}/{theme.Prefix}_PostProcessProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            if (!profile.TryGet(out Tonemapping tm)) tm = profile.Add<Tonemapping>(true);
            tm.mode.overrideState = true; tm.mode.value = TonemappingMode.ACES;
            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.intensity.overrideState = true; bloom.intensity.value = theme.BloomIntensity;
            bloom.threshold.overrideState = true; bloom.threshold.value = theme.BloomThreshold;
            if (!profile.TryGet(out Vignette vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.overrideState = true; vig.intensity.value = theme.VignetteIntensity;
            vig.smoothness.overrideState = true; vig.smoothness.value = 0.42f;
            if (!profile.TryGet(out ColorAdjustments ca)) ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.overrideState = true; ca.postExposure.value = theme.PostExposure;
            ca.contrast.overrideState = true; ca.contrast.value = theme.Contrast;
            ca.saturation.overrideState = true; ca.saturation.value = theme.Saturation;
            EditorUtility.SetDirty(profile);

            GameObject volGo = new GameObject($"{theme.Prefix}_PostProcessVolume", typeof(Volume));
            volGo.transform.SetParent(parent, false);
            Volume vol = volGo.GetComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = profile;
        }

        public static void BuildAmbience(Transform parent, StylizedTheme theme, float windVolume = 0.16f)
        {
            AudioClip wind = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/Ambience/level01_dry_wind.wav");
            if (wind)
            {
                GameObject go = new GameObject("DryWind_Ambience", typeof(AudioSource));
                go.transform.SetParent(parent, false);
                AudioSource src = go.GetComponent<AudioSource>();
                src.clip = wind;
                src.loop = true;
                src.playOnAwake = true;
                src.spatialBlend = 0f;
                src.volume = windVolume;
                var binder = go.AddComponent<AudioVolumeBinder>();
                binder.Configure(windVolume, false);
                go.AddComponent<DryWindGustModulator>();
            }
            GameObject dust = new GameObject("Ambient_DustMotes");
            dust.transform.SetParent(parent, false);
            dust.AddComponent<PreDawnDustMotes>();
        }

        public static void BuildHorizonMountains(Transform parent, StylizedTheme theme, Vector2 center,
            float nearRadius = 195f, float midRadius = 255f, float farRadius = 325f, float heightScale = 1f)
        {
            Material nearMat = FlatMat(theme, "DistantMountain_Near", theme.MountainNear, 0.04f);
            Material midMat = FlatMat(theme, "DistantMountain_Inner", theme.MountainInner, 0.04f);
            Material farMat = FlatMat(theme, "DistantMountain_Outer", theme.MountainOuter, 0.03f);

            GameObject group = new GameObject("Horizon_Mountains");
            group.transform.SetParent(parent, false);

            BuildRidgeRing(group.transform, theme.Prefix, "Horizon_RidgeNear", center,
                nearRadius, nearRadius * 0.08f, 12f * heightScale, 26f * heightScale, 0.7f, nearMat, 84);
            BuildRidgeRing(group.transform, theme.Prefix, "Horizon_RidgeInner", center,
                midRadius, midRadius * 0.09f, 26f * heightScale, 50f * heightScale, 1.9f, midMat, 84);
            BuildRidgeRing(group.transform, theme.Prefix, "Horizon_RidgeOuter", center,
                farRadius, farRadius * 0.10f, 44f * heightScale, 78f * heightScale, 3.2f, farMat, 96);
        }

        private static void BuildRidgeRing(Transform parent, string prefix, string name, Vector2 center,
            float baseRadius, float radiusVar, float minHeight, float maxHeight, float phase,
            Material mat, int segments)
        {
            int ringPoints = segments + 1;
            Vector3[] baseRing = new Vector3[ringPoints];
            Vector3[] midRing = new Vector3[ringPoints];
            Vector3[] crestRing = new Vector3[ringPoints];

            for (int i = 0; i <= segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float radialWobble = Mathf.Sin(a * 3f + phase) * 0.45f
                                   + Mathf.Sin(a * 7f - phase * 1.4f) * 0.30f
                                   + Mathf.Cos(a * 11f + phase * 0.7f) * 0.25f;
                float rBase = baseRadius + radialWobble * radiusVar;

                float sharpPeak = 0.55f * (1f - Mathf.Abs(Mathf.Sin(a * 5f + phase * 0.8f)))
                                + 0.30f * (1f - Mathf.Abs(Mathf.Sin(a * 11f - phase * 1.3f)))
                                + 0.15f * (1f - Mathf.Abs(Mathf.Sin(a * 19f + phase * 2.1f)));
                float broadWave = 0.5f + 0.30f * Mathf.Sin(a * 3f + phase) + 0.20f * Mathf.Cos(a * 7f - phase * 0.6f);
                float hNorm = Mathf.Clamp01(Mathf.Lerp(broadWave, sharpPeak, 0.58f));
                float h = Mathf.Lerp(minHeight, maxHeight, hNorm);

                float midWobble = 0.5f + 0.5f * Mathf.Sin(a * 9f + phase * 1.5f);
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                baseRing[i] = new Vector3(center.x + cos * (rBase - 24f), -16f, center.y + sin * (rBase - 24f));
                midRing[i] = new Vector3(center.x + cos * (rBase - 10f - midWobble * 4f), h * 0.48f, center.y + sin * (rBase - 10f - midWobble * 4f));
                crestRing[i] = new Vector3(center.x + cos * (rBase + 8f), h, center.y + sin * (rBase + 8f));
            }

            int vertCount = segments * 12;
            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] tris = new int[vertCount];
            int cursor = 0;

            for (int i = 0; i < segments; i++)
            {
                EmitFlatTri(baseRing[i], baseRing[i + 1], midRing[i], ref cursor, verts, norms, uvs, tris);
                EmitFlatTri(midRing[i], baseRing[i + 1], midRing[i + 1], ref cursor, verts, norms, uvs, tris);
                EmitFlatTri(midRing[i], midRing[i + 1], crestRing[i], ref cursor, verts, norms, uvs, tris);
                EmitFlatTri(crestRing[i], midRing[i + 1], crestRing[i + 1], ref cursor, verts, norms, uvs, tris);
            }

            Mesh mesh = new Mesh { name = $"{prefix}_{name}" };
            mesh.vertices = verts; mesh.normals = norms; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, $"{prefix}_{name}");

            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static void EmitFlatTri(Vector3 a, Vector3 b, Vector3 c, ref int cursor,
            Vector3[] verts, Vector3[] norms, Vector2[] uvs, int[] tris)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            verts[cursor] = a; verts[cursor + 1] = b; verts[cursor + 2] = c;
            norms[cursor] = n; norms[cursor + 1] = n; norms[cursor + 2] = n;
            uvs[cursor] = Vector2.zero; uvs[cursor + 1] = Vector2.right; uvs[cursor + 2] = Vector2.up;
            tris[cursor] = cursor; tris[cursor + 1] = cursor + 1; tris[cursor + 2] = cursor + 2;
            cursor += 3;
        }

        public static void BuildStylizedSkyClouds(Transform parent, StylizedTheme theme, Vector2 center,
            int count = 16, float baseRadius = 155f, float baseHeight = 78f, float scaleBoost = 1f)
        {
            Mesh cloudMesh = SaveMesh(BuildCloudClusterMesh($"{theme.Prefix}_SkyCloudMesh"), $"{theme.Prefix}_SkyCloudMesh");
            EnsureFolder(theme.MaterialFolder);
            Shader cloudShader = Shader.Find("MobileTacticalFPS/StylizedCloud");
            string matPath = $"{theme.MaterialFolder}/{theme.Prefix}_SkyCloud.mat";
            Material cloudMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (cloudShader)
            {
                if (!cloudMat)
                {
                    cloudMat = new Material(cloudShader) { name = $"{theme.Prefix}_SkyCloud" };
                    AssetDatabase.CreateAsset(cloudMat, matPath);
                }
                else if (cloudMat.shader != cloudShader)
                {
                    cloudMat.shader = cloudShader;
                }
                cloudMat.SetColor("_TopColor", theme.CloudTop);
                cloudMat.SetColor("_BottomColor", theme.CloudBottom);
                EditorUtility.SetDirty(cloudMat);
            }
            else
            {
                cloudMat = UnlitMat(theme, "SkyCloud", theme.CloudTop);
            }

            GameObject root = new GameObject("Stylized_SkyClouds");
            root.transform.SetParent(parent, false);
            root.AddComponent<SlowCloudDrift>();

            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)count) * Mathf.PI * 2f + 0.19f * (i % 3);
                float radius = baseRadius + (i % 4) * 38f;
                float y = baseHeight + (i % 3) * 16f;
                Vector3 pos = new Vector3(center.x + Mathf.Cos(a) * radius, y, center.y + Mathf.Sin(a) * radius);
                GameObject c = new GameObject($"SkyCloud_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                c.transform.SetParent(root.transform, false);
                c.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, a * Mathf.Rad2Deg + 90f, 0f));
                c.transform.localScale = new Vector3(
                    (1.15f + (i % 3) * 0.45f) * scaleBoost,
                    (0.75f + (i % 2) * 0.25f) * scaleBoost,
                    (0.90f + ((i + 1) % 3) * 0.22f) * scaleBoost);
                c.GetComponent<MeshFilter>().sharedMesh = cloudMesh;
                MeshRenderer mr = c.GetComponent<MeshRenderer>();
                mr.sharedMaterial = cloudMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        private static Mesh BuildCloudClusterMesh(string name)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int s = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(n); norms.Add(n); norms.Add(n);
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            }

            void AddPuff(Vector3 offset, Vector3 scale)
            {
                const int segs = 8;
                Vector3 top = offset + new Vector3(0f, scale.y, 0f);
                Vector3 bot = offset + new Vector3(0f, -scale.y * 0.45f, 0f);
                Vector3[] mid = new Vector3[segs];
                for (int i = 0; i < segs; i++)
                {
                    float ang = (i / (float)segs) * Mathf.PI * 2f;
                    float wob = 1f + 0.14f * Mathf.Sin(ang * 3f + offset.x);
                    mid[i] = offset + new Vector3(Mathf.Cos(ang) * scale.x * wob, scale.y * 0.08f, Mathf.Sin(ang) * scale.z * wob);
                }
                for (int i = 0; i < segs; i++)
                {
                    AddTri(mid[i], top, mid[(i + 1) % segs]);
                    AddTri(mid[i], mid[(i + 1) % segs], bot);
                }
            }

            AddPuff(new Vector3(0f, 1.5f, 0f), new Vector3(13f, 6.2f, 8.2f));
            AddPuff(new Vector3(-11f, -0.5f, 1.5f), new Vector3(9.5f, 4.4f, 6.8f));
            AddPuff(new Vector3(11.5f, -0.2f, -1.0f), new Vector3(10.2f, 4.8f, 7.0f));
            AddPuff(new Vector3(4.5f, 3.2f, 2.2f), new Vector3(7.4f, 5.2f, 6.0f));

            Mesh m = new Mesh { name = name };
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0); m.RecalculateBounds();
            return m;
        }

        public static void BuildRoad(Transform parent, StylizedTheme theme, Vector3[] rawCenter,
            float halfWidth, Func<float, float, float> heightFn, bool addDashes = true)
        {
            var centerList = new List<Vector3>();
            for (int i = 0; i < rawCenter.Length - 1; i++)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(rawCenter[i], rawCenter[i + 1]) / 4f));
                for (int j = 0; j < steps; j++)
                    centerList.Add(Vector3.Lerp(rawCenter[i], rawCenter[i + 1], j / (float)steps));
            }
            centerList.Add(rawCenter[rawCenter.Length - 1]);
            Vector3[] center = centerList.ToArray();

            Material roadMat = FlatMat(theme, "Road", theme.RoadColor, 0.18f);
            Material shoulderMat = FlatMat(theme, "RoadShoulder", theme.RoadShoulder, 0.06f);
            Material edgeMat = FlatMat(theme, "RoadEdgeLine", theme.RoadEdgeLine, 0.12f);
            Material markMat = FlatMat(theme, "Markings", theme.Markings, 0.12f);

            Vector3[] v = new Vector3[center.Length * 2];
            Vector2[] uvs = new Vector2[center.Length * 2];
            int[] t = new int[(center.Length - 1) * 6];
            float d = 0f;
            for (int i = 0; i < center.Length; i++)
            {
                if (i > 0) d += Vector3.Distance(center[i - 1], center[i]);
                Vector3 dir = center[Mathf.Min(i + 1, center.Length - 1)] - center[Mathf.Max(i - 1, 0)];
                Vector3 side = new Vector3(-dir.z, 0f, dir.x).normalized * halfWidth;
                Vector3 pL = center[i] - side, pR = center[i] + side;
                v[i * 2] = new Vector3(pL.x, heightFn(pL.x, pL.z) + 0.055f, pL.z);
                v[i * 2 + 1] = new Vector3(pR.x, heightFn(pR.x, pR.z) + 0.055f, pR.z);
                uvs[i * 2] = new Vector2(0f, d * 0.14f);
                uvs[i * 2 + 1] = new Vector2(1f, d * 0.14f);
                if (i == center.Length - 1) continue;
                int k = i * 6, a = i * 2;
                t[k] = a; t[k + 1] = a + 1; t[k + 2] = a + 2;
                t[k + 3] = a + 1; t[k + 4] = a + 3; t[k + 5] = a + 2;
            }
            Mesh roadMesh = new Mesh { name = $"{theme.Prefix}_RoadSurface" };
            roadMesh.vertices = v; roadMesh.uv = uvs; roadMesh.triangles = t; roadMesh.RecalculateNormals();
            roadMesh = SaveMesh(roadMesh, $"{theme.Prefix}_RoadSurface");

            GameObject roadGo = new GameObject("Road_Surface", typeof(MeshFilter), typeof(MeshRenderer));
            roadGo.transform.SetParent(parent, false);
            roadGo.GetComponent<MeshFilter>().sharedMesh = roadMesh;
            MeshRenderer rmr = roadGo.GetComponent<MeshRenderer>();
            rmr.sharedMaterial = roadMat;
            rmr.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(roadGo, StaticEditorFlags.BatchingStatic);

            // Clean shoulder strictly below asphalt
            float shHalf = halfWidth + 1.7f;
            Vector3[] sv = new Vector3[center.Length * 2];
            for (int i = 0; i < center.Length; i++)
            {
                Vector3 dir = center[Mathf.Min(i + 1, center.Length - 1)] - center[Mathf.Max(i - 1, 0)];
                Vector3 side = new Vector3(-dir.z, 0f, dir.x).normalized * shHalf;
                float maxY = Mathf.Min(v[i * 2].y, v[i * 2 + 1].y) - 0.03f;
                Vector3 pL = center[i] - side, pR = center[i] + side;
                sv[i * 2] = new Vector3(pL.x, Mathf.Min(heightFn(pL.x, pL.z) + 0.015f, maxY), pL.z);
                sv[i * 2 + 1] = new Vector3(pR.x, Mathf.Min(heightFn(pR.x, pR.z) + 0.015f, maxY), pR.z);
            }
            Mesh shMesh = new Mesh { name = $"{theme.Prefix}_RoadShoulder" };
            shMesh.vertices = sv; shMesh.uv = uvs; shMesh.triangles = t; shMesh.RecalculateNormals();
            shMesh = SaveMesh(shMesh, $"{theme.Prefix}_RoadShoulder");
            GameObject shGo = new GameObject("Road_GravelShoulder", typeof(MeshFilter), typeof(MeshRenderer));
            shGo.transform.SetParent(parent, false);
            shGo.GetComponent<MeshFilter>().sharedMesh = shMesh;
            MeshRenderer smr = shGo.GetComponent<MeshRenderer>();
            smr.sharedMaterial = shoulderMat;
            smr.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(shGo, StaticEditorFlags.BatchingStatic);

            BuildRoadLine(parent, theme, "Road_EdgeLine_L", center, -(halfWidth - 0.38f), 0.14f, 0.080f, heightFn, edgeMat);
            BuildRoadLine(parent, theme, "Road_EdgeLine_R", center, halfWidth - 0.38f, 0.14f, 0.080f, heightFn, edgeMat);

            if (addDashes)
            {
                float accum = 0f;
                float nextDash = 4f;
                for (int i = 1; i < center.Length; i++)
                {
                    float seg = Vector3.Distance(center[i - 1], center[i]);
                    accum += seg;
                    if (accum >= nextDash)
                    {
                        Vector3 dir = (center[i] - center[i - 1]).normalized;
                        Vector3 p = center[i];
                        GameObject dash = DecorativeBox(parent, $"Road_CenterDash_{i}",
                            new Vector3(p.x, heightFn(p.x, p.z) + 0.084f, p.z),
                            Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z), Vector3.up),
                            new Vector3(0.18f, 0.015f, 3.0f), markMat);
                        dash.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        nextDash += 12f;
                    }
                }
            }
        }

        private static void BuildRoadLine(Transform parent, StylizedTheme theme, string name, Vector3[] center,
            float lateralOffset, float width, float lift, Func<float, float, float> heightFn, Material mat)
        {
            Vector3[] v = new Vector3[center.Length * 2];
            Vector2[] uvs = new Vector2[center.Length * 2];
            int[] t = new int[(center.Length - 1) * 6];
            float halfW = width * 0.5f;
            float d = 0f;
            for (int i = 0; i < center.Length; i++)
            {
                if (i > 0) d += Vector3.Distance(center[i - 1], center[i]);
                Vector3 dir = center[Mathf.Min(i + 1, center.Length - 1)] - center[Mathf.Max(i - 1, 0)];
                Vector3 side = new Vector3(-dir.z, 0f, dir.x).normalized;
                Vector3 p = center[i] + side * lateralOffset;
                Vector3 pL = p - side * halfW, pR = p + side * halfW;
                v[i * 2] = new Vector3(pL.x, heightFn(pL.x, pL.z) + lift, pL.z);
                v[i * 2 + 1] = new Vector3(pR.x, heightFn(pR.x, pR.z) + lift, pR.z);
                uvs[i * 2] = new Vector2(0f, d * 0.14f);
                uvs[i * 2 + 1] = new Vector2(1f, d * 0.14f);
                if (i == center.Length - 1) continue;
                int k = i * 6, a = i * 2;
                t[k] = a; t[k + 1] = a + 1; t[k + 2] = a + 2;
                t[k + 3] = a + 1; t[k + 4] = a + 3; t[k + 5] = a + 2;
            }
            Mesh mesh = new Mesh { name = $"{theme.Prefix}_{name}" };
            mesh.vertices = v; mesh.uv = uvs; mesh.triangles = t; mesh.RecalculateNormals();
            mesh = SaveMesh(mesh, $"{theme.Prefix}_{name}");
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        public static void BuildChaikinStrip(Transform parent, StylizedTheme theme, string name,
            Vector3[] line, float width, Func<float, float, float> heightFn, Material mat)
        {
            var smooth = new List<Vector3>(line);
            for (int pass = 0; pass < 2; pass++)
            {
                if (smooth.Count < 3) break;
                var next = new List<Vector3>(smooth.Count * 2) { smooth[0] };
                for (int i = 0; i < smooth.Count - 1; i++)
                {
                    next.Add(Vector3.Lerp(smooth[i], smooth[i + 1], 0.25f));
                    next.Add(Vector3.Lerp(smooth[i], smooth[i + 1], 0.75f));
                }
                next.Add(smooth[smooth.Count - 1]);
                smooth = next;
            }
            var pts = new List<Vector3>();
            for (int i = 0; i < smooth.Count - 1; i++)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(smooth[i], smooth[i + 1]) / 2.5f));
                for (int j = 0; j < steps; j++)
                    pts.Add(Vector3.Lerp(smooth[i], smooth[i + 1], j / (float)steps));
            }
            pts.Add(smooth[smooth.Count - 1]);

            Vector3[] v = new Vector3[pts.Count * 2];
            Vector2[] uvs = new Vector2[pts.Count * 2];
            int[] t = new int[(pts.Count - 1) * 6];
            float d = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0) d += Vector3.Distance(pts[i - 1], pts[i]);
                Vector3 dir = pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)];
                Vector3 side = new Vector3(-dir.z, 0f, dir.x).normalized * width * 0.5f;
                Vector3 pL = pts[i] - side, pR = pts[i] + side;
                v[i * 2] = new Vector3(pL.x, heightFn(pL.x, pL.z) + 0.14f, pL.z);
                v[i * 2 + 1] = new Vector3(pR.x, heightFn(pR.x, pR.z) + 0.14f, pR.z);
                uvs[i * 2] = new Vector2(0f, d * 0.16f);
                uvs[i * 2 + 1] = new Vector2(1f, d * 0.16f);
                if (i == pts.Count - 1) continue;
                int k = i * 6, a = i * 2;
                t[k] = a; t[k + 1] = a + 1; t[k + 2] = a + 2;
                t[k + 3] = a + 1; t[k + 4] = a + 3; t[k + 5] = a + 2;
            }
            Mesh mesh = new Mesh { name = $"{theme.Prefix}_{name}" };
            mesh.vertices = v; mesh.uv = uvs; mesh.triangles = t; mesh.RecalculateNormals();
            mesh = SaveMesh(mesh, $"{theme.Prefix}_{name}");
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        public static void BuildContinuousUtilityLine(Transform parent, string prefix, Vector2[] positions,
            Func<float, float, float> heightFn, Material wood, Material steel,
            out Vector3[] leftInsulators, out Vector3[] rightInsulators)
        {
            leftInsulators = new Vector3[positions.Length];
            rightInsulators = new Vector3[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                float x = positions[i].x, z = positions[i].y;
                float gy = heightFn(x, z);
                Vector2 tangent = i == 0
                    ? positions[1] - positions[0]
                    : (i == positions.Length - 1 ? positions[i] - positions[i - 1] : positions[i + 1] - positions[i - 1]);
                float armYaw = Mathf.Atan2(tangent.x, tangent.y) * Mathf.Rad2Deg;
                Quaternion armRot = Quaternion.Euler(0f, armYaw, 0f);

                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = $"{prefix}_{i}";
                pole.transform.SetParent(parent, false);
                UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());
                pole.transform.position = new Vector3(x, gy + 3.3f, z);
                pole.transform.localScale = new Vector3(0.26f, 3.7f, 0.26f);
                pole.GetComponent<MeshRenderer>().sharedMaterial = wood;
                GameObjectUtility.SetStaticEditorFlags(pole, StaticEditorFlags.BatchingStatic);

                Vector3 armCenter = new Vector3(x, gy + 6.6f, z);
                DecorativeBox(parent, $"{prefix}_{i}_Arm", armCenter, armRot, new Vector3(2.1f, 0.16f, 0.16f), wood);

                Vector3 leftPos = armCenter + armRot * new Vector3(-0.85f, 0.14f, 0f);
                Vector3 rightPos = armCenter + armRot * new Vector3(0.85f, 0.14f, 0f);
                DecorativeBox(parent, $"{prefix}_{i}_InsL", leftPos, armRot, new Vector3(0.14f, 0.18f, 0.14f), steel);
                DecorativeBox(parent, $"{prefix}_{i}_InsR", rightPos, armRot, new Vector3(0.14f, 0.18f, 0.14f), steel);
                leftInsulators[i] = leftPos + Vector3.up * 0.08f;
                rightInsulators[i] = rightPos + Vector3.up * 0.08f;
            }
            for (int i = 0; i < positions.Length - 1; i++)
            {
                BuildSaggingCable(parent, $"{prefix}_CableL_{i}", leftInsulators[i], leftInsulators[i + 1], 0.95f, steel);
                BuildSaggingCable(parent, $"{prefix}_CableR_{i}", rightInsulators[i], rightInsulators[i + 1], 0.95f, steel);
            }
        }

        public static void BuildSaggingCable(Transform parent, string name, Vector3 a, Vector3 b, float sag, Material mat)
        {
            const int segs = 6;
            for (int s = 0; s < segs; s++)
            {
                float t0 = s / (float)segs;
                float t1 = (s + 1) / (float)segs;
                Vector3 p0 = Vector3.Lerp(a, b, t0) + Vector3.down * (sag * 4f * t0 * (1f - t0));
                Vector3 p1 = Vector3.Lerp(a, b, t1) + Vector3.down * (sag * 4f * t1 * (1f - t1));
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 dir = p1 - p0;
                float len = dir.magnitude;
                if (len < 0.01f) continue;
                GameObject seg = DecorativeBox(parent, $"{name}_{s}", mid, Quaternion.LookRotation(dir),
                    new Vector3(0.068f, 0.068f, len + 0.05f), mat);
                seg.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        public static void BuildDangerSignboard(Transform parent, string name, float x, float z, float yaw,
            Func<float, float, float> heightFn, Material steel, Material amber, Material crimson)
        {
            float gy = heightFn(x, z);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            DecorativeBox(parent, name + "_Post", new Vector3(x, gy + 0.85f, z), rot,
                new Vector3(0.10f, 1.80f, 0.10f), steel);
            Vector3 boardPos = new Vector3(x, gy + 1.55f, z);
            DecorativeBox(parent, name + "_Board", boardPos, rot,
                new Vector3(0.95f, 0.52f, 0.07f), crimson);
            DecorativeBox(parent, name + "_ChevronTop", boardPos + rot * new Vector3(0f, 0.12f, -0.045f), rot,
                new Vector3(0.76f, 0.10f, 0.03f), amber);
            DecorativeBox(parent, name + "_ChevronBot", boardPos + rot * new Vector3(0f, -0.12f, -0.045f), rot,
                new Vector3(0.76f, 0.10f, 0.03f), amber);
        }

        public static GameObject DecorativeBox(Transform parent, string name, Vector3 pos, Quaternion rot,
            Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            if (mat) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        public static GameObject BuildConcreteWall(Transform parent, string name, float cx, float cz,
            Vector3 scale, float yaw, Func<float, float, float> heightFn, Material coverMat,
            Material trimMat, Material steelMat, bool capFlushWithTop = true)
        {
            float centerH = heightFn(cx, cz);
            float minH = centerH;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float hx = scale.x * 0.5f, hz = scale.z * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 corner = rot * new Vector3(sx * hx, 0f, sz * hz);
                    minH = Mathf.Min(minH, heightFn(cx + corner.x, cz + corner.z));
                }
            float desiredTop = centerH + scale.y;
            float bottom = minH - 0.8f;
            float actualH = Mathf.Max(scale.y, desiredTop - bottom);

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(cx, bottom + actualH * 0.5f, cz), rot);
            go.transform.localScale = new Vector3(scale.x, actualH, scale.z);
            go.GetComponent<MeshRenderer>().sharedMaterial = coverMat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            // Coping cap
            float capH = 0.14f;
            float capCenterY = capFlushWithTop ? (desiredTop - capH * 0.5f + 0.002f) : (desiredTop + capH * 0.5f - 0.02f);
            DecorativeBox(parent, name + "_CopingCap", new Vector3(cx, capCenterY, cz), rot,
                new Vector3(scale.x + 0.14f, capH, scale.z + 0.16f), trimMat);

            // Foundation skirt
            float skirtH = 0.34f;
            DecorativeBox(parent, name + "_BaseSkirt", new Vector3(cx, centerH + skirtH * 0.5f - 0.14f, cz), rot,
                new Vector3(scale.x + 0.18f, skirtH, scale.z + 0.18f), trimMat);

            // Pilasters
            int count = Mathf.Max(2, Mathf.FloorToInt(scale.x / 5f) + 1);
            float pilasterH = Mathf.Max(0.45f, (desiredTop - 0.08f) - (centerH - 0.25f));
            float pilasterY = (centerH - 0.25f) + pilasterH * 0.5f;
            float span = Mathf.Max(0f, scale.x - 0.8f);
            for (int i = 0; i < count; i++)
            {
                float lx = count == 1 ? 0f : Mathf.Lerp(-span * 0.5f, span * 0.5f, i / (float)(count - 1));
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 wp = new Vector3(cx, pilasterY, cz) + rot * new Vector3(lx, 0f, side * (scale.z * 0.5f + 0.12f));
                    DecorativeBox(parent, $"{name}_Pilaster_{i}_{(side < 0 ? "S" : "N")}", wp, rot,
                        new Vector3(0.36f, pilasterH, 0.24f), trimMat);
                }
            }
            if (scale.x >= 3.5f && steelMat)
            {
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    Vector3 edge = new Vector3(cx, pilasterY, cz) + rot * new Vector3(sx * (scale.x * 0.5f + 0.01f), 0f, -scale.z * 0.5f - 0.01f);
                    DecorativeBox(parent, $"{name}_SteelTrim_{(sx < 0 ? "W" : "E")}", edge, rot,
                        new Vector3(0.08f, Mathf.Max(0.4f, pilasterH - 0.1f), 0.08f), steelMat);
                }
            }
            return go;
        }

        public static GameObject BuildPropFoundation(Transform parent, string name, float x, float z, float yaw,
            float width, float depth, Func<float, float, float> heightFn, Material mat, float padLift = 0.08f)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float centerH = heightFn(x, z);
            float minH = centerH;
            float hx = width * 0.5f, hz = depth * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 corner = rot * new Vector3(sx * hx, 0f, sz * hz);
                    minH = Mathf.Min(minH, heightFn(x + corner.x, z + corner.z));
                }
            float topY = centerH + padLift;
            float bottomY = minH - 0.85f;
            float height = Mathf.Max(0.4f, topY - bottomY);
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.name = name;
            pad.transform.SetParent(parent, false);
            pad.transform.SetPositionAndRotation(new Vector3(x, bottomY + height * 0.5f, z), rot);
            pad.transform.localScale = new Vector3(width, height, depth);
            if (mat) pad.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(pad, StaticEditorFlags.BatchingStatic);
            return pad;
        }

        public static void AddCampLantern(Transform parent, StylizedTheme theme, string name,
            float x, float z, float heightOffset, float range, float intensity, Color color,
            Func<float, float, float> heightFn, Material steelMat, Material bulbMat)
        {
            float groundY = heightFn(x, z);
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, groundY + heightOffset, z);

            float poleH = heightOffset + 0.15f;
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.name = name + "_Pole";
            pole.transform.SetParent(go.transform, false);
            pole.transform.localPosition = new Vector3(0f, -poleH * 0.5f + 0.04f, 0f);
            pole.transform.localScale = new Vector3(0.14f, poleH * 0.5f, 0.14f);
            if (steelMat) pole.GetComponent<MeshRenderer>().sharedMaterial = steelMat;
            GameObjectUtility.SetStaticEditorFlags(pole, StaticEditorFlags.BatchingStatic);

            GameObject hood = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(hood.GetComponent<Collider>());
            hood.name = name + "_Hood";
            hood.transform.SetParent(go.transform, false);
            hood.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            hood.transform.localScale = new Vector3(0.34f, 0.10f, 0.34f);
            if (steelMat) hood.GetComponent<MeshRenderer>().sharedMaterial = steelMat;
            GameObjectUtility.SetStaticEditorFlags(hood, StaticEditorFlags.BatchingStatic);

            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(bulb.GetComponent<Collider>());
            bulb.name = name + "_Bulb";
            bulb.transform.SetParent(go.transform, false);
            bulb.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            bulb.transform.localScale = Vector3.one * 0.11f;
            MeshRenderer mr = bulb.GetComponent<MeshRenderer>();
            mr.sharedMaterial = bulbMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
        }

        public static GameObject PlaceGroundedProp(Transform parent, string name, string path,
            float x, float z, float yaw, Func<float, float, float> heightFn,
            bool solid = false, float uniformScale = 1f, float sink = -0.02f)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new InvalidOperationException("Missing prefab: " + path);
            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            obj.name = name;
            if (!Mathf.Approximately(uniformScale, 1f))
                obj.transform.localScale = Vector3.Scale(obj.transform.localScale, Vector3.one * uniformScale);
            obj.transform.SetPositionAndRotation(new Vector3(x, heightFn(x, z), z), Quaternion.Euler(0f, yaw, 0f));
            foreach (Collider col in obj.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);
            SnapObjectBottomToGround(obj, heightFn, sink);
            if (solid) FitBoxCollider(obj);
            GameObjectUtility.SetStaticEditorFlags(obj, StaticEditorFlags.BatchingStatic);
            return obj;
        }

        public static void SnapObjectBottomToGround(GameObject obj, Func<float, float, float> heightFn, float sinkOffset = -0.02f)
        {
            if (!obj) return;
            Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            float groundY = heightFn(bounds.center.x, bounds.center.z);
            obj.transform.position += Vector3.up * ((groundY + sinkOffset) - bounds.min.y);
        }

        public static GameObject PlaceGroundedRock(Transform parent, StylizedTheme theme, string name, string path,
            float x, float z, float yaw, float tiltDeg, Vector3 nonUniformScale,
            Func<float, float, float> heightFn, bool solid = true)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new InvalidOperationException("Missing rock prefab: " + path);
            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            obj.name = name;
            obj.transform.localScale = Vector3.Scale(obj.transform.localScale, nonUniformScale);
            obj.transform.SetPositionAndRotation(new Vector3(x, heightFn(x, z) - 0.35f, z),
                Quaternion.Euler(tiltDeg, yaw, tiltDeg * 0.55f));
            Renderer r = obj.GetComponentInChildren<Renderer>();
            if (r)
            {
                Bounds b = r.bounds;
                float minG = Mathf.Min(
                    Mathf.Min(heightFn(b.min.x, b.min.z), heightFn(b.max.x, b.min.z)),
                    Mathf.Min(heightFn(b.min.x, b.max.z), heightFn(b.max.x, b.max.z)));
                float desiredBottom = minG - 0.60f;
                if (b.min.y > desiredBottom)
                    obj.transform.position -= Vector3.up * (b.min.y - desiredBottom);
            }
            foreach (Collider col in obj.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);
            ApplyRockMaterial(obj, theme, Mathf.Abs(Mathf.RoundToInt(x * 3f + z * 5f)) % 3);
            if (solid) FitBoxCollider(obj);
            GameObjectUtility.SetStaticEditorFlags(obj, StaticEditorFlags.BatchingStatic);
            return obj;
        }

        public static void PlaceDesertCluster(Transform parent, StylizedTheme theme, int idx, float x, float z,
            Func<float, float, float> heightFn)
        {
            float baseYaw = idx * 47f;
            GameObject main = PlaceGroundedProp(parent, $"DesertCluster_{idx}_Main", GenericRock, x, z, baseYaw,
                heightFn, false, 0.72f + (idx % 3) * 0.14f, -0.22f);
            ApplyRockMaterial(main, theme, idx % 3);

            GameObject subA = PlaceGroundedProp(parent, $"DesertCluster_{idx}_ScreeA", RiverRockPile,
                x + 1.45f, z - 0.85f, baseYaw + 65f, heightFn, false, 0.42f, -0.10f);
            ApplyRockMaterial(subA, theme, (idx + 1) % 3);

            GameObject subB = PlaceGroundedProp(parent, $"DesertCluster_{idx}_ScreeB", GenericRock,
                x - 1.35f, z + 0.95f, baseYaw - 42f, heightFn, false, 0.36f, -0.14f);
            ApplyRockMaterial(subB, theme, (idx + 2) % 3);

            GameObject tuftA = PlaceGroundedProp(parent, $"DesertCluster_{idx}_TuftA", idx % 2 == 0 ? Grass03 : Grass08,
                x + 0.95f, z + 1.15f, baseYaw + 20f, heightFn, false, 0.85f, -0.02f);
            ApplyFoliageMaterial(tuftA, theme, "grass");

            GameObject tuftB = PlaceGroundedProp(parent, $"DesertCluster_{idx}_TuftB", idx % 3 == 0 ? DeadShrub : Grass08,
                x - 1.05f, z - 1.05f, baseYaw - 55f, heightFn, false, 0.78f, -0.02f);
            ApplyFoliageMaterial(tuftB, theme, idx % 3 == 0 ? "wood" : "grass");
        }

        public static void PlaceDeadPine(Transform parent, StylizedTheme theme, string name, float x, float z,
            float yaw, float scale, Func<float, float, float> heightFn)
        {
            GameObject tree = PlaceGroundedProp(parent, name, DeadPine, x, z, yaw, heightFn, false, scale, -0.35f);
            ApplyFoliageMaterial(tree, theme, "wood");
            CapsuleCollider trunk = tree.AddComponent<CapsuleCollider>();
            trunk.center = new Vector3(0f, 2.4f, 0f);
            trunk.radius = 0.28f;
            trunk.height = 4.8f;
        }

        public static void ApplyRockMaterial(GameObject obj, StylizedTheme theme, int variant)
        {
            if (!obj) return;
            Material mat = (variant % 3) switch
            {
                1 => FlatMat(theme, "StylizedRockWarm", theme.RockWarm, 0.08f),
                2 => FlatMat(theme, "StylizedRockDark", theme.RockDark, 0.08f),
                _ => FlatMat(theme, "StylizedRock", theme.RockA, 0.08f),
            };
            foreach (MeshRenderer mr in obj.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                mr.sharedMaterials = mats;
            }
        }

        public static void ApplyFoliageMaterial(GameObject obj, StylizedTheme theme, string kind)
        {
            if (!obj) return;
            Material mat = kind switch
            {
                "sage" => FlatMat(theme, "StylizedDesertSage", theme.DesertSage, 0.08f),
                "grass" => FlatMat(theme, "StylizedDryGrass", theme.DryGrass, 0.06f),
                _ => FlatMat(theme, "StylizedDeadWood", theme.DeadWood, 0.06f),
            };
            foreach (MeshRenderer mr in obj.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                mr.sharedMaterials = mats;
            }
        }

        public static GameObject BuildWatchtower(Transform parent, StylizedTheme theme, string name, string key,
            float x, float z, float yaw, Func<float, float, float> heightFn,
            bool addSearchlight, float range, float spotAngle, float intensity,
            float traverseSpeed, float endDwell, float startPhase, Vector2[] scanXZ,
            bool addSentry, Vector3 sentryLocalFace)
        {
            GameObject tower = PlaceGroundedProp(parent, name, Tower003, x, z, yaw, heightFn, false, 1f, 0.0f);
            float baseH = heightFn(x, z);
            float minH = Mathf.Min(
                Mathf.Min(heightFn(x - 2.6f, z - 2.6f), heightFn(x + 2.6f, z - 2.6f)),
                Mathf.Min(heightFn(x - 2.6f, z + 2.6f), heightFn(x + 2.6f, z + 2.6f)));
            float plinthH = Mathf.Max(0.8f, (baseH - minH) + 0.65f);

            GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plinth.name = name + "_Foundation";
            plinth.transform.SetParent(parent, false);
            plinth.transform.position = new Vector3(x, baseH - plinthH * 0.5f + 0.05f, z);
            plinth.transform.localScale = new Vector3(5.2f, plinthH, 5.2f);
            plinth.GetComponent<MeshRenderer>().sharedMaterial = FlatMat(theme, "Cover", theme.CoverColor, 0.12f);
            GameObjectUtility.SetStaticEditorFlags(plinth, StaticEditorFlags.BatchingStatic);

            BoxCollider core = tower.AddComponent<BoxCollider>();
            core.center = new Vector3(0f, 1.8f, 0f);
            core.size = new Vector3(2.8f, 3.6f, 2.8f);

            Material coverMat = FlatMat(theme, "Cover", theme.CoverColor, 0.12f);
            Material steelMat = FlatMat(theme, "DarkSteel", theme.DarkSteel, 0.38f, 0.62f);

            // Blinking red aviation beacon perched cleanly on tower roof (or searchlight mast when present)
            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.name = "Tower_AviationBeacon_" + key;
            beacon.transform.SetParent(tower.transform, false);
            beacon.transform.localPosition = new Vector3(0f, addSearchlight ? 13.78f : 12.62f, addSearchlight ? -0.05f : 0f);
            beacon.transform.localScale = Vector3.one * 0.24f;
            if (!addSearchlight)
            {
                GameObject bm = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                UnityEngine.Object.DestroyImmediate(bm.GetComponent<Collider>());
                bm.name = "Tower_BeaconMast_" + key;
                bm.transform.SetParent(tower.transform, false);
                bm.transform.localPosition = new Vector3(0f, 12.30f, 0f);
                bm.transform.localScale = new Vector3(0.10f, 0.30f, 0.10f);
                bm.GetComponent<MeshRenderer>().sharedMaterial = steelMat;
            }
            MeshRenderer beaconMr = beacon.GetComponent<MeshRenderer>();
            beaconMr.sharedMaterial = UnlitMat(theme, "TowerBeacon", new Color(2.4f, 0.18f, 0.12f, 1f));
            beaconMr.shadowCastingMode = ShadowCastingMode.Off;
            beaconMr.receiveShadows = false;
            beacon.AddComponent<BlinkingBeaconVisual>().Configure(startPhase * 0.25f);

            if (!addSearchlight) return tower;

            GameObject pivot = new GameObject("Tower_SearchlightPivot_" + key);
            pivot.transform.SetParent(tower.transform, false);
            pivot.transform.position = tower.transform.position + Vector3.up * 13.35f;
            pivot.transform.rotation = Quaternion.identity;

            GameObject lightGo = new GameObject("Tower_Searchlight_" + key, typeof(Light));
            lightGo.transform.SetParent(pivot.transform, false);
            Light spot = lightGo.GetComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = range;
            spot.spotAngle = spotAngle;
            spot.innerSpotAngle = 4.5f;
            spot.intensity = intensity;
            spot.color = new Color(1f, 0.94f, 0.80f);
            spot.shadows = LightShadows.Hard;
            spot.renderMode = LightRenderMode.Auto;
            spot.shadowStrength = 0.92f;
            spot.shadowBias = 0.06f;
            spot.shadowNormalBias = 0.35f;
            spot.shadowNearPlane = 0.6f;

            GameObject targetRoot = new GameObject("SearchlightScanTargets_" + key);
            targetRoot.transform.SetParent(parent, false);
            Transform[] targets = new Transform[scanXZ.Length];
            for (int i = 0; i < scanXZ.Length; i++)
            {
                GameObject tGo = new GameObject($"Scan_{key}_{i + 1}");
                tGo.transform.SetParent(targetRoot.transform, false);
                tGo.transform.position = new Vector3(scanXZ[i].x, heightFn(scanXZ[i].x, scanXZ[i].y) + 0.1f, scanXZ[i].y);
                targets[i] = tGo.transform;
            }

            GameObject beam = new GameObject("Tower_SearchlightBeam_" + key, typeof(MeshFilter), typeof(MeshRenderer));
            beam.transform.SetParent(spot.transform, false);
            beam.GetComponent<MeshFilter>().sharedMesh = BuildConeMesh($"{theme.Prefix}_SearchlightBeam_{key}", range, spotAngle);
            MeshRenderer bmr = beam.GetComponent<MeshRenderer>();
            bmr.sharedMaterial = SearchlightBeamMat(theme);
            bmr.shadowCastingMode = ShadowCastingMode.Off;
            bmr.receiveShadows = false;
            bmr.lightProbeUsage = LightProbeUsage.Off;
            bmr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            GameObject mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(mast.GetComponent<Collider>());
            mast.name = "Tower_SearchlightMast_" + key;
            mast.transform.SetParent(tower.transform, false);
            mast.transform.position = tower.transform.position + Vector3.up * 12.75f;
            mast.transform.localScale = new Vector3(0.22f, 0.65f, 0.22f);
            mast.GetComponent<MeshRenderer>().sharedMaterial = coverMat;

            GameObject housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(housing.GetComponent<Collider>());
            housing.name = "Tower_SearchlightHousing_" + key;
            housing.transform.SetParent(spot.transform, false);
            housing.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            housing.transform.localScale = new Vector3(0.75f, 0.62f, 0.72f);
            housing.GetComponent<MeshRenderer>().sharedMaterial = coverMat;

            GameObject lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(lens.GetComponent<Collider>());
            lens.name = "Tower_SearchlightLens_" + key;
            lens.transform.SetParent(spot.transform, false);
            lens.transform.localPosition = new Vector3(0f, 0f, 0.34f);
            lens.transform.localScale = new Vector3(0.54f, 0.54f, 0.18f);
            MeshRenderer lmr = lens.GetComponent<MeshRenderer>();
            lmr.sharedMaterial = UnlitMat(theme, "SearchlightLens", new Color(2.4f, 2.1f, 1.5f, 1f));
            lmr.shadowCastingMode = ShadowCastingMode.Off;
            lmr.receiveShadows = false;

            TowerSearchlight sweep = pivot.AddComponent<TowerSearchlight>();
            sweep.Configure(spot, targets, traverseSpeed, endDwell, startPhase, bmr);

            if (addSentry)
                BuildWatchtowerSentry(tower.transform, sweep, key, sentryLocalFace, steelMat);

            return tower;
        }

        private static void BuildWatchtowerSentry(Transform tower, TowerSearchlight searchlight, string key,
            Vector3 localFace, Material steel)
        {
            Vector3 outward = (tower.rotation * localFace).normalized;
            Vector3 pos = tower.position + Vector3.up * 8.90f + outward * 1.70f;

            GameObject go = new GameObject("Tower_Sentry_" + key);
            go.transform.SetParent(tower, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(outward, Vector3.up));

            CapsuleCollider col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.90f, 0f);
            col.radius = 0.34f;
            col.height = 1.80f;

            GameObject visual = new GameObject("VisualRoot");
            visual.transform.SetParent(go.transform, false);

            Material uniform = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Enemy_Uniform.mat");
            Material vest = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Enemy_Vest.mat");
            Material helmet = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Enemy_Helmet.mat");

            AddPart(visual.transform, "Leg_L", new Vector3(-0.12f, 0.42f, 0f), new Vector3(0.16f, 0.84f, 0.18f), uniform);
            AddPart(visual.transform, "Leg_R", new Vector3(0.12f, 0.42f, 0f), new Vector3(0.16f, 0.84f, 0.18f), uniform);
            AddPart(visual.transform, "Torso", new Vector3(0f, 1.08f, 0f), new Vector3(0.46f, 0.56f, 0.28f), uniform);
            AddPart(visual.transform, "Vest", new Vector3(0f, 1.10f, 0f), new Vector3(0.50f, 0.42f, 0.32f), vest);
            AddPart(visual.transform, "Shoulder_L", new Vector3(-0.30f, 1.28f, 0f), new Vector3(0.16f, 0.14f, 0.22f), vest);
            AddPart(visual.transform, "Shoulder_R", new Vector3(0.30f, 1.28f, 0f), new Vector3(0.16f, 0.14f, 0.22f), vest);
            AddPart(visual.transform, "Head", new Vector3(0f, 1.44f, 0f), new Vector3(0.24f, 0.24f, 0.24f), uniform);
            AddPart(visual.transform, "Helmet", new Vector3(0f, 1.54f, -0.01f), new Vector3(0.31f, 0.18f, 0.32f), helmet);
            AddPart(visual.transform, "HelmetBrim", new Vector3(0f, 1.50f, 0.13f), new Vector3(0.25f, 0.04f, 0.10f), helmet);
            AddPart(visual.transform, "Rifle", new Vector3(0.22f, 1.16f, 0.36f), new Vector3(0.08f, 0.12f, 0.72f), steel);

            WatchtowerSentry sentry = go.AddComponent<WatchtowerSentry>();
            sentry.Configure(searchlight, visual.transform);
            EditorUtility.SetDirty(go);
        }

        private static void AddPart(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (mat) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        public static void BuildVehicleHeadlights(ConvoyVehicle vehicle, StylizedTheme theme, float spotIntensity = 42f)
        {
            if (!vehicle) return;
            Transform existing = vehicle.transform.Find("Hummer_Headlights");
            if (existing) UnityEngine.Object.DestroyImmediate(existing.gameObject);

            Bounds localBounds = default;
            bool hasBounds = false;
            foreach (MeshFilter mf in vehicle.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf || !mf.sharedMesh) continue;
                Bounds mb = mf.sharedMesh.bounds;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(sx, sy, sz));
                            Vector3 lp = vehicle.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                            if (!hasBounds) { localBounds = new Bounds(lp, Vector3.zero); hasBounds = true; }
                            else localBounds.Encapsulate(lp);
                        }
            }
            if (!hasBounds)
                localBounds = new Bounds(new Vector3(0f, 0.95f, 0f), new Vector3(2.1f, 1.9f, 4.5f));

            GameObject root = new GameObject("Hummer_Headlights");
            root.transform.SetParent(vehicle.transform, false);

            Material lensMat = UnlitMat(theme, "HeadlightLens", new Color(2.8f, 2.5f, 1.9f, 1f));
            Material tailMat = UnlitMat(theme, "TaillightLens", new Color(2.1f, 0.18f, 0.12f, 1f));
            Material beamMat = SearchlightBeamMat(theme, "HeadlightBeam", new Color(1f, 0.93f, 0.78f, 0.22f), 1.08f);
            Mesh beamMesh = BuildConeMesh($"{theme.Prefix}_HeadlightBeam", 24f, 26f);

            float halfX = Mathf.Clamp(localBounds.extents.x * 0.64f, 0.55f, 0.95f);
            float lampY = localBounds.min.y + localBounds.size.y * 0.46f;
            float frontZ = localBounds.max.z - 0.06f;
            float rearZ = localBounds.min.z + 0.05f;

            for (int side = -1; side <= 1; side += 2)
            {
                string label = side < 0 ? "L" : "R";
                GameObject lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(lens.GetComponent<Collider>());
                lens.name = "Headlight_Lens_" + label;
                lens.transform.SetParent(root.transform, false);
                lens.transform.localPosition = new Vector3(side * halfX, lampY, frontZ);
                lens.transform.localScale = new Vector3(0.22f, 0.16f, 0.10f);
                MeshRenderer lr = lens.GetComponent<MeshRenderer>();
                lr.sharedMaterial = lensMat; lr.shadowCastingMode = ShadowCastingMode.Off; lr.receiveShadows = false;

                GameObject beam = new GameObject("Headlight_Beam_" + label, typeof(MeshFilter), typeof(MeshRenderer));
                beam.transform.SetParent(root.transform, false);
                beam.transform.localPosition = new Vector3(side * halfX, lampY, frontZ);
                beam.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
                beam.GetComponent<MeshFilter>().sharedMesh = beamMesh;
                MeshRenderer br = beam.GetComponent<MeshRenderer>();
                br.sharedMaterial = beamMat; br.shadowCastingMode = ShadowCastingMode.Off; br.receiveShadows = false;
                br.lightProbeUsage = LightProbeUsage.Off; br.reflectionProbeUsage = ReflectionProbeUsage.Off;

                GameObject tail = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(tail.GetComponent<Collider>());
                tail.name = "Taillight_Lens_" + label;
                tail.transform.SetParent(root.transform, false);
                tail.transform.localPosition = new Vector3(side * halfX, lampY, rearZ);
                tail.transform.localScale = new Vector3(0.18f, 0.12f, 0.08f);
                MeshRenderer tr = tail.GetComponent<MeshRenderer>();
                tr.sharedMaterial = tailMat; tr.shadowCastingMode = ShadowCastingMode.Off; tr.receiveShadows = false;
            }

            if (spotIntensity > 0.1f)
            {
                GameObject spotGo = new GameObject("Hummer_HeadlightSpot", typeof(Light));
                spotGo.transform.SetParent(root.transform, false);
                spotGo.transform.localPosition = new Vector3(0f, lampY + 0.08f, frontZ + 0.05f);
                spotGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                Light spot = spotGo.GetComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = 38f;
                spot.spotAngle = 54f;
                spot.innerSpotAngle = 22f;
                spot.intensity = spotIntensity;
                spot.color = new Color(1f, 0.92f, 0.76f);
                spot.shadows = LightShadows.None;
                spot.renderMode = LightRenderMode.Auto;
            }
            EditorUtility.SetDirty(vehicle.gameObject);
        }

        public static Mesh BuildConeMesh(string meshName, float range, float spotAngle)
        {
            const int sides = 24, rings = 8;
            float startZ = 0.35f;
            float startRadius = Mathf.Tan(spotAngle * 0.5f * Mathf.Deg2Rad) * startZ;
            Mesh mesh = new Mesh { name = meshName };
            Vector3[] verts = new Vector3[(rings + 1) * (sides + 1)];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[rings * sides * 6];
            int vi = 0;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float z = Mathf.Lerp(startZ, range, t);
                float rad = Mathf.Lerp(startRadius, Mathf.Tan(spotAngle * 0.5f * Mathf.Deg2Rad) * range, t);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    verts[vi] = new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, z);
                    uvs[vi] = new Vector2(s / (float)sides, t);
                    vi++;
                }
            }
            int ti = 0;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = r * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return SaveMesh(mesh, meshName);
        }

        public static void BuildPerimeterBounds(Transform parent, float minX, float maxX, float minZ, float maxZ, float height = 24f)
        {
            GameObject walls = new GameObject("Perimeter_Bounds");
            walls.transform.SetParent(parent, false);
            float cx = (minX + maxX) * 0.5f;
            float cz = (minZ + maxZ) * 0.5f;
            float sx = maxX - minX;
            float sz = maxZ - minZ;
            AddInvisibleWall(walls.transform, "Bound_West", new Vector3(minX, height * 0.35f, cz), new Vector3(2f, height, sz));
            AddInvisibleWall(walls.transform, "Bound_East", new Vector3(maxX, height * 0.35f, cz), new Vector3(2f, height, sz));
            AddInvisibleWall(walls.transform, "Bound_South", new Vector3(cx, height * 0.35f, minZ), new Vector3(sx, height, 2f));
            AddInvisibleWall(walls.transform, "Bound_North", new Vector3(cx, height * 0.35f, maxZ), new Vector3(sx, height, 2f));
        }

        private static void AddInvisibleWall(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name, typeof(BoxCollider));
            // Layer 2 (Ignore Raycast): blocks CharacterController movement without intercepting gunfire or RPG rockets
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.GetComponent<BoxCollider>().size = size;
        }

        public static void FitBoxCollider(GameObject root)
        {
            Bounds local = new Bounds(Vector3.zero, Vector3.zero);
            bool found = false;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                Bounds mb = mf.sharedMesh.bounds;
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                        {
                            Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3(x, y, z));
                            Vector3 p = root.transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                            if (!found) { local = new Bounds(p, Vector3.zero); found = true; }
                            else local.Encapsulate(p);
                        }
            }
            if (!found) return;
            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = local.center;
            bc.size = local.size;
        }

        public static bool HasMaterialIssues(GameObject root)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (!m || !m.shader || m.shader.name == "Hidden/InternalErrorShader")
                        return true;
                }
            }
            return false;
        }

        // ── V2 Architectural Landmark & Canyon Kit (Shared for Level 1 V2 → Levels 2-8) ──

        private static GameObject AddKitBox(Transform parent, string name, Vector3 localPos, Vector3 size,
            Material mat, bool solid = false, Quaternion? localRot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = size;
            if (!solid)
            {
                Collider c = go.GetComponent<Collider>();
                if (c) UnityEngine.Object.DestroyImmediate(c);
            }
            if (mat) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static GameObject AddKitCyl(Transform parent, string name, Vector3 localPos, Vector3 scale,
            Material mat, bool solid = false, Quaternion? localRot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = scale;
            if (!solid)
            {
                Collider c = go.GetComponent<Collider>();
                if (c) UnityEngine.Object.DestroyImmediate(c);
            }
            if (mat) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        public static GameObject PlaceStylizedCliff(Transform parent, string name, int variant1To7,
            float x, float z, float yaw, Vector3 scale, float ySink, Func<float, float, float> heightFn,
            Material rockMat, bool solid = false)
        {
            // Pure procedural watertight faceted desert mesa/cliff (replaces hollow ThirdParty Cliff prefabs).
            int seed = Mathf.Abs(variant1To7 * 97 + Mathf.RoundToInt(x * 13f + z * 7f));
            float gy = heightFn(x, z);
            Mesh mesh = BuildFacetedMesaMesh($"V2_MesaCliff_{variant1To7}", variant1To7, seed);

            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(x, gy - ySink, z), Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = new Vector3(
                Mathf.Max(0.4f, scale.x),
                Mathf.Max(0.4f, scale.y),
                Mathf.Max(0.4f, scale.z));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (rockMat) mr.sharedMaterial = rockMat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            if (solid)
                FitBoxCollider(go);

            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static Mesh BuildFacetedMesaMesh(string meshName, int variant, int seed)
        {
            // Stepped 3-tier closed desert cliff/mesa: deep skirt (y=-6) -> shoulder (0.55h) -> jagged crown (h)
            const int sides = 9;
            float rx = 6.8f + (variant % 3) * 1.4f;
            float rz = 5.2f + ((variant + 1) % 3) * 1.1f;
            float totalH = 7.8f + (variant % 4) * 1.35f;
            float phase = (seed % 360) * Mathf.Deg2Rad;

            Vector3[] bot = new Vector3[sides];
            Vector3[] mid = new Vector3[sides];
            Vector3[] top = new Vector3[sides];
            Vector3 topCenter = new Vector3(0f, totalH * 1.06f, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float jag = 1f + 0.22f * Mathf.Sin(a * 3f + phase) + 0.12f * Mathf.Cos(a * 5f - phase * 0.7f);
                float midJag = jag * (0.86f + 0.08f * Mathf.Sin(a * 2f + phase * 1.4f));
                float topJag = jag * (0.64f + 0.12f * Mathf.Cos(a * 3f + phase));
                float hMod = 0.88f + 0.18f * Mathf.Sin(a * 2f + phase * 0.6f);
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);

                bot[i] = new Vector3(ca * rx * jag * 1.18f, -6.0f, sa * rz * jag * 1.18f);
                mid[i] = new Vector3(ca * rx * midJag, totalH * 0.56f * hMod, sa * rz * midJag);
                top[i] = new Vector3(ca * rx * topJag, totalH * hMod, sa * rz * topJag);
            }

            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();

            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int s = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(new Vector2(a.x * 0.1f, a.y * 0.1f));
                uvs.Add(new Vector2(b.x * 0.1f, b.y * 0.1f));
                uvs.Add(new Vector2(c.x * 0.1f, c.y * 0.1f));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                // Outward-facing left-handed Unity winding
                AddTri(bot[i], mid[i], bot[next]);
                AddTri(mid[i], mid[next], bot[next]);
                AddTri(mid[i], top[i], mid[next]);
                AddTri(top[i], top[next], mid[next]);
                AddTri(top[i], topCenter, top[next]);
            }

            Mesh mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return SaveMesh(mesh, meshName);
        }

        public static GameObject BuildCheckpointGantry(Transform parent, string name,
            float x, float z, float yaw, float roadWidth, float clearanceHeight,
            Func<float, float, float> heightFn,
            Material concreteMat, Material steelMat, Material amberMat, Material crimsonMat, Material bulbMat)
        {
            float gy = heightFn(x, z);
            float halfSpan = roadWidth * 0.5f + 1.4f;
            float topY = Mathf.Max(6.2f, clearanceHeight);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                float sx = side * halfSpan;
                AddKitBox(root.transform, $"Pedestal_{tag}", new Vector3(sx, 0.55f, 0f), new Vector3(1.25f, 1.50f, 1.35f), concreteMat, true);
                AddKitBox(root.transform, $"Col_{tag}", new Vector3(sx, topY * 0.5f + 0.35f, 0f), new Vector3(0.46f, topY + 0.7f, 0.46f), steelMat, true);
                AddKitBox(root.transform, $"Brace_{tag}", new Vector3(sx - side * 0.55f, topY - 0.55f, 0f),
                    new Vector3(1.4f, 0.22f, 0.24f), steelMat, false, Quaternion.Euler(0f, 0f, side * 42f));
                AddKitBox(root.transform, $"WarnBand_{tag}", new Vector3(sx, 1.85f, 0f), new Vector3(0.50f, 0.32f, 0.50f), amberMat, false);
            }

            float beamLen = halfSpan * 2f + 0.9f;
            AddKitBox(root.transform, "UpperBeam_Bot", new Vector3(0f, topY, 0f), new Vector3(beamLen, 0.34f, 0.65f), steelMat, false);
            AddKitBox(root.transform, "UpperBeam_Top", new Vector3(0f, topY + 0.85f, 0f), new Vector3(beamLen, 0.28f, 0.65f), steelMat, false);
            int struts = Mathf.Max(4, Mathf.RoundToInt(beamLen / 1.8f));
            for (int i = 0; i <= struts; i++)
            {
                float lx = Mathf.Lerp(-halfSpan, halfSpan, i / (float)struts);
                AddKitBox(root.transform, $"Strut_{i}", new Vector3(lx, topY + 0.42f, 0f), new Vector3(0.16f, 0.82f, 0.52f), steelMat, false);
            }
            // Hazard chevron fascia on both faces of the gantry
            AddKitBox(root.transform, "Fascia_Front", new Vector3(0f, topY + 0.38f, -0.36f), new Vector3(beamLen - 2.0f, 0.48f, 0.08f), crimsonMat, false);
            AddKitBox(root.transform, "Fascia_Back", new Vector3(0f, topY + 0.38f, 0.36f), new Vector3(beamLen - 2.0f, 0.48f, 0.08f), crimsonMat, false);
            for (int k = -2; k <= 2; k++)
            {
                AddKitBox(root.transform, $"StripeF_{k}", new Vector3(k * 1.6f, topY + 0.38f, -0.41f), new Vector3(0.75f, 0.26f, 0.04f), amberMat, false);
                AddKitBox(root.transform, $"StripeB_{k}", new Vector3(k * 1.6f, topY + 0.38f, 0.41f), new Vector3(0.75f, 0.26f, 0.04f), amberMat, false);
            }
            // Overhead warm checkpoint light (shadowless for mobile budget)
            GameObject bulb = AddKitBox(root.transform, "LampFixture", new Vector3(0f, topY - 0.18f, 0f), new Vector3(0.9f, 0.12f, 0.28f), bulbMat, false);
            bulb.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            GameObject ltGo = new GameObject("GantryLight", typeof(Light));
            ltGo.transform.SetParent(root.transform, false);
            ltGo.transform.localPosition = new Vector3(0f, topY - 0.35f, 0f);
            Light lt = ltGo.GetComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1f, 0.80f, 0.45f);
            lt.range = 16f;
            lt.intensity = 5.5f;
            lt.shadows = LightShadows.None;
            return root;
        }

        public static GameObject BuildFuelTankBattery(Transform parent, string name,
            float x, float z, float yaw, int tankCount,
            Func<float, float, float> heightFn,
            Material concreteMat, Material steelMat, Material tankMat, Material crimsonMat)
        {
            int count = Mathf.Clamp(tankCount, 1, 4);
            float gy = heightFn(x, z);
            float padW = count * 2.5f + 2.0f;
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            AddKitBox(root.transform, "FuelPad", new Vector3(0f, -1.10f, 0f), new Vector3(padW, 3.00f, 6.2f), concreteMat, true);
            for (int i = 0; i < count; i++)
            {
                float lx = (i - (count - 1) * 0.5f) * 2.45f;
                AddKitBox(root.transform, $"SaddleF_{i}", new Vector3(lx, 0.85f, 1.3f), new Vector3(1.1f, 0.95f, 0.28f), steelMat, false);
                AddKitBox(root.transform, $"SaddleB_{i}", new Vector3(lx, 0.85f, -1.3f), new Vector3(1.1f, 0.95f, 0.28f), steelMat, false);
                AddKitCyl(root.transform, $"Tank_{i}", new Vector3(lx, 1.85f, 0f), new Vector3(1.85f, 2.25f, 1.85f),
                    tankMat, true, Quaternion.Euler(90f, 0f, 0f));
                AddKitCyl(root.transform, $"Band_{i}", new Vector3(lx, 1.85f, 0f), new Vector3(1.90f, 0.24f, 1.90f),
                    crimsonMat, false, Quaternion.Euler(90f, 0f, 0f));
            }
            // Shared manifold pipe connecting all tanks
            AddKitCyl(root.transform, "ManifoldPipe", new Vector3(0f, 1.45f, -2.25f), new Vector3(0.22f, padW * 0.42f, 0.22f),
                steelMat, false, Quaternion.Euler(0f, 0f, 90f));
            AddKitBox(root.transform, "Curb_N", new Vector3(0f, 0.52f, 2.95f), new Vector3(padW, 0.30f, 0.24f), crimsonMat, false);
            AddKitBox(root.transform, "Curb_S", new Vector3(0f, 0.52f, -2.95f), new Vector3(padW, 0.30f, 0.24f), steelMat, false);
            return root;
        }

        public static GameObject BuildRadarCommsArray(Transform parent, string name,
            float x, float z, float yaw, Func<float, float, float> heightFn,
            Material concreteMat, Material steelMat, Material accentMat, Material beaconMat)
        {
            float gy = heightFn(x, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            AddKitBox(root.transform, "RadarPad", new Vector3(0f, -1.12f, 0f), new Vector3(5.8f, 3.00f, 5.8f), concreteMat, true);
            AddKitBox(root.transform, "EquipCabin", new Vector3(-1.1f, 1.45f, 0f), new Vector3(2.8f, 2.2f, 3.2f), concreteMat, true);
            AddKitBox(root.transform, "CabinTrim", new Vector3(-1.1f, 2.60f, 0f), new Vector3(2.96f, 0.18f, 3.36f), steelMat, false);
            AddKitBox(root.transform, "CabinDoor", new Vector3(-1.1f, 1.25f, -1.62f), new Vector3(0.95f, 1.75f, 0.08f), steelMat, false);

            // Lattice mast
            AddKitBox(root.transform, "MastCore", new Vector3(1.4f, 4.4f, 0.4f), new Vector3(0.45f, 8.2f, 0.45f), steelMat, true);
            for (int h = 1; h <= 4; h++)
                AddKitBox(root.transform, $"MastRing_{h}", new Vector3(1.4f, h * 1.9f, 0.4f), new Vector3(0.95f, 0.14f, 0.95f), accentMat, false);

            // Angled parabolic radar dish (flattened sphere + feed horn)
            GameObject dish = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dish.name = "RadarDish";
            UnityEngine.Object.DestroyImmediate(dish.GetComponent<Collider>());
            dish.transform.SetParent(root.transform, false);
            dish.transform.localPosition = new Vector3(1.4f, 7.6f, 0.9f);
            dish.transform.localRotation = Quaternion.Euler(-22f, 18f, 0f);
            dish.transform.localScale = new Vector3(3.2f, 3.2f, 0.55f);
            if (concreteMat) dish.GetComponent<MeshRenderer>().sharedMaterial = concreteMat;
            GameObjectUtility.SetStaticEditorFlags(dish, StaticEditorFlags.BatchingStatic);

            // Top blinking aviation beacon
            GameObject mastTip = AddKitCyl(root.transform, "BeaconStem", new Vector3(1.4f, 8.95f, 0.4f), new Vector3(0.10f, 0.45f, 0.10f), steelMat, false);
            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            beacon.name = "RadarBeacon";
            UnityEngine.Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.transform.SetParent(root.transform, false);
            beacon.transform.localPosition = new Vector3(1.4f, 9.48f, 0.4f);
            beacon.transform.localScale = Vector3.one * 0.42f;
            MeshRenderer bmr = beacon.GetComponent<MeshRenderer>();
            if (beaconMat) bmr.sharedMaterial = beaconMat;
            bmr.shadowCastingMode = ShadowCastingMode.Off;
            bmr.receiveShadows = false;
            beacon.AddComponent<MobileTacticalFPS.VFX.BlinkingBeaconVisual>();
            return root;
        }

        public static GameObject PlaceBurnedVehicleWreck(Transform parent, string name, int variant1To3,
            float x, float z, float yaw, float tiltZ, Func<float, float, float> heightFn,
            Material charredSteelMat, Material darkTrimMat)
        {
            int idx = Mathf.Clamp(variant1To3, 1, 3);
            string path = $"Assets/ThirdParty/LowPolyEnvironment/Prefabs/Car {idx} .prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            float gy = heightFn(x, z);
            float minCornerY = Mathf.Min(
                Mathf.Min(heightFn(x - 1.5f, z - 1.5f), heightFn(x + 1.5f, z - 1.5f)),
                Mathf.Min(heightFn(x - 1.5f, z + 1.5f), heightFn(x + 1.5f, z + 1.5f)));
            float baseGroundY = Mathf.Min(gy, minCornerY);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, baseGroundY, z), Quaternion.Euler(2.5f, yaw, tiltZ));

            if (prefab)
            {
                GameObject car = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                car.name = "WreckMesh";
                foreach (Collider c in car.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
                Bounds b = default;
                bool has = false;
                foreach (Renderer r in car.GetComponentsInChildren<Renderer>(true))
                {
                    if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
                    Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int m = 0; m < mats.Length; m++) mats[m] = (m % 2 == 0) ? charredSteelMat : darkTrimMat;
                    r.sharedMaterials = mats;
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
                }
                    if (has)
                    car.transform.position += Vector3.up * (baseGroundY - b.min.y - 0.08f);
            }
            else
            {
                AddKitBox(root.transform, "Hull", new Vector3(0f, 0.55f, 0f), new Vector3(2.1f, 0.9f, 4.4f), charredSteelMat, false);
                AddKitBox(root.transform, "Cab", new Vector3(0f, 1.25f, -0.35f), new Vector3(1.8f, 0.7f, 2.2f), darkTrimMat, false);
            }
            // No rigid flat ScorchApron cylinder — avoids hovering dark discs on sloped low-poly terrain.
            FitBoxCollider(root);
            return root;
        }

        public static GameObject BuildCanyonFootbridge(Transform parent, string name,
            float x, float z, float yaw, float spanLength, float clearanceHeight,
            Func<float, float, float> heightFn,
            Material woodMat, Material steelMat, Material concreteMat)
        {
            float gy = heightFn(x, z);
            float halfSpan = spanLength * 0.5f;
            float deckY = Mathf.Max(5.2f, clearanceHeight);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            // Bridge piers strictly at ±halfSpan (completely clear of central canyon trail!)
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                float lx = side * halfSpan;
                AddKitBox(root.transform, $"Abutment_{tag}", new Vector3(lx, deckY * 0.5f - 0.8f, 0f), new Vector3(2.2f, deckY + 2.4f, 3.8f), concreteMat, true);
                AddKitBox(root.transform, $"PierCap_{tag}", new Vector3(lx, deckY - 0.25f, 0f), new Vector3(2.5f, 0.45f, 4.1f), steelMat, false);
            }

            // Steel side girders & timber deck
            AddKitBox(root.transform, "Girder_F", new Vector3(0f, deckY - 0.22f, -1.35f), new Vector3(spanLength + 1.0f, 0.42f, 0.26f), steelMat, false);
            AddKitBox(root.transform, "Girder_B", new Vector3(0f, deckY - 0.22f, 1.35f), new Vector3(spanLength + 1.0f, 0.42f, 0.26f), steelMat, false);
            AddKitBox(root.transform, "Deck", new Vector3(0f, deckY + 0.08f, 0f), new Vector3(spanLength + 1.2f, 0.22f, 2.85f), woodMat, false);
            AddKitBox(root.transform, "RailTop_F", new Vector3(0f, deckY + 1.15f, -1.35f), new Vector3(spanLength + 1.0f, 0.12f, 0.12f), steelMat, false);
            AddKitBox(root.transform, "RailTop_B", new Vector3(0f, deckY + 1.15f, 1.35f), new Vector3(spanLength + 1.0f, 0.12f, 0.12f), steelMat, false);
            int posts = Mathf.Max(4, Mathf.RoundToInt(spanLength / 2.6f));
            for (int i = 0; i <= posts; i++)
            {
                float lx = Mathf.Lerp(-halfSpan, halfSpan, i / (float)posts);
                AddKitBox(root.transform, $"PostF_{i}", new Vector3(lx, deckY + 0.62f, -1.35f), new Vector3(0.12f, 1.05f, 0.12f), steelMat, false);
                AddKitBox(root.transform, $"PostB_{i}", new Vector3(lx, deckY + 0.62f, 1.35f), new Vector3(0.12f, 1.05f, 0.12f), steelMat, false);
            }
            return root;
        }

        public static GameObject BuildFortifiedOutpostBlock(Transform parent, string name,
            float x, float z, float yaw, Vector3 size, Func<float, float, float> heightFn,
            Material wallMat, Material trimMat, Material steelMat, Material bulbMat)
        {
            float gy = heightFn(x, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            AddKitBox(root.transform, "Foundation", new Vector3(0f, -1.25f, 0f), new Vector3(size.x + 1.2f, 3.50f, size.z + 1.2f), trimMat, true);
            AddKitBox(root.transform, "Body", new Vector3(0f, size.y * 0.5f + 0.35f, 0f), size, wallMat, true);
            AddKitBox(root.transform, "RoofSlab", new Vector3(0f, size.y + 0.45f, 0f), new Vector3(size.x + 0.5f, 0.32f, size.z + 0.5f), trimMat, false);
            // Low tactical roof parapet rim
            AddKitBox(root.transform, "Parapet_F", new Vector3(0f, size.y + 0.85f, -size.z * 0.5f - 0.1f), new Vector3(size.x + 0.5f, 0.52f, 0.25f), wallMat, false);
            AddKitBox(root.transform, "Parapet_B", new Vector3(0f, size.y + 0.85f, size.z * 0.5f + 0.1f), new Vector3(size.x + 0.5f, 0.52f, 0.25f), wallMat, false);
            AddKitBox(root.transform, "Parapet_L", new Vector3(-size.x * 0.5f - 0.1f, size.y + 0.85f, 0f), new Vector3(0.25f, 0.52f, size.z + 0.5f), wallMat, false);
            AddKitBox(root.transform, "Parapet_R", new Vector3(size.x * 0.5f + 0.1f, size.y + 0.85f, 0f), new Vector3(0.25f, 0.52f, size.z + 0.5f), wallMat, false);
            // Steel doorway & awning + recessed dark slit windows
            AddKitBox(root.transform, "Door", new Vector3(0f, 1.45f, -size.z * 0.5f - 0.05f), new Vector3(1.55f, 2.25f, 0.14f), steelMat, false);
            AddKitBox(root.transform, "DoorAwning", new Vector3(0f, 2.75f, -size.z * 0.5f - 0.48f), new Vector3(2.4f, 0.16f, 0.95f), steelMat, false);
            for (int side = -1; side <= 1; side += 2)
                AddKitBox(root.transform, $"Window_{(side < 0 ? "L" : "R")}", new Vector3(side * (size.x * 0.28f), 2.15f, -size.z * 0.5f - 0.04f), new Vector3(1.65f, 0.65f, 0.10f), steelMat, false);
            AddKitBox(root.transform, "DoorLamp", new Vector3(0f, 2.62f, -size.z * 0.5f - 0.52f), new Vector3(0.45f, 0.10f, 0.18f), bulbMat, false);
            AddKitBox(root.transform, "RoofVent", new Vector3(size.x * 0.22f, size.y + 0.92f, 0.2f), new Vector3(1.4f, 0.65f, 1.1f), steelMat, false);
            return root;
        }

        // ── V3 Ultra-Detail Environmental & Tactical Kit (Levels 1 → 8) ──

        public static GameObject BuildSandbagEmplacement(Transform parent, string name,
            float x, float z, float yaw, float width, bool hasAmmoCrates,
            Func<float, float, float> heightFn,
            Material sandbagMat, Material woodMat, Material steelMat)
        {
            float w = Mathf.Max(2.2f, width);
            float gy = heightFn(x, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            // Deep grounded timber/earth sill so sloped ground never shows a gap
            AddKitBox(root.transform, "Sill", new Vector3(0f, -0.35f, 0f), new Vector3(w + 0.35f, 0.90f, 1.15f), sandbagMat, false);

            // 3 staggered courses of low-poly sandbags
            float bagW = 0.78f;
            int cols = Mathf.Max(3, Mathf.RoundToInt(w / bagW));
            for (int row = 0; row < 3; row++)
            {
                float rowY = 0.20f + row * 0.28f;
                int rowCols = row % 2 == 1 ? Mathf.Max(2, cols - 1) : cols;
                float span = (rowCols - 1) * bagW;
                for (int i = 0; i < rowCols; i++)
                {
                    float lx = -span * 0.5f + i * bagW;
                    float jitterZ = ((i + row) % 2 == 0) ? 0.04f : -0.04f;
                    float jitterYaw = ((i * 7 + row * 13) % 5 - 2) * 3.5f;
                    AddKitBox(root.transform, $"Bag_{row}_{i}", new Vector3(lx, rowY, jitterZ),
                        new Vector3(0.72f, 0.27f, 0.52f), sandbagMat, false, Quaternion.Euler(0f, jitterYaw, 0f));
                }
            }
            // Flank wing bags for natural arc silhouette
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                float wx = side * (w * 0.5f - 0.15f);
                AddKitBox(root.transform, $"WingLow_{tag}", new Vector3(wx, 0.32f, -0.58f), new Vector3(0.54f, 0.58f, 0.92f), sandbagMat, false);
                AddKitBox(root.transform, $"WingTop_{tag}", new Vector3(wx, 0.74f, -0.45f), new Vector3(0.50f, 0.28f, 0.68f), sandbagMat, false);
            }

            if (hasAmmoCrates)
            {
                AddKitBox(root.transform, "AmmoCrate_A", new Vector3(-w * 0.24f, 0.30f, -0.68f), new Vector3(0.95f, 0.52f, 0.56f), woodMat, false, Quaternion.Euler(0f, 12f, 0f));
                AddKitBox(root.transform, "AmmoBox_Steel", new Vector3(w * 0.22f, 0.20f, -0.62f), new Vector3(0.52f, 0.30f, 0.30f), steelMat, false, Quaternion.Euler(0f, -18f, 0f));
                AddKitCyl(root.transform, "SpareDrum", new Vector3(w * 0.36f, 0.42f, -0.78f), new Vector3(0.56f, 0.44f, 0.56f), steelMat, false);
            }

            // Single clean tactical cover collider (crouch height ~1.05m)
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.52f, -0.05f);
            col.size = new Vector3(w, 1.04f, 0.78f);
            return root;
        }

        public static GameObject BuildShippingContainer(Transform parent, string name,
            float x, float z, float yaw, Material colorMat, Material trimMat,
            Func<float, float, float> heightFn, bool solid = true)
        {
            float gy = heightFn(x, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            const float len = 6.1f;
            const float h = 2.65f;
            const float d = 2.45f;

            // Grounded concrete/steel base skirt for slopes (deep enough so steep hillsides never leave gaps)
            AddKitBox(root.transform, "Skirt", new Vector3(0f, -1.45f, 0f), new Vector3(len + 0.14f, 3.05f, d + 0.14f), trimMat, false);
            AddKitBox(root.transform, "Body", new Vector3(0f, h * 0.5f, 0f), new Vector3(len, h, d), colorMat, false);

            // Top/bottom rail frames & corner castings
            AddKitBox(root.transform, "TopRail", new Vector3(0f, h + 0.06f, 0f), new Vector3(len + 0.14f, 0.14f, d + 0.14f), trimMat, false);
            AddKitBox(root.transform, "BotRail", new Vector3(0f, 0.08f, 0f), new Vector3(len + 0.14f, 0.16f, d + 0.14f), trimMat, false);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    AddKitBox(root.transform, $"Post_{sx}_{sz}", new Vector3(sx * len * 0.5f, h * 0.5f, sz * d * 0.5f),
                        new Vector3(0.22f, h + 0.18f, 0.22f), trimMat, false);

            // Corrugation ribs on both long walls
            for (int i = -4; i <= 4; i++)
            {
                float lx = i * 0.62f;
                AddKitBox(root.transform, $"RibF_{i}", new Vector3(lx, h * 0.5f, -d * 0.5f - 0.04f), new Vector3(0.14f, h - 0.26f, 0.08f), colorMat, false);
                AddKitBox(root.transform, $"RibB_{i}", new Vector3(lx, h * 0.5f, d * 0.5f + 0.04f), new Vector3(0.14f, h - 0.26f, 0.08f), colorMat, false);
            }
            // Twin door locking bars on one end
            AddKitBox(root.transform, "DoorSeam", new Vector3(len * 0.5f + 0.04f, h * 0.5f, 0f), new Vector3(0.06f, h - 0.24f, 0.08f), trimMat, false);
            AddKitBox(root.transform, "LockBar_L", new Vector3(len * 0.5f + 0.07f, h * 0.5f, -0.45f), new Vector3(0.06f, h - 0.42f, 0.06f), trimMat, false);
            AddKitBox(root.transform, "LockBar_R", new Vector3(len * 0.5f + 0.07f, h * 0.5f, 0.45f), new Vector3(0.06f, h - 0.42f, 0.06f), trimMat, false);

            if (solid)
            {
                BoxCollider col = root.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, h * 0.5f, 0f);
                col.size = new Vector3(len + 0.1f, h + 0.1f, d + 0.1f);
            }
            return root;
        }

        public static GameObject BuildConcreteTWallSegment(Transform parent, string name,
            float x, float z, float yaw, float length, float height,
            Func<float, float, float> heightFn,
            Material concreteMat, Material trimMat, Material accentMat, bool solid = true)
        {
            float len = Mathf.Max(2.0f, length);
            float h = Mathf.Max(1.6f, height);
            float gy = heightFn(x, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            // Deep flared Bremer base skirt
            AddKitBox(root.transform, "BaseFoot", new Vector3(0f, -1.05f, 0f), new Vector3(len, 2.40f, 1.55f), trimMat, false);
            AddKitBox(root.transform, "WallStem", new Vector3(0f, h * 0.5f, 0f), new Vector3(len - 0.04f, h, 0.62f), concreteMat, false);
            AddKitBox(root.transform, "TopCap", new Vector3(0f, h + 0.08f, 0f), new Vector3(len, 0.18f, 0.78f), trimMat, false);

            int ribs = Mathf.Max(2, Mathf.RoundToInt(len / 2.2f));
            for (int i = 0; i <= ribs; i++)
            {
                float lx = Mathf.Lerp(-len * 0.46f, len * 0.46f, i / (float)ribs);
                AddKitBox(root.transform, $"Buttress_{i}", new Vector3(lx, 0.55f, 0f), new Vector3(0.24f, 1.10f, 1.18f), concreteMat, false);
            }
            // Hazard stripe along top band
            if (accentMat)
                AddKitBox(root.transform, "HazardBand", new Vector3(0f, h - 0.32f, -0.34f), new Vector3(len - 0.2f, 0.22f, 0.06f), accentMat, false);

            if (solid)
            {
                BoxCollider col = root.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, h * 0.5f, 0f);
                col.size = new Vector3(len, h + 0.15f, 0.85f);
            }
            return root;
        }

        public static GameObject BuildSolarRelayTower(Transform parent, string name,
            float x, float z, float yaw, Func<float, float, float> heightFn,
            Material concreteMat, Material steelMat, Material panelMat, Material accentMat, Material beaconMat)
        {
            float gy = heightFn(x, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            AddKitBox(root.transform, "Pad", new Vector3(0f, -0.85f, 0f), new Vector3(3.4f, 2.2f, 3.4f), concreteMat, true);
            AddKitBox(root.transform, "BatteryBox", new Vector3(-0.75f, 0.82f, 0.35f), new Vector3(1.1f, 1.15f, 0.9f), steelMat, true);
            AddKitBox(root.transform, "AccentStrip", new Vector3(-0.75f, 1.15f, -0.12f), new Vector3(0.9f, 0.14f, 0.06f), accentMat, false);

            // Angled solar panel array
            AddKitBox(root.transform, "SolarPost", new Vector3(-0.75f, 1.85f, 0.35f), new Vector3(0.18f, 1.4f, 0.18f), steelMat, false);
            AddKitBox(root.transform, "SolarPanel", new Vector3(-0.75f, 2.48f, 0.35f), new Vector3(2.2f, 0.10f, 1.45f), panelMat, false, Quaternion.Euler(28f, 0f, 0f));

            // Tall communications lattice pole
            AddKitCyl(root.transform, "Mast", new Vector3(0.85f, 3.8f, -0.35f), new Vector3(0.26f, 3.7f, 0.26f), steelMat, true);
            AddKitBox(root.transform, "CrossArm_A", new Vector3(0.85f, 6.2f, -0.35f), new Vector3(1.65f, 0.12f, 0.12f), accentMat, false);
            AddKitBox(root.transform, "CrossArm_B", new Vector3(0.85f, 7.1f, -0.35f), new Vector3(1.15f, 0.10f, 0.10f), steelMat, false);

            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            beacon.name = "RelayBeacon";
            UnityEngine.Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.transform.SetParent(root.transform, false);
            beacon.transform.localPosition = new Vector3(0.85f, 7.65f, -0.35f);
            beacon.transform.localScale = Vector3.one * 0.30f;
            MeshRenderer bmr = beacon.GetComponent<MeshRenderer>();
            if (beaconMat) bmr.sharedMaterial = beaconMat;
            bmr.shadowCastingMode = ShadowCastingMode.Off;
            bmr.receiveShadows = false;
            beacon.AddComponent<MobileTacticalFPS.VFX.BlinkingBeaconVisual>();
            return root;
        }

        public static GameObject BuildCamoCanopyShelter(Transform parent, string name,
            float x, float z, float yaw, float width, float depth,
            Func<float, float, float> heightFn,
            Material steelMat, Material tarpMat, Material woodMat)
        {
            float w = Mathf.Max(4.2f, width);
            float d = Mathf.Max(3.6f, depth);
            float gy = heightFn(x, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            // 4 corner steel poles anchored deep into terrain (canopy itself stays collider-free!)
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    float h = sz > 0 ? 3.55f : 2.95f;
                    AddKitCyl(root.transform, $"Pole_{sx}_{sz}", new Vector3(sx * w * 0.46f, h * 0.5f - 1.15f, sz * d * 0.44f),
                        new Vector3(0.14f, h * 0.5f + 1.35f, 0.14f), steelMat, false);
                }

            // Sloped tarp roof + side valance skirts
            AddKitBox(root.transform, "CanopyRoof", new Vector3(0f, 3.28f, 0f), new Vector3(w + 0.45f, 0.12f, d + 0.45f), tarpMat, false, Quaternion.Euler(-8f, 0f, 0f));
            AddKitBox(root.transform, "Valance_F", new Vector3(0f, 2.86f, -d * 0.48f), new Vector3(w + 0.35f, 0.42f, 0.08f), tarpMat, false);
            AddKitBox(root.transform, "Valance_B", new Vector3(0f, 3.42f, d * 0.48f), new Vector3(w + 0.35f, 0.42f, 0.08f), tarpMat, false);

            // Grounded wooden pallet bench & supply crate tucked under shelter
            AddKitBox(root.transform, "Pallet", new Vector3(-w * 0.24f, 0.08f, d * 0.14f), new Vector3(1.5f, 0.18f, 1.15f), woodMat, false);
            AddKitBox(root.transform, "UnderCrate", new Vector3(-w * 0.24f, 0.48f, d * 0.14f), new Vector3(0.95f, 0.65f, 0.72f), woodMat, true);
            return root;
        }

        public static GameObject BuildSupplyDepotCluster(Transform parent, string name,
            float x, float z, float yaw, Func<float, float, float> heightFn,
            Material woodMat, Material oliveMat, Material steelMat, Material crimsonMat)
        {
            float gy = heightFn(x, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            // Deep grounded timber pallet base so steep slopes never show gaps
            AddKitBox(root.transform, "Pallet_A", new Vector3(-0.85f, -0.68f, 0.2f), new Vector3(2.2f, 1.68f, 1.7f), woodMat, false);
            AddKitBox(root.transform, "Crate_Large", new Vector3(-1.1f, 0.56f, 0.25f), new Vector3(1.15f, 0.85f, 0.92f), oliveMat, true, Quaternion.Euler(0f, 6f, 0f));
            AddKitBox(root.transform, "Crate_Small", new Vector3(-0.35f, 0.44f, 0.05f), new Vector3(0.76f, 0.62f, 0.68f), woodMat, false, Quaternion.Euler(0f, -14f, 0f));
            AddKitBox(root.transform, "Crate_Top", new Vector3(-1.05f, 1.24f, 0.22f), new Vector3(0.78f, 0.52f, 0.62f), steelMat, false, Quaternion.Euler(0f, 22f, 0f));

            // Ribbed drum cluster grounded deep into terrain
            AddKitCyl(root.transform, "Drum_A", new Vector3(1.05f, 0.12f, -0.15f), new Vector3(0.68f, 0.98f, 0.68f), crimsonMat, true);
            AddKitCyl(root.transform, "Drum_B", new Vector3(1.62f, 0.12f, 0.35f), new Vector3(0.68f, 0.98f, 0.68f), oliveMat, false);
            AddKitCyl(root.transform, "Drum_C", new Vector3(0.95f, 0.12f, 0.62f), new Vector3(0.68f, 0.98f, 0.68f), steelMat, false);
            return root;
        }

        public static GameObject BuildRoadsideGuardPost(Transform parent, string name,
            float x, float z, float yaw, Func<float, float, float> heightFn,
            Material concreteMat, Material wallMat, Material steelMat, Material amberMat, Material bulbMat)
        {
            float gy = heightFn(x, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            // Deep grounded concrete plinth
            AddKitBox(root.transform, "BoothPad", new Vector3(0f, -1.35f, 0f), new Vector3(3.2f, 3.20f, 3.2f), concreteMat, true);
            AddKitBox(root.transform, "BoothBody", new Vector3(0f, 1.45f, 0f), new Vector3(2.3f, 2.55f, 2.3f), wallMat, true);
            AddKitBox(root.transform, "BoothRoof", new Vector3(0f, 2.84f, -0.15f), new Vector3(2.95f, 0.22f, 3.15f), steelMat, false, Quaternion.Euler(4f, 0f, 0f));
            AddKitBox(root.transform, "WinFront", new Vector3(0f, 1.85f, -1.16f), new Vector3(1.65f, 0.72f, 0.08f), steelMat, false);
            AddKitBox(root.transform, "WinSide", new Vector3(1.16f, 1.85f, 0f), new Vector3(0.08f, 0.72f, 1.45f), steelMat, false);
            AddKitBox(root.transform, "HazardTrim", new Vector3(0f, 0.78f, -1.16f), new Vector3(2.34f, 0.24f, 0.08f), amberMat, false);

            GameObject bulb = AddKitBox(root.transform, "BoothLamp", new Vector3(0f, 2.66f, -1.32f), new Vector3(0.55f, 0.12f, 0.22f), bulbMat, false);
            bulb.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Raised checkpoint boom arm (vertical/angled up so convoy/players never collide!)
            AddKitBox(root.transform, "BoomBox", new Vector3(1.75f, 0.65f, -0.95f), new Vector3(0.45f, 1.35f, 0.45f), amberMat, false);
            AddKitBox(root.transform, "BoomArm", new Vector3(2.55f, 2.65f, -0.95f), new Vector3(3.6f, 0.14f, 0.12f), amberMat, false, Quaternion.Euler(0f, 0f, 62f));
            return root;
        }

        public static GameObject BuildCanyonRockRibsAndScree(Transform parent, string name,
            Vector2[] spots, int seed, Func<float, float, float> heightFn,
            Material[] rockMats, Material grassMat, Material woodMat)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(parent, false);
            if (spots == null || spots.Length == 0 || rockMats == null || rockMats.Length == 0)
                return group;

            const string rockPrefabPath = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab";
            const string shrubPrefabPath = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Shrubs/PT_Generic_Shrub_01_dead.prefab";
            GameObject rockPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(rockPrefabPath);
            GameObject shrubPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(shrubPrefabPath);
            var rng = new System.Random(seed);

            for (int i = 0; i < spots.Length; i++)
            {
                Vector2 p = spots[i];
                float gy = heightFn(p.x, p.y);
                Material mat = rockMats[i % rockMats.Length];

                // Main stratified rock boulder (collider-free slope hugging)
                if (rockPrefab)
                {
                    GameObject rock = (GameObject)PrefabUtility.InstantiatePrefab(rockPrefab, group.transform);
                    rock.name = $"{name}_Rib_{i}";
                    foreach (Collider c in rock.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(c);
                    float sx = 1.15f + (float)rng.NextDouble() * 1.45f;
                    float sy = 0.72f + (float)rng.NextDouble() * 0.95f;
                    float sz = 1.05f + (float)rng.NextDouble() * 1.25f;
                    rock.transform.SetPositionAndRotation(
                        new Vector3(p.x, gy - 0.35f, p.y),
                        Quaternion.Euler((float)(rng.NextDouble() * 14 - 7), (float)(rng.NextDouble() * 360), (float)(rng.NextDouble() * 12 - 6)));
                    rock.transform.localScale = new Vector3(sx, sy, sz);
                    foreach (MeshRenderer mr in rock.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = mat;
                        GameObjectUtility.SetStaticEditorFlags(mr.gameObject, StaticEditorFlags.BatchingStatic);
                    }
                }

                // Flanking smaller scree stone
                float ox = (float)(rng.NextDouble() * 2.8 - 1.4);
                float oz = (float)(rng.NextDouble() * 2.8 - 1.4);
                float sg = heightFn(p.x + ox, p.y + oz);
                GameObject scree = AddKitBox(group.transform, $"{name}_Scree_{i}",
                    new Vector3(p.x + ox, sg - 0.22f, p.y + oz),
                    new Vector3(0.55f + (float)rng.NextDouble() * 0.70f, 0.45f + (float)rng.NextDouble() * 0.42f, 0.50f + (float)rng.NextDouble() * 0.62f),
                    rockMats[(i + 1) % rockMats.Length], false,
                    Quaternion.Euler((float)(rng.NextDouble() * 20 - 10), (float)(rng.NextDouble() * 180), (float)(rng.NextDouble() * 16 - 8)));
                scree.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                // Intermittent dry desert scrub tucked against boulders
                if (shrubPrefab && i % 2 == 0)
                {
                    float bx = p.x + (float)(rng.NextDouble() * 2.4 - 1.2);
                    float bz = p.y + (float)(rng.NextDouble() * 2.4 - 1.2);
                    float bg = heightFn(bx, bz);
                    GameObject shrub = (GameObject)PrefabUtility.InstantiatePrefab(shrubPrefab, group.transform);
                    shrub.name = $"{name}_Scrub_{i}";
                    foreach (Collider c in shrub.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(c);
                    shrub.transform.SetPositionAndRotation(new Vector3(bx, bg - 0.06f, bz), Quaternion.Euler(0f, (float)(rng.NextDouble() * 360), 0f));
                    shrub.transform.localScale = Vector3.one * (0.72f + (float)rng.NextDouble() * 0.55f);
                    Material sm = (i % 4 == 0 && grassMat) ? grassMat : woodMat;
                    if (sm)
                        foreach (MeshRenderer mr in shrub.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            mr.sharedMaterial = sm;
                            mr.shadowCastingMode = ShadowCastingMode.Off;
                            GameObjectUtility.SetStaticEditorFlags(mr.gameObject, StaticEditorFlags.BatchingStatic);
                        }
                }
            }
            return group;
        }

        public static GameObject BuildTacticalSpotlightMast(Transform parent, string name,
            float x, float z, float yaw, float height, Func<float, float, float> heightFn,
            Material concreteMat, Material steelMat, Material bulbMat, bool addPointLight)
        {
            float h = Mathf.Max(4.5f, height);
            float gy = heightFn(x, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f));

            AddKitBox(root.transform, "Foot", new Vector3(0f, -1.25f, 0f), new Vector3(1.05f, 3.00f, 1.05f), concreteMat, true);
            AddKitCyl(root.transform, "Pole", new Vector3(0f, h * 0.5f, 0f), new Vector3(0.20f, h * 0.5f + 0.15f, 0.20f), steelMat, false);
            AddKitBox(root.transform, "LampHead", new Vector3(0f, h + 0.08f, -0.22f), new Vector3(1.15f, 0.34f, 0.52f), steelMat, false, Quaternion.Euler(22f, 0f, 0f));
            GameObject bulb = AddKitBox(root.transform, "LampGlow", new Vector3(0f, h - 0.06f, -0.34f), new Vector3(0.96f, 0.14f, 0.30f), bulbMat, false, Quaternion.Euler(22f, 0f, 0f));
            bulb.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            if (addPointLight)
            {
                GameObject ltGo = new GameObject("MastLight", typeof(Light));
                ltGo.transform.SetParent(root.transform, false);
                ltGo.transform.localPosition = new Vector3(0f, h - 0.35f, -0.55f);
                Light lt = ltGo.GetComponent<Light>();
                lt.type = LightType.Point;
                lt.color = new Color(1f, 0.84f, 0.58f);
                lt.range = 18f;
                lt.intensity = 6.5f;
                lt.shadows = LightShadows.None;
            }
            return root;
        }

        public static GameObject BuildDestroyedTankHulk(Transform parent, string name,
            float x, float z, float yaw, Func<float, float, float> heightFn,
            Material charredMat, Material darkMat)
        {
            const string tankPath = "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Tank_006.prefab";
            float gy = heightFn(x, z);
            float minCorner = Mathf.Min(
                Mathf.Min(heightFn(x - 2.0f, z - 2.0f), heightFn(x + 2.0f, z - 2.0f)),
                Mathf.Min(heightFn(x - 2.0f, z + 2.0f), heightFn(x + 2.0f, z + 2.0f)));
            float baseGround = Mathf.Lerp(minCorner, gy, 0.45f);

            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, baseGround, z), Quaternion.Euler(2.5f, yaw, -4.5f));

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(tankPath);
            if (prefab)
            {
                GameObject tank = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                tank.name = "TankHulkMesh";
                foreach (Collider c in tank.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
                Bounds b = default;
                bool has = false;
                foreach (Renderer r in tank.GetComponentsInChildren<Renderer>(true))
                {
                    if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
                    Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int m = 0; m < mats.Length; m++) mats[m] = (m % 2 == 0) ? charredMat : darkMat;
                    r.sharedMaterials = mats;
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
                }
                if (has)
                    tank.transform.position += Vector3.up * (baseGround - b.min.y - 0.14f);
            }
            else
            {
                AddKitBox(root.transform, "Hull", new Vector3(0f, 0.72f, 0f), new Vector3(3.2f, 1.3f, 6.2f), charredMat, false);
                AddKitBox(root.transform, "Turret", new Vector3(0f, 1.72f, -0.25f), new Vector3(2.2f, 0.85f, 2.8f), darkMat, false, Quaternion.Euler(0f, 28f, 6f));
                AddKitCyl(root.transform, "Barrel", new Vector3(1.1f, 1.78f, 2.0f), new Vector3(0.18f, 2.2f, 0.18f), darkMat, false, Quaternion.Euler(84f, 28f, 0f));
            }
            FitBoxCollider(root);
            return root;
        }

        // ── V4 Tactical Traversal, Overhead Cover, Doorway, Stepped Parapet & Static Occlusion Kit ──

        /// <summary>
        /// Builds a smooth sloped walkable ramp whose top surface passes cleanly through
        /// <paramref name="bottomCenter"/> and <paramref name="topCenter"/>. Includes a continuous
        /// NavMesh-friendly BoxCollider, side trim stringers, and optional non-blocking side guard rails.
        /// </summary>
        public static GameObject BuildWalkableRamp(Transform parent, string name,
            Vector3 bottomCenter, Vector3 topCenter, float width, float thickness,
            Material surfaceMat, Material trimMat, bool addGuardRails = true)
        {
            string safeName = string.IsNullOrEmpty(name) ? "WalkableRamp" : name;
            float w = Mathf.Max(0.8f, width);
            float t = Mathf.Max(0.12f, thickness);
            Material trim = trimMat ? trimMat : surfaceMat;

            Vector3 span = topCenter - bottomCenter;
            Vector2 horiz = new Vector2(span.x, span.z);
            float horizLen = horiz.magnitude;
            float yaw;
            if (horizLen < 0.05f)
            {
                horizLen = 1f;
                yaw = 0f;
            }
            else
            {
                yaw = Mathf.Atan2(span.x, span.z) * Mathf.Rad2Deg;
            }

            float rise = span.y;
            float slopeLen = Mathf.Sqrt(horizLen * horizLen + rise * rise);
            float pitchDeg = -Mathf.Atan2(rise, horizLen) * Mathf.Rad2Deg;

            GameObject root = new GameObject(safeName);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(bottomCenter, Quaternion.Euler(0f, yaw, 0f));

            Quaternion localSlopeRot = Quaternion.Euler(pitchDeg, 0f, 0f);
            Vector3 localSlopeDir = new Vector3(0f, rise, horizLen).normalized;
            Vector3 localNormal = localSlopeRot * Vector3.up;

            // Extend bottom lip slightly below bottomCenter so CharacterController & NavMesh step on seamlessly.
            const float bottomExtend = 0.14f;
            float fullLen = slopeLen + bottomExtend;
            Vector3 localStart = -localSlopeDir * bottomExtend;
            Vector3 localEnd = new Vector3(0f, rise, horizLen);
            Vector3 localMid = (localStart + localEnd) * 0.5f;
            Vector3 slabCenter = localMid - localNormal * (t * 0.5f);

            // Walkable sloped surface with clean continuous BoxCollider.
            AddKitBox(root.transform, "RampSurface", slabCenter, new Vector3(w, t, fullLen),
                surfaceMat, true, localSlopeRot);

            // Side architectural stringer trims (collider-free so walkable width is never pinched).
            float trimOffsetX = w * 0.5f + 0.05f;
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                Vector3 trimPos = slabCenter + new Vector3(side * trimOffsetX, 0.01f, 0f);
                AddKitBox(root.transform, $"Trim_{tag}", trimPos, new Vector3(0.10f, t + 0.06f, fullLen),
                    trim, false, localSlopeRot);
            }

            // Grounded support posts beneath the high end when ramp has vertical rise.
            float highY = Mathf.Max(0f, rise);
            float lowY = Mathf.Min(0f, rise);
            float supportH = (highY - t * 0.5f) - (lowY - 0.55f);
            if (supportH > 0.25f)
            {
                float highZ = rise >= 0f ? Mathf.Max(0.15f, horizLen - 0.18f) : 0.18f;
                float supportCenterY = (lowY - 0.55f) + supportH * 0.5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    string tag = side < 0 ? "L" : "R";
                    AddKitBox(root.transform, $"SupportPost_{tag}",
                        new Vector3(side * (w * 0.5f - 0.14f), supportCenterY, highZ),
                        new Vector3(0.22f, supportH, 0.22f), trim, false);
                }
            }

            // Optional side guard rails strictly outside walkable width (entrance/exit completely unobstructed).
            if (addGuardRails)
            {
                const float railH = 0.92f;
                const float midRailH = 0.48f;
                float railX = w * 0.5f + 0.07f;
                int postCount = Mathf.Max(2, Mathf.RoundToInt(slopeLen / 2.2f) + 1);
                Vector3 railMid = localEnd * 0.5f;

                for (int side = -1; side <= 1; side += 2)
                {
                    string tag = side < 0 ? "L" : "R";
                    float rx = side * railX;

                    // Sloped top and middle handrails along the ramp edges.
                    AddKitBox(root.transform, $"GuardRailTop_{tag}",
                        railMid + new Vector3(rx, railH, 0f),
                        new Vector3(0.08f, 0.08f, slopeLen), trim, false, localSlopeRot);
                    AddKitBox(root.transform, $"GuardRailMid_{tag}",
                        railMid + new Vector3(rx, midRailH, 0f),
                        new Vector3(0.06f, 0.06f, slopeLen), trim, false, localSlopeRot);

                    // Upright vertical stanchions from ramp edge to top rail.
                    for (int i = 0; i < postCount; i++)
                    {
                        float u = postCount == 1 ? 0.5f : i / (float)(postCount - 1);
                        Vector3 edgePt = Vector3.Lerp(Vector3.zero, localEnd, u);
                        AddKitBox(root.transform, $"GuardPost_{tag}_{i}",
                            edgePt + new Vector3(rx, railH * 0.5f - 0.02f, 0f),
                            new Vector3(0.08f, railH + 0.04f, 0.08f), trim, false);
                    }
                }
            }

            return root;
        }

        /// <summary>
        /// Builds an overhead ballistic canopy/bunker bay shielding against aerial fire while keeping
        /// forward (+Z in local space) sightlines clear. Includes grounded pillars, sloped armored roof
        /// with collider, solid back wall, and low flanking knee-walls.
        /// </summary>
        public static GameObject BuildOverheadCoverBay(Transform parent, string name,
            float x, float z, float yaw, float width, float depth, float height,
            Func<float, float, float> groundHeight,
            Material roofMat, Material steelMat, Material coverMat, bool openFront = true)
        {
            string safeName = string.IsNullOrEmpty(name) ? "OverheadCoverBay" : name;
            float w = Mathf.Max(3.2f, width);
            float d = Mathf.Max(2.6f, depth);
            float h = Mathf.Max(2.6f, height);

            Material mCover = coverMat ? coverMat : roofMat;
            Material mSteel = steelMat ? steelMat : mCover;
            Material mRoof = roofMat ? roofMat : mSteel;

            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float gy = groundHeight != null ? groundHeight(x, z) : 0f;
            float minCornerY = gy;
            if (groundHeight != null)
            {
                float hx = w * 0.5f;
                float hz = d * 0.5f;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 corner = rot * new Vector3(sx * hx, 0f, sz * hz);
                        minCornerY = Mathf.Min(minCornerY, groundHeight(x + corner.x, z + corner.z));
                    }
            }
            float sink = Mathf.Max(0.75f, (gy - minCornerY) + 0.60f);

            GameObject root = new GameObject(safeName);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(x, gy, z), rot);

            // 4 corner steel structural pillars with grounded footings.
            float pillarX = w * 0.5f - 0.16f;
            float pillarZ = d * 0.5f - 0.16f;
            float roofTiltDeg = -6f; // Front (+Z) pitched slightly higher for clear upward sightlines.
            float roofSlopeTan = Mathf.Tan(Mathf.Abs(roofTiltDeg) * Mathf.Deg2Rad);

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    string tag = $"{(sz > 0 ? "F" : "B")}{(sx < 0 ? "L" : "R")}";
                    float topY = h + (sz > 0 ? pillarZ * roofSlopeTan : -pillarZ * roofSlopeTan);
                    float colH = topY + sink;
                    AddKitBox(root.transform, $"Pillar_{tag}",
                        new Vector3(sx * pillarX, (-sink + topY) * 0.5f, sz * pillarZ),
                        new Vector3(0.26f, colH, 0.26f), mSteel, true);
                    AddKitBox(root.transform, $"Foot_{tag}",
                        new Vector3(sx * pillarX, -sink * 0.5f + 0.12f, sz * pillarZ),
                        new Vector3(0.46f, sink + 0.28f, 0.46f), mCover, false);
                }
            }

            // Sloped ballistic roof slab (solid collider blocks aerial fire) + beveled armor crown & beams.
            float roofW = w + 0.65f;
            float roofD = d + 0.70f;
            Quaternion roofRot = Quaternion.Euler(roofTiltDeg, 0f, 0f);
            Vector3 roofNormal = roofRot * Vector3.up;
            Vector3 roofCenter = new Vector3(0f, h + 0.14f, 0f);

            AddKitBox(root.transform, "RoofSlab", roofCenter, new Vector3(roofW, 0.26f, roofD),
                mRoof, true, roofRot);
            AddKitBox(root.transform, "RoofBevelCap", roofCenter + roofNormal * 0.19f,
                new Vector3(roofW - 0.50f, 0.14f, roofD - 0.50f), mSteel, false, roofRot);

            // Roof edge steel fascia beams and underside structural ribs.
            AddKitBox(root.transform, "RoofFascia_F",
                roofCenter + roofRot * new Vector3(0f, 0f, roofD * 0.5f - 0.04f),
                new Vector3(roofW + 0.06f, 0.30f, 0.12f), mSteel, false, roofRot);
            AddKitBox(root.transform, "RoofFascia_B",
                roofCenter + roofRot * new Vector3(0f, 0f, -roofD * 0.5f + 0.04f),
                new Vector3(roofW + 0.06f, 0.30f, 0.12f), mSteel, false, roofRot);
            for (int i = -1; i <= 1; i++)
            {
                AddKitBox(root.transform, $"RoofRib_{i + 1}",
                    roofCenter + roofRot * new Vector3(i * (w * 0.32f), -0.18f, 0f),
                    new Vector3(0.16f, 0.16f, roofD - 0.24f), mSteel, false, roofRot);
            }

            // Solid rear protective wall (-Z) shielding rear flank while staying under roof edge.
            float backTopY = Mathf.Max(1.9f, (h - pillarZ * roofSlopeTan) - 0.22f);
            float backH = backTopY + sink;
            float backW = Mathf.Max(1.2f, w - 0.42f);
            AddKitBox(root.transform, "BackWall",
                new Vector3(0f, (-sink + backTopY) * 0.5f, -pillarZ),
                new Vector3(backW, backH, 0.32f), mCover, true);
            AddKitBox(root.transform, "BackWallCap",
                new Vector3(0f, backTopY - 0.04f, -pillarZ),
                new Vector3(backW + 0.08f, 0.10f, 0.40f), mSteel, false);

            // Low flanking knee-walls on left & right sides (crouch-height cover, leaving front side entries open).
            const float kneeH = 1.05f;
            float kneeLen = Mathf.Max(1.1f, d * 0.62f);
            float kneeCenterZ = -pillarZ + 0.16f + kneeLen * 0.5f;
            float kneeFullH = kneeH + sink;
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                float kx = side * pillarX;
                AddKitBox(root.transform, $"KneeWall_{tag}",
                    new Vector3(kx, (-sink + kneeH) * 0.5f, kneeCenterZ),
                    new Vector3(0.32f, kneeFullH, kneeLen), mCover, true);
                AddKitBox(root.transform, $"KneeCap_{tag}",
                    new Vector3(kx, kneeH - 0.04f, kneeCenterZ),
                    new Vector3(0.40f, 0.10f, kneeLen + 0.06f), mSteel, false);
            }

            // Optional central front waist-high parapet when openFront == false (leaves flanking corner entry gaps).
            if (!openFront)
            {
                float frontW = Mathf.Max(1.4f, w * 0.58f);
                AddKitBox(root.transform, "FrontParapet",
                    new Vector3(0f, (-sink + kneeH) * 0.5f, pillarZ),
                    new Vector3(frontW, kneeFullH, 0.32f), mCover, true);
                AddKitBox(root.transform, "FrontParapetCap",
                    new Vector3(0f, kneeH - 0.04f, pillarZ),
                    new Vector3(frontW + 0.08f, 0.10f, 0.40f), mSteel, false);
            }

            return root;
        }

        /// <summary>
        /// Builds a solid wall with an exact unobstructed central doorway opening
        /// (<paramref name="doorWidth"/> x <paramref name="doorHeight"/>) for NavMesh traversal,
        /// framed with decorative jambs and a hazard header strip.
        /// <paramref name="center"/> is the floor-level midpoint of the doorway.
        /// </summary>
        public static GameObject BuildWallWithDoorway(Transform parent, string name,
            Vector3 center, float yaw, float totalLength, float height, float thickness,
            float doorWidth, float doorHeight,
            Material wallMat, Material jambMat, Material hazardMat)
        {
            string safeName = string.IsNullOrEmpty(name) ? "WallWithDoorway" : name;
            float len = Mathf.Max(2.0f, totalLength);
            float h = Mathf.Max(2.2f, height);
            float thick = Mathf.Max(0.20f, thickness);
            float dw = Mathf.Clamp(doorWidth, 0.8f, Mathf.Max(0.8f, len - 0.6f));
            float dh = Mathf.Clamp(doorHeight, 1.8f, Mathf.Max(1.8f, h - 0.25f));

            Material mJamb = jambMat ? jambMat : wallMat;
            Material mHazard = hazardMat ? hazardMat : mJamb;

            GameObject root = new GameObject(safeName);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));

            float halfDoorW = dw * 0.5f;
            float sideLen = (len - dw) * 0.5f;
            float lintelH = h - dh;

            // Left & right solid wall segments — inner edges sit cleanly at +-halfDoorW.
            if (sideLen > 0.02f)
            {
                float sideCenterX = halfDoorW + sideLen * 0.5f;
                AddKitBox(root.transform, "Wall_Left",
                    new Vector3(-sideCenterX, h * 0.5f, 0f),
                    new Vector3(sideLen, h, thick), wallMat, true);
                AddKitBox(root.transform, "Wall_Right",
                    new Vector3(sideCenterX, h * 0.5f, 0f),
                    new Vector3(sideLen, h, thick), wallMat, true);

                // Subtle ground skirts under side segments only (never crossing the doorway floor).
                AddKitBox(root.transform, "BaseSkirt_Left",
                    new Vector3(-sideCenterX, 0.02f, 0f),
                    new Vector3(sideLen, 0.36f, thick + 0.08f), mJamb, false);
                AddKitBox(root.transform, "BaseSkirt_Right",
                    new Vector3(sideCenterX, 0.02f, 0f),
                    new Vector3(sideLen, 0.36f, thick + 0.08f), mJamb, false);
            }

            // Solid upper lintel above exact doorHeight.
            if (lintelH > 0.02f)
            {
                AddKitBox(root.transform, "Wall_Lintel",
                    new Vector3(0f, dh + lintelH * 0.5f, 0f),
                    new Vector3(dw, lintelH, thick), wallMat, true);
            }

            // Top coping trim across full wall length.
            AddKitBox(root.transform, "Wall_TopCap",
                new Vector3(0f, h + 0.06f, 0f),
                new Vector3(len + 0.08f, 0.12f, thick + 0.10f), mJamb, false);

            // Decorative doorway jambs (collider-free, recessed into wall edges so clear width is preserved).
            const float jambW = 0.12f;
            float jambD = thick + 0.10f;
            AddKitBox(root.transform, "DoorJamb_L",
                new Vector3(-(halfDoorW + jambW * 0.42f), dh * 0.5f, 0f),
                new Vector3(jambW, dh, jambD), mJamb, false);
            AddKitBox(root.transform, "DoorJamb_R",
                new Vector3(halfDoorW + jambW * 0.42f, dh * 0.5f, 0f),
                new Vector3(jambW, dh, jambD), mJamb, false);
            AddKitBox(root.transform, "DoorJamb_Header",
                new Vector3(0f, dh + 0.07f, 0f),
                new Vector3(dw + jambW * 2f, 0.14f, jambD + 0.02f), mJamb, false);

            // Hazard header strips on both wall faces above the doorway.
            float stripH = Mathf.Clamp(lintelH * 0.45f, 0.10f, 0.22f);
            float stripY = dh + Mathf.Min(0.14f + stripH * 0.5f, Mathf.Max(0.08f, lintelH * 0.55f));
            float stripZ = thick * 0.5f + 0.03f;
            AddKitBox(root.transform, "HazardHeader_F",
                new Vector3(0f, stripY, stripZ),
                new Vector3(dw + 0.22f, stripH, 0.05f), mHazard, false);
            AddKitBox(root.transform, "HazardHeader_B",
                new Vector3(0f, stripY, -stripZ),
                new Vector3(dw + 0.22f, stripH, 0.05f), mHazard, false);

            return root;
        }

        /// <summary>
        /// Builds a stepped tactical cover parapet with a central low firing lip (<paramref name="lowHeight"/>)
        /// flanked by taller wings (<paramref name="wingHeight"/>) that break line-of-sight when tucked behind them.
        /// </summary>
        public static GameObject BuildTacticalStepParapet(Transform parent, string name,
            float cx, float cz, float yaw, float width, float lowHeight, float wingHeight,
            Func<float, float, float> groundHeight,
            Material coverMat, Material trimMat, Material steelMat)
        {
            string safeName = string.IsNullOrEmpty(name) ? "TacticalStepParapet" : name;
            float w = Mathf.Max(3.0f, width);
            float lowH = Mathf.Clamp(lowHeight, 0.70f, 1.50f);
            float wingH = Mathf.Max(lowH + 0.35f, wingHeight);
            const float thick = 0.56f;

            Material mTrim = trimMat ? trimMat : coverMat;
            Material mSteel = steelMat ? steelMat : mTrim;

            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float gy = groundHeight != null ? groundHeight(cx, cz) : 0f;
            float minCornerY = gy;
            if (groundHeight != null)
            {
                float hx = w * 0.5f;
                float hz = thick * 0.5f;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 corner = rot * new Vector3(sx * hx, 0f, sz * hz);
                        minCornerY = Mathf.Min(minCornerY, groundHeight(cx + corner.x, cz + corner.z));
                    }
            }
            float sink = Mathf.Max(0.75f, (gy - minCornerY) + 0.55f);

            GameObject root = new GameObject(safeName);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(cx, gy, cz), rot);

            float centerW = Mathf.Clamp(w * 0.46f, 1.4f, w - 1.5f);
            float wingW = (w - centerW) * 0.5f;

            // Central low firing lip (exact top height = lowH, flush cap).
            float centerFullH = lowH + sink;
            AddKitBox(root.transform, "CenterLip",
                new Vector3(0f, (-sink + lowH) * 0.5f, 0f),
                new Vector3(centerW, centerFullH, thick), coverMat, true);
            AddKitBox(root.transform, "CenterCap",
                new Vector3(0f, lowH - 0.05f, 0f),
                new Vector3(centerW + 0.04f, 0.10f, thick + 0.10f), mTrim, false);
            AddKitBox(root.transform, "CenterSteelLip",
                new Vector3(0f, lowH - 0.12f, thick * 0.5f + 0.02f),
                new Vector3(centerW - 0.08f, 0.08f, 0.05f), mSteel, false);

            // Taller flanking LOS-breaking wings (exact top height = wingH).
            float wingFullH = wingH + sink;
            float wingCenterX = centerW * 0.5f + wingW * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                float wx = side * wingCenterX;

                AddKitBox(root.transform, $"Wing_{tag}",
                    new Vector3(wx, (-sink + wingH) * 0.5f, 0f),
                    new Vector3(wingW, wingFullH, thick), coverMat, true);
                AddKitBox(root.transform, $"WingCap_{tag}",
                    new Vector3(wx, wingH - 0.06f, 0f),
                    new Vector3(wingW + 0.10f, 0.12f, thick + 0.14f), mTrim, false);

                // Reinforced steel corner guard on outer edge + inner step pilaster.
                AddKitBox(root.transform, $"OuterSteel_{tag}",
                    new Vector3(side * (w * 0.5f + 0.01f), wingH * 0.5f - 0.05f, 0f),
                    new Vector3(0.08f, wingH - 0.10f, thick + 0.08f), mSteel, false);
                AddKitBox(root.transform, $"InnerPilaster_{tag}",
                    new Vector3(side * (centerW * 0.5f + 0.08f), wingH * 0.5f - 0.05f, 0f),
                    new Vector3(0.18f, wingH - 0.10f, thick + 0.12f), mTrim, false);
            }

            // Grounded foundation skirt spanning full parapet width.
            AddKitBox(root.transform, "BaseSkirt",
                new Vector3(0f, 0.04f, 0f),
                new Vector3(w + 0.16f, 0.34f, thick + 0.18f), mTrim, false);

            return root;
        }

        /// <summary>
        /// Safely applies StaticEditorFlags (BatchingStatic | OccludeeStatic, plus OccluderStatic when
        /// <paramref name="occluder"/> is true and the renderer is opaque) to all eligible MeshRenderers
        /// under <paramref name="root"/>, skipping any object that has or sits under dynamic/FX/gameplay components.
        /// Returns the number of GameObjects whose static flags were updated.
        /// </summary>
        public static int ApplyStaticEnvironmentFlags(GameObject root, bool occluder = true)
        {
            if (!root) return 0;

            int updated = 0;
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (!mr) continue;

                GameObject go = mr.gameObject;
                if (HasExcludedStaticAncestor(go.transform))
                    continue;

                bool canOcclude = occluder && !ShouldSkipOccluderStatic(mr);
                StaticEditorFlags existing = GameObjectUtility.GetStaticEditorFlags(go);
                StaticEditorFlags target = existing
                    | StaticEditorFlags.BatchingStatic
                    | StaticEditorFlags.OccludeeStatic;

                if (canOcclude)
                    target |= StaticEditorFlags.OccluderStatic;
                else
                    target &= ~StaticEditorFlags.OccluderStatic;

                if (target != existing)
                {
                    GameObjectUtility.SetStaticEditorFlags(go, target);
                    EditorUtility.SetDirty(go);
                    updated++;
                }
            }

            return updated;
        }

        private static bool HasExcludedStaticAncestor(Transform t)
        {
            for (Transform cur = t; cur != null; cur = cur.parent)
            {
                if (cur.GetComponent<Light>() != null ||
                    cur.GetComponent<ParticleSystem>() != null ||
                    cur.GetComponent<AirTarget>() != null ||
                    cur.GetComponent<ConvoyVehicle>() != null ||
                    cur.GetComponent<EnemySoldierAI>() != null ||
                    cur.GetComponent<WatchtowerSentry>() != null ||
                    cur.GetComponent<TowerSearchlight>() != null ||
                    cur.GetComponent<NavMeshAgent>() != null ||
                    cur.GetComponent<Rigidbody>() != null ||
                    cur.GetComponent<Animator>() != null ||
                    cur.GetComponent<BlinkingBeaconVisual>() != null ||
                    cur.GetComponent<SlowCloudDrift>() != null ||
                    cur.GetComponent<PreDawnDustMotes>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ShouldSkipOccluderStatic(MeshRenderer mr)
        {
            if (!mr) return true;

            string goName = mr.gameObject.name;
            if (!string.IsNullOrEmpty(goName) &&
                (goName.IndexOf("Beam", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 goName.IndexOf("Lens", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 goName.IndexOf("Decal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 goName.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 goName.IndexOf("Bulb", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 goName.IndexOf("Beacon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 goName.IndexOf("Scorch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 goName.IndexOf("Cloud", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }

            Material[] mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0)
                return true;

            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                if (!mat || !mat.shader)
                    return true;

                if (mat.renderQueue >= (int)RenderQueue.Transparent)
                    return true;

                if (mat.HasProperty("_Surface") && mat.GetFloat("_Surface") > 0.5f)
                    return true;

                if (mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"))
                    return true;

                string renderType = mat.GetTag("RenderType", false, string.Empty);
                if (renderType.Equals("Transparent", StringComparison.OrdinalIgnoreCase) ||
                    renderType.Equals("TransparentCutout", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                string shaderName = mat.shader.name;
                if (!string.IsNullOrEmpty(shaderName) &&
                    (shaderName.IndexOf("Unlit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     shaderName.IndexOf("Beam", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     shaderName.IndexOf("Decal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     shaderName.IndexOf("Transparent", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     shaderName.IndexOf("Cloud", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     shaderName.IndexOf("Particle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     shaderName.IndexOf("Sprites", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
#endif
