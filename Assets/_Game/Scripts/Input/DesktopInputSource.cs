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
    [DefaultExecutionOrder(-60)]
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

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// Editor/development-only virtual device state used by <c>PlaytestBot</c>. When
        /// <see cref="AutomationState.enabled"/> is set the device readings are replaced by these
        /// values *before* the normal gameplay gating and trigger logic runs, so scripted playtests
        /// exercise this class exactly like a real keyboard and mouse even while the Editor window
        /// is minimized. Never compiled into release builds.
        /// </summary>
        public struct AutomationState
        {
            public bool enabled;
            public Vector2 move;
            public bool sprint;
            public bool jump, crouch, reload, interact, detonate, cameraToggle, switchNext;
            public bool fireHeld, firePressed, aimHeld;
            public int weaponSlot;
        }

        public static AutomationState Automation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAutomationState()
        {
            Automation = default;
            AutomationBypassFocus = false;
        }
#endif

        // Mouse look guards: the Input System can report a huge bogus delta on the frame
        // the cursor gets locked, or while the window is unfocused/minimized. Without these
        // guards the camera snaps to the sky when the player alt-tabs.
        private float _lookGraceUntil;
        private bool  _wasFocused = true;
        private const float LookLockGraceSeconds = 0.12f;

        private void Start()
        {
            _missionManager = FindAnyObjectByType<MobileTacticalFPS.Mission.MissionManager>();
            _missionLookupDone = true;

            if (Application.isMobilePlatform)
            {
                SetCursorLocked(false);
                return;
            }

            SetCursorLocked(lockCursorOnStart && !SuppressMouseCapture);
        }

        private void OnDisable()
        {
            ResetFrameTriggers();
            Move = Vector2.zero;
            LookDelta = Vector2.zero;
            Sprint = false;
            FireHeld = false;
            AimHeld = false;
        }

        private void Update()
        {
            ResetFrameTriggers();

            if (!Application.isMobilePlatform)
                IsCursorLocked = Cursor.lockState == CursorLockMode.Locked;

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            // Single source of truth for "is the game accepting gameplay input right now":
            // paused (timeScale 0), settings modal open, window unfocused, or mission ended.
            bool focused = Application.isFocused || Application.isMobilePlatform;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            focused |= AutomationBypassFocus;
#endif
            if (focused && !_wasFocused)
                _lookGraceUntil = Time.unscaledTime + LookLockGraceSeconds;
            _wasFocused = focused;
            bool modalOpen = MobileTacticalFPS.UI.SettingsPanelController.AnyModalOpen;
            bool gameplayBlocked = modalOpen
                                   || !focused
                                   || Time.timeScale <= 0.0001f
                                   || !MissionAcceptsInput();

            if (kb != null)
            {
                if (allowF1TouchHudToggle && kb.f1Key.wasPressedThisFrame)
                    TouchHudToggleRequested = true;

                // ESC unlocks the cursor and opens Settings when no modal owns the key.
                // (SettingsPanelController consumes ESC to close its own panel.)
                if (allowEscapeToggle && !modalOpen && kb.escapeKey.wasPressedThisFrame)
                {
                    if (MissionAcceptsInput())
                    {
                        var settings = FindAnyObjectByType<MobileTacticalFPS.UI.SettingsPanelController>();
                        if (settings) settings.Open();
                        else SetCursorLocked(false);
                    }
                    else
                    {
                        SetCursorLocked(false);
                    }
                }

                if (!gameplayBlocked)
                {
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
                        CrouchTogglePressed = true;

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
            }
            else
            {
                Move = Vector2.zero;
                Sprint = false;
            }

            if (mouse != null && !SuppressMouseCapture)
            {
                // Re-lock the cursor on click only during live gameplay (never behind a modal
                // or on the result screen, where a click must stay a UI click).
                // Suppress firing/aiming on the exact click frame that re-locks the cursor.
                bool relockedThisFrame = false;
                if (!IsCursorLocked && allowEscapeToggle && !gameplayBlocked && !modalOpen
                    && mouse.leftButton.wasPressedThisFrame && !IsPointerOverUi())
                {
                    SetCursorLocked(true);
                    relockedThisFrame = true;
                }

                bool gameplayMouse = !gameplayBlocked
                                     && (!suppressMouseLookWhenUnlocked || IsCursorLocked);

                bool canReadLook = gameplayMouse && Time.unscaledTime >= _lookGraceUntil;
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

                if (gameplayMouse && !relockedThisFrame)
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

                if (gameplayMouse)
                {
                    float scrollY = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scrollY) > 0.01f)
                        SwitchWeaponNextPressed = true;
                }
            }
            else
            {
                LookDelta = Vector2.zero;
                FireHeld = false;
                FirePressed = false;
                AimHeld = false;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Automation.enabled)
            {
                if (gameplayBlocked)
                {
                    Move = Vector2.zero;
                    Sprint = false;
                    FireHeld = false;
                    FirePressed = false;
                    AimHeld = false;
                }
                else
                {
                    Move = Vector2.ClampMagnitude(Automation.move, 1f);
                    Sprint = Automation.sprint && Move.y > 0.1f && !IsCrouching;
                    if (Automation.jump) JumpPressed = true;
                    if (Automation.crouch) CrouchTogglePressed = true;
                    if (Automation.reload) ReloadPressed = true;
                    if (Automation.interact) InteractPressed = true;
                    if (Automation.detonate) DetonatePressed = true;
                    if (Automation.cameraToggle) CameraTogglePressed = true;
                    if (Automation.switchNext) SwitchWeaponNextPressed = true;
                    if (Automation.weaponSlot > 0) RequestedWeaponSlot = Automation.weaponSlot;
                    FireHeld = Automation.fireHeld;
                    FirePressed = Automation.firePressed;
                    AimHeld = Automation.aimHeld;
                }
                var prev = Automation;
                prev.jump = prev.crouch = prev.reload = prev.interact = prev.detonate = prev.cameraToggle = prev.switchNext = prev.firePressed = false;
                prev.weaponSlot = 0;
                Automation = prev;
            }
#endif
        }

        /// <summary>
        /// Mission-scene gameplay input is only accepted while a mission is in progress.
        /// Returns true in scenes without a MissionManager (sandbox / menus).
        /// </summary>
        private bool MissionAcceptsInput()
        {
            if (!_missionManager && !_missionLookupDone)
            {
                _missionLookupDone = true;
                _missionManager = FindAnyObjectByType<MobileTacticalFPS.Mission.MissionManager>();
            }

            return _missionManager == null ||
                   _missionManager.State == MobileTacticalFPS.Mission.MissionState.InProgress;
        }

        private MobileTacticalFPS.Mission.MissionManager _missionManager;
        private bool _missionLookupDone;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// Automation hook used by the editor playtest bot: when the Unity window is minimized
        /// or unfocused, <see cref="Application.isFocused"/> is false and gameplay input is
        /// intentionally ignored. Scripted playtests set this flag so injected Keyboard/Mouse
        /// state still reaches the real input path without bringing the Editor to the front.
        /// </summary>
        public static bool AutomationBypassFocus { get; set; }
#endif

        public void SetCrouching(bool crouching)
        {
            IsCrouching = crouching;
        }

        public void SetCursorLocked(bool locked)
        {
            if (Application.isMobilePlatform)
                locked = false;

            if (locked && !IsCursorLocked)
                _lookGraceUntil = Time.unscaledTime + LookLockGraceSeconds;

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
