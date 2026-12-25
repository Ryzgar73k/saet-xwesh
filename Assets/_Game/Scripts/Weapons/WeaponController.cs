using System;
using System.Collections;
using System.Collections.Generic;
using FpsGame.Weapons;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using MobileTacticalFPS.VFX;
using UnityEngine;

namespace MobileTacticalFPS.Weapons
{
    /// <summary>
    /// Armless procedural weapon controller supporting Hitscan rifles/pistols, RocketLauncher (RPG-7),
    /// and Level 1 Crowbar melee. Implements COD-style recoil/ADS polish and soft aim assist.
    /// </summary>
    [DisallowMultipleComponent]
    public class WeaponController : MonoBehaviour
    {
        // ── inner types ────────────────────────────────────────────────────────────
        private sealed class AmmoBucket
        {
            public int InMag;
            public int Reserve;
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Serialized fields (all original fields preserved)
        // ══════════════════════════════════════════════════════════════════════════

        [Header("References")]
        [SerializeField] private MonoBehaviour inputSourceBehaviour;
        [SerializeField] private WeaponSwitcher weaponSwitcher;
        [SerializeField] private CameraModeController cameraController;
        [SerializeField] private PlayerMotor playerMotor;
        [SerializeField] private Transform tpsMuzzleFallback;

        [Header("VFX Prefabs")]
        [SerializeField] private GameObject muzzleFlashPrefab;
        [SerializeField] private GameObject rocketTrailPrefab;
        [SerializeField] private GameObject rocketExplosionPrefab;

        [Header("Hitscan & Effects")]
        [SerializeField] private LayerMask hitMask = ~0;
        [SerializeField, Min(0.01f)] private float tracerDuration = 0.075f;
        [SerializeField, Min(0.005f)] private float tracerWidth = 0.012f;
        [SerializeField] private Color tracerColor = new Color(1f, 0.85f, 0.35f, 0.55f);

        [Header("Procedural Sway & Bob")]
        [SerializeField] private float swayAmount = 0.003f;
        [SerializeField] private float maxSwayOffset = 0.035f;
        [SerializeField] private float walkBobFreq = 8f;
        [SerializeField] private float sprintBobFreq = 12f;
        [SerializeField] private float bobAmplitude = 0.012f;
        [SerializeField] private float proceduralSmooth = 14f;

        // ══════════════════════════════════════════════════════════════════════════
        // Private state
        // ══════════════════════════════════════════════════════════════════════════

        private readonly Dictionary<string, AmmoBucket> _ammoByWeaponId = new Dictionary<string, AmmoBucket>();
        private IPlayerInputSource _inputSource;
        private LineRenderer _tracerLine;
        private Material     _tracerMaterial;
        private Coroutine    _tracerRoutine;
        private Coroutine    _reloadRoutine;
        private Coroutine    _meleeRoutine;

        private float   _nextFireTime;
        private float   _adsBlend;
        private float   _bobTimer;
        private Vector3 _recoilPosOffset;
        private float   _recoilPitchOffset;
        private Vector3 _smoothedSwayBob;

        // Procedural reload animation progress (0..1).
        private float   _reloadProgress;
        private float   _sprintBlend;
        private Light   _muzzleLight;
        private float   _muzzleLightTimer;
        private ParticleSystem _shellCasingPs;
        private ParticleSystem _muzzleSmokePs;
        private Material _shellMat;
        private Material _smokeMat;
        private int _shotCountForPing;
        private float _nextArmorHintAt;

        public bool IsMuzzleLightActive => _muzzleLight && _muzzleLight.enabled;
        public float SprintPoseBlend    => _sprintBlend;
        public float DrawPoseBlend      => _drawBlend;

        // Viewmodel roll kick & equip draw (COD-style).
        private float _viewmodelRollKick;
        private float _drawBlend;

        // Melee swing state.
        private bool       _isMeleeSwinging;
        private Vector3    _meleePosOffset;
        private Quaternion _meleeRotOffset = Quaternion.identity;
        private bool       _meleeHitExecuted;

        // HUD & scene lookup caches (lazy, optional).
        private PlayerHudController _hud;
        private bool _hudSearched;
        private MobileTacticalFPS.Mission.ConvoyEncounterController _convoyEncounter;
        private bool _convoyEncounterSearched;

        // Shared procedural rocket materials (cached across shots to prevent per-shot leaks).
        private static Material s_rocketBodyMat;
        private static Material s_rocketNoseMat;
        private static Material s_rocketFinMat;
        private static Material s_rocketGlowMat;
        private static Material s_rocketTrailMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRocketMaterials()
        {
            DestroyRocketMaterialSafe(ref s_rocketBodyMat);
            DestroyRocketMaterialSafe(ref s_rocketNoseMat);
            DestroyRocketMaterialSafe(ref s_rocketFinMat);
            DestroyRocketMaterialSafe(ref s_rocketGlowMat);
            DestroyRocketMaterialSafe(ref s_rocketTrailMat);
        }

        private static void DestroyRocketMaterialSafe(ref Material mat)
        {
            if (!mat)
            {
                mat = null;
                return;
            }
            if (Application.isPlaying) Destroy(mat);
            else DestroyImmediate(mat);
            mat = null;
        }

        // ── Aim Assist state ──────────────────────────────────────────────────────
        private float _aaNextScanTime;
        private float _aaLastScanTime;
        private float _aaNextCacheRefresh;
        private readonly List<Component> _aaCandidateCache = new List<Component>();

        // Profile defaults used when data values are zero (existing assets keep working).
        private const float AA_DEFAULT_SLOWDOWN_RADIUS   = 7.0f;
        private const float AA_DEFAULT_MAGNETISM_ANGLE   = 4.2f;
        private const float AA_DEFAULT_STRENGTH          = 0.65f;
        private const float AA_DEFAULT_SLOWDOWN_MULT     = 0.40f;
        private const float AA_DEFAULT_MAX_ANGULAR_SPEED = 12.0f;
        private const float AA_DEFAULT_SMOOTH_TIME       = 0.16f;
        private const float AA_PROJECTILE_SLOWDOWN_LERP  = 0.25f;
        private const float AA_PROJECTILE_MIN_SLOWDOWN   = 0.85f;

        // ══════════════════════════════════════════════════════════════════════════
        // Public properties (all original properties preserved)
        // ══════════════════════════════════════════════════════════════════════════

        public bool IsReloading               => _reloadRoutine != null;
        public bool IsAiming                  { get; private set; }
        public bool IsExternallyLocked        { get; private set; }
        public int  CurrentAmmo               { get; private set; }
        public int  CurrentReserveAmmo        { get; private set; }
        public int  MagazineSize              { get; private set; }
        public bool CurrentHasInfiniteReserve { get; private set; }
        public WeaponSwitcher Switcher        => weaponSwitcher;

        // ══════════════════════════════════════════════════════════════════════════
        // Public events (preserved)
        // ══════════════════════════════════════════════════════════════════════════

        public event Action<WeaponItem, int, int, bool> WeaponStateChanged;
        public event Action<DamageInfo>                 TargetHitConfirmed;

        // ══════════════════════════════════════════════════════════════════════════
        // Public methods (all original methods preserved)
        // ══════════════════════════════════════════════════════════════════════════

        public void SetExternalLock(bool locked)
        {
            IsExternallyLocked = locked;
            if (locked)
            {
                IsAiming = false;
                cameraController?.SetAdsActive(false);
                cameraController?.ClearFovOverride();
                cameraController?.ClearSoftMagnetism();
                if (_reloadRoutine != null)
                {
                    StopCoroutine(_reloadRoutine);
                    _reloadRoutine = null;
                }
                CancelMeleeSwing();
            }
            else if (weaponSwitcher && weaponSwitcher.CurrentWeapon)
            {
                SyncAmmoForWeapon(weaponSwitcher.CurrentWeapon);
            }
        }

        public bool HasInfiniteHitscanWeapon()
        {
            if (!weaponSwitcher)
                return false;

            foreach (WeaponItem w in weaponSwitcher.Weapons)
            {
                if (w && w.Data && w.Data.archetype == WeaponArchetype.Hitscan && w.Data.infiniteReserve)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Total remaining rounds/rockets across all limited-ammo rocket/explosive weapons.
        /// Used by MissionManager to detect ammo exhaustion.
        /// </summary>
        public bool HasLimitedAntiArmorWeapon()
        {
            if (!weaponSwitcher)
                return false;

            foreach (WeaponItem w in weaponSwitcher.Weapons)
            {
                if (w && w.Data && w.Data.archetype == WeaponArchetype.RocketLauncher && !w.Data.infiniteReserve)
                    return true;
            }
            return false;
        }

        public int GetTotalLimitedAntiArmorAmmo()
        {
            InitializeAllBuckets();
            if (!weaponSwitcher)
                return 0;

            int total = 0;
            foreach (WeaponItem w in weaponSwitcher.Weapons)
            {
                if (!w || !w.Data)
                    continue;

                if (w.Data.archetype == WeaponArchetype.RocketLauncher && !w.Data.infiniteReserve)
                {
                    AmmoBucket bucket = GetOrCreateBucket(w.WeaponId, w.Data);
                    total += bucket.InMag + bucket.Reserve;
                }
            }
            return total;
        }

        /// <summary>Starts a reload for the current weapon if it is allowed right now.</summary>
        public bool RequestReload()
        {
            WeaponItem current = weaponSwitcher ? weaponSwitcher.CurrentWeapon : null;
            if (IsExternallyLocked || !current || !current.Data || IsReloading)
                return false;
            if (!CanReload(current.Data))
                return false;
            StartReload(current);
            return true;
        }

        public bool TryFirePublic()
        {
            WeaponItem current = weaponSwitcher ? weaponSwitcher.CurrentWeapon : null;
            if (IsExternallyLocked || !current || !current.Data)
                return false;

            WeaponData data = current.Data;

            // Allow melee swing via TryFirePublic.
            if (data.archetype == WeaponArchetype.Melee)
            {
                if (IsReloading || weaponSwitcher.IsSwitching || _isMeleeSwinging || Time.time < _nextFireTime)
                    return false;

                Camera cam = cameraController && cameraController.ActiveCamera
                    ? cameraController.ActiveCamera
                    : Camera.main;
                _meleeRoutine = StartCoroutine(MeleeSwingRoutine(current, data, cam));
                return true;
            }

            if (data.archetype == WeaponArchetype.Mine)
                return false;

            if (IsReloading || (weaponSwitcher && weaponSwitcher.IsSwitching) || Time.time < _nextFireTime || CurrentAmmo <= 0)
                return false;

            FireOnce(current, data);
            return true;
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Unity lifecycle
        // ══════════════════════════════════════════════════════════════════════════

        private void Awake()
        {
            if (!weaponSwitcher)   weaponSwitcher   = GetComponent<WeaponSwitcher>();
            if (!cameraController) cameraController = GetComponent<CameraModeController>();
            if (!playerMotor)      playerMotor      = GetComponent<PlayerMotor>();

            ResolveInputSource();
            CreateTracerLine();
        }

        private void OnEnable()
        {
            if (weaponSwitcher)
            {
                weaponSwitcher.WeaponSwitchStarted += HandleWeaponSwitchStarted;
                weaponSwitcher.WeaponChanged       += HandleWeaponChanged;
            }
        }

        private void OnDisable()
        {
            if (weaponSwitcher)
            {
                weaponSwitcher.WeaponSwitchStarted -= HandleWeaponSwitchStarted;
                weaponSwitcher.WeaponChanged       -= HandleWeaponChanged;
            }
            if (_reloadRoutine != null)
            {
                StopCoroutine(_reloadRoutine);
                _reloadRoutine = null;
            }
            if (_tracerRoutine != null)
            {
                StopCoroutine(_tracerRoutine);
                _tracerRoutine = null;
            }
            CancelMeleeSwing();
            if (_tracerLine) _tracerLine.enabled = false;
            if (_muzzleLight) _muzzleLight.enabled = false;
            _muzzleLightTimer = 0f;
        }

        private void TriggerMuzzleLight(Vector3 worldPos)
        {
            if (!_muzzleLight)
            {
                GameObject go = new GameObject("PlayerMuzzleLight");
                _muzzleLight = go.AddComponent<Light>();
                _muzzleLight.type = LightType.Point;
                _muzzleLight.range = 9f;
                _muzzleLight.color = new Color(1f, 0.68f, 0.28f);
                _muzzleLight.shadows = LightShadows.None;
                _muzzleLight.renderMode = LightRenderMode.Auto;
            }
            _muzzleLight.transform.position = worldPos;
            _muzzleLight.intensity = 7.5f;
            _muzzleLight.enabled = true;
            _muzzleLightTimer = 0.055f;
        }

        private void Start()
        {
            InitializeAllBuckets();
            if (weaponSwitcher && weaponSwitcher.CurrentWeapon)
                SyncAmmoForWeapon(weaponSwitcher.CurrentWeapon);
        }

        private void Update()
        {
            if (_muzzleLightTimer > 0f && _muzzleLight)
            {
                _muzzleLightTimer -= Time.unscaledDeltaTime;
                if (_muzzleLightTimer <= 0f)
                {
                    _muzzleLightTimer = 0f;
                    _muzzleLight.enabled = false;
                }
                else
                {
                    _muzzleLight.intensity = 7.5f * (_muzzleLightTimer / 0.055f);
                }
            }

            if (IsExternallyLocked || Time.timeScale <= 0f)
                return;

            if (_inputSource == null)
                ResolveInputSource();

            WeaponItem current = weaponSwitcher ? weaponSwitcher.CurrentWeapon : null;
            if (!current || !current.Data)
                return;

            WeaponData data = current.Data;

            // ── Mine: existing early-return preserved ─────────────────────────────
            if (data.archetype == WeaponArchetype.Mine)
            {
                IsAiming = false;
                cameraController?.SetAdsActive(false);
                cameraController?.ClearFovOverride();
                cameraController?.ClearSoftMagnetism();
                UpdateProceduralViewmodel(current, data, Time.deltaTime);
                return;
            }

            // ── Melee: crowbar path ────────────────────────────────────────────────
            if (data.archetype == WeaponArchetype.Melee)
            {
                IsAiming = false;
                cameraController?.ClearFovOverride();
                cameraController?.SetAdsActive(false);
                cameraController?.ClearSoftMagnetism();

                bool wantsSwing = _inputSource != null &&
                                  (_inputSource.FirePressed || _inputSource.FireHeld);

                if (wantsSwing && !weaponSwitcher.IsSwitching && !_isMeleeSwinging && Time.time >= _nextFireTime)
                {
                    Camera cam = cameraController && cameraController.ActiveCamera
                        ? cameraController.ActiveCamera
                        : Camera.main;
                    _meleeRoutine = StartCoroutine(MeleeSwingRoutine(current, data, cam));
                }

                UpdateProceduralViewmodel(current, data, Time.deltaTime);
                return;
            }

            // ── Reload input ──────────────────────────────────────────────────────
            if (_inputSource != null && _inputSource.ReloadPressed && !IsReloading && CanReload(data))
                StartReload(current);

            // ── ADS ───────────────────────────────────────────────────────────────
            IsAiming = _inputSource != null && _inputSource.AimHeld && !IsReloading &&
                       (!weaponSwitcher || !weaponSwitcher.IsSwitching);

            // COD ADS active state fed to camera every frame.
            cameraController?.SetAdsActive(IsAiming);

            if (cameraController)
            {
                if (IsAiming && cameraController.CurrentMode == CameraViewMode.FirstPerson)
                    cameraController.SetFovOverride(data.adsFov);
                else
                    cameraController.ClearFovOverride();
            }

            // ── Fire input ────────────────────────────────────────────────────────
            bool wantsFire = data.fireMode == FireMode.FullAuto
                ? (_inputSource != null && _inputSource.FireHeld)
                : (_inputSource != null && _inputSource.FirePressed);

            if (wantsFire && !IsReloading && (!weaponSwitcher || !weaponSwitcher.IsSwitching) && Time.time >= _nextFireTime)
            {
                if (CurrentAmmo > 0)
                    FireOnce(current, data);
                else if (CanReload(data))
                    StartReload(current);
                else if (_inputSource != null && _inputSource.FirePressed)
                {
                    _nextFireTime = Time.time + 0.25f;
                    ProceduralCombatAudio.PlayDryFireClick();
                }
            }

            // ── Aim Assist (throttled, zero per-frame GC) ─────────────────────────
            if (LookSensitivitySettings.AimAssistEnabled &&
                (data.archetype == WeaponArchetype.Hitscan || data.archetype == WeaponArchetype.RocketLauncher))
            {
                UpdateAimAssist(data, wantsFire);
            }
            else if (cameraController)
            {
                cameraController.ClearSoftMagnetism();
            }

            UpdateProceduralViewmodel(current, data, Time.deltaTime);
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Aim Assist
        // ══════════════════════════════════════════════════════════════════════════

        private void UpdateAimAssist(WeaponData data, bool wantsFire)
        {
            Camera cam = cameraController && cameraController.ActiveCamera
                ? cameraController.ActiveCamera
                : Camera.main;
            if (!cam)
                return;

            // Refresh candidate list every 0.4 s.
            if (Time.time >= _aaNextCacheRefresh)
            {
                _aaNextCacheRefresh = Time.time + 0.4f;
                _aaCandidateCache.Clear();
                MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (!mb || !(mb is IDamageable))
                        continue;
                    if (mb.transform.IsChildOf(transform) || mb.gameObject == gameObject)
                        continue;
                    if (IsTargetDefeatedOrDead(mb))
                        continue;
                    if (data.archetype == WeaponArchetype.Hitscan && !CanHitscanDamage(mb))
                        continue;
                    _aaCandidateCache.Add(mb);
                }
            }

            // Per-weapon opt-out (WeaponFeelTuner writes this flag).
            AimAssistProfile prof = data.aimAssistProfile;
            if (!prof.enabled)
            {
                cameraController?.ClearSoftMagnetism();
                return;
            }

            // Throttle per-frame work to every 0.06 s.
            if (Time.time < _aaNextScanTime)
                return;
            _aaLastScanTime = Time.time;
            _aaNextScanTime = Time.time + 0.06f;

            float aaRange = Mathf.Min(data.range, 110f);

            float slowdownRadius = prof.slowdownRadius > 0f ? prof.slowdownRadius : AA_DEFAULT_SLOWDOWN_RADIUS;
            float magnetismAngle = prof.magnetismAngle > 0f ? prof.magnetismAngle : AA_DEFAULT_MAGNETISM_ANGLE;
            float strength       = prof.magnetismStrength > 0f ? prof.magnetismStrength : AA_DEFAULT_STRENGTH;
            float slowdownMult   = prof.slowdownMultiplier > 0f
                ? Mathf.Clamp(prof.slowdownMultiplier, 0.35f, 0.55f)
                : AA_DEFAULT_SLOWDOWN_MULT;
            float maxAngularSpeed = prof.maxAngularSpeed > 0f ? prof.maxAngularSpeed : AA_DEFAULT_MAX_ANGULAR_SPEED;
            float smoothTime      = prof.magnetismSmoothTime > 0f ? prof.magnetismSmoothTime : AA_DEFAULT_SMOOTH_TIME;

            bool isProjectile = data.archetype == WeaponArchetype.RocketLauncher;
            // Projectile/rocket weapons: magnetism toward target center is always off so the
            // player can freely lead moving helicopters/vehicles; only a light slowdown stays.
            bool allowMagnetism = !isProjectile && !prof.disableMagnetismForProjectiles;

            float   bestAngle    = float.MaxValue;
            Vector3 bestAimPoint = Vector3.zero;

            Vector3 camPos     = cam.transform.position;
            Vector3 camForward = cam.transform.forward;

            for (int i = 0; i < _aaCandidateCache.Count; i++)
            {
                Component candidate = _aaCandidateCache[i];
                if (!candidate || IsTargetDefeatedOrDead(candidate))
                    continue;

                Collider col = candidate.GetComponent<Collider>();
                if (!col)
                    col = candidate.GetComponentInChildren<Collider>();

                Vector3 aimPoint = col
                    ? col.bounds.center + Vector3.up * 0.15f
                    : candidate.transform.position + Vector3.up * 0.15f;

                float dist = Vector3.Distance(camPos, aimPoint);
                if (dist > aaRange || dist < 0.01f)
                    continue;

                Vector3 dirToAim = (aimPoint - camPos) / dist;
                float angle = Vector3.Angle(camForward, dirToAim);
                if (angle >= bestAngle)
                    continue;

                if (!HasLineOfSightToCandidate(camPos, dirToAim, dist, candidate))
                    continue;

                bestAngle    = angle;
                bestAimPoint = aimPoint;
            }

            if (bestAngle == float.MaxValue)
            {
                cameraController?.ClearSoftMagnetism();
                return;
            }

            bool isMovingOrLooking = playerMotor && playerMotor.PlanarSpeed > 0.1f;
            bool isLooking         = _inputSource != null &&
                                     (_inputSource.LookDelta.sqrMagnitude > 0.01f);
            bool hasActiveInput    = IsAiming || wantsFire || isLooking || isMovingOrLooking;

            // Layer 1: Friction (slowdown). Soft, adjustable, over the whole slowdown cone.
            if (bestAngle <= slowdownRadius)
            {
                float t = Mathf.Clamp01(bestAngle / slowdownRadius);
                float nearMult = isProjectile
                    ? Mathf.Max(AA_PROJECTILE_MIN_SLOWDOWN, Mathf.Lerp(1f, slowdownMult, AA_PROJECTILE_SLOWDOWN_LERP))
                    : slowdownMult;
                cameraController?.SetLookSlowdownMultiplier(Mathf.Lerp(nearMult, 0.9f, t));
            }

            // Layer 2: Soft magnetism. Hitscan only, only while the player is actively
            // aiming/moving/firing, SmoothDamp + hard max deg/s inside CameraModeController.
            if (allowMagnetism && bestAngle <= magnetismAngle && hasActiveInput)
            {
                float scaledStrength = strength * (IsAiming ? 1.0f : 0.75f);
                float scaledMaxSpeed = maxAngularSpeed * Mathf.Clamp01(scaledStrength);
                cameraController?.SetSoftMagnetismTarget(
                    bestAimPoint, magnetismAngle, scaledMaxSpeed, smoothTime);
            }
            else
            {
                cameraController?.ClearSoftMagnetism();
            }
        }

        private bool HasLineOfSightToCandidate(Vector3 origin, Vector3 direction, float distance, Component candidate)
        {
            int rayMask = hitMask & ~Physics.IgnoreRaycastLayer;
            RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, rayMask, QueryTriggerInteraction.Ignore);
            if (hits.Length == 0)
                return true;

            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            IDamageable candidateDamageable = candidate as IDamageable ?? candidate.GetComponentInParent<IDamageable>();

            for (int i = 0; i < hits.Length; i++)
            {
                Collider hitCol = hits[i].collider;
                if (!hitCol)
                    continue;
                if (hitCol.transform.IsChildOf(transform) || hitCol.gameObject == gameObject)
                    continue;

                if (hitCol.transform == candidate.transform || hitCol.transform.IsChildOf(candidate.transform))
                    return true;

                if (candidateDamageable != null)
                {
                    IDamageable hitDamageable = hitCol.GetComponentInParent<IDamageable>();
                    if (ReferenceEquals(hitDamageable, candidateDamageable))
                        return true;
                }

                return false;
            }

            return true;
        }

        private static bool IsTargetDefeatedOrDead(Component c)
        {
            if (!c)
                return true;

            if (c is IMissionTarget directTarget && directTarget.IsDefeated)
                return true;

            IMissionTarget parentTarget = c.GetComponentInParent<IMissionTarget>();
            if (parentTarget != null && parentTarget.IsDefeated)
                return true;

            if (c is HealthComponent directHealth && directHealth.IsDead)
                return true;

            HealthComponent parentHealth = c.GetComponentInParent<HealthComponent>();
            if (parentHealth && parentHealth.IsDead)
                return true;

            return false;
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Firing
        // ══════════════════════════════════════════════════════════════════════════

        private void FireOnce(WeaponItem item, WeaponData data)
        {
            _nextFireTime = Time.time + (1f / Mathf.Max(0.1f, data.fireRate));

            AmmoBucket bucket = GetOrCreateBucket(item.WeaponId, data);
            bucket.InMag       = Mathf.Max(0, bucket.InMag - 1);
            CurrentAmmo        = bucket.InMag;
            CurrentReserveAmmo = bucket.Reserve;

            // ADS reduces viewmodel recoil by 35%; crouch stabilizes recoil by an extra 28%.
            float crouchScale    = (playerMotor && playerMotor.IsCrouching) ? 0.72f : 1.0f;
            float vmRecoilScale  = (IsAiming ? 0.65f : 1.0f) * crouchScale;
            float camRecoilScale = (IsAiming ? 0.55f : 1.0f) * crouchScale;   // 45% reduction while ADS.

            _recoilPosOffset   += new Vector3(0f, 0.006f, -data.viewmodelRecoilBack * vmRecoilScale);
            _recoilPitchOffset -= data.viewmodelRecoilUp * vmRecoilScale;

            // Viewmodel roll kick (COD feel).
            _viewmodelRollKick += UnityEngine.Random.Range(-3.5f, 3.5f) * vmRecoilScale;

            if (cameraController)
            {
                float yawJitter = UnityEngine.Random.Range(-data.recoilKick.y, data.recoilKick.y) * camRecoilScale;
                cameraController.AddRecoil(data.recoilKick.x * camRecoilScale, yawJitter);
                cameraController.TriggerFireFovKick(data.archetype == WeaponArchetype.RocketLauncher ? 1.8f : 0.85f);
            }

            Camera cam        = cameraController && cameraController.ActiveCamera
                ? cameraController.ActiveCamera
                : Camera.main;
            Vector3 muzzlePos = ResolveMuzzleOrigin(item, cam);

            if (data.archetype == WeaponArchetype.RocketLauncher)
            {
                // RPG micro-shake.
                cameraController?.AddWeaponKickShake(0.065f, 0.18f);
                FireRocket(item, data, cam, muzzlePos);
                SetLoadedRocketMeshVisible(item, CurrentAmmo > 0);
            }
            else
            {
                // Rifle/pistol micro-shake.
                cameraController?.AddWeaponKickShake(0.012f, 0.06f);
                FireHitscan(data, cam, muzzlePos);
                SpawnShellCasing(item);
                SpawnMuzzleSmoke(muzzlePos);
            }

            if (muzzleFlashPrefab)
            {
                GameObject flash = Instantiate(muzzleFlashPrefab, muzzlePos, cam ? cam.transform.rotation : transform.rotation);
                if (item && item.MuzzlePoint)
                    flash.transform.SetParent(item.MuzzlePoint, true);
            }
            TriggerMuzzleLight(muzzlePos);

            PlayFireSfx(data, muzzlePos);

            // HUD crosshair pulse.
            PlayerHudController hud = GetHud();
            hud?.PulseCrosshairSpread(data.archetype == WeaponArchetype.RocketLauncher ? 24f : 12f);

            NotifyWeaponState(item);

            if (CurrentAmmo <= 0 && CanReload(data))
                StartReload(item);
        }

        private void FireHitscan(WeaponData data, Camera cam, Vector3 muzzlePos)
        {
            if (!cam)
                return;

            // Gunfire is audible: nearby stealth guards and convoy vehicles grow suspicious.
            MobileTacticalFPS.Gameplay.EnemySoldierAI.NotifyGunshotSound(muzzlePos);
            if (!_convoyEncounterSearched)
            {
                _convoyEncounterSearched = true;
                _convoyEncounter = FindAnyObjectByType<MobileTacticalFPS.Mission.ConvoyEncounterController>();
            }
            if (_convoyEncounter) _convoyEncounter.NotifyGunshot(muzzlePos);

            Ray     ray      = new Ray(cam.transform.position, cam.transform.forward);
            Vector3 endPoint = ray.origin + ray.direction * data.range;

            bool isTps = cameraController && cameraController.CurrentMode == CameraViewMode.ThirdPerson;
            Vector3 playerEyePos = playerMotor ? playerMotor.transform.position + Vector3.up * 1.55f : transform.position + Vector3.up * 1.55f;

            int rayMask = hitMask & ~Physics.IgnoreRaycastLayer;
            RaycastHit[] hits = Physics.RaycastAll(ray, data.range, rayMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            bool hitDamageable = false;

            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(transform))
                    continue;
                // In TPS the camera orbits behind the player; never stop bullets on geometry behind the player.
                if (isTps && Vector3.Dot(hit.point - playerEyePos, ray.direction) < 0f)
                    continue;

                endPoint = hit.point;
                IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    bool takesBulletDamage = CanHitscanDamage(damageable as Component);
                    hitDamageable = takesBulletDamage;
                    var soldier = hit.collider.GetComponentInParent<MobileTacticalFPS.Gameplay.EnemySoldierAI>();
                    var towerSentry = hit.collider.GetComponentInParent<MobileTacticalFPS.Gameplay.WatchtowerSentry>();
                    bool isHeadshot = (soldier && soldier.transform.InverseTransformPoint(hit.point).y >= soldier.HeadshotLocalY)
                        || (towerSentry && towerSentry.transform.InverseTransformPoint(hit.point).y >= towerSentry.HeadshotLocalY);
                    DamageInfo dmg = new DamageInfo
                    {
                        Amount    = data.damage,
                        HitPoint  = hit.point,
                        HitNormal = hit.normal,
                        Direction = ray.direction,
                        Source    = gameObject,
                        Type      = DamageType.Bullet,
                        Victim    = hit.collider.gameObject,
                        IsHeadshot = isHeadshot
                    };
                    bool wasDead = IsHealthDead(hit.collider.gameObject);
                    dmg.VictimWasDead = wasDead;
                    damageable.TakeDamage(dmg);
                    if (takesBulletDamage)
                    {
                        ImpactVfxSpawner.SpawnImpact(hit.point, hit.normal, (soldier || towerSentry) ? ImpactSurface.Flesh : ImpactSurface.Metal);
                        if (!wasDead)
                            TargetHitConfirmed?.Invoke(dmg);
                        TryShowKillConfirm(hit.collider.gameObject, wasDead, isHeadshot);
                    }
                    else
                    {
                        ImpactVfxSpawner.SpawnImpact(hit.point, hit.normal, ImpactSurface.Metal);
                        ProceduralCombatAudio.PlayMetalRicochet(hit.point);
                        if (Time.time >= _nextArmorHintAt)
                        {
                            _nextArmorHintAt = Time.time + 3.5f;
                            GetHud()?.ShowKillConfirm("ZIRHLI ARAÇ · MAYIN KULLAN");
                        }
                    }
                }
                else
                {
                    string colName = hit.collider.name;
                    bool isHard = colName.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0
                        || colName.IndexOf("Parapet", StringComparison.OrdinalIgnoreCase) >= 0
                        || colName.IndexOf("Shelter", StringComparison.OrdinalIgnoreCase) >= 0
                        || colName.IndexOf("Bunker", StringComparison.OrdinalIgnoreCase) >= 0
                        || colName.IndexOf("Barrier", StringComparison.OrdinalIgnoreCase) >= 0
                        || colName.IndexOf("Rock", StringComparison.OrdinalIgnoreCase) >= 0
                        || colName.IndexOf("Cover", StringComparison.OrdinalIgnoreCase) >= 0;
                    ImpactVfxSpawner.SpawnImpact(hit.point, hit.normal, isHard ? ImpactSurface.Concrete : ImpactSurface.Dirt);
                }
                break;
            }

            // ── Bullet Magnetism ──────────────────────────────────────────────────
            if (!hitDamageable && LookSensitivitySettings.AimAssistEnabled)
            {
                float sphereRadius = IsAiming ? 0.34f : 0.22f;
                float maxRange     = Mathf.Min(data.range, 100f);

                AimAssistProfile prof = data.aimAssistProfile;
                float magnetismAngle  = prof.magnetismAngle > 0f ? prof.magnetismAngle : AA_DEFAULT_MAGNETISM_ANGLE;
                if (magnetismAngle > 0f && prof.magnetismStrength > 0f)
                    magnetismAngle = Mathf.Min(magnetismAngle, 2.5f);

                if (prof.enabled && !prof.disableMagnetismForProjectiles)
                {
                    RaycastHit[] sphereHits = Physics.SphereCastAll(
                        ray, sphereRadius, maxRange, rayMask, QueryTriggerInteraction.Ignore);
                    Array.Sort(sphereHits, (a, b) => a.distance.CompareTo(b.distance));

                    foreach (RaycastHit sHit in sphereHits)
                    {
                        if (!sHit.collider || sHit.collider.transform.IsChildOf(transform))
                            continue;

                        IDamageable damageable = sHit.collider.GetComponentInParent<IDamageable>();
                        if (damageable == null)
                        {
                            // Solid world geometry in front of the candidate blocks the shot:
                            // magnetism must never curve bullets through walls or rocks.
                            break;
                        }

                        Component dmgComponent = damageable as Component;
                        if (dmgComponent != null && (dmgComponent.transform.IsChildOf(transform) || dmgComponent.gameObject == gameObject))
                            continue;

                        if (IsTargetDefeatedOrDead(dmgComponent != null ? dmgComponent : sHit.collider))
                            continue;
                        if (!CanHitscanDamage(dmgComponent))
                            continue;

                        // Angle check against the actual aim point (bounds centre), not the surface contact point.
                        Collider candCol = sHit.collider;
                        Vector3 aimPoint = candCol.bounds.center + Vector3.up * 0.05f;
                        float   angle    = Vector3.Angle(cam.transform.forward, (aimPoint - cam.transform.position).normalized);
                        if (angle > magnetismAngle)
                            continue;

                        endPoint = sHit.point;
                        DamageInfo dmg = new DamageInfo
                        {
                            Amount    = data.damage,
                            HitPoint  = sHit.point,
                            HitNormal = sHit.normal,
                            Direction = ray.direction,
                            Source    = gameObject,
                            Type      = DamageType.Bullet,
                            Victim    = sHit.collider.gameObject
                        };
                        bool wasDead = IsHealthDead(sHit.collider.gameObject);
                        dmg.VictimWasDead = wasDead;
                        damageable.TakeDamage(dmg);
                        TargetHitConfirmed?.Invoke(dmg);
                        TryShowKillConfirm(sHit.collider.gameObject, wasDead);
                        break;
                    }
                }
            }

            ShowTracer(muzzlePos, endPoint);
        }

        private void FireRocket(WeaponItem item, WeaponData data, Camera cam, Vector3 muzzlePos)
        {
            Vector3 aimOrigin = cam ? cam.transform.position : muzzlePos;
            Vector3 aimDir    = cam ? cam.transform.forward  : transform.forward;

            bool isTps = cameraController && cameraController.CurrentMode == CameraViewMode.ThirdPerson;
            Vector3 playerEyePos = playerMotor ? playerMotor.transform.position + Vector3.up * 1.55f : transform.position + Vector3.up * 1.55f;

            Vector3 targetPoint = aimOrigin + aimDir * data.range;
            int rayMask = hitMask & ~Physics.IgnoreRaycastLayer;
            RaycastHit[] hits = Physics.RaycastAll(aimOrigin, aimDir, data.range, rayMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            float eyeClearDist = data.range;
            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(transform))
                    continue;
                if (isTps && Vector3.Dot(hit.point - playerEyePos, aimDir) < 0f)
                    continue;
                targetPoint = hit.point;
                eyeClearDist = hit.distance;
                break;
            }

            Vector3 spawnPos  = cam && cameraController && cameraController.CurrentMode == CameraViewMode.FirstPerson
                ? muzzlePos
                : playerEyePos + aimDir * 0.65f;
            Vector3 launchDir = (targetPoint - spawnPos).sqrMagnitude > 1f
                ? (targetPoint - spawnPos).normalized
                : aimDir;

            // If the lowered muzzle clips a nearby parapet lip while the player's eye ray is clear,
            // shift the spawn up toward the eye sightline so rockets don't detonate in the player's face.
            if (eyeClearDist > 2.8f)
            {
                RaycastHit[] muzzleChecks = Physics.SphereCastAll(spawnPos, 0.18f, launchDir, 2.5f, rayMask, QueryTriggerInteraction.Ignore);
                bool muzzleClipped = false;
                for (int i = 0; i < muzzleChecks.Length; i++)
                {
                    Collider mc = muzzleChecks[i].collider;
                    if (!mc || mc.transform.IsChildOf(transform)) continue;
                    if (mc.GetComponentInParent<IDamageable>() != null) continue;
                    muzzleClipped = true;
                    break;
                }
                if (muzzleClipped)
                {
                    spawnPos = (isTps ? playerEyePos : aimOrigin) + aimDir * 0.55f;
                    launchDir = (targetPoint - spawnPos).sqrMagnitude > 1f
                        ? (targetPoint - spawnPos).normalized
                        : aimDir;
                }
            }

            GameObject rocketGo = CreateRocketVisualObject(spawnPos, Quaternion.LookRotation(launchDir, Vector3.up));
            RocketProjectile proj = rocketGo.AddComponent<RocketProjectile>();
            proj.HitConfirmed += HandleRocketHitConfirmed;
            proj.Launch(
                launchDir,
                data.projectileSpeed,
                data.projectileGravityDrop,
                data.explosionRadius,
                data.explosionDamage,
                data.explosionForce,
                data.explosionUpwardImpulse,
                transform,
                hitMask,
                rocketExplosionPrefab,
                AudioManager.Instance ? AudioManager.Instance.ExplosionClip : null,
                data.range);
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Melee
        // ══════════════════════════════════════════════════════════════════════════

        private void CancelMeleeSwing()
        {
            if (_meleeRoutine != null)
            {
                StopCoroutine(_meleeRoutine);
                _meleeRoutine = null;
            }

            _isMeleeSwinging = false;
            _meleePosOffset  = Vector3.zero;
            _meleeRotOffset  = Quaternion.identity;
        }

        private IEnumerator MeleeSwingRoutine(WeaponItem item, WeaponData data, Camera cam)
        {
            _isMeleeSwinging  = true;
            _meleeHitExecuted = false;

            float cooldown = Mathf.Max(0.1f, 1f / Mathf.Max(0.1f, data.fireRate));
            _nextFireTime  = Time.time + cooldown;

            const float totalDuration  = 0.42f;
            const float windupEnd      = 0.08f;
            const float strikeEnd      = 0.19f;
            const float hitTriggerTime = 0.12f;

            // Phase 1 windup targets.
            Vector3    windupPos = new Vector3(0.09f,  0.08f, -0.06f);
            Quaternion windupRot = Quaternion.Euler(-28f, 22f, -32f);

            // Phase 2 strike targets.
            Vector3    strikePos = new Vector3(-0.28f, -0.14f, 0.26f);
            Quaternion strikeRot = Quaternion.Euler(64f, -52f, 48f);

            float elapsed = 0f;

            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;

                if (elapsed <= windupEnd)
                {
                    // Phase 1: windup.
                    float t = Mathf.Clamp01(elapsed / windupEnd);
                    _meleePosOffset = Vector3.Lerp(Vector3.zero, windupPos, t);
                    _meleeRotOffset = Quaternion.Slerp(Quaternion.identity, windupRot, t);
                }
                else if (elapsed <= strikeEnd)
                {
                    // Phase 2: diagonal slash.
                    float t = Mathf.Clamp01((elapsed - windupEnd) / (strikeEnd - windupEnd));
                    // Use an aggressive ease-out so the slash feels whip-fast.
                    float tEased = 1f - Mathf.Pow(1f - t, 3f);
                    _meleePosOffset = Vector3.Lerp(windupPos, strikePos, tEased);
                    _meleeRotOffset = Quaternion.Slerp(windupRot, strikeRot, tEased);

                    // Execute hit once at t >= hitTriggerTime.
                    if (!_meleeHitExecuted && elapsed >= hitTriggerTime)
                    {
                        _meleeHitExecuted = true;
                        PerformMeleeHit(data, cam);
                    }
                }
                else
                {
                    // Phase 3: follow-through and recovery.
                    float t = Mathf.Clamp01((elapsed - strikeEnd) / (totalDuration - strikeEnd));
                    float tEased = 1f - Mathf.Pow(1f - t, 2f);
                    _meleePosOffset = Vector3.Lerp(strikePos, Vector3.zero, tEased);
                    _meleeRotOffset = Quaternion.Slerp(strikeRot, Quaternion.identity, tEased);
                }

                yield return null;
            }

            _meleePosOffset  = Vector3.zero;
            _meleeRotOffset  = Quaternion.identity;
            _isMeleeSwinging = false;
            _meleeRoutine    = null;
        }

        private void PerformMeleeHit(WeaponData data, Camera cam)
        {
            if (!cam)
                return;

            Vector3 origin    = cam.transform.position;
            Vector3 direction = cam.transform.forward;
            // Range and damage come from WeaponData_Crowbar (tuned in WeaponFeelTuner); fall back
            // to sensible defaults only when the asset is unset.
            float   radius    = 0.38f;
            float   range     = data.range > 0.1f ? data.range : 2.75f;
            float   dmgAmount = data.damage > 0.5f ? data.damage : 48f;

            int meleeMask = hitMask & ~Physics.IgnoreRaycastLayer;
            RaycastHit[] hits = Physics.SphereCastAll(
                origin, radius, direction, range, meleeMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            AudioManager audio = AudioManager.Instance;

            bool hitAnything = false;

            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider)
                    continue;
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.gameObject == gameObject)
                    continue;

                hitAnything = true;

                IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    // Armoured vehicles ignore melee damage (0x multiplier): show a solid clang
                    // and light shake, but no hitmarker / kill feedback since nothing was hurt.
                    Component dmgComp = damageable as Component;
                    bool armored = dmgComp != null && dmgComp.GetComponentInParent<FpsGame.Gameplay.ConvoyVehicle>() != null;
                    if (armored)
                    {
                        cameraController?.AddWeaponKickShake(0.03f, 0.1f);
                        if (audio && audio.PlayerHitClip)
                            audio.PlayAt(audio.PlayerHitClip, hit.point, 0.45f, 0.06f, 0.45f);
                        break;
                    }

                    DamageInfo dmg = new DamageInfo
                    {
                        Amount    = dmgAmount,
                        HitPoint  = hit.point,
                        HitNormal = hit.normal,
                        Direction = direction,
                        Source    = gameObject,
                        Type      = DamageType.Melee,
                        Victim    = hit.collider.gameObject
                    };
                    var soldier = hit.collider.GetComponentInParent<MobileTacticalFPS.Gameplay.EnemySoldierAI>();
                    bool wasUnalerted = soldier && !soldier.IsAlerted;
                    bool wasDead = IsHealthDead(hit.collider.gameObject);
                    dmg.VictimWasDead = wasDead;
                    damageable.TakeDamage(dmg);
                    if (!wasDead)
                        TargetHitConfirmed?.Invoke(dmg);
                    if (!wasDead && IsHealthDead(hit.collider.gameObject))
                    {
                        cameraController?.AddTrauma(0.32f);
                        GetHud()?.ShowKillConfirm(wasUnalerted ? "SESSİZ İMHA" : "YAKIN DÖVÜŞ İMHA");
                    }
                    else
                    {
                        cameraController?.AddWeaponKickShake(0.045f, 0.12f);
                    }
                    GetHud()?.PulseCrosshairSpread(18f);

                    if (audio && audio.PlayerHitClip)
                        audio.PlayAt(audio.PlayerHitClip, hit.point, 0.75f, 0.04f, 0.5f);
                }
                else
                {
                    // World prop / environment hit (no C4 plant sound as impact).
                    cameraController?.AddWeaponKickShake(0.025f, 0.08f);
                    GetHud()?.PulseCrosshairSpread(10f);

                    if (audio && audio.PlayerHitClip)
                        audio.PlayAt(audio.PlayerHitClip, hit.point, 0.55f, 0.1f, 0.55f);
                }

                break; // Only process the closest hit.
            }

            if (!hitAnything)
            {
                // Subtle camera micro-shake on whiff.
                cameraController?.AddWeaponKickShake(0.008f, 0.05f);
            }
        }

        // ══════════════════════════════════════════════════════════════════════════
        // HUD helpers
        // ══════════════════════════════════════════════════════════════════════════

        private PlayerHudController GetHud()
        {
            if (_hudSearched)
                return _hud;

            _hudSearched = true;
            _hud = FindAnyObjectByType<PlayerHudController>();
            return _hud;
        }

        private static bool IsHealthDead(GameObject go)
        {
            if (!go)
                return false;

            IMissionTarget target = go.GetComponentInParent<IMissionTarget>();
            if (target != null && target.IsDefeated)
                return true;

            HealthComponent hc = go.GetComponentInParent<HealthComponent>();
            return hc && hc.IsDead;
        }

        private void TryShowKillConfirm(GameObject hitGo, bool wasDead, bool isHeadshot = false)
        {
            if (wasDead || !hitGo)
                return;

            if (IsHealthDead(hitGo))
                GetHud()?.ShowKillConfirm(isHeadshot ? "KAFADAN VURUŞ" : "HEDEF İMHA");
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Rocket visual / helpers (unchanged from original)
        // ══════════════════════════════════════════════════════════════════════════

        private GameObject CreateRocketVisualObject(Vector3 pos, Quaternion rot)
        {
            GameObject root = new GameObject("RPG_RocketProjectile");
            root.transform.SetPositionAndRotation(pos, rot);

            if (!s_rocketBodyMat) s_rocketBodyMat = CreateRuntimeMaterial(new Color(0.34f, 0.36f, 0.23f), 0.22f);
            if (!s_rocketNoseMat) s_rocketNoseMat = CreateRuntimeMaterial(new Color(0.58f, 0.17f, 0.10f), 0.42f);
            if (!s_rocketFinMat)  s_rocketFinMat  = CreateRuntimeMaterial(new Color(0.19f, 0.21f, 0.15f), 0.15f);
            if (!s_rocketGlowMat) s_rocketGlowMat = CreateGlowMaterial(new Color(1f, 0.58f, 0.16f));
            Material bodyMat = s_rocketBodyMat;
            Material noseMat = s_rocketNoseMat;
            Material finMat  = s_rocketFinMat;
            Material glowMat = s_rocketGlowMat;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "RocketBody";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale    = new Vector3(0.075f, 0.22f, 0.075f);
            SetRendererMaterial(body, bodyMat);

            GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            nose.name = "Warhead";
            Destroy(nose.GetComponent<Collider>());
            nose.transform.SetParent(root.transform, false);
            nose.transform.localPosition = new Vector3(0f, 0f, 0.27f);
            nose.transform.localScale    = new Vector3(0.105f, 0.15f, 0.105f);
            SetRendererMaterial(nose, noseMat);

            GameObject finsRoot = new GameObject("Fins");
            finsRoot.transform.SetParent(root.transform, false);
            finsRoot.transform.localPosition = new Vector3(0f, 0f, -0.18f);
            for (int i = 0; i < 4; i++)
            {
                GameObject fin = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fin.name = "Fin_" + i;
                Destroy(fin.GetComponent<Collider>());
                fin.transform.SetParent(finsRoot.transform, false);
                fin.transform.localRotation = Quaternion.Euler(0f, 0f, 45f + i * 90f);
                fin.transform.localPosition = Quaternion.Euler(0f, 0f, 45f + i * 90f) * new Vector3(0f, 0.10f, 0f);
                fin.transform.localScale    = new Vector3(0.012f, 0.13f, 0.15f);
                SetRendererMaterial(fin, finMat);
            }

            GameObject exhaust = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            exhaust.name = "ExhaustGlow";
            Destroy(exhaust.GetComponent<Collider>());
            exhaust.transform.SetParent(root.transform, false);
            exhaust.transform.localPosition = new Vector3(0f, 0f, -0.31f);
            exhaust.transform.localScale    = new Vector3(0.09f, 0.09f, 0.20f);
            SetRendererMaterial(exhaust, glowMat);

            TrailRenderer trail = root.AddComponent<TrailRenderer>();
            trail.time              = 0.55f;
            trail.minVertexDistance = 0.06f;
            trail.startWidth        = 0.19f;
            trail.endWidth          = 0.02f;
            trail.numCapVertices    = 2;
            trail.alignment         = LineAlignment.View;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows    = false;
            if (!s_rocketTrailMat)
            {
                Shader trailShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (trailShader)
                    s_rocketTrailMat = new Material(trailShader);
            }
            if (s_rocketTrailMat)
                trail.sharedMaterial = s_rocketTrailMat;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.62f, 0.22f), 0f),
                    new GradientColorKey(new Color(0.55f, 0.52f, 0.48f), 0.45f),
                    new GradientColorKey(new Color(0.30f, 0.29f, 0.28f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.45f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                });
            trail.colorGradient = gradient;

            if (rocketTrailPrefab)
            {
                GameObject trailFx = Instantiate(rocketTrailPrefab, root.transform);
                trailFx.transform.localPosition = new Vector3(0f, 0f, -0.32f);
                trailFx.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            return root;
        }

        private static void SetRendererMaterial(GameObject go, Material material)
        {
            if (!go || !material)
                return;

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer)
                renderer.sharedMaterial = material;
        }

        private static Material CreateRuntimeMaterial(Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ??
                            Shader.Find("Universal Render Pipeline/Unlit") ??
                            Shader.Find("Standard");
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor"))  mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color"))      mat.SetColor("_Color",     color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic"))   mat.SetFloat("_Metallic",   0.35f);
            return mat;
        }

        private static Material CreateGlowMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ??
                            Shader.Find("Universal Render Pipeline/Lit") ??
                            Shader.Find("Standard");
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color"))     mat.SetColor("_Color",     color);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 3.5f);
            }
            return mat;
        }

        private void HandleRocketHitConfirmed(DamageInfo dmg)
        {
            if (!this)
                return;

            TargetHitConfirmed?.Invoke(dmg);

            // Kill confirm for rocket splash: check the victim that was actually hit, and only
            // when this damage is what killed it (not an already-dead/escaped target).
            if (dmg.Victim && !dmg.VictimWasDead && IsHealthDead(dmg.Victim))
                GetHud()?.ShowKillConfirm("HEDEF İMHA");
        }

        private void PlayFireSfx(WeaponData data, Vector3 pos)
        {
            AudioManager audio = AudioManager.Instance;
            if (!audio)
                return;

            AudioClip clip = data.archetype == WeaponArchetype.RocketLauncher
                ? audio.RpgLaunchClip
                : (data.category == WeaponCategory.Secondary ? audio.PistolShotClip : audio.RifleShotClip);

            if (clip)
                audio.PlayAt(clip, pos, 0.6f, 0.05f, 0.4f);
        }

        private Vector3 ResolveMuzzleOrigin(WeaponItem item, Camera cam)
        {
            if (cameraController && cameraController.CurrentMode == CameraViewMode.FirstPerson && item.MuzzlePoint)
                return item.MuzzlePoint.position;

            if (tpsMuzzleFallback)
                return tpsMuzzleFallback.position;

            return cam
                ? cam.transform.position + cam.transform.right * 0.18f - cam.transform.up * 0.12f + cam.transform.forward * 0.5f
                : transform.position;
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Procedural viewmodel
        // ══════════════════════════════════════════════════════════════════════════

        private void UpdateProceduralViewmodel(WeaponItem item, WeaponData data, float deltaTime)
        {
            if (weaponSwitcher && weaponSwitcher.IsSwitching)
                return;

            _adsBlend = Mathf.MoveTowards(_adsBlend, IsAiming ? 1f : 0f, data.adsSpeed * deltaTime);

            Vector2 look = _inputSource != null ? _inputSource.LookDelta : Vector2.zero;
            float swayScale = Mathf.Lerp(1f, 0.25f, _adsBlend);
            Vector3 sway = new Vector3(
                Mathf.Clamp(-look.x * swayAmount * swayScale, -maxSwayOffset, maxSwayOffset),
                Mathf.Clamp(-look.y * swayAmount * swayScale, -maxSwayOffset, maxSwayOffset),
                0f);

            Vector3 bob = Vector3.zero;
            if (playerMotor && playerMotor.IsGrounded && playerMotor.PlanarSpeed > 0.25f)
            {
                float freq = playerMotor.IsSprinting ? sprintBobFreq : walkBobFreq;
                _bobTimer += deltaTime * freq;
                float amp = bobAmplitude * Mathf.Lerp(1f, 0.2f, _adsBlend);
                bob = new Vector3(Mathf.Cos(_bobTimer) * amp, -Mathf.Abs(Mathf.Sin(_bobTimer)) * amp, 0f);
            }
            else
            {
                _bobTimer = 0f;
            }

            _smoothedSwayBob   = Vector3.Lerp(_smoothedSwayBob, sway + bob, 1f - Mathf.Exp(-proceduralSmooth * deltaTime));
            _recoilPosOffset   = Vector3.Lerp(_recoilPosOffset, Vector3.zero, 1f - Mathf.Exp(-14f * deltaTime));
            _recoilPitchOffset = Mathf.Lerp(_recoilPitchOffset, 0f, 1f - Mathf.Exp(-14f * deltaTime));
            _viewmodelRollKick = Mathf.Lerp(_viewmodelRollKick, 0f, 1f - Mathf.Exp(-12f * deltaTime));

            Vector3 basePos = Vector3.Lerp(item.EquipLocalPosition, data.adsPositionOffset, _adsBlend);

            // ── Procedural reload animation (3-stage dip/tilt/snap) ───────────────
            Vector3    reloadDrop = Vector3.zero;
            Quaternion reloadTilt = Quaternion.identity;
            if (IsReloading)
            {
                _reloadProgress = Mathf.Min(_reloadProgress + deltaTime / Mathf.Max(0.1f, data.reloadDuration), 1f);

                if (_reloadProgress < 0.3f)
                {
                    // Stage 1: smooth dip down.
                    float t = _reloadProgress / 0.3f;
                    reloadDrop = Vector3.Lerp(Vector3.zero, new Vector3(0f, -0.14f, -0.04f), t);
                    reloadTilt = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(22f, -15f, 12f), t);
                }
                else if (_reloadProgress < 0.65f)
                {
                    // Stage 2: tilted hold (magazine swap range).
                    reloadDrop = new Vector3(0f, -0.14f, -0.04f);
                    reloadTilt = Quaternion.Euler(22f, -15f, 12f);
                }
                else
                {
                    // Stage 3: snap back up.
                    float t = (_reloadProgress - 0.65f) / 0.35f;
                    reloadDrop = Vector3.Lerp(new Vector3(0f, -0.14f, -0.04f), Vector3.zero, t);
                    reloadTilt = Quaternion.Slerp(Quaternion.Euler(22f, -15f, 12f), Quaternion.identity, t);
                }
            }
            else
            {
                _reloadProgress = 0f;
            }

            // Tactical sprint cant (smoothly returns to center on ADS/fire/reload/melee)
            bool tacticalSprint = playerMotor && playerMotor.IsSprinting && !IsAiming && !IsReloading
                && !_isMeleeSwinging && Time.time > _nextFireTime + 0.14f;
            _sprintBlend = Mathf.MoveTowards(_sprintBlend, tacticalSprint ? 1f : 0f, deltaTime * 8f);
            Vector3 sprintOffset = Vector3.Lerp(Vector3.zero, new Vector3(-0.045f, -0.055f, -0.03f), _sprintBlend);
            Quaternion sprintRot = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(10f, -24f, 14f), _sprintBlend);

            // Organic subtle ADS breath sway (steadier while crouched)
            Vector3 breathOffset = Vector3.zero;
            if (_adsBlend > 0.05f)
            {
                float breathScale = (playerMotor && playerMotor.IsCrouching) ? 0.45f : 1.0f;
                breathOffset = new Vector3(
                    Mathf.Sin(Time.time * 1.35f) * 0.0014f,
                    Mathf.Sin(Time.time * 2.7f) * 0.0011f,
                    0f) * (_adsBlend * breathScale);
            }

            // Smooth equip draw-up dip
            _drawBlend = Mathf.MoveTowards(_drawBlend, 0f, deltaTime / 0.24f);
            float drawCurve = _drawBlend * _drawBlend;
            Vector3 drawOffset = new Vector3(0f, -0.09f * drawCurve, -0.04f * drawCurve);
            Quaternion drawRot = Quaternion.Euler(16f * drawCurve, 0f, 0f);

            // Apply melee offsets for crowbar swing.
            item.transform.localPosition = basePos + sprintOffset + drawOffset + _smoothedSwayBob + breathOffset + _recoilPosOffset + reloadDrop + _meleePosOffset;
            item.transform.localRotation = item.EquipLocalRotation
                * Quaternion.Euler(_recoilPitchOffset, 0f, _viewmodelRollKick)
                * sprintRot
                * drawRot
                * reloadTilt
                * _meleeRotOffset;
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Ammo management (unchanged)
        // ══════════════════════════════════════════════════════════════════════════

        private bool CanReload(WeaponData data)
        {
            if (!data || CurrentAmmo >= data.magazineSize)
                return false;

            if (data.infiniteReserve)
                return true;

            AmmoBucket bucket = GetOrCreateBucket(data.weaponId, data);
            return bucket.Reserve > 0;
        }

        private void StartReload(WeaponItem item)
        {
            if (_reloadRoutine != null || !item || !item.Data || !CanReload(item.Data))
                return;

            _reloadRoutine = StartCoroutine(ReloadRoutine(item));
        }

        private IEnumerator ReloadRoutine(WeaponItem item)
        {
            NotifyWeaponState(item);
            float duration = Mathf.Max(0.2f, item.Data.reloadDuration);
            ProceduralCombatAudio.PlayReloadClick(0);
            float half = duration * 0.5f;
            yield return new WaitForSeconds(half);
            if (!item || !item.Data) { _reloadRoutine = null; yield break; }
            ProceduralCombatAudio.PlayReloadClick(1);
            yield return new WaitForSeconds(duration - half);
            if (!item || !item.Data) { _reloadRoutine = null; yield break; }
            ProceduralCombatAudio.PlayReloadClick(2);

            WeaponData data   = item.Data;
            AmmoBucket bucket = GetOrCreateBucket(item.WeaponId, data);

            if (data.infiniteReserve)
            {
                bucket.InMag = data.magazineSize;
            }
            else
            {
                int needed   = Mathf.Max(0, data.magazineSize - bucket.InMag);
                int transfer = Mathf.Min(needed, bucket.Reserve);
                bucket.InMag   += transfer;
                bucket.Reserve -= transfer;
            }

            MagazineSize              = data.magazineSize;
            CurrentAmmo               = bucket.InMag;
            CurrentReserveAmmo        = bucket.Reserve;
            CurrentHasInfiniteReserve = data.infiniteReserve;

            if (data.archetype == WeaponArchetype.RocketLauncher)
                SetLoadedRocketMeshVisible(item, CurrentAmmo > 0);

            _reloadRoutine = null;
            NotifyWeaponState(item);
        }

        private void HandleWeaponSwitchStarted(WeaponItem from, WeaponItem to)
        {
            if (_reloadRoutine != null)
            {
                StopCoroutine(_reloadRoutine);
                _reloadRoutine = null;
            }
            CancelMeleeSwing();
            // Old weapon's fire-rate cooldown must not carry over to the new one.
            _nextFireTime = 0f;
            if (from != to && to != null)
                ProceduralCombatAudio.PlayWeaponSwitch();
        }

        private void HandleWeaponChanged(WeaponItem previous, WeaponItem current)
        {
            // Reset per-weapon viewmodel state so the new weapon never inherits the
            // previous one's ADS pose, recoil offsets or roll kick.
            IsAiming = false;
            _adsBlend = 0f;
            _recoilPosOffset = Vector3.zero;
            _recoilPitchOffset = 0f;
            _viewmodelRollKick = 0f;
            _drawBlend = current != null ? 1f : 0f;
            cameraController?.SetAdsActive(false);
            cameraController?.ClearSoftMagnetism();
            SyncAmmoForWeapon(current);
        }

        private static bool CanHitscanDamage(Component target)
        {
            if (!target) return true;
            var vehicle = target.GetComponentInParent<FpsGame.Gameplay.ConvoyVehicle>();
            return !vehicle || vehicle.BulletDamageMultiplier > 0f;
        }

        private void InitializeAllBuckets()
        {
            if (!weaponSwitcher)
                return;

            foreach (WeaponItem w in weaponSwitcher.Weapons)
            {
                if (w && w.Data)
                    GetOrCreateBucket(w.WeaponId, w.Data);
            }
        }

        private AmmoBucket GetOrCreateBucket(string weaponId, WeaponData data)
        {
            if (!_ammoByWeaponId.TryGetValue(weaponId, out AmmoBucket bucket))
            {
                bucket = new AmmoBucket
                {
                    InMag   = data.magazineSize,
                    Reserve = data.infiniteReserve ? data.startingReserveAmmo : Mathf.Max(0, data.startingReserveAmmo)
                };
                _ammoByWeaponId[weaponId] = bucket;
            }
            return bucket;
        }

        private void SyncAmmoForWeapon(WeaponItem item)
        {
            if (!item || !item.Data)
            {
                MagazineSize              = 0;
                CurrentAmmo               = 0;
                CurrentReserveAmmo        = 0;
                CurrentHasInfiniteReserve = true;
                NotifyWeaponState(item);
                return;
            }

            WeaponData data   = item.Data;
            AmmoBucket bucket = GetOrCreateBucket(item.WeaponId, data);

            MagazineSize              = data.magazineSize;
            CurrentAmmo               = bucket.InMag;
            CurrentReserveAmmo        = bucket.Reserve;
            CurrentHasInfiniteReserve = data.infiniteReserve;

            if (data.archetype == WeaponArchetype.RocketLauncher)
                SetLoadedRocketMeshVisible(item, CurrentAmmo > 0);

            NotifyWeaponState(item);
        }

        private static void SetLoadedRocketMeshVisible(WeaponItem item, bool visible)
        {
            if (!item) return;
            foreach (Transform t in item.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, "Rocket", StringComparison.OrdinalIgnoreCase))
                    t.gameObject.SetActive(visible);
            }
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Tracer
        // ══════════════════════════════════════════════════════════════════════════

        private void CreateTracerLine()
        {
            GameObject go = new GameObject("BulletTracer");
            go.transform.SetParent(transform, false);
            _tracerLine = go.AddComponent<LineRenderer>();
            _tracerLine.positionCount     = 2;
            _tracerLine.startWidth        = tracerWidth;
            _tracerLine.endWidth          = tracerWidth * 0.4f;
            _tracerLine.useWorldSpace     = true;
            _tracerLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _tracerLine.receiveShadows    = false;
            _tracerLine.enabled           = false;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader)
            {
                _tracerMaterial = new Material(shader);
                if (_tracerMaterial.HasProperty("_Surface"))
                {
                    _tracerMaterial.SetFloat("_Surface", 1f);
                    _tracerMaterial.SetFloat("_Blend", 0f);
                    _tracerMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    _tracerMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    _tracerMaterial.SetFloat("_ZWrite", 0f);
                    _tracerMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _tracerMaterial.SetOverrideTag("RenderType", "Transparent");
                    _tracerMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                if (_tracerMaterial.HasProperty("_BaseColor")) _tracerMaterial.SetColor("_BaseColor", tracerColor);
                if (_tracerMaterial.HasProperty("_Color"))     _tracerMaterial.SetColor("_Color",     tracerColor);
                _tracerLine.sharedMaterial = _tracerMaterial;
            }
        }

        private void ShowTracer(Vector3 start, Vector3 end)
        {
            if (!_tracerLine) return;
            if (_tracerRoutine != null) StopCoroutine(_tracerRoutine);
            _tracerRoutine = StartCoroutine(TracerRoutine(start, end));
        }

        private IEnumerator TracerRoutine(Vector3 start, Vector3 end)
        {
            _tracerLine.SetPosition(0, start);
            _tracerLine.SetPosition(1, end);
            _tracerLine.enabled = true;
            yield return new WaitForSeconds(tracerDuration);
            if (_tracerLine)
                _tracerLine.enabled = false;
            _tracerRoutine      = null;
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Misc private helpers
        // ══════════════════════════════════════════════════════════════════════════

        private void ResolveInputSource()
        {
            if (inputSourceBehaviour is IPlayerInputSource assigned)
                _inputSource = assigned;
            else
                _inputSource = GetComponent<IPlayerInputSource>();
        }

        private void NotifyWeaponState(WeaponItem item)
        {
            WeaponStateChanged?.Invoke(item, CurrentAmmo, MagazineSize, IsReloading);
        }

        private void SpawnShellCasing(WeaponItem item)
        {
            if (!item) return;
            if (!_shellCasingPs)
            {
                GameObject go = new GameObject("ShellCasingFX");
                _shellCasingPs = go.AddComponent<ParticleSystem>();
                var main = _shellCasingPs.main;
                main.playOnAwake = false;
                main.loop = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 16;
                main.startLifetime = 0.55f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 2.6f);
                main.startSize = 0.024f;
                main.gravityModifier = 1.6f;
                main.startColor = new Color(0.86f, 0.70f, 0.30f, 1f);
                var emission = _shellCasingPs.emission;
                emission.enabled = false;
                var shape = _shellCasingPs.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 18f;
                shape.radius = 0.01f;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (sh)
                {
                    _shellMat = new Material(sh) { name = "Proc_ShellCasing" };
                    if (_shellMat.HasProperty("_BaseColor")) _shellMat.SetColor("_BaseColor", new Color(0.88f, 0.72f, 0.32f, 1f));
                    if (_shellMat.HasProperty("_Color")) _shellMat.SetColor("_Color", new Color(0.88f, 0.72f, 0.32f, 1f));
                    r.sharedMaterial = _shellMat;
                }
            }
            Vector3 ejectPos = item.transform.TransformPoint(new Vector3(0.06f, 0.03f, 0.12f));
            Vector3 ejectDir = (item.transform.right * 0.8f + item.transform.up * 0.65f - item.transform.forward * 0.25f).normalized;
            _shellCasingPs.transform.SetPositionAndRotation(ejectPos, Quaternion.LookRotation(ejectDir));
            _shellCasingPs.Emit(1);

            if ((++_shotCountForPing % 2) == 0 && isActiveAndEnabled)
                StartCoroutine(DelayedShellPing(transform.position + transform.right * 0.55f));
        }

        private IEnumerator DelayedShellPing(Vector3 pos)
        {
            yield return new WaitForSeconds(0.32f);
            ProceduralCombatAudio.PlayShellPing(pos);
        }

        private void SpawnMuzzleSmoke(Vector3 muzzlePos)
        {
            if (!_muzzleSmokePs)
            {
                GameObject go = new GameObject("MuzzleSmokeFX");
                _muzzleSmokePs = go.AddComponent<ParticleSystem>();
                var main = _muzzleSmokePs.main;
                main.playOnAwake = false;
                main.loop = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 20;
                main.startLifetime = 0.45f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.16f);
                main.gravityModifier = -0.12f;
                main.startColor = new Color(0.76f, 0.78f, 0.82f, 0.26f);
                var emission = _muzzleSmokePs.emission;
                emission.enabled = false;
                var shape = _muzzleSmokePs.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.04f;
                var colOverLife = _muzzleSmokePs.colorOverLifetime;
                colOverLife.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(new Color(0.85f, 0.85f, 0.88f), 0f), new GradientColorKey(new Color(0.62f, 0.65f, 0.70f), 1f) },
                    new[] { new GradientAlphaKey(0.30f, 0f), new GradientAlphaKey(0f, 1f) });
                colOverLife.color = g;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh)
                {
                    _smokeMat = new Material(sh) { name = "Proc_MuzzleSmoke" };
                    r.sharedMaterial = _smokeMat;
                }
            }
            _muzzleSmokePs.transform.position = muzzlePos;
            _muzzleSmokePs.Emit(1);
        }

        private void OnDestroy()
        {
            if (_tracerMaterial) Destroy(_tracerMaterial);
            if (_muzzleLight) { Destroy(_muzzleLight.gameObject); _muzzleLight = null; }
            if (_shellCasingPs) { Destroy(_shellCasingPs.gameObject); _shellCasingPs = null; }
            if (_muzzleSmokePs) { Destroy(_muzzleSmokePs.gameObject); _muzzleSmokePs = null; }
            if (_shellMat) Destroy(_shellMat);
            if (_smokeMat) Destroy(_smokeMat);
        }
    }
}
