using System;
using System.IO;
using System.Text;
using FpsGame.Gameplay;
using FpsGame.Weapons;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using MobileTacticalFPS.VFX;
using MobileTacticalFPS.Weapons;
using TMPro;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using UnityEngine.UI;

namespace MobileTacticalFPS.Editor
{
    public static class Phase2SetupBuilder
    {
        private const string L1ScenePath = "Assets/_Game/Scenes/Level01_MineAmbush.unity";
        private const string L2ScenePath = "Assets/_Game/Scenes/Level02_RpgConvoy.unity";
        private const string SandboxScenePath = "Assets/_Game/Scenes/Phase1_Sandbox.unity";
        private const string PlayerPrefabPath = "Assets/_Game/Prefabs/Player.prefab";

        private const string AkDataPath = "Assets/_Game/Data/WeaponData_AK74.asset";
        private const string PistolDataPath = "Assets/_Game/Data/WeaponData_M1911.asset";
        private const string MineDataPath = "Assets/_Game/Data/WeaponData_Mine.asset";
        private const string CrowbarDataPath = "Assets/_Game/Data/WeaponData_Crowbar.asset";
        private const string RpgDataPath = "Assets/_Game/Data/WeaponData_RPG7.asset";

        private const string L1ConfigPath = "Assets/_Game/Data/LevelConfig_01_MineAmbush.asset";
        private const string L2ConfigPath = "Assets/_Game/Data/LevelConfig_02_RpgConvoy.asset";

        private const string HummerPrefabPath = "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Hummer_003.prefab";
        private const string TankPrefabPath = "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Tank_006.prefab";
        private const string RpgPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/RPG7.prefab";
        private const string AkPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/AK74.prefab";
        private const string BlastSetPrefabPath = "Assets/ThirdParty/PolygonWeaponsSelected/Assets_official/Blast_set_prefab.prefab";
        private const string CrowbarPrefabPath = "Assets/ThirdParty/PolygonWeaponsSelected/Assets_official/crowbar_prefab.prefab";

        [MenuItem("Tools/MobileTacticalFPS/Build Phase 2 Levels (L1 + L2)")]
        public static void BuildAllMenu()
        {
            BuildAllInternal();
            EditorApplication.Exit(0);
        }

        public static void BuildAllHeadless()
        {
            try
            {
                BuildAllInternal();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAllInternal()
        {
            EnsureDirectories();

            // 1. Generate Procedural WAV SFX & AudioManager prefab
            AudioClip rifleClip = GenerateProceduralWav("Assets/_Game/Audio/SFX/sfx_rifle_shot.wav", 0.14f, SfxKind.Rifle);
            AudioClip pistolClip = GenerateProceduralWav("Assets/_Game/Audio/SFX/sfx_pistol_shot.wav", 0.11f, SfxKind.Pistol);
            AudioClip rpgClip = GenerateProceduralWav("Assets/_Game/Audio/SFX/sfx_rpg_launch.wav", 0.45f, SfxKind.RpgLaunch);
            AudioClip explosionClip = GenerateProceduralWav("Assets/_Game/Audio/SFX/sfx_explosion.wav", 0.85f, SfxKind.Explosion);
            AudioClip plantClip = GenerateProceduralWav("Assets/_Game/Audio/SFX/sfx_mine_plant.wav", 0.14f, SfxKind.MinePlant);
            AudioClip beepClip = GenerateProceduralWav("Assets/_Game/Audio/SFX/sfx_mine_beep.wav", 0.10f, SfxKind.MineBeep);

            GameObject audioPrefab = BuildAudioManagerPrefab(rifleClip, pistolClip, rpgClip, explosionClip, plantClip, beepClip);

            // 2. Generate Lightweight Mobile URP Particle VFX prefabs
            Material particleMat = CreateSoftParticleMaterial();
            GameObject muzzleVfx = BuildMuzzleFlashVfxPrefab(particleMat);
            GameObject trailVfx = BuildRocketTrailVfxPrefab(particleMat);
            GameObject explosionVfx = BuildExplosionVfxPrefab(particleMat);
            GameObject wreckSmokeVfx = BuildWreckSmokeVfxPrefab(particleMat);

            // 3. Create / Update WeaponData assets
            WeaponData akData = AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath);
            if (akData) EditorUtility.SetDirty(akData);
            WeaponData pistolData = AssetDatabase.LoadAssetAtPath<WeaponData>(PistolDataPath);
            if (pistolData) EditorUtility.SetDirty(pistolData);
            WeaponData mineData = CreateOrUpdateWeaponData(
                MineDataPath, "mine", "C4 Mayın", WeaponCategory.Explosive, WeaponArchetype.Mine,
                FireMode.SemiAuto, 2f, 135f, 6f, 3, false, 0, 0.5f,
                Vector2.zero, 0.02f, 1f, new Vector3(0f, -0.2f, 0.42f), 70f);

            WeaponData crowbarData = CreateOrUpdateWeaponData(
                CrowbarDataPath, "crowbar", "Levye", WeaponCategory.Melee, WeaponArchetype.Melee,
                FireMode.SemiAuto, 2f, 35f, 2.5f, 1, true, 0, 0.5f,
                Vector2.zero, 0.04f, 4f, new Vector3(0.24f, -0.22f, 0.48f), 70f);

            WeaponData rpgData = CreateOrUpdateWeaponData(
                RpgDataPath, "rpg7", "RPG-7", WeaponCategory.Launcher, WeaponArchetype.RocketLauncher,
                FireMode.SemiAuto, 1f, 120f, 260f, 1, false, 5, 1.9f,
                new Vector2(3.8f, 0.5f), 0.09f, 5f, new Vector3(0.06f, -0.15f, 0.36f), 54f,
                projSpeed: 60f, gravDrop: 1.0f, expRadius: 9.0f, expDamage: 120f, expForce: 12f, expUpward: 11f);

            // 4. Create LevelConfig assets
            LevelConfig l1Config = CreateOrUpdateLevelConfig(
                L1ConfigPath,
                "level_01",
                "Bölüm 1: Mayın Pusu",
                "Level01_MineAmbush",
                "Level02_RpgConvoy",
                LevelCameraPolicy.Toggleable,
                CameraViewMode.FirstPerson,
                new[] { mineData, crowbarData },
                startingMines: 3,
                "Konvoy araçlarını mayınlarla durdur (3/3).",
                failDelay: 2.75f);

            LevelConfig l2Config = CreateOrUpdateLevelConfig(
                L2ConfigPath,
                "level_02",
                "Bölüm 2: RPG Konvoy",
                "Level02_RpgConvoy",
                "",
                LevelCameraPolicy.Toggleable,
                CameraViewMode.FirstPerson,
                new[] { rpgData, akData },
                startingMines: 0,
                "Konvoyu RPG-7 ile imha et (Tank: 2 isabet).",
                failDelay: 2.75f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 5. Upgrade Player.prefab VFX hooks & Phase1_Sandbox Audio/VFX
            UpgradePlayerPrefab();
            UpgradePhase1Sandbox();

            // 6. Build Level01_MineAmbush.unity & Level02_RpgConvoy.unity
            BuildLevel01();
            BuildLevel02();

            // 8. Register all scenes in EditorBuildSettings
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(L1ScenePath, true),
                new EditorBuildSettingsScene(L2ScenePath, true),
                new EditorBuildSettingsScene(SandboxScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            VerifySceneClean(L1ScenePath);
            VerifySceneClean(L2ScenePath);
            VerifySceneClean(SandboxScenePath);
            Debug.Log("[Phase2Setup] Level01_MineAmbush, Level02_RpgConvoy, SFX, VFX, and LevelConfigs built cleanly.");
        }

        private static void BuildLevel01()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(L1ConfigPath);
            GameObject audioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/AudioManager.prefab");
            GameObject muzzleVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab");
            GameObject trailVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_RocketTrail.prefab");
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab");
            GameObject wreckSmokeVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_WreckSmoke.prefab");
            WeaponData mineData = AssetDatabase.LoadAssetAtPath<WeaponData>(MineDataPath);
            WeaponData crowbarData = AssetDatabase.LoadAssetAtPath<WeaponData>(CrowbarDataPath);

            SetupEnvironmentLighting(new Color(0.46f, 0.45f, 0.42f, 1f));
            PrefabUtility.InstantiatePrefab(audioPrefab);

            Material sandMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Sandbox_Cover.mat");
            Material roadMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Convoy_Road.mat", new Color(0.24f, 0.23f, 0.22f, 1f), 0.1f);
            Material groundMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Desert_Ground.mat", new Color(0.62f, 0.54f, 0.40f, 1f), 0.08f);

            GameObject envRoot = new GameObject("Environment");
            CreateBox("Ground", envRoot.transform, new Vector3(0f, -0.5f, 18f), new Vector3(160f, 1f, 140f), groundMat);
            CreateBox("ConvoyRoadStrip", envRoot.transform, new Vector3(0f, 0.01f, 18f), new Vector3(150f, 0.05f, 9f), roadMat);
            CreateBox("AmbushRock_Left", envRoot.transform, new Vector3(-4.5f, 0.8f, 4f), new Vector3(3.2f, 1.6f, 1.4f), sandMat);
            CreateBox("AmbushRock_Right", envRoot.transform, new Vector3(4.5f, 0.8f, 4f), new Vector3(3.2f, 1.6f, 1.4f), sandMat);

            // LowPolyEnvironment & Military_Free props
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_004.prefab", envRoot.transform, new Vector3(-8f, 0f, 12f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_004.prefab", envRoot.transform, new Vector3(8f, 0f, 12f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Buildings/Tower_003.prefab", envRoot.transform, new Vector3(-24f, 0f, 28f), Quaternion.Euler(0f, 20f, 0f));
            InstantiateProp("Assets/ThirdParty/LowPolyEnvironment/Prefabs/Rock 1.prefab", envRoot.transform, new Vector3(-14f, 0f, 25f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/LowPolyEnvironment/Prefabs/Rock 2.prefab", envRoot.transform, new Vector3(18f, 0f, 26f), Quaternion.identity);

            // Spline route passing across z=18 from x=-55 to x=+55
            SplineContainer spline = CreateConvoySpline("ConvoySpline", new[]
            {
                new Vector3(-55f, 0f, 18f),
                new Vector3(-22f, 0f, 17f),
                new Vector3(0f, 0f, 18f),
                new Vector3(24f, 0f, 19f),
                new Vector3(58f, 0f, 18f)
            });

            // 3x Hummer_003 on spline
            GameObject convoyRoot = new GameObject("Convoy");
            SpawnConvoyVehicle("Convoy_Hummer_01", HummerPrefabPath, convoyRoot.transform, spline, 0.22f, 5.2f, 100f, 2500f, 0.65f, 1.0f, 1.0f, "Hummer 1", wreckSmokeVfx);
            SpawnConvoyVehicle("Convoy_Hummer_02", HummerPrefabPath, convoyRoot.transform, spline, 0.11f, 5.2f, 100f, 2500f, 0.65f, 1.0f, 1.0f, "Hummer 2", wreckSmokeVfx);
            SpawnConvoyVehicle("Convoy_Hummer_03", HummerPrefabPath, convoyRoot.transform, spline, 0.00f, 5.2f, 100f, 2500f, 0.65f, 1.0f, 1.0f, "Hummer 3", wreckSmokeVfx);

            // Player with Mine + Crowbar
            GameObject player = InstantiatePlayerForLevel(new Vector3(0f, 0f, -1f), Quaternion.identity, muzzleVfx, trailVfx, explosionVfx);
            ConfigurePlayerLoadout(
                player,
                new[]
                {
                    new SlotSpec("Weapon_Mine", BlastSetPrefabPath, mineData, 1, new Vector3(0.24f, -0.24f, 0.45f), new Vector3(8f, -15f, 0f), Vector3.one * 0.65f, new Vector3(0f, 0.02f, 0.2f)),
                    new SlotSpec("Weapon_Crowbar", CrowbarPrefabPath, crowbarData, 2, new Vector3(0.26f, -0.24f, 0.48f), new Vector3(12f, -15f, 0f), Vector3.one, new Vector3(0f, 0.05f, 0.35f))
                },
                startingMines: 3,
                explosionVfx: explosionVfx);

            // MissionManager + Unified HUD
            GameObject missionGo = new GameObject("MissionManager");
            MissionManager mm = missionGo.AddComponent<MissionManager>();
            WireField(mm, "levelConfig", config);
            WireField(mm, "cameraController", player.GetComponent<CameraModeController>());
            WireField(mm, "inputSource", player.GetComponent<CombinedPlayerInputSource>());
            WireField(mm, "weaponController", player.GetComponent<WeaponController>());
            WireField(mm, "mineController", player.GetComponent<MinePlantingController>());

            BuildLevelHudAndTouchCanvas(player, mm);
            EditorSceneManager.SaveScene(scene, L1ScenePath);
        }

        private static void BuildLevel02()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(L2ConfigPath);
            GameObject audioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/AudioManager.prefab");
            GameObject muzzleVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab");
            GameObject trailVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_RocketTrail.prefab");
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab");
            GameObject wreckSmokeVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_WreckSmoke.prefab");
            WeaponData rpgData = AssetDatabase.LoadAssetAtPath<WeaponData>(RpgDataPath);
            WeaponData akData = AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath);

            SetupEnvironmentLighting(new Color(0.45f, 0.46f, 0.50f, 1f));
            PrefabUtility.InstantiatePrefab(audioPrefab);

            Material sandMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Sandbox_Cover.mat");
            Material roadMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Convoy_Road.mat", new Color(0.24f, 0.23f, 0.22f, 1f), 0.1f);
            Material groundMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Desert_Ground.mat", new Color(0.62f, 0.54f, 0.40f, 1f), 0.08f);

            GameObject envRoot = new GameObject("Environment");
            CreateBox("ValleyGround", envRoot.transform, new Vector3(0f, -0.5f, 26f), new Vector3(180f, 1f, 160f), groundMat);
            CreateBox("ConvoyRoadStrip", envRoot.transform, new Vector3(0f, 0.01f, 28f), new Vector3(165f, 0.05f, 10f), roadMat);

            // Elevated Overlook Ridge for Player
            CreateBox("OverlookRidge", envRoot.transform, new Vector3(0f, 2.0f, -4f), new Vector3(22f, 4.0f, 14f), sandMat);
            CreateBox("OverlookRamp", envRoot.transform, new Vector3(-13f, 1.0f, -4f), new Vector3(8f, 2.0f, 10f), sandMat);
            CreateBox("RidgeParapet_L", envRoot.transform, new Vector3(-4.5f, 4.5f, 2.4f), new Vector3(4.5f, 1.0f, 0.8f), sandMat);
            CreateBox("RidgeParapet_R", envRoot.transform, new Vector3(4.5f, 4.5f, 2.4f), new Vector3(4.5f, 1.0f, 0.8f), sandMat);

            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab", envRoot.transform, new Vector3(0f, 4f, 2.2f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab", envRoot.transform, new Vector3(3.2f, 4f, -0.5f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Buildings/Radiostation_001.prefab", envRoot.transform, new Vector3(-28f, 0f, 42f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 1.prefab", envRoot.transform, new Vector3(24f, 0f, 44f), Quaternion.identity);

            SplineContainer spline = CreateConvoySpline("ConvoySpline", new[]
            {
                new Vector3(-62f, 0f, 28f),
                new Vector3(-25f, 0f, 26f),
                new Vector3(0f, 0f, 28f),
                new Vector3(26f, 0f, 30f),
                new Vector3(64f, 0f, 28f)
            });

            // Convoy: 2 Hummers + 1 Tank (Tank takes 2 RPG hits: 120 * 0.9 = 108 dmg vs 200 HP)
            GameObject convoyRoot = new GameObject("Convoy");
            SpawnConvoyVehicle("Convoy_Hummer_01", HummerPrefabPath, convoyRoot.transform, spline, 0.28f, 5.0f, 100f, 2500f, 0.65f, 1.0f, 1.0f, "Hummer 1", wreckSmokeVfx);
            SpawnConvoyVehicle("Convoy_Tank_01", TankPrefabPath, convoyRoot.transform, spline, 0.14f, 4.4f, 200f, 6500f, 0.35f, 0.55f, 0.9f, "Tank", wreckSmokeVfx);
            SpawnConvoyVehicle("Convoy_Hummer_02", HummerPrefabPath, convoyRoot.transform, spline, 0.00f, 5.0f, 100f, 2500f, 0.65f, 1.0f, 1.0f, "Hummer 2", wreckSmokeVfx);

            // Player on elevated ridge overlooking road (+Z)
            GameObject player = InstantiatePlayerForLevel(new Vector3(0f, 4.0f, -1f), Quaternion.identity, muzzleVfx, trailVfx, explosionVfx);
            ConfigurePlayerLoadout(
                player,
                new[]
                {
                    new SlotSpec("Weapon_RPG7", RpgPrefabPath, rpgData, 1, new Vector3(0.24f, -0.22f, 0.42f), Vector3.zero, Vector3.one, new Vector3(0f, 0.05f, 0.72f)),
                    new SlotSpec("Weapon_AK74", AkPrefabPath, akData, 2, new Vector3(0.24f, -0.22f, 0.45f), Vector3.zero, Vector3.one, new Vector3(0f, 0.05f, 0.55f))
                },
                startingMines: 0,
                explosionVfx: explosionVfx);

            GameObject missionGo = new GameObject("MissionManager");
            MissionManager mm = missionGo.AddComponent<MissionManager>();
            WireField(mm, "levelConfig", config);
            WireField(mm, "cameraController", player.GetComponent<CameraModeController>());
            WireField(mm, "inputSource", player.GetComponent<CombinedPlayerInputSource>());
            WireField(mm, "weaponController", player.GetComponent<WeaponController>());
            WireField(mm, "mineController", player.GetComponent<MinePlantingController>());

            BuildLevelHudAndTouchCanvas(player, mm);
            EditorSceneManager.SaveScene(scene, L2ScenePath);
        }

        private static GameObject InstantiatePlayerForLevel(
            Vector3 pos,
            Quaternion rot,
            GameObject muzzleVfx,
            GameObject trailVfx,
            GameObject explosionVfx)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            player.transform.SetPositionAndRotation(pos, rot);

            if (!player.TryGetComponent<MinePlantingController>(out MinePlantingController mineCtrl))
                mineCtrl = player.AddComponent<MinePlantingController>();
            WireField(mineCtrl, "inputSourceBehaviour", player.GetComponent<CombinedPlayerInputSource>());
            WireField(mineCtrl, "weaponSwitcher", player.GetComponent<WeaponSwitcher>());
            WireField(mineCtrl, "cameraController", player.GetComponent<CameraModeController>());
            WireField(mineCtrl, "playerMotor", player.GetComponent<PlayerMotor>());
            WireField(mineCtrl, "plantedMinePrefab", AssetDatabase.LoadAssetAtPath<GameObject>(BlastSetPrefabPath));
            WireField(mineCtrl, "explosionVfxPrefab", explosionVfx);

            WeaponController wc = player.GetComponent<WeaponController>();
            WireField(wc, "muzzleFlashPrefab", muzzleVfx);
            WireField(wc, "rocketTrailPrefab", trailVfx);
            WireField(wc, "rocketExplosionPrefab", explosionVfx);

            return player;
        }

        private struct SlotSpec
        {
            public string Name;
            public string PrefabPath;
            public WeaponData Data;
            public int Slot;
            public Vector3 EquipPos;
            public Vector3 EquipEuler;
            public Vector3 ModelScale;
            public Vector3 MuzzlePos;

            public SlotSpec(string name, string prefabPath, WeaponData data, int slot, Vector3 equipPos, Vector3 equipEuler, Vector3 modelScale, Vector3 muzzlePos)
            {
                Name = name;
                PrefabPath = prefabPath;
                Data = data;
                Slot = slot;
                EquipPos = equipPos;
                EquipEuler = equipEuler;
                ModelScale = modelScale;
                MuzzlePos = muzzlePos;
            }
        }

        private static void ConfigurePlayerLoadout(GameObject player, SlotSpec[] specs, int startingMines, GameObject explosionVfx)
        {
            Transform holder = player.transform.Find("CameraPivot/WeaponHolder");
            if (!holder)
                return;

            // Unpack prefab instance so we can cleanly replace WeaponHolder children per level
            if (PrefabUtility.IsPartOfPrefabInstance(player))
                PrefabUtility.UnpackPrefabInstance(player, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);

            for (int i = holder.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(holder.GetChild(i).gameObject);

            WeaponSwitcher switcher = player.GetComponent<WeaponSwitcher>();
            SerializedObject swSo = new SerializedObject(switcher);
            SerializedProperty listProp = swSo.FindProperty("weapons");
            listProp.ClearArray();

            for (int i = 0; i < specs.Length; i++)
            {
                SlotSpec s = specs[i];
                GameObject slotGo = new GameObject(s.Name);
                slotGo.transform.SetParent(holder, false);
                slotGo.transform.localPosition = s.EquipPos;
                slotGo.transform.localRotation = Quaternion.Euler(s.EquipEuler);

                WeaponItem item = slotGo.AddComponent<WeaponItem>();
                GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(s.PrefabPath);
                if (modelPrefab)
                {
                    GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, slotGo.transform);
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;
                    model.transform.localScale = s.ModelScale;
                    foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(c);

                    Bounds b = CalculateBounds(model);
                    if (b.size.x > b.size.z * 1.4f)
                        model.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                }

                GameObject muzzle = new GameObject("MuzzlePoint");
                muzzle.transform.SetParent(slotGo.transform, false);
                muzzle.transform.localPosition = s.MuzzlePos;

                item.Configure(s.Data.weaponId, s.Data.displayName, s.Data.category, s.Slot, s.EquipPos, s.EquipEuler, s.Data, muzzle.transform);
                WireField(item, "weaponData", s.Data);
                WireField(item, "muzzlePoint", muzzle.transform);

                listProp.InsertArrayElementAtIndex(i);
                listProp.GetArrayElementAtIndex(i).objectReferenceValue = item;
            }
            swSo.ApplyModifiedPropertiesWithoutUndo();

            MinePlantingController mineCtrl = player.GetComponent<MinePlantingController>();
            if (mineCtrl)
            {
                WireField(mineCtrl, "startingMines", startingMines);
                WireField(mineCtrl, "explosionVfxPrefab", explosionVfx);
            }
        }

        private static SplineContainer CreateConvoySpline(string name, Vector3[] worldPoints)
        {
            GameObject go = new GameObject(name);
            SplineContainer container = go.AddComponent<SplineContainer>();
            Spline spline = container.Spline;
            spline.Clear();
            foreach (Vector3 pt in worldPoints)
                spline.Add(new BezierKnot((float3)pt), TangentMode.AutoSmooth);
            spline.Closed = false;
            return container;
        }

        private static ConvoyVehicle SpawnConvoyVehicle(
            string name,
            string prefabPath,
            Transform parent,
            SplineContainer spline,
            float startProgress,
            float moveSpeed,
            float maxHealth,
            float mass,
            float blastResponse,
            float expMult,
            float rocketMult,
            string displayName,
            GameObject wreckSmokePrefab)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject go = prefab ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent) : GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;

            Bounds b = CalculateBounds(go);
            if (!go.TryGetComponent<Collider>(out _))
            {
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.center = go.transform.InverseTransformPoint(b.center);
                bc.size = b.size.sqrMagnitude > 0.1f ? b.size : new Vector3(2.2f, 1.8f, 4.6f);
            }

            if (!go.TryGetComponent<Rigidbody>(out Rigidbody rb))
                rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.isKinematic = true;

            ConvoyVehicle cv = go.AddComponent<ConvoyVehicle>();
            WireField(cv, "targetDisplayName", displayName);
            WireField(cv, "maxHealth", maxHealth);
            WireField(cv, "bulletDamageMultiplier", 0f);
            WireField(cv, "explosionDamageMultiplier", expMult);
            WireField(cv, "rocketDamageMultiplier", rocketMult);
            WireField(cv, "splinePath", spline);
            WireField(cv, "endOfPathBehavior", (int)EndOfPathBehavior.EscapeAndFail);
            WireField(cv, "startProgressOffset", startProgress);
            WireField(cv, "moveSpeed", moveSpeed);
            WireField(cv, "vehicleMass", mass);
            WireField(cv, "blastResponse", blastResponse);
            WireField(cv, "wreckSmokePrefab", wreckSmokePrefab);

            return cv;
        }

        private static void BuildLevelHudAndTouchCanvas(GameObject playerGo, MissionManager missionManager)
        {
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            InputSystemUIInputModule uiModule = esGo.AddComponent<InputSystemUIInputModule>();
            var actionsAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            if (actionsAsset)
                uiModule.actionsAsset = actionsAsset;

            GameObject canvasGo = new GameObject("HUDCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            GameObject safeRoot = CreateUiRect("SafeAreaRoot", canvasGo.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            // Touch Controls
            GameObject touchRoot = CreateUiRect("TouchControlsRoot", safeRoot.transform);
            StretchFull(touchRoot.GetComponent<RectTransform>());
            TouchInputSource touchInput = touchRoot.AddComponent<TouchInputSource>();

            GameObject lookGo = CreateUiRect("TouchLookArea", touchRoot.transform);
            RectTransform lookRt = lookGo.GetComponent<RectTransform>();
            lookRt.anchorMin = new Vector2(0.45f, 0f);
            lookRt.anchorMax = new Vector2(1f, 1f);
            lookRt.offsetMin = Vector2.zero;
            lookRt.offsetMax = Vector2.zero;
            Image lookImg = lookGo.AddComponent<Image>();
            lookImg.color = new Color(0f, 0f, 0f, 0f);
            lookImg.raycastTarget = true;
            TouchLookArea lookArea = lookGo.AddComponent<TouchLookArea>();

            GameObject joyBg = CreateUiRect("VirtualJoystick", touchRoot.transform);
            RectTransform joyRt = joyBg.GetComponent<RectTransform>();
            joyRt.anchorMin = Vector2.zero;
            joyRt.anchorMax = Vector2.zero;
            joyRt.pivot = new Vector2(0.5f, 0.5f);
            joyRt.anchoredPosition = new Vector2(210f, 210f);
            joyRt.sizeDelta = new Vector2(240f, 240f);
            Image joyBgImg = joyBg.AddComponent<Image>();
            joyBgImg.color = new Color(1f, 1f, 1f, 0.16f);
            joyBgImg.raycastTarget = true;

            GameObject joyHandle = CreateUiRect("Handle", joyBg.transform);
            RectTransform handleRt = joyHandle.GetComponent<RectTransform>();
            handleRt.anchorMin = new Vector2(0.5f, 0.5f);
            handleRt.anchorMax = new Vector2(0.5f, 0.5f);
            handleRt.pivot = new Vector2(0.5f, 0.5f);
            handleRt.sizeDelta = new Vector2(96f, 96f);
            Image handleImg = joyHandle.AddComponent<Image>();
            handleImg.color = new Color(1f, 1f, 1f, 0.55f);
            handleImg.raycastTarget = false;
            VirtualJoystick joystick = joyBg.AddComponent<VirtualJoystick>();
            WireField(joystick, "background", joyRt);
            WireField(joystick, "handle", handleRt);

            TouchButton fireBtn = CreateTouchButton("FireButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-190f, 210f), new Vector2(180f, 180f), "FIRE", new Color(0.9f, 0.25f, 0.2f, 0.45f), true);
            TouchButton aimBtn = CreateTouchButton("AimButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-390f, 230f), new Vector2(130f, 130f), "ADS", new Color(0.2f, 0.55f, 0.9f, 0.4f), false);
            TouchButton reloadBtn = CreateTouchButton("ReloadButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-370f, 385f), new Vector2(120f, 100f), "RELOAD", new Color(0.25f, 0.25f, 0.25f, 0.45f), false);
            TouchButton crouchBtn = CreateTouchButton("CrouchButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-190f, 420f), new Vector2(125f, 100f), "CROUCH", new Color(0.25f, 0.25f, 0.25f, 0.45f), false);
            TouchButton detonateBtn = CreateTouchButton("DetonateButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-370f, 520f), new Vector2(165f, 105f), "PATLAT", new Color(0.95f, 0.48f, 0.1f, 0.8f), false);
            detonateBtn.gameObject.SetActive(false);

            TouchButton switchBtn = CreateTouchButton("SwitchWeaponButton", touchRoot.transform, new Vector2(1f, 1f), new Vector2(-150f, -150f), new Vector2(160f, 80f), "SWITCH", new Color(0.2f, 0.2f, 0.22f, 0.55f), false);
            TouchButton camBtn = CreateTouchButton("CameraToggleButton", touchRoot.transform, new Vector2(0f, 1f), new Vector2(150f, -140f), new Vector2(160f, 75f), "FPS/TPS", new Color(0.2f, 0.2f, 0.22f, 0.55f), false);

            WireField(touchInput, "touchControlsRoot", touchRoot);
            WireField(touchInput, "moveJoystick", joystick);
            WireField(touchInput, "touchLookArea", lookArea);
            WireField(touchInput, "fireButton", fireBtn);
            WireField(touchInput, "aimButton", aimBtn);
            WireField(touchInput, "reloadButton", reloadBtn);
            WireField(touchInput, "crouchButton", crouchBtn);
            WireField(touchInput, "detonateButton", detonateBtn);
            WireField(touchInput, "switchWeaponButton", switchBtn);
            WireField(touchInput, "cameraToggleButton", camBtn);

            CombinedPlayerInputSource combined = playerGo.GetComponent<CombinedPlayerInputSource>();
            WireField(combined, "touchInput", touchInput);

            // Gameplay HUD
            GameObject hudRoot = CreateUiRect("GameplayHUD", safeRoot.transform);
            StretchFull(hudRoot.GetComponent<RectTransform>());
            PlayerHudController hudCtrl = hudRoot.AddComponent<PlayerHudController>();

            GameObject crosshair = CreateUiRect("CrosshairRoot", hudRoot.transform);
            RectTransform chRt = crosshair.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0.5f, 0.5f);
            chRt.anchorMax = new Vector2(0.5f, 0.5f);
            chRt.pivot = new Vector2(0.5f, 0.5f);
            chRt.sizeDelta = new Vector2(26f, 26f);
            CreateCrosshairTick("Top", chRt, new Vector2(0.5f, 1f), new Vector2(2f, 8f), Color.white);
            CreateCrosshairTick("Bottom", chRt, new Vector2(0.5f, 0f), new Vector2(2f, 8f), Color.white);
            CreateCrosshairTick("Left", chRt, new Vector2(0f, 0.5f), new Vector2(8f, 2f), Color.white);
            CreateCrosshairTick("Right", chRt, new Vector2(1f, 0.5f), new Vector2(8f, 2f), Color.white);

            GameObject hitGo = CreateUiRect("Hitmarker", crosshair.transform);
            RectTransform hitRt = hitGo.GetComponent<RectTransform>();
            hitRt.anchorMin = new Vector2(0.5f, 0.5f);
            hitRt.anchorMax = new Vector2(0.5f, 0.5f);
            hitRt.sizeDelta = new Vector2(14f, 14f);
            hitRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image hitImg = hitGo.AddComponent<Image>();
            hitImg.color = new Color(1f, 0.25f, 0.2f, 0.95f);
            hitImg.raycastTarget = false;

            TMP_Text camText = CreateHudText("CameraModeText", hudRoot.transform, new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(360f, 44f), "CAM: FPS", 26f, TextAlignmentOptions.TopLeft, new Color(0.95f, 0.9f, 0.3f, 1f));
            TMP_Text weaponText = CreateHudText("WeaponNameText", hudRoot.transform, new Vector2(1f, 0f), new Vector2(-24f, 76f), new Vector2(380f, 42f), "WEAPON", 26f, TextAlignmentOptions.BottomRight, Color.white);
            TMP_Text ammoText = CreateHudText("AmmoText", hudRoot.transform, new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(420f, 52f), "0 / 0", 34f, TextAlignmentOptions.BottomRight, new Color(1f, 0.88f, 0.25f, 1f));

            WireField(hudCtrl, "weaponController", playerGo.GetComponent<WeaponController>());
            WireField(hudCtrl, "weaponSwitcher", playerGo.GetComponent<WeaponSwitcher>());
            WireField(hudCtrl, "cameraController", playerGo.GetComponent<CameraModeController>());
            WireField(hudCtrl, "playerMotor", playerGo.GetComponent<PlayerMotor>());
            WireField(hudCtrl, "mineController", playerGo.GetComponent<MinePlantingController>());
            WireField(hudCtrl, "crosshairRoot", chRt);
            WireField(hudCtrl, "hitmarkerGraphic", hitImg);
            WireField(hudCtrl, "weaponNameText", weaponText);
            WireField(hudCtrl, "ammoText", ammoText);
            WireField(hudCtrl, "cameraModeText", camText);

            // Mission HUD Bar + Result Panel
            GameObject missionHudGo = CreateUiRect("MissionHUD", safeRoot.transform);
            StretchFull(missionHudGo.GetComponent<RectTransform>());
            MissionHudController missionHud = missionHudGo.AddComponent<MissionHudController>();

            GameObject topBar = CreateUiRect("ObjectiveTopBar", missionHudGo.transform);
            RectTransform topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0.5f, 1f);
            topRt.anchorMax = new Vector2(0.5f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -18f);
            topRt.sizeDelta = new Vector2(640f, 108f);
            Image topBg = topBar.AddComponent<Image>();
            topBg.color = new Color(0.08f, 0.09f, 0.11f, 0.65f);
            topBg.raycastTarget = false;

            TMP_Text mTitle = CreateHudText("MissionTitleText", topBar.transform, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(600f, 34f), "GÖREV", 24f, TextAlignmentOptions.Center, new Color(1f, 0.85f, 0.25f, 1f));
            TMP_Text mProg = CreateHudText("ObjectiveProgressText", topBar.transform, new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(600f, 32f), "HEDEFLER: 0 / 3", 24f, TextAlignmentOptions.Center, Color.white);
            TMP_Text mRes = CreateHudText("ResourceText", topBar.transform, new Vector2(0.5f, 1f), new Vector2(0f, -74f), new Vector2(600f, 28f), "", 20f, TextAlignmentOptions.Center, new Color(0.8f, 0.9f, 1f, 1f));

            // End-of-Mission Result Panel
            GameObject resPanel = CreateUiRect("ResultPanel", missionHudGo.transform);
            RectTransform resRt = resPanel.GetComponent<RectTransform>();
            resRt.anchorMin = new Vector2(0.5f, 0.5f);
            resRt.anchorMax = new Vector2(0.5f, 0.5f);
            resRt.pivot = new Vector2(0.5f, 0.5f);
            resRt.sizeDelta = new Vector2(660f, 360f);
            Image resBg = resPanel.AddComponent<Image>();
            resBg.color = new Color(0.06f, 0.07f, 0.09f, 0.9f);
            resBg.raycastTarget = true;

            TMP_Text resTitle = CreateHudText("ResultTitleText", resPanel.transform, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(600f, 56f), "GÖREV TAMAMLANDI", 40f, TextAlignmentOptions.Center, Color.green);
            TMP_Text resReason = CreateHudText("ResultReasonText", resPanel.transform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(580f, 70f), "", 24f, TextAlignmentOptions.Center, Color.white);

            Button restartBtn = CreateUiButton("RestartButton", resPanel.transform, new Vector2(-145f, -90f), new Vector2(240f, 74f), "TEKRAR DENE", new Color(0.25f, 0.45f, 0.78f, 1f));
            Button nextBtn = CreateUiButton("NextLevelButton", resPanel.transform, new Vector2(145f, -90f), new Vector2(240f, 74f), "SONRAKİ BÖLÜM", new Color(0.22f, 0.68f, 0.35f, 1f));

            resPanel.SetActive(false);

            WireField(missionHud, "missionManager", missionManager);
            WireField(missionHud, "mineController", playerGo.GetComponent<MinePlantingController>());
            WireField(missionHud, "weaponController", playerGo.GetComponent<WeaponController>());
            WireField(missionHud, "missionTitleText", mTitle);
            WireField(missionHud, "objectiveProgressText", mProg);
            WireField(missionHud, "resourceText", mRes);
            WireField(missionHud, "resultPanel", resPanel);
            WireField(missionHud, "resultTitleText", resTitle);
            WireField(missionHud, "resultReasonText", resReason);
            WireField(missionHud, "restartButton", restartBtn);
            WireField(missionHud, "nextLevelButton", nextBtn);
        }

        private static void UpgradePlayerPrefab()
        {
            GameObject muzzleVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab");
            GameObject trailVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_RocketTrail.prefab");
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab");

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (!root) return;

            WeaponController wc = root.GetComponent<WeaponController>();
            if (wc)
            {
                WireField(wc, "muzzleFlashPrefab", muzzleVfx);
                WireField(wc, "rocketTrailPrefab", trailVfx);
                WireField(wc, "rocketExplosionPrefab", explosionVfx);
            }

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void UpgradePhase1Sandbox()
        {
            Scene scene = EditorSceneManager.OpenScene(SandboxScenePath, OpenSceneMode.Single);
            GameObject audioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/AudioManager.prefab");
            GameObject muzzleVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab");
            GameObject trailVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_RocketTrail.prefab");
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab");

            if (!FindAnyObjectByTypeSimple<AudioManager>())
                PrefabUtility.InstantiatePrefab(audioPrefab);

            WeaponController wc = FindAnyObjectByTypeSimple<WeaponController>();
            if (wc)
            {
                WireField(wc, "muzzleFlashPrefab", muzzleVfx);
                WireField(wc, "rocketTrailPrefab", trailVfx);
                WireField(wc, "rocketExplosionPrefab", explosionVfx);
            }

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static T FindAnyObjectByTypeSimple<T>() where T : UnityEngine.Object
        {
            return UnityEngine.Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        }

        // -------------------------------------------------------------------
        // Procedural WAV SFX (100% self-authored CC0-safe PCM audio)
        // -------------------------------------------------------------------
        private enum SfxKind { Rifle, Pistol, RpgLaunch, Explosion, MinePlant, MineBeep }

        private static AudioClip GenerateProceduralWav(string assetPath, float durationSec, SfxKind kind)
        {
            const int sampleRate = 22050;
            int samples = Mathf.Max(256, Mathf.RoundToInt(durationSec * sampleRate));
            float[] data = new float[samples];
            System.Random rng = new System.Random((int)kind * 7919 + 42);

            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float u = (float)i / samples;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float sample = 0f;

                switch (kind)
                {
                    case SfxKind.Rifle:
                        float rEnv = Mathf.Exp(-t * 28f);
                        lp = Mathf.Lerp(lp, white, 0.35f);
                        sample = (lp * 0.7f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(210f, 55f, u) * t) * 0.55f) * rEnv;
                        break;
                    case SfxKind.Pistol:
                        float pEnv = Mathf.Exp(-t * 36f);
                        lp = Mathf.Lerp(lp, white, 0.45f);
                        sample = (lp * 0.65f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 80f, u) * t) * 0.5f) * pEnv;
                        break;
                    case SfxKind.RpgLaunch:
                        float lEnv = Mathf.Clamp01(t / 0.04f) * Mathf.Exp(-t * 4.5f);
                        lp = Mathf.Lerp(lp, white, 0.16f);
                        sample = (lp * 0.75f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 42f, u) * t) * 0.4f) * lEnv;
                        break;
                    case SfxKind.Explosion:
                        float eEnv = Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-t * 3.8f);
                        lp = Mathf.Lerp(lp, white, 0.12f);
                        float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 26f, u) * t);
                        sample = (lp * 0.75f + sub * 0.65f) * eEnv;
                        break;
                    case SfxKind.MinePlant:
                        float mEnv = Mathf.Exp(-t * 32f);
                        sample = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 90f, u) * t) * 0.6f * mEnv;
                        break;
                    case SfxKind.MineBeep:
                        float bEnv = Mathf.Sin(Mathf.PI * u);
                        sample = Mathf.Sin(2f * Mathf.PI * 1450f * t) * 0.45f * bEnv;
                        break;
                }

                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            WriteWav16(assetPath, sampleRate, data);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }

        private static void WriteWav16(string path, int sampleRate, float[] samples)
        {
            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full) ?? ".");
            using FileStream fs = new FileStream(full, FileMode.Create, FileAccess.Write);
            using BinaryWriter bw = new BinaryWriter(fs);

            int dataBytes = samples.Length * 2;
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // Mono
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);

            for (int i = 0; i < samples.Length; i++)
            {
                short s = (short)Mathf.RoundToInt(samples[i] * short.MaxValue);
                bw.Write(s);
            }
        }

        private static GameObject BuildAudioManagerPrefab(
            AudioClip rifle, AudioClip pistol, AudioClip rpg, AudioClip explosion, AudioClip plant, AudioClip beep)
        {
            const string path = "Assets/_Game/Prefabs/AudioManager.prefab";
            GameObject go = new GameObject("AudioManager");
            AudioManager am = go.AddComponent<AudioManager>();
            WireField(am, "rifleShotClip", rifle);
            WireField(am, "pistolShotClip", pistol);
            WireField(am, "rpgLaunchClip", rpg);
            WireField(am, "explosionClip", explosion);
            WireField(am, "minePlantClip", plant);
            WireField(am, "mineBeepClip", beep);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return saved;
        }

        // -------------------------------------------------------------------
        // Lightweight Mobile URP Particle VFX Prefabs
        // -------------------------------------------------------------------
        private static Material CreateSoftParticleMaterial()
        {
            const string texPath = "Assets/_Game/VFX/SoftParticle.png";
            const string matPath = "Assets/_Game/VFX/Mat_MobileParticle.mat";

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float ny = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            File.WriteAllBytes(Path.GetFullPath(texPath), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

            Texture2D loadedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", loadedTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", loadedTex);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);     // Alpha
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildMuzzleFlashVfxPrefab(Material mat)
        {
            const string path = "Assets/_Game/VFX/VFX_MuzzleFlash.prefab";
            GameObject go = new GameObject("VFX_MuzzleFlash");
            go.AddComponent<AutoDestroyVfx>().GetType();
            WireField(go.GetComponent<AutoDestroyVfx>(), "lifetime", 0.35f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.78f, 0.25f, 0.95f), new Color(1f, 0.45f, 0.1f, 0.85f));
            main.maxParticles = 8;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 20f;
            shape.radius = 0.03f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return saved;
        }

        private static GameObject BuildRocketTrailVfxPrefab(Material mat)
        {
            const string path = "Assets/_Game/VFX/VFX_RocketTrail.prefab";
            GameObject go = new GameObject("VFX_RocketTrail");

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.82f, 0.75f, 0.75f), new Color(0.4f, 0.4f, 0.4f, 0.5f));
            main.maxParticles = 24;

            var emission = ps.emission;
            emission.rateOverTime = 30f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.05f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return saved;
        }

        private static GameObject BuildExplosionVfxPrefab(Material mat)
        {
            const string path = "Assets/_Game/VFX/VFX_Explosion.prefab";
            GameObject go = new GameObject("VFX_Explosion");
            AutoDestroyVfx auto = go.AddComponent<AutoDestroyVfx>();
            WireField(auto, "lifetime", 2.4f);

            // Fireball burst
            ParticleSystem fire = go.AddComponent<ParticleSystem>();
            var main = fire.main;
            main.duration = 0.4f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.2f, 0.95f), new Color(1f, 0.28f, 0.05f, 0.85f));
            main.maxParticles = 18;
            var em = fire.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
            var sh = fire.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.6f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;

            // Smoke puff child
            GameObject smokeGo = new GameObject("Smoke");
            smokeGo.transform.SetParent(go.transform, false);
            ParticleSystem smoke = smokeGo.AddComponent<ParticleSystem>();
            var sm = smoke.main;
            sm.duration = 0.6f;
            sm.loop = false;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.5f);
            sm.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
            sm.gravityModifier = -0.15f;
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.22f, 0.22f, 0.22f, 0.7f), new Color(0.12f, 0.12f, 0.12f, 0.55f));
            sm.maxParticles = 14;
            var sem = smoke.emission;
            sem.rateOverTime = 0f;
            sem.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 12) });
            var ssh = smoke.shape;
            ssh.shapeType = ParticleSystemShapeType.Sphere;
            ssh.radius = 0.9f;
            smokeGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return saved;
        }

        private static GameObject BuildWreckSmokeVfxPrefab(Material mat)
        {
            const string path = "Assets/_Game/VFX/VFX_WreckSmoke.prefab";
            GameObject go = new GameObject("VFX_WreckSmoke");

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.15f, 0.15f, 0.15f, 0.65f), new Color(0.28f, 0.28f, 0.28f, 0.45f));
            main.maxParticles = 16;

            var em = ps.emission;
            em.rateOverTime = 6f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 18f;
            sh.radius = 0.4f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return saved;
        }

        // -------------------------------------------------------------------
        // Helpers
        // -------------------------------------------------------------------
        private static void SetupEnvironmentLighting(Color ambient)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.25f;
            dirLight.color = new Color(1f, 0.96f, 0.88f, 1f);
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
        }

        private static WeaponData CreateOrUpdateWeaponData(
            string assetPath,
            string id,
            string displayName,
            WeaponCategory cat,
            WeaponArchetype archetype,
            FireMode fireMode,
            float fireRate,
            float damage,
            float range,
            int magSize,
            bool infiniteReserve,
            int startingReserve,
            float reloadDuration,
            Vector2 recoilKick,
            float vmBack,
            float vmUp,
            Vector3 adsOffset,
            float adsFov,
            float projSpeed = 46f,
            float gravDrop = 2.4f,
            float expRadius = 8f,
            float expDamage = 120f,
            float expForce = 12f,
            float expUpward = 11f)
        {
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(assetPath);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<WeaponData>();
                AssetDatabase.CreateAsset(data, assetPath);
            }

            data.weaponId = id;
            data.displayName = displayName;
            data.category = cat;
            data.archetype = archetype;
            data.fireMode = fireMode;
            data.fireRate = fireRate;
            data.damage = damage;
            data.range = range;
            data.magazineSize = magSize;
            data.infiniteReserve = infiniteReserve;
            data.startingReserveAmmo = startingReserve;
            data.reloadDuration = reloadDuration;
            data.projectileSpeed = projSpeed;
            data.projectileGravityDrop = gravDrop;
            data.explosionRadius = expRadius;
            data.explosionDamage = expDamage;
            data.explosionForce = expForce;
            data.explosionUpwardImpulse = expUpward;
            data.recoilKick = recoilKick;
            data.viewmodelRecoilBack = vmBack;
            data.viewmodelRecoilUp = vmUp;
            data.adsPositionOffset = adsOffset;
            data.adsFov = adsFov;
            EditorUtility.SetDirty(data);
            return data;
        }

        private static LevelConfig CreateOrUpdateLevelConfig(
            string path,
            string id,
            string title,
            string sceneName,
            string nextScene,
            LevelCameraPolicy policy,
            CameraViewMode startCam,
            WeaponData[] weapons,
            int startingMines,
            string summary,
            float failDelay)
        {
            LevelConfig cfg = AssetDatabase.LoadAssetAtPath<LevelConfig>(path);
            if (!cfg)
            {
                cfg = ScriptableObject.CreateInstance<LevelConfig>();
                AssetDatabase.CreateAsset(cfg, path);
            }

            cfg.levelId = id;
            cfg.displayTitle = title;
            cfg.sceneName = sceneName;
            cfg.nextSceneName = nextScene;
            cfg.cameraPolicy = policy;
            cfg.startingCameraMode = startCam;
            cfg.startingWeapons = weapons;
            cfg.startingMines = startingMines;
            cfg.objectiveSummary = summary;
            cfg.failDelaySeconds = failDelay;
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static Material CreateOrUpdateUrpMat(string path, Color color, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (!mat)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void InstantiateProp(string assetPath, Transform parent, Vector3 pos, Quaternion rot)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (!prefab) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.SetPositionAndRotation(pos, rot);
        }

        private static Bounds CalculateBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(root.transform.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static TouchButton CreateTouchButton(
            string name, Transform parent, Vector2 anchor, Vector2 anchoredPos, Vector2 size, string label, Color bgColor, bool forwardDrag)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = true;

            TouchButton btn = go.AddComponent<TouchButton>();
            WireField(btn, "targetGraphic", img);
            WireField(btn, "normalColor", bgColor);
            WireField(btn, "pressedColor", new Color(Mathf.Min(1f, bgColor.r + 0.25f), Mathf.Min(1f, bgColor.g + 0.25f), Mathf.Min(1f, bgColor.b + 0.25f), 0.9f));
            WireField(btn, "forwardDragToLook", forwardDrag);

            GameObject txtGo = CreateUiRect("Label", go.transform);
            StretchFull(txtGo.GetComponent<RectTransform>());
            TextMeshProUGUI txt = txtGo.AddComponent<TextMeshProUGUI>();
            txt.text = label;
            txt.fontSize = 24f;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = Color.white;
            txt.raycastTarget = false;
            return btn;
        }

        private static Button CreateUiButton(string name, Transform parent, Vector2 anchoredPos, Vector2 size, string label, Color bgColor)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = true;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            GameObject txtGo = CreateUiRect("Label", go.transform);
            StretchFull(txtGo.GetComponent<RectTransform>());
            TextMeshProUGUI txt = txtGo.AddComponent<TextMeshProUGUI>();
            txt.text = label;
            txt.fontSize = 24f;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = Color.white;
            txt.raycastTarget = false;
            return btn;
        }

        private static TMP_Text CreateHudText(string name, Transform parent, Vector2 anchor, Vector2 anchoredPos, Vector2 size, string text, float fontSize, TextAlignmentOptions alignment, Color color)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void CreateCrosshairTick(string name, RectTransform parent, Vector2 anchor, Vector2 size, Color color)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static GameObject CreateUiRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void WireField(UnityEngine.Object target, string fieldName, object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogWarning($"[Phase2Setup] Property '{fieldName}' not found on {target.GetType().Name}");
                return;
            }

            switch (value)
            {
                case UnityEngine.Object objVal:
                    prop.objectReferenceValue = objVal;
                    break;
                case float fVal:
                    prop.floatValue = fVal;
                    break;
                case int iVal:
                    prop.intValue = iVal;
                    break;
                case bool bVal:
                    prop.boolValue = bVal;
                    break;
                case Color cVal:
                    prop.colorValue = cVal;
                    break;
                case string sVal:
                    prop.stringValue = sVal;
                    break;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void VerifySceneClean(string scenePath)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int missing = 0;
            int magenta = 0;
            foreach (GameObject go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
            {
                foreach (Component c in go.GetComponents<Component>())
                    if (c == null) missing++;
                Renderer r = go.GetComponent<Renderer>();
                if (r)
                {
                    foreach (Material m in r.sharedMaterials)
                        if (!m || !m.shader || m.shader.name.Contains("InternalError")) magenta++;
                }
            }

            Debug.Log($"[Phase2Setup] Verified {scenePath}: MissingScripts={missing}, MagentaSlots={magenta}");
            if (missing > 0 || magenta > 0)
                throw new Exception($"Scene {scenePath} failed cleanliness check: missing={missing}, magenta={magenta}");
        }

        private static void EnsureDirectories()
        {
            string[] dirs =
            {
                "Assets/_Game",
                "Assets/_Game/Audio",
                "Assets/_Game/Audio/SFX",
                "Assets/_Game/VFX",
                "Assets/_Game/Data",
                "Assets/_Game/Materials",
                "Assets/_Game/Prefabs",
                "Assets/_Game/Scenes"
            };

            foreach (string d in dirs)
            {
                if (!AssetDatabase.IsValidFolder(d))
                {
                    string parent = Path.GetDirectoryName(d)?.Replace("\\", "/");
                    string leaf = Path.GetFileName(d);
                    AssetDatabase.CreateFolder(parent, leaf);
                }
            }
        }
    }
}
