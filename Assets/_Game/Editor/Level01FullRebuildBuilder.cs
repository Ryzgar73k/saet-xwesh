#if UNITY_EDITOR
using System;
using FpsGame.Gameplay;
using FpsGame.Weapons;
using MobileTacticalFPS.Gameplay;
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
        private const string GroundMat = "Assets/_Game/Materials/Desert_Ground.mat";
        private const string RoadMat = "Assets/_Game/Materials/Convoy_Road.mat";
        private const string CoverMat = "Assets/_Game/Materials/Sandbox_Cover.mat";
        private const string SoldierPrefab = "Assets/_Game/Prefabs/Enemies/EnemySoldier_LowPoly.prefab";
        private const string AkData = "Assets/_Game/Data/WeaponData_AK74.asset";
        private const string AkPrefab = "Assets/ThirdParty/Weapons/Prefabs/AK74.prefab";
        private const string MeshFolder = "Assets/_Game/Generated";

        public static readonly Vector3 Spawn = new Vector3(-55f, 0f, -32f);
        public static readonly Vector3 Approach = new Vector3(-43f, 0f, -20f);
        public static readonly Vector3 Lookout = new Vector3(-30f, 0f, -4f);
        public static readonly Vector3[] Sites =
        {
            new Vector3(0f, 0f, 18f), new Vector3(14f, 0f, 18f), new Vector3(28f, 0f, 18f)
        };
        public static readonly Vector3 Cover = new Vector3(29f, 0f, 5f);
        public static readonly Vector3 Extraction = new Vector3(57f, 0f, -15f);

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
                         "RoadDetail", "L01_Blockout", "MissionFlow_L01", "L01_Infantry" })
            {
                foreach (GameObject old in scene.GetRootGameObjects())
                    if (old && old.name == name) UnityEngine.Object.DestroyImmediate(old);
            }

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Material ground = RequiredMaterial(GroundMat);
            Material road = RequiredMaterial(RoadMat);
            Material cover = RequiredMaterial(CoverMat);
            BuildTerrain(root.transform, ground);
            BuildRoad(root.transform, road);
            BuildLandmarks(root.transform, cover, ground);
            ConfigureSpline(splineObject.GetComponent<SplineContainer>());
            ConfigureConvoy(convoy, splineObject.GetComponent<SplineContainer>());
            ConfigurePlayer(player);
            GameObject infantry = BuildInfantry(scene);

            NavMeshSurface surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            Level01MissionFlowBuilder.BuildIntoScene(scene, infantry);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Material RequiredMaterial(string path)
        {
            Material result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!result) throw new InvalidOperationException("Missing blockout material: " + path);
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
            float roadDistance = Mathf.Min(DistanceToSegment(p, new Vector2(-95f, 34f), new Vector2(-48f, 20f)),
                DistanceToSegment(p, new Vector2(-48f, 20f), new Vector2(83f, 18f)));
            float routeDistance = Mathf.Min(DistanceToSegment(p, new Vector2(-55f, -32f), new Vector2(-43f, -20f)),
                DistanceToSegment(p, new Vector2(-43f, -20f), new Vector2(-30f, -4f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(-30f, -4f), new Vector2(-26f, 9f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(-26f, 9f), new Vector2(28f, 9f)));
            routeDistance = Mathf.Min(routeDistance, DistanceToSegment(p, new Vector2(28f, 9f), new Vector2(57f, -15f)));
            float cleared = Mathf.Min(Mathf.Clamp01((roadDistance - 6f) / 16f),
                Mathf.Clamp01((routeDistance - 3f) / 12f));
            float relief = 2.8f + Mathf.Sin(x * 0.09f) * 0.7f + Mathf.Cos(z * 0.13f) * 0.5f;
            return Mathf.Max(0f, relief * cleared);
        }

        public static Vector3 OnGround(Vector3 point, float lift = 0.1f) =>
            new Vector3(point.x, GroundHeight(point.x, point.z) + lift, point.z);

        private static void BuildTerrain(Transform parent, Material material)
        {
            const int nx = 52, nz = 32;
            const float minX = -104f, minZ = -64f, step = 4f;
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
            // Wide west bend hides the convoy start; the kill zone is a clear straight.
            Vector3[] center = { new Vector3(-100f, 0f, 36f), new Vector3(-82f, 0f, 35f),
                new Vector3(-64f, 0f, 29f), new Vector3(-48f, 0f, 20f),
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
            Block(parent, "Creek_LeftBank", new Vector3(-58f, 1.4f, -14f), new Vector3(6f, 2.8f, 30f), ground, -35f);
            Block(parent, "Creek_RightBank", new Vector3(-31f, 1.4f, -30f), new Vector3(6f, 2.8f, 23f), ground, -35f);
            Block(parent, "Observation_Backstop", new Vector3(-30f, 1.35f, 1f), new Vector3(10f, 2.7f, 1.7f), cover);
            Block(parent, "Observation_LeftShield", new Vector3(-36f, 1.25f, -3f), new Vector3(1.8f, 2.5f, 8f), cover);
            Block(parent, "WestBend_Screen", new Vector3(-55f, 3.3f, 2f), new Vector3(8f, 6.6f, 11f), ground, -20f);
            // Repeated low wall segments teach the player which side of the road is safe.
            for (int i = 0; i < 5; i++)
                Block(parent, "SouthTrench_" + (i + 1), new Vector3(-18f + i * 12f, 0.65f, 4f),
                    new Vector3(8f, 1.3f, 1.1f), cover);
            Block(parent, "DetonationPost", new Vector3(30f, 1.2f, 2.5f), new Vector3(2.4f, 2.4f, 2.4f), cover);
            Block(parent, "EastExit_Bunker", new Vector3(48f, 1.7f, -2f), new Vector3(8f, 3.4f, 5f), cover, -20f);
            Block(parent, "EastExit_CoverA", new Vector3(39f, 0.75f, -10f), new Vector3(5f, 1.5f, 1.2f), cover, -25f);
            Block(parent, "EastExit_CoverB", new Vector3(50f, 0.75f, -14f), new Vector3(5f, 1.5f, 1.2f), cover, 22f);
            Block(parent, "Extraction_GateLeft", new Vector3(57f, 1.4f, -19f), new Vector3(1.2f, 2.8f, 1.2f), cover);
            Block(parent, "Extraction_GateRight", new Vector3(57f, 1.4f, -11f), new Vector3(1.2f, 2.8f, 1.2f), cover);
        }

        private static void ConfigureSpline(SplineContainer container)
        {
            if (!container) throw new InvalidOperationException("ConvoySpline has no SplineContainer.");
            Spline spline = container.Spline;
            spline.Clear();
            foreach (Vector3 point in new[] { new Vector3(-100f, 0f, 36f), new Vector3(-82f, 0f, 35f),
                         new Vector3(-64f, 0f, 29f), new Vector3(-48f, 0f, 20f),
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
                float progress = 0.15f - i * 0.07f;
                SerializedObject so = new SerializedObject(vehicles[i]);
                so.FindProperty("startProgressOffset").floatValue = progress;
                so.FindProperty("moveSpeed").floatValue = 4.6f;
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
            WeaponItem ak = holder.Find("Weapon_AK74")?.GetComponent<WeaponItem>();
            if (!ak)
            {
                WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(AkData);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AkPrefab);
                if (!data || !prefab) throw new InvalidOperationException("AK74 data or prefab missing.");
                GameObject slot = new GameObject("Weapon_AK74");
                slot.transform.SetParent(holder, false);
                slot.transform.localPosition = new Vector3(0.24f, -0.22f, 0.45f);
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, slot.transform);
                foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(collider);
                GameObject muzzle = new GameObject("MuzzlePoint");
                muzzle.transform.SetParent(slot.transform, false);
                muzzle.transform.localPosition = new Vector3(0f, 0.05f, 0.55f);
                ak = slot.AddComponent<WeaponItem>();
                ak.Configure(data.weaponId, data.displayName, data.category, 3,
                    slot.transform.localPosition, Vector3.zero, data, muzzle.transform);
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
            Vector3[] positions = { new Vector3(42f, 0f, -2f), new Vector3(54f, 0f, -9f) };
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject soldier = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                soldier.name = "Counterattack_" + (i + 1);
                soldier.transform.SetPositionAndRotation(OnGround(positions[i], 0.08f), Quaternion.Euler(0f, 250f, 0f));
            }
            root.SetActive(false);
            return root;
        }
    }
}
#endif
