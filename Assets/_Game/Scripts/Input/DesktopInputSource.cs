using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MobileTacticalFPS.Input
{
    /// <summary>
    /// PC Editor / Desktop input source built strictly on the Unity Input System package.
    /// Supports WASD, Mouse Delta (ESC unlock / click re-lock), Shift sprint, C crouch,
    /// LMB fire, RMB ADS, R reload, E interact, 1-9/Q/Scroll weapon switch, V camera toggle,
    /// and F1 to toggle the Touch HUD overlay while testing in Editor.
    /// </summary>
    [DisallowMultipleComponent]
    public class DesktopInputSource : MonoBehaviour, IPlayerInputSource
    {
        [Header("Look & Cursor")]
        [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.14f;
        [SerializeField, Min(1f)] private float maxMouseDeltaPerFrame = 120f;
        [SerializeField] private bool invertY;
        [SerializeField] private bool lockCursorOnStart = true;
        [SerializeField] private bool allowEscapeToggle = true;

        [Header("Input Filtering")]
        [SerializeField] private bool suppressMouseLookWhenUnlocked = true;
        [SerializeField] private bool allowF1TouchHudToggle = true;

        public Vector2 Move { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public bool Sprint { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool CrouchTogglePressed { get; private set; }
        public bool FireHeld { get; private set; }
        public bool FirePressed { get; private set; }
        public bool AimHeld { get; private set; }
        public bool ReloadPressed { get; private set; }
        public bool InteractPressed { get; private set; }
        public bool DetonatePressed { get; private set; }
        public bool SwitchWeaponNextPressed { get; private set; }
        public int RequestedWeaponSlot { get; private set; }
        public bool CameraTogglePressed { get; private set; }
        public bool TouchHudToggleRequested { get; private set; }
        public bool IsCursorLocked { get; private set; }

        /// <summary>
        /// When true (e.g., Touch HUD testing overlay is visible in Editor), mouse buttons
        /// and cursor locking do not hijack clicks meant for uGUI touch controls.
        /// </summary>
        public bool SuppressMouseCapture { get; set; }

        private void Start()
        {
            if (Application.isMobilePlatform)
            {
                SetCursorLocked(false);
                return;
            }

            SetCursorLocked(lockCursorOnStart && !SuppressMouseCapture);
        }

        private void Update()
        {
            ResetFrameTriggers();

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (kb != null)
            {
                if (allowF1TouchHudToggle && kb.f1Key.wasPressedThisFrame)
                    TouchHudToggleRequested = true;

                if (allowEscapeToggle && kb.escapeKey.wasPressedThisFrame)
                    SetCursorLocked(false);

                Vector2 move = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (move.sqrMagnitude > 1f) move.Normalize();
                Move = move;

                Sprint = kb.leftShiftKey.isPressed && move.y > 0.1f && !IsCrouching;

                if (kb.spaceKey.wasPressedThisFrame)
                    JumpPressed = true;

                if (kb.cKey.wasPressedThisFrame)
                {
                    CrouchTogglePressed = true;
                    IsCrouching = !IsCrouching;
                }

                if (kb.rKey.wasPressedThisFrame) ReloadPressed = true;
                if (kb.eKey.wasPressedThisFrame) InteractPressed = true;
                if (kb.fKey.wasPressedThisFrame) DetonatePressed = true;
                if (kb.vKey.wasPressedThisFrame) CameraTogglePressed = true;
                if (kb.qKey.wasPressedThisFrame) SwitchWeaponNextPressed = true;

                RequestedWeaponSlot = ReadDigitSlot(kb);
            }
            else
            {
                Move = Vector2.zero;
                Sprint = false;
            }

            if (mouse != null && !SuppressMouseCapture)
            {
                if (!IsCursorLocked && allowEscapeToggle && mouse.leftButton.wasPressedThisFrame && !IsPointerOverUi())
                {
                    SetCursorLocked(true);
                }

                bool canReadLook = !suppressMouseLookWhenUnlocked || IsCursorLocked;
                if (canReadLook)
                {
                    Vector2 rawDelta = Vector2.ClampMagnitude(mouse.delta.ReadValue(), maxMouseDeltaPerFrame);
                    float sensitivity = mouseSensitivity * LookSensitivitySettings.Multiplier;
                    LookDelta = new Vector2(
                        rawDelta.x * sensitivity,
                        rawDelta.y * sensitivity * (invertY ? -1f : 1f));
                }
                else
                {
                    LookDelta = Vector2.zero;
                }

                if (IsCursorLocked || !IsPointerOverUi())
                {
                    FireHeld = mouse.leftButton.isPressed;
                    FirePressed = mouse.leftButton.wasPressedThisFrame;
                    AimHeld = mouse.rightButton.isPressed;
                }
                else
                {
                    FireHeld = false;
                    FirePressed = false;
                    AimHeld = false;
                }

                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                    SwitchWeaponNextPressed = true;
            }
            else
            {
                LookDelta = Vector2.zero;
                FireHeld = false;
                FirePressed = false;
                AimHeld = false;
            }
        }

        public void SetCrouching(bool crouching)
        {
            IsCrouching = crouching;
        }

        public void SetCursorLocked(bool locked)
        {
            if (Application.isMobilePlatform)
                locked = false;

            IsCursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void ResetFrameTriggers()
        {
            CrouchTogglePressed = false;
            JumpPressed = false;
            FirePressed = false;
            ReloadPressed = false;
            InteractPressed = false;
            DetonatePressed = false;
            SwitchWeaponNextPressed = false;
            RequestedWeaponSlot = 0;
            CameraTogglePressed = false;
            TouchHudToggleRequested = false;
        }

        private static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private static int ReadDigitSlot(Keyboard kb)
        {
            if (kb.digit1Key.wasPressedThisFrame) return 1;
            if (kb.digit2Key.wasPressedThisFrame) return 2;
            if (kb.digit3Key.wasPressedThisFrame) return 3;
            if (kb.digit4Key.wasPressedThisFrame) return 4;
            if (kb.digit5Key.wasPressedThisFrame) return 5;
            if (kb.digit6Key.wasPressedThisFrame) return 6;
            if (kb.digit7Key.wasPressedThisFrame) return 7;
            if (kb.digit8Key.wasPressedThisFrame) return 8;
            if (kb.digit9Key.wasPressedThisFrame) return 9;
            return 0;
        }
    }
}
