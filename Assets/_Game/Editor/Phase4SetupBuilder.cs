using System;
using System.Collections.Generic;
using System.IO;
using FpsGame.Gameplay;
using FpsGame.Weapons;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using MobileTacticalFPS.Weapons;
using TMPro;
using Unity.AI.Navigation;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using UnityEngine.UI;

namespace MobileTacticalFPS.Editor
{
    public static class Phase4SetupBuilder
    {
        private const string PlayerPrefabPath = "Assets/_Game/Prefabs/Player.prefab";
        private const string AudioPrefabPath = "Assets/_Game/Prefabs/AudioManager.prefab";
        private const string EnemySoldierPrefabPath = "Assets/_Game/Prefabs/Enemies/EnemySoldier_LowPoly.prefab";

        private const string AkDataPath = "Assets/_Game/Data/WeaponData_AK74.asset";
        private const string PistolDataPath = "Assets/_Game/Data/WeaponData_M1911.asset";
        private const string RpgDataPath = "Assets/_Game/Data/WeaponData_RPG7.asset";
        private const string RpgL7DataPath = "Assets/_Game/Data/WeaponData_RPG7_L7.asset";

        private const string AkPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/AK74.prefab";
        private const string PistolPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/M1911.prefab";
        private const string RpgPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/RPG7.prefab";
        private const string HummerPrefabPath = "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Hummer_003.prefab";
        private const string TankPrefabPath = "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Tank_006.prefab";
        private const string HeliPrefabPath = "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Helicopter_001.prefab";

        private const string PlayerHitWavPath = "Assets/_Game/Audio/SFX/sfx_player_hit.wav";

        private const string L5ConfigPath = "Assets/_Game/Data/LevelConfig_05_BixiAntiAir.asset";
        private const string L6ConfigPath = "Assets/_Game/Data/LevelConfig_06_ConvoyInfantry.asset";
        private const string L7ConfigPath = "Assets/_Game/Data/LevelConfig_07_CombinedArms.asset";
        private const string L8ConfigPath = "Assets/_Game/Data/LevelConfig_08_HangarRaid.asset";

        private const string MainMenuScenePath = "Assets/_Game/Scenes/MainMenu.unity";
        private const string L1ScenePath = "Assets/_Game/Scenes/Level01_MineAmbush.unity";
        private const string L2ScenePath = "Assets/_Game/Scenes/Level02_RpgConvoy.unity";
        private const string L3ScenePath = "Assets/_Game/Scenes/Level03_DroneDefense.unity";
        private const string L4ScenePath = "Assets/_Game/Scenes/Level04_HelicopterDown.unity";
        private const string L5ScenePath = "Assets/_Game/Scenes/Level05_BixiAntiAir.unity";
        private const string L6ScenePath = "Assets/_Game/Scenes/Level06_ConvoyInfantry.unity";
        private const string L7ScenePath = "Assets/_Game/Scenes/Level07_CombinedArms.unity";
        private const string L8ScenePath = "Assets/_Game/Scenes/Level08_HangarRaid.unity";
        private const string SandboxScenePath = "Assets/_Game/Scenes/Phase1_Sandbox.unity";

        [MenuItem("MobileTacticalFPS/Build Phase 4 Levels & Menu")]
        public static void BuildAllPhase4()
        {
            EnsureFolders();

            GeneratePlayerHitClip();
            UpdateAudioManagerPrefab();
            UpdatePlayerPrefabAndMaterial();
            CreateEnemySoldierPrefab();

            CreateOrUpdateL7RpgData();
            CreateAndChainLevelConfigs();

            UpgradeExistingPlayableScenes();
            BuildLevel06();
            BuildLevel07();
            BuildLevel08();
            BuildMainMenu();

            UpdateBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            VerifyAll10BuildScenes();
            Debug.Log("[Phase4SetupBuilder] Phase 4 build completed cleanly.");
        }

        public static void BuildPhase4AndroidApk()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;

            const string apkOut = "Builds/Android/MobileTacticalFPS_Phase4_AllLevels.apk";
            Directory.CreateDirectory(Path.GetDirectoryName(apkOut) ?? "Builds/Android");

            List<string> enabledScenes = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s != null && s.enabled && !string.IsNullOrEmpty(s.path))
                    enabledScenes.Add(s.path);
            }

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = enabledScenes.ToArray(),
                locationPathName = apkOut,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            long bytes = File.Exists(apkOut) ? new FileInfo(apkOut).Length : 0;

            Debug.Log($"[Phase4AndroidBuild] Result={summary.result}, TotalErrors={summary.totalErrors}, Warnings={summary.totalWarnings}, Time={summary.totalTime.TotalSeconds:F1}s, Scenes={enabledScenes.Count}, SizeBytes={bytes}");

            if (summary.result != BuildResult.Succeeded || summary.totalErrors > 0 || bytes <= 0)
            {
                throw new Exception($"Android APK build failed! Result={summary.result}, Errors={summary.totalErrors}, Bytes={bytes}");
            }
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                "Assets/_Game/Prefabs/Enemies",
                "Assets/_Game/Materials",
                "Assets/_Game/Audio/SFX",
                "Assets/_Game/Data",
                "Assets/_Game/Scenes"
            };

            foreach (string d in dirs)
            {
                if (!AssetDatabase.IsValidFolder(d))
                {
                    string parent = Path.GetDirectoryName(d).Replace('\\', '/');
                    string leaf = Path.GetFileName(d);
                    AssetDatabase.CreateFolder(parent, leaf);
                }
            }
        }

        private static void GeneratePlayerHitClip()
        {
            int sampleRate = 44100;
            float duration = 0.16f;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(9091);

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 55f, t / duration) * t) * Mathf.Exp(-t * 26f);
                float grit = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 32f) * 0.4f;
                data[i] = Mathf.Clamp((thud * 0.85f + grit) * 0.8f, -0.95f, 0.95f);
            }

            WriteMonoWav(PlayerHitWavPath, data, sampleRate);
            AssetDatabase.ImportAsset(PlayerHitWavPath, ImportAssetOptions.ForceUpdate);
        }

        private static void UpdateAudioManagerPrefab()
        {
            AudioClip hitClip = AssetDatabase.LoadAssetAtPath<AudioClip>(PlayerHitWavPath);
            GameObject root = PrefabUtility.LoadPrefabContents(AudioPrefabPath);
            if (!root)
                return;

            AudioManager am = root.GetComponent<AudioManager>();
            if (am)
                WireField(am, "playerHitClip", hitClip);

            PrefabUtility.SaveAsPrefabAsset(root, AudioPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void UpdatePlayerPrefabAndMaterial()
        {
            CreateOrUpdateUrpMat("Assets/_Game/Materials/Player_TPS_Placeholder.mat", new Color(0.24f, 0.30f, 0.21f, 1f), 0.12f);

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (!root)
                return;

            if (!root.TryGetComponent<HealthComponent>(out HealthComponent hc))
                hc = root.AddComponent<HealthComponent>();
            WireField(hc, "maxHealth", 100f);

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void CreateEnemySoldierPrefab()
        {
            Material uniformMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Enemy_Uniform.mat", new Color(0.26f, 0.29f, 0.20f, 1f), 0.14f);
            Material vestMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Enemy_Vest.mat", new Color(0.16f, 0.17f, 0.15f, 1f), 0.18f);
            Material helmetMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Enemy_Helmet.mat", new Color(0.21f, 0.23f, 0.18f, 1f), 0.2f);
            Material skinMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Enemy_Skin.mat", new Color(0.76f, 0.60f, 0.48f, 1f), 0.1f);
            Material visorMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Enemy_Visor.mat", new Color(0.08f, 0.09f, 0.11f, 1f), 0.7f);

            GameObject root = new GameObject("EnemySoldier_LowPoly");

            CapsuleCollider mainCol = root.AddComponent<CapsuleCollider>();
            mainCol.center = new Vector3(0f, 0.92f, 0f);
            mainCol.height = 1.84f;
            mainCol.radius = 0.42f;

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.speed = 3.6f;
            agent.angularSpeed = 380f;
            agent.acceleration = 14f;
            agent.stoppingDistance = 12f;
            agent.radius = 0.42f;
            agent.height = 1.85f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;

            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(root.transform, false);

            // Legs
            Transform leftLegPivot = CreateLimbPivot("LeftLegPivot", visualRoot.transform, new Vector3(-0.14f, 0.78f, 0f), new Vector3(0f, -0.39f, 0f), new Vector3(0.19f, 0.78f, 0.21f), uniformMat);
            Transform rightLegPivot = CreateLimbPivot("RightLegPivot", visualRoot.transform, new Vector3(0.14f, 0.78f, 0f), new Vector3(0f, -0.39f, 0f), new Vector3(0.19f, 0.78f, 0.21f), uniformMat);

            // Boots
            CreatePartCube("LeftBoot", leftLegPivot, new Vector3(0f, -0.73f, 0.04f), new Vector3(0.20f, 0.13f, 0.28f), vestMat);
            CreatePartCube("RightBoot", rightLegPivot, new Vector3(0f, -0.73f, 0.04f), new Vector3(0.20f, 0.13f, 0.28f), vestMat);

            // Torso & Plate Carrier Vest
            CreatePartCube("Torso", visualRoot.transform, new Vector3(0f, 1.08f, 0f), new Vector3(0.46f, 0.58f, 0.26f), uniformMat);
            CreatePartCube("TacticalVest", visualRoot.transform, new Vector3(0f, 1.11f, 0f), new Vector3(0.50f, 0.44f, 0.31f), vestMat);

            // Head, Helmet & Visor (boxy low-poly silhouette keeps triangle count super lean)
            GameObject headPivot = new GameObject("HeadPivot");
            headPivot.transform.SetParent(visualRoot.transform, false);
            headPivot.transform.localPosition = new Vector3(0f, 1.54f, 0f);

            SphereCollider headCol = headPivot.AddComponent<SphereCollider>();
            headCol.radius = 0.22f;

            CreatePartCube("HeadMesh", headPivot.transform, Vector3.zero, new Vector3(0.25f, 0.26f, 0.25f), skinMat);
            CreatePartCube("Helmet", headPivot.transform, new Vector3(0f, 0.08f, -0.01f), new Vector3(0.31f, 0.17f, 0.31f), helmetMat);
            CreatePartCube("TacticalGoggles", headPivot.transform, new Vector3(0f, 0.02f, 0.13f), new Vector3(0.24f, 0.08f, 0.06f), visorMat);

            // Arms
            Transform leftArmPivot = CreateLimbPivot("LeftArmPivot", visualRoot.transform, new Vector3(-0.31f, 1.30f, 0f), new Vector3(0f, -0.25f, 0f), new Vector3(0.15f, 0.54f, 0.16f), uniformMat);
            Transform rightArmPivot = CreateLimbPivot("RightArmPivot", visualRoot.transform, new Vector3(0.31f, 1.30f, 0f), new Vector3(0f, -0.25f, 0f), new Vector3(0.15f, 0.54f, 0.16f), uniformMat);

            // Rifle on Right Arm
            GameObject akPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AkPrefabPath);
            if (akPrefab)
            {
                GameObject gun = (GameObject)PrefabUtility.InstantiatePrefab(akPrefab, rightArmPivot);
                gun.name = "EnemyRifle_AK74";
                foreach (Collider c in gun.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
                gun.transform.localPosition = new Vector3(-0.08f, -0.44f, 0.28f);
                gun.transform.localRotation = Quaternion.Euler(78f, 0f, 0f);
                gun.transform.localScale = Vector3.one * 0.9f;
                Bounds gb = CalculateBounds(gun);
                if (gb.size.x > gb.size.z * 1.4f && gb.size.x > gb.size.y * 1.4f)
                    gun.transform.localRotation = Quaternion.Euler(78f, -90f, 0f);
            }

            GameObject muzzlePoint = new GameObject("WeaponMuzzle");
            muzzlePoint.transform.SetParent(rightArmPivot, false);
            muzzlePoint.transform.localPosition = new Vector3(-0.08f, -0.82f, 0.34f);

            EnemySoldierAI ai = root.AddComponent<EnemySoldierAI>();
            WireField(ai, "visualRoot", visualRoot.transform);
            WireField(ai, "eyePoint", headPivot.transform);
            WireField(ai, "muzzlePoint", muzzlePoint.transform);
            WireField(ai, "leftArmPivot", leftArmPivot);
            WireField(ai, "rightArmPivot", rightArmPivot);
            WireField(ai, "leftLegPivot", leftLegPivot);
            WireField(ai, "rightLegPivot", rightLegPivot);
            WireField(ai, "muzzleFlashPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab"));

            int tris = CountMeshTriangles(root);
            Debug.Log($"[Phase4SetupBuilder] Created EnemySoldier_LowPoly.prefab ({tris} tris).");

            PrefabUtility.SaveAsPrefabAsset(root, EnemySoldierPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static Transform CreateLimbPivot(string pivotName, Transform parent, Vector3 pivotLocalPos, Vector3 meshOffset, Vector3 meshScale, Material mat)
        {
            GameObject pivot = new GameObject(pivotName);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = pivotLocalPos;

            CreatePartCube($"{pivotName}_Mesh", pivot.transform, meshOffset, meshScale, mat);
            return pivot.transform;
        }

        private static GameObject CreatePartCube(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (mat)
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreateOrUpdateL7RpgData()
        {
            WeaponData baseRpg = AssetDatabase.LoadAssetAtPath<WeaponData>(RpgDataPath);
            WeaponData l7 = AssetDatabase.LoadAssetAtPath<WeaponData>(RpgL7DataPath);
            if (!l7)
            {
                l7 = ScriptableObject.CreateInstance<WeaponData>();
                AssetDatabase.CreateAsset(l7, RpgL7DataPath);
            }

            if (baseRpg)
                EditorUtility.CopySerialized(baseRpg, l7);

            l7.name = "WeaponData_RPG7_L7";
            l7.startingReserveAmmo = 9; // 1 loaded + 9 reserve = 10 rockets for L7 combined arms
            EditorUtility.SetDirty(l7);
        }

        private static void CreateAndChainLevelConfigs()
        {
            WeaponData akData = AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath);
            WeaponData pistolData = AssetDatabase.LoadAssetAtPath<WeaponData>(PistolDataPath);
            WeaponData rpgData = AssetDatabase.LoadAssetAtPath<WeaponData>(RpgDataPath);
            WeaponData rpgL7Data = AssetDatabase.LoadAssetAtPath<WeaponData>(RpgL7DataPath);

            LevelConfig l5 = AssetDatabase.LoadAssetAtPath<LevelConfig>(L5ConfigPath);
            if (l5)
            {
                l5.nextSceneName = "Level06_ConvoyInfantry";
                EditorUtility.SetDirty(l5);
            }

            CreateOrUpdateLevelConfig(
                L6ConfigPath,
                "level_06",
                "LEVEL 6: KONVOY VE PİYADE PUSU",
                "Level06_ConvoyInfantry",
                "Level07_CombinedArms",
                LevelCameraPolicy.Toggleable,
                CameraViewMode.FirstPerson,
                new[] { rpgData, akData },
                0,
                "2 aracı ve 5 düşman askerini etkisiz hale getir.",
                7,
                3f);

            CreateOrUpdateLevelConfig(
                L7ConfigPath,
                "level_07",
                "LEVEL 7: KONVOY + HELİKOPTER",
                "Level07_CombinedArms",
                "Level08_HangarRaid",
                LevelCameraPolicy.Toggleable,
                CameraViewMode.FirstPerson,
                new[] { rpgL7Data, akData },
                0,
                "Konvoyu (2 Hummer + Tank) ve helikopteri imha et.",
                4,
                3f);

            CreateOrUpdateLevelConfig(
                L8ConfigPath,
                "level_08",
                "LEVEL 8: HANGAR BASKINI",
                "Level08_HangarRaid",
                "",
                LevelCameraPolicy.Toggleable,
                CameraViewMode.FirstPerson,
                new[] { akData, pistolData },
                0,
                "Avlu + Hangar: 8 Asker",
                8,
                3f);

            AssetDatabase.SaveAssets();
        }

        private static void UpgradeExistingPlayableScenes()
        {
            string[] existingScenes =
            {
                L1ScenePath, L2ScenePath, L3ScenePath, L4ScenePath, L5ScenePath, SandboxScenePath
            };

            foreach (string path in existingScenes)
            {
                if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), path)))
                    continue;

                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                PlayerMotor motor = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
                if (!motor)
                    continue;

                GameObject playerGo = motor.gameObject;
                if (!playerGo.TryGetComponent<HealthComponent>(out HealthComponent hc))
                {
                    hc = playerGo.AddComponent<HealthComponent>();
                    WireField(hc, "maxHealth", 100f);
                }

                MissionManager mm = UnityEngine.Object.FindAnyObjectByType<MissionManager>();
                if (mm)
                {
                    WireField(mm, "playerMotor", motor);
                    WireField(mm, "playerHealth", hc);
                    BuildLevelHudAndTouchCanvas(playerGo, mm);
                }
                else
                {
                    // Sandbox has no MissionManager: upgrade its PlayerHudController without adding MissionHUD
                    BuildSandboxHudUpgrade(playerGo);
                }

                EditorSceneManager.SaveScene(scene, path);
            }
        }

        private static void BuildSandboxHudUpgrade(GameObject playerGo)
        {
            PlayerHudController hudCtrl = UnityEngine.Object.FindAnyObjectByType<PlayerHudController>();
            if (!hudCtrl)
                return;

            HealthComponent hc = playerGo.GetComponent<HealthComponent>();
            WireField(hudCtrl, "playerHealth", hc);

            if (!hudCtrl.transform.Find("PlayerHPBar"))
                CreatePlayerHealthWidgets(hudCtrl.transform, hudCtrl);
        }

        private static void BuildLevel06()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(L6ConfigPath);
            GameObject audioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
            GameObject soldierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemySoldierPrefabPath);
            GameObject muzzleVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab");
            GameObject trailVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_RocketTrail.prefab");
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab");
            GameObject wreckSmokeVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_WreckSmoke.prefab");
            WeaponData rpgData = AssetDatabase.LoadAssetAtPath<WeaponData>(RpgDataPath);
            WeaponData akData = AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath);

            SetupEnvironmentLighting(new Color(0.48f, 0.50f, 0.54f, 1f));
            PrefabUtility.InstantiatePrefab(audioPrefab);

            Material coverMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Sandbox_Cover.mat");
            Material roadMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Convoy_Road.mat");
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Desert_Ground.mat");

            GameObject env = new GameObject("Environment");
            CreateBox("AmbushValleyGround", env.transform, new Vector3(0f, -0.5f, 22f), new Vector3(170f, 1f, 150f), groundMat);
            CreateBox("ConvoyRoadStrip", env.transform, new Vector3(0f, 0.01f, 26f), new Vector3(160f, 0.04f, 9f), roadMat);

            // Slight elevated ambush ridge overlooking road + ramps so NavMesh connects seamlessly
            CreateBox("PlayerRidge", env.transform, new Vector3(0f, 1.0f, -1f), new Vector3(16f, 2.0f, 9f), coverMat);
            GameObject ramp = CreateBox("PlayerRidgeRamp", env.transform, new Vector3(0f, 0.9f, 5.2f), new Vector3(12f, 0.4f, 5.5f), roadMat);
            ramp.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
            CreateBox("PlayerCoverWall_L", env.transform, new Vector3(-4.2f, 2.45f, 2.6f), new Vector3(3.2f, 0.9f, 0.6f), coverMat);
            CreateBox("PlayerCoverWall_R", env.transform, new Vector3(4.2f, 2.45f, 2.6f), new Vector3(3.2f, 0.9f, 0.6f), coverMat);

            // Enemy forward cover clusters near convoy road
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab", env.transform, new Vector3(-7f, 0f, 18f), Quaternion.Euler(0f, 15f, 0f));
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab", env.transform, new Vector3(8f, 0f, 19f), Quaternion.Euler(0f, -15f, 0f));
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab", env.transform, new Vector3(-11f, 0f, 22f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab", env.transform, new Vector3(11f, 0f, 32f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Buildings/Watchtower_001.prefab", env.transform, new Vector3(24f, 0f, 40f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 1.prefab", env.transform, new Vector3(-28f, 0f, 48f), Quaternion.identity);

            // Bake NavMesh for Infantry AI on ground + covers
            NavMeshSurface navSurface = env.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.All;
            navSurface.BuildNavMesh();

            SplineContainer spline = CreateSpline("ConvoySpline", closed: false, new[]
            {
                new Vector3(-60f, 0f, 26f),
                new Vector3(-22f, 0f, 25f),
                new Vector3(0f, 0f, 26f),
                new Vector3(24f, 0f, 27f),
                new Vector3(62f, 0f, 26f)
            });

            GameObject convoyRoot = new GameObject("Convoy");
            SpawnConvoyVehicle("Convoy_Hummer_01", HummerPrefabPath, convoyRoot.transform, spline, 0.28f, 4.6f, 100f, 2500f, 0.65f, 1.0f, 1.0f, "Hummer 1", wreckSmokeVfx);
            SpawnConvoyVehicle("Convoy_Hummer_02", HummerPrefabPath, convoyRoot.transform, spline, 0.14f, 4.6f, 100f, 2500f, 0.65f, 1.0f, 1.0f, "Hummer 2", wreckSmokeVfx);

            // 5 Infantry Escorts around ambush zone
            GameObject enemiesRoot = new GameObject("Enemies");
            Vector3[] soldierSpawns =
            {
                new Vector3(-7.5f, 0.05f, 16.5f),
                new Vector3(8.5f, 0.05f, 17.2f),
                new Vector3(-13f, 0.05f, 23.5f),
                new Vector3(12f, 0.05f, 33.5f),
                new Vector3(0.5f, 0.05f, 31.5f)
            };
            for (int i = 0; i < soldierSpawns.Length; i++)
            {
                SpawnSoldier($"EnemySoldier_{i + 1:00}", soldierPrefab, enemiesRoot.transform, soldierSpawns[i], 180f, i % 2 == 0 ? 6f : 0f);
            }

            GameObject player = InstantiatePlayerForLevel(new Vector3(0f, 2.0f, 0.8f), Quaternion.identity, muzzleVfx, trailVfx, explosionVfx);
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
            WireField(mm, "playerMotor", player.GetComponent<PlayerMotor>());
            WireField(mm, "playerHealth", player.GetComponent<HealthComponent>());

            BuildLevelHudAndTouchCanvas(player, mm);
            EditorSceneManager.SaveScene(scene, L6ScenePath);
        }

        private static void BuildLevel07()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(L7ConfigPath);
            GameObject audioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
            GameObject heliPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeliPrefabPath);
            GameObject muzzleVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab");
            GameObject trailVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_RocketTrail.prefab");
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab");
            GameObject wreckSmokeVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_WreckSmoke.prefab");
            WeaponData rpgL7Data = AssetDatabase.LoadAssetAtPath<WeaponData>(RpgL7DataPath);
            WeaponData akData = AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath);

            SetupEnvironmentLighting(new Color(0.45f, 0.48f, 0.53f, 1f));
            PrefabUtility.InstantiatePrefab(audioPrefab);

            Material coverMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Sandbox_Cover.mat");
            Material roadMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Convoy_Road.mat");
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Desert_Ground.mat");

            GameObject env = new GameObject("Environment");
            CreateBox("CanyonGround", env.transform, new Vector3(0f, -0.5f, 34f), new Vector3(240f, 1f, 220f), groundMat);
            CreateBox("ConvoyRoadStrip", env.transform, new Vector3(0f, 0.01f, 30f), new Vector3(190f, 0.04f, 10f), roadMat);

            CreateBox("AmbushRidge", env.transform, new Vector3(0f, 2.0f, -2f), new Vector3(22f, 4.0f, 14f), coverMat);
            CreateBox("RidgeFloor", env.transform, new Vector3(0f, 4.01f, -2f), new Vector3(20f, 0.04f, 12f), roadMat);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab", env.transform, new Vector3(0f, 3.68f, 3.6f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Buildings/Radiostation_001.prefab", env.transform, new Vector3(-34f, 0f, 52f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 1.prefab", env.transform, new Vector3(36f, 0f, 64f), Quaternion.identity);

            SplineContainer roadSpline = CreateSpline("GroundConvoySpline", closed: false, new[]
            {
                new Vector3(-76f, 0f, 30f),
                new Vector3(-30f, 0f, 28f),
                new Vector3(0f, 0f, 30f),
                new Vector3(32f, 0f, 32f),
                new Vector3(82f, 0f, 30f),
                new Vector3(130f, 0f, 30f)
            });

            GameObject convoyRoot = new GameObject("Convoy");
            SpawnConvoyVehicle("Convoy_Hummer_01", HummerPrefabPath, convoyRoot.transform, roadSpline, 0.30f, 4.5f, 100f, 2500f, 0.65f, 1.0f, 1.0f, "Hummer 1", wreckSmokeVfx);
            SpawnConvoyVehicle("Convoy_Tank_01", TankPrefabPath, convoyRoot.transform, roadSpline, 0.17f, 4.0f, 200f, 6500f, 0.35f, 0.55f, 0.9f, "Tank", wreckSmokeVfx);
            SpawnConvoyVehicle("Convoy_Hummer_02", HummerPrefabPath, convoyRoot.transform, roadSpline, 0.05f, 4.5f, 100f, 2500f, 0.65f, 1.0f, 1.0f, "Hummer 2", wreckSmokeVfx);

            // Air support Helicopter patrolling over the convoy valley
            SplineContainer heliSpline = CreateSpline("HelicopterPatrolSpline", closed: true, new[]
            {
                new Vector3(-42f, 20f, 34f),
                new Vector3(0f, 22f, 26f),
                new Vector3(42f, 21f, 36f),
                new Vector3(0f, 23f, 48f)
            });

            GameObject heliGo = heliPrefab
                ? (GameObject)PrefabUtility.InstantiatePrefab(heliPrefab)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);
            heliGo.name = "Target_Helicopter_001";
            if (heliGo.GetComponentInChildren<Collider>() == null)
            {
                BoxCollider bc = heliGo.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 1.8f, 0f);
                bc.size = new Vector3(4.2f, 3.6f, 10.5f);
            }

            AirTarget heliAir = heliGo.AddComponent<AirTarget>();
            WireField(heliAir, "targetDisplayName", "Escort Helikopter");
            WireField(heliAir, "movementMode", (int)AirMovementMode.SplineFlight);
            WireField(heliAir, "endOfPathBehavior", (int)AirEndBehavior.Loop);
            WireField(heliAir, "splineContainer", heliSpline);
            WireField(heliAir, "startNormalizedT", 0.1f);
            WireField(heliAir, "speed", 11f);
            WireField(heliAir, "maxHealth", 260f);
            WireField(heliAir, "bulletMultiplier", 1f);
            WireField(heliAir, "rocketMultiplier", 2.4f);
            WireField(heliAir, "explosionMultiplier", 2.2f);
            WireField(heliAir, "generousHitRadius", 3.8f);
            WireField(heliAir, "wreckSmokeVfxPrefab", wreckSmokeVfx);
            WireField(heliAir, "crashExplosionVfxPrefab", explosionVfx);

            Transform bladeMain = FindChildRecursive(heliGo.transform, "Blade_001");
            Transform bladeTail = FindChildRecursive(heliGo.transform, "Blade_002");
            List<AirTarget.RotorSpinEntry> rotors = new List<AirTarget.RotorSpinEntry>();
            if (bladeMain) rotors.Add(new AirTarget.RotorSpinEntry { rotor = bladeMain, localAxis = Vector3.up, degreesPerSecond = 1150f });
            if (bladeTail) rotors.Add(new AirTarget.RotorSpinEntry { rotor = bladeTail, localAxis = Vector3.right, degreesPerSecond = 1480f });
            WireRotors(heliAir, rotors.ToArray());

            GameObject player = InstantiatePlayerForLevel(new Vector3(0f, 4.0f, 2.2f), Quaternion.identity, muzzleVfx, trailVfx, explosionVfx);
            ConfigurePlayerLoadout(
                player,
                new[]
                {
                    new SlotSpec("Weapon_RPG7", RpgPrefabPath, rpgL7Data, 1, new Vector3(0.24f, -0.22f, 0.42f), Vector3.zero, Vector3.one, new Vector3(0f, 0.05f, 0.72f)),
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
            WireField(mm, "playerMotor", player.GetComponent<PlayerMotor>());
            WireField(mm, "playerHealth", player.GetComponent<HealthComponent>());

            BuildLevelHudAndTouchCanvas(player, mm);
            EditorSceneManager.SaveScene(scene, L7ScenePath);
        }

        private static void BuildLevel08()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(L8ConfigPath);
            GameObject audioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
            GameObject soldierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemySoldierPrefabPath);
            GameObject muzzleVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab");
            GameObject trailVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_RocketTrail.prefab");
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab");
            WeaponData akData = AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath);
            WeaponData pistolData = AssetDatabase.LoadAssetAtPath<WeaponData>(PistolDataPath);

            SetupEnvironmentLighting(new Color(0.46f, 0.49f, 0.54f, 1f));
            PrefabUtility.InstantiatePrefab(audioPrefab);

            Material floorMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Hangar_Floor.mat", new Color(0.28f, 0.30f, 0.32f, 1f), 0.18f);
            Material wallMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Hangar_Wall.mat", new Color(0.36f, 0.38f, 0.35f, 1f), 0.22f);
            Material roofMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Hangar_Roof.mat", new Color(0.22f, 0.24f, 0.26f, 1f), 0.28f);
            Material trimMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Hangar_Trim.mat", new Color(0.75f, 0.45f, 0.14f, 1f), 0.2f);
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Desert_Ground.mat");

            GameObject env = new GameObject("Environment");
            CreateBox("OuterTerrain", env.transform, new Vector3(0f, -0.52f, 14f), new Vector3(130f, 1f, 130f), groundMat);

            // ProBuilder Courtyard Apron + Enterable Hangar Structure (Width 24m, Length 26m, Center Z = 25m -> Front z=12m, Back z=38m)
            GameObject hangarRoot = new GameObject("ProBuilder_MilitaryHangar");
            hangarRoot.transform.SetParent(env.transform, false);

            // Continuous concrete apron + hangar interior floor (z = -20 to +40)
            CreateProBuilderBlock("ConcreteApronFloor", hangarRoot.transform, new Vector3(0f, -0.25f, 10f), new Vector3(36f, 0.5f, 60f), floorMat);

            // Hangar Side Walls & Back Wall (height = 7.5m, wall thickness = 0.8m)
            CreateProBuilderBlock("HangarWall_Left", hangarRoot.transform, new Vector3(-12f, 3.75f, 25f), new Vector3(0.8f, 7.5f, 26f), wallMat);
            CreateProBuilderBlock("HangarWall_Right", hangarRoot.transform, new Vector3(12f, 3.75f, 25f), new Vector3(0.8f, 7.5f, 26f), wallMat);
            CreateProBuilderBlock("HangarWall_Back", hangarRoot.transform, new Vector3(0f, 3.75f, 38f), new Vector3(24.8f, 7.5f, 0.8f), wallMat);

            // Front Hangar Facade with WIDE 10m x 5.2m enterable doorway (x = -5 to +5 open!)
            CreateProBuilderBlock("HangarFront_Left", hangarRoot.transform, new Vector3(-8.5f, 3.75f, 12f), new Vector3(7.8f, 7.5f, 0.8f), wallMat);
            CreateProBuilderBlock("HangarFront_Right", hangarRoot.transform, new Vector3(8.5f, 3.75f, 12f), new Vector3(7.8f, 7.5f, 0.8f), wallMat);
            CreateProBuilderBlock("HangarFront_DoorHeader", hangarRoot.transform, new Vector3(0f, 6.35f, 12f), new Vector3(10.0f, 2.3f, 0.9f), trimMat);

            // Hangar Roof
            CreateProBuilderBlock("HangarRoof", hangarRoot.transform, new Vector3(0f, 7.75f, 25f), new Vector3(25.6f, 0.5f, 27.2f), roofMat);

            // Interior ceiling lights so inside of hangar has clear tactical contrast
            for (int lz = 18; lz <= 32; lz += 14)
            {
                GameObject ptGo = new GameObject($"HangarCeilingLight_{lz}");
                ptGo.transform.SetParent(hangarRoot.transform, false);
                ptGo.transform.position = new Vector3(0f, 6.6f, lz);
                Light pt = ptGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.range = 28f;
                pt.intensity = 18f;
                pt.color = new Color(1f, 0.94f, 0.82f, 1f);
            }

            // Courtyard & Hangar Interior Cover Props
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab", env.transform, new Vector3(-3.2f, 0f, -7.5f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab", env.transform, new Vector3(4.5f, 0f, 1.5f), Quaternion.Euler(0f, -20f, 0f));
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab", env.transform, new Vector3(-5.5f, 0f, 3.5f), Quaternion.identity);

            // Interior hangar cover crates & barriers
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab", env.transform, new Vector3(-5.5f, 0f, 19f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab", env.transform, new Vector3(5.5f, 0f, 21f), Quaternion.Euler(0f, 30f, 0f));
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab", env.transform, new Vector3(0f, 0f, 25f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab", env.transform, new Vector3(-6.5f, 0f, 31f), Quaternion.Euler(0f, -15f, 0f));
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab", env.transform, new Vector3(6.2f, 0f, 32f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Hummer_003.prefab", env.transform, new Vector3(6.8f, 0f, 26f), Quaternion.Euler(0f, -110f, 0f));

            // Courtyard perimeter props
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Buildings/Watchtower_001.prefab", env.transform, new Vector3(-16f, 0f, 6f), Quaternion.Euler(0f, 25f, 0f));
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Buildings/Barracks_001.prefab", env.transform, new Vector3(20f, 0f, -2f), Quaternion.Euler(0f, -65f, 0f));

            // Bake unified indoor/outdoor NavMesh
            NavMeshSurface navSurface = env.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.All;
            navSurface.BuildNavMesh();

            // 8 Soldiers: 3 Courtyard Guards + 5 Interior Hangar Defenders
            GameObject enemiesRoot = new GameObject("HangarGarrison");
            Vector3[] soldierSpawns =
            {
                // Courtyard (3)
                new Vector3(-6.2f, 0.05f, 5.2f),
                new Vector3(5.2f, 0.05f, 3.2f),
                new Vector3(0f, 0.05f, 9.5f),
                // Inside Hangar (5)
                new Vector3(-5.8f, 0.05f, 20.8f),
                new Vector3(5.8f, 0.05f, 22.8f),
                new Vector3(0.2f, 0.05f, 26.8f),
                new Vector3(-6.8f, 0.05f, 33.0f),
                new Vector3(6.4f, 0.05f, 33.8f)
            };

            for (int i = 0; i < soldierSpawns.Length; i++)
            {
                SpawnSoldier($"EnemySoldier_{i + 1:00}", soldierPrefab, enemiesRoot.transform, soldierSpawns[i], 180f, i < 3 ? 4f : 0f);
            }

            // Player starts in courtyard facing open hangar doorway (+Z)
            GameObject player = InstantiatePlayerForLevel(new Vector3(0f, 0f, -11f), Quaternion.identity, muzzleVfx, trailVfx, explosionVfx);
            ConfigurePlayerLoadout(
                player,
                new[]
                {
                    new SlotSpec("Weapon_AK74", AkPrefabPath, akData, 1, new Vector3(0.24f, -0.22f, 0.45f), Vector3.zero, Vector3.one, new Vector3(0f, 0.05f, 0.55f)),
                    new SlotSpec("Weapon_M1911", PistolPrefabPath, pistolData, 2, new Vector3(0.22f, -0.20f, 0.42f), Vector3.zero, Vector3.one, new Vector3(0f, 0.04f, 0.25f))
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
            WireField(mm, "playerMotor", player.GetComponent<PlayerMotor>());
            WireField(mm, "playerHealth", player.GetComponent<HealthComponent>());

            BuildLevelHudAndTouchCanvas(player, mm);
            EditorSceneManager.SaveScene(scene, L8ScenePath);
        }

        private static GameObject CreateProBuilderBlock(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.localPosition = pos;
            pb.ToMesh();
            pb.Refresh();

            Renderer r = pb.GetComponent<Renderer>();
            if (r && mat)
                r.sharedMaterial = mat;

            if (!pb.TryGetComponent<MeshCollider>(out _))
                pb.gameObject.AddComponent<MeshCollider>();

            return pb.gameObject;
        }

        private static void SpawnSoldier(string name, GameObject prefab, Transform parent, Vector3 pos, float yaw, float patrolWidth)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            if (patrolWidth > 0.5f)
            {
                GameObject wpA = new GameObject($"{name}_WP_A");
                wpA.transform.SetParent(parent, false);
                wpA.transform.position = pos + new Vector3(-patrolWidth * 0.5f, 0f, 0f);

                GameObject wpB = new GameObject($"{name}_WP_B");
                wpB.transform.SetParent(parent, false);
                wpB.transform.position = pos + new Vector3(patrolWidth * 0.5f, 0f, 0f);

                EnemySoldierAI ai = go.GetComponent<EnemySoldierAI>();
                SerializedObject so = new SerializedObject(ai);
                SerializedProperty prop = so.FindProperty("patrolWaypoints");
                prop.ClearArray();
                prop.InsertArrayElementAtIndex(0);
                prop.GetArrayElementAtIndex(0).objectReferenceValue = wpA.transform;
                prop.InsertArrayElementAtIndex(1);
                prop.GetArrayElementAtIndex(1).objectReferenceValue = wpB.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildMainMenu()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject camGo = new GameObject("Main Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.08f, 0.11f, 1f);
            camGo.tag = "MainCamera";

            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            GameObject canvasGo = new GameObject("MainMenuCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            GameObject safeRoot = CreateUiRect("SafeAreaRoot", canvasGo.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            Image bg = safeRoot.AddComponent<Image>();
            bg.color = new Color(0.07f, 0.09f, 0.12f, 1f);
            bg.raycastTarget = false;

            CreateHudText("GameTitle", safeRoot.transform, new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(1400f, 84f), "MOBILE TACTICAL FPS", 58f, TextAlignmentOptions.Center, new Color(0.96f, 0.80f, 0.24f, 1f));
            CreateHudText("GameSubtitle", safeRoot.transform, new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(1200f, 44f), "8 BÖLÜMLÜK TAKTİK HAREKAT  •  BÖLÜM SEÇİMİ", 26f, TextAlignmentOptions.Center, new Color(0.80f, 0.85f, 0.90f, 1f));

            GameObject gridGo = CreateUiRect("LevelGrid", safeRoot.transform);
            RectTransform gridRt = gridGo.GetComponent<RectTransform>();
            gridRt.anchorMin = new Vector2(0.5f, 0.5f);
            gridRt.anchorMax = new Vector2(0.5f, 0.5f);
            gridRt.pivot = new Vector2(0.5f, 0.5f);
            gridRt.anchoredPosition = new Vector2(0f, -40f);
            gridRt.sizeDelta = new Vector2(1660f, 680f);

            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(390f, 290f);
            grid.spacing = new Vector2(28f, 32f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.childAlignment = TextAnchor.MiddleCenter;

            (string sceneName, string title, string desc, Color accent)[] levels =
            {
                ("Level01_MineAmbush", "1. MAYIN PUSU", "3 konvoy aracına uzaktan\nkumandalı mayın kur & patlat", new Color(0.82f, 0.44f, 0.14f, 1f)),
                ("Level02_RpgConvoy", "2. RPG KONVOY", "RPG-7 ile zırhlı tank\nve Hummer konvoyunu kes", new Color(0.76f, 0.34f, 0.20f, 1f)),
                ("Level03_DroneDefense", "3. DRONE SAVUNMA", "3 keşif dronunu AK-74 ile\nüsse yaklaşmadan düşür", new Color(0.22f, 0.56f, 0.78f, 1f)),
                ("Level04_HelicopterDown", "4. HELİKOPTER", "Saldırı helikopterini\nkaçmadan RPG / ateşle vur", new Color(0.32f, 0.52f, 0.68f, 1f)),
                ("Level05_BixiAntiAir", "5. BIXI HAVA SAVUNMA", "M2 .50 uçaksavarla gökyüzünde\n2 savaş uçağını indir", new Color(0.58f, 0.36f, 0.72f, 1f)),
                ("Level06_ConvoyInfantry", "6. PİYADE + KONVOY", "2 konvoy aracı ve pusu\npiyade mangasını temizle", new Color(0.68f, 0.48f, 0.18f, 1f)),
                ("Level07_CombinedArms", "7. KARMA HAREKAT", "Konvoyu kes ve hava desteği\nhelikopterini aynı anda düşür", new Color(0.75f, 0.26f, 0.26f, 1f)),
                ("Level08_HangarRaid", "8. HANGAR BASKINI", "Avluda ve hangar içindeki\n8 düşman askerini temizle", new Color(0.24f, 0.64f, 0.40f, 1f))
            };

            MainMenuController menuCtrl = safeRoot.AddComponent<MainMenuController>();
            SerializedObject menuSo = new SerializedObject(menuCtrl);
            SerializedProperty bindingsProp = menuSo.FindProperty("levelButtons");
            bindingsProp.ClearArray();

            for (int i = 0; i < levels.Length; i++)
            {
                var lvl = levels[i];
                GameObject card = CreateUiRect($"LevelButton_{i + 1:00}", gridGo.transform);
                Image cardBg = card.AddComponent<Image>();
                cardBg.color = new Color(0.12f, 0.15f, 0.19f, 0.96f);

                Button btn = card.AddComponent<Button>();
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
                cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                btn.colors = cb;

                // Top accent bar on card
                GameObject stripe = CreateUiRect("AccentStripe", card.transform);
                RectTransform stRt = stripe.GetComponent<RectTransform>();
                stRt.anchorMin = new Vector2(0f, 1f);
                stRt.anchorMax = new Vector2(1f, 1f);
                stRt.pivot = new Vector2(0.5f, 1f);
                stRt.sizeDelta = new Vector2(0f, 10f);
                Image stImg = stripe.AddComponent<Image>();
                stImg.color = lvl.accent;
                stImg.raycastTarget = false;

                CreateHudText("Title", card.transform, new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(350f, 52f), lvl.title, 26f, TextAlignmentOptions.Top, Color.white);
                CreateHudText("Description", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(340f, 110f), lvl.desc, 20f, TextAlignmentOptions.Center, new Color(0.82f, 0.86f, 0.90f, 1f));

                GameObject playPill = CreateUiRect("PlayBadge", card.transform);
                RectTransform ppRt = playPill.GetComponent<RectTransform>();
                ppRt.anchorMin = new Vector2(0.5f, 0f);
                ppRt.anchorMax = new Vector2(0.5f, 0f);
                ppRt.pivot = new Vector2(0.5f, 0f);
                ppRt.anchoredPosition = new Vector2(0f, 20f);
                ppRt.sizeDelta = new Vector2(210f, 44f);
                Image ppImg = playPill.AddComponent<Image>();
                ppImg.color = lvl.accent;
                ppImg.raycastTarget = false;
                CreateHudText("PlayText", playPill.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 40f), "BAŞLAT", 22f, TextAlignmentOptions.Center, Color.white);

                bindingsProp.InsertArrayElementAtIndex(i);
                SerializedProperty elem = bindingsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("sceneName").stringValue = lvl.sceneName;
                elem.FindPropertyRelative("button").objectReferenceValue = btn;
            }

            menuSo.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
        }

        private static void SpawnConvoyVehicle(
            string name,
            string prefabPath,
            Transform parent,
            SplineContainer spline,
            float startT,
            float speed,
            float hp,
            float mass,
            float bulletMult,
            float blastMult,
            float rocketMult,
            string displayName,
            GameObject wreckSmokeVfx)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;

            if (!go.TryGetComponent<Rigidbody>(out Rigidbody rb))
                rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            if (!go.TryGetComponent<ConvoyVehicle>(out ConvoyVehicle cv))
                cv = go.AddComponent<ConvoyVehicle>();
            WireField(cv, "splinePath", spline);
            WireField(cv, "startProgressOffset", startT);
            WireField(cv, "moveSpeed", speed);
            WireField(cv, "endOfPathBehavior", (int)FpsGame.Gameplay.EndOfPathBehavior.EscapeAndFail);
            WireField(cv, "targetDisplayName", displayName);
            WireField(cv, "maxHealth", hp);
            WireField(cv, "vehicleMass", mass);
            WireField(cv, "blastResponse", mass > 4000f ? 0.35f : 0.65f);
            WireField(cv, "bulletDamageMultiplier", bulletMult);
            WireField(cv, "explosionDamageMultiplier", blastMult);
            WireField(cv, "rocketDamageMultiplier", rocketMult);
            WireField(cv, "wreckSmokePrefab", wreckSmokeVfx);
        }

        private static SplineContainer CreateSpline(string name, bool closed, Vector3[] worldPoints)
        {
            GameObject splineGo = new GameObject(name);
            SplineContainer container = splineGo.AddComponent<SplineContainer>();
            Spline spline = container.Spline;
            spline.Clear();
            spline.Closed = closed;

            for (int i = 0; i < worldPoints.Length; i++)
                spline.Add(new BezierKnot(new float3(worldPoints[i].x, worldPoints[i].y, worldPoints[i].z)), TangentMode.AutoSmooth);

            return container;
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

            if (!player.TryGetComponent<HealthComponent>(out HealthComponent hc))
                hc = player.AddComponent<HealthComponent>();
            WireField(hc, "maxHealth", 100f);

            if (!player.TryGetComponent<MinePlantingController>(out MinePlantingController mineCtrl))
                mineCtrl = player.AddComponent<MinePlantingController>();
            WireField(mineCtrl, "inputSourceBehaviour", player.GetComponent<CombinedPlayerInputSource>());
            WireField(mineCtrl, "weaponSwitcher", player.GetComponent<WeaponSwitcher>());
            WireField(mineCtrl, "cameraController", player.GetComponent<CameraModeController>());
            WireField(mineCtrl, "playerMotor", player.GetComponent<PlayerMotor>());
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

        private static void BuildLevelHudAndTouchCanvas(GameObject playerGo, MissionManager missionManager)
        {
            foreach (EventSystem existing in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(c.gameObject);

            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            GameObject canvasGo = new GameObject("GameHudCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Red Damage Vignette Overlay (edge-safe non-raycast)
            GameObject dmgOverlayGo = CreateUiRect("DamageOverlay", canvasGo.transform);
            StretchFull(dmgOverlayGo.GetComponent<RectTransform>());
            Image dmgImg = dmgOverlayGo.AddComponent<Image>();
            dmgImg.color = new Color(0.85f, 0.08f, 0.08f, 0.65f);
            dmgImg.raycastTarget = false;
            CanvasGroup dmgGroup = dmgOverlayGo.AddComponent<CanvasGroup>();
            dmgGroup.alpha = 0f;
            dmgGroup.blocksRaycasts = false;
            dmgGroup.interactable = false;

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

            TouchButton interactBtn = CreateTouchButton("InteractButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-190f, 560f), new Vector2(175f, 95f), "MEVZİ / ÇIK", new Color(0.18f, 0.65f, 0.42f, 0.82f), false);
            interactBtn.gameObject.SetActive(false);

            TouchButton switchBtn = CreateTouchButton("SwitchWeaponButton", touchRoot.transform, new Vector2(1f, 1f), new Vector2(-150f, -150f), new Vector2(160f, 80f), "SWITCH", new Color(0.2f, 0.2f, 0.22f, 0.55f), false);
            TouchButton camBtn = CreateTouchButton("CameraToggleButton", touchRoot.transform, new Vector2(0f, 1f), new Vector2(150f, -170f), new Vector2(160f, 70f), "FPS/TPS", new Color(0.2f, 0.2f, 0.22f, 0.55f), false);

            WireField(touchInput, "touchControlsRoot", touchRoot);
            WireField(touchInput, "moveJoystick", joystick);
            WireField(touchInput, "touchLookArea", lookArea);
            WireField(touchInput, "fireButton", fireBtn);
            WireField(touchInput, "aimButton", aimBtn);
            WireField(touchInput, "reloadButton", reloadBtn);
            WireField(touchInput, "crouchButton", crouchBtn);
            WireField(touchInput, "detonateButton", detonateBtn);
            WireField(touchInput, "interactButton", interactBtn);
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

            TMP_Text camText = CreateHudText("CameraModeText", hudRoot.transform, new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(360f, 40f), "CAM: FPS", 24f, TextAlignmentOptions.TopLeft, new Color(0.95f, 0.9f, 0.3f, 1f));
            TMP_Text weaponText = CreateHudText("WeaponNameText", hudRoot.transform, new Vector2(1f, 0f), new Vector2(-24f, 76f), new Vector2(440f, 42f), "WEAPON", 26f, TextAlignmentOptions.BottomRight, Color.white);
            TMP_Text ammoText = CreateHudText("AmmoText", hudRoot.transform, new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(460f, 52f), "0 / 0", 32f, TextAlignmentOptions.BottomRight, new Color(1f, 0.88f, 0.25f, 1f));

            WireField(hudCtrl, "weaponController", playerGo.GetComponent<WeaponController>());
            WireField(hudCtrl, "weaponSwitcher", playerGo.GetComponent<WeaponSwitcher>());
            WireField(hudCtrl, "cameraController", playerGo.GetComponent<CameraModeController>());
            WireField(hudCtrl, "playerMotor", playerGo.GetComponent<PlayerMotor>());
            WireField(hudCtrl, "mineController", playerGo.GetComponent<MinePlantingController>());
            WireField(hudCtrl, "playerHealth", playerGo.GetComponent<HealthComponent>());
            WireField(hudCtrl, "crosshairRoot", chRt);
            WireField(hudCtrl, "hitmarkerGraphic", hitImg);
            WireField(hudCtrl, "weaponNameText", weaponText);
            WireField(hudCtrl, "ammoText", ammoText);
            WireField(hudCtrl, "cameraModeText", camText);
            WireField(hudCtrl, "damageOverlayGroup", dmgGroup);

            CreatePlayerHealthWidgets(hudRoot.transform, hudCtrl);

            // Mission HUD Bar + Result Panel + Top Menu Button
            GameObject missionHudGo = CreateUiRect("MissionHUD", safeRoot.transform);
            StretchFull(missionHudGo.GetComponent<RectTransform>());
            MissionHudController missionHud = missionHudGo.AddComponent<MissionHudController>();

            GameObject topBar = CreateUiRect("TopObjectiveBar", missionHudGo.transform);
            RectTransform barRt = topBar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.5f, 1f);
            barRt.anchorMax = new Vector2(0.5f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = new Vector2(0f, -18f);
            barRt.sizeDelta = new Vector2(760f, 96f);
            Image barBg = topBar.AddComponent<Image>();
            barBg.color = new Color(0.06f, 0.08f, 0.1f, 0.72f);
            barBg.raycastTarget = false;

            TMP_Text titleTxt = CreateHudText("MissionTitle", topBar.transform, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(720f, 34f), "MISSION", 22f, TextAlignmentOptions.Top, new Color(0.95f, 0.82f, 0.28f, 1f));
            TMP_Text progTxt = CreateHudText("ObjectiveProgress", topBar.transform, new Vector2(0f, 0f), new Vector2(22f, 12f), new Vector2(300f, 38f), "HEDEFLER: 0 / 0", 24f, TextAlignmentOptions.BottomLeft, Color.white);
            TMP_Text resTxt = CreateHudText("ResourceText", topBar.transform, new Vector2(1f, 0f), new Vector2(-22f, 12f), new Vector2(400f, 38f), string.Empty, 22f, TextAlignmentOptions.BottomRight, new Color(0.8f, 0.94f, 1f, 1f));

            Button topMenuBtn = CreateAnchoredMenuButton("TopMenuButton", missionHudGo.transform, new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(160f, 54f), "MENÜ [M]", new Color(0.18f, 0.22f, 0.28f, 0.85f));

            GameObject heatRoot = CreateUiRect("HeatBarRoot", missionHudGo.transform);
            RectTransform heatRootRt = heatRoot.GetComponent<RectTransform>();
            heatRootRt.anchorMin = new Vector2(0.5f, 0f);
            heatRootRt.anchorMax = new Vector2(0.5f, 0f);
            heatRootRt.pivot = new Vector2(0.5f, 0f);
            heatRootRt.anchoredPosition = new Vector2(0f, 90f);
            heatRootRt.sizeDelta = new Vector2(360f, 22f);
            Image heatBg = heatRoot.AddComponent<Image>();
            heatBg.color = new Color(0.08f, 0.08f, 0.10f, 0.8f);
            heatBg.raycastTarget = false;

            GameObject heatFillGo = CreateUiRect("HeatBarFill", heatRoot.transform);
            RectTransform hfRt = heatFillGo.GetComponent<RectTransform>();
            hfRt.anchorMin = Vector2.zero;
            hfRt.anchorMax = new Vector2(0f, 1f);
            hfRt.offsetMin = Vector2.zero;
            hfRt.offsetMax = Vector2.zero;
            Image heatFill = heatFillGo.AddComponent<Image>();
            heatFill.color = new Color(0.95f, 0.78f, 0.18f, 1f);
            heatFill.raycastTarget = false;
            heatRoot.SetActive(false);

            TMP_Text promptTxt = CreateHudText("InteractionPromptText", missionHudGo.transform, new Vector2(0.5f, 0f), new Vector2(0f, 126f), new Vector2(480f, 40f), "[E] MEVZİ", 24f, TextAlignmentOptions.Center, new Color(0.45f, 0.96f, 0.65f, 1f));
            promptTxt.gameObject.SetActive(false);

            GameObject panelGo = CreateUiRect("ResultPanel", missionHudGo.transform);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.sizeDelta = new Vector2(820f, 380f);
            Image panelBg = panelGo.AddComponent<Image>();
            panelBg.color = new Color(0.05f, 0.07f, 0.09f, 0.94f);

            TMP_Text resTitle = CreateHudText("ResultTitle", panelGo.transform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(760f, 64f), "GÖREV TAMAMLANDI", 40f, TextAlignmentOptions.Center, Color.white);
            TMP_Text resReason = CreateHudText("ResultReason", panelGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 24f), new Vector2(740f, 96f), string.Empty, 24f, TextAlignmentOptions.Center, new Color(0.9f, 0.9f, 0.9f, 1f));

            Button restartBtn = CreateMenuButton("RestartButton", panelGo.transform, new Vector2(-240f, -110f), new Vector2(220f, 70f), "TEKRAR DENE", new Color(0.25f, 0.45f, 0.78f, 1f));
            Button menuBtn = CreateMenuButton("MainMenuButton", panelGo.transform, new Vector2(0f, -110f), new Vector2(220f, 70f), "ANA MENÜ", new Color(0.32f, 0.36f, 0.42f, 1f));
            Button nextBtn = CreateMenuButton("NextLevelButton", panelGo.transform, new Vector2(240f, -110f), new Vector2(220f, 70f), "SONRAKİ BÖLÜM", new Color(0.22f, 0.65f, 0.35f, 1f));
            panelGo.SetActive(false);

            WireField(missionHud, "missionManager", missionManager);
            WireField(missionHud, "mineController", playerGo.GetComponent<MinePlantingController>());
            WireField(missionHud, "weaponController", playerGo.GetComponent<WeaponController>());
            WireField(missionHud, "missionTitleText", titleTxt);
            WireField(missionHud, "objectiveProgressText", progTxt);
            WireField(missionHud, "resourceText", resTxt);
            WireField(missionHud, "heatBarRoot", heatRoot);
            WireField(missionHud, "heatBarFill", heatFill);
            WireField(missionHud, "interactionPromptText", promptTxt);
            WireField(missionHud, "resultPanel", panelGo);
            WireField(missionHud, "resultTitleText", resTitle);
            WireField(missionHud, "resultReasonText", resReason);
            WireField(missionHud, "restartButton", restartBtn);
            WireField(missionHud, "nextLevelButton", nextBtn);
            WireField(missionHud, "mainMenuButton", menuBtn);
            WireField(missionHud, "topMenuButton", topMenuBtn);
        }

        private static void CreatePlayerHealthWidgets(Transform hudRoot, PlayerHudController hudCtrl)
        {
            GameObject hpBarBgGo = CreateUiRect("PlayerHPBar", hudRoot);
            RectTransform bgRt = hpBarBgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 1f);
            bgRt.anchorMax = new Vector2(0f, 1f);
            bgRt.pivot = new Vector2(0f, 1f);
            bgRt.anchoredPosition = new Vector2(24f, -72f);
            bgRt.sizeDelta = new Vector2(280f, 34f);
            Image bgImg = hpBarBgGo.AddComponent<Image>();
            bgImg.color = new Color(0.06f, 0.08f, 0.1f, 0.80f);
            bgImg.raycastTarget = false;

            GameObject fillGo = CreateUiRect("Fill", hpBarBgGo.transform);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(3f, 3f);
            fillRt.offsetMax = new Vector2(-3f, -3f);
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.color = new Color(0.24f, 0.85f, 0.36f, 1f);
            fillImg.raycastTarget = false;

            TMP_Text hpTxt = CreateHudText("HPText", hpBarBgGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 32f), "HP: 100", 21f, TextAlignmentOptions.Center, Color.white);

            WireField(hudCtrl, "playerHpText", hpTxt);
            WireField(hudCtrl, "playerHpBarFill", fillImg);
        }

        private static void UpdateBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainMenuScenePath, true),
                new EditorBuildSettingsScene(L1ScenePath, true),
                new EditorBuildSettingsScene(L2ScenePath, true),
                new EditorBuildSettingsScene(L3ScenePath, true),
                new EditorBuildSettingsScene(L4ScenePath, true),
                new EditorBuildSettingsScene(L5ScenePath, true),
                new EditorBuildSettingsScene(L6ScenePath, true),
                new EditorBuildSettingsScene(L7ScenePath, true),
                new EditorBuildSettingsScene(L8ScenePath, true),
                new EditorBuildSettingsScene(SandboxScenePath, true)
            };
        }

        private static void VerifyAll10BuildScenes()
        {
            string[] scenes =
            {
                MainMenuScenePath, L1ScenePath, L2ScenePath, L3ScenePath, L4ScenePath,
                L5ScenePath, L6ScenePath, L7ScenePath, L8ScenePath, SandboxScenePath
            };

            int totalMissing = 0;
            int totalMagenta = 0;
            foreach (string path in scenes)
            {
                Scene s = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int missing = 0;
                int magenta = 0;
                foreach (GameObject root in s.GetRootGameObjects())
                {
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                        if (t.TryGetComponent<Renderer>(out Renderer r) && !(r is ParticleSystemRenderer))
                        {
                            foreach (Material m in r.sharedMaterials)
                            {
                                if (!m || m.shader.name == "Hidden/InternalErrorShader")
                                    magenta++;
                            }
                        }
                    }
                }
                totalMissing += missing;
                totalMagenta += magenta;
                Debug.Log($"[Phase4Verify] Scene={path}, MissingScripts={missing}, MagentaSlots={magenta}");
            }

            if (totalMissing > 0 || totalMagenta > 0)
                throw new Exception($"Scene verification failed! Missing={totalMissing}, Magenta={totalMagenta}");
        }

        private static int CountMeshTriangles(GameObject root)
        {
            int total = 0;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf && mf.sharedMesh)
                    total += mf.sharedMesh.triangles.Length / 3;
            }
            return total;
        }

        private static Transform FindChildRecursive(Transform root, string exactName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, exactName, StringComparison.Ordinal))
                    return t;
            }
            return null;
        }

        private static void WireRotors(AirTarget target, AirTarget.RotorSpinEntry[] entries)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty("spinningRotors");
            prop.ClearArray();
            for (int i = 0; i < entries.Length; i++)
            {
                prop.InsertArrayElementAtIndex(i);
                SerializedProperty elem = prop.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("rotor").objectReferenceValue = entries[i].rotor;
                elem.FindPropertyRelative("localAxis").vector3Value = entries[i].localAxis;
                elem.FindPropertyRelative("degreesPerSecond").floatValue = entries[i].degreesPerSecond;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateOrUpdateLevelConfig(
            string assetPath,
            string levelId,
            string title,
            string sceneName,
            string nextSceneName,
            LevelCameraPolicy policy,
            CameraViewMode startMode,
            WeaponData[] weapons,
            int startingMines,
            string objectiveSummary,
            int targetCountOverride,
            float failDelaySeconds)
        {
            LevelConfig cfg = AssetDatabase.LoadAssetAtPath<LevelConfig>(assetPath);
            if (!cfg)
            {
                cfg = ScriptableObject.CreateInstance<LevelConfig>();
                AssetDatabase.CreateAsset(cfg, assetPath);
            }

            cfg.levelId = levelId;
            cfg.displayTitle = title;
            cfg.sceneName = sceneName;
            cfg.nextSceneName = nextSceneName;
            cfg.cameraPolicy = policy;
            cfg.startingCameraMode = startMode;
            cfg.startingWeapons = weapons;
            cfg.startingMines = startingMines;
            cfg.objectiveSummary = objectiveSummary;
            cfg.targetCountOverride = targetCountOverride;
            cfg.failDelaySeconds = failDelaySeconds;
            EditorUtility.SetDirty(cfg);
        }

        private static void SetupEnvironmentLighting(Color ambient)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;

            GameObject lightGo = new GameObject("Directional Light");
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.2f;
            l.color = new Color(1f, 0.96f, 0.88f, 1f);
            l.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (mat)
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void InstantiateProp(string prefabPath, Transform parent, Vector3 pos, Quaternion rot)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (!p)
                return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(p, parent);
            inst.transform.SetPositionAndRotation(pos, rot);
        }

        private static Material CreateOrUpdateUrpMat(string path, Color color, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (!mat)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Bounds CalculateBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.one);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static void WireField(UnityEngine.Object target, string fieldName, object value)
        {
            if (!target) return;
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop == null)
                return;

            switch (value)
            {
                case UnityEngine.Object objRef:
                    prop.objectReferenceValue = objRef;
                    break;
                case float f:
                    prop.floatValue = f;
                    break;
                case int i:
                    prop.intValue = i;
                    break;
                case bool b:
                    prop.boolValue = b;
                    break;
                case string s:
                    prop.stringValue = s;
                    break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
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

        private static TouchButton CreateTouchButton(
            string name,
            Transform parent,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            string label,
            Color color,
            bool passDragLook)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = true;

            TouchButton btn = go.AddComponent<TouchButton>();
            WireField(btn, "passDragToLook", passDragLook);

            TMP_Text txt = CreateHudText("Label", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(8f, 8f), label, 22f, TextAlignmentOptions.Center, Color.white);
            txt.raycastTarget = false;
            return btn;
        }

        private static Button CreateMenuButton(string name, Transform parent, Vector2 anchoredPos, Vector2 size, string label, Color color)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = color;
            Button btn = go.AddComponent<Button>();

            TMP_Text txt = CreateHudText("Label", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size, label, 22f, TextAlignmentOptions.Center, Color.white);
            txt.raycastTarget = false;
            return btn;
        }

        private static Button CreateAnchoredMenuButton(string name, Transform parent, Vector2 anchor, Vector2 anchoredPos, Vector2 size, string label, Color color)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = color;
            Button btn = go.AddComponent<Button>();

            TMP_Text txt = CreateHudText("Label", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size, label, 20f, TextAlignmentOptions.Center, Color.white);
            txt.raycastTarget = false;
            return btn;
        }

        private static void CreateCrosshairTick(string name, Transform parent, Vector2 anchor, Vector2 size, Color color)
        {
            GameObject tick = CreateUiRect(name, parent);
            RectTransform rt = tick.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            Image img = tick.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static TMP_Text CreateHudText(
            string name,
            Transform parent,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            string text,
            float fontSize,
            TextAlignmentOptions align,
            Color color)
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
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void WriteMonoWav(string assetPath, float[] samples, int sampleRate)
        {
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));

            using FileStream fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write);
            using BinaryWriter bw = new BinaryWriter(fs);

            int byteRate = sampleRate * 2;
            int subchunk2Size = samples.Length * 2;

            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + subchunk2Size);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)1);
            bw.Write(sampleRate);
            bw.Write(byteRate);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(subchunk2Size);

            for (int i = 0; i < samples.Length; i++)
            {
                short pcm = (short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue);
                bw.Write(pcm);
            }
        }
    }
}
