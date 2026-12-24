using System.Collections;
using FpsGame.Gameplay;
using FpsGame.Weapons;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MobileTacticalFPS.Tests
{
    public class Phase4PlayModeTests
    {
        [UnityTest]
        public IEnumerator PlayerHealth_TakeDamageAndDie_UpdatesHudAndFailsMission()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level06_ConvoyInfantry", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            PlayerMotor motor = Object.FindAnyObjectByType<PlayerMotor>();
            HealthComponent hp = motor ? motor.GetComponent<HealthComponent>() : null;
            WeaponController wc = Object.FindAnyObjectByType<WeaponController>();
            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            TMP_Text hpText = (GameObject.Find("PlayerHpText") ?? GameObject.Find("HPText"))?.GetComponent<TMP_Text>();
            CanvasGroup dmgOverlay = GameObject.Find("DamageOverlay")?.GetComponent<CanvasGroup>();

            Assert.IsNotNull(hp);
            Assert.IsNotNull(wc);
            Assert.IsNotNull(mission);
            Assert.IsNotNull(hpText);
            Assert.IsNotNull(dmgOverlay);

            float startHp = hp.MaxHealth;
            Assert.GreaterOrEqual(startHp, 100f);
            Assert.AreEqual(startHp, hp.CurrentHealth, 0.01f);
            Assert.AreEqual($"CAN: {Mathf.RoundToInt(startHp)}", hpText.text);

            hp.TakeDamage(new DamageInfo { Amount = 35f, HitPoint = motor.transform.position, Type = DamageType.Bullet });
            yield return null;
            Assert.AreEqual(startHp - 35f, hp.CurrentHealth, 0.01f);
            Assert.AreEqual($"CAN: {Mathf.RoundToInt(startHp - 35f)}", hpText.text);
            Assert.Greater(dmgOverlay.alpha, 0.05f, "DamageOverlay should flash when taking damage.");
            Assert.AreEqual(MissionState.InProgress, mission.State);

            hp.TakeDamage(new DamageInfo { Amount = startHp, HitPoint = motor.transform.position, Type = DamageType.Bullet });
            yield return null;

            Assert.IsTrue(hp.IsDead);
            Assert.AreEqual(MissionState.Failed, mission.State);
            Assert.AreEqual("ETKİSİZ HALE GETİRİLDİN", mission.FailureReason);
            Assert.IsTrue(motor.IsMovementLocked);
            Assert.IsTrue(wc.IsExternallyLocked);

            GameObject resultPanel = GameObject.Find("ResultPanel");
            Assert.IsNotNull(resultPanel);
            Assert.IsTrue(resultPanel.activeInHierarchy);
            Assert.IsNotNull(GameObject.Find("MainMenuButton"));
        }

        [UnityTest]
        public IEnumerator Level06_ConvoyAndSoldiers_NavMeshAndTakedown_CompletesMission()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level06_ConvoyInfantry", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            WeaponController weaponCtrl = Object.FindAnyObjectByType<WeaponController>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            HealthComponent playerHp = Object.FindAnyObjectByType<PlayerMotor>()?.GetComponent<HealthComponent>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(camCtrl);
            Assert.IsNotNull(weaponCtrl);
            Assert.IsNotNull(switcher);
            Assert.IsNotNull(playerHp);
            Assert.AreEqual(7, mission.TotalTargets);
            yield return WaitForObserveEnd();

            GameObject terrain = GameObject.Find("Terrain_Continuous");
            Assert.IsNotNull(terrain, "Level 06 must use stylized Terrain_Continuous.");
            Assert.AreEqual("MobileTacticalFPS/StylizedLowPolyTerrain",
                terrain.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            Assert.AreEqual("MobileTacticalFPS/DesertSkybox", RenderSettings.skybox.shader.name);
            Assert.IsNotNull(Object.FindAnyObjectByType<MobileTacticalFPS.VFX.SlowCloudDrift>());

            EnemySoldierAI[] soldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            ConvoyVehicle[] convoy = Object.FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            Assert.AreEqual(5, soldiers.Length);
            Assert.AreEqual(2, convoy.Length);

            foreach (EnemySoldierAI s in soldiers)
            {
                NavMeshAgent agent = s.GetComponent<NavMeshAgent>();
                Assert.IsNotNull(agent);
                Assert.IsTrue(agent.isOnNavMesh, $"Soldier {s.name} must be placed on baked NavMesh.");
            }

            // Step 1: Switch to AK-74 and eliminate enemy infantry first so advancing soldiers do not body-block RPG rockets
            switcher.EquipBySlot(2);
            yield return null;

            foreach (EnemySoldierAI s in soldiers)
            {
                float timeout = 0f;
                while (!s.IsDefeated && timeout < 6f)
                {
                    if (playerHp.CurrentHealth < 50f) playerHp.ResetHealth();
                    AimAtWorldPoint(camCtrl, s.transform.position + Vector3.up * 1.15f);
                    yield return null;
                    weaponCtrl.TryFirePublic();
                    timeout += 0.11f;
                    yield return new WaitForSeconds(0.11f);
                }
                Assert.IsTrue(s.IsDefeated, $"Soldier {s.name} should be defeated.");
                Assert.IsFalse(s.GetComponent<NavMeshAgent>().enabled, "Dead soldier NavMeshAgent should disable.");
            }

            // Step 2: Switch to RPG-7 and knock out both Hummers (rear -> front with measured velocity lead)
            switcher.EquipBySlot(1);
            yield return null;
            System.Array.Sort(convoy, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));

            foreach (ConvoyVehicle v in convoy)
            {
                float t = 0f;
                int shots = 0;
                while (!v.IsDefeated && t < 20f)
                {
                    if (playerHp.CurrentHealth < 50f) playerHp.ResetHealth();
                    if (weaponCtrl.CurrentAmmo > 0 && !weaponCtrl.IsReloading)
                    {
                        Vector3 p0 = v.transform.position;
                        yield return new WaitForFixedUpdate();
                        Vector3 measuredVel = (v.transform.position - p0) / Time.fixedDeltaTime;
                        AimWithLead(camCtrl, v.transform.position + Vector3.up * 1.15f, measuredVel, 54f, 1.4f);
                        yield return null;
                        if (weaponCtrl.TryFirePublic()) shots++;
                        yield return new WaitForSeconds(1.3f);
                        t += 1.3f;
                    }
                    else
                    {
                        t += Time.deltaTime;
                        yield return null;
                    }
                }
                Assert.IsTrue(v.IsDefeated, $"Convoy vehicle {v.name} should be defeated. HP={v.CurrentHealth}, pos={v.transform.position}, shots={shots}, ammo={weaponCtrl.CurrentAmmo}/{weaponCtrl.CurrentReserveAmmo}");
            }

            Assert.AreEqual(7, mission.DefeatedTargets);
            Assert.AreEqual(MissionState.Completed, mission.State);
        }

        [UnityTest]
        public IEnumerator Level07_CombinedArms_ConvoyAndHelicopter_DefeatCompletesMission()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level07_CombinedArms", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            WeaponController weaponCtrl = Object.FindAnyObjectByType<WeaponController>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            HealthComponent playerHp = Object.FindAnyObjectByType<PlayerMotor>()?.GetComponent<HealthComponent>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(playerHp);
            Assert.AreEqual(9, mission.TotalTargets);
            yield return WaitForObserveEnd();

            GameObject terrain = GameObject.Find("Terrain_Continuous");
            Assert.IsNotNull(terrain, "Level 07 must use stylized Terrain_Continuous.");
            Assert.AreEqual("MobileTacticalFPS/StylizedLowPolyTerrain",
                terrain.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            Assert.AreEqual("MobileTacticalFPS/DesertSkybox", RenderSettings.skybox.shader.name);
            Assert.IsNotNull(Object.FindAnyObjectByType<MobileTacticalFPS.VFX.SlowCloudDrift>());

            ConvoyVehicle[] vehicles = Object.FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            AirTarget heli = Object.FindAnyObjectByType<AirTarget>();
            EnemySoldierAI[] soldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            Assert.AreEqual(3, vehicles.Length);
            Assert.IsNotNull(heli);
            Assert.AreEqual(5, soldiers.Length);

            foreach (EnemySoldierAI s in soldiers)
            {
                NavMeshAgent agent = s.GetComponent<NavMeshAgent>();
                Assert.IsNotNull(agent);
                Assert.IsTrue(agent.isOnNavMesh, $"L7 soldier {s.name} must be on baked NavMesh.");
            }

            // Step player forward to ridge front edge for clean downward firing arc across the highway (matches Level 02 test)
            CharacterController pcc = camCtrl.GetComponent<CharacterController>();
            pcc.enabled = false;
            camCtrl.transform.position = new Vector3(0f, 4.18f, 4.2f);
            pcc.enabled = true;
            yield return new WaitForFixedUpdate();

            // Step 1: Ambush all 3 convoy vehicles FIRST with RPG-7 before alerting the highway early
            switcher.EquipBySlot(1);
            while (switcher.IsSwitching) yield return null;
            yield return null;
            Assert.AreEqual(9, weaponCtrl.CurrentReserveAmmo, "L7 RPG should start with 1+9=10 rockets.");
            float projSpeed = switcher.CurrentWeapon.Data.projectileSpeed;
            float projDrop = switcher.CurrentWeapon.Data.projectileGravityDrop;

            // Target rear -> middle -> front with synced FixedUpdate velocity lead so knocked-out wrecks never shield trailing vehicles
            System.Array.Sort(vehicles, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            foreach (ConvoyVehicle v in vehicles)
            {
                float guard = 0f;
                while (!v.IsDefeated && guard < 24f)
                {
                    if (playerHp.CurrentHealth < 50f) playerHp.ResetHealth();
                    if (weaponCtrl.CurrentAmmo > 0 && !weaponCtrl.IsReloading)
                    {
                        yield return new WaitForFixedUpdate();
                        Vector3 p0 = v.transform.position;
                        float t0 = Time.fixedTime;
                        yield return new WaitForFixedUpdate();
                        float fdt = Mathf.Max(0.001f, Time.fixedTime - t0);
                        Vector3 measuredVel = (v.transform.position - p0) / fdt;
                        AimWithLead(camCtrl, v.transform.position + Vector3.up * 1.0f, measuredVel, projSpeed, projDrop);
                        yield return null;
                        weaponCtrl.TryFirePublic();
                        yield return new WaitForSeconds(1.5f);
                        guard += 1.5f;
                    }
                    else
                    {
                        guard += Time.deltaTime;
                        yield return null;
                    }
                }
                Assert.IsTrue(v.IsDefeated, $"L7 vehicle {v.name} should be defeated. HP={v.CurrentHealth}, pos={v.transform.position}, ammo={weaponCtrl.CurrentAmmo}/{weaponCtrl.CurrentReserveAmmo}");
            }

            // Step 2: Clear 5 Enemies_L7 infantry with AK-74
            switcher.EquipBySlot(2);
            while (switcher.IsSwitching) yield return null;
            yield return null;
            foreach (EnemySoldierAI s in soldiers)
            {
                float timeout = 0f;
                while (!s.IsDefeated && timeout < 6f)
                {
                    if (playerHp.CurrentHealth < 50f) playerHp.ResetHealth();
                    AimAtWorldPoint(camCtrl, s.transform.position + Vector3.up * 1.15f);
                    yield return null;
                    weaponCtrl.TryFirePublic();
                    timeout += 0.11f;
                    yield return new WaitForSeconds(0.11f);
                }
                Assert.IsTrue(s.IsDefeated, $"L7 soldier {s.name} should be defeated.");
            }

            // Step 3: Defeat Escort Helicopter with AK-74
            float heliTimer = 0f;
            while (!heli.IsDefeated && heliTimer < 14f)
            {
                if (playerHp.CurrentHealth < 50f) playerHp.ResetHealth();
                AimAtWorldPoint(camCtrl, heli.transform.position + Vector3.up * 1.2f);
                weaponCtrl.TryFirePublic();
                heliTimer += 0.11f;
                yield return new WaitForSeconds(0.11f);
            }

            Assert.IsTrue(heli.IsDefeated, "L7 Helicopter should be defeated.");
            Assert.GreaterOrEqual(mission.DefeatedTargets, 9, "All 9 core targets (plus any killed alarm reinforcements) should be counted.");
            Assert.AreEqual(MissionState.Completed, mission.State);
        }

        [UnityTest]
        public IEnumerator Level08_HangarRaid_IndoorOutdoorNavMesh_And8SoldiersCleared()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level08_HangarRaid", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            WeaponController weaponCtrl = Object.FindAnyObjectByType<WeaponController>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            HealthComponent playerHp = Object.FindAnyObjectByType<PlayerMotor>()?.GetComponent<HealthComponent>();

            HangarCaptureZone raidZone = Object.FindAnyObjectByType<HangarCaptureZone>();
            Assert.IsNotNull(mission);
            Assert.IsNotNull(raidZone);
            Assert.AreEqual(raidZone.UseThreePhaseRaid ? 1 : 8, mission.TotalTargets);
            yield return WaitForObserveEnd();

            GameObject terrain = GameObject.Find("Terrain_Continuous");
            Assert.IsNotNull(terrain, "Level 08 must use stylized Terrain_Continuous.");
            Assert.AreEqual("MobileTacticalFPS/StylizedLowPolyTerrain",
                terrain.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            Assert.AreEqual("MobileTacticalFPS/DesertSkybox", RenderSettings.skybox.shader.name);
            Assert.IsNotNull(Object.FindAnyObjectByType<MobileTacticalFPS.VFX.SlowCloudDrift>());

            // Verify unified courtyard -> hangar interior NavMesh connectivity
            NavMeshPath path = new NavMeshPath();
            bool foundPath = NavMesh.CalculatePath(new Vector3(0f, 0f, -11f), new Vector3(0f, 0f, 32f), NavMesh.AllAreas, path);
            Assert.IsTrue(foundPath && path.status == NavMeshPathStatus.PathComplete, $"Courtyard-to-hangar interior NavMesh path must be complete (status={path.status}).");

            EnemySoldierAI[] soldiers = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            Assert.AreEqual(8, soldiers.Length);

            // Verify 2x headshot multiplier on first soldier
            EnemySoldierAI headshotTarget = soldiers[0];
            float hpBefore = headshotTarget.CurrentHealth;
            headshotTarget.TakeDamage(new DamageInfo
            {
                Amount = 30f,
                HitPoint = headshotTarget.transform.position + Vector3.up * 1.56f,
                Type = DamageType.Bullet
            });
            Assert.AreEqual(hpBefore - 60f, headshotTarget.CurrentHealth, 0.5f, "Headshot should apply 2x bullet damage.");

            switcher.EquipBySlot(1);
            while (switcher.IsSwitching) yield return null;
            yield return null;

            CharacterController cc = camCtrl.GetComponent<CharacterController>();
            foreach (EnemySoldierAI s in soldiers)
            {
                // Move player safely in front of soldier if obscured by hangar wall/crates so raycast hits cleanly
                cc.enabled = false;
                camCtrl.transform.position = s.transform.position - s.transform.forward * 4.5f;
                cc.enabled = true;
                yield return new WaitForFixedUpdate();

                float timeout = 0f;
                while (!s.IsDefeated && timeout < 6f)
                {
                    if (playerHp.CurrentHealth < 50f) playerHp.ResetHealth();
                    AimAtWorldPoint(camCtrl, s.transform.position + Vector3.up * 1.15f);
                    weaponCtrl.TryFirePublic();
                    timeout += 0.11f;
                    yield return new WaitForSeconds(0.11f);
                }
                Assert.IsTrue(s.IsDefeated, $"Hangar soldier {s.name} should be cleared.");
            }

            // Complete 3-phase HangarCaptureZone raid (stand in capture zone -> clear counterattack wave)
            HangarCaptureZone zone = Object.FindAnyObjectByType<HangarCaptureZone>();
            if (zone != null && zone.UseThreePhaseRaid && mission.State != MissionState.Completed)
            {
                cc.enabled = false;
                camCtrl.transform.position = new Vector3(0f, 0.08f, 25f);
                cc.enabled = true;
                yield return new WaitForFixedUpdate();

                float capTimer = 0f;
                while (zone.RaidPhase != HangarRaidPhase.CounterAttackDefense && mission.State != MissionState.Completed && capTimer < 16f)
                {
                    if (playerHp.CurrentHealth < 50f) playerHp.ResetHealth();
                    capTimer += Time.deltaTime;
                    yield return null;
                }

                // Clear spawned counterattack wave guards
                float waveGuard = 0f;
                while (mission.State != MissionState.Completed && waveGuard < 25f)
                {
                    EnemySoldierAI[] remaining = Object.FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
                    EnemySoldierAI alive = null;
                    foreach (EnemySoldierAI r in remaining)
                    {
                        if (r && !r.IsDefeated) { alive = r; break; }
                    }
                    if (alive == null)
                    {
                        waveGuard += 0.1f;
                        yield return new WaitForSeconds(0.1f);
                        continue;
                    }
                    cc.enabled = false;
                    camCtrl.transform.position = alive.transform.position - alive.transform.forward * 4.5f;
                    cc.enabled = true;
                    yield return new WaitForFixedUpdate();

                    float t = 0f;
                    while (alive && !alive.IsDefeated && t < 6f)
                    {
                        if (playerHp.CurrentHealth < 50f) playerHp.ResetHealth();
                        AimAtWorldPoint(camCtrl, alive.transform.position + Vector3.up * 1.15f);
                        weaponCtrl.TryFirePublic();
                        t += 0.11f;
                        yield return new WaitForSeconds(0.11f);
                    }
                    waveGuard += t + 0.1f;
                }
            }

            Assert.AreEqual(MissionState.Completed, mission.State);

            // L8 final mission: ResultPanel shows ANA MENÜ and hides SONRAKİ BÖLÜM
            Assert.IsNull(GameObject.Find("NextLevelButton"), "Level 8 should hide NextLevelButton.");
            Assert.IsNotNull(GameObject.Find("MainMenuButton"), "Level 8 result panel must expose MainMenuButton.");
        }

        [UnityTest]
        public IEnumerator MainMenu_Has8LevelCards_AllBuildScenesExistAndMatch()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;

            Button playBtn = GameObject.Find("PlayButton")?.GetComponent<Button>();
            Assert.IsNotNull(playBtn, "MainMenu PlayButton missing.");
            playBtn.onClick.Invoke();
            float wait = 0f;
            while (!GameObject.Find("LevelButton_01") && wait < 2f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            string[] expectedScenes =
            {
                "Level01_MineAmbush",
                "Level02_RpgConvoy",
                "Level03_DroneDefense",
                "Level04_HelicopterDown",
                "Level05_BixiAntiAir",
                "Level06_ConvoyInfantry",
                "Level07_CombinedArms",
                "Level08_HangarRaid"
            };

            for (int i = 0; i < expectedScenes.Length; i++)
            {
                GameObject btnGo = GameObject.Find($"LevelButton_{i + 1:00}");
                Assert.IsNotNull(btnGo, $"MainMenu button LevelButton_{i + 1:00} missing.");
                Button btn = btnGo.GetComponent<Button>();
                Assert.IsNotNull(btn);
                Assert.IsTrue(btn.interactable, $"LevelButton_{i + 1:00} for {expectedScenes[i]} must be interactable.");
                Assert.IsTrue(Application.CanStreamedLevelBeLoaded(expectedScenes[i]), $"Build settings must include {expectedScenes[i]}.");
            }
        }

        private static IEnumerator WaitForObserveEnd()
        {
            MissionSequenceController seq = Object.FindAnyObjectByType<MissionSequenceController>();
            float wait = 0f;
            while (seq && seq.IsObserveOrBriefingActive && wait < 12f)
            {
                wait += Time.deltaTime;
                yield return null;
            }
            yield return null;
        }

        private static void AimAtWorldPoint(CameraModeController camCtrl, Vector3 worldPoint)
        {
            Vector3 dir = (worldPoint - camCtrl.CameraPivot.position).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(dir.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
            camCtrl.SetRotation(yaw, pitch);
        }

        private static void AimWithLead(CameraModeController camCtrl, Vector3 targetPos, Vector3 targetVelocity, float projectileSpeed, float gravityDrop)
        {
            Vector3 origin = camCtrl.CameraPivot.position;
            float speed = Mathf.Max(1f, projectileSpeed);
            float t = Vector3.Distance(origin, targetPos) / speed;
            Vector3 predicted = targetPos + targetVelocity * t;
            t = Vector3.Distance(origin, predicted) / speed;
            predicted = targetPos + targetVelocity * t + Vector3.up * (0.5f * gravityDrop * t * t);
            AimAtWorldPoint(camCtrl, predicted);
        }
    }
}
