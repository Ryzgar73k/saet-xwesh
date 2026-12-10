using System.Collections;
using FpsGame.Gameplay;
using FpsGame.Weapons;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MobileTacticalFPS.Tests
{
    public class Phase2PlayModeTests
    {
        [UnityTest]
        public IEnumerator Level01_ConvoyMovesOnSpline_MinePlantAndDetonate_CompletesMission()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level01_MineAmbush", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            Assert.IsNotNull(mission);
            Assert.AreEqual(MissionState.InProgress, mission.State);
            Assert.AreEqual(3, mission.TotalTargets);

            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            ConvoyVehicle h2 = GameObject.Find("Convoy_Hummer_02")?.GetComponent<ConvoyVehicle>();
            ConvoyVehicle h3 = GameObject.Find("Convoy_Hummer_03")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(h1);
            Assert.IsNotNull(h2);
            Assert.IsNotNull(h3);

            float startProgress = h1.SplineProgress;
            yield return new WaitForSeconds(0.25f);
            Assert.Greater(h1.SplineProgress, startProgress, "ConvoyVehicle should advance along SplineContainer.");

            MinePlantingController mineCtrl = Object.FindAnyObjectByType<MinePlantingController>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            CombinedPlayerInputSource combined = Object.FindAnyObjectByType<CombinedPlayerInputSource>();
            Assert.IsNotNull(mineCtrl);
            Assert.IsNotNull(camCtrl);
            Assert.IsTrue(mineCtrl.IsMineEquipped);
            Assert.AreEqual(3, mineCtrl.RemainingMines);

            combined.SetTouchHudActive(true);
            yield return null;

            GameObject detonateBtn = GameObject.Find("DetonateButton");
            Assert.IsNull(detonateBtn, "DetonateButton should remain inactive until at least 1 mine is planted.");

            // Plant 1 mine next to each Hummer by moving player near each vehicle and aiming at the road
            ConvoyVehicle[] targets = { h1, h2, h3 };
            foreach (ConvoyVehicle v in targets)
            {
                CharacterController cc = camCtrl.GetComponent<CharacterController>();
                cc.enabled = false;
                camCtrl.transform.position = v.transform.position - v.transform.right * 2.5f + Vector3.up * 0.05f;
                cc.enabled = true;
                yield return new WaitForFixedUpdate();

                Vector3 lookTarget = camCtrl.transform.position + camCtrl.transform.forward * 1.4f;
                lookTarget.y = v.transform.position.y;
                camCtrl.ActiveCamera.transform.LookAt(lookTarget);

                bool planted = mineCtrl.TryPlantMine();
                Assert.IsTrue(planted, $"Should plant mine next to {v.name}");
            }

            Assert.AreEqual(0, mineCtrl.RemainingMines);
            Assert.AreEqual(3, mineCtrl.PlantedMineCount);

            // Verify contextual Detonate button is now visible in Touch HUD
            Transform touchRoot = GameObject.Find("TouchControlsRoot")?.transform;
            Transform detTf = touchRoot ? touchRoot.Find("DetonateButton") : null;
            Assert.IsNotNull(detTf);
            Assert.IsTrue(detTf.gameObject.activeSelf, "DetonateButton must become visible when planted mines > 0.");

            bool detonated = mineCtrl.DetonateAll();
            Assert.IsTrue(detonated);
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(h1.IsHitByBlast);
            Assert.IsTrue(h2.IsHitByBlast);
            Assert.IsTrue(h3.IsHitByBlast);
            Assert.AreEqual(MissionState.Completed, mission.State);
            Assert.AreEqual(3, mission.DefeatedTargets);

            GameObject resultPanel = GameObject.Find("ResultPanel");
            Assert.IsNotNull(resultPanel, "ResultPanel should activate on mission completion.");
            Assert.IsNotNull(resultPanel.transform.Find("NextLevelButton")?.gameObject.activeSelf == true ? resultPanel : null);
        }

        [UnityTest]
        public IEnumerator Level01_ExhaustingMines_WithSurvivingVehicles_FailsAfterDelay()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level01_MineAmbush", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return new WaitForSeconds(0.15f);

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            MinePlantingController mineCtrl = Object.FindAnyObjectByType<MinePlantingController>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();

            // Plant all 3 mines far away from the convoy (at player spawn z=-1)
            for (int i = 0; i < 3; i++)
            {
                Vector3 groundSpot = camCtrl.transform.position + camCtrl.transform.forward * (1.2f + i * 0.4f);
                groundSpot.y = 0f;
                AimAtPoint(camCtrl, groundSpot);
                yield return null;
                Assert.IsTrue(mineCtrl.TryPlantMine());
            }

            Assert.AreEqual(0, mineCtrl.RemainingMines);
            Assert.IsTrue(mineCtrl.DetonateAll());
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(MissionState.InProgress, mission.State, "Should allow grace period before failing.");

            yield return new WaitForSeconds(2.85f);
            Assert.AreEqual(MissionState.Failed, mission.State, "Should fail once failDelaySeconds expires with convoy intact.");

            GameObject resultPanel = GameObject.Find("ResultPanel");
            Assert.IsNotNull(resultPanel);
            Transform nextBtn = resultPanel.transform.Find("NextLevelButton");
            Assert.IsFalse(nextBtn && nextBtn.gameObject.activeSelf, "NextLevelButton must be hidden when mission fails.");
        }

        [UnityTest]
        public IEnumerator Level02_RpgRocket_HitsHummerInOneShot_AndTankRequiresTwoHits()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level02_RpgConvoy", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            WeaponController weaponCtrl = Object.FindAnyObjectByType<WeaponController>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();

            Assert.IsNotNull(mission);
            Assert.AreEqual("rpg7", switcher.CurrentWeapon.WeaponId);
            Assert.AreEqual(1, weaponCtrl.CurrentAmmo);
            Assert.AreEqual(5, weaponCtrl.CurrentReserveAmmo);
            Assert.IsTrue(weaponCtrl.HasLimitedAntiArmorWeapon());

            ConvoyVehicle h1 = GameObject.Find("Convoy_Hummer_01")?.GetComponent<ConvoyVehicle>();
            ConvoyVehicle tank = GameObject.Find("Convoy_Tank_01")?.GetComponent<ConvoyVehicle>();
            Assert.IsNotNull(h1);
            Assert.IsNotNull(tank);

            // Position player with clean line of sight on ridge front
            CharacterController cc = camCtrl.GetComponent<CharacterController>();
            cc.enabled = false;
            camCtrl.transform.position = new Vector3(0f, 4.0f, 2.8f);
            cc.enabled = true;
            yield return new WaitForSeconds(0.15f);

            // 1. Fire RPG #1 at Hummer_01 (1 hit knockout)
            AimWithLead(camCtrl, h1.transform.position + Vector3.up * 0.8f, h1.transform.forward * 5.0f, 60f, 1.0f);
            yield return null;
            Assert.IsTrue(weaponCtrl.TryFirePublic(), "RPG-7 should fire rocket #1.");
            Assert.GreaterOrEqual(RocketProjectile.ActiveCount, 1);

            float timer = 0f;
            while (!h1.IsHitByBlast && timer < 2.5f)
            {
                timer += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(h1.IsHitByBlast, $"Hummer_01 should be knocked out by 1 RPG rocket. CurrentHP={h1.CurrentHealth}, pos={h1.transform.position}");

            // Wait for auto-reload (1.9s)
            yield return new WaitForSeconds(2.1f);
            Assert.AreEqual(1, weaponCtrl.CurrentAmmo);
            Assert.AreEqual(4, weaponCtrl.CurrentReserveAmmo);

            // 2. Fire RPG #2 at Tank_01 (must survive 1st hit)
            float tankHpBefore = tank.CurrentHealth;
            AimWithLead(camCtrl, tank.transform.position + Vector3.up * 1.0f, tank.transform.forward * 4.4f, 60f, 1.0f);
            yield return null;
            Assert.IsTrue(weaponCtrl.TryFirePublic(), "RPG-7 should fire rocket #2 at Tank.");

            timer = 0f;
            while (tank.CurrentHealth >= tankHpBefore && timer < 2.5f)
            {
                timer += Time.deltaTime;
                yield return null;
            }
            Assert.Less(tank.CurrentHealth, tankHpBefore, "Tank should take damage from 1st RPG hit.");
            Assert.IsFalse(tank.IsHitByBlast, "Tank should survive 1st RPG hit.");

            // Wait for reload and fire RPG #3 at Tank_01 (2nd hit knocks out)
            yield return new WaitForSeconds(2.1f);
            AimWithLead(camCtrl, tank.transform.position + Vector3.up * 1.0f, tank.transform.forward * 4.4f, 60f, 1.0f);
            yield return null;
            Assert.IsTrue(weaponCtrl.TryFirePublic(), "RPG-7 should fire rocket #3 at Tank.");

            timer = 0f;
            while (!tank.IsHitByBlast && timer < 2.5f)
            {
                timer += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(tank.IsHitByBlast, "Tank should be knocked out on 2nd RPG hit.");
        }

        private static void AimAtPoint(CameraModeController camCtrl, Vector3 worldPoint)
        {
            Vector3 dir = (worldPoint - camCtrl.CameraPivot.position).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(dir.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
            camCtrl.SetRotation(yaw, pitch);
        }

        private static void AimWithLead(CameraModeController camCtrl, Vector3 targetPos, Vector3 targetVelocity, float projectileSpeed, float gravityDrop)
        {
            float dist = Vector3.Distance(camCtrl.CameraPivot.position, targetPos);
            float t = dist / Mathf.Max(1f, projectileSpeed);
            Vector3 predicted = targetPos + targetVelocity * t + Vector3.up * (0.5f * gravityDrop * t * t);
            AimAtPoint(camCtrl, predicted);
        }
    }
}
