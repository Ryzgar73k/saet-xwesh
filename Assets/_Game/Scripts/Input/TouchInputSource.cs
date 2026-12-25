using UnityEngine;

namespace MobileTacticalFPS.Input
{
    /// <summary>
    /// Aggregates multi-touch uGUI controls into IPlayerInputSource.
    /// Supports simultaneous movement, look drag, and hold-to-fire/ADS.
    /// </summary>
    [DefaultExecutionOrder(-60)]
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
        [SerializeField] private TouchButton jumpButton;
        [SerializeField] private TouchButton switchWeaponButton;
        [SerializeField] private TouchButton cameraToggleButton;
        [SerializeField] private TouchButton interactButton;
        [SerializeField] private TouchButton detonateButton;

        [Header("ADS Mode")]
        [SerializeField] private bool toggleAimOnTap = true;

        private bool _touchAimToggled;
        private MobileTacticalFPS.Mission.MissionManager _missionManager;
        private FpsGame.Weapons.WeaponSwitcher _weaponSwitcher;
        private bool _weaponSwitcherLookupDone;
        private MobileTacticalFPS.Weapons.MinePlantingController _mineController;
        private bool _mineControllerLookupDone;
        private FpsGame.Weapons.WeaponItem _lastWeaponItem;
        private UnityEngine.UI.Image _aimButtonImage;
        private Color _aimButtonRestingColor = Color.white;
        private static readonly Color AimActiveTint = new Color(0.22f, 0.92f, 0.72f, 1f);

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
        public int RequestedWeaponSlot => 0;
        public bool CameraTogglePressed { get; private set; }

        public bool IsHudVisible => touchControlsRoot && touchControlsRoot.activeSelf;
        public VirtualJoystick MoveJoystick => moveJoystick;
        public TouchLookArea LookArea => touchLookArea;
        public TouchButton FireButton => fireButton;

        private void Awake()
        {
            ResolveJumpButton();
            LayoutTouchZones();
            _missionManager = FindAnyObjectByType<MobileTacticalFPS.Mission.MissionManager>();
            ResolveWeaponSwitcher();
            ResolveMineController();
            if (aimButton)
            {
                _aimButtonImage = aimButton.GetComponent<UnityEngine.UI.Image>();
                if (_aimButtonImage) _aimButtonRestingColor = _aimButtonImage.color;
            }
        }

        private void OnEnable()
        {
            _touchAimToggled = false;
            ClearFrameState();
            ResolveJumpButton();
            LayoutTouchZones();
        }

        private void OnDisable()
        {
            _touchAimToggled = false;
            ClearFrameState();
        }

        private void ResolveJumpButton()
        {
            if (jumpButton || !touchControlsRoot)
                return;

            Transform found = touchControlsRoot.transform.Find("JumpButton");
            if (found)
                jumpButton = found.GetComponent<TouchButton>();
        }

        /// <summary>
        /// The look area covers the whole screen BEHIND the joystick zone:
        /// drags anywhere outside the bottom-left joystick corner (including
        /// the top-left, for turning toward enemies) rotate the camera, while
        /// touches inside the corner go to the floating joystick on top.
        /// </summary>
        private void LayoutTouchZones()
        {
            if (!touchLookArea)
                return;

            RectTransform lookRect = touchLookArea.transform as RectTransform;
            if (!lookRect)
                return;

            lookRect.anchorMin = Vector2.zero;
            lookRect.anchorMax = Vector2.one;
            lookRect.offsetMin = Vector2.zero;
            lookRect.offsetMax = Vector2.zero;

            if (moveJoystick && moveJoystick.transform.parent == lookRect.parent)
            {
                int joyIdx = moveJoystick.transform.GetSiblingIndex();
                if (lookRect.GetSiblingIndex() > joyIdx)
                    lookRect.SetSiblingIndex(joyIdx);
            }
        }

        public void SetHudVisible(bool visible)
        {
            if (touchControlsRoot)
                touchControlsRoot.SetActive(visible);

            if (!visible)
            {
                // Hiding the touch HUD (pause, settings, mission end) must drop every latched
                // button state; otherwise a stale Fire/Aim/Reload flag leaks back in once the
                // HUD returns a frame later.
                _touchAimToggled = false;
                ClearFrameState();
            }
        }

        public void SetDetonateButtonVisible(bool visible)
        {
            if (detonateButton)
                detonateButton.gameObject.SetActive(visible);
        }

        public void SetInteractButtonVisible(bool visible, string label = null)
        {
            if (!interactButton)
                return;

            interactButton.gameObject.SetActive(visible);
            if (!string.IsNullOrEmpty(label))
            {
                TMPro.TMP_Text tmp = interactButton.GetComponentInChildren<TMPro.TMP_Text>(true);
                if (tmp)
                    tmp.text = label;
            }
        }

        private void ResolveWeaponSwitcher()
        {
            if (_weaponSwitcher)
                return;
            _weaponSwitcher = GetComponent<FpsGame.Weapons.WeaponSwitcher>();
            if (!_weaponSwitcher && !_weaponSwitcherLookupDone)
            {
                _weaponSwitcherLookupDone = true;
                _weaponSwitcher = FindAnyObjectByType<FpsGame.Weapons.WeaponSwitcher>();
            }
        }

        private void ResolveMineController()
        {
            if (_mineController || _mineControllerLookupDone)
                return;
            _mineControllerLookupDone = true;
            _mineController = FindAnyObjectByType<MobileTacticalFPS.Weapons.MinePlantingController>();
        }

        private void DrainChildTouchInputs()
        {
            if (touchLookArea) touchLookArea.ConsumeLookDelta();
            DrainButton(fireButton);
            DrainButton(aimButton);
            DrainButton(reloadButton);
            DrainButton(crouchButton);
            DrainButton(jumpButton);
            DrainButton(switchWeaponButton);
            DrainButton(cameraToggleButton);
            DrainButton(interactButton);
            DrainButton(detonateButton);
        }

        private static void DrainButton(TouchButton button)
        {
            if (!button)
                return;
            button.ConsumePressed();
            button.ConsumeDragLookDelta();
        }

        public void SetMountedEmplacementHud(bool mounted)
        {
            if (moveJoystick) moveJoystick.gameObject.SetActive(!mounted);
            if (reloadButton) reloadButton.gameObject.SetActive(!mounted);
            if (crouchButton) crouchButton.gameObject.SetActive(!mounted);
            if (jumpButton) jumpButton.gameObject.SetActive(!mounted);
            if (switchWeaponButton) switchWeaponButton.gameObject.SetActive(!mounted);
            if (cameraToggleButton) cameraToggleButton.gameObject.SetActive(!mounted);
            if (mounted)
            {
                if (detonateButton) detonateButton.gameObject.SetActive(false);
            }
            else
            {
                _lastWeaponItem = null;
                ResolveMineController();
                if (detonateButton)
                    detonateButton.gameObject.SetActive(_mineController && _mineController.DetonationEnabled && _mineController.PlantedMineCount > 0);
            }
        }

        private void Update()
        {
            bool modalOpen = MobileTacticalFPS.UI.SettingsPanelController.AnyModalOpen;
            bool missionEnded = _missionManager && _missionManager.State != MobileTacticalFPS.Mission.MissionState.InProgress;
            if ((touchControlsRoot && !touchControlsRoot.activeInHierarchy) ||
                modalOpen || Time.timeScale <= 0.0001f || missionEnded)
            {
                if (modalOpen || missionEnded) _touchAimToggled = false;
                DrainChildTouchInputs();
                ClearFrameState();
                SyncAimVisual();
                return;
            }

            if (!_weaponSwitcher)
                ResolveWeaponSwitcher();

            if (_weaponSwitcher)
            {
                FpsGame.Weapons.WeaponItem current = _weaponSwitcher.CurrentWeapon;
                if (current != _lastWeaponItem)
                {
                    _lastWeaponItem = current;
                    _touchAimToggled = false;
                    bool isFirearm = current && current.Data &&
                        current.Data.archetype != MobileTacticalFPS.Weapons.WeaponArchetype.Mine &&
                        current.Data.archetype != MobileTacticalFPS.Weapons.WeaponArchetype.Melee;
                    if (aimButton && !MobileTacticalFPS.Weapons.EmplacementWeapon.ActiveMounted)
                        aimButton.gameObject.SetActive(isFirearm);
                    if (reloadButton && !MobileTacticalFPS.Weapons.EmplacementWeapon.ActiveMounted)
                        reloadButton.gameObject.SetActive(isFirearm);
                }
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
            SyncAimVisual();

            ReloadPressed = reloadButton && reloadButton.gameObject.activeInHierarchy && reloadButton.ConsumePressed();
            InteractPressed = interactButton && interactButton.gameObject.activeInHierarchy && interactButton.ConsumePressed();
            DetonatePressed = detonateButton && detonateButton.gameObject.activeInHierarchy && detonateButton.ConsumePressed();
            SwitchWeaponNextPressed = switchWeaponButton && switchWeaponButton.gameObject.activeInHierarchy && switchWeaponButton.ConsumePressed();
            CameraTogglePressed = cameraToggleButton && cameraToggleButton.gameObject.activeInHierarchy && cameraToggleButton.ConsumePressed();

            CrouchTogglePressed = crouchButton && crouchButton.gameObject.activeInHierarchy && crouchButton.ConsumePressed();
            if (CrouchTogglePressed)
                IsCrouching = !IsCrouching;

            JumpPressed = jumpButton && jumpButton.gameObject.activeInHierarchy && jumpButton.ConsumePressed();
        }

        public void SetCrouching(bool crouching)
        {
            IsCrouching = crouching;
        }

        public void SetCursorLocked(bool locked)
        {
            // Touch controls never lock cursor.
        }

        private void SyncAimVisual()
        {
            if (_aimButtonImage)
                _aimButtonImage.color = _touchAimToggled ? AimActiveTint : _aimButtonRestingColor;
        }

        private void ClearFrameState()
        {
            Move = Vector2.zero;
            LookDelta = Vector2.zero;
            Sprint = false;
            CrouchTogglePressed = false;
            JumpPressed = false;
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
