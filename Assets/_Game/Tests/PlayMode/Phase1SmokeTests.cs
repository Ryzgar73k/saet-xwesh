using System.Collections;
using FpsGame.Weapons;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MobileTacticalFPS.Tests
{
    public class Phase1SmokeTests
    {
        [UnityTest]
        public IEnumerator Phase1Sandbox_RuntimeSystems_WorkWithoutErrors()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Phase1_Sandbox", LoadSceneMode.Single);
            Assert.IsNotNull(load, "Phase1_Sandbox scene could not be loaded (check EditorBuildSettings).");
            while (!load.isDone)
                yield return null;

            yield return null;
            yield return new WaitForFixedUpdate();
            yield return null;

            // 1. EventSystem & InputSystemUIInputModule
            EventSystem[] eventSystems = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
            Assert.AreEqual(1, eventSystems.Length, "Expected exactly 1 EventSystem.");
            Assert.IsNotNull(eventSystems[0].GetComponent<InputSystemUIInputModule>(), "Expected InputSystemUIInputModule.");
            Assert.IsNull(eventSystems[0].GetComponent<StandaloneInputModule>(), "StandaloneInputModule must not be present.");

            // 2. CanvasScaler, SafeArea & HUD layout sizes
            CanvasScaler scaler = Object.FindAnyObjectByType<CanvasScaler>();
            Assert.IsNotNull(scaler);
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
            Assert.AreEqual(1920f, scaler.referenceResolution.x, 0.1f);
            Assert.AreEqual(1080f, scaler.referenceResolution.y, 0.1f);
            Assert.AreEqual(0.5f, scaler.matchWidthOrHeight, 0.01f);

            SafeAreaFitter safeArea = Object.FindAnyObjectByType<SafeAreaFitter>(FindObjectsInactive.Include);
            Assert.IsNotNull(safeArea);

            Canvas.ForceUpdateCanvases();
            foreach (string rectName in new[] { "CrosshairRoot", "WeaponNameText", "AmmoText", "CameraModeText" })
            {
                GameObject go = GameObject.Find(rectName);
                Assert.IsNotNull(go, $"Missing HUD element: {rectName}");
                RectTransform rt = go.GetComponent<RectTransform>();
                Assert.Greater(rt.rect.width, 0f, $"{rectName} width must be > 0");
                Assert.Greater(rt.rect.height, 0f, $"{rectName} height must be > 0");
            }

            // 3. Multi-touch pointerId isolation (VirtualJoystick + TouchLookArea simultaneously)
            CombinedPlayerInputSource combined = Object.FindAnyObjectByType<CombinedPlayerInputSource>();
            Assert.IsNotNull(combined);
            combined.SetTouchHudActive(true);
            yield return null;

            VirtualJoystick joystick = Object.FindAnyObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
            TouchLookArea lookArea = Object.FindAnyObjectByType<TouchLookArea>(FindObjectsInactive.Include);
            Assert.IsNotNull(joystick);
            Assert.IsNotNull(lookArea);

            RectTransform joyRt = joystick.GetComponent<RectTransform>();
            Vector2 joyScreenCenter = RectTransformUtility.WorldToScreenPoint(null, joyRt.position);

            var downJoy = new PointerEventData(eventSystems[0]) { pointerId = 101, position = joyScreenCenter };
            var dragJoy = new PointerEventData(eventSystems[0]) { pointerId = 101, position = joyScreenCenter + new Vector2(0f, 50f) };
            joystick.OnPointerDown(downJoy);
            joystick.OnDrag(dragJoy);

            var downLook = new PointerEventData(eventSystems[0]) { pointerId = 102, position = new Vector2(1400f, 500f) };
            var dragLook = new PointerEventData(eventSystems[0]) { pointerId = 102, position = new Vector2(1440f, 520f), delta = new Vector2(40f, 20f) };
            lookArea.OnPointerDown(downLook);
            lookArea.OnDrag(dragLook);

            // Stranger pointerId must not affect active joystick or look area
            joystick.OnPointerUp(new PointerEventData(eventSystems[0]) { pointerId = 999 });
            lookArea.OnPointerUp(new PointerEventData(eventSystems[0]) { pointerId = 999 });

            Assert.Greater(joystick.Value.y, 0.2f, "VirtualJoystick should keep active value for pointerId 101.");
            Assert.IsTrue(lookArea.IsDragging, "TouchLookArea should keep dragging for pointerId 102.");
            Vector2 lookDelta = lookArea.ConsumeLookDelta();
            Assert.Greater(lookDelta.x, 0.5f, "TouchLookArea should accumulate delta for pointerId 102.");

            joystick.OnPointerUp(new PointerEventData(eventSystems[0]) { pointerId = 101 });
            lookArea.OnPointerUp(new PointerEventData(eventSystems[0]) { pointerId = 102 });
            combined.SetTouchHudActive(false);

            // 4. PlayerMotor, CameraModeController (FPS <-> TPS), Recoil & Shake
            PlayerMotor motor = Object.FindAnyObjectByType<PlayerMotor>();
            CameraModeController camCtrl = Object.FindAnyObjectByType<CameraModeController>();
            Assert.IsNotNull(motor);
            Assert.IsNotNull(camCtrl);
            Assert.IsTrue(motor.IsGrounded, "PlayerMotor should be grounded on sandbox floor.");
            Assert.AreEqual(CameraViewMode.FirstPerson, camCtrl.CurrentMode);

            camCtrl.ToggleCameraMode();
            yield return null;
            Assert.AreEqual(CameraViewMode.ThirdPerson, camCtrl.CurrentMode);
            camCtrl.ToggleCameraMode();
            yield return null;
            Assert.AreEqual(CameraViewMode.FirstPerson, camCtrl.CurrentMode);

            camCtrl.AddRecoil(1.5f, 0.2f);
            camCtrl.AddExplosionShake(0.15f, 0.2f);
            yield return null;

            // 5. Weapon fire -> IDamageable hit + Weapon switch
            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            WeaponController weaponCtrl = Object.FindAnyObjectByType<WeaponController>();
            Assert.IsNotNull(switcher);
            Assert.IsNotNull(weaponCtrl);
            Assert.AreEqual("ak74", switcher.CurrentWeapon.WeaponId);
            Assert.AreEqual(30, weaponCtrl.CurrentAmmo);

            GameObject targetCylinder = GameObject.Find("Target_02_Cylinder");
            Assert.IsNotNull(targetCylinder);
            HealthComponent targetHealth = targetCylinder.GetComponent<HealthComponent>();
            Assert.IsNotNull(targetHealth);
            float initialHp = targetHealth.CurrentHealth;

            // Aim camera center straight at Target_02_Cylinder
            Vector3 toTarget = (targetCylinder.transform.position - camCtrl.CameraPivot.position).normalized;
            float pitchToTarget = -Mathf.Asin(toTarget.y) * Mathf.Rad2Deg;
            camCtrl.ActiveCamera.transform.LookAt(targetCylinder.transform.position);
            // Align player transform yaw so raycast hits directly
            Vector3 flatForward = new Vector3(toTarget.x, 0f, toTarget.z).normalized;
            motor.transform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
            camCtrl.CameraPivot.localRotation = Quaternion.Euler(pitchToTarget, 0f, 0f);

            bool fired = weaponCtrl.TryFirePublic();
            Assert.IsTrue(fired, "AK-74 should fire.");
            Assert.AreEqual(29, weaponCtrl.CurrentAmmo, "Ammo should decrement to 29.");
            Assert.Less(targetHealth.CurrentHealth, initialHp, "Target_02_Cylinder should take damage from hitscan fire.");

            bool switched = switcher.EquipById("m1911");
            Assert.IsTrue(switched, "Switching to M1911 should succeed.");
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual("m1911", switcher.CurrentWeapon.WeaponId);
            Assert.AreEqual(12, weaponCtrl.CurrentAmmo);
        }
    }
}
