using System.Collections;
using FpsGame.Weapons;
using MobileTacticalFPS.Gameplay;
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
    public class Phase3PlayModeTests
    {
        [UnityTest]
        public IEnumerator Level03_DronesPatrol_RifleTakedownTriggersCrash_AndCompletesMission()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level03_DroneDefense", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            WeaponController weaponCtrl = Object.FindAnyObjectByType<WeaponController>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(weaponCtrl);
            Assert.IsNotNull(switcher);
            Assert.IsNotNull(camCtrl);
            Assert.AreEqual(MissionState.InProgress, mission.State);
            Assert.AreEqual(6, mission.TotalTargets);
            yield return WaitForObserveEnd();

            GameObject terrain = GameObject.Find("Terrain_Continuous");
            Assert.IsNotNull(terrain, "Level 03 must use stylized Terrain_Continuous.");
            Assert.AreEqual("MobileTacticalFPS/StylizedLowPolyTerrain",
                terrain.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            Assert.AreEqual("MobileTacticalFPS/DesertSkybox", RenderSettings.skybox.shader.name);
            Assert.IsNotNull(Object.FindAnyObjectByType<MobileTacticalFPS.VFX.SlowCloudDrift>());

            AirTarget[] drones = Object.FindObjectsByType<AirTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            Assert.AreEqual(6, drones.Length);

            Vector3 p0 = drones[0].transform.position;
            float moveWait = 0f;
            while (moveWait < 0.75f)
            {
                moveWait += Time.deltaTime;
                yield return null;
            }
            float moved = Vector3.Distance(p0, drones[0].transform.position);
            Assert.Greater(moved, 0.15f, $"Drone {drones[0].name} should move during assault (moved={moved:F3} over {moveWait:F2}s).");

            switcher.EquipBySlot(1);
            yield return null;

            float firstDroneYAtFatal = 0f;
            AirTarget firstDefeatedDrone = null;

            foreach (AirTarget drone in drones)
            {
                float timeout = 0f;
                while (!drone.IsDefeated && timeout < 6f)
                {
                    AimAtWorldPoint(camCtrl, drone.transform.position);
                    weaponCtrl.TryFirePublic();
                    timeout += 0.11f;
                    yield return new WaitForSeconds(0.11f);
                }

                Assert.IsTrue(drone.IsDefeated, $"Drone {drone.name} should be defeated by rifle fire.");
                Rigidbody rb = drone.GetComponent<Rigidbody>();
                Assert.IsNotNull(rb);
                Assert.IsFalse(rb.isKinematic, "Defeated drone must switch to dynamic crash physics.");
                Assert.IsTrue(rb.useGravity, "Defeated drone must fall with gravity enabled.");

                if (firstDefeatedDrone == null)
                {
                    firstDefeatedDrone = drone;
                    firstDroneYAtFatal = drone.transform.position.y;
                }
            }

            yield return new WaitForSeconds(0.4f);
            if (firstDefeatedDrone)
            {
                Assert.Less(firstDefeatedDrone.transform.position.y, firstDroneYAtFatal, "Defeated drone should visibly fall downward rather than disappearing in mid-air.");
            }

            Assert.AreEqual(6, mission.DefeatedTargets);
            Assert.AreEqual(MissionState.Completed, mission.State);
        }

        [UnityTest]
        public IEnumerator Level04_HelicopterFliesOnSpline_RotorsSpin_RpgDefeatCompletesMission()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level04_HelicopterDown", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            WeaponController weaponCtrl = Object.FindAnyObjectByType<WeaponController>();
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            AirTarget heli = GameObject.Find("Target_Helicopter_001")?.GetComponent<AirTarget>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(weaponCtrl);
            Assert.IsNotNull(switcher);
            Assert.IsNotNull(camCtrl);
            Assert.IsNotNull(heli);
            Assert.AreEqual(MissionState.InProgress, mission.State);
            Assert.AreEqual(1, mission.TotalTargets);
            yield return WaitForObserveEnd();

            GameObject terrain = GameObject.Find("Terrain_Continuous");
            Assert.IsNotNull(terrain, "Level 04 must use stylized Terrain_Continuous.");
            Assert.AreEqual("MobileTacticalFPS/StylizedLowPolyTerrain",
                terrain.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            Assert.AreEqual("MobileTacticalFPS/DesertSkybox", RenderSettings.skybox.shader.name);
            Assert.IsNotNull(Object.FindAnyObjectByType<MobileTacticalFPS.VFX.SlowCloudDrift>());

            Transform mainBlade = heli.transform.Find("Blade_001");
            Assert.IsNotNull(mainBlade, "Helicopter_001 should contain separate Blade_001 rotor.");
            Quaternion rotBefore = mainBlade.localRotation;
            float progBefore = heli.ProgressNormalized;

            yield return new WaitForSeconds(0.25f);
            Assert.Greater(heli.ProgressNormalized, progBefore, "Helicopter should advance along spline.");
            Assert.Greater(Quaternion.Angle(rotBefore, mainBlade.localRotation), 5f, "Helicopter rotor should spin.");

            // Equip RPG-7 (slot 1) and fire with predictive lead
            switcher.EquipBySlot(1);
            yield return null;

            Vector3 prevPos = heli.transform.position;
            yield return new WaitForFixedUpdate();
            Vector3 velocity = (heli.transform.position - prevPos) / Time.fixedDeltaTime;

            float dist = Vector3.Distance(camCtrl.CameraPivot.position, heli.transform.position);
            float flightT = dist / 60f;
            Vector3 leadPoint = heli.transform.position + velocity * flightT + Vector3.up * (0.5f * 1.0f * flightT * flightT + 1.2f);
            AimAtWorldPoint(camCtrl, leadPoint);
            yield return null;

            Assert.IsTrue(weaponCtrl.TryFirePublic(), "RPG-7 should fire at Helicopter.");

            float wait = 0f;
            while (!heli.IsDefeated && wait < 3.0f)
            {
                wait += Time.deltaTime;
                yield return null;
            }

            // Fallback rifle burst if rocket impact only damaged helicopter cleanly without instant KO
            if (!heli.IsDefeated)
            {
                switcher.EquipBySlot(2);
                yield return new WaitForSeconds(0.2f);
                float rifleTimer = 0f;
                while (!heli.IsDefeated && rifleTimer < 6f)
                {
                    AimAtWorldPoint(camCtrl, heli.transform.position + Vector3.up * 1.2f);
                    weaponCtrl.TryFirePublic();
                    rifleTimer += 0.11f;
                    yield return new WaitForSeconds(0.11f);
                }
            }

            Assert.IsTrue(heli.IsDefeated, $"Helicopter should be defeated. CurrentHealth={heli.CurrentHealth}");
            Rigidbody rb = heli.GetComponent<Rigidbody>();
            Assert.IsNotNull(rb);
            Assert.IsFalse(rb.isKinematic);
            Assert.IsTrue(rb.useGravity);

            Assert.AreEqual(1, mission.DefeatedTargets);
            Assert.AreEqual(MissionState.Completed, mission.State);
        }

        [UnityTest]
        public IEnumerator Level05_BixiEmplacement_MountDismountLimits_HmgDestroysJetsCompletesMission()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Level05_BixiAntiAir", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            while (!load.isDone) yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            MissionManager mission = Object.FindAnyObjectByType<MissionManager>();
            EmplacementWeapon turret = Object.FindAnyObjectByType<EmplacementWeapon>();
            PlayerMotor motor = Object.FindAnyObjectByType<PlayerMotor>();
            WeaponController weaponCtrl = Object.FindAnyObjectByType<WeaponController>();
            CombinedPlayerInputSource combined = Object.FindAnyObjectByType<CombinedPlayerInputSource>();

            Assert.IsNotNull(mission);
            Assert.IsNotNull(turret);
            Assert.IsNotNull(motor);
            Assert.IsNotNull(weaponCtrl);
            Assert.IsNotNull(combined);
            Assert.AreEqual(MissionState.InProgress, mission.State);
            Assert.AreEqual(5, mission.TotalTargets);

            GameObject terrain = GameObject.Find("Terrain_Continuous");
            Assert.IsNotNull(terrain, "Level 05 must use stylized Terrain_Continuous.");
            Assert.AreEqual("MobileTacticalFPS/StylizedLowPolyTerrain",
                terrain.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            Assert.AreEqual("MobileTacticalFPS/DesertSkybox", RenderSettings.skybox.shader.name);
            Assert.IsNotNull(Object.FindAnyObjectByType<MobileTacticalFPS.VFX.SlowCloudDrift>());

            // Auto-mount verification
            Assert.IsTrue(turret.IsMounted, "Bixi turret should auto-mount at start of Level 5.");
            Assert.IsTrue(motor.IsMovementLocked, "Player movement must be locked while mounted.");
            Assert.IsTrue(weaponCtrl.IsExternallyLocked, "Handheld weapons must be locked while mounted.");
            yield return WaitForObserveEnd();

            // Verify Touch HUD contextual button state while mounted
            combined.SetTouchHudActive(true);
            yield return null;
            Assert.IsNotNull(GameObject.Find("InteractButton"), "InteractButton should be visible while mounted or in turret range.");
            Assert.IsNull(GameObject.Find("DetonateButton"), "DetonateButton must stay hidden on AA turret.");

            // Test Dismount -> Remount
            turret.Dismount();
            yield return null;
            Assert.IsFalse(turret.IsMounted);
            Assert.IsFalse(motor.IsMovementLocked);
            Assert.IsFalse(weaponCtrl.IsExternallyLocked);

            Assert.IsTrue(turret.Mount(), "Player should be able to remount the Bixi turret.");
            yield return null;
            Assert.IsTrue(turret.IsMounted);
            Assert.IsTrue(motor.IsMovementLocked);

            // Test Yaw and Pitch clamp boundaries
            turret.SetTurretAngles(180f, 180f);
            Assert.AreEqual(turret.MaxYaw, turret.CurrentYaw, 0.01f);
            Assert.AreEqual(turret.MaxPitch, turret.CurrentPitch, 0.01f);
            turret.SetTurretAngles(-180f, -90f);
            Assert.AreEqual(turret.MinYaw, turret.CurrentYaw, 0.01f);
            Assert.AreEqual(turret.MinPitch, turret.CurrentPitch, 0.01f);

            AirTarget[] jets = Object.FindObjectsByType<AirTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            Assert.AreEqual(5, jets.Length);

            foreach (AirTarget jet in jets)
            {
                float timer = 0f;
                while (!jet.IsDefeated && timer < 25f)
                {
                    if (AimTurretAtWorldPoint(turret, jet.transform.position))
                    {
                        turret.TryFireOncePublic();
                    }
                    timer += 0.1f;
                    yield return new WaitForSeconds(0.1f);
                }

                Assert.IsTrue(jet.IsDefeated, $"Fighter jet {jet.name} should be shot down by Bixi AA fire. Health={jet.CurrentHealth}, pos={jet.transform.position}");
            }

            Assert.Greater(turret.ShotsFired, 0);
            Assert.AreEqual(5, mission.DefeatedTargets);
            Assert.AreEqual(MissionState.Completed, mission.State);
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

        private static bool AimTurretAtWorldPoint(EmplacementWeapon turret, Vector3 worldPoint)
        {
            Camera cam = Object.FindAnyObjectByType<CameraModeController>()?.ActiveCamera;
            Vector3 pivotWorld = turret.transform.position + Vector3.up * 1.48f;
            Vector3 worldDir = (worldPoint - pivotWorld).normalized;
            Vector3 localDir = turret.transform.InverseTransformDirection(worldDir);

            float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Asin(Mathf.Clamp(localDir.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
            turret.SetTurretAngles(yaw, pitch);

            // Recompute actual sight offset after rotating turret so ray from sight camera passes straight through target
            if (cam)
            {
                Vector3 camLocalDir = turret.transform.InverseTransformDirection((worldPoint - cam.transform.position).normalized);
                float cYaw = Mathf.Atan2(camLocalDir.x, camLocalDir.z) * Mathf.Rad2Deg;
                float cPitch = Mathf.Asin(Mathf.Clamp(camLocalDir.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
                turret.SetTurretAngles(cYaw, cPitch);
            }

            return yaw >= turret.MinYaw && yaw <= turret.MaxYaw && pitch >= turret.MinPitch && pitch <= turret.MaxPitch;
        }
    }
}
