using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FpsGame.Gameplay;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using Object = UnityEngine.Object;

namespace MobileTacticalFPS.Editor
{
    public static class TacticalEnvironmentL1To5Builder
    {
        // ========== Prefab Paths - HIGH QUALITY POLYTOPE STUDIO ==========
        // Natural horizon ridges & boulders (never use LowPolyEnvironment mountains/cliffs)
        private static readonly string[] NATURAL_ROCKS = new[]
        {
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_River_Rock_Pile_02.prefab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_River_Rock_Pile_02.prefab"
        };

        // Trees and shrubs
        private static readonly string[] FOREST_PROPS = new[]
        {
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_green.prefab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_green_cut.prefab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_dead.prefab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_logs.prefab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_stump.prefab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Fruit_Tree_01_green.prefab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Shrubs/PT_Generic_Shrub_01_green.prefab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Shrubs/PT_Generic_Shrub_01_dead.prefab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Plants/PT_Grass_02.prefab",
            "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_01.prefab",
            "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_02.prefab"
        };

        // Military props (never use LowPolyEnvironment buildings)
        private static readonly string[] MILITARY_PROPS = new[]
        {
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Cactus_001.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Cactus_002.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_004.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_007.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_008.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_009.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Hedgehog_001.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrel_005.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_005.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_022.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Tires_001.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Protection_001.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Generator_004.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Radiostation_001.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tent_002.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tent_010.prefab",
            "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tower_003.prefab"
        };

        // ========== Level Constants ==========
        private static readonly string LEVEL1_PATH = "Assets/_Game/Scenes/Level01_MineAmbush.unity";
        private static readonly string LEVEL2_PATH = "Assets/_Game/Scenes/Level02_RpgConvoy.unity";
        private static readonly string LEVEL3_PATH = "Assets/_Game/Scenes/Level03_DroneDefense.unity";
        private static readonly string LEVEL4_PATH = "Assets/_Game/Scenes/Level04_HelicopterDown.unity";
        private static readonly string LEVEL5_PATH = "Assets/_Game/Scenes/Level05_BixiAntiAir.unity";

        private static readonly Vector3 PLAYER_LEVEL1 = new Vector3(16.25f, 0f, 7.73f);
        private static readonly Vector3 PLAYER_LEVEL2 = new Vector3(0f, 4f, -1f);
        private static readonly Vector3 PLAYER_LEVEL3 = new Vector3(0f, 0f, 0f);
        private static readonly Vector3 PLAYER_LEVEL4 = new Vector3(0f, 4f, -0.5f);
        private static readonly Vector3 TURRET_LEVEL5 = new Vector3(0f, 3f, 0.2f);

        // ========== Menu Item ==========
        [MenuItem("MobileTacticalFPS/Rebuild Tactical Environments (L1-L5)")]
        public static void ApplyAll()
        {
            EditorUtility.DisplayProgressBar("Tactical Environment Builder", "Initializing...", 0f);
            
            var levels = new[] { LEVEL1_PATH, LEVEL2_PATH, LEVEL3_PATH, LEVEL4_PATH, LEVEL5_PATH };
            
            for (int i = 0; i < levels.Length; i++)
            {
                if (!File.Exists(levels[i]))
                {
                    Debug.LogWarning($"Level file not found: {levels[i]}");
                    continue;
                }

                var scene = EditorSceneManager.OpenScene(levels[i], OpenSceneMode.Single);
                EditorUtility.DisplayProgressBar("Tactical Environment Builder", $"Processing {Path.GetFileName(levels[i])}...", (float)i / levels.Length);
                ProcessLevel(scene);
            }

            AssetDatabase.SaveAssets();
            EditorUtility.ClearProgressBar();
            Debug.Log("Tactical Environment Builder: All levels processed successfully!");
        }

        // ========== Level Processing ==========
        private static void ProcessLevel(Scene scene)
        {
            // Find roots
            var rootObjects = scene.GetRootGameObjects();
            var playerMotor = FindObject<PlayerMotor>(rootObjects);
            var convoyVehicle = FindObject<ConvoyVehicle>(rootObjects);
            var airTarget = FindObject<AirTarget>(rootObjects);
            var bixiTurret = FindObject<EmplacementWeapon>(rootObjects);
            var splineContainers = Object.FindObjectsByType<SplineContainer>(FindObjectsInactive.Include);
            var convoyRoadStrips = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Where(t => t != null && t.name.Contains("RoadStrip"))
                .ToArray();

            // Get ground plane objects - find by BOUNDS instead of name to catch desert ground planes
            var groundPlanes = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include)
                .Where(r => r != null && r.bounds.size.x > 30f && r.bounds.size.z > 30f && r.bounds.size.y < 5f)
                .Select(r => r.gameObject)
                .ToArray();

            // Create or reset the TacticalEnv_Overhaul root
            var overhaulRoot = FindOrCreateRoot(scene, "TacticalEnv_Overhaul");

            // Clean up old Environment_Vegetation (placeholder cylinder trees)
            foreach (var root in rootObjects)
            {
                if (root != null && root.name == "Environment_Vegetation")
                    Object.DestroyImmediate(root);
            }

            // Remove existing children from previous runs
            for (int c = overhaulRoot.transform.childCount - 1; c >= 0; c--)
            {
                Object.DestroyImmediate(overhaulRoot.transform.GetChild(c).gameObject);
            }

            // Get player position
            var playerPos = playerMotor != null ? playerMotor.transform.position : Vector3.zero;
            var playerPos2D = new Vector2(playerPos.x, playerPos.z);

            // Load all prefabs
            var naturalRockPrefabs = LoadPrefabs(NATURAL_ROCKS);
            var forestPropPrefabs = LoadPrefabs(FOREST_PROPS);
            var militaryPropPrefabs = LoadPrefabs(MILITARY_PROPS);

            // Initialize raycast helper
            var excludeLayers = LayerMask.GetMask("ConvoyVehicle", "AirTarget", "PlayerMotor", "TacticalEnv_Overhaul");
            var excludeObjects = new HashSet<GameObject> { overhaulRoot.gameObject };
            if (playerMotor != null) excludeObjects.Add(playerMotor.gameObject);
            if (convoyVehicle != null) excludeObjects.Add(convoyVehicle.gameObject);
            if (airTarget != null) excludeObjects.Add(airTarget.gameObject);

            // Level-specific processing
            var sceneName = Path.GetFileNameWithoutExtension(scene.path);
            switch (sceneName)
            {
                case "Level01_MineAmbush":
                    BuildLevel1(scene, overhaulRoot, playerPos, playerPos2D, splineContainers, convoyRoadStrips,
                        excludeObjects, excludeLayers, naturalRockPrefabs, forestPropPrefabs, militaryPropPrefabs);
                    break;
                case "Level02_RpgConvoy":
                    BuildLevel2(scene, overhaulRoot, playerPos, playerPos2D, splineContainers, convoyRoadStrips,
                        excludeObjects, excludeLayers, naturalRockPrefabs, forestPropPrefabs, militaryPropPrefabs);
                    break;
                case "Level03_DroneDefense":
                    BuildLevel3(scene, overhaulRoot, playerPos, playerPos2D, groundPlanes, naturalRockPrefabs, 
                        forestPropPrefabs, militaryPropPrefabs);
                    break;
                case "Level04_HelicopterDown":
                    BuildLevel4(scene, overhaulRoot, playerPos, playerPos2D, excludeObjects, excludeLayers,
                        naturalRockPrefabs, militaryPropPrefabs, forestPropPrefabs);
                    break;
                case "Level05_BixiAntiAir":
                    CleanLevel5(scene);
                    BuildLevel5(scene, overhaulRoot, TURRET_LEVEL5, excludeObjects, excludeLayers,
                        naturalRockPrefabs, militaryPropPrefabs, forestPropPrefabs);
                    break;
            }

            // Save scene
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ========== Level 1: Canyon Road Ambush ==========
        private static void BuildLevel1(Scene scene, GameObject overhaulRoot, Vector3 playerPos, Vector2 playerPos2D,
            SplineContainer[] splineContainers, Transform[] convoyRoadStrips,
            HashSet<GameObject> excludeObjects, LayerMask excludeLayers,
            GameObject[] naturalRockPrefabs, GameObject[] forestPropPrefabs,
            GameObject[] militaryPropPrefabs)
        {
            // Ambient settings
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 65f;
            RenderSettings.fogEndDistance = 240f;
            RenderSettings.fogColor = new Color(0.82f, 0.74f, 0.62f);

            // Compute exclusion zones
            var roadExclusionZones = ComputeConvoyExclusionZones(splineContainers, convoyRoadStrips);

            // Helper for placement
            var random = new System.Random(1001); // Level 1 seed
            var sampleY = new Func<Vector3, float>((pos) => SampleGroundY(pos, -10f));

            // 1. Ambush Vantage Cover (near player) - using Polytope rocks
            var ambushZone = new Rect(8f - playerPos.x, 2f - playerPos.z, 18f, 9f);
            for (int i = 0; i < 12; i++)
            {
                var pos = RandomPosInRect(ambushZone, random);
                pos.y = sampleY(pos) + 0.5f;
                pos.x += playerPos.x;
                pos.z += playerPos.z;
                
                if (!IsInExclusionZone(pos, playerPos, 4.5f, roadExclusionZones))
                {
                    var prop = GetRandomObject(naturalRockPrefabs.Concat(militaryPropPrefabs).ToArray(), random);
                    var go = InstantiatePrefab(prop, pos, Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                    EnsureCoverCollider(go, false);
                }
            }

            // 2. Roadside Detail (outside 9.5m clearance) - desert-steppe detail with Polytope rocks
            for (int i = 0; i < 45; i++)
            {
                // Generate positions in canyon两侧 (Z > 10 or Z < 5, X beyond road width)
                var z = (float)random.NextDouble() * 15f + 5f; // beyond road clearance
                var side = random.Next(2) == 0 ? 1f : -1f;
                var x = side * ((float)random.NextDouble() * 25f + 8f);
                
                var pos = new Vector3(x + playerPos.x, 0, z + playerPos.z);
                pos.y = sampleY(pos) + 0.5f;
                
                if (!IsInExclusionZone(pos, playerPos, 4.5f, roadExclusionZones))
                {
                    // Mix of desert/military props - Polytope rocks, cacti, military props
                    var prop = GetRandomObject(
                        naturalRockPrefabs.Concat(militaryPropPrefabs).ToArray(),
                        random);
                    
                    var rotation = Quaternion.Euler(0, random.Next(360), 0);
                    var go = InstantiatePrefab(prop, pos, rotation, overhaulRoot);
                    EnsureCoverCollider(go, false);
                }
            }

            // 3. Horizon Framing - 65m..115m: WIDE natural low-profile rock ridges with pine trees
            for (int i = 0; i < 35; i++)
            {
                var angle = (float)i * (360f / 35f) + (float)random.NextDouble() * 20f;
                var radius = 65f + (float)random.NextDouble() * 50f;
                var x = playerPos.x + radius * Mathf.Cos(angle * Deg2Rad);
                var z = playerPos.z + radius * Mathf.Sin(angle * Deg2Rad);
                var y = sampleY(new Vector3(x, 0, z));
                
                if (!IsInExclusionZone(new Vector3(x, y, z), playerPos, 4.5f, roadExclusionZones))
                {
                    // Place wide natural low-profile rock ridges
                    var prop = GetRandomObject(naturalRockPrefabs, random);
                    var scale = new Vector3(
                        14f + (float)random.NextDouble() * 10f,  // X=14..24
                        5f + (float)random.NextDouble() * 6f,    // Y=5..11
                        12f + (float)random.NextDouble() * 8f    // Z=12..20
                    );
                    var rotation = Quaternion.Euler(0, random.Next(360), 0);
                    var go = InstantiatePrefab(prop, new Vector3(x, y - 1.5f, z), rotation, overhaulRoot);
                    go.transform.localScale = scale;
                    EnsureCoverCollider(go, false);

                    // Pair with pine trees
                    for (int j = 0; j < 2; j++)
                    {
                        var treeOffset = (random.Next(2) == 0 ? 1f : -1f) * (5f + (float)random.NextDouble() * 5f);
                        var treePos = new Vector3(x + treeOffset, y + 0.5f, z);
                        var treeType = forestPropPrefabs[random.Next(2) == 0 ? 0 : 2]; // green or dead
                        var tree = InstantiatePrefab(treeType, treePos, Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                        EnsureCoverCollider(tree, true);
                    }
                }
            }
        }

        // ========== Level 2: Elevated Ridge RPG Ambush ==========
        private static void BuildLevel2(Scene scene, GameObject overhaulRoot, Vector3 playerPos, Vector2 playerPos2D,
            SplineContainer[] splineContainers, Transform[] convoyRoadStrips,
            HashSet<GameObject> excludeObjects, LayerMask excludeLayers,
            GameObject[] naturalRockPrefabs, GameObject[] forestPropPrefabs,
            GameObject[] militaryPropPrefabs)
        {
            // Ambient settings
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 65f;
            RenderSettings.fogEndDistance = 200f;
            RenderSettings.fogColor = new Color(0.78f, 0.72f, 0.65f);

            var roadExclusionZones = ComputeConvoyExclusionZones(splineContainers, convoyRoadStrips);
            var random = new System.Random(2002);
            var sampleY = new Func<Vector3, float>((pos) => SampleGroundY(pos, -10f));

            // 1. Fortify player's ridge (Z = -9..-14)
            var baseZone = new Rect(-8f, -14f - playerPos.z, 16f, 5f);
            for (int i = 0; i < 8; i++)
            {
                var pos = RandomPosInRect(baseZone, random);
                pos.y = sampleY(pos) + 0.5f;
                pos.x += playerPos.x;
                pos.z += playerPos.z;

                if (!IsInExclusionZone(pos, playerPos, 4.5f, roadExclusionZones))
                {
                    var prop = GetRandomObject(militaryPropPrefabs, random);
                    var rotation = Quaternion.Euler(0, random.Next(360), 0);
                    var go = InstantiatePrefab(prop, pos, rotation, overhaulRoot);
                    EnsureCoverCollider(go, false);
                }
            }

            // Add tent and radiostation behind player
            var tentPos = new Vector3(playerPos.x - 3f, sampleY(new Vector3(playerPos.x - 3f, 0, playerPos.z - 12f)) + 0.5f, playerPos.z - 12f);
            if (!IsInExclusionZone(tentPos, playerPos, 4.5f, roadExclusionZones))
            {
                var tent = InstantiatePrefab(militaryPropPrefabs[15], tentPos, Quaternion.Euler(0, 0, 0), overhaulRoot);
                EnsureCoverCollider(tent, false);
            }

            var radioPos = new Vector3(playerPos.x + 3f, sampleY(new Vector3(playerPos.x + 3f, 0, playerPos.z - 12f)) + 0.5f, playerPos.z - 12f);
            if (!IsInExclusionZone(radioPos, playerPos, 4.5f, roadExclusionZones))
            {
                var radio = InstantiatePrefab(militaryPropPrefabs[14], radioPos, Quaternion.Euler(0, 180, 0), overhaulRoot);
                EnsureCoverCollider(radio, false);
            }

            // 2. Dress valley flanks (outside 9.5m)
            for (int i = 0; i < 40; i++)
            {
                var z = (float)random.NextDouble() * 20f + 15f;
                var side = random.Next(2) == 0 ? 1f : -1f;
                var x = side * ((float)random.NextDouble() * 35f + 12f);
                
                var pos = new Vector3(x + playerPos.x, 0, z + playerPos.z);
                pos.y = sampleY(pos) + 0.5f;

                if (!IsInExclusionZone(pos, playerPos, 4.5f, roadExclusionZones))
                {
                    var type = random.Next(4);
                    GameObject prop;
                    if (type == 0) prop = GetRandomObject(naturalRockPrefabs, random);
                    else if (type == 1) prop = GetRandomObject(militaryPropPrefabs, random);
                    else prop = GetRandomObject(forestPropPrefabs, random);
                    
                    var rotation = Quaternion.Euler(0, random.Next(360), 0);
                    var go = InstantiatePrefab(prop, pos, rotation, overhaulRoot);
                    EnsureCoverCollider(go, false);
                }
            }

            // Mountain silhouettes along far horizon - 65m..115m: WIDE natural low-profile rock ridges
            for (int i = 0; i < 25; i++)
            {
                var angle = (float)i * (360f / 25f) + (float)random.NextDouble() * 10f;
                var radius = 65f + (float)random.NextDouble() * 50f;
                var x = playerPos.x + radius * Mathf.Cos(angle * Deg2Rad);
                var z = playerPos.z + radius * Mathf.Sin(angle * Deg2Rad);
                var y = sampleY(new Vector3(x, 0, z));
                
                if (!IsInExclusionZone(new Vector3(x, y, z), playerPos, 4.5f, roadExclusionZones))
                {
                    // Place wide natural low-profile rock ridges
                    var prop = GetRandomObject(naturalRockPrefabs, random);
                    var scale = new Vector3(
                        14f + (float)random.NextDouble() * 10f,  // X=14..24
                        5f + (float)random.NextDouble() * 6f,    // Y=5..11
                        12f + (float)random.NextDouble() * 8f    // Z=12..20
                    );
                    var rotation = Quaternion.Euler(0, random.Next(360), 0);
                    var go = InstantiatePrefab(prop, new Vector3(x, y - 1.5f, z), rotation, overhaulRoot);
                    go.transform.localScale = scale;
                    EnsureCoverCollider(go, false);

                    // Add pine trees on ridge
                    for (int j = 0; j < 2; j++)
                    {
                        var treeOffset = (random.Next(2) == 0 ? 1f : -1f) * (6f + (float)random.NextDouble() * 8f);
                        var treePos = new Vector3(x + treeOffset, y + 0.5f, z);
                        var treeType = forestPropPrefabs[random.Next(2) == 0 ? 0 : 2];
                        var tree = InstantiatePrefab(treeType, treePos, Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                        EnsureCoverCollider(tree, true);
                    }
                }
            }
        }

        // ========== Level 3: Dense Tactical Pine Forest ==========
        private static void BuildLevel3(Scene scene, GameObject overhaulRoot, Vector3 playerPos, Vector2 playerPos2D,
            GameObject[] groundPlanes, GameObject[] naturalRockPrefabs,
            GameObject[] forestPropPrefabs, GameObject[] militaryPropPrefabs)
        {
            // Create/load forest ground material
            var forestMaterialPath = "Assets/_Game/Materials/ForestGround_Tactical.mat";
            Material forestGroundMat = null;
            if (File.Exists(forestMaterialPath))
            {
                forestGroundMat = AssetDatabase.LoadAssetAtPath<Material>(forestMaterialPath);
            }
            if (forestGroundMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                forestGroundMat = new Material(shader)
                {
                    name = "ForestGround_Tactical",
                    color = new Color(0.20f, 0.29f, 0.16f)
                };
                forestGroundMat.SetFloat("_Smoothness", 0.10f);
                AssetDatabase.CreateAsset(forestGroundMat, forestMaterialPath);
            }

            // Apply material to ground planes - find by BOUNDS to catch desert ground
            foreach (var ground in groundPlanes)
            {
                if (ground == null) continue;
                var meshRenderer = ground.GetComponent<MeshRenderer>();
                if (meshRenderer != null)
                {
                    meshRenderer.sharedMaterial = forestGroundMat;
                }
            }

            // Ambient settings
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 145f;
            RenderSettings.fogColor = new Color(0.58f, 0.69f, 0.63f);

            // Lighting
            var sunLight = FindObjectByName<Light>("Directional Light", scene.GetRootGameObjects());
            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.Euler(34f, -55f, 0f);
                sunLight.color = new Color(1.0f, 0.94f, 0.84f);
                sunLight.intensity = 1.15f;
            }

            var random = new System.Random(3003);
            var sampleY = new Func<Vector3, float>((pos) => SampleGroundY(pos, -10f));

            // 1. Inner tactical cover ring (7m..26m) - 14 clusters
            for (int cluster = 0; cluster < 14; cluster++)
            {
                var angle = (float)cluster * (360f / 14f);
                var radius = 7f + (float)random.NextDouble() * 19f;
                var x = playerPos.x + radius * Mathf.Cos(angle * Deg2Rad);
                var z = playerPos.z + radius * Mathf.Sin(angle * Deg2Rad);
                var y = sampleY(new Vector3(x, 0, z));

                // Create cluster: pine trees + rock + logs + fence + shrub
                var tree1 = InstantiatePrefab(forestPropPrefabs[0], new Vector3(x, y + 0.5f, z), 
                    Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                EnsureCoverCollider(tree1, true);

                var rock = InstantiatePrefab(naturalRockPrefabs[random.Next(naturalRockPrefabs.Length)], 
                    new Vector3(x + 3f, y + 0.5f, z + 1f),
                    Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                EnsureCoverCollider(rock, false);

                var logs = InstantiatePrefab(forestPropPrefabs[3], new Vector3(x - 2f, y + 0.5f, z + 2f),
                    Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                EnsureCoverCollider(logs, false);

                var fence = InstantiatePrefab(forestPropPrefabs[8], new Vector3(x + 1f, y + 0.5f, z - 2f),
                    Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                EnsureCoverCollider(fence, false);

                var shrub = InstantiatePrefab(forestPropPrefabs[6], new Vector3(x - 1f, y + 0.5f, z - 1f),
                    Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                EnsureCoverCollider(shrub, false);
            }

            // 2. Mid-range dense pine woods (26m..62m) - 90+ trees
            for (int i = 0; i < 90; i++)
            {
                var angle = (float)random.NextDouble() * 360f;
                var radius = 26f + (float)random.NextDouble() * 36f;
                var x = playerPos.x + radius * Mathf.Cos(angle * Deg2Rad);
                var z = playerPos.z + radius * Mathf.Sin(angle * Deg2Rad);
                var y = sampleY(new Vector3(x, 0, z));

                var treeType = random.Next(4);
                GameObject prop;
                if (treeType == 0) prop = forestPropPrefabs[0]; // PT_Pine_Tree_03_green
                else if (treeType == 1) prop = forestPropPrefabs[1]; // green_cut
                else if (treeType == 2) prop = forestPropPrefabs[5]; // fruit tree
                else prop = GetRandomObject(naturalRockPrefabs, random);

                var rotation = Quaternion.Euler(0, random.Next(360), 0);
                var go = InstantiatePrefab(prop, new Vector3(x, y + 0.5f, z), rotation, overhaulRoot);

                // Trees get solid trunk colliders, rocks get box colliders
                EnsureCoverCollider(go, treeType < 3);
            }

            // Add military watchtower at 45m radius (NOT lighthouse!)
            var towerAngle = (float)random.NextDouble() * 360f;
            var towerRadius = 45f + 8f;
            var towerX = playerPos.x + towerRadius * Mathf.Cos(towerAngle * Deg2Rad);
            var towerZ = playerPos.z + towerRadius * Mathf.Sin(towerAngle * Deg2Rad);
            var towerY = sampleY(new Vector3(towerX, 0, towerZ));
            
            var watchTower = InstantiatePrefab(militaryPropPrefabs[18], new Vector3(towerX, towerY + 2f, towerZ),
                Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
            EnsureCoverCollider(watchTower, false);

            var tent = InstantiatePrefab(militaryPropPrefabs[15], new Vector3(towerX - 6f, towerY + 0.5f, towerZ - 4f),
                Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
            EnsureCoverCollider(tent, false);

            var radio = InstantiatePrefab(militaryPropPrefabs[14], new Vector3(towerX + 5f, towerY + 0.5f, towerZ + 3f),
                Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
            EnsureCoverCollider(radio, false);

            // 3. Outer mountain treeline (70m..115m)
            for (int i = 0; i < 20; i++)
            {
                var angle = (float)i * (360f / 20f);
                var radius = 70f + (float)random.NextDouble() * 45f;
                var x = playerPos.x + radius * Mathf.Cos(angle * Deg2Rad);
                var z = playerPos.z + radius * Mathf.Sin(angle * Deg2Rad);
                var y = sampleY(new Vector3(x, 0, z));

                // Create pine clusters
                for (int j = 0; j < 3; j++)
                {
                    var offsetX = (float)random.NextDouble() * 6f - 3f;
                    var offsetZ = (float)random.NextDouble() * 6f - 3f;
                    var treePos = new Vector3(x + offsetX, y + 0.5f, z + offsetZ);
                    var prop = forestPropPrefabs[random.Next(2) == 0 ? 0 : 2]; // green or dead pine
                    var tree = InstantiatePrefab(prop, treePos, Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                    EnsureCoverCollider(tree, true);
                }
            }

            // Horizon ridges with rocks along outer edge (65m..115m)
            for (int i = 0; i < 12; i++)
            {
                var angle = (float)i * (360f / 12f);
                var radius = 65f + (float)random.NextDouble() * 50f;
                var x = playerPos.x + radius * Mathf.Cos(angle * Deg2Rad);
                var z = playerPos.z + radius * Mathf.Sin(angle * Deg2Rad);
                var y = sampleY(new Vector3(x, 0, z));

                // Place wide natural low-profile rock ridges
                var prop = GetRandomObject(naturalRockPrefabs, random);
                var scale = new Vector3(
                    16f + (float)random.NextDouble() * 8f,   // X=16..24
                    6f + (float)random.NextDouble() * 5f,    // Y=6..11
                    14f + (float)random.NextDouble() * 6f    // Z=14..20
                );
                var rotation = Quaternion.Euler(0, random.Next(360), 0);
                var go = InstantiatePrefab(prop, new Vector3(x, y - 1.5f, z), rotation, overhaulRoot);
                go.transform.localScale = scale;
                EnsureCoverCollider(go, false);
            }
        }

        // ========== Level 4: Fortified Mountain Outpost ==========
        private static void BuildLevel4(Scene scene, GameObject overhaulRoot, Vector3 playerPos, Vector2 playerPos2D,
            HashSet<GameObject> excludeObjects, LayerMask excludeLayers,
            GameObject[] naturalRockPrefabs, GameObject[] militaryPropPrefabs,
            GameObject[] forestPropPrefabs)
        {
            // Ambient settings
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 75f;
            RenderSettings.fogEndDistance = 220f;
            RenderSettings.fogColor = new Color(0.72f, 0.68f, 0.62f);

            var random = new System.Random(4004);
            var sampleY = new Func<Vector3, float>((pos) => SampleGroundY(pos, -10f));

            // 1. Fortify hilltop position (low cover barriers)
            var hillZone = new Rect(-6f, -6f - playerPos.z, 12f, 11f);
            for (int i = 0; i < 10; i++)
            {
                var pos = RandomPosInRect(hillZone, random);
                pos.y = sampleY(pos) + 0.5f;
                pos.x += playerPos.x;
                pos.z += playerPos.z;

                var prop = GetRandomObject(militaryPropPrefabs, random);
                var rotation = Quaternion.Euler(0, random.Next(360), 0);
                var go = InstantiatePrefab(prop, pos, rotation, overhaulRoot);
                EnsureCoverCollider(go, false);
            }

            // Add boulders for additional cover
            for (int i = 0; i < 6; i++)
            {
                var angle = (float)i * (360f / 6f);
                var radius = 5f + (float)random.NextDouble() * 3f;
                var x = playerPos.x + radius * Mathf.Cos(angle * Deg2Rad);
                var z = playerPos.z + radius * Mathf.Sin(angle * Deg2Rad);
                var y = sampleY(new Vector3(x, 0, z));

                var rock = InstantiatePrefab(naturalRockPrefabs[random.Next(naturalRockPrefabs.Length)], 
                    new Vector3(x, y + 0.5f, z),
                    Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                EnsureCoverCollider(rock, false);
            }

            // 2. Dress valley (Z = 16..75, X = -55..55)
            for (int i = 0; i < 35; i++)
            {
                var x = (float)random.NextDouble() * 110f - 55f;
                var z = (float)random.NextDouble() * 59f + 16f;
                var pos = new Vector3(x + playerPos.x, 0, z + playerPos.z);
                pos.y = sampleY(pos) + 0.5f;

                var type = random.Next(6);
                GameObject prop;
                if (type == 0) prop = militaryPropPrefabs[18]; // Tower_003
                else if (type == 1) prop = militaryPropPrefabs[14]; // Radiostation_001
                else if (type == 2) prop = militaryPropPrefabs[15]; // Tent_002
                else if (type == 3) prop = militaryPropPrefabs[16]; // Tent_010
                else if (type == 4) prop = GetRandomObject(naturalRockPrefabs, random);
                else prop = GetRandomObject(forestPropPrefabs, random);

                var rotation = Quaternion.Euler(0, random.Next(360), 0);
                var go = InstantiatePrefab(prop, pos, rotation, overhaulRoot);
                EnsureCoverCollider(go, false);
            }

            // Add military barriers
            for (int i = 0; i < 20; i++)
            {
                var x = (float)random.NextDouble() * 80f - 40f;
                var z = (float)random.NextDouble() * 60f + 20f;
                var pos = new Vector3(x + playerPos.x, 0, z + playerPos.z);
                pos.y = sampleY(pos) + 0.5f;

                var barrier = InstantiatePrefab(militaryPropPrefabs[random.Next(3, 8)], pos,
                    Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                EnsureCoverCollider(barrier, false);
            }

            // Add pine trees & rocks framing the valley
            for (int i = 0; i < 25; i++)
            {
                var x = (float)random.NextDouble() * 90f - 45f;
                var z = (float)random.NextDouble() * 60f + 18f;
                var pos = new Vector3(x + playerPos.x, 0, z + playerPos.z);
                pos.y = sampleY(pos) + 0.5f;

                var type = random.Next(3);
                GameObject prop;
                if (type == 0) prop = forestPropPrefabs[0]; // pine green
                else if (type == 1) prop = GetRandomObject(naturalRockPrefabs, random);
                else prop = GetRandomObject(forestPropPrefabs, random);

                var rotation = Quaternion.Euler(0, random.Next(360), 0);
                var go = InstantiatePrefab(prop, pos, rotation, overhaulRoot);
                EnsureCoverCollider(go, type == 0);
            }
        }

        // ========== Level 5: Highland Anti-Air Defense Battery ==========
        private static void BuildLevel5(Scene scene, GameObject overhaulRoot, Vector3 turretPos,
            HashSet<GameObject> excludeObjects, LayerMask excludeLayers,
            GameObject[] naturalRockPrefabs, GameObject[] militaryPropPrefabs,
            GameObject[] forestPropPrefabs)
        {
            // Ambient settings
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 80f;
            RenderSettings.fogEndDistance = 340f;
            RenderSettings.fogColor = new Color(0.88f, 0.92f, 0.98f);

            var random = new System.Random(5005);
            var sampleY = new Func<Vector3, float>((pos) => SampleGroundY(pos, -10f));

            // Strict exclusion zone for turret sky firing arc (5.5m radius above y = 4.2m)
            var turretExclusionRadius = 5.5f;
            var turretSkyArcY = 4.2f;

            // 1. AA gun nest around BixiTurret (semicircle below y = 4.1f)
            var semicircleZone = new Rect(-7f, -12f - turretPos.z, 14f, 6f);
            for (int i = 0; i < 12; i++)
            {
                var pos = RandomPosInRect(semicircleZone, random);
                pos.y = sampleY(pos) + 0.5f;
                pos.x += turretPos.x;
                pos.z += turretPos.z;

                // Strictly below y = 4.1f
                if (pos.y < turretSkyArcY - 0.5f)
                {
                    var prop = GetRandomObject(militaryPropPrefabs, random);
                    // Only low structures for sky arc
                    if (prop.name.Contains("Box") || prop.name.Contains("Barrel") || prop.name.Contains("Barrier") || prop.name.Contains("Tires"))
                    {
                        var rotation = Quaternion.Euler(0, random.Next(360), 0);
                        var go = InstantiatePrefab(prop, pos, rotation, overhaulRoot);
                        EnsureCoverCollider(go, false);
                    }
                }
            }

            // 2. Behind/flanking positions (Z = -8..-28, X = ±16..±45)
            for (int i = 0; i < 15; i++)
            {
                var xSign = random.Next(2) == 0 ? 1f : -1f;
                var x = xSign * (16f + (float)random.NextDouble() * 29f);
                var z = -8f - (float)random.NextDouble() * 20f;
                var pos = new Vector3(x + turretPos.x, 0, z + turretPos.z);
                pos.y = sampleY(pos) + 0.5f;

                // Strictly below turret sky arc
                if (pos.y < turretSkyArcY - 0.5f)
                {
                    var type = random.Next(5);
                    GameObject prop;
                    if (type == 0) prop = militaryPropPrefabs[14]; // Radiostation_001
                    else if (type == 1) prop = militaryPropPrefabs[16]; // Tent_010
                    else if (type == 2) prop = militaryPropPrefabs[15]; // Generator_004
                    else if (type == 3) prop = militaryPropPrefabs[18]; // Tower_003 (NOT lighthouse!)
                    else prop = GetRandomObject(naturalRockPrefabs, random);

                    var rotation = Quaternion.Euler(0, random.Next(360), 0);
                    var go = InstantiatePrefab(prop, pos, rotation, overhaulRoot);
                    EnsureCoverCollider(go, false);
                }
            }

            // Add pine trees & rocks for flanking cover
            for (int i = 0; i < 20; i++)
            {
                var xSign = random.Next(2) == 0 ? 1f : -1f;
                var x = xSign * (18f + (float)random.NextDouble() * 25f);
                var z = -10f - (float)random.NextDouble() * 18f;
                var pos = new Vector3(x + turretPos.x, 0, z + turretPos.z);
                pos.y = sampleY(pos) + 0.5f;

                if (pos.y < turretSkyArcY - 0.5f)
                {
                    var tree = forestPropPrefabs[random.Next(2) == 0 ? 0 : 2]; // green or dead pine
                    var treeGo = InstantiatePrefab(tree, pos, Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                    EnsureCoverCollider(treeGo, true);
                }
            }

            // 3. Dramatic 360-degree mountain ridge horizon (65m..115m)
            for (int i = 0; i < 25; i++)
            {
                var angle = (float)i * (360f / 25f);
                var radius = 65f + (float)random.NextDouble() * 50f;
                var x = turretPos.x + radius * Mathf.Cos(angle * Deg2Rad);
                var z = turretPos.z + radius * Mathf.Sin(angle * Deg2Rad);
                var y = sampleY(new Vector3(x, 0, z));

                // Check sky arc exclusion
                if (y < turretSkyArcY - 0.5f || radius > 95f)
                {
                    // Place wide natural low-profile rock ridges
                    var prop = GetRandomObject(naturalRockPrefabs, random);
                    var scale = new Vector3(
                        16f + (float)random.NextDouble() * 8f,   // X=16..24
                        6f + (float)random.NextDouble() * 5f,    // Y=6..11
                        14f + (float)random.NextDouble() * 6f    // Z=14..20
                    );
                    var rotation = Quaternion.Euler(0, random.Next(360), 0);
                    var go = InstantiatePrefab(prop, new Vector3(x, y - 1.5f, z), rotation, overhaulRoot);
                    go.transform.localScale = scale;
                    EnsureCoverCollider(go, false);

                    // Add pine tree groves on ridge
                    for (int j = 0; j < 3; j++)
                    {
                        var treeOffsetX = (random.Next(2) == 0 ? 1f : -1f) * (4f + (float)random.NextDouble() * 5f);
                        var treeOffsetZ = (random.Next(2) == 0 ? 1f : -1f) * (4f + (float)random.NextDouble() * 5f);
                        var treePos = new Vector3(x + treeOffsetX, y + 0.5f, z + treeOffsetZ);
                        var treeType = forestPropPrefabs[random.Next(2) == 0 ? 0 : 2];
                        var tree = InstantiatePrefab(treeType, treePos, Quaternion.Euler(0, random.Next(360), 0), overhaulRoot);
                        EnsureCoverCollider(tree, true);
                    }
                }
            }
        }

        // ========== Helper Methods ==========
        private static GameObject FindOrCreateRoot(Scene scene, string name)
        {
            var existing = FindGameObjectByName(name, scene.GetRootGameObjects());
            if (existing != null)
            {
                existing.transform.SetParent(null);
                existing.transform.position = Vector3.zero;
                existing.transform.rotation = Quaternion.identity;
                existing.transform.localScale = Vector3.one;
                return existing;
            }
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            return root;
        }

        private static GameObject InstantiatePrefab(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
        {
            if (prefab == null)
            {
                Debug.LogError("InstantiatePrefab: prefab is null!");
                return null;
            }
            var go = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (go != null)
            {
                go.transform.SetParent(parent);
                go.transform.position = position;
                go.transform.rotation = rotation;
                go.layer = parent.gameObject.layer;
            }
            return go;
        }

        private static GameObject InstantiatePrefab(GameObject prefab, Vector3 position, Quaternion rotation, GameObject parent)
        {
            if (prefab == null)
            {
                Debug.LogError("InstantiatePrefab: prefab is null!");
                return null;
            }
            var go = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (go != null)
            {
                go.transform.SetParent(parent.transform);
                go.transform.position = position;
                go.transform.rotation = rotation;
                go.layer = parent.layer;
            }
            return go;
        }

        private static float SampleGroundY(Vector3 xz, float fallbackY)
        {
            var hits = Physics.RaycastAll(new Vector3(xz.x, 80f, xz.z), Vector3.down, 160f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (!hit.collider) continue;
                var tr = hit.collider.transform;
                bool skip = false;
                for (Transform cur = tr; cur != null; cur = cur.parent)
                {
                    if (cur.name == "TacticalEnv_Overhaul") { skip = true; break; }
                }
                if (skip) continue;
                if (tr.GetComponentInParent<ConvoyVehicle>() != null) continue;
                if (tr.GetComponentInParent<AirTarget>() != null) continue;
                if (tr.GetComponentInParent<PlayerMotor>() != null) continue;
                if (tr.GetComponentInParent<EmplacementWeapon>() != null) continue;
                return hit.point.y;
            }
            return fallbackY < -2f ? 0f : fallbackY;
        }

        private static void EnsureCoverCollider(GameObject go, bool solidTrunkOnly = false)
        {
            if (go == null) return;
            if (go.GetComponentInChildren<Collider>() != null) return;

            if (solidTrunkOnly)
            {
                var capsule = go.AddComponent<CapsuleCollider>();
                capsule.radius = 0.45f;
                capsule.height = 5f;
                capsule.center = new Vector3(0f, 2.5f, 0f);
            }
            else
            {
                var renderers = go.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length > 0)
                {
                    var bounds = new Bounds();
                    var hasBounds = false;
                    foreach (var r in renderers)
                    {
                        if (r.bounds.size.sqrMagnitude > 0.01f)
                        {
                            if (!hasBounds)
                            {
                                bounds = r.bounds;
                                hasBounds = true;
                            }
                            else
                            {
                                bounds.Encapsulate(r.bounds);
                            }
                        }
                    }

                    if (hasBounds)
                    {
                        var box = go.AddComponent<BoxCollider>();
                        box.center = bounds.center - go.transform.position;
                        box.size = bounds.size;
                    }
                }
            }
        }

        private static List<Rect> ComputeConvoyExclusionZones(SplineContainer[] splines, Transform[] roadStrips)
        {
            var zones = new List<Rect>();
            
            // Sample spline points (40 points per spline)
            foreach (var spline in splines)
            {
                if (spline != null && spline.Spline != null && spline.Spline.Count >= 2)
                {
                    for (int i = 0; i < 40; i++)
                    {
                        var t = (float)i / 39f;
                        if (spline.Evaluate(t, out float3 p, out _, out _))
                        {
                            var samplePos = (Vector3)p;
                            var rect = new Rect(samplePos.x - 9.5f, samplePos.z - 9.5f, 19f, 19f);
                            zones.Add(rect);
                        }
                    }
                }
            }

            // Check ConvoyRoadStrip bounds
            foreach (var strip in roadStrips)
            {
                if (strip != null)
                {
                    var col = strip.GetComponent<Collider>();
                    var rend = strip.GetComponent<Renderer>();
                    var bounds = col != null ? col.bounds : (rend != null ? rend.bounds : new Bounds(strip.position, new Vector3(120f, 1f, 14f)));
                    var rect = new Rect(bounds.min.x - 4f, bounds.min.z - 4f, bounds.size.x + 8f, bounds.size.z + 8f);
                    zones.Add(rect);
                }
            }

            return zones;
        }

        private static bool IsInExclusionZone(Vector3 pos, Vector3 playerPos, float playerRadius, List<Rect> roadZones)
        {
            // Player exclusion
            var dist = Vector3.Distance(pos, playerPos);
            if (dist < playerRadius)
            {
                return true;
            }

            // Road exclusion
            var pos2D = new Vector2(pos.x, pos.z);
            foreach (var zone in roadZones)
            {
                if (zone.Contains(pos2D))
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 RandomPosInRect(Rect rect, System.Random random)
        {
            var x = rect.x + (float)random.NextDouble() * rect.width;
            var z = rect.y + (float)random.NextDouble() * rect.height;
            return new Vector3(x, 0, z);
        }

        private static T GetRandomObject<T>(T[] array, System.Random random) where T : class
        {
            if (array == null || array.Length == 0) return null;
            return array[random.Next(array.Length)];
        }

        private static GameObject[] LoadPrefabs(string[] paths)
        {
            var result = new List<GameObject>();
            foreach (var path in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null)
                {
                    result.Add(prefab);
                }
                else
                {
                    Debug.LogWarning($"TacticalEnvironmentL1To5Builder: Prefab not found at {path}");
                }
            }
            return result.ToArray();
        }

        private static T FindObject<T>(GameObject[] roots) where T : Component
        {
            foreach (var root in roots)
            {
                var comp = root.GetComponent<T>();
                if (comp != null) return comp;
                comp = root.GetComponentInChildren<T>();
                if (comp != null) return comp;
            }
            return null;
        }

        private static T FindObjectByName<T>(string name, GameObject[] roots) where T : Component
        {
            foreach (var root in roots)
            {
                if (root.name == name) return root.GetComponent<T>();
                var comp = FindComponentByName<T>(root.transform, name);
                if (comp != null) return comp;
            }
            return null;
        }

        private static T FindComponentByName<T>(Transform transform, string name) where T : Component
        {
            if (transform.name == name) return transform.GetComponent<T>();
            foreach (Transform child in transform)
            {
                var comp = FindComponentByName<T>(child, name);
                if (comp != null) return comp;
            }
            return null;
        }

        private static GameObject FindGameObjectByName(string name, GameObject[] roots)
        {
            foreach (var root in roots)
            {
                if (root.name == name) return root;
                var found = FindGameObjectByNameRecursive(root.transform, name);
                if (found != null) return found;
            }
            return null;
        }

        private static GameObject FindGameObjectByNameRecursive(Transform transform, string name)
        {
            if (transform.name == name) return transform.gameObject;
            foreach (Transform child in transform)
            {
                var found = FindGameObjectByNameRecursive(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private static T[] FindObjectsByType<T>(FindObjectsInactive findObjectsInactive, FindObjectsSortMode findObjectsSortMode) where T : Component
        {
            return Object.FindObjectsByType<T>(findObjectsInactive, findObjectsSortMode);
        }

        private static float Deg2Rad => Mathf.Deg2Rad;

        // ========== Level 5 Specific: Clean Missing Prefabs ==========
        private static void CleanLevel5(Scene scene)
        {
            var rootObjects = scene.GetRootGameObjects();
            var objectsToDestroy = new List<GameObject>();

            void ScanForBrokenObjects(Transform parent)
            {
                foreach (Transform child in parent)
                {
                    var go = child.gameObject;
                    if (go != null)
                    {
                        if (PrefabUtility.IsPrefabAssetMissing(go) || go.name.ToLower().Contains("lowpoly_dag"))
                        {
                            objectsToDestroy.Add(go);
                        }
                        else
                        {
                            ScanForBrokenObjects(child);
                        }
                    }
                }
            }

            foreach (var root in rootObjects)
            {
                if (root == null) continue;
                if (PrefabUtility.IsPrefabAssetMissing(root) || root.name.ToLower().Contains("lowpoly_dag"))
                    objectsToDestroy.Add(root);
                else
                    ScanForBrokenObjects(root.transform);
            }

            foreach (var go in objectsToDestroy)
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
