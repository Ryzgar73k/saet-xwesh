#if UNITY_EDITOR
using System;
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
    /// Level 03 (Drone Defense) — Option A Stylized Low-Poly High-Noon Desert Outpost (V3 Ultra-Detail).
    /// Crisp sky contrast makes dark assault drones and red attack telegraphs instantly readable.
    /// Preserves all 6 assault drones (ChasePlayer), Player outpost plateau, FrontParapet cover and open sky dome.
    /// </summary>
    public static class Level03RebuildBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Level03_DroneDefense.unity";
        private const string RootName = "L03_Blockout";
        private const string MaterialFolder = "Assets/_Game/Materials/Level03";

        public static StylizedTheme CreateTheme() => new StylizedTheme
        {
            Prefix = "L03",
            MaterialFolder = MaterialFolder,
            // Crisp high-noon sun-bleached desert mesa outpost
            SandColor = new Color(0.90f, 0.77f, 0.54f),
            SlopeColor = new Color(0.73f, 0.49f, 0.32f),
            RockSlopeColor = new Color(0.50f, 0.38f, 0.31f),
            HighRidgeColor = new Color(0.83f, 0.64f, 0.42f),
            ShadowTint = new Color(0.24f, 0.24f, 0.34f, 1f),
            RimColor = new Color(1.0f, 0.94f, 0.78f, 1f),
            RimStrength = 0.10f,

            SunEuler = new Vector3(44f, 145f, 0f),
            SunColor = new Color(1.0f, 0.96f, 0.86f),
            SunIntensity = 1.65f,
            FogColor = new Color(0.68f, 0.72f, 0.78f),
            FogStart = 58f,
            FogEnd = 205f,
            AmbientSky = new Color(0.50f, 0.66f, 0.88f),
            AmbientEquator = new Color(0.68f, 0.62f, 0.54f),
            AmbientGround = new Color(0.36f, 0.30f, 0.24f),

            SkyZenith = new Color(0.14f, 0.42f, 0.78f, 1f),
            SkyHorizon = new Color(0.82f, 0.82f, 0.78f, 1f),
            SkyGround = new Color(0.56f, 0.46f, 0.36f, 1f),
            SkySunColor = new Color(1.0f, 0.97f, 0.84f, 1f),
            SkyCloudTint = new Color(0.95f, 0.94f, 0.90f, 1f),
            SkySunSize = 0.0028f,
            SkySunGlow = 0.72f,
            SkyExposure = 0.92f,

            CloudTop = new Color(0.99f, 0.98f, 0.95f, 1f),
            CloudBottom = new Color(0.74f, 0.78f, 0.84f, 1f),

            MountainNear = new Color(0.62f, 0.48f, 0.38f),
            MountainInner = new Color(0.50f, 0.46f, 0.48f),
            MountainOuter = new Color(0.42f, 0.46f, 0.56f),

            RockA = new Color(0.60f, 0.47f, 0.34f),
            RockWarm = new Color(0.70f, 0.54f, 0.37f),
            RockDark = new Color(0.46f, 0.38f, 0.32f),
            DesertSage = new Color(0.44f, 0.46f, 0.29f),
            DryGrass = new Color(0.72f, 0.61f, 0.36f),
            DeadWood = new Color(0.43f, 0.34f, 0.24f),

            BloomIntensity = 0.26f,
            BloomThreshold = 1.08f,
            VignetteIntensity = 0.16f,
            PostExposure = 0.04f,
            Contrast = 11f,
            Saturation = 8f
        };

        public static float GroundHeight(float x, float z)
        {
            float dist = Mathf.Sqrt(x * x + z * z);
            // Wide flat desert outpost bowl (r <= 24m at y=0) with open sky dome for anti-drone combat
            float bowlClear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 44f, dist));
            float relief = 1.8f + Mathf.Sin(x * 0.07f) * 0.55f + Mathf.Cos(z * 0.08f) * 0.55f;

            // Surrounding stepped mesa rim framing the outpost
            float mesas =
                StylizedLevelKit.RidgeBump(x, z, -52f, 46f, 24f, 20f, 9.2f, 22f) +
                StylizedLevelKit.RidgeBump(x, z, 0f, 64f, 34f, 20f, 10.6f, 0f) +
                StylizedLevelKit.RidgeBump(x, z, 52f, 46f, 24f, 20f, 9.0f, -25f) +
                StylizedLevelKit.RidgeBump(x, z, -60f, -14f, 22f, 24f, 8.6f, 12f) +
                StylizedLevelKit.RidgeBump(x, z, 60f, -14f, 22f, 24f, 8.4f, -12f) +
                StylizedLevelKit.RidgeBump(x, z, -28f, -56f, 28f, 20f, 8.2f, -15f) +
                StylizedLevelKit.RidgeBump(x, z, 30f, -56f, 28f, 20f, 8.0f, 15f);

            float h = (relief + mesas) * bowlClear;
            float strata = -0.32f * Mathf.Sin(h * 1.45f) * Mathf.Clamp01((h - 2.6f) / 3.2f);
            float padLock = Mathf.Min(
                StylizedLevelKit.PadClearFactor(x, z, -22f, -16f, 8f, 14f),
                StylizedLevelKit.PadClearFactor(x, z, 22f, -16f, 8f, 14f));
            return Mathf.Max(0f, (h + strata) * Mathf.Lerp(0.15f, 1f, padLock));
        }

        [MenuItem("MobileTacticalFPS/Level 03/Rebuild Stylized Outpost")]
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
                Debug.Log("[Level03Rebuild] Stylized high-noon desert outpost rebuilt cleanly.");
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
            StylizedLevelKit.RetireLegacyEnvironment(scene, RootName, "ForestSafetyGroundCollider");

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            Material coverMat = StylizedLevelKit.FlatMat(theme, "Cover", theme.CoverColor, 0.12f);
            Material trimMat = StylizedLevelKit.FlatMat(theme, "ConcreteTrim", theme.ConcreteTrim, 0.16f);
            Material steelMat = StylizedLevelKit.FlatMat(theme, "DarkSteel", theme.DarkSteel, 0.38f, 0.62f);
            Material woodMat = StylizedLevelKit.FlatMat(theme, "WeatheredWood", theme.Wood, 0.08f);
            Material pathMat = StylizedLevelKit.FlatMat(theme, "Path", theme.PathColor, 0.06f);
            Material roadMat = StylizedLevelKit.FlatMat(theme, "Road", theme.RoadColor, 0.18f);
            Material amberMat = StylizedLevelKit.FlatMat(theme, "GateAccent", new Color(0.88f, 0.58f, 0.16f), 0.18f);
            Material redMat = StylizedLevelKit.FlatMat(theme, "DangerCrimson", new Color(0.74f, 0.18f, 0.14f), 0.16f);
            Material bulbMat = StylizedLevelKit.UnlitMat(theme, "LanternBulb", new Color(2.4f, 1.8f, 1.0f, 1f));
            Material beaconMat = StylizedLevelKit.UnlitMat(theme, "TowerBeacon", new Color(2.4f, 0.18f, 0.12f, 1f));
            Material rockMatA = StylizedLevelKit.FlatMat(theme, "StylizedRock", theme.RockA, 0.08f);
            Material rockMatWarm = StylizedLevelKit.FlatMat(theme, "StylizedRockWarm", theme.RockWarm, 0.08f);
            Material rockMatDark = StylizedLevelKit.FlatMat(theme, "StylizedRockDark", theme.RockDark, 0.08f);
            Material dryGrassMat = StylizedLevelKit.FlatMat(theme, "StylizedDryGrass", theme.DryGrass, 0.06f);
            Material deadWoodMat = StylizedLevelKit.FlatMat(theme, "StylizedDeadWood", theme.DeadWood, 0.06f);
            Material sandbagMat = StylizedLevelKit.FlatMat(theme, "Sandbag", new Color(0.76f, 0.67f, 0.49f), 0.05f);
            Material oliveContainerMat = StylizedLevelKit.FlatMat(theme, "OliveContainer", new Color(0.32f, 0.36f, 0.25f), 0.18f, 0.22f);
            Material tanContainerMat = StylizedLevelKit.FlatMat(theme, "DesertContainer", new Color(0.72f, 0.59f, 0.41f), 0.16f, 0.18f);
            Material rustContainerMat = StylizedLevelKit.FlatMat(theme, "RustContainer", new Color(0.56f, 0.30f, 0.20f), 0.16f, 0.20f);
            Material camoTarpMat = StylizedLevelKit.FlatMat(theme, "CamoTarp", new Color(0.62f, 0.55f, 0.38f), 0.06f);
            Material solarPanelMat = StylizedLevelKit.FlatMat(theme, "SolarPanel", new Color(0.11f, 0.22f, 0.36f), 0.55f, 0.38f);
            Material charredMat = StylizedLevelKit.FlatMat(theme, "CharredSteel", new Color(0.14f, 0.13f, 0.13f), 0.14f, 0.42f);

            // 1. Faceted terrain (84x84x2 = 14,112 tris -> 42,336 verts < 65535)
            StylizedLevelKit.BuildFacetedTerrain(root.transform, theme, -105f, -105f, 84, 84, 2.5f, GroundHeight);

            // 2. Concrete central helipad / outpost floor + amber tactical markings (open overhead!)
            StylizedLevelKit.BuildPropFoundation(root.transform, "Outpost_ConcretePad", 0f, 0f, 0f, 18f, 14f,
                (x, z) => 0f, roadMat, 0.05f);
            StylizedLevelKit.DecorativeBox(root.transform, "PadTrim_N", new Vector3(0f, 0.075f, 6.6f), Quaternion.identity, new Vector3(17.4f, 0.02f, 0.28f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "PadTrim_S", new Vector3(0f, 0.075f, -6.6f), Quaternion.identity, new Vector3(17.4f, 0.02f, 0.28f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "PadTrim_W", new Vector3(-8.6f, 0.075f, 0f), Quaternion.identity, new Vector3(0.28f, 0.02f, 13.4f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "PadTrim_E", new Vector3(8.6f, 0.075f, 0f), Quaternion.identity, new Vector3(0.28f, 0.02f, 13.4f), amberMat);

            // 3. Curved desert service paths radiating cleanly from outpost
            StylizedLevelKit.BuildChaikinStrip(root.transform, theme, "Path_ToWestCamp", new[] {
                new Vector3(-9f, 0f, -2f), new Vector3(-16f, 0f, -7f), new Vector3(-22f, 0f, -14f)
            }, 2.8f, GroundHeight, pathMat);
            StylizedLevelKit.BuildChaikinStrip(root.transform, theme, "Path_ToEastCamp", new[] {
                new Vector3(9f, 0f, -2f), new Vector3(16f, 0f, -7f), new Vector3(22f, 0f, -14f)
            }, 2.8f, GroundHeight, pathMat);
            StylizedLevelKit.BuildChaikinStrip(root.transform, theme, "Path_ToNorthGate", new[] {
                new Vector3(0f, 0f, 7f), new Vector3(0f, 0f, 18f), new Vector3(4f, 0f, 30f)
            }, 3.2f, GroundHeight, pathMat);

            // 4. Tactical concrete cover stations tall enough to break elevated drone LOS without blocking open sky sightlines
            StylizedLevelKit.BuildConcreteWall(root.transform, "Cover_NW", -11f, 11f, new Vector3(4.2f, 1.85f, 0.9f), 40f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Cover_NW_Crate", StylizedLevelKit.Box003, -9.2f, 9.6f, 25f, GroundHeight, true);

            StylizedLevelKit.BuildConcreteWall(root.transform, "Cover_NE", 11f, 11f, new Vector3(4.2f, 1.85f, 0.9f), -40f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Cover_NE_Barrel", StylizedLevelKit.Barrel005, 9.2f, 9.6f, 15f, GroundHeight, true);

            StylizedLevelKit.BuildConcreteWall(root.transform, "Cover_W", -14.5f, -1f, new Vector3(4.2f, 1.85f, 0.9f), 90f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Cover_W_Box", StylizedLevelKit.Box005, -13.0f, -3.2f, 12f, GroundHeight, true);

            StylizedLevelKit.BuildConcreteWall(root.transform, "Cover_E", 14.5f, -1f, new Vector3(4.2f, 1.85f, 0.9f), -90f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Cover_E_Tires", StylizedLevelKit.Tires001, 13.0f, -3.2f, -20f, GroundHeight, false);

            // Front stepped parapet at pad edge: standing players shoot cleanly over the 1.22m central lip
            // (eye 1.68m, muzzle 1.46m), crouched players stay shielded behind it, and 1.62m flanking wings break angled drone fire.
            // Note: lowHeight=1.22m + z=5.55m guarantees the Level03DeepPlayModeTests elevated ray
            // (0,7.38,18.5)->(0,1.08,5.3) intercepts CenterLip cleanly at z=5.59m inside [5.27..5.83].
            GameObject frontParapet = StylizedLevelKit.BuildTacticalStepParapet(
                root.transform, "FrontParapet", 0f, 5.55f, 0f, 7.6f, 1.22f, 1.62f,
                GroundHeight, coverMat, trimMat, steelMat);
            // Match CenterLip bounds with a solid Collider directly on the FrontParapet root to satisfy GetComponent<Collider>() contracts.
            BoxCollider frontParapetRootCol = frontParapet.AddComponent<BoxCollider>();
            frontParapetRootCol.center = new Vector3(0f, 0.61f, 0f);
            frontParapetRootCol.size = new Vector3(Mathf.Clamp(7.6f * 0.46f, 1.4f, 6.1f), 1.22f, 0.56f);

            // Strengthened circular cover loop flanks with clear >=2.8m maneuvering gaps between stations
            StylizedLevelKit.BuildConcreteWall(root.transform, "Cover_NW_Flank", -13.2f, 5.2f, new Vector3(3.0f, 1.65f, 0.72f), 68f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "Cover_NE_Flank", 13.2f, 5.2f, new Vector3(3.0f, 1.65f, 0.72f), -68f, GroundHeight, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "Cover_S_Loop", 0f, -10.4f, new Vector3(4.8f, 1.55f, 0.72f), 180f, GroundHeight, coverMat, trimMat, steelMat, true);

            // 2 aerial-fire overhead cover bays on rear/outer flanks (open front toward sky & drones; leaves central sky dome 100% open)
            StylizedLevelKit.BuildOverheadCoverBay(root.transform, "OverheadBay_West", -15.5f, -10.0f, 26f, 5.0f, 3.6f, 3.1f,
                GroundHeight, steelMat, steelMat, coverMat, openFront: true);
            StylizedLevelKit.BuildOverheadCoverBay(root.transform, "OverheadBay_East", 15.5f, -10.0f, -26f, 5.0f, 3.6f, 3.1f,
                GroundHeight, steelMat, steelMat, coverMat, openFront: true);

            // 5. Outpost buildings on grounded concrete foundation pads
            StylizedLevelKit.BuildPropFoundation(root.transform, "WestCamp_TentPad", -22f, -16f, 35f, 7.2f, 5.4f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "WestCamp_Tent", StylizedLevelKit.Tent002, -22f, -16f, 35f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "EastCamp_TentPad", 22f, -16f, -35f, 7.2f, 5.4f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "EastCamp_Tent", StylizedLevelKit.Tent010, 22f, -16f, -35f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "Radio_Pad", -19f, 17f, 145f, 4.6f, 7.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Outpost_Radio", StylizedLevelKit.Radiostation001, -19f, 17f, 145f, GroundHeight, true, 1f, -0.04f);

            // Perimeter watchtower with blinking aviation beacon (no aggressive searchlight in daytime)
            StylizedLevelKit.BuildWatchtower(root.transform, theme, "Outpost_Watchtower", "A",
                24f, 19f, 225f, GroundHeight,
                addSearchlight: false, range: 0f, spotAngle: 0f, intensity: 0f,
                traverseSpeed: 0f, endDwell: 0f, startPhase: 0f, scanXZ: null,
                addSentry: false, sentryLocalFace: Vector3.forward);

            // Utility line feeding radio station and watchtower
            Vector2[] poles = { new Vector2(-36f, 22f), new Vector2(-18f, 25f), new Vector2(0f, 26f), new Vector2(20f, 25f), new Vector2(36f, 22f) };
            StylizedLevelKit.BuildContinuousUtilityLine(root.transform, "PowerPole", poles, GroundHeight,
                woodMat, steelMat, out Vector3[] leftIns, out Vector3[] rightIns);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_Radio", leftIns[1],
                new Vector3(-19f, GroundHeight(-19f, 17f) + 3.4f, 17f), 0.9f, steelMat);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_Tower", rightIns[3],
                new Vector3(24f, GroundHeight(24f, 19f) + 9.6f, 19f), 1.0f, steelMat);

            // Tactical perimeter danger signboards
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_NW", -12f, 20f, 25f, GroundHeight, steelMat, amberMat, redMat);
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_NE", 12f, 20f, -25f, GroundHeight, steelMat, amberMat, redMat);

            // 5b. V3 Ultra-Detail Outpost Compound (flanking ops/barracks, comms, munitions yard, perimeter walls, sandbags, wrecks, outer mesas)
            GameObject v3Root = new GameObject("Outpost_V3_Details");
            v3Root.transform.SetParent(root.transform, false);

            // 2x Fortified ops/barracks flanking the central helipad (local -Z doors & windows face courtyard (0,0))
            StylizedLevelKit.BuildFortifiedOutpostBlock(v3Root.transform, "OpsBlock_West",
                -25.5f, 2.5f, FaceCourtyardYaw(-25.5f, 2.5f), new Vector3(9.0f, 3.8f, 5.2f),
                GroundHeight, coverMat, trimMat, steelMat, bulbMat);
            StylizedLevelKit.BuildFortifiedOutpostBlock(v3Root.transform, "BarracksBlock_East",
                25.5f, 2.5f, FaceCourtyardYaw(25.5f, 2.5f), new Vector3(9.4f, 3.8f, 5.4f),
                GroundHeight, coverMat, trimMat, steelMat, bulbMat);

            // 2x Radar Comms Arrays + 2x Solar Relay Towers with blinking beacons
            StylizedLevelKit.BuildRadarCommsArray(v3Root.transform, "RadarArray_NW",
                -26.5f, 16.5f, 135f, GroundHeight, trimMat, steelMat, amberMat, beaconMat);
            StylizedLevelKit.BuildRadarCommsArray(v3Root.transform, "RadarArray_SE",
                28.0f, -11.5f, -45f, GroundHeight, trimMat, steelMat, amberMat, beaconMat);
            StylizedLevelKit.BuildSolarRelayTower(v3Root.transform, "SolarRelay_W",
                -29.0f, -9.0f, 35f, GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconMat);
            StylizedLevelKit.BuildSolarRelayTower(v3Root.transform, "SolarRelay_NE",
                29.5f, 13.5f, -145f, GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconMat);

            // Shipping container munitions yard (rear SW/SE + outer W/E flanks; zero sky occlusion)
            StylizedLevelKit.BuildShippingContainer(v3Root.transform, "Container_Ammo_SW_A",
                -15.5f, -21.5f, 12f, oliveContainerMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(v3Root.transform, "Container_Ammo_SW_B",
                -13.8f, -25.2f, 8f, tanContainerMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(v3Root.transform, "Container_Ammo_SE_A",
                15.5f, -21.5f, -14f, rustContainerMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(v3Root.transform, "Container_Ammo_W_Yard",
                -32.5f, 9.5f, 86f, tanContainerMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(v3Root.transform, "Container_Ammo_E_Yard",
                32.5f, 9.5f, -86f, oliveContainerMat, steelMat, GroundHeight, true);

            // Concrete T-Wall perimeter enclosure with wide entry gaps (18.8m North drone-sightline gate, 16m South gate)
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root.transform, "TWall_N_W",
                -12.5f, 23.5f, 4f, 6.2f, 2.4f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root.transform, "TWall_N_E",
                12.5f, 23.5f, -4f, 6.2f, 2.4f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root.transform, "TWall_NW",
                -32.0f, 18.5f, 42f, 7.0f, 2.5f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root.transform, "TWall_NE",
                32.0f, 18.5f, -42f, 7.0f, 2.5f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root.transform, "TWall_SW",
                -32.5f, -15.5f, 128f, 7.5f, 2.5f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root.transform, "TWall_SE",
                32.5f, -15.5f, -128f, 7.5f, 2.5f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root.transform, "TWall_S_W",
                -14.5f, -29.5f, 180f, 7.6f, 2.5f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root.transform, "TWall_S_E",
                14.5f, -29.5f, 180f, 7.6f, 2.5f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root.transform, "TWall_S_W2",
                -25.0f, -25.5f, 155f, 6.5f, 2.5f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root.transform, "TWall_S_E2",
                25.0f, -25.5f, -155f, 6.5f, 2.5f, GroundHeight, coverMat, trimMat, amberMat, true);

            // Low-profile sandbag defensive pits ringing the central helipad (preserves spawn, FrontParapet & open sky)
            StylizedLevelKit.BuildSandbagEmplacement(v3Root.transform, "Sandbag_Pad_NW",
                -6.2f, 8.2f, -38f, 3.2f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(v3Root.transform, "Sandbag_Pad_NE",
                6.2f, 8.2f, 38f, 3.2f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(v3Root.transform, "Sandbag_Pad_W",
                -10.6f, 2.2f, -90f, 3.0f, false, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(v3Root.transform, "Sandbag_Pad_E",
                10.6f, 2.2f, 90f, 3.0f, false, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(v3Root.transform, "Sandbag_Pad_SW",
                -5.2f, -8.4f, -155f, 3.0f, true, GroundHeight, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(v3Root.transform, "Sandbag_Pad_SE",
                5.2f, -8.4f, 155f, 3.0f, true, GroundHeight, sandbagMat, woodMat, steelMat);

            // Camo canopy shelters & supply depot clusters
            StylizedLevelKit.BuildCamoCanopyShelter(v3Root.transform, "CamoCanopy_WestOps",
                -18.5f, 4.5f, -85f, 5.2f, 4.0f, GroundHeight, steelMat, camoTarpMat, woodMat);
            StylizedLevelKit.BuildCamoCanopyShelter(v3Root.transform, "CamoCanopy_EastYard",
                18.5f, 4.5f, 85f, 5.2f, 4.0f, GroundHeight, steelMat, camoTarpMat, woodMat);
            StylizedLevelKit.BuildCamoCanopyShelter(v3Root.transform, "CamoCanopy_SouthAmmo",
                0f, -15.5f, 0f, 5.6f, 4.0f, GroundHeight, steelMat, camoTarpMat, woodMat);

            StylizedLevelKit.BuildSupplyDepotCluster(v3Root.transform, "SupplyDepot_WestOps",
                -19.2f, 8.8f, 22f, GroundHeight, woodMat, oliveContainerMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root.transform, "SupplyDepot_EastOps",
                19.2f, 8.8f, -35f, GroundHeight, woodMat, oliveContainerMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root.transform, "SupplyDepot_SWYard",
                -17.8f, -18.0f, 110f, GroundHeight, woodMat, oliveContainerMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root.transform, "SupplyDepot_SEYard",
                17.8f, -18.0f, -110f, GroundHeight, woodMat, oliveContainerMat, steelMat, redMat);

            // Perimeter tactical floodlight masts (shadowless/no point light for crisp high-noon budget)
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root.transform, "SpotMast_NW",
                -15.5f, 14.0f, 28f, 6.4f, GroundHeight, trimMat, steelMat, bulbMat, false);
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root.transform, "SpotMast_NE",
                15.5f, 14.0f, -28f, 6.4f, GroundHeight, trimMat, steelMat, bulbMat, false);
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root.transform, "SpotMast_SW",
                -11.5f, -11.5f, 145f, 6.2f, GroundHeight, trimMat, steelMat, bulbMat, false);
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root.transform, "SpotMast_SE",
                11.5f, -11.5f, -145f, 6.2f, GroundHeight, trimMat, steelMat, bulbMat, false);

            // Burned vehicle battle scars outside fortified perimeter
            StylizedLevelKit.PlaceBurnedVehicleWreck(v3Root.transform, "Wreck_NorthApproach_W", 1,
                -11.5f, 34.5f, 38f, 4.5f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(v3Root.transform, "Wreck_NorthApproach_E", 2,
                16.5f, 36.0f, -125f, -5.0f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(v3Root.transform, "Wreck_SouthFlank", 3,
                -38.0f, -24.5f, 62f, 4.0f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(v3Root.transform, "Wreck_EastFlank", 1,
                39.5f, -5.5f, -78f, -3.5f, GroundHeight, charredMat, steelMat);

            // Outer procedural canyon mesa ring (all r >= 50m; North rim at r = 69..72m for 100% open sky & clear drone lanes!)
            GameObject mesaRing = new GameObject("Outer_CanyonMesaRing");
            mesaRing.transform.SetParent(v3Root.transform, false);
            Material[] mesaMats = { rockMatA, rockMatWarm, rockMatDark };
            var mesaDefs = new (int v, float x, float z, float yaw, Vector3 s, float sink)[]
            {
                // North rim behind all 6 drones (modest height to preserve wide open blue sky dome)
                (1, -46f, 54f, 22f, new Vector3(1.35f, 1.05f, 1.20f), 2.4f),
                (2, -22f, 66f, -14f, new Vector3(1.40f, 0.95f, 1.20f), 2.5f),
                (3, 0f, 72f, 8f, new Vector3(1.55f, 1.02f, 1.25f), 2.6f),
                (4, 24f, 65f, -28f, new Vector3(1.38f, 0.98f, 1.18f), 2.4f),
                (5, 46f, 54f, 35f, new Vector3(1.32f, 1.08f, 1.22f), 2.4f),
                // West & East canyon flanks (outside ±48m player bounds)
                (6, -52f, 26f, 72f, new Vector3(1.30f, 1.20f, 1.15f), 2.2f),
                (7, -50f, 0f, 94f, new Vector3(1.28f, 1.25f, 1.18f), 2.2f),
                (1, -52f, -26f, 118f, new Vector3(1.35f, 1.22f, 1.22f), 2.4f),
                (2, 52f, 26f, -72f, new Vector3(1.30f, 1.18f, 1.16f), 2.2f),
                (3, 50f, 0f, -94f, new Vector3(1.26f, 1.24f, 1.18f), 2.2f),
                (4, 52f, -26f, -118f, new Vector3(1.36f, 1.20f, 1.22f), 2.4f),
                // South rear canyon wall
                (5, -30f, -48f, 152f, new Vector3(1.32f, 1.18f, 1.18f), 2.4f),
                (6, 0f, -54f, 180f, new Vector3(1.50f, 1.22f, 1.26f), 2.6f),
                (7, 30f, -48f, -152f, new Vector3(1.34f, 1.16f, 1.20f), 2.4f)
            };
            for (int i = 0; i < mesaDefs.Length; i++)
            {
                var m = mesaDefs[i];
                StylizedLevelKit.PlaceStylizedCliff(mesaRing.transform, $"MesaCliff_{i}",
                    m.v, m.x, m.z, m.yaw, m.s, m.sink, GroundHeight, mesaMats[i % mesaMats.Length], false);
            }

            // Dense stratified rock ribs & desert scree along outer rim hills (r = 32..56m; skips north road exit corridor)
            Vector2[] rimScreeSpots =
            {
                new Vector2(-36f, 26f), new Vector2(-42f, 20f), new Vector2(-38f, 34f), new Vector2(-30f, 36f),
                new Vector2(-24f, 42f), new Vector2(-18f, 46f), new Vector2(-11f, 44f), new Vector2(-34f, 42f),
                new Vector2(-28f, 50f), new Vector2(-14f, 54f), new Vector2(-6f, 56f),  new Vector2(8f, 55f),
                new Vector2(14f, 52f),  new Vector2(22f, 48f),  new Vector2(30f, 46f),  new Vector2(36f, 40f),
                new Vector2(11f, 43f),  new Vector2(18f, 44f),  new Vector2(26f, 38f),  new Vector2(34f, 32f),
                new Vector2(40f, 24f),  new Vector2(44f, 18f),  new Vector2(42f, 8f),   new Vector2(45f, -2f),
                new Vector2(43f, -12f), new Vector2(40f, -20f), new Vector2(36f, -28f), new Vector2(32f, -34f),
                new Vector2(24f, -36f), new Vector2(16f, -38f), new Vector2(8f, -36f),  new Vector2(0f, -38f),
                new Vector2(-8f, -36f), new Vector2(-16f, -38f),new Vector2(-24f, -36f),new Vector2(-32f, -34f),
                new Vector2(-36f, -28f),new Vector2(-42f, -18f),new Vector2(-44f, -8f), new Vector2(-42f, 2f),
                new Vector2(-44f, 10f), new Vector2(-40f, -30f),new Vector2(-20f, -44f),new Vector2(-4f, -46f),
                new Vector2(12f, -45f), new Vector2(26f, -42f), new Vector2(44f, -30f), new Vector2(48f, 12f)
            };
            StylizedLevelKit.BuildCanyonRockRibsAndScree(v3Root.transform, "OuterRim_RockRibs",
                rimScreeSpots, 303, GroundHeight, mesaMats, dryGrassMat, deadWoodMat);

            // 6. Rocks, dead pines, cacti & desert scrub framing outer mesas (ZERO green trees/shrubs!)
            var rocks = new (float x, float z, Vector3 s, float yaw, float tilt)[]
            {
                (-34f, 28f, new Vector3(3.1f, 1.6f, 2.5f), 20f, 6f),
                (34f, 28f, new Vector3(3.0f, 1.5f, 2.4f), -50f, -5f),
                (-38f, -4f, new Vector3(2.8f, 1.4f, 2.2f), 85f, 5f),
                (38f, -4f, new Vector3(2.9f, 1.5f, 2.3f), -110f, -6f),
                (0f, 44f, new Vector3(3.6f, 1.8f, 2.9f), 12f, 5f),
                (-28f, -34f, new Vector3(3.0f, 1.6f, 2.5f), 140f, -4f),
                (28f, -34f, new Vector3(3.2f, 1.7f, 2.6f), -35f, 6f),
                (-18f, 38f, new Vector3(2.7f, 1.4f, 2.2f), 55f, -5f),
                (18f, 38f, new Vector3(2.6f, 1.3f, 2.1f), -70f, 5f),
                (-44f, 14f, new Vector3(3.4f, 1.7f, 2.7f), 30f, 6f),
                (44f, 14f, new Vector3(3.3f, 1.6f, 2.6f), -80f, -6f)
            };
            for (int i = 0; i < rocks.Length; i++)
                StylizedLevelKit.PlaceGroundedRock(root.transform, theme, $"MesaRock_{i}",
                    StylizedLevelKit.GenericRock, rocks[i].x, rocks[i].z, rocks[i].yaw, rocks[i].tilt, rocks[i].s, GroundHeight, true);

            Vector2[] deadPines = {
                new Vector2(-32f, 8f), new Vector2(32f, 8f), new Vector2(-28f, 26f),
                new Vector2(28f, 26f), new Vector2(-36f, -22f), new Vector2(36f, -22f),
                new Vector2(-12f, -32f), new Vector2(12f, -32f), new Vector2(8f, 40f),
                new Vector2(-10f, 42f)
            };
            for (int i = 0; i < deadPines.Length; i++)
                StylizedLevelKit.PlaceDeadPine(root.transform, theme, $"DeadPine_{i}",
                    deadPines[i].x, deadPines[i].y, i * 53f, 0.85f + (i % 3) * 0.14f, GroundHeight);

            Vector2[] cacti = {
                new Vector2(-20f, 6f), new Vector2(20f, 6f), new Vector2(-26f, 16f),
                new Vector2(26f, 10f), new Vector2(-14f, -22f), new Vector2(14f, -22f),
                new Vector2(-6f, 30f), new Vector2(12f, 29f)
            };
            for (int i = 0; i < cacti.Length; i++)
            {
                GameObject c = StylizedLevelKit.PlaceGroundedProp(root.transform, $"DesertCactus_{i}",
                    i % 2 == 0 ? StylizedLevelKit.Cactus01 : StylizedLevelKit.Cactus02,
                    cacti[i].x, cacti[i].y, i * 71f, GroundHeight, false, 0.9f + (i % 3) * 0.1f, -0.02f);
                StylizedLevelKit.ApplyFoliageMaterial(c, theme, "sage");
            }

            Vector2[] clusters = {
                new Vector2(-18f, 2f), new Vector2(18f, 2f), new Vector2(-10f, 23f),
                new Vector2(10f, 23f), new Vector2(-16f, -12f), new Vector2(16f, -12f),
                new Vector2(-8f, -19f), new Vector2(0f, 29f)
            };
            for (int i = 0; i < clusters.Length; i++)
                StylizedLevelKit.PlaceDesertCluster(root.transform, theme, i, clusters[i].x, clusters[i].y, GroundHeight);

            // 7. Subtle perimeter lanterns
            GameObject lanterns = new GameObject("Camp_Lanterns");
            lanterns.transform.SetParent(root.transform, false);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_PadW", -8.0f, 5.5f, 2.2f, 10f, 2.4f, new Color(1f, 0.85f, 0.56f), GroundHeight, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_PadE", 8.0f, 5.5f, 2.2f, 10f, 2.4f, new Color(1f, 0.85f, 0.56f), GroundHeight, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_Radio", -14.8f, 14.2f, 2.2f, 10f, 2.6f, new Color(1f, 0.82f, 0.52f), GroundHeight, steelMat, bulbMat);

            // 8. Horizon, 3D clouds, ambience, lighting & perimeter bounds
            StylizedLevelKit.BuildHorizonMountains(root.transform, theme, Vector2.zero, 130f, 185f, 250f, 0.96f);
            StylizedLevelKit.BuildStylizedSkyClouds(root.transform, theme, Vector2.zero, 14, 125f, 82f, 0.95f);
            StylizedLevelKit.BuildAmbience(root.transform, theme, 0.14f);
            StylizedLevelKit.ConfigureLightingAndSkybox(root.transform, theme);
            StylizedLevelKit.BuildPerimeterBounds(root.transform, -48f, 48f, -48f, 48f, 22f);

            // 9. Keep all 6 assault drones active at start and frame them neatly in open front sky
            AirTarget[] drones = UnityEngine.Object.FindObjectsByType<AirTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Array.Sort(drones, (a, b) => string.CompareOrdinal(a.name, b.name));
            Vector3[] skyPos =
            {
                new Vector3(-14f, 10.5f, 24f),
                new Vector3(0f, 12.0f, 28f),
                new Vector3(14f, 10.5f, 25f),
                new Vector3(-20f, 14.0f, 38f),
                new Vector3(20f, 14.0f, 40f),
                new Vector3(0f, 15.5f, 46f)
            };
            for (int i = 0; i < drones.Length; i++)
            {
                drones[i].gameObject.SetActive(true);
                if (i < skyPos.Length)
                {
                    drones[i].transform.position = skyPos[i];
                    EditorUtility.SetDirty(drones[i].transform);
                }
                Debug.Log($"[Level03Rebuild] Drone {i}: {drones[i].name} hp={drones[i].MaxHealth} pos={drones[i].transform.position}");
            }

            // 10. Snap player cleanly to outpost pad center & balance maxHealth to 125
            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            Vector3 playerPos = new Vector3(0f, 0.08f, 0f);
            HealthComponent playerHp = null;
            if (player)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                player.transform.SetPositionAndRotation(playerPos, Quaternion.identity);
                if (cc) cc.enabled = true;
                EditorUtility.SetDirty(player.transform);

                playerHp = player.GetComponent<HealthComponent>();
                if (playerHp)
                {
                    SerializedObject hpSo = new SerializedObject(playerHp);
                    SerializedProperty maxHpProp = hpSo.FindProperty("maxHealth");
                    if (maxHpProp != null)
                        maxHpProp.floatValue = 125f;
                    hpSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(playerHp);
                }
            }

            // 11. Wire MissionSequenceController + MissionPresentationController (all 6 drones active at start -> TotalTargets == 6)
            var (seq, pres, _) = MissionFlowKit.SetupSequenceAndHud(scene, "MissionFlow_L03", out Transform flowRoot);

            Array.Sort(drones, (a, b) =>
                Vector3.Distance(a.transform.position, playerPos)
                    .CompareTo(Vector3.Distance(b.transform.position, playerPos)));

            int wave1Count = Mathf.Min(3, drones.Length);
            int wave2Count = Mathf.Max(0, drones.Length - wave1Count);
            MonoBehaviour[] wave1Targets = new MonoBehaviour[wave1Count];
            MonoBehaviour[] wave2Targets = new MonoBehaviour[wave2Count];
            Vector3 observeSum = Vector3.zero;

            for (int i = 0; i < drones.Length; i++)
            {
                bool isWave1 = i < wave1Count;
                SerializedObject droneSo = new SerializedObject(drones[i]);
                SetFloat(droneSo, "attackTelegraphDuration", isWave1 ? 1.15f : 1.25f);
                SetFloat(droneSo, "minFireInterval", isWave1 ? 5.5f : 6.5f);
                SetFloat(droneSo, "maxFireInterval", isWave1 ? 8.5f : 9.5f);
                SerializedProperty losProp = droneSo.FindProperty("requireLineOfSightToFire");
                if (losProp != null) losProp.boolValue = true;
                droneSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(drones[i]);

                if (isWave1)
                {
                    wave1Targets[i] = drones[i];
                    observeSum += drones[i].transform.position;
                }
                else
                {
                    wave2Targets[i - wave1Count] = drones[i];
                }
            }

            Vector3 observeFocusPos = wave1Count > 0 ? observeSum / wave1Count : new Vector3(0f, 11.2f, 26f);
            Transform observeFocus = MissionFlowKit.CreateFocusPoint(flowRoot, "Focus_DroneWave", observeFocusPos);
            Transform observeLoc = player ? player.transform : MissionFlowKit.CreateFocusPoint(flowRoot, "Observe_PlayerOrigin", playerPos);

            AudioClip observeClip = MissionFlowKit.LoadVoice("level03_observe.wav");
            AudioClip wave1Clip = MissionFlowKit.LoadVoice("level03_wave1.wav");
            AudioClip wave2Clip = MissionFlowKit.LoadVoice("level03_wave2.wav");

            seq.Configure(new[]
            {
                new MissionPhase
                {
                    objective = "AÇIK GÖKYÜZÜNÜ VE DRONLARI GÖZLE",
                    kind = MissionPhaseKind.Observe,
                    location = observeLoc,
                    observationTarget = observeFocus,
                    radius = 4f,
                    cameraFocusSeconds = 2.2f,
                    holdSeconds = 0.25f,
                    lockUntilRadioEnds = true,
                    autoAdvanceAfterFocus = true,
                    radioClip = observeClip,
                    radioSubtitle = "Komuta: Açık gökyüzünü tara. Saldırı dronları iki dalga halinde yaklaşıyor.",
                    subtitleSeconds = 5.5f
                },
                new MissionPhase
                {
                    objective = "ÖN SALDIRI DALGASINI VUR",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = wave1Targets,
                    radioClip = wave1Clip,
                    radioSubtitle = "Birinci dalga. Yakın saldırı dronlarını vur. Kırmızı parlamada sipere gir.",
                    subtitleSeconds = 5.5f
                },
                new MissionPhase
                {
                    objective = "YÜKSEK İRTİFA DRONLARINI İMHA ET",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = wave2Targets,
                    radioClip = wave2Clip,
                    radioSubtitle = "İkinci dalga. Yüksek irtifa dronlarını etkisiz hale getir.",
                    subtitleSeconds = 4.5f
                }
            });

            EditorUtility.SetDirty(seq);
            EditorUtility.SetDirty(pres);

            int staticCount = StylizedLevelKit.ApplyStaticEnvironmentFlags(root, true);

            MissionManager mm = UnityEngine.Object.FindAnyObjectByType<MissionManager>();
            Debug.Log($"[Level03Rebuild] Summary: drones={drones.Length}, wave1={wave1Count}, wave2={wave2Count}, " +
                      $"playerHp={(playerHp ? playerHp.MaxHealth : 0f)}, staticFlagged={staticCount}, " +
                      $"voice=({(observeClip ? "ok" : "MISSING")},{(wave1Clip ? "ok" : "MISSING")},{(wave2Clip ? "ok" : "MISSING")}), " +
                      $"mission={(mm ? mm.name : "none")}");
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static float FaceCourtyardYaw(float x, float z)
        {
            // BuildFortifiedOutpostBlock places its doorway/windows on local -Z, so local +Z points away from (0,0).
            return Mathf.Atan2(x, z) * Mathf.Rad2Deg;
        }

        private static void SetFloat(SerializedObject so, string propertyName, float value)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
                prop.floatValue = value;
        }
    }
}
#endif
