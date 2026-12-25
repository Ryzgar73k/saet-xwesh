using System.Collections;
using FpsGame.Weapons;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileTacticalFPS.UI
{
    /// <summary>
    /// Pure uGUI + TextMeshPro HUD controller (zero OnGUI).
    /// Displays dynamic crosshair + hitmarker, active weapon/ammo counter, camera mode badge,
    /// tactical compass, directional damage indicator, kill confirm, and stealth meter.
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
        [SerializeField] private Graphic hitmarkerGraphic;
        [SerializeField] private TMP_Text weaponNameText;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private TMP_Text cameraModeText;

        [Header("Player Health & Damage Overlay")]
        [SerializeField] private TMP_Text playerHpText;
        [SerializeField] private Image playerHpBarFill;
        [SerializeField] private CanvasGroup damageOverlayGroup;
        [SerializeField] private GameObject scopeOverlay;
        [SerializeField, Min(0.1f)] private float damageFlashDuration = 0.35f;

        [Header("Crosshair Tuning")]
        [SerializeField] private float hipCrosshairSize = 26f;
        [SerializeField] private float moveCrosshairSize = 42f;
        [SerializeField] private float adsCrosshairSize = 14f;
        [SerializeField, Min(0.05f)] private float hitmarkerDuration = 0.14f;

        [Header("Modern Tactical HUD")]
        [SerializeField] private TMP_Text compassText;
        [SerializeField] private RectTransform directionalDamageIndicator;
        [SerializeField] private CanvasGroup directionalDamageGroup;
        [SerializeField] private TMP_Text killConfirmText;
        [SerializeField] private CanvasGroup killConfirmGroup;
        [SerializeField] private GameObject stealthMeterRoot;
        [SerializeField] private Image stealthMeterFill;
        [SerializeField] private TMP_Text stealthStatusText;
        [SerializeField] private Graphic[] crosshairTicks;

        // ── private state ──────────────────────────────────────────────────────

        private Coroutine _hitmarkerRoutine;
        private Color _hitmarkerBaseColor = Color.white;
        private float _damageFlashTimer;
        private EmplacementWeapon _trackedEmplacement;
        private readonly RaycastHit[] _tickHits = new RaycastHit[12];

        // Compass
        private static readonly string[] CardinalLabels = { "K", "KD", "D", "GD", "G", "GB", "B", "KB" };
        private static readonly float[] CardinalAngles = { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };

        // Crosshair spread
        private float _crosshairSpreadOffset;
        private const float SpreadDecay = 8f;

        // Crosshair tick raycast
        private float _tickRaycastTimer;
        private const float TickRaycastInterval = 0.08f;
        private static readonly Color TickColorNeutral = new Color(1f, 1f, 1f, 1f);
        private static readonly Color TickColorEnemy = new Color(1f, 0.38f, 0.32f, 1f);

        // Directional damage
        private Coroutine _damageIndicatorRoutine;

        // Kill confirm
        private Coroutine _killConfirmRoutine;

        // Low-health pulse
        private float _lowHealthPulsePhase;
        private float _lastHeartbeatAt = -10f;
        private const float LowHealthThreshold = 0.30f;
        private const float LowHealthPulseSpeed = 2.4f;

        // ── Unity lifecycle ────────────────────────────────────────────────────

        private void Awake()
        {
            if (!playerHealth && playerMotor)
                playerHealth = playerMotor.GetComponent<HealthComponent>();

            if (hitmarkerGraphic)
            {
                _hitmarkerBaseColor = hitmarkerGraphic.color;
                hitmarkerGraphic.enabled = false;
            }
            if (damageOverlayGroup)
                damageOverlayGroup.alpha = 0f;

            if (killConfirmGroup)
                killConfirmGroup.alpha = 0f;
            if (killConfirmText)
                killConfirmText.gameObject.SetActive(false);

            if (directionalDamageGroup)
                directionalDamageGroup.alpha = 0f;

            if (stealthMeterRoot)
                stealthMeterRoot.SetActive(false);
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
                playerHealth.OnHealed += HandlePlayerHealed;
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
                playerHealth.OnHealed -= HandlePlayerHealed;
            }

            if (_trackedEmplacement)
            {
                _trackedEmplacement.HeatChanged -= HandleEmplacementHeatChanged;
                _trackedEmplacement.TargetHitConfirmed -= HandleHitConfirmed;
                _trackedEmplacement = null;
            }

            if (_hitmarkerRoutine != null)
            {
                StopCoroutine(_hitmarkerRoutine);
                _hitmarkerRoutine = null;
            }
            if (hitmarkerGraphic)
            {
                hitmarkerGraphic.rectTransform.localScale = Vector3.one;
                hitmarkerGraphic.color = _hitmarkerBaseColor;
                hitmarkerGraphic.enabled = false;
            }

            if (_damageIndicatorRoutine != null)
            {
                StopCoroutine(_damageIndicatorRoutine);
                _damageIndicatorRoutine = null;
            }
            if (directionalDamageGroup)
                directionalDamageGroup.alpha = 0f;

            if (_killConfirmRoutine != null)
            {
                StopCoroutine(_killConfirmRoutine);
                _killConfirmRoutine = null;
            }
            if (killConfirmGroup)
                killConfirmGroup.alpha = 0f;
            if (killConfirmText)
                killConfirmText.gameObject.SetActive(false);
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
            UpdateCompass();
            UpdateCrosshairSpreadDecay(Time.deltaTime);
            UpdateTickRaycast();
            UpdateLowHealthPulse(Time.deltaTime);

            if (!crosshairRoot)
                return;

            bool isAiming = weaponController && weaponController.IsAiming;

            // The sniper/RPG scope overlay belongs to the hand-held scoped weapon only: while
            // mounted on the Bixi emplacement (or dead) the player's weapon is holstered and
            // its stale "aiming" state must not paint a scope over the mounted view.
            bool isScoped = !_trackedEmplacement && isAiming && weaponSwitcher && weaponSwitcher.CurrentWeapon &&
                            IsScopedWeapon(weaponSwitcher.CurrentWeapon);
            if (scopeOverlay && scopeOverlay.activeSelf != isScoped)
                scopeOverlay.SetActive(isScoped);

            bool isMoving = !_trackedEmplacement && playerMotor && playerMotor.PlanarSpeed > 0.35f;

            float targetBase = isAiming
                ? adsCrosshairSize
                : (isMoving ? moveCrosshairSize : (_trackedEmplacement ? 20f : hipCrosshairSize));

            float targetSize = targetBase + _crosshairSpreadOffset;

            Vector2 size = crosshairRoot.sizeDelta;
            float next = Mathf.Lerp(size.x, targetSize, 1f - Mathf.Exp(-14f * Time.deltaTime));
            crosshairRoot.sizeDelta = new Vector2(next, next);
        }

        // ── Compass ───────────────────────────────────────────────────────────

        private void UpdateCompass()
        {
            if (!compassText)
                return;

            Transform camTransform = null;
            if (cameraController != null && cameraController.ActiveCamera != null)
                camTransform = cameraController.ActiveCamera.transform;
            else if (Camera.main != null)
                camTransform = Camera.main.transform;

            if (camTransform == null)
            {
                compassText.text = string.Empty;
                return;
            }

            Vector3 forward = camTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f)
                forward = Vector3.forward;
            else
                forward.Normalize();

            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            if (yaw < 0f) yaw += 360f;

            int degrees = Mathf.RoundToInt(yaw) % 360;
            compassText.text = BuildCompassStrip(yaw, degrees);
        }

        private static string BuildCompassStrip(float yaw, int degrees)
        {
            // Find the nearest cardinal to the left, center, and right within the window.
            int centerCardinal = -1;
            float minDist = float.MaxValue;
            for (int i = 0; i < CardinalAngles.Length; i++)
            {
                float diff = Mathf.Abs(DeltaAngle(yaw, CardinalAngles[i]));
                if (diff < minDist)
                {
                    minDist = diff;
                    centerCardinal = i;
                }
            }

            int prevIdx = (centerCardinal - 1 + CardinalLabels.Length) % CardinalLabels.Length;
            int nextIdx = (centerCardinal + 1) % CardinalLabels.Length;

            string prev = CardinalLabels[prevIdx];
            string center = CardinalLabels[centerCardinal];
            string next = CardinalLabels[nextIdx];

            return $"{prev}  ·  {center} {degrees:000}°  ·  {next}";
        }

        private static float DeltaAngle(float a, float b)
        {
            float diff = (b - a + 360f) % 360f;
            if (diff > 180f) diff -= 360f;
            return diff;
        }

        // ── Crosshair spread ──────────────────────────────────────────────────

        /// <summary>Adds a decaying spread impulse to the crosshair (e.g. on fire).</summary>
        public void PulseCrosshairSpread(float amount)
        {
            _crosshairSpreadOffset += amount;
        }

        private void UpdateCrosshairSpreadDecay(float dt)
        {
            if (_crosshairSpreadOffset <= 0f)
                return;
            _crosshairSpreadOffset = Mathf.Max(0f, _crosshairSpreadOffset - SpreadDecay * dt);
        }

        // ── Tick raycast / enemy tint ─────────────────────────────────────────

        private void UpdateTickRaycast()
        {
            if (crosshairTicks == null || crosshairTicks.Length == 0)
                return;

            _tickRaycastTimer -= Time.deltaTime;
            if (_tickRaycastTimer > 0f)
                return;
            _tickRaycastTimer = TickRaycastInterval;

            Transform camTransform = null;
            if (cameraController != null && cameraController.ActiveCamera != null)
                camTransform = cameraController.ActiveCamera.transform;
            else if (Camera.main != null)
                camTransform = Camera.main.transform;

            if (camTransform == null)
            {
                SetTickColor(TickColorNeutral);
                return;
            }

            Ray ray = new Ray(camTransform.position, camTransform.forward);
            bool hitsEnemy = false;

            int hitCount = Physics.RaycastNonAlloc(ray, _tickHits, 500f, ~0, QueryTriggerInteraction.Ignore);
            float nearestDist = float.MaxValue;
            GameObject nearestHitGo = null;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _tickHits[i].collider;
                if (!col)
                    continue;
                GameObject go = col.gameObject;
                if (playerMotor != null && go.transform.IsChildOf(playerMotor.transform))
                    continue;
                if (_tickHits[i].distance < nearestDist)
                {
                    nearestDist = _tickHits[i].distance;
                    nearestHitGo = go;
                }
            }

            if (nearestHitGo)
            {
                IDamageable damageable = nearestHitGo.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    IMissionTarget target = nearestHitGo.GetComponentInParent<IMissionTarget>();
                    HealthComponent hc = nearestHitGo.GetComponentInParent<HealthComponent>();
                    var vehicle = nearestHitGo.GetComponentInParent<FpsGame.Gameplay.ConvoyVehicle>();
                    bool bulletImmune = vehicle && vehicle.BulletDamageMultiplier <= 0f &&
                        weaponController && weaponController.Switcher &&
                        weaponController.Switcher.CurrentWeapon &&
                        weaponController.Switcher.CurrentWeapon.Data &&
                        weaponController.Switcher.CurrentWeapon.Data.archetype == WeaponArchetype.Hitscan;
                    bool isDefeated = (target != null && target.IsDefeated) || (hc != null && hc.IsDead);
                    hitsEnemy = !isDefeated && !bulletImmune;
                }
            }

            SetTickColor(hitsEnemy ? TickColorEnemy : TickColorNeutral);
        }

        private void SetTickColor(Color color)
        {
            for (int i = 0; i < crosshairTicks.Length; i++)
            {
                if (crosshairTicks[i] != null)
                    crosshairTicks[i].color = color;
            }
        }

        // ── Directional damage ────────────────────────────────────────────────

        private void ShowDirectionalDamage(DamageInfo info)
        {
            if (!directionalDamageIndicator || !directionalDamageGroup)
                return;

            Transform camTransform = null;
            if (cameraController != null && cameraController.ActiveCamera != null)
                camTransform = cameraController.ActiveCamera.transform;
            else if (Camera.main != null)
                camTransform = Camera.main.transform;

            if (camTransform == null)
                return;

            // Determine the world-space direction toward the damage source.
            Vector3 sourceDir;
            if (info.Source != null)
            {
                sourceDir = info.Source.transform.position - camTransform.position;
            }
            else if (info.Direction.sqrMagnitude > 0.001f)
            {
                sourceDir = -info.Direction;
            }
            else
            {
                return;
            }

            sourceDir.y = 0f;
            if (sourceDir.sqrMagnitude < 0.001f)
                return;
            sourceDir.Normalize();

            Vector3 camForward = camTransform.forward;
            camForward.y = 0f;
            if (camForward.sqrMagnitude < 0.001f)
                camForward = Vector3.forward;
            else
                camForward.Normalize();

            // Signed angle around Y from camera forward to source direction -> Z rotation for UI.
            float angle = Vector3.SignedAngle(camForward, sourceDir, Vector3.up);
            directionalDamageIndicator.localEulerAngles = new Vector3(0f, 0f, -angle);

            if (_damageIndicatorRoutine != null)
                StopCoroutine(_damageIndicatorRoutine);
            _damageIndicatorRoutine = StartCoroutine(FadeDamageIndicator());
        }

        private IEnumerator FadeDamageIndicator()
        {
            const float duration = 0.9f;
            directionalDamageGroup.alpha = 1f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                directionalDamageGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / duration);
                yield return null;
            }
            directionalDamageGroup.alpha = 0f;
            _damageIndicatorRoutine = null;
        }

        // ── Kill confirm ──────────────────────────────────────────────────────

        /// <summary>Displays a kill-confirm label and fades it out over 1.3 s.</summary>
        public void ShowKillConfirm(string label)
        {
            if (!killConfirmGroup)
                return;

            if (killConfirmText)
            {
                killConfirmText.text = string.IsNullOrEmpty(label) ? "ÖLDÜRÜLDÜ" : label;
                killConfirmText.gameObject.SetActive(true);
            }

            if (_killConfirmRoutine != null)
                StopCoroutine(_killConfirmRoutine);
            _killConfirmRoutine = StartCoroutine(FadeKillConfirm());
        }

        private IEnumerator FadeKillConfirm()
        {
            const float holdTime = 0.3f;
            const float fadeTime = 1.0f;
            killConfirmGroup.alpha = 1f;

            yield return new WaitForSeconds(holdTime);

            float elapsed = 0f;
            while (elapsed < fadeTime)
            {
                elapsed += Time.deltaTime;
                killConfirmGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / fadeTime);
                yield return null;
            }

            killConfirmGroup.alpha = 0f;
            if (killConfirmText)
                killConfirmText.gameObject.SetActive(false);
            _killConfirmRoutine = null;
        }

        // ── Stealth state ─────────────────────────────────────────────────────

        /// <summary>Updates the stealth/detection meter UI.</summary>
        public void SetStealthState(bool visible, float detection01, bool alerted, string customLabel = null)
        {
            if (stealthMeterRoot)
                stealthMeterRoot.SetActive(visible);

            if (!visible)
                return;

            if (stealthMeterFill)
            {
                float clamped = Mathf.Clamp01(detection01);
                RectTransform rt = stealthMeterFill.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(clamped, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;

                stealthMeterFill.color = alerted
                    ? new Color(1f, 0.22f, 0.18f, 1f)
                    : Color.Lerp(new Color(0.24f, 0.85f, 0.36f, 1f), new Color(0.95f, 0.72f, 0.16f, 1f), clamped);
            }

            if (stealthStatusText)
            {
                if (!string.IsNullOrEmpty(customLabel))
                {
                    stealthStatusText.text = customLabel;
                }
                else if (alerted)
                {
                    stealthStatusText.text = "ALARMDA";
                }
                else
                {
                    stealthStatusText.text = detection01 >= 0.75f ? "ŞÜPHELİ" : "GİZLİ";
                }
            }
        }

        // ── Low-health pulse ──────────────────────────────────────────────────

        private void UpdateLowHealthPulse(float dt)
        {
            if (!damageOverlayGroup)
                return;
            if (playerHealth == null || playerHealth.IsDead)
                return;
            if (_damageFlashTimer > 0f)
                return;

            if (playerHealth.HealthNormalized <= LowHealthThreshold)
            {
                _lowHealthPulsePhase += LowHealthPulseSpeed * dt;
                float pulse = (Mathf.Sin(_lowHealthPulsePhase) + 1f) * 0.5f;
                damageOverlayGroup.alpha = Mathf.Lerp(0.14f, 0.32f, pulse);
                if (Time.timeScale > 0.01f && Time.time - _lastHeartbeatAt >= 0.95f)
                {
                    _lastHeartbeatAt = Time.time;
                    MobileTacticalFPS.Audio.ProceduralCombatAudio.PlayHeartbeat();
                }
            }
            else
            {
                _lowHealthPulsePhase = 0f;
                _lastHeartbeatAt = -10f;
            }
        }

        // ── Emplacement sync ──────────────────────────────────────────────────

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
                    ? $"SOĞUYOR %{pct}"
                    : $"ISI %{pct}";
            }
        }

        // ── Event handlers ────────────────────────────────────────────────────

        private void HandleMineStateChanged()
        {
            if (weaponSwitcher && weaponSwitcher.CurrentWeapon && weaponController)
                HandleWeaponStateChanged(weaponSwitcher.CurrentWeapon, weaponController.CurrentAmmo, weaponController.MagazineSize, weaponController.IsReloading);
        }

        private void HandleWeaponStateChanged(WeaponItem weapon, int currentAmmo, int magSize, bool reloading)
        {
            if (!ammoText && !weaponNameText)
                return;

            if (weapon && weapon.Data && weapon.Data.archetype == WeaponArchetype.Mine)
            {
                int rem = mineController ? mineController.RemainingMines : 0;
                int planted = mineController ? mineController.PlantedMineCount : 0;
                if (weaponNameText)
                    weaponNameText.text = planted > 0 ? $"MAYIN  |  KURULU {planted}" : "MAYIN";
                if (ammoText)
                    ammoText.text = rem.ToString();
                return;
            }

            if (weapon && weapon.Data && weapon.Data.archetype == WeaponArchetype.Melee)
            {
                // Keep the big counter slot for the ammo/reserve readout: the melee weapon's
                // name ("YAKIN DÖVÜŞ") belongs in the compact weapon-name line, not the counter.
                if (weaponNameText)
                    weaponNameText.text = "YAKIN DÖVÜŞ";
                if (ammoText)
                    ammoText.text = "\u221E";
                return;
            }

            if (weaponNameText)
                weaponNameText.text = weapon ? weapon.DisplayName.ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) : "-";

            if (!ammoText)
                return;

            if (reloading)
            {
                ammoText.text = "DOLDURULUYOR...";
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
            bool isKill = info.Victim && !info.VictimWasDead && IsVictimDead(info.Victim);
            MobileTacticalFPS.Audio.ProceduralCombatAudio.PlayHitmarker(info.IsHeadshot, isKill);

            if (!hitmarkerGraphic)
                return;

            if (_hitmarkerRoutine != null)
                StopCoroutine(_hitmarkerRoutine);
            _hitmarkerRoutine = StartCoroutine(HitmarkerRoutine(info.IsHeadshot, isKill));
        }

        private static bool IsVictimDead(GameObject victim)
        {
            IMissionTarget target = victim.GetComponentInParent<IMissionTarget>();
            if (target != null && target.IsDefeated) return true;
            HealthComponent hc = victim.GetComponentInParent<HealthComponent>();
            return hc && hc.IsDead;
        }

        private void HandlePlayerDamaged(DamageInfo info, float remainingHp)
        {
            RefreshPlayerHealthHud();
            _damageFlashTimer = damageFlashDuration;
            if (damageOverlayGroup)
                damageOverlayGroup.alpha = 0.52f;
            if (cameraController)
                cameraController.AddTrauma(0.28f);
            ShowDirectionalDamage(info);
        }

        private void HandlePlayerHealed(float newHp)
        {
            RefreshPlayerHealthHud();
        }

        private void HandlePlayerDied(DamageInfo info)
        {
            RefreshPlayerHealthHud();
            // The overlay fades out in UpdateDamageOverlay; do not slam it to a fixed alpha.
            _damageFlashTimer = 0f;
        }

        // ── Health HUD ────────────────────────────────────────────────────────

        private void RefreshPlayerHealthHud()
        {
            if (!playerHealth)
                return;

            int hp = Mathf.CeilToInt(playerHealth.CurrentHealth);
            float norm = playerHealth.HealthNormalized;

            if (playerHpText)
                playerHpText.text = $"CAN: {hp}";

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

        // ── Helpers ───────────────────────────────────────────────────────────

        private static bool IsScopedWeapon(WeaponItem weapon)
        {
            if (!weapon)
                return false;

            string id = weapon.WeaponId.ToLowerInvariant();
            return id.Contains("rpg");
        }

        private void UpdateDamageOverlay(float dt)
        {
            if (!damageOverlayGroup)
                return;

            if (playerHealth && playerHealth.IsDead)
            {
                // Fade the red vignette out on death instead of freezing it at the last hit's
                // alpha (that left the whole fail panel tinted red).
                _damageFlashTimer = 0f;
                _lowHealthPulsePhase = 0f;
                float deadAlpha = Mathf.MoveTowards(damageOverlayGroup.alpha, 0f, dt * 1.6f);
                damageOverlayGroup.alpha = deadAlpha;
                return;
            }

            if (_damageFlashTimer > 0f)
            {
                _damageFlashTimer = Mathf.Max(0f, _damageFlashTimer - dt);
                float alpha = Mathf.Lerp(0f, 0.52f, _damageFlashTimer / Mathf.Max(0.01f, damageFlashDuration));
                // Low-health pulse takes over once the flash fades.
                damageOverlayGroup.alpha = alpha;
            }
            else if (playerHealth != null && playerHealth.HealthNormalized <= LowHealthThreshold)
            {
                // Handled by UpdateLowHealthPulse.
            }
            else if (damageOverlayGroup.alpha > 0f)
            {
                damageOverlayGroup.alpha = 0f;
            }
        }

        private IEnumerator HitmarkerRoutine(bool isHeadshot, bool isKill)
        {
            Color targetColor = isKill
                ? new Color(1f, 0.28f, 0.22f, 1f)
                : (isHeadshot ? new Color(1f, 0.84f, 0.25f, 1f) : _hitmarkerBaseColor);
            hitmarkerGraphic.color = targetColor;
            hitmarkerGraphic.enabled = true;

            RectTransform rt = hitmarkerGraphic.rectTransform;
            float peakScale = isHeadshot ? 1.45f : (isKill ? 1.32f : 1.22f);
            float duration = isHeadshot || isKill ? hitmarkerDuration * 1.4f : hitmarkerDuration;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (Time.timeScale <= 0f)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
                float scale = Mathf.Lerp(peakScale, 1f, 1f - (1f - t) * (1f - t));
                if (rt) rt.localScale = Vector3.one * scale;
                yield return null;
            }
            if (rt) rt.localScale = Vector3.one;
            hitmarkerGraphic.color = _hitmarkerBaseColor;
            hitmarkerGraphic.enabled = false;
            _hitmarkerRoutine = null;
        }
    }
}
