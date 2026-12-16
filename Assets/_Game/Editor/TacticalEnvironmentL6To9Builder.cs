using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Idempotent Unity 6 Editor builder that overhauls Levels 6, 7, 8 (Stealth Hangar),
    /// and 9 (test-scene Dense Pine Forest) with tactical cover, stealth flanking routes,
    /// Polytope Studio vegetation/rocks, Military_Free props, horizon ridges, and NavMesh rebaking.
    /// </summary>
    public static class TacticalEnvironmentL6To9Builder
    {
        private const string RootName = "TacticalEnv_Overhaul";
        private const string LegacyVegetationRootName = "Environment_Vegetation";

        // Exact Scene Paths
        private const string SceneL6 = "Assets/_Game/Scenes/Level06_ConvoyInfantry.unity";
        private const string SceneL7 = "Assets/_Game/Scenes/Level07_CombinedArms.unity";
        private const string SceneL8 = "Assets/_Game/Scenes/Level08_HangarRaid.unity";
        private const string SceneL9 = "Assets/_Game/Scenes/test-scene.unity";
        private const string LevelConfigL9Path = "Assets/_Game/Data/LevelConfig_09_TestArena.asset";

        // Verified Polytope Studio Rocks (clean realistic rocks only — no rune/ore rocks)
        private const string RockGeneric = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab";
        private const string RockRiverPile = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_River_Rock_Pile_02.prefab";

        // Verified Polytope Studio Trees, Shrubs, Plants, Flowers, Fences
        private const string PineGreen = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_green.prefab";
        private const string PineGreenCut = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_green_cut.prefab";
        private const string PineDead = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_dead.prefab";
        private const string PineLogs = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_logs.prefab";
        private const string PineStump = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_stump.prefab";
        private const string FruitTreeGreen = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Fruit_Tree_01_green.prefab";
        private const string ShrubGreen = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Shrubs/PT_Generic_Shrub_01_green.prefab";
        private const string ShrubDead = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Shrubs/PT_Generic_Shrub_01_dead.prefab";
        private const string Grass02 = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Plants/PT_Grass_02.prefab";
        private const string Poppy02 = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Flowers/PT_Poppy_02.prefab";
        private const string WoodFence01 = "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_01.prefab";
        private const string WoodFence02 = "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_02.prefab";

        // Verified LowPolyEnvironment Buildings, Vehicles, Fences
        private const string Warehouse01 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Warehouse01.prefab";
        private const string House1 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/House 1 .prefab";
        private const string House2 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/House 2 .prefab";
        private const string House3 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/House 3 .prefab";
        private const string House4 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/House 4 .prefab";
        private const string House5 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/House 5 .prefab";
        private const string Car1 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Car 1 .prefab";
        private const string Car2 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Car 2 .prefab";
        private const string Car3 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Car 3 .prefab";
        private const string Fence01 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Fence01.prefab";
        private const string Fence02 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Fence02.prefab";
        private const string Fence03 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Fence03.prefab";
        private const string Fence04 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Fence04.prefab";
        private const string Fence05 = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Fence05.prefab";
        private const string Gate = "Assets/ThirdParty/LowPolyEnvironment/Prefabs/Gate .prefab";

        // Verified Military_Free Buildings, Decorations, Vehicles
        private const string Radiostation001 = "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Radiostation_001.prefab";
        private const string Tent002 = "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tent_002.prefab";
        private const string Tent010 = "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tent_010.prefab";
        private const string Tower003 = "Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tower_003.prefab";
        private const string Barrier004 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_004.prefab";
        private const string Barrier006 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab";
        private const string Barrier007 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_007.prefab";
        private const string Barrier008 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_008.prefab";
        private const string Barrier009 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_009.prefab";
        private const string Hedgehog001 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Hedgehog_001.prefab";
        private const string Barrel005 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrel_005.prefab";
        private const string Box003 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab";
        private const string Box005 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_005.prefab";
        private const string Box022 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_022.prefab";
        private const string Tires001 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Tires_001.prefab";
        private const string Protection001 = "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Protection_001.prefab";
        private const string Generator004 = "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Generator_004.prefab";

        // Strict Exclusion Radii
        private const float PlayerExclusionRadius = 4.5f;
        private const float EnemyExclusionRadius = 2.8f;
        private const float CaptureZoneExclusionRadius = 5.5f;
        private const float ConvoySplineExclusionRadius = 9.5f;

        private static readonly string[] IgnoredRaycastComponentNames =
        {
            "PlayerMotor",
            "EnemySoldierAI",
            "ConvoyVehicle",
            "AirTarget",
            "HangarCaptureZone",
            "EmplacementWeapon"
        };

        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>(StringComparer.Ordinal);

        private enum ColliderMode
        {
            None,
            SolidCover,
            TrunkOnly
        }

        private sealed class PlacementContext
        {
            public Scene Scene;
            public GameObject Root;
            public Transform RootTransform;
            public readonly List<Vector3> PlayerPositions = new List<Vector3>();
            public readonly List<Vector3> EnemyPositions = new List<Vector3>();
            public readonly List<Vector3> CaptureZonePositions = new List<Vector3>();
            public readonly List<Vector3> SplineSamplePoints = new List<Vector3>();
            public readonly List<PlacedEntry> PlacedProps = new List<PlacedEntry>();
            public Terrain[] Terrains = Array.Empty<Terrain>();
            public int PlacedCount;
        }

        private readonly struct PlacedEntry
        {
            public readonly Vector3 Position;
            public readonly float FootprintRadius;

            public PlacedEntry(Vector3 position, float footprintRadius)
            {
                Position = position;
                FootprintRadius = footprintRadius;
            }
        }

        [MenuItem("MobileTacticalFPS/Rebuild Tactical Environments (L6-L9)")]
        public static void ApplyAll()
        {
            PrefabCache.Clear();

            string originalScenePath = SceneManager.GetActiveScene().path;
            if (!string.IsNullOrEmpty(originalScenePath) && SceneManager.GetActiveScene().isDirty)
            {
                EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            }

            try
            {
                RebuildScene(SceneL6, isConvoyScene: true, BuildLevel06);
                RebuildScene(SceneL7, isConvoyScene: true, BuildLevel07);
                RebuildScene(SceneL8, isConvoyScene: false, BuildLevel08);
                RebuildScene(SceneL9, isConvoyScene: false, BuildLevel09);
                UpdateLevel09ConfigAsset();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[TacticalEnvironmentL6To9Builder] Completed tactical environment overhaul for Levels 6, 7, 8, and 9.");
            }
            finally
            {
                PrefabCache.Clear();
                if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
                {
                    EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
                }
            }
        }

        private static void RebuildScene(string scenePath, bool isConvoyScene, Action<PlacementContext> buildAction)
        {
            if (!File.Exists(scenePath))
            {
                Debug.LogError($"[TacticalEnvironmentL6To9Builder] Scene not found at '{scenePath}'. Skipping.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError($"[TacticalEnvironmentL6To9Builder] Failed to open scene '{scenePath}'.");
                return;
            }

            CleanupOldRoots(scene);
            Physics.SyncTransforms();

            GameObject root = CreateSceneRoot(scene);
            PlacementContext ctx = BuildPlacementContext(scene, root, isConvoyScene);

            buildAction(ctx);

            Physics.SyncTransforms();
            RebakeNavMeshIfNeeded(ctx);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[TacticalEnvironmentL6To9Builder] Rebuilt '{scene.name}' ({scenePath}) — placed {ctx.PlacedCount} tactical props.");
        }

        private static void CleanupOldRoots(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject go = roots[i];
                if (go == null)
                    continue;

                if (string.Equals(go.name, RootName, StringComparison.Ordinal) ||
                    string.Equals(go.name, LegacyVegetationRootName, StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            // Also catch any nested legacy Environment_Vegetation or previous TacticalEnv_Overhaul
            Transform[] allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null)
                    continue;

                if (string.Equals(t.name, RootName, StringComparison.Ordinal) ||
                    string.Equals(t.name, LegacyVegetationRootName, StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
                }
            }
        }

        private static GameObject CreateSceneRoot(Scene scene)
        {
            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.SetParent(null, false);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            return root;
        }

        private static Transform CreateCategoryGroup(PlacementContext ctx, string groupName)
        {
            GameObject group = new GameObject(groupName);
            group.transform.SetParent(ctx.RootTransform, false);
            group.transform.localPosition = Vector3.zero;
            group.transform.localRotation = Quaternion.identity;
            group.transform.localScale = Vector3.one;
            return group.transform;
        }

        private static PlacementContext BuildPlacementContext(Scene scene, GameObject root, bool sampleSplines)
        {
            PlacementContext ctx = new PlacementContext
            {
                Scene = scene,
                Root = root,
                RootTransform = root.transform,
                Terrains = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude)
            };

            PlayerMotor[] players = UnityEngine.Object.FindObjectsByType<PlayerMotor>(FindObjectsInactive.Include);
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] != null)
                    ctx.PlayerPositions.Add(players[i].transform.position);
            }

            EnemySoldierAI[] enemies = UnityEngine.Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include);
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null)
                    ctx.EnemyPositions.Add(enemies[i].transform.position);
            }

            HangarCaptureZone[] zones = UnityEngine.Object.FindObjectsByType<HangarCaptureZone>(FindObjectsInactive.Include);
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i] != null)
                    ctx.CaptureZonePositions.Add(zones[i].transform.position);
            }

            if (sampleSplines)
            {
                SampleAllSplineContainers(ctx.SplineSamplePoints, samplesPerSpline: 40);
            }

            return ctx;
        }

        private static void SampleAllSplineContainers(List<Vector3> outputPoints, int samplesPerSpline)
        {
            if (samplesPerSpline < 2)
                samplesPerSpline = 40;

            MonoBehaviour[] allBehaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            for (int i = 0; i < allBehaviours.Length; i++)
            {
                MonoBehaviour mb = allBehaviours[i];
                if (mb == null)
                    continue;

                Type type = mb.GetType();
                if (!string.Equals(type.Name, "SplineContainer", StringComparison.Ordinal))
                    continue;

                MethodInfo evalSingle = type.GetMethod("EvaluatePosition", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(float) }, null);
                MethodInfo evalIndexed = type.GetMethod("EvaluatePosition", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int), typeof(float) }, null);

                int splineCount = 1;
                PropertyInfo splinesProp = type.GetProperty("Splines", BindingFlags.Public | BindingFlags.Instance);
                if (splinesProp != null)
                {
                    object splinesCollection = splinesProp.GetValue(mb);
                    if (splinesCollection != null)
                    {
                        PropertyInfo countProp = splinesCollection.GetType().GetProperty("Count");
                        if (countProp != null && countProp.GetValue(splinesCollection) is int c && c > 0)
                            splineCount = c;
                    }
                }

                for (int s = 0; s < splineCount; s++)
                {
                    for (int step = 0; step < samplesPerSpline; step++)
                    {
                        float t = step / (float)(samplesPerSpline - 1);
                        object rawPoint = null;

                        if (evalIndexed != null)
                        {
                            rawPoint = evalIndexed.Invoke(mb, new object[] { s, t });
                        }
                        else if (evalSingle != null && s == 0)
                        {
                            rawPoint = evalSingle.Invoke(mb, new object[] { t });
                        }

                        if (TryExtractVector3(rawPoint, out Vector3 worldPoint))
                        {
                            outputPoints.Add(worldPoint);
                        }
                    }
                }
            }
        }

        private static bool TryExtractVector3(object value, out Vector3 result)
        {
            if (value is Vector3 v)
            {
                result = v;
                return true;
            }

            if (value != null)
            {
                Type t = value.GetType();
                FieldInfo fx = t.GetField("x", BindingFlags.Public | BindingFlags.Instance);
                FieldInfo fy = t.GetField("y", BindingFlags.Public | BindingFlags.Instance);
                FieldInfo fz = t.GetField("z", BindingFlags.Public | BindingFlags.Instance);
                if (fx != null && fy != null && fz != null)
                {
                    result = new Vector3(
                        Convert.ToSingle(fx.GetValue(value)),
                        Convert.ToSingle(fy.GetValue(value)),
                        Convert.ToSingle(fz.GetValue(value)));
                    return true;
                }
            }

            result = Vector3.zero;
            return false;
        }

        private static float SampleGroundY(PlacementContext ctx, Vector3 xz, float fallbackY = 0f)
        {
            Vector3 origin = new Vector3(xz.x, 140f, xz.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 220f, ~0, QueryTriggerInteraction.Ignore);

            if (hits != null && hits.Length > 0)
            {
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider col = hits[i].collider;
                    if (col == null)
                        continue;

                    if (ShouldIgnoreColliderForGroundSample(col.transform, ctx.RootTransform))
                        continue;

                    return hits[i].point.y;
                }
            }

            if (ctx.Terrains != null && ctx.Terrains.Length > 0)
            {
                for (int i = 0; i < ctx.Terrains.Length; i++)
                {
                    Terrain terrain = ctx.Terrains[i];
                    if (terrain == null || terrain.terrainData == null)
                        continue;

                    Vector3 tPos = terrain.transform.position;
                    Vector3 tSize = terrain.terrainData.size;
                    if (xz.x >= tPos.x && xz.x <= tPos.x + tSize.x &&
                        xz.z >= tPos.z && xz.z <= tPos.z + tSize.z)
                    {
                        return terrain.SampleHeight(new Vector3(xz.x, 0f, xz.z)) + tPos.y;
                    }
                }
            }

            if (Terrain.activeTerrain != null)
            {
                return Terrain.activeTerrain.SampleHeight(new Vector3(xz.x, 0f, xz.z)) + Terrain.activeTerrain.transform.position.y;
            }

            return fallbackY;
        }

        private static bool ShouldIgnoreColliderForGroundSample(Transform hitTransform, Transform overhaulRoot)
        {
            Transform current = hitTransform;
            while (current != null)
            {
                if (current == overhaulRoot || string.Equals(current.name, RootName, StringComparison.Ordinal))
                    return true;

                Component[] components = current.GetComponents<Component>();
                for (int i = 0; i < components.Length; i++)
                {
                    Component comp = components[i];
                    if (comp == null)
                        continue;

                    string typeName = comp.GetType().Name;
                    for (int n = 0; n < IgnoredRaycastComponentNames.Length; n++)
                    {
                        if (string.Equals(typeName, IgnoredRaycastComponentNames[n], StringComparison.Ordinal))
                            return true;
                    }
                }

                current = current.parent;
            }

            return false;
        }

        private static bool IsWithinExclusionZone(PlacementContext ctx, float x, float z, float extraPadding = 0f, float minOverlapSpacing = 0f)
        {
            float playerDistSq = (PlayerExclusionRadius + extraPadding) * (PlayerExclusionRadius + extraPadding);
            for (int i = 0; i < ctx.PlayerPositions.Count; i++)
            {
                if (FlatDistSq(x, z, ctx.PlayerPositions[i]) < playerDistSq)
                    return true;
            }

            float enemyDistSq = (EnemyExclusionRadius + extraPadding) * (EnemyExclusionRadius + extraPadding);
            for (int i = 0; i < ctx.EnemyPositions.Count; i++)
            {
                if (FlatDistSq(x, z, ctx.EnemyPositions[i]) < enemyDistSq)
                    return true;
            }

            float zoneDistSq = (CaptureZoneExclusionRadius + extraPadding) * (CaptureZoneExclusionRadius + extraPadding);
            for (int i = 0; i < ctx.CaptureZonePositions.Count; i++)
            {
                if (FlatDistSq(x, z, ctx.CaptureZonePositions[i]) < zoneDistSq)
                    return true;
            }

            float splineDistSq = (ConvoySplineExclusionRadius + extraPadding) * (ConvoySplineExclusionRadius + extraPadding);
            for (int i = 0; i < ctx.SplineSamplePoints.Count; i++)
            {
                if (FlatDistSq(x, z, ctx.SplineSamplePoints[i]) < splineDistSq)
                    return true;
            }

            if (minOverlapSpacing > 0f)
            {
                for (int i = 0; i < ctx.PlacedProps.Count; i++)
                {
                    PlacedEntry entry = ctx.PlacedProps[i];
                    float minDist = minOverlapSpacing + entry.FootprintRadius;
                    if (FlatDistSq(x, z, entry.Position) < minDist * minDist)
                        return true;
                }
            }

            return false;
        }

        private static float FlatDistSq(float x, float z, Vector3 b)
        {
            float dx = x - b.x;
            float dz = z - b.z;
            return dx * dx + dz * dz;
        }

        private static GameObject LoadPrefab(string assetPath)
        {
            if (PrefabCache.TryGetValue(assetPath, out GameObject cached))
                return cached;

            GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (loaded == null)
            {
                Debug.LogWarning($"[TacticalEnvironmentL6To9Builder] Prefab not found at '{assetPath}'.");
            }

            PrefabCache[assetPath] = loaded;
            return loaded;
        }

        private static GameObject TryPlaceProp(
            PlacementContext ctx,
            Transform parent,
            string prefabPath,
            float x,
            float z,
            float yawDeg,
            Vector3 scale,
            ColliderMode colliderMode,
            float yOffset = 0f,
            float extraExclusionPadding = 0f,
            float footprintRadius = 0f,
            bool checkOverlap = false,
            float fallbackY = 0f)
        {
            if (IsWithinExclusionZone(ctx, x, z, extraExclusionPadding, checkOverlap ? footprintRadius : 0f))
                return null;

            GameObject prefab = LoadPrefab(prefabPath);
            if (prefab == null)
                return null;

            float groundY = SampleGroundY(ctx, new Vector3(x, 0f, z), fallbackY);

            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, ctx.Scene) as GameObject;
            if (instance == null)
                return null;

            instance.transform.SetParent(parent, true);
            instance.transform.position = new Vector3(x, groundY + yOffset, z);
            instance.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            instance.transform.localScale = scale;

            if (colliderMode == ColliderMode.TrunkOnly)
            {
                EnsureCoverCollider(instance, solidTrunkOnly: true);
            }
            else if (colliderMode == ColliderMode.SolidCover)
            {
                EnsureCoverCollider(instance, solidTrunkOnly: false);
            }

            if (footprintRadius > 0f)
            {
                ctx.PlacedProps.Add(new PlacedEntry(instance.transform.position, footprintRadius));
            }

            ctx.PlacedCount++;
            return instance;
        }

        private static void EnsureCoverCollider(GameObject go, bool solidTrunkOnly)
        {
            if (go == null)
                return;

            if (go.GetComponentInChildren<Collider>(true) != null)
                return;

            if (solidTrunkOnly)
            {
                CapsuleCollider trunk = go.AddComponent<CapsuleCollider>();
                trunk.radius = 0.45f;
                trunk.height = 5.5f;
                trunk.center = new Vector3(0f, 2.75f, 0f);
                return;
            }

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
            {
                BoxCollider fallback = go.AddComponent<BoxCollider>();
                fallback.center = new Vector3(0f, 0.75f, 0f);
                fallback.size = new Vector3(1.5f, 1.5f, 1.5f);
                return;
            }

            bool hasBounds = false;
            Vector3 localMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 localMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            Transform rootTransform = go.transform;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null)
                    continue;

                Bounds b = r.bounds;
                Vector3 c = b.center;
                Vector3 e = b.extents;

                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 worldCorner = new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z);
                            Vector3 localCorner = rootTransform.InverseTransformPoint(worldCorner);
                            localMin = Vector3.Min(localMin, localCorner);
                            localMax = Vector3.Max(localMax, localCorner);
                            hasBounds = true;
                        }
                    }
                }
            }

            BoxCollider box = go.AddComponent<BoxCollider>();
            if (hasBounds)
            {
                Vector3 size = localMax - localMin;
                size.x = Mathf.Max(0.25f, size.x);
                size.y = Mathf.Max(0.25f, size.y);
                size.z = Mathf.Max(0.25f, size.z);
                box.center = (localMin + localMax) * 0.5f;
                box.size = size;
            }
            else
            {
                box.center = new Vector3(0f, 0.75f, 0f);
                box.size = new Vector3(1.5f, 1.5f, 1.5f);
            }
        }

        private static void RebakeNavMeshIfNeeded(PlacementContext ctx)
        {
            if (ctx.EnemyPositions.Count == 0)
                return;

            NavMeshSurface[] surfaces = UnityEngine.Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Exclude);
            for (int i = 0; i < surfaces.Length; i++)
            {
                NavMeshSurface surface = surfaces[i];
                if (surface == null)
                    continue;

                surface.BuildNavMesh();
                EditorUtility.SetDirty(surface);
            }
        }

        private static Light FindOrCreateDirectionalLight(Scene scene)
        {
            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                    return lights[i];
            }

            GameObject lightGo = new GameObject("Directional Light");
            SceneManager.MoveGameObjectToScene(lightGo, scene);
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            return dirLight;
        }

        private static void PlaceHorizonRidgeRing(
            PlacementContext ctx,
            Transform parent,
            Vector2 centerXZ,
            float minRadius,
            float maxRadius,
            int count,
            System.Random rng)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + NextRange(rng, -0.08f, 0.08f);
                float radius = NextRange(rng, minRadius, maxRadius);
                float x = centerXZ.x + Mathf.Cos(angle) * radius;
                float z = centerXZ.y + Mathf.Sin(angle) * radius;
                float yaw = NextRange(rng, 0f, 360f);

                Vector3 scale = new Vector3(
                    NextRange(rng, 16f, 24f),
                    NextRange(rng, 5f, 10f),
                    NextRange(rng, 14f, 20f));

                TryPlaceProp(
                    ctx,
                    parent,
                    RockGeneric,
                    x,
                    z,
                    yaw,
                    scale,
                    ColliderMode.None,
                    yOffset: -1.5f,
                    extraExclusionPadding: 6f,
                    footprintRadius: 0f,
                    checkOverlap: false);
            }
        }

        private static float NextRange(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }

        private static string Pick(System.Random rng, string[] options)
        {
            return options[rng.Next(options.Length)];
        }

        // =========================================================================
        // LEVEL 6: FORTIFIED CHECKPOINT VILLAGE ROAD
        // =========================================================================
        private static void BuildLevel06(PlacementContext ctx)
        {
            System.Random rng = new System.Random(6006);

            Transform playerCover = CreateCategoryGroup(ctx, "PlayerRidgeCover");
            Transform village = CreateCategoryGroup(ctx, "CheckpointVillage");
            Transform foliage = CreateCategoryGroup(ctx, "TreesAndRocks");
            Transform ridges = CreateCategoryGroup(ctx, "HorizonRidges");

            // Player ridge cover flanking (0, 2, 0.8) — strictly outside 4.5m player radius
            TryPlaceProp(ctx, playerCover, Protection001, -5.2f, 2.4f, 18f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.8f);
            TryPlaceProp(ctx, playerCover, Protection001, 5.4f, 2.2f, -15f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.8f);
            TryPlaceProp(ctx, playerCover, Barrier006, -7.8f, 3.6f, 12f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.5f);
            TryPlaceProp(ctx, playerCover, Barrier007, 7.6f, 3.4f, -10f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.5f);
            TryPlaceProp(ctx, playerCover, Box003, -6.2f, 1.4f, 35f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.0f);
            TryPlaceProp(ctx, playerCover, Box005, 6.4f, 1.5f, -28f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.0f);
            TryPlaceProp(ctx, playerCover, RockGeneric, -10.5f, 4.2f, 45f, new Vector3(1.3f, 1.1f, 1.2f), ColliderMode.SolidCover, yOffset: -0.15f, footprintRadius: 1.8f);
            TryPlaceProp(ctx, playerCover, RockGeneric, 10.8f, 3.8f, 130f, new Vector3(1.2f, 1.0f, 1.4f), ColliderMode.SolidCover, yOffset: -0.15f, footprintRadius: 1.8f);
            TryPlaceProp(ctx, playerCover, Barrel005, -9.0f, 2.0f, 0f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 0.8f);
            TryPlaceProp(ctx, playerCover, Tires001, 9.2f, 2.2f, 25f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.0f);

            // Checkpoint village buildings & fortifications around engagement zone (outside 9.5m spline & 2.8m soldier radius)
            TryPlaceProp(ctx, village, House1, -24f, 18f, 82f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 4.5f, checkOverlap: true);
            TryPlaceProp(ctx, village, House2, -26f, 34f, 95f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 4.5f, checkOverlap: true);
            TryPlaceProp(ctx, village, House3, 25f, 20f, -88f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 4.5f, checkOverlap: true);
            TryPlaceProp(ctx, village, House4, 24f, 38f, -102f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 4.5f, checkOverlap: true);
            TryPlaceProp(ctx, village, Tower003, -20f, 44f, 155f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 3.0f, checkOverlap: true);
            TryPlaceProp(ctx, village, Tower003, 21f, 46f, -155f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 3.0f, checkOverlap: true);
            TryPlaceProp(ctx, village, Tent002, -18f, 26f, 70f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 3.2f, checkOverlap: true);
            TryPlaceProp(ctx, village, Tent002, 19f, 29f, -75f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 3.2f, checkOverlap: true);

            // Checkpoint tactical props, barriers, vehicles
            TryPlaceProp(ctx, village, Car1, -16.5f, 14f, 25f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.5f, checkOverlap: true);
            TryPlaceProp(ctx, village, Car2, 17.5f, 15f, -38f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.5f, checkOverlap: true);
            TryPlaceProp(ctx, village, Barrier004, -14.5f, 22f, 78f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.6f, checkOverlap: true);
            TryPlaceProp(ctx, village, Barrier008, 15.0f, 24f, -82f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.6f, checkOverlap: true);
            TryPlaceProp(ctx, village, Barrier004, -15.5f, 36f, 92f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.6f, checkOverlap: true);
            TryPlaceProp(ctx, village, Barrier008, 15.5f, 35f, -85f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.6f, checkOverlap: true);
            TryPlaceProp(ctx, village, Tires001, -13.5f, 29f, 40f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.2f, checkOverlap: true);
            TryPlaceProp(ctx, village, Barrel005, 13.8f, 30f, 15f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.0f, checkOverlap: true);
            TryPlaceProp(ctx, village, Box003, -15.0f, 19f, 12f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.1f, checkOverlap: true);
            TryPlaceProp(ctx, village, Box005, 16.0f, 21f, -20f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.1f, checkOverlap: true);

            // Village perimeter fences
            string[] villageFences = { Fence01, Fence02, Fence03 };
            for (int i = 0; i < 6; i++)
            {
                float z = 10f + i * 7.5f;
                TryPlaceProp(ctx, village, Pick(rng, villageFences), -31f, z, 90f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.5f, checkOverlap: true);
                TryPlaceProp(ctx, village, Pick(rng, villageFences), 31f, z, -90f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.5f, checkOverlap: true);
            }

            // Trees, shrubs & Polytope boulders framing the checkpoint valley
            string[] l6Trees = { PineGreen, PineGreenCut, FruitTreeGreen };
            for (int i = 0; i < 42; i++)
            {
                float x = NextRange(rng, -52f, 52f);
                float z = NextRange(rng, -12f, 58f);
                if (Mathf.Abs(x) < 13f && z > 6f && z < 42f)
                    continue;

                float s = NextRange(rng, 0.9f, 1.45f);
                TryPlaceProp(ctx, foliage, Pick(rng, l6Trees), x, z, NextRange(rng, 0f, 360f), Vector3.one * s, ColliderMode.TrunkOnly, yOffset: -0.1f, footprintRadius: 2.2f, checkOverlap: true);
            }

            string[] l6Rocks = { RockGeneric, RockRiverPile };
            for (int i = 0; i < 20; i++)
            {
                float x = NextRange(rng, -44f, 44f);
                float z = NextRange(rng, -8f, 54f);
                float s = NextRange(rng, 0.75f, 1.45f);
                TryPlaceProp(ctx, foliage, Pick(rng, l6Rocks), x, z, NextRange(rng, 0f, 360f), Vector3.one * s, ColliderMode.SolidCover, yOffset: -0.12f, footprintRadius: 1.6f, checkOverlap: true);
            }

            for (int i = 0; i < 18; i++)
            {
                float x = NextRange(rng, -42f, 42f);
                float z = NextRange(rng, -6f, 50f);
                float s = NextRange(rng, 0.85f, 1.3f);
                TryPlaceProp(ctx, foliage, ShrubGreen, x, z, NextRange(rng, 0f, 360f), Vector3.one * s, ColliderMode.None, yOffset: -0.05f, footprintRadius: 1.0f, checkOverlap: true);
            }

            // Wide Polytope rock horizon ridgelines (58m..110m)
            PlaceHorizonRidgeRing(ctx, ridges, new Vector2(0f, 24f), 62f, 108f, 26, rng);
        }

        // =========================================================================
        // LEVEL 7: CONTESTED WARZONE VALLEY (CONVOY + GUNSHIP)
        // =========================================================================
        private static void BuildLevel07(PlacementContext ctx)
        {
            System.Random rng = new System.Random(7007);

            Transform ridgeFort = CreateCategoryGroup(ctx, "PlayerRidgeFortification");
            Transform valley = CreateCategoryGroup(ctx, "WarzoneValley");
            Transform foliage = CreateCategoryGroup(ctx, "RocksAndPines");
            Transform ridges = CreateCategoryGroup(ctx, "HorizonRidges");

            // Fortify player's high ridge vantage (0, 4, 2.2) — shelter against gunship & convoy fire
            TryPlaceProp(ctx, ridgeFort, Protection001, -5.5f, 4.2f, 22f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.8f);
            TryPlaceProp(ctx, ridgeFort, Protection001, 5.5f, 4.0f, -20f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.8f);
            TryPlaceProp(ctx, ridgeFort, Barrier007, -8.4f, 5.4f, 15f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.6f);
            TryPlaceProp(ctx, ridgeFort, Barrier009, 8.2f, 5.2f, -15f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.6f);
            TryPlaceProp(ctx, ridgeFort, Box003, -6.4f, 1.6f, 30f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.1f);
            TryPlaceProp(ctx, ridgeFort, Box022, 6.6f, 1.8f, -25f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.2f);
            TryPlaceProp(ctx, ridgeFort, RockGeneric, -11.2f, 3.2f, 65f, new Vector3(1.45f, 1.35f, 1.3f), ColliderMode.SolidCover, yOffset: -0.18f, footprintRadius: 2.0f);
            TryPlaceProp(ctx, ridgeFort, RockGeneric, 11.4f, 3.4f, 115f, new Vector3(1.4f, 1.3f, 1.45f), ColliderMode.SolidCover, yOffset: -0.18f, footprintRadius: 2.0f);
            TryPlaceProp(ctx, ridgeFort, RockGeneric, -4.8f, -3.2f, 15f, new Vector3(1.2f, 1.1f, 1.1f), ColliderMode.SolidCover, yOffset: -0.15f, footprintRadius: 1.6f);
            TryPlaceProp(ctx, ridgeFort, RockGeneric, 5.2f, -3.0f, 145f, new Vector3(1.25f, 1.15f, 1.15f), ColliderMode.SolidCover, yOffset: -0.15f, footprintRadius: 1.6f);

            // Warzone valley flanks (outside 9.5m spline clearance)
            TryPlaceProp(ctx, valley, Warehouse01, -28f, 28f, 84f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 6.0f, checkOverlap: true);
            TryPlaceProp(ctx, valley, Radiostation001, 29f, 30f, -92f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 4.5f, checkOverlap: true);
            TryPlaceProp(ctx, valley, Tower003, -24f, 46f, 150f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 3.0f, checkOverlap: true);
            TryPlaceProp(ctx, valley, Tower003, 25f, 48f, -145f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 3.0f, checkOverlap: true);
            TryPlaceProp(ctx, valley, House2, -32f, 14f, 75f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 4.5f, checkOverlap: true);
            TryPlaceProp(ctx, valley, House3, 30f, 16f, -80f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 4.5f, checkOverlap: true);
            TryPlaceProp(ctx, valley, House5, 28f, 54f, -110f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 4.5f, checkOverlap: true);
            TryPlaceProp(ctx, valley, Tent010, -22f, 18f, 65f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 3.5f, checkOverlap: true);
            TryPlaceProp(ctx, valley, Generator004, 21f, 24f, -60f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.0f, checkOverlap: true);
            TryPlaceProp(ctx, valley, Car2, -18f, 22f, 32f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.5f, checkOverlap: true);
            TryPlaceProp(ctx, valley, Car3, 19f, 38f, -45f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.5f, checkOverlap: true);

            // Anti-vehicle hedgehogs & warzone debris along flanks
            for (int i = 0; i < 8; i++)
            {
                float z = 12f + i * 6.5f;
                TryPlaceProp(ctx, valley, Hedgehog001, -15.5f - (i % 2) * 3f, z, NextRange(rng, 0f, 90f), Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.4f, checkOverlap: true);
                TryPlaceProp(ctx, valley, Hedgehog001, 15.5f + (i % 2) * 3f, z, NextRange(rng, 0f, 90f), Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.4f, checkOverlap: true);
            }

            string[] warProps = { Barrel005, Tires001, Box003, Box022, Barrier007, Barrier009 };
            for (int i = 0; i < 16; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float x = side * NextRange(rng, 14f, 34f);
                float z = NextRange(rng, 8f, 56f);
                TryPlaceProp(ctx, valley, Pick(rng, warProps), x, z, NextRange(rng, 0f, 360f), Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.4f, checkOverlap: true);
            }

            // Battle-scarred pines (mix of dead & green) and Polytope rocks
            string[] l7Trees = { PineDead, PineGreen, PineGreenCut };
            for (int i = 0; i < 38; i++)
            {
                float x = NextRange(rng, -58f, 58f);
                float z = NextRange(rng, -14f, 64f);
                float s = NextRange(rng, 0.9f, 1.5f);
                TryPlaceProp(ctx, foliage, Pick(rng, l7Trees), x, z, NextRange(rng, 0f, 360f), Vector3.one * s, ColliderMode.TrunkOnly, yOffset: -0.1f, footprintRadius: 2.4f, checkOverlap: true);
            }

            string[] l7Rocks = { RockGeneric, RockRiverPile };
            for (int i = 0; i < 24; i++)
            {
                float x = NextRange(rng, -52f, 52f);
                float z = NextRange(rng, -10f, 60f);
                float s = NextRange(rng, 0.8f, 1.5f);
                TryPlaceProp(ctx, foliage, Pick(rng, l7Rocks), x, z, NextRange(rng, 0f, 360f), Vector3.one * s, ColliderMode.SolidCover, yOffset: -0.14f, footprintRadius: 1.8f, checkOverlap: true);
            }

            // Wide Polytope rock horizon ridgelines
            PlaceHorizonRidgeRing(ctx, ridges, new Vector2(0f, 28f), 66f, 114f, 28, rng);
        }

        // =========================================================================
        // LEVEL 8: STEALTH MILITARY HANGAR COMPOUND (TWILIGHT OPS)
        // =========================================================================
        private static void BuildLevel08(PlacementContext ctx)
        {
            System.Random rng = new System.Random(8008);

            // 1. Atmospheric Twilight Stealth Mood
            Light sun = FindOrCreateDirectionalLight(ctx.Scene);
            sun.transform.eulerAngles = new Vector3(18f, -135f, 0f);
            sun.color = new Color(0.92f, 0.78f, 0.68f, 1f);
            sun.intensity = 0.85f;
            EditorUtility.SetDirty(sun);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.26f, 0.31f, 0.40f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 120f;
            RenderSettings.fogColor = new Color(0.24f, 0.29f, 0.38f, 1f);

            Transform perimeter = CreateCategoryGroup(ctx, "CompoundPerimeter");
            Transform stealthFlanks = CreateCategoryGroup(ctx, "StealthFlankingLanes");
            Transform courtyard = CreateCategoryGroup(ctx, "CourtyardCover");
            Transform backdrop = CreateCategoryGroup(ctx, "HangarBackdrop");
            Transform ridges = CreateCategoryGroup(ctx, "HorizonRidges");

            // 2. Perimeter security fences (X = ±24, Z = -2..46) & 4 corner watchtowers
            TryPlaceProp(ctx, perimeter, Tower003, -21f, 4f, 45f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.8f);
            TryPlaceProp(ctx, perimeter, Tower003, 21f, 4f, -45f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.8f);
            TryPlaceProp(ctx, perimeter, Tower003, -21f, 40f, 135f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.8f);
            TryPlaceProp(ctx, perimeter, Tower003, 21f, 40f, -135f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.8f);

            string[] perimeterFences = { Fence01, Fence02, Fence03, Fence04 };
            // West & East fence lines (X = ±24, Z = -2..46)
            for (float z = -2f; z <= 46f; z += 6f)
            {
                TryPlaceProp(ctx, perimeter, Pick(rng, perimeterFences), -24f, z, 90f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.2f);
                TryPlaceProp(ctx, perimeter, Pick(rng, perimeterFences), 24f, z, -90f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.2f);
            }
            // North back perimeter (Z = 46, X = -22..22)
            for (float x = -21f; x <= 21f; x += 6f)
            {
                TryPlaceProp(ctx, perimeter, Pick(rng, perimeterFences), x, 46f, 0f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.2f);
            }
            // South front perimeter with entry gap near player approach (Z = -2)
            TryPlaceProp(ctx, perimeter, Barrier008, -18f, -2f, 0f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.5f);
            TryPlaceProp(ctx, perimeter, Barrier009, -11.5f, -2f, 0f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.5f);
            TryPlaceProp(ctx, perimeter, Barrier009, 11.5f, -2f, 0f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.5f);
            TryPlaceProp(ctx, perimeter, Barrier008, 18f, -2f, 0f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.5f);
            // Open military checkpoint entry framed by flank hedgehogs (clear sightline into courtyard)
            TryPlaceProp(ctx, perimeter, Hedgehog001, -6.2f, -2f, 20f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.0f);
            TryPlaceProp(ctx, perimeter, Hedgehog001, 6.2f, -2f, -20f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.0f);

            // 3. Left Stealth Flank (X = -13..-17, Z = -5..32) — rhythmic waist-high cover every 6–8m
            TryPlaceProp(ctx, stealthFlanks, Box003, -14.5f, -4.5f, 15f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.2f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Barrel005, -16.0f, -3.5f, 0f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 0.9f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Barrier006, -15.0f, 2.5f, 82f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.4f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Car1, -15.5f, 9.5f, 8f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.2f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Generator004, -14.5f, 16.5f, 90f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.6f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Box022, -16.0f, 23.0f, 12f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.3f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Tires001, -14.0f, 24.5f, 35f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.0f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Tent002, -16.5f, 31.0f, 90f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.8f, checkOverlap: true);

            // 4. Right Stealth Flank (X = 13..17, Z = -5..32) — rhythmic waist-high cover every 6–8m
            TryPlaceProp(ctx, stealthFlanks, Box005, 14.5f, -4.5f, -18f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.2f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Tires001, 16.2f, -3.2f, 25f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.0f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Barrier007, 15.0f, 2.5f, -85f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.4f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Car2, 15.5f, 9.5f, -12f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.2f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Box003, 14.2f, 16.5f, -25f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.2f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Barrel005, 16.0f, 17.5f, 0f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 0.9f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Generator004, 15.0f, 23.5f, -90f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.6f, checkOverlap: true);
            TryPlaceProp(ctx, stealthFlanks, Tent002, 16.5f, 31.0f, -90f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.8f, checkOverlap: true);

            // 5. Courtyard tactical cover clusters (Z = -4..14, strictly respecting 2.8m guard & 5.5m capture zone)
            TryPlaceProp(ctx, courtyard, Barrier006, -5.8f, -3.5f, 12f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.3f, checkOverlap: true);
            TryPlaceProp(ctx, courtyard, Barrier007, 5.8f, -3.5f, -12f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.3f, checkOverlap: true);
            TryPlaceProp(ctx, courtyard, Box003, -8.5f, 1.5f, 22f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.2f, checkOverlap: true);
            TryPlaceProp(ctx, courtyard, Box005, 8.5f, 1.8f, -18f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.2f, checkOverlap: true);
            TryPlaceProp(ctx, courtyard, Protection001, 0f, 0.5f, 0f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.6f, checkOverlap: true);
            TryPlaceProp(ctx, courtyard, Box022, -9.2f, 8.5f, 35f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.3f, checkOverlap: true);
            TryPlaceProp(ctx, courtyard, Barrel005, -7.8f, 9.6f, 0f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 0.9f, checkOverlap: true);
            TryPlaceProp(ctx, courtyard, Box022, 9.2f, 8.5f, -32f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.3f, checkOverlap: true);
            TryPlaceProp(ctx, courtyard, Tires001, 8.0f, 10.0f, 15f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.0f, checkOverlap: true);
            TryPlaceProp(ctx, courtyard, Barrier006, -4.5f, 13.0f, 10f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.4f, checkOverlap: true);
            TryPlaceProp(ctx, courtyard, Barrier007, 4.5f, 13.0f, -10f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.4f, checkOverlap: true);

            // 6. Backdrop behind hangar (Z = 44..62): Radiostation, Tent_010, dense pines
            TryPlaceProp(ctx, backdrop, Radiostation001, -12f, 52f, 168f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 4.5f, checkOverlap: true);
            TryPlaceProp(ctx, backdrop, Tent010, 12f, 51f, -172f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 3.8f, checkOverlap: true);
            TryPlaceProp(ctx, backdrop, Generator004, 0f, 50f, 90f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.8f, checkOverlap: true);

            string[] l8Pines = { PineGreen, PineGreenCut, PineDead };
            // Dense pines behind compound & outside side fences
            for (int i = 0; i < 36; i++)
            {
                float x = NextRange(rng, -42f, 42f);
                float z = NextRange(rng, 47f, 68f);
                float s = NextRange(rng, 0.95f, 1.55f);
                TryPlaceProp(ctx, backdrop, Pick(rng, l8Pines), x, z, NextRange(rng, 0f, 360f), Vector3.one * s, ColliderMode.TrunkOnly, yOffset: -0.1f, footprintRadius: 2.2f, checkOverlap: true);
            }

            for (int i = 0; i < 24; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float x = side * NextRange(rng, 27f, 48f);
                float z = NextRange(rng, -16f, 52f);
                float s = NextRange(rng, 0.9f, 1.5f);
                TryPlaceProp(ctx, backdrop, Pick(rng, l8Pines), x, z, NextRange(rng, 0f, 360f), Vector3.one * s, ColliderMode.TrunkOnly, yOffset: -0.1f, footprintRadius: 2.4f, checkOverlap: true);
            }

            // Wide Polytope rock horizon ridgelines framing the twilight compound
            PlaceHorizonRidgeRing(ctx, ridges, new Vector2(0f, 20f), 64f, 108f, 26, rng);
        }

        // =========================================================================
        // LEVEL 9 (test-scene): DENSE TACTICAL PINE FOREST OPERATIONS
        // =========================================================================
        private static void BuildLevel09(PlacementContext ctx)
        {
            System.Random rng = new System.Random(9009);

            // 1. Lush Forest Atmosphere
            Light sun = FindOrCreateDirectionalLight(ctx.Scene);
            sun.transform.eulerAngles = new Vector3(34f, -52f, 0f);
            sun.color = new Color(1.0f, 0.94f, 0.84f, 1f);
            sun.intensity = 1.15f;
            EditorUtility.SetDirty(sun);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 165f;
            RenderSettings.fogColor = new Color(0.55f, 0.67f, 0.61f, 1f);

            Transform hilltopCamp = CreateCategoryGroup(ctx, "HilltopTacticalCamp");
            Transform forestTrees = CreateCategoryGroup(ctx, "ForestTrees");
            Transform naturalCover = CreateCategoryGroup(ctx, "BouldersAndLogs");
            Transform forestFloor = CreateCategoryGroup(ctx, "ForestFloorDetails");
            Transform ridges = CreateCategoryGroup(ctx, "HorizonRidges");

            // 2. Hilltop tactical camp near player (76, 15.4, -11) — within X: 68..86, Z: -18..-5, outside 4.5m of player
            TryPlaceProp(ctx, hilltopCamp, Protection001, 70.2f, -10.2f, 95f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.8f);
            TryPlaceProp(ctx, hilltopCamp, Protection001, 71.0f, -14.8f, 65f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.8f);
            TryPlaceProp(ctx, hilltopCamp, Box003, 73.5f, -5.8f, 20f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.1f);
            TryPlaceProp(ctx, hilltopCamp, Box005, 79.8f, -6.2f, -35f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 1.1f);
            TryPlaceProp(ctx, hilltopCamp, Barrel005, 72.2f, -16.8f, 0f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 0.9f);
            TryPlaceProp(ctx, hilltopCamp, Barrel005, 81.5f, -15.5f, 15f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 0.9f);
            TryPlaceProp(ctx, hilltopCamp, Tent002, 83.2f, -11.5f, -85f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 3.2f);
            TryPlaceProp(ctx, hilltopCamp, Tower003, 84.5f, -6.5f, -110f, Vector3.one, ColliderMode.SolidCover, footprintRadius: 2.8f);

            // 3. ~85 Ground-Snapped Polytope Trees across [X: 6..158, Z: -84..14]
            string[] treePrefabs = { PineGreen, PineGreen, PineGreenCut, FruitTreeGreen, PineDead };
            int treesPlaced = 0;
            for (int attempt = 0; attempt < 420 && treesPlaced < 85; attempt++)
            {
                float x = NextRange(rng, 6f, 158f);
                float z = NextRange(rng, -84f, 14f);
                float s = NextRange(rng, 0.85f, 1.55f);

                GameObject tree = TryPlaceProp(
                    ctx,
                    forestTrees,
                    Pick(rng, treePrefabs),
                    x,
                    z,
                    NextRange(rng, 0f, 360f),
                    Vector3.one * s,
                    ColliderMode.TrunkOnly,
                    yOffset: -0.15f,
                    extraExclusionPadding: 0f,
                    footprintRadius: 2.6f,
                    checkOverlap: true);

                if (tree != null)
                    treesPlaced++;
            }

            // 4. ~40 Natural Tactical Cover Boulders & Logs (clean realistic rocks + logs + stumps)
            string[] coverPrefabs = { RockGeneric, RockRiverPile, PineLogs, PineStump };
            int coverPlaced = 0;
            for (int attempt = 0; attempt < 260 && coverPlaced < 40; attempt++)
            {
                float x = NextRange(rng, 8f, 154f);
                float z = NextRange(rng, -80f, 12f);
                string prefab = Pick(rng, coverPrefabs);
                float s = (prefab == RockGeneric || prefab == RockRiverPile)
                    ? NextRange(rng, 0.75f, 1.5f)
                    : NextRange(rng, 0.9f, 1.35f);

                GameObject prop = TryPlaceProp(
                    ctx,
                    naturalCover,
                    prefab,
                    x,
                    z,
                    NextRange(rng, 0f, 360f),
                    Vector3.one * s,
                    ColliderMode.SolidCover,
                    yOffset: -0.12f,
                    extraExclusionPadding: 0f,
                    footprintRadius: 1.7f,
                    checkOverlap: true);

                if (prop != null)
                    coverPlaced++;
            }

            // 5. ~50 Forest Floor Details (shrubs, grass, poppies, wooden fences)
            string[] softFloorPrefabs = { ShrubGreen, ShrubGreen, ShrubDead, Grass02, Grass02, Poppy02 };
            int floorPlaced = 0;
            for (int attempt = 0; attempt < 220 && floorPlaced < 42; attempt++)
            {
                float x = NextRange(rng, 8f, 156f);
                float z = NextRange(rng, -82f, 12f);
                float s = NextRange(rng, 0.85f, 1.4f);

                GameObject detail = TryPlaceProp(
                    ctx,
                    forestFloor,
                    Pick(rng, softFloorPrefabs),
                    x,
                    z,
                    NextRange(rng, 0f, 360f),
                    Vector3.one * s,
                    ColliderMode.None,
                    yOffset: -0.05f,
                    extraExclusionPadding: 0f,
                    footprintRadius: 0.9f,
                    checkOverlap: true);

                if (detail != null)
                    floorPlaced++;
            }

            // Modular wooden trail fences scattered near clearings
            string[] woodFences = { WoodFence01, WoodFence02 };
            int fencesPlaced = 0;
            for (int attempt = 0; attempt < 60 && fencesPlaced < 10; attempt++)
            {
                float x = NextRange(rng, 18f, 146f);
                float z = NextRange(rng, -74f, 6f);
                GameObject fence = TryPlaceProp(
                    ctx,
                    forestFloor,
                    Pick(rng, woodFences),
                    x,
                    z,
                    NextRange(rng, 0f, 360f),
                    Vector3.one,
                    ColliderMode.SolidCover,
                    yOffset: -0.08f,
                    extraExclusionPadding: 0f,
                    footprintRadius: 1.5f,
                    checkOverlap: true);

                if (fence != null)
                    fencesPlaced++;
            }

            // 6. Perimeter horizon ridges beyond the forest edges
            PlaceHorizonRidgeRing(ctx, ridges, new Vector2(82f, -35f), 96f, 138f, 30, rng);
        }

        private static void UpdateLevel09ConfigAsset()
        {
            LevelConfig cfg = AssetDatabase.LoadAssetAtPath<LevelConfig>(LevelConfigL9Path);
            if (cfg == null)
            {
                Debug.LogWarning($"[TacticalEnvironmentL6To9Builder] LevelConfig asset not found at '{LevelConfigL9Path}'.");
                return;
            }

            cfg.displayTitle = "BÖLÜM 9: ORMAN HAREKATI";
            cfg.objectiveSummary = "Yoğun ormanda siper alarak düşman timlerini parça parça etkisiz hale getir.";
            EditorUtility.SetDirty(cfg);
            Debug.Log($"[TacticalEnvironmentL6To9Builder] Updated '{LevelConfigL9Path}' title & objective summary.");
        }
    }
}
