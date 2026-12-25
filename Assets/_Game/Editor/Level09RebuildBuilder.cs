#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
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

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Level 09 (Hilltop Defense / Firtina Sirti) — Option A Stylized Low-Poly Alpine Slate-Amber Dawn.
    /// Completely distinct cool slate-stone & mossy-grey high ridges against a crisp blue-slate zenith sky
    /// and warm fiery amber dawn horizon rim light.
    /// 2-tier concentric fortified hilltop (y=12m summit + y=6.5m defensive ring) connected by 3 wide
    /// walkable ramps (North, East, West) down into 3 carved mine-trap valley approach corridors.
    /// Preserves all Level 09 gameplay contracts: 150 HP Player, RPG-7 + AK-74 + 5 Mines, 35 active
    /// EnemySoldierAI (shootRange=30m, NavMesh-connected), MissionFlow_L09 (Observe + DefeatTargets),
    /// HUD, LevelConfig_09_TestArena, BuildSettings, and MainMenu wiring.
    /// </summary>
    public static class Level09RebuildBuilder
    {
        private const string ScenePath = Level09Builder.ScenePath;
        private const string RootName = "L09_Blockout";
        private const string MaterialFolder = "Assets/_Game/Materials/Level09";

        private const float SummitTerrainY = 11.75f;
        private const float SummitPadTopY = 12.12f;
        private const float TerraceY = 6.50f;
        private const float ValleyFloorY = 1.20f;

        private const float RampOuterR = 22.8f;
        private const float RampInnerR = 12.8f;

        public static StylizedTheme CreateTheme() => new StylizedTheme
        {
            Prefix = "L09",
            MaterialFolder = MaterialFolder,
            // Alpine Slate-Amber Dawn (cool slate-stone & mossy-grey high ridges, fiery amber dawn rim!)
            SandColor = new Color(0.38f, 0.43f, 0.47f),
            SlopeColor = new Color(0.26f, 0.30f, 0.36f),
            RockSlopeColor = new Color(0.19f, 0.22f, 0.28f),
            HighRidgeColor = new Color(0.49f, 0.52f, 0.53f),
            ShadowTint = new Color(0.12f, 0.16f, 0.25f, 1f),
            RimColor = new Color(1.0f, 0.74f, 0.40f, 1f),
            RimStrength = 0.22f,

            SunEuler = new Vector3(14f, 152f, 0f),
            SunColor = new Color(1.0f, 0.73f, 0.42f),
            SunIntensity = 1.55f,
            FogColor = new Color(0.36f, 0.35f, 0.42f),
            FogStart = 58f,
            FogEnd = 225f,
            AmbientSky = new Color(0.34f, 0.44f, 0.62f),
            AmbientEquator = new Color(0.46f, 0.39f, 0.38f),
            AmbientGround = new Color(0.18f, 0.20f, 0.24f),

            SkyZenith = new Color(0.08f, 0.15f, 0.31f, 1f),
            SkyHorizon = new Color(0.92f, 0.55f, 0.29f, 1f),
            SkyGround = new Color(0.22f, 0.24f, 0.30f, 1f),
            SkySunColor = new Color(1.0f, 0.80f, 0.46f, 1f),
            SkyCloudTint = new Color(0.96f, 0.69f, 0.48f, 1f),
            SkySunSize = 0.0028f,
            SkySunGlow = 0.90f,
            SkyExposure = 0.96f,

            CloudTop = new Color(0.98f, 0.76f, 0.56f, 1f),
            CloudBottom = new Color(0.42f, 0.44f, 0.56f, 1f),

            MountainNear = new Color(0.28f, 0.32f, 0.39f),
            MountainInner = new Color(0.21f, 0.25f, 0.34f),
            MountainOuter = new Color(0.15f, 0.19f, 0.29f),

            RockA = new Color(0.34f, 0.38f, 0.43f),
            RockWarm = new Color(0.44f, 0.42f, 0.40f),
            RockDark = new Color(0.20f, 0.23f, 0.29f),
            DesertSage = new Color(0.28f, 0.34f, 0.29f),
            DryGrass = new Color(0.44f, 0.45f, 0.36f),
            DeadWood = new Color(0.26f, 0.22f, 0.19f),

            RoadColor = new Color(0.22f, 0.25f, 0.29f),
            CoverColor = new Color(0.50f, 0.52f, 0.55f),
            ConcreteTrim = new Color(0.32f, 0.35f, 0.40f),
            DarkSteel = new Color(0.17f, 0.20f, 0.25f),
            Markings = new Color(0.96f, 0.64f, 0.20f),
            Wood = new Color(0.34f, 0.25f, 0.18f),

            BloomIntensity = 0.40f,
            BloomThreshold = 0.92f,
            VignetteIntensity = 0.22f,
            PostExposure = 0.14f,
            Contrast = 14f,
            Saturation = 10f
        };

        /// <summary>
        /// Continuous alpine hilltop elevation function:
        /// - r <= 13.5m: flat summit recess at 11.75m (concrete command pad sits flush at 12.12m)
        /// - r: 13.5..21.2m: escarpment dropping cleanly to 6.50m
        /// - r: 21.2..30.0m: lower defensive ring terrace at 6.50m
        /// - r: 30.0..52.0m: smooth 13.5deg valley slopes along North (+Z), East (+X), West (-X) corridors
        /// - r: 52.0..76.0m: flat-ish outer assault staging grounds (~1.2m)
        /// - South (-Z) rear sector and far perimeter rim rise into dramatic alpine slate ridges.
        /// </summary>
        public static float GroundHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);

            // Base radial tiers (summit -> escarpment -> terrace -> valley slope -> staging ground)
            float h;
            if (r <= 13.5f)
            {
                h = SummitTerrainY;
            }
            else if (r <= 21.2f)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(13.5f, 21.2f, r));
                h = Mathf.Lerp(SummitTerrainY, TerraceY, t);
            }
            else if (r <= 30.0f)
            {
                h = TerraceY;
            }
            else if (r <= 52.0f)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30.0f, 52.0f, r));
                h = Mathf.Lerp(TerraceY, ValleyFloorY, t);
            }
            else
            {
                h = ValleyFloorY + Mathf.Sin(x * 0.085f) * 0.28f + Mathf.Cos(z * 0.085f) * 0.28f;
            }

            // Compute corridor masks (0 inside North/East/West carved lanes, 1 on flank ribs between corridors)
            float northDist = z >= 18f ? Mathf.Abs(x) : 999f;
            float eastDist = x >= 18f ? Mathf.Abs(z) : 999f;
            float westDist = x <= -18f ? Mathf.Abs(z) : 999f;
            float minCorridorDist = Mathf.Min(northDist, Mathf.Min(eastDist, westDist));
            float corridorKeepClear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7.8f, 16.5f, minCorridorDist));

            // Natural flank rock ribs outside the terrace & away from the 3 assault lanes
            if (r > 30f)
            {
                float outerMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(31f, 44f, r));
                float flankRibs =
                    StylizedLevelKit.RidgeBump(x, z, -38f, 38f, 16f, 16f, 11.5f, 45f) +
                    StylizedLevelKit.RidgeBump(x, z, 38f, 38f, 16f, 16f, 12.0f, -45f) +
                    StylizedLevelKit.RidgeBump(x, z, -44f, -34f, 20f, 18f, 13.5f, -35f) +
                    StylizedLevelKit.RidgeBump(x, z, 44f, -34f, 20f, 18f, 13.5f, 35f) +
                    StylizedLevelKit.RidgeBump(x, z, 0f, -54f, 34f, 18f, 14.5f, 0f);
                h += flankRibs * outerMask * corridorKeepClear;
            }

            // Tall alpine bowl perimeter framing far edge beyond staging grounds (r > 70m)
            float rimMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(69f, 86f, r));
            if (rimMask > 0f)
            {
                float rimWave = 14f + Mathf.Sin(x * 0.09f) * 3.5f + Mathf.Cos(z * 0.09f) * 3.5f;
                // Slightly lower saddle right behind each corridor mouth so sky dawn light pours through!
                float saddleScale = Mathf.Lerp(0.42f, 1.0f, corridorKeepClear);
                h += rimWave * rimMask * saddleScale;
            }

            // Slight natural micro-relief strictly outside the flat summit pad & terrace
            if (r > 30f && minCorridorDist > 7.5f)
            {
                h += (Mathf.Sin(x * 0.17f + z * 0.11f) * 0.35f) * Mathf.Clamp01((r - 30f) / 14f);
            }

            // Tuck terrain smoothly beneath the 3 walkable access ramps (N/E/W, r:12.2..23.2m)
            // so the escarpment never pokes through RampSurface (which slopes 12.12m -> 6.50m).
            float rampCut = 0f;
            float rampR = 0f;
            if (z >= 11.8f && z <= 23.6f && Mathf.Abs(x) <= 5.2f)
            {
                float lat = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.9f, 5.2f, Mathf.Abs(x)));
                rampCut = Mathf.Max(rampCut, lat);
                rampR = z;
            }
            if (x >= 11.8f && x <= 23.6f && Mathf.Abs(z) <= 5.2f)
            {
                float lat = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.9f, 5.2f, Mathf.Abs(z)));
                if (lat >= rampCut) { rampCut = lat; rampR = x; }
            }
            if (x <= -11.8f && x >= -23.6f && Mathf.Abs(z) <= 5.2f)
            {
                float lat = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.9f, 5.2f, Mathf.Abs(z)));
                if (lat >= rampCut) { rampCut = lat; rampR = -x; }
            }
            if (rampCut > 0f)
            {
                float rampT = Mathf.Clamp01(Mathf.InverseLerp(RampInnerR, RampOuterR, rampR));
                float rampSurfaceY = Mathf.Lerp(SummitPadTopY, TerraceY, rampT);
                float endFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11.8f, 13.4f, rampR)) *
                                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22.2f, 23.6f, rampR)));
                float cutTarget = Mathf.Max(TerraceY, Mathf.Min(h, rampSurfaceY - 0.65f));
                h = Mathf.Lerp(h, cutTarget, rampCut * endFade);
            }

            return h;
        }

        [MenuItem("MobileTacticalFPS/Level 09/Rebuild Stylized Hilltop Defense")]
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

                Level09Builder.RegisterSceneInBuildSettings();
                Level09Builder.UpdateMainMenu();
                Debug.Log("[Level09Rebuild] Stylized Alpine Slate-Amber Dawn Hilltop Defense rebuilt cleanly.");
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
            RetireLegacyObjects(scene);

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            // Materials
            Material coverMat = StylizedLevelKit.FlatMat(theme, "Cover", theme.CoverColor, 0.14f);
            Material trimMat = StylizedLevelKit.FlatMat(theme, "ConcreteTrim", theme.ConcreteTrim, 0.16f);
            Material steelMat = StylizedLevelKit.FlatMat(theme, "DarkSteel", theme.DarkSteel, 0.42f, 0.65f);
            Material bunkerMat = StylizedLevelKit.FlatMat(theme, "BunkerWall", new Color(0.34f, 0.37f, 0.42f), 0.16f, 0.14f);
            Material roofMat = StylizedLevelKit.FlatMat(theme, "ArmoredRoof", new Color(0.24f, 0.27f, 0.33f), 0.28f, 0.36f);
            Material padMat = StylizedLevelKit.FlatMat(theme, "CommandPad", new Color(0.29f, 0.32f, 0.37f), 0.18f);
            Material rampMat = StylizedLevelKit.FlatMat(theme, "RampConcrete", new Color(0.36f, 0.39f, 0.44f), 0.18f);
            Material woodMat = StylizedLevelKit.FlatMat(theme, "AlpineWood", theme.Wood, 0.08f);
            Material sandbagMat = StylizedLevelKit.FlatMat(theme, "Sandbag", new Color(0.42f, 0.41f, 0.36f), 0.06f);
            Material amberMat = StylizedLevelKit.FlatMat(theme, "HazardAmber", new Color(0.95f, 0.58f, 0.14f), 0.20f);
            Material redMat = StylizedLevelKit.FlatMat(theme, "DangerCrimson", new Color(0.80f, 0.20f, 0.16f), 0.18f);
            Material warmBulbMat = StylizedLevelKit.UnlitMat(theme, "AmberBulb", new Color(3.6f, 2.1f, 0.85f, 1f));
            Material beaconRedMat = StylizedLevelKit.UnlitMat(theme, "RedBeacon", new Color(4.0f, 0.30f, 0.20f, 1f));
            Material containerSlateMat = StylizedLevelKit.FlatMat(theme, "ContainerSlate", new Color(0.20f, 0.29f, 0.38f), 0.24f, 0.22f);
            Material containerOliveMat = StylizedLevelKit.FlatMat(theme, "ContainerOlive", new Color(0.26f, 0.30f, 0.23f), 0.20f, 0.18f);
            Material containerRustMat = StylizedLevelKit.FlatMat(theme, "ContainerRust", new Color(0.42f, 0.24f, 0.18f), 0.18f, 0.20f);
            Material tarpMat = StylizedLevelKit.FlatMat(theme, "CamoTarp", new Color(0.24f, 0.27f, 0.24f), 0.08f);
            Material solarPanelMat = StylizedLevelKit.FlatMat(theme, "SolarPanel", new Color(0.11f, 0.17f, 0.30f), 0.65f, 0.55f);
            Material fuelTankMat = StylizedLevelKit.FlatMat(theme, "FuelTank", new Color(0.48f, 0.51f, 0.56f), 0.34f, 0.42f);
            Material oliveMat = StylizedLevelKit.FlatMat(theme, "CrateOlive", new Color(0.28f, 0.32f, 0.24f), 0.16f);
            Material charredMat = StylizedLevelKit.FlatMat(theme, "CharredMetal", new Color(0.12f, 0.13f, 0.16f), 0.14f, 0.35f);
            Material rockMatA = StylizedLevelKit.FlatMat(theme, "RockSlateA", theme.RockA, 0.08f);
            Material rockMatWarm = StylizedLevelKit.FlatMat(theme, "RockAmber", theme.RockWarm, 0.08f);
            Material rockMatDark = StylizedLevelKit.FlatMat(theme, "RockDark", theme.RockDark, 0.08f);
            Material grassMat = StylizedLevelKit.FlatMat(theme, "AlpineGrass", theme.DryGrass, 0.05f);
            Material deadWoodMat = StylizedLevelKit.FlatMat(theme, "AlpineDeadWood", theme.DeadWood, 0.05f);

            Func<float, float, float> padY = (x, z) => SummitPadTopY;
            Func<float, float, float> terraceYFn = (x, z) => TerraceY;

            // 1. Wide faceted low-poly alpine terrain (88x88 cells -> 46,464 verts < 65,535!)
            StylizedLevelKit.BuildFacetedTerrain(root.transform, theme, -88f, -88f, 88, 88, 2.0f, GroundHeight);

            // 2. Summit Fortified Concrete Command Pad (r <= 13.8m, top flush at y=12.12m, recessed terrain beneath at 11.75m)
            BuildSummitCommandPad(root.transform, padMat, trimMat, amberMat, steelMat);

            // 3. Three wide walkable ramps linking lower ring terrace (y=6.5m) up to summit command pad (y=12.12m)
            GameObject rampsRoot = new GameObject("Hilltop_AccessRamps");
            rampsRoot.transform.SetParent(root.transform, false);
            StylizedLevelKit.BuildWalkableRamp(rampsRoot.transform, "Ramp_North",
                new Vector3(0f, TerraceY, RampOuterR),
                new Vector3(0f, SummitPadTopY, RampInnerR),
                4.6f, 0.45f, rampMat, steelMat, true);
            StylizedLevelKit.BuildWalkableRamp(rampsRoot.transform, "Ramp_East",
                new Vector3(RampOuterR, TerraceY, 0f),
                new Vector3(RampInnerR, SummitPadTopY, 0f),
                4.6f, 0.45f, rampMat, steelMat, true);
            StylizedLevelKit.BuildWalkableRamp(rampsRoot.transform, "Ramp_West",
                new Vector3(-RampOuterR, TerraceY, 0f),
                new Vector3(-RampInnerR, SummitPadTopY, 0f),
                4.6f, 0.45f, rampMat, steelMat, true);

            // Small concrete landing pads at bottom of each ramp for crisp visual transition
            StylizedLevelKit.BuildPropFoundation(rampsRoot.transform, "Landing_N", 0f, RampOuterR + 1.8f, 0f, 6.2f, 4.2f, terraceYFn, trimMat, 0.06f);
            StylizedLevelKit.BuildPropFoundation(rampsRoot.transform, "Landing_E", RampOuterR + 1.8f, 0f, 90f, 6.2f, 4.2f, terraceYFn, trimMat, 0.06f);
            StylizedLevelKit.BuildPropFoundation(rampsRoot.transform, "Landing_W", -(RampOuterR + 1.8f), 0f, -90f, 6.2f, 4.2f, terraceYFn, trimMat, 0.06f);

            // 4. Upper Tier Hilltop Command Defense (overhead bunker bay + stepped firing parapets + relay beacons)
            GameObject upperFort = new GameObject("Summit_Fortification");
            upperFort.transform.SetParent(root.transform, false);

            // Overhead command bunker bay behind spawn, facing North (+Z)
            StylizedLevelKit.BuildOverheadCoverBay(upperFort.transform, "CommandBunker_Bay",
                0f, -4.8f, 0f, 6.8f, 4.4f, 3.25f, padY, roofMat, steelMat, bunkerMat, true);
            // Flanking overhead firing wing canopies tucked behind spawn edges so North/East/West lanes stay 100% open
            StylizedLevelKit.BuildOverheadCoverBay(upperFort.transform, "OverwatchBay_NW",
                -8.8f, -1.8f, -35f, 4.2f, 2.8f, 2.95f, padY, roofMat, steelMat, coverMat, true);
            StylizedLevelKit.BuildOverheadCoverBay(upperFort.transform, "OverwatchBay_NE",
                8.8f, -1.8f, 35f, 4.2f, 2.8f, 2.95f, padY, roofMat, steelMat, coverMat, true);

            // Stepped concrete firing parapets around rim (low enough for crisp standing shots down all 3 valleys; wide ramp gaps!)
            StylizedLevelKit.BuildTacticalStepParapet(upperFort.transform, "Parapet_NNW", -5.8f, 10.6f, 22f, 4.4f, 0.95f, 1.22f, padY, coverMat, trimMat, steelMat);
            StylizedLevelKit.BuildTacticalStepParapet(upperFort.transform, "Parapet_NNE", 5.8f, 10.6f, -22f, 4.4f, 0.95f, 1.22f, padY, coverMat, trimMat, steelMat);
            StylizedLevelKit.BuildTacticalStepParapet(upperFort.transform, "Parapet_EN", 10.6f, 5.4f, -68f, 4.0f, 0.95f, 1.22f, padY, coverMat, trimMat, steelMat);
            StylizedLevelKit.BuildTacticalStepParapet(upperFort.transform, "Parapet_ES", 10.6f, -5.4f, -112f, 4.0f, 0.95f, 1.22f, padY, coverMat, trimMat, steelMat);
            StylizedLevelKit.BuildTacticalStepParapet(upperFort.transform, "Parapet_WN", -10.6f, 5.4f, 68f, 4.0f, 0.95f, 1.22f, padY, coverMat, trimMat, steelMat);
            StylizedLevelKit.BuildTacticalStepParapet(upperFort.transform, "Parapet_WS", -10.6f, -5.4f, 112f, 4.0f, 0.95f, 1.22f, padY, coverMat, trimMat, steelMat);

            // Supply depot, ammo boxes & command props tucked neatly inside upper pad
            StylizedLevelKit.BuildSupplyDepotCluster(upperFort.transform, "SummitSupply_SW", -7.2f, -8.2f, 25f, padY, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(upperFort.transform, "SummitSupply_SE", 7.2f, -8.2f, -25f, padY, woodMat, oliveMat, steelMat, redMat);
            StylizedLevelKit.PlaceGroundedProp(upperFort.transform, "Summit_Radio", StylizedLevelKit.Radiostation001, -4.4f, -8.6f, 0f, padY, true);
            StylizedLevelKit.PlaceGroundedProp(upperFort.transform, "Summit_Gen", StylizedLevelKit.Generator004, 4.4f, -8.6f, 180f, padY, true);

            // High-visibility South rim beacons framing the silhouette against the dawn sky
            StylizedLevelKit.BuildRadarCommsArray(upperFort.transform, "RadarArray_South", 0f, -16.8f, 180f, GroundHeight, trimMat, steelMat, amberMat, beaconRedMat);
            StylizedLevelKit.BuildSolarRelayTower(upperFort.transform, "SolarRelay_SW", -14.2f, -14.0f, -35f, GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconRedMat);
            StylizedLevelKit.BuildSolarRelayTower(upperFort.transform, "SolarRelay_SE", 14.2f, -14.0f, 35f, GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconRedMat);

            // 5. Lower Defensive Ring Terrace (y=6.5m) — flank bunkers, sandbags, containers & ramp leading-line lights
            GameObject lowerRing = new GameObject("LowerRing_Defense");
            lowerRing.transform.SetParent(root.transform, false);

            // Stepped parapet arcs flanking the 3 ramp entrances (wide >= 6.5m openings aligned with ramps!)
            StylizedLevelKit.BuildSandbagEmplacement(lowerRing.transform, "TerraceSB_NW", -6.2f, 26.2f, 18f, 3.0f, true, terraceYFn, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(lowerRing.transform, "TerraceSB_NE", 6.2f, 26.2f, -18f, 3.0f, true, terraceYFn, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(lowerRing.transform, "TerraceSB_EN", 26.2f, 6.2f, -72f, 3.0f, true, terraceYFn, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(lowerRing.transform, "TerraceSB_ES", 26.2f, -6.2f, -108f, 3.0f, true, terraceYFn, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(lowerRing.transform, "TerraceSB_WN", -26.2f, 6.2f, 72f, 3.0f, true, terraceYFn, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(lowerRing.transform, "TerraceSB_WS", -26.2f, -6.2f, 108f, 3.0f, true, terraceYFn, sandbagMat, woodMat, steelMat);

            // Diagonal quadrant logistics: containers, canopy shelters & stepped corner walls on terrace quadrants
            StylizedLevelKit.BuildShippingContainer(lowerRing.transform, "Container_NW", -18.5f, 18.5f, -45f, containerSlateMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(lowerRing.transform, "Container_NE", 18.5f, 18.5f, 45f, containerOliveMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildCamoCanopyShelter(lowerRing.transform, "Canopy_SW", -18.2f, -18.2f, -135f, 5.6f, 4.2f, GroundHeight, steelMat, tarpMat, woodMat);
            StylizedLevelKit.BuildCamoCanopyShelter(lowerRing.transform, "Canopy_SE", 18.2f, -18.2f, 135f, 5.6f, 4.2f, GroundHeight, steelMat, tarpMat, woodMat);
            StylizedLevelKit.BuildFuelTankBattery(lowerRing.transform, "FuelDepot_S", -7.5f, -24.5f, 180f, 3, terraceYFn, trimMat, steelMat, fuelTankMat, redMat);
            StylizedLevelKit.BuildFortifiedOutpostBlock(lowerRing.transform, "OutpostBlock_SE", 8.5f, -24.0f, 180f, new Vector3(7.2f, 3.8f, 4.6f), terraceYFn, bunkerMat, trimMat, steelMat, warmBulbMat);

            // Twin alpine searchlight watchtowers (addSentry=false so TotalTargets stays EXACTLY 35 assault soldiers!)
            StylizedLevelKit.BuildWatchtower(lowerRing.transform, theme, "Tower_NW", "A",
                -15.5f, 22.8f, -18f, terraceYFn,
                addSearchlight: true, range: 64f, spotAngle: 26f, intensity: 115f,
                traverseSpeed: 0.30f, endDwell: 0.8f, startPhase: 0.1f,
                scanXZ: new[] { new Vector2(-4f, 42f), new Vector2(-38f, 8f) },
                addSentry: false, sentryLocalFace: Vector3.forward);
            StylizedLevelKit.BuildWatchtower(lowerRing.transform, theme, "Tower_NE", "B",
                15.5f, 22.8f, 18f, terraceYFn,
                addSearchlight: true, range: 64f, spotAngle: 26f, intensity: 115f,
                traverseSpeed: 0.34f, endDwell: 0.8f, startPhase: 0.55f,
                scanXZ: new[] { new Vector2(4f, 42f), new Vector2(38f, 8f) },
                addSentry: false, sentryLocalFace: Vector3.forward);

            // 6. Three Carved Valley Approach Corridors with Mine-Trap Chokepoints & Leading Lines (North, East, West)
            GameObject valleys = new GameObject("Valley_ApproachCorridors");
            valleys.transform.SetParent(root.transform, false);

            BuildApproachChokepoint(valleys.transform, "North", 0f, 39.5f, 0f, coverMat, trimMat, steelMat, amberMat, redMat, containerRustMat, charredMat, warmBulbMat);
            BuildApproachChokepoint(valleys.transform, "East", 39.5f, 0f, 90f, coverMat, trimMat, steelMat, amberMat, redMat, containerSlateMat, charredMat, warmBulbMat);
            BuildApproachChokepoint(valleys.transform, "West", -39.5f, 0f, -90f, coverMat, trimMat, steelMat, amberMat, redMat, containerOliveMat, charredMat, warmBulbMat);

            // Outer valley wrecks & battle scars outside main walkable center lines
            StylizedLevelKit.BuildDestroyedTankHulk(valleys.transform, "WreckedTank_N", -11.5f, 52.0f, 152f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(valleys.transform, "BurnedCar_E", 2, 54.0f, 11.2f, -110f, 4f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(valleys.transform, "BurnedCar_W", 1, -54.0f, -11.0f, 75f, -5f, GroundHeight, charredMat, steelMat);

            // 7. Dramatic Alpine Slate Cliffs, Rock Ribs, Scree & Dead Pines framing the battlefield
            GameObject dressing = new GameObject("Alpine_ExteriorDressing");
            dressing.transform.SetParent(root.transform, false);

            var cliffs = new (int v, float x, float z, float yaw, Vector3 s, float sink, Material m)[]
            {
                (1, -34f, 34f, 40f, new Vector3(1.8f, 1.9f, 1.6f), 2.5f, rockMatDark),
                (3, 34f, 34f, -40f, new Vector3(1.9f, 2.0f, 1.6f), 2.5f, rockMatA),
                (5, -42f, -32f, 125f, new Vector3(2.2f, 2.2f, 1.8f), 2.8f, rockMatDark),
                (2, 42f, -32f, -125f, new Vector3(2.2f, 2.1f, 1.8f), 2.8f, rockMatA),
                (4, 0f, -48f, 180f, new Vector3(2.6f, 2.5f, 2.0f), 3.2f, rockMatDark),
                (6, -24f, -44f, 160f, new Vector3(2.0f, 2.1f, 1.8f), 2.8f, rockMatWarm),
                (7, 24f, -44f, -160f, new Vector3(2.0f, 2.1f, 1.8f), 2.8f, rockMatWarm),
                (1, -56f, 22f, 88f, new Vector3(1.9f, 1.8f, 1.7f), 2.6f, rockMatA),
                (3, 56f, 22f, -88f, new Vector3(1.9f, 1.8f, 1.7f), 2.6f, rockMatA),
                (5, -22f, 62f, 15f, new Vector3(2.1f, 1.9f, 1.8f), 2.7f, rockMatDark),
                (2, 22f, 62f, -15f, new Vector3(2.1f, 1.9f, 1.8f), 2.7f, rockMatDark)
            };
            for (int i = 0; i < cliffs.Length; i++)
                StylizedLevelKit.PlaceStylizedCliff(dressing.transform, $"AlpineCliff_{i}",
                    cliffs[i].v, cliffs[i].x, cliffs[i].z, cliffs[i].yaw, cliffs[i].s, cliffs[i].sink, GroundHeight, cliffs[i].m, false);

            Vector2[] rockRibSpots =
            {
                new Vector2(-24f, 34f), new Vector2(24f, 34f), new Vector2(-34f, 20f), new Vector2(34f, 20f),
                new Vector2(-34f, -20f), new Vector2(34f, -20f), new Vector2(-24f, -34f), new Vector2(24f, -34f),
                new Vector2(-14f, 44f), new Vector2(14f, 44f), new Vector2(44f, 14f), new Vector2(44f, -14f),
                new Vector2(-44f, 14f), new Vector2(-44f, -14f), new Vector2(-18f, 56f), new Vector2(18f, 56f),
                new Vector2(58f, 18f), new Vector2(58f, -18f), new Vector2(-58f, 18f), new Vector2(-58f, -18f),
                new Vector2(-38f, 46f), new Vector2(38f, 46f), new Vector2(0f, -36f), new Vector2(-36f, -38f),
                new Vector2(36f, -38f), new Vector2(-16f, -40f), new Vector2(16f, -40f)
            };
            StylizedLevelKit.BuildCanyonRockRibsAndScree(dressing.transform, "AlpineRockRibs",
                rockRibSpots, 909, GroundHeight, new[] { rockMatA, rockMatWarm, rockMatDark }, grassMat, deadWoodMat);

            Vector2[] deadPines =
            {
                new Vector2(-26f, 28f), new Vector2(26f, 28f), new Vector2(-32f, 16f), new Vector2(32f, 16f),
                new Vector2(-22f, 46f), new Vector2(22f, 46f), new Vector2(46f, 18f), new Vector2(46f, -18f),
                new Vector2(-46f, 18f), new Vector2(-46f, -18f), new Vector2(-18f, -32f), new Vector2(18f, -32f)
            };
            for (int i = 0; i < deadPines.Length; i++)
                StylizedLevelKit.PlaceDeadPine(dressing.transform, theme, $"AlpineDeadPine_{i}",
                    deadPines[i].x, deadPines[i].y, i * 47f, 0.95f + (i % 3) * 0.14f, GroundHeight);

            // 8. Tactical warm spotlight masts & lanterns marking summit defense & 3 ramp throats
            GameObject lightsRoot = new GameObject("Dawn_SpotlightsAndLanterns");
            lightsRoot.transform.SetParent(root.transform, false);
            StylizedLevelKit.BuildTacticalSpotlightMast(lightsRoot.transform, "SpotMast_SummitNW", -9.5f, 9.5f, 35f, 6.2f, padY, trimMat, steelMat, warmBulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(lightsRoot.transform, "SpotMast_SummitNE", 9.5f, 9.5f, -35f, 6.2f, padY, trimMat, steelMat, warmBulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(lightsRoot.transform, "SpotMast_TerraceE", 25.0f, 3.8f, 90f, 5.8f, terraceYFn, trimMat, steelMat, warmBulbMat, false);
            StylizedLevelKit.BuildTacticalSpotlightMast(lightsRoot.transform, "SpotMast_TerraceW", -25.0f, 3.8f, -90f, 5.8f, terraceYFn, trimMat, steelMat, warmBulbMat, false);

            StylizedLevelKit.AddCampLantern(lightsRoot.transform, theme, "Lantern_RampN_L", -3.2f, 24.0f, 2.4f, 16f, 4.5f, new Color(1f, 0.68f, 0.30f), terraceYFn, steelMat, warmBulbMat);
            StylizedLevelKit.AddCampLantern(lightsRoot.transform, theme, "Lantern_RampN_R", 3.2f, 24.0f, 2.4f, 16f, 4.5f, new Color(1f, 0.68f, 0.30f), terraceYFn, steelMat, warmBulbMat);
            StylizedLevelKit.AddCampLantern(lightsRoot.transform, theme, "Lantern_RampE", 24.0f, -3.2f, 2.4f, 16f, 4.5f, new Color(1f, 0.68f, 0.30f), terraceYFn, steelMat, warmBulbMat);
            StylizedLevelKit.AddCampLantern(lightsRoot.transform, theme, "Lantern_RampW", -24.0f, -3.2f, 2.4f, 16f, 4.5f, new Color(1f, 0.68f, 0.30f), terraceYFn, steelMat, warmBulbMat);

            // 9. Horizon mountain rings, 3D clouds, ambience, dawn lighting & perimeter bounds
            StylizedLevelKit.BuildHorizonMountains(root.transform, theme, Vector2.zero, 138f, 195f, 265f, 1.08f);
            StylizedLevelKit.BuildStylizedSkyClouds(root.transform, theme, Vector2.zero, 14, 135f, 82f, 1.0f);
            StylizedLevelKit.BuildAmbience(root.transform, theme, 0.16f);
            StylizedLevelKit.ConfigureLightingAndSkybox(root.transform, theme);
            StylizedLevelKit.BuildPerimeterBounds(root.transform, -82f, 82f, -82f, 82f, 28f);

            // 10. AudioManager, Player (150 HP, RPG-7 + AK-74 + 5 Mines), Config, MissionManager & HUD
            Level09Builder.EnsureAudioManager();
            Vector3 playerSpawn = new Vector3(0f, SummitPadTopY + 0.10f, 2.2f);
            GameObject player = Level09Builder.InstantiatePlayer(playerSpawn);
            player.transform.rotation = Quaternion.identity;
            Level09Builder.ConfigureLoadout(player, Level09Builder.StartingMines);

            LevelConfig config = Level09Builder.CreateOrUpdateConfig();
            MissionManager mission = Level09Builder.CreateMissionManager(player, config);
            Level09Builder.BuildHud(scene, player, mission);

            // 11. Bake unified NavMeshSurface_L09 (PhysicsColliders) on CLEAN static environment BEFORE spawning soldiers
            // (avoids carving holes / baking islands on top of EnemySoldier CapsuleColliders!).
            GameObject nmsGo = new GameObject("NavMeshSurface_L09");
            nmsGo.transform.SetParent(root.transform, false);
            NavMeshSurface nms = nmsGo.AddComponent<NavMeshSurface>();
            nms.collectObjects = CollectObjects.All;
            nms.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nms.BuildNavMesh();

            // 12. Spawn 35 active EnemySoldierAI across the 3 carved approach corridors (North=12, East=12, West=11)
            GameObject enemiesRoot = SpawnAssaultForce(player.transform);

            // 13. Snap & validate all 35 soldiers onto NavMesh with verified path to summit
            ValidateAndSnapAssaultForce(enemiesRoot, new Vector3(0f, SummitPadTopY, 0f));

            // 14. Wire MissionSequenceController + MissionPresentationController (Observe + DefeatTargets(35))
            WireMissionFlow(scene, enemiesRoot);

            // 15. Apply safe static batching / occlusion flags across environment hierarchy
            int staticUpdated = StylizedLevelKit.ApplyStaticEnvironmentFlags(root, true);
            Debug.Log($"[Level09Rebuild] ApplyStaticEnvironmentFlags updated={staticUpdated}");

            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void RetireLegacyObjects(Scene scene)
        {
            // Keep only AudioManager and the scene's Directional Light; retire EVERY other root
            // (including any leftover third-party demo geometry/colliders inside test-scene.unity)
            // so the Option A stylized low-poly world and NavMesh have zero ghost colliders.
            var retired = new List<string>();
            foreach (GameObject go in scene.GetRootGameObjects().ToArray())
            {
                if (!go) continue;
                if (go.name == "AudioManager" || go.name == "Directional Light")
                    continue;
                retired.Add(go.name);
                UnityEngine.Object.DestroyImmediate(go);
            }
            if (retired.Count > 0)
                Debug.Log($"[Level09Rebuild] Retired {retired.Count} legacy root(s): {string.Join(", ", retired)}");
        }

        private static void BuildSummitCommandPad(Transform parent, Material padMat, Material trimMat,
            Material amberMat, Material steelMat)
        {
            GameObject padGroup = new GameObject("Summit_CommandPad");
            padGroup.transform.SetParent(parent, false);

            // Main flat circular concrete platform (top flush at 12.12m, bottom buried at 11.32m).
            // Replace PrimitiveType.Cylinder's default CapsuleCollider (which turns into a 13.6m-radius sphere!)
            // with an exact flat MeshCollider so player grounding & NavMesh summit baking are razor-flat.
            GameObject disk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disk.name = "CommandPad_Deck";
            disk.transform.SetParent(padGroup.transform, false);
            disk.transform.position = new Vector3(0f, SummitPadTopY - 0.40f, 0f);
            disk.transform.localScale = new Vector3(27.2f, 0.40f, 27.2f);
            disk.GetComponent<Renderer>().sharedMaterial = padMat;
            Collider cylCap = disk.GetComponent<Collider>();
            if (cylCap) UnityEngine.Object.DestroyImmediate(cylCap);
            MeshCollider deckCol = disk.AddComponent<MeshCollider>();
            deckCol.sharedMesh = disk.GetComponent<MeshFilter>().sharedMesh;

            // Lower rim curb ring accents (collider-free decorative trim)
            GameObject outerTrim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            outerTrim.name = "CommandPad_RimTrim";
            UnityEngine.Object.DestroyImmediate(outerTrim.GetComponent<Collider>());
            outerTrim.transform.SetParent(padGroup.transform, false);
            outerTrim.transform.position = new Vector3(0f, SummitPadTopY - 0.42f, 0f);
            outerTrim.transform.localScale = new Vector3(28.0f, 0.36f, 28.0f);
            outerTrim.GetComponent<Renderer>().sharedMaterial = trimMat;

            // Leading-line painted guide strips pointing straight to North, East & West ramps
            StylizedLevelKit.DecorativeBox(padGroup.transform, "GuideLane_N", new Vector3(0f, SummitPadTopY + 0.015f, 8.2f), Quaternion.identity, new Vector3(0.28f, 0.02f, 8.8f), amberMat);
            StylizedLevelKit.DecorativeBox(padGroup.transform, "GuideLane_E", new Vector3(8.2f, SummitPadTopY + 0.015f, 0f), Quaternion.identity, new Vector3(8.8f, 0.02f, 0.28f), amberMat);
            StylizedLevelKit.DecorativeBox(padGroup.transform, "GuideLane_W", new Vector3(-8.2f, SummitPadTopY + 0.015f, 0f), Quaternion.identity, new Vector3(8.8f, 0.02f, 0.28f), amberMat);
            // Center tactical compass cross marker
            StylizedLevelKit.DecorativeBox(padGroup.transform, "CenterRing_NS", new Vector3(0f, SummitPadTopY + 0.016f, 0f), Quaternion.identity, new Vector3(0.22f, 0.02f, 3.6f), steelMat);
            StylizedLevelKit.DecorativeBox(padGroup.transform, "CenterRing_EW", new Vector3(0f, SummitPadTopY + 0.016f, 0f), Quaternion.identity, new Vector3(3.6f, 0.02f, 0.22f), steelMat);
        }

        private static void BuildApproachChokepoint(Transform parent, string tag, float cx, float cz, float yaw,
            Material coverMat, Material trimMat, Material steelMat, Material amberMat, Material redMat,
            Material containerMat, Material charredMat, Material warmBulbMat)
        {
            GameObject group = new GameObject($"Chokepoint_{tag}");
            group.transform.SetParent(parent, false);

            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 ToWorld(float lx, float lz)
            {
                Vector3 offset = rot * new Vector3(lx, 0f, lz);
                return new Vector3(cx + offset.x, 0f, cz + offset.z);
            }

            // Flanking concrete T-walls funneling enemy waves through a 10m-wide mine-trap chokepoint!
            Vector3 twL = ToWorld(-8.8f, 0f);
            Vector3 twR = ToWorld(8.8f, 0f);
            StylizedLevelKit.BuildConcreteTWallSegment(group.transform, $"TWall_{tag}_L", twL.x, twL.z, yaw, 6.2f, 2.8f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(group.transform, $"TWall_{tag}_R", twR.x, twR.z, yaw, 6.2f, 2.8f, GroundHeight, coverMat, trimMat, amberMat, true);

            // Outer flanking shipping container framing the valley throat
            Vector3 contPos = ToWorld(-10.2f, 9.5f);
            StylizedLevelKit.BuildShippingContainer(group.transform, $"Container_{tag}", contPos.x, contPos.z, yaw + 82f, containerMat, steelMat, GroundHeight, true);

            // Danger signboard facing defenders & attackers on right shoulder
            Vector3 signPos = ToWorld(6.8f, -4.5f);
            StylizedLevelKit.BuildDangerSignboard(group.transform, $"MineSign_{tag}", signPos.x, signPos.z, yaw + 180f, GroundHeight, steelMat, amberMat, redMat);

            // Subtle burned hulk bar on opposite flank for dramatic alpine warzone silhouette
            Vector3 barL = ToWorld(-6.6f, -5.0f);
            StylizedLevelKit.BuildConcreteWall(group.transform, $"LowBarrier_{tag}", barL.x, barL.z, new Vector3(3.2f, 1.15f, 0.7f), yaw + 18f, GroundHeight, coverMat, trimMat, steelMat, true);

            // Pair of warm amber marker beacons illuminating the mine-trap zone along each approach corridor
            Vector3 bL = ToWorld(-5.6f, 2.2f);
            Vector3 bR = ToWorld(5.6f, 2.2f);
            StylizedLevelKit.DecorativeBox(group.transform, $"BeaconPost_{tag}_L", new Vector3(bL.x, GroundHeight(bL.x, bL.z) + 1.1f, bL.z), rot, new Vector3(0.18f, 2.2f, 0.18f), steelMat);
            StylizedLevelKit.DecorativeBox(group.transform, $"BeaconBulb_{tag}_L", new Vector3(bL.x, GroundHeight(bL.x, bL.z) + 2.3f, bL.z), rot, new Vector3(0.30f, 0.30f, 0.30f), warmBulbMat);
            StylizedLevelKit.DecorativeBox(group.transform, $"BeaconPost_{tag}_R", new Vector3(bR.x, GroundHeight(bR.x, bR.z) + 1.1f, bR.z), rot, new Vector3(0.18f, 2.2f, 0.18f), steelMat);
            StylizedLevelKit.DecorativeBox(group.transform, $"BeaconBulb_{tag}_R", new Vector3(bR.x, GroundHeight(bR.x, bR.z) + 2.3f, bR.z), rot, new Vector3(0.30f, 0.30f, 0.30f), warmBulbMat);
        }

        private static GameObject SpawnAssaultForce(Transform playerTransform)
        {
            GameObject root = new GameObject("AssaultForce");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Level09Builder.EnemyPrefabPath);
            if (!prefab)
                throw new InvalidOperationException($"Missing enemy prefab at {Level09Builder.EnemyPrefabPath}");

            System.Random rng = new System.Random(909);
            Vector3 summitTarget = new Vector3(0f, SummitPadTopY, 0f);

            // Exact 35 active soldiers distributed across North (12), East (12), West (11) staging corridors
            var spots = new List<Vector3>(Level09Builder.EnemyCount);
            AppendCorridorSpots(spots, 12, new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, 0f));   // North (+Z)
            AppendCorridorSpots(spots, 12, new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f));   // East (+X)
            AppendCorridorSpots(spots, 11, new Vector3(-1f, 0f, 0f), new Vector3(0f, 0f, 1f));  // West (-X)

            for (int i = 0; i < spots.Count; i++)
            {
                Vector3 rawPos = spots[i];
                float gy = GroundHeight(rawPos.x, rawPos.z);
                Vector3 pos = new Vector3(rawPos.x, gy + 0.08f, rawPos.z);

                Vector3 lookDir = summitTarget - pos;
                lookDir.y = 0f;
                Quaternion rot = lookDir.sqrMagnitude > 0.01f
                    ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                    : Quaternion.identity;

                GameObject soldier = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                soldier.name = $"EnemySoldier_{i + 1:00}";
                soldier.SetActive(true);
                soldier.transform.SetPositionAndRotation(pos, rot);
                Level09Builder.ConfigureSoldier(soldier, rng);
            }

            EnemyAssaultDirector director = root.AddComponent<EnemyAssaultDirector>();
            Level09Builder.WireField(director, "target", playerTransform);
            Level09Builder.WireField(director, "minAlertDelay", 0.5f);
            Level09Builder.WireField(director, "maxAlertDelay", 8.0f);
            Level09Builder.WireField(director, "reAlertInterval", 8.0f);

            Debug.Log($"[Level09Rebuild] Spawned {spots.Count} active EnemySoldierAI across N(12)/E(12)/W(11) corridors.");
            return root;
        }

        private static void AppendCorridorSpots(List<Vector3> target, int count, Vector3 forward, Vector3 right)
        {
            // Clean staggered tactical squad ranks down the valley corridor (r: 46m..66m, lateral: -5.4m..+5.4m)
            const int perRow = 4;
            for (int i = 0; i < count; i++)
            {
                int row = i / perRow;
                int col = i % perRow;
                int colsInRow = Mathf.Min(perRow, count - row * perRow);
                float lateralSpan = (colsInRow - 1) * 3.4f;
                float lateral = -lateralSpan * 0.5f + col * 3.4f + ((row % 2 == 1) ? 0.45f : -0.45f);
                float dist = 48.0f + row * 6.5f + (col % 2) * 1.4f;
                target.Add(forward * dist + right * lateral);
            }
        }

        private static void ValidateAndSnapAssaultForce(GameObject enemiesRoot, Vector3 summitTarget)
        {
            Vector3 navTarget = summitTarget;
            if (NavMesh.SamplePosition(summitTarget, out NavMeshHit summitHit, 4.0f, NavMesh.AllAreas))
                navTarget = summitHit.position;

            int snapped = 0;
            int complete = 0;
            int incomplete = 0;
            var badSamples = new List<string>();

            foreach (Transform child in enemiesRoot.transform)
            {
                if (NavMesh.SamplePosition(child.position, out NavMeshHit hit, 6.0f, NavMesh.AllAreas))
                {
                    child.position = hit.position;
                    EditorUtility.SetDirty(child);
                    snapped++;
                }

                NavMeshPath path = new NavMeshPath();
                bool ok = NavMesh.CalculatePath(child.position, navTarget, NavMesh.AllAreas, path);
                if (ok && path.status == NavMeshPathStatus.PathComplete)
                    complete++;
                else
                {
                    incomplete++;
                    if (badSamples.Count < 8)
                        badSamples.Add($"{child.name}@{child.position}({path.status})");
                }
            }

            // Explicitly verify all 3 hilltop ramps connect valleys to summit
            CheckPathLog("North", new Vector3(0f, ValleyFloorY, 54f), navTarget);
            CheckPathLog("East", new Vector3(54f, ValleyFloorY, 0f), navTarget);
            CheckPathLog("West", new Vector3(-54f, ValleyFloorY, 0f), navTarget);

            Debug.Log($"[Level09Rebuild] Soldiers snapped={snapped}/35 completePaths={complete} incomplete={incomplete}");
            if (badSamples.Count > 0)
                Debug.LogWarning($"[Level09Rebuild] Incomplete samples: {string.Join(", ", badSamples)}");
        }

        private static void CheckPathLog(string label, Vector3 start, Vector3 end)
        {
            Vector3 s = start;
            if (NavMesh.SamplePosition(start, out NavMeshHit sh, 6f, NavMesh.AllAreas))
                s = sh.position;
            NavMeshPath path = new NavMeshPath();
            bool ok = NavMesh.CalculatePath(s, end, NavMesh.AllAreas, path);
            Debug.Log($"[Level09Rebuild] Corridor {label} path {s}->{end}: found={ok} status={path.status}");
        }

        private static void WireMissionFlow(Scene scene, GameObject enemiesRoot)
        {
            var (seq, pres, _) = MissionFlowKit.SetupSequenceAndHud(scene, "MissionFlow_L09", out Transform flowRoot);

            Transform focusNorth = MissionFlowKit.CreateFocusPoint(
                flowRoot,
                "Focus_NorthApproach",
                new Vector3(0f, TerraceY + 1.0f, 36.0f));

            MonoBehaviour[] allSoldiers = enemiesRoot
                .GetComponentsInChildren<EnemySoldierAI>(false)
                .Cast<MonoBehaviour>()
                .ToArray();

            MissionPhase[] phases =
            {
                new MissionPhase
                {
                    objective = "KUZEY YAKLAŞMA KORİDORUNU GÖZLE",
                    kind = MissionPhaseKind.Observe,
                    observationTarget = focusNorth,
                    autoAdvanceAfterFocus = true,
                    lockUntilRadioEnds = false,
                    cameraFocusSeconds = 2.0f,
                    holdSeconds = 0.25f,
                    radioSubtitle = "Komuta: Fırtına Sırtı savunma hattı aktif. Kuzey, Doğu ve Batı vadilerini tut!",
                    subtitleSeconds = 5.0f
                },
                new MissionPhase
                {
                    objective = "TEPEYİ 35 DÜŞMAN ASKERİNE KARŞI SAVUN",
                    kind = MissionPhaseKind.DefeatTargets,
                    targets = allSoldiers,
                    radioSubtitle = "Düşman piyade dalgaları üç koridordan ilerliyor. Mayınları geçitlere döşe ve sırtı koru!",
                    subtitleSeconds = 5.5f
                }
            };

            seq.Configure(phases);
            EditorUtility.SetDirty(seq);
            EditorUtility.SetDirty(pres);
            Debug.Log($"[Level09Rebuild] MissionFlow_L09 wired with 2 phases (Observe + DefeatTargets[{allSoldiers.Length}]).");
        }
    }
}
#endif
