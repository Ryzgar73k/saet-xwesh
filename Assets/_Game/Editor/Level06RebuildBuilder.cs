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
        private const float RoadWidth = 4.6f;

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
                Mathf.Min(
                    StylizedLevelKit.PadClearFactor(x, z, -24f, 42f, 8f, 13f),
                    StylizedLevelKit.PadClearFactor(x, z, 26f, 42f, 8f, 13f)),
                Mathf.Min(
                    Mathf.Min(
                        StylizedLevelKit.PadClearFactor(x, z, -10.5f, 41.2f, 6.5f, 10.5f),
                        StylizedLevelKit.PadClearFactor(x, z, 6.8f, 41.2f, 6.5f, 10.5f)),
                    Mathf.Min(
                        StylizedLevelKit.PadClearFactor(x, z, -1.8f, 40.8f, 5.5f, 9.5f),
                        Mathf.Min(
                            StylizedLevelKit.PadClearFactor(x, z, 36.5f, 40.2f, 6.0f, 10.0f),
                            StylizedLevelKit.PadClearFactor(x, z, -38.0f, 36.5f, 4.8f, 8.5f)))));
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
            Material beaconMat = StylizedLevelKit.UnlitMat(theme, "AviationBeacon", new Color(3.2f, 0.42f, 0.26f, 1f));
            Material rockAMat = StylizedLevelKit.FlatMat(theme, "MesaRockA", theme.RockA, 0.06f);
            Material rockWarmMat = StylizedLevelKit.FlatMat(theme, "MesaRockWarm", theme.RockWarm, 0.06f);
            Material rockDarkMat = StylizedLevelKit.FlatMat(theme, "MesaRockDark", theme.RockDark, 0.08f);
            Material dryGrassMat = StylizedLevelKit.FlatMat(theme, "DryGrass", theme.DryGrass, 0.06f);
            Material sandbagMat = StylizedLevelKit.FlatMat(theme, "Sandbag", new Color(0.68f, 0.55f, 0.39f), 0.06f);
            Material tarpMat = StylizedLevelKit.FlatMat(theme, "CamoTarp", new Color(0.56f, 0.46f, 0.34f), 0.08f);
            Material containerRustMat = StylizedLevelKit.FlatMat(theme, "ContainerRust", new Color(0.64f, 0.29f, 0.19f), 0.22f, 0.28f);
            Material containerOliveMat = StylizedLevelKit.FlatMat(theme, "ContainerOlive", new Color(0.36f, 0.40f, 0.27f), 0.20f, 0.25f);
            Material containerSandMat = StylizedLevelKit.FlatMat(theme, "ContainerSand", new Color(0.66f, 0.52f, 0.36f), 0.18f, 0.20f);
            Material solarPanelMat = StylizedLevelKit.FlatMat(theme, "SolarPanel", new Color(0.12f, 0.20f, 0.36f), 0.58f, 0.30f);
            Material tankMat = StylizedLevelKit.FlatMat(theme, "FuelTank", new Color(0.72f, 0.65f, 0.54f), 0.24f, 0.22f);
            Material charredMat = StylizedLevelKit.FlatMat(theme, "CharredSteel", new Color(0.17f, 0.14f, 0.13f), 0.14f, 0.45f);
            Material oliveCrateMat = StylizedLevelKit.FlatMat(theme, "SupplyOlive", new Color(0.34f, 0.38f, 0.24f), 0.10f);

            // 1. Faceted sunset valley terrain (84x84x2 = 42,336 verts < 65,535)
            StylizedLevelKit.BuildFacetedTerrain(root.transform, theme, -105f, -65f, 84, 72, 2.5f, GroundHeight);

            // 2. Elevated south overlook pad (zero z-fighting) + tactical crouch cover (center firing lane clear) + flanking sandbags & east ramp landing
            const float padTopY = 2.12f;
            StylizedLevelKit.BuildPropFoundation(root.transform, "Ridge_ConcretePad", 0f, 0.2f, 0f, 13f, 8.5f,
                (x, z) => 2.0f, roadMat, 0.12f);
            StylizedLevelKit.BuildPropFoundation(root.transform, "Ridge_RampLandingE", 7.9f, 2.2f, 0f, 2.8f, 4.6f,
                (x, z) => 2.0f, roadMat, 0.12f);
            StylizedLevelKit.DecorativeBox(root.transform, "PadTrim_N", new Vector3(0f, padTopY + 0.012f, 4.25f), Quaternion.identity, new Vector3(12.6f, 0.024f, 0.22f), amberMat);
            StylizedLevelKit.BuildConcreteWall(root.transform, "Ridge_CoverW", -5.6f, 3.6f, new Vector3(2.0f, 0.94f, 0.56f), 0f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "Ridge_CoverE", 5.6f, 3.6f, new Vector3(2.0f, 0.94f, 0.56f), 0f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Ridge_Crate", StylizedLevelKit.Box003, -5.6f, 1.4f, 15f, (x, z) => padTopY, true);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_RidgeFlankW", -7.5f, 2.4f, 18f, 2.4f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_RidgeFlankE", 8.2f, -1.6f, -20f, 2.4f, false, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSupplyDepotCluster(root.transform, "Supply_RidgeW", -7.6f, -1.6f, 22f, GroundHeight, woodMat, oliveCrateMat, steelMat, redMat);
            // Smooth 14.3° NavMesh-friendly ramp down east ridge flank to flat valley floor (center spawn LOS untouched)
            StylizedLevelKit.BuildWalkableRamp(root.transform, "Ridge_RampE",
                new Vector3(7.9f, 0.0f, 12.8f),
                new Vector3(7.9f, padTopY, 4.5f),
                width: 2.6f, thickness: 0.24f,
                surfaceMat: roadMat, trimMat: trimMat, addGuardRails: true);

            // 3. Clean matte asphalt highway along ConvoySpline
            StylizedLevelKit.BuildRoad(root.transform, theme, roadPts, RoadWidth, (x, z) => 0.02f, addDashes: true);

            // 3b. Dual checkpoint gantries & north-shoulder guard posts (clear width >= RoadWidth+2.8m, height >= 6.4m)
            const float gantryRoadClear = RoadWidth + 1.4f; // inner pedestal clearance ~7.55m > 7.4m
            const float gantryHeight = 6.7f;
            float[] gantryXs = { -26f, 24f };
            string[] gantryTags = { "W", "E" };
            for (int i = 0; i < gantryXs.Length; i++)
            {
                SampleRoadAtX(roadPts, gantryXs[i], out float gz, out Vector3 gDir);
                float gYaw = Mathf.Atan2(gDir.x, gDir.z) * Mathf.Rad2Deg;
                Vector3 roadLeft = new Vector3(-gDir.z, 0f, gDir.x); // north of eastbound road
                float boothYaw = Mathf.Atan2(roadLeft.x, roadLeft.z) * Mathf.Rad2Deg; // WinFront (-Z) faces south toward road
                Vector3 boothPos = new Vector3(gantryXs[i], 0f, gz) + roadLeft * 7.4f;

                StylizedLevelKit.BuildCheckpointGantry(root.transform, $"CheckpointGantry_{gantryTags[i]}",
                    gantryXs[i], gz, gYaw, gantryRoadClear, gantryHeight, GroundHeight,
                    coverMat, steelMat, amberMat, redMat, bulbMat);
                StylizedLevelKit.BuildRoadsideGuardPost(root.transform, $"GuardPost_{gantryTags[i]}",
                    boothPos.x, boothPos.z, boothYaw, GroundHeight,
                    trimMat, coverMat, steelMat, amberMat, bulbMat);
            }

            // 4. Midground tactical cover clusters & multi-lane V3 cover yard (spaced clear of soldiers, ramp exit & reinforcement flanks; center spawn LOS open)
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_NW", -14.0f, 13.8f, new Vector3(3.6f, 0.92f, 0.72f), 16f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_NE", 14.8f, 14.4f, new Vector3(3.6f, 0.92f, 0.72f), -16f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_MidW", -5.5f, 36.2f, new Vector3(3.8f, 1.25f, 0.76f), -8f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_MidE", 6.5f, 36.2f, new Vector3(3.8f, 1.25f, 0.76f), 8f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "CoverCrate_W", StylizedLevelKit.Box005, -16.8f, 14.8f, 22f, GroundHeight, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "CoverBarrel_E", StylizedLevelKit.Barrel005, 17.6f, 15.2f, -15f, GroundHeight, true);

            // Multi-lane shipping containers flanking north/outer edges (keeps ridge -> highway RPG sightline 100% open!)
            StylizedLevelKit.BuildShippingContainer(root.transform, "Container_MidW", -31.0f, 36.8f, 10f, containerSandMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(root.transform, "Container_MidE", 33.5f, 35.8f, -10f, containerRustMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(root.transform, "Container_WestNorth", -38.0f, 36.5f, 88f, containerOliveMat, steelMat, GroundHeight, true);

            // Concrete T-walls framing outer south approach flanks, garrison wings & north courtyard
            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_SouthW", -22.5f, 7.2f, 18f, 4.4f, 1.9f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_SouthE", 22.5f, 7.2f, -18f, 4.4f, 1.9f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_NW", -16.5f, _roadZ + 7.2f, 0f, 4.4f, 2.0f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_WestWing", -35.5f, _roadZ + 6.8f, 16f, 4.2f, 2.1f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_EastWing", 37.5f, _roadZ + 9.6f, -14f, 4.2f, 2.1f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_NorthCenter", -0.2f, 35.2f, 0f, 3.8f, 1.95f, GroundHeight, coverMat, trimMat, amberMat, true);

            // Sandbag emplacements creating crisp multi-lane crouch cover stepping stones (clear of soldiers, ramp exit & center sightline)
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_ValleySW", -7.2f, 13.8f, 10f, 2.6f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_ValleySE", 10.8f, 15.8f, -18f, 2.6f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_RoadNorthW", -10.5f, _roadZ + 6.2f, 192f, 2.6f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_RoadNorthE", 8.2f, _roadZ + 6.6f, 168f, 2.6f, false, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_EastFlankMid", 22.8f, 17.6f, -18f, 2.6f, false, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_EastApproach", 29.2f, 16.5f, -24f, 2.8f, true, GroundHeight, sandbagMat, woodMat, steelMat);

            // 5. Valley garrison buildings, tents, fuel farm, radar, solar relays, canopies, depot & watchtower (addSentry: true keeps 7 targets!)
            StylizedLevelKit.BuildFortifiedOutpostBlock(root.transform, "Garrison_OpsW", -10.5f, 41.2f, 0f, new Vector3(7.0f, 3.5f, 4.5f), GroundHeight, coverMat, trimMat, steelMat, bulbMat);
            StylizedLevelKit.BuildFortifiedOutpostBlock(root.transform, "Garrison_BarracksE", 6.8f, 41.2f, 0f, new Vector3(6.6f, 3.4f, 4.3f), GroundHeight, coverMat, trimMat, steelMat, bulbMat);

            StylizedLevelKit.BuildPropFoundation(root.transform, "CampTentW_Pad", -24f, 42f, 16f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Camp_TentW", StylizedLevelKit.Tent002, -24f, 42f, 16f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "CampTentE_Pad", 26f, 42f, -18f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Camp_TentE", StylizedLevelKit.Tent010, 26f, 42f, -18f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "Radio_Pad", 17f, 40f, 14f, 4.8f, 7.8f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Valley_Radio", StylizedLevelKit.Radiostation001, 17f, 40f, 14f, GroundHeight, true, 1f, -0.04f);

            // V3 Industrial & Comms infrastructure facing the sunset courtyard
            StylizedLevelKit.BuildFuelTankBattery(root.transform, "Valley_FuelBattery", 36.5f, 40.2f, 0f, 2, GroundHeight, trimMat, steelMat, tankMat, redMat);
            StylizedLevelKit.BuildRadarCommsArray(root.transform, "Valley_RadarArray", -1.8f, 40.8f, 0f, GroundHeight, trimMat, steelMat, amberMat, beaconMat);
            StylizedLevelKit.BuildSolarRelayTower(root.transform, "SolarRelay_East", 21.8f, 35.8f, -16f, GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconMat);
            StylizedLevelKit.BuildSolarRelayTower(root.transform, "SolarRelay_West", -29.5f, 9.5f, 24f, GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconMat);

            // Camo canopy shelters & supply clusters
            StylizedLevelKit.BuildCamoCanopyShelter(root.transform, "Canopy_WestCamp", -18.8f, 36.0f, 12f, 5.2f, 4.0f, GroundHeight, steelMat, tarpMat, woodMat);
            StylizedLevelKit.BuildCamoCanopyShelter(root.transform, "Canopy_EastCamp", 30.5f, 36.8f, -14f, 5.0f, 3.8f, GroundHeight, steelMat, tarpMat, woodMat);
            StylizedLevelKit.BuildSupplyDepotCluster(root.transform, "Supply_WestYard", -27.8f, 16.6f, 14f, GroundHeight, woodMat, oliveCrateMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(root.transform, "Supply_EastYard", 18.8f, 16.5f, -18f, GroundHeight, woodMat, oliveCrateMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(root.transform, "Supply_Courtyard", -17.1f, 40.8f, 175f, GroundHeight, woodMat, oliveCrateMat, steelMat, redMat);

            // Battle scars off-road (clear of convoy spline & east reinforcement lane)
            StylizedLevelKit.BuildDestroyedTankHulk(root.transform, "DestroyedTank_West", -30.5f, 15.0f, 54f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(root.transform, "BurnedWreck_SE", 1, 30.5f, 11.8f, -62f, 6f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(root.transform, "BurnedWreck_NW", 2, -36.5f, 20.6f, 34f, -7f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(root.transform, "BurnedWreck_NE", 3, 38.0f, 19.6f, -40f, 5f, GroundHeight, charredMat, steelMat);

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

            // 6. Golden-hour mesa cliffs framing the valley slopes (clear of convoy spline & player approach)
            var mesas = new (int variant, float x, float z, float yaw, Vector3 scale, float ySink)[]
            {
                (1, -66f, _roadZ - 20f, 18f, new Vector3(1.55f, 1.35f, 1.45f), 2.2f),
                (2, -74f, _roadZ + 22f, -24f, new Vector3(1.65f, 1.50f, 1.50f), 2.6f),
                (3, -55f, 49f, 32f, new Vector3(1.40f, 1.25f, 1.35f), 2.4f),
                (4, 66f, _roadZ - 20f, -16f, new Vector3(1.55f, 1.38f, 1.42f), 2.2f),
                (5, 74f, _roadZ + 22f, 26f, new Vector3(1.68f, 1.52f, 1.50f), 2.6f),
                (6, 55f, 49f, -30f, new Vector3(1.42f, 1.28f, 1.35f), 2.4f),
                (7, -32f, 59f, 12f, new Vector3(1.90f, 1.65f, 1.55f), 3.0f),
                (2, 0f, 63f, -6f, new Vector3(2.10f, 1.80f, 1.65f), 3.2f),
                (4, 34f, 59f, -14f, new Vector3(1.88f, 1.62f, 1.52f), 3.0f),
                (3, -38f, -22f, 28f, new Vector3(1.55f, 1.30f, 1.40f), 2.6f),
                (5, 38f, -22f, -28f, new Vector3(1.55f, 1.30f, 1.40f), 2.6f)
            };
            Material[] mesaMats = { rockWarmMat, rockAMat, rockDarkMat };
            GameObject mesaRoot = new GameObject("Valley_Mesas");
            mesaRoot.transform.SetParent(root.transform, false);
            for (int i = 0; i < mesas.Length; i++)
                StylizedLevelKit.PlaceStylizedCliff(mesaRoot.transform, $"Mesa_{i}", mesas[i].variant,
                    mesas[i].x, mesas[i].z, mesas[i].yaw, mesas[i].scale, mesas[i].ySink,
                    GroundHeight, mesaMats[i % mesaMats.Length], solid: false);

            // 6b. Sunset rocks, dead pines, cacti & desert scrub (zero green trees/shrubs!)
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

            // Dense canyon rock ribs & scree hugging valley slopes so 1st-person views have zero bare flat facets
            Vector2[] screeSpots =
            {
                // West slope
                new Vector2(-46f, 8f), new Vector2(-49f, 14f), new Vector2(-52f, 19f), new Vector2(-48f, 32f),
                new Vector2(-51f, 37f), new Vector2(-47f, 42f), new Vector2(-44f, 4f), new Vector2(-55f, 11f),
                // East slope
                new Vector2(46f, 8f), new Vector2(49f, 14f), new Vector2(52f, 19f), new Vector2(48f, 32f),
                new Vector2(51f, 37f), new Vector2(47f, 42f), new Vector2(44f, 4f), new Vector2(55f, 11f),
                // North ridge backdrop
                new Vector2(-38f, 46f), new Vector2(-30f, 48f), new Vector2(-22f, 49f), new Vector2(-14f, 47f),
                new Vector2(-6f, 48f), new Vector2(6f, 49f), new Vector2(14f, 47f), new Vector2(22f, 49f),
                new Vector2(30f, 48f), new Vector2(38f, 46f),
                // South ridge flanks (behind/beside player plateau)
                new Vector2(-26f, -10f), new Vector2(-19f, -12f), new Vector2(-12f, -11f), new Vector2(-4f, -13f),
                new Vector2(4f, -13f), new Vector2(12f, -11f), new Vector2(19f, -12f), new Vector2(26f, -10f),
                new Vector2(-24f, 2f), new Vector2(-29f, 5f), new Vector2(24f, 2f), new Vector2(29f, 5f)
            };
            StylizedLevelKit.BuildCanyonRockRibsAndScree(root.transform, "Valley_RockRibsAndScree",
                screeSpots, 606, GroundHeight, mesaMats, dryGrassMat, woodMat);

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

            // 7. Warm sunset lanterns & tactical floodlight masts
            GameObject lanterns = new GameObject("Camp_Lanterns");
            lanterns.transform.SetParent(root.transform, false);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_RidgeW", -6.0f, -3.2f, 2.2f, 12f, 3.0f, new Color(1f, 0.72f, 0.36f), (x, z) => padTopY, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_RidgeE", 6.0f, -3.2f, 2.2f, 12f, 3.0f, new Color(1f, 0.72f, 0.36f), (x, z) => padTopY, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_Radio", 20.5f, 38.5f, 2.4f, 14f, 3.6f, new Color(1f, 0.76f, 0.42f), GroundHeight, steelMat, bulbMat);

            GameObject floodMasts = new GameObject("Valley_Floodlights");
            floodMasts.transform.SetParent(root.transform, false);
            // BuildTacticalSpotlightMast lamp faces local -Z: yaw=180 aims north, yaw=0 aims south
            StylizedLevelKit.BuildTacticalSpotlightMast(floodMasts.transform, "FloodMast_WestGate", -29.5f, _roadZ - 5.4f, 162f, 5.8f, GroundHeight, trimMat, steelMat, bulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(floodMasts.transform, "FloodMast_EastGate", 27.5f, _roadZ - 5.4f, 198f, 5.8f, GroundHeight, trimMat, steelMat, bulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(floodMasts.transform, "FloodMast_CourtyardW", -13.8f, 37.4f, -25f, 5.6f, GroundHeight, trimMat, steelMat, bulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(floodMasts.transform, "FloodMast_CourtyardE", 12.2f, 37.8f, 25f, 5.6f, GroundHeight, trimMat, steelMat, bulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(floodMasts.transform, "FloodMast_RidgeW", -8.0f, 3.6f, -42f, 5.2f, GroundHeight, trimMat, steelMat, bulbMat, true);

            // 8. Sunset horizon ridges, 3D clouds, ambience, lighting & perimeter bounds (Layer 2)
            Vector2 horizonCenter = new Vector2(0f, 24f);
            StylizedLevelKit.BuildHorizonMountains(root.transform, theme, horizonCenter, 130f, 185f, 250f, 0.96f);
            StylizedLevelKit.BuildStylizedSkyClouds(root.transform, theme, horizonCenter, 14, 125f, 76f, 0.96f);
            StylizedLevelKit.BuildAmbience(root.transform, theme, 0.16f);
            StylizedLevelKit.ConfigureLightingAndSkybox(root.transform, theme);
            StylizedLevelKit.BuildPerimeterBounds(root.transform, -44f, 44f, -12f, 44f, 22f);
            int staticFlagsCount = StylizedLevelKit.ApplyStaticEnvironmentFlags(root, true);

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

            Debug.Log($"[Level06Rebuild] Summary: convoy={vehicles.Length}, soldiers={soldiers.Length}, reinforcements={reinfList.Count}, sentry={(sentry ? "on" : "off")}, staticFlags={staticFlagsCount}, navMeshBaked=true");
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void SampleRoadAtX(Vector3[] roadPts, float x, out float roadZ, out Vector3 eastDir)
        {
            roadZ = _roadZ;
            eastDir = Vector3.right;
            if (roadPts == null || roadPts.Length < 2)
                return;

            for (int i = 0; i < roadPts.Length - 1; i++)
            {
                Vector3 a = roadPts[i];
                Vector3 b = roadPts[i + 1];
                float minX = Mathf.Min(a.x, b.x);
                float maxX = Mathf.Max(a.x, b.x);
                if (x >= minX && x <= maxX && Mathf.Abs(b.x - a.x) > 0.001f)
                {
                    float t = Mathf.InverseLerp(a.x, b.x, x);
                    roadZ = Mathf.Lerp(a.z, b.z, t);
                    Vector3 d = new Vector3(b.x - a.x, 0f, b.z - a.z);
                    if (d.sqrMagnitude > 0.0001f)
                    {
                        d.Normalize();
                        eastDir = d.x >= 0f ? d : -d;
                    }
                    return;
                }
            }

            // Fallback to nearest endpoint segment if x lies outside spline bounds
            Vector3 first = roadPts[0];
            Vector3 last = roadPts[roadPts.Length - 1];
            bool useFirst = Mathf.Abs(x - first.x) <= Mathf.Abs(x - last.x);
            roadZ = useFirst ? first.z : last.z;
            Vector3 seg = useFirst ? (roadPts[1] - first) : (last - roadPts[roadPts.Length - 2]);
            seg.y = 0f;
            if (seg.sqrMagnitude > 0.0001f)
            {
                seg.Normalize();
                eastDir = seg.x >= 0f ? seg : -seg;
            }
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
