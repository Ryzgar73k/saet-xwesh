using UnityEngine;

namespace MobileTacticalFPS.Input
{
    /// <summary>
    /// Dual input provider merging DesktopInputSource and TouchInputSource.
    /// Automatically activates Touch HUD on mobile platforms; in the Editor,
    /// F1 toggles the Touch HUD overlay while keeping WASD active for quick testing.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public class CombinedPlayerInputSource : MonoBehaviour, IPlayerInputSource
    {
        [Header("Sources")]
        [SerializeField] private DesktopInputSource desktopInput;
        [SerializeField] private TouchInputSource touchInput;

        [Header("Behavior")]
        [SerializeField] private bool showTouchHudInEditor = false;
        [SerializeField] private bool forceTouchHudOnMobile = true;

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

        public bool IsTouchHudActive { get; private set; }

        private void Awake()
        {
            if (!desktopInput)
                desktopInput = GetComponent<DesktopInputSource>();
            if (!touchInput)
                touchInput = FindAnyObjectByType<TouchInputSource>(FindObjectsInactive.Include);

            bool enableTouch = (Application.isMobilePlatform && forceTouchHudOnMobile) || showTouchHudInEditor;
            ApplyTouchHudState(enableTouch);
        }

        private void Update()
        {
            if (!Application.isMobilePlatform && desktopInput && desktopInput.TouchHudToggleRequested)
            {
                showTouchHudInEditor = !showTouchHudInEditor;
                ApplyTouchHudState(showTouchHudInEditor);
            }

            Vector2 dMove = desktopInput ? desktopInput.Move : Vector2.zero;
            Vector2 tMove = touchInput ? touchInput.Move : Vector2.zero;
            Move = Vector2.ClampMagnitude(dMove + tMove, 1f);

            Vector2 dLook = desktopInput ? desktopInput.LookDelta : Vector2.zero;
            Vector2 tLook = touchInput ? touchInput.LookDelta : Vector2.zero;
            LookDelta = dLook + tLook;

            Sprint = (desktopInput && desktopInput.Sprint) || (touchInput && touchInput.Sprint);
            JumpPressed = (desktopInput && desktopInput.JumpPressed) || (touchInput && touchInput.JumpPressed);

            CrouchTogglePressed = (desktopInput && desktopInput.CrouchTogglePressed) ||
                                  (touchInput && touchInput.CrouchTogglePressed);
            if (CrouchTogglePressed)
                SetCrouching(!IsCrouching);

            FireHeld = (desktopInput && desktopInput.FireHeld) || (touchInput && touchInput.FireHeld);
            FirePressed = (desktopInput && desktopInput.FirePressed) || (touchInput && touchInput.FirePressed);
            AimHeld = (desktopInput && desktopInput.AimHeld) || (touchInput && touchInput.AimHeld);
            ReloadPressed = (desktopInput && desktopInput.ReloadPressed) || (touchInput && touchInput.ReloadPressed);
            InteractPressed = (desktopInput && desktopInput.InteractPressed) || (touchInput && touchInput.InteractPressed);
            DetonatePressed = (desktopInput && desktopInput.DetonatePressed) || (touchInput && touchInput.DetonatePressed);
            SwitchWeaponNextPressed = (desktopInput && desktopInput.SwitchWeaponNextPressed) ||
                                      (touchInput && touchInput.SwitchWeaponNextPressed);
            RequestedWeaponSlot = desktopInput ? desktopInput.RequestedWeaponSlot : 0;
            CameraTogglePressed = (desktopInput && desktopInput.CameraTogglePressed) ||
                                  (touchInput && touchInput.CameraTogglePressed);
        }

        public void SetDetonateButtonVisible(bool visible)
        {
            if (touchInput)
                touchInput.SetDetonateButtonVisible(visible);
        }

        public void SetInteractButtonVisible(bool visible, string label = null)
        {
            if (touchInput)
                touchInput.SetInteractButtonVisible(visible, label);
        }

        public void SetEmplacementControlsHudState(bool mounted)
        {
            if (touchInput)
                touchInput.SetMountedEmplacementHud(mounted);
        }

        public void SetTouchHudActive(bool active)
        {
            showTouchHudInEditor = active;
            ApplyTouchHudState(active);
        }

        public void SetCrouching(bool crouching)
        {
            IsCrouching = crouching;
            if (desktopInput) desktopInput.SetCrouching(crouching);
            if (touchInput) touchInput.SetCrouching(crouching);
        }

        public void SetCursorLocked(bool locked)
        {
            if (IsTouchHudActive)
                locked = false;

            if (desktopInput)
                desktopInput.SetCursorLocked(locked);
        }

        private void ApplyTouchHudState(bool active)
        {
            IsTouchHudActive = active;
            if (touchInput)
                touchInput.SetHudVisible(active);

            if (desktopInput)
            {
                desktopInput.SuppressMouseCapture = active;
                if (active)
                {
                    desktopInput.SetCursorLocked(false);
                }
                else if (!Application.isMobilePlatform && !MobileTacticalFPS.UI.SettingsPanelController.AnyModalOpen)
                {
                    var mission = FindAnyObjectByType<MobileTacticalFPS.Mission.MissionManager>();
                    if (!mission || mission.State == MobileTacticalFPS.Mission.MissionState.InProgress)
                        desktopInput.SetCursorLocked(true);
                }
            }
        }
    }
}
