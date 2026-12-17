#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MobileTacticalFPS.Mission;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Reusable level visualisation / cover standard for the project.
    /// Pilot scenes: Level01_MineAmbush (road ambush) and test-scene (forest ridge).
    /// Every run rebuilds only its own root (VisualStandard_L01 / VisualStandard_L09)
    /// and leaves existing environment builders, convoy, player, mission and enemies untouched.
    /// All placed environment objects are flagged static; no real-time lights are added.
    /// </summary>
    public static class LevelEnvironmentStandardBuilder
    {
        private const string SceneL01 = "Assets/_Game/Scenes/Level01_MineAmbush.unity";
        private const string SceneL09 = "Assets/_Game/Scenes/test-scene.unity";
        private const string RootL01 = "VisualStandard_L01";
        private const string RootL09 = "VisualStandard_L09";
        private const string TerrainDir = "Assets/_Game/Materials/Terrain";
        private const string ConfigL09 = "Assets/_Game/Data/LevelConfig_09_TestArena.asset";

        // Verified project prefabs (Polytope Studio)
        private const string PineGreen = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_green.prefab";
        private const string PineDead = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_dead.prefab";
        private const string PineLogs = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_logs.prefab";
        private const string RockGeneric = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab";
        private const string RockPile = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_River_Rock_Pile_02.prefab";
        private const string ShrubGreen = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Shrubs/PT_Generic_Shrub_01_green.prefab";
        private const string FenceWood01 = "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_01.prefab";
        private const string FenceWood02 = "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_02.prefab";
        private const string FenceWood03 = "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_03.prefab";

        // Verified project prefabs (Military_Free)
        private const string Barrier006 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab";
        private const string Barrier008 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_008.prefab";
        private const string Barrier009 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_009.prefab";
        private const string Hedgehog = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Hedgehog_001.prefab";
        private const string Box003 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab";
        private const string Box005 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_005.prefab";
        private const string Box022 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_022.prefab";
        private const string Barrel005 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrel_005.prefab";
        private const string Target001 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Target_001.prefab";
        private const string Tent002 = "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tent_002.prefab";
        private const string Tent010 = "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tent_010.prefab";
        private const string Tower003 = "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tower_003.prefab";
        private const string Radiostation001 = "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Radiostation_001.prefab";
        private const string Hummer003 = "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Hummer_003.prefab";

        // Verified project prefabs (LowPolyEnvironment cliffs)
        private const string Cliff1 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 1.prefab";
        private const string Cliff2 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 2.prefab";
        private const string Cliff3 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 3.prefab";
        private const string Cliff4 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 4.prefab";
        private const string Cliff5 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 5.prefab";
        private const string Cliff6 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 6.prefab";
        private const string Cliff7 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 7.prefab";

        // Verified project materials
        private const string MatSandbag = "Assets/_Game/Materials/Environment/Military_Sandbag.mat";
        private const string MatCamoOlive = "Assets/_Game/Materials/Environment/Veg_Leaf_Olive.mat";
        private const string MatBark = "Assets/_Game/Materials/Environment/Veg_Bark.mat";
        private const string MatLineCenter = "Assets/_Game/Materials/Road_LineCenter.mat";
        private const string MatLineEdge = "Assets/_Game/Materials/Road_LineEdge.mat";
        private const string MatUrpTerrain = "Assets/Polytope Studio/Lowpoly_Demos/Environment_Free/Helpers/URP_Terrain.mat";
        private const string SrcTerrainLayer1 = "Assets/Polytope Studio/Lowpoly_Demos/Environment_Free/Helpers/Ground_Layer_01.terrainlayer";
        private const string SrcTerrainLayer2 = "Assets/Polytope Studio/Lowpoly_Demos/Environment_Free/Helpers/Ground_Layer_02.terrainlayer";

        private const StaticEditorFlags StaticFlags =
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
            StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;

        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>(StringComparer.Ordinal);
        private static readonly List<Vector3> ExistingTreePositions = new List<Vector3>(64);
        private static readonly StringBuilder Report = new StringBuilder();

        private sealed class Ctx
        {
            public Scene Scene;
            public Transform Root;
            public string RootName;
            public int Added;
            public int StaticObjects;
            public int Colliders;
            public int Skipped;
            public int LightsBefore;
            public int LightsAfter;
            public StringBuilder Notes = new StringBuilder();
        }

        // ==================================================================
        // Menu items + batch entry
        // ==================================================================
        [MenuItem("MobileTacticalFPS/Visual Standard/Apply Pilot Scenes (Both)", false, 20)]
        public static void ApplyPilotScenes()
        {
            string previous = SceneManager.GetActiveScene().path;
            ApplyLevel01Internal();
            ApplyTestSceneInternal();
            AssetDatabase.SaveAssets();

            if (!string.IsNullOrEmpty(previous) && previous != SceneL01 && previous != SceneL09 &&
                AssetDatabase.LoadAssetAtPath<SceneAsset>(previous) != null)
            {
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            }

            Debug.Log("[VisualStandard] Both pilot scenes updated.\n" + Report);
        }

        [MenuItem("MobileTacticalFPS/Visual Standard/Apply Level01 - Mine Ambush", false, 21)]
        public static void ApplyLevel01()
        {
            ApplyLevel01Internal();
            AssetDatabase.SaveAssets();
            Debug.Log("[VisualStandard] Level01 updated.\n" + Report);
        }

        [MenuItem("MobileTacticalFPS/Visual Standard/Apply test-scene - Forest Ridge", false, 22)]
        public static void ApplyTestScene()
        {
            ApplyTestSceneInternal();
            AssetDatabase.SaveAssets();
            Debug.Log("[VisualStandard] test-scene updated.\n" + Report);
        }

        /// <summary>Batch entry: Unity.exe -batchmode -executeMethod MobileTacticalFPS.Editor.LevelEnvironmentStandardBuilder.ApplyPilotScenesBatch</summary>
        public static void ApplyPilotScenesBatch()
        {
            try
            {
                Report.Clear();
                ApplyLevel01Internal();
                ApplyTestSceneInternal();
                AssetDatabase.SaveAssets();
                Report.AppendLine("RESULT: OK");
                WriteReport();
                Debug.Log("[VisualStandard] BATCH OK\n" + Report);
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[VisualStandard] FAILED: " + ex);
                try { Report.AppendLine("RESULT: FAILED " + ex.Message); WriteReport(); } catch { }
                EditorApplication.Exit(1);
            }
        }

        private static void WriteReport()
        {
            try
            {
                string path = Path.Combine(Application.dataPath, "..", "Logs", "visual_standard_report.txt");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, Report.ToString());
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[VisualStandard] Report write failed: " + ex.Message);
            }
        }

        // ==================================================================
        // Scene wrappers
        // ==================================================================
        private static void ApplyLevel01Internal()
        {
            Scene scene = EditorSceneManager.OpenScene(SceneL01, OpenSceneMode.Single);
            PrefabCache.Clear();
            MaterialCache.Clear();
            ExistingTreePositions.Clear();
            Ctx ctx = Begin(scene, RootL01);
            BuildLevel01(ctx);
            End(ctx);
        }

        private static void ApplyTestSceneInternal()
        {
            Scene scene = EditorSceneManager.OpenScene(SceneL09, OpenSceneMode.Single);
            PrefabCache.Clear();
            MaterialCache.Clear();
            ExistingTreePositions.Clear();
            Ctx ctx = Begin(scene, RootL09);
            BuildTestScene(ctx);
            End(ctx);
        }

        private static Ctx Begin(Scene scene, string rootName)
        {
            Ctx ctx = new Ctx { Scene = scene, RootName = rootName };

            // Idempotent: remove only our own previous root.
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo != null && rootGo.name == rootName)
                    UnityEngine.Object.DestroyImmediate(rootGo);
            }

            GameObject root = new GameObject(rootName);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            ctx.Root = root.transform;

            ctx.LightsBefore = CountLights();
            Physics.SyncTransforms();
            return ctx;
        }

        private static void End(Ctx ctx)
        {
            ctx.LightsAfter = CountLights();
            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(ctx.Scene);
            EditorSceneManager.SaveScene(ctx.Scene);

            string line = string.Format(
                "[VisualStandard] {0}: added={1} staticFlagged={2} collidersAdded={3} skipped={4} lightsBefore={5} lightsAfter={6}",
                ctx.Scene.name, ctx.Added, ctx.StaticObjects, ctx.Colliders, ctx.Skipped, ctx.LightsBefore, ctx.LightsAfter);
            Debug.Log(line);
            Report.AppendLine(line);
            if (ctx.Notes.Length > 0)
                Report.Append(ctx.Notes);
            Report.AppendLine();
        }

        private static int CountLights()
        {
            return UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        }

        // ==================================================================
        // Shared asset helpers
        // ==================================================================
        private static GameObject LoadPrefab(string path)
        {
            if (PrefabCache.TryGetValue(path, out GameObject cached))
                return cached;
            GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (loaded == null)
                Debug.LogWarning("[VisualStandard] Missing prefab: " + path);
            PrefabCache[path] = loaded;
            return loaded;
        }

        private static Material LoadMat(string path)
        {
            if (MaterialCache.TryGetValue(path, out Material cached))
                return cached;
            Material loaded = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (loaded == null)
                Debug.LogWarning("[VisualStandard] Missing material: " + path);
            MaterialCache[path] = loaded;
            return loaded;
        }

        private static bool TryBounds(GameObject go, out Bounds bounds)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (Renderer r in renderers)
            {
                if (!r) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return has;
        }

        private static void AddFittedBoxCollider(GameObject go, Bounds worldBounds)
        {
            Transform tr = go.transform;
            Vector3 min = worldBounds.min;
            Vector3 max = worldBounds.max;
            Vector3[] corners =
            {
                new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z),
                new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z),
                new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z),
                new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z)
            };
            Bounds local = new Bounds(tr.InverseTransformPoint(corners[0]), Vector3.zero);
            for (int i = 1; i < corners.Length; i++)
                local.Encapsulate(tr.InverseTransformPoint(corners[i]));

            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = local.center;
            box.size = new Vector3(
                Mathf.Max(0.15f, local.size.x),
                Mathf.Max(0.15f, local.size.y),
                Mathf.Max(0.15f, local.size.z));
        }

        private static void MarkStaticTree(GameObject go, Ctx ctx)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticFlags);
                if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                ctx.StaticObjects++;
            }
        }

        // ==================================================================
        // Prop placement
        // ==================================================================
        private static GameObject PlacePrefab(Ctx ctx, string prefabPath, float x, float z, float yaw, float scale,
            float groundY, float sink = 0.04f, bool collider = false, float targetHeight = 0f, float maxFootprint = 0f)
        {
            GameObject prefab = LoadPrefab(prefabPath);
            if (prefab == null) { ctx.Skipped++; ctx.Notes.AppendLine("  skipped (missing prefab): " + prefabPath); return null; }

            GameObject inst = PrefabUtility.InstantiatePrefab(prefab, ctx.Root) as GameObject;
            if (inst == null) { ctx.Skipped++; return null; }

            inst.name = prefab.name;
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            inst.transform.localScale = Vector3.one;
            inst.transform.position = new Vector3(x, groundY, z);

            if (targetHeight > 0f)
            {
                if (TryBounds(inst, out Bounds b0) && b0.size.y > 0.01f)
                {
                    float s = targetHeight / b0.size.y;
                    if (maxFootprint > 0f)
                    {
                        float foot = Mathf.Max(b0.size.x, b0.size.z);
                        if (foot > 0.01f)
                            s = Mathf.Min(s, maxFootprint / foot);
                    }
                    inst.transform.localScale = Vector3.one * s;
                }
            }
            else
            {
                inst.transform.localScale = Vector3.one * scale;
            }

            if (TryBounds(inst, out Bounds b1))
            {
                Vector3 p = inst.transform.position;
                p.y += (groundY - b1.min.y) - sink;
                inst.transform.position = p;
            }

            if (collider)
            {
                Collider existing = inst.GetComponentInChildren<Collider>(true);
                if (existing == null && TryBounds(inst, out Bounds b2))
                {
                    AddFittedBoxCollider(inst, b2);
                    ctx.Colliders++;
                }
            }

            MarkStaticTree(inst, ctx);
            ctx.Added++;
            return inst;
        }

        private static GameObject AddLocalPrimitive(Ctx ctx, PrimitiveType type, string name, Transform parent,
            Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material material, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!keepCollider)
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent == null ? ctx.Root : parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            if (r && material)
                r.sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(go, StaticFlags);
            ctx.StaticObjects++;
            return go;
        }

        private static void AddMarking(Ctx ctx, string name, Material material, Vector3 worldPos, Vector3 euler, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(ctx.Root, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr)
            {
                if (material) mr.sharedMaterial = material;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            GameObjectUtility.SetStaticEditorFlags(go, StaticFlags);
            ctx.StaticObjects++;
            ctx.Added++;
        }

        private static GameObject BuildSandbagWall(Ctx ctx, string name, float x, float z, float yaw, float length, float groundY)
        {
            Material sandbagMat = LoadMat(MatSandbag);
            GameObject wall = new GameObject(name);
            wall.transform.SetParent(ctx.Root, false);
            wall.transform.position = new Vector3(x, groundY - 0.04f, z);
            wall.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            const float bagW = 0.66f;
            const float bagH = 0.30f;
            const float bagD = 0.54f;
            int perRow = Mathf.Max(1, Mathf.RoundToInt(length / bagW));
            float step = length / perRow;
            float[] rowY = { 0.15f, 0.42f, 0.68f };

            for (int row = 0; row < 3; row++)
            {
                int n = (row == 2) ? Mathf.Max(1, perRow - 1) : perRow;
                float offsetX = (row == 1) ? step * 0.25f : 0f;
                for (int c = 0; c < n; c++)
                {
                    float j = Mathf.Sin(row * 7.31f + c * 3.17f + x * 0.71f + z * 1.33f) * 0.5f + 0.5f;
                    float cx = -(n - 1) * step * 0.5f + c * step + offsetX + (j - 0.5f) * 0.03f;
                    if (Mathf.Abs(cx) > length * 0.5f)
                        cx = Mathf.Sign(cx) * length * 0.5f;
                    Vector3 lp = new Vector3(cx, rowY[row] + (j - 0.5f) * 0.015f, ((row + c) % 2 == 0 ? 0.02f : -0.02f));
                    Vector3 le = new Vector3(j * 6f - 3f, j * 10f - 5f, j * 4f - 2f);
                    Vector3 ls = new Vector3(bagW * (0.94f + 0.10f * j), bagH * (0.94f + 0.10f * j), bagD);
                    AddLocalPrimitive(ctx, PrimitiveType.Sphere, "Bag_" + row + "_" + c, wall.transform, lp, le, ls, sandbagMat, false);
                }
            }

            BoxCollider bc = wall.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.43f, 0f);
            bc.size = new Vector3(length, 0.86f, 0.62f);
            ctx.Colliders++;

            GameObjectUtility.SetStaticEditorFlags(wall, StaticFlags);
            ctx.StaticObjects++;
            ctx.Added++;
            return wall;
        }

        private static void BuildCamoNet(Ctx ctx, string name, Vector3 pos, float yaw, float width, float depth)
        {
            Material bark = LoadMat(MatBark);
            Material camo = LoadMat(MatCamoOlive);
            GameObject netRoot = new GameObject(name);
            netRoot.transform.SetParent(ctx.Root, false);
            netRoot.transform.position = pos;
            netRoot.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float hw = width * 0.5f;
            float hd = depth * 0.5f;
            float[] px = { -hw, hw, -hw, hw };
            float[] pz = { -hd, -hd, hd, hd };
            float[] ph = { 1.75f, 1.95f, 1.80f, 2.0f };
            for (int i = 0; i < 4; i++)
            {
                // Cylinder primitive is 2m tall at scale 1 -> y scale = height / 2.
                AddLocalPrimitive(ctx, PrimitiveType.Cylinder, "Post_" + i, netRoot.transform,
                    new Vector3(px[i], ph[i] * 0.5f, pz[i]), Vector3.zero,
                    new Vector3(0.06f, ph[i] * 0.5f, 0.06f), bark, false);
            }

            AddLocalPrimitive(ctx, PrimitiveType.Cube, "CamoSheet", netRoot.transform,
                new Vector3(0f, 1.86f, 0f), new Vector3(4f, 0f, -3f),
                new Vector3(width + 0.3f, 0.05f, depth + 0.2f), camo, false);

            GameObjectUtility.SetStaticEditorFlags(netRoot, StaticFlags);
            ctx.StaticObjects++;
            ctx.Added++;
        }

        // ==================================================================
        // Lighting / atmosphere (tunes existing directional light only)
        // ==================================================================
        private static void TuneAtmosphere(Vector3 lightEuler, Color lightColor, float intensity, float shadowStrength,
            Color fogColor, float fogStart, float fogEnd, Color ambSky, Color ambEquator, Color ambGround)
        {
            foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!light || light.type != LightType.Directional)
                    continue;
                light.transform.rotation = Quaternion.Euler(lightEuler);
                light.color = lightColor;
                light.intensity = intensity;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = shadowStrength;
                EditorUtility.SetDirty(light);
                EditorUtility.SetDirty(light.transform);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEquator;
            RenderSettings.ambientGroundColor = ambGround;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
        }

        // ==================================================================
        // LEVEL 01 - MINE AMBUSH (road ambush standard)
        // ==================================================================
        private static void BuildLevel01(Ctx ctx)
        {
            const float roadCenterZ = 18f;
            const float roadTopY = 0.035f;
            const float markY = roadTopY + 0.03f; // +0.03 m above road surface to avoid Z-fighting on mobile
            const float groundY = 0f;

            // --- 1. Convoy flow direction (west -> east) road markings ---------
            Material lineCenter = LoadMat(MatLineCenter);
            Material lineEdge = LoadMat(MatLineEdge);

            AddMarking(ctx, "Mark_StopBar_W", lineEdge, new Vector3(-44f, markY, roadCenterZ), Vector3.zero, new Vector3(0.30f, 0.02f, 7.4f));
            AddMarking(ctx, "Mark_StopBar_E", lineEdge, new Vector3(50f, markY, roadCenterZ), Vector3.zero, new Vector3(0.30f, 0.02f, 7.4f));

            float[] arrowXs = { -38f, -32f, -12f, 6f, 26f, 44f };
            float[] arrowZs = { roadCenterZ - 1.8f, roadCenterZ + 1.8f };
            const float armLen = 1.0f;
            const float armYaw = 38f;
            float rad = armYaw * Mathf.Deg2Rad;
            float armDx = Mathf.Cos(rad) * armLen * 0.5f;
            float armDz = Mathf.Sin(rad) * armLen * 0.5f;
            Vector3 armScale = new Vector3(armLen, 0.02f, 0.16f);
            int arrowIndex = 0;
            foreach (float ax in arrowXs)
            {
                foreach (float az in arrowZs)
                {
                    // Two arms forming a ">" pointing toward +X (convoy travel direction).
                    AddMarking(ctx, "Mark_Arrow" + arrowIndex + "_A", lineCenter,
                        new Vector3(ax - armDx, markY, az - armDz), new Vector3(0f, -armYaw, 0f), armScale);
                    AddMarking(ctx, "Mark_Arrow" + arrowIndex + "_B", lineCenter,
                        new Vector3(ax - armDx, markY, az + armDz), new Vector3(0f, armYaw, 0f), armScale);
                    arrowIndex++;
                }
            }

            // --- 2. South low-cover band (z 9..12.4): waist-high, spaced only ---
            // Player spawn (16.25, 7.73) and mine-planting path (x 10.5..21.5) stay clear.
            BuildSandbagWall(ctx, "LowCover_Sandbag_W1", -38f, 11.2f, 8f, 3.0f, groundY);
            PlacePrefab(ctx, PineLogs, -29f, 10.6f, 82f, 1.05f, groundY, 0.06f, true);
            PlacePrefab(ctx, Barrier006, -19f, 11.4f, 172f, 1.0f, groundY, 0.04f, true);
            BuildSandbagWall(ctx, "LowCover_Sandbag_W2", -15.2f, 10.4f, -8f, 2.8f, groundY);
            BuildSandbagWall(ctx, "LowCover_Sandbag_GapW", -22.5f, 12.2f, 2f, 2.2f, groundY);
            PlacePrefab(ctx, Barrier009, -3.0f, 11.8f, 178f, 1.0f, groundY, 0.04f, true);
            BuildSandbagWall(ctx, "LowCover_Sandbag_C", 6.2f, 10.4f, 10f, 2.6f, groundY);
            BuildSandbagWall(ctx, "LowCover_Sandbag_GapE", 24.6f, 12.2f, -3f, 2.2f, groundY);
            PlacePrefab(ctx, PineLogs, 34.5f, 10.6f, 96f, 1.0f, groundY, 0.06f, true);
            PlacePrefab(ctx, Barrier006, 43.5f, 12.0f, 188f, 1.0f, groundY, 0.04f, true);
            BuildSandbagWall(ctx, "LowCover_Sandbag_E", 42.0f, 10.2f, 6f, 2.8f, groundY);
            PlacePrefab(ctx, PineLogs, 47.0f, 11.6f, 70f, 1.0f, groundY, 0.06f, true);
            BuildSandbagWall(ctx, "LowCover_Sandbag_E2", 52.0f, 11.0f, -5f, 2.6f, groundY);

            // --- 3. Three echeloned firing positions (south of road) ------------
            // Echelon 1 (west)
            BuildSandbagWall(ctx, "Echelon1_Sandbag", -30f, 6.8f, 175f, 3.2f, groundY);
            PlacePrefab(ctx, Barrier006, -34.2f, 6.0f, 160f, 1.0f, groundY, 0.04f, true);
            PlacePrefab(ctx, Box003, -27.2f, 5.6f, 20f, 1.0f, groundY, 0.03f, true);
            PlacePrefab(ctx, Barrel005, -26.6f, 6.3f, 15f, 1.0f, groundY, 0.03f, true);
            // Echelon 2 (center-west)
            BuildSandbagWall(ctx, "Echelon2_Sandbag", -6.5f, 7.2f, 185f, 3.0f, groundY);
            PlacePrefab(ctx, PineLogs, -10.3f, 6.4f, 100f, 1.05f, groundY, 0.06f, true);
            PlacePrefab(ctx, Barrier008, -2.0f, 6.6f, 176f, 1.0f, groundY, 0.04f, true);
            PlacePrefab(ctx, Barrel005, -12.2f, 7.0f, 30f, 1.0f, groundY, 0.03f, true);
            PlacePrefab(ctx, Box005, -13.0f, 6.3f, -15f, 1.0f, groundY, 0.03f, true);
            // Echelon 3 (east)
            BuildSandbagWall(ctx, "Echelon3_Sandbag", 35.5f, 7.0f, 170f, 3.2f, groundY);
            PlacePrefab(ctx, Barrier006, 39.6f, 6.2f, 190f, 1.0f, groundY, 0.04f, true);
            PlacePrefab(ctx, Box003, 32.2f, 6.0f, -25f, 1.0f, groundY, 0.03f, true);
            PlacePrefab(ctx, Barrel005, 31.4f, 6.8f, 50f, 1.0f, groundY, 0.03f, true);

            // --- 4. Rear framing behind the player (z <= 3): high cliffs/rocks --
            (string prefab, float x, float z, float yaw, float height)[] rearCliffs =
            {
                (Cliff2, -46f, 0.5f, 50f, 2.6f),
                (Cliff5, -37f, -0.5f, 140f, 3.0f),
                (Cliff1, -28f, 0.2f, 230f, 2.4f),
                (Cliff6, -19f, -0.8f, 20f, 2.8f),
                (Cliff3, -10f, 0.0f, 100f, 2.5f),
                (Cliff4, -1f, -0.8f, 180f, 2.9f),
                (Cliff7, 8f, 0.2f, 270f, 2.4f),
                (Cliff2, 17f, -2.2f, 35f, 2.8f),
                (Cliff5, 26f, -0.6f, 110f, 3.0f),
                (Cliff1, 35f, 0.3f, 200f, 2.5f),
                (Cliff6, 44f, -0.8f, 300f, 2.8f),
                (Cliff3, 53f, 0.1f, 65f, 2.4f),
                (Cliff4, 61f, -0.6f, 155f, 2.7f)
            };
            for (int i = 0; i < rearCliffs.Length; i++)
            {
                var c = rearCliffs[i];
                PlacePrefab(ctx, c.prefab, c.x, c.z, c.yaw, 1f, groundY, 0.25f, true, c.height, 7.5f);
            }

            (string prefab, float x, float z, float yaw, float scale)[] rearRocks =
            {
                (RockPile, -41f, 1.8f, 30f, 1.35f),
                (RockPile, -14.5f, 2.0f, 150f, 1.2f),
                (RockPile, 3.0f, 1.9f, 260f, 1.3f),
                (RockPile, 21.5f, 2.0f, 80f, 1.25f),
                (RockPile, 40f, 1.8f, 190f, 1.35f),
                (RockPile, 57f, 2.0f, 330f, 1.2f),
                (RockGeneric, -33f, 1.6f, 10f, 1.5f),
                (RockGeneric, -6f, 2.1f, 70f, 1.3f),
                (RockGeneric, 12f, 1.9f, 130f, 1.4f),
                (RockGeneric, 31f, 2.0f, 220f, 1.2f),
                (RockGeneric, 49f, 1.7f, 310f, 1.45f),
                (RockGeneric, 65f, 1.6f, 45f, 1.2f)
            };
            for (int i = 0; i < rearRocks.Length; i++)
            {
                var r = rearRocks[i];
                PlacePrefab(ctx, r.prefab, r.x, r.z, r.yaw, r.scale, groundY, 0.12f, true);
            }

            // --- 5. North framing (z >= 25): high earth berms/cliffs + outpost --
            (string prefab, float x, float z, float yaw, float height)[] northCliffs =
            {
                (Cliff3, -64f, 33.0f, 15f, 3.0f),
                (Cliff6, -55f, 32.6f, 75f, 2.5f),
                (Cliff1, -46f, 33.0f, 130f, 3.2f),
                (Cliff5, -37f, 32.4f, 200f, 2.6f),
                (Cliff4, -28f, 33.2f, 40f, 2.9f),
                (Cliff2, -19f, 32.4f, 170f, 2.4f),
                (Cliff7, -10f, 33.2f, 250f, 3.1f),
                (Cliff3, -1f, 32.6f, 95f, 2.5f),
                (Cliff6, 8f, 33.0f, 310f, 3.0f),
                (Cliff1, 17f, 32.4f, 10f, 2.6f),
                (Cliff4, 26f, 33.2f, 190f, 3.2f),
                (Cliff2, 35f, 32.5f, 60f, 2.5f),
                (Cliff5, 44f, 33.0f, 120f, 2.8f),
                (Cliff7, 53f, 32.5f, 30f, 3.0f),
                (Cliff3, 62f, 33.2f, 210f, 2.6f)
            };
            for (int i = 0; i < northCliffs.Length; i++)
            {
                var c = northCliffs[i];
                PlacePrefab(ctx, c.prefab, c.x, c.z, c.yaw, 1f, groundY, 0.25f, true, c.height, 7.5f);
            }

            (string prefab, float x, float z, float yaw, float scale)[] northRocks =
            {
                (RockPile, -58f, 31.4f, 40f, 1.3f),
                (RockPile, -24f, 31.0f, 200f, 1.2f),
                (RockPile, 12f, 31.6f, 110f, 1.35f),
                (RockPile, 48f, 31.4f, 300f, 1.25f),
                (RockGeneric, -33f, 30.8f, 60f, 1.4f),
                (RockGeneric, -5f, 31.0f, 15f, 1.2f),
                (RockGeneric, 31f, 31.0f, 240f, 1.5f)
            };
            for (int i = 0; i < northRocks.Length; i++)
            {
                var r = northRocks[i];
                PlacePrefab(ctx, r.prefab, r.x, r.z, r.yaw, r.scale, groundY, 0.12f, true);
            }

            // West entry landmark: the convoy arrives from -X here.
            PlacePrefab(ctx, Tower003, -52.5f, 28.0f, 25f, 1.0f, groundY, 0.05f, true);
            PlacePrefab(ctx, Radiostation001, -60.5f, 26.4f, 80f, 1.0f, groundY, 0.05f, true);
            PlacePrefab(ctx, Hummer003, -65.5f, 25.8f, 70f, 1.0f, groundY, 0.03f, true);
            PlacePrefab(ctx, Barrier008, -46.5f, 23.6f, 100f, 1.05f, groundY, 0.04f, true);
            PlacePrefab(ctx, Barrier006, -50.5f, 23.4f, 80f, 1.0f, groundY, 0.04f, true);
            PlacePrefab(ctx, Hedgehog, -44.4f, 24.2f, 25f, 1.05f, groundY, 0.04f, true);
            PlacePrefab(ctx, Hedgehog, -56.0f, 23.8f, -15f, 1.05f, groundY, 0.04f, true);
            PlacePrefab(ctx, Box003, -55.2f, 25.3f, 20f, 1.0f, groundY, 0.03f, true);
            PlacePrefab(ctx, Box005, -54.2f, 24.9f, 35f, 1.0f, groundY, 0.03f, true);
            PlacePrefab(ctx, Barrel005, -53.4f, 25.4f, 10f, 1.0f, groundY, 0.03f, true);
            PlacePrefab(ctx, Barrel005, -56.2f, 24.7f, 40f, 1.0f, groundY, 0.03f, true);

            // Ruined checkpoint on the north shoulder: broken gate, wire fence, crates.
            PlacePrefab(ctx, FenceWood02, -39.5f, 23.7f, 0f, 1.1f, groundY, 0.04f, false);
            PlacePrefab(ctx, FenceWood03, -36.5f, 23.7f, 0f, 1.1f, groundY, 0.04f, false);
            PlacePrefab(ctx, FenceWood01, -33.5f, 23.7f, 0f, 1.1f, groundY, 0.04f, false);
            PlacePrefab(ctx, FenceWood02, 23.5f, 23.7f, 0f, 1.1f, groundY, 0.04f, false);
            PlacePrefab(ctx, FenceWood03, 26.5f, 23.7f, 0f, 1.1f, groundY, 0.04f, false);
            PlacePrefab(ctx, FenceWood01, 29.5f, 23.7f, 0f, 1.1f, groundY, 0.04f, false);
            PlacePrefab(ctx, Hedgehog, 32.2f, 23.8f, -20f, 1.05f, groundY, 0.04f, true);

            // North outpost camp: tents, camo-net observation post, crates and barrels.
            PlacePrefab(ctx, Tent002, 2.0f, 28.2f, 195f, 1.0f, groundY, 0.05f, true);
            PlacePrefab(ctx, Tent010, 8.8f, 29.0f, 150f, 1.0f, groundY, 0.05f, true);
            BuildSandbagWall(ctx, "NorthOutpost_Sandbag", -3.5f, 27.4f, 170f, 3.0f, groundY);
            BuildCamoNet(ctx, "NorthOutpost_CamoNet", new Vector3(-3.5f, groundY, 27.0f), 8f, 3.2f, 2.6f);
            PlacePrefab(ctx, Box022, 5.4f, 27.2f, 25f, 1.0f, groundY, 0.03f, true);
            PlacePrefab(ctx, Barrel005, 5.0f, 28.4f, 60f, 1.0f, groundY, 0.03f, true);
            PlacePrefab(ctx, Barrel005, 12.8f, 28.2f, 15f, 1.0f, groundY, 0.03f, true);
            PlacePrefab(ctx, Box003, 12.4f, 29.2f, -10f, 1.0f, groundY, 0.03f, true);

            // --- 6. Atmosphere: warm dusty fog + directional contrast ----------
            TuneAtmosphere(
                new Vector3(40f, -48f, 0f),
                new Color(1f, 0.90f, 0.74f), 1.35f, 0.82f,
                new Color(0.74f, 0.65f, 0.52f), 70f, 260f,
                new Color(0.56f, 0.58f, 0.60f),
                new Color(0.50f, 0.43f, 0.34f),
                new Color(0.26f, 0.22f, 0.17f));
        }

        // ==================================================================
        // TEST-SCENE - FOREST RIDGE (hilltop defence standard)
        // ==================================================================
        private static void BuildTestScene(Ctx ctx)
        {
            Vector3 playerPos = FindPlayerPosition(ctx.Scene);
            Vector3 approachDir;
            string enemyInfo;
            ComputeEnemyApproach(playerPos, out approachDir, out enemyInfo);
            ctx.Notes.AppendLine("  player=" + playerPos.ToString("F2") + " approachDir=" + approachDir.ToString("F2") + " " + enemyInfo);

            CollectExistingTrees();

            // --- 1. Break the neon green hill: terrain layers, fog, light ------
            ApplyTerrainLook(ctx);
            TuneAtmosphere(
                new Vector3(38f, 36f, 0f),
                new Color(1f, 0.93f, 0.82f), 1.25f, 0.80f,
                new Color(0.62f, 0.68f, 0.64f), 55f, 270f,
                new Color(0.50f, 0.56f, 0.62f),
                new Color(0.36f, 0.40f, 0.34f),
                new Color(0.18f, 0.19f, 0.15f));
            UpdateLevelConfigL09(ctx);

            // --- 2. Mission flow: hilltop start defence -> mid-slope -> enemy camp
            BuildHilltopDefense(ctx, playerPos, approachDir);
            BuildMidSlopeCover(ctx, playerPos, approachDir);
            BuildEnemyCamp(ctx, playerPos, approachDir);
            BuildFoliageClusters(ctx, playerPos, approachDir);
        }

        private static Vector3 FindPlayerPosition(Scene scene)
        {
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                foreach (Transform t in rootGo.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Player")
                        return t.position;
                }
            }
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo.name == "Player")
                    return rootGo.transform.position;
            }
            return new Vector3(76f, 15.4f, -11f);
        }

        private static Vector3 RightOf(Vector3 dir)
        {
            return new Vector3(dir.z, 0f, -dir.x);
        }

        private static float AngleDeg(Vector3 dir)
        {
            return Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg;
        }

        private static void ComputeEnemyApproach(Vector3 playerPos, out Vector3 dir, out string info)
        {
            GameObject assault = GameObject.Find("AssaultForce");
            List<Vector3> pts = new List<Vector3>();
            if (assault != null)
            {
                foreach (Transform child in assault.transform)
                    pts.Add(child.position);
            }

            if (pts.Count == 0)
            {
                dir = new Vector3(-0.55f, 0f, -0.83f).normalized;
                info = "enemies=0 (fallback south-west)";
                return;
            }

            const int sectors = 8;
            float[] counts = new float[sectors];
            float[] distSums = new float[sectors];
            float[] dxSums = new float[sectors];
            float[] dzSums = new float[sectors];
            Vector3 centroid = Vector3.zero;

            foreach (Vector3 p in pts)
            {
                centroid += p;
                float dx = p.x - playerPos.x;
                float dz = p.z - playerPos.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist < 0.5f) continue;
                float ang = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
                if (ang < 0f) ang += 360f;
                int s = Mathf.FloorToInt(((ang + 22.5f) % 360f) / 45f);
                counts[s] += 1f;
                distSums[s] += dist;
                dxSums[s] += dx / dist;
                dzSums[s] += dz / dist;
            }
            centroid /= pts.Count;

            int best = -1;
            float bestScore = float.NegativeInfinity;
            for (int s = 0; s < sectors; s++)
            {
                if (counts[s] <= 0f) continue;
                float score = counts[s] * (distSums[s] / counts[s]);
                if (score > bestScore) { bestScore = score; best = s; }
            }

            if (best < 0)
            {
                dir = new Vector3(-0.55f, 0f, -0.83f).normalized;
                info = "enemies=" + pts.Count + " (no valid sector)";
                return;
            }

            Vector3 sectorDir = new Vector3(dxSums[best], 0f, dzSums[best]);
            if (sectorDir.sqrMagnitude < 0.001f)
                sectorDir = new Vector3(Mathf.Cos((best * 45f + 22.5f) * Mathf.Deg2Rad), 0f, Mathf.Sin((best * 45f + 22.5f) * Mathf.Deg2Rad));
            dir = sectorDir.normalized;
            info = string.Format("enemies={0} centroid={1} mainSector={2} sectorEnemies={3}",
                pts.Count, centroid.ToString("F1"), best, (int)counts[best]);
        }

        private static void CollectExistingTrees()
        {
            GameObject overhaul = GameObject.Find("TacticalEnv_Overhaul");
            if (overhaul == null) return;
            foreach (Transform t in overhaul.transform)
            {
                if (t.name.StartsWith("PT_Pine", StringComparison.Ordinal))
                    ExistingTreePositions.Add(t.position);
            }
        }

        // ------------------------------------------------------------------
        // Terrain colour: copies of Polytope layers with matte olive/earth remap
        // ------------------------------------------------------------------
        private static void ApplyTerrainLook(Ctx ctx)
        {
            Directory.CreateDirectory(TerrainDir);
            TerrainLayer layer1 = EnsureTerrainLayer(
                SrcTerrainLayer1, TerrainDir + "/Ground_Layer_01_TacticalOlive.terrainlayer",
                new Color(0.62f, 0.55f, 0.36f, 1f), new Vector2(9f, 9f));
            TerrainLayer layer2 = EnsureTerrainLayer(
                SrcTerrainLayer2, TerrainDir + "/Ground_Layer_02_TacticalEarth.terrainlayer",
                new Color(0.52f, 0.43f, 0.31f, 1f), new Vector2(7f, 7f));

            Material urpTerrain = AssetDatabase.LoadAssetAtPath<Material>(MatUrpTerrain);
            Terrain[] terrains = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Dictionary<TerrainData, TerrainData> sceneCopies = new Dictionary<TerrainData, TerrainData>();
            HashSet<TerrainData> handled = new HashSet<TerrainData>();
            int dataCount = 0;

            foreach (Terrain terrain in terrains)
            {
                if (!terrain || !terrain.terrainData) continue;
                TerrainData source = terrain.terrainData;
                TerrainData td = source;
                string sourcePath = AssetDatabase.GetAssetPath(source);
                if (!sourcePath.StartsWith("Assets/_Game/", StringComparison.Ordinal))
                {
                    if (!sceneCopies.TryGetValue(source, out td))
                    {
                        string sourceGuid = AssetDatabase.AssetPathToGUID(sourcePath);
                        string copyPath = TerrainDir + "/" + ctx.Scene.name + "_" + sourceGuid + ".asset";
                        td = AssetDatabase.LoadAssetAtPath<TerrainData>(copyPath);
                        if (!td)
                        {
                            td = UnityEngine.Object.Instantiate(source);
                            td.name = ctx.Scene.name + "_Terrain";
                            AssetDatabase.CreateAsset(td, copyPath);
                        }
                        sceneCopies.Add(source, td);
                    }
                    terrain.terrainData = td;
                    TerrainCollider terrainCollider = terrain.GetComponent<TerrainCollider>();
                    if (terrainCollider) terrainCollider.terrainData = td;
                    EditorUtility.SetDirty(terrain);
                    if (terrainCollider) EditorUtility.SetDirty(terrainCollider);
                }
                if (handled.Add(td))
                {
                    if (layer1 != null && layer2 != null)
                    {
                        SerializedObject so = new SerializedObject(td);
                        SerializedProperty arr = so.FindProperty("m_TerrainLayers");
                        if (arr != null && arr.isArray)
                        {
                            arr.arraySize = 2;
                            arr.GetArrayElementAtIndex(0).objectReferenceValue = layer1;
                            arr.GetArrayElementAtIndex(1).objectReferenceValue = layer2;
                            so.ApplyModifiedPropertiesWithoutUndo();
                        }
                        EditorUtility.SetDirty(td);
                    }
                    dataCount++;
                }

                if (urpTerrain != null && terrain.materialTemplate != urpTerrain)
                {
                    terrain.materialTemplate = urpTerrain;
                    EditorUtility.SetDirty(terrain);
                    if (PrefabUtility.IsPartOfPrefabInstance(terrain.gameObject))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(terrain);
                }
            }

            ctx.Notes.AppendLine(string.Format("  terrain: tiles={0} terrainDatas={1} layer1RemapMax={2} layer2RemapMax={3}",
                terrains.Length, dataCount,
                layer1 != null ? layer1.diffuseRemapMax.ToString() : "null",
                layer2 != null ? layer2.diffuseRemapMax.ToString() : "null"));

            GameObject plane = GameObject.Find("Plane");
            if (plane != null)
            {
                Renderer pr = plane.GetComponent<Renderer>();
                ctx.Notes.AppendLine("  existing 'Plane' material=" + (pr && pr.sharedMaterial ? pr.sharedMaterial.name : "none"));
            }

            AssetDatabase.SaveAssets();
        }

        private static TerrainLayer EnsureTerrainLayer(string sourcePath, string targetPath, Color remapMax, Vector2 tileSize)
        {
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(targetPath);
            if (layer == null)
            {
                if (AssetDatabase.LoadAssetAtPath<TerrainLayer>(sourcePath) == null)
                {
                    Debug.LogWarning("[VisualStandard] Missing source terrain layer: " + sourcePath);
                    return null;
                }

                if (!AssetDatabase.CopyAsset(sourcePath, targetPath))
                {
                    TerrainLayer src = AssetDatabase.LoadAssetAtPath<TerrainLayer>(sourcePath);
                    layer = new TerrainLayer { diffuseTexture = src.diffuseTexture, normalMapTexture = src.normalMapTexture };
                    AssetDatabase.CreateAsset(layer, targetPath);
                }
                else
                {
                    layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(targetPath);
                }
            }

            if (layer == null) return null;

            // Kill the neon green: remap the diffuse texture to a matte olive / earth range.
            layer.diffuseRemapMin = new Color(0f, 0f, 0f, 0f);
            layer.diffuseRemapMax = remapMax;
            layer.tileSize = tileSize;
            layer.tileOffset = Vector2.zero;
            layer.smoothness = 0.03f;
            layer.metallic = 0f;
            layer.normalScale = 1f;
            EditorUtility.SetDirty(layer);
            AssetDatabase.SaveAssets();
            return layer;
        }

        private static void UpdateLevelConfigL09(Ctx ctx)
        {
            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(ConfigL09);
            if (config == null)
            {
                ctx.Notes.AppendLine("  LevelConfig_09 not found");
                return;
            }
            config.displayTitle = "B\u00D6L\u00DCM 9: ORMAN SIRTI";
            config.objectiveSummary = "Ba\u015Flang\u0131\u00E7 siperinden ara mevziye ilerle; d\u00FC\u015Fman timlerini etkisiz hale getir.";
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            ctx.Notes.AppendLine("  LevelConfig_09 updated: " + config.displayTitle + " | " + config.objectiveSummary);
        }

        // ------------------------------------------------------------------
        // Terrain sampling + clearance helpers
        // ------------------------------------------------------------------
        private static bool TryTerrainHeight(float x, float z, out float y)
        {
            y = 0f;
            bool found = false;
            float best = float.NegativeInfinity;

            Terrain[] terrains = Terrain.activeTerrains;
            if (terrains != null)
            {
                foreach (Terrain t in terrains)
                {
                    if (!t || !t.terrainData) continue;
                    Vector3 tp = t.transform.position;
                    Vector3 size = t.terrainData.size;
                    if (x < tp.x || x > tp.x + size.x || z < tp.z || z > tp.z + size.z) continue;
                    float h = tp.y + t.SampleHeight(new Vector3(x, 0f, z));
                    if (h > best) { best = h; found = true; }
                }
            }

            if (!found)
            {
                RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, 250f, z), Vector3.down, 420f, ~0, QueryTriggerInteraction.Ignore);
                foreach (RaycastHit h in hits)
                {
                    if (h.collider is TerrainCollider && h.point.y > best)
                    {
                        best = h.point.y;
                        found = true;
                    }
                }
            }

            if (!found || best < 0.5f) return false;
            y = best;
            return true;
        }

        private static bool SlopeOk(float x, float z, float centerY, float slopeLimit)
        {
            float min = centerY, max = centerY;
            float[] ox = { 2f, -2f, 0f, 0f };
            float[] oz = { 0f, 0f, 2f, -2f };
            for (int i = 0; i < 4; i++)
            {
                if (TryTerrainHeight(x + ox[i], z + oz[i], out float h))
                {
                    if (h < min) min = h;
                    if (h > max) max = h;
                }
            }
            return (max - min) <= slopeLimit;
        }

        private static bool IsSpotFree(Ctx ctx, float x, float z, float y, float clearance)
        {
            foreach (Vector3 tp in ExistingTreePositions)
            {
                float dx = x - tp.x, dz = z - tp.z;
                float lim = clearance + 0.6f;
                if (dx * dx + dz * dz < lim * lim)
                    return false;
            }

            Collider[] hits = Physics.OverlapSphere(new Vector3(x, y + 0.6f, z), clearance, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider col in hits)
            {
                if (!col) continue;
                if (col is TerrainCollider) continue;
                if (ctx.Root != null && col.transform.IsChildOf(ctx.Root)) continue;
                Bounds b = col.bounds;
                if (b.size.x > 25f || b.size.z > 25f) continue; // large ground / demo plane
                if (b.size.y < 0.04f) continue;                  // thin decals / markings
                if (b.max.y < y + 0.2f) continue;                // below local ground
                return false;
            }
            return true;
        }

        private static bool FindTerrainSpot(Ctx ctx, Vector3 ideal, float clearance, float slopeLimit,
            out Vector3 pos, out float groundY, int maxRing = 7)
        {
            pos = ideal;
            groundY = 0f;
            const float step = 1.6f;
            for (int ring = 0; ring <= maxRing; ring++)
            {
                int samples = ring == 0 ? 1 : 8;
                for (int i = 0; i < samples; i++)
                {
                    float a = (i / (float)samples) * Mathf.PI * 2f;
                    float cx = ideal.x + Mathf.Cos(a) * ring * step;
                    float cz = ideal.z + Mathf.Sin(a) * ring * step;
                    if (!TryTerrainHeight(cx, cz, out float gy)) continue;
                    if (!SlopeOk(cx, cz, gy, slopeLimit)) continue;
                    if (!IsSpotFree(ctx, cx, cz, gy, clearance)) continue;
                    pos = new Vector3(cx, gy, cz);
                    groundY = gy;
                    return true;
                }
            }
            return false;
        }

        private static bool TryPlaceOnTerrain(Ctx ctx, string prefabPath, Vector3 ideal, float yaw, float scale,
            float clearance, float slopeLimit, float sink, bool collider, float targetHeight = 0f, float maxFootprint = 0f)
        {
            if (!FindTerrainSpot(ctx, ideal, clearance, slopeLimit, out Vector3 p, out float gy))
            {
                ctx.Skipped++;
                ctx.Notes.AppendLine("  no terrain spot for " + Path.GetFileName(prefabPath) + " near " + ideal.ToString("F1"));
                return false;
            }
            PlacePrefab(ctx, prefabPath, p.x, p.z, yaw, scale, gy, sink, collider, targetHeight, maxFootprint);
            return true;
        }

        private static bool TrySandbagWallOnTerrain(Ctx ctx, string name, Vector3 ideal, float yaw, float length,
            float clearance, float slopeLimit)
        {
            if (!FindTerrainSpot(ctx, ideal, clearance, slopeLimit, out Vector3 p, out float gy))
            {
                ctx.Skipped++;
                ctx.Notes.AppendLine("  no terrain spot for " + name + " near " + ideal.ToString("F1"));
                return false;
            }
            BuildSandbagWall(ctx, name, p.x, p.z, yaw, length, gy);
            return true;
        }

        // ------------------------------------------------------------------
        // Stop 1: hilltop start defence / observation nest around the player
        // ------------------------------------------------------------------
        private static void BuildHilltopDefense(Ctx ctx, Vector3 playerPos, Vector3 dir)
        {
            float approachDeg = AngleDeg(dir);
            Vector3 P = new Vector3(playerPos.x, 0f, playerPos.z);

            // Arc of sandbag walls facing the enemy approach, >= 5.6 m from spawn.
            float[] arcOffsets = { -52f, -22f, 12f, 42f };
            for (int i = 0; i < arcOffsets.Length; i++)
            {
                float a = (approachDeg + arcOffsets[i]) * Mathf.Deg2Rad;
                Vector3 ideal = new Vector3(P.x + Mathf.Cos(a) * 5.8f, 0f, P.z + Mathf.Sin(a) * 5.8f);
                float yaw = 90f - (approachDeg + arcOffsets[i]);
                TrySandbagWallOnTerrain(ctx, "Hilltop_Sandbag_" + i, ideal, yaw, 2.8f, 1.25f, 2.4f);
            }

            // Flanking rocks give real cover without closing the firing gap.
            float[] rockOffsets = { -82f, 78f };
            for (int i = 0; i < rockOffsets.Length; i++)
            {
                float a = (approachDeg + rockOffsets[i]) * Mathf.Deg2Rad;
                Vector3 ideal = new Vector3(P.x + Mathf.Cos(a) * 6.6f, 0f, P.z + Mathf.Sin(a) * 6.6f);
                TryPlaceOnTerrain(ctx, i == 0 ? RockGeneric : RockPile, ideal, approachDeg + 40f + i * 70f,
                    1.15f, 1.3f, 2.6f, 0.12f, true);
            }

            // Log cover on the left flank.
            float aLog = (approachDeg - 64f) * Mathf.Deg2Rad;
            Vector3 logIdeal = new Vector3(P.x + Mathf.Cos(aLog) * 6.4f, 0f, P.z + Mathf.Sin(aLog) * 6.4f);
            TryPlaceOnTerrain(ctx, PineLogs, logIdeal, approachDeg + 90f, 1.05f, 1.2f, 2.6f, 0.08f, true);

            // Ammo crate + barrel behind the player (rear of the nest).
            float aBack = (approachDeg + 150f) * Mathf.Deg2Rad;
            Vector3 backIdeal = new Vector3(P.x + Mathf.Cos(aBack) * 4.0f, 0f, P.z + Mathf.Sin(aBack) * 4.0f);
            TryPlaceOnTerrain(ctx, Box003, backIdeal, approachDeg + 20f, 0.95f, 1.0f, 2.4f, 0.04f, true);

            float aBack2 = (approachDeg - 150f) * Mathf.Deg2Rad;
            Vector3 barrelIdeal = new Vector3(P.x + Mathf.Cos(aBack2) * 4.0f, 0f, P.z + Mathf.Sin(aBack2) * 4.0f);
            TryPlaceOnTerrain(ctx, Barrel005, barrelIdeal, 15f, 1.0f, 0.9f, 2.4f, 0.04f, true);
        }

        // ------------------------------------------------------------------
        // Stop 2: mid-slope intermediate position
        // ------------------------------------------------------------------
        private static void BuildMidSlopeCover(Ctx ctx, Vector3 playerPos, Vector3 dir)
        {
            Vector3 right = RightOf(dir);
            float approachDeg = AngleDeg(dir);
            Vector3 P = new Vector3(playerPos.x, 0f, playerPos.z);
            Vector3 ideal = P + dir * 22f;
            float wallYaw = 90f - approachDeg;

            TrySandbagWallOnTerrain(ctx, "MidSlope_Sandbag", ideal + right * 2.6f, wallYaw, 2.8f, 1.6f, 2.8f);
            TryPlaceOnTerrain(ctx, PineLogs, ideal - right * 3.0f, approachDeg, 1.1f, 1.3f, 2.8f, 0.08f, true);
            TryPlaceOnTerrain(ctx, RockGeneric, ideal + right * 5.8f, approachDeg + 55f, 1.3f, 1.4f, 3.0f, 0.14f, true);
            TryPlaceOnTerrain(ctx, RockPile, ideal - right * 6.0f - dir * 1.5f, approachDeg + 140f, 1.25f, 1.5f, 3.0f, 0.15f, true);
            TryPlaceOnTerrain(ctx, RockGeneric, ideal - dir * 3.5f + right * 0.5f, approachDeg + 210f, 1.0f, 1.3f, 3.0f, 0.12f, true);
            TryPlaceOnTerrain(ctx, Box005, ideal - dir * 1.0f - right * 1.4f, approachDeg + 30f, 0.9f, 1.0f, 2.8f, 0.04f, true);
        }

        // ------------------------------------------------------------------
        // Stop 3: enemy-held camp / target area on the enemy side
        // ------------------------------------------------------------------
        private static void BuildEnemyCamp(Ctx ctx, Vector3 playerPos, Vector3 dir)
        {
            Vector3 right = RightOf(dir);
            float approachDeg = AngleDeg(dir);
            Vector3 P = new Vector3(playerPos.x, 0f, playerPos.z);

            float[] distances = { 41f, 37f, 45f, 33f };
            Vector3 camp = Vector3.zero;
            bool campFound = false;
            for (int i = 0; i < distances.Length && !campFound; i++)
            {
                Vector3 ideal = P + dir * distances[i];
                if (FindTerrainSpot(ctx, ideal, 4.2f, 3.4f, out Vector3 p, out float gy, 8))
                {
                    camp = new Vector3(p.x, 0f, p.z);
                    campFound = true;
                    ctx.Notes.AppendLine("  enemy camp center=" + p.ToString("F1") + " dist=" + distances[i]);
                }
            }
            if (!campFound)
            {
                Vector3 ideal = P + dir * 38f;
                if (TryTerrainHeight(ideal.x, ideal.z, out float gy) && IsSpotFree(ctx, ideal.x, ideal.z, gy, 2.5f))
                {
                    camp = new Vector3(ideal.x, 0f, ideal.z);
                    campFound = true;
                    ctx.Notes.AppendLine("  enemy camp center(fallback)=" + ideal.ToString("F1"));
                }
            }
            if (!campFound)
            {
                ctx.Skipped++;
                ctx.Notes.AppendLine("  enemy camp skipped: no valid terrain on approach side");
                return;
            }

            float wallYaw = 90f - approachDeg;

            // Tents + command post + watch tower = clear downhill landmark.
            TryPlaceOnTerrain(ctx, Tent002, camp + dir * 1.5f - right * 4.0f, approachDeg + 25f, 1.0f, 2.6f, 3.2f, 0.06f, true);
            TryPlaceOnTerrain(ctx, Tent010, camp + dir * 2.5f + right * 4.2f, approachDeg - 30f, 1.0f, 2.6f, 3.2f, 0.06f, true);
            TryPlaceOnTerrain(ctx, Radiostation001, camp + dir * 6.5f + right * 0.5f, approachDeg + 180f, 1.0f, 2.2f, 3.2f, 0.06f, true);
            TryPlaceOnTerrain(ctx, Tower003, camp + dir * 9.0f - right * 6.5f, approachDeg, 1.0f, 2.4f, 3.4f, 0.06f, true);

            // Supplies.
            TryPlaceOnTerrain(ctx, Box003, camp + dir * 0.5f - right * 0.8f, approachDeg + 15f, 1.0f, 1.1f, 3.0f, 0.04f, true);
            TryPlaceOnTerrain(ctx, Box022, camp - dir * 1.0f + right * 1.0f, approachDeg - 20f, 1.0f, 1.1f, 3.0f, 0.04f, true);
            TryPlaceOnTerrain(ctx, Box005, camp - dir * 0.2f - right * 1.8f, approachDeg + 40f, 1.0f, 1.1f, 3.0f, 0.04f, true);
            TryPlaceOnTerrain(ctx, Barrel005, camp - dir * 1.5f + right * 2.2f, 20f, 1.0f, 1.0f, 3.0f, 0.04f, true);
            TryPlaceOnTerrain(ctx, Barrel005, camp + dir * 1.8f - right * 2.6f, 55f, 1.0f, 1.0f, 3.0f, 0.04f, true);

            // Target boards facing uphill (towards the player).
            TryPlaceOnTerrain(ctx, Target001, camp - dir * 4.0f - right * 3.0f, approachDeg + 180f, 1.0f, 1.1f, 3.2f, 0.04f, true);
            TryPlaceOnTerrain(ctx, Target001, camp - dir * 4.6f + right * 2.6f, approachDeg + 180f, 1.0f, 1.1f, 3.2f, 0.04f, true);

            // Perimeter facing the hilltop: barriers, hedgehogs, sandbag posts.
            TryPlaceOnTerrain(ctx, Barrier006, camp - dir * 6.0f - right * 2.8f, wallYaw, 1.0f, 1.5f, 3.2f, 0.04f, true);
            TryPlaceOnTerrain(ctx, Barrier006, camp - dir * 6.0f + right * 3.0f, wallYaw, 1.0f, 1.5f, 3.2f, 0.04f, true);
            TryPlaceOnTerrain(ctx, Hedgehog, camp - dir * 6.5f - right * 6.0f, approachDeg + 20f, 1.05f, 1.4f, 3.2f, 0.04f, true);
            TryPlaceOnTerrain(ctx, Hedgehog, camp - dir * 6.5f + right * 6.0f, approachDeg - 20f, 1.05f, 1.4f, 3.2f, 0.04f, true);
            TrySandbagWallOnTerrain(ctx, "EnemyCamp_Sandbag_W", camp - dir * 5.4f - right * 7.4f, wallYaw, 2.8f, 1.5f, 3.2f);
            TrySandbagWallOnTerrain(ctx, "EnemyCamp_Sandbag_E", camp - dir * 5.4f + right * 7.6f, wallYaw, 2.8f, 1.5f, 3.2f);

            ctx.Notes.AppendLine(string.Format("  enemy camp dir={0} right={1}", dir.ToString("F2"), right.ToString("F2")));
        }

        // ------------------------------------------------------------------
        // Foliage / rock clusters reinforcing real cover along the approach
        // ------------------------------------------------------------------
        private static void BuildFoliageClusters(Ctx ctx, Vector3 playerPos, Vector3 dir)
        {
            Vector3 right = RightOf(dir);
            Vector3 P = new Vector3(playerPos.x, 0f, playerPos.z);
            float[] dists = { 14f, 20f, 28f, 36f, 46f };

            for (int i = 0; i < dists.Length; i++)
            {
                float d = dists[i];
                for (int s = -1; s <= 1; s += 2)
                {
                    float side = s;
                    float latTree = (9.0f + (i % 3) * 1.2f) * side;
                    Vector3 treeIdeal = P + dir * d + right * latTree;
                    string tree = ((i + (s > 0 ? 1 : 0)) % 3 == 0) ? PineDead : PineGreen;
                    TryPlaceOnTerrain(ctx, tree, treeIdeal, (i * 67f + (s > 0 ? 35f : 10f)) % 360f,
                        1.08f + (i % 3) * 0.12f, 1.4f, 3.4f, 0.08f, false);

                    float latRock = (7.0f + ((i + 1) % 3) * 0.9f) * side;
                    Vector3 rockIdeal = P + dir * (d + 2f) + right * latRock;
                    string rock = ((i + (s > 0 ? 1 : 0)) % 2 == 0) ? RockGeneric : RockPile;
                    TryPlaceOnTerrain(ctx, rock, rockIdeal, (i * 83f + (s > 0 ? 120f : 300f)) % 360f,
                        1.12f + (i % 2) * 0.14f, 1.4f, 3.4f, 0.14f, true);

                    Vector3 shrubIdeal = P + dir * (d + 1f) + right * ((11.6f + (i % 2) * 0.8f) * side);
                    TryPlaceOnTerrain(ctx, ShrubGreen, shrubIdeal, (i * 47f + (s > 0 ? 60f : 200f)) % 360f,
                        1.05f, 1.2f, 3.6f, 0.06f, false);
                }
            }
        }
    }
}
#endif
