using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using FpsGame.Weapons;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using MobileTacticalFPS.Weapons;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileTacticalFPS.Editor
{
    /// <summary>
    /// Builds "Level 09 - Hilltop Defense" inside test-scene.unity:
    /// the player holds a high point, 35 soldiers converge from random
    /// directions and open fire at 30 m, with RPG / AK / mines available.
    /// </summary>
    public static class Level09Builder
    {
        private const string ScenePath = "Assets/_Game/Scenes/test-scene.unity";
        private const string ConfigPath = "Assets/_Game/Data/LevelConfig_09_TestArena.asset";
        private const string PlayerPrefabPath = "Assets/_Game/Prefabs/Player.prefab";
        private const string EnemyPrefabPath = "Assets/_Game/Prefabs/Enemies/EnemySoldier_LowPoly.prefab";
        private const string AudioPrefabPath = "Assets/_Game/Prefabs/AudioManager.prefab";
        private const string AkPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/AK74.prefab";
        private const string RpgPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/RPG7.prefab";
        private const string MinePrefabPath = "Assets/ThirdParty/PolygonWeaponsSelected/Assets_official/Blast_set_prefab.prefab";
        private const string AkDataPath = "Assets/_Game/Data/WeaponData_AK74.asset";
        private const string RpgDataPath = "Assets/_Game/Data/WeaponData_RPG7.asset";
        private const string MineDataPath = "Assets/_Game/Data/WeaponData_Mine.asset";
        private const string MuzzleVfxPath = "Assets/_Game/VFX/VFX_MuzzleFlash.prefab";
        private const string TrailVfxPath = "Assets/_Game/VFX/VFX_RocketTrail.prefab";
        private const string ExplosionVfxPath = "Assets/_Game/VFX/VFX_Explosion.prefab";
        private const string MainMenuScenePath = "Assets/_Game/Scenes/MainMenu.unity";
        private const string ReportPath = "Logs/level09_report.txt";

        private const int EnemyCount = 35;
        private const float EnemyShootRange = 30f;
        private const float PlayerHealth = 150f;
        private const int StartingMines = 5;

        private static readonly StringBuilder Report = new StringBuilder();

        [MenuItem("MobileTacticalFPS/Build Level 09 Test Arena")]
        public static void Build()
        {
            Report.Clear();
            EditorSceneManager.SaveOpenScenes();

            Report.AppendLine("### Level 09 build");
            UrpEnvironmentDemoFixer.FixScene(ScenePath, "Logs/urp_test_scene_fix.txt", false);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            RemoveDemoControllers(scene);
            SetupLighting();

            Vector3 spawn = FindHighSpawnPoint();
            Report.AppendLine("Player spawn: " + spawn);

            EnsureAudioManager();

            GameObject player = InstantiatePlayer(spawn);
            ConfigureLoadout(player, StartingMines);

            LevelConfig config = CreateOrUpdateConfig();
            MissionManager mission = CreateMissionManager(player, config);

            BuildHud(scene, player, mission);

            GameObject enemiesRoot = SpawnAssaultForce(player.transform.position);
            BuildNavMesh(player.transform.position);
            ValidateEnemyNavigation(enemiesRoot, player.transform.position);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            RegisterSceneInBuildSettings();
            UpdateMainMenu();
            CaptureMenu();

            File.WriteAllText(ReportPath, Report.ToString());
            Debug.Log("[Level09] Built. Report: " + ReportPath);
        }

        // ------------------------------------------------------------------
        // Scene cleanup & position
        // ------------------------------------------------------------------
        private static void RemoveDemoControllers(Scene scene)
        {
            string[] remove = { "Player", "Main Camera", "AssaultForce", "NavMeshSurface", "MissionManager", "GameHudCanvas", "EventSystem" };
            foreach (GameObject root in scene.GetRootGameObjects().ToArray())
            {
                if (Array.IndexOf(remove, root.name) >= 0)
                {
                    Report.AppendLine("Removed object: " + root.name);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static Vector3 FindHighSpawnPoint()
        {
            Vector3 best = Vector3.zero;
            float bestHeight = float.MinValue;

            for (float x = -80f; x <= 80f; x += 3f)
            {
                for (float z = -80f; z <= 80f; z += 3f)
                {
                    if (!Physics.Raycast(new Vector3(x, 250f, z), Vector3.down, out RaycastHit hit, 420f, ~0, QueryTriggerInteraction.Ignore))
                        continue;
                    if (!(hit.collider is TerrainCollider))
                        continue;
                    if (hit.point.y <= bestHeight)
                        continue;

                    // Prefer a reasonably flat plateau so the player and the
                    // approaching squad can actually stand there.
                    float min = hit.point.y;
                    float max = hit.point.y;
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 offset = i switch
                        {
                            0 => new Vector3(2.5f, 0f, 0f),
                            1 => new Vector3(-2.5f, 0f, 0f),
                            2 => new Vector3(0f, 0f, 2.5f),
                            _ => new Vector3(0f, 0f, -2.5f)
                        };
                        if (Physics.Raycast(new Vector3(x, 250f, z) + offset, Vector3.down, out RaycastHit near, 420f, ~0, QueryTriggerInteraction.Ignore) &&
                            near.collider is TerrainCollider)
                        {
                            min = Mathf.Min(min, near.point.y);
                            max = Mathf.Max(max, near.point.y);
                        }
                    }

                    if (max - min > 2.0f)
                        continue;

                    bestHeight = hit.point.y;
                    best = hit.point;
                }
            }

            if (bestHeight == float.MinValue)
            {
                best = new Vector3(0f, 2f, 0f);
                Report.AppendLine("WARNING: no high terrain point found, using fallback.");
            }

            return best + Vector3.up * 0.15f;
        }

        private static void SetupLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.46f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.24f, 0.20f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.76f, 0.78f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 320f;

            foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (light.type != LightType.Directional)
                    continue;

                light.transform.rotation = Quaternion.Euler(46f, -35f, 0f);
                light.intensity = 1.55f;
                light.color = new Color(1f, 0.95f, 0.86f);
                light.shadows = LightShadows.Soft;
                EditorUtility.SetDirty(light);
            }
        }

        private static void EnsureAudioManager()
        {
            if (UnityEngine.Object.FindAnyObjectByType<MobileTacticalFPS.Audio.AudioManager>(FindObjectsInactive.Include))
                return;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
            if (prefab)
                PrefabUtility.InstantiatePrefab(prefab);
        }

        // ------------------------------------------------------------------
        // Player & loadout
        // ------------------------------------------------------------------
        private static GameObject InstantiatePlayer(Vector3 position)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            player.name = "Player";

            Vector3 look = new Vector3(-position.x, 0f, -position.z);
            if (look.sqrMagnitude < 1f)
                look = Vector3.forward;
            player.transform.SetPositionAndRotation(position, Quaternion.LookRotation(look.normalized, Vector3.up));

            if (!player.TryGetComponent(out HealthComponent health))
                health = player.AddComponent<HealthComponent>();
            WireField(health, "maxHealth", PlayerHealth);

            GameObject explosion = AssetDatabase.LoadAssetAtPath<GameObject>(ExplosionVfxPath);

            if (!player.TryGetComponent(out MinePlantingController mineController))
                mineController = player.AddComponent<MinePlantingController>();
            WireField(mineController, "inputSourceBehaviour", player.GetComponent<CombinedPlayerInputSource>());
            WireField(mineController, "weaponSwitcher", player.GetComponent<WeaponSwitcher>());
            WireField(mineController, "cameraController", player.GetComponent<CameraModeController>());
            WireField(mineController, "playerMotor", player.GetComponent<PlayerMotor>());
            WireField(mineController, "explosionVfxPrefab", explosion);
            WireField(mineController, "plantedMinePrefab",
                AssetDatabase.LoadAssetAtPath<GameObject>(MinePrefabPath));

            WeaponController weapon = player.GetComponent<WeaponController>();
            WireField(weapon, "muzzleFlashPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(MuzzleVfxPath));
            WireField(weapon, "rocketTrailPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(TrailVfxPath));
            WireField(weapon, "rocketExplosionPrefab", explosion);

            // Dedicated viewmodel light so the weapon colours read even when the
            // sun is behind the player or the map is in shadow.
            Transform pivot = player.transform.Find("CameraPivot");
            if (pivot && !pivot.Find("ViewmodelLight"))
            {
                GameObject lightGo = new GameObject("ViewmodelLight");
                lightGo.transform.SetParent(pivot, false);
                lightGo.transform.localPosition = new Vector3(0.12f, 0.02f, 0.45f);
                Light viewmodelLight = lightGo.AddComponent<Light>();
                viewmodelLight.type = LightType.Point;
                viewmodelLight.range = 1.8f;
                viewmodelLight.intensity = 1.6f;
                viewmodelLight.color = new Color(1f, 0.96f, 0.9f);
                viewmodelLight.shadows = LightShadows.None;
            }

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

            public SlotSpec(string name, string prefabPath, WeaponData data, int slot,
                Vector3 equipPos, Vector3 equipEuler, Vector3 modelScale, Vector3 muzzlePos)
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

        private static void ConfigureLoadout(GameObject player, int startingMines)
        {
            Transform holder = player.transform.Find("CameraPivot/WeaponHolder");
            if (!holder)
            {
                Report.AppendLine("WARNING: WeaponHolder not found on player prefab.");
                return;
            }

            if (PrefabUtility.IsPartOfPrefabInstance(player))
                PrefabUtility.UnpackPrefabInstance(player, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);

            for (int i = holder.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(holder.GetChild(i).gameObject);

            WeaponSwitcher switcher = player.GetComponent<WeaponSwitcher>();
            SerializedObject switcherSo = new SerializedObject(switcher);
            SerializedProperty list = switcherSo.FindProperty("weapons");
            list.ClearArray();

            SlotSpec[] specs =
            {
                new SlotSpec("Weapon_RPG7", RpgPrefabPath, AssetDatabase.LoadAssetAtPath<WeaponData>(RpgDataPath), 1,
                    new Vector3(0.23f, -0.22f, 0.50f), Vector3.zero, new Vector3(0.92f, 0.92f, 0.92f), new Vector3(0f, 0f, 0.76f)),
                new SlotSpec("Weapon_AK74", AkPrefabPath, AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath), 2,
                    new Vector3(0.23f, -0.22f, 0.50f), Vector3.zero, new Vector3(0.92f, 0.92f, 0.92f), new Vector3(0f, 0.02f, 0.47f)),
                new SlotSpec("Weapon_Mine", null, AssetDatabase.LoadAssetAtPath<WeaponData>(MineDataPath), 3,
                    new Vector3(0.18f, -0.30f, 0.35f), Vector3.zero, Vector3.one, Vector3.zero)
            };

            for (int i = 0; i < specs.Length; i++)
            {
                SlotSpec spec = specs[i];
                GameObject slotGo = new GameObject(spec.Name);
                slotGo.transform.SetParent(holder, false);
                slotGo.transform.localPosition = spec.EquipPos;
                slotGo.transform.localRotation = Quaternion.Euler(spec.EquipEuler);

                WeaponItem item = slotGo.AddComponent<WeaponItem>();
                if (!string.IsNullOrEmpty(spec.PrefabPath))
                {
                    GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath);
                    if (modelPrefab)
                    {
                        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, slotGo.transform);
                        model.transform.localPosition = Vector3.zero;
                        // Match the working levels: weapon prefabs face +Z after a 180° yaw.
                        model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                        model.transform.localScale = spec.ModelScale;
                        foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
                            UnityEngine.Object.DestroyImmediate(collider);
                    }
                }

                GameObject muzzle = new GameObject("MuzzlePoint");
                muzzle.transform.SetParent(slotGo.transform, false);
                muzzle.transform.localPosition = spec.MuzzlePos;

                item.Configure(spec.Data.weaponId, spec.Data.displayName, spec.Data.category, spec.Slot,
                    spec.EquipPos, spec.EquipEuler, spec.Data, muzzle.transform);
                WireField(item, "weaponData", spec.Data);
                WireField(item, "muzzlePoint", muzzle.transform);

                list.InsertArrayElementAtIndex(i);
                list.GetArrayElementAtIndex(i).objectReferenceValue = item;
            }

            switcherSo.ApplyModifiedPropertiesWithoutUndo();

            MinePlantingController mineController = player.GetComponent<MinePlantingController>();
            if (mineController)
                WireField(mineController, "startingMines", startingMines);
        }

        // ------------------------------------------------------------------
        // Config & mission
        // ------------------------------------------------------------------
        private static LevelConfig CreateOrUpdateConfig()
        {
            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(ConfigPath);
            if (!config)
            {
                config = ScriptableObject.CreateInstance<LevelConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            config.levelId = "level_09";
            config.displayTitle = "B\u00D6L\u00DCM 9: TEPE SAVUNMASI";
            config.sceneName = "test-scene";
            config.nextSceneName = string.Empty;
            config.cameraPolicy = LevelCameraPolicy.Toggleable;
            config.startingCameraMode = CameraViewMode.FirstPerson;
            config.startingWeapons = new[]
            {
                AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath),
                AssetDatabase.LoadAssetAtPath<WeaponData>(RpgDataPath),
                AssetDatabase.LoadAssetAtPath<WeaponData>(MineDataPath)
            };
            config.startingMines = StartingMines;
            config.objectiveSummary = "35 d\u00FC\u015Fman askerini etkisiz hale getir.";
            config.targetCountOverride = EnemyCount;
            config.failDelaySeconds = 3f;

            EditorUtility.SetDirty(config);
            return config;
        }

        private static MissionManager CreateMissionManager(GameObject player, LevelConfig config)
        {
            GameObject missionGo = new GameObject("MissionManager");
            MissionManager mission = missionGo.AddComponent<MissionManager>();
            WireField(mission, "levelConfig", config);
            WireField(mission, "cameraController", player.GetComponent<CameraModeController>());
            WireField(mission, "inputSource", player.GetComponent<CombinedPlayerInputSource>());
            WireField(mission, "weaponController", player.GetComponent<WeaponController>());
            WireField(mission, "mineController", player.GetComponent<MinePlantingController>());
            WireField(mission, "playerMotor", player.GetComponent<PlayerMotor>());
            WireField(mission, "playerHealth", player.GetComponent<HealthComponent>());
            return mission;
        }

        // ------------------------------------------------------------------
        // HUD (reuses the established Phase 4 + visual upgrade builders)
        // ------------------------------------------------------------------
        private static void BuildHud(Scene scene, GameObject player, MissionManager mission)
        {
            const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;

            MethodInfo buildHud = typeof(Phase4SetupBuilder).GetMethod("BuildLevelHudAndTouchCanvas", Flags);
            buildHud?.Invoke(null, new object[] { player, mission });

            MethodInfo loadSprites = typeof(VisualUpgradeBuilder).GetMethod("LoadUiSprites", Flags);
            loadSprites?.Invoke(null, null);

            MethodInfo applyHud = typeof(VisualUpgradeBuilder).GetMethod("ApplyHudDesign", Flags);
            applyHud?.Invoke(null, new object[] { scene });

            Transform safeArea = FindNamed(scene, "SafeAreaRoot");
            MethodInfo ensureSettings = typeof(VisualUpgradeBuilder).GetMethod("EnsureSettingsUi", Flags);
            if (safeArea)
                ensureSettings?.Invoke(null, new object[] { safeArea, true });

            MethodInfo ensureJump = typeof(GameplayPolishBuilder).GetMethod("EnsureJumpButton", Flags);
            ensureJump?.Invoke(null, new object[] { scene });

            Report.AppendLine("HUD built via Phase4/VisualUpgrade builders.");
        }

        // ------------------------------------------------------------------
        // 35 soldier assault
        // ------------------------------------------------------------------
        private static GameObject SpawnAssaultForce(Vector3 playerPosition)
        {
            GameObject root = new GameObject("AssaultForce");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            System.Random rng = new System.Random(909);

            List<Vector3> spawns = PickSpawnPoints(playerPosition, EnemyCount, rng);
            for (int i = 0; i < spawns.Count; i++)
            {
                Vector3 position = spawns[i];
                Vector3 toPlayer = playerPosition - position;
                toPlayer.y = 0f;
                Quaternion rotation = toPlayer.sqrMagnitude > 0.01f
                    ? Quaternion.LookRotation(toPlayer.normalized, Vector3.up)
                    : Quaternion.identity;

                GameObject soldier = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                soldier.name = $"EnemySoldier_{i + 1:00}";
                soldier.transform.SetPositionAndRotation(position, rotation);

                ConfigureSoldier(soldier, rng);
            }

            EnemyAssaultDirector director = root.AddComponent<EnemyAssaultDirector>();
            WireField(director, "target", FindNamed(SceneManager.GetActiveScene(), "Player")?.transform);
            WireField(director, "minAlertDelay", 0.5f);
            WireField(director, "maxAlertDelay", 8f);
            WireField(director, "reAlertInterval", 8f);

            Report.AppendLine("Enemies spawned: " + spawns.Count);
            return root;
        }

        private static List<Vector3> PickSpawnPoints(Vector3 playerPosition, int count, System.Random rng)
        {
            List<Vector3> points = new List<Vector3>();
            int attempts = 0;
            while (points.Count < count && attempts++ < 5000)
            {
                double angle = rng.NextDouble() * Math.PI * 2.0;
                float radius = 24f + (float)rng.NextDouble() * 58f;
                float x = playerPosition.x + Mathf.Cos((float)angle) * radius;
                float z = playerPosition.z + Mathf.Sin((float)angle) * radius;

                if (!Physics.Raycast(new Vector3(x, 250f, z), Vector3.down, out RaycastHit hit, 420f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                if (!(hit.collider is TerrainCollider))
                    continue;
                if (hit.point.y < 1f)
                    continue;
                if (Vector3.Distance(hit.point, playerPosition) < 20f)
                    continue;
                if (points.Any(p => Vector3.Distance(p, hit.point) < 3.5f))
                    continue;

                points.Add(hit.point + Vector3.up * 0.1f);
            }
            return points;
        }

        private static void ConfigureSoldier(GameObject soldier, System.Random rng)
        {
            EnemySoldierAI ai = soldier.GetComponent<EnemySoldierAI>();
            if (ai)
            {
                SerializedObject so = new SerializedObject(ai);
                so.FindProperty("maxHealth").floatValue = 90f;
                so.FindProperty("detectionRange").floatValue = EnemyShootRange;
                so.FindProperty("preferredAttackRange").floatValue = EnemyShootRange;
                so.FindProperty("proximityAlertRadius").floatValue = EnemyShootRange;
                so.FindProperty("fieldOfView").floatValue = 220f;
                so.FindProperty("firstShotReactionDelay").floatValue = 0.55f;
                so.FindProperty("shotsPerBurst").intValue = 3;
                so.FindProperty("timeBetweenBurstShots").floatValue = 0.16f;
                so.FindProperty("burstCooldown").floatValue = 2.1f;
                so.FindProperty("damagePerShot").floatValue = 3f;
                so.FindProperty("shotSpreadDegrees").floatValue = 3.6f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            NavMeshAgent agent = soldier.GetComponent<NavMeshAgent>();
            if (agent)
            {
                agent.speed = 3.0f + (float)rng.NextDouble() * 1.2f;
                agent.acceleration = 14f;
                agent.angularSpeed = 320f;
                agent.stoppingDistance = 1.5f;
                EditorUtility.SetDirty(agent);
                if (PrefabUtility.IsPartOfPrefabInstance(agent))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
            }
        }

        // ------------------------------------------------------------------
        // NavMesh
        // ------------------------------------------------------------------
        private static void BuildNavMesh(Vector3 center)
        {
            GameObject navGo = new GameObject("NavMeshSurface");
            navGo.transform.position = center;

            NavMeshSurface surface = navGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.center = Vector3.zero;
            surface.size = new Vector3(340f, 160f, 340f);
            surface.BuildNavMesh();
            Report.AppendLine("NavMesh baked around " + center);
        }

        private static void ValidateEnemyNavigation(GameObject enemiesRoot, Vector3 playerPosition)
        {
            int unreachable = 0;
            int repositioned = 0;
            int movedForReachability = 0;

            Vector3 pathTarget = playerPosition;
            if (NavMesh.SamplePosition(playerPosition, out NavMeshHit playerHit, 25f, NavMesh.AllAreas))
                pathTarget = playerHit.position;
            Report.AppendLine("Player on NavMesh: " + (pathTarget != playerPosition) + " target=" + pathTarget);

            System.Random rng = new System.Random(4242);
            foreach (Transform child in enemiesRoot.transform)
            {
                Vector3 position = child.position;
                if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 25f, NavMesh.AllAreas))
                {
                    unreachable++;
                    continue;
                }

                if (Vector3.Distance(hit.position, position) > 0.5f)
                {
                    child.position = hit.position + Vector3.up * 0.1f;
                    repositioned++;
                }

                if (CanReach(child.position, pathTarget))
                    continue;

                // The hill has steep sides: move this soldier to the closest
                // ring spot that can actually path to the player.
                bool found = false;
                for (int attempt = 0; attempt < 120 && !found; attempt++)
                {
                    double angle = rng.NextDouble() * System.Math.PI * 2.0;
                    float radius = 22f + (float)rng.NextDouble() * 46f;
                    Vector3 candidate = pathTarget + new Vector3(
                        Mathf.Cos((float)angle) * radius, 0f, Mathf.Sin((float)angle) * radius);

                    if (!Physics.Raycast(candidate + Vector3.up * 200f, Vector3.down, out RaycastHit ground, 420f, ~0, QueryTriggerInteraction.Ignore))
                        continue;
                    if (!(ground.collider is TerrainCollider))
                        continue;
                    if (!NavMesh.SamplePosition(ground.point, out NavMeshHit navHit, 8f, NavMesh.AllAreas))
                        continue;
                    if (!CanReach(navHit.position, pathTarget))
                        continue;

                    child.position = navHit.position + Vector3.up * 0.1f;
                    found = true;
                    movedForReachability++;
                }

                if (!found)
                    unreachable++;
            }

            Report.AppendLine($"NavMesh validation: repositioned={repositioned} movedForReachability={movedForReachability} unreachable={unreachable}");
        }

        private static bool CanReach(Vector3 from, Vector3 to)
        {
            NavMeshPath path = new NavMeshPath();
            return NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) &&
                   path.status == NavMeshPathStatus.PathComplete;
        }

        // ------------------------------------------------------------------
        // Build settings & main menu
        // ------------------------------------------------------------------
        private static void RegisterSceneInBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath))
                return;

            int insertAt = scenes.FindIndex(s => s.path.EndsWith("Level08_HangarRaid.unity"));
            if (insertAt < 0)
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            else
                scenes.Insert(insertAt + 1, new EditorBuildSettingsScene(ScenePath, true));

            EditorBuildSettings.scenes = scenes.ToArray();
            Report.AppendLine("Added to build settings.");
        }

        private static void UpdateMainMenu()
        {
            Scene menu = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            Transform safeArea = FindNamed(menu, "SafeAreaRoot");
            Transform grid = FindNamed(menu, "LevelGrid");
            if (!grid)
            {
                Report.AppendLine("WARNING: MainMenu LevelGrid not found.");
                return;
            }

            Transform template = grid.Find("LevelButton_01");
            if (!template)
            {
                Report.AppendLine("WARNING: MainMenu LevelButton_01 not found.");
                return;
            }

            Transform card09 = grid.Find("LevelButton_09");
            if (!card09)
            {
                GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, grid);
                clone.name = "LevelButton_09";
                card09 = clone.transform;
            }

            SetText(card09, "Title", "9. TEPE SAVUNMASI");
            SetText(card09, "Description", "Y\u00FCksek tepede 35 askere\nkar\u015F\u0131 savun");
            SetText(card09, "PlayBadge/PlayText", "BA\u015ELAT");

            Transform icon = card09.Find("LevelIcon");
            if (icon)
            {
                Image image = icon.GetComponent<Image>();
                if (image)
                    image.sprite = GameplayPolishBuilder.LoadLevelIcon(8);
            }

            GridLayoutGroup layout = grid.GetComponent<GridLayoutGroup>();
            if (layout)
            {
                layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                layout.constraintCount = 3;
                layout.cellSize = new Vector2(440f, 250f);
                layout.spacing = new Vector2(26f, 20f);
            }
            RectTransform gridRt = grid as RectTransform;
            if (gridRt)
            {
                gridRt.sizeDelta = new Vector2(1430f, 790f);
                gridRt.anchoredPosition = new Vector2(0f, -60f);
            }

            foreach (Transform card in grid)
                FitCard(card);

            MainMenuController controller = safeArea.GetComponent<MainMenuController>();
            if (controller)
            {
                SerializedObject so = new SerializedObject(controller);
                SerializedProperty bindings = so.FindProperty("levelButtons");
                int index = bindings.arraySize;
                bindings.InsertArrayElementAtIndex(index);
                SerializedProperty element = bindings.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("sceneName").stringValue = "test-scene";
                element.FindPropertyRelative("button").objectReferenceValue = card09.GetComponent<Button>();

                // Keep level 9 reachable even if the card order changes.
                for (int i = 0; i < bindings.arraySize - 1; i++)
                {
                    SerializedProperty candidate = bindings.GetArrayElementAtIndex(i);
                    if (candidate.FindPropertyRelative("sceneName").stringValue == "test-scene")
                    {
                        bindings.DeleteArrayElementAtIndex(i);
                        break;
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(menu);
            EditorSceneManager.SaveScene(menu);
            Report.AppendLine("MainMenu updated with Level 9 card.");
        }

        private static void FitCard(Transform card)
        {
            if (!card)
                return;

            Transform icon = card.Find("LevelIcon");
            if (icon)
            {
                RectTransform rt = icon as RectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(50f, 50f);
                rt.anchoredPosition = new Vector2(0f, -8f);
            }

            Transform title = card.Find("Title");
            if (title)
            {
                RectTransform rt = title as RectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(410f, 38f);
                rt.anchoredPosition = new Vector2(0f, -62f);
                TMPro.TMP_Text text = title.GetComponent<TMPro.TMP_Text>();
                if (text)
                {
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 10f;
                    text.fontSizeMax = 24f;
                }
            }

            Transform description = card.Find("Description");
            if (description)
            {
                RectTransform rt = description as RectTransform;
                rt.sizeDelta = new Vector2(400f, 60f);
                rt.anchoredPosition = new Vector2(0f, -16f);
                TMPro.TMP_Text text = description.GetComponent<TMPro.TMP_Text>();
                if (text)
                {
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 10f;
                    text.fontSizeMax = 18f;
                }
            }

            Transform badge = card.Find("PlayBadge");
            if (badge)
            {
                RectTransform rt = badge as RectTransform;
                rt.sizeDelta = new Vector2(190f, 36f);
                rt.anchoredPosition = new Vector2(0f, 10f);
            }

            Transform playText = card.Find("PlayBadge/PlayText");
            if (playText)
            {
                TMPro.TMP_Text text = playText.GetComponent<TMPro.TMP_Text>();
                if (text)
                {
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 10f;
                    text.fontSizeMax = 20f;
                }
            }
        }

        private static void SetText(Transform root, string childName, string value)
        {
            Transform child = root.Find(childName);
            if (!child)
                return;

            TMPro.TMP_Text text = child.GetComponent<TMPro.TMP_Text>();
            if (text)
                text.text = value;
        }

        // ------------------------------------------------------------------
        // Verification captures
        // ------------------------------------------------------------------
        private static void CaptureMenu()
        {
            Scene menu = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            Camera camera = Camera.main;
            if (!camera)
            {
                foreach (GameObject root in menu.GetRootGameObjects())
                {
                    camera = root.GetComponentInChildren<Camera>(true);
                    if (camera)
                        break;
                }
            }
            if (!camera)
                return;

            Transform canvasTransform = FindNamed(menu, "MainMenuCanvas");
            Canvas canvas = canvasTransform ? canvasTransform.GetComponent<Canvas>() : null;
            Transform mainPage = FindNamed(menu, "MainPagePanel");
            Transform levelSelect = FindNamed(menu, "LevelSelectPanel");
            if (!canvas || !levelSelect)
                return;

            RenderMode mode = canvas.renderMode;
            Camera worldCamera = canvas.worldCamera;
            float planeDistance = canvas.planeDistance;
            float nearClip = camera.nearClipPlane;

            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            camera.nearClipPlane = 0.01f;

            Directory.CreateDirectory("Logs/Level09");
            if (mainPage)
                mainPage.gameObject.SetActive(true);
            levelSelect.gameObject.SetActive(false);
            RenderToPng(camera, "Logs/Level09/menu_main.png");

            if (mainPage)
                mainPage.gameObject.SetActive(false);
            levelSelect.gameObject.SetActive(true);
            RenderToPng(camera, "Logs/Level09/menu_levels.png");

            if (mainPage)
                mainPage.gameObject.SetActive(true);
            levelSelect.gameObject.SetActive(false);

            canvas.renderMode = mode;
            canvas.worldCamera = worldCamera;
            canvas.planeDistance = planeDistance;
            camera.nearClipPlane = nearClip;
            Report.AppendLine("Captured MainMenu screenshots.");
        }

        private static void RenderToPng(Camera camera, string path)
        {
            const int width = 1280;
            const int height = 720;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        // ------------------------------------------------------------------
        // Shared helpers
        // ------------------------------------------------------------------
        private static Bounds CalculateBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.one);

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void WireField(UnityEngine.Object target, string fieldName, object value)
        {
            if (!target)
                return;

            SerializedObject so = new SerializedObject(target);
            SerializedProperty property = so.FindProperty(fieldName);
            if (property == null)
                return;

            switch (value)
            {
                case UnityEngine.Object objectRef: property.objectReferenceValue = objectRef; break;
                case bool boolValue: property.boolValue = boolValue; break;
                case int intValue: property.intValue = intValue; break;
                case float floatValue: property.floatValue = floatValue; break;
                case string stringValue: property.stringValue = stringValue; break;
                case Color colorValue: property.colorValue = colorValue; break;
                case Vector2 vector2: property.vector2Value = vector2; break;
                case Vector3 vector3: property.vector3Value = vector3; break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform FindNamed(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
                {
                    if (transform.name == name)
                        return transform;
                }
            }
            return null;
        }
    }
}
