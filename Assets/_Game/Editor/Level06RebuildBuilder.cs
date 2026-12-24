#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FpsGame.Gameplay;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Level 06 (Convoy + Infantry Ambush) — Option A Stylized Low-Poly Burnt Orange-Rose Sunset Valley.
    /// Keeps Player maxHealth=135f (TacticalPacingSetupBuilder), rebuilds dedicated NavMeshSurface_L06
    /// using PhysicsColliders, snaps all 5 EnemySoldierAI onto valid NavMesh, and adds headlights to both Hummers.
    /// </summary>
    public static class Level06RebuildBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Level06_ConvoyInfantry.unity";
        private const string RootName = "L06_Blockout";
        private const string MaterialFolder = "Assets/_Game/Materials/Level06";
        private static float _roadZ = 26f;

        public static StylizedTheme CreateTheme() => new StylizedTheme
        {
            Prefix = "L06",
            MaterialFolder = MaterialFolder,
            // Warm burnt orange-rose sunset desert valley
            SandColor = new Color(0.84f, 0.56f, 0.36f),
            SlopeColor = new Color(0.64f, 0.35f, 0.26f),
            RockSlopeColor = new Color(0.40f, 0.26f, 0.25f),
            HighRidgeColor = new Color(0.76f, 0.44f, 0.32f),
            ShadowTint = new Color(0.24f, 0.14f, 0.28f, 1f),
            RimColor = new Color(1.0f, 0.72f, 0.46f, 1f),
            RimStrength = 0.16f,

            SunEuler = new Vector3(14f, 134f, 0f),
            SunColor = new Color(1.0f, 0.72f, 0.48f),
            SunIntensity = 1.52f,
            FogColor = new Color(0.62f, 0.40f, 0.40f),
            FogStart = 48f,
            FogEnd = 195f,
            AmbientSky = new Color(0.36f, 0.34f, 0.60f),
            AmbientEquator = new Color(0.70f, 0.42f, 0.36f),
            AmbientGround = new Color(0.28f, 0.18f, 0.18f),

            SkyZenith = new Color(0.11f, 0.14f, 0.42f, 1f),
            SkyHorizon = new Color(0.95f, 0.48f, 0.36f, 1f),
            SkyGround = new Color(0.44f, 0.24f, 0.24f, 1f),
            SkySunColor = new Color(1.0f, 0.80f, 0.50f, 1f),
            SkyCloudTint = new Color(0.98f, 0.68f, 0.58f, 1f),
            SkySunSize = 0.0024f,
            SkySunGlow = 0.72f,
            SkyExposure = 0.96f,

            CloudTop = new Color(1.0f, 0.78f, 0.64f, 1f),
            CloudBottom = new Color(0.58f, 0.36f, 0.48f, 1f),

            MountainNear = new Color(0.50f, 0.28f, 0.30f),
            MountainInner = new Color(0.36f, 0.24f, 0.36f),
            MountainOuter = new Color(0.26f, 0.20f, 0.36f),

            RockA = new Color(0.54f, 0.34f, 0.28f),
            RockWarm = new Color(0.66f, 0.40f, 0.30f),
            RockDark = new Color(0.38f, 0.25f, 0.24f),
            DesertSage = new Color(0.40f, 0.38f, 0.26f),
            DryGrass = new Color(0.68f, 0.50f, 0.31f),
            DeadWood = new Color(0.36f, 0.26f, 0.20f),

            BloomIntensity = 0.34f,
            BloomThreshold = 0.98f,
            VignetteIntensity = 0.20f,
            PostExposure = 0.08f,
            Contrast = 14f,
            Saturation = 12f
        };

        public static float GroundHeight(float x, float z)
        {
            // Keep exact flat south overlook plateau (x:-9..9, z:-6..4.5) at y=2.0m
            if (Mathf.Abs(x) <= 9f && z >= -6f && z <= 4.5f)
                return 2.0f;

            // Keep wide valley combat floor & convoy highway completely flat at y=0
            float valleyFlatZ = Mathf.Abs(z - _roadZ) <= 13.5f ? 0f : 1f;
            float combatFlat = (Mathf.Abs(x) <= 22f && z >= 10f && z <= 39f) ? 0f : 1f;
            float flatFactor = valleyFlatZ * combatFlat;

            // Smooth walkable ramp north from player ridge down into the infantry valley (z=4.5..10.5)
            float ridgeX = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(9f, 18f, Mathf.Abs(x)));
            float ridgeZ = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(4.5f, 10.5f, z))
                         * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-16f, -6f, z));
            float ridge = 2.0f * ridgeX * ridgeZ;

            float sideWallX = Mathf.Clamp01(Mathf.InverseLerp(44f, 68f, Mathf.Abs(x)));
            float northWallZ = Mathf.Clamp01(Mathf.InverseLerp(41f, 62f, z));
            float southWallZ = Mathf.Clamp01(Mathf.InverseLerp(-14f, -34f, z));
            float edge = Mathf.Clamp01(Mathf.Max(sideWallX, Mathf.Max(northWallZ, southWallZ)));

            float relief = 1.0f + Mathf.Sin(x * 0.055f) * 0.45f + Mathf.Cos(z * 0.06f) * 0.45f;
            float ridges =
                StylizedLevelKit.RidgeBump(x, z, -66f, 38f, 24f, 30f, 14.5f, 14f) +
                StylizedLevelKit.RidgeBump(x, z, 66f, 38f, 24f, 30f, 15.0f, -14f) +
                StylizedLevelKit.RidgeBump(x, z, -24f, 62f, 32f, 20f, 15.5f, 6f) +
                StylizedLevelKit.RidgeBump(x, z, 28f, 62f, 32f, 20f, 14.5f, -6f) +
                StylizedLevelKit.RidgeBump(x, z, 0f, -44f, 44f, 20f, 12.0f, 0f);

            float h = ridge + (relief + ridges) * edge * flatFactor;
            // Guarantee zero bumps right under road corridor
            if (Mathf.Abs(z - _roadZ) <= 7.5f)
                h = 0f;

            float padLock = Mathf.Min(
                StylizedLevelKit.PadClearFactor(x, z, -24f, 42f, 8f, 13f),
                StylizedLevelKit.PadClearFactor(x, z, 26f, 42f, 8f, 13f));
            return Mathf.Max(0f, h * Mathf.Lerp(0.05f, 1f, padLock));
        }

        [MenuItem("MobileTacticalFPS/Level 06/Rebuild Stylized Valley")]
        public static void Rebuild()
        {
            Scene previous = SceneManager.GetActiveScene();
            string prevPath = previous.IsValid() ? previous.path : string.Empty;
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            try
            {
                Build(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[Level06Rebuild] Stylized sunset valley rebuilt cleanly.");
            }
            finally
            {
                if (!string.IsNullOrEmpty(prevPath) && prevPath != ScenePath && System.IO.File.Exists(prevPath))
                    EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);
            }
        }

        public static void RebuildHeadless()
        {
            try
            {
                Rebuild();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void Build(Scene scene)
        {
            StylizedTheme theme = CreateTheme();

            // Read ConvoySpline knots BEFORE retiring legacy Environment
            Vector3[] roadPts = ReadConvoyRoadPoints(out float avgRoadZ);
            _roadZ = avgRoadZ;
            Debug.Log($"[Level06Rebuild] Convoy road avgZ={_roadZ:F2}, pts={roadPts.Length}");

            StylizedLevelKit.RetireLegacyEnvironment(scene, RootName, "ForestSafetyGroundCollider", "Terrain_Continuous", "NavMeshSurface_L06");

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            Material coverMat = StylizedLevelKit.FlatMat(theme, "Cover", theme.CoverColor, 0.12f);
            Material trimMat = StylizedLevelKit.FlatMat(theme, "ConcreteTrim", theme.ConcreteTrim, 0.16f);
            Material steelMat = StylizedLevelKit.FlatMat(theme, "DarkSteel", theme.DarkSteel, 0.38f, 0.62f);
            Material woodMat = StylizedLevelKit.FlatMat(theme, "WeatheredWood", theme.Wood, 0.08f);
            Material roadMat = StylizedLevelKit.FlatMat(theme, "Road", theme.RoadColor, 0.18f);
            Material amberMat = StylizedLevelKit.FlatMat(theme, "GateAccent", new Color(0.92f, 0.56f, 0.18f), 0.18f);
            Material redMat = StylizedLevelKit.FlatMat(theme, "DangerCrimson", new Color(0.76f, 0.19f, 0.14f), 0.16f);
            Material bulbMat = StylizedLevelKit.UnlitMat(theme, "LanternBulb", new Color(2.6f, 1.65f, 0.85f, 1f));

            // 1. Faceted sunset valley terrain (84x84x2 = 42,336 verts < 65,535)
            StylizedLevelKit.BuildFacetedTerrain(root.transform, theme, -105f, -65f, 84, 72, 2.5f, GroundHeight);

            // 2. Elevated south overlook pad (zero z-fighting) + low front cover
            const float padTopY = 2.12f;
            StylizedLevelKit.BuildPropFoundation(root.transform, "Ridge_ConcretePad", 0f, 0.2f, 0f, 13f, 8.5f,
                (x, z) => 2.0f, roadMat, 0.12f);
            StylizedLevelKit.DecorativeBox(root.transform, "PadTrim_N", new Vector3(0f, padTopY + 0.012f, 4.25f), Quaternion.identity, new Vector3(12.6f, 0.024f, 0.22f), amberMat);
            StylizedLevelKit.BuildConcreteWall(root.transform, "Ridge_CoverW", -5.6f, 3.6f, new Vector3(2.0f, 0.68f, 0.56f), 0f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "Ridge_CoverE", 5.6f, 3.6f, new Vector3(2.0f, 0.68f, 0.56f), 0f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Ridge_Crate", StylizedLevelKit.Box003, -5.6f, 1.4f, 15f, (x, z) => padTopY, true);

            // 3. Clean matte asphalt highway along ConvoySpline
            StylizedLevelKit.BuildRoad(root.transform, theme, roadPts, 4.6f, (x, z) => 0.02f, addDashes: true);

            // 4. Midground tactical cover clusters (spaced cleanly around the 5 soldiers without blocking RPG arcs!)
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_NW", -12f, 14.2f, new Vector3(3.6f, 0.92f, 0.72f), 12f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_NE", 12.5f, 14.8f, new Vector3(3.6f, 0.92f, 0.72f), -12f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_MidW", -5.5f, 36.2f, new Vector3(3.8f, 1.25f, 0.76f), -8f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_MidE", 6.5f, 36.2f, new Vector3(3.8f, 1.25f, 0.76f), 8f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "CoverCrate_W", StylizedLevelKit.Box005, -14.2f, 15.2f, 22f, GroundHeight, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "CoverBarrel_E", StylizedLevelKit.Barrel005, 14.8f, 15.5f, -15f, GroundHeight, true);

            // 5. Foundation-padded tents, radio & perimeter searchlight watchtower (addSentry: false keeps 7 targets!)
            StylizedLevelKit.BuildPropFoundation(root.transform, "CampTentW_Pad", -24f, 42f, 16f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Camp_TentW", StylizedLevelKit.Tent002, -24f, 42f, 16f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "CampTentE_Pad", 26f, 42f, -18f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Camp_TentE", StylizedLevelKit.Tent010, 26f, 42f, -18f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "Radio_Pad", 17f, 40f, 14f, 4.8f, 7.8f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Valley_Radio", StylizedLevelKit.Radiostation001, 17f, 40f, 14f, GroundHeight, true, 1f, -0.04f);

            GameObject watchtower = StylizedLevelKit.BuildWatchtower(root.transform, theme, "Valley_Watchtower", "A",
                -30f, 38f, 138f, GroundHeight,
                addSearchlight: true, range: 52f, spotAngle: 26f, intensity: 65f,
                traverseSpeed: 0.36f, endDwell: 0.7f, startPhase: 0.15f,
                scanXZ: new[] { new Vector2(-14f, 24f), new Vector2(12f, 28f) },
                addSentry: true, sentryLocalFace: Vector3.forward);
            WatchtowerSentry sentry = watchtower ? watchtower.GetComponentInChildren<WatchtowerSentry>(true) : null;
            if (sentry)
            {
                sentry.ConfigureCombat(60f, 68f, 5.0f, 0.95f, 2.5f, 2, 4.5f, true);
                EditorUtility.SetDirty(sentry);
            }

            // Continuous utility line north of highway
            float poleZ = _roadZ + 8.5f;
            Vector2[] poles = {
                new Vector2(-60f, poleZ), new Vector2(-36f, poleZ), new Vector2(-12f, poleZ),
                new Vector2(12f, poleZ), new Vector2(36f, poleZ), new Vector2(60f, poleZ)
            };
            StylizedLevelKit.BuildContinuousUtilityLine(root.transform, "PowerPole", poles, GroundHeight,
                woodMat, steelMat, out Vector3[] leftIns, out Vector3[] rightIns);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_Radio", leftIns[3],
                new Vector3(17f, GroundHeight(17f, 40f) + 2.55f, 40f), 0.7f, steelMat);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_Tower", rightIns[1],
                new Vector3(-30f, GroundHeight(-30f, 38f) + 9.6f, 38f), 0.9f, steelMat);

            // Warning signboards
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_W", -20f, _roadZ - 7.0f, 12f, GroundHeight, steelMat, amberMat, redMat);
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_E", 20f, _roadZ - 7.0f, -12f, GroundHeight, steelMat, amberMat, redMat);

            // 6. Sunset rocks, dead pines, cacti & desert scrub (zero green trees/shrubs!)
            var rocks = new (float x, float z, Vector3 s, float yaw, float tilt)[]
            {
                (-38f, 14f, new Vector3(3.2f, 1.6f, 2.5f), 25f, 6f),
                (38f, 14f, new Vector3(3.1f, 1.5f, 2.4f), -42f, -5f),
                (-46f, 44f, new Vector3(3.8f, 1.9f, 3.0f), 68f, 5f),
                (46f, 44f, new Vector3(3.6f, 1.8f, 2.8f), -75f, -6f),
                (-16f, -6f, new Vector3(2.8f, 1.4f, 2.2f), 40f, 4f),
                (16f, -6f, new Vector3(2.8f, 1.4f, 2.2f), -35f, -5f),
                (0f, 48f, new Vector3(3.6f, 1.8f, 2.8f), 15f, 5f)
            };
            for (int i = 0; i < rocks.Length; i++)
                StylizedLevelKit.PlaceGroundedRock(root.transform, theme, $"ValleyRock_{i}",
                    StylizedLevelKit.GenericRock, rocks[i].x, rocks[i].z, rocks[i].yaw, rocks[i].tilt, rocks[i].s, GroundHeight, true);

            Vector2[] deadPines = {
                new Vector2(-34f, 12f), new Vector2(34f, 12f), new Vector2(-42f, 36f),
                new Vector2(42f, 36f), new Vector2(-18f, 46f), new Vector2(12f, 46f),
                new Vector2(-22f, -4f), new Vector2(22f, -4f)
            };
            for (int i = 0; i < deadPines.Length; i++)
                StylizedLevelKit.PlaceDeadPine(root.transform, theme, $"DeadPine_{i}",
                    deadPines[i].x, deadPines[i].y, i * 51f, 0.88f + (i % 3) * 0.12f, GroundHeight);

            Vector2[] clusters = {
                new Vector2(-18f, 12f), new Vector2(18f, 12f), new Vector2(-28f, 16f),
                new Vector2(28f, 16f), new Vector2(-16f, 36f), new Vector2(16f, 36f)
            };
            for (int i = 0; i < clusters.Length; i++)
                StylizedLevelKit.PlaceDesertCluster(root.transform, theme, i, clusters[i].x, clusters[i].y, GroundHeight);

            // 7. Warm sunset lanterns
            GameObject lanterns = new GameObject("Camp_Lanterns");
            lanterns.transform.SetParent(root.transform, false);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_RidgeW", -6.0f, -3.2f, 2.2f, 12f, 3.0f, new Color(1f, 0.72f, 0.36f), (x, z) => padTopY, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_RidgeE", 6.0f, -3.2f, 2.2f, 12f, 3.0f, new Color(1f, 0.72f, 0.36f), (x, z) => padTopY, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_Radio", 20.5f, 38.5f, 2.4f, 14f, 3.6f, new Color(1f, 0.76f, 0.42f), GroundHeight, steelMat, bulbMat);

            // 8. Sunset horizon ridges, 3D clouds, ambience, lighting & perimeter bounds (Layer 2)
            Vector2 horizonCenter = new Vector2(0f, 24f);
            StylizedLevelKit.BuildHorizonMountains(root.transform, theme, horizonCenter, 130f, 185f, 250f, 0.96f);
            StylizedLevelKit.BuildStylizedSkyClouds(root.transform, theme, horizonCenter, 14, 125f, 76f, 0.96f);
            StylizedLevelKit.BuildAmbience(root.transform, theme, 0.16f);
            StylizedLevelKit.ConfigureLightingAndSkybox(root.transform, theme);
            StylizedLevelKit.BuildPerimeterBounds(root.transform, -44f, 44f, -12f, 44f, 22f);

            // 9. Add headlights to both convoy Hummers
            ConvoyVehicle[] vehicles = UnityEngine.Object.FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (ConvoyVehicle v in vehicles)
            {
                StylizedLevelKit.BuildVehicleHeadlights(v, theme, 48f);
                EditorUtility.SetDirty(v.gameObject);
            }

            // 10. Snap Player cleanly onto ridge pad (NEVER change maxHealth from 135f!)
            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            if (player)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                player.transform.SetPositionAndRotation(new Vector3(0f, padTopY + 0.04f, 0.80f), Quaternion.identity);
                if (cc) cc.enabled = true;
                EditorUtility.SetDirty(player.transform);
            }

            // 11. Destroy prior MissionFlow_L06 (including prior reinforcement clones) BEFORE discovering initial 5 soldiers
            var (seq, pres, _) = MissionFlowKit.SetupSequenceAndHud(scene, "MissionFlow_L06", out Transform flowRoot);

            // 12. Dedicated NavMeshSurface_L06 (PhysicsColliders) baked AFTER terrain & props!
            GameObject nmsGo = new GameObject("NavMeshSurface_L06");
            nmsGo.transform.SetParent(root.transform, false);
            NavMeshSurface nms = nmsGo.AddComponent<NavMeshSurface>();
            nms.collectObjects = CollectObjects.All;
            nms.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nms.BuildNavMesh();

            EnemySoldierAI[] allFoundSoldiers = UnityEngine.Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var initialSoldierList = new List<EnemySoldierAI>();
            foreach (EnemySoldierAI s in allFoundSoldiers)
            {
                if (!s || s.name.StartsWith("L06_Reinf_", StringComparison.Ordinal)) continue;
                initialSoldierList.Add(s);
            }
            initialSoldierList.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            EnemySoldierAI[] soldiers = initialSoldierList.ToArray();

            foreach (EnemySoldierAI s in soldiers)
            {
                if (NavMesh.SamplePosition(s.transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    s.transform.position = hit.position;
                    EditorUtility.SetDirty(s.transform);
                }

                SerializedObject sSo = new SerializedObject(s);
                SerializedProperty dmgProp = sSo.FindProperty("damagePerShot");
                if (dmgProp != null) dmgProp.floatValue = 6.0f;
                SerializedProperty cdProp = sSo.FindProperty("burstCooldown");
                if (cdProp != null) cdProp.floatValue = 1.55f;
                sSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(s);
                Debug.Log($"[Level06Rebuild] Soldier {s.name} pos={s.transform.position}");
            }

            Array.Sort(vehicles, (a, b) => string.CompareOrdinal(a.name, b.name));

            // 13. Pre-place 2 inactive alarm reinforcement soldiers east on baked NavMesh (TotalTargets stays 7!)
            var reinfList = new List<GameObject>();
            if (soldiers.Length > 0)
            {
                GameObject reinfRoot = new GameObject("L06_Reinforcements");
                reinfRoot.transform.SetParent(flowRoot, false);
                Vector3[] reinfSpawnPositions =
                {
                    new Vector3(31f, 0f, _roadZ - 3.5f),
                    new Vector3(34f, 0f, _roadZ + 4.5f)
                };
                EnemySoldierAI template = soldiers[0];
                for (int i = 0; i < reinfSpawnPositions.Length; i++)
                {
                    GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, reinfRoot.transform);
                    clone.name = $"L06_Reinf_{i + 1}";
                    Vector3 pos = reinfSpawnPositions[i];
                    pos.y = GroundHeight(pos.x, pos.z);
                    if (NavMesh.SamplePosition(pos, out NavMeshHit rHit, 8f, NavMesh.AllAreas))
                        pos = rHit.position;

                    Vector3 lookDir = new Vector3(-pos.x, 0f, -pos.z);
                    if (lookDir.sqrMagnitude < 0.001f) lookDir = Vector3.left;
                    clone.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookDir.normalized, Vector3.up));

                    NavMeshAgent rAgent = clone.GetComponent<NavMeshAgent>();
                    if (rAgent) rAgent.enabled = true;

                    EnemySoldierAI rAi = clone.GetComponent<EnemySoldierAI>();
                    if (rAi)
                    {
                        SerializedObject rSo = new SerializedObject(rAi);
                        SerializedProperty nameProp = rSo.FindProperty("targetDisplayName");
                        if (nameProp != null) nameProp.stringValue = "Takviye Asker";
                        SerializedProperty hpProp = rSo.FindProperty("maxHealth");
                        if (hpProp != null) hpProp.floatValue = 75f;
                        SerializedProperty rDmgProp = rSo.FindProperty("damagePerShot");
                        if (rDmgProp != null) rDmgProp.floatValue = 5.5f;
                        SerializedProperty rCdProp = rSo.FindProperty("burstCooldown");
                        if (rCdProp != null) rCdProp.floatValue = 1.75f;
                        SerializedProperty wpProp = rSo.FindProperty("patrolWaypoints");
                        if (wpProp != null) wpProp.arraySize = 0;
                        rSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(rAi);
                    }

                    clone.SetActive(false);
                    EditorUtility.SetDirty(clone);
                    reinfList.Add(clone);
                    Debug.Log($"[Level06Rebuild] Reinforcement {clone.name} pos={pos} (inactive)");
                }
            }

            // 14. Wire AlarmReinforcementController, ConvoyAmbushDirector, and 3-phase MissionSequenceController
            GameObject missionGo = seq.gameObject;
            AlarmReinforcementController reinf = missionGo.GetComponent<AlarmReinforcementController>();
            if (!reinf) reinf = missionGo.AddComponent<AlarmReinforcementController>();
            reinf.Configure(reinfList.ToArray(), 2.2f);
            reinf.ConfigureDetails(
                "L06_Reinforcements",
                "Komuta: Alarm verildi! Doğudan takviye birlikler vadiye iniyor.",
                "ALARM · DOĞUDAN TAKVİYE GELİYOR",
                MissionFlowKit.LoadVoice("level06_reinforcements.wav"),
                maxHp: 75f,
                damagePerShot: 5.5f,
                burstCooldown: 1.75f);
            EditorUtility.SetDirty(reinf);

            ConvoyAmbushDirector ambush = missionGo.GetComponent<ConvoyAmbushDirector>();
            if (!ambush) ambush = missionGo.AddComponent<ConvoyAmbushDirector>();
            ambush.Configure(
                vehicles,
                panicMultiplier: 1.65f,
                panicClip: MissionFlowKit.LoadVoice("level06_convoy.wav"),
                announcement: null,
                threatBanner: null,
                reinforcements: reinf,
                returnFire: true,
                returnDamage: 4.5f,
                returnInterval: 2.1f);
            EditorUtility.SetDirty(ambush);

            Vector3 focusPos = new Vector3(0f, 1.6f, _roadZ - 4f);
            if (soldiers.Length > 0)
            {
                Vector3 sum = Vector3.zero;
                foreach (EnemySoldierAI s in soldiers)
                    sum += s.transform.position;
                Vector3 avg = sum / soldiers.Length;
                focusPos = new Vector3(avg.x, Mathf.Max(1.6f, avg.y + 1.4f), Mathf.Lerp(avg.z, _roadZ, 0.45f));
            }
            Transform focusTarget = MissionFlowKit.CreateFocusPoint(flowRoot, "Focus_ValleyRoad", focusPos);
            Transform observeLocation = player ? player.transform : focusTarget;

            MissionPhase[] phases =
            {
                new MissionPhase
                {
                    objective = "GÜN BATIMI VADİSİNİ GÖZLE",
                    kind = MissionPhaseKind.Observe,
                    location = observeLocation,
                    observationTarget = focusTarget,
                    autoAdvanceAfterFocus = true,
                    lockUntilRadioEnds = true,
                    cameraFocusSeconds = 2.2f,
                    holdSeconds = 0.25f,
                    radioClip = MissionFlowKit.LoadVoice("level06_observe.wav"),
                    radioSubtitle = "Komuta: Gün batımı vadisini tara. Piyade birliği ve zırhlı konvoy yol üzerinde.",
                    subtitleSeconds = 5.0f
                },
                new MissionPhase
                {
                    objective = "VADİ PİYADESİNİ TEMİZLE",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = Array.ConvertAll(soldiers, s => (MonoBehaviour)s),
                    radioClip = MissionFlowKit.LoadVoice("level06_infantry.wav"),
                    radioSubtitle = "Önce vadi piyadesini temizle ve siperleri kullan.",
                    subtitleSeconds = 4.5f
                },
                new MissionPhase
                {
                    objective = "ZIRHLI KONVOYU İMHA ET",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = Array.ConvertAll(vehicles, v => (MonoBehaviour)v),
                    radioClip = MissionFlowKit.LoadVoice("level06_convoy.wav"),
                    radioSubtitle = "Şimdi zırhlı konvoyu roketle durdur. Kaçmalarına izin verme.",
                    subtitleSeconds = 5.0f
                }
            };
            seq.Configure(phases);
            EditorUtility.SetDirty(seq);
            EditorUtility.SetDirty(pres);
            EditorUtility.SetDirty(missionGo);

            Debug.Log($"[Level06Rebuild] Summary: convoy={vehicles.Length}, soldiers={soldiers.Length}, reinforcements={reinfList.Count}, sentry={(sentry ? "on" : "off")}, navMeshBaked=true");
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Vector3[] ReadConvoyRoadPoints(out float avgZ)
        {
            var pts = new List<Vector3>();
            GameObject spGo = GameObject.Find("ConvoySpline");
            SplineContainer sc = spGo ? spGo.GetComponent<SplineContainer>() : null;
            if (sc && sc.Spline != null && sc.Spline.Count >= 2)
            {
                float sumZ = 0f;
                for (int i = 0; i < sc.Spline.Count; i++)
                {
                    Vector3 wp = sc.transform.TransformPoint(sc.Spline[i].Position);
                    pts.Add(new Vector3(wp.x, 0f, wp.z));
                    sumZ += wp.z;
                }
                avgZ = sumZ / pts.Count;
                // Extend straight ends to blend cleanly behind canyon edges
                Vector3 d0 = (pts[0] - pts[1]).normalized;
                Vector3 d1 = (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized;
                pts.Insert(0, pts[0] + d0 * 28f);
                pts.Add(pts[pts.Count - 1] + d1 * 28f);
                return pts.ToArray();
            }
            avgZ = 26f;
            return new[] { new Vector3(-76f, 0f, 26f), new Vector3(0f, 0f, 26f), new Vector3(76f, 0f, 26f) };
        }
    }
}
#endif
