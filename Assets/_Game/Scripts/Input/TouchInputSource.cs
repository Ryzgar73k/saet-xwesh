using UnityEngine;

namespace MobileTacticalFPS.Input
{
    /// <summary>
    /// Aggregates multi-touch uGUI controls into IPlayerInputSource.
    /// Supports simultaneous movement, look drag, and hold-to-fire/ADS.
    /// </summary>
    [DisallowMultipleComponent]
    public class TouchInputSource : MonoBehaviour, IPlayerInputSource
    {
        [Header("Touch Controls")]
        [SerializeField] private GameObject touchControlsRoot;
        [SerializeField] private VirtualJoystick moveJoystick;
        [SerializeField] private TouchLookArea touchLookArea;
        [SerializeField] private TouchButton fireButton;
        [SerializeField] private TouchButton aimButton;
        [SerializeField] private TouchButton reloadButton;
        [SerializeField] private TouchButton crouchButton;
        [SerializeField] private TouchButton switchWeaponButton;
        [SerializeField] private TouchButton cameraToggleButton;
        [SerializeField] private TouchButton interactButton;
        [SerializeField] private TouchButton detonateButton;

        [Header("ADS Mode")]
        [SerializeField] private bool toggleAimOnTap = true;

        private bool _touchAimToggled;

        public Vector2 Move { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public bool Sprint { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool CrouchTogglePressed { get; private set; }
        public bool FireHeld { get; private set; }
        public bool FirePressed { get; private set; }
        public bool AimHeld { get; private set; }
        public bool ReloadPressed { get; private set; }
        public bool InteractPressed { get; private set; }
        public bool DetonatePressed { get; private set; }
        public bool SwitchWeaponNextPressed { get; private set; }
        public int RequestedWeaponSlot => 0;
        public bool CameraTogglePressed { get; private set; }

        public bool IsHudVisible => touchControlsRoot && touchControlsRoot.activeSelf;

        public void SetHudVisible(bool visible)
        {
            if (touchControlsRoot)
                touchControlsRoot.SetActive(visible);

            if (!visible)
            {
                Move = Vector2.zero;
                LookDelta = Vector2.zero;
                Sprint = false;
                FireHeld = false;
                FirePressed = false;
                AimHeld = false;
                DetonatePressed = false;
                _touchAimToggled = false;
            }
        }

        public void SetDetonateButtonVisible(bool visible)
        {
            if (detonateButton)
                detonateButton.gameObject.SetActive(visible);
        }

        private void Update()
        {
            if (touchControlsRoot && !touchControlsRoot.activeInHierarchy)
            {
                ClearFrameState();
                return;
            }

            Move = moveJoystick ? moveJoystick.Value : Vector2.zero;
            Sprint = moveJoystick && moveJoystick.IsSprintActive && !IsCrouching;

            Vector2 look = touchLookArea ? touchLookArea.ConsumeLookDelta() : Vector2.zero;
            if (fireButton)
                look += fireButton.ConsumeDragLookDelta();
            LookDelta = look;

            FireHeld = fireButton && fireButton.IsHeld;
            FirePressed = fireButton && fireButton.ConsumePressed();

            if (aimButton)
            {
                if (toggleAimOnTap)
                {
                    if (aimButton.ConsumePressed())
                        _touchAimToggled = !_touchAimToggled;
                    AimHeld = _touchAimToggled;
                }
                else
                {
                    AimHeld = aimButton.IsHeld;
                }
            }
            else
            {
                AimHeld = false;
            }

            ReloadPressed = reloadButton && reloadButton.ConsumePressed();
            InteractPressed = interactButton && interactButton.ConsumePressed();
            DetonatePressed = detonateButton && detonateButton.gameObject.activeInHierarchy && detonateButton.ConsumePressed();
            SwitchWeaponNextPressed = switchWeaponButton && switchWeaponButton.ConsumePressed();
            CameraTogglePressed = cameraToggleButton && cameraToggleButton.ConsumePressed();

            CrouchTogglePressed = crouchButton && crouchButton.ConsumePressed();
            if (CrouchTogglePressed)
                IsCrouching = !IsCrouching;
        }

        public void SetCrouching(bool crouching)
        {
            IsCrouching = crouching;
        }

        public void SetCursorLocked(bool locked)
        {
            // Touch controls never lock cursor.
        }

        private void ClearFrameState()
        {
            Move = Vector2.zero;
            LookDelta = Vector2.zero;
            Sprint = false;
            CrouchTogglePressed = false;
            FireHeld = false;
            FirePressed = false;
            AimHeld = false;
            ReloadPressed = false;
            InteractPressed = false;
            DetonatePressed = false;
            SwitchWeaponNextPressed = false;
            CameraTogglePressed = false;
        }
    }
}
