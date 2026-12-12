using System.Collections;
using FpsGame.Weapons;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MobileTacticalFPS.Tests
{
    /// <summary>
    /// Phase 4.1 regression tests for the phone-control fixes:
    /// floating left joystick, Fire-button drag look, and reversed weapon visuals.
    /// </summary>
    public class Phase4_1ControlsFixTests
    {
        [UnityTest]
        public IEnumerator FloatingJoystick_SnapsToFirstTouch_Moves_AndResetsWithoutStealingSecondPointer()
        {
            yield return LoadScene("Phase1_Sandbox");

            CombinedPlayerInputSource combined = Object.FindAnyObjectByType<CombinedPlayerInputSource>();
            EventSystem eventSystem = Object.FindAnyObjectByType<EventSystem>();
            Assert.IsNotNull(combined);
            Assert.IsNotNull(eventSystem);

            // The touch HUD root starts hidden in the Editor, so activate it before
            // resolving the touch components (they live under that root).
            combined.SetTouchHudActive(true);
            yield return null;

            TouchInputSource touchInput = Object.FindAnyObjectByType<TouchInputSource>(FindObjectsInactive.Include);
            Assert.IsNotNull(touchInput);

            VirtualJoystick joystick = touchInput.MoveJoystick;
            TouchLookArea lookArea = touchInput.LookArea;
            Assert.IsNotNull(joystick);
            Assert.IsNotNull(lookArea);
            Assert.IsTrue(joystick.Background);
            Assert.IsTrue(joystick.Background.parent == joystick.transform,
                "The visible base must be a child of the transparent touch zone.");

            Canvas.ForceUpdateCanvases();
            Rect zoneRect = GetScreenRect((RectTransform)joystick.transform);
            Rect lookRect = GetScreenRect((RectTransform)lookArea.transform);
            Assert.LessOrEqual(zoneRect.xMax, Screen.width / 3f + 2f,
                "Joystick zone must stay within the left third of the screen.");
            Assert.LessOrEqual(zoneRect.yMax, Screen.height * 0.5f + 2f,
                "Joystick zone must stay within the bottom half (no top-left activation).");
            Assert.GreaterOrEqual(lookRect.width, Screen.width - 2f,
                "Look area must cover the full screen around the joystick zone.");
            Assert.Less(((RectTransform)lookArea.transform).GetSiblingIndex(),
                joystick.transform.GetSiblingIndex(),
                "Look area must sit behind the joystick zone so corner touches reach the stick.");

            Vector2 restingPosition = joystick.RestingAnchoredPosition;
            RectTransform zone = (RectTransform)joystick.transform;
            Vector2 touchLocal = new Vector2(zone.rect.width * 0.62f, zone.rect.height * 0.38f);
            Vector2 touchScreen = RectTransformUtility.WorldToScreenPoint(null, zone.TransformPoint(touchLocal));

            var down = new PointerEventData(eventSystem)
            {
                pointerId = 201,
                position = touchScreen,
            };
            joystick.OnPointerDown(down);

            Assert.IsTrue(joystick.IsActive, "Joystick should lock onto the first finger.");
            Assert.AreNotEqual(restingPosition, joystick.Background.anchoredPosition,
                "The visible base should float to the first touch instead of staying fixed.");

            var drag = new PointerEventData(eventSystem)
            {
                pointerId = 201,
                position = touchScreen + new Vector2(90f, 70f),
                delta = new Vector2(90f, 70f),
            };
            joystick.OnDrag(drag);

            Assert.Greater(joystick.Value.magnitude, 0.35f, "Drag should produce movement.");
            Vector2 firstFingerValue = joystick.Value;

            // A second finger landing on the same zone must be ignored by the pointerId lock.
            var secondDown = new PointerEventData(eventSystem)
            {
                pointerId = 202,
                position = touchScreen + new Vector2(-60f, -40f),
            };
            var secondDrag = new PointerEventData(eventSystem)
            {
                pointerId = 202,
                position = touchScreen + new Vector2(-180f, -140f),
                delta = new Vector2(-120f, -100f),
            };
            joystick.OnPointerDown(secondDown);
            joystick.OnDrag(secondDrag);
            joystick.OnPointerUp(new PointerEventData(eventSystem) { pointerId = 202 });

            Assert.IsTrue(joystick.IsActive, "Second finger must not release the active joystick pointer.");
            Assert.AreEqual(firstFingerValue, joystick.Value, "Second finger must not change joystick movement.");

            joystick.OnPointerUp(new PointerEventData(eventSystem) { pointerId = 201 });

            Assert.IsFalse(joystick.IsActive);
            Assert.AreEqual(Vector2.zero, joystick.Value);
            Assert.AreEqual(restingPosition, joystick.Background.anchoredPosition,
                "Releasing the finger should return the floating base to its resting spot.");
            Assert.AreEqual(Vector2.zero, joystick.Handle.anchoredPosition);

            combined.SetTouchHudActive(false);
        }

        [UnityTest]
        public IEnumerator FireButtonDrag_ProducesLookDelta_RotatesPlayerCamera_AndBixiTurret()
        {
            yield return LoadScene("Level05_BixiAntiAir");

            CombinedPlayerInputSource combined = Object.FindAnyObjectByType<CombinedPlayerInputSource>();
            CameraModeController camera = Object.FindAnyObjectByType<CameraModeController>();
            EmplacementWeapon bixi = Object.FindAnyObjectByType<EmplacementWeapon>();
            Assert.IsNotNull(combined);
            Assert.IsNotNull(camera);
            Assert.IsNotNull(bixi);

            combined.SetTouchHudActive(true);
            yield return null;

            TouchInputSource touchInput = Object.FindAnyObjectByType<TouchInputSource>(FindObjectsInactive.Include);
            Assert.IsNotNull(touchInput);

            TouchButton fireButton = touchInput.FireButton;
            TouchLookArea lookArea = touchInput.LookArea;
            Assert.IsNotNull(fireButton);
            Assert.IsNotNull(lookArea);
            Assert.IsTrue(fireButton.ForwardDragToLook, "FireButton must be configured to forward drag-look.");
            Assert.AreEqual(lookArea, fireButton.LookArea,
                "FireButton must forward drag deltas into the same TouchLookArea pipeline.");

            if (bixi.IsMounted)
                bixi.Dismount();
            yield return null;

            float startYaw = camera.Yaw;
            SimulateFireDrag(fireButton, 301, new Vector2(120f, 0f), 3);
            for (int i = 0; i < 4; i++)
                yield return null;

            float cameraDelta = Mathf.Abs(Mathf.DeltaAngle(startYaw, camera.Yaw));
            Assert.Greater(cameraDelta, 90f,
                "360 px fire-button drag should rotate the player camera by roughly 90-120 degrees.");
            Assert.Less(cameraDelta, 120f);

            Assert.IsTrue(bixi.Mount(), "Bixi should mount for the turret drag check.");
            yield return null;

            float startTurretYaw = bixi.CurrentYaw;
            SimulateFireDrag(fireButton, 302, new Vector2(120f, 0f), 1);
            for (int i = 0; i < 4; i++)
                yield return null;

            float turretDelta = Mathf.Abs(Mathf.DeltaAngle(startTurretYaw, bixi.CurrentYaw));
            Assert.Greater(turretDelta, 28f, "Fire-button drag must rotate the mounted Bixi turret.");
            Assert.Less(turretDelta, 44f);

            bixi.Dismount();
            combined.SetTouchHudActive(false);
        }

        [UnityTest]
        public IEnumerator HeldWeaponVisuals_AndMuzzlePoints_FaceForwardAwayFromCamera()
        {
            yield return LoadScene("Phase1_Sandbox");

            WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
            CameraModeController camera = Object.FindAnyObjectByType<CameraModeController>();
            Assert.IsNotNull(switcher);
            Assert.IsNotNull(camera);
            Assert.GreaterOrEqual(switcher.Weapons.Count, 2);

            foreach (WeaponItem item in switcher.Weapons)
            {
                Assert.IsNotNull(item, "WeaponSwitcher contains a null weapon entry.");
                Assert.IsNotNull(item.MuzzlePoint, $"{item.name} is missing its MuzzlePoint.");

                Transform visual = FindDirectVisualChild(item);
                Assert.IsNotNull(visual, $"{item.name} is missing its visual model child.");
                float visualYaw = Mathf.Abs(Mathf.DeltaAngle(0f, visual.localEulerAngles.y));
                Assert.AreEqual(180f, visualYaw, 1f,
                    $"{item.WeaponId} visual must be rotated 180 degrees so the barrel faces +Z.");

                Assert.Greater(item.MuzzlePoint.localPosition.z, 0.1f,
                    $"{item.WeaponId} MuzzlePoint must sit on the forward (+Z) barrel tip.");
                Assert.Greater(Vector3.Dot(item.MuzzlePoint.forward, item.transform.forward), 0.99f,
                    $"{item.WeaponId} MuzzlePoint must point along the weapon forward axis.");
            }

            Assert.IsTrue(switcher.CurrentWeapon != null, "WeaponSwitcher has no current weapon.");
            if (switcher.CurrentWeapon.WeaponId != "ak74")
                Assert.IsTrue(switcher.EquipById("ak74"), "AK-74 should be equippable.");
            yield return new WaitForSeconds(0.4f);

            WeaponItem ak = switcher.CurrentWeapon;
            Assert.IsNotNull(ak);
            Assert.AreEqual("ak74", ak.WeaponId);

            Camera activeCamera = camera.ActiveCamera;
            Assert.IsNotNull(activeCamera);

            Vector3 cameraToMuzzle = ak.MuzzlePoint.position - activeCamera.transform.position;
            float forwardDot = Vector3.Dot(cameraToMuzzle.normalized, activeCamera.transform.forward);
            Assert.Greater(forwardDot, 0.5f,
                "AK-74 muzzle must be in front of the camera, not reversed toward the player.");

            float muzzleAheadOfWeapon = Vector3.Dot(
                ak.MuzzlePoint.position - ak.transform.position,
                activeCamera.transform.forward);
            Assert.Greater(muzzleAheadOfWeapon, 0.15f,
                "The muzzle must be ahead of the weapon body along the aim direction.");
        }

        private static IEnumerator LoadScene(string sceneName)
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            Assert.IsNotNull(load, $"Could not load scene {sceneName}.");
            while (!load.isDone)
                yield return null;

            yield return null;
            yield return new WaitForFixedUpdate();
            yield return null;
        }

        private static void SimulateFireDrag(TouchButton fireButton, int pointerId, Vector2 step, int stepCount)
        {
            EventSystem eventSystem = EventSystem.current;
            var position = new Vector2(Screen.width * 0.82f, Screen.height * 0.3f);
            fireButton.OnPointerDown(new PointerEventData(eventSystem)
            {
                pointerId = pointerId,
                position = position
            });

            for (int i = 0; i < stepCount; i++)
            {
                position += step;
                fireButton.OnDrag(new PointerEventData(eventSystem)
                {
                    pointerId = pointerId,
                    position = position,
                    delta = step
                });
            }

            fireButton.OnPointerUp(new PointerEventData(eventSystem)
            {
                pointerId = pointerId,
                position = position
            });
        }

        private static Rect GetScreenRect(RectTransform rectTransform)
        {
            Vector3[] corners = new Vector3[4];
            rectTransform.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Transform FindDirectVisualChild(WeaponItem item)
        {
            foreach (Transform child in item.transform)
            {
                if (child == item.MuzzlePoint)
                    continue;
                // Model meshes are MeshRenderer/SkinnedMeshRenderer; skip muzzle VFX/particles.
                if (child.GetComponentInChildren<MeshRenderer>(true) ||
                    child.GetComponentInChildren<SkinnedMeshRenderer>(true))
                    return child;
            }
            return null;
        }
    }
}
