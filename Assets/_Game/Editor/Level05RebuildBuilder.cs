#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Level 05 (Bixi Anti-Air) — Option A Stylized Low-Poly Late Afternoon Desert Airbase (V3 Ultra-Detail).
    /// Wide open basin fog, high-altitude stylized clouds, painted airstrip runway below jet corridors,
    /// flat elevated AA emplacement pad with unobstructed ±56° yaw / -10..65° pitch sightlines and walk-up path,
    /// flanking ops control buildings, aviation fuel farm, radar/solar arrays with blinking beacons,
    /// ordnance container bays, concrete T-wall blast walls, sandbag gun-pit perimeter (below barrel elevation),
    /// camo shelters, supply depots, apron spotlight masts, distant backdrop mesas, battle-scar wrecks,
    /// foothill rock ribs/scree, 2 searchlight watchtowers with autonomous sentries (preserving 5-jet target count),
    /// and a 3-phase Observe -> Wave 1 (3 jets) -> Wave 2 (2 jets) mission flow with voiced radio cues.
    /// </summary>
    public static class Level05RebuildBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Level05_BixiAntiAir.unity";
        private const string RootName = "L05_Blockout";
        private const string MaterialFolder = "Assets/_Game/Materials/Level05";
        private static float _padBaseY = 3.0f;

        public static StylizedTheme CreateTheme() => new StylizedTheme
        {
            Prefix = "L05",
            MaterialFolder = MaterialFolder,
            // Warm late-afternoon sun-washed desert airbase palette
            SandColor = new Color(0.86f, 0.67f, 0.44f),
            SlopeColor = new Color(0.68f, 0.45f, 0.30f),
            RockSlopeColor = new Color(0.46f, 0.34f, 0.28f),
            HighRidgeColor = new Color(0.78f, 0.56f, 0.38f),
            ShadowTint = new Color(0.24f, 0.20f, 0.30f, 1f),
            RimColor = new Color(1.0f, 0.80f, 0.50f, 1f),
            RimStrength = 0.12f,

            SunEuler = new Vector3(22f, 134f, 0f),
            SunColor = new Color(1.0f, 0.82f, 0.56f),
            SunIntensity = 1.60f,
            FogColor = new Color(0.70f, 0.58f, 0.50f),
            FogStart = 95f,
            FogEnd = 360f,
            AmbientSky = new Color(0.42f, 0.50f, 0.72f),
            AmbientEquator = new Color(0.68f, 0.52f, 0.42f),
            AmbientGround = new Color(0.32f, 0.24f, 0.20f),

            SkyZenith = new Color(0.12f, 0.24f, 0.56f, 1f),
            SkyHorizon = new Color(0.92f, 0.66f, 0.44f, 1f),
            SkyGround = new Color(0.48f, 0.36f, 0.28f, 1f),
            SkySunColor = new Color(1.0f, 0.88f, 0.60f, 1f),
            SkyCloudTint = new Color(0.98f, 0.82f, 0.68f, 1f),
            SkySunSize = 0.0022f,
            SkySunGlow = 0.58f,
            SkyExposure = 0.94f,

            CloudTop = new Color(1.0f, 0.90f, 0.76f, 1f),
            CloudBottom = new Color(0.70f, 0.56f, 0.56f, 1f),

            MountainNear = new Color(0.56f, 0.40f, 0.34f),
            MountainInner = new Color(0.46f, 0.36f, 0.40f),
            MountainOuter = new Color(0.36f, 0.34f, 0.46f),

            RockA = new Color(0.58f, 0.42f, 0.31f),
            RockWarm = new Color(0.68f, 0.50f, 0.35f),
            RockDark = new Color(0.44f, 0.34f, 0.29f),
            DesertSage = new Color(0.42f, 0.44f, 0.28f),
            DryGrass = new Color(0.70f, 0.58f, 0.35f),
            DeadWood = new Color(0.40f, 0.31f, 0.22f),

            BloomIntensity = 0.28f,
            BloomThreshold = 1.06f,
            VignetteIntensity = 0.16f,
            PostExposure = 0.05f,
            Contrast = 11f,
            Saturation = 9f
        };

        public static float GroundHeight(float x, float z)
        {
            // Keep exact flat plateau around the AA turret pad (x:-11..11, z:-9..9)
            if (Mathf.Abs(x) <= 11f && z >= -9f && z <= 9f)
                return _padBaseY;

            // Keep wide flat airbase basin & runway strip completely clear (x:-165..165, z:18..112)
            float runwayFlat = Mathf.Clamp01(Mathf.Max(
                Mathf.InverseLerp(150f, 190f, Mathf.Abs(x)),
                Mathf.InverseLerp(48f, 74f, Mathf.Abs(z - 64f))));

            // Smooth AA berm slope down to basin floor (y=0)
            float bermX = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(11f, 22f, Mathf.Abs(x)));
            float bermZ = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(9f, 20f, z))
                        * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-20f, -9f, z));
            float berm = _padBaseY * bermX * bermZ;

            float relief = 1.2f + Mathf.Sin(x * 0.025f) * 0.8f + Mathf.Cos(z * 0.03f) * 0.8f;
            float ridges =
                StylizedLevelKit.RidgeBump(x, z, -175f, 80f, 55f, 65f, 22f, 10f) +
                StylizedLevelKit.RidgeBump(x, z, 175f, 80f, 55f, 65f, 24f, -12f) +
                StylizedLevelKit.RidgeBump(x, z, -90f, 180f, 75f, 45f, 26f, 6f) +
                StylizedLevelKit.RidgeBump(x, z, 95f, 185f, 75f, 45f, 25f, -8f) +
                StylizedLevelKit.RidgeBump(x, z, 0f, -85f, 95f, 38f, 16f, 0f) +
                StylizedLevelKit.RidgeBump(x, z, -125f, -55f, 55f, 40f, 18f, -15f) +
                StylizedLevelKit.RidgeBump(x, z, 125f, -55f, 55f, 40f, 18f, 15f);

            float h = berm + (relief + ridges) * runwayFlat;
            float padLock = Mathf.Min(
                Mathf.Min(
                    Mathf.Min(
                        StylizedLevelKit.PadClearFactor(x, z, -46f, 30f, 9f, 14f),
                        StylizedLevelKit.PadClearFactor(x, z, 46f, 30f, 9f, 14f)),
                    Mathf.Min(
                        StylizedLevelKit.PadClearFactor(x, z, -26f, 18f, 8f, 13f),
                        StylizedLevelKit.PadClearFactor(x, z, 28f, 20f, 8f, 13f))),
                Mathf.Min(
                    StylizedLevelKit.PadClearFactor(x, z, -50f, 47.5f, 6f, 10f),
                    StylizedLevelKit.PadClearFactor(x, z, 50f, 47.5f, 6f, 10f)));
            return Mathf.Max(0f, h * Mathf.Lerp(0.05f, 1f, padLock));
        }

        [MenuItem("MobileTacticalFPS/Level 05/Rebuild Stylized Airbase")]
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
                Debug.Log("[Level05Rebuild] Stylized late-afternoon desert airbase rebuilt cleanly.");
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
            EmplacementWeapon turret = UnityEngine.Object.FindAnyObjectByType<EmplacementWeapon>();
            _padBaseY = turret ? Mathf.Max(0f, turret.transform.position.y - 0.08f) : 3.0f;

            StylizedLevelKit.RetireLegacyEnvironment(scene, RootName, "ForestSafetyGroundCollider", "Terrain_Continuous");

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            Material coverMat = StylizedLevelKit.FlatMat(theme, "Cover", theme.CoverColor, 0.12f);
            Material trimMat = StylizedLevelKit.FlatMat(theme, "ConcreteTrim", theme.ConcreteTrim, 0.16f);
            Material steelMat = StylizedLevelKit.FlatMat(theme, "DarkSteel", theme.DarkSteel, 0.38f, 0.62f);
            Material woodMat = StylizedLevelKit.FlatMat(theme, "WeatheredWood", theme.Wood, 0.08f);
            Material pathMat = StylizedLevelKit.FlatMat(theme, "Path", theme.PathColor, 0.06f);
            Material roadMat = StylizedLevelKit.FlatMat(theme, "Road", theme.RoadColor, 0.18f);
            Material lineMat = StylizedLevelKit.FlatMat(theme, "RunwayLine", new Color(0.92f, 0.88f, 0.78f), 0.10f);
            Material amberMat = StylizedLevelKit.FlatMat(theme, "GateAccent", new Color(0.90f, 0.58f, 0.16f), 0.18f);
            Material redMat = StylizedLevelKit.FlatMat(theme, "DangerCrimson", new Color(0.76f, 0.19f, 0.14f), 0.16f);
            Material bulbMat = StylizedLevelKit.UnlitMat(theme, "LanternBulb", new Color(2.4f, 1.7f, 0.9f, 1f));
            Material beaconRedMat = StylizedLevelKit.UnlitMat(theme, "BeaconRed", new Color(2.8f, 0.25f, 0.16f, 1f));
            Material sandbagMat = StylizedLevelKit.FlatMat(theme, "Sandbag", new Color(0.72f, 0.61f, 0.44f), 0.06f);
            Material oliveMat = StylizedLevelKit.FlatMat(theme, "MilitaryOlive", new Color(0.31f, 0.35f, 0.24f), 0.10f);
            Material containerTanMat = StylizedLevelKit.FlatMat(theme, "ContainerTan", new Color(0.55f, 0.44f, 0.30f), 0.14f);
            Material containerBlueMat = StylizedLevelKit.FlatMat(theme, "ContainerSlateBlue", new Color(0.24f, 0.34f, 0.44f), 0.16f);
            Material fuelTankMat = StylizedLevelKit.FlatMat(theme, "AviationFuelTank", new Color(0.79f, 0.77f, 0.72f), 0.22f, 0.18f);
            Material solarPanelMat = StylizedLevelKit.FlatMat(theme, "SolarPanel", new Color(0.12f, 0.20f, 0.30f), 0.55f, 0.35f);
            Material charredMat = StylizedLevelKit.FlatMat(theme, "CharredSteel", new Color(0.15f, 0.14f, 0.13f), 0.18f, 0.45f);
            Material rockMat = StylizedLevelKit.FlatMat(theme, "RockA", theme.RockA, 0.06f);
            Material rockWarmMat = StylizedLevelKit.FlatMat(theme, "RockWarm", theme.RockWarm, 0.06f);
            Material rockDarkMat = StylizedLevelKit.FlatMat(theme, "RockDark", theme.RockDark, 0.06f);
            Material grassMat = StylizedLevelKit.FlatMat(theme, "DryGrass", theme.DryGrass, 0.05f);

            // 1. Wide faceted desert airbase terrain (96x80x2 = 15,360 tris -> 46,080 verts < 65,535)
            StylizedLevelKit.BuildFacetedTerrain(root.transform, theme, -240f, -120f, 96, 80, 5.0f, GroundHeight);

            // 2. Elevated AA concrete pad flush under BixiTurret (zero z-fighting, open sky arc!)
            float padTopY = _padBaseY + 0.08f;
            StylizedLevelKit.BuildPropFoundation(root.transform, "AA_ConcretePad", 0f, -0.5f, 0f, 14f, 11f,
                (x, z) => _padBaseY, roadMat, 0.08f);
            StylizedLevelKit.DecorativeBox(root.transform, "PadTrim_N", new Vector3(0f, padTopY + 0.012f, 4.8f), Quaternion.identity, new Vector3(13.6f, 0.024f, 0.24f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "PadTrim_S", new Vector3(0f, padTopY + 0.012f, -5.8f), Quaternion.identity, new Vector3(13.6f, 0.024f, 0.24f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "PadTrim_W", new Vector3(-6.7f, padTopY + 0.012f, -0.5f), Quaternion.identity, new Vector3(0.24f, 0.024f, 10.8f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "PadTrim_E", new Vector3(6.7f, padTopY + 0.012f, -0.5f), Quaternion.identity, new Vector3(0.24f, 0.024f, 10.8f), amberMat);

            // Low sandbag/concrete side flanks well below Bixi barrel elevation (y=4.48m), keeping ±56° arc,
            // mount trigger (0, 3.0, 0.2), and center-south player walk-up path (x:-2.8..2.8) 100% unobstructed.
            StylizedLevelKit.BuildConcreteWall(root.transform, "AA_FlankW", -5.5f, 2.2f, new Vector3(2.8f, 0.92f, 0.65f), 25f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "AA_FlankE", 5.5f, 2.2f, new Vector3(2.8f, 0.92f, 0.65f), -25f, (x, z) => padTopY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "AA_Sandbag_NW", -4.8f, 4.0f, -24f, 2.8f, false, (x, z) => padTopY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "AA_Sandbag_NE", 4.8f, 4.0f, 24f, 2.8f, false, (x, z) => padTopY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "AA_Sandbag_SW", -4.6f, -4.6f, -165f, 3.2f, true, (x, z) => padTopY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "AA_Sandbag_SE", 4.6f, -4.6f, 165f, 3.2f, true, (x, z) => padTopY, sandbagMat, woodMat, steelMat);
            // Visual rear walk-up concrete approach treads seated flush on the plateau and strictly inside south bound (-7.8f)
            for (int step = 0; step < 3; step++)
            {
                float stepH = 0.12f - step * 0.02f;
                float topY = padTopY - 0.025f * (step + 1);
                StylizedLevelKit.DecorativeBox(root.transform, $"AA_EntryStep_{step}",
                    new Vector3(0f, topY - stepH * 0.5f, -6.28f - step * 0.54f),
                    Quaternion.identity, new Vector3(4.2f, stepH, 0.64f), trimMat);
            }
            StylizedLevelKit.PlaceGroundedProp(root.transform, "AA_AmmoBox", StylizedLevelKit.Box003, -3.6f, -1.2f, 10f, (x, z) => padTopY, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "AA_Barrel", StylizedLevelKit.Barrel005, 3.8f, -1.0f, -15f, (x, z) => padTopY, true);

            // 3. Painted desert airstrip / runway strip below (z = 50..80, x = -140..140)
            float runwayZ = 64f;
            float runwayY = 0.08f;
            StylizedLevelKit.DecorativeBox(root.transform, "Airbase_RunwayBase", new Vector3(0f, runwayY, runwayZ), Quaternion.identity, new Vector3(260f, 0.14f, 22f), roadMat);
            StylizedLevelKit.DecorativeBox(root.transform, "Runway_ShoulderN", new Vector3(0f, 0.04f, runwayZ + 12.2f), Quaternion.identity, new Vector3(262f, 0.08f, 2.4f), pathMat);
            StylizedLevelKit.DecorativeBox(root.transform, "Runway_ShoulderS", new Vector3(0f, 0.04f, runwayZ - 12.2f), Quaternion.identity, new Vector3(262f, 0.08f, 2.4f), pathMat);
            StylizedLevelKit.DecorativeBox(root.transform, "Runway_EdgeN", new Vector3(0f, runwayY + 0.085f, runwayZ + 9.6f), Quaternion.identity, new Vector3(256f, 0.02f, 0.36f), lineMat);
            StylizedLevelKit.DecorativeBox(root.transform, "Runway_EdgeS", new Vector3(0f, runwayY + 0.085f, runwayZ - 9.6f), Quaternion.identity, new Vector3(256f, 0.02f, 0.36f), lineMat);
            for (int i = -10; i <= 10; i++)
                StylizedLevelKit.DecorativeBox(root.transform, $"Runway_Dash_{i + 10}", new Vector3(i * 11.5f, runwayY + 0.085f, runwayZ), Quaternion.identity, new Vector3(5.6f, 0.02f, 0.42f), amberMat);
            // Threshold piano keys
            for (int side = -1; side <= 1; side += 2)
                for (int k = -2; k <= 2; k++)
                    StylizedLevelKit.DecorativeBox(root.transform, $"Runway_Key_{(side < 0 ? "W" : "E")}_{k + 2}",
                        new Vector3(side * 122f, runwayY + 0.085f, runwayZ + k * 2.8f), Quaternion.identity, new Vector3(5.8f, 0.02f, 1.1f), lineMat);

            // Service apron connector trail
            StylizedLevelKit.BuildChaikinStrip(root.transform, theme, "Airbase_ServiceRoad", new[] {
                new Vector3(-42f, 0f, 28f), new Vector3(-16f, 0f, 34f), new Vector3(12f, 0f, 34f), new Vector3(44f, 0f, 28f)
            }, 3.6f, GroundHeight, pathMat);

            // 4. Airbase buildings on foundation pads (clear of turret sightlines and service road!)
            StylizedLevelKit.BuildPropFoundation(root.transform, "TentW_Pad", -48f, 34f, 12f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Airbase_TentW", StylizedLevelKit.Tent002, -48f, 34f, 12f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "TentE_Pad", 48f, 34f, -12f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Airbase_TentE", StylizedLevelKit.Tent010, 48f, 34f, -12f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "TentBack_Pad", -26f, 18f, 22f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Airbase_TentCommand", StylizedLevelKit.Tent002, -26f, 18f, 22f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "Radio_Pad", 28f, 20f, -14f, 4.8f, 7.8f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Airbase_Radio", StylizedLevelKit.Radiostation001, 28f, 20f, -14f, GroundHeight, true, 1f, -0.04f);

            // 2 perimeter watchtowers positioned INSIDE Bixi ±56° yaw / -10..65° pitch envelope (yaw ≈ ±46.5°, pitch ≈ +4.6°)
            // and cleanly south of the runway shoulder (z=50.6m) with zero building/runway overlap.
            // (WatchtowerSentry implements IDamageable only, preserving the 5-jet TotalTargets count).
            GameObject towerW = StylizedLevelKit.BuildWatchtower(root.transform, theme, "Airbase_TowerW", "A",
                -50f, 47.5f, 130f, GroundHeight,
                addSearchlight: true, range: 105f, spotAngle: 26f, intensity: 14f,
                traverseSpeed: 9f, endDwell: 1.5f, startPhase: 0f,
                scanXZ: new[] { new Vector2(-36f, 56f), new Vector2(-18f, 38f), new Vector2(-8f, 18f) },
                addSentry: true, sentryLocalFace: Vector3.forward);
            GameObject towerE = StylizedLevelKit.BuildWatchtower(root.transform, theme, "Airbase_TowerE", "B",
                50f, 47.5f, 230f, GroundHeight,
                addSearchlight: true, range: 105f, spotAngle: 26f, intensity: 14f,
                traverseSpeed: 9f, endDwell: 1.5f, startPhase: 3.5f,
                scanXZ: new[] { new Vector2(36f, 56f), new Vector2(18f, 38f), new Vector2(8f, 18f) },
                addSentry: true, sentryLocalFace: Vector3.forward);
            ConfigureTowerSentry(towerW, turret);
            ConfigureTowerSentry(towerE, turret);

            // Continuous utility line behind runway (z = 88m, well below jet altitudes y = 34..52m)
            Vector2[] poles = {
                new Vector2(-110f, 88f), new Vector2(-66f, 88f), new Vector2(-22f, 88f),
                new Vector2(22f, 88f), new Vector2(66f, 88f), new Vector2(110f, 88f)
            };
            StylizedLevelKit.BuildContinuousUtilityLine(root.transform, "PowerPole", poles, GroundHeight,
                woodMat, steelMat, out Vector3[] leftIns, out Vector3[] rightIns);

            // Danger signboards flanking AA pad
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_W", -9.5f, 5.2f, 18f, GroundHeight, steelMat, amberMat, redMat);
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_E", 9.5f, 5.2f, -18f, GroundHeight, steelMat, amberMat, redMat);

            // 4b. V3 Ultra-Detail Forward Airbase Compound (all tall structures strictly outside Bixi ±56° arc & well below F-16 altitudes!)
            Transform v3Root = new GameObject("Airbase_V3_Compound").transform;
            v3Root.SetParent(root.transform, false);

            // Flanking ops/control buildings facing the runway apron (+Z / inward toward runway center)
            StylizedLevelKit.BuildFortifiedOutpostBlock(v3Root, "Ops_ControlWest", -78f, 32f, 200f,
                new Vector3(12f, 4.4f, 7.5f), GroundHeight, coverMat, trimMat, steelMat, bulbMat);
            StylizedLevelKit.BuildFortifiedOutpostBlock(v3Root, "Ops_ControlEast", 78f, 32f, 160f,
                new Vector3(12f, 4.4f, 7.5f), GroundHeight, coverMat, trimMat, steelMat, bulbMat);

            // Aviation JP-8 fuel farms protected by concrete T-wall blast walls
            StylizedLevelKit.BuildFuelTankBattery(v3Root, "FuelFarm_WestA", -98f, 40f, 0f, 4,
                GroundHeight, trimMat, steelMat, fuelTankMat, redMat);
            StylizedLevelKit.BuildFuelTankBattery(v3Root, "FuelFarm_WestB", -98f, 30f, 0f, 3,
                GroundHeight, trimMat, steelMat, fuelTankMat, amberMat);
            StylizedLevelKit.BuildFuelTankBattery(v3Root, "FuelFarm_East", 98f, 38f, 0f, 4,
                GroundHeight, trimMat, steelMat, fuelTankMat, redMat);

            StylizedLevelKit.BuildConcreteTWallSegment(v3Root, "BlastWall_FuelW_N", -98f, 46.5f, 0f, 14f, 2.6f,
                GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root, "BlastWall_FuelW_W", -107f, 35f, 90f, 14f, 2.6f,
                GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root, "BlastWall_FuelE_N", 98f, 44.5f, 0f, 14f, 2.6f,
                GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root, "BlastWall_FuelE_E", 107f, 38f, 90f, 10f, 2.6f,
                GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root, "BlastWall_ApronW", -66f, 35f, 22f, 8f, 2.2f,
                GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(v3Root, "BlastWall_ApronE", 66f, 35f, -22f, 8f, 2.2f,
                GroundHeight, coverMat, trimMat, amberMat, true);

            // Radar & solar relay arrays with blinking aviation beacons (outside ±56° arc, beacon top <= 9.5m << 34m jets)
            StylizedLevelKit.BuildRadarCommsArray(v3Root, "Airbase_RadarWest", -112f, 46f, 175f,
                GroundHeight, trimMat, steelMat, amberMat, beaconRedMat);
            StylizedLevelKit.BuildRadarCommsArray(v3Root, "Airbase_RadarEast", 112f, 46f, -175f,
                GroundHeight, trimMat, steelMat, amberMat, beaconRedMat);
            StylizedLevelKit.BuildSolarRelayTower(v3Root, "Airbase_SolarRelay_W", -62f, 17f, 155f,
                GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconRedMat);
            StylizedLevelKit.BuildSolarRelayTower(v3Root, "Airbase_SolarRelay_E", 62f, 17f, -155f,
                GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconRedMat);

            // Ordnance shipping container bays (west/east flanks + north runway maintenance edge)
            StylizedLevelKit.BuildShippingContainer(v3Root, "Ordnance_Container_W1", -86f, 15f, 8f, containerTanMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(v3Root, "Ordnance_Container_W2", -94f, 15f, 8f, oliveMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(v3Root, "Ordnance_Container_W3", -90f, 20.5f, 0f, containerBlueMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(v3Root, "Ordnance_Container_E1", 86f, 15f, -8f, containerBlueMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(v3Root, "Ordnance_Container_E2", 94f, 15f, -8f, containerTanMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(v3Root, "Ordnance_Container_E3", 90f, 20.5f, 0f, oliveMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(v3Root, "Runway_Container_N1", -42f, 82f, 0f, oliveMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(v3Root, "Runway_Container_N2", 42f, 82f, 0f, containerTanMat, steelMat, GroundHeight, true);

            // Camo canopy shelters & logistics supply depot clusters
            StylizedLevelKit.BuildCamoCanopyShelter(v3Root, "CamoCanopy_W", -64f, 25f, 18f, 6.8f, 4.8f, GroundHeight, steelMat, oliveMat, woodMat);
            StylizedLevelKit.BuildCamoCanopyShelter(v3Root, "CamoCanopy_E", 64f, 25f, -18f, 6.8f, 4.8f, GroundHeight, steelMat, oliveMat, woodMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root, "SupplyDepot_W1", -71f, 22f, -12f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root, "SupplyDepot_W2", -44f, 38f, 24f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root, "SupplyDepot_E1", 71f, 22f, 12f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root, "SupplyDepot_E2", 44f, 38f, -24f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root, "SupplyDepot_Cmd", -32f, 22f, 32f, GroundHeight, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(v3Root, "SupplyDepot_Radio", 34f, 21f, -26f, GroundHeight, woodMat, oliveMat, steelMat, redMat);

            // Tactical spotlight apron towers (2 active shadowless lights to stay within mobile budget)
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root, "ApronLight_W1", -82f, 48f, 165f, 8.5f, GroundHeight, trimMat, steelMat, bulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root, "ApronLight_W2", -116f, 36f, 135f, 7.5f, GroundHeight, trimMat, steelMat, bulbMat, false);
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root, "ApronLight_E1", 82f, 48f, -165f, 8.5f, GroundHeight, trimMat, steelMat, bulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(v3Root, "ApronLight_E2", 116f, 36f, -135f, 7.5f, GroundHeight, trimMat, steelMat, bulbMat, false);

            // Battle-scarred hulks & burned wrecks off-apron
            Transform wreckRoot = new GameObject("Airbase_Wrecks").transform;
            wreckRoot.SetParent(root.transform, false);
            StylizedLevelKit.BuildDestroyedTankHulk(wreckRoot, "Wreck_Tank_NW", -128f, 34f, 128f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.BuildDestroyedTankHulk(wreckRoot, "Wreck_Tank_NE", 128f, 34f, -118f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(wreckRoot, "Wreck_Car_W", 1, -66f, 84f, 42f, -4f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(wreckRoot, "Wreck_Car_E", 2, 68f, 84f, -58f, 5f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(wreckRoot, "Wreck_Car_S", 3, -32f, -14f, 112f, 3.5f, GroundHeight, charredMat, steelMat);

            // Distant watertight procedural desert mesas framing the horizon (clear of runway & jet splines)
            Transform mesaRoot = new GameObject("Horizon_Mesas").transform;
            mesaRoot.SetParent(root.transform, false);
            var mesas = new (int v, float x, float z, float yaw, Vector3 s, Material m)[]
            {
                (1, -135f, 175f, 18f,  new Vector3(2.4f, 1.9f, 2.0f), rockMat),
                (3, -62f,  188f, -24f, new Vector3(2.8f, 2.1f, 2.1f), rockWarmMat),
                (5, 12f,   198f, 12f,  new Vector3(3.0f, 2.0f, 2.2f), rockDarkMat),
                (2, 78f,   186f, 34f,  new Vector3(2.7f, 2.2f, 2.0f), rockWarmMat),
                (4, 142f,  172f, -18f, new Vector3(2.5f, 1.9f, 2.0f), rockMat),
                (6, -172f, 32f,  72f,  new Vector3(2.4f, 2.0f, 2.1f), rockDarkMat),
                (7, -176f, 98f,  95f,  new Vector3(2.6f, 2.1f, 2.2f), rockMat),
                (2, 172f,  32f,  -78f, new Vector3(2.4f, 2.0f, 2.1f), rockWarmMat),
                (5, 176f,  98f,  -98f, new Vector3(2.6f, 2.2f, 2.2f), rockDarkMat),
                (1, -75f,  -76f, 165f, new Vector3(2.3f, 1.8f, 1.9f), rockMat),
                (4, 0f,    -82f, 182f, new Vector3(2.8f, 1.9f, 2.0f), rockDarkMat),
                (6, 78f,   -74f, -158f,new Vector3(2.3f, 1.8f, 1.9f), rockWarmMat)
            };
            for (int i = 0; i < mesas.Length; i++)
                StylizedLevelKit.PlaceStylizedCliff(mesaRoot, $"BackdropMesa_{i}", mesas[i].v,
                    mesas[i].x, mesas[i].z, mesas[i].yaw, mesas[i].s, 2.5f, GroundHeight, mesas[i].m, false);

            // Dense rock ribs, scree, and dry scrub along airbase foothills & berm skirt (collider-free)
            Material[] screeMats = { rockMat, rockWarmMat, rockDarkMat };
            StylizedLevelKit.BuildCanyonRockRibsAndScree(root.transform, "FoothillScree_West", new[] {
                new Vector2(-138f, 18f), new Vector2(-142f, 34f), new Vector2(-136f, 52f), new Vector2(-146f, 70f),
                new Vector2(-132f, 86f), new Vector2(-148f, 98f), new Vector2(-124f, 12f), new Vector2(-118f, 8f),
                new Vector2(-128f, 96f), new Vector2(-112f, 102f), new Vector2(-142f, 12f), new Vector2(-150f, 44f),
                new Vector2(-152f, 80f), new Vector2(-126f, 108f), new Vector2(-106f, 98f), new Vector2(-136f, 28f)
            }, 501, GroundHeight, screeMats, grassMat, woodMat);
            StylizedLevelKit.BuildCanyonRockRibsAndScree(root.transform, "FoothillScree_East", new[] {
                new Vector2(138f, 18f), new Vector2(142f, 34f), new Vector2(136f, 52f), new Vector2(146f, 70f),
                new Vector2(132f, 86f), new Vector2(148f, 98f), new Vector2(124f, 12f), new Vector2(118f, 8f),
                new Vector2(128f, 96f), new Vector2(112f, 102f), new Vector2(142f, 12f), new Vector2(150f, 44f),
                new Vector2(152f, 80f), new Vector2(126f, 108f), new Vector2(106f, 98f), new Vector2(136f, 28f)
            }, 502, GroundHeight, screeMats, grassMat, woodMat);
            StylizedLevelKit.BuildCanyonRockRibsAndScree(root.transform, "FoothillScree_North", new[] {
                new Vector2(-94f, 104f), new Vector2(-78f, 110f), new Vector2(-60f, 106f), new Vector2(-44f, 114f),
                new Vector2(-26f, 108f), new Vector2(-8f, 116f), new Vector2(10f, 108f), new Vector2(28f, 114f),
                new Vector2(46f, 106f), new Vector2(64f, 112f), new Vector2(82f, 106f), new Vector2(98f, 112f),
                new Vector2(-52f, 128f), new Vector2(-12f, 132f), new Vector2(36f, 130f), new Vector2(74f, 126f)
            }, 503, GroundHeight, screeMats, grassMat, woodMat);
            StylizedLevelKit.BuildCanyonRockRibsAndScree(root.transform, "FoothillScree_Berm", new[] {
                new Vector2(-17f, 14f), new Vector2(-21f, 6f), new Vector2(-20f, -6f), new Vector2(-16f, -15f),
                new Vector2(-8f, -19f), new Vector2(8f, -19f), new Vector2(16f, -15f), new Vector2(20f, -6f),
                new Vector2(21f, 6f), new Vector2(17f, 14f), new Vector2(-28f, 2f), new Vector2(28f, 2f)
            }, 504, GroundHeight, screeMats, grassMat, woodMat);

            // 5. Outer desert rocks, dead pines & dry scrub (zero green trees/shrubs!)
            var rocks = new (float x, float z, Vector3 s, float yaw, float tilt)[]
            {
                (-134f, 48f, new Vector3(4.5f, 2.2f, 3.6f), 22f, 6f),
                (134f, 48f, new Vector3(4.4f, 2.1f, 3.4f), -48f, -5f),
                (-118f, 22f, new Vector3(5.0f, 2.6f, 4.0f), 78f, 5f),
                (118f, 22f, new Vector3(4.8f, 2.5f, 3.8f), -95f, -6f),
                (-56f, 96f, new Vector3(4.2f, 2.0f, 3.2f), 14f, 4f),
                (56f, 96f, new Vector3(4.6f, 2.3f, 3.5f), -35f, 5f),
                (-38f, -18f, new Vector3(3.6f, 1.8f, 2.8f), 60f, -5f),
                (38f, -18f, new Vector3(3.8f, 1.9f, 3.0f), -65f, 6f)
            };
            for (int i = 0; i < rocks.Length; i++)
                StylizedLevelKit.PlaceGroundedRock(root.transform, theme, $"BasinRock_{i}",
                    StylizedLevelKit.GenericRock, rocks[i].x, rocks[i].z, rocks[i].yaw, rocks[i].tilt, rocks[i].s, GroundHeight, true);

            Vector2[] deadPines = {
                new Vector2(-54f, 14f), new Vector2(54f, 14f), new Vector2(-114f, 18f),
                new Vector2(114f, 18f), new Vector2(-36f, 42f), new Vector2(36f, 42f),
                new Vector2(-18f, -24f), new Vector2(18f, -24f)
            };
            for (int i = 0; i < deadPines.Length; i++)
                StylizedLevelKit.PlaceDeadPine(root.transform, theme, $"DeadPine_{i}",
                    deadPines[i].x, deadPines[i].y, i * 59f, 0.9f + (i % 3) * 0.16f, GroundHeight);

            Vector2[] clusters = {
                new Vector2(-20f, 28f), new Vector2(20f, 28f), new Vector2(-54f, 40f),
                new Vector2(54f, 40f), new Vector2(-12f, 40f), new Vector2(12f, 40f),
                new Vector2(-78f, 52f), new Vector2(78f, 52f)
            };
            for (int i = 0; i < clusters.Length; i++)
                StylizedLevelKit.PlaceDesertCluster(root.transform, theme, i, clusters[i].x, clusters[i].y, GroundHeight);

            // 6. Subtle back-corner lanterns
            GameObject lanterns = new GameObject("Camp_Lanterns");
            lanterns.transform.SetParent(root.transform, false);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_PadW", -6.2f, -4.8f, 2.2f, 10f, 2.4f, new Color(1f, 0.80f, 0.48f), (x, z) => padTopY, steelMat, bulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_PadE", 6.2f, -4.8f, 2.2f, 10f, 2.4f, new Color(1f, 0.80f, 0.48f), (x, z) => padTopY, steelMat, bulbMat);

            // 7. Wide horizon ridges (r=340..540), high-altitude clouds (y=115..145m clear above jets!), ambience & lighting
            Vector2 horizonCenter = new Vector2(0f, 50f);
            StylizedLevelKit.BuildHorizonMountains(root.transform, theme, horizonCenter, 340f, 440f, 540f, 1.35f);
            StylizedLevelKit.BuildStylizedSkyClouds(root.transform, theme, horizonCenter, 16, 260f, 128f, 1.28f);
            StylizedLevelKit.BuildAmbience(root.transform, theme, 0.14f);
            StylizedLevelKit.ConfigureLightingAndSkybox(root.transform, theme);
            StylizedLevelKit.BuildPerimeterBounds(root.transform, -6.8f, 6.8f, -7.8f, 4.8f, 18f);

            // Keep all 5 fighter jets active at start so TotalTargets == 5.
            // Give jets clean EditMode airborne positions over the runway and persist air combat settings.
            // (runtime AirTarget.Awake() re-evaluates JetSpline_01 / JetSpline_02 immediately).
            AirTarget[] jets = UnityEngine.Object.FindObjectsByType<AirTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Array.Sort(jets, (a, b) => string.CompareOrdinal(a.name, b.name));
            Vector3[] jetPreview =
            {
                new Vector3(-55f, 30f, 76f),
                new Vector3(-22f, 35f, 88f),
                new Vector3(14f, 28f, 72f),
                new Vector3(48f, 36f, 94f),
                new Vector3(78f, 31f, 82f)
            };
            for (int i = 0; i < jets.Length; i++)
            {
                AirTarget jet = jets[i];
                jet.gameObject.SetActive(true);
                if (i < jetPreview.Length)
                {
                    jet.transform.SetPositionAndRotation(jetPreview[i], Quaternion.Euler(0f, i % 2 == 0 ? 90f : -90f, 0f));
                    EditorUtility.SetDirty(jet.transform);
                }

                SerializedObject jetSo = new SerializedObject(jet);
                jetSo.FindProperty("enableSplineOrLoopAirAttack").boolValue = true;
                jetSo.FindProperty("airAttackInterval").floatValue = 8.0f;
                jetSo.FindProperty("airTelegraphDuration").floatValue = 1.5f;
                jetSo.FindProperty("airAttackDamage").floatValue = 4.5f;
                jetSo.FindProperty("airAttackBurstShots").intValue = 3;
                jetSo.FindProperty("airAttackSuppressionThreshold").floatValue = 25f;
                jetSo.FindProperty("airAttackRange").floatValue = 260f;
                jetSo.FindProperty("airAttackThreatBanner").stringValue = "F-16 TAARRUZ GEÇİŞİ · ATEŞLE BASTIR";
                jetSo.ApplyModifiedPropertiesWithoutUndo();

                jet.ConfigureAirCombat(
                    enableAirAttack: true,
                    interval: 8.0f,
                    telegraphSec: 1.5f,
                    damage: 4.5f,
                    burstShots: 3,
                    suppressionThreshold: 25f,
                    range: 260f,
                    threatBanner: "F-16 TAARRUZ GEÇİŞİ · ATEŞLE BASTIR");
                EditorUtility.SetDirty(jet);
                Debug.Log($"[Level05Rebuild] Jet: {jet.name} hp={jet.MaxHealth} spd={jet.CurrentSpeed} pos={jet.transform.position}");
            }

            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            if (player)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                player.transform.position = new Vector3(player.transform.position.x, padTopY + 0.04f, player.transform.position.z);
                if (cc) cc.enabled = true;
                EditorUtility.SetDirty(player.transform);

                HealthComponent playerHp = player.GetComponent<HealthComponent>();
                if (playerHp)
                {
                    SerializedObject hpSo = new SerializedObject(playerHp);
                    hpSo.FindProperty("maxHealth").floatValue = 135f;
                    hpSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(playerHp);
                }
            }

            // 8. Wire MissionSequenceController + MissionPresentationController via MissionFlowKit
            var (seq, pres, _) = MissionFlowKit.SetupSequenceAndHud(scene, "MissionFlow_L05", out Transform flowRoot);
            Transform observeFocus = MissionFlowKit.CreateFocusPoint(flowRoot, "L05_ObserveFocus", new Vector3(0f, 18f, 70f));

            var wave1 = new List<MonoBehaviour>();
            var wave2 = new List<MonoBehaviour>();
            for (int i = 0; i < jets.Length; i++)
            {
                if (i < 3) wave1.Add(jets[i]);
                else wave2.Add(jets[i]);
            }

            var phases = new[]
            {
                new MissionPhase
                {
                    objective = "HAVA ÜSSÜ PİSTİNİ VE F-16 KORİDORUNU GÖZLE",
                    kind = MissionPhaseKind.Observe,
                    location = player ? player.transform : (turret ? turret.transform : null),
                    observationTarget = observeFocus,
                    radius = 12f,
                    cameraFocusSeconds = 2.2f,
                    holdSeconds = 0.25f,
                    autoAdvanceAfterFocus = true,
                    lockUntilRadioEnds = true,
                    radioClip = MissionFlowKit.LoadVoice("level05_observe.wav"),
                    radioSubtitle = "Komuta: Hava üssü pistini tara. Savaş uçakları iki kol halinde taarruza geliyor.",
                    subtitleSeconds = 6f
                },
                new MissionPhase
                {
                    objective = "ÖNCÜ F-16 KOLUNU DURDUR",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = wave1.ToArray(),
                    radioClip = MissionFlowKit.LoadVoice("level05_engage.wav"),
                    radioSubtitle = "Bixi serbest. Öncü F16 kolunu durdur ve taarruz geçişlerini ateşle bastır.",
                    subtitleSeconds = 6f
                },
                new MissionPhase
                {
                    objective = "İKİNCİ TAARRUZ KOLUNU İMHA ET",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = wave2.ToArray(),
                    radioClip = MissionFlowKit.LoadVoice("level05_wave2.wav"),
                    radioSubtitle = "İkinci taarruz kolu yaklaşıyor. Kule nöbetçilerine de dikkat et.",
                    subtitleSeconds = 6f
                }
            };
            seq.Configure(phases);
            EditorUtility.SetDirty(seq);
            EditorUtility.SetDirty(pres);

            if (turret)
            {
                Debug.Log($"[Level05Rebuild] Turret yaw=[{turret.MinYaw},{turret.MaxYaw}] pitch=[{turret.MinPitch},{turret.MaxPitch}] pos={turret.transform.position}");
                foreach (Transform c in turret.GetComponentsInChildren<Transform>(true))
                    Debug.Log($"[Level05Rebuild]   TurretChild: {c.name} localPos={c.localPosition}");
            }
            int staticCount = StylizedLevelKit.ApplyStaticEnvironmentFlags(root, true);
            Debug.Log($"[Level05Rebuild] Summary: turret={(turret ? $"{turret.name} pos={turret.transform.position}" : "none")}, padBaseY={_padBaseY:F2}, jets={jets.Length}, wave1={wave1.Count}, wave2={wave2.Count}, staticFlagged={staticCount}");

            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static WatchtowerSentry ConfigureTowerSentry(GameObject tower, EmplacementWeapon turret)
        {
            if (!tower) return null;
            WatchtowerSentry sentry = tower.GetComponentInChildren<WatchtowerSentry>(true);
            if (!sentry)
            {
                Debug.LogWarning($"[Level05Rebuild] WatchtowerSentry missing on {tower.name}.");
                return null;
            }

            SerializedObject so = new SerializedObject(sentry);
            so.FindProperty("maxHealth").floatValue = 55f;
            so.FindProperty("fireRange").floatValue = 90f;
            so.FindProperty("damagePerShot").floatValue = 3.5f;
            so.FindProperty("reactionDelay").floatValue = 1.2f;
            so.FindProperty("burstCooldown").floatValue = 3.6f;
            so.FindProperty("shotsPerBurst").intValue = 2;
            so.FindProperty("shotSpreadDegrees").floatValue = 5.5f;
            so.FindProperty("autonomousWithoutEncounter").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            sentry.ConfigureCombat(
                hp: 55f,
                range: 90f,
                dmg: 3.5f,
                reaction: 1.2f,
                burstCd: 3.6f,
                shots: 2,
                spread: 5.5f,
                autonomous: true);
            EditorUtility.SetDirty(sentry);

            if (turret)
            {
                Vector3 sightOrigin = turret.transform.position + Vector3.up * 1.5f;
                Vector3 targetPos = sentry.transform.position + Vector3.up * 1.0f;
                Vector3 localDir = turret.transform.InverseTransformPoint(targetPos) - turret.transform.InverseTransformPoint(sightOrigin);
                float horizDist = new Vector2(localDir.x, localDir.z).magnitude;
                float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                float pitch = Mathf.Atan2(localDir.y, Mathf.Max(0.01f, horizDist)) * Mathf.Rad2Deg;
                bool inEnvelope = yaw >= turret.MinYaw && yaw <= turret.MaxYaw && pitch >= turret.MinPitch && pitch <= turret.MaxPitch;
                if (inEnvelope)
                    Debug.Log($"[Level05Rebuild] Sentry {sentry.name}: dist={horizDist:F1}m yaw={yaw:F1}° pitch={pitch:F1}° (IN Bixi envelope [{turret.MinYaw},{turret.MaxYaw}] / [{turret.MinPitch},{turret.MaxPitch}])");
                else
                    Debug.LogWarning($"[Level05Rebuild] Sentry {sentry.name}: dist={horizDist:F1}m yaw={yaw:F1}° pitch={pitch:F1}° (OUTSIDE Bixi envelope [{turret.MinYaw},{turret.MaxYaw}] / [{turret.MinPitch},{turret.MaxPitch}])");
            }
            return sentry;
        }
    }
}
#endif
