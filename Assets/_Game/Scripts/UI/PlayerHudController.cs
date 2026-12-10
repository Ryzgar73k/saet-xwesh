using System.Collections;
using FpsGame.Weapons;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using TMPro;
using UnityEngine;

namespace MobileTacticalFPS.UI
{
    /// <summary>
    /// Pure uGUI + TextMeshPro HUD controller (zero OnGUI).
    /// Displays dynamic crosshair + hitmarker, active weapon/ammo counter, and camera mode badge.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerHudController : MonoBehaviour
    {
        [Header("Gameplay References")]
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private WeaponSwitcher weaponSwitcher;
        [SerializeField] private CameraModeController cameraController;
        [SerializeField] private PlayerMotor playerMotor;
        [SerializeField] private MinePlantingController mineController;

        [Header("HUD Elements")]
        [SerializeField] private RectTransform crosshairRoot;
        [SerializeField] private UnityEngine.UI.Graphic hitmarkerGraphic;
        [SerializeField] private TMP_Text weaponNameText;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private TMP_Text cameraModeText;

        [Header("Crosshair Tuning")]
        [SerializeField] private float hipCrosshairSize = 26f;
        [SerializeField] private float moveCrosshairSize = 42f;
        [SerializeField] private float adsCrosshairSize = 14f;
        [SerializeField, Min(0.05f)] private float hitmarkerDuration = 0.14f;

        private Coroutine _hitmarkerRoutine;
        private EmplacementWeapon _trackedEmplacement;

        private void Awake()
        {
            if (hitmarkerGraphic)
                hitmarkerGraphic.enabled = false;
        }

        private void OnEnable()
        {
            if (weaponController)
            {
                weaponController.WeaponStateChanged += HandleWeaponStateChanged;
                weaponController.TargetHitConfirmed += HandleHitConfirmed;
            }

            if (cameraController)
                cameraController.CameraModeChanged += HandleCameraModeChanged;

            if (mineController)
                mineController.MineStateChanged += HandleMineStateChanged;
        }

        private void OnDisable()
        {
            if (weaponController)
            {
                weaponController.WeaponStateChanged -= HandleWeaponStateChanged;
                weaponController.TargetHitConfirmed -= HandleHitConfirmed;
            }

            if (cameraController)
                cameraController.CameraModeChanged -= HandleCameraModeChanged;

            if (mineController)
                mineController.MineStateChanged -= HandleMineStateChanged;
        }

        private void Start()
        {
            if (cameraController)
                HandleCameraModeChanged(cameraController.CurrentMode);

            if (weaponSwitcher && weaponSwitcher.CurrentWeapon && weaponController)
                HandleWeaponStateChanged(weaponSwitcher.CurrentWeapon, weaponController.CurrentAmmo, weaponController.MagazineSize, weaponController.IsReloading);
        }

        private void Update()
        {
            SyncEmplacementHud();

            if (!crosshairRoot)
                return;

            bool isAiming = weaponController && weaponController.IsAiming;
            bool isMoving = !_trackedEmplacement && playerMotor && playerMotor.PlanarSpeed > 0.35f;

            float targetSize = isAiming
                ? adsCrosshairSize
                : (isMoving ? moveCrosshairSize : (_trackedEmplacement ? 20f : hipCrosshairSize));

            Vector2 size = crosshairRoot.sizeDelta;
            float next = Mathf.Lerp(size.x, targetSize, 1f - Mathf.Exp(-14f * Time.deltaTime));
            crosshairRoot.sizeDelta = new Vector2(next, next);
        }

        private void SyncEmplacementHud()
        {
            EmplacementWeapon active = EmplacementWeapon.ActiveMounted;
            if (active != _trackedEmplacement)
            {
                if (_trackedEmplacement)
                {
                    _trackedEmplacement.HeatChanged -= HandleEmplacementHeatChanged;
                    _trackedEmplacement.TargetHitConfirmed -= HandleHitConfirmed;
                }

                _trackedEmplacement = active;
                if (_trackedEmplacement)
                {
                    _trackedEmplacement.HeatChanged += HandleEmplacementHeatChanged;
                    _trackedEmplacement.TargetHitConfirmed += HandleHitConfirmed;
                    HandleEmplacementHeatChanged(_trackedEmplacement.HeatNormalized, _trackedEmplacement.IsOverheated);
                }
                else if (weaponSwitcher && weaponSwitcher.CurrentWeapon && weaponController)
                {
                    HandleWeaponStateChanged(
                        weaponSwitcher.CurrentWeapon,
                        weaponController.CurrentAmmo,
                        weaponController.MagazineSize,
                        weaponController.IsReloading);
                }
            }
        }

        private void HandleEmplacementHeatChanged(float heatNormalized, bool isOverheated)
        {
            if (!_trackedEmplacement)
                return;

            if (weaponNameText)
                weaponNameText.text = _trackedEmplacement.WeaponDisplayName;

            if (ammoText)
            {
                int pct = Mathf.RoundToInt(heatNormalized * 100f);
                ammoText.text = isOverheated
                    ? $"SOĞUYOR... ({pct}%)"
                    : $"SINIRSIZ | ISI: {pct}%";
            }
        }

        private void HandleMineStateChanged()
        {
            if (weaponSwitcher && weaponSwitcher.CurrentWeapon && weaponController)
                HandleWeaponStateChanged(weaponSwitcher.CurrentWeapon, weaponController.CurrentAmmo, weaponController.MagazineSize, weaponController.IsReloading);
        }

        private void HandleWeaponStateChanged(WeaponItem weapon, int currentAmmo, int magSize, bool reloading)
        {
            if (weaponNameText)
                weaponNameText.text = weapon ? weapon.DisplayName.ToUpperInvariant() : "-";

            if (!ammoText)
                return;

            if (weapon && weapon.Data && weapon.Data.archetype == WeaponArchetype.Mine)
            {
                int rem = mineController ? mineController.RemainingMines : 0;
                int planted = mineController ? mineController.PlantedMineCount : 0;
                ammoText.text = planted > 0 ? $"KALAN: {rem} | KURULU: {planted}" : $"KALAN: {rem}";
                return;
            }

            if (weapon && weapon.Data && weapon.Data.archetype == WeaponArchetype.Melee)
            {
                ammoText.text = "YAKIN DÖVÜŞ";
                return;
            }

            if (reloading)
            {
                ammoText.text = "RELOADING...";
                return;
            }

            if (weaponController && !weaponController.CurrentHasInfiniteReserve)
                ammoText.text = $"{currentAmmo} / {weaponController.CurrentReserveAmmo}";
            else
                ammoText.text = $"{currentAmmo} / {magSize}";
        }

        private void HandleCameraModeChanged(CameraViewMode mode)
        {
            if (!cameraModeText)
                return;

            string modeLabel = mode == CameraViewMode.FirstPerson ? "FPS" : "TPS";
            if (cameraController && cameraController.Policy != LevelCameraPolicy.Toggleable)
                modeLabel += " (LOCKED)";
            cameraModeText.text = $"CAM: {modeLabel}";
        }

        private void HandleHitConfirmed(DamageInfo info)
        {
            if (!hitmarkerGraphic)
                return;

            if (_hitmarkerRoutine != null)
                StopCoroutine(_hitmarkerRoutine);
            _hitmarkerRoutine = StartCoroutine(HitmarkerRoutine());
        }

        private IEnumerator HitmarkerRoutine()
        {
            hitmarkerGraphic.enabled = true;
            yield return new WaitForSeconds(hitmarkerDuration);
            hitmarkerGraphic.enabled = false;
            _hitmarkerRoutine = null;
        }
    }
}
