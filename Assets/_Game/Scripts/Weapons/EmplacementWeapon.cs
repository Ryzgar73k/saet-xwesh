using System;
using System.Collections;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.VFX;
using UnityEngine;

namespace MobileTacticalFPS.Weapons
{
    /// <summary>
    /// Mounted heavy AA machine gun emplacement (e.g. Level 5 Bixi / M2 .50 cal AA position).
    /// Supports Mount/Dismount via Interact (PC E / Touch MEVZİ-ÇIK), optional autoMountOnStart,
    /// yaw/pitch limits, rapid tracer hitscan fire, heat/overheat cooldown, muzzle VFX, and SFX.
    /// </summary>
    [DisallowMultipleComponent]
    public class EmplacementWeapon : MonoBehaviour
    {
        [Header("Mount & Gun Pivots")]
        [SerializeField] private Transform yawPivot;
        [SerializeField] private Transform pitchPivot;
        [SerializeField] private Transform cameraSightPoint;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private Transform dismountPoint;

        [Header("Mount Rules")]
        [SerializeField] private bool autoMountOnStart = false;
        [SerializeField, Min(1f)] private float interactRadius = 3.6f;
        [SerializeField, Range(40f, 90f)] private float mountFov = 58f;
        [SerializeField, Range(30f, 75f)] private float adsFov = 42f;

        [Header("Angle Limits (Relative To Base Forward)")]
        [SerializeField, Range(10f, 180f)] private float minYaw = -75f;
        [SerializeField, Range(10f, 180f)] private float maxYaw = 75f;
        [SerializeField, Range(-45f, 15f)] private float minPitch = -10f;
        [SerializeField, Range(10f, 85f)] private float maxPitch = 65f;
        [SerializeField, Min(0.1f)] private float lookSensitivity = 1f;

        [Header("Heavy Machine Gun Ballistics")]
        [SerializeField] private string weaponDisplayName = "BIXI UÇAKSAVAR (M2 .50)";
        [SerializeField, Min(1f)] private float fireRate = 11f;
        [SerializeField, Min(1f)] private float damagePerShot = 34f;
        [SerializeField, Min(20f)] private float maxRange = 650f;
        [SerializeField, Min(0f)] private float bulletSpreadDegrees = 0.7f;
        [SerializeField, Min(0f)] private float recoilPitchKick = 0.28f;
        [SerializeField, Min(0f)] private float recoilYawKick = 0.14f;
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Overheat / Belt")]
        [SerializeField] private float heatPerShot = 0.042f;
        [SerializeField] private float coolRatePerSecond = 0.24f;
        [SerializeField] private float overheatedCoolRate = 0.32f;
        [SerializeField, Range(0f, 0.8f)] private float overheatResumeThreshold = 0.25f;

        [Header("VFX & Tracer")]
        [SerializeField] private GameObject muzzleFlashPrefab;
        [SerializeField, Min(0.01f)] private float tracerDuration = 0.075f;
        [SerializeField, Min(0.01f)] private float tracerWidth = 0.055f;
        [SerializeField] private Color tracerColor = new Color(1f, 0.72f, 0.18f, 0.98f);

        private CombinedPlayerInputSource _combinedInput;
        private IPlayerInputSource _inputSource;
        private PlayerMotor _playerMotor;
        private CameraModeController _cameraController;
        private WeaponController _playerWeaponController;
        private MinePlantingController _mineController;

        private LineRenderer _tracerLine;
        private Material _tracerMaterial;
        private Coroutine _tracerRoutine;
        private Light _muzzleLight;
        private float _muzzleLightTimer;

        private float _yaw;
        private float _pitch = 18f;
        private float _nextFireTime;
        private float _heat;
        private bool _isOverheated;
        private bool _playerInRange;
        private int _shotsFired;
        private bool _wasPlayerLockedBeforeMount;

        public static EmplacementWeapon ActiveMounted { get; private set; }

        public bool IsMounted { get; private set; }
        public bool IsFireExternallyLocked { get; private set; }
        public bool IsPlayerInRange => _playerInRange;
        public bool IsOverheated => _isOverheated;
        public float HeatNormalized => Mathf.Clamp01(_heat);
        public float CurrentYaw => _yaw;
        public float CurrentPitch => _pitch;
        public float MinYaw => minYaw;
        public float MaxYaw => maxYaw;
        public float MinPitch => minPitch;
        public float MaxPitch => maxPitch;
        public string WeaponDisplayName => weaponDisplayName;
        public int ShotsFired => _shotsFired;

        public event Action<bool> MountStateChanged;
        public event Action<float, bool> HeatChanged;
        public event Action<DamageInfo> TargetHitConfirmed;

        private void Awake()
        {
            if (!yawPivot) yawPivot = transform;
            if (!pitchPivot) pitchPivot = yawPivot;
            if (!muzzlePoint) muzzlePoint = pitchPivot;
            if (!cameraSightPoint) cameraSightPoint = pitchPivot;

            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            ApplyTurretRotation();
            CreateTracerLine();
        }

        private void Start()
        {
            ResolvePlayerReferences();

            if (autoMountOnStart)
                Mount();
            else
                RefreshInteractPrompt();
        }

        private void OnDisable()
        {
            if (IsMounted)
                Dismount();
            if (_muzzleLight) _muzzleLight.enabled = false;
            _muzzleLightTimer = 0f;
        }

        private void OnDestroy()
        {
            if (ActiveMounted == this)
                ActiveMounted = null;

            if (_tracerMaterial)
                Destroy(_tracerMaterial);
            if (_muzzleLight)
                Destroy(_muzzleLight.gameObject);
        }

        private void TriggerMuzzleLight(Vector3 worldPos)
        {
            if (!_muzzleLight)
            {
                GameObject go = new GameObject("EmplacementMuzzleLight");
                _muzzleLight = go.AddComponent<Light>();
                _muzzleLight.type = LightType.Point;
                _muzzleLight.range = 10f;
                _muzzleLight.color = new Color(1f, 0.70f, 0.28f);
                _muzzleLight.shadows = LightShadows.None;
                _muzzleLight.renderMode = LightRenderMode.Auto;
            }
            _muzzleLight.transform.position = worldPos;
            _muzzleLight.intensity = 8.5f;
            _muzzleLight.enabled = true;
            _muzzleLightTimer = 0.055f;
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
                    _muzzleLight.intensity = 8.5f * (_muzzleLightTimer / 0.055f);
                }
            }

            if (Time.timeScale <= 0f)
                return;

            ResolvePlayerReferences();
            UpdateCooling(Time.deltaTime);

            if (!IsMounted && _playerMotor)
            {
                float dist = Vector3.Distance(_playerMotor.transform.position, transform.position);
                bool nowInRange = dist <= interactRadius;
                if (nowInRange != _playerInRange)
                {
                    _playerInRange = nowInRange;
                    RefreshInteractPrompt();
                }
            }

            if (_inputSource != null && _inputSource.InteractPressed)
            {
                if (IsMounted)
                    Dismount();
                else if (_playerInRange)
                    Mount();
            }

            if (!IsMounted)
                return;

            HandleMountedAimAndFire();
        }

        public bool Mount()
        {
            if (IsMounted)
                return true;

            ResolvePlayerReferences();
            if (!_playerMotor || !_cameraController)
                return false;

            if (ActiveMounted && ActiveMounted != this)
                ActiveMounted.Dismount();

            IsMounted = true;
            ActiveMounted = this;
            _playerInRange = true;

            _playerMotor.SetMovementLocked(true);
            _wasPlayerLockedBeforeMount = _playerWeaponController && _playerWeaponController.IsExternallyLocked;
            if (_playerWeaponController)
                _playerWeaponController.SetExternalLock(true);

            var seq = FindAnyObjectByType<MobileTacticalFPS.Mission.MissionSequenceController>();
            var pres = FindAnyObjectByType<MobileTacticalFPS.Mission.MissionPresentationController>();
            if ((seq && seq.IsObserveOrBriefingActive) || (pres && (pres.IsCameraFocusActive || pres.IsBriefingHeld)))
                SetExternalFireLock(true);

            if (_combinedInput)
                _combinedInput.SetEmplacementControlsHudState(true);

            _cameraController.SetExternalMount(cameraSightPoint, mountFov);
            RefreshInteractPrompt();
            MountStateChanged?.Invoke(true);
            HeatChanged?.Invoke(_heat, _isOverheated);
            return true;
        }

        public void Dismount()
        {
            if (!IsMounted)
                return;

            IsMounted = false;
            if (ActiveMounted == this)
                ActiveMounted = null;

            if (_cameraController)
            {
                _cameraController.SetExternalMount(null);
                _cameraController.SetRotation(transform.eulerAngles.y + _yaw, -_pitch * 0.5f);
            }

            bool shouldKeepLocked = false;
            if (_playerMotor)
            {
                HealthComponent playerHealth = _playerMotor.GetComponent<HealthComponent>();
                if (playerHealth && playerHealth.IsDead)
                    shouldKeepLocked = true;
            }
            if (!shouldKeepLocked)
            {
                var mgr = FindAnyObjectByType<MobileTacticalFPS.Mission.MissionManager>();
                var seq = FindAnyObjectByType<MobileTacticalFPS.Mission.MissionSequenceController>();
                var pres = FindAnyObjectByType<MobileTacticalFPS.Mission.MissionPresentationController>();
                if (mgr && mgr.State != MobileTacticalFPS.Mission.MissionState.InProgress)
                    shouldKeepLocked = true;
                else if ((seq && seq.IsObserveOrBriefingActive) || (pres && (pres.IsCameraFocusActive || pres.IsBriefingHeld)))
                    shouldKeepLocked = true;
                else if (!mgr && !seq && !pres)
                    shouldKeepLocked = _wasPlayerLockedBeforeMount;
            }

            if (_playerMotor)
            {
                if (dismountPoint)
                {
                    CharacterController cc = _playerMotor.GetComponent<CharacterController>();
                    if (cc) cc.enabled = false;
                    _playerMotor.transform.position = dismountPoint.position;
                    if (cc) cc.enabled = true;
                }
                if (!shouldKeepLocked)
                    _playerMotor.SetMovementLocked(false);
            }

            if (_playerWeaponController && !shouldKeepLocked)
                _playerWeaponController.SetExternalLock(false);
            _wasPlayerLockedBeforeMount = false;

            if (_combinedInput)
                _combinedInput.SetEmplacementControlsHudState(false);

            if (_mineController)
                _mineController.SyncTouchDetonateButton();

            RefreshInteractPrompt();
            MountStateChanged?.Invoke(false);
        }

        public void SetRotationLimitsTestOrConfig(float newMinYaw, float newMaxYaw, float newMinPitch, float newMaxPitch)
        {
            minYaw = newMinYaw;
            maxYaw = newMaxYaw;
            minPitch = newMinPitch;
            maxPitch = newMaxPitch;
            SetTurretAngles(_yaw, _pitch);
        }

        public void SetTurretAngles(float yawDegrees, float pitchDegrees)
        {
            _yaw = Mathf.Clamp(yawDegrees, minYaw, maxYaw);
            _pitch = Mathf.Clamp(pitchDegrees, minPitch, maxPitch);
            ApplyTurretRotation();
        }

        public void SetExternalFireLock(bool locked)
        {
            IsFireExternallyLocked = locked;
        }

        public bool TryFireOncePublic()
        {
            if (!IsMounted || IsFireExternallyLocked || _isOverheated || Time.time < _nextFireTime)
                return false;

            FireSingleShot();
            return true;
        }

        private void HandleMountedAimAndFire()
        {
            if (_inputSource == null)
                return;

            Vector2 look = _inputSource.LookDelta * lookSensitivity;
            if (look.sqrMagnitude > 0.00001f)
            {
                _yaw = Mathf.Clamp(_yaw + look.x, minYaw, maxYaw);
                // LookDelta.y > 0 looks UP -> increase elevation pitch
                _pitch = Mathf.Clamp(_pitch + look.y, minPitch, maxPitch);
                ApplyTurretRotation();
            }

            if (_cameraController)
                _cameraController.SetFovOverride(_inputSource.AimHeld ? adsFov : mountFov);

            if (_inputSource.FireHeld && !IsFireExternallyLocked && !_isOverheated && Time.time >= _nextFireTime)
                FireSingleShot();
        }

        private void ApplyTurretRotation()
        {
            if (yawPivot && yawPivot == pitchPivot)
            {
                yawPivot.localRotation = Quaternion.Euler(-_pitch, _yaw, 0f);
            }
            else
            {
                if (yawPivot)
                    yawPivot.localRotation = Quaternion.Euler(0f, _yaw, 0f);
                if (pitchPivot)
                    pitchPivot.localRotation = Quaternion.Euler(-_pitch, 0f, 0f);
            }

            if (IsMounted && cameraSightPoint && _cameraController && _cameraController.ActiveCamera)
            {
                _cameraController.ActiveCamera.transform.SetPositionAndRotation(
                    cameraSightPoint.position,
                    cameraSightPoint.rotation);
            }
        }

        private void FireSingleShot()
        {
            _nextFireTime = Time.time + (1f / Mathf.Max(1f, fireRate));
            _shotsFired++;

            _heat = Mathf.Clamp01(_heat + heatPerShot);
            if (_heat >= 0.999f)
                _isOverheated = true;
            HeatChanged?.Invoke(_heat, _isOverheated);

            if (_cameraController)
            {
                _cameraController.AddExplosionShake(0.055f, 0.07f);
                _cameraController.TriggerFireFovKick(0.45f);
            }

            // Slight recoil kick clamped smoothly.
            _pitch = Mathf.Clamp(_pitch + recoilPitchKick, minPitch, maxPitch);
            _yaw = Mathf.Clamp(_yaw + UnityEngine.Random.Range(-recoilYawKick, recoilYawKick), minYaw, maxYaw);
            ApplyTurretRotation();

            Vector3 origin = muzzlePoint ? muzzlePoint.position : cameraSightPoint.position;
            Vector3 aimOrigin = _cameraController && _cameraController.ActiveCamera
                ? _cameraController.ActiveCamera.transform.position
                : origin;
            Vector3 aimDir = _cameraController && _cameraController.ActiveCamera
                ? _cameraController.ActiveCamera.transform.forward
                : (muzzlePoint ? muzzlePoint.forward : transform.forward);

            if (bulletSpreadDegrees > 0.01f)
            {
                float sx = UnityEngine.Random.Range(-bulletSpreadDegrees, bulletSpreadDegrees);
                float sy = UnityEngine.Random.Range(-bulletSpreadDegrees, bulletSpreadDegrees);
                aimDir = (Quaternion.Euler(sx, sy, 0f) * aimDir).normalized;
            }

            int rayMask = hitMask & ~Physics.IgnoreRaycastLayer;
            Vector3 tracerEnd = aimOrigin + aimDir * maxRange;
            RaycastHit[] hits = Physics.RaycastAll(aimOrigin, aimDir, maxRange, rayMask, QueryTriggerInteraction.Ignore);
            if (hits.Length > 0)
            {
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                bool foundHit = false;
                RaycastHit hit = default;
                for (int i = 0; i < hits.Length; i++)
                {
                    if (!hits[i].collider)
                        continue;
                    // Ensure player's and turret's own colliders are never hit while firing from the mount.
                    if (_playerMotor && hits[i].collider.transform.IsChildOf(_playerMotor.transform))
                        continue;
                    if (hits[i].collider.transform.IsChildOf(transform))
                        continue;
                    hit = hits[i];
                    foundHit = true;
                    break;
                }

                if (foundHit)
                {
                    tracerEnd = hit.point;
                    IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
                    if (damageable != null)
                    {
                        DamageInfo info = new DamageInfo
                        {
                            Amount = damagePerShot,
                            HitPoint = hit.point,
                            HitNormal = hit.normal,
                            Direction = aimDir,
                            Source = gameObject,
                            Type = DamageType.Bullet
                        };
                        damageable.TakeDamage(info);
                        TargetHitConfirmed?.Invoke(info);
                        ImpactVfxSpawner.SpawnImpact(hit.point, hit.normal, ImpactSurface.Metal);
                        ProceduralCombatAudio.PlayHitmarker(false, false);
                    }
                    else
                    {
                        ImpactVfxSpawner.SpawnImpact(hit.point, hit.normal, ImpactSurface.Dirt);
                    }
                }
            }

            if (muzzleFlashPrefab && muzzlePoint)
                Instantiate(muzzleFlashPrefab, origin, muzzlePoint.rotation);
            TriggerMuzzleLight(origin);

            AudioClip shotClip = AudioManager.Instance && AudioManager.Instance.HmgShotClip
                ? AudioManager.Instance.HmgShotClip
                : (AudioManager.Instance ? AudioManager.Instance.RifleShotClip : null);
            if (AudioManager.Instance && shotClip)
                AudioManager.Instance.PlayAt(shotClip, origin, 0.63f, 0.05f, 0.7f);

            ShowTracer(origin, tracerEnd);
        }

        private void UpdateCooling(float dt)
        {
            if (_heat <= 0f)
                return;

            float rate = _isOverheated ? overheatedCoolRate : coolRatePerSecond;
            float prev = _heat;
            _heat = Mathf.Max(0f, _heat - rate * dt);

            if (_isOverheated && _heat <= overheatResumeThreshold)
                _isOverheated = false;

            if (!Mathf.Approximately(prev, _heat))
                HeatChanged?.Invoke(_heat, _isOverheated);
        }

        private float _nextReferenceRetry;

        private void ResolvePlayerReferences()
        {
            bool allResolved = _playerMotor && _cameraController && _playerWeaponController &&
                               _mineController && _combinedInput && _inputSource != null;
            if (allResolved)
                return;

            // When a reference is still missing (e.g. spawned later) retry twice per second
            // instead of scanning the scene with FindAnyObjectByType on every single frame.
            if (Time.unscaledTime < _nextReferenceRetry)
                return;
            _nextReferenceRetry = Time.unscaledTime + 0.5f;

            if (!_playerMotor) _playerMotor = FindAnyObjectByType<PlayerMotor>();
            if (!_cameraController) _cameraController = FindAnyObjectByType<CameraModeController>();
            if (!_playerWeaponController) _playerWeaponController = FindAnyObjectByType<WeaponController>();
            if (!_mineController) _mineController = FindAnyObjectByType<MinePlantingController>();
            if (!_combinedInput) _combinedInput = FindAnyObjectByType<CombinedPlayerInputSource>();

            if (_inputSource == null && _combinedInput)
                _inputSource = _combinedInput;
            else if (_inputSource == null && _playerMotor)
                _inputSource = _playerMotor.GetComponent<IPlayerInputSource>();
        }

        private bool TouchHudActive()
        {
            if (_combinedInput)
                return _combinedInput.IsTouchHudActive;
            return Application.isMobilePlatform;
        }

        private void RefreshInteractPrompt()
        {
            if (!_combinedInput)
                return;

            // Touch players have no E key: the on-screen button label must not show "[E]".
            bool touch = TouchHudActive();
            if (IsMounted)
                _combinedInput.SetInteractButtonVisible(true, touch ? "\u0130N" : "\u0130N [E]");
            else if (_playerInRange)
                _combinedInput.SetInteractButtonVisible(true, touch ? "MEVZ\u0130" : "MEVZ\u0130 [E]");
            else
                _combinedInput.SetInteractButtonVisible(false, "MEVZ\u0130");
        }


        private void CreateTracerLine()
        {
            GameObject tracerGo = new GameObject("EmplacementTracerLine");
            tracerGo.transform.SetParent(transform, false);
            _tracerLine = tracerGo.AddComponent<LineRenderer>();
            _tracerLine.enabled = false;
            _tracerLine.positionCount = 2;
            _tracerLine.startWidth = tracerWidth;
            _tracerLine.endWidth = tracerWidth * 0.4f;
            _tracerLine.useWorldSpace = true;
            _tracerLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _tracerLine.receiveShadows = false;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!unlitShader)
                unlitShader = Shader.Find("Sprites/Default");

            if (unlitShader)
            {
                _tracerMaterial = new Material(unlitShader);
                _tracerMaterial.color = tracerColor;
                _tracerLine.sharedMaterial = _tracerMaterial;
            }
            _tracerLine.startColor = tracerColor;
            _tracerLine.endColor = new Color(tracerColor.r, tracerColor.g, tracerColor.b, 0.1f);
        }

        private void ShowTracer(Vector3 start, Vector3 end)
        {
            if (!_tracerLine)
                return;

            _tracerLine.SetPosition(0, start);
            _tracerLine.SetPosition(1, end);
            _tracerLine.enabled = true;

            if (_tracerRoutine != null)
                StopCoroutine(_tracerRoutine);
            _tracerRoutine = StartCoroutine(HideTracerAfterDelay());
        }

        private IEnumerator HideTracerAfterDelay()
        {
            yield return new WaitForSeconds(tracerDuration);
            if (_tracerLine)
                _tracerLine.enabled = false;
            _tracerRoutine = null;
        }
    }
}
