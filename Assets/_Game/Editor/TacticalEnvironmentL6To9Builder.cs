#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    public static class TacticalEnvironmentL6To9Builder
    {
        private const string RootName = "TacticalEnv_Overhaul";

        // Verified scene paths
        private const string SceneL6 = "Assets/_Game/Scenes/Level06_ConvoyInfantry.unity";
        private const string SceneL7 = "Assets/_Game/Scenes/Level07_CombinedArms.unity";
        private const string SceneL8 = "Assets/_Game/Scenes/Level08_HangarRaid.unity";
        private const string SceneL9 = "Assets/_Game/Scenes/test-scene.unity";

        // Verified prefab paths (Polytope Environments & Village)
        private const string PineGreen = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_green.prefab";
        private const string PineDead = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_dead.prefab";
        private const string PineLogs = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_logs.prefab";
        private const string PineStump = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_stump.prefab";
        private const string ShrubGreen = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Shrubs/PT_Generic_Shrub_01_green.prefab";
        private const string RockGeneric = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab";
        private const string RockPile = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_River_Rock_Pile_02.prefab";
        private const string WoodFence = "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_01.prefab";

        // Verified prefab paths (Military_Free)
        private const string Tent002 = "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tent_002.prefab";
        private const string Tower003 = "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tower_003.prefab";
        private const string Radiostation001 = "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Radiostation_001.prefab";
        private const string Barrier004 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_004.prefab";
        private const string Barrier006 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab";
        private const string Barrier007 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_007.prefab";
        private const string Barrier008 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_008.prefab";
        private const string Hedgehog001 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Hedgehog_001.prefab";
        private const string Box003 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab";
        private const string Box005 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_005.prefab";
        private const string Barrel005 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrel_005.prefab";

        // Safety & scale caps
        private const float MaxRockScale = 1.9f;
        private const float MaxTreeScale = 1.55f;
        private const float MaxMilitaryScale = 1.25f;
        private const float EntityExclusionRadius = 2.4f;
        private const float RaycastStartY = 120f;
        private const float RaycastMaxDistance = 240f;

        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>(24);
        private static readonly List<Vector3> CachedExclusionCenters = new List<Vector3>(64);

        [MenuItem("Tools/MobileTacticalFPS/Rebuild Clean Environments (L6-L9)")]
        public static void RebuildCleanEnvironmentsMenu()
        {
            string summary = ApplyAll();
            Debug.Log(summary);
        }

        public static string ApplyAll()
        {
            PrefabCache.Clear();
            string previousScenePath = SceneManager.GetActiveScene().path;
            StringBuilder report = new StringBuilder();
            report.AppendLine("[TacticalEnvironmentL6To9Builder] Clean rebuild complete:");

            try
            {
                int l6Count = BuildScene(SceneL6, new Vector3(0.0f, 2.2f, 0.8f), BuildLevel6);
                report.AppendLine($"- Level 6 (Level06_ConvoyInfantry): {l6Count} props placed.");

                int l7Count = BuildScene(SceneL7, new Vector3(0.0f, 4.2f, 2.2f), BuildLevel7);
                report.AppendLine($"- Level 7 (Level07_CombinedArms): {l7Count} props placed.");

                int l8Count = BuildScene(SceneL8, new Vector3(-4.2f, 0.2f, -13.2f), BuildLevel8);
                report.AppendLine($"- Level 8 (Level08_HangarRaid): {l8Count} props placed (+ stealth guard orientation configured).");

                int l9Count = BuildScene(SceneL9, new Vector3(76.0f, 15.4f, -11.0f), BuildLevel9);
                report.AppendLine($"- Level 9 (test-scene): {l9Count} props placed.");

                AssetDatabase.SaveAssets();
            }
            finally
            {
                PrefabCache.Clear();
                CachedExclusionCenters.Clear();

                if (!string.IsNullOrEmpty(previousScenePath) && System.IO.File.Exists(previousScenePath))
                {
                    EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
                }
            }

            return report.ToString().TrimEnd();
        }

        private static int BuildScene(string scenePath, Vector3 fallbackPlayerPos, Func<Transform, Vector3, int> builder)
        {
            if (string.IsNullOrEmpty(scenePath) || !System.IO.File.Exists(scenePath))
            {
                Debug.LogWarning($"[TacticalEnvironmentL6To9Builder] Scene not found: {scenePath}");
                return 0;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            DestroyExistingRoots(scene);
            Physics.SyncTransforms();

            GameObject rootObj = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(rootObj, scene);
            rootObj.transform.SetParent(null, false);
            rootObj.transform.position = Vector3.zero;
            rootObj.transform.rotation = Quaternion.identity;
            rootObj.transform.localScale = Vector3.one;

            RefreshExclusionCenters();
            Vector3 playerPos = ResolvePlayerPosition(fallbackPlayerPos);

            int placedCount = builder(rootObj.transform, playerPos);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return placedCount;
        }

        private static void DestroyExistingRoots(Scene scene)
        {
            GameObject[] rootObjects = scene.GetRootGameObjects();
            for (int i = 0; i < rootObjects.Length; i++)
            {
                GameObject go = rootObjects[i];
                if (go != null && go.name == RootName)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        private static void RefreshExclusionCenters()
        {
            CachedExclusionCenters.Clear();
            MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null)
                {
                    continue;
                }

                string typeName = mb.GetType().Name;
                if (typeName == "EnemySoldierAI" || typeName == "HangarCaptureZone")
                {
                    CachedExclusionCenters.Add(mb.transform.position);
                }
            }
        }

        private static Vector3 ResolvePlayerPosition(Vector3 fallback)
        {
            GameObject taggedPlayer = GameObject.FindWithTag("Player");
            if (taggedPlayer != null)
            {
                return taggedPlayer.transform.position;
            }

            MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null)
                {
                    continue;
                }

                string goName = mb.gameObject.name;
                if (goName.Equals("Player", StringComparison.OrdinalIgnoreCase) ||
                    goName.IndexOf("PlayerController", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return mb.transform.position;
                }
            }

            return fallback;
        }

        // =====================================================================
        // LEVEL 6: Level06_ConvoyInfantry (~39 purposeful objects)
        // =====================================================================
        private static int BuildLevel6(Transform root, Vector3 playerPos)
        {
            const float roadZ = 26.0f;
            const float roadHalfWidth = 6.0f;
            int count = 0;

            // Player ridge flanks (Z = -1..3)
            count += Place(root, Barrier006, -5.5f, 2.5f, 12f, 1.0f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Barrier006, 5.5f, 2.5f, -12f, 1.0f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Box005, -6.8f, 0.5f, 18f, 1.0f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Barrel005, 6.8f, 0.5f, -20f, 1.0f, playerPos, roadZ, roadHalfWidth);

            // Mid-field tactical cover line (Z = 11..15) - 4 deliberate cover clusters
            count += Place(root, Barrier007, -16.0f, 12.5f, 10f, 1.05f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Box003, -17.8f, 11.4f, 26f, 1.0f, playerPos, roadZ, roadHalfWidth);

            count += Place(root, PineLogs, -6.0f, 13.5f, -12f, 1.15f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockGeneric, -8.2f, 14.2f, 35f, 1.35f, playerPos, roadZ, roadHalfWidth);

            count += Place(root, Barrier007, 6.0f, 13.0f, -8f, 1.05f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Box003, 7.8f, 12.0f, -22f, 1.0f, playerPos, roadZ, roadHalfWidth);

            count += Place(root, PineLogs, 16.0f, 12.2f, 15f, 1.2f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockGeneric, 18.2f, 13.6f, -40f, 1.45f, playerPos, roadZ, roadHalfWidth);

            // Far roadside & valley perimeter (Z = 33.5..52, keeping road Z=26 +/- 6m clear)
            count += Place(root, Tent002, -24.0f, 40.0f, 25f, 1.05f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Tent002, 24.0f, 42.0f, -25f, 1.05f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Tower003, 34.0f, 44.0f, -35f, 1.0f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Hedgehog001, -28.0f, 33.5f, 15f, 1.0f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Hedgehog001, 28.0f, 33.5f, -15f, 1.0f, playerPos, roadZ, roadHalfWidth);

            // 16 cleanly spaced pine trees (scale 1.0-1.45) framing the valley
            count += Place(root, PineGreen, -36.0f, 4.0f, 15f, 1.25f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, -32.0f, 13.0f, 70f, 1.35f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineDead, -24.0f, 15.0f, 130f, 1.15f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, -38.0f, 36.0f, 40f, 1.40f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, -30.0f, 46.0f, 95f, 1.30f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, -20.0f, 49.0f, 210f, 1.45f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, -10.0f, 47.0f, 165f, 1.20f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, -4.0f, 51.0f, 25f, 1.35f, playerPos, roadZ, roadHalfWidth);

            count += Place(root, PineGreen, 36.0f, 5.0f, 110f, 1.30f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 32.0f, 14.0f, 240f, 1.25f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineDead, 24.0f, 15.0f, 300f, 1.10f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 38.0f, 36.0f, 190f, 1.45f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 28.0f, 48.0f, 55f, 1.35f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 18.0f, 50.0f, 145f, 1.25f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 8.0f, 48.0f, 275f, 1.40f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 4.0f, 52.0f, 320f, 1.05f, playerPos, roadZ, roadHalfWidth);

            // 6 valley framing rocks (scale 1.1-1.6)
            count += Place(root, RockGeneric, -22.0f, 7.0f, 20f, 1.30f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockGeneric, 22.0f, 8.0f, 140f, 1.40f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockPile, -15.0f, 37.0f, 65f, 1.50f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockGeneric, 15.0f, 38.0f, 210f, 1.25f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockGeneric, -34.0f, 42.0f, 305f, 1.60f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockPile, 31.0f, 39.0f, 95f, 1.35f, playerPos, roadZ, roadHalfWidth);

            return count;
        }

        // =====================================================================
        // LEVEL 7: Level07_CombinedArms (~35 purposeful objects)
        // =====================================================================
        private static int BuildLevel7(Transform root, Vector3 playerPos)
        {
            const float roadZ = 30.0f;
            const float roadHalfWidth = 6.5f;
            int count = 0;

            // Ridge flanks (Z = -1..5)
            count += Place(root, Barrier006, -6.5f, 4.5f, 14f, 1.0f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Barrier006, 6.5f, 4.5f, -14f, 1.0f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Box005, -8.0f, 2.0f, 22f, 1.0f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Radiostation001, 8.2f, 1.0f, -30f, 1.0f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Barrel005, 7.2f, 3.2f, 10f, 1.0f, playerPos, roadZ, roadHalfWidth);

            // Canyon flanks & far ridge fortifications (road Z=30 +/- 6.5m clear)
            count += Place(root, Tower003, -34.0f, 44.0f, 30f, 1.0f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Tower003, 36.0f, 46.0f, -30f, 1.0f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Tent002, -18.0f, 42.0f, 20f, 1.05f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Tent002, 18.0f, 44.0f, -20f, 1.05f, playerPos, roadZ, roadHalfWidth);

            // Checkpoints
            count += Place(root, Barrier008, -22.0f, 21.0f, 18f, 1.05f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Barrier008, 22.0f, 21.0f, -18f, 1.05f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Hedgehog001, -30.0f, 38.0f, 12f, 1.05f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, Hedgehog001, 30.0f, 38.0f, -12f, 1.05f, playerPos, roadZ, roadHalfWidth);

            // 16 pine trees (scale 1.0-1.5) along canyon flanks & far ridge
            count += Place(root, PineGreen, -32.0f, 17.0f, 25f, 1.25f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineDead, -14.0f, 18.0f, 145f, 1.15f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineDead, 14.0f, 18.0f, 230f, 1.10f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 32.0f, 17.0f, 75f, 1.30f, playerPos, roadZ, roadHalfWidth);

            count += Place(root, PineGreen, -40.0f, 42.0f, 15f, 1.45f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, -36.0f, 51.0f, 105f, 1.35f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, -28.0f, 48.0f, 195f, 1.40f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, -22.0f, 53.0f, 275f, 1.20f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, -12.0f, 47.0f, 50f, 1.35f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, -5.0f, 52.0f, 160f, 1.50f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 4.0f, 53.0f, 310f, 1.40f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 12.0f, 48.0f, 85f, 1.25f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 24.0f, 52.0f, 215f, 1.45f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 30.0f, 49.0f, 130f, 1.30f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 38.0f, 53.0f, 40f, 1.35f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, PineGreen, 42.0f, 44.0f, 260f, 1.15f, playerPos, roadZ, roadHalfWidth);

            // 6 canyon rocks (scale 1.1-1.75) along the far ridge
            count += Place(root, RockGeneric, -26.0f, 40.0f, 30f, 1.45f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockPile, -10.0f, 41.0f, 110f, 1.25f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockGeneric, 0.0f, 45.0f, 195f, 1.60f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockPile, 10.0f, 41.0f, 250f, 1.30f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockGeneric, 26.0f, 42.0f, 75f, 1.75f, playerPos, roadZ, roadHalfWidth);
            count += Place(root, RockGeneric, 0.0f, 54.0f, 320f, 1.50f, playerPos, roadZ, roadHalfWidth);

            return count;
        }

        // =====================================================================
        // LEVEL 8: Level08_HangarRaid (Stealth lanes + fair guard orientation)
        // =====================================================================
        private static int BuildLevel8(Transform root, Vector3 playerPos)
        {
            const float noRoadZ = -1000f;
            int count = 0;

            // Left Stealth Lane (X = -11..-8)
            count += Place(root, Barrier007, -9.5f, -6.0f, 8f, 1.0f, playerPos, noRoadZ);
            count += Place(root, Box005, -10.5f, 0.5f, 15f, 1.05f, playerPos, noRoadZ);
            count += Place(root, Barrier007, -9.5f, 7.5f, -6f, 1.0f, playerPos, noRoadZ);
            count += Place(root, Barrel005, -10.5f, 14.5f, 25f, 1.0f, playerPos, noRoadZ);
            count += Place(root, Box003, -9.0f, 14.8f, -12f, 1.0f, playerPos, noRoadZ);

            // Right Stealth Lane (X = 8..11)
            count += Place(root, Barrier007, 9.5f, -6.0f, -8f, 1.0f, playerPos, noRoadZ);
            count += Place(root, Box003, 10.5f, 0.5f, -15f, 1.05f, playerPos, noRoadZ);
            count += Place(root, Barrier007, 9.5f, 7.5f, 6f, 1.0f, playerPos, noRoadZ);
            count += Place(root, Box005, 10.5f, 14.5f, -20f, 1.0f, playerPos, noRoadZ);
            count += Place(root, Barrel005, 9.0f, 14.8f, 18f, 1.0f, playerPos, noRoadZ);

            // Center Approach Cover (crouch-peek cover right after spawn)
            count += Place(root, Barrier006, -2.5f, -5.5f, 6f, 1.0f, playerPos, noRoadZ);
            count += Place(root, Barrier006, 2.5f, -2.5f, -6f, 1.0f, playerPos, noRoadZ);

            // Outer base perimeter (X = +/-22..32, Z = -18..44)
            count += Place(root, Tower003, -24.0f, 18.0f, 90f, 1.0f, playerPos, noRoadZ);
            count += Place(root, Tower003, 24.0f, 18.0f, -90f, 1.0f, playerPos, noRoadZ);
            count += Place(root, Tent002, -22.0f, -4.0f, 80f, 1.0f, playerPos, noRoadZ);
            count += Place(root, Tent002, 22.0f, -4.0f, -80f, 1.0f, playerPos, noRoadZ);
            count += Place(root, Radiostation001, 20.0f, 32.0f, -110f, 1.0f, playerPos, noRoadZ);

            // 16 neat perimeter pine trees (scale 1.0-1.45)
            count += Place(root, PineGreen, -28.0f, -16.0f, 20f, 1.25f, playerPos, noRoadZ);
            count += Place(root, PineGreen, -30.0f, -8.0f, 95f, 1.35f, playerPos, noRoadZ);
            count += Place(root, PineGreen, -28.0f, 4.0f, 175f, 1.20f, playerPos, noRoadZ);
            count += Place(root, PineGreen, -30.0f, 12.0f, 240f, 1.40f, playerPos, noRoadZ);
            count += Place(root, PineGreen, -28.0f, 26.0f, 45f, 1.30f, playerPos, noRoadZ);
            count += Place(root, PineGreen, -26.0f, 36.0f, 130f, 1.45f, playerPos, noRoadZ);
            count += Place(root, PineGreen, -20.0f, 42.0f, 290f, 1.15f, playerPos, noRoadZ);

            count += Place(root, PineGreen, 28.0f, -16.0f, 60f, 1.30f, playerPos, noRoadZ);
            count += Place(root, PineGreen, 30.0f, -8.0f, 150f, 1.20f, playerPos, noRoadZ);
            count += Place(root, PineGreen, 28.0f, 4.0f, 215f, 1.35f, playerPos, noRoadZ);
            count += Place(root, PineGreen, 30.0f, 12.0f, 310f, 1.25f, playerPos, noRoadZ);
            count += Place(root, PineGreen, 28.0f, 26.0f, 80f, 1.40f, playerPos, noRoadZ);
            count += Place(root, PineGreen, 26.0f, 36.0f, 195f, 1.30f, playerPos, noRoadZ);
            count += Place(root, PineGreen, 20.0f, 42.0f, 15f, 1.45f, playerPos, noRoadZ);

            count += Place(root, PineGreen, -8.0f, 43.0f, 110f, 1.25f, playerPos, noRoadZ);
            count += Place(root, PineGreen, 8.0f, 43.0f, 260f, 1.35f, playerPos, noRoadZ);

            // 4 normal perimeter rocks (scale 1.1-1.5)
            count += Place(root, RockGeneric, -24.0f, -12.0f, 35f, 1.25f, playerPos, noRoadZ);
            count += Place(root, RockGeneric, 24.0f, -12.0f, 155f, 1.35f, playerPos, noRoadZ);
            count += Place(root, RockPile, -24.0f, 30.0f, 240f, 1.45f, playerPos, noRoadZ);
            count += Place(root, RockGeneric, 25.0f, 38.0f, 85f, 1.20f, playerPos, noRoadZ);

            // Guard initial orientation & stealth parameters fix
            ConfigureLevel8StealthGuards();

            return count;
        }

        private static void ConfigureLevel8StealthGuards()
        {
            MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
            List<MonoBehaviour> guards = new List<MonoBehaviour>(16);

            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb != null && mb.GetType().Name == "EnemySoldierAI")
                {
                    guards.Add(mb);
                }
            }

            // Deterministic ordering so alternating 70 / -70 yaw is stable across rebuilds
            guards.Sort((a, b) =>
            {
                int zCmp = a.transform.position.z.CompareTo(b.transform.position.z);
                return zCmp != 0 ? zCmp : a.transform.position.x.CompareTo(b.transform.position.x);
            });

            int frontGuardIndex = 0;
            for (int i = 0; i < guards.Count; i++)
            {
                MonoBehaviour guard = guards[i];
                if (guard.transform.position.z < 12.0f)
                {
                    float yaw = (frontGuardIndex % 2 == 0) ? 70.0f : -70.0f;
                    guard.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    EditorUtility.SetDirty(guard.transform);
                    frontGuardIndex++;
                }

                SerializedObject so = new SerializedObject(guard);
                SetSerializedBool(so, guard, "stealthModeEnabled", true);
                SetSerializedFloat(so, guard, "stealthFov", 88.0f);
                SetSerializedFloat(so, guard, "stealthSightRange", 20.0f);
                SetSerializedFloat(so, guard, "detectionFillRate", 0.55f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(guard);
            }
        }

        // =====================================================================
        // LEVEL 9: test-scene ("BÖLÜM 9: ORMAN HAREKATI", ~50 purposeful objects)
        // =====================================================================
        private static int BuildLevel9(Transform root, Vector3 playerPos)
        {
            const float noRoadZ = -1000f;
            const float minPlayerDist = 5.5f;
            int count = 0;

            // Player immediate tactical cover (X = 65..84, Z = -20..-6, >= 5.5m from (76, -11))
            count += Place(root, Barrier006, 69.5f, -10.5f, 90f, 1.0f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineLogs, 72.0f, -17.5f, 20f, 1.15f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, Box005, 79.0f, -16.5f, -15f, 1.0f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, RockGeneric, 68.5f, -16.0f, 45f, 1.40f, playerPos, noRoadZ, 6.0f, minPlayerDist);

            // 30 deliberately placed forest pines forming natural glades & sightline breaks (X = 24..128, Z = -64..-8)
            count += Place(root, PineGreen, 26.0f, -14.0f, 20f, 1.35f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 28.0f, -28.0f, 85f, 1.45f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineDead, 25.0f, -44.0f, 140f, 1.20f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 30.0f, -58.0f, 210f, 1.50f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 36.0f, -20.0f, 305f, 1.30f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 38.0f, -46.0f, 55f, 1.40f, playerPos, noRoadZ, 6.0f, minPlayerDist);

            count += Place(root, PineGreen, 46.0f, -12.0f, 125f, 1.25f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 48.0f, -24.0f, 190f, 1.45f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineDead, 46.0f, -54.0f, 265f, 1.15f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 54.0f, -38.0f, 35f, 1.55f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 56.0f, -16.0f, 95f, 1.30f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 58.0f, -60.0f, 165f, 1.40f, playerPos, noRoadZ, 6.0f, minPlayerDist);

            count += Place(root, PineGreen, 64.0f, -26.0f, 235f, 1.35f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 66.0f, -44.0f, 315f, 1.45f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineDead, 72.0f, -34.0f, 60f, 1.20f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 76.0f, -52.0f, 130f, 1.50f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 82.0f, -24.0f, 200f, 1.30f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 84.0f, -40.0f, 280f, 1.40f, playerPos, noRoadZ, 6.0f, minPlayerDist);

            count += Place(root, PineGreen, 88.0f, -14.0f, 40f, 1.25f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 90.0f, -58.0f, 115f, 1.55f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 94.0f, -28.0f, 185f, 1.35f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineDead, 102.0f, -18.0f, 250f, 1.15f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 106.0f, -34.0f, 325f, 1.45f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 108.0f, -56.0f, 70f, 1.40f, playerPos, noRoadZ, 6.0f, minPlayerDist);

            count += Place(root, PineGreen, 114.0f, -12.0f, 145f, 1.30f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 116.0f, -26.0f, 220f, 1.50f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 118.0f, -46.0f, 295f, 1.35f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineDead, 122.0f, -62.0f, 15f, 1.20f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 126.0f, -20.0f, 105f, 1.45f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineGreen, 126.0f, -38.0f, 175f, 1.30f, playerPos, noRoadZ, 6.0f, minPlayerDist);

            // 10 natural tactical cover points spaced through the mid-field
            count += Place(root, PineLogs, 60.0f, -20.0f, 35f, 1.15f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, RockGeneric, 52.0f, -28.0f, 120f, 1.45f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, RockPile, 62.0f, -36.0f, 210f, 1.35f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, ShrubGreen, 56.0f, -44.0f, 45f, 1.15f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineLogs, 40.0f, -38.0f, -25f, 1.20f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, RockGeneric, 76.0f, -28.0f, 80f, 1.55f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, RockPile, 86.0f, -32.0f, 165f, 1.40f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, ShrubGreen, 78.0f, -44.0f, 290f, 1.20f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, PineLogs, 92.0f, -40.0f, 50f, 1.15f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, RockGeneric, 108.0f, -42.0f, 195f, 1.65f, playerPos, noRoadZ, 6.0f, minPlayerDist);

            // 2 woodland camp landmarks
            count += Place(root, Tent002, 42.0f, -32.0f, 45f, 1.05f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, Box003, 45.2f, -30.5f, 30f, 1.0f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, Barrel005, 44.4f, -33.6f, -15f, 1.0f, playerPos, noRoadZ, 6.0f, minPlayerDist);

            count += Place(root, Tent002, 98.0f, -46.0f, -55f, 1.05f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, Box003, 94.8f, -44.5f, -40f, 1.0f, playerPos, noRoadZ, 6.0f, minPlayerDist);
            count += Place(root, Barrel005, 95.6f, -47.6f, 20f, 1.0f, playerPos, noRoadZ, 6.0f, minPlayerDist);

            return count;
        }

        // =====================================================================
        // CORE PLACEMENT, GROUND SNAPPING & SAFETY HELPERS
        // =====================================================================
        private static int Place(
            Transform root,
            string prefabPath,
            float x,
            float z,
            float yawDeg,
            float scale,
            Vector3 playerPos,
            float roadZ,
            float roadHalfWidth = 6.0f,
            float minPlayerDist = 5.0f,
            float sinkOffset = 0.03f)
        {
            return PlaceProp(root, prefabPath, x, z, yawDeg, scale, playerPos, roadZ, roadHalfWidth, minPlayerDist, sinkOffset) ? 1 : 0;
        }

        private static bool PlaceProp(
            Transform root,
            string prefabPath,
            float x,
            float z,
            float yawDeg,
            float scale,
            Vector3 playerPos,
            float roadZ,
            float roadHalfWidth = 6.0f,
            float minPlayerDist = 5.0f,
            float sinkOffset = 0.03f)
        {
            // 1. Player safety clearance
            float dxPlayer = x - playerPos.x;
            float dzPlayer = z - playerPos.z;
            if ((dxPlayer * dxPlayer + dzPlayer * dzPlayer) < (minPlayerDist * minPlayerDist))
            {
                return false;
            }

            // 2. Enemy & capture zone exclusion clearance
            float entityExclSq = EntityExclusionRadius * EntityExclusionRadius;
            for (int i = 0; i < CachedExclusionCenters.Count; i++)
            {
                Vector3 center = CachedExclusionCenters[i];
                float dx = x - center.x;
                float dz = z - center.z;
                if ((dx * dx + dz * dz) < entityExclSq)
                {
                    return false;
                }
            }

            // 3. Convoy road exclusion clearance
            if (roadZ > -900f && Mathf.Abs(z - roadZ) < roadHalfWidth)
            {
                return false;
            }

            // 4. Load verified prefab
            GameObject prefab = LoadPrefabCached(prefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[TacticalEnvironmentL6To9Builder] Missing prefab at path: {prefabPath}");
                return false;
            }

            // 5. Enforce realistic scale caps
            float clampedScale = ClampScaleForPrefab(prefabPath, scale);

            // 6. Find exact static ground/terrain height
            float groundY = SampleStaticGroundY(root, x, z);

            // 7. Instantiate prefab under root
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (instance == null)
            {
                return false;
            }

            instance.transform.SetParent(root, false);
            instance.transform.position = new Vector3(x, groundY, z);
            instance.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            instance.transform.localScale = Vector3.one * clampedScale;

            // 8. Align bottom of combined world bounds flush with ground minus sinkOffset
            if (TryComputeWorldRendererBounds(instance, out Bounds combinedBounds))
            {
                Vector3 alignedPos = instance.transform.position;
                alignedPos.y += (groundY - combinedBounds.min.y) - sinkOffset;
                instance.transform.position = alignedPos;
            }

            // 9. Ensure tactical cover & structure props have a collider (skip tiny shrubs)
            EnsureCoverColliderIfNeeded(instance, prefabPath);

            return true;
        }

        private static GameObject LoadPrefabCached(string prefabPath)
        {
            if (PrefabCache.TryGetValue(prefabPath, out GameObject cached))
            {
                return cached;
            }

            GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            PrefabCache[prefabPath] = loaded;
            return loaded;
        }

        private static float ClampScaleForPrefab(string prefabPath, float requestedScale)
        {
            float clamped = Mathf.Max(0.25f, requestedScale);

            if (prefabPath == RockGeneric || prefabPath == RockPile)
            {
                return Mathf.Min(clamped, MaxRockScale);
            }

            if (prefabPath == PineGreen || prefabPath == PineDead || prefabPath == PineLogs || prefabPath == PineStump)
            {
                return Mathf.Min(clamped, MaxTreeScale);
            }

            if (prefabPath.StartsWith("Assets/ThirdParty/Military_Free/", StringComparison.Ordinal))
            {
                return Mathf.Min(clamped, MaxMilitaryScale);
            }

            return Mathf.Min(clamped, MaxTreeScale);
        }

        private static float SampleStaticGroundY(Transform overhaulRoot, float x, float z)
        {
            Vector3 origin = new Vector3(x, RaycastStartY, z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, RaycastMaxDistance, ~0, QueryTriggerInteraction.Ignore);

            bool foundValidHit = false;
            float highestY = float.NegativeInfinity;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || ShouldIgnoreGroundCollider(col, overhaulRoot))
                {
                    continue;
                }

                if (hits[i].point.y > highestY)
                {
                    highestY = hits[i].point.y;
                    foundValidHit = true;
                }
            }

            if (foundValidHit)
            {
                return highestY;
            }

            Terrain activeTerrain = Terrain.activeTerrain;
            if (activeTerrain != null)
            {
                return activeTerrain.SampleHeight(new Vector3(x, 0f, z)) + activeTerrain.transform.position.y;
            }

            return 0f;
        }

        private static bool ShouldIgnoreGroundCollider(Collider col, Transform overhaulRoot)
        {
            Transform t = col.transform;
            if (overhaulRoot != null && (t == overhaulRoot || t.IsChildOf(overhaulRoot)))
            {
                return true;
            }

            Transform current = t;
            while (current != null)
            {
                if (current.CompareTag("Player"))
                {
                    return true;
                }

                string name = current.name;
                if (name == RootName ||
                    name.IndexOf("Player", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("ConvoyVehicle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("AirTarget", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("EnemySoldier", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }

                MonoBehaviour[] behaviours = current.GetComponents<MonoBehaviour>();
                for (int i = 0; i < behaviours.Length; i++)
                {
                    MonoBehaviour mb = behaviours[i];
                    if (mb == null)
                    {
                        continue;
                    }

                    string typeName = mb.GetType().Name;
                    if (typeName == "EnemySoldierAI" ||
                        typeName == "ConvoyVehicle" ||
                        typeName == "AirTarget" ||
                        typeName == "HangarCaptureZone")
                    {
                        return true;
                    }
                }

                current = current.parent;
            }

            return false;
        }

        private static bool TryComputeWorldRendererBounds(GameObject instance, out Bounds combinedBounds)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(false);
            combinedBounds = default;
            bool hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    combinedBounds = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combinedBounds.Encapsulate(r.bounds);
                }
            }

            return hasBounds;
        }

        private static void EnsureCoverColliderIfNeeded(GameObject instance, string prefabPath)
        {
            // Skip colliders on tiny shrubs
            if (prefabPath == ShrubGreen)
            {
                return;
            }

            if (!RequiresCoverCollider(prefabPath))
            {
                return;
            }

            if (instance.GetComponentInChildren<Collider>(true) != null)
            {
                return;
            }

            BoxCollider box = instance.AddComponent<BoxCollider>();
            if (TryComputeWorldRendererBounds(instance, out Bounds worldBounds))
            {
                Vector3 localCenter = instance.transform.InverseTransformPoint(worldBounds.center);
                Vector3 lossy = instance.transform.lossyScale;
                Vector3 localSize = new Vector3(
                    Mathf.Abs(lossy.x) > 0.0001f ? worldBounds.size.x / Mathf.Abs(lossy.x) : worldBounds.size.x,
                    Mathf.Abs(lossy.y) > 0.0001f ? worldBounds.size.y / Mathf.Abs(lossy.y) : worldBounds.size.y,
                    Mathf.Abs(lossy.z) > 0.0001f ? worldBounds.size.z / Mathf.Abs(lossy.z) : worldBounds.size.z);

                box.center = localCenter;
                box.size = localSize;
            }
        }

        private static bool RequiresCoverCollider(string prefabPath)
        {
            return prefabPath == Barrier004 ||
                   prefabPath == Barrier006 ||
                   prefabPath == Barrier007 ||
                   prefabPath == Barrier008 ||
                   prefabPath == Hedgehog001 ||
                   prefabPath == Box003 ||
                   prefabPath == Box005 ||
                   prefabPath == Barrel005 ||
                   prefabPath == Tent002 ||
                   prefabPath == Tower003 ||
                   prefabPath == Radiostation001 ||
                   prefabPath == WoodFence ||
                   prefabPath == PineLogs ||
                   prefabPath == RockGeneric ||
                   prefabPath == RockPile;
        }

        private static void SetSerializedBool(SerializedObject so, MonoBehaviour target, string fieldName, bool value)
        {
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null && prop.propertyType == SerializedPropertyType.Boolean)
            {
                prop.boolValue = value;
                return;
            }

            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null && field.FieldType == typeof(bool))
            {
                field.SetValue(target, value);
            }
        }

        private static void SetSerializedFloat(SerializedObject so, MonoBehaviour target, string fieldName, float value)
        {
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null && prop.propertyType == SerializedPropertyType.Float)
            {
                prop.floatValue = value;
                return;
            }

            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null && field.FieldType == typeof(float))
            {
                field.SetValue(target, value);
            }
        }
    }
}
#endif
