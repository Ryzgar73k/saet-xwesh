#if UNITY_EDITOR
using System;
using FpsGame.Gameplay;
using FpsGame.Weapons;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Weapons;
using Unity.AI.Navigation;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace MobileTacticalFPS.Editor
{
    /// <summary>Single spatial owner for Level 01's playable blockout.</summary>
    public static class Level01FullRebuildBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Level01_MineAmbush.unity";
        private const string RootName = "L01_Blockout";
        private const string MaterialFolder = "Assets/_Game/Materials/Level01";
        private const string SoldierPrefab = "Assets/_Game/Prefabs/Enemies/EnemySoldier_LowPoly.prefab";
        private const string AkData = "Assets/_Game/Data/WeaponData_AK74.asset";
        private const string AkPrefab = "Assets/ThirdParty/Weapons/Prefabs/AK74.prefab";
        private const string MeshFolder = "Assets/_Game/Generated";

        public static readonly Vector3 Spawn = new Vector3(-145f, 0f, -70f);
        public static readonly Vector3 Approach = new Vector3(-95f, 0f, -42f);
        public static readonly Vector3 Lookout = new Vector3(-47f, 0f, 6f);
        public static readonly Vector3[] Sites =
        {
            new Vector3(0f, 0f, 18f), new Vector3(20f, 0f, 18f), new Vector3(40f, 0f, 18f)
        };
        public static readonly Vector3 Cover = new Vector3(24f, 0f, -1.5f);
        public static readonly Vector3 Extraction = new Vector3(124f, 0f, -46f);

        [MenuItem("MobileTacticalFPS/Level 01/Rebuild Complete Blockout")]
        public static void Rebuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Leave Play Mode before rebuilding Level 01.");
            Scene previous = SceneManager.GetActiveScene();
            if (previous.IsValid() && previous.isDirty)
                throw new InvalidOperationException("Save the open scene before rebuilding Level 01.");
            string previousPath = previous.IsValid() ? previous.path : string.Empty;
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            try
            {
                Build(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[Level01] Full blockout and mission flow rebuilt.");
            }
            finally
            {
                if (!string.IsNullOrEmpty(previousPath) && previousPath != ScenePath)
                    EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
            }
        }

        internal static void Build(Scene scene)
        {
            GameObject player = GameObject.Find("Player");
            GameObject convoy = GameObject.Find("Convoy");
            GameObject splineObject = GameObject.Find("ConvoySpline");
            if (!player || !convoy || !splineObject)
                throw new InvalidOperationException("Level 01 player, convoy or spline is missing.");

            // All previous spatial passes are retired together. System objects stay intact.
            foreach (string name in new[] { "Environment", "TacticalEnv_Overhaul", "VisualStandard_L01",
                         "RoadDetail", "L01_Blockout", "MissionFlow_L01", "L01_Infantry",
                         "L01_ExtractionInfantry" })
            {
                foreach (GameObject old in scene.GetRootGameObjects())
                    if (old && old.name == name) UnityEngine.Object.DestroyImmediate(old);
            }

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Material ground = LevelMaterial("Ground", new Color(0.40f, 0.43f, 0.35f));
            Material road = LevelMaterial("Road", new Color(0.25f, 0.27f, 0.27f));
            Material cover = LevelMaterial("Cover", new Color(0.31f, 0.34f, 0.31f));
            Material path = LevelMaterial("Path", new Color(0.53f, 0.46f, 0.35f));
            Material markings = LevelMaterial("Markings", new Color(0.76f, 0.64f, 0.40f));
            BuildTerrain(root.transform, ground);
            BuildRoad(root.transform, road);
            BuildTrail(root.transform, path);
            BuildRoadMarkings(root.transform, markings);
            BuildLandmarks(root.transform, cover, ground);
            BuildDressing(root.transform);
            BuildAmbience(root.transform);
            ConfigureLighting();
            ConfigureSpline(splineObject.GetComponent<SplineContainer>());
            ConfigureConvoy(convoy, splineObject.GetComponent<SplineContainer>());
            ConfigurePlayer(player);
            GameObject infantry = BuildInfantry(scene);
            GameObject extractionInfantry = BuildExtractionInfantry(scene);

            NavMeshSurface surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            Level01MissionFlowBuilder.BuildIntoScene(scene, infantry, extractionInfantry);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Material LevelMaterial(string name, Color color)
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/_Game/Materials", "Level01");
            string path = MaterialFolder + "/L01_" + name + ".mat";
            Material result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!result)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader) throw new InvalidOperationException("URP/Lit shader is missing.");
                result = new Material(shader) { name = "L01_" + name };
                AssetDatabase.CreateAsset(result, path);
            }
            result.SetColor("_BaseColor", color);
            result.SetFloat("_Smoothness", 0.06f);
            EditorUtility.SetDirty(result);
            return result;
        }

        private static Mesh SaveMesh(Mesh mesh, string fileName)
        {
            if (!AssetDatabase.IsValidFolder(MeshFolder))
                AssetDatabase.CreateFolder("Assets/_Game", "Generated");
            string path = MeshFolder + "/" + fileName + ".asset";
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

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 delta = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, delta) / delta.sqrMagnitude);
            return Vector2.Distance(point, a + t * delta);
        }

        public static float GroundHeight(float x, float z)
        {
            Vector2 p = new Vector2(x, z);
            float roadDistance = Mathf.Min(DistanceToSegment(p, new Vector2(-42f, 190f), new Vector2(-42f, 18f)),
                DistanceToSegment(p, new Vector2(-42f, 18f), new Vector2(85f, 18f)));
            float routeDistance = Mathf.Min(DistanceToSegment(p, new Vector2(-145f, -70f), new Vector2(-130f, -65f)),
                DistanceToSegment(p, new Vector2(-130f, -65f), new Vector2(-112f, -54f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(-112f, -54f), new Vector2(-95f, -42f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(-95f, -42f), new Vector2(-75f, -34f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(-75f, -34f), new Vector2(-55f, -24f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(-55f, -24f), new Vector2(-47f, 6f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(-47f, 6f), new Vector2(-26f, 9f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(-26f, 9f), new Vector2(40f, 9f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(40f, 9f), new Vector2(24f, -1.5f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(40f, 9f), new Vector2(61f, -13f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(61f, -13f), new Vector2(64f, -20f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(64f, -20f), new Vector2(82f, -19f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(82f, -19f), new Vector2(85f, -34f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(85f, -34f), new Vector2(101f, -34f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(101f, -34f), new Vector2(124f, -46f)));
            float cleared = Mathf.Min(Mathf.Clamp01((roadDistance - 6f) / 16f),
                Mathf.Clamp01((routeDistance - 3f) / 12f));
            float relief = 2.8f + Mathf.Sin(x * 0.09f) * 0.7f + Mathf.Cos(z * 0.13f) * 0.5f;
            return Mathf.Max(0f, relief * cleared);
        }

        public static Vector3 OnGround(Vector3 point, float lift = 0.1f) =>
            new Vector3(point.x, GroundHeight(point.x, point.z) + lift, point.z);

        private static void BuildTerrain(Transform parent, Material material)
        {
            const int nx = 82, nz = 78;
            const float minX = -184f, minZ = -96f, step = 4f;
            Vector3[] vertices = new Vector3[(nx + 1) * (nz + 1)];
            int[] triangles = new int[nx * nz * 6];
            for (int z = 0; z <= nz; z++)
                for (int x = 0; x <= nx; x++)
                {
                    float px = minX + x * step, pz = minZ + z * step;
                    vertices[z * (nx + 1) + x] = new Vector3(px, GroundHeight(px, pz), pz);
                }
            int cursor = 0;
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    int a = z * (nx + 1) + x, b = a + 1, c = a + nx + 1, d = c + 1;
                    triangles[cursor++] = a; triangles[cursor++] = c; triangles[cursor++] = b;
                    triangles[cursor++] = b; triangles[cursor++] = c; triangles[cursor++] = d;
                }
            Mesh mesh = new Mesh { name = "L01_PlayableTerrain" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh = SaveMesh(mesh, "L01_PlayableTerrain");
            GameObject go = new GameObject("Terrain_Continuous", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void BuildRoad(Transform parent, Material material)
        {
            // The north road is concealed by a solid ridge until the convoy turns east.
            Vector3[] center = { new Vector3(-42f, 0f, 190f), new Vector3(-42f, 0f, 150f),
                new Vector3(-42f, 0f, 110f), new Vector3(-42f, 0f, 70f),
                new Vector3(-42f, 0f, 36f), new Vector3(-42f, 0f, 18f),
                new Vector3(-28f, 0f, 18f), new Vector3(0f, 0f, 18f),
                new Vector3(14f, 0f, 18f), new Vector3(28f, 0f, 18f),
                new Vector3(55f, 0f, 18f), new Vector3(85f, 0f, 18f) };
            Vector3[] v = new Vector3[center.Length * 2];
            int[] t = new int[(center.Length - 1) * 6];
            for (int i = 0; i < center.Length; i++)
            {
                Vector3 direction = center[Mathf.Min(i + 1, center.Length - 1)] - center[Mathf.Max(i - 1, 0)];
                Vector3 side = new Vector3(-direction.z, 0f, direction.x).normalized * 4.6f;
                v[i * 2] = OnGround(center[i] - side, 0.045f);
                v[i * 2 + 1] = OnGround(center[i] + side, 0.045f);
                if (i == center.Length - 1) continue;
                int k = i * 6, a = i * 2;
                t[k] = a; t[k + 1] = a + 1; t[k + 2] = a + 2;
                t[k + 3] = a + 1; t[k + 4] = a + 3; t[k + 5] = a + 2;
            }
            Mesh mesh = new Mesh { name = "L01_RoadSurface" };
            mesh.vertices = v; mesh.triangles = t; mesh.RecalculateNormals();
            mesh = SaveMesh(mesh, "L01_RoadSurface");
            GameObject go = new GameObject("Road_WestBend_To_KillZone", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void BuildTrail(Transform parent, Material material)
        {
            BuildStrip(parent, "DryCreek_Approach", new[] {
                Spawn, new Vector3(-130f, 0f, -65f), new Vector3(-112f, 0f, -54f), Approach,
                new Vector3(-75f, 0f, -34f), new Vector3(-55f, 0f, -24f),
                new Vector3(-60f, 0f, -8f), Lookout }, 3.4f, material);
            BuildStrip(parent, "Covered_MineAccess", new[] {
                Lookout, new Vector3(-28f, 0f, 8f),
                new Vector3(0f, 0f, 9f), new Vector3(20f, 0f, 9f),
                new Vector3(40f, 0f, 9f), Cover }, 2.5f, material);
            BuildStrip(parent, "Extraction_Footpath", new[] {
                new Vector3(46f, 0f, -2f), new Vector3(51f, 0f, -7f),
                new Vector3(61f, 0f, -13f), new Vector3(64f, 0f, -20f),
                new Vector3(82f, 0f, -19f),
                new Vector3(85f, 0f, -34f),
                new Vector3(101f, 0f, -34f), Extraction }, 3.1f, material);
        }

        private static void BuildStrip(Transform parent, string name, Vector3[] line,
            float width, Material material)
        {
            var points = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < line.Length - 1; i++)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(line[i], line[i + 1]) / 3f));
                for (int j = 0; j < steps; j++)
                    points.Add(Vector3.Lerp(line[i], line[i + 1], j / (float)steps));
            }
            points.Add(line[line.Length - 1]);
            Vector3[] vertices = new Vector3[points.Count * 2];
            int[] triangles = new int[(points.Count - 1) * 6];
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 delta = points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)];
                Vector3 side = new Vector3(-delta.z, 0f, delta.x).normalized * width * 0.5f;
                vertices[i * 2] = OnGround(points[i] - side, 0.055f);
                vertices[i * 2 + 1] = OnGround(points[i] + side, 0.055f);
                if (i == points.Count - 1) continue;
                int k = i * 6, a = i * 2;
                triangles[k] = a; triangles[k + 1] = a + 1; triangles[k + 2] = a + 2;
                triangles[k + 3] = a + 1; triangles[k + 4] = a + 3; triangles[k + 5] = a + 2;
            }
            Mesh mesh = new Mesh { name = "L01_" + name };
            mesh.vertices = vertices; mesh.triangles = triangles; mesh.RecalculateNormals();
            mesh = SaveMesh(mesh, mesh.name);
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void BuildRoadMarkings(Transform parent, Material material)
        {
            for (int x = -25; x <= 75; x += 12)
            {
                GameObject dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dash.name = "Road_CenterDash_" + x;
                dash.transform.SetParent(parent, false);
                dash.transform.position = new Vector3(x, 0.07f, 18f);
                dash.transform.localScale = new Vector3(3f, 0.015f, 0.18f);
                UnityEngine.Object.DestroyImmediate(dash.GetComponent<Collider>());
                dash.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }

        private static void BuildDressing(Transform parent)
        {
            const string military = "Assets/ThirdParty/Military_Free/Prefabs/";
            const string nature = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/";
            Place(parent, "Insertion_FieldTent", military + "Buildings/Tent_002.prefab", -161f, -82f, -30f, true);
            Place(parent, "Insertion_SupplyCrate", military + "Decorations/Box_003.prefab", -156f, -77f, 12f, true);
            // Tower A: west mine lane and the staging approach from the relay tower.
            GameObject towerA = Place(parent, "Observation_RelayTower",
                military + "Buildings/Tower_003.prefab", -57f, -2f, 25f, true);
            BuildTowerSearchlight(towerA.transform, parent, "A", 90f, 12f, 5f, 95f,
                4.5f, 2.0f, 0f, new[]
                {
                    new Vector2(-38f, 18f), new Vector2(0f, 18f), new Vector2(20f, 18f)
                });
            // Tower B: east mine site and the cover entry; its short range keeps the
            // rest of the lane, cover and extraction outside its pan.
            GameObject towerB = Place(parent, "KillZone_Watchtower",
                military + "Buildings/Tower_003.prefab", 70f, 10f, -30f, true);
            BuildTowerSearchlight(towerB.transform, parent, "B", 40f, 11f, 4.5f, 70f,
                8f, 2.4f, 8.7f, new[]
                {
                    new Vector2(40f, 18f), new Vector2(40f, 3.5f)
                });
            Place(parent, "Extraction_FieldTent", military + "Buildings/Tent_010.prefab", 109f, -57f, -20f, true);
            Place(parent, "Extraction_RadioStation", military + "Buildings/Radiostation_001.prefab", 135f, -54f, -20f, true);
            Place(parent, "East_Generator", military + "Vehicles/Generator_004.prefab", 82f, -8f, 45f, true);
            foreach (Vector2 p in new[] { new Vector2(-166f,-62f), new Vector2(-139f,-83f),
                         new Vector2(-115f,-73f), new Vector2(-89f,-18f),
                         new Vector2(-76f,-27f), new Vector2(-68f,-11f),
                         new Vector2(-53f,25f), new Vector2(-35f,34f), new Vector2(-22f,-26f),
                         new Vector2(7f,-24f), new Vector2(28f,-26f), new Vector2(52f,-34f),
                         new Vector2(75f,38f), new Vector2(88f,-35f),
                         new Vector2(107f,-17f), new Vector2(119f,-67f) })
                Place(parent, "DeadPine", nature + "Trees/PT_Pine_Tree_03_dead.prefab", p.x, p.y, p.x * 17f);
            foreach (Vector2 p in new[] { new Vector2(-151f,-51f), new Vector2(-123f,-38f),
                         new Vector2(-98f,-62f), new Vector2(-72f,5f), new Vector2(-51f,-17f),
                         new Vector2(-20f,28f), new Vector2(-4f,-10f), new Vector2(14f,31f),
                         new Vector2(37f,-16f), new Vector2(51f,29f), new Vector2(79f,7f),
                         new Vector2(93f,-59f), new Vector2(119f,-24f) })
                Place(parent, "RockCluster", nature + "Rocks/PT_River_Rock_Pile_02.prefab", p.x, p.y, p.x * 11f, true);
            foreach (Vector2 p in new[] { new Vector2(-62f,-24f), new Vector2(-38f,-23f),
                         new Vector2(-19f,-18f), new Vector2(13f,-15f), new Vector2(35f,-15f),
                         new Vector2(70f,-25f) })
                Place(parent, "DryShrub", nature + "Shrubs/PT_Generic_Shrub_01_dead.prefab", p.x, p.y, 0f);
            Place(parent, "Extraction_Barrier", military + "Decorations/Barrier_006.prefab", 121f, -52f, 35f, true);
            Place(parent, "East_SupplyCrate", military + "Decorations/Box_005.prefab", 62f, -24f, 15f, true);
        }

        private static GameObject Place(Transform parent, string name, string path, float x, float z, float yaw,
            bool solid = false)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new InvalidOperationException("Missing Level 01 prop: " + path);
            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            obj.name = name;
            obj.transform.SetPositionAndRotation(OnGround(new Vector3(x, 0f, z), 0.02f),
                Quaternion.Euler(0f, yaw, 0f));
            foreach (Collider collider in obj.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);
            if (solid) FitBoxCollider(obj);
            GameObjectUtility.SetStaticEditorFlags(obj, StaticEditorFlags.BatchingStatic);
            return obj;
        }

        private static void FitBoxCollider(GameObject root)
        {
            Bounds local = new Bounds(Vector3.zero, Vector3.zero);
            bool found = false;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) continue;
                Bounds mesh = filter.sharedMesh.bounds;
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                        {
                            Vector3 corner = mesh.center + Vector3.Scale(mesh.extents, new Vector3(x, y, z));
                            Vector3 point = root.transform.InverseTransformPoint(filter.transform.TransformPoint(corner));
                            if (!found) { local = new Bounds(point, Vector3.zero); found = true; }
                            else local.Encapsulate(point);
                        }
            }
            if (!found) return;
            BoxCollider collider = root.AddComponent<BoxCollider>();
            collider.center = local.center;
            collider.size = local.size + new Vector3(0.1f, 0.1f, 0.1f);
        }

        private static void BuildAmbience(Transform parent)
        {
            AudioClip wind = AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/_Game/Audio/Ambience/level01_dry_wind.wav");
            if (!wind) throw new InvalidOperationException("Level 01 wind ambience is missing.");
            GameObject go = new GameObject("DryWind_Ambience", typeof(AudioSource));
            go.transform.SetParent(parent, false);
            AudioSource source = go.GetComponent<AudioSource>();
            source.clip = wind;
            source.loop = true;
            source.playOnAwake = true;
            source.spatialBlend = 0f;
            source.volume = 0.18f;
        }

        private static void ConfigureLighting()
        {
            // Dawn: low warm sun, cool ambient fill and a short fog range so the
            // west bend and the kill zone read as one coherent early-morning scene.
            Light sun = GameObject.Find("Directional Light")?.GetComponent<Light>();
            if (sun)
            {
                sun.transform.rotation = Quaternion.Euler(13f, 202f, 0f);
                sun.color = new Color(1f, 0.74f, 0.55f);
                sun.intensity = 0.68f;
                sun.shadows = LightShadows.Soft;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.20f, 0.25f, 0.34f);
            RenderSettings.fogStartDistance = 40f;
            RenderSettings.fogEndDistance = 155f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.27f, 0.38f);
        }

        private static void BuildTowerSearchlight(Transform tower, Transform parent, string key,
            float range, float spotAngle, float innerAngle, float intensity,
            float traverseSpeed, float endDwell, float startPhase, Vector2[] scanXZ)
        {
            GameObject pivot = new GameObject("Tower_SearchlightPivot_" + key);
            pivot.transform.SetParent(tower, false);
            pivot.transform.position = tower.position + Vector3.up * 12.4f;
            pivot.transform.rotation = Quaternion.identity;

            GameObject lightObject = new GameObject("Tower_Searchlight_" + key, typeof(Light));
            lightObject.transform.SetParent(pivot.transform, false);
            lightObject.transform.localPosition = Vector3.zero;
            lightObject.transform.localRotation = Quaternion.identity;
            Light spot = lightObject.GetComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = range;
            spot.spotAngle = spotAngle;
            spot.innerSpotAngle = innerAngle;
            spot.intensity = intensity;
            spot.color = new Color(1f, 0.92f, 0.74f);
            spot.shadows = LightShadows.Hard;
            spot.renderMode = LightRenderMode.Auto;
            spot.shadowStrength = 0.92f;
            spot.shadowBias = 0.06f;
            spot.shadowNormalBias = 0.35f;
            spot.shadowNearPlane = 0.6f;

            // Scan targets live in the scene so designers can move them in the Inspector.
            GameObject targetRoot = new GameObject("SearchlightScanTargets_" + key);
            targetRoot.transform.SetParent(parent, false);
            Transform[] targets = new Transform[scanXZ.Length];
            for (int i = 0; i < scanXZ.Length; i++)
            {
                GameObject target = new GameObject("Scan_" + key + "_" + (i + 1));
                target.transform.SetParent(targetRoot.transform, false);
                target.transform.position = OnGround(new Vector3(scanXZ[i].x, 0f, scanXZ[i].y), 0.1f);
                targets[i] = target.transform;
            }

            // Visible haze cone: same origin, forward, angle and range as the real spot.
            Material beamMaterial = SearchlightBeamMaterial();
            GameObject beam = new GameObject("Tower_SearchlightBeam_" + key, typeof(MeshFilter), typeof(MeshRenderer));
            beam.transform.SetParent(spot.transform, false);
            beam.transform.localPosition = Vector3.zero;
            beam.transform.localRotation = Quaternion.identity;
            beam.transform.localScale = Vector3.one;
            beam.GetComponent<MeshFilter>().sharedMesh = BuildSearchlightBeamMesh(key, range, spotAngle);
            MeshRenderer beamRenderer = beam.GetComponent<MeshRenderer>();
            beamRenderer.sharedMaterial = beamMaterial;
            beamRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beamRenderer.receiveShadows = false;
            beamRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            beamRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            // Readable emitter at the tower top.
            GameObject lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(lens.GetComponent<Collider>());
            lens.name = "Tower_SearchlightLens_" + key;
            lens.transform.SetParent(spot.transform, false);
            lens.transform.localPosition = new Vector3(0f, 0f, 0.45f);
            lens.transform.localScale = Vector3.one * 0.72f;
            MeshRenderer lensRenderer = lens.GetComponent<MeshRenderer>();
            lensRenderer.sharedMaterial = SearchlightLensMaterial();
            lensRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lensRenderer.receiveShadows = false;

            TowerSearchlight sweep = pivot.AddComponent<TowerSearchlight>();
            sweep.Configure(spot, targets, traverseSpeed, endDwell, startPhase, beamRenderer);
            EditorUtility.SetDirty(pivot);
            EditorUtility.SetDirty(lightObject);
            EditorUtility.SetDirty(beam);
            EditorUtility.SetDirty(targetRoot);
        }

        private static Material SearchlightBeamMaterial()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/_Game/Materials", "Level01");
            string path = MaterialFolder + "/L01_SearchlightBeam.mat";
            Shader shader = Shader.Find("MobileTacticalFPS/SearchlightBeam");
            if (!shader) throw new InvalidOperationException("SearchlightBeam shader is missing.");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = "L01_SearchlightBeam" };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }
            material.SetColor("_Color", new Color(1f, 0.90f, 0.68f, 0.33f));
            material.SetFloat("_Intensity", 1.25f);
            material.SetFloat("_EdgeSoftness", 1.6f);
            material.SetFloat("_DepthFade", 0.9f);
            material.SetFloat("_NearFade", 0.03f);
            material.SetFloat("_FarFade", 0.22f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material SearchlightLensMaterial()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/_Game/Materials", "Level01");
            string path = MaterialFolder + "/L01_SearchlightLens.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) throw new InvalidOperationException("URP/Unlit shader is missing.");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = "L01_SearchlightLens" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", new Color(1f, 0.88f, 0.62f, 1f));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Mesh BuildSearchlightBeamMesh(string key, float range, float spotAngle)
        {
            const int sides = 24;
            const int rings = 8;
            float startZ = 0.35f;
            float startRadius = Mathf.Tan(spotAngle * 0.5f * Mathf.Deg2Rad) * startZ;
            Mesh mesh = new Mesh { name = "L01_SearchlightBeam_" + key };
            Vector3[] vertices = new Vector3[(rings + 1) * (sides + 1)];
            Vector2[] uvs = new Vector2[vertices.Length];
            int[] triangles = new int[rings * sides * 6];
            int vi = 0;
            for (int ring = 0; ring <= rings; ring++)
            {
                float t = ring / (float)rings;
                float z = Mathf.Lerp(startZ, range, t);
                float radius = Mathf.Lerp(startRadius, Mathf.Tan(spotAngle * 0.5f * Mathf.Deg2Rad) * range, t);
                for (int side = 0; side <= sides; side++)
                {
                    float a = side / (float)sides * Mathf.PI * 2f;
                    vertices[vi] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, z);
                    uvs[vi] = new Vector2(side / (float)sides, t);
                    vi++;
                }
            }
            int ti = 0;
            for (int ring = 0; ring < rings; ring++)
                for (int side = 0; side < sides; side++)
                {
                    int a = ring * (sides + 1) + side;
                    int b = a + 1;
                    int c = a + sides + 1;
                    int d = c + 1;
                    triangles[ti++] = a; triangles[ti++] = c; triangles[ti++] = b;
                    triangles[ti++] = b; triangles[ti++] = c; triangles[ti++] = d;
                }
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMesh(mesh, mesh.name);
        }

        private static Transform Waypoint(Transform parent, string name, float x, float z)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = OnGround(new Vector3(x, 0f, z), 0.12f);
            return go.transform;
        }

        private static void AssignPatrol(EnemySoldierAI soldier, params Transform[] waypoints)
        {
            if (!soldier) return;
            SerializedObject so = new SerializedObject(soldier);
            SerializedProperty list = so.FindProperty("patrolWaypoints");
            if (list == null) return;
            list.arraySize = waypoints.Length;
            for (int i = 0; i < waypoints.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = waypoints[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            // The shared soldier prefab stops 12 m short of a destination, which would
            // freeze every short patrol loop. Level 01 waypoints are 3-6 m apart.
            NavMeshAgent agent = soldier.GetComponent<NavMeshAgent>();
            if (agent)
            {
                SerializedObject agentSo = new SerializedObject(agent);
                SerializedProperty stop = agentSo.FindProperty("m_StoppingDistance");
                if (stop != null) stop.floatValue = 0.6f;
                agentSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(agent);
            }
            EditorUtility.SetDirty(soldier);
        }

        private static void Block(Transform parent, string name, Vector3 center, Vector3 scale, Material material, float yaw = 0f)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.NavigationStatic | StaticEditorFlags.BatchingStatic);
        }

        private static void BuildLandmarks(Transform parent, Material cover, Material ground)
        {
            // Three readable areas: dry approach, observation ridge, and ambush trench.
            Block(parent, "Creek_UpperLeftBank", new Vector3(-137f, 1.4f, -51f),
                new Vector3(16f, 2.8f, 13f), ground, -32f);
            Block(parent, "Creek_UpperRightBank", new Vector3(-117f, 1.4f, -76f),
                new Vector3(14f, 2.8f, 16f), ground, -32f);
            Block(parent, "Creek_MiddleLeftBank", new Vector3(-88f, 1.4f, -18f),
                new Vector3(13f, 2.8f, 18f), ground, -32f);
            Block(parent, "Creek_MiddleRightBank", new Vector3(-82f, 1.4f, -57f),
                new Vector3(14f, 2.8f, 19f), ground, -32f);
            Block(parent, "Creek_LeftBank", new Vector3(-66f, 1.4f, -7f), new Vector3(6f, 2.8f, 23f), ground, -35f);
            Block(parent, "Creek_RightBank", new Vector3(-31f, 1.4f, -30f), new Vector3(6f, 2.8f, 23f), ground, -35f);
            // The lookout faces north. Its parapet and rear wall never intersect that sightline.
            Block(parent, "Observation_RearCover", new Vector3(-48f, 1.2f, -1f), new Vector3(8f, 2.4f, 1.5f), cover);
            Block(parent, "Observation_Parapet", new Vector3(-49f, 0.55f, 10f), new Vector3(8f, 1.1f, 1f), cover);
            // Continuous north ridge: upstream vehicles cannot see the mine lane and vice versa.
            Block(parent, "Bend_OccluderWest", new Vector3(-14f, 4f, 46f), new Vector3(42f, 8f, 44f), ground);
            Block(parent, "Bend_OccluderEast", new Vector3(27f, 4f, 46f), new Vector3(42f, 8f, 44f), ground);
            // Full-height shelter blocks incoming fire; the east end is open for retreat.
            Block(parent, "Ambush_SouthShelter", new Vector3(10f, 1.4f, 7f),
                new Vector3(48f, 2.8f, 1.5f), cover);
            Block(parent, "DetonationPost", new Vector3(27f, 1.2f, -5f), new Vector3(2.4f, 2.4f, 2.4f), cover);
            Block(parent, "EastExit_Bunker", new Vector3(62f, 1.7f, -2f), new Vector3(8f, 3.4f, 5f), cover, -20f);
            Block(parent, "Counterattack_SpawnScreen", new Vector3(72f, 2f, -8.5f),
                new Vector3(6f, 4f, 6f), ground);
            Block(parent, "EastExit_CoverA", new Vector3(57f, 0.75f, -10f), new Vector3(5f, 1.5f, 1.2f), cover, -25f);
            Block(parent, "EastExit_CoverB", new Vector3(69f, 0.75f, -14f), new Vector3(5f, 1.5f, 1.2f), cover, 22f);
            Block(parent, "Extraction_ApproachCover", new Vector3(85f, 0.75f, -26f),
                new Vector3(4.5f, 1.5f, 1.1f), cover, -20f);
            Block(parent, "Extraction_SpawnScreen", new Vector3(89f, 1.9f, -23f),
                new Vector3(8f, 3.8f, 10f), ground);
            Block(parent, "Extraction_RelayCover", new Vector3(104f, 0.75f, -40f),
                new Vector3(4.5f, 1.5f, 1.1f), cover, 20f);
            Block(parent, "Extraction_GateLeft", new Vector3(124f, 1.4f, -50f), new Vector3(1.2f, 2.8f, 1.2f), cover);
            Block(parent, "Extraction_GateRight", new Vector3(124f, 1.4f, -42f), new Vector3(1.2f, 2.8f, 1.2f), cover);
        }

        private static void ConfigureSpline(SplineContainer container)
        {
            if (!container) throw new InvalidOperationException("ConvoySpline has no SplineContainer.");
            Spline spline = container.Spline;
            spline.Clear();
            foreach (Vector3 point in new[] { new Vector3(-42f, 0f, 190f), new Vector3(-42f, 0f, 150f),
                         new Vector3(-42f, 0f, 110f), new Vector3(-42f, 0f, 70f),
                         new Vector3(-42f, 0f, 36f), new Vector3(-42f, 0f, 18f),
                         new Vector3(-28f, 0f, 18f), new Vector3(0f, 0f, 18f),
                         new Vector3(14f, 0f, 18f), new Vector3(28f, 0f, 18f),
                         new Vector3(55f, 0f, 18f), new Vector3(85f, 0f, 18f) })
                spline.Add(new BezierKnot((float3)point), TangentMode.Linear);
            spline.Closed = false;
            EditorUtility.SetDirty(container);
        }

        private static void ConfigureConvoy(GameObject root, SplineContainer spline)
        {
            ConvoyVehicle[] vehicles = root.GetComponentsInChildren<ConvoyVehicle>(true);
            if (vehicles.Length != 3) throw new InvalidOperationException("Level 01 requires three convoy vehicles.");
            Array.Sort(vehicles, (a, b) => string.CompareOrdinal(a.name, b.name));
            for (int i = 0; i < vehicles.Length; i++)
            {
                float progress = 0.30f - i * 0.07f;
                SerializedObject so = new SerializedObject(vehicles[i]);
                so.FindProperty("startProgressOffset").floatValue = progress;
                so.FindProperty("moveSpeed").floatValue = 2.3f;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (spline.Evaluate(progress, out float3 position, out float3 tangent, out float3 _))
                {
                    Vector3 world = OnGround((Vector3)position, 0.06f);
                    Vector3 forward = new Vector3(tangent.x, 0f, tangent.z);
                    vehicles[i].transform.SetPositionAndRotation(world,
                        forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward) : Quaternion.identity);
                    EditorUtility.SetDirty(vehicles[i].transform);
                }
            }
        }

        private static void ConfigurePlayer(GameObject player)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.transform.SetPositionAndRotation(OnGround(Spawn, 0.25f), Quaternion.Euler(0f, 25f, 0f));
            if (cc) cc.enabled = true;
            Transform holder = player.transform.Find("CameraPivot/WeaponHolder");
            if (!holder) throw new InvalidOperationException("Player has no WeaponHolder.");
            WeaponSwitcher switcher = player.GetComponent<WeaponSwitcher>();
            if (!switcher) throw new InvalidOperationException("Player has no WeaponSwitcher.");
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(AkData);
            if (!data) throw new InvalidOperationException("AK74 data is missing.");
            WeaponItem ak = holder.Find("Weapon_AK74")?.GetComponent<WeaponItem>();
            if (!ak)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AkPrefab);
                if (!prefab) throw new InvalidOperationException("AK74 prefab is missing.");
                GameObject slot = new GameObject("Weapon_AK74");
                slot.transform.SetParent(holder, false);
                slot.transform.localPosition = new Vector3(0.24f, -0.22f, 0.45f);
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, slot.transform);
                foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(collider);
                ak = slot.AddComponent<WeaponItem>();
            }
            Transform muzzlePoint = ak.transform.Find("MuzzlePoint");
            if (!muzzlePoint)
            {
                GameObject muzzle = new GameObject("MuzzlePoint");
                muzzle.transform.SetParent(ak.transform, false);
                muzzlePoint = muzzle.transform;
            }
            muzzlePoint.localPosition = new Vector3(0f, 0.05f, 0.55f);
            ak.Configure(data.weaponId, data.displayName, data.category, 3,
                new Vector3(0.24f, -0.22f, 0.45f), Vector3.zero, data, muzzlePoint);
            EditorUtility.SetDirty(ak);
            LevelConfig level = AssetDatabase.LoadAssetAtPath<LevelConfig>(
                "Assets/_Game/Data/LevelConfig_01_MineAmbush.asset");
            if (level)
            {
                level.startingWeapons = new[]
                {
                    AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Game/Data/WeaponData_Mine.asset"),
                    AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Game/Data/WeaponData_Crowbar.asset"),
                    data
                };
                EditorUtility.SetDirty(level);
            }
            SerializedObject sw = new SerializedObject(switcher);
            SerializedProperty list = sw.FindProperty("weapons");
            bool found = false;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == ak) found = true;
            if (!found)
            {
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = ak;
                sw.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(player.transform);
        }

        private static GameObject BuildInfantry(Scene scene)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPrefab);
            if (!prefab) throw new InvalidOperationException("Enemy soldier prefab missing.");
            GameObject root = new GameObject("L01_Infantry");
            SceneManager.MoveGameObjectToScene(root, scene);
            // They guard the eastern exit from the start with real perception. Both loops
            // stay outside tower B, the convoy and the phase 0-5 route; they only overlook
            // the extraction footpath once the player pushes east.
            Vector3[] positions = { new Vector3(84f, 0f, -14f), new Vector3(80f, 0f, -18f) };
            Vector2[][] patrols =
            {
                new[] { new Vector2(84f, -14f), new Vector2(87f, -10f) },
                new[] { new Vector2(80f, -18f), new Vector2(80f, -15f) }
            };
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject soldier = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                soldier.name = "Counterattack_" + (i + 1);
                soldier.transform.SetPositionAndRotation(OnGround(positions[i], 0.08f), Quaternion.Euler(0f, 250f, 0f));
                AssignPatrol(soldier.GetComponent<EnemySoldierAI>(),
                    Waypoint(root.transform, soldier.name + "_PatrolA", patrols[i][0].x, patrols[i][0].y),
                    Waypoint(root.transform, soldier.name + "_PatrolB", patrols[i][1].x, patrols[i][1].y));
            }
            root.AddComponent<DormantEnemyGroup>();
            return root;
        }

        private static GameObject BuildExtractionInfantry(Scene scene)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPrefab);
            if (!prefab) throw new InvalidOperationException("Enemy soldier prefab missing.");
            GameObject root = new GameObject("L01_ExtractionInfantry");
            SceneManager.MoveGameObjectToScene(root, scene);
            Vector3[] positions = { new Vector3(102f, 0f, -22f), new Vector3(114f, 0f, -33f) };
            Vector2[][] patrols =
            {
                new[] { new Vector2(98f, -21f), new Vector2(106f, -20f) },
                new[] { new Vector2(109f, -30f), new Vector2(119f, -36f) }
            };
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject soldier = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                soldier.name = "ExtractionGuard_" + (i + 1);
                soldier.transform.SetPositionAndRotation(OnGround(positions[i], 0.08f),
                    Quaternion.Euler(0f, 245f, 0f));
                AssignPatrol(soldier.GetComponent<EnemySoldierAI>(),
                    Waypoint(root.transform, soldier.name + "_PatrolA", patrols[i][0].x, patrols[i][0].y),
                    Waypoint(root.transform, soldier.name + "_PatrolB", patrols[i][1].x, patrols[i][1].y));
            }
            DormantEnemyGroup extractionGroup = root.AddComponent<DormantEnemyGroup>();
            // Extraction sentries keep their own posts and never join the shared alarm;
            // they always use real perception but are only mission targets in their phase.
            extractionGroup.ConfigureAlarmResponse(false);
            return root;
        }
    }
}
#endif
