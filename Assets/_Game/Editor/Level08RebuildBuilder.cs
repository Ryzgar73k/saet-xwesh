#if UNITY_EDITOR
using System;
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

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Level 08 (Hangar Raid Finale) — V3 Ultra-Detail Stylized Low-Poly Moonlit Desert Night Airbase.
    /// Features dramatic cool silver-blue moonlight vs warm sodium-amber hangar & spotlight mast illumination,
    /// concrete T-wall perimeter fortification, entry guard post, flanking barracks/armory wings,
    /// night aviation fuel farms, blinking red radar & solar relay beacons, CQB container alleys,
    /// sandbag breach points, motor bay canopy shelters, battle scars, and outer moonlit mesas.
    /// Preserves all 3 HangarCaptureZone stages, unified indoor/outdoor NavMeshSurface_L08 (PhysicsColliders),
    /// wide 10m x 5.2m doorway, twin night watchtowers with active sentries, and 4-phase MissionFlow_L08.
    /// </summary>
    public static class Level08RebuildBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Level08_HangarRaid.unity";
        private const string RootName = "L08_Blockout";
        private const string MaterialFolder = "Assets/_Game/Materials/Level08";

        public static StylizedTheme CreateTheme() => new StylizedTheme
        {
            Prefix = "L08",
            MaterialFolder = MaterialFolder,
            // Crisp moonlit desert night base — readable silver-blue silhouettes against warm sodium lights
            SandColor = new Color(0.32f, 0.36f, 0.48f),
            SlopeColor = new Color(0.22f, 0.26f, 0.38f),
            RockSlopeColor = new Color(0.15f, 0.18f, 0.28f),
            HighRidgeColor = new Color(0.26f, 0.30f, 0.42f),
            ShadowTint = new Color(0.08f, 0.11f, 0.20f, 1f),
            RimColor = new Color(0.68f, 0.80f, 1.0f, 1f),
            RimStrength = 0.24f,

            SunEuler = new Vector3(26f, 132f, 0f),
            SunColor = new Color(0.72f, 0.82f, 1.0f),
            SunIntensity = 1.05f,
            FogColor = new Color(0.12f, 0.16f, 0.28f),
            FogStart = 44f,
            FogEnd = 190f,
            AmbientSky = new Color(0.22f, 0.28f, 0.48f),
            AmbientEquator = new Color(0.18f, 0.22f, 0.36f),
            AmbientGround = new Color(0.11f, 0.13f, 0.20f),

            SkyZenith = new Color(0.03f, 0.05f, 0.14f, 1f),
            SkyHorizon = new Color(0.18f, 0.25f, 0.42f, 1f),
            SkyGround = new Color(0.08f, 0.11f, 0.20f, 1f),
            SkySunColor = new Color(0.86f, 0.92f, 1.0f, 1f),
            SkyCloudTint = new Color(0.46f, 0.56f, 0.78f, 1f),
            SkySunSize = 0.0028f,
            SkySunGlow = 0.65f,
            SkyExposure = 0.98f,

            CloudTop = new Color(0.56f, 0.66f, 0.88f, 1f),
            CloudBottom = new Color(0.18f, 0.24f, 0.40f, 1f),

            MountainNear = new Color(0.16f, 0.20f, 0.32f),
            MountainInner = new Color(0.12f, 0.16f, 0.28f),
            MountainOuter = new Color(0.08f, 0.11f, 0.22f),

            RockA = new Color(0.24f, 0.28f, 0.38f),
            RockWarm = new Color(0.30f, 0.34f, 0.44f),
            RockDark = new Color(0.16f, 0.20f, 0.30f),
            DesertSage = new Color(0.20f, 0.25f, 0.24f),
            DryGrass = new Color(0.32f, 0.32f, 0.30f),
            DeadWood = new Color(0.20f, 0.20f, 0.24f),

            RoadColor = new Color(0.16f, 0.18f, 0.23f),
            CoverColor = new Color(0.42f, 0.44f, 0.49f),
            ConcreteTrim = new Color(0.28f, 0.31f, 0.37f),
            DarkSteel = new Color(0.16f, 0.19f, 0.24f),

            BloomIntensity = 0.48f,
            BloomThreshold = 0.86f,
            VignetteIntensity = 0.24f,
            PostExposure = 0.22f,
            Contrast = 14f,
            Saturation = 8f
        };

        public static float GroundHeight(float x, float z)
        {
            // Keep terrain tucked safely BELOW Compound_ConcreteApron (top y=0.0, bottom y=-0.30) to prevent any z-fighting!
            float padMaskX = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22.5f, 25.5f, Mathf.Abs(x)));
            float padMaskZ = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30.5f, 33.5f, Mathf.Abs(z - 10f)));
            float apronDepression = -0.45f * (1f - Mathf.Max(padMaskX, padMaskZ));

            // Keep outer compound flat near y=0 (x:-30..30, z:-24..46)
            if (Mathf.Abs(x) <= 30f && z >= -24f && z <= 46f)
                return apronDepression;

            float outX = Mathf.Clamp01(Mathf.InverseLerp(30f, 52f, Mathf.Abs(x)));
            float outZ = Mathf.Clamp01(Mathf.Max(Mathf.InverseLerp(46f, 68f, z), Mathf.InverseLerp(-24f, -44f, z)));
            float edge = Mathf.Clamp01(Mathf.Max(outX, outZ));

            float relief = 1.1f + Mathf.Sin(x * 0.055f) * 0.5f + Mathf.Cos(z * 0.055f) * 0.5f;
            float ridges =
                StylizedLevelKit.RidgeBump(x, z, -58f, 24f, 24f, 38f, 14.5f, 8f) +
                StylizedLevelKit.RidgeBump(x, z, 58f, 24f, 24f, 38f, 15.0f, -8f) +
                StylizedLevelKit.RidgeBump(x, z, 0f, 76f, 48f, 22f, 17.5f, 0f) +
                StylizedLevelKit.RidgeBump(x, z, -36f, 68f, 28f, 20f, 14.5f, 18f) +
                StylizedLevelKit.RidgeBump(x, z, 36f, 68f, 28f, 20f, 14.0f, -18f) +
                StylizedLevelKit.RidgeBump(x, z, 0f, -54f, 46f, 22f, 12.0f, 0f);

            return Mathf.Max(0f, (relief + ridges) * edge);
        }

        [MenuItem("MobileTacticalFPS/Level 08/Rebuild Stylized Night Base")]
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
                Debug.Log("[Level08Rebuild] Stylized moonlit night hangar base rebuilt cleanly.");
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
            StylizedLevelKit.RetireLegacyEnvironment(scene, RootName, "ForestSafetyGroundCollider", "Terrain_Continuous", "NavMeshSurface_L08", "ProBuilder_MilitaryHangar");

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            Material coverMat = StylizedLevelKit.FlatMat(theme, "Cover", theme.CoverColor, 0.14f);
            Material trimMat = StylizedLevelKit.FlatMat(theme, "ConcreteTrim", theme.ConcreteTrim, 0.16f);
            Material steelMat = StylizedLevelKit.FlatMat(theme, "DarkSteel", theme.DarkSteel, 0.42f, 0.65f);
            Material hangarWallMat = StylizedLevelKit.FlatMat(theme, "HangarWall", new Color(0.30f, 0.34f, 0.40f), 0.18f, 0.18f);
            Material hangarRoofMat = StylizedLevelKit.FlatMat(theme, "HangarRoof", new Color(0.22f, 0.25f, 0.31f), 0.24f, 0.30f);
            Material floorMat = StylizedLevelKit.FlatMat(theme, "BaseApron", new Color(0.20f, 0.22f, 0.27f), 0.20f);
            Material woodMat = StylizedLevelKit.FlatMat(theme, "WeatheredWood", theme.Wood, 0.08f);
            Material amberMat = StylizedLevelKit.FlatMat(theme, "HazardAmber", new Color(0.95f, 0.64f, 0.14f), 0.20f);
            Material redMat = StylizedLevelKit.FlatMat(theme, "DangerCrimson", new Color(0.78f, 0.18f, 0.15f), 0.18f);
            Material warmBulbMat = StylizedLevelKit.UnlitMat(theme, "SodiumBulb", new Color(3.6f, 2.2f, 0.95f, 1f));
            Material coolBulbMat = StylizedLevelKit.UnlitMat(theme, "FloodBulb", new Color(2.2f, 2.8f, 3.8f, 1f));
            Material beaconRedMat = StylizedLevelKit.UnlitMat(theme, "RedBeacon", new Color(4.0f, 0.28f, 0.20f, 1f));
            Material hummerMat = StylizedLevelKit.FlatMat(theme, "ParkedOlive", new Color(0.28f, 0.30f, 0.22f), 0.18f);

            // V3 Ultra-Detail moonlit airbase materials (reusing theme palette)
            Material sandbagMat = StylizedLevelKit.FlatMat(theme, "Sandbag", new Color(0.36f, 0.35f, 0.32f), 0.06f);
            Material containerSlateMat = StylizedLevelKit.FlatMat(theme, "ContainerSlate", new Color(0.20f, 0.28f, 0.36f), 0.24f, 0.22f);
            Material containerOliveMat = StylizedLevelKit.FlatMat(theme, "ContainerOlive", new Color(0.24f, 0.28f, 0.22f), 0.20f, 0.18f);
            Material containerRustMat = StylizedLevelKit.FlatMat(theme, "ContainerRust", new Color(0.38f, 0.22f, 0.18f), 0.18f, 0.20f);
            Material fuelTankMat = StylizedLevelKit.FlatMat(theme, "FuelTank", new Color(0.46f, 0.49f, 0.54f), 0.34f, 0.42f);
            Material tarpMat = StylizedLevelKit.FlatMat(theme, "CamoTarp", new Color(0.22f, 0.25f, 0.20f), 0.08f);
            Material solarPanelMat = StylizedLevelKit.FlatMat(theme, "SolarPanel", new Color(0.10f, 0.16f, 0.28f), 0.65f, 0.55f);
            Material charredMat = StylizedLevelKit.FlatMat(theme, "CharredMetal", new Color(0.11f, 0.12f, 0.15f), 0.14f, 0.35f);
            Material rockMatA = StylizedLevelKit.FlatMat(theme, "RockMesaA", theme.RockA, 0.08f);
            Material rockMatWarm = StylizedLevelKit.FlatMat(theme, "RockMesaWarm", theme.RockWarm, 0.08f);
            Material rockMatDark = StylizedLevelKit.FlatMat(theme, "RockMesaDark", theme.RockDark, 0.08f);
            Material grassMat = StylizedLevelKit.FlatMat(theme, "NightGrass", theme.DryGrass, 0.05f);
            Material deadWoodMat = StylizedLevelKit.FlatMat(theme, "NightDeadWood", theme.DeadWood, 0.05f);

            Func<float, float, float> apronY = (x, z) => 0f;

            // 1. Surrounding moonlit faceted desert terrain (84x80x2 = 40,320... wait 84*80*6=40320 < 65535)
            StylizedLevelKit.BuildFacetedTerrain(root.transform, theme, -105f, -72f, 84, 80, 2.5f, GroundHeight);

            // 2. Unified flat concrete compound apron (courtyard z:-20..12 + hangar floor z:12..38)
            // Keep top flush at y=0.0f so NavMeshSurface & player spawn/guards sit cleanly at y=0!
            GameObject apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            apron.name = "Compound_ConcreteApron";
            apron.transform.SetParent(root.transform, false);
            apron.transform.position = new Vector3(0f, -0.15f, 10f);
            apron.transform.localScale = new Vector3(46f, 0.30f, 62f);
            apron.GetComponent<Renderer>().sharedMaterial = floorMat;

            // Painted courtyard entry guide lane leading directly into hangar doorway (lifted cleanly above apron y=0)
            StylizedLevelKit.DecorativeBox(root.transform, "LaneStripe_W", new Vector3(-4.8f, 0.025f, 0f), Quaternion.identity, new Vector3(0.22f, 0.02f, 26f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "LaneStripe_E", new Vector3(4.8f, 0.025f, 0f), Quaternion.identity, new Vector3(0.22f, 0.02f, 26f), amberMat);
            // Interior hangar bay safety rectangle around HangarCaptureZone (0, 0, 25)
            StylizedLevelKit.DecorativeBox(root.transform, "BayTrim_W", new Vector3(-10.2f, 0.025f, 25f), Quaternion.identity, new Vector3(0.24f, 0.02f, 24f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "BayTrim_E", new Vector3(10.2f, 0.025f, 25f), Quaternion.identity, new Vector3(0.24f, 0.02f, 24f), amberMat);
            StylizedLevelKit.DecorativeBox(root.transform, "BayTrim_N", new Vector3(0f, 0.025f, 36.8f), Quaternion.identity, new Vector3(20.6f, 0.02f, 0.24f), amberMat);

            // 3. Architectural Stylized Low-Poly Hangar (x:-12..12, z:12..38, height:7.5m, wide 10m x 5.2m doorway!)
            GameObject hangar = new GameObject("Stylized_MilitaryHangar");
            hangar.transform.SetParent(root.transform, false);

            // Side, back & front split walls (exact 10m x 5.2m front doorway + 3.4m x 3.2m West/East breach doorways!)
            // Side walls centered at z=24 with totalLength=24.8 span z:11.6..36.4, plus 2.0m rear seal z:36.4..38.4.
            StylizedLevelKit.BuildWallWithDoorway(hangar.transform, "HangarWall_Left",
                new Vector3(-12f, 0f, 24f), 90f, 24.8f, 7.5f, 0.8f, 3.4f, 3.2f,
                hangarWallMat, steelMat, amberMat);
            SolidBox(hangar.transform, "HangarWall_Left_BackExt", new Vector3(-12f, 3.75f, 37.4f), new Vector3(0.8f, 7.5f, 2.0f), hangarWallMat);
            StylizedLevelKit.DecorativeBox(hangar.transform, "HangarWall_Left_BackCap", new Vector3(-12f, 7.56f, 37.4f), Quaternion.identity, new Vector3(0.90f, 0.12f, 2.08f), steelMat);

            StylizedLevelKit.BuildWallWithDoorway(hangar.transform, "HangarWall_Right",
                new Vector3(12f, 0f, 24f), -90f, 24.8f, 7.5f, 0.8f, 3.4f, 3.2f,
                hangarWallMat, steelMat, amberMat);
            SolidBox(hangar.transform, "HangarWall_Right_BackExt", new Vector3(12f, 3.75f, 37.4f), new Vector3(0.8f, 7.5f, 2.0f), hangarWallMat);
            StylizedLevelKit.DecorativeBox(hangar.transform, "HangarWall_Right_BackCap", new Vector3(12f, 7.56f, 37.4f), Quaternion.identity, new Vector3(0.90f, 0.12f, 2.08f), steelMat);

            // Subtle floor threshold & cool exterior framing markers for the flanking West/East breach doorways
            StylizedLevelKit.DecorativeBox(hangar.transform, "BreachLane_W", new Vector3(-12.0f, 0.025f, 24f), Quaternion.identity, new Vector3(6.2f, 0.02f, 0.20f), amberMat);
            StylizedLevelKit.DecorativeBox(hangar.transform, "BreachLane_E", new Vector3(12.0f, 0.025f, 24f), Quaternion.identity, new Vector3(6.2f, 0.02f, 0.20f), amberMat);
            StylizedLevelKit.DecorativeBox(hangar.transform, "BreachFlood_W", new Vector3(-12.52f, 3.75f, 24f), Quaternion.identity, new Vector3(0.16f, 0.14f, 2.4f), coolBulbMat);
            StylizedLevelKit.DecorativeBox(hangar.transform, "BreachFlood_E", new Vector3(12.52f, 3.75f, 24f), Quaternion.identity, new Vector3(0.16f, 0.14f, 2.4f), coolBulbMat);

            SolidBox(hangar.transform, "HangarWall_Back", new Vector3(0f, 3.75f, 38f), new Vector3(24.8f, 7.5f, 0.8f), hangarWallMat);
            SolidBox(hangar.transform, "HangarFront_Left", new Vector3(-8.5f, 3.75f, 12f), new Vector3(7.0f, 7.5f, 0.8f), hangarWallMat);
            SolidBox(hangar.transform, "HangarFront_Right", new Vector3(8.5f, 3.75f, 12f), new Vector3(7.0f, 7.5f, 0.8f), hangarWallMat);
            SolidBox(hangar.transform, "HangarFront_DoorHeader", new Vector3(0f, 6.35f, 12f), new Vector3(10.2f, 2.3f, 0.9f), hangarWallMat);
            SolidBox(hangar.transform, "HangarRoof", new Vector3(0f, 7.75f, 25f), new Vector3(25.8f, 0.55f, 27.6f), hangarRoofMat);
            // Rooftop HVAC vents for clean low-poly industrial silhouette
            StylizedLevelKit.DecorativeBox(hangar.transform, "RoofVent_A", new Vector3(-5.8f, 8.38f, 21.5f), Quaternion.identity, new Vector3(2.8f, 0.72f, 2.2f), trimMat);
            StylizedLevelKit.DecorativeBox(hangar.transform, "RoofVent_B", new Vector3(5.8f, 8.38f, 29.0f), Quaternion.identity, new Vector3(3.2f, 0.72f, 2.4f), trimMat);

            // Architectural pilasters (skipping breach doorway zone z:21.2..26.8), roof beams & hazard doorway lintel
            for (float z = 14f; z <= 36f; z += 5.5f)
            {
                if (Mathf.Abs(z - 24f) > 2.8f)
                {
                    StylizedLevelKit.DecorativeBox(hangar.transform, $"Pilaster_L_{z}", new Vector3(-12.5f, 3.75f, z), Quaternion.identity, new Vector3(0.55f, 7.5f, 0.7f), trimMat);
                    StylizedLevelKit.DecorativeBox(hangar.transform, $"Pilaster_R_{z}", new Vector3(12.5f, 3.75f, z), Quaternion.identity, new Vector3(0.55f, 7.5f, 0.7f), trimMat);
                }
                StylizedLevelKit.DecorativeBox(hangar.transform, $"RoofBeam_{z}", new Vector3(0f, 7.15f, z), Quaternion.identity, new Vector3(23.6f, 0.45f, 0.45f), steelMat);
            }

            // Elevated interior industrial catwalk / observation gantry (high at y=5.15m+, collider-free, unobstructed sightlines!)
            BuildInteriorCatwalk(hangar.transform, steelMat, trimMat, amberMat);
            // Doorway steel jambs & bold amber-red hazard lintel
            StylizedLevelKit.DecorativeBox(hangar.transform, "DoorJamb_L", new Vector3(-5.05f, 2.6f, 11.9f), Quaternion.identity, new Vector3(0.32f, 5.2f, 1.0f), steelMat);
            StylizedLevelKit.DecorativeBox(hangar.transform, "DoorJamb_R", new Vector3(5.05f, 2.6f, 11.9f), Quaternion.identity, new Vector3(0.32f, 5.2f, 1.0f), steelMat);
            StylizedLevelKit.DecorativeBox(hangar.transform, "HazardLintel_Amber", new Vector3(0f, 5.38f, 11.50f), Quaternion.identity, new Vector3(10.6f, 0.36f, 0.16f), amberMat);
            StylizedLevelKit.DecorativeBox(hangar.transform, "HazardLintel_Red", new Vector3(0f, 5.76f, 11.50f), Quaternion.identity, new Vector3(10.6f, 0.22f, 0.16f), redMat);

            // Warm sodium-amber interior ceiling light bars & real point lights (vivid night contrast!)
            float[] lightZs = { 17.5f, 25.0f, 32.5f };
            for (int i = 0; i < lightZs.Length; i++)
            {
                StylizedLevelKit.DecorativeBox(hangar.transform, $"LightFixture_{i}", new Vector3(0f, 7.22f, lightZs[i]), Quaternion.identity, new Vector3(3.4f, 0.12f, 0.42f), warmBulbMat);
                GameObject lGo = new GameObject($"HangarSodiumLight_{i}");
                lGo.transform.SetParent(hangar.transform, false);
                lGo.transform.position = new Vector3(0f, 6.45f, lightZs[i]);
                Light l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.70f, 0.34f);
                l.intensity = 30f;
                l.range = 26f;
                l.shadows = LightShadows.None;
            }
            // Subtle cool exterior doorway flood light
            StylizedLevelKit.DecorativeBox(hangar.transform, "DoorFlood_Bar", new Vector3(0f, 6.9f, 11.42f), Quaternion.identity, new Vector3(4.2f, 0.18f, 0.22f), coolBulbMat);

            // Interior cover crates, breach sandbags & flank CQB stepped parapets
            // (completely clear of (0,0,-11)->(0,0,32) lane, HangarCaptureZone center & z:22.3..25.7 side breaches!)
            StylizedLevelKit.PlaceGroundedProp(hangar.transform, "IntCrate_SW", StylizedLevelKit.Box003, -9.2f, 16.0f, 8f, apronY, true);
            StylizedLevelKit.PlaceGroundedProp(hangar.transform, "IntCrate_SE", StylizedLevelKit.Box005, 9.2f, 16.2f, -12f, apronY, true);
            StylizedLevelKit.BuildSandbagEmplacement(hangar.transform, "IntSandbag_W", -9.2f, 19.2f, 85f, 2.4f, true, apronY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(hangar.transform, "IntSandbag_E", 9.2f, 19.2f, -85f, 2.4f, true, apronY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.PlaceGroundedProp(hangar.transform, "IntBarrel_W", StylizedLevelKit.Barrel005, -10.2f, 32.0f, 20f, apronY, true);
            StylizedLevelKit.PlaceGroundedProp(hangar.transform, "IntBarrel_E", StylizedLevelKit.Barrel005, 10.2f, 32.0f, -18f, apronY, true);
            StylizedLevelKit.BuildTacticalStepParapet(hangar.transform, "IntFlankCover_NW", -9.1f, 28.2f, 18f, 2.8f, 1.00f, 1.35f, apronY, coverMat, trimMat, steelMat);
            StylizedLevelKit.BuildTacticalStepParapet(hangar.transform, "IntFlankCover_NE", 9.1f, 28.2f, -18f, 2.8f, 1.00f, 1.35f, apronY, coverMat, trimMat, steelMat);
            StylizedLevelKit.BuildSupplyDepotCluster(hangar.transform, "IntSupply_NW", -9.0f, 34.8f, 14f, apronY, woodMat, hummerMat, steelMat, redMat);
            // Low stylized parked vehicle prop tucked deep in NE back corner (clear of guard_08 & central lane!)
            BuildStylizedParkedVehicle(hangar.transform, new Vector3(8.8f, 0f, 35.8f), -90f, hummerMat, steelMat, amberMat);

            // 4. Courtyard left & right stealth cover lanes + V3 breach sandbags (clear of Player (-4.2,-13.2), center lane & ReinforcementEntrance_A/B!)
            StylizedLevelKit.BuildConcreteWall(root.transform, "CourtCover_EntryW", -8.0f, -7.8f, new Vector3(3.6f, 1.10f, 0.72f), 14f, apronY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "CourtCover_EntryE", 6.5f, -7.2f, new Vector3(3.8f, 1.15f, 0.72f), -14f, apronY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "CourtCover_MidW", -10.8f, 0.5f, new Vector3(4.0f, 1.35f, 0.76f), 6f, apronY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.BuildConcreteWall(root.transform, "CourtCover_MidE", 10.8f, 1.0f, new Vector3(4.0f, 1.35f, 0.76f), -6f, apronY, coverMat, trimMat, steelMat, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "CourtCrate_W", StylizedLevelKit.Box003, -14.2f, -3.5f, 22f, apronY, true);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "CourtTires_E", StylizedLevelKit.Tires001, 14.5f, -2.5f, -15f, apronY, false);

            // V3 sandbag breach emplacements flanking entry & hangar doorway (well clear of x:-5..+5 raid lane & ±3.5,10.2 reinforcement spawns!)
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_EntryW", -10.8f, -9.2f, 18f, 3.0f, true, apronY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_EntryE", 10.8f, -8.8f, -18f, 3.0f, true, apronY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_DoorBreach_W", -9.5f, 7.6f, -22f, 3.2f, true, apronY, sandbagMat, woodMat, steelMat);
            StylizedLevelKit.BuildSandbagEmplacement(root.transform, "Sandbag_DoorBreach_E", 9.5f, 7.6f, 22f, 3.2f, true, apronY, sandbagMat, woodMat, steelMat);

            // V3 Entry gate guard post (east of center raid lane, clear of player spawn, lanterns & danger signs)
            StylizedLevelKit.BuildRoadsideGuardPost(root.transform, "EntryGate_GuardPost", 8.8f, -16.0f, -10f, apronY, trimMat, hangarWallMat, steelMat, amberMat, warmBulbMat);

            // V3 Concrete T-wall perimeter fortification framing the playable bounds (wide south entry gate x:-7.75..+7.75!)
            GameObject perimeter = new GameObject("V3_Perimeter_TWalls");
            perimeter.transform.SetParent(root.transform, false);
            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_South_W1", -18.5f, -20.2f, 0f, 9.0f, 3.0f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_South_W2", -10.5f, -20.2f, 0f, 5.5f, 2.8f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_South_E1", 10.5f, -20.2f, 0f, 5.5f, 2.8f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_South_E2", 18.5f, -20.2f, 0f, 9.0f, 3.0f, GroundHeight, coverMat, trimMat, amberMat, true);

            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_West_S", -23.5f, -14.5f, 90f, 11.0f, 3.1f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_West_M", -23.5f, 4.5f, 90f, 13.0f, 3.1f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_West_N", -23.5f, 31.5f, 90f, 14.0f, 3.2f, GroundHeight, coverMat, trimMat, amberMat, true);

            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_East_S", 23.5f, -14.5f, -90f, 11.0f, 3.1f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_East_M", 23.5f, 4.5f, -90f, 13.0f, 3.1f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_East_N", 23.5f, 31.5f, -90f, 14.0f, 3.2f, GroundHeight, coverMat, trimMat, amberMat, true);

            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_North_W", -15.5f, 42.0f, 180f, 14.0f, 3.4f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_North_C", 0.0f, 42.0f, 180f, 17.0f, 3.6f, GroundHeight, coverMat, trimMat, amberMat, true);
            StylizedLevelKit.BuildConcreteTWallSegment(perimeter.transform, "TWall_North_E", 15.5f, 42.0f, 180f, 14.0f, 3.4f, GroundHeight, coverMat, trimMat, amberMat, true);

            // V3 CQB shipping container alleys, motor bay canopies & supply depot clusters
            // (shifted clear of z:21..27 so West (-12,0,24) and East (+12,0,24) side breach corridors are wide open!)
            GameObject logistics = new GameObject("V3_Airbase_Logistics");
            logistics.transform.SetParent(root.transform, false);
            StylizedLevelKit.BuildShippingContainer(logistics.transform, "Container_West_S", -18.2f, 4.2f, 90f, containerSlateMat, steelMat, apronY, true);
            StylizedLevelKit.BuildShippingContainer(logistics.transform, "Container_East_S", 18.2f, 4.2f, -90f, containerOliveMat, steelMat, apronY, true);
            StylizedLevelKit.BuildShippingContainer(logistics.transform, "Container_West_N", -19.0f, 30.2f, 90f, containerOliveMat, steelMat, apronY, true);
            StylizedLevelKit.BuildShippingContainer(logistics.transform, "Container_West_NN", -19.0f, 37.2f, 90f, containerRustMat, steelMat, apronY, true);
            StylizedLevelKit.BuildShippingContainer(logistics.transform, "Container_East_N", 19.0f, 30.2f, -90f, containerSlateMat, steelMat, apronY, true);
            StylizedLevelKit.BuildShippingContainer(logistics.transform, "Container_East_NN", 19.0f, 37.2f, -90f, containerRustMat, steelMat, apronY, true);
            StylizedLevelKit.BuildShippingContainer(logistics.transform, "Container_North_W", -20.0f, 46.5f, 12f, containerSlateMat, steelMat, GroundHeight, true);
            StylizedLevelKit.BuildShippingContainer(logistics.transform, "Container_North_E", 20.0f, 46.5f, -12f, containerOliveMat, steelMat, GroundHeight, true);

            StylizedLevelKit.BuildCamoCanopyShelter(logistics.transform, "MotorBay_West", -17.6f, 14.5f, 90f, 5.8f, 4.4f, apronY, steelMat, tarpMat, woodMat);
            StylizedLevelKit.BuildCamoCanopyShelter(logistics.transform, "MotorBay_East", 17.6f, 14.5f, -90f, 6.2f, 4.6f, apronY, steelMat, tarpMat, woodMat);

            StylizedLevelKit.BuildSupplyDepotCluster(logistics.transform, "SupplyDepot_SW", -16.2f, -13.5f, 22f, apronY, woodMat, hummerMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(logistics.transform, "SupplyDepot_SE", 16.5f, -13.2f, -28f, apronY, woodMat, hummerMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(logistics.transform, "SupplyDepot_AlleyW", -15.2f, 30.8f, 10f, apronY, woodMat, hummerMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(logistics.transform, "SupplyDepot_AlleyE", 15.2f, 30.8f, -15f, apronY, woodMat, hummerMat, steelMat, redMat);
            StylizedLevelKit.BuildSupplyDepotCluster(logistics.transform, "SupplyDepot_NorthBack", 0.0f, 46.8f, 0f, GroundHeight, woodMat, hummerMat, steelMat, redMat);

            // V3 Flanking barracks/armory wings, night fuel farms, radar & solar relay beacons (all outside perimeter bounds, facing apron!)
            GameObject wings = new GameObject("V3_Airbase_Wings");
            wings.transform.SetParent(root.transform, false);
            StylizedLevelKit.BuildFortifiedOutpostBlock(wings.transform, "BarracksWing_West", -29.8f, -5.0f, -90f, new Vector3(9.5f, 4.4f, 5.8f), GroundHeight, hangarWallMat, trimMat, steelMat, warmBulbMat);
            StylizedLevelKit.BuildFortifiedOutpostBlock(wings.transform, "ArmoryWing_East", 29.8f, -5.0f, 90f, new Vector3(9.5f, 4.4f, 5.8f), GroundHeight, hangarWallMat, trimMat, steelMat, warmBulbMat);
            StylizedLevelKit.BuildFortifiedOutpostBlock(wings.transform, "HangarAnnex_West", -29.8f, 30.0f, -90f, new Vector3(8.5f, 4.8f, 5.6f), GroundHeight, hangarWallMat, trimMat, steelMat, warmBulbMat);
            StylizedLevelKit.BuildFortifiedOutpostBlock(wings.transform, "HangarAnnex_East", 29.8f, 30.0f, 90f, new Vector3(8.5f, 4.8f, 5.6f), GroundHeight, hangarWallMat, trimMat, steelMat, warmBulbMat);

            StylizedLevelKit.BuildFuelTankBattery(wings.transform, "FuelFarm_West", -31.8f, 17.5f, 90f, 3, GroundHeight, trimMat, steelMat, fuelTankMat, redMat);
            StylizedLevelKit.BuildFuelTankBattery(wings.transform, "FuelFarm_East", 31.8f, 14.5f, -90f, 3, GroundHeight, trimMat, steelMat, fuelTankMat, redMat);

            StylizedLevelKit.BuildRadarCommsArray(wings.transform, "RadarArray_NW", -10.5f, 48.5f, 165f, GroundHeight, trimMat, steelMat, amberMat, beaconRedMat);
            StylizedLevelKit.BuildRadarCommsArray(wings.transform, "RadarArray_NE", 30.5f, 39.0f, -135f, GroundHeight, trimMat, steelMat, amberMat, beaconRedMat);
            StylizedLevelKit.BuildSolarRelayTower(wings.transform, "SolarRelay_SW", -28.5f, -14.5f, -55f, GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconRedMat);
            StylizedLevelKit.BuildSolarRelayTower(wings.transform, "SolarRelay_SE", 28.5f, -14.5f, 55f, GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconRedMat);
            StylizedLevelKit.BuildSolarRelayTower(wings.transform, "SolarRelay_N", 11.5f, 48.0f, 180f, GroundHeight, trimMat, steelMat, solarPanelMat, amberMat, beaconRedMat);

            // 5. Perimeter compound tents, radio & twin searchlight watchtowers with active sentries
            // (WatchtowerSentry is IDamageable, not EnemySoldierAI, so the 8-guard roster & TotalTargets=1 stay intact!)
            StylizedLevelKit.BuildPropFoundation(root.transform, "TentW_Pad", -19f, -6f, 90f, 7.6f, 5.6f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Base_TentW", StylizedLevelKit.Tent002, -19f, -6f, 90f, GroundHeight, true, 1f, -0.04f);

            StylizedLevelKit.BuildPropFoundation(root.transform, "Radio_Pad", 19f, -6f, -90f, 4.8f, 7.8f, GroundHeight, trimMat);
            StylizedLevelKit.PlaceGroundedProp(root.transform, "Base_Radio", StylizedLevelKit.Radiostation001, 19f, -6f, -90f, GroundHeight, true, 1f, -0.04f);

            GameObject towerW = StylizedLevelKit.BuildWatchtower(root.transform, theme, "Tower_West", "A",
                -24f, 18f, 128f, GroundHeight,
                addSearchlight: true, range: 52f, spotAngle: 26f, intensity: 110f,
                traverseSpeed: 0.34f, endDwell: 0.75f, startPhase: 0.08f,
                scanXZ: new[] { new Vector2(-10f, -2f), new Vector2(4f, 8f) },
                addSentry: true, sentryLocalFace: Vector3.forward);
            ConfigureWatchtowerSentry(towerW, 65f, 62f, 6.0f, 0.9f, 2.2f, 2, 4.5f, true);

            GameObject towerE = StylizedLevelKit.BuildWatchtower(root.transform, theme, "Tower_East", "B",
                24f, 18f, 232f, GroundHeight,
                addSearchlight: true, range: 52f, spotAngle: 26f, intensity: 110f,
                traverseSpeed: 0.38f, endDwell: 0.75f, startPhase: 0.52f,
                scanXZ: new[] { new Vector2(10f, -2f), new Vector2(-4f, 8f) },
                addSentry: true, sentryLocalFace: Vector3.forward);
            ConfigureWatchtowerSentry(towerE, 65f, 62f, 6.0f, 0.9f, 2.2f, 2, 4.5f, true);

            // Unbroken utility powerline feeding hangar and both watchtowers
            Vector2[] poles = {
                new Vector2(-34f, 6f), new Vector2(-24f, 6f), new Vector2(24f, 6f), new Vector2(34f, 6f)
            };
            StylizedLevelKit.BuildContinuousUtilityLine(root.transform, "PowerPole_W", new[] { poles[0], poles[1] }, GroundHeight,
                woodMat, steelMat, out Vector3[] lw, out Vector3[] rw);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_TowerW", rw[1],
                new Vector3(-24f, 9.6f, 18f), 0.7f, steelMat);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_HangarW", lw[1],
                new Vector3(-12f, 6.8f, 12.2f), 0.6f, steelMat);

            StylizedLevelKit.BuildContinuousUtilityLine(root.transform, "PowerPole_E", new[] { poles[2], poles[3] }, GroundHeight,
                woodMat, steelMat, out Vector3[] le, out Vector3[] re);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_TowerE", le[0],
                new Vector3(24f, 9.6f, 18f), 0.7f, steelMat);
            StylizedLevelKit.BuildSaggingCable(root.transform, "Feeder_HangarE", re[0],
                new Vector3(12f, 6.8f, 12.2f), 0.6f, steelMat);

            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_W", -13.5f, -15f, 18f, GroundHeight, steelMat, amberMat, redMat);
            StylizedLevelKit.BuildDangerSignboard(root.transform, "DangerSign_E", 13.5f, -15f, -18f, GroundHeight, steelMat, amberMat, redMat);

            // 6. Moonlit outer mesas, battle scars, canyon rock ribs/scree & dead pines outside the compound
            GameObject terrainDress = new GameObject("V3_Moonlit_Exterior");
            terrainDress.transform.SetParent(root.transform, false);

            var mesas = new (int v, float x, float z, float yaw, Vector3 s, float sink, Material m)[]
            {
                (1, -42f, 64f, 18f, new Vector3(2.0f, 1.9f, 1.7f), 2.8f, rockMatDark),
                (3, -18f, 72f, -12f, new Vector3(2.2f, 2.1f, 1.8f), 2.8f, rockMatA),
                (5, 0f, 78f, 6f, new Vector3(2.5f, 2.3f, 2.0f), 3.0f, rockMatDark),
                (2, 18f, 72f, 24f, new Vector3(2.2f, 2.0f, 1.8f), 2.8f, rockMatA),
                (4, 42f, 64f, -22f, new Vector3(2.0f, 1.85f, 1.7f), 2.8f, rockMatDark),
                (6, -52f, 34f, 78f, new Vector3(1.9f, 1.8f, 1.6f), 2.6f, rockMatWarm),
                (2, -50f, 8f, 96f, new Vector3(1.8f, 1.7f, 1.6f), 2.6f, rockMatA),
                (7, -48f, -18f, 112f, new Vector3(1.7f, 1.55f, 1.5f), 2.5f, rockMatDark),
                (4, 52f, 34f, -76f, new Vector3(1.9f, 1.8f, 1.6f), 2.6f, rockMatWarm),
                (5, 50f, 8f, -92f, new Vector3(1.8f, 1.7f, 1.6f), 2.6f, rockMatA),
                (1, 48f, -18f, -110f, new Vector3(1.7f, 1.55f, 1.5f), 2.5f, rockMatDark),
                (3, -38f, -42f, 145f, new Vector3(1.9f, 1.65f, 1.6f), 2.6f, rockMatDark),
                (6, 0f, -48f, 180f, new Vector3(2.2f, 1.75f, 1.7f), 2.6f, rockMatA),
                (7, 38f, -42f, -145f, new Vector3(1.9f, 1.65f, 1.6f), 2.6f, rockMatDark)
            };
            for (int i = 0; i < mesas.Length; i++)
                StylizedLevelKit.PlaceStylizedCliff(terrainDress.transform, $"MoonlitMesa_{i}",
                    mesas[i].v, mesas[i].x, mesas[i].z, mesas[i].yaw, mesas[i].s, mesas[i].sink, GroundHeight, mesas[i].m, false);

            StylizedLevelKit.BuildDestroyedTankHulk(terrainDress.transform, "WreckedTank_NW", -34.5f, 46.0f, 132f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.BuildDestroyedTankHulk(terrainDress.transform, "WreckedTank_SE", 34.5f, -24.0f, -52f, GroundHeight, charredMat, steelMat);

            StylizedLevelKit.PlaceBurnedVehicleWreck(terrainDress.transform, "BurnedCar_SW", 1, -31.0f, -25.5f, 38f, 5f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(terrainDress.transform, "BurnedCar_NE", 2, 33.0f, 48.0f, -145f, -6f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(terrainDress.transform, "BurnedCar_E", 3, 41.0f, 2.0f, 82f, 4f, GroundHeight, charredMat, steelMat);
            StylizedLevelKit.PlaceBurnedVehicleWreck(terrainDress.transform, "BurnedCar_W", 1, -41.0f, 2.0f, -76f, -5f, GroundHeight, charredMat, steelMat);

            Vector2[] rockRibSpots =
            {
                new Vector2(-38f, -18f), new Vector2(-42f, -6f), new Vector2(-43f, 10f), new Vector2(-40f, 24f),
                new Vector2(-41f, 40f), new Vector2(-30f, 52f), new Vector2(-18f, 56f), new Vector2(-6f, 54f),
                new Vector2(6f, 54f), new Vector2(18f, 56f), new Vector2(30f, 52f), new Vector2(41f, 40f),
                new Vector2(40f, 24f), new Vector2(43f, 10f), new Vector2(42f, -6f), new Vector2(38f, -18f),
                new Vector2(-30f, -32f), new Vector2(-16f, -30f), new Vector2(0f, -34f), new Vector2(16f, -30f),
                new Vector2(30f, -32f), new Vector2(-24f, 48f), new Vector2(24f, 48f), new Vector2(-37f, 32f),
                new Vector2(37f, 32f), new Vector2(-36f, -2f), new Vector2(36f, -2f), new Vector2(-26f, -24f),
                new Vector2(26f, -24f), new Vector2(-12f, -26f), new Vector2(12f, -26f), new Vector2(-46f, 20f),
                new Vector2(46f, 20f), new Vector2(-36f, 58f), new Vector2(36f, 58f), new Vector2(0f, 62f)
            };
            StylizedLevelKit.BuildCanyonRockRibsAndScree(terrainDress.transform, "NightRockRibs",
                rockRibSpots, 808, GroundHeight, new[] { rockMatA, rockMatWarm, rockMatDark }, grassMat, deadWoodMat);

            Vector2[] deadPines = {
                new Vector2(-39f, -12f), new Vector2(39f, -12f), new Vector2(-40f, 36f),
                new Vector2(40f, 36f), new Vector2(-18f, -28f), new Vector2(18f, -28f),
                new Vector2(-38f, 12f), new Vector2(38f, 12f)
            };
            for (int i = 0; i < deadPines.Length; i++)
                StylizedLevelKit.PlaceDeadPine(terrainDress.transform, theme, $"DeadPine_{i}",
                    deadPines[i].x, deadPines[i].y, i * 61f, 0.9f + (i % 3) * 0.12f, GroundHeight);

            // 7. Dramatic warm tactical spotlight masts & courtyard lanterns illuminating raid routes against cool moonlight
            GameObject lanterns = new GameObject("Camp_Lanterns");
            lanterns.transform.SetParent(root.transform, false);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_EntryW", -10.5f, -12.5f, 2.6f, 18f, 6.0f, new Color(1f, 0.72f, 0.36f), apronY, steelMat, warmBulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_EntryE", 10.5f, -12.5f, 2.6f, 18f, 6.0f, new Color(1f, 0.72f, 0.36f), apronY, steelMat, warmBulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_DoorW", -7.2f, 10.2f, 2.6f, 18f, 6.0f, new Color(1f, 0.72f, 0.36f), apronY, steelMat, warmBulbMat);
            StylizedLevelKit.AddCampLantern(lanterns.transform, theme, "Lantern_DoorE", 7.2f, 10.2f, 2.6f, 18f, 6.0f, new Color(1f, 0.72f, 0.36f), apronY, steelMat, warmBulbMat);

            GameObject spotlights = new GameObject("V3_SpotlightMasts");
            spotlights.transform.SetParent(root.transform, false);
            StylizedLevelKit.BuildTacticalSpotlightMast(spotlights.transform, "SpotMast_GateW", -12.2f, -16.8f, 162f, 6.8f, apronY, trimMat, steelMat, warmBulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(spotlights.transform, "SpotMast_GateE", 12.2f, -16.8f, -162f, 6.8f, apronY, trimMat, steelMat, warmBulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(spotlights.transform, "SpotMast_ApronW", -14.0f, 3.2f, 135f, 7.4f, apronY, trimMat, steelMat, warmBulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(spotlights.transform, "SpotMast_ApronE", 14.0f, 3.2f, -135f, 7.4f, apronY, trimMat, steelMat, warmBulbMat, true);
            StylizedLevelKit.BuildTacticalSpotlightMast(spotlights.transform, "SpotMast_AlleyW", -20.8f, 27.5f, 120f, 6.6f, apronY, trimMat, steelMat, warmBulbMat, false);
            StylizedLevelKit.BuildTacticalSpotlightMast(spotlights.transform, "SpotMast_AlleyE", 20.8f, 27.5f, -120f, 6.6f, apronY, trimMat, steelMat, warmBulbMat, false);

            // 8. Moonlit horizon ridges, 3D clouds, ambience, lighting & Layer 2 perimeter bounds
            Vector2 horizonCenter = new Vector2(0f, 16f);
            StylizedLevelKit.BuildHorizonMountains(root.transform, theme, horizonCenter, 130f, 185f, 250f, 0.96f);
            StylizedLevelKit.BuildStylizedSkyClouds(root.transform, theme, horizonCenter, 12, 125f, 78f, 0.96f);
            StylizedLevelKit.BuildAmbience(root.transform, theme, 0.14f);
            StylizedLevelKit.ConfigureLightingAndSkybox(root.transform, theme);
            StylizedLevelKit.BuildPerimeterBounds(root.transform, -22.5f, 22.5f, -19.5f, 40f, 18f);

            // 9. Keep Player cleanly grounded at (-4.20, 0.08, -13.20) with balanced maxHealth=140
            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            if (player)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                player.transform.SetPositionAndRotation(new Vector3(-4.20f, 0.08f, -13.20f), Quaternion.identity);
                if (cc) cc.enabled = true;
                EditorUtility.SetDirty(player.transform);

                HealthComponent playerHealth = player.GetComponent<HealthComponent>();
                if (playerHealth)
                {
                    SerializedObject phSo = new SerializedObject(playerHealth);
                    SerializedProperty maxHpProp = phSo.FindProperty("maxHealth");
                    if (maxHpProp != null)
                    {
                        maxHpProp.floatValue = 140f;
                        phSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(playerHealth);
                    }
                }
            }

            // 10. Unified indoor/outdoor NavMeshSurface_L08 (PhysicsColliders) baked AFTER hangar + terrain + cover!
            GameObject nmsGo = new GameObject("NavMeshSurface_L08");
            nmsGo.transform.SetParent(root.transform, false);
            NavMeshSurface nms = nmsGo.AddComponent<NavMeshSurface>();
            nms.collectObjects = CollectObjects.All;
            nms.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nms.BuildNavMesh();

            EnemySoldierAI[] soldiers = UnityEngine.Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (EnemySoldierAI s in soldiers)
            {
                if (NavMesh.SamplePosition(s.transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                {
                    s.transform.position = hit.position;
                    EditorUtility.SetDirty(s.transform);
                }
                Debug.Log($"[Level08Rebuild] Soldier {s.name} pos={s.transform.position}");
            }

            NavMeshPath testPath = new NavMeshPath();
            bool ok = NavMesh.CalculatePath(new Vector3(0f, 0f, -11f), new Vector3(0f, 0f, 32f), NavMesh.AllAreas, testPath);
            Debug.Log($"[Level08Rebuild] NavMesh path center (0,0,-11)->(0,0,32): found={ok} status={testPath.status}");

            NavMeshPath westPath = new NavMeshPath();
            bool westOk = NavMesh.CalculatePath(new Vector3(-16f, 0f, 24f), new Vector3(0f, 0f, 24f), NavMesh.AllAreas, westPath);
            Debug.Log($"[Level08Rebuild] NavMesh path West breach (-16,0,24)->(0,0,24): found={westOk} status={westPath.status}");

            NavMeshPath eastPath = new NavMeshPath();
            bool eastOk = NavMesh.CalculatePath(new Vector3(16f, 0f, 24f), new Vector3(0f, 0f, 24f), NavMesh.AllAreas, eastPath);
            Debug.Log($"[Level08Rebuild] NavMesh path East breach (16,0,24)->(0,0,24): found={eastOk} status={eastPath.status}");

            GameObject entA = GameObject.Find("ReinforcementEntrance_A");
            GameObject entB = GameObject.Find("ReinforcementEntrance_B");
            if (entA) Debug.Log($"[Level08Rebuild] EntranceA onNavMesh={NavMesh.SamplePosition(entA.transform.position, out _, 1.5f, NavMesh.AllAreas)}");
            if (entB) Debug.Log($"[Level08Rebuild] EntranceB onNavMesh={NavMesh.SamplePosition(entB.transform.position, out _, 1.5f, NavMesh.AllAreas)}");

            // 11. Wire MissionSequenceController + MissionPresentationController + HangarCaptureZone radio clips
            WireMissionFlow(scene, player);

            // 12. Apply safe static batching / occlusion flags across environment hierarchy
            int staticUpdated = StylizedLevelKit.ApplyStaticEnvironmentFlags(root, true);
            Debug.Log($"[Level08Rebuild] ApplyStaticEnvironmentFlags updated={staticUpdated}");

            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void ConfigureWatchtowerSentry(GameObject tower,
            float hp, float range, float dmg, float reaction, float burstCd, int shots, float spread, bool autonomous)
        {
            if (!tower) return;
            WatchtowerSentry sentry = tower.GetComponentInChildren<WatchtowerSentry>(true);
            if (!sentry)
            {
                Debug.LogWarning($"[Level08Rebuild] WatchtowerSentry missing on {tower.name}.");
                return;
            }
            sentry.ConfigureCombat(hp, range, dmg, reaction, burstCd, shots, spread, autonomous);
            EditorUtility.SetDirty(sentry);
        }

        private static void WireMissionFlow(Scene scene, PlayerMotor player)
        {
            HangarCaptureZone raidZone = UnityEngine.Object.FindAnyObjectByType<HangarCaptureZone>(FindObjectsInactive.Include);
            if (!raidZone)
                throw new InvalidOperationException("Scene Level08_HangarRaid is missing HangarCaptureZone.");

            AudioClip observeClip = MissionFlowKit.LoadVoice("level08_observe.wav");
            AudioClip exteriorClip = MissionFlowKit.LoadVoice("level08_exterior.wav");
            AudioClip captureClip = MissionFlowKit.LoadVoice("level08_capture.wav");
            AudioClip counterAttackClip = MissionFlowKit.LoadVoice("level08_counterattack.wav");

            raidZone.ConfigureRaidRadio(exteriorClip, captureClip, counterAttackClip);
            SerializedObject rzSo = new SerializedObject(raidZone);
            SerializedProperty threePhaseProp = rzSo.FindProperty("useThreePhaseRaid");
            if (threePhaseProp != null) threePhaseProp.boolValue = true;
            SerializedProperty extProp = rzSo.FindProperty("exteriorRadioClip");
            if (extProp != null) extProp.objectReferenceValue = exteriorClip;
            SerializedProperty capProp = rzSo.FindProperty("captureRadioClip");
            if (capProp != null) capProp.objectReferenceValue = captureClip;
            SerializedProperty ctrProp = rzSo.FindProperty("counterAttackRadioClip");
            if (ctrProp != null) ctrProp.objectReferenceValue = counterAttackClip;
            rzSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(raidZone);

            var (seq, pres, _) = MissionFlowKit.SetupSequenceAndHud(scene, "MissionFlow_L08", out Transform flowRoot);

            Transform focusDoorway = MissionFlowKit.CreateFocusPoint(
                flowRoot,
                "Focus_HangarDoorway",
                new Vector3(0f, 3.2f, 12f));

            MissionPhase[] phases =
            {
                new MissionPhase
                {
                    objective = "GECE ÜSSÜNÜ VE HANGAR GİRİŞİNİ GÖZLE",
                    kind = MissionPhaseKind.Observe,
                    location = player ? player.transform : null,
                    observationTarget = focusDoorway,
                    autoAdvanceAfterFocus = true,
                    lockUntilRadioEnds = true,
                    cameraFocusSeconds = 2.3f,
                    holdSeconds = 0.25f,
                    radioClip = observeClip,
                    radioSubtitle = "Komuta: Gece üssünü tara. Hangar girişi ve iki gözetleme kulesi aktif.",
                    subtitleSeconds = 5.5f
                },
                new MissionPhase
                {
                    objective = "AŞAMA 1/3: DIŞ AVLUYU TEMİZLE",
                    kind = MissionPhaseKind.ExternalStage,
                    stageSource = raidZone,
                    stageId = 1,
                    radioClip = exteriorClip,
                    radioSubtitle = "Aşama bir. Dış avludaki nöbetçileri temizle ve hangara yol aç.",
                    subtitleSeconds = 5.0f
                },
                new MissionPhase
                {
                    objective = "AŞAMA 2/3: HANGAR KONTROL NOKTASINI ELE GEÇİR",
                    kind = MissionPhaseKind.ExternalStage,
                    stageSource = raidZone,
                    stageId = 2,
                    radioClip = captureClip,
                    radioSubtitle = "Aşama iki. Hangara sız ve kontrol noktasını ele geçir.",
                    subtitleSeconds = 5.0f
                },
                new MissionPhase
                {
                    objective = "AŞAMA 3/3: KARŞI SALDIRIYI PÜSKÜRT",
                    kind = MissionPhaseKind.ExternalStage,
                    stageSource = raidZone,
                    stageId = 3,
                    radioClip = counterAttackClip,
                    radioSubtitle = "Aşama üç. Karşı saldırı dalgaları girişlerden yaklaşıyor. Mevzini koru.",
                    subtitleSeconds = 5.5f
                }
            };

            seq.Configure(phases);
            EditorUtility.SetDirty(seq);
            EditorUtility.SetDirty(pres);
            Debug.Log("[Level08Rebuild] MissionFlow_L08 wired with 4 phases (Observe + 3 ExternalStage) and raid radio clips.");
        }

        private static void BuildInteriorCatwalk(Transform hangar, Material steelMat, Material trimMat, Material amberMat)
        {
            const float deckY = 5.15f;
            const float railTopY = 6.18f;
            const float railMidY = 5.68f;

            GameObject gantry = new GameObject("Interior_CatwalkGantry");
            gantry.transform.SetParent(hangar, false);

            // Rear main observation deck across back wall (z:35.2..37.4, well above head height & sightlines)
            StylizedLevelKit.DecorativeBox(gantry.transform, "RearDeck", new Vector3(0f, deckY, 36.3f), Quaternion.identity, new Vector3(22.8f, 0.22f, 2.2f), trimMat);
            StylizedLevelKit.DecorativeBox(gantry.transform, "RearBeam_F", new Vector3(0f, deckY - 0.18f, 35.28f), Quaternion.identity, new Vector3(23.0f, 0.24f, 0.20f), steelMat);
            StylizedLevelKit.DecorativeBox(gantry.transform, "RearSafetyEdge", new Vector3(0f, deckY + 0.08f, 35.19f), Quaternion.identity, new Vector3(22.8f, 0.08f, 0.06f), amberMat);
            StylizedLevelKit.DecorativeBox(gantry.transform, "RearRail_Top", new Vector3(0f, railTopY, 35.25f), Quaternion.identity, new Vector3(22.8f, 0.08f, 0.08f), steelMat);
            StylizedLevelKit.DecorativeBox(gantry.transform, "RearRail_Mid", new Vector3(0f, railMidY, 35.25f), Quaternion.identity, new Vector3(22.8f, 0.06f, 0.06f), steelMat);

            for (float x = -11.0f; x <= 11.01f; x += 3.666f)
            {
                StylizedLevelKit.DecorativeBox(gantry.transform, $"RearPost_{x:F1}", new Vector3(x, (deckY + railTopY) * 0.5f, 35.25f), Quaternion.identity, new Vector3(0.08f, railTopY - deckY, 0.08f), steelMat);
                StylizedLevelKit.DecorativeBox(gantry.transform, $"RearBrace_{x:F1}", new Vector3(x, deckY - 0.65f, 36.65f), Quaternion.Euler(-38f, 0f, 0f), new Vector3(0.16f, 0.18f, 2.3f), steelMat);
            }

            // Flanking rear side gallery stubs (z:27.4..35.2 — completely clear of side breach doorways z:22.3..25.7!)
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "W" : "E";
                float deckX = side * 10.65f;
                float innerX = side * 9.80f;
                StylizedLevelKit.DecorativeBox(gantry.transform, $"SideDeck_{tag}", new Vector3(deckX, deckY, 31.3f), Quaternion.identity, new Vector3(1.75f, 0.20f, 7.8f), trimMat);
                StylizedLevelKit.DecorativeBox(gantry.transform, $"SideBeam_{tag}", new Vector3(innerX, deckY - 0.18f, 31.3f), Quaternion.identity, new Vector3(0.18f, 0.22f, 7.8f), steelMat);
                StylizedLevelKit.DecorativeBox(gantry.transform, $"SideEdge_{tag}", new Vector3(innerX - side * 0.06f, deckY + 0.08f, 31.3f), Quaternion.identity, new Vector3(0.06f, 0.08f, 7.8f), amberMat);
                StylizedLevelKit.DecorativeBox(gantry.transform, $"SideRailTop_{tag}", new Vector3(innerX, railTopY, 31.3f), Quaternion.identity, new Vector3(0.08f, 0.08f, 7.8f), steelMat);
                StylizedLevelKit.DecorativeBox(gantry.transform, $"SideRailMid_{tag}", new Vector3(innerX, railMidY, 31.3f), Quaternion.identity, new Vector3(0.06f, 0.06f, 7.8f), steelMat);
                StylizedLevelKit.DecorativeBox(gantry.transform, $"SideEndRailTop_{tag}", new Vector3(deckX, railTopY, 27.45f), Quaternion.identity, new Vector3(1.75f, 0.08f, 0.08f), steelMat);

                for (float z = 27.6f; z <= 35.1f; z += 3.7f)
                {
                    StylizedLevelKit.DecorativeBox(gantry.transform, $"SidePost_{tag}_{z:F1}", new Vector3(innerX, (deckY + railTopY) * 0.5f, z), Quaternion.identity, new Vector3(0.08f, railTopY - deckY, 0.08f), steelMat);
                    StylizedLevelKit.DecorativeBox(gantry.transform, $"SideBrace_{tag}_{z:F1}", new Vector3(side * 10.95f, deckY - 0.55f, z), Quaternion.Euler(0f, 0f, side * 38f), new Vector3(1.85f, 0.16f, 0.16f), steelMat);
                }
            }
        }

        private static GameObject SolidBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject LocalSolidBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject LocalDecoBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void BuildStylizedParkedVehicle(Transform parent, Vector3 pos, float yaw,
            Material bodyMat, Material steelMat, Material amberMat)
        {
            GameObject v = new GameObject("Hangar_ParkedHummerProp");
            v.transform.SetParent(parent, false);
            v.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            LocalSolidBox(v.transform, "Chassis", new Vector3(0f, 0.72f, 0f), new Vector3(2.15f, 0.78f, 4.4f), bodyMat);
            LocalSolidBox(v.transform, "Cab", new Vector3(0f, 1.48f, -0.35f), new Vector3(1.92f, 0.85f, 2.35f), bodyMat);
            LocalDecoBox(v.transform, "Windshield", new Vector3(0f, 1.52f, 0.84f), new Vector3(1.68f, 0.52f, 0.08f), steelMat);
            LocalDecoBox(v.transform, "HeadL", new Vector3(-0.72f, 0.76f, 2.22f), new Vector3(0.32f, 0.16f, 0.08f), amberMat);
            LocalDecoBox(v.transform, "HeadR", new Vector3(0.72f, 0.76f, 2.22f), new Vector3(0.32f, 0.16f, 0.08f), amberMat);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    LocalDecoBox(v.transform, $"Wheel_{sx}_{sz}", new Vector3(sx * 1.05f, 0.42f, sz * 1.45f), new Vector3(0.36f, 0.84f, 0.84f), steelMat);
        }
    }
}
#endif
