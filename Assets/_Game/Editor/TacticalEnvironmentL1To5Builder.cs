using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TacticalEnvironmentL1To5Builder
{
    private const string RootObjectName = "TacticalEnv_Overhaul";

    private const string SceneL1 = "Assets/_Game/Scenes/Level01_MineAmbush.unity";
    private const string SceneL2 = "Assets/_Game/Scenes/Level02_RpgConvoy.unity";
    private const string SceneL3 = "Assets/_Game/Scenes/Level03_DroneDefense.unity";
    private const string SceneL4 = "Assets/_Game/Scenes/Level04_HelicopterDown.unity";
    private const string SceneL5 = "Assets/_Game/Scenes/Level05_BixiAntiAir.unity";

    private const string ForestGroundMaterialPath = "Assets/_Game/Materials/ForestGround_Tactical.mat";

    // Verified Prefab Paths
    private const string PineGreen = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_green.prefab";
    private const string PineDead = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_dead.prefab";
    private const string PineLogs = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_logs.prefab";
    private const string PineStump = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_stump.prefab";
    private const string ShrubGreen = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Shrubs/PT_Generic_Shrub_01_green.prefab";
    private const string Rock01 = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab";
    private const string RiverRockPile = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_River_Rock_Pile_02.prefab";
    private const string FenceWood = "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_01.prefab";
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

    private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>(StringComparer.Ordinal);

    [MenuItem("Tools/MobileTacticalFPS/Rebuild Clean Environments (L1-L5)")]
    public static void RebuildCleanEnvironmentsMenu()
    {
        string summary = ApplyAll();
        Debug.Log(summary);
    }

    public static string ApplyAll()
    {
        PrefabCache.Clear();
        string originalScenePath = SceneManager.GetActiveScene().path;
        var summary = new StringBuilder();
        summary.AppendLine("TacticalEnvironmentL1To5Builder Summary:");

        int l1Count = BuildScene(SceneL1, BuildLevel01);
        summary.AppendLine($"- Level01_MineAmbush: {l1Count} props");

        int l2Count = BuildScene(SceneL2, BuildLevel02);
        summary.AppendLine($"- Level02_RpgConvoy: {l2Count} props");

        int l3Count = BuildScene(SceneL3, BuildLevel03);
        summary.AppendLine($"- Level03_DroneDefense: {l3Count} props");

        int l4Count = BuildScene(SceneL4, BuildLevel04);
        summary.AppendLine($"- Level04_HelicopterDown: {l4Count} props");

        int l5Count = BuildScene(SceneL5, BuildLevel05);
        summary.AppendLine($"- Level05_BixiAntiAir: {l5Count} props");

        AssetDatabase.SaveAssets();

        if (!string.IsNullOrEmpty(originalScenePath) && AssetDatabase.LoadAssetAtPath<SceneAsset>(originalScenePath) != null)
        {
            EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
        }

        PrefabCache.Clear();
        return summary.ToString().TrimEnd();
    }

    private static int BuildScene(string scenePath, Func<Scene, Transform, int> builder)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
        {
            Debug.LogWarning($"[TacticalEnvironmentL1To5Builder] Scene not found: {scenePath}");
            return 0;
        }

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        DestroyExistingOverhaulRoots(scene);
        Physics.SyncTransforms();

        var rootGo = new GameObject(RootObjectName);
        rootGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        rootGo.transform.localScale = Vector3.one;

        int placedCount = builder(scene, rootGo.transform);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return placedCount;
    }

    private static void DestroyExistingOverhaulRoots(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = roots.Length - 1; i >= 0; i--)
        {
            GameObject go = roots[i];
            if (go != null && string.Equals(go.name, RootObjectName, StringComparison.Ordinal))
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }

    // =========================================================================
    // LEVEL 1: Woodland Ambush Road (~38 purposeful objects)
    // =========================================================================
    private static int BuildLevel01(Scene scene, Transform root)
    {
        Vector3 playerPos = GetPlayerPosition(new Vector3(16.3f, 0.2f, 7.7f));
        const float roadZ = 18.0f;
        const float roadHalfWidth = 6.0f;
        const float minPlayerDist = 5.5f;

        int count = 0;

        // Player ambush staging area - right flank cover
        count += CountPlace(root, Barrier006, 22.5f, 9.5f, 165f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Box003, 24.2f, 8.2f, 22f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Barrel005, 23.5f, 6.8f, 45f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);

        // Player ambush staging area - left flank cover
        count += CountPlace(root, Barrier006, 9.8f, 9.5f, 195f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Box005, 8.2f, 8.5f, -18f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, PineLogs, 10.5f, 5.5f, 28f, 1.15f, playerPos, roadZ, roadHalfWidth, minPlayerDist);

        // South roadside framing (Z = 10.5..11.5, avoiding X = 11..21 for clear mine-planting path)
        float[] fenceXs = { -32f, -24f, -16f, -8f, 30f, 38f };
        for (int i = 0; i < fenceXs.Length; i++)
        {
            count += CountPlace(root, FenceWood, fenceXs[i], 11.0f, 0f, 1.1f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        }

        count += CountPlace(root, Hedgehog001, -20f, 11.2f, 18f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Hedgehog001, 34f, 11.2f, -22f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);

        // North roadside framing (Z = 25.5..27.5) at deliberate X intervals
        count += CountPlace(root, PineGreen, -44f, 26.8f, 15f, 1.35f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Rock01, -34f, 25.8f, 40f, 1.35f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Barrier008, -22f, 26.0f, 178f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, PineGreen, -10f, 27.0f, 95f, 1.25f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Rock01, 4f, 25.8f, 130f, 1.20f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Barrier008, 16f, 26.0f, 182f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, PineGreen, 28f, 27.0f, 215f, 1.40f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Rock01, 40f, 25.8f, 260f, 1.50f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, PineGreen, 50f, 26.8f, 305f, 1.30f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, ShrubGreen, -28f, 27.2f, 50f, 1.10f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, PineStump, 22f, 27.2f, 120f, 1.10f, playerPos, roadZ, roadHalfWidth, minPlayerDist);

        // Distant treeline (Z = 34..46): 12 well-spaced pines + 2 river rock piles
        (string prefab, float x, float z, float yaw, float scale)[] treeline =
        {
            (PineGreen, -52f, 36f, 12f, 1.40f),
            (PineDead,  -41f, 42f, 75f, 1.25f),
            (PineGreen, -30f, 35f, 140f, 1.35f),
            (PineGreen, -19f, 44f, 205f, 1.45f),
            (PineDead,  -8f,  37f, 260f, 1.20f),
            (PineGreen, 3f,   45f, 35f, 1.45f),
            (PineGreen, 14f,  36f, 110f, 1.30f),
            (PineGreen, 25f,  43f, 175f, 1.40f),
            (PineDead,  35f,  36f, 230f, 1.25f),
            (PineGreen, 45f,  44f, 290f, 1.45f),
            (PineGreen, 54f,  37f, 48f, 1.35f),
            (PineGreen, -2f,  40f, 320f, 1.30f),
            (RiverRockPile, -24f, 39f, 45f, 1.45f),
            (RiverRockPile, 30f,  40f, 165f, 1.55f)
        };

        for (int i = 0; i < treeline.Length; i++)
        {
            var t = treeline[i];
            count += CountPlace(root, t.prefab, t.x, t.z, t.yaw, t.scale, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        }

        return count;
    }

    // =========================================================================
    // LEVEL 2: RPG Overlook Ridge + Valley Road (~36 purposeful objects)
    // =========================================================================
    private static int BuildLevel02(Scene scene, Transform root)
    {
        Vector3 playerPos = GetPlayerPosition(new Vector3(0.0f, 5.1f, -1.0f));
        const float roadZ = 28.0f;
        const float roadHalfWidth = 6.5f;
        const float minPlayerDist = 5.0f;

        // SCENE BUG FIX: Ensure no ConvoyVehicle sits under/within 8m of Player in edit mode
        List<Transform> convoyVehicles = FindTransformsWithComponentName("ConvoyVehicle");
        bool movedVehicle = false;
        for (int i = 0; i < convoyVehicles.Count; i++)
        {
            Transform vehicle = convoyVehicles[i];
            if (vehicle == null)
            {
                continue;
            }

            Vector2 flatDelta = new Vector2(vehicle.position.x - playerPos.x, vehicle.position.z - playerPos.z);
            if (flatDelta.magnitude < 8.0f)
            {
                vehicle.position = new Vector3(-42f, 0.05f, 28f);
                EditorUtility.SetDirty(vehicle);
                movedVehicle = true;
            }
        }

        if (movedVehicle)
        {
            Physics.SyncTransforms();
        }

        int count = 0;

        // Overlook ridge flanks (Z = -4..3, keep X = -4..4 wide open for RPG sightline)
        count += CountPlace(root, Barrier006, -6.5f, 1.5f, 155f, 1.00f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Box005, -7.5f, -0.5f, 18f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Radiostation001, -8.5f, -2.5f, 40f, 1.00f, playerPos, roadZ, roadHalfWidth, minPlayerDist);

        count += CountPlace(root, Barrier006, 6.5f, 1.5f, 205f, 1.00f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Box003, 7.8f, -0.8f, -20f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Barrel005, 8.2f, -2.6f, 60f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);

        // 2 Tactical roadside checkpoints (Z = 19.5 and Z = 36.5)
        count += CountPlace(root, Barrier007, -28f, 19.5f, 5f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Hedgehog001, -25.2f, 19.8f, 25f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);

        count += CountPlace(root, Barrier007, 28f, 36.5f, 185f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Hedgehog001, 30.8f, 36.2f, -30f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);

        // Additional valley roadside framing accents
        count += CountPlace(root, Hedgehog001, -44f, 19.2f, 15f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Hedgehog001, 44f, 19.2f, -15f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, PineLogs, -12f, 37.5f, 12f, 1.15f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, ShrubGreen, 12f, 37.5f, 80f, 1.15f, playerPos, roadZ, roadHalfWidth, minPlayerDist);

        // Distant valley landmarks
        count += CountPlace(root, Tent002, -36f, 42f, 165f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        count += CountPlace(root, Tower003, 38f, 44f, 200f, 1.05f, playerPos, roadZ, roadHalfWidth, minPlayerDist);

        // 14 clean pine trees (scale 1.0..1.45) along far valley slope (Z = 38..54)
        (string prefab, float x, float z, float yaw, float scale)[] valleyTrees =
        {
            (PineGreen, -54f, 40f, 20f, 1.35f),
            (PineDead,  -46f, 48f, 85f, 1.20f),
            (PineGreen, -32f, 51f, 145f, 1.40f),
            (PineGreen, -22f, 41f, 210f, 1.25f),
            (PineGreen, -14f, 49f, 275f, 1.45f),
            (PineDead,  -4f,  42f, 35f, 1.15f),
            (PineGreen, 6f,   50f, 105f, 1.40f),
            (PineGreen, 16f,  41f, 170f, 1.30f),
            (PineGreen, 24f,  52f, 230f, 1.45f),
            (PineDead,  33f,  49f, 300f, 1.20f),
            (PineGreen, 46f,  41f, 55f, 1.35f),
            (PineGreen, 54f,  48f, 125f, 1.40f),
            (PineGreen, -50f, 53f, 250f, 1.30f),
            (PineGreen, 12f,  54f, 330f, 1.35f)
        };

        for (int i = 0; i < valleyTrees.Length; i++)
        {
            var t = valleyTrees[i];
            count += CountPlace(root, t.prefab, t.x, t.z, t.yaw, t.scale, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        }

        // 6 realistic rocks (scale 1.0..1.7) along far valley slope
        (string prefab, float x, float z, float yaw, float scale)[] valleyRocks =
        {
            (Rock01,        -42f, 38.5f, 30f, 1.45f),
            (RiverRockPile, -18f, 38.0f, 110f, 1.60f),
            (Rock01,        -2f,  46.5f, 190f, 1.35f),
            (RiverRockPile, 18f,  38.5f, 255f, 1.55f),
            (Rock01,        42f,  39.0f, 75f, 1.70f),
            (Rock01,        -26f, 46.0f, 315f, 1.25f)
        };

        for (int i = 0; i < valleyRocks.Length; i++)
        {
            var r = valleyRocks[i];
            count += CountPlace(root, r.prefab, r.x, r.z, r.yaw, r.scale, playerPos, roadZ, roadHalfWidth, minPlayerDist);
        }

        return count;
    }

    // =========================================================================
    // LEVEL 3: Forest Clearing Outpost (~46-50 purposeful objects)
    // =========================================================================
    private static int BuildLevel03(Scene scene, Transform root)
    {
        // Apply ForestGround_Tactical.mat to DesertGround if both exist
        Material forestMat = AssetDatabase.LoadAssetAtPath<Material>(ForestGroundMaterialPath);
        if (forestMat != null)
        {
            GameObject desertGround = GameObject.Find("DesertGround");
            if (desertGround != null)
            {
                Renderer groundRenderer = desertGround.GetComponent<Renderer>();
                if (groundRenderer != null)
                {
                    groundRenderer.sharedMaterial = forestMat;
                    EditorUtility.SetDirty(groundRenderer);
                }
            }
        }

        // SCENE BUG FIX: Snap Player to actual ground if floating
        Transform playerTransform = FindPlayerTransform();
        if (playerTransform != null)
        {
            SnapPlayerToGround(playerTransform, root, 0.15f);
        }

        // CRITICAL DRONE SPAWN FIX: Move all AirTarget objects to clean elevated sky positions
        Vector3[] dronePositions =
        {
            new Vector3(-24f, 11f, 26f),
            new Vector3(0f, 13f, 34f),
            new Vector3(24f, 11f, 28f),
            new Vector3(-30f, 14f, 42f),
            new Vector3(30f, 14f, 44f),
            new Vector3(0f, 16f, 52f)
        };

        List<Transform> airTargets = FindTransformsWithComponentName("AirTarget");
        airTargets.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.Ordinal));
        for (int i = 0; i < airTargets.Count; i++)
        {
            Transform drone = airTargets[i];
            if (drone == null)
            {
                continue;
            }

            if (i < dronePositions.Length)
            {
                drone.position = dronePositions[i];
            }
            else
            {
                int extra = i - dronePositions.Length;
                float angleDeg = -45f + (extra * 22.5f);
                float rad = angleDeg * Mathf.Deg2Rad;
                drone.position = new Vector3(Mathf.Sin(rad) * 38f, 14f + (extra % 3) * 2f, Mathf.Cos(rad) * 46f);
            }

            EditorUtility.SetDirty(drone);
        }

        Physics.SyncTransforms();

        Vector3 playerPos = GetPlayerPosition(new Vector3(0.0f, 0.15f, 0.0f));
        const float noRoadZ = -999f;
        const float minPlayerDist = 5.0f;

        int count = 0;

        // 4 Tactical Cover Stations around the player (radius 10m..18m)
        // NW Cover
        count += CountPlace(root, Barrier007, -10f, 11f, 135f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Box003, -8.2f, 10.0f, 45f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, PineGreen, -13f, 13f, 25f, 1.40f, playerPos, noRoadZ, 6f, minPlayerDist);

        // NE Cover
        count += CountPlace(root, Barrier007, 10f, 11f, 225f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Barrel005, 8.2f, 10.0f, 15f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, PineGreen, 13f, 13f, 140f, 1.40f, playerPos, noRoadZ, 6f, minPlayerDist);

        // W Cover
        count += CountPlace(root, Barrier006, -14f, -2f, 90f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, PineLogs, -12.2f, -3.5f, 12f, 1.15f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, PineGreen, -17f, -4f, 260f, 1.45f, playerPos, noRoadZ, 6f, minPlayerDist);

        // E Cover
        count += CountPlace(root, Barrier006, 14f, -2f, 270f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Box005, 12.2f, -3.5f, -20f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, PineGreen, 17f, -4f, 75f, 1.45f, playerPos, noRoadZ, 6f, minPlayerDist);

        // Outpost landmarks
        count += CountPlace(root, Tent002, -20f, -14f, 35f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Tent002, 20f, -14f, -35f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Tower003, 24f, 18f, 225f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Radiostation001, -18f, 16f, 145f, 1.00f, playerPos, noRoadZ, 6f, minPlayerDist);

        // Forest perimeter ring (radius 24m..44m): 24 cleanly spaced pine trees (green/dead, scale 1.1..1.55)
        float[] ringRadii = { 28f, 36f, 31f, 40f, 27f, 38f };
        float[] ringScales = { 1.30f, 1.45f, 1.20f, 1.50f, 1.35f, 1.55f };
        for (int i = 0; i < 24; i++)
        {
            float angleDeg = i * 15f + 7.5f;
            float rad = angleDeg * Mathf.Deg2Rad;
            float radius = ringRadii[i % ringRadii.Length];
            float x = Mathf.Sin(rad) * radius;
            float z = Mathf.Cos(rad) * radius;
            string treePrefab = (i % 5 == 3) ? PineDead : PineGreen;
            float scale = ringScales[i % ringScales.Length];
            float yaw = (i * 47f) % 360f;
            count += CountPlace(root, treePrefab, x, z, yaw, scale, playerPos, noRoadZ, 6f, minPlayerDist);
        }

        // 6 Perimeter shrubs
        (float x, float z, float yaw, float scale)[] shrubs =
        {
            (-22f, 6f,  25f, 1.15f),
            (22f,  6f,  110f, 1.20f),
            (-16f, 24f, 195f, 1.10f),
            (16f,  24f, 275f, 1.25f),
            (-8f, -24f, 45f, 1.15f),
            (8f,  -24f, 320f, 1.10f)
        };

        for (int i = 0; i < shrubs.Length; i++)
        {
            var s = shrubs[i];
            count += CountPlace(root, ShrubGreen, s.x, s.z, s.yaw, s.scale, playerPos, noRoadZ, 6f, minPlayerDist);
        }

        // 4 Normal perimeter rocks (scale 1.1..1.7)
        count += CountPlace(root, Rock01, -26f, 20f, 35f, 1.45f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, RiverRockPile, 28f, -8f, 125f, 1.60f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Rock01, -28f, -10f, 215f, 1.35f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, RiverRockPile, 4f, 28f, 305f, 1.65f, playerPos, noRoadZ, 6f, minPlayerDist);

        return count;
    }

    // =========================================================================
    // LEVEL 4: Canyon AA Ridge (~34 purposeful objects)
    // =========================================================================
    private static int BuildLevel04(Scene scene, Transform root)
    {
        Vector3 playerPos = GetPlayerPosition(new Vector3(0.0f, 4.2f, -0.5f));
        const float noRoadZ = -999f;
        const float minPlayerDist = 5.0f;

        int count = 0;

        // Ridge flanks (Z = -3..3, X = -8..-5.5 and X = 5.5..8, center X = -5..5 wide open)
        count += CountPlace(root, Barrier006, -6.0f, 1.8f, 160f, 1.00f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Box005, -7.2f, -0.4f, 22f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Radiostation001, -7.8f, -2.4f, 42f, 1.00f, playerPos, noRoadZ, 6f, minPlayerDist);

        count += CountPlace(root, Barrier006, 6.0f, 1.8f, 200f, 1.00f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Barrel005, 7.0f, -0.4f, 65f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Box005, 7.6f, -2.2f, -18f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);

        // Canyon floor military camp landmarks (Z = 22..58)
        count += CountPlace(root, Tent002, -24f, 34f, 150f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Tent002, 26f, 38f, 210f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Tower003, 34f, 46f, 225f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Barrier008, -14f, 28f, 170f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Barrier008, 14f, 28f, 190f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Barrier004, -20f, 30f, 140f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);

        // 14 spaced pine trees (green & dead, scale 1.0..1.45)
        (string prefab, float x, float z, float yaw, float scale)[] canyonTrees =
        {
            (PineGreen, -44f, 26f, 15f, 1.35f),
            (PineDead,  -36f, 44f, 80f, 1.25f),
            (PineGreen, -28f, 52f, 145f, 1.40f),
            (PineGreen, -16f, 46f, 210f, 1.20f),
            (PineDead,  -6f,  54f, 275f, 1.15f),
            (PineGreen, 6f,   48f, 35f, 1.35f),
            (PineGreen, 18f,  55f, 100f, 1.45f),
            (PineDead,  28f,  26f, 165f, 1.20f),
            (PineGreen, 40f,  34f, 230f, 1.40f),
            (PineGreen, 46f,  50f, 295f, 1.35f),
            (PineGreen, -38f, 32f, 50f, 1.30f),
            (PineGreen, -8f,  38f, 120f, 1.15f),
            (PineDead,  10f,  36f, 250f, 1.10f),
            (PineGreen, 44f,  24f, 320f, 1.25f)
        };

        for (int i = 0; i < canyonTrees.Length; i++)
        {
            var t = canyonTrees[i];
            count += CountPlace(root, t.prefab, t.x, t.z, t.yaw, t.scale, playerPos, noRoadZ, 6f, minPlayerDist);
        }

        // 8 normal canyon rocks (scale 1.1..1.85)
        (string prefab, float x, float z, float yaw, float scale)[] canyonRocks =
        {
            (Rock01,        -32f, 24f, 25f, 1.55f),
            (RiverRockPile, -18f, 40f, 95f, 1.75f),
            (Rock01,        -4f,  30f, 175f, 1.35f),
            (RiverRockPile, 12f,  44f, 245f, 1.80f),
            (Rock01,        24f,  24f, 315f, 1.50f),
            (RiverRockPile, 36f,  30f, 60f, 1.85f),
            (Rock01,        -34f, 54f, 140f, 1.65f),
            (Rock01,        26f,  56f, 210f, 1.40f)
        };

        for (int i = 0; i < canyonRocks.Length; i++)
        {
            var r = canyonRocks[i];
            count += CountPlace(root, r.prefab, r.x, r.z, r.yaw, r.scale, playerPos, noRoadZ, 6f, minPlayerDist);
        }

        return count;
    }

    // =========================================================================
    // LEVEL 5: Anti-Air Firebase + Military Airfield Perimeter (~38 objects)
    // =========================================================================
    private static int BuildLevel05(Scene scene, Transform root)
    {
        // SCENE CHECK: Verify Player stands cleanly on AAPositionFloor/AAPositionPad (y = groundY + 0.15f)
        Transform playerTransform = FindPlayerTransform();
        if (playerTransform != null)
        {
            SnapPlayerToGround(playerTransform, root, 0.15f);
        }

        Vector3 playerPos = GetPlayerPosition(new Vector3(0.0f, 3.2f, -1.5f));
        const float noRoadZ = -999f;
        const float minPlayerDist = 5.0f;

        int count = 0;

        // AA pad perimeter (keep BixiTurret (0, 0.2) and front firing arc completely clear)
        count += CountPlace(root, Box005, -5.2f, -1.5f, 12f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Barrel005, -5.2f, 0.5f, 40f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Radiostation001, -5.5f, -3.5f, 35f, 1.00f, playerPos, noRoadZ, 6f, minPlayerDist);

        count += CountPlace(root, Box003, 5.2f, -1.5f, -15f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Barrel005, 5.2f, 0.5f, 80f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Barrier006, 5.0f, -3.8f, 215f, 1.00f, playerPos, noRoadZ, 6f, minPlayerDist);

        // Lower airbase perimeter (Z = 24..78, X = -75..75)
        // 2 Guard Towers
        count += CountPlace(root, Tower003, -36f, 42f, 155f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Tower003, 38f, 46f, 205f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);

        // 3 Military Tents
        count += CountPlace(root, Tent002, -22f, 34f, 165f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Tent002, 22f, 34f, 195f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Tent002, 0f, 56f, 180f, 1.10f, playerPos, noRoadZ, 6f, minPlayerDist);

        // 6 Perimeter barriers/hedgehogs along Z = 26
        count += CountPlace(root, Barrier007, -30f, 26f, 180f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Hedgehog001, -18f, 26f, 15f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Barrier007, -6f, 26f, 180f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Barrier007, 6f, 26f, 180f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Hedgehog001, 18f, 26f, -15f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);
        count += CountPlace(root, Barrier007, 30f, 26f, 180f, 1.05f, playerPos, noRoadZ, 6f, minPlayerDist);

        // 16 Pine trees (scale 1.1..1.5) framing outer flanks (X = +/-45..70)
        (string prefab, float x, float z, float yaw, float scale)[] flankTrees =
        {
            (PineGreen, -48f, 28f, 18f, 1.35f),
            (PineGreen, -56f, 38f, 75f, 1.45f),
            (PineDead,  -64f, 48f, 130f, 1.25f),
            (PineGreen, -50f, 58f, 195f, 1.40f),
            (PineGreen, -62f, 68f, 250f, 1.50f),
            (PineGreen, -46f, 74f, 310f, 1.30f),
            (PineGreen, -70f, 34f, 45f, 1.45f),
            (PineDead,  -68f, 60f, 165f, 1.20f),

            (PineGreen, 48f,  28f, 22f, 1.35f),
            (PineGreen, 56f,  38f, 88f, 1.45f),
            (PineDead,  64f,  48f, 142f, 1.25f),
            (PineGreen, 50f,  58f, 205f, 1.40f),
            (PineGreen, 62f,  68f, 265f, 1.50f),
            (PineGreen, 46f,  74f, 325f, 1.30f),
            (PineGreen, 70f,  34f, 58f, 1.45f),
            (PineDead,  68f,  60f, 178f, 1.20f)
        };

        for (int i = 0; i < flankTrees.Length; i++)
        {
            var t = flankTrees[i];
            count += CountPlace(root, t.prefab, t.x, t.z, t.yaw, t.scale, playerPos, noRoadZ, 6f, minPlayerDist);
        }

        // 6 Normal rocks (scale 1.1..1.8) framing outer flanks
        (string prefab, float x, float z, float yaw, float scale)[] flankRocks =
        {
            (Rock01,        -45f, 34f, 30f, 1.55f),
            (RiverRockPile, -58f, 52f, 115f, 1.75f),
            (Rock01,        -52f, 70f, 210f, 1.40f),
            (Rock01,        45f,  34f, 65f, 1.55f),
            (RiverRockPile, 58f,  52f, 150f, 1.75f),
            (Rock01,        52f,  70f, 285f, 1.45f)
        };

        for (int i = 0; i < flankRocks.Length; i++)
        {
            var r = flankRocks[i];
            count += CountPlace(root, r.prefab, r.x, r.z, r.yaw, r.scale, playerPos, noRoadZ, 6f, minPlayerDist);
        }

        return count;
    }

    // =========================================================================
    // PLACEMENT, GROUND SNAPPING & COLLIDER HELPERS
    // =========================================================================
    private static int CountPlace(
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
        return PlaceProp(root, prefabPath, x, z, yawDeg, scale, playerPos, roadZ, roadHalfWidth, minPlayerDist, sinkOffset) != null ? 1 : 0;
    }

    private static GameObject PlaceProp(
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
        if (root == null || string.IsNullOrEmpty(prefabPath))
        {
            return null;
        }

        // Reject if too close to player on XZ plane
        float dx = x - playerPos.x;
        float dz = z - playerPos.z;
        if ((dx * dx) + (dz * dz) < (minPlayerDist * minPlayerDist))
        {
            return null;
        }

        // Reject if overlapping convoy road corridor
        if (roadZ > -900f && Mathf.Abs(z - roadZ) < roadHalfWidth)
        {
            return null;
        }

        GameObject prefab = LoadPrefab(prefabPath);
        if (prefab == null)
        {
            Debug.LogWarning($"[TacticalEnvironmentL1To5Builder] Prefab not found: {prefabPath}");
            return null;
        }

        float clampedScale = ClampScaleForPrefab(prefabPath, scale);
        float groundY = SampleStaticGroundY(x, z, root, 0f);

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
        {
            return null;
        }

        Transform tr = instance.transform;
        tr.SetParent(root, true);
        tr.SetPositionAndRotation(new Vector3(x, groundY, z), Quaternion.Euler(0f, yawDeg, 0f));
        tr.localScale = Vector3.one * clampedScale;

        if (TryComputeWorldRendererBounds(instance, out Bounds worldBounds))
        {
            Vector3 adjusted = tr.position;
            adjusted.y += (groundY - worldBounds.min.y) - sinkOffset;
            tr.position = adjusted;

            if (ShouldEnsureBoxCollider(prefabPath) && instance.GetComponentInChildren<Collider>(true) == null)
            {
                AddFittedBoxCollider(instance, worldBounds);
            }
        }
        else if (ShouldEnsureBoxCollider(prefabPath) && instance.GetComponentInChildren<Collider>(true) == null)
        {
            instance.AddComponent<BoxCollider>();
        }

        return instance;
    }

    private static GameObject LoadPrefab(string prefabPath)
    {
        if (PrefabCache.TryGetValue(prefabPath, out GameObject cached) && cached != null)
        {
            return cached;
        }

        GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (loaded != null)
        {
            PrefabCache[prefabPath] = loaded;
        }

        return loaded;
    }

    private static float ClampScaleForPrefab(string prefabPath, float requestedScale)
    {
        if (IsRockPrefab(prefabPath))
        {
            return Mathf.Clamp(requestedScale, 0.5f, 1.9f);
        }

        if (IsTreePrefab(prefabPath))
        {
            return Mathf.Clamp(requestedScale, 0.5f, 1.55f);
        }

        if (string.Equals(prefabPath, ShrubGreen, StringComparison.Ordinal))
        {
            return Mathf.Clamp(requestedScale, 0.5f, 1.4f);
        }

        return Mathf.Clamp(requestedScale, 0.5f, 1.25f);
    }

    private static bool IsRockPrefab(string prefabPath)
    {
        return string.Equals(prefabPath, Rock01, StringComparison.Ordinal)
            || string.Equals(prefabPath, RiverRockPile, StringComparison.Ordinal);
    }

    private static bool IsTreePrefab(string prefabPath)
    {
        return string.Equals(prefabPath, PineGreen, StringComparison.Ordinal)
            || string.Equals(prefabPath, PineDead, StringComparison.Ordinal)
            || string.Equals(prefabPath, PineLogs, StringComparison.Ordinal)
            || string.Equals(prefabPath, PineStump, StringComparison.Ordinal);
    }

    private static bool ShouldEnsureBoxCollider(string prefabPath)
    {
        if (string.Equals(prefabPath, ShrubGreen, StringComparison.Ordinal))
        {
            return false;
        }

        return string.Equals(prefabPath, Barrier004, StringComparison.Ordinal)
            || string.Equals(prefabPath, Barrier006, StringComparison.Ordinal)
            || string.Equals(prefabPath, Barrier007, StringComparison.Ordinal)
            || string.Equals(prefabPath, Barrier008, StringComparison.Ordinal)
            || string.Equals(prefabPath, Hedgehog001, StringComparison.Ordinal)
            || string.Equals(prefabPath, Box003, StringComparison.Ordinal)
            || string.Equals(prefabPath, Box005, StringComparison.Ordinal)
            || string.Equals(prefabPath, Barrel005, StringComparison.Ordinal)
            || string.Equals(prefabPath, Tent002, StringComparison.Ordinal)
            || string.Equals(prefabPath, Tower003, StringComparison.Ordinal)
            || string.Equals(prefabPath, Radiostation001, StringComparison.Ordinal)
            || string.Equals(prefabPath, FenceWood, StringComparison.Ordinal);
    }

    private static bool TryComputeWorldRendererBounds(GameObject go, out Bounds combined)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        combined = default;
        bool hasBounds = false;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            if (!hasBounds)
            {
                combined = r.bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(r.bounds);
            }
        }

        return hasBounds;
    }

    private static void AddFittedBoxCollider(GameObject go, Bounds worldBounds)
    {
        Transform tr = go.transform;
        Vector3 min = worldBounds.min;
        Vector3 max = worldBounds.max;

        Vector3[] corners =
        {
            new Vector3(min.x, min.y, min.z),
            new Vector3(max.x, min.y, min.z),
            new Vector3(min.x, max.y, min.z),
            new Vector3(max.x, max.y, min.z),
            new Vector3(min.x, min.y, max.z),
            new Vector3(max.x, min.y, max.z),
            new Vector3(min.x, max.y, max.z),
            new Vector3(max.x, max.y, max.z)
        };

        Bounds localBounds = new Bounds(tr.InverseTransformPoint(corners[0]), Vector3.zero);
        for (int i = 1; i < corners.Length; i++)
        {
            localBounds.Encapsulate(tr.InverseTransformPoint(corners[i]));
        }

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = localBounds.center;
        box.size = new Vector3(
            Mathf.Max(0.2f, localBounds.size.x),
            Mathf.Max(0.2f, localBounds.size.y),
            Mathf.Max(0.2f, localBounds.size.z));
    }

    private static float SampleStaticGroundY(float x, float z, Transform envRoot, float fallbackY)
    {
        RaycastHit[] hits = Physics.RaycastAll(
            new Vector3(x, 80f, z),
            Vector3.down,
            200f,
            ~0,
            QueryTriggerInteraction.Ignore);

        float highestY = float.NegativeInfinity;
        bool foundHit = false;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.isTrigger)
            {
                continue;
            }

            if (IsIgnoredRaycastTransform(col.transform, envRoot))
            {
                continue;
            }

            if (hits[i].point.y > highestY)
            {
                highestY = hits[i].point.y;
                foundHit = true;
            }
        }

        return foundHit ? highestY : fallbackY;
    }

    private static bool IsIgnoredRaycastTransform(Transform current, Transform envRoot)
    {
        Transform t = current;
        while (t != null)
        {
            if (envRoot != null && t == envRoot)
            {
                return true;
            }

            if (string.Equals(t.name, RootObjectName, StringComparison.Ordinal))
            {
                return true;
            }

            if (string.Equals(t.tag, "Player", StringComparison.Ordinal) ||
                string.Equals(t.name, "Player", StringComparison.Ordinal))
            {
                return true;
            }

            if (t.GetComponent<CharacterController>() != null)
            {
                return true;
            }

            MonoBehaviour[] behaviours = t.GetComponents<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null)
                {
                    continue;
                }

                string typeName = mb.GetType().Name;
                if (string.Equals(typeName, "ConvoyVehicle", StringComparison.Ordinal)
                    || string.Equals(typeName, "AirTarget", StringComparison.Ordinal)
                    || string.Equals(typeName, "EnemySoldierAI", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            t = t.parent;
        }

        return false;
    }

    private static void SnapPlayerToGround(Transform playerTransform, Transform envRoot, float standingOffset)
    {
        if (playerTransform == null)
        {
            return;
        }

        Vector3 pos = playerTransform.position;
        RaycastHit[] hits = Physics.RaycastAll(
            new Vector3(pos.x, Mathf.Max(80f, pos.y + 10f), pos.z),
            Vector3.down,
            200f,
            ~0,
            QueryTriggerInteraction.Ignore);

        float highestY = float.NegativeInfinity;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.isTrigger)
            {
                continue;
            }

            if (IsIgnoredRaycastTransform(col.transform, envRoot))
            {
                continue;
            }

            if (hits[i].point.y > highestY)
            {
                highestY = hits[i].point.y;
                found = true;
            }
        }

        if (found)
        {
            float targetY = highestY + standingOffset;
            if (Mathf.Abs(pos.y - targetY) > 0.15f)
            {
                playerTransform.position = new Vector3(pos.x, targetY, pos.z);
                EditorUtility.SetDirty(playerTransform);
                Physics.SyncTransforms();
            }
        }
    }

    private static Transform FindPlayerTransform()
    {
        GameObject byName = GameObject.Find("Player");
        if (byName != null)
        {
            return byName.transform;
        }

        CharacterController[] controllers = UnityEngine.Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Exclude);
        for (int i = 0; i < controllers.Length; i++)
        {
            if (controllers[i] != null)
            {
                return controllers[i].transform;
            }
        }

        return null;
    }

    private static Vector3 GetPlayerPosition(Vector3 fallback)
    {
        Transform player = FindPlayerTransform();
        return player != null ? player.position : fallback;
    }

    private static List<Transform> FindTransformsWithComponentName(string typeName)
    {
        var results = new List<Transform>();
        MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour mb = behaviours[i];
            if (mb != null && string.Equals(mb.GetType().Name, typeName, StringComparison.Ordinal))
            {
                if (!results.Contains(mb.transform))
                {
                    results.Add(mb.transform);
                }
            }
        }

        return results;
    }
}
