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
                         "L01_ExtractionInfantry", "L01_AlarmReinforcements" })
            {
                foreach (GameObject old in scene.GetRootGameObjects())
                    if (old && old.name == name) UnityEngine.Object.DestroyImmediate(old);
            }

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            UpgradeSoldierPrefab();
            Material ground = StylizedTerrainMaterial();
            Material road = StylizedFlatMaterial("Road", new Color(0.24f, 0.26f, 0.30f), 0.18f);
            Material cover = StylizedFlatMaterial("Cover", new Color(0.68f, 0.67f, 0.63f), 0.12f);
            Material path = StylizedFlatMaterial("Path", new Color(0.76f, 0.65f, 0.50f), 0.06f);
            Material markings = StylizedFlatMaterial("Markings", new Color(0.96f, 0.78f, 0.30f), 0.12f);
            Material concreteTrim = StylizedFlatMaterial("ConcreteTrim", new Color(0.46f, 0.48f, 0.51f), 0.16f);
            Material darkSteel = StylizedFlatMaterial("DarkSteel", new Color(0.22f, 0.25f, 0.29f), 0.38f, 0.62f);
            BuildTerrain(root.transform, ground);
            BuildRoad(root.transform, road);
            BuildTrail(root.transform, path);
            BuildRoadMarkings(root.transform, markings);
            BuildHighwayDetails(root.transform, darkSteel, concreteTrim);
            BuildLandmarks(root.transform, cover, concreteTrim, darkSteel);
            BuildLevel01V2Landmarks(root.transform, cover, concreteTrim, darkSteel);
            BuildStealthReinforcements(root.transform, cover, concreteTrim, darkSteel);
            BuildTrailGuidePosts(root.transform, darkSteel, concreteTrim);
            BuildPerimeterBounds(root.transform);
            BuildDressing(root.transform);
            BuildHorizonMountains(root.transform);
            BuildStylizedSkyClouds(root.transform);
            BuildAmbience(root.transform);
            ConfigureLighting(root.transform);
            BuildCampLanterns(root.transform);
            ConfigureSpline(splineObject.GetComponent<SplineContainer>());
            ConfigureConvoy(convoy, splineObject.GetComponent<SplineContainer>());
            ConfigurePlayer(player);
            GameObject infantry = BuildInfantry(scene);
            GameObject extractionInfantry = BuildExtractionInfantry(scene);
            GameObject[] reinforcements = BuildAlarmReinforcements(scene);

            int staticUpdated = StylizedLevelKit.ApplyStaticEnvironmentFlags(root, true);
            Debug.Log($"[Level01] Applied static environment flags to {staticUpdated} objects.");

            NavMeshSurface surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            Level01MissionFlowBuilder.BuildIntoScene(scene, infantry, extractionInfantry, reinforcements);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Material StylizedFlatMaterial(string name, Color color,
            float smoothness = 0.10f, float metallic = 0f)
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/_Game/Materials", "Level01");
            string path = MaterialFolder + "/L01_" + name + ".mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP/Lit shader is missing.");
            Material result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!result)
            {
                result = new Material(shader) { name = "L01_" + name };
                AssetDatabase.CreateAsset(result, path);
            }
            else if (result.shader != shader)
            {
                result.shader = shader;
            }
            result.SetTexture("_BaseMap", null);
            result.SetTexture("_BumpMap", null);
            result.DisableKeyword("_NORMALMAP");
            result.SetColor("_BaseColor", color);
            result.SetFloat("_Smoothness", smoothness);
            result.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(result);
            return result;
        }

        private static Material StylizedTerrainMaterial()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/_Game/Materials", "Level01");
            string path = MaterialFolder + "/L01_Ground.mat";
            Shader shader = Shader.Find("MobileTacticalFPS/StylizedLowPolyTerrain");
            if (!shader) throw new InvalidOperationException("StylizedLowPolyTerrain shader is missing.");
            Material result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!result)
            {
                result = new Material(shader) { name = "L01_Ground" };
                AssetDatabase.CreateAsset(result, path);
            }
            else if (result.shader != shader)
            {
                result.shader = shader;
            }
            result.SetColor("_BaseColor", Color.white);
            result.SetFloat("_Smoothness", 0.08f);
            result.SetColor("_ShadowTint", new Color(0.26f, 0.19f, 0.23f, 1f));
            result.SetColor("_RimColor", new Color(1.0f, 0.76f, 0.48f, 1f));
            result.SetFloat("_RimStrength", 0.12f);
            EditorUtility.SetDirty(result);
            return result;
        }

        private static Material LevelMaterial(string name, Color color,
            string albedoPath = null, string normalPath = null, float smoothness = 0.06f, float bumpScale = 0.5f,
            Vector2? tiling = null)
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
            result.SetFloat("_Smoothness", smoothness);
            Vector2 scale = tiling ?? Vector2.one;
            if (!string.IsNullOrEmpty(albedoPath))
            {
                Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
                if (albedo)
                {
                    result.SetTexture("_BaseMap", albedo);
                    result.SetTextureScale("_BaseMap", scale);
                }
            }
            if (!string.IsNullOrEmpty(normalPath))
            {
                Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (normal)
                {
                    result.SetTexture("_BumpMap", normal);
                    result.SetTextureScale("_BumpMap", scale);
                    result.SetFloat("_BumpScale", bumpScale);
                    result.EnableKeyword("_NORMALMAP");
                }
            }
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

        private static float RidgeBump(float x, float z, float cx, float cz, float rx, float rz, float height, float yawDeg = 0f)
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

        private static float PadClearFactor(float x, float z, float cx, float cz, float innerR, float outerR)
        {
            float d = Vector2.Distance(new Vector2(x, z), new Vector2(cx, cz));
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(innerR, outerR, d));
        }

        public static float GroundHeight(float x, float z)
        {
            Vector2 p = new Vector2(x, z);
            float roadDistance = Mathf.Min(DistanceToSegment(p, new Vector2(-42f, 190f), new Vector2(-42f, 18f)),
                DistanceToSegment(p, new Vector2(-42f, 18f), new Vector2(85f, 18f)));
            roadDistance = Mathf.Min(roadDistance, DistanceToSegment(p, new Vector2(85f, 18f), new Vector2(110f, 23f)));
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

            float cleared = Mathf.Min(
                Mathf.Clamp01((roadDistance - 6.5f) / 13f),
                Mathf.Clamp01((routeDistance - 4.0f) / 10f));
            // Keep key tactical pads flat for clean cover sightlines, spawn and patrols.
            cleared = Mathf.Min(cleared, PadClearFactor(x, z, -145f, -70f, 9f, 16f));
            cleared = Mathf.Min(cleared, PadClearFactor(x, z, -47f, 6f, 7f, 14f));
            cleared = Mathf.Min(cleared, PadClearFactor(x, z, 24f, -1.5f, 7f, 14f));
            cleared = Mathf.Min(cleared, PadClearFactor(x, z, 82f, -15f, 8f, 14f));
            cleared = Mathf.Min(cleared, PadClearFactor(x, z, 110f, -31f, 10f, 16f));
            cleared = Mathf.Min(cleared, PadClearFactor(x, z, 124f, -46f, 10f, 17f));

            float relief = 2.6f + Mathf.Sin(x * 0.08f) * 0.75f + Mathf.Cos(z * 0.11f) * 0.55f
                + Mathf.Sin((x + z) * 0.19f) * 0.25f;

            // North bend ridge (replaces giant Bend_Occluder boxes)
            float ridges = RidgeBump(x, z, -12f, 50f, 34f, 22f, 9.8f, 6f)
                + RidgeBump(x, z, 28f, 52f, 36f, 23f, 10.2f, -4f)
                + RidgeBump(x, z, 6f, 44f, 42f, 16f, 8.6f, 0f);
            // Dry Creek canyon slopes (replaces 6 giant Creek_*Bank boxes)
            ridges += RidgeBump(x, z, -138f, -49f, 20f, 15f, 5.2f, -32f)
                + RidgeBump(x, z, -118f, -79f, 20f, 17f, 4.8f, -32f)
                + RidgeBump(x, z, -89f, -15f, 18f, 18f, 5.4f, -28f)
                + RidgeBump(x, z, -81f, -61f, 20f, 19f, 5.0f, -32f)
                + RidgeBump(x, z, -68f, -4f, 11f, 22f, 4.5f, -30f)
                + RidgeBump(x, z, -30f, -32f, 14f, 22f, 4.4f, -30f);
            // Natural concealment mounds (replace Counterattack/Extraction_SpawnScreen boxes)
            ridges += RidgeBump(x, z, 72.0f, -8.5f, 9.5f, 9.5f, 6.2f, 0f)
                + RidgeBump(x, z, 90.5f, -22.5f, 12f, 13f, 5.4f, -12f);
            // East canyon exit walls framing the natural road end
            ridges += RidgeBump(x, z, 116f, 34f, 24f, 18f, 7.5f, 15f)
                + RidgeBump(x, z, 118f, 6f, 22f, 16f, 6.8f, -10f);

            // Subtle geological canyon terraces + directional faceting on raised ridges (keeps pads flat).
            float ridgeMask = Mathf.Clamp01((ridges - 1.8f) / 3.2f);
            float strataStep = -0.32f * Mathf.Sin(ridges * 1.45f) * ridgeMask;
            float cragNoise = 0.42f * Mathf.Sin(x * 0.17f - z * 0.13f) * Mathf.Clamp01((ridges - 2.2f) / 4.0f);
            return Mathf.Max(0f, (relief + ridges + strataStep + cragNoise) * cleared);
        }

        public static Vector3 OnGround(Vector3 point, float lift = 0.1f) =>
            new Vector3(point.x, GroundHeight(point.x, point.z) + lift, point.z);

        private static void BuildTerrain(Transform parent, Material material)
        {
            // Faceted flat-shaded low-poly grid (94x88x2 = 16,544 tris -> 49,632 unshared verts < 65535).
            const int nx = 94, nz = 88;
            const float minX = -184f, minZ = -96f, step = 3.5f;
            Vector3[] grid = new Vector3[(nx + 1) * (nz + 1)];
            for (int z = 0; z <= nz; z++)
                for (int x = 0; x <= nx; x++)
                {
                    float px = minX + x * step, pz = minZ + z * step;
                    grid[z * (nx + 1) + x] = new Vector3(px, GroundHeight(px, pz), pz);
                }

            int triCount = nx * nz * 2;
            int vertCount = triCount * 3;
            Vector3[] vertices = new Vector3[vertCount];
            Vector3[] normals = new Vector3[vertCount];
            Color[] colors = new Color[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] triangles = new int[vertCount];

            Color sand = new Color(0.85f, 0.64f, 0.39f);
            Color terracotta = new Color(0.64f, 0.37f, 0.24f);
            Color rockSlate = new Color(0.42f, 0.32f, 0.27f);
            Color highRidge = new Color(0.76f, 0.51f, 0.33f);

            int cursor = 0;
            int triIdx = 0;
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    int a = z * (nx + 1) + x, b = a + 1, c = a + nx + 1, d = c + 1;
                    EmitTerrainTriangle(grid[a], grid[c], grid[b], ref cursor, ref triIdx,
                        vertices, normals, colors, uvs, triangles, sand, terracotta, rockSlate, highRidge);
                    EmitTerrainTriangle(grid[b], grid[c], grid[d], ref cursor, ref triIdx,
                        vertices, normals, colors, uvs, triangles, sand, terracotta, rockSlate, highRidge);
                }

            Mesh mesh = new Mesh { name = "L01_PlayableTerrain" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.colors = colors;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, "L01_PlayableTerrain");
            GameObject go = new GameObject("Terrain_Continuous", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void EmitTerrainTriangle(Vector3 p0, Vector3 p1, Vector3 p2,
            ref int cursor, ref int triIdx,
            Vector3[] vertices, Vector3[] normals, Color[] colors, Vector2[] uvs, int[] triangles,
            Color sand, Color terracotta, Color rockSlate, Color highRidge)
        {
            Vector3 faceNormal = Vector3.Cross(p1 - p0, p2 - p0).normalized;
            if (faceNormal.y < 0f) faceNormal = -faceNormal;
            Vector3 centroid = (p0 + p1 + p2) * (1f / 3f);

            float slope = 1f - Mathf.Clamp01(faceNormal.y);
            Color col = Color.Lerp(sand, terracotta, Mathf.SmoothStep(0.05f, 0.22f, slope));
            col = Color.Lerp(col, rockSlate, Mathf.SmoothStep(0.20f, 0.42f, slope));
            float ridgeBlend = Mathf.SmoothStep(4.0f, 10.5f, centroid.y) * (1f - Mathf.SmoothStep(0.24f, 0.45f, slope));
            col = Color.Lerp(col, highRidge, ridgeBlend * 0.72f);

            // Subtle horizontal sandstone strata banding on canyon slopes.
            float strata = Mathf.Sin(centroid.y * 2.6f) * 0.032f * Mathf.SmoothStep(0.10f, 0.28f, slope);
            col.r += strata;
            col.g += strata * 0.75f;
            col.b += strata * 0.45f;

            // Deterministic per-triangle brightness variation (±0.030) for crisp stylized facets.
            uint h = (uint)(triIdx * 747796405 + 2891336453);
            h = ((h >> ((int)(h >> 28) + 4)) ^ h) * 277803737u;
            h = (h >> 22) ^ h;
            float jitter = ((h & 0xFFFFu) / 65535f * 2f - 1f) * 0.030f;
            col.r = Mathf.Clamp01(col.r + jitter);
            col.g = Mathf.Clamp01(col.g + jitter);
            col.b = Mathf.Clamp01(col.b + jitter);
            col.a = 1f;

            vertices[cursor] = p0; vertices[cursor + 1] = p1; vertices[cursor + 2] = p2;
            normals[cursor] = faceNormal; normals[cursor + 1] = faceNormal; normals[cursor + 2] = faceNormal;
            colors[cursor] = col; colors[cursor + 1] = col; colors[cursor + 2] = col;
            uvs[cursor] = new Vector2(p0.x * 0.08f, p0.z * 0.08f);
            uvs[cursor + 1] = new Vector2(p1.x * 0.08f, p1.z * 0.08f);
            uvs[cursor + 2] = new Vector2(p2.x * 0.08f, p2.z * 0.08f);
            triangles[cursor] = cursor;
            triangles[cursor + 1] = cursor + 1;
            triangles[cursor + 2] = cursor + 2;
            cursor += 3;
            triIdx++;
        }

        private static void BuildRoad(Transform parent, Material material)
        {
            // Smooth curve at the west bend, subdivided cleanly (<=4m segments) so ribbons never dip into terrain.
            Vector3[] rawCenter = { new Vector3(-42f, 0f, 190f), new Vector3(-42f, 0f, 150f),
                new Vector3(-42f, 0f, 110f), new Vector3(-42f, 0f, 70f),
                new Vector3(-42f, 0f, 36f), new Vector3(-41f, 0f, 26f),
                new Vector3(-36f, 0f, 20f), new Vector3(-28f, 0f, 18f),
                new Vector3(0f, 0f, 18f), new Vector3(14f, 0f, 18f),
                new Vector3(28f, 0f, 18f), new Vector3(55f, 0f, 18f),
                new Vector3(85f, 0f, 18f), new Vector3(98f, 0f, 19.5f),
                new Vector3(110f, 0f, 23f) };
            var centerList = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < rawCenter.Length - 1; i++)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(rawCenter[i], rawCenter[i + 1]) / 4f));
                for (int j = 0; j < steps; j++)
                    centerList.Add(Vector3.Lerp(rawCenter[i], rawCenter[i + 1], j / (float)steps));
            }
            centerList.Add(rawCenter[rawCenter.Length - 1]);
            Vector3[] center = centerList.ToArray();
            Vector3[] v = new Vector3[center.Length * 2];
            Vector2[] uvs = new Vector2[center.Length * 2];
            int[] t = new int[(center.Length - 1) * 6];
            float distAlong = 0f;
            for (int i = 0; i < center.Length; i++)
            {
                if (i > 0) distAlong += Vector3.Distance(center[i - 1], center[i]);
                Vector3 direction = center[Mathf.Min(i + 1, center.Length - 1)] - center[Mathf.Max(i - 1, 0)];
                Vector3 side = new Vector3(-direction.z, 0f, direction.x).normalized * 4.6f;
                v[i * 2] = OnGround(center[i] - side, 0.06f);
                v[i * 2 + 1] = OnGround(center[i] + side, 0.06f);
                uvs[i * 2] = new Vector2(0f, distAlong * 0.14f);
                uvs[i * 2 + 1] = new Vector2(1f, distAlong * 0.14f);
                if (i == center.Length - 1) continue;
                int k = i * 6, a = i * 2;
                t[k] = a; t[k + 1] = a + 1; t[k + 2] = a + 2;
                t[k + 3] = a + 1; t[k + 4] = a + 3; t[k + 5] = a + 2;
            }
            Mesh mesh = new Mesh { name = "L01_RoadSurface" };
            mesh.vertices = v; mesh.uv = uvs; mesh.triangles = t; mesh.RecalculateNormals();
            mesh = SaveMesh(mesh, "L01_RoadSurface");
            GameObject go = new GameObject("Road_WestBend_To_KillZone", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer roadMr = go.GetComponent<MeshRenderer>();
            roadMr.sharedMaterial = material;
            roadMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Blended clean stylized shoulder ribbon underneath the asphalt (±6.2m vs ±4.6m)
            Material shoulderMat = StylizedFlatMaterial("RoadShoulder", new Color(0.68f, 0.58f, 0.46f), 0.06f);
            Vector3[] sv = new Vector3[center.Length * 2];
            Vector2[] suvs = new Vector2[center.Length * 2];
            float sDist = 0f;
            for (int i = 0; i < center.Length; i++)
            {
                if (i > 0) sDist += Vector3.Distance(center[i - 1], center[i]);
                Vector3 direction = center[Mathf.Min(i + 1, center.Length - 1)] - center[Mathf.Max(i - 1, 0)];
                Vector3 side = new Vector3(-direction.z, 0f, direction.x).normalized * 6.2f;
                // Keep shoulder strictly below adjacent asphalt vertices so curve shoulders never poke through.
                float maxShoulderY = Mathf.Min(v[i * 2].y, v[i * 2 + 1].y) - 0.03f;
                Vector3 leftS = OnGround(center[i] - side, 0.015f);
                Vector3 rightS = OnGround(center[i] + side, 0.015f);
                leftS.y = Mathf.Min(leftS.y, maxShoulderY);
                rightS.y = Mathf.Min(rightS.y, maxShoulderY);
                sv[i * 2] = leftS;
                sv[i * 2 + 1] = rightS;
                suvs[i * 2] = new Vector2(0f, sDist * 0.14f);
                suvs[i * 2 + 1] = new Vector2(1f, sDist * 0.14f);
            }
            Mesh shoulderMesh = new Mesh { name = "L01_RoadShoulder" };
            shoulderMesh.vertices = sv; shoulderMesh.uv = suvs; shoulderMesh.triangles = t; shoulderMesh.RecalculateNormals();
            shoulderMesh = SaveMesh(shoulderMesh, "L01_RoadShoulder");
            GameObject shoulderGo = new GameObject("Road_GravelShoulder", typeof(MeshFilter), typeof(MeshRenderer));
            shoulderGo.transform.SetParent(parent, false);
            shoulderGo.GetComponent<MeshFilter>().sharedMesh = shoulderMesh;
            MeshRenderer shMr = shoulderGo.GetComponent<MeshRenderer>();
            shMr.sharedMaterial = shoulderMat;
            shMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(shoulderGo, StaticEditorFlags.BatchingStatic);

            // Crisp painted off-white road edge lines (no stipple decals!)
            Material edgeLineMat = StylizedFlatMaterial("RoadEdgeLine", new Color(0.84f, 0.80f, 0.72f), 0.12f);
            BuildRoadEdgeLine(parent, "Road_EdgeLine_L", center, -4.22f, 0.14f, 0.082f, edgeLineMat);
            BuildRoadEdgeLine(parent, "Road_EdgeLine_R", center, 4.22f, 0.14f, 0.082f, edgeLineMat);
        }

        private static void BuildRoadEdgeLine(Transform parent, string name, Vector3[] center,
            float lateralOffset, float width, float lift, Material mat)
        {
            Vector3[] v = new Vector3[center.Length * 2];
            Vector2[] uvs = new Vector2[center.Length * 2];
            int[] t = new int[(center.Length - 1) * 6];
            float halfW = width * 0.5f;
            float distAlong = 0f;
            for (int i = 0; i < center.Length; i++)
            {
                if (i > 0) distAlong += Vector3.Distance(center[i - 1], center[i]);
                Vector3 direction = center[Mathf.Min(i + 1, center.Length - 1)] - center[Mathf.Max(i - 1, 0)];
                Vector3 sideUnit = new Vector3(-direction.z, 0f, direction.x).normalized;
                Vector3 p = center[i] + sideUnit * lateralOffset;
                v[i * 2] = OnGround(p - sideUnit * halfW, lift);
                v[i * 2 + 1] = OnGround(p + sideUnit * halfW, lift);
                uvs[i * 2] = new Vector2(0f, distAlong * 0.14f);
                uvs[i * 2 + 1] = new Vector2(1f, distAlong * 0.14f);
                if (i == center.Length - 1) continue;
                int k = i * 6, a = i * 2;
                t[k] = a; t[k + 1] = a + 1; t[k + 2] = a + 2;
                t[k + 3] = a + 1; t[k + 4] = a + 3; t[k + 5] = a + 2;
            }
            Mesh mesh = new Mesh { name = "L01_" + name };
            mesh.vertices = v; mesh.uv = uvs; mesh.triangles = t; mesh.RecalculateNormals();
            mesh = SaveMesh(mesh, "L01_" + name);
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static void BuildTrail(Transform parent, Material material)
        {
            BuildStrip(parent, "DryCreek_Approach", new[] {
                Spawn, new Vector3(-130f, 0f, -65f), new Vector3(-112f, 0f, -54f), Approach,
                new Vector3(-75f, 0f, -34f), new Vector3(-55f, 0f, -24f),
                new Vector3(-51f, 0f, -9f), Lookout }, 3.4f, material);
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
            // Two Chaikin corner-smoothing passes produce organic curved desert paths (endpoints fixed).
            var smooth = new System.Collections.Generic.List<Vector3>(line);
            for (int pass = 0; pass < 2; pass++)
            {
                if (smooth.Count < 3) break;
                var next = new System.Collections.Generic.List<Vector3>(smooth.Count * 2);
                next.Add(smooth[0]);
                for (int i = 0; i < smooth.Count - 1; i++)
                {
                    Vector3 p0 = smooth[i];
                    Vector3 p1 = smooth[i + 1];
                    next.Add(Vector3.Lerp(p0, p1, 0.25f));
                    next.Add(Vector3.Lerp(p0, p1, 0.75f));
                }
                next.Add(smooth[smooth.Count - 1]);
                smooth = next;
            }
            var points = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < smooth.Count - 1; i++)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(smooth[i], smooth[i + 1]) / 2.5f));
                for (int j = 0; j < steps; j++)
                    points.Add(Vector3.Lerp(smooth[i], smooth[i + 1], j / (float)steps));
            }
            points.Add(smooth[smooth.Count - 1]);
            Vector3[] vertices = new Vector3[points.Count * 2];
            Vector2[] uvs = new Vector2[points.Count * 2];
            int[] triangles = new int[(points.Count - 1) * 6];
            float distAlong = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                if (i > 0) distAlong += Vector3.Distance(points[i - 1], points[i]);
                Vector3 delta = points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)];
                Vector3 side = new Vector3(-delta.z, 0f, delta.x).normalized * width * 0.5f;
                vertices[i * 2] = OnGround(points[i] - side, 0.065f);
                vertices[i * 2 + 1] = OnGround(points[i] + side, 0.065f);
                uvs[i * 2] = new Vector2(0f, distAlong * 0.16f);
                uvs[i * 2 + 1] = new Vector2(1f, distAlong * 0.16f);
                if (i == points.Count - 1) continue;
                int k = i * 6, a = i * 2;
                triangles[k] = a; triangles[k + 1] = a + 1; triangles[k + 2] = a + 2;
                triangles[k + 3] = a + 1; triangles[k + 4] = a + 3; triangles[k + 5] = a + 2;
            }
            Mesh mesh = new Mesh { name = "L01_" + name };
            mesh.vertices = vertices; mesh.uv = uvs; mesh.triangles = triangles; mesh.RecalculateNormals();
            mesh = SaveMesh(mesh, mesh.name);
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void BuildRoadMarkings(Transform parent, Material material)
        {
            for (int x = -25; x <= 75; x += 12)
            {
                GameObject dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dash.name = "Road_CenterDash_" + x;
                dash.transform.SetParent(parent, false);
                dash.transform.position = new Vector3(x, 0.088f, 18f);
                dash.transform.localScale = new Vector3(3f, 0.015f, 0.18f);
                UnityEngine.Object.DestroyImmediate(dash.GetComponent<Collider>());
                MeshRenderer mr = dash.GetComponent<MeshRenderer>();
                mr.sharedMaterial = material;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void BuildHighwayDetails(Transform parent, Material darkSteel, Material concreteTrim)
        {
            GameObject group = new GameObject("Highway_Storytelling");
            group.transform.SetParent(parent, false);
            Material wood = StylizedFlatMaterial("WeatheredWood", new Color(0.38f, 0.27f, 0.19f), 0.08f);
            Material accent = StylizedFlatMaterial("GateAccent", new Color(0.86f, 0.56f, 0.16f), 0.18f);
            Material dangerRed = StylizedFlatMaterial("DangerCrimson", new Color(0.74f, 0.18f, 0.14f), 0.16f);

            // ONE continuous unbroken powerline from north canyon entrance around the west bend past the east roadblock.
            Vector2[] mainLine = {
                new Vector2(-49.5f, 184f), new Vector2(-49.5f, 148f), new Vector2(-49.5f, 112f),
                new Vector2(-49.5f, 76f),  new Vector2(-49.5f, 42f),  new Vector2(-37f, 25.4f),
                new Vector2(-12f, 25.4f),  new Vector2(16f, 25.4f),   new Vector2(44f, 25.4f),
                new Vector2(72f, 25.4f),   new Vector2(100f, 25.4f),  new Vector2(124f, 29f)
            };
            BuildContinuousUtilityLine(group.transform, "PowerPole", mainLine, wood, darkSteel,
                out Vector3[] leftIns, out Vector3[] rightIns);

            // Feeder drop-lines wiring nearby poles straight into watchtowers and east bunker.
            BuildSaggingCable(group.transform, "Feeder_TowerA",
                leftIns[4], new Vector3(-57f, GroundHeight(-57f, -2f) + 9.8f, -2f), 1.35f, darkSteel);
            BuildSaggingCable(group.transform, "Feeder_TowerB",
                rightIns[9], new Vector3(70f, GroundHeight(70f, 10f) + 9.8f, 10f), 1.05f, darkSteel);
            BuildSaggingCable(group.transform, "Feeder_Bunker",
                leftIns[9], new Vector3(62f, GroundHeight(62f, -2f) + 3.7f, -2f), 1.45f, darkSteel);

            // Reflective highway bollards along west bend and north shoulder (collider-free)
            Vector2[] bollards = {
                new Vector2(-48.0f, 36f), new Vector2(-47.0f, 28f),
                new Vector2(-41.5f, 22.5f), new Vector2(-33.5f, 23.8f),
                new Vector2(-22f, 23.6f), new Vector2(-8f, 23.6f), new Vector2(6f, 23.6f),
                new Vector2(20f, 23.6f), new Vector2(34f, 23.6f), new Vector2(48f, 23.6f),
                new Vector2(62f, 23.6f), new Vector2(76f, 23.6f), new Vector2(90f, 23.6f)
            };
            for (int i = 0; i < bollards.Length; i++)
            {
                Vector2 bp = bollards[i];
                float gy = GroundHeight(bp.x, bp.y);
                DecorativeBox(group.transform, $"RoadBollard_{i}_Post",
                    new Vector3(bp.x, gy + 0.42f, bp.y), Quaternion.identity,
                    new Vector3(0.12f, 0.92f, 0.12f), darkSteel);
                DecorativeBox(group.transform, $"RoadBollard_{i}_Reflector",
                    new Vector3(bp.x, gy + 0.86f, bp.y), Quaternion.identity,
                    new Vector3(0.14f, 0.16f, 0.14f), accent);
            }

            // Stone marker posts along south highway edge (z = 12.6, collider-free)
            for (int mx = -24; mx <= 72; mx += 16)
            {
                float gy = GroundHeight(mx, 12.6f);
                DecorativeBox(group.transform, $"SouthMarker_{mx}",
                    new Vector3(mx, gy + 0.30f, 12.6f), Quaternion.identity,
                    new Vector3(0.24f, 0.68f, 0.24f), concreteTrim);
                DecorativeBox(group.transform, $"SouthMarkerCap_{mx}",
                    new Vector3(mx, gy + 0.64f, 12.6f), Quaternion.identity,
                    new Vector3(0.26f, 0.10f, 0.26f), accent);
            }

            // Tactical danger threshold warning signboards marking the watched killzone boundary
            BuildDangerSignboard(group.transform, "DangerSign_West", -36f, 11.5f, 15f, darkSteel, accent, dangerRed);
            BuildDangerSignboard(group.transform, "DangerSign_MidW", -8f, 12.2f, 0f, darkSteel, accent, dangerRed);
            BuildDangerSignboard(group.transform, "DangerSign_MidE", 36f, 12.2f, 0f, darkSteel, accent, dangerRed);
            BuildDangerSignboard(group.transform, "DangerSign_East", 58f, 12.2f, -15f, darkSteel, accent, dangerRed);

            // Wooden culvert planks along Dry Creek approach (collider-free, flush with trail)
            BuildCulvertPlanks(group.transform, "DryCreek_BridgePlanks_A", -112f, -54f, 32f, wood);
            BuildCulvertPlanks(group.transform, "DryCreek_BridgePlanks_B", -75f, -34f, 26f, wood);
        }

        private static void BuildContinuousUtilityLine(Transform parent, string prefix, Vector2[] positions,
            Material wood, Material steel, out Vector3[] leftInsulators, out Vector3[] rightInsulators)
        {
            leftInsulators = new Vector3[positions.Length];
            rightInsulators = new Vector3[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                float x = positions[i].x, z = positions[i].y;
                float gy = GroundHeight(x, z);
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

        private static void BuildDangerSignboard(Transform parent, string name, float x, float z, float yaw,
            Material steel, Material amber, Material crimson)
        {
            float gy = GroundHeight(x, z);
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

        private static void BuildCulvertPlanks(Transform parent, string name, float x, float z, float yaw, Material wood)
        {
            float gy = GroundHeight(x, z);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            for (int i = -2; i <= 2; i++)
            {
                Vector3 p = new Vector3(x, gy + 0.072f, z) + rot * new Vector3(0f, 0f, i * 0.52f);
                DecorativeBox(parent, $"{name}_{i + 2}", p, rot, new Vector3(3.4f, 0.07f, 0.36f), wood);
            }
        }

        private static void BuildSaggingCable(Transform parent, string name, Vector3 a, Vector3 b, float sag, Material mat)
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
                    new Vector3(0.045f, 0.045f, len + 0.03f), mat);
                seg.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void BuildPerimeterBounds(Transform parent)
        {
            // Invisible boundary walls matching terrain extents prevent walking off into void.
            GameObject walls = new GameObject("Perimeter_Bounds");
            walls.transform.SetParent(parent, false);
            AddWall(walls.transform, "Bound_West", new Vector3(-181f, 8f, 60f), new Vector3(2f, 24f, 316f));
            AddWall(walls.transform, "Bound_East", new Vector3(141f, 8f, 60f), new Vector3(2f, 24f, 316f));
            AddWall(walls.transform, "Bound_South", new Vector3(-20f, 8f, -93f), new Vector3(328f, 24f, 2f));
            AddWall(walls.transform, "Bound_North", new Vector3(-20f, 8f, 213f), new Vector3(328f, 24f, 2f));
        }

        private static void AddWall(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name, typeof(BoxCollider));
            // Layer 2 (Ignore Raycast): blocks CharacterController movement without intercepting gunfire or RPG rockets.
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.GetComponent<BoxCollider>().size = size;
        }

        private static void BuildDressing(Transform parent)
        {
            const string military = "Assets/ThirdParty/Military_Free/Prefabs/";
            const string nature = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/";
            const string genericRock = nature + "Rocks/PT_Generic_Rock_01.prefab";
            const string riverPile = nature + "Rocks/PT_River_Rock_Pile_02.prefab";
            const string deadShrub = nature + "Shrubs/PT_Generic_Shrub_01_dead.prefab";
            const string grass03 = military + "Decorations/Grass_003.prefab";
            const string grass08 = military + "Decorations/Grass_008.prefab";
            const string logs = nature + "Trees/PT_Pine_Tree_03_logs.prefab";
            const string stump = nature + "Trees/PT_Pine_Tree_03_stump.prefab";

            // 1. Insertion camp storytelling (Spawn area) with grounded concrete slab
            Material slabMat = StylizedFlatMaterial("ConcreteTrim", new Color(0.46f, 0.48f, 0.51f), 0.16f);
            BuildPropFoundation(parent, "Insertion_TentPad", -161f, -82f, -30f, 7.0f, 5.2f, slabMat);
            GameObject spawnTent = Place(parent, "Insertion_FieldTent", military + "Buildings/Tent_002.prefab", -161f, -82f, -30f, true);
            SnapObjectBottomToGround(spawnTent, 0.04f);
            Place(parent, "Insertion_SupplyCrate", military + "Decorations/Box_003.prefab", -156f, -77f, 12f, true);
            Place(parent, "Insertion_CrateB", military + "Decorations/Box_005.prefab", -154f, -81f, -18f, true);
            Place(parent, "Insertion_Barrel", military + "Decorations/Barrel_005.prefab", -159f, -75f, 40f, true);
            Place(parent, "Insertion_Table", military + "Decorations/Table_002.prefab", -157f, -84f, 65f, true);
            Place(parent, "Insertion_Logs", logs, -149f, -82f, 22f, false, 1.0f);

            // 2. Watchtowers + base fortifications (outside searchlight beams & roads)
            // Tower A: west mine lane and the staging approach from the relay tower.
            GameObject towerA = Place(parent, "Observation_RelayTower",
                military + "Buildings/Tower_003.prefab", -57f, -2f, 25f, false);
            BuildTowerPlinth(towerA.transform, parent, -57f, -2f, 5.2f);
            BuildTowerSearchlight(towerA.transform, parent, "A", 90f, 10.2f, 4.5f, 145f,
                4.5f, 2.0f, 0f, new[]
                {
                    new Vector2(-38f, 18f), new Vector2(0f, 18f), new Vector2(20f, 18f)
                });
            Place(parent, "TowerA_Barrier", military + "Decorations/Barrier_006.prefab", -61f, 2f, 20f, true);
            Place(parent, "TowerA_Crate", military + "Decorations/Box_003.prefab", -53.5f, -5.5f, -15f, true);
            Place(parent, "TowerA_Barrel", military + "Decorations/Barrel_005.prefab", -60.5f, -5f, 35f, true);
            Place(parent, "TowerA_Tires", military + "Decorations/Tires_001.prefab", -59.5f, 4.5f, 12f, false);

            // Tower B: east mine site and the cover entry; its short range keeps the
            // rest of the lane, cover and extraction outside its pan.
            GameObject towerB = Place(parent, "KillZone_Watchtower",
                military + "Buildings/Tower_003.prefab", 70f, 10f, -30f, false);
            BuildTowerPlinth(towerB.transform, parent, 70f, 10f, 5.2f);
            BuildTowerSearchlight(towerB.transform, parent, "B", 40f, 11f, 4.5f, 110f,
                8f, 2.4f, 8.7f, new[]
                {
                    new Vector2(40f, 18f), new Vector2(40f, 3.5f)
                });
            Place(parent, "TowerB_Hedgehog", military + "Decorations/Hedgehog_001.prefab", 65f, 12f, 25f, true);
            Place(parent, "TowerB_Barrier", military + "Decorations/Barrier_006.prefab", 74.5f, 12.5f, -35f, true);
            Place(parent, "TowerB_Barrel", military + "Decorations/Barrel_005.prefab", 73.5f, 6.5f, 18f, true);
            Place(parent, "TowerB_Crate", military + "Decorations/Box_003.prefab", 66.5f, 6.5f, -20f, true);

            // 3. Extraction camp storytelling with grounded concrete pads & clean crates
            BuildPropFoundation(parent, "Extraction_TentPad", 109f, -57f, -20f, 7.0f, 5.2f, slabMat);
            GameObject extTent = Place(parent, "Extraction_FieldTent", military + "Buildings/Tent_010.prefab", 109f, -57f, -20f, true);
            SnapObjectBottomToGround(extTent, 0.04f);
            BuildPropFoundation(parent, "Extraction_RadioPad", 135f, -54f, -20f, 6.4f, 4.6f, slabMat);
            GameObject radio = Place(parent, "Extraction_RadioStation", military + "Buildings/Radiostation_001.prefab", 135f, -54f, -20f, true);
            SnapObjectBottomToGround(radio, 0.04f);
            Place(parent, "Extraction_Barrier", military + "Decorations/Barrier_006.prefab", 119.5f, -53.2f, 35f, true);
            Place(parent, "Extraction_BarrierB", military + "Decorations/Barrier_008.prefab", 129f, -41f, -15f, true);
            Place(parent, "Extraction_Hedgehog", military + "Decorations/Hedgehog_001.prefab", 126f, -53f, 20f, true);
            Place(parent, "Extraction_Crate22", military + "Decorations/Box_003.prefab", 118f, -56f, 10f, true);
            Place(parent, "Extraction_Barrel", military + "Decorations/Barrel_005.prefab", 128f, -50f, 45f, true);
            Place(parent, "Extraction_Tires", military + "Decorations/Tires_001.prefab", 114f, -53f, 8f, false);
            GameObject gen = Place(parent, "East_Generator", military + "Vehicles/Generator_004.prefab", 82f, -12.5f, 45f, true);
            gen.transform.position = OnGround(new Vector3(82f, 0f, -12.5f), 0.02f);
            Place(parent, "East_SupplyCrate", military + "Decorations/Box_005.prefab", 62f, -24f, 15f, true);

            // 4. Natural desert rock crags (use clean PT_Generic_Rock_01 — zero glowing runes/crystals!)
            string rockA = genericRock;
            string rockB = genericRock;
            var northWall = new (float x, float z, Vector3 s, float y, float tilt, string p)[]
            {
                (-28f, 33f, new Vector3(2.8f, 1.3f, 2.3f), 20f, 8f, rockA),
                (-23f, 35f, new Vector3(2.3f, 1.5f, 2.1f), -40f, -6f, rockB),
                (-16f, 34f, new Vector3(3.1f, 1.4f, 2.5f), 110f, 5f, rockA),
                (-11f, 36f, new Vector3(2.4f, 1.2f, 2.0f), 65f, -9f, riverPile),
                (-5f, 34f, new Vector3(2.9f, 1.6f, 2.3f), -15f, 7f, rockB),
                (2f, 35f, new Vector3(3.2f, 1.4f, 2.6f), 145f, -4f, rockA),
                (9f, 34f, new Vector3(2.6f, 1.5f, 2.2f), 30f, 6f, rockB),
                (15f, 36f, new Vector3(3.0f, 1.3f, 2.4f), -80f, -7f, rockA),
                (22f, 34f, new Vector3(2.7f, 1.6f, 2.3f), 95f, 5f, rockB),
                (29f, 35f, new Vector3(3.1f, 1.4f, 2.5f), -25f, -8f, rockA),
                (37f, 34f, new Vector3(2.6f, 1.5f, 2.1f), 55f, 6f, rockB),
                (-18f, 46f, new Vector3(2.8f, 1.2f, 2.2f), 15f, 4f, rockA),
                (10f, 48f, new Vector3(3.0f, 1.4f, 2.4f), -60f, -5f, rockB),
                (34f, 46f, new Vector3(2.7f, 1.3f, 2.2f), 120f, 7f, rockA),
            };
            for (int i = 0; i < northWall.Length; i++)
            {
                var r = northWall[i];
                PlaceRock(parent, "NorthRidge_Rock_" + i, r.p, r.x, r.z, r.y, r.tilt, r.s, true);
            }

            // 5. Dry Creek canyon outcrops (framing Spawn -> Approach -> Lookout)
            var creekRocks = new (float x, float z, Vector3 s, float y, float tilt, string p)[]
            {
                (-144f, -52f, new Vector3(2.0f, 1.1f, 1.8f), 15f, 6f, rockA),
                (-133f, -47f, new Vector3(2.2f, 1.2f, 1.9f), -35f, -5f, rockB),
                (-124f, -45f, new Vector3(1.8f, 1.0f, 1.7f), 80f, 8f, rockA),
                (-125f, -72f, new Vector3(2.3f, 1.1f, 1.9f), 40f, -6f, rockB),
                (-113f, -73f, new Vector3(2.0f, 1.2f, 1.7f), -65f, 7f, rockA),
                (-103f, -66f, new Vector3(1.5f, 1.2f, 1.5f), 120f, 0f, riverPile),
                (-96f, -24f, new Vector3(2.4f, 1.2f, 2.0f), 25f, -5f, rockA),
                (-85f, -18f, new Vector3(2.1f, 1.1f, 1.8f), -50f, 7f, rockB),
                (-77f, -16f, new Vector3(1.9f, 1.0f, 1.7f), 95f, -8f, rockA),
                (-88f, -54f, new Vector3(2.3f, 1.2f, 2.0f), 10f, 6f, rockB),
                (-76f, -56f, new Vector3(2.0f, 1.1f, 1.8f), 70f, -4f, rockA),
                (-66f, -48f, new Vector3(1.5f, 1.2f, 1.5f), -20f, 0f, riverPile),
                (-66f, -9f, new Vector3(2.0f, 1.1f, 1.8f), 15f, 5f, rockA),
                (-63f, 2f, new Vector3(1.8f, 1.0f, 1.6f), -85f, -6f, rockB),
                (-34f, -25f, new Vector3(2.1f, 1.1f, 1.8f), 55f, 7f, rockA),
                (-27f, -36f, new Vector3(2.2f, 1.2f, 1.9f), -15f, -5f, rockB),
                (-151f, -51f, new Vector3(1.2f, 1.1f, 1.2f), 25f, 0f, riverPile),
                (-123f, -38f, new Vector3(1.1f, 1.0f, 1.1f), 110f, 0f, riverPile),
                (-98f, -62f, new Vector3(1.3f, 1.1f, 1.3f), -45f, 0f, riverPile),
                (-72f, 5f, new Vector3(1.2f, 1.0f, 1.2f), 15f, 0f, riverPile),
                (-51f, -17f, new Vector3(1.1f, 1.0f, 1.1f), 75f, 0f, riverPile),
            };
            for (int i = 0; i < creekRocks.Length; i++)
            {
                var r = creekRocks[i];
                PlaceRock(parent, "Canyon_Rock_" + i, r.p, r.x, r.z, r.y, r.tilt, r.s, true);
            }

            // 6. Natural rock screens replacing Counterattack_SpawnScreen & Extraction_SpawnScreen
            // Counterattack screen (x=69.5..74.5, z=-8.5) must block Tower B (70, 13.35, 10) -> (72, 1.68, -13).
            var eastScreens = new (float x, float z, Vector3 s, float y, float tilt, string p)[]
            {
                (70.0f, -7.8f, new Vector3(2.8f, 2.8f, 2.4f), 25f, 4f, rockA),
                (72.0f, -8.2f, new Vector3(3.1f, 3.2f, 2.6f), -35f, -3f, rockA),
                (74.2f, -8.8f, new Vector3(2.8f, 2.7f, 2.4f), 75f, 4f, rockA),
                (72.0f, -6.2f, new Vector3(2.5f, 2.3f, 2.2f), -10f, -5f, rockA),
                (88.5f, -20f, new Vector3(2.6f, 2.1f, 2.2f), 15f, 5f, rockA),
                (92f, -23.5f, new Vector3(2.5f, 2.0f, 2.1f), 105f, -6f, rockA),
                (87.5f, -25.5f, new Vector3(2.1f, 1.8f, 1.9f), -55f, 5f, rockA),
                (94f, -19.5f, new Vector3(2.4f, 1.9f, 2.0f), 45f, -4f, rockA),
            };
            for (int i = 0; i < eastScreens.Length; i++)
            {
                var r = eastScreens[i];
                PlaceRock(parent, "Screen_Rock_" + i, r.p, r.x, r.z, r.y, r.tilt, r.s, true);
            }

            // 7. Ambient boulders along midground slopes
            foreach (Vector2 p in new[] { new Vector2(-20f,28f), new Vector2(-4f,-10f), new Vector2(14f,31f),
                         new Vector2(37f,-16f), new Vector2(51f,29f), new Vector2(79f,7f),
                         new Vector2(93f,-59f), new Vector2(119f,-24f) })
                Place(parent, "RockCluster", riverPile, p.x, p.y, p.x * 11f, true, 1.15f);

            // 7b. Upper-crest rock crags breaking smooth ridge domes (collider-free silhouette dressing)
            var crestRocks = new (string name, float x, float z, Vector3 s, float y, float tilt)[]
            {
                ("NorthCrest_Rock_0", -32f, 44f, new Vector3(3.4f, 1.9f, 2.8f), 15f, 6f),
                ("NorthCrest_Rock_1", -20f, 48f, new Vector3(3.8f, 2.3f, 3.0f), -42f, -5f),
                ("NorthCrest_Rock_2", -8f, 46f, new Vector3(3.3f, 2.0f, 2.7f), 78f, 7f),
                ("NorthCrest_Rock_3", 2f, 50f, new Vector3(4.1f, 2.6f, 3.2f), 120f, -6f),
                ("NorthCrest_Rock_4", 14f, 47f, new Vector3(3.6f, 2.1f, 2.9f), -18f, 5f),
                ("NorthCrest_Rock_5", 24f, 51f, new Vector3(4.2f, 2.5f, 3.1f), 55f, -7f),
                ("NorthCrest_Rock_6", 34f, 45f, new Vector3(3.5f, 2.2f, 2.8f), 140f, 6f),
                ("NorthCrest_Rock_7", 42f, 43f, new Vector3(3.2f, 1.8f, 2.6f), -65f, -4f),
                ("EastCrest_Rock_0", 113f, 31f, new Vector3(3.6f, 2.2f, 3.0f), 22f, 5f),
                ("EastCrest_Rock_1", 119f, 25f, new Vector3(3.9f, 2.4f, 3.1f), -48f, -6f),
                ("EastCrest_Rock_2", 117f, 10f, new Vector3(3.4f, 2.0f, 2.8f), 95f, 6f),
                ("EastCrest_Rock_3", 124f, 15f, new Vector3(3.7f, 2.3f, 2.9f), 15f, -5f),
            };
            for (int i = 0; i < crestRocks.Length; i++)
            {
                var cr = crestRocks[i];
                GameObject rock = Place(parent, cr.name, rockA, cr.x, cr.z, cr.y, false, 1f);
                rock.transform.localScale = Vector3.Scale(rock.transform.localScale, cr.s);
                rock.transform.SetPositionAndRotation(OnGround(new Vector3(cr.x, 0f, cr.z), -0.35f),
                    Quaternion.Euler(cr.tilt, cr.y, cr.tilt * 0.5f));
                ApplyStylizedRockMaterial(rock, i % 3);
            }

            // 7c. Sparse stylized desert cacti along outer creek foothills & slopes (unified arid olive-sage palette)
            string cactusA = military + "Decorations/Cactus_001.prefab";
            string cactusB = military + "Decorations/Cactus_002.prefab";
            Vector2[] cactusSpots = {
                new Vector2(-153f, -58f), new Vector2(-136f, -76f), new Vector2(-119f, -44f),
                new Vector2(-101f, -60f), new Vector2(-92f, -24f), new Vector2(-74f, -48f),
                new Vector2(-62f, -15f), new Vector2(-34f, -29f), new Vector2(-12f, -24f),
                new Vector2(18f, -22f), new Vector2(44f, -29f), new Vector2(81f, 32f),
                new Vector2(101f, -56f), new Vector2(131f, -31f)
            };
            for (int i = 0; i < cactusSpots.Length; i++)
            {
                Vector2 cp = cactusSpots[i];
                float scale = 0.85f + (i % 4) * 0.12f;
                GameObject cactus = Place(parent, "DesertCactus_" + i, i % 2 == 0 ? cactusA : cactusB, cp.x, cp.y, i * 63f, false, scale);
                ApplyStylizedFoliageMaterial(cactus, "sage");
            }

            // 7d. Rich arid scree & scrub clusters framing approach, ambush & extraction corridors (collider-free)
            Vector2[] clusterSpots = {
                new Vector2(-135f, -57f), new Vector2(-116f, -62f), new Vector2(-100f, -37f),
                new Vector2(-84f, -44f),  new Vector2(-64f, -18f),  new Vector2(-56f, -14f),
                new Vector2(-36f, -11f),  new Vector2(-18f, -6f),   new Vector2(6f, -9f),
                new Vector2(36f, -11f),   new Vector2(68f, -26f),   new Vector2(94f, -29f),
                new Vector2(114f, -37f)
            };
            for (int i = 0; i < clusterSpots.Length; i++)
                PlaceDesertCluster(parent, i, clusterSpots[i].x, clusterSpots[i].y, genericRock, riverPile, deadShrub, grass03, grass08);

            // Wooden supply pallets near Insertion and Bunker for lived-in tactical storytelling (collider-free)
            Material palletWood = StylizedFlatMaterial("WeatheredWood", new Color(0.38f, 0.27f, 0.19f), 0.08f);
            DecorativeBox(parent, "Insertion_Pallet", new Vector3(-155.5f, GroundHeight(-155.5f, -79f) + 0.08f, -79f),
                Quaternion.Euler(0f, 18f, 0f), new Vector3(1.6f, 0.14f, 1.2f), palletWood);
            DecorativeBox(parent, "Bunker_Pallet", new Vector3(58.8f, GroundHeight(58.8f, -7.8f) + 0.08f, -7.8f),
                Quaternion.Euler(0f, -14f, 0f), new Vector3(1.5f, 0.14f, 1.15f), palletWood);

            // 8. East roadblock & rockslide (natural road termination at x=96..112; avoid neon Barrier_004!)
            Place(parent, "Roadblock_Hedgehog_A", military + "Decorations/Hedgehog_001.prefab", 97f, 17f, 15f, true);
            Place(parent, "Roadblock_Hedgehog_B", military + "Decorations/Hedgehog_001.prefab", 100f, 21f, -35f, true);
            Place(parent, "Roadblock_Hedgehog_C", military + "Decorations/Hedgehog_001.prefab", 103f, 18.5f, 52f, true);
            Place(parent, "Roadblock_Barrier_A", military + "Decorations/Barrier_006.prefab", 104.5f, 21.5f, 82f, true);
            Place(parent, "Roadblock_Barrier_B", military + "Decorations/Barrier_008.prefab", 106.5f, 19f, 102f, true);
            Place(parent, "Roadblock_Barrel_A", military + "Decorations/Barrel_005.prefab", 101.5f, 23f, 12f, true);
            Place(parent, "Roadblock_Barrel_B", military + "Decorations/Barrel_005.prefab", 103f, 23.8f, 66f, true);
            Place(parent, "Roadblock_Tires", military + "Decorations/Tires_001.prefab", 99f, 23.5f, 30f, false);
            PlaceRock(parent, "Roadblock_Rock_A", rockA, 111f, 24.5f, 20f, 6f, new Vector3(2.8f, 1.4f, 2.4f), true);
            PlaceRock(parent, "Roadblock_Rock_B", rockB, 113f, 20f, -45f, -5f, new Vector3(2.5f, 1.3f, 2.2f), true);
            PlaceRock(parent, "Roadblock_Rock_C", rockA, 115f, 28f, 100f, 7f, new Vector3(3.0f, 1.6f, 2.5f), true);

            // 9. Dead pines (only grounded PT_Pine_Tree_03_dead, NEVER dead_cut whose pivot floats!)
            Vector2[] treeSpots =
            {
                new Vector2(-166f,-62f), new Vector2(-139f,-83f), new Vector2(-115f,-73f),
                new Vector2(-89f,-18f), new Vector2(-76f,-27f), new Vector2(-68f,-11f),
                new Vector2(-53f,25f), new Vector2(-35f,34f), new Vector2(-22f,-26f),
                new Vector2(7f,-24f), new Vector2(28f,-26f), new Vector2(52f,-34f),
                new Vector2(75f,38f), new Vector2(88f,-35f), new Vector2(107f,-17f),
                new Vector2(119f,-67f), new Vector2(-128f,-44f), new Vector2(-104f,-75f),
                new Vector2(-25f,44f), new Vector2(-4f,52f), new Vector2(22f,54f),
                new Vector2(44f,47f), new Vector2(65f,32f), new Vector2(96f,34f),
                new Vector2(118f,10f), new Vector2(130f,-22f), new Vector2(98f,-63f),
            };
            for (int i = 0; i < treeSpots.Length; i++)
            {
                Vector2 p = treeSpots[i];
                string tPath = nature + "Trees/PT_Pine_Tree_03_dead.prefab";
                float s = 0.85f + (i % 5) * 0.1f;
                GameObject tree = Place(parent, "DeadPine_" + i, tPath, p.x, p.y, p.x * 17f, false, s);
                ApplyStylizedFoliageMaterial(tree, "wood");
                tree.transform.position += Vector3.down * 0.35f;
                CapsuleCollider trunk = tree.AddComponent<CapsuleCollider>();
                trunk.center = new Vector3(0f, 2.4f, 0f);
                trunk.radius = 0.28f;
                trunk.height = 4.8f;
            }

            // 10. Ground clutter: dead shrubs, dry desert grass, logs & stumps (non-blocking)
            Vector2[] shrubSpots =
            {
                new Vector2(-148f,-60f), new Vector2(-132f,-58f), new Vector2(-118f,-66f),
                new Vector2(-106f,-41f), new Vector2(-86f,-28f), new Vector2(-78f,-45f),
                new Vector2(-62f,-24f), new Vector2(-38f,-23f), new Vector2(-19f,-18f),
                new Vector2(13f,-15f), new Vector2(35f,-15f), new Vector2(54f,-24f),
                new Vector2(70f,-25f), new Vector2(92f,-42f), new Vector2(106f,-47f),
                new Vector2(126f,-36f),
            };
            for (int i = 0; i < shrubSpots.Length; i++)
            {
                Vector2 p = shrubSpots[i];
                bool isDeadShrub = (i % 3 == 0);
                string sPath = isDeadShrub ? deadShrub : (i % 3 == 1 ? grass03 : grass08);
                GameObject fol = Place(parent, "DryFoliage_" + i, sPath, p.x, p.y, i * 47f, false, 0.9f + (i % 3) * 0.2f);
                ApplyStylizedFoliageMaterial(fol, isDeadShrub ? "wood" : "grass");
            }
            ApplyStylizedFoliageMaterial(Place(parent, "Creek_Logs", logs, -104f, -35f, -30f, false), "wood");
            ApplyStylizedFoliageMaterial(Place(parent, "Creek_Stump", stump, -69f, -20f, 18f, false), "wood");
            ApplyStylizedFoliageMaterial(Place(parent, "East_Stump", stump, 98f, -49f, 40f, false), "wood");

            // 11. Military cover dressing around key landmarks (keeping parapet sightline clear!)
            DressCoverProps(parent, military);
        }

        private static void BuildHorizonMountains(Transform parent)
        {
            // Three concentric 2-tier faceted low-poly mountain ranges harmonized with warm desert dawn.
            Material nearMat = StylizedFlatMaterial("DistantMountain_Near", new Color(0.48f, 0.34f, 0.34f), 0.04f);
            Material midMat = StylizedFlatMaterial("DistantMountain_Inner", new Color(0.36f, 0.28f, 0.36f), 0.04f);
            Material farMat = StylizedFlatMaterial("DistantMountain_Outer", new Color(0.26f, 0.24f, 0.35f), 0.03f);

            GameObject group = new GameObject("Horizon_Mountains");
            group.transform.SetParent(parent, false);

            Vector2 center = new Vector2(-15f, 10f);
            BuildRidgeRing(group.transform, "Horizon_RidgeNear", center, 195f, 16f, 12f, 26f, 0.7f, nearMat, 84);
            BuildRidgeRing(group.transform, "Horizon_RidgeInner", center, 255f, 24f, 26f, 50f, 1.9f, midMat, 84);
            BuildRidgeRing(group.transform, "Horizon_RidgeOuter", center, 325f, 32f, 44f, 78f, 3.2f, farMat, 96);
        }

        private static void BuildStylizedSkyClouds(Transform parent)
        {
            // 16 faceted low-poly 3D cloud clusters drifting gently across the stylized graphic sky (fog-exempt).
            Mesh cloudMesh = SaveMesh(BuildFacetedCloudClusterMesh(), "L01_SkyCloudMesh");
            Shader cloudShader = Shader.Find("MobileTacticalFPS/StylizedCloud");
            string cloudMatPath = MaterialFolder + "/L01_SkyCloud.mat";
            Material cloudMat = AssetDatabase.LoadAssetAtPath<Material>(cloudMatPath);
            if (cloudShader)
            {
                if (!cloudMat)
                {
                    cloudMat = new Material(cloudShader) { name = "L01_SkyCloud" };
                    AssetDatabase.CreateAsset(cloudMat, cloudMatPath);
                }
                else if (cloudMat.shader != cloudShader)
                {
                    cloudMat.shader = cloudShader;
                }
                cloudMat.SetColor("_TopColor", new Color(0.98f, 0.80f, 0.66f, 1f));
                cloudMat.SetColor("_BottomColor", new Color(0.68f, 0.46f, 0.48f, 1f));
                EditorUtility.SetDirty(cloudMat);
            }
            else
            {
                cloudMat = UnlitColorMaterial("SkyCloud", new Color(0.95f, 0.74f, 0.60f, 1f));
            }
            GameObject root = new GameObject("Stylized_SkyClouds");
            root.transform.SetParent(parent, false);
            root.AddComponent<MobileTacticalFPS.VFX.SlowCloudDrift>();

            Vector2 center = new Vector2(-15f, 10f);
            const int count = 16;
            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)count) * Mathf.PI * 2f + 0.19f * (i % 3);
                float radius = 155f + (i % 4) * 38f;
                float y = 78f + (i % 3) * 16f;
                Vector3 pos = new Vector3(center.x + Mathf.Cos(a) * radius, y, center.y + Mathf.Sin(a) * radius);
                GameObject c = new GameObject($"SkyCloud_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                c.transform.SetParent(root.transform, false);
                c.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, a * Mathf.Rad2Deg + 90f, 0f));
                float sx = 1.15f + (i % 3) * 0.45f;
                float sy = 0.75f + (i % 2) * 0.25f;
                float sz = 0.90f + ((i + 1) % 3) * 0.22f;
                c.transform.localScale = new Vector3(sx, sy, sz);
                c.GetComponent<MeshFilter>().sharedMesh = cloudMesh;
                MeshRenderer mr = c.GetComponent<MeshRenderer>();
                mr.sharedMaterial = cloudMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }

        private static Mesh BuildFacetedCloudClusterMesh()
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();

            void AddPuff(Vector3 offset, Vector3 scale)
            {
                // Low-poly 8-segment octa-sphere with flat-shaded unshared facets.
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
                    Vector3 m0 = mid[i];
                    Vector3 m1 = mid[(i + 1) % segs];
                    AddTri(m0, top, m1);
                    AddTri(m0, m1, bot);
                }
            }

            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int s = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(n); norms.Add(n); norms.Add(n);
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            }

            AddPuff(new Vector3(0f, 1.5f, 0f), new Vector3(13f, 6.2f, 8.2f));
            AddPuff(new Vector3(-11f, -0.5f, 1.5f), new Vector3(9.5f, 4.4f, 6.8f));
            AddPuff(new Vector3(11.5f, -0.2f, -1.0f), new Vector3(10.2f, 4.8f, 7.0f));
            AddPuff(new Vector3(4.5f, 3.2f, 2.2f), new Vector3(7.4f, 5.2f, 6.0f));

            Mesh mesh = new Mesh { name = "L01_SkyCloudMesh" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildRidgeRing(Transform parent, string name, Vector2 center,
            float baseRadius, float radiusVar, float minHeight, float maxHeight, float phase,
            Material mat, int segments)
        {
            // 2-tier 3D faceted mountain skirt (base -> mid-slope -> jagged peak crest) facing inward.
            int ringPoints = segments + 1;
            Vector3[] baseRing = new Vector3[ringPoints];
            Vector3[] midRing = new Vector3[ringPoints];
            Vector3[] crestRing = new Vector3[ringPoints];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float a = u * Mathf.PI * 2f;
                float radialWobble = Mathf.Sin(a * 3f + phase) * 0.45f
                                   + Mathf.Sin(a * 7f - phase * 1.4f) * 0.30f
                                   + Mathf.Cos(a * 11f + phase * 0.7f) * 0.25f;
                float rBase = baseRadius + radialWobble * radiusVar;

                // Blend sharp ridged mountain peaks with broad mesa swells for crisp 3D silhouettes.
                float sharpPeak = 0.55f * (1f - Mathf.Abs(Mathf.Sin(a * 5f + phase * 0.8f)))
                                + 0.30f * (1f - Mathf.Abs(Mathf.Sin(a * 11f - phase * 1.3f)))
                                + 0.15f * (1f - Mathf.Abs(Mathf.Sin(a * 19f + phase * 2.1f)));
                float broadWave = 0.5f + 0.30f * Mathf.Sin(a * 3f + phase) + 0.20f * Mathf.Cos(a * 7f - phase * 0.6f);
                float hNorm = Mathf.Clamp01(Mathf.Lerp(broadWave, sharpPeak, 0.58f));
                float h = Mathf.Lerp(minHeight, maxHeight, hNorm);

                float midWobble = 0.5f + 0.5f * Mathf.Sin(a * 9f + phase * 1.5f);
                float cos = Mathf.Cos(a);
                float sin = Mathf.Sin(a);
                baseRing[i] = new Vector3(center.x + cos * (rBase - 24f), -14f, center.y + sin * (rBase - 24f));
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
                // Preserve inward-facing left-handed Unity winding on both lower and upper tiers.
                EmitFlatTri(baseRing[i], baseRing[i + 1], midRing[i], ref cursor, verts, norms, uvs, tris);
                EmitFlatTri(midRing[i], baseRing[i + 1], midRing[i + 1], ref cursor, verts, norms, uvs, tris);
                EmitFlatTri(midRing[i], midRing[i + 1], crestRing[i], ref cursor, verts, norms, uvs, tris);
                EmitFlatTri(crestRing[i], midRing[i + 1], crestRing[i + 1], ref cursor, verts, norms, uvs, tris);
            }

            Mesh mesh = new Mesh { name = "L01_" + name };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, "L01_" + name);

            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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

        private static void DressCoverProps(Transform parent, string military)
        {
            string b06 = military + "Decorations/Barrier_006.prefab";
            string b07 = military + "Decorations/Barrier_007.prefab";
            string b08 = military + "Decorations/Barrier_008.prefab";
            string box03 = military + "Decorations/Box_003.prefab";
            string box05 = military + "Decorations/Box_005.prefab";
            string barrel = military + "Decorations/Barrel_005.prefab";
            string tires = military + "Decorations/Tires_001.prefab";
            string mortar = military + "Decorations/Mortar_001.prefab";
            string hedgehog = military + "Decorations/Hedgehog_001.prefab";
            string mg04 = military + "Vehicles/Machine_gun_004.prefab";

            // Observation point dressing (keep >=1m clear of concrete walls & pilasters)
            Place(parent, "Lookout_Barrier", b06, -45.5f, -3.1f, 0f, false);
            Place(parent, "Lookout_ParapetCrate", box03, -49f, 8.2f, 6f, false, 0.72f);
            Place(parent, "Lookout_Crate", box05, -51.5f, -3.1f, 14f, false);
            Place(parent, "Lookout_Tires", tires, -43.5f, 0.5f, 25f, false);

            // Ambush_SouthShelter & Ambush_DetonationParapet dressing
            // CRITICAL: Keep all decorative props SOUTH of z=6.1f and >=1m clear of pilasters!
            Place(parent, "Ambush_WallBarrier_A", b08, -9f, 4.95f, 0f, false);
            Place(parent, "Ambush_WallBarrier_B", b08, -2f, 4.95f, 0f, false);
            Place(parent, "Ambush_WallBarrier_C", b08, 6f, 4.95f, 0f, false);
            Place(parent, "Ambush_NorthTrim_A", b08, -8f, 8.85f, 180f, false, 0.9f);
            Place(parent, "Ambush_NorthTrim_B", b08, 3f, 8.85f, 180f, false, 0.9f);
            // Soften west end-cap of Ambush_SouthShelter seen from Lookout
            Place(parent, "Ambush_WestEnd_Barrier", b08, -15.8f, 6.2f, 90f, false);
            Place(parent, "Ambush_WestEnd_Tires", tires, -16.2f, 4.4f, 25f, false);
            Place(parent, "Ambush_Crate_A", box03, 15.5f, 5.05f, 10f, false, 0.85f);
            Place(parent, "Ambush_Crate_B", box05, 19.5f, 5.05f, -8f, false, 0.80f);
            Place(parent, "Ambush_Tires_A", tires, 28.5f, 5.0f, 18f, false, 0.85f);
            Place(parent, "Ambush_Barrel_A", barrel, 32.5f, 4.95f, 40f, false, 0.85f);
            Place(parent, "DetonationPost_Crate", box05, 29.8f, -5.2f, 20f, false);
            Place(parent, "DetonationPost_Barrel", barrel, 25f, -7.2f, -15f, false);

            // EastExit_Bunker outpost composition (roof lip + fortifications)
            GameObject bunkerRoof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bunkerRoof.name = "EastExit_Bunker_RoofLip";
            bunkerRoof.transform.SetParent(parent, false);
            float bGround = GroundHeight(62f, -2f);
            bunkerRoof.transform.SetPositionAndRotation(new Vector3(62f, bGround + 3.45f, -2f), Quaternion.Euler(0f, -20f, 0f));
            bunkerRoof.transform.localScale = new Vector3(9.0f, 0.45f, 6.0f);
            Material coverMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_Cover.mat");
            if (coverMat) bunkerRoof.GetComponent<MeshRenderer>().sharedMaterial = coverMat;
            GameObjectUtility.SetStaticEditorFlags(bunkerRoof, StaticEditorFlags.BatchingStatic);

            Place(parent, "Bunker_Barrier_A", b06, 55.5f, 0.8f, -20f, false);
            Place(parent, "Bunker_Barrier_B", b08, 68.2f, -4.5f, -20f, false);
            Place(parent, "Bunker_Crate", box05, 59.5f, -6.6f, 12f, false);
            Place(parent, "Bunker_Barrel", barrel, 57.6f, -6.4f, 35f, false);
            Place(parent, "Bunker_Mortar", mortar, 54.5f, -5.8f, 145f, false);
            Place(parent, "Bunker_Hedgehog", hedgehog, 56f, 2.8f, -15f, true);
            // Rooftop MG mounted cleanly atop EastExit_Bunker roof (collider-free, keeps firing slit clear)
            Quaternion bRot = Quaternion.Euler(0f, -20f, 0f);
            GameObject mgPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(mg04);
            if (mgPrefab)
            {
                GameObject mg = (GameObject)PrefabUtility.InstantiatePrefab(mgPrefab, parent);
                mg.name = "Bunker_RoofMG";
                foreach (Collider c in mg.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                Vector3 mgPos = new Vector3(62f, bGround + 3.68f, -2f) + bRot * new Vector3(-1.35f, 0f, -0.85f);
                mg.transform.SetPositionAndRotation(mgPos, Quaternion.Euler(0f, -60f, 0f));
                GameObjectUtility.SetStaticEditorFlags(mg, StaticEditorFlags.BatchingStatic);
            }

            // Extraction lane micro-cover & checkpoint gate dressing
            Place(parent, "EastCoverA_Sandbag", b07, 55.5f, -12.2f, -25f, false);
            Place(parent, "EastCoverB_Crate", box03, 71.2f, -16.2f, 22f, false);
            Place(parent, "ExtractCover_Barrel", barrel, 87.5f, -28.0f, 10f, false);
            Place(parent, "ExtractRelay_Tires", tires, 106.8f, -42.0f, -20f, false);
            Place(parent, "Gate_Hedgehog_L", hedgehog, 124f, -52.5f, 10f, true);
            Place(parent, "Gate_Hedgehog_R", hedgehog, 124f, -39.5f, -25f, true);
            Place(parent, "Gate_Barrel_L", barrel, 122.0f, -51.4f, 30f, false);
            Place(parent, "Gate_Crate_R", box05, 126.2f, -41.0f, 15f, false);
        }

        private static void BuildTowerPlinth(Transform tower, Transform parent, float x, float z, float size)
        {
            // Concrete foundation plinth grounds tower legs across uneven terrain without floating.
            float baseH = GroundHeight(x, z);
            float minH = Mathf.Min(
                Mathf.Min(GroundHeight(x - size * 0.5f, z - size * 0.5f), GroundHeight(x + size * 0.5f, z - size * 0.5f)),
                Mathf.Min(GroundHeight(x - size * 0.5f, z + size * 0.5f), GroundHeight(x + size * 0.5f, z + size * 0.5f)));
            float height = Mathf.Max(0.8f, (baseH - minH) + 0.65f);
            GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plinth.name = tower.name + "_Foundation";
            plinth.transform.SetParent(parent, false);
            plinth.transform.position = new Vector3(x, baseH - height * 0.5f + 0.05f, z);
            plinth.transform.localScale = new Vector3(size, height, size);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_Cover.mat");
            if (mat) plinth.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(plinth, StaticEditorFlags.BatchingStatic);

            // Narrow leg-core collider lets bullets pass between open lattice struts above base.
            BoxCollider core = tower.gameObject.AddComponent<BoxCollider>();
            core.center = new Vector3(0f, 1.8f, 0f);
            core.size = new Vector3(2.8f, 3.6f, 2.8f);
        }

        private static GameObject Place(Transform parent, string name, string path, float x, float z, float yaw,
            bool solid = false, float uniformScale = 1f)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new InvalidOperationException("Missing Level 01 prop: " + path);
            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            obj.name = name;
            if (!Mathf.Approximately(uniformScale, 1f))
                obj.transform.localScale = Vector3.Scale(obj.transform.localScale, Vector3.one * uniformScale);
            // Keep props seated naturally without burying wheeled trailers, crates, or barrels.
            float sink = solid && !name.Contains("Tower") ? (name.Contains("Rock") ? -0.45f : -0.03f) : 0.01f;
            obj.transform.SetPositionAndRotation(OnGround(new Vector3(x, 0f, z), sink),
                Quaternion.Euler(0f, yaw, 0f));
            foreach (Collider collider in obj.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);
            if (name == "RockCluster")
                ApplyStylizedRockMaterial(obj, Mathf.Abs(Mathf.RoundToInt(x * 3f + z * 5f)) % 3);
            if (solid) FitBoxCollider(obj);
            GameObjectUtility.SetStaticEditorFlags(obj, StaticEditorFlags.BatchingStatic);
            return obj;
        }

        private static void BuildPropFoundation(Transform parent, string name, float x, float z, float yaw,
            float width, float depth, Material mat)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float centerH = GroundHeight(x, z);
            float minH = centerH;
            float hx = width * 0.5f, hz = depth * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 corner = rot * new Vector3(sx * hx, 0f, sz * hz);
                    minH = Mathf.Min(minH, GroundHeight(x + corner.x, z + corner.z));
                }
            float topY = centerH + 0.08f;
            float bottomY = minH - 0.85f;
            float height = Mathf.Max(0.4f, topY - bottomY);
            DecorativeBox(parent, name, new Vector3(x, bottomY + height * 0.5f, z), rot,
                new Vector3(width, height, depth), mat);
        }

        private static void SnapObjectBottomToGround(GameObject obj, float sinkOffset = -0.04f)
        {
            if (!obj) return;
            Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            float groundY = GroundHeight(bounds.center.x, bounds.center.z);
            float delta = (groundY + sinkOffset) - bounds.min.y;
            obj.transform.position += Vector3.up * delta;
        }

        private static void ApplyStylizedRockMaterial(GameObject obj, int variant = 0)
        {
            Material rockMat = (variant % 3) switch
            {
                1 => StylizedFlatMaterial("StylizedRockWarm", new Color(0.62f, 0.44f, 0.31f), 0.08f),
                2 => StylizedFlatMaterial("StylizedRockDark", new Color(0.42f, 0.33f, 0.29f), 0.08f),
                _ => StylizedFlatMaterial("StylizedRock", new Color(0.54f, 0.39f, 0.30f), 0.08f),
            };
            foreach (MeshRenderer mr in obj.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = rockMat;
                mr.sharedMaterials = mats;
            }
        }

        private static void ApplyStylizedFoliageMaterial(GameObject obj, string kind)
        {
            if (!obj) return;
            Material mat = kind switch
            {
                "sage" => StylizedFlatMaterial("StylizedDesertSage", new Color(0.40f, 0.41f, 0.26f), 0.08f),
                "grass" => StylizedFlatMaterial("StylizedDryGrass", new Color(0.64f, 0.52f, 0.30f), 0.06f),
                _ => StylizedFlatMaterial("StylizedDeadWood", new Color(0.38f, 0.29f, 0.21f), 0.06f),
            };
            foreach (MeshRenderer mr in obj.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                mr.sharedMaterials = mats;
            }
        }

        private static void PlaceDesertCluster(Transform parent, int idx, float x, float z,
            string rockPath, string pilePath, string deadShrubPath, string grassA, string grassB)
        {
            float baseYaw = idx * 47f;
            GameObject main = Place(parent, $"DesertCluster_{idx}_Main", rockPath, x, z, baseYaw, false, 0.72f + (idx % 3) * 0.14f);
            main.transform.position += Vector3.down * 0.24f;
            ApplyStylizedRockMaterial(main, idx % 3);

            GameObject subA = Place(parent, $"DesertCluster_{idx}_ScreeA", pilePath, x + 1.45f, z - 0.85f, baseYaw + 65f, false, 0.42f);
            subA.transform.position += Vector3.down * 0.12f;
            ApplyStylizedRockMaterial(subA, (idx + 1) % 3);

            GameObject subB = Place(parent, $"DesertCluster_{idx}_ScreeB", rockPath, x - 1.35f, z + 0.95f, baseYaw - 42f, false, 0.36f);
            subB.transform.position += Vector3.down * 0.16f;
            ApplyStylizedRockMaterial(subB, (idx + 2) % 3);

            GameObject tuftA = Place(parent, $"DesertCluster_{idx}_TuftA", idx % 2 == 0 ? grassA : grassB,
                x + 0.95f, z + 1.15f, baseYaw + 20f, false, 0.85f);
            ApplyStylizedFoliageMaterial(tuftA, "grass");

            GameObject tuftB = Place(parent, $"DesertCluster_{idx}_TuftB", idx % 3 == 0 ? deadShrubPath : grassB,
                x - 1.05f, z - 1.05f, baseYaw - 55f, false, 0.78f);
            ApplyStylizedFoliageMaterial(tuftB, idx % 3 == 0 ? "wood" : "grass");
        }

        private static GameObject PlaceRock(Transform parent, string name, string path, float x, float z,
            float yaw, float tiltDeg, Vector3 nonUniformScale, bool solid = true)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new InvalidOperationException("Missing Level 01 rock: " + path);
            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            obj.name = name;
            obj.transform.localScale = Vector3.Scale(obj.transform.localScale, nonUniformScale);
            obj.transform.SetPositionAndRotation(OnGround(new Vector3(x, 0f, z), -0.55f),
                Quaternion.Euler(tiltDeg, yaw, tiltDeg * 0.6f));
            // Seat deeply on steep slopes by checking lowest terrain height across the rock footprint
            Renderer r = obj.GetComponentInChildren<Renderer>();
            if (r)
            {
                Bounds b = r.bounds;
                float minGround = Mathf.Min(
                    Mathf.Min(GroundHeight(b.min.x, b.min.z), GroundHeight(b.max.x, b.min.z)),
                    Mathf.Min(GroundHeight(b.min.x, b.max.z), GroundHeight(b.max.x, b.max.z)));
                float desiredBottom = minGround - 0.65f;
                if (b.min.y > desiredBottom)
                    obj.transform.position -= Vector3.up * (b.min.y - desiredBottom);
            }
            foreach (Collider collider in obj.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);
            ApplyStylizedRockMaterial(obj, Mathf.Abs(Mathf.RoundToInt(x * 3f + z * 5f)) % 3);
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
            var binder = go.AddComponent<MobileTacticalFPS.Audio.AudioVolumeBinder>();
            binder.Configure(0.18f, false);
            go.AddComponent<MobileTacticalFPS.Audio.DryWindGustModulator>();

            GameObject dust = new GameObject("PreDawn_DustMotes");
            dust.transform.SetParent(parent, false);
            dust.AddComponent<MobileTacticalFPS.VFX.PreDawnDustMotes>();
        }

        private static void ConfigureLighting(Transform parent)
        {
            // Warm arid stylized desert dawn: golden-peach sun balanced by warm dusty-umber shadows (ZERO icy snow tint!).
            Light sun = GameObject.Find("Directional Light")?.GetComponent<Light>();
            if (sun)
            {
                sun.transform.rotation = Quaternion.Euler(16f, 206f, 0f);
                sun.color = new Color(1.0f, 0.78f, 0.52f);
                sun.intensity = 1.45f;
                sun.shadows = LightShadows.Soft;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.40f, 0.32f, 0.34f);
            RenderSettings.fogStartDistance = 44f;
            RenderSettings.fogEndDistance = 165f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.44f, 0.38f, 0.48f);
            RenderSettings.ambientEquatorColor = new Color(0.54f, 0.40f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.22f, 0.20f);

            Shader skyShader = Shader.Find("MobileTacticalFPS/DesertSkybox");
            if (skyShader)
            {
                string skyPath = MaterialFolder + "/L01_DawnSkybox.mat";
                Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
                if (!skyMat)
                {
                    skyMat = new Material(skyShader) { name = "L01_DawnSkybox" };
                    AssetDatabase.CreateAsset(skyMat, skyPath);
                }
                skyMat.SetColor("_ZenithColor", new Color(0.12f, 0.14f, 0.30f, 1f));
                skyMat.SetColor("_HorizonColor", new Color(0.86f, 0.56f, 0.38f, 1f));
                skyMat.SetColor("_GroundColor", new Color(0.40f, 0.28f, 0.26f, 1f));
                skyMat.SetColor("_SunColor", new Color(1.0f, 0.86f, 0.56f, 1f));
                skyMat.SetColor("_CloudColor", new Color(0.94f, 0.72f, 0.58f, 1f));
                if (sun)
                {
                    Vector3 sunDir = -sun.transform.forward;
                    skyMat.SetVector("_SunDirection", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                }
                skyMat.SetFloat("_SunSize", 0.0024f);
                skyMat.SetFloat("_SunGlow", 0.85f);
                skyMat.SetFloat("_Exposure", 0.92f);
                skyMat.SetFloat("_CloudCover", 0.44f);
                skyMat.SetFloat("_CloudOpacity", 0.55f);
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            // Global Post-Processing Volume for ACES tonemapping + warm desert dawn contrast.
            string profilePath = MaterialFolder + "/L01_PostProcessProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(profilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            if (!profile.TryGet(out UnityEngine.Rendering.Universal.Tonemapping tonemapping))
                tonemapping = profile.Add<UnityEngine.Rendering.Universal.Tonemapping>(true);
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = UnityEngine.Rendering.Universal.TonemappingMode.ACES;
            if (!profile.TryGet(out UnityEngine.Rendering.Universal.Bloom bloom))
                bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.intensity.overrideState = true; bloom.intensity.value = 0.34f;
            bloom.threshold.overrideState = true; bloom.threshold.value = 1.0f;
            if (!profile.TryGet(out UnityEngine.Rendering.Universal.Vignette vignette))
                vignette = profile.Add<UnityEngine.Rendering.Universal.Vignette>(true);
            vignette.intensity.overrideState = true; vignette.intensity.value = 0.20f;
            vignette.smoothness.overrideState = true; vignette.smoothness.value = 0.42f;
            if (!profile.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments colorAdj))
                colorAdj = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            colorAdj.postExposure.overrideState = true; colorAdj.postExposure.value = 0.12f;
            colorAdj.contrast.overrideState = true; colorAdj.contrast.value = 13f;
            colorAdj.saturation.overrideState = true; colorAdj.saturation.value = 12f;
            EditorUtility.SetDirty(profile);

            GameObject volGo = new GameObject("Level01_PostProcessVolume", typeof(UnityEngine.Rendering.Volume));
            volGo.transform.SetParent(parent, false);
            var volume = volGo.GetComponent<UnityEngine.Rendering.Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        private static void BuildCampLanterns(Transform parent)
        {
            GameObject group = new GameObject("Camp_Lanterns");
            group.transform.SetParent(parent, false);
            Material bulbMat = UnlitColorMaterial("LanternBulb", new Color(2.5f, 1.6f, 0.7f, 1f));
            var warmAmber = new Color(1f, 0.72f, 0.38f);
            AddCampLantern(group.transform, "Lantern_Insertion", -158f, -79f, 2.2f, 11f, 3.6f, warmAmber, bulbMat);
            AddCampLantern(group.transform, "Lantern_Approach", -97.5f, -39.0f, 2.2f, 9f, 2.4f, warmAmber, bulbMat);
            AddCampLantern(group.transform, "Lantern_TowerA", -54f, -0.5f, 2.6f, 10f, 2.8f, warmAmber, bulbMat);
            AddCampLantern(group.transform, "Lantern_CoverPost", 24.2f, -6.4f, 2.2f, 9f, 2.2f, warmAmber, bulbMat);
            AddCampLantern(group.transform, "Lantern_EastGen", 80f, -9f, 2.3f, 12f, 3.8f, warmAmber, bulbMat);
            AddCampLantern(group.transform, "Lantern_Extraction", 131f, -51f, 2.8f, 14f, 4.6f, new Color(0.95f, 0.85f, 0.55f), bulbMat);
        }

        private static void AddCampLantern(Transform parent, string name, float x, float z, float heightOffset,
            float range, float intensity, Color color, Material bulbMat)
        {
            float groundY = GroundHeight(x, z);
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, groundY + heightOffset, z);

            Material poleMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_DarkSteel.mat");

            // Grounded physical dark-steel pole so camp lamps never read as floating objective orbs
            float poleHeight = heightOffset + 0.15f;
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.name = name + "_Pole";
            pole.transform.SetParent(go.transform, false);
            pole.transform.localPosition = new Vector3(0f, -poleHeight * 0.5f + 0.04f, 0f);
            pole.transform.localScale = new Vector3(0.14f, poleHeight * 0.5f, 0.14f);
            if (poleMat) pole.GetComponent<MeshRenderer>().sharedMaterial = poleMat;
            GameObjectUtility.SetStaticEditorFlags(pole, StaticEditorFlags.BatchingStatic);

            // Protective metal lamp hood cap
            GameObject hood = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(hood.GetComponent<Collider>());
            hood.name = name + "_Hood";
            hood.transform.SetParent(go.transform, false);
            hood.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            hood.transform.localScale = new Vector3(0.34f, 0.10f, 0.34f);
            if (poleMat) hood.GetComponent<MeshRenderer>().sharedMaterial = poleMat;
            GameObjectUtility.SetStaticEditorFlags(hood, StaticEditorFlags.BatchingStatic);

            // Tiny recessed bulb tucked cleanly beneath the hood
            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(bulb.GetComponent<Collider>());
            bulb.name = name + "_Bulb";
            bulb.transform.SetParent(go.transform, false);
            bulb.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            bulb.transform.localScale = Vector3.one * 0.11f;
            MeshRenderer mr = bulb.GetComponent<MeshRenderer>();
            mr.sharedMaterial = bulbMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
        }

        private static Material UnlitColorMaterial(string name, Color baseColor)
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/_Game/Materials", "Level01");
            string path = MaterialFolder + "/L01_" + name + ".mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) throw new InvalidOperationException("URP/Unlit shader is missing.");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = "L01_" + name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }
            material.SetColor("_BaseColor", baseColor);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void BuildTowerSearchlight(Transform tower, Transform parent, string key,
            float range, float spotAngle, float innerAngle, float intensity,
            float traverseSpeed, float endDwell, float startPhase, Vector2[] scanXZ)
        {
            GameObject pivot = new GameObject("Tower_SearchlightPivot_" + key);
            pivot.transform.SetParent(tower, false);
            // Offset pivot clear above the Tower_003 roof so downward angles never self-shadow.
            pivot.transform.position = tower.position + Vector3.up * 13.35f;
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
            spot.color = new Color(1f, 0.94f, 0.80f);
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

            // Support mast connects tower roof (12.25m) to the raised searchlight pivot (13.35m).
            GameObject mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(mast.GetComponent<Collider>());
            mast.name = "Tower_SearchlightMast_" + key;
            mast.transform.SetParent(tower, false);
            mast.transform.position = tower.position + Vector3.up * 12.75f;
            mast.transform.localScale = new Vector3(0.22f, 0.65f, 0.22f);
            Material mastMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_Cover.mat");
            if (mastMat) mast.GetComponent<MeshRenderer>().sharedMaterial = mastMat;

            // Dark metal searchlight housing + emitter lens at tower top.
            GameObject housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(housing.GetComponent<Collider>());
            housing.name = "Tower_SearchlightHousing_" + key;
            housing.transform.SetParent(spot.transform, false);
            housing.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            housing.transform.localScale = new Vector3(0.75f, 0.62f, 0.72f);
            Material coverMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_Cover.mat");
            if (coverMat) housing.GetComponent<MeshRenderer>().sharedMaterial = coverMat;

            GameObject lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(lens.GetComponent<Collider>());
            lens.name = "Tower_SearchlightLens_" + key;
            lens.transform.SetParent(spot.transform, false);
            lens.transform.localPosition = new Vector3(0f, 0f, 0.34f);
            lens.transform.localScale = new Vector3(0.54f, 0.54f, 0.18f);
            MeshRenderer lensRenderer = lens.GetComponent<MeshRenderer>();
            lensRenderer.sharedMaterial = SearchlightLensMaterial();
            lensRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lensRenderer.receiveShadows = false;

            // Blinking red aviation warning beacon perched atop watchtower housing
            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.name = "Tower_AviationBeacon_" + key;
            beacon.transform.SetParent(spot.transform, false);
            beacon.transform.localPosition = new Vector3(0f, 0.42f, -0.05f);
            beacon.transform.localScale = Vector3.one * 0.22f;
            MeshRenderer beaconRenderer = beacon.GetComponent<MeshRenderer>();
            beaconRenderer.sharedMaterial = UnlitColorMaterial("TowerBeacon", new Color(2.4f, 0.18f, 0.12f, 1f));
            beaconRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beaconRenderer.receiveShadows = false;
            var beaconPulse = beacon.AddComponent<MobileTacticalFPS.VFX.BlinkingBeaconVisual>();
            beaconPulse.Configure(key == "B" ? 1.85f : 0f);

            TowerSearchlight sweep = pivot.AddComponent<TowerSearchlight>();
            sweep.Configure(spot, targets, traverseSpeed, endDwell, startPhase, beamRenderer);
            BuildWatchtowerSentry(tower, sweep, key);
            EditorUtility.SetDirty(pivot);
            EditorUtility.SetDirty(lightObject);
            EditorUtility.SetDirty(beam);
            EditorUtility.SetDirty(targetRoot);
        }

        private static void BuildWatchtowerSentry(Transform tower, TowerSearchlight searchlight, string key)
        {
            if (!tower) return;
            // Wooden balcony deck surface sits ~8.90m above tower base; walkway midpoint inside railing is ~1.70m.
            Vector3 localFace = key == "A" ? Vector3.right : Vector3.forward;
            Vector3 outwardDir = (tower.rotation * localFace).normalized;
            Vector3 worldPos = tower.position + Vector3.up * 8.90f + outwardDir * 1.70f;

            GameObject sentryGo = new GameObject("Tower_Sentry_" + key);
            sentryGo.transform.SetParent(tower, false);
            sentryGo.transform.position = worldPos;
            sentryGo.transform.rotation = Quaternion.LookRotation(outwardDir, Vector3.up);

            CapsuleCollider col = sentryGo.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.90f, 0f);
            col.radius = 0.34f;
            col.height = 1.80f;

            GameObject visual = new GameObject("VisualRoot");
            visual.transform.SetParent(sentryGo.transform, false);

            Material uniform = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Enemy_Uniform.mat");
            Material vest = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Enemy_Vest.mat");
            Material helmet = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Enemy_Helmet.mat");
            Material steel = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_DarkSteel.mat");

            AddSentryPart(visual.transform, "Leg_L", new Vector3(-0.12f, 0.42f, 0f), new Vector3(0.16f, 0.84f, 0.18f), uniform);
            AddSentryPart(visual.transform, "Leg_R", new Vector3(0.12f, 0.42f, 0f), new Vector3(0.16f, 0.84f, 0.18f), uniform);
            AddSentryPart(visual.transform, "Torso", new Vector3(0f, 1.08f, 0f), new Vector3(0.46f, 0.56f, 0.28f), uniform);
            AddSentryPart(visual.transform, "Vest", new Vector3(0f, 1.10f, 0f), new Vector3(0.50f, 0.42f, 0.32f), vest);
            AddSentryPart(visual.transform, "Shoulder_L", new Vector3(-0.30f, 1.28f, 0f), new Vector3(0.16f, 0.14f, 0.22f), vest);
            AddSentryPart(visual.transform, "Shoulder_R", new Vector3(0.30f, 1.28f, 0f), new Vector3(0.16f, 0.14f, 0.22f), vest);
            AddSentryPart(visual.transform, "Head", new Vector3(0f, 1.44f, 0f), new Vector3(0.24f, 0.24f, 0.24f), uniform);
            AddSentryPart(visual.transform, "Helmet", new Vector3(0f, 1.54f, -0.01f), new Vector3(0.31f, 0.18f, 0.32f), helmet);
            AddSentryPart(visual.transform, "HelmetBrim", new Vector3(0f, 1.50f, 0.13f), new Vector3(0.25f, 0.04f, 0.10f), helmet);
            AddSentryPart(visual.transform, "Rifle", new Vector3(0.22f, 1.16f, 0.36f), new Vector3(0.08f, 0.12f, 0.72f), steel);

            WatchtowerSentry sentry = sentryGo.AddComponent<WatchtowerSentry>();
            sentry.Configure(searchlight, visual.transform);
            EditorUtility.SetDirty(sentryGo);
        }

        private static void AddSentryPart(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (mat) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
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
            material.SetColor("_Color", new Color(0.98f, 0.93f, 0.78f, 0.40f));
            material.SetFloat("_Intensity", 1.65f);
            material.SetFloat("_EdgeSoftness", 1.45f);
            material.SetFloat("_DepthFade", 0.9f);
            material.SetFloat("_NearFade", 0.03f);
            material.SetFloat("_FarFade", 0.22f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material SearchlightLensMaterial()
        {
            return UnlitColorMaterial("SearchlightLens", new Color(2.4f, 2.1f, 1.5f, 1f));
        }

        private static Material HeadlightBeamMaterial()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/_Game/Materials", "Level01");
            string path = MaterialFolder + "/L01_HeadlightBeam.mat";
            Shader shader = Shader.Find("MobileTacticalFPS/SearchlightBeam");
            if (!shader) throw new InvalidOperationException("SearchlightBeam shader is missing.");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = "L01_HeadlightBeam" };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }
            material.SetColor("_Color", new Color(1f, 0.93f, 0.78f, 0.22f));
            material.SetFloat("_Intensity", 1.08f);
            material.SetFloat("_EdgeSoftness", 1.5f);
            material.SetFloat("_DepthFade", 0.7f);
            material.SetFloat("_NearFade", 0.04f);
            material.SetFloat("_FarFade", 0.30f);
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

        private static void Block(Transform parent, string name, Vector3 centerXZAndOffsetY, Vector3 scale, Material material, float yaw = 0f)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            // Sample center + 4 rotated footprint corners so wide blocks on sloped terrain
            // NEVER float with a daylight gap underneath any edge.
            float cx = centerXZAndOffsetY.x, cz = centerXZAndOffsetY.z;
            float centerH = GroundHeight(cx, cz);
            float minH = centerH;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float hx = scale.x * 0.5f, hz = scale.z * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 corner = rot * new Vector3(sx * hx, 0f, sz * hz);
                    minH = Mathf.Min(minH, GroundHeight(cx + corner.x, cz + corner.z));
                }
            float desiredTop = centerH + scale.y - (name.Contains("Parapet") ? 0.15f : 0f);
            float bottom = minH - 0.8f;
            float actualHeight = Mathf.Max(scale.y, desiredTop - bottom);
            Vector3 worldCenter = new Vector3(cx, bottom + actualHeight * 0.5f, cz);
            go.transform.SetPositionAndRotation(worldCenter, rot);
            go.transform.localScale = new Vector3(scale.x, actualHeight, scale.z);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static void BuildLevel01V2Landmarks(Transform parent, Material cover, Material trim, Material steel)
        {
            GameObject group = new GameObject("L01_V2_Landmarks");
            group.transform.SetParent(parent, false);

            Material rockA = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_StylizedRock.mat")
                ?? StylizedFlatMaterial("StylizedRock", new Color(0.56f, 0.39f, 0.28f), 0.08f);
            Material rockWarm = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_StylizedRockWarm.mat")
                ?? StylizedFlatMaterial("StylizedRockWarm", new Color(0.66f, 0.45f, 0.31f), 0.08f);
            Material rockDark = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_StylizedRockDark.mat")
                ?? StylizedFlatMaterial("StylizedRockDark", new Color(0.42f, 0.31f, 0.26f), 0.08f);
            Material wood = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_WeatheredWood.mat")
                ?? StylizedFlatMaterial("WeatheredWood", new Color(0.38f, 0.27f, 0.19f), 0.08f);
            Material amber = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_GateAccent.mat")
                ?? StylizedFlatMaterial("GateAccent", new Color(0.95f, 0.68f, 0.16f), 0.22f);
            Material crimson = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_DangerCrimson.mat")
                ?? StylizedFlatMaterial("DangerCrimson", new Color(0.76f, 0.22f, 0.16f), 0.16f);
            Material bulb = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_LanternBulb.mat")
                ?? UnlitColorMaterial("LanternBulb", new Color(1f, 0.85f, 0.56f));
            Material beaconMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_TowerBeacon.mat")
                ?? UnlitColorMaterial("TowerBeacon", new Color(1f, 0.18f, 0.14f));
            Material tankMat = StylizedFlatMaterial("FuelTank_Olive", new Color(0.48f, 0.46f, 0.36f), 0.22f, 0.25f);
            Material charred = StylizedFlatMaterial("WreckCharred", new Color(0.20f, 0.18f, 0.17f), 0.14f, 0.45f);
            Material charredTrim = StylizedFlatMaterial("WreckDark", new Color(0.11f, 0.10f, 0.10f), 0.08f, 0.20f);
            Material wallMat = StylizedFlatMaterial("OutpostWall", new Color(0.72f, 0.67f, 0.57f), 0.10f);

            // ── ZONE 1: Canyon Infiltration Gorge (Spawn → Approach → Lookout) ──
            var z1Cliffs = new (int v, float x, float z, float yaw, Vector3 s, Material m)[]
            {
                (1, -152f, -50f,  28f, new Vector3(1.1f, 1.3f, 1.0f), rockWarm),
                (3, -134f, -40f, -15f, new Vector3(1.2f, 1.2f, 1.0f), rockA),
                (5, -120f, -82f, 145f, new Vector3(1.3f, 1.4f, 1.1f), rockDark),
                (2, -100f, -22f,  42f, new Vector3(1.2f, 1.3f, 1.1f), rockWarm),
                (4,  -85f, -68f, -62f, new Vector3(1.3f, 1.2f, 1.1f), rockA),
                (6,  -71f, -17f,  18f, new Vector3(1.0f, 1.1f, 0.9f), rockDark),
                (7,  -37f, -28f, -35f, new Vector3(1.2f, 1.2f, 1.0f), rockWarm),
            };
            for (int i = 0; i < z1Cliffs.Length; i++)
            {
                var c = z1Cliffs[i];
                StylizedLevelKit.PlaceStylizedCliff(group.transform, $"Zone1_Cliff_{i}", c.v,
                    c.x, c.z, c.yaw, c.s, 1.4f, GroundHeight, c.m, solid: false);
            }

            // Overhead military footbridge spanning the canyon trail (deck y=5.5m, piers completely outside walking corridor)
            StylizedLevelKit.BuildCanyonFootbridge(group.transform, "Canyon_OverheadFootbridge",
                -110f, -52f, 122f, 18f, 5.5f, GroundHeight, wood, steel, trim);

            // Burned civilian vehicle wreck clearly off-trail on the flat north shoulder of Dry Creek
            StylizedLevelKit.PlaceBurnedVehicleWreck(group.transform, "DryCreek_Wreck_01", 1,
                -124.5f, -58.2f, 44f, -2.5f, GroundHeight, charred, charredTrim);

            // Sandbag/concrete framing flanking Lookout (north sightline to (10,1.5,16) stays 100% open!)
            const string military = "Assets/ThirdParty/Military_Free/Prefabs/";
            Place(group.transform, "Lookout_V2_FlankL", military + "Decorations/Barrier_008.prefab", -51.5f, 3.5f, 82f, false);
            Place(group.transform, "Lookout_V2_FlankR", military + "Decorations/Barrier_008.prefab", -42.5f, 2.5f, -72f, false);

            // ── ZONE 2: Checkpoint-Gated Ambush Choke (Lookout → Killzone → Cover) ──
            // Both gantries keep full 9.6m+2.8m clear horizontal width and 6.4m vertical clearance for the convoy!
            StylizedLevelKit.BuildCheckpointGantry(group.transform, "CheckpointGantry_West",
                -42f, 46f, 0f, 12.6f, 6.4f, GroundHeight, trim, steel, amber, crimson, bulb);
            StylizedLevelKit.BuildCheckpointGantry(group.transform, "CheckpointGantry_East",
                54f, 18f, 90f, 9.6f, 6.4f, GroundHeight, trim, steel, amber, crimson, bulb);

            var z2Cliffs = new (int v, float x, float z, float yaw, Vector3 s, Material m)[]
            {
                (2, -30f, 45f,   8f, new Vector3(1.4f, 1.4f, 1.2f), rockDark),
                (5,  -6f, 49f, -12f, new Vector3(1.6f, 1.5f, 1.3f), rockA),
                (3,  22f, 50f,  22f, new Vector3(1.5f, 1.6f, 1.2f), rockWarm),
                (6,  49f, 45f, -18f, new Vector3(1.4f, 1.4f, 1.1f), rockDark),
            };
            for (int i = 0; i < z2Cliffs.Length; i++)
            {
                var c = z2Cliffs[i];
                StylizedLevelKit.PlaceStylizedCliff(group.transform, $"Zone2_Cliff_{i}", c.v,
                    c.x, c.z, c.yaw, c.s, 1.8f, GroundHeight, c.m, solid: false);
            }

            // Strategic north-valley installations behind road (zero overlap with road or overtaking lane!)
            StylizedLevelKit.BuildFuelTankBattery(group.transform, "Killzone_FuelDepot",
                10f, 30.8f, 0f, 3, GroundHeight, trim, steel, tankMat, crimson);
            StylizedLevelKit.BuildRadarCommsArray(group.transform, "Killzone_RadarArray",
                -22f, 31.8f, -18f, GroundHeight, trim, steel, amber, beaconMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(group.transform, "Killzone_RoadsideWreck", 2,
                -11.5f, 26.8f, -14f, 5f, GroundHeight, charred, charredTrim);

            // ── ZONE 3: Fortified East Outpost & Extraction Courtyard ──
            StylizedLevelKit.BuildFuelTankBattery(group.transform, "Outpost_FuelDepot",
                77f, -2.5f, -20f, 2, GroundHeight, trim, steel, tankMat, crimson);
            StylizedLevelKit.BuildFortifiedOutpostBlock(group.transform, "Outpost_Barracks_N",
                96f, -10.5f, -12f, new Vector3(11f, 4.2f, 6.5f), GroundHeight, wallMat, trim, steel, bulb);
            StylizedLevelKit.BuildFortifiedOutpostBlock(group.transform, "Outpost_Command_S",
                94f, -50.5f, -162f, new Vector3(10f, 4.0f, 6.0f), GroundHeight, wallMat, trim, steel, bulb);
            StylizedLevelKit.BuildRadarCommsArray(group.transform, "Outpost_RadarArray",
                112f, -15.5f, -35f, GroundHeight, trim, steel, amber, beaconMat);

            // Courtyard stepped tactical barriers (main + flank lanes stay clear for NavMesh!)
            Place(group.transform, "Courtyard_Cover_MidA", military + "Decorations/Barrier_006.prefab", 91f, -28f, 15f, true);
            Place(group.transform, "Courtyard_Cover_MidB", military + "Decorations/Barrier_006.prefab", 104f, -38f, -25f, true);
            Place(group.transform, "Courtyard_Cover_FlankN", military + "Decorations/Barrier_008.prefab", 102f, -24f, 65f, true);

            // Extraction perimeter walls (clear of 3.5m radius around Extraction (124,-46))
            DecorativeBox(group.transform, "Extraction_WallBack",
                new Vector3(135f, GroundHeight(135f, -46f) + 1.35f, -46f), Quaternion.Euler(0f, -20f, 0f),
                new Vector3(0.8f, 2.7f, 11f), wallMat);
            BoxCollider wbCol = group.transform.Find("Extraction_WallBack").gameObject.AddComponent<BoxCollider>();
            wbCol.size = Vector3.one;

            // Parked Hummer extraction prop (strictly outside Extraction 3.5m trigger!)
            GameObject hummerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(military + "Vehicles/Hummer_003.prefab");
            if (hummerPrefab)
            {
                GameObject hProp = (GameObject)PrefabUtility.InstantiatePrefab(hummerPrefab, group.transform);
                hProp.name = "Extraction_ParkedHummer";
                hProp.transform.SetPositionAndRotation(OnGround(new Vector3(131.5f, 0f, -38.5f), 0.05f), Quaternion.Euler(0f, -112f, 0f));
                SnapObjectBottomToGround(hProp, 0.02f);
                if (hProp.GetComponentInChildren<Collider>(true) == null)
                    StylizedLevelKit.FitBoxCollider(hProp);
            }

            // ── V3 ULTRA-DETAIL PASS (dense slope scree, containers, T-walls, sandbags, canopies, relay, tank hulk) ──
            Material sandbagMat = StylizedFlatMaterial("SandbagTan", new Color(0.66f, 0.56f, 0.41f), 0.08f);
            Material containerOlive = StylizedFlatMaterial("ContainerOlive", new Color(0.32f, 0.38f, 0.27f), 0.22f, 0.30f);
            Material containerRust = StylizedFlatMaterial("ContainerRust", new Color(0.56f, 0.27f, 0.19f), 0.20f, 0.25f);
            Material containerSlate = StylizedFlatMaterial("ContainerSlate", new Color(0.30f, 0.36f, 0.42f), 0.24f, 0.35f);
            Material solarMat = StylizedFlatMaterial("SolarPanelBlue", new Color(0.10f, 0.18f, 0.34f), 0.65f, 0.45f);
            Material tarpMat = StylizedFlatMaterial("CamoTarp", new Color(0.49f, 0.44f, 0.32f), 0.06f);
            Material grassMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/L01_StylizedDryGrass.mat")
                ?? StylizedFlatMaterial("StylizedDryGrass", new Color(0.62f, 0.50f, 0.28f), 0.05f);
            Material[] rockSet = { rockA, rockWarm, rockDark };

            // Zone 1: Dense Dry Creek rock ribs + scree (completely eliminates bare flat canyon triangles near Spawn)
            StylizedLevelKit.BuildCanyonRockRibsAndScree(group.transform, "Z1_GorgeScree", new[]
            {
                new Vector2(-148f, -60f), new Vector2(-142f, -56f), new Vector2(-136f, -52f),
                new Vector2(-132f, -72f), new Vector2(-126f, -74f), new Vector2(-120f, -69f),
                new Vector2(-128f, -49f), new Vector2(-118f, -46f), new Vector2(-112f, -62f),
                new Vector2(-106f, -38f), new Vector2(-100f, -55f), new Vector2(-94f, -29f),
                new Vector2(-88f, -52f), new Vector2(-82f, -25f), new Vector2(-76f, -44f),
                new Vector2(-70f, -22f), new Vector2(-65f, -35f), new Vector2(-60f, -15f),
                new Vector2(-56f, -25f), new Vector2(-46f, -16f), new Vector2(-39f, -19f)
            }, 101, GroundHeight, rockSet, grassMat, wood);

            // Zone 1: Enriched Insertion FOB camp + bridge post + lookout flank fortifications
            StylizedLevelKit.BuildCamoCanopyShelter(group.transform, "Insertion_CanopyBay",
                -157.5f, -73.0f, 24f, 6.2f, 4.6f, GroundHeight, steel, tarpMat, wood);
            StylizedLevelKit.BuildSupplyDepotCluster(group.transform, "Insertion_SupplyDepot",
                -151.5f, -77.5f, 38f, GroundHeight, wood, containerOlive, steel, crimson);
            StylizedLevelKit.BuildSandbagEmplacement(group.transform, "Insertion_SandbagWall",
                -148.5f, -62.5f, -65f, 3.2f, true, GroundHeight, sandbagMat, wood, steel);
            StylizedLevelKit.BuildTacticalSpotlightMast(group.transform, "Insertion_LightMast",
                -154.0f, -81.5f, 35f, 6.2f, GroundHeight, trim, steel, bulb, true);
            StylizedLevelKit.BuildSandbagEmplacement(group.transform, "BridgePier_PostN",
                -105.0f, -45.5f, 18f, 2.8f, true, GroundHeight, sandbagMat, wood, steel);
            StylizedLevelKit.BuildSupplyDepotCluster(group.transform, "Bridge_SupplyStack",
                -114.5f, -59.5f, -22f, GroundHeight, wood, containerOlive, steel, crimson);
            StylizedLevelKit.BuildSandbagEmplacement(group.transform, "Lookout_Sandbag_L",
                -53.0f, 5.2f, 75f, 2.6f, false, GroundHeight, sandbagMat, wood, steel);
            StylizedLevelKit.BuildSandbagEmplacement(group.transform, "Lookout_Sandbag_R",
                -41.5f, 4.2f, -70f, 2.6f, true, GroundHeight, sandbagMat, wood, steel);
            StylizedLevelKit.BuildSolarRelayTower(group.transform, "Lookout_SolarRelay",
                -61.5f, 8.5f, 145f, GroundHeight, trim, steel, solarMat, amber, beaconMat);

            // Zone 2: Checkpoint guard booths, T-wall wings, north-valley container yard & ambush dressing
            StylizedLevelKit.BuildRoadsideGuardPost(group.transform, "CheckpointPost_West",
                -54.5f, 46.0f, 90f, GroundHeight, trim, wallMat, steel, amber, bulb);
            StylizedLevelKit.BuildConcreteTWallSegment(group.transform, "CheckpointWing_West",
                -31.5f, 46.0f, 0f, 6.5f, 2.8f, GroundHeight, cover, trim, amber, true);
            StylizedLevelKit.BuildRoadsideGuardPost(group.transform, "CheckpointPost_East",
                54.0f, 28.0f, 0f, GroundHeight, trim, wallMat, steel, amber, bulb);
            StylizedLevelKit.BuildConcreteTWallSegment(group.transform, "CheckpointWing_East",
                54.0f, 8.2f, 90f, 5.2f, 2.8f, GroundHeight, cover, trim, amber, true);
            StylizedLevelKit.BuildShippingContainer(group.transform, "Killzone_Container_E",
                23.5f, 27.6f, 4f, containerOlive, steel, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(group.transform, "Killzone_Container_W",
                -2.5f, 27.6f, -3f, containerRust, steel, GroundHeight, true);
            StylizedLevelKit.BuildSupplyDepotCluster(group.transform, "Killzone_AmmoDepot",
                16.2f, 27.2f, 14f, GroundHeight, wood, containerOlive, steel, crimson);
            StylizedLevelKit.BuildTacticalSpotlightMast(group.transform, "Killzone_DepotLight",
                10.0f, 27.8f, 0f, 7.2f, GroundHeight, trim, steel, bulb, true);
            StylizedLevelKit.BuildSupplyDepotCluster(group.transform, "Ambush_CoverSupply",
                16.5f, 3.0f, -15f, GroundHeight, wood, containerOlive, steel, crimson);
            StylizedLevelKit.BuildSandbagEmplacement(group.transform, "Ambush_FlankSandbag",
                31.5f, -2.5f, 18f, 3.0f, true, GroundHeight, sandbagMat, wood, steel);
            StylizedLevelKit.BuildCanyonRockRibsAndScree(group.transform, "Z2_CliffTalus", new[]
            {
                new Vector2(-34f, 40f), new Vector2(-24f, 41f), new Vector2(-14f, 42f),
                new Vector2(-4f, 43f), new Vector2(8f, 42f), new Vector2(18f, 43f),
                new Vector2(28f, 42f), new Vector2(38f, 41f), new Vector2(46f, 39f),
                new Vector2(-28f, -12f), new Vector2(-14f, -10f), new Vector2(2f, -11f),
                new Vector2(18f, -14f), new Vector2(34f, -15f)
            }, 202, GroundHeight, rockSet, grassMat, wood);

            // Zone 3: Fortified East Outpost FOB enclosure, CQB container alleys, motor pool & battle scar
            StylizedLevelKit.BuildConcreteTWallSegment(group.transform, "Outpost_TWall_N1",
                86.5f, -6.5f, -10f, 7.0f, 2.8f, GroundHeight, cover, trim, amber, true);
            StylizedLevelKit.BuildConcreteTWallSegment(group.transform, "Outpost_TWall_N2",
                106.5f, -11.0f, -16f, 6.5f, 2.8f, GroundHeight, cover, trim, amber, true);
            StylizedLevelKit.BuildConcreteTWallSegment(group.transform, "Outpost_TWall_E1",
                122.0f, -23.0f, -76f, 6.5f, 2.8f, GroundHeight, cover, trim, amber, true);
            StylizedLevelKit.BuildConcreteTWallSegment(group.transform, "Outpost_TWall_S1",
                85.0f, -52.0f, 16f, 6.5f, 2.8f, GroundHeight, cover, trim, amber, true);
            StylizedLevelKit.BuildConcreteTWallSegment(group.transform, "Outpost_TWall_S2",
                105.0f, -56.5f, 10f, 6.5f, 2.8f, GroundHeight, cover, trim, amber, true);

            StylizedLevelKit.BuildShippingContainer(group.transform, "Courtyard_Container_W",
                87.0f, -39.5f, 10f, containerOlive, steel, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(group.transform, "Courtyard_Container_E",
                110.5f, -29.5f, -72f, containerRust, steel, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(group.transform, "Courtyard_Container_S",
                97.5f, -43.0f, 18f, containerSlate, steel, GroundHeight, true);

            StylizedLevelKit.BuildCamoCanopyShelter(group.transform, "Extraction_MotorPoolCanopy",
                125.0f, -29.5f, -22f, 6.8f, 4.8f, GroundHeight, steel, tarpMat, wood);
            StylizedLevelKit.BuildSupplyDepotCluster(group.transform, "Courtyard_SupplyDepot",
                103.5f, -18.5f, -35f, GroundHeight, wood, containerOlive, steel, crimson);
            StylizedLevelKit.BuildSandbagEmplacement(group.transform, "Courtyard_Nest_N",
                96.0f, -21.5f, -22f, 3.2f, true, GroundHeight, sandbagMat, wood, steel);
            StylizedLevelKit.BuildSandbagEmplacement(group.transform, "Courtyard_Nest_S",
                108.5f, -36.5f, 155f, 3.0f, true, GroundHeight, sandbagMat, wood, steel);
            StylizedLevelKit.BuildSolarRelayTower(group.transform, "Outpost_SolarRelay",
                117.0f, -19.5f, -130f, GroundHeight, trim, steel, solarMat, amber, beaconMat);
            StylizedLevelKit.BuildTacticalSpotlightMast(group.transform, "Courtyard_Light_Mid",
                99.0f, -29.0f, 45f, 7.0f, GroundHeight, trim, steel, bulb, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(group.transform, "Courtyard_Light_Ext",
                122.5f, -38.0f, 130f, 6.8f, GroundHeight, trim, steel, bulb, true);
            StylizedLevelKit.BuildDestroyedTankHulk(group.transform, "EastApproach_TankHulk",
                68.0f, -32.0f, 42f, GroundHeight, charred, charredTrim);
            StylizedLevelKit.BuildCanyonRockRibsAndScree(group.transform, "Z3_EastRimScree", new[]
            {
                new Vector2(64f, -39f), new Vector2(73f, -44f), new Vector2(82f, -60f),
                new Vector2(96f, -63f), new Vector2(114f, -63f), new Vector2(130f, -59f),
                new Vector2(136f, -28f), new Vector2(124f, -10f), new Vector2(104f, -3f),
                new Vector2(88f, -1f)
            }, 303, GroundHeight, rockSet, grassMat, wood);
        }

        private static void BuildLandmarks(Transform parent, Material cover, Material trim, Material steel)
        {
            // Terrain heightfield + Polytope rock walls now form Dry Creek canyon, the north
            // bend ridge and east concealment mounds — zero giant earth cubes remain.

            // The lookout faces north/east. Its parapet and rear wall never intersect that sightline.
            Block(parent, "Observation_RearCover", new Vector3(-48f, 0f, -1f), new Vector3(8f, 2.4f, 1.5f), cover);
            DressConcreteWall(parent, "Observation_RearCover", new Vector3(-48f, 0f, -1f), new Vector3(8f, 2.4f, 1.5f), 0f, trim, steel, false, false);

            Block(parent, "Observation_Parapet", new Vector3(-49f, 0f, 10f), new Vector3(8f, 1.15f, 1f), cover);
            DressConcreteWall(parent, "Observation_Parapet", new Vector3(-49f, 0f, 10f), new Vector3(8f, 1.15f, 1f), 0f, trim, steel, true, false);

            // Split ambush shelter: tall west wall blocks convoy sight completely (-14..12.5),
            // east detonation parapet (12.5..34) is 1.68m top so standing at Cover sees all 3 Hummers
            // approaching while crouching conceals the player completely.
            Block(parent, "Ambush_SouthShelter", new Vector3(-0.75f, 0f, 7f),
                new Vector3(26.5f, 2.8f, 1.5f), cover);
            DressConcreteWall(parent, "Ambush_SouthShelter", new Vector3(-0.75f, 0f, 7f),
                new Vector3(26.5f, 2.8f, 1.5f), 0f, trim, steel, false, false);
            // West end-cap architectural dressing (seen directly from Lookout; strictly x <= -14.0, collider-free)
            {
                float wBase = GroundHeight(-14.0f, 7.0f);
                Material gateAccent = StylizedFlatMaterial("GateAccent", new Color(0.76f, 0.58f, 0.22f), 0.18f);
                DecorativeBox(parent, "Ambush_WestCap_Buttress", new Vector3(-14.18f, wBase + 1.15f, 7.0f),
                    Quaternion.identity, new Vector3(0.32f, 2.5f, 1.05f), trim);
                DecorativeBox(parent, "Ambush_WestCap_StencilSteel", new Vector3(-14.35f, wBase + 2.05f, 7.0f),
                    Quaternion.identity, new Vector3(0.05f, 0.26f, 1.50f), steel);
                DecorativeBox(parent, "Ambush_WestCap_StencilAmber", new Vector3(-14.38f, wBase + 2.05f, 7.0f),
                    Quaternion.identity, new Vector3(0.04f, 0.10f, 1.42f), gateAccent);
                DecorativeBox(parent, "Ambush_WestCap_JunctionBox", new Vector3(-14.38f, wBase + 1.45f, 7.0f),
                    Quaternion.identity, new Vector3(0.18f, 0.42f, 0.34f), steel);
            }

            Block(parent, "Ambush_DetonationParapet", new Vector3(23.25f, 0f, 7f),
                new Vector3(21.5f, 1.83f, 1.5f), cover);
            DressConcreteWall(parent, "Ambush_DetonationParapet", new Vector3(23.25f, 0f, 7f),
                new Vector3(21.5f, 1.83f, 1.5f), 0f, trim, steel, true, true);

            Block(parent, "DetonationPost", new Vector3(27f, 0f, -5f), new Vector3(2.4f, 2.4f, 2.4f), cover);
            DressConcreteWall(parent, "DetonationPost", new Vector3(27f, 0f, -5f), new Vector3(2.4f, 2.4f, 2.4f), 0f, trim, steel, false, false);

            Block(parent, "EastExit_Bunker", new Vector3(62f, 0f, -2f), new Vector3(8f, 3.4f, 5f), cover, -20f);
            DressBunkerArchitecture(parent, new Vector3(62f, 0f, -2f), new Vector3(8f, 3.4f, 5f), -20f, trim, steel);

            Block(parent, "EastExit_CoverA", new Vector3(57f, 0f, -10f), new Vector3(5f, 1.38f, 1.2f), cover, -25f);
            DressConcreteWall(parent, "EastExit_CoverA", new Vector3(57f, 0f, -10f), new Vector3(5f, 1.38f, 1.2f), -25f, trim, steel, true, false);

            Block(parent, "EastExit_CoverB", new Vector3(69f, 0f, -14f), new Vector3(5f, 1.38f, 1.2f), cover, 22f);
            DressConcreteWall(parent, "EastExit_CoverB", new Vector3(69f, 0f, -14f), new Vector3(5f, 1.38f, 1.2f), 22f, trim, steel, true, false);

            // Two additional tactical micro-covers along the eastern extraction corridor
            Block(parent, "Extraction_MicroCoverA", new Vector3(77f, 0f, -25f), new Vector3(4.2f, 1.28f, 1.0f), cover, 14f);
            DressConcreteWall(parent, "Extraction_MicroCoverA", new Vector3(77f, 0f, -25f), new Vector3(4.2f, 1.28f, 1.0f), 14f, trim, steel, true, false);

            Block(parent, "Extraction_ApproachCover", new Vector3(85f, 0f, -26f),
                new Vector3(4.5f, 1.38f, 1.1f), cover, -20f);
            DressConcreteWall(parent, "Extraction_ApproachCover", new Vector3(85f, 0f, -26f),
                new Vector3(4.5f, 1.38f, 1.1f), -20f, trim, steel, true, false);

            Block(parent, "Extraction_MicroCoverB", new Vector3(96f, 0f, -38f), new Vector3(4.2f, 1.28f, 1.0f), cover, -16f);
            DressConcreteWall(parent, "Extraction_MicroCoverB", new Vector3(96f, 0f, -38f), new Vector3(4.2f, 1.28f, 1.0f), -16f, trim, steel, true, false);

            Block(parent, "Extraction_RelayCover", new Vector3(104f, 0f, -40f),
                new Vector3(4.5f, 1.38f, 1.1f), cover, 20f);
            DressConcreteWall(parent, "Extraction_RelayCover", new Vector3(104f, 0f, -40f),
                new Vector3(4.5f, 1.38f, 1.1f), 20f, trim, steel, true, false);

            Block(parent, "Extraction_GateLeft", new Vector3(124f, 0f, -50f), new Vector3(1.2f, 2.8f, 1.2f), cover);
            Block(parent, "Extraction_GateRight", new Vector3(124f, 0f, -42f), new Vector3(1.2f, 2.8f, 1.2f), cover);
            DressExtractionGantry(parent, trim, steel);
        }

        private static void BuildStealthReinforcements(Transform parent, Material cover, Material trim, Material steel)
        {
            GameObject group = new GameObject("L01_StealthFlow_V4");
            group.transform.SetParent(parent, false);

            // Stepping-stone stealth cover flanking the Dry Creek approach toward Tower A (route stays >6m clear).
            StylizedLevelKit.BuildTacticalStepParapet(group.transform, "Stealth_ApproachStep_A",
                -85.0f, -31.8f, -22f, 4.6f, 1.05f, 1.90f, GroundHeight, cover, trim, steel);

            // Bridge the south gap between Lookout (-47,6) and Ambush_SouthShelter (-14,7) without touching MineRoute or Lookout LOS.
            StylizedLevelKit.BuildTacticalStepParapet(group.transform, "Stealth_ApproachStep_B",
                -35.5f, 3.6f, 10f, 5.0f, 1.05f, 1.90f, GroundHeight, cover, trim, steel);
            StylizedLevelKit.BuildTacticalStepParapet(group.transform, "Stealth_ApproachStep_C",
                -21.5f, 4.4f, 6f, 4.6f, 1.05f, 1.90f, GroundHeight, cover, trim, steel);

            // Frame Cover (24,-1.5) SE flank cleanly south of the real-input walk corridor (24,-1.5)->(52,-8)
            // (segment at x=41.5 is z=-5.56 -> 6.94m clear!) while still shielding against long SE flanking lines.
            StylizedLevelKit.BuildTacticalStepParapet(group.transform, "Stealth_CoverFlank_SE",
                41.5f, -12.5f, -20f, 4.6f, 1.05f, 1.90f, GroundHeight, cover, trim, steel);

            // Protected overhead staging bay overlooking the east extraction courtyard (clear of ExtractionRoute & ExtractionGuard LOS).
            StylizedLevelKit.BuildOverheadCoverBay(group.transform, "Extraction_StagingBay",
                76.5f, -31.5f, 32f, 5.2f, 3.6f, 3.2f, GroundHeight, trim, steel, cover, openFront: true);
        }

        private static void BuildTrailGuidePosts(Transform parent, Material steel, Material trim)
        {
            // Collider-free visual leading lines placed strictly outside walking corridors to guide the player
            // Spawn -> Approach -> Lookout -> Mine Sites -> Cover -> Extraction.
            GameObject group = new GameObject("L01_TrailGuidePosts");
            group.transform.SetParent(parent, false);
            Material stealthAmber = StylizedFlatMaterial("GateAccent", new Color(0.95f, 0.68f, 0.16f), 0.22f);
            Material extractGold = StylizedFlatMaterial("ExtractGuideGold", new Color(0.98f, 0.84f, 0.34f), 0.26f);

            Vector2[] approachMarkers =
            {
                new Vector2(-138.0f, -64.0f),
                new Vector2(-123.5f, -64.5f),
                new Vector2(-104.5f, -51.5f),
                new Vector2(-86.5f, -41.5f),
                new Vector2(-65.5f, -32.2f),
                new Vector2(-48.0f, -16.2f),
                new Vector2(-37.5f, -5.5f),
                new Vector2(-41.2f, 2.2f)
            };
            for (int i = 0; i < approachMarkers.Length; i++)
                PlaceGuidePost(group.transform, $"Guide_Approach_{i}", approachMarkers[i].x, approachMarkers[i].y,
                    0.92f, steel, trim, stealthAmber);

            Vector2[] mineMarkers =
            {
                new Vector2(-33.5f, 5.2f),
                new Vector2(-19.5f, 5.6f),
                new Vector2(-2.0f, 4.6f),
                new Vector2(18.5f, 3.8f)
            };
            for (int i = 0; i < mineMarkers.Length; i++)
                PlaceGuidePost(group.transform, $"Guide_MineAccess_{i}", mineMarkers[i].x, mineMarkers[i].y,
                    0.86f, steel, trim, stealthAmber);

            Vector2[] extractMarkers =
            {
                new Vector2(49.5f, -10.8f),
                new Vector2(59.6f, -18.5f),
                new Vector2(74.5f, -22.2f),
                new Vector2(88.2f, -31.0f),
                new Vector2(101.8f, -37.2f),
                new Vector2(115.5f, -44.2f)
            };
            for (int i = 0; i < extractMarkers.Length; i++)
                PlaceGuidePost(group.transform, $"Guide_Extract_{i}", extractMarkers[i].x, extractMarkers[i].y,
                    0.98f, steel, trim, extractGold);
        }

        private static void PlaceGuidePost(Transform parent, string name, float x, float z, float height,
            Material steel, Material trim, Material markerMat)
        {
            float gy = GroundHeight(x, z);
            DecorativeBox(parent, name + "_Base", new Vector3(x, gy + 0.08f, z), Quaternion.identity,
                new Vector3(0.24f, 0.28f, 0.24f), trim);
            DecorativeBox(parent, name + "_Post", new Vector3(x, gy + height * 0.5f, z), Quaternion.identity,
                new Vector3(0.09f, height + 0.16f, 0.09f), steel);
            DecorativeBox(parent, name + "_Cap", new Vector3(x, gy + height + 0.08f, z), Quaternion.identity,
                new Vector3(0.14f, 0.16f, 0.14f), markerMat);
        }

        private static GameObject DecorativeBox(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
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

        private static void DressConcreteWall(Transform parent, string baseName, Vector3 centerXZ, Vector3 scale,
            float yaw, Material trimMat, Material steelMat, bool capFlushWithTop, bool buttressesSouthOnly)
        {
            float cx = centerXZ.x, cz = centerXZ.z;
            float centerH = GroundHeight(cx, cz);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float topY = centerH + scale.y - (baseName.Contains("Parapet") ? 0.15f : 0f);

            // Coping cap: flush with top for parapets so sightlines/heights NEVER change!
            float capH = 0.14f;
            float capCenterY = capFlushWithTop ? (topY - capH * 0.5f + 0.002f) : (topY + capH * 0.5f - 0.02f);
            // Keep Ambush_DetonationParapet cap south-safe (do not overhang north onto z > 7.75 if buttressesSouthOnly)
            float capDepth = buttressesSouthOnly ? scale.z + 0.06f : scale.z + 0.16f;
            float capOffsetZ = buttressesSouthOnly ? -0.03f : 0f;
            Vector3 capPos = new Vector3(cx, capCenterY, cz) + rot * new Vector3(0f, 0f, capOffsetZ);
            DecorativeBox(parent, baseName + "_CopingCap", capPos, rot,
                new Vector3(scale.x + 0.14f, capH, capDepth), trimMat);

            // Foundation plinth skirt grounding wall cleanly in sand
            float skirtH = 0.34f;
            Vector3 skirtPos = new Vector3(cx, centerH + skirtH * 0.5f - 0.14f, cz);
            DecorativeBox(parent, baseName + "_BaseSkirt", skirtPos, rot,
                new Vector3(scale.x + 0.18f, skirtH, buttressesSouthOnly ? scale.z + 0.10f : scale.z + 0.18f), trimMat);

            // Vertical pilasters/buttresses spaced every ~5m
            int pilasterCount = Mathf.Max(2, Mathf.FloorToInt(scale.x / 5f) + 1);
            float maxButtressTop = buttressesSouthOnly ? Mathf.Min(topY - 0.08f, centerH + 1.60f) : (topY - 0.08f);
            float pilasterH = Mathf.Max(0.45f, maxButtressTop - (centerH - 0.25f));
            float pilasterCenterY = (centerH - 0.25f) + pilasterH * 0.5f;
            float span = Mathf.Max(0f, scale.x - 0.8f);
            for (int i = 0; i < pilasterCount; i++)
            {
                float lx = pilasterCount == 1 ? 0f : Mathf.Lerp(-span * 0.5f, span * 0.5f, i / (float)(pilasterCount - 1));
                int sideStart = -1;
                int sideEnd = buttressesSouthOnly ? -1 : 1; // south local -Z only on detonation parapet
                for (int side = sideStart; side <= sideEnd; side += 2)
                {
                    float lz = side * (scale.z * 0.5f + 0.13f);
                    Vector3 worldPos = new Vector3(cx, pilasterCenterY, cz) + rot * new Vector3(lx, 0f, lz);
                    DecorativeBox(parent, $"{baseName}_Pilaster_{i}_{(side < 0 ? "S" : "N")}", worldPos, rot,
                        new Vector3(0.36f, pilasterH, 0.26f), trimMat);
                }
            }

            // Subtle dark-steel corner edge strips on larger walls for crisp architectural silhouette
            if (scale.x >= 4.0f && steelMat)
            {
                float stripH = Mathf.Max(0.4f, pilasterH - 0.1f);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    Vector3 edgePos = new Vector3(cx, pilasterCenterY, cz) + rot * new Vector3(sx * (scale.x * 0.5f + 0.01f), 0f, -scale.z * 0.5f - 0.01f);
                    DecorativeBox(parent, $"{baseName}_SteelTrim_{(sx < 0 ? "W" : "E")}", edgePos, rot,
                        new Vector3(0.08f, stripH, 0.08f), steelMat);
                }
            }
        }

        private static void DressBunkerArchitecture(Transform parent, Vector3 centerXZ, Vector3 scale,
            float yaw, Material trimMat, Material steelMat)
        {
            float cx = centerXZ.x, cz = centerXZ.z;
            float baseH = GroundHeight(cx, cz);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Transform group = new GameObject("EastExit_Bunker_Details").transform;
            group.SetParent(parent, false);

            // 4 corner buttress pillars
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = new Vector3(cx, baseH + scale.y * 0.5f, cz)
                        + rot * new Vector3(sx * (scale.x * 0.5f - 0.05f), 0f, sz * (scale.z * 0.5f - 0.05f));
                    DecorativeBox(group, $"Bunker_Corner_{sx}_{sz}", p, rot, new Vector3(0.65f, scale.y + 0.4f, 0.65f), trimMat);
                }

            // Dark-steel firing-slit embrasure frames on west & south faces
            Vector3 westSlit = new Vector3(cx, baseH + 2.25f, cz) + rot * new Vector3(-(scale.x * 0.5f + 0.04f), 0f, 0f);
            DecorativeBox(group, "Bunker_Embrasure_West", westSlit, rot, new Vector3(0.12f, 0.48f, 2.8f), steelMat);
            Vector3 southSlit = new Vector3(cx, baseH + 2.25f, cz) + rot * new Vector3(0f, 0f, -(scale.z * 0.5f + 0.04f));
            DecorativeBox(group, "Bunker_Embrasure_South", southSlit, rot, new Vector3(3.4f, 0.48f, 0.12f), steelMat);

            // Roof comms antenna mast
            GameObject mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mast.name = "Bunker_CommsAntenna";
            mast.transform.SetParent(group, false);
            UnityEngine.Object.DestroyImmediate(mast.GetComponent<Collider>());
            Vector3 mastPos = new Vector3(cx, baseH + scale.y + 1.85f, cz) + rot * new Vector3(2.8f, 0f, 1.4f);
            mast.transform.SetPositionAndRotation(mastPos, rot);
            mast.transform.localScale = new Vector3(0.08f, 1.6f, 0.08f);
            mast.GetComponent<MeshRenderer>().sharedMaterial = steelMat;
            GameObjectUtility.SetStaticEditorFlags(mast, StaticEditorFlags.BatchingStatic);

            // Sandbag trim along roof edge
            string b07 = "Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_007.prefab";
            GameObject sandbagPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(b07);
            if (sandbagPrefab)
            {
                GameObject sb = (GameObject)PrefabUtility.InstantiatePrefab(sandbagPrefab, group);
                sb.name = "Bunker_RoofSandbag";
                foreach (Collider c in sb.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                sb.transform.SetPositionAndRotation(
                    new Vector3(cx, baseH + scale.y + 0.25f, cz) + rot * new Vector3(-1.4f, 0f, -1.8f), rot);
                GameObjectUtility.SetStaticEditorFlags(sb, StaticEditorFlags.BatchingStatic);
            }

            // Subtle warm interior slit glow light (shadowless)
            GameObject glow = new GameObject("Bunker_SlitGlowLight", typeof(Light));
            glow.transform.SetParent(group, false);
            glow.transform.position = new Vector3(cx, baseH + 2.25f, cz) + rot * new Vector3(-1.2f, 0f, -(scale.z * 0.5f + 0.65f));
            Light l = glow.GetComponent<Light>();
            l.type = LightType.Point;
            l.range = 7f;
            l.intensity = 2.2f;
            l.color = new Color(1f, 0.56f, 0.24f);
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.Auto;
        }

        private static void DressExtractionGantry(Transform parent, Material trimMat, Material steelMat)
        {
            float baseH = GroundHeight(124f, -46f);
            Transform group = new GameObject("Extraction_GateGantry").transform;
            group.SetParent(parent, false);

            // Overhead steel checkpoint beam spanning z = -50..-42
            DecorativeBox(group, "Gate_OverheadBeam", new Vector3(124f, baseH + 3.25f, -46f),
                Quaternion.identity, new Vector3(0.75f, 0.45f, 9.2f), steelMat);
            // Subtle olive-amber tactical accent strip along the checkpoint gantry
            Material gateAccent = StylizedFlatMaterial("GateAccent", new Color(0.76f, 0.58f, 0.22f), 0.18f);
            DecorativeBox(group, "Gate_AccentStrip", new Vector3(123.6f, baseH + 3.25f, -46f),
                Quaternion.identity, new Vector3(0.06f, 0.12f, 8.6f), gateAccent);
            // Concrete caps on both gate pillars
            DecorativeBox(group, "Gate_CapL", new Vector3(124f, baseH + 2.86f, -50f),
                Quaternion.identity, new Vector3(1.45f, 0.22f, 1.45f), trimMat);
            DecorativeBox(group, "Gate_CapR", new Vector3(124f, baseH + 2.86f, -42f),
                Quaternion.identity, new Vector3(1.45f, 0.22f, 1.45f), trimMat);
            // Angled steel corner gussets
            DecorativeBox(group, "Gate_GussetL", new Vector3(124f, baseH + 2.75f, -48.9f),
                Quaternion.Euler(45f, 0f, 0f), new Vector3(0.32f, 0.22f, 1.4f), steelMat);
            DecorativeBox(group, "Gate_GussetR", new Vector3(124f, baseH + 2.75f, -43.1f),
                Quaternion.Euler(-45f, 0f, 0f), new Vector3(0.32f, 0.22f, 1.4f), steelMat);

            // Two warm amber warning beacons atop the gantry
            Material beaconMat = UnlitColorMaterial("GateBeacon", new Color(2.4f, 1.5f, 0.35f, 1f));
            foreach (float bz in new[] { -49.2f, -42.8f })
            {
                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.name = bz < -46f ? "Gate_BeaconL" : "Gate_BeaconR";
                bulb.transform.SetParent(group, false);
                bulb.transform.position = new Vector3(124f, baseH + 3.62f, bz);
                bulb.transform.localScale = Vector3.one * 0.28f;
                MeshRenderer mr = bulb.GetComponent<MeshRenderer>();
                mr.sharedMaterial = beaconMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static void UpgradeSoldierPrefab()
        {
            Material uniformMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Enemy_Uniform.mat");
            Material vestMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Enemy_Vest.mat");
            Material helmetMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Enemy_Helmet.mat");
            Material visorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Enemy_Visor.mat");
            if (uniformMat) { uniformMat.SetColor("_BaseColor", new Color(0.44f, 0.42f, 0.31f, 1f)); uniformMat.SetFloat("_Smoothness", 0.14f); EditorUtility.SetDirty(uniformMat); }
            if (vestMat) { vestMat.SetColor("_BaseColor", new Color(0.20f, 0.22f, 0.26f, 1f)); vestMat.SetFloat("_Smoothness", 0.18f); EditorUtility.SetDirty(vestMat); }
            if (helmetMat) { helmetMat.SetColor("_BaseColor", new Color(0.27f, 0.31f, 0.25f, 1f)); helmetMat.SetFloat("_Smoothness", 0.16f); EditorUtility.SetDirty(helmetMat); }
            if (visorMat) { visorMat.SetColor("_BaseColor", new Color(0.14f, 0.16f, 0.20f, 1f)); visorMat.SetFloat("_Smoothness", 0.45f); EditorUtility.SetDirty(visorMat); }

            GameObject contents = PrefabUtility.LoadPrefabContents(SoldierPrefab);
            if (!contents) return;
            try
            {
                Transform visualRoot = contents.transform.Find("VisualRoot");
                if (!visualRoot || visualRoot.Find("SilhouetteV2")) return;

                GameObject tempSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Mesh sphereMesh = tempSphere.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.DestroyImmediate(tempSphere);

                Transform headPivot = visualRoot.Find("HeadPivot");
                if (headPivot && sphereMesh)
                {
                    Transform headMesh = headPivot.Find("HeadMesh");
                    if (headMesh && headMesh.TryGetComponent(out MeshFilter hmf))
                    {
                        hmf.sharedMesh = sphereMesh;
                        headMesh.localScale = new Vector3(0.24f, 0.27f, 0.25f);
                    }
                    Transform helmet = headPivot.Find("Helmet");
                    if (helmet && helmet.TryGetComponent(out MeshFilter helmf))
                    {
                        helmf.sharedMesh = sphereMesh;
                        helmet.localPosition = new Vector3(0f, 0.08f, -0.01f);
                        helmet.localScale = new Vector3(0.31f, 0.20f, 0.32f);
                    }
                    AddSoldierDetail("HelmetBrim", headPivot, new Vector3(0f, 0.055f, 0.13f), new Vector3(0.25f, 0.04f, 0.11f), helmetMat);
                }

                // Tactical rig details (collider-free, preserves original pivots & hitboxes)
                AddSoldierDetail("ShoulderPad_L", visualRoot, new Vector3(-0.31f, 1.33f, 0f), new Vector3(0.20f, 0.13f, 0.24f), vestMat);
                AddSoldierDetail("ShoulderPad_R", visualRoot, new Vector3(0.31f, 1.33f, 0f), new Vector3(0.20f, 0.13f, 0.24f), vestMat);
                AddSoldierDetail("ChestPouch_1", visualRoot, new Vector3(-0.14f, 1.04f, 0.175f), new Vector3(0.09f, 0.15f, 0.06f), helmetMat);
                AddSoldierDetail("ChestPouch_2", visualRoot, new Vector3(0f, 1.04f, 0.175f), new Vector3(0.09f, 0.15f, 0.06f), helmetMat);
                AddSoldierDetail("ChestPouch_3", visualRoot, new Vector3(0.14f, 1.04f, 0.175f), new Vector3(0.09f, 0.15f, 0.06f), helmetMat);
                AddSoldierDetail("TacticalBelt", visualRoot, new Vector3(0f, 0.85f, 0f), new Vector3(0.49f, 0.09f, 0.30f), vestMat);
                AddSoldierDetail("TacticalBackpack", visualRoot, new Vector3(0f, 1.12f, -0.22f), new Vector3(0.34f, 0.42f, 0.16f), helmetMat);

                Transform leftLeg = visualRoot.Find("LeftLegPivot");
                Transform rightLeg = visualRoot.Find("RightLegPivot");
                if (leftLeg) AddSoldierDetail("KneePad_L", leftLeg, new Vector3(0f, -0.36f, 0.11f), new Vector3(0.16f, 0.14f, 0.06f), vestMat);
                if (rightLeg) AddSoldierDetail("KneePad_R", rightLeg, new Vector3(0f, -0.36f, 0.11f), new Vector3(0.16f, 0.14f, 0.06f), vestMat);

                GameObject marker = new GameObject("SilhouetteV2");
                marker.transform.SetParent(visualRoot, false);

                PrefabUtility.SaveAsPrefabAsset(contents, SoldierPrefab);
                Debug.Log("[Level01] Upgraded EnemySoldier_LowPoly silhouette (V2).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void AddSoldierDetail(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (mat) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void ConfigureSpline(SplineContainer container)
        {
            if (!container) throw new InvalidOperationException("ConvoySpline has no SplineContainer.");
            Spline spline = container.Spline;
            spline.Clear();
            foreach (Vector3 point in new[] { new Vector3(-42f, 0f, 190f), new Vector3(-42f, 0f, 150f),
                         new Vector3(-42f, 0f, 110f), new Vector3(-42f, 0f, 70f),
                         new Vector3(-42f, 0f, 36f), new Vector3(-41f, 0f, 26f),
                         new Vector3(-36f, 0f, 20f), new Vector3(-28f, 0f, 18f),
                         new Vector3(0f, 0f, 18f), new Vector3(14f, 0f, 18f),
                         new Vector3(28f, 0f, 18f), new Vector3(55f, 0f, 18f),
                         new Vector3(85f, 0f, 18f) })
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
                SerializedProperty snapProp = so.FindProperty("groundSnapOffset");
                if (snapProp != null) snapProp.floatValue = 0.055f;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (spline.Evaluate(progress, out float3 position, out float3 tangent, out float3 _))
                {
                    Vector3 world = OnGround((Vector3)position, 0.055f);
                    Vector3 forward = new Vector3(tangent.x, 0f, tangent.z);
                    vehicles[i].transform.SetPositionAndRotation(world,
                        forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward) : Quaternion.identity);
                    EditorUtility.SetDirty(vehicles[i].transform);
                }
                BuildVehicleHeadlights(vehicles[i]);
            }
        }

        private static void BuildVehicleHeadlights(ConvoyVehicle vehicle)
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
                            Vector3 localPt = vehicle.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                            if (!hasBounds) { localBounds = new Bounds(localPt, Vector3.zero); hasBounds = true; }
                            else localBounds.Encapsulate(localPt);
                        }
            }
            if (!hasBounds)
                localBounds = new Bounds(new Vector3(0f, 0.95f, 0f), new Vector3(2.1f, 1.9f, 4.5f));

            GameObject root = new GameObject("Hummer_Headlights");
            root.transform.SetParent(vehicle.transform, false);

            Material lensMat = UnlitColorMaterial("HeadlightLens", new Color(2.8f, 2.5f, 1.9f, 1f));
            Material tailMat = UnlitColorMaterial("TaillightLens", new Color(2.1f, 0.18f, 0.12f, 1f));
            Material beamMat = HeadlightBeamMaterial();
            Mesh beamMesh = BuildSearchlightBeamMesh("Headlight", 24f, 26f);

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
                lr.sharedMaterial = lensMat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;

                GameObject beam = new GameObject("Headlight_Beam_" + label, typeof(MeshFilter), typeof(MeshRenderer));
                beam.transform.SetParent(root.transform, false);
                beam.transform.localPosition = new Vector3(side * halfX, lampY, frontZ);
                beam.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
                beam.GetComponent<MeshFilter>().sharedMesh = beamMesh;
                MeshRenderer br = beam.GetComponent<MeshRenderer>();
                br.sharedMaterial = beamMat;
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                br.receiveShadows = false;
                br.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                br.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

                GameObject tail = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(tail.GetComponent<Collider>());
                tail.name = "Taillight_Lens_" + label;
                tail.transform.SetParent(root.transform, false);
                tail.transform.localPosition = new Vector3(side * halfX, lampY, rearZ);
                tail.transform.localScale = new Vector3(0.18f, 0.12f, 0.08f);
                MeshRenderer tr = tail.GetComponent<MeshRenderer>();
                tr.sharedMaterial = tailMat;
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;
            }

            GameObject spotGo = new GameObject("Hummer_HeadlightSpot", typeof(Light));
            spotGo.transform.SetParent(root.transform, false);
            spotGo.transform.localPosition = new Vector3(0f, lampY + 0.08f, frontZ + 0.05f);
            spotGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            Light spot = spotGo.GetComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 38f;
            spot.spotAngle = 54f;
            spot.innerSpotAngle = 22f;
            spot.intensity = 44f;
            spot.color = new Color(1f, 0.92f, 0.76f);
            spot.shadows = LightShadows.None;
            spot.renderMode = LightRenderMode.Auto;
            EditorUtility.SetDirty(vehicle.gameObject);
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
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(collider);
                ak = slot.AddComponent<WeaponItem>();
            }
            else
            {
                // Ensure existing AK74 model faces forward away from the camera.
                Transform model = ak.transform.Find("AK74");
                if (model) model.localRotation = Quaternion.Euler(0f, 180f, 0f);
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
            // Replace rainbow placeholder Crowbar colors with clean dark tactical steel.
            Transform crowbar = holder.Find("Weapon_Crowbar");
            if (crowbar)
            {
                Material steel = LevelMaterial("CrowbarSteel", new Color(0.24f, 0.26f, 0.29f, 1f), null, null, 0.42f, 0.3f);
                steel.SetFloat("_Metallic", 0.75f);
                EditorUtility.SetDirty(steel);
                foreach (MeshRenderer mr in crowbar.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = mr.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = steel;
                    mr.sharedMaterials = mats;
                    EditorUtility.SetDirty(mr);
                }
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
                TuneSoldierForMobileLevel1(soldier.GetComponent<EnemySoldierAI>(), 90f, 5.5f, 1.45f);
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
            Vector3[] positions = { new Vector3(106f, 0f, -26f), new Vector3(114f, 0f, -35f) };
            Vector2[][] patrols =
            {
                new[] { new Vector2(104f, -25f), new Vector2(110f, -24f) },
                new[] { new Vector2(111f, -33f), new Vector2(119f, -38f) }
            };
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject soldier = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                soldier.name = "ExtractionGuard_" + (i + 1);
                soldier.transform.SetPositionAndRotation(OnGround(positions[i], 0.08f),
                    Quaternion.Euler(0f, 245f, 0f));
                TuneSoldierForMobileLevel1(soldier.GetComponent<EnemySoldierAI>(), 90f, 5.5f, 1.45f);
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

        private static GameObject[] BuildAlarmReinforcements(Scene scene)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPrefab);
            if (!prefab) throw new InvalidOperationException("Enemy soldier prefab missing.");
            GameObject root = new GameObject("L01_AlarmReinforcements");
            SceneManager.MoveGameObjectToScene(root, scene);
            Vector3[] positions = { new Vector3(96f, 0f, -28f), new Vector3(102f, 0f, -32f) };
            GameObject[] list = new GameObject[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject soldier = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                soldier.name = "AlarmReinforcement_" + (i + 1);
                soldier.transform.SetPositionAndRotation(OnGround(positions[i], 0.08f), Quaternion.Euler(0f, 250f, 0f));
                EnemySoldierAI ai = soldier.GetComponent<EnemySoldierAI>();
                TuneSoldierForMobileLevel1(ai, 75f, 5.5f, 1.65f);
                if (ai) ai.SetAlarmGroupId("L01_Reinforcements");
                // Inactive during clean stealth so patrol target count stays 4; AlarmReinforcementController wakes them on alarm.
                soldier.SetActive(false);
                list[i] = soldier;
            }
            return list;
        }

        private static void TuneSoldierForMobileLevel1(EnemySoldierAI soldier, float maxHp, float dmgPerShot, float burstCd)
        {
            if (!soldier) return;
            SerializedObject so = new SerializedObject(soldier);
            SerializedProperty hp = so.FindProperty("maxHealth");
            if (hp != null) hp.floatValue = maxHp;
            SerializedProperty dmg = so.FindProperty("damagePerShot");
            if (dmg != null) dmg.floatValue = dmgPerShot;
            SerializedProperty cd = so.FindProperty("burstCooldown");
            if (cd != null) cd.floatValue = burstCd;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(soldier);
        }
    }
}
#endif
