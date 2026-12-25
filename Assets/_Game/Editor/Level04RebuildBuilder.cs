#if UNITY_EDITOR
using System;
using FpsGame.Gameplay;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Level 04 (Helicopter Down) — V3 Ultra-Detail Stylized Low-Poly Afternoon Red Canyon.
    /// Player holds a high ridge overlooking a wide red-sandstone canyon gorge framed by towering
    /// mesas while Target_Helicopter_001 orbits cleanly overhead on its closed Catmull-Rom loop (y=22.7..27.8m).
    /// </summary>
    public static class Level04RebuildBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Level04_HelicopterDown.unity";
        private const string RootName = "L04_Blockout";
        private const string MaterialFolder = "Assets/_Game/Materials/Level04";

        public static StylizedTheme CreateTheme() => new StylizedTheme
        {
            Prefix = "L04",
            MaterialFolder = MaterialFolder,
            // Warm afternoon red-copper canyon sandstone palette
            SandColor = new Color(0.86f, 0.58f, 0.38f),
            SlopeColor = new Color(0.68f, 0.34f, 0.22f),
            RockSlopeColor = new Color(0.45f, 0.27f, 0.22f),
            HighRidgeColor = new Color(0.79f, 0.44f, 0.28f),
            ShadowTint = new Color(0.24f, 0.16f, 0.28f, 1f),
            RimColor = new Color(1.0f, 0.78f, 0.48f, 1f),
            RimStrength = 0.14f,

            SunEuler = new Vector3(32f, 138f, 0f),
            SunColor = new Color(1.0f, 0.86f, 0.64f),
            SunIntensity = 1.68f,
            FogColor = new Color(0.64f, 0.49f, 0.44f),
            FogStart = 66f,
            FogEnd = 240f,
            AmbientSky = new Color(0.38f, 0.50f, 0.78f),
            AmbientEquator = new Color(0.66f, 0.48f, 0.38f),
            AmbientGround = new Color(0.32f, 0.21f, 0.17f),

            SkyZenith = new Color(0.11f, 0.28f, 0.66f, 1f),
            SkyHorizon = new Color(0.92f, 0.62f, 0.42f, 1f),
            SkyGround = new Color(0.50f, 0.30f, 0.24f, 1f),
            SkySunColor = new Color(1.0f, 0.90f, 0.66f, 1f),
            SkyCloudTint = new Color(0.98f, 0.80f, 0.66f, 1f),
            SkySunSize = 0.0024f,
            SkySunGlow = 0.60f,
            SkyExposure = 0.94f,

            CloudTop = new Color(1.0f, 0.89f, 0.76f, 1f),
            CloudBottom = new Color(0.72f, 0.52f, 0.52f, 1f),

            MountainNear = new Color(0.58f, 0.34f, 0.28f),
            MountainInner = new Color(0.46f, 0.30f, 0.34f),
            MountainOuter = new Color(0.36f, 0.30f, 0.42f),

            RockA = new Color(0.58f, 0.35f, 0.26f),
            RockWarm = new Color(0.68f, 0.42f, 0.29f),
            RockDark = new Color(0.42f, 0.28f, 0.24f),
            DesertSage = new Color(0.42f, 0.43f, 0.27f),
            DryGrass = new Color(0.70f, 0.55f, 0.33f),
            DeadWood = new Color(0.40f, 0.29f, 0.21f),

            BloomIntensity = 0.30f,
            BloomThreshold = 1.04f,
            VignetteIntensity = 0.18f,
            PostExposure = 0.06f,
            Contrast = 12f,
            Saturation = 11f
        };

        public static float GroundHeight(float x, float z)
        {
            // Flat elevated south command plateau for Player (y=4.0m, expanded x:-14.5..14.5, z:-7.0..5.5)
            float ridgeX = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(16f, 28f, Mathf.Abs(x)));
            float ridgeZ = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(6.2f, 15.5f, z))
                         * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-21f, -11.5f, z));
            float plateau = 4.0f * ridgeX * ridgeZ;

            // Keep wide open canyon basin directly under helicopter loop (x:-54..110, z:14..88)
            float basinClearX = Mathf.Clamp01(Mathf.InverseLerp(52f, 76f, Mathf.Abs(x - 28f)));
            float basinClearZ = Mathf.Clamp01(Mathf.InverseLerp(34f, 52f, Mathf.Abs(z - 52f)));
            float canyonEdge = Mathf.Clamp01(Mathf.Max(basinClearX, basinClearZ));

            float relief = 0.6f + Mathf.Sin(x * 0.045f) * 0.35f + Mathf.Cos(z * 0.055f) * 0.35f;
            float walls =
                StylizedLevelKit.RidgeBump(x, z, -78f, 48f, 28f, 38f, 18.0f, 8f) +
                StylizedLevelKit.RidgeBump(x, z, 132f, 48f, 30f, 42f, 19.5f, -10f) +
                StylizedLevelKit.RidgeBump(x, z, 28f, 118f, 68f, 26f, 21.0f, 0f) +
                StylizedLevelKit.RidgeBump(x, z, -44f, 108f, 34f, 26f, 16.5f, 18f) +
                StylizedLevelKit.RidgeBump(x, z, 96f, 108f, 34f, 26f, 17.5f, -18f) +
                StylizedLevelKit.RidgeBump(x, z, -52f, -34f, 32f, 26f, 12.5f, -12f) +
                StylizedLevelKit.RidgeBump(x, z, 48f, -34f, 34f, 26f, 13.0f, 12f) +
                StylizedLevelKit.RidgeBump(x, z, 0f, -58f, 46f, 22f, 14.0f, 0f);

            float h = plateau + (relief + walls) * canyonEdge;
            float strata = -0.45f * Mathf.Sin(h * 1.15f) * Mathf.Clamp01((h - 4.5f) / 4.0f);

            // Keep valley camp & V3 compound pads crisp and flat
            float padLock = Mathf.Min(
                Mathf.Min(
                    Mathf.Min(
                        StylizedLevelKit.PadClearFactor(x, z, -18f, 36f, 9f, 15f),
                        StylizedLevelKit.PadClearFactor(x, z, 46f, 42f, 9f, 15f)),
                    Mathf.Min(
                        StylizedLevelKit.PadClearFactor(x, z, 16f, 26f, 8f, 13f),
                        StylizedLevelKit.PadClearFactor(x, z, 68f, 52f, 8f, 14f))),
                Mathf.Min(
                    Mathf.Min(
                        StylizedLevelKit.PadClearFactor(x, z, -26f, 26f, 8f, 14f),
                        StylizedLevelKit.PadClearFactor(x, z, 34f, 66f, 9f, 14f)),
                    Mathf.Min(
                        StylizedLevelKit.PadClearFactor(x, z, 54f, 72f, 9f, 15f),
                        StylizedLevelKit.PadClearFactor(x, z, 80f, 68f, 6f, 11f))));
            // Also ensure exact flat y=4.0 well past the expanded 29x12.5m player slab & corners
            if (Mathf.Abs(x) <= 16.5f && z >= -10.0f && z <= 7.8f)
                return 4.0f;

            return Mathf.Max(0f, (h + strata) * Mathf.Lerp(0.05f, 1f, padLock));
        }

        [MenuItem("MobileTacticalFPS/Level 04/Rebuild Stylized Canyon")]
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
                Debug.Log("[Level04Rebuild] V3 Ultra-Detail stylized afternoon red canyon rebuilt cleanly.");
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
            StylizedLevelKit.RetireLegacyEnvironment(scene, RootName, "ForestSafetyGroundCollider", "Terrain_Continuous");

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            Material coverMat = StylizedLevelKit.FlatMat(theme, "Cover", theme.CoverColor, 0.12f);
            Material trimMat = StylizedLevelKit.FlatMat(theme, "ConcreteTrim", theme.ConcreteTrim, 0.16f);
            Material steelMat = StylizedLevelKit.FlatMat(theme, "DarkSteel", theme.DarkSteel, 0.38f, 0.62f);
            Material woodMat = StylizedLevelKit.FlatMat(theme, "WeatheredWood", theme.Wood, 0.08f);
            Material pathMat = StylizedLevelKit.FlatMat(theme, "Path", theme.PathColor, 0.06f);
            Material roadMat = StylizedLevelKit.FlatMat(theme, "Road", theme.RoadColor, 0.18f);
            Material amberMat = StylizedLevelKit.FlatMat(theme, "GateAccent", new Color(0.90f, 0.56f, 0.16f), 0.18f);
            Material redMat = StylizedLevelKit.FlatMat(theme, "DangerCrimson", new Color(0.76f, 0.19f, 0.14f), 0.16f);
            Material bulbMat = StylizedLevelKit.UnlitMat(theme, "LanternBulb", new Color(2.4f, 1.7f, 0.9f, 1f));
            Material beaconMat = StylizedLevelKit.UnlitMat(theme, "AviationBeaconRed", new Color(3.2f, 0.35f, 0.22f, 1f));
            Material sandbagMat = StylizedLevelKit.FlatMat(theme, "Sandbag", new Color(0.68f, 0.56f, 0.39f), 0.04f);
            Material oliveMat = StylizedLevelKit.FlatMat(theme, "OliveDrab", new Color(0.32f, 0.36f, 0.25f), 0.14f);
            Material rustMat = StylizedLevelKit.FlatMat(theme, "ContainerRust", new Color(0.64f, 0.31f, 0.20f), 0.20f);
            Material slateMat = StylizedLevelKit.FlatMat(theme, "ContainerSlate", new Color(0.28f, 0.35f, 0.42f), 0.22f);
            Material tankMat = StylizedLevelKit.FlatMat(theme, "FuelTank", new Color(0.76f, 0.72f, 0.65f), 0.26f, 0.32f);
            Material tarpMat = StylizedLevelKit.FlatMat(theme, "CamoTarp", new Color(0.54f, 0.46f, 0.33f), 0.06f);
            Material solarMat = StylizedLevelKit.FlatMat(theme, "SolarPanel", new Color(0.11f, 0.18f, 0.32f), 0.68f, 0.42f);
            Material charredMat = StylizedLevelKit.FlatMat(theme, "CharredSteel", new Color(0.18f, 0.16f, 0.15f), 0.12f, 0.35f);
            Material rockMatA = StylizedLevelKit.FlatMat(theme, "RockA", theme.RockA, 0.08f);
            Material rockMatWarm = StylizedLevelKit.FlatMat(theme, "RockWarm", theme.RockWarm, 0.08f);
            Material rockMatDark = StylizedLevelKit.FlatMat(theme, "RockDark", theme.RockDark, 0.08f);
            Material dryGrassMat = StylizedLevelKit.FlatMat(theme, "DryGrass", theme.DryGrass, 0.04f);
            Material deadWoodMat = StylizedLevelKit.FlatMat(theme, "DeadWood", theme.DeadWood, 0.06f);

            // 1. Wide faceted red canyon terrain (84x84x2 = 42,336 verts < 65,535)
            // Covers x: -102..150, z: -78..148 -> frames entire helicopter loop (x:-51..108, z:13.5..88.5)
            StylizedLevelKit.BuildFacetedTerrain(root.transform, theme, -102f, -78f, 84, 84, 3.0f, GroundHeight);

            // 2. Expanded elevated south command ridge slab (x:-14.5..14.5, z:-7.0..5.5) & 3 fighting positions
            const float padTopY = 4.18f;
            StylizedLevelKit.BuildPropFoundation(root.transform, "Ridge_ConcretePad", 0f, -0.75f, 0f, 29f, 12.5f,
                (x, z) => 4.0f, roadMat, 0.18f);
            StylizedLevelKit.DecorativeBox(root.transform, "RidgeTrim_N", new Vector3(0f, padTopY + 0.015f, 5.28f), Quaternion.identity, new Vector3(28.6f, 0.03f, 0.25f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "RidgeTrim_S", new Vector3(0f, padTopY + 0.015f, -6.78f), Quaternion.identity, new Vector3(28.6f, 0.03f, 0.25f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "RidgeTrim_W", new Vector3(-14.28f, padTopY + 0.015f, -0.75f), Quaternion.identity, new Vector3(0.25f, 0.03f, 12.2f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "RidgeTrim_E", new Vector3(14.28f, padTopY + 0.015f, -0.75f), Quaternion.identity, new Vector3(0.25f, 0.03f, 12.2f), amberMat);

            // Position 1 (Center): stepped command parapet — clean standing fire over 0.95m lip, 1.28m wings shield without clipping angled RPG shots
            StylizedLevelKit.BuildTacticalStepParapet(root.transform, "Ridge_FrontParapet", 0f, 4.7f, 0f, 8.0f, 0.95f, 1.28f,
                (x, z) => padTopY, coverMat, trimMat, steelMat);

            // Position 2 (West RPG cover lane)
            StylizedLevelKit.BuildConcreteWall(root.transform, "Ridge_CoverW", -8.4f, 2.8f, new Vector3(3.8f, 1.32f, 0.78f), 24f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "Ridge_CoverW_Flank", -12.6f, 1.6f, new Vector3(2.8f, 1.35f, 0.72f), 65f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Ridge_RpgNest_W", -10.8f, 4.2f, 14f, 2.9f, true, (x, z) => padTopY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Ridge_AmmoCrate", StylizedLevelKit.Box003, -7.2f, 0.4f, 15f, (x, z) => padTopY, true);

            // Position 3 (East flanking sandbag nest)
            StylizedLevelKit.BuildConcreteWall(root.transform, "Ridge_CoverE", 8.4f, 2.8f, new Vector3(3.8f, 1.32f, 0.78f), -24f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "Ridge_CoverE_Flank", 12.6f, 1.6f, new Vector3(2.8f, 1.35f, 0.72f), -65f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Ridge_RpgNest_E", 10.8f, 4.2f, -14f, 2.9f, true, (x, z) => padTopY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Ridge_Barrel", StylizedLevelKit.Barrel005, 7.2f, 0.4f, -20f, (x, z) => padTopY, true);

            // 2 rear-flank overhead cover bays shielding against helicopter strafing runs (open front sightline north toward canyon/loop)
            StylizedLevelKit.BuildOverheadCoverBay(root.transform, "Ridge_OverheadBay_W", -10.6f, -4.4f, 10f, 5.4f, 3.8f, 3.0f,
                (x, z) => padTopY, steelMat, steelMat, coverMat, openFront: true);
            StylizedLevelKit.BuildOverheadCoverBay(root.transform, "Ridge_OverheadBay_E", 10.6f, -4.4f, -10f, 5.4f, 3.8f, 3.0f,
                (x, z) => padTopY, steelMat, steelMat, coverMat, openFront: true);

            // Rear supply depots & expanded corner flood masts
            StylizedLevelKit.BuildSupplyDepotCluster(root.transform, "Ridge_RearSupply_W", -5.8f, -4.6f, 16f, (x, z) => padTopY, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(root.transform, "Ridge_RearSupply_E", 5.8f, -4.6f, -16f, (x, z) => padTopY, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildTacticalSpotlightMast(root.transform, "Ridge_FloodMast_W", -13.6f, -6.1f, -35f, 5.4f, (x, z) => padTopY, trimMat, steelMat, bulbMat, addPointLight: false);
            StylizedLevelKit.BuildTacticalSpotlightMast(root.transform, "Ridge_FloodMast_E", 13.6f, -6.1f, 35f, 5.4f, (x, z) => padTopY, trimMat, steelMat, bulbMat, addPointLight: false);

            // Warning signboards framing the expanded ridge drop-off
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_W", -16.5f, 6.0f, 15f, GroundHeight, steelMat, amberMat, redMat);
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_E", 16.5f, 6.0f, -15f, GroundHeight, steelMat, amberMat, redMat);

            // 3. Curved Chaikin canyon floor trail kept cleanly inside the flat valley floor beside tent pads
            StylizedLevelKit.BuildChaikinStrip(root.transform, theme, "Canyon_FloorTrail", new[] {
                new Vector3(-52f, 0f, 46f),
                new Vector3(-22f, 0f, 43f),
                new Vector3(14f, 0f, 38f),
                new Vector3(42f, 0f, 52f),
                new Vector3(72f, 0f, 44f),
                new Vector3(92f, 0f, 46f)
            }, 4.0f, GroundHeight, pathMat);

            // 4. Valley military camp underneath helicopter flight oval (strong depth & scale cues)
            StylizedLevelKit.BuildPropFoundation(root.transform, "Valley_TentAPad", -18f, 34f, 18f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Valley_TentA", StylizedLevelKit.Tent002, -18f, 34f, 18f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "Valley_TentBPad", 48f, 38f, -20f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Valley_TentB", StylizedLevelKit.Tent010, 48f, 38f, -20f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "Valley_RadioPad", 16f, 26f, 12f, 4.8f, 7.8f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Valley_Radio", StylizedLevelKit.Radiostation001, 16f, 26f, 12f, GroundHeight, true, 1f, -0.04f);

            // Perimeter watchtower with afternoon searchlight sweep, blinking aviation beacon and sentry
            // (WatchtowerSentry implements IDamageable only, not IMissionTarget, so TotalTargets stays 1)
            GameObject watchtower = StylizedLevelKit.BuildWatchtower(root.transform, theme, "Valley_Watchtower", "A",
                68f, 52f, 235f, GroundHeight,
                addSearchlight: true, range: 95f, spotAngle: 20f, intensity: 28f,
                traverseSpeed: 7.5f, endDwell: 1.6f, startPhase: 0.4f,
                scanXZ: new[]
                {
                    new Vector2(18f, 30f),
                    new Vector2(40f, 42f),
                    new Vector2(54f, 46f)
                },
                addSentry: true, sentryLocalFace: Vector3.forward);
            WatchtowerSentry sentry = watchtower ? watchtower.GetComponentInChildren<WatchtowerSentry>(true) : null;
            if (sentry)
            {
                sentry.ConfigureCombat(hp: 65f, range: 95f, dmg: 4.5f, reaction: 1.0f,
                    burstCd: 2.8f, shots: 2, spread: 4.8f, autonomous: true);
                SerializedObject sentrySo = new SerializedObject(sentry);
                sentrySo.FindProperty("maxHealth").floatValue = 65f;
                sentrySo.FindProperty("fireRange").floatValue = 95f;
                sentrySo.FindProperty("damagePerShot").floatValue = 4.5f;
                sentrySo.FindProperty("reactionDelay").floatValue = 1.0f;
                sentrySo.FindProperty("burstCooldown").floatValue = 2.8f;
                sentrySo.FindProperty("shotsPerBurst").intValue = 2;
                sentrySo.FindProperty("shotSpreadDegrees").floatValue = 4.8f;
                sentrySo.FindProperty("autonomousWithoutEncounter").boolValue = true;
                sentrySo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(sentry);
            }

            // Unbroken utility powerline across the canyon floor (well below helicopter y=22.7..27.8m)
            Vector2[] poles = {
                new Vector2(-42f, 58f), new Vector2(-12f, 58f), new Vector2(18f, 58f),
                new Vector2(48f, 58f), new Vector2(78f, 58f), new Vector2(98f, 58f)
            };
            StylizedLevelKit.BuildContinuousUtilityLine(root.transform, "PowerPole", poles, GroundHeight,
                woodMat, steelMat, out Vector3[] leftIns, out Vector3[] rightIns);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_Radio", leftIns[2],
                new Vector3(15.2f, GroundHeight(16f, 26f) + 2.55f, 27.6f), 1.0f, steelMat);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_Tower", rightIns[4],
                new Vector3(68f, GroundHeight(68f, 52f) + 9.6f, 52f), 1.1f, steelMat);

            // 4b. V3 Ultra-Detail Canyon Gorge Architecture, Cover Lanes, Landmarks & Battle Scars
            // (All heights stay <=10m inside the valley floor for >13-19m vertical clearance under heli loop y=22.7..27.8m)
            GameObject v3Root = new GameObject("L04_V3_Detail");
            v3Root.transform.SetParent(root.transform, false);

            // Towering red-rock mesa cliffs framing the canyon gorge (strictly >=34m outside heli loop ellipse!)
            GameObject cliffsRoot = new GameObject("Canyon_RedRockCliffs");
            cliffsRoot.transform.SetParent(v3Root.transform, false);
            Material[] cliffMats = { rockMatA, rockMatWarm, rockMatDark };
            var cliffDefs = new (int v, float x, float z, float yaw, Vector3 s, float sink)[]
            {
                // West gorge wall (loop min X = -51.4)
                (1, -86f,  48f,  18f, new Vector3(1.8f, 2.3f, 2.0f), 3.0f),
                (3, -84f,  72f, 112f, new Vector3(1.7f, 2.1f, 1.9f), 2.8f),
                (5, -80f,  22f, 240f, new Vector3(1.6f, 1.9f, 1.8f), 2.6f),
                (2, -72f, 102f,  65f, new Vector3(1.9f, 2.4f, 2.0f), 3.2f),
                (4, -68f, -10f, 195f, new Vector3(1.6f, 1.7f, 1.7f), 2.5f),
                // North amphitheater backdrop behind heli loop (loop max Z = 88.5)
                (6, -42f, 120f,  32f, new Vector3(2.0f, 2.5f, 1.9f), 3.2f),
                (2, -10f, 126f, 148f, new Vector3(2.1f, 2.6f, 2.0f), 3.4f),
                (7,  26f, 130f,   8f, new Vector3(2.2f, 2.8f, 2.1f), 3.5f),
                (4,  62f, 126f, 215f, new Vector3(2.1f, 2.6f, 2.0f), 3.4f),
                (1,  96f, 118f, 310f, new Vector3(1.9f, 2.4f, 1.9f), 3.2f),
                // East gorge wall (loop max X = 108.4)
                (3, 134f,  96f,  74f, new Vector3(1.9f, 2.3f, 1.9f), 3.0f),
                (5, 142f,  68f, 190f, new Vector3(1.9f, 2.4f, 2.0f), 3.2f),
                (2, 144f,  42f, 280f, new Vector3(1.9f, 2.3f, 2.1f), 3.0f),
                (6, 134f,  14f,  42f, new Vector3(1.7f, 2.0f, 1.8f), 2.6f),
                (4, 118f, -10f, 132f, new Vector3(1.7f, 1.8f, 1.8f), 2.5f),
                // South rear rim behind player ridge (zero impact on forward sightlines)
                (1, -40f, -34f,  88f, new Vector3(1.8f, 1.9f, 1.8f), 2.6f),
                (5,   4f, -52f, 175f, new Vector3(2.2f, 2.1f, 1.8f), 3.0f),
                (3,  54f, -36f, 255f, new Vector3(1.9f, 1.9f, 1.8f), 2.6f),
                (7,  84f, -28f,  12f, new Vector3(1.7f, 1.8f, 1.7f), 2.5f)
            };
            for (int i = 0; i < cliffDefs.Length; i++)
            {
                var c = cliffDefs[i];
                StylizedLevelKit.PlaceStylizedCliff(cliffsRoot.transform, $"CanyonMesa_{i:00}", c.v,
                    c.x, c.z, c.yaw, c.s, c.sink, GroundHeight, cliffMats[i % cliffMats.Length], solid: false);
            }

            // Footbridge spanning west dry wash flank (clear of floor trail, powerline & >17m below heli loop)
            StylizedLevelKit.BuildCanyonFootbridge(v3Root.transform, "Wash_Footbridge_W", -24f, 72f, 16f, 14.5f, 5.5f,
                GroundHeight, woodMat, steelMat, trimMat);

            // Fortified outpost blocks facing the valley basin
            StylizedLevelKit.BuildFortifiedOutpostBlock(v3Root.transform, "Outpost_West", -26f, 26f, 247f,
                new Vector3(9.4f, 4.1f, 6.2f), GroundHeight, coverMat, trimMat, steelMat, bulbMat);
            StylizedLevelKit.BuildFortifiedOutpostBlock(v3Root.transform, "Outpost_NorthEast", 54f, 72f, 22f,
                new Vector3(10.2f, 4.4f, 6.4f), GroundHeight, coverMat, trimMat, steelMat, bulbMat);

            // Fuel tank battery, radar comms array & solar relay towers
            StylizedLevelKit.BuildFuelTankBattery(v3Root.transform, "FuelFarm_North", 34f, 66f, -12f, 4,
                GroundHeight, trimMat, steelMat, tankMat, redMat);
            StylizedLevelKit.BuildRadarCommsArray(v3Root.transform, "RadarArray_East", 80f, 68f, -38f,
                GroundHeight, trimMat, steelMat, amberMat, beaconMat);
            StylizedLevelKit.BuildSolarRelayTower(v3Root.transform, "SolarRelay_West", -46f, 40f, 135f,
                GroundHeight, trimMat, steelMat, solarMat, amberMat, beaconMat);
            StylizedLevelKit.BuildSolarRelayTower(v3Root.transform, "SolarRelay_RidgeEast", 22f, 8f, -28f,
                GroundHeight, trimMat, steelMat, solarMat, amberMat, beaconMat);

            // Shipping container + concrete T-wall hard cover lanes against helicopter strafing runs
            GameObject coverRoot = new GameObject("Valley_HardCover");
            coverRoot.transform.SetParent(v3Root.transform, false);
            StylizedLevelKit.BuildShippingContainer(coverRoot.transform, "Container_W1", -11f, 31f, 8f, rustMat, steelMat, GroundHeight);
            StylizedLevelKit.BuildShippingContainer(coverRoot.transform, "Container_W2", -11f, 36.5f, -4f, oliveMat, steelMat, GroundHeight);
            StylizedLevelKit.BuildShippingContainer(coverRoot.transform, "Container_W3", -32f, 42f, 92f, slateMat, steelMat, GroundHeight);
            StylizedLevelKit.BuildShippingContainer(coverRoot.transform, "Container_C1", 6f, 31f, -14f, oliveMat, steelMat, GroundHeight);
            StylizedLevelKit.BuildShippingContainer(coverRoot.transform, "Container_C2", 26f, 32f, 18f, rustMat, steelMat, GroundHeight);
            StylizedLevelKit.BuildShippingContainer(coverRoot.transform, "Container_C3", 22f, 44f, -6f, slateMat, steelMat, GroundHeight);
            StylizedLevelKit.BuildShippingContainer(coverRoot.transform, "Container_E1", 42f, 45f, 22f, oliveMat, steelMat, GroundHeight);
            StylizedLevelKit.BuildShippingContainer(coverRoot.transform, "Container_E2", 56f, 34f, -16f, rustMat, steelMat, GroundHeight);
            StylizedLevelKit.BuildShippingContainer(coverRoot.transform, "Container_E3", 58f, 61f, 86f, slateMat, steelMat, GroundHeight);

            StylizedLevelKit.BuildConcreteTWallSegment(coverRoot.transform, "TWall_W", -22f, 47f, 12f, 7.5f, 2.4f, GroundHeight, coverMat, trimMat, amberMat);
            StylizedLevelKit.BuildConcreteTWallSegment(coverRoot.transform, "TWall_C1", -2f, 42f, -8f, 8.0f, 2.5f, GroundHeight, coverMat, trimMat, amberMat);
            StylizedLevelKit.BuildConcreteTWallSegment(coverRoot.transform, "TWall_C2", 18f, 49f, 6f, 7.5f, 2.4f, GroundHeight, coverMat, trimMat, amberMat);
            StylizedLevelKit.BuildConcreteTWallSegment(coverRoot.transform, "TWall_E1", 36f, 38f, -18f, 7.0f, 2.4f, GroundHeight, coverMat, trimMat, amberMat);
            StylizedLevelKit.BuildConcreteTWallSegment(coverRoot.transform, "TWall_E2", 62f, 40f, 14f, 7.5f, 2.5f, GroundHeight, coverMat, trimMat, amberMat);
            StylizedLevelKit.BuildConcreteTWallSegment(coverRoot.transform, "TWall_FuelApron", 48f, 64f, 4f, 8.5f, 2.5f, GroundHeight, coverMat, trimMat, amberMat);

            // Valley RPG sandbag nests
            StylizedLevelKit.BuildSandbagEmplacement(coverRoot.transform, "Sandbag_RPG_W", -6f, 25f, 168f, 3.4f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(coverRoot.transform, "Sandbag_RPG_C", 30f, 26f, 194f, 3.4f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(coverRoot.transform, "Sandbag_RPG_N", 44f, 52f, 182f, 3.2f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(coverRoot.transform, "Sandbag_RPG_E", 72f, 40f, 218f, 3.2f, false, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(coverRoot.transform, "Sandbag_RPG_NW", -28f, 52f, 162f, 3.2f, true, GroundHeight, sandbagMat, woodMat, steelMat);

            // Camo canopy shelters & supply depot clusters
            StylizedLevelKit.BuildCamoCanopyShelter(v3Root.transform, "Canopy_WestPool", -24f, 38f, 16f, 6.4f, 4.8f, GroundHeight, steelMat, tarpMat, woodMat);
            StylizedLevelKit.BuildCamoCanopyShelter(v3Root.transform, "Canopy_CentralOps", 4f, 24f, 14f, 5.8f, 4.4f, GroundHeight, steelMat, tarpMat, woodMat);
            StylizedLevelKit.BuildCamoCanopyShelter(v3Root.transform, "Canopy_EastBay", 54f, 44f, -22f, 6.6f, 4.8f, GroundHeight, steelMat, tarpMat, woodMat);

            StylizedLevelKit.BuildSupplyDepotCluster(v3Root.transform, "Supply_West", -15f, 29f, 34f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root.transform, "Supply_Radio", 22f, 22f, -24f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root.transform, "Supply_Yard", 39f, 34f, 48f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root.transform, "Supply_OutpostNE", 50f, 68f, 12f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root.transform, "Supply_Tower", 63f, 47f, -32f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root.transform, "Supply_EastTrail", 86f, 48f, 20f, GroundHeight, woodMat, oliveMat, steelMat, redMat);

            // Valley tactical spotlight masts (sparse point lights for mobile budget)
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root.transform, "FloodMast_WestCamp", -15f, 39f, 155f, 6.8f, GroundHeight, trimMat, steelMat, bulbMat, addPointLight: true);
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root.transform, "FloodMast_Central", 26f, 39f, -160f, 7.0f, GroundHeight, trimMat, steelMat, bulbMat, addPointLight: false);
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root.transform, "FloodMast_FuelFarm", 36f, 61f, 10f, 7.2f, GroundHeight, trimMat, steelMat, bulbMat, addPointLight: true);
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root.transform, "FloodMast_EastCamp", 60f, 56f, 145f, 7.0f, GroundHeight, trimMat, steelMat, bulbMat, addPointLight: false);
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root.transform, "FloodMast_Radar", 76f, 63f, 45f, 6.8f, GroundHeight, trimMat, steelMat, bulbMat, addPointLight: false);

            // Battle scars: destroyed tank hulks & burned vehicle wrecks
            GameObject scarsRoot = new GameObject("Canyon_BattleScars");
            scarsRoot.transform.SetParent(v3Root.transform, false);
            StylizedLevelKit.BuildDestroyedTankHulk(scarsRoot.transform, "TankHulk_Center", -8f, 49f, 64f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.BuildDestroyedTankHulk(scarsRoot.transform, "TankHulk_East", 64f, 30f, -128f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(scarsRoot.transform, "BurnedWreck_01", 1, 2f, 36f, 38f, -5.5f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(scarsRoot.transform, "BurnedWreck_02", 2, 34f, 48f, 112f, 6.5f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(scarsRoot.transform, "BurnedWreck_03", 3, 76f, 48f, -42f, -4.0f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(scarsRoot.transform, "BurnedWreck_04", 1, -40f, 51f, 152f, 5.0f, GroundHeight, charredMat, steelMat);

            // Dense canyon rock ribs & scree hugging gorge walls & foreground drop-off
            Vector2[] screeSpots =
            {
                // North canyon wall skirt
                new Vector2(-54f, 96f), new Vector2(-40f, 99f), new Vector2(-24f, 102f), new Vector2(-8f, 104f),
                new Vector2(8f, 106f), new Vector2(24f, 108f), new Vector2(40f, 106f), new Vector2(56f, 104f),
                new Vector2(72f, 102f), new Vector2(88f, 98f), new Vector2(104f, 94f), new Vector2(114f, 88f),
                // West gorge wall skirt
                new Vector2(-72f, 12f), new Vector2(-70f, 24f), new Vector2(-72f, 36f), new Vector2(-68f, 48f),
                new Vector2(-70f, 60f), new Vector2(-66f, 72f), new Vector2(-64f, 84f), new Vector2(-58f, 92f),
                new Vector2(-60f, 18f), new Vector2(-58f, 32f), new Vector2(-62f, 54f), new Vector2(-58f, 70f),
                // East gorge wall skirt
                new Vector2(114f, 16f), new Vector2(118f, 28f), new Vector2(122f, 40f), new Vector2(124f, 52f),
                new Vector2(120f, 64f), new Vector2(118f, 76f), new Vector2(112f, 84f), new Vector2(112f, 34f),
                new Vector2(116f, 48f), new Vector2(114f, 60f), new Vector2(104f, 20f), new Vector2(100f, 82f),
                // Foreground ridge drop-off & south flank slopes
                new Vector2(-44f, 12f), new Vector2(-34f, 10f), new Vector2(-24f, 12f), new Vector2(-18f, 14f),
                new Vector2(18f, 14f), new Vector2(28f, 12f), new Vector2(40f, 10f), new Vector2(54f, 12f),
                new Vector2(-30f, -14f), new Vector2(-22f, -18f), new Vector2(26f, -16f), new Vector2(38f, -14f)
            };
            StylizedLevelKit.BuildCanyonRockRibsAndScree(v3Root.transform, "Canyon_WallRibsAndScree",
                screeSpots, 404, GroundHeight, cliffMats, dryGrassMat, deadWoodMat);

            // 5. Red-canyon boulders, dead pines, cacti & desert scrub clusters (zero green trees/shrubs!)
            var rocks = new (float x, float z, Vector3 s, float yaw, float tilt)[]
            {
                (-38f, 20f, new Vector3(3.4f, 1.8f, 2.8f), 25f, 6f),
                (34f, 18f, new Vector3(3.2f, 1.6f, 2.5f), -42f, -5f),
                (82f, 34f, new Vector3(3.6f, 1.9f, 2.9f), 70f, 5f),
                (-34f, 68f, new Vector3(3.8f, 2.0f, 3.0f), 115f, -6f),
                (22f, 76f, new Vector3(4.0f, 2.1f, 3.2f), 18f, 4f),
                (92f, 70f, new Vector3(3.5f, 1.8f, 2.7f), -75f, 5f),
                (-58f, 30f, new Vector3(4.4f, 2.3f, 3.4f), 40f, -5f),
                (108f, 36f, new Vector3(4.2f, 2.2f, 3.2f), -30f, 6f),
                (-16f, 12f, new Vector3(2.8f, 1.4f, 2.3f), 62f, 4f),
                (20f, 10f, new Vector3(2.6f, 1.3f, 2.1f), -58f, -5f)
            };
            for (int i = 0; i < rocks.Length; i++)
                StylizedLevelKit.PlaceGroundedRock(root.transform, theme, $"CanyonRock_{i}",
                    StylizedLevelKit.GenericRock, rocks[i].x, rocks[i].z, rocks[i].yaw, rocks[i].tilt, rocks[i].s, GroundHeight, true);

            Vector2[] deadPines = {
                new Vector2(-36f, 30f), new Vector2(36f, 32f), new Vector2(56f, 32f),
                new Vector2(-42f, 50f), new Vector2(8f, 48f), new Vector2(76f, 40f),
                new Vector2(-18f, 64f), new Vector2(44f, 78f), new Vector2(94f, 64f),
                new Vector2(-14f, -12f), new Vector2(16f, -12f)
            };
            for (int i = 0; i < deadPines.Length; i++)
                StylizedLevelKit.PlaceDeadPine(root.transform, theme, $"DeadPine_{i}",
                    deadPines[i].x, deadPines[i].y, i * 47f, 0.88f + (i % 3) * 0.14f, GroundHeight);

            Vector2[] cacti = {
                new Vector2(-10f, 20f), new Vector2(28f, 22f), new Vector2(-30f, 44f),
                new Vector2(64f, 58f), new Vector2(2f, 62f), new Vector2(86f, 42f),
                new Vector2(-12f, -6f), new Vector2(12f, -6f)
            };
            for (int i = 0; i < cacti.Length; i++)
            {
                GameObject c = StylizedLevelKit.PlaceGroundedProp(root.transform, $"DesertCactus_{i}",
                    i % 2 == 0 ? StylizedLevelKit.Cactus01 : StylizedLevelKit.Cactus02,
                    cacti[i].x, cacti[i].y, i * 67f, GroundHeight, false, 0.9f + (i % 3) * 0.1f, -0.02f);
                StylizedLevelKit.ApplyFoliageMaterial(c, theme, "sage");
            }

            Vector2[] clusters = {
                new Vector2(-6f, 16f), new Vector2(10f, 18f), new Vector2(-28f, 36f),
                new Vector2(30f, 56f), new Vector2(72f, 36f), new Vector2(0f, 46f),
                new Vector2(16f, 66f), new Vector2(-8f, -10f)
            };
            for (int i = 0; i < clusters.Length; i++)
                StylizedLevelKit.PlaceDesertCluster(root.transform, theme, i, clusters[i].x, clusters[i].y, GroundHeight);

            // 6. Subtle camp lanterns pushed out to ridge back corners so spawn sightline stays wide open
            GameObject lanterns = new GameObject("Camp_Lanterns");
            lanterns.transform.SetParent(root.transform, false);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_RidgeW", -13.2f, -5.6f, 2.2f, 10f, 2.4f, new Color(1f, 0.80f, 0.48f), (x, z) => padTopY, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_RidgeE", 13.2f, -5.6f, 2.2f, 10f, 2.4f, new Color(1f, 0.80f, 0.48f), (x, z) => padTopY, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_Radio", 20.5f, 28f, 2.3f, 11f, 2.6f, new Color(1f, 0.82f, 0.50f), GroundHeight, steelMat, bulbMat);

            // 7. 3-layer horizon ridges, high 3D clouds (clear above heli loop), ambience & lighting
            Vector2 horizonCenter = new Vector2(26f, 38f);
            StylizedLevelKit.BuildHorizonMountains(root.transform, theme, horizonCenter, 175f, 245f, 330f, 1.05f);
            StylizedLevelKit.BuildStylizedSkyClouds(root.transform, theme, horizonCenter, 14, 155f, 96f, 1.02f);
            StylizedLevelKit.BuildAmbience(root.transform, theme, 0.16f);
            StylizedLevelKit.ConfigureLightingAndSkybox(root.transform, theme);
            StylizedLevelKit.BuildPerimeterBounds(root.transform, -14.2f, 14.2f, -6.8f, 5.2f, 18f);

            // 8. Snap Player cleanly onto the ridge pad facing north across the canyon and balance maxHealth
            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            HealthComponent playerHp = null;
            if (player)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                player.transform.SetPositionAndRotation(new Vector3(0f, padTopY + 0.04f, -0.5f), Quaternion.identity);
                if (cc) cc.enabled = true;
                EditorUtility.SetDirty(player.transform);

                playerHp = player.GetComponent<HealthComponent>();
                if (playerHp)
                {
                    SerializedObject hpSo = new SerializedObject(playerHp);
                    hpSo.FindProperty("maxHealth").floatValue = 125f;
                    hpSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(playerHp);
                }
            }

            // Place Target_Helicopter_001 on its airborne loop pose and persist telegraphed air attack combat fields
            AirTarget heli = UnityEngine.Object.FindAnyObjectByType<AirTarget>();
            if (heli)
            {
                heli.transform.SetPositionAndRotation(new Vector3(14.6f, 24.5f, 64f), Quaternion.Euler(0f, 120f, 0f));
                const string heliThreatBanner = "HELİKOPTER SALDIRIYA GEÇİYOR · SİPER AL";
                heli.ConfigureAirCombat(
                    enableAirAttack: true,
                    interval: 6.5f,
                    telegraphSec: 1.4f,
                    damage: 5.5f,
                    burstShots: 3,
                    suppressionThreshold: 25f,
                    range: 190f,
                    threatBanner: heliThreatBanner);
                SerializedObject heliSo = new SerializedObject(heli);
                heliSo.FindProperty("enableSplineOrLoopAirAttack").boolValue = true;
                heliSo.FindProperty("airAttackInterval").floatValue = 6.5f;
                heliSo.FindProperty("airTelegraphDuration").floatValue = 1.4f;
                heliSo.FindProperty("airAttackDamage").floatValue = 5.5f;
                heliSo.FindProperty("airAttackBurstShots").intValue = 3;
                heliSo.FindProperty("airAttackSuppressionThreshold").floatValue = 25f;
                heliSo.FindProperty("airAttackRange").floatValue = 190f;
                heliSo.FindProperty("airAttackThreatBanner").stringValue = heliThreatBanner;
                heliSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(heli.transform);
                EditorUtility.SetDirty(heli);
            }

            // 9. Wire Level 04 MissionSequenceController + MissionPresentationController & Turkish voice briefing
            var (seq, pres, _) = MissionFlowKit.SetupSequenceAndHud(scene, "MissionFlow_L04", out _);
            MissionPhase[] phases =
            {
                new MissionPhase
                {
                    objective = "KIZIL KANYONU VE HELİKOPTERİ GÖZLE",
                    kind = MissionPhaseKind.Observe,
                    location = player ? player.transform : null,
                    observationTarget = heli ? heli.transform : null,
                    cameraFocusSeconds = 2.3f,
                    holdSeconds = 0.25f,
                    lockUntilRadioEnds = true,
                    autoAdvanceAfterFocus = true,
                    radioClip = MissionFlowKit.LoadVoice("level04_observe.wav"),
                    radioSubtitle = "Komuta: Kızıl kanyonu tara. Saldırı helikopteri ve vadi kulesi tespit edildi.",
                    subtitleSeconds = 6.0f
                },
                new MissionPhase
                {
                    objective = "SALDIRI HELİKOPTERİNİ DÜŞÜR",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = heli ? new MonoBehaviour[] { heli } : Array.Empty<MonoBehaviour>(),
                    radioClip = MissionFlowKit.LoadVoice("level04_engage.wav"),
                    radioSubtitle = "Helikopter devriyede. Yavaşlama penceresinde roketle veya tüfekle vur.",
                    subtitleSeconds = 5.5f
                }
            };
            seq.Configure(phases);
            EditorUtility.SetDirty(seq);
            EditorUtility.SetDirty(pres);

            int staticCount = StylizedLevelKit.ApplyStaticEnvironmentFlags(root, true);

            MissionManager mm = UnityEngine.Object.FindAnyObjectByType<MissionManager>();
            Debug.Log($"[Level04Rebuild] Summary: heli={(heli ? $"{heli.name} hp={heli.MaxHealth} pos={heli.transform.position}" : "none")}, sentry={(sentry ? $"{sentry.name} hp={sentry.MaxHealth} sl={(sentry.Searchlight ? "ok" : "missing")}" : "none")}, playerHp={(playerHp ? playerHp.MaxHealth.ToString("0") : "none")}, staticFlagged={staticCount}, phases={phases.Length}, mission={(mm ? mm.name : "none")}");
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
#endif
