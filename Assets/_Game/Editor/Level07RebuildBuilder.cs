#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FpsGame.Gameplay;
using MobileTacticalFPS.Combat;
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
    /// Level 07 (Combined Arms) — Option A Stylized Low-Poly Deep Indigo-Amber Twilight Canyon.
    /// Preserves all 3 convoy vehicles, 1 escort helicopter, 5 Enemies_L7 infantry (9 targets total),
    /// elevated command ridge (Player maxHealth=135f, RPG 1+9=10 rockets), and re-bakes NavMeshSurface_L7.
    /// </summary>
    public static class Level07RebuildBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Level07_CombinedArms.unity";
        private const string RootName = "L07_Blockout";
        private const string MaterialFolder = "Assets/_Game/Materials/Level07";
        private static float _roadZ = 30f;

        public static StylizedTheme CreateTheme() => new StylizedTheme
        {
            Prefix = "L07",
            MaterialFolder = MaterialFolder,
            // Deep indigo-violet twilight canyon with warm fiery amber rim light
            SandColor = new Color(0.66f, 0.45f, 0.36f),
            SlopeColor = new Color(0.46f, 0.28f, 0.29f),
            RockSlopeColor = new Color(0.30f, 0.21f, 0.28f),
            HighRidgeColor = new Color(0.56f, 0.34f, 0.33f),
            ShadowTint = new Color(0.16f, 0.14f, 0.30f, 1f),
            RimColor = new Color(1.0f, 0.62f, 0.34f, 1f),
            RimStrength = 0.22f,

            SunEuler = new Vector3(12f, 136f, 0f),
            SunColor = new Color(1.0f, 0.62f, 0.38f),
            SunIntensity = 1.38f,
            FogColor = new Color(0.34f, 0.24f, 0.38f),
            FogStart = 50f,
            FogEnd = 210f,
            AmbientSky = new Color(0.24f, 0.26f, 0.56f),
            AmbientEquator = new Color(0.52f, 0.32f, 0.36f),
            AmbientGround = new Color(0.18f, 0.14f, 0.22f),

            SkyZenith = new Color(0.06f, 0.08f, 0.28f, 1f),
            SkyHorizon = new Color(0.86f, 0.38f, 0.28f, 1f),
            SkyGround = new Color(0.28f, 0.16f, 0.24f, 1f),
            SkySunColor = new Color(1.0f, 0.70f, 0.38f, 1f),
            SkyCloudTint = new Color(0.92f, 0.54f, 0.44f, 1f),
            SkySunSize = 0.0022f,
            SkySunGlow = 0.78f,
            SkyExposure = 0.98f,

            CloudTop = new Color(0.96f, 0.64f, 0.50f, 1f),
            CloudBottom = new Color(0.34f, 0.24f, 0.42f, 1f),

            MountainNear = new Color(0.34f, 0.20f, 0.32f),
            MountainInner = new Color(0.24f, 0.16f, 0.34f),
            MountainOuter = new Color(0.16f, 0.13f, 0.30f),

            RockA = new Color(0.42f, 0.28f, 0.29f),
            RockWarm = new Color(0.52f, 0.32f, 0.29f),
            RockDark = new Color(0.28f, 0.20f, 0.26f),
            DesertSage = new Color(0.30f, 0.32f, 0.26f),
            DryGrass = new Color(0.54f, 0.40f, 0.28f),
            DeadWood = new Color(0.30f, 0.22f, 0.20f),

            BloomIntensity = 0.42f,
            BloomThreshold = 0.90f,
            VignetteIntensity = 0.22f,
            PostExposure = 0.14f,
            Contrast = 15f,
            Saturation = 12f
        };

        public static float GroundHeight(float x, float z)
        {
            // Flat elevated south command ridge (x:-10..10, z:-4..6) at y=4.0m
            if (Mathf.Abs(x) <= 10f && z >= -4f && z <= 6f)
                return 4.0f;

            // Keep wide valley combat floor & convoy highway completely flat at y=0
            if (Mathf.Abs(z - _roadZ) <= 12f || (Mathf.Abs(x) <= 32f && z >= 18f && z <= 42f))
                return 0f;

            float ridgeX = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(10f, 20f, Mathf.Abs(x)));
            float ridgeZ = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(6f, 14f, z))
                         * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-16f, -4f, z));
            float ridge = 4.0f * ridgeX * ridgeZ;

            float sideWallX = Mathf.Clamp01(Mathf.InverseLerp(50f, 74f, Mathf.Abs(x)));
            float northWallZ = Mathf.Clamp01(Mathf.InverseLerp(45f, 68f, z));
            float southWallZ = Mathf.Clamp01(Mathf.InverseLerp(-14f, -34f, z));
            float edge = Mathf.Clamp01(Mathf.Max(sideWallX, Mathf.Max(northWallZ, southWallZ)));

            float relief = 1.2f + Mathf.Sin(x * 0.05f) * 0.5f + Mathf.Cos(z * 0.055f) * 0.5f;
            float ridges =
                StylizedLevelKit.RidgeBump(x, z, -74f, 40f, 28f, 34f, 17.5f, 12f) +
                StylizedLevelKit.RidgeBump(x, z, 74f, 40f, 28f, 34f, 18.0f, -12f) +
                StylizedLevelKit.RidgeBump(x, z, -28f, 68f, 36f, 22f, 18.5f, 8f) +
                StylizedLevelKit.RidgeBump(x, z, 32f, 68f, 36f, 22f, 17.5f, -8f) +
                StylizedLevelKit.RidgeBump(x, z, 0f, -46f, 48f, 22f, 13.5f, 0f);

            float h = ridge + (relief + ridges) * edge;
            float padLock = Mathf.Min(
                StylizedLevelKit.PadClearFactor(x, z, -30f, 44f, 8f, 14f),
                StylizedLevelKit.PadClearFactor(x, z, 32f, 44f, 8f, 14f));
            return Mathf.Max(0f, h * Mathf.Lerp(0.05f, 1f, padLock));
        }

        [MenuItem("MobileTacticalFPS/Level 07/Rebuild Stylized Canyon")]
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
                Debug.Log("[Level07Rebuild] Stylized twilight canyon rebuilt cleanly.");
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

            Vector3[] roadPts = ReadConvoyRoadPoints(out float avgRoadZ);
            _roadZ = avgRoadZ;
            Debug.Log($"[Level07Rebuild] GroundConvoySpline avgZ={_roadZ:F2}, pts={roadPts.Length}");

            StylizedLevelKit.RetireLegacyEnvironment(scene, RootName, "ForestSafetyGroundCollider", "Terrain_Continuous");

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            Material coverMat = StylizedLevelKit.FlatMat(theme, "Cover", theme.CoverColor, 0.12f);
            Material trimMat = StylizedLevelKit.FlatMat(theme, "ConcreteTrim", theme.ConcreteTrim, 0.16f);
            Material steelMat = StylizedLevelKit.FlatMat(theme, "DarkSteel", theme.DarkSteel, 0.38f, 0.62f);
            Material woodMat = StylizedLevelKit.FlatMat(theme, "WeatheredWood", theme.Wood, 0.08f);
            Material roadMat = StylizedLevelKit.FlatMat(theme, "Road", theme.RoadColor, 0.18f);
            Material amberMat = StylizedLevelKit.FlatMat(theme, "GateAccent", new Color(0.95f, 0.58f, 0.18f), 0.18f);
            Material redMat = StylizedLevelKit.FlatMat(theme, "DangerCrimson", new Color(0.80f, 0.20f, 0.16f), 0.16f);
            Material bulbMat = StylizedLevelKit.UnlitMat(theme, "LanternBulb", new Color(3.0f, 1.85f, 0.90f, 1f));

            // V3 twilight canyon tactical materials
            Material sandbagMat = StylizedLevelKit.FlatMat(theme, "Sandbag", new Color(0.56f, 0.44f, 0.34f), 0.06f);
            Material oliveMat = StylizedLevelKit.FlatMat(theme, "OliveDrab", new Color(0.28f, 0.33f, 0.24f), 0.18f);
            Material containerRedMat = StylizedLevelKit.FlatMat(theme, "ContainerRust", new Color(0.50f, 0.22f, 0.19f), 0.20f);
            Material containerSlateMat = StylizedLevelKit.FlatMat(theme, "ContainerSlate", new Color(0.22f, 0.29f, 0.38f), 0.22f);
            Material containerOchreMat = StylizedLevelKit.FlatMat(theme, "ContainerOchre", new Color(0.58f, 0.41f, 0.24f), 0.18f);
            Material tankCharredMat = StylizedLevelKit.FlatMat(theme, "CharredSteel", new Color(0.18f, 0.16f, 0.19f), 0.16f, 0.42f);
            Material tankFuelMat = StylizedLevelKit.FlatMat(theme, "FuelTank", new Color(0.60f, 0.56f, 0.52f), 0.28f, 0.35f);
            Material solarPanelMat = StylizedLevelKit.FlatMat(theme, "SolarPanel", new Color(0.09f, 0.16f, 0.32f), 0.62f, 0.45f);
            Material tarpMat = StylizedLevelKit.FlatMat(theme, "CamoTarp", new Color(0.32f, 0.30f, 0.24f), 0.05f);
            Material cliffDuskMat = StylizedLevelKit.FlatMat(theme, "CliffDusk", theme.RockA, 0.08f);
            Material cliffWarmMat = StylizedLevelKit.FlatMat(theme, "CliffWarm", theme.RockWarm, 0.08f);
            Material cliffDarkMat = StylizedLevelKit.FlatMat(theme, "CliffDark", theme.RockDark, 0.08f);
            Material dryGrassMat = StylizedLevelKit.FlatMat(theme, "DryGrassAccent", theme.DryGrass, 0.04f);
            Material beaconRedMat = StylizedLevelKit.UnlitMat(theme, "AviationBeaconRed", new Color(4.0f, 0.45f, 0.32f, 1f));
            Material floodGlowMat = StylizedLevelKit.UnlitMat(theme, "FloodGlow", new Color(3.6f, 2.55f, 1.35f, 1f));

            // 1. Faceted twilight canyon terrain (96x76x6 = 43,776 verts < 65,535; covers x=-110..+139.6 past GroundConvoySpline east end x=130)
            StylizedLevelKit.BuildFacetedTerrain(root.transform, theme, -110f, -68f, 96, 76, 2.6f, GroundHeight);

            // 2. Elevated command ridge concrete pad (zero z-fighting, widened for rear aerial-fire shelters & west ramp) + tactical 1.10m front parapets
            const float padTopY = 4.14f;
            StylizedLevelKit.BuildPropFoundation(root.transform, "Ridge_ConcretePad", 0f, 1.0f, 0f, 19.4f, 10.0f,
                (x, z) => 4.0f, roadMat, 0.14f);
            StylizedLevelKit.DecorativeBox(root.transform, "PadTrim_N", new Vector3(1.2f, padTopY + 0.012f, 5.65f), Quaternion.identity, new Vector3(16.2f, 0.024f, 0.24f), amberMat);
            StylizedLevelKit.BuildConcreteWall(root.transform, "Ridge_ParapetW", -7.2f, 4.9f, new Vector3(2.4f, 0.95f, 0.58f), 0f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "Ridge_ParapetE", 7.2f, 4.9f, new Vector3(2.4f, 0.95f, 0.58f), 0f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Ridge_SandbagW", -4.8f, 4.75f, 0f, 2.2f, true, (x, z) => padTopY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Ridge_SandbagE", 4.8f, 4.75f, 0f, 2.2f, true, (x, z) => padTopY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildOverheadCoverBay(root.transform, "OverheadShelter_RidgeW", -5.6f, -2.2f, 0f, 4.2f, 3.2f, 3.0f,
                (x, z) => padTopY, coverMat, steelMat, trimMat, openFront: true);
            StylizedLevelKit.BuildOverheadCoverBay(root.transform, "OverheadShelter_RidgeE", 5.6f, -2.2f, 0f, 4.2f, 3.2f, 3.0f,
                (x, z) => padTopY, coverMat, steelMat, trimMat, openFront: true);
            StylizedLevelKit.BuildSupplyDepotCluster(root.transform, "Ridge_SupplyDepot", 8.2f, 2.8f, -90f, (x, z) => padTopY, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Ridge_AmmoCrate", StylizedLevelKit.Box003, -5.4f, 3.5f, 15f, (x, z) => padTopY, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Ridge_Barrel", StylizedLevelKit.Barrel005, 5.4f, 3.6f, -15f, (x, z) => padTopY, true);
            // Smooth 17.0° NavMesh-friendly ramp down west ridge flank to valley floor (keeps center sightlines 100% open)
            StylizedLevelKit.BuildWalkableRamp(root.transform, "Ridge_RampW",
                new Vector3(-8.4f, 0.0f, 19.5f),
                new Vector3(-8.4f, padTopY, 6.0f),
                width: 2.6f, thickness: 0.26f,
                surfaceMat: roadMat, trimMat: trimMat, addGuardRails: true);

            // 3. Clean matte asphalt highway along GroundConvoySpline
            StylizedLevelKit.BuildRoad(root.transform, theme, roadPts, 4.8f, (x, z) => 0.02f, addDashes: true);

            // 3b. Twin road checkpoint gantries + north-shoulder guard posts (keeps ridge -> highway RPG sightline 100% open!)
            SampleRoadAtX(roadPts, -34f, out Vector3 gatePosW, out float gateYawW);
            StylizedLevelKit.BuildCheckpointGantry(root.transform, "CheckpointGantry_W",
                gatePosW.x, gatePosW.z, gateYawW, 6.8f, 6.8f, GroundHeight,
                trimMat, steelMat, amberMat, redMat, floodGlowMat);
            StylizedLevelKit.BuildRoadsideGuardPost(root.transform, "GuardPost_W",
                gatePosW.x - 2.6f, gatePosW.z + 6.8f, 0f, GroundHeight,
                trimMat, coverMat, steelMat, amberMat, bulbMat);

            SampleRoadAtX(roadPts, 34f, out Vector3 gatePosE, out float gateYawE);
            StylizedLevelKit.BuildCheckpointGantry(root.transform, "CheckpointGantry_E",
                gatePosE.x, gatePosE.z, gateYawE, 6.8f, 6.8f, GroundHeight,
                trimMat, steelMat, amberMat, redMat, floodGlowMat);
            StylizedLevelKit.BuildRoadsideGuardPost(root.transform, "GuardPost_E",
                gatePosE.x + 4.6f, gatePosE.z + 6.8f, 0f, GroundHeight,
                trimMat, coverMat, steelMat, amberMat, bulbMat);

            // 4. Valley tactical cover (clear of all 5 Enemies_L7 soldiers, flank lanes and convoy highway!)
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_SW", -18f, 21.0f, new Vector3(3.4f, 1.12f, 0.68f), 10f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_SC", 8f, 21.0f, new Vector3(3.4f, 1.12f, 0.68f), -10f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_NW", -22f, 39.2f, new Vector3(3.6f, 1.18f, 0.72f), -8f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "ValleyCover_NE", 16f, 39.2f, new Vector3(3.6f, 1.18f, 0.72f), 8f, GroundHeight, coverMat, trimMat, steelMat, true);

            // Layered V3 sandbag emplacements preserving wide infantry, west ramp exit & reinforcement lanes
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Valley_Sandbag_SW", -13.8f, 19.8f, 12f, 2.8f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Valley_Sandbag_SC", 13.8f, 20.2f, -12f, 3.0f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Valley_Sandbag_NW", -10.5f, 39.0f, 174f, 3.2f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Valley_Sandbag_NE", 8.5f, 39.0f, 186f, 3.2f, true, GroundHeight, sandbagMat, woodMat, steelMat);

            // 4b. V3 shipping containers & concrete T-wall compound perimeter (north/outer flanks keep ridge firing arc clear!)
            StylizedLevelKit.BuildShippingContainer(root.transform, "Container_NW_Rust", -32.0f, 38.0f, 4f, containerRedMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(root.transform, "Container_NE_Slate", 29.0f, 38.0f, -5f, containerSlateMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(root.transform, "Container_SE_Ochre", 39.5f, 39.5f, -10f, containerOchreMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(root.transform, "Container_SW_Slate", -41.5f, 39.5f, 10f, containerSlateMat, steelMat, GroundHeight, true);

            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_NW", -7.5f, 43.2f, 4f, 4.6f, 2.2f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_NE", 10.0f, 43.2f, -4f, 4.6f, 2.2f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_SouthW", -48.0f, 10.5f, 18f, 6.2f, 2.1f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_SouthE", 48.0f, 10.5f, -18f, 6.2f, 2.1f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_NorthW_Rim", -44.0f, 46.8f, 28f, 5.8f, 2.3f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(root.transform, "TWall_NorthE_Rim", 44.5f, 46.8f, -28f, 5.8f, 2.3f, GroundHeight, coverMat, trimMat, amberMat, true);

            // 5. Foundation-padded tents, radio, twin fortified outpost blocks & stronghold infrastructure
            StylizedLevelKit.BuildPropFoundation(root.transform, "CampTentW_Pad", -30f, 44f, 18f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Camp_TentW", StylizedLevelKit.Tent002, -30f, 44f, 18f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "CampTentE_Pad", 32f, 44f, -18f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Camp_TentE", StylizedLevelKit.Tent010, 32f, 44f, -18f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "Radio_Pad", 2f, 44f, 6f, 4.8f, 7.8f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Valley_Radio", StylizedLevelKit.Radiostation001, 2f, 44f, 6f, GroundHeight, true, 1f, -0.04f);

            // Twin fortified outpost command blocks facing south into the valley compound
            StylizedLevelKit.BuildFortifiedOutpostBlock(root.transform, "OutpostBlock_W", -18.0f, 47.5f, -16f,
                new Vector3(9.2f, 4.4f, 6.2f), GroundHeight, coverMat, trimMat, steelMat, bulbMat);
            StylizedLevelKit.BuildFortifiedOutpostBlock(root.transform, "OutpostBlock_E", 19.0f, 47.5f, 16f,
                new Vector3(9.2f, 4.4f, 6.2f), GroundHeight, coverMat, trimMat, steelMat, bulbMat);

            // Fuel battery, radar comms array & solar relay tower
            StylizedLevelKit.BuildFuelTankBattery(root.transform, "FuelBattery_SW", -40.5f, 17.0f, -18f, 3,
                GroundHeight, trimMat, steelMat, tankFuelMat, redMat);
            StylizedLevelKit.BuildRadarCommsArray(root.transform, "RadarArray_NW", -8.2f, 49.5f, -12f,
                GroundHeight, trimMat, steelMat, amberMat, beaconRedMat);
            StylizedLevelKit.BuildSolarRelayTower(root.transform, "SolarRelay_NE", 10.2f, 49.2f, 15f,
                GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconRedMat);

            // Camo canopy shelters & logistics supply depot clusters
            StylizedLevelKit.BuildCamoCanopyShelter(root.transform, "Canopy_SW", -19.8f, 13.0f, 8f, 6.2f, 4.4f, GroundHeight, steelMat, tarpMat, woodMat);
            StylizedLevelKit.BuildCamoCanopyShelter(root.transform, "Canopy_SE", 20.5f, 13.0f, -8f, 6.2f, 4.4f, GroundHeight, steelMat, tarpMat, woodMat);
            StylizedLevelKit.BuildSupplyDepotCluster(root.transform, "Depot_TentW", -24.8f, 41.6f, 14f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(root.transform, "Depot_TentE", 26.2f, 41.6f, -14f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(root.transform, "Depot_FuelSW", -32.8f, 17.6f, -22f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(root.transform, "Depot_SouthE", 14.2f, 16.5f, 18f, GroundHeight, woodMat, oliveMat, steelMat, redMat);

            // Battle scars (strictly off-road on north/outer flanks so ridge RPG line stays 100% open)
            StylizedLevelKit.BuildDestroyedTankHulk(root.transform, "DestroyedTank_SW", -54.0f, 44.0f, 42f, GroundHeight, tankCharredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(root.transform, "BurnedWreck_SE", 1, 52.0f, 42.0f, -118f, 5.5f, GroundHeight, tankCharredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(root.transform, "BurnedWreck_NW", 2, -42.5f, 38.6f, 64f, -4.0f, GroundHeight, tankCharredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(root.transform, "BurnedWreck_NE", 3, 42.5f, 38.8f, -52f, 4.5f, GroundHeight, tankCharredMat, steelMat);

            // Dramatic twilight floodlights (point lights sparingly: 2 hero compound masts only!)
            StylizedLevelKit.BuildTacticalSpotlightMast(root.transform, "SpotlightMast_CompoundW", -11.2f, 41.0f, -16f, 7.4f, GroundHeight, trimMat, steelMat, floodGlowMat, addPointLight: true);
            StylizedLevelKit.BuildTacticalSpotlightMast(root.transform, "SpotlightMast_CompoundE", 11.8f, 41.0f, 16f, 7.4f, GroundHeight, trimMat, steelMat, floodGlowMat, addPointLight: true);
            StylizedLevelKit.BuildTacticalSpotlightMast(root.transform, "SpotlightMast_FuelSW", -34.5f, 19.5f, 155f, 6.4f, GroundHeight, trimMat, steelMat, floodGlowMat, addPointLight: false);
            StylizedLevelKit.BuildTacticalSpotlightMast(root.transform, "SpotlightMast_YardSE", 34.0f, 19.5f, -155f, 6.4f, GroundHeight, trimMat, steelMat, floodGlowMat, addPointLight: false);

            GameObject towerWest = StylizedLevelKit.BuildWatchtower(root.transform, theme, "Tower_West", "A",
                -38f, 42f, 132f, GroundHeight,
                addSearchlight: true, range: 60f, spotAngle: 26f, intensity: 95f,
                traverseSpeed: 0.34f, endDwell: 0.8f, startPhase: 0.1f,
                scanXZ: new[] { new Vector2(-20f, 28f), new Vector2(4f, 32f) },
                addSentry: true, sentryLocalFace: Vector3.forward);

            GameObject towerEast = StylizedLevelKit.BuildWatchtower(root.transform, theme, "Tower_East", "B",
                40f, 42f, 228f, GroundHeight,
                addSearchlight: true, range: 60f, spotAngle: 26f, intensity: 95f,
                traverseSpeed: 0.38f, endDwell: 0.8f, startPhase: 0.55f,
                scanXZ: new[] { new Vector2(22f, 28f), new Vector2(-2f, 32f) },
                addSentry: true, sentryLocalFace: Vector3.forward);

            WatchtowerSentry[] sentries =
            {
                towerWest ? towerWest.GetComponentInChildren<WatchtowerSentry>(true) : null,
                towerEast ? towerEast.GetComponentInChildren<WatchtowerSentry>(true) : null
            };
            int configuredSentries = 0;
            foreach (WatchtowerSentry sentry in sentries)
            {
                if (!sentry) continue;
                sentry.ConfigureCombat(hp: 65f, range: 78f, dmg: 5.5f, reaction: 0.9f, burstCd: 2.3f, shots: 2, spread: 4.5f, autonomous: true);
                EditorUtility.SetDirty(sentry);
                configuredSentries++;
            }

            // Continuous utility line north of highway
            float poleZ = _roadZ + 11.5f;
            Vector2[] poles = {
                new Vector2(-68f, poleZ), new Vector2(-42f, poleZ), new Vector2(-14f, poleZ),
                new Vector2(14f, poleZ), new Vector2(42f, poleZ), new Vector2(68f, poleZ)
            };
            StylizedLevelKit.BuildContinuousUtilityLine(root.transform, "PowerPole", poles, GroundHeight,
                woodMat, steelMat, out Vector3[] leftIns, out Vector3[] rightIns);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_Radio", leftIns[2],
                new Vector3(2f, GroundHeight(2f, 44f) + 2.55f, 44f), 0.7f, steelMat);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_TowerW", rightIns[1],
                new Vector3(-38f, GroundHeight(-38f, 42f) + 9.6f, 42f), 0.9f, steelMat);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_TowerE", rightIns[4],
                new Vector3(40f, GroundHeight(40f, 42f) + 9.6f, 42f), 0.9f, steelMat);

            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_W", -26f, _roadZ - 7.5f, 12f, GroundHeight, steelMat, amberMat, redMat);
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_E", 26f, _roadZ - 7.5f, -12f, GroundHeight, steelMat, amberMat, redMat);

            // 6. Dusk canyon mesas (framing walls — 100% clear of highway mouth, heli loop & player spawn!)
            var mesas = new (int variant, float x, float z, float yaw, Vector3 s, Material mat)[]
            {
                // West & East canyon mouth buttresses (strictly outside z=22..38 road corridor!)
                (1, -68f, 8f, 22f, new Vector3(1.55f, 1.35f, 1.40f), cliffWarmMat),
                (2, -68f, 52f, -34f, new Vector3(1.60f, 1.45f, 1.45f), cliffDuskMat),
                (3, -86f, 4f, 48f, new Vector3(1.85f, 1.65f, 1.70f), cliffDarkMat),
                (4, -88f, 56f, -18f, new Vector3(1.90f, 1.70f, 1.75f), cliffDarkMat),
                (5, 68f, 8f, -26f, new Vector3(1.55f, 1.35f, 1.40f), cliffWarmMat),
                (6, 68f, 52f, 32f, new Vector3(1.60f, 1.45f, 1.45f), cliffDuskMat),
                (7, 86f, 4f, -44f, new Vector3(1.85f, 1.65f, 1.70f), cliffDarkMat),
                (1, 88f, 56f, 16f, new Vector3(1.90f, 1.70f, 1.75f), cliffDarkMat),
                // North canyon backwall mesas (kept low enough for wide open heli sky dome)
                (2, -48f, 68f, 12f, new Vector3(1.75f, 1.25f, 1.50f), cliffDuskMat),
                (4, -20f, 72f, -24f, new Vector3(1.85f, 1.35f, 1.55f), cliffWarmMat),
                (5, 12f, 74f, 18f, new Vector3(1.90f, 1.38f, 1.60f), cliffDuskMat),
                (6, 44f, 69f, -14f, new Vector3(1.75f, 1.28f, 1.50f), cliffWarmMat),
                // South flanking rear mesas
                (3, -46f, -24f, 36f, new Vector3(1.70f, 1.40f, 1.55f), cliffDarkMat),
                (7, 46f, -24f, -38f, new Vector3(1.70f, 1.40f, 1.55f), cliffDarkMat),
                (2, -22f, -32f, 8f, new Vector3(1.55f, 1.20f, 1.45f), cliffDuskMat),
                (5, 22f, -32f, -10f, new Vector3(1.55f, 1.20f, 1.45f), cliffDuskMat)
            };
            for (int i = 0; i < mesas.Length; i++)
                StylizedLevelKit.PlaceStylizedCliff(root.transform, $"TwilightMesa_{i}",
                    mesas[i].variant, mesas[i].x, mesas[i].z, mesas[i].yaw, mesas[i].s, 1.0f,
                    GroundHeight, mesas[i].mat, solid: false);

            // 6b. Twilight canyon rocks, dense rock ribs & scree, dead pines & dry scrub
            var rocks = new (float x, float z, Vector3 s, float yaw, float tilt)[]
            {
                (-50f, 14f, new Vector3(3.6f, 1.8f, 2.8f), 25f, 6f),
                (50f, 14f, new Vector3(3.5f, 1.7f, 2.7f), -42f, -5f),
                (-54f, 48f, new Vector3(4.2f, 2.1f, 3.2f), 68f, 5f),
                (54f, 48f, new Vector3(4.0f, 2.0f, 3.0f), -75f, -6f),
                (-20f, -6f, new Vector3(3.2f, 1.6f, 2.5f), 40f, 4f),
                (20f, -6f, new Vector3(3.2f, 1.6f, 2.5f), -35f, -5f),
                (0f, 56f, new Vector3(4.0f, 2.0f, 3.2f), 15f, 5f)
            };
            for (int i = 0; i < rocks.Length; i++)
                StylizedLevelKit.PlaceGroundedRock(root.transform, theme, $"TwilightRock_{i}",
                    StylizedLevelKit.GenericRock, rocks[i].x, rocks[i].z, rocks[i].yaw, rocks[i].tilt, rocks[i].s, GroundHeight, true);

            Vector2[] screeSpots = {
                // South command ridge flanking slopes
                new Vector2(-13f, -2f), new Vector2(-16f, 3f), new Vector2(-21f, 7f), new Vector2(-26f, 2f),
                new Vector2(-31f, 6f), new Vector2(-38f, 4f), new Vector2(-14f, -8f),
                new Vector2(13f, -2f), new Vector2(16f, 3f), new Vector2(21f, 7f), new Vector2(26f, 2f),
                new Vector2(31f, 6f), new Vector2(38f, 4f), new Vector2(14f, -8f),
                // North rim foothills behind compound
                new Vector2(-52f, 56f), new Vector2(-43f, 54f), new Vector2(-34f, 56f), new Vector2(-26f, 55f),
                new Vector2(-16f, 57f), new Vector2(-6f, 56f), new Vector2(6f, 58f), new Vector2(16f, 56f),
                new Vector2(26f, 55f), new Vector2(35f, 57f), new Vector2(44f, 55f), new Vector2(53f, 58f),
                // Outer canyon mouth shoulders (strictly outside highway corridor)
                new Vector2(-54f, 10f), new Vector2(-58f, 14f), new Vector2(-56f, 47f), new Vector2(-60f, 52f),
                new Vector2(54f, 10f), new Vector2(58f, 14f), new Vector2(56f, 47f), new Vector2(60f, 52f)
            };
            StylizedLevelKit.BuildCanyonRockRibsAndScree(root.transform, "CanyonRockRibs_L07",
                screeSpots, 707, GroundHeight,
                new[] { cliffDuskMat, cliffWarmMat, cliffDarkMat }, dryGrassMat, woodMat);

            Vector2[] deadPines = {
                new Vector2(-40f, 18f), new Vector2(40f, 18f), new Vector2(-48f, 36f),
                new Vector2(48f, 36f), new Vector2(-18f, 48f), new Vector2(18f, 48f),
                new Vector2(-24f, -4f), new Vector2(24f, -4f)
            };
            for (int i = 0; i < deadPines.Length; i++)
                StylizedLevelKit.PlaceDeadPine(root.transform, theme, $"DeadPine_{i}",
                    deadPines[i].x, deadPines[i].y, i * 49f, 0.9f + (i % 3) * 0.14f, GroundHeight);

            Vector2[] clusters = {
                new Vector2(-28f, 18f), new Vector2(28f, 18f), new Vector2(-36f, 22f),
                new Vector2(36f, 22f), new Vector2(-12f, 44f), new Vector2(12f, 44f)
            };
            for (int i = 0; i < clusters.Length; i++)
                StylizedLevelKit.PlaceDesertCluster(root.transform, theme, i, clusters[i].x, clusters[i].y, GroundHeight);

            // 7. Warm twilight camp lanterns (vivid contrast against indigo twilight!)
            GameObject lanterns = new GameObject("Camp_Lanterns");
            lanterns.transform.SetParent(root.transform, false);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_RidgeW", -3.2f, 1.0f, 2.3f, 14f, 4.0f, new Color(1f, 0.68f, 0.30f), (x, z) => padTopY, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_RidgeE", 3.2f, 1.0f, 2.3f, 14f, 4.0f, new Color(1f, 0.68f, 0.30f), (x, z) => padTopY, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_Radio", 5.5f, 42.5f, 2.4f, 16f, 5.2f, new Color(1f, 0.72f, 0.36f), GroundHeight, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_TentW", -24.5f, 42f, 2.4f, 16f, 5.0f, new Color(1f, 0.70f, 0.34f), GroundHeight, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_TentE", 26.5f, 42f, 2.4f, 16f, 5.0f, new Color(1f, 0.70f, 0.34f), GroundHeight, steelMat, bulbMat);

            // 8. Twilight horizon ridges, 3D clouds, ambience, lighting & Layer 2 perimeter bounds
            Vector2 horizonCenter = new Vector2(0f, 28f);
            StylizedLevelKit.BuildHorizonMountains(root.transform, theme, horizonCenter, 145f, 205f, 275f, 1.02f);
            StylizedLevelKit.BuildStylizedSkyClouds(root.transform, theme, horizonCenter, 14, 140f, 88f, 1.0f);
            StylizedLevelKit.BuildAmbience(root.transform, theme, 0.16f);
            StylizedLevelKit.ConfigureLightingAndSkybox(root.transform, theme);
            StylizedLevelKit.BuildPerimeterBounds(root.transform, -48f, 48f, -10f, 48f, 22f);
            int staticFlagsCount = StylizedLevelKit.ApplyStaticEnvironmentFlags(root, true);

            // 9. Headlights on all 3 convoy vehicles
            ConvoyVehicle[] vehicles = UnityEngine.Object.FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Array.Sort(vehicles, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            foreach (ConvoyVehicle v in vehicles)
            {
                StylizedLevelKit.BuildVehicleHeadlights(v, theme, 68f);
                EditorUtility.SetDirty(v.gameObject);
            }

            // 10. Clean EditMode airborne pose & opt-in telegraphed air combat for escort helicopter
            AirTarget heli = UnityEngine.Object.FindAnyObjectByType<AirTarget>();
            if (heli)
            {
                heli.transform.SetPositionAndRotation(new Vector3(12f, 22f, 46f), Quaternion.Euler(0f, 115f, 0f));
                const string heliBanner = "ESKORT HELİKOPTER SALDIRIYOR · SİPER AL";
                heli.ConfigureAirCombat(
                    enableAirAttack: true,
                    interval: 7.5f,
                    telegraphSec: 1.4f,
                    damage: 5.5f,
                    burstShots: 3,
                    suppressionThreshold: 25f,
                    range: 200f,
                    threatBanner: heliBanner);
                SerializedObject heliSo = new SerializedObject(heli);
                heliSo.FindProperty("enableSplineOrLoopAirAttack").boolValue = true;
                heliSo.FindProperty("airAttackInterval").floatValue = 7.5f;
                heliSo.FindProperty("airTelegraphDuration").floatValue = 1.4f;
                heliSo.FindProperty("airAttackDamage").floatValue = 5.5f;
                heliSo.FindProperty("airAttackBurstShots").intValue = 3;
                heliSo.FindProperty("airAttackSuppressionThreshold").floatValue = 25f;
                heliSo.FindProperty("airAttackRange").floatValue = 200f;
                heliSo.FindProperty("airAttackThreatBanner").stringValue = heliBanner;
                heliSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(heli);
                EditorUtility.SetDirty(heli.transform);
            }

            // 11. Snap Player cleanly onto command ridge pad (preserve maxHealth=135f and RPG 1+9=10!)
            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            float playerMaxHp = -1f;
            if (player)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                player.transform.SetPositionAndRotation(new Vector3(0f, padTopY + 0.04f, 2.20f), Quaternion.identity);
                if (cc) cc.enabled = true;
                HealthComponent hp = player.GetComponent<HealthComponent>();
                if (hp) playerMaxHp = hp.MaxHealth;
                EditorUtility.SetDirty(player.transform);
            }

            // 12. Re-bake existing NavMeshSurface_L7 (PhysicsColliders) after terrain & props!
            NavMeshSurface nms = UnityEngine.Object.FindAnyObjectByType<NavMeshSurface>();
            if (!nms)
            {
                GameObject nmsGo = new GameObject("NavMeshSurface_L7");
                nmsGo.transform.SetParent(root.transform, false);
                nms = nmsGo.AddComponent<NavMeshSurface>();
            }
            nms.collectObjects = CollectObjects.All;
            nms.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nms.BuildNavMesh();

            GameObject enemiesRoot = GameObject.Find("Enemies_L7");
            EnemySoldierAI[] soldiers = enemiesRoot
                ? enemiesRoot.GetComponentsInChildren<EnemySoldierAI>(false)
                : UnityEngine.Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            Array.Sort(soldiers, (a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (EnemySoldierAI s in soldiers)
            {
                if (NavMesh.SamplePosition(s.transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    s.transform.position = hit.position;
                    EditorUtility.SetDirty(s.transform);
                }
                Debug.Log($"[Level07Rebuild] Soldier {s.name} pos={s.transform.position}");
            }

            // 13. Build 2 inactive flank reinforcement soldiers on baked NavMesh (TotalTargets stays 9!)
            var reinforcementObjects = new List<GameObject>();
            if (soldiers.Length > 0)
            {
                GameObject reinfRoot = new GameObject("L07_Reinforcements");
                reinfRoot.transform.SetParent(root.transform, false);

                (string name, Vector3 anchor, float yaw)[] flankSpecs =
                {
                    ("L07_FlankReinforcement_W", new Vector3(-28f, 0f, _roadZ - 6f), 152f),
                    ("L07_FlankReinforcement_E", new Vector3(28f, 0f, _roadZ - 6f), 208f)
                };

                GameObject template = soldiers[0].gameObject;
                foreach (var spec in flankSpecs)
                {
                    Vector3 spawnPos = spec.anchor;
                    if (NavMesh.SamplePosition(spec.anchor, out NavMeshHit reinfHit, 12f, NavMesh.AllAreas))
                        spawnPos = reinfHit.position;
                    else
                        Debug.LogWarning($"[Level07Rebuild] NavMesh sample fallback for {spec.name} near {spec.anchor}");

                    GameObject clone = UnityEngine.Object.Instantiate(template, spawnPos, Quaternion.Euler(0f, spec.yaw, 0f), reinfRoot.transform);
                    clone.name = spec.name;
                    EnemySoldierAI cloneAi = clone.GetComponent<EnemySoldierAI>();
                    if (cloneAi)
                    {
                        SerializedObject aiSo = new SerializedObject(cloneAi);
                        SerializedProperty wpProp = aiSo.FindProperty("patrolWaypoints");
                        if (wpProp != null)
                            wpProp.ClearArray();
                        aiSo.ApplyModifiedPropertiesWithoutUndo();
                        cloneAi.SetAlarmGroupId("L07_FlankReinforcements");
                        cloneAi.ConfigureCombatBalance(80f, 6.0f, 1.65f);
                        EditorUtility.SetDirty(cloneAi);
                    }
                    clone.SetActive(false);
                    EditorUtility.SetDirty(clone);
                    reinforcementObjects.Add(clone);
                }
            }

            // 14. Wire MissionSequenceController, MissionPresentationController, reinforcements & convoy ambush
            var (seq, pres, _) = MissionFlowKit.SetupSequenceAndHud(scene, "MissionFlow_L07", out Transform flowRoot);
            AudioClip observeClip = MissionFlowKit.LoadVoice("level07_observe.wav");
            AudioClip convoyClip = MissionFlowKit.LoadVoice("level07_convoy.wav");
            AudioClip infantryClip = MissionFlowKit.LoadVoice("level07_infantry.wav");
            AudioClip heliClip = MissionFlowKit.LoadVoice("level07_heli.wav");

            Transform observeFocus = MissionFlowKit.CreateFocusPoint(flowRoot, "Focus_TwilightCanyon",
                new Vector3(0f, 3.2f, _roadZ + 2f));

            var convoyTargets = new MonoBehaviour[vehicles.Length];
            for (int i = 0; i < vehicles.Length; i++)
                convoyTargets[i] = vehicles[i];

            var infantryTargets = new MonoBehaviour[soldiers.Length];
            for (int i = 0; i < soldiers.Length; i++)
                infantryTargets[i] = soldiers[i];

            MissionPhase[] phases =
            {
                new MissionPhase
                {
                    objective = "ALACAKARANLIK KANYONUNU GÖZLE",
                    kind = MissionPhaseKind.Observe,
                    location = player ? player.transform : flowRoot,
                    observationTarget = observeFocus,
                    radius = 6f,
                    cameraFocusSeconds = 2.3f,
                    holdSeconds = 0.25f,
                    autoAdvanceAfterFocus = true,
                    lockUntilRadioEnds = true,
                    radioClip = observeClip,
                    radioSubtitle = "Komuta: Alacakaranlık kanyonunu tara. Konvoy, piyade ve eskort helikopter tespit edildi.",
                    subtitleSeconds = 5.5f
                },
                new MissionPhase
                {
                    objective = "ZIRHLI KONVOYU DURDUR",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = convoyTargets,
                    releaseConvoyOnEnter = true,
                    radioClip = convoyClip,
                    radioSubtitle = "Birinci öncelik. Konvoy araçlarını roketle imha et.",
                    subtitleSeconds = 5f
                },
                new MissionPhase
                {
                    objective = "KANYON PİYADESİNİ TEMİZLE",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = infantryTargets,
                    radioClip = infantryClip,
                    radioSubtitle = "Konvoy kırıldı. Şimdi kanyon piyadesini temizle.",
                    subtitleSeconds = 5f
                },
                new MissionPhase
                {
                    objective = "ESKORT HELİKOPTERİ DÜŞÜR",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = heli ? new MonoBehaviour[] { heli } : Array.Empty<MonoBehaviour>(),
                    radioClip = heliClip,
                    radioSubtitle = "Son hedef. Eskort helikopteri gökyüzünden düşür.",
                    subtitleSeconds = 5f
                }
            };

            seq.Configure(phases);
            EditorUtility.SetDirty(seq);
            EditorUtility.SetDirty(pres);

            GameObject missionGo = seq.gameObject;
            AlarmReinforcementController reinforcements = missionGo.GetComponent<AlarmReinforcementController>();
            if (!reinforcements) reinforcements = missionGo.AddComponent<AlarmReinforcementController>();
            reinforcements.Configure(reinforcementObjects.ToArray(), 2.2f);
            reinforcements.ConfigureDetails(
                groupId: "L07_FlankReinforcements",
                announcement: "Komuta: Konvoy alarmı üzerine kanyon yanlarından takviye piyade ilerliyor!",
                threatBanner: "TAKVİYE PİYADE YAKLAŞIYOR",
                clip: infantryClip,
                maxHp: 80f,
                damagePerShot: 6.0f,
                burstCooldown: 1.65f);
            EditorUtility.SetDirty(reinforcements);

            ConvoyAmbushDirector ambush = missionGo.GetComponent<ConvoyAmbushDirector>();
            if (!ambush) ambush = missionGo.AddComponent<ConvoyAmbushDirector>();
            ambush.Configure(
                convoyVehicles: vehicles,
                panicMultiplier: 1.70f,
                panicClip: null,
                announcement: "Komuta: İlk vuruş! Zırhlı konvoy panikle hızlanıyor ve geri ateş açıyor!",
                threatBanner: "KONVOY PANİKTE · SİPER AL",
                reinforcements: reinforcements,
                returnFire: true,
                returnDamage: 5.0f,
                returnInterval: 2.0f);
            EditorUtility.SetDirty(ambush);
            EditorUtility.SetDirty(missionGo);

            Debug.Log($"[Level07Rebuild] Summary: convoy={vehicles.Length}, heli={(heli ? 1 : 0)}, soldiers={soldiers.Length}, reinforcements={reinforcementObjects.Count}, sentries={configuredSentries}, playerMaxHp={playerMaxHp:F0}, phases={phases.Length}, staticFlags={staticFlagsCount}, navMeshBaked=true");
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Vector3[] ReadConvoyRoadPoints(out float avgZ)
        {
            var pts = new List<Vector3>();
            GameObject spGo = GameObject.Find("GroundConvoySpline");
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
                Vector3 d0 = (pts[0] - pts[1]).normalized;
                Vector3 d1 = (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized;
                pts.Insert(0, pts[0] + d0 * 28f);
                pts.Add(pts[pts.Count - 1] + d1 * 28f);
                return pts.ToArray();
            }
            avgZ = 30f;
            return new[] { new Vector3(-84f, 0f, 30f), new Vector3(0f, 0f, 30f), new Vector3(84f, 0f, 30f) };
        }

        private static void SampleRoadAtX(Vector3[] roadPts, float targetX, out Vector3 point, out float roadYaw)
        {
            if (roadPts != null && roadPts.Length >= 2)
            {
                for (int i = 0; i < roadPts.Length - 1; i++)
                {
                    Vector3 a = roadPts[i];
                    Vector3 b = roadPts[i + 1];
                    float minX = Mathf.Min(a.x, b.x);
                    float maxX = Mathf.Max(a.x, b.x);
                    if (targetX < minX || targetX > maxX || Mathf.Abs(b.x - a.x) < 0.001f)
                        continue;

                    float t = Mathf.InverseLerp(a.x, b.x, targetX);
                    point = Vector3.Lerp(a, b, t);
                    Vector3 dir = b - a;
                    dir.y = 0f;
                    roadYaw = dir.sqrMagnitude > 0.0001f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : 90f;
                    return;
                }
            }
            point = new Vector3(targetX, 0f, _roadZ);
            roadYaw = 90f;
        }
    }
}
#endif
