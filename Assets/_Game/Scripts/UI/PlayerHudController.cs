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
        [SerializeField] private HealthComponent playerHealth;

        [Header("HUD Elements")]
        [SerializeField] private RectTransform crosshairRoot;
        [SerializeField] private UnityEngine.UI.Graphic hitmarkerGraphic;
        [SerializeField] private TMP_Text weaponNameText;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private TMP_Text cameraModeText;

        [Header("Player Health & Damage Overlay")]
        [SerializeField] private TMP_Text playerHpText;
        [SerializeField] private UnityEngine.UI.Image playerHpBarFill;
        [SerializeField] private CanvasGroup damageOverlayGroup;
        [SerializeField] private GameObject scopeOverlay;
        [SerializeField, Min(0.1f)] private float damageFlashDuration = 0.35f;

        [Header("Crosshair Tuning")]
        [SerializeField] private float hipCrosshairSize = 26f;
        [SerializeField] private float moveCrosshairSize = 42f;
        [SerializeField] private float adsCrosshairSize = 14f;
        [SerializeField, Min(0.05f)] private float hitmarkerDuration = 0.14f;

        private Coroutine _hitmarkerRoutine;
        private float _damageFlashTimer;
        private EmplacementWeapon _trackedEmplacement;

        private void Awake()
        {
            if (!playerHealth && playerMotor)
                playerHealth = playerMotor.GetComponent<HealthComponent>();

            if (hitmarkerGraphic)
                hitmarkerGraphic.enabled = false;
            if (damageOverlayGroup)
                damageOverlayGroup.alpha = 0f;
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

            if (playerHealth)
            {
                playerHealth.OnDamaged += HandlePlayerDamaged;
                playerHealth.OnDied += HandlePlayerDied;
            }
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

            if (playerHealth)
            {
                playerHealth.OnDamaged -= HandlePlayerDamaged;
                playerHealth.OnDied -= HandlePlayerDied;
            }
        }

        private void Start()
        {
            if (cameraController)
                HandleCameraModeChanged(cameraController.CurrentMode);

            if (weaponSwitcher && weaponSwitcher.CurrentWeapon && weaponController)
                HandleWeaponStateChanged(weaponSwitcher.CurrentWeapon, weaponController.CurrentAmmo, weaponController.MagazineSize, weaponController.IsReloading);

            RefreshPlayerHealthHud();
        }

        private void Update()
        {
            SyncEmplacementHud();
            UpdateDamageOverlay(Time.deltaTime);

            if (!crosshairRoot)
                return;

            bool isAiming = weaponController && weaponController.IsAiming;

            bool isScoped = isAiming && weaponSwitcher && weaponSwitcher.CurrentWeapon &&
                            IsScopedWeapon(weaponSwitcher.CurrentWeapon);
            if (scopeOverlay && scopeOverlay.activeSelf != isScoped)
                scopeOverlay.SetActive(isScoped);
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

        private void HandlePlayerDamaged(DamageInfo info, float remainingHp)
        {
            RefreshPlayerHealthHud();
            _damageFlashTimer = damageFlashDuration;
            if (damageOverlayGroup)
                damageOverlayGroup.alpha = 0.52f;
        }

        private void HandlePlayerDied(DamageInfo info)
        {
            RefreshPlayerHealthHud();
            if (damageOverlayGroup)
                damageOverlayGroup.alpha = 0.65f;
        }

        private void RefreshPlayerHealthHud()
        {
            if (!playerHealth)
                return;

            int hp = Mathf.CeilToInt(playerHealth.CurrentHealth);
            float norm = playerHealth.HealthNormalized;

            if (playerHpText)
                playerHpText.text = $"HP: {hp}";

            if (playerHpBarFill)
            {
                RectTransform rt = playerHpBarFill.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(norm, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                playerHpBarFill.color = norm > 0.5f
                    ? new Color(0.24f, 0.85f, 0.36f, 1f)
                    : (norm > 0.25f ? new Color(0.95f, 0.72f, 0.16f, 1f) : new Color(0.92f, 0.22f, 0.18f, 1f));
            }
        }

        private static bool IsScopedWeapon(WeaponItem weapon)
        {
            if (!weapon)
                return false;

            // Only the RPG-7 keeps the optic overlay; the AK-74 aims with the
            // normal crosshair.
            string id = weapon.WeaponId.ToLowerInvariant();
            return id.Contains("rpg");
        }

        private void UpdateDamageOverlay(float dt)
        {
            if (!damageOverlayGroup)
                return;

            if (playerHealth && playerHealth.IsDead)
                return;

            if (_damageFlashTimer > 0f)
            {
                _damageFlashTimer = Mathf.Max(0f, _damageFlashTimer - dt);
                damageOverlayGroup.alpha = Mathf.Lerp(0f, 0.52f, _damageFlashTimer / Mathf.Max(0.01f, damageFlashDuration));
            }
            else if (damageOverlayGroup.alpha > 0f)
            {
                damageOverlayGroup.alpha = 0f;
            }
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
