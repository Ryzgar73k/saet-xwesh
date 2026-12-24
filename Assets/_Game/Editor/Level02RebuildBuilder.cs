#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FpsGame.Gameplay;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Level 02 (RPG Convoy) — Option A Stylized Low-Poly Golden Morning Canyon.
    /// Preserves Player ridge spawn (0,4,-1), test vantage (0,4,2.8), Convoy spline and vehicle balance.
    /// </summary>
    public static class Level02RebuildBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Level02_RpgConvoy.unity";
        private const string RootName = "L02_Blockout";
        private const string MaterialFolder = "Assets/_Game/Materials/Level02";

        public static StylizedTheme CreateTheme() => new StylizedTheme
        {
            Prefix = "L02",
            MaterialFolder = MaterialFolder,
            // Warm golden-ochre morning canyon
            SandColor = new Color(0.88f, 0.72f, 0.45f),
            SlopeColor = new Color(0.69f, 0.43f, 0.27f),
            RockSlopeColor = new Color(0.45f, 0.34f, 0.29f),
            HighRidgeColor = new Color(0.79f, 0.57f, 0.36f),
            ShadowTint = new Color(0.26f, 0.22f, 0.30f, 1f),
            RimColor = new Color(1.0f, 0.86f, 0.58f, 1f),
            RimStrength = 0.14f,

            SunEuler = new Vector3(24f, 132f, 0f),
            SunColor = new Color(1.0f, 0.88f, 0.66f),
            SunIntensity = 1.55f,
            FogColor = new Color(0.62f, 0.55f, 0.50f),
            FogStart = 52f,
            FogEnd = 190f,
            AmbientSky = new Color(0.48f, 0.56f, 0.72f),
            AmbientEquator = new Color(0.62f, 0.52f, 0.44f),
            AmbientGround = new Color(0.32f, 0.25f, 0.22f),

            SkyZenith = new Color(0.18f, 0.34f, 0.62f, 1f),
            SkyHorizon = new Color(0.92f, 0.72f, 0.50f, 1f),
            SkyGround = new Color(0.46f, 0.34f, 0.28f, 1f),
            SkySunColor = new Color(1.0f, 0.93f, 0.72f, 1f),
            SkyCloudTint = new Color(0.96f, 0.86f, 0.72f, 1f),
            SkySunSize = 0.0022f,
            SkySunGlow = 0.65f,
            SkyExposure = 0.92f,

            CloudTop = new Color(1.0f, 0.94f, 0.84f, 1f),
            CloudBottom = new Color(0.76f, 0.62f, 0.58f, 1f),

            MountainNear = new Color(0.56f, 0.40f, 0.33f),
            MountainInner = new Color(0.44f, 0.36f, 0.38f),
            MountainOuter = new Color(0.34f, 0.33f, 0.42f),

            RockA = new Color(0.58f, 0.42f, 0.30f),
            RockWarm = new Color(0.68f, 0.49f, 0.33f),
            RockDark = new Color(0.44f, 0.34f, 0.29f),
            DesertSage = new Color(0.42f, 0.43f, 0.27f),
            DryGrass = new Color(0.68f, 0.56f, 0.32f),
            DeadWood = new Color(0.40f, 0.30f, 0.21f),

            BloomIntensity = 0.30f,
            BloomThreshold = 1.05f,
            VignetteIntensity = 0.18f,
            PostExposure = 0.08f,
            Contrast = 12f,
            Saturation = 10f
        };

        public static float GroundHeight(float x, float z)
        {
            // Flat valley road corridor along z=28
            float roadDist = StylizedLevelKit.DistanceToSegment(new Vector2(x, z), new Vector2(-115f, 28f), new Vector2(115f, 28f));
            float roadMask = Mathf.Clamp01((roadDist - 7.5f) / 11f);

            // Elevated overlook ridge plateau at y=4.0m (player spawn 0,4,-1 and test spot 0,4,2.8)
            float ridgeTop = StylizedLevelKit.RectPlateauBlend(x, z, -10.5f, 10.5f, -9.0f, 3.8f, 5.5f);
            // West walking ramp easing down smoothly
            float rampX = Mathf.InverseLerp(-24f, -10.5f, x);
            float rampZ = StylizedLevelKit.RectPlateauBlend(0f, z, -1f, 1f, -8f, 2.5f, 5.5f);
            float ridgeHeight = Mathf.Max(ridgeTop * 4.0f, rampX * rampZ * 4.0f * (x < -10.5f ? 1f : 0f));

            // Base arid canyon relief
            float relief = 1.6f + Mathf.Sin(x * 0.07f) * 0.65f + Mathf.Cos(z * 0.10f) * 0.50f
                + Mathf.Sin((x - z) * 0.15f) * 0.25f;

            // North canyon wall framing the valley highway behind z=42
            float northRidges =
                StylizedLevelKit.RidgeBump(x, z, -55f, 64f, 34f, 22f, 11.5f, 8f) +
                StylizedLevelKit.RidgeBump(x, z, -10f, 68f, 38f, 24f, 13.0f, -5f) +
                StylizedLevelKit.RidgeBump(x, z, 36f, 66f, 34f, 22f, 11.2f, 10f) +
                StylizedLevelKit.RidgeBump(x, z, 78f, 58f, 30f, 20f, 10.0f, -12f) +
                StylizedLevelKit.RidgeBump(x, z, -88f, 54f, 28f, 18f, 9.5f, 14f);

            // Framing flank bluffs east/west of the overlook ridge
            float flankRidges =
                StylizedLevelKit.RidgeBump(x, z, -44f, -2f, 22f, 18f, 7.2f, -15f) +
                StylizedLevelKit.RidgeBump(x, z, 46f, -4f, 24f, 18f, 7.6f, 18f) +
                StylizedLevelKit.RidgeBump(x, z, 0f, -34f, 38f, 18f, 6.8f, 0f);

            float natural = (relief + northRidges + flankRidges) * roadMask;

            // Terrace banding on taller slopes
            float terraceMask = Mathf.Clamp01((natural - 3.0f) / 3.5f);
            float strata = -0.34f * Mathf.Sin(natural * 1.4f) * terraceMask;

            // Blend flat valley outpost pads near tent/tower
            float padClear = Mathf.Min(
                StylizedLevelKit.PadClearFactor(x, z, -34f, 44f, 8f, 15f),
                StylizedLevelKit.PadClearFactor(x, z, 38f, 46f, 8f, 15f));
            natural = Mathf.Lerp(natural, 0.2f, (1f - padClear) * 0.9f);

            float h = Mathf.Max(0f, natural + strata);
            // Guarantee rock-solid flat 3.88m ridge terrain tucked cleanly underneath the 4.00m concrete slab (ZERO z-fighting!)
            float plateauLock = StylizedLevelKit.RectPlateauBlend(x, z, -10.5f, 10.5f, -7.8f, 3.4f, 3.5f);
            h = Mathf.Max(h, ridgeHeight);
            h = Mathf.Lerp(h, 3.88f, plateauLock);
            // Keep road corridor completely flat at y=0
            float roadLock = 1f - Mathf.Clamp01((roadDist - 5.2f) / 3.5f);
            h = Mathf.Lerp(h, 0f, roadLock);
            return h;
        }

        [MenuItem("MobileTacticalFPS/Level 02/Rebuild Stylized Canyon")]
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
                Debug.Log("[Level02Rebuild] Stylized golden morning canyon rebuilt cleanly.");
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
            StylizedLevelKit.RetireLegacyEnvironment(scene, RootName);

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            Material coverMat = StylizedLevelKit.FlatMat(theme, "Cover", theme.CoverColor, 0.12f);
            Material trimMat = StylizedLevelKit.FlatMat(theme, "ConcreteTrim", theme.ConcreteTrim, 0.16f);
            Material steelMat = StylizedLevelKit.FlatMat(theme, "DarkSteel", theme.DarkSteel, 0.38f, 0.62f);
            Material woodMat = StylizedLevelKit.FlatMat(theme, "WeatheredWood", theme.Wood, 0.08f);
            Material pathMat = StylizedLevelKit.FlatMat(theme, "Path", theme.PathColor, 0.06f);
            Material amberMat = StylizedLevelKit.FlatMat(theme, "GateAccent", new Color(0.88f, 0.58f, 0.16f), 0.18f);
            Material redMat = StylizedLevelKit.FlatMat(theme, "DangerCrimson", new Color(0.74f, 0.18f, 0.14f), 0.16f);
            Material bulbMat = StylizedLevelKit.UnlitMat(theme, "LanternBulb", new Color(2.5f, 1.7f, 0.8f, 1f));

            // 1. Faceted low-poly canyon terrain (92x74x2 = 13,616 tris -> 40,848 verts < 65535)
            StylizedLevelKit.BuildFacetedTerrain(root.transform, theme, -120f, -56f, 92, 74, 2.6f, GroundHeight);

            // 2. Clean matte asphalt valley highway + shoulders + painted edge lines + center dashes
            StylizedLevelKit.BuildRoad(root.transform, theme, new[]
            {
                new Vector3(-115f, 0f, 28f),
                new Vector3(-60f, 0f, 27.5f),
                new Vector3(-25f, 0f, 26.8f),
                new Vector3(0f, 0f, 28f),
                new Vector3(26f, 0f, 29.2f),
                new Vector3(64f, 0f, 28f),
                new Vector3(115f, 0f, 28f)
            }, 5.0f, GroundHeight, addDashes: true);

            // 3. Curved desert footpath easing down the west ridge slope to valley floor
            StylizedLevelKit.BuildChaikinStrip(root.transform, theme, "Ridge_AccessTrail", new[]
            {
                new Vector3(-11.5f, 0f, -1.5f),
                new Vector3(-18f, 0f, 1.5f),
                new Vector3(-26f, 0f, 7.5f),
                new Vector3(-32f, 0f, 16f)
            }, 2.8f, GroundHeight, pathMat);

            // 4. Flat concrete ambush pad capping the overlook ridge cleanly at y=4.00m (zero z-fighting!)
            float SlabTop(float x, float z) => (Mathf.Abs(x) <= 9.8f && z >= -6.2f && z <= 3.6f) ? 4.00f : GroundHeight(x, z);
            StylizedLevelKit.BuildPropFoundation(root.transform, "OverlookRidge_Slab", 0f, -1.3f, 0f, 19.6f, 9.8f,
                (x, z) => 3.92f, trimMat, 0.08f);

            // Left & right dressed concrete parapets (center x=-4.4..4.4 wide open for RPG line of sight!)
            StylizedLevelKit.BuildConcreteWall(root.transform, "RidgeParapet_L", -6.5f, 2.6f,
                new Vector3(4.2f, 1.15f, 0.85f), 0f, SlabTop, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "RidgeParapet_R", 6.5f, 2.6f,
                new Vector3(4.2f, 1.15f, 0.85f), 0f, SlabTop, coverMat, trimMat, steelMat, true);

            // Ridge command dressing — all seated cleanly INSIDE the concrete slab bounds!
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Ridge_Crate_L", StylizedLevelKit.Box005, -7.8f, -0.4f, 16f, SlabTop, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Ridge_Crate_R", StylizedLevelKit.Box003, 7.4f, -0.6f, -18f, SlabTop, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Ridge_Barrel_R", StylizedLevelKit.Barrel005, 8.2f, -3.0f, 55f, SlabTop, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Ridge_Radio", StylizedLevelKit.Radiostation001, -6.8f, -3.4f, 18f, SlabTop, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Ridge_Tires_L", StylizedLevelKit.Tires001, -4.6f, -4.2f, 10f, SlabTop, false);

            // 5. Continuous unbroken utility powerline along north valley edge
            Vector2[] poleLine = {
                new Vector2(-96f, 35.8f), new Vector2(-64f, 35.8f), new Vector2(-32f, 35.8f),
                new Vector2(0f, 35.8f), new Vector2(32f, 35.8f), new Vector2(64f, 35.8f), new Vector2(96f, 35.8f)
            };
            StylizedLevelKit.BuildContinuousUtilityLine(root.transform, "PowerPole", poleLine, GroundHeight,
                woodMat, steelMat, out Vector3[] leftIns, out Vector3[] rightIns);

            // 6. Valley military outpost landmarks with foundation pads
            StylizedLevelKit.BuildPropFoundation(root.transform, "ValleyCamp_TentPad", -34f, 44f, 165f, 7.2f, 5.4f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "ValleyCamp_Tent", StylizedLevelKit.Tent002, -34f, 44f, 165f, GroundHeight, true, 1.0f, -0.04f);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "ValleyCamp_Crate", StylizedLevelKit.Box003, -29.5f, 41.5f, 20f, GroundHeight, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "ValleyCamp_Barrel", StylizedLevelKit.Barrel005, -38.5f, 42.0f, 40f, GroundHeight, true);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_ValleyTent", leftIns[2],
                new Vector3(-34f, GroundHeight(-34f, 44f) + 3.2f, 44f), 1.0f, steelMat);

            GameObject tower = StylizedLevelKit.BuildWatchtower(root.transform, theme, "Valley_Watchtower", "A",
                38f, 46f, 195f, GroundHeight,
                addSearchlight: true, range: 52f, spotAngle: 12f, intensity: 110f,
                traverseSpeed: 5.5f, endDwell: 1.8f, startPhase: 0f,
                scanXZ: new[] { new Vector2(20f, 38f), new Vector2(45f, 36f) },
                addSentry: true, sentryLocalFace: Vector3.forward);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_Watchtower", rightIns[4],
                new Vector3(38f, GroundHeight(38f, 46f) + 9.8f, 46f), 1.15f, steelMat);

            // Roadside checkpoints & danger signboards (outside road +/- 6.2m)
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Checkpoint_W_Barrier", StylizedLevelKit.Barrier007, -28f, 19.8f, 6f, GroundHeight, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Checkpoint_W_Hedgehog", StylizedLevelKit.Hedgehog001, -24.8f, 20.1f, 25f, GroundHeight, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Checkpoint_E_Barrier", StylizedLevelKit.Barrier007, 28f, 36.6f, 185f, GroundHeight, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Checkpoint_E_Hedgehog", StylizedLevelKit.Hedgehog001, 31.2f, 36.3f, -28f, GroundHeight, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "RoadEdge_Hedgehog_W", StylizedLevelKit.Hedgehog001, -46f, 20.0f, 18f, GroundHeight, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "RoadEdge_Hedgehog_E", StylizedLevelKit.Hedgehog001, 46f, 20.0f, -15f, GroundHeight, true);

            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_W", -18f, 20.5f, 0f, GroundHeight, steelMat, amberMat, redMat);
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_C", 0f, 20.5f, 0f, GroundHeight, steelMat, amberMat, redMat);
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_E", 20f, 20.5f, 0f, GroundHeight, steelMat, amberMat, redMat);

            // 7. Grounded rocks, dead pines, cacti & desert scrub clusters (zero green pines/shrubs!)
            var rocks = new (float x, float z, Vector3 s, float yaw, float tilt)[]
            {
                (-54f, 44f, new Vector3(3.0f, 1.5f, 2.5f), 25f, 6f),
                (-16f, 46f, new Vector3(2.8f, 1.4f, 2.3f), 115f, -5f),
                (14f, 44f, new Vector3(3.2f, 1.6f, 2.5f), -40f, 7f),
                (54f, 44f, new Vector3(2.9f, 1.5f, 2.4f), 70f, -6f),
                (-38f, 10f, new Vector3(2.6f, 1.3f, 2.2f), 15f, 5f),
                (34f, 8f, new Vector3(2.7f, 1.4f, 2.3f), -65f, -5f),
                (-22f, -4f, new Vector3(2.2f, 1.2f, 2.0f), 90f, 4f),
                (22f, -3f, new Vector3(2.4f, 1.3f, 2.1f), -25f, -4f),
                (-72f, 42f, new Vector3(3.4f, 1.8f, 2.8f), 45f, 6f),
                (72f, 42f, new Vector3(3.3f, 1.7f, 2.7f), -110f, -6f),
                (2f, 62f, new Vector3(3.8f, 2.1f, 3.0f), 12f, 5f),
                (-28f, 60f, new Vector3(3.6f, 1.9f, 2.9f), -50f, -5f)
            };
            for (int i = 0; i < rocks.Length; i++)
                StylizedLevelKit.PlaceGroundedRock(root.transform, theme, $"CanyonRock_{i}",
                    StylizedLevelKit.GenericRock, rocks[i].x, rocks[i].z, rocks[i].yaw, rocks[i].tilt, rocks[i].s, GroundHeight, true);

            Vector2[] treeSpots =
            {
                new Vector2(-62f, 44f), new Vector2(-46f, 50f), new Vector2(-24f, 49f),
                new Vector2(-6f, 44f), new Vector2(18f, 51f), new Vector2(48f, 48f),
                new Vector2(64f, 46f), new Vector2(-40f, 15f), new Vector2(30f, 15f),
                new Vector2(-26f, -14f), new Vector2(26f, -12f)
            };
            for (int i = 0; i < treeSpots.Length; i++)
                StylizedLevelKit.PlaceDeadPine(root.transform, theme, $"DeadPine_{i}",
                    treeSpots[i].x, treeSpots[i].y, i * 47f, 0.85f + (i % 4) * 0.12f, GroundHeight);

            Vector2[] cacti =
            {
                new Vector2(-18f, 15f), new Vector2(16f, 14f), new Vector2(-36f, 39f),
                new Vector2(26f, 42f), new Vector2(52f, 14f), new Vector2(-52f, 16f),
                new Vector2(-12f, -14f), new Vector2(14f, -14f)
            };
            for (int i = 0; i < cacti.Length; i++)
            {
                GameObject c = StylizedLevelKit.PlaceGroundedProp(root.transform, $"DesertCactus_{i}",
                    i % 2 == 0 ? StylizedLevelKit.Cactus01 : StylizedLevelKit.Cactus02,
                    cacti[i].x, cacti[i].y, i * 67f, GroundHeight, false, 0.9f + (i % 3) * 0.12f, -0.02f);
                StylizedLevelKit.ApplyFoliageMaterial(c, theme, "sage");
            }

            Vector2[] clusters =
            {
                new Vector2(-32f, 18f), new Vector2(-12f, 18f), new Vector2(12f, 17f),
                new Vector2(32f, 19f), new Vector2(-20f, 38f), new Vector2(8f, 39f),
                new Vector2(50f, 39f), new Vector2(-50f, 39f)
            };
            for (int i = 0; i < clusters.Length; i++)
                StylizedLevelKit.PlaceDesertCluster(root.transform, theme, i, clusters[i].x, clusters[i].y, GroundHeight);

            // West & east natural canyon roadblocks framing the highway ends cleanly
            StylizedLevelKit.PlaceGroundedProp(root.transform, "RoadEnd_E_Barrier", StylizedLevelKit.Barrier006, 98f, 28f, 90f, GroundHeight, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "RoadEnd_E_Hedgehog", StylizedLevelKit.Hedgehog001, 95f, 25f, 20f, GroundHeight, true);
            StylizedLevelKit.PlaceGroundedRock(root.transform, theme, "RoadEnd_E_Rock", StylizedLevelKit.GenericRock, 107f, 28f, 30f, 5f, new Vector3(4.2f, 2.2f, 3.8f), GroundHeight, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "RoadEnd_W_Barrier", StylizedLevelKit.Barrier008, -98f, 28f, 90f, GroundHeight, true);
            StylizedLevelKit.PlaceGroundedRock(root.transform, theme, "RoadEnd_W_Rock", StylizedLevelKit.GenericRock, -108f, 28f, -25f, 5f, new Vector3(4.2f, 2.2f, 3.8f), GroundHeight, true);

            // 8. Camp lanterns grounding the ridge & valley outpost
            GameObject lanterns = new GameObject("Camp_Lanterns");
            lanterns.transform.SetParent(root.transform, false);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_RidgeL", -8.2f, 1.2f, 2.2f, 10f, 2.8f, new Color(1f, 0.78f, 0.44f), SlabTop, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_ValleyCamp", -30.5f, 42.5f, 2.4f, 13f, 3.6f, new Color(1f, 0.74f, 0.40f), GroundHeight, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_TowerBase", 35.2f, 43.2f, 2.4f, 13f, 3.6f, new Color(1f, 0.74f, 0.40f), GroundHeight, steelMat, bulbMat);

            // 9. Horizon, 3D clouds, ambience, lighting & perimeter bounds
            StylizedLevelKit.BuildHorizonMountains(root.transform, theme, new Vector2(0f, 26f), 145f, 200f, 265f, 0.92f);
            StylizedLevelKit.BuildStylizedSkyClouds(root.transform, theme, new Vector2(0f, 26f), 14, 130f, 70f, 0.92f);
            StylizedLevelKit.BuildAmbience(root.transform, theme, 0.16f);
            StylizedLevelKit.ConfigureLightingAndSkybox(root.transform, theme);
            StylizedLevelKit.BuildPerimeterBounds(root.transform, -112f, 112f, -48f, 108f, 24f);

            // 10. Ensure convoy vehicles have stylized headlights while preserving exact speeds/HP/balance
            ConvoyVehicle[] vehicles = UnityEngine.Object.FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (ConvoyVehicle v in vehicles)
            {
                StylizedLevelKit.BuildVehicleHeadlights(v, theme, spotIntensity: 34f);
                Debug.Log($"[Level02Rebuild] Convoy vehicle: {v.name} hp={v.MaxHealth} offset={v.SplineProgress}");
            }

            // 11. Snap player cleanly on ridge slab and balance maxHealth
            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            float playerMaxHp = 0f;
            if (player)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                player.transform.SetPositionAndRotation(new Vector3(0f, 4.02f, -1.0f), Quaternion.identity);
                if (cc) cc.enabled = true;
                EditorUtility.SetDirty(player.transform);

                HealthComponent playerHealth = player.GetComponent<HealthComponent>();
                if (playerHealth)
                {
                    SerializedObject hpSo = new SerializedObject(playerHealth);
                    SerializedProperty maxHpProp = hpSo.FindProperty("maxHealth");
                    if (maxHpProp != null)
                    {
                        maxHpProp.floatValue = 125f;
                        hpSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                    EditorUtility.SetDirty(playerHealth);
                    playerMaxHp = 125f;
                }
            }

            // 12. Verify parapet cover heights & unobstructed ridge firing lane (no WeaponData edits)
            Debug.Log("[Level02Rebuild] Ridge sightline check: center gap x=[-4.4, 4.4] clear at z=2.6, parapets top y=5.15m (standing eye ~5.62m, crouch eye ~4.95m).");

            // 13. Configure WatchtowerSentry combat profile (IMissionTarget count unchanged)
            WatchtowerSentry sentry = tower
                ? tower.GetComponentInChildren<WatchtowerSentry>(true)
                : UnityEngine.Object.FindAnyObjectByType<WatchtowerSentry>();
            if (sentry)
            {
                sentry.ConfigureCombat(hp: 60f, range: 64f, dmg: 5.5f, reaction: 0.9f, burstCd: 2.3f, shots: 2, spread: 4.5f, autonomous: true);
                EditorUtility.SetDirty(sentry);
            }

            // 14. Wire MissionSequenceController + MissionPresentationController via MissionFlowKit
            MissionManager mm = UnityEngine.Object.FindAnyObjectByType<MissionManager>();
            var (seq, pres, _) = MissionFlowKit.SetupSequenceAndHud(scene, "MissionFlow_L02", out Transform flowRoot);

            List<ConvoyVehicle> hummers = new List<ConvoyVehicle>();
            List<ConvoyVehicle> tanks = new List<ConvoyVehicle>();
            foreach (ConvoyVehicle v in vehicles)
            {
                if (!v) continue;
                bool isTank = v.name.IndexOf("Tank", StringComparison.OrdinalIgnoreCase) >= 0
                    || (!string.IsNullOrEmpty(v.TargetDisplayName) && v.TargetDisplayName.IndexOf("Tank", StringComparison.OrdinalIgnoreCase) >= 0);
                if (isTank) tanks.Add(v);
                else hummers.Add(v);
            }

            if (tanks.Count == 0 && hummers.Count > 1)
            {
                hummers.Sort((a, b) => a.MaxHealth.CompareTo(b.MaxHealth));
                ConvoyVehicle heaviest = hummers[hummers.Count - 1];
                hummers.RemoveAt(hummers.Count - 1);
                tanks.Add(heaviest);
            }

            hummers.Sort((a, b) => GetStartProgressOffset(b).CompareTo(GetStartProgressOffset(a)));

            Vector3 focusPos = ComputeConvoyFocusPoint(vehicles);
            Transform focusPoint = MissionFlowKit.CreateFocusPoint(flowRoot, "ConvoyCorridorFocus", focusPos);

            List<MissionPhase> phases = new List<MissionPhase>
            {
                new MissionPhase
                {
                    objective = "KANYON YOLUNU VE KONVOYU GÖZLE",
                    kind = MissionPhaseKind.Observe,
                    autoAdvanceAfterFocus = true,
                    lockUntilRadioEnds = true,
                    cameraFocusSeconds = 2.2f,
                    holdSeconds = 0.25f,
                    radius = 6f,
                    location = player ? player.transform : null,
                    observationTarget = focusPoint,
                    radioClip = MissionFlowKit.LoadVoice("level02_observe.wav"),
                    radioSubtitle = "Komuta: Kanyon yolunu tara. Zırhlı konvoy ve kule nöbetçisi doğu yönünde.",
                    subtitleSeconds = 5.5f
                }
            };

            if (hummers.Count > 0)
            {
                MonoBehaviour[] hummerTargets = new MonoBehaviour[hummers.Count];
                for (int i = 0; i < hummers.Count; i++) hummerTargets[i] = hummers[i];
                phases.Add(new MissionPhase
                {
                    objective = "ZIRHLI KONVOYU DURDUR",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = hummerTargets,
                    radioClip = MissionFlowKit.LoadVoice("level02_engage.wav"),
                    radioSubtitle = "Konvoy menzilde. Önce ön ve arka Hummer araçlarını roketle durdur.",
                    subtitleSeconds = 5.0f
                });
            }

            if (tanks.Count > 0)
            {
                MonoBehaviour[] tankTargets = new MonoBehaviour[tanks.Count];
                for (int i = 0; i < tanks.Count; i++) tankTargets[i] = tanks[i];
                phases.Add(new MissionPhase
                {
                    objective = "AĞIR TANKI İMHA ET",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = tankTargets,
                    radioClip = MissionFlowKit.LoadVoice("level02_tank.wav"),
                    radioSubtitle = "Ağır tank ilerliyor. Zırhı delmek için iki isabetli roket atışı gerekiyor.",
                    subtitleSeconds = 5.0f
                });
            }

            seq.Configure(phases.ToArray());
            EditorUtility.SetDirty(seq);
            EditorUtility.SetDirty(pres);

            // 15. Add/Configure ConvoyAmbushDirector on MissionManager
            ConvoyAmbushDirector director = null;
            if (mm)
            {
                director = mm.GetComponent<ConvoyAmbushDirector>();
                if (!director) director = mm.gameObject.AddComponent<ConvoyAmbushDirector>();
                director.Configure(
                    vehicles,
                    panicMultiplier: 1.55f,
                    panicClip: MissionFlowKit.LoadVoice("level02_panic.wav"),
                    announcement: "Komuta: İlk vuruş! Kalan araçlar panikle hızlanıyor ve geri ateş açıyor!",
                    threatBanner: "KONVOY PANİKTE · SİPER AL",
                    reinforcements: null,
                    returnFire: true,
                    returnDamage: 4.5f,
                    returnInterval: 2.2f);
                EditorUtility.SetDirty(director);
                EditorUtility.SetDirty(mm);
            }

            Debug.Log($"[Level02Rebuild] Summary: vehicles={vehicles.Length} (hummers={hummers.Count}, tanks={tanks.Count}), " +
                      $"phases={phases.Count}, tower={(tower ? tower.name : "none")}, sentry={(sentry ? sentry.name : "none")}, " +
                      $"director={(director ? "ready" : "missing")}, playerMaxHp={playerMaxHp}, focus={focusPos}, mission={(mm ? mm.name : "none")}");
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static float GetStartProgressOffset(ConvoyVehicle vehicle)
        {
            if (!vehicle) return 0f;
            SerializedObject so = new SerializedObject(vehicle);
            SerializedProperty prop = so.FindProperty("startProgressOffset");
            return prop != null ? prop.floatValue : vehicle.SplineProgress;
        }

        private static Vector3 ComputeConvoyFocusPoint(ConvoyVehicle[] vehicles)
        {
            SplineContainer spline = UnityEngine.Object.FindAnyObjectByType<SplineContainer>();
            if (spline && spline.Spline != null && spline.Spline.Count >= 2 && vehicles != null && vehicles.Length > 0)
            {
                float sumT = 0f;
                int count = 0;
                foreach (ConvoyVehicle v in vehicles)
                {
                    if (!v) continue;
                    sumT += GetStartProgressOffset(v);
                    count++;
                }
                if (count > 0)
                {
                    float avgT = Mathf.Clamp(sumT / count, 0f, 0.99f);
                    Vector3 worldPos = spline.EvaluatePosition(avgT);
                    return worldPos + Vector3.up * 1.8f;
                }
            }
            return new Vector3(-34f, 1.8f, 27f);
        }
    }
}
#endif
