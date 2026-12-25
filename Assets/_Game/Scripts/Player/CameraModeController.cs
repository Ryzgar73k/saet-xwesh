using System;
using MobileTacticalFPS.Input;
using UnityEngine;

namespace MobileTacticalFPS.Player
{
    /// <summary>
    /// Cinemachine-free hybrid FPS / TPS camera controller.
    /// Manages yaw/pitch look, procedural recoil kick & recovery, explosion shake,
    /// eye-height crouch smoothing, FOV ADS transitions, and TPS SphereCast wall collision.
    /// </summary>
    [DisallowMultipleComponent]
    public class CameraModeController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MonoBehaviour inputSourceBehaviour;
        [SerializeField] private PlayerMotor playerMotor;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Camera activeCamera;
        [SerializeField] private Transform weaponHolder;
        [SerializeField] private GameObject tpsBodyVisual;

        [Header("Policy")]
        [SerializeField] private LevelCameraPolicy cameraPolicy = LevelCameraPolicy.Toggleable;
        [SerializeField] private CameraViewMode startingMode = CameraViewMode.FirstPerson;

        [Header("Pitch & Eye Height")]
        [SerializeField, Range(-89f, 0f)] private float minPitch = -80f;
        [SerializeField, Range(0f, 89f)] private float maxPitch = 80f;
        [SerializeField, Min(0.5f)] private float standingEyeHeight = 1.6f;
        [SerializeField, Min(0.3f)] private float crouchEyeHeight = 0.98f;
        [SerializeField, Min(1f)] private float eyeHeightLerpSpeed = 12f;

        [Header("FOV")]
        [SerializeField, Range(40f, 110f)] private float defaultFov = 70f;
        [SerializeField, Range(0f, 20f)] private float sprintFovBoost = 6f;
        [SerializeField, Min(1f)] private float fovLerpSpeed = 12f;

        [Header("Third-Person Orbit")]
        [SerializeField] private Vector3 tpsShoulderOffset = new Vector3(0.55f, 0.22f, -3.4f);
        [SerializeField, Min(0.1f)] private float tpsSphereCastRadius = 0.22f;
        [SerializeField, Min(0.3f)] private float tpsMinDistance = 0.6f;
        [SerializeField, Min(1f)] private float tpsCollisionSmooth = 22f;
        [SerializeField] private LayerMask tpsCollisionMask = ~0;

        [Header("Recoil & Explosion Shake")]
        [SerializeField, Min(1f)] private float recoilSnappiness = 18f;
        [SerializeField, Min(1f)] private float recoilReturnSpeed = 10f;

        [Header("Trauma Shake")]
        [SerializeField, Min(0.1f)] private float traumaDecay = 1.65f;
        [SerializeField] private Vector3 maxTraumaOffset = new Vector3(0.085f, 0.07f, 0.03f);
        [SerializeField, Min(0f)] private float maxTraumaRollDegrees = 3.2f;
        [SerializeField, Min(0f)] private float maxTraumaPitchDegrees = 1.6f;
        [SerializeField, Min(0f)] private float maxTraumaYawDegrees = 1.1f;

        [Header("Movement & Fire Feel")]
        [SerializeField, Range(0f, 4f)] private float maxStrafeTiltDegrees = 1.15f;
        [SerializeField, Min(1f)] private float strafeTiltSpeed = 10f;
        [SerializeField, Min(0f)] private float walkBobAmplitude = 0.022f;
        [SerializeField, Min(0f)] private float sprintBobAmplitude = 0.036f;
        [SerializeField, Min(1f)] private float walkBobFrequency = 9.5f;
        [SerializeField, Min(1f)] private float sprintBobFrequency = 13.5f;

        // ── private state ──────────────────────────────────────────────────────────
        private IPlayerInputSource _inputSource;
        private float _yaw;
        private float _pitch;
        private float _currentEyeHeight;
        private float _landingDipOffset;
        private float _landingDipVelocity;
        private float _targetFovOverride = -1f;

        public float CurrentLandingDip => _landingDipOffset;

        private Vector2 _targetRecoil;
        private Vector2 _currentRecoil;
        private float _shakeIntensity;
        private float _shakeTimer;
        private float _shakeDuration;

        private float _currentTpsDistance;
        private Transform _externalMount;
        private Transform _missionFocus;
        private float _missionFocusUntil;
        private float _missionFocusTurnSpeed;

        // ── ADS / slowdown state ───────────────────────────────────────────────────
        private bool   _adsActive;
        private float  _lookSlowdown          = 1f;
        private float  _targetLookSlowdown    = 1f;
        private float  _slowdownRefreshTimer  = 0f;
        private const  float SlowdownRelaxTime = 0.12f;   // seconds before auto-relax
        private const  float SlowdownSmoothSpeed = 10f;

        // ── soft magnetism (never writes _yaw/_pitch directly) ─────────────────────
        private bool   _hasMagnetismTarget;
        private float  _magnetismTargetYaw;
        private float  _magnetismTargetPitch;
        private float  _magnetismMaxAngle;
        private float  _magnetismMaxAngularSpeed = 12f;
        private float  _magnetismSmoothTime = 0.16f;
        private float  _magnetismRefreshTimer;
        private const  float MagnetismRelaxTime = 0.15f;
        private float  _magnetismYawOffset;
        private float  _magnetismPitchOffset;
        private float  _magnetismYawVelocity;
        private float  _magnetismPitchVelocity;

        // ── micro-shake (weapon kick) ──────────────────────────────────────────────
        private float _kickIntensity;
        private float _kickTimer;
        private float _kickDuration;

        // ── trauma shake & hit-stop ────────────────────────────────────────────────
        private float _trauma;
        private float _traumaClock;
        private int   _hitStopId;
        private bool  _hitStopActive;
        private float _preHitStopTimeScale = 1f;
        private Coroutine _hitStopRoutine;
        private readonly RaycastHit[] _tpsHits = new RaycastHit[16];

        // ── movement & fire feel ───────────────────────────────────────────────────
        private float _currentStrafeTilt;
        private float _headBobPhase;
        private float _headBobOffset;
        private float _fireFovKick;

        // ── public read-only state ─────────────────────────────────────────────────
        public CameraViewMode CurrentMode        { get; private set; }
        public LevelCameraPolicy Policy          => cameraPolicy;
        public Camera ActiveCamera               => activeCamera;
        public Transform CameraPivot             => cameraPivot;
        public Transform WeaponHolder            => weaponHolder;
        public float Yaw                         => _yaw;
        public float Pitch                       => _pitch;
        public float CurrentTrauma               => _trauma;
        public float CurrentFireFovKick          => _fireFovKick;
        public float CurrentStrafeTilt           => _currentStrafeTilt;
        public bool IsExternallyControlled       => _externalMount != null;
        public bool IsMissionFocusActive          => _missionFocus && Time.time < _missionFocusUntil;

        public event Action<CameraViewMode> CameraModeChanged;

        // ══════════════════════════════════════════════════════════════════════════
        // Unity lifecycle
        // ══════════════════════════════════════════════════════════════════════════

        private void Awake()
        {
            if (!playerMotor)
                playerMotor = GetComponent<PlayerMotor>();
            if (!cameraPivot)
                cameraPivot = transform.Find("CameraPivot");
            if (!activeCamera && cameraPivot)
                activeCamera = cameraPivot.GetComponentInChildren<Camera>(true);
            if (!activeCamera)
                activeCamera = Camera.main;
            if (!weaponHolder && cameraPivot)
                weaponHolder = cameraPivot.Find("WeaponHolder");

            ResolveInputSource();

            _yaw   = transform.eulerAngles.y;
            _pitch = 0f;
            _currentEyeHeight    = standingEyeHeight;
            _currentTpsDistance  = tpsShoulderOffset.magnitude;

            CameraViewMode initial = ResolveModeForPolicy(startingMode);
            ApplyMode(initial, forceNotify: true);
        }

        private void Update()
        {
            if (_inputSource == null)
                ResolveInputSource();

            if (_externalMount)
            {
                UpdateRecoilAndShake(Time.deltaTime);
                UpdateCameraFov(Time.deltaTime);
                return;
            }

            bool missionFocusActive = IsMissionFocusActive;
            if (_missionFocus && !missionFocusActive) _missionFocus = null;

            if (!missionFocusActive && _inputSource != null && _inputSource.CameraTogglePressed && cameraPolicy == LevelCameraPolicy.Toggleable)
                ToggleCameraMode();

            Vector2 lookInput = Vector2.zero;
            if (missionFocusActive)
            {
                Vector3 from = cameraPivot ? cameraPivot.position : transform.position + Vector3.up * 1.6f;
                Vector3 toward = _missionFocus.position - from;
                if (toward.sqrMagnitude > 0.01f)
                {
                    float targetYaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
                    float targetPitch = -Mathf.Atan2(toward.y,
                        new Vector2(toward.x, toward.z).magnitude) * Mathf.Rad2Deg;
                    float step = _missionFocusTurnSpeed * Time.deltaTime;
                    _yaw = Mathf.MoveTowardsAngle(_yaw, targetYaw, step);
                    _pitch = Mathf.MoveTowards(_pitch, Mathf.Clamp(targetPitch, minPitch, maxPitch), step);
                }
            }
            else if (_inputSource != null)
            {
                Vector2 look = _inputSource.LookDelta;
                lookInput = look;

                // ADS precision: scale delta by 0.62 while aiming.
                float adsScale = _adsActive ? 0.62f : 1.0f;

                // Slowdown multiplier auto-relaxes if not refreshed this frame.
                _slowdownRefreshTimer -= Time.deltaTime;
                if (_slowdownRefreshTimer <= 0f)
                    _targetLookSlowdown = 1f;
                _lookSlowdown = Mathf.MoveTowards(_lookSlowdown, _targetLookSlowdown, Time.deltaTime * SlowdownSmoothSpeed);

                float effectiveScale = adsScale * _lookSlowdown;

                _yaw   += look.x * effectiveScale;
                _pitch  = Mathf.Clamp(_pitch - look.y * effectiveScale, minPitch, maxPitch);
            }

            UpdateSoftMagnetism(Time.deltaTime, lookInput);
            UpdateStrafeTilt(Time.deltaTime, missionFocusActive);
            UpdateEyeHeight(Time.deltaTime);
            UpdateRecoilAndShake(Time.deltaTime);
            ApplyPivotRotation();
            UpdateCameraPose(Time.deltaTime);
            UpdateCameraFov(Time.deltaTime);
        }

        private void OnDisable()
        {
            if (_hitStopActive)
            {
                _hitStopActive = false;
                _hitStopId++;
                if (Time.timeScale > 0.01f && !MobileTacticalFPS.UI.SettingsPanelController.IsOpen)
                    Time.timeScale = _preHitStopTimeScale > 0.01f ? _preHitStopTimeScale : 1f;
                _preHitStopTimeScale = 1f;
            }
            if (_hitStopRoutine != null)
            {
                StopCoroutine(_hitStopRoutine);
                _hitStopRoutine = null;
            }
        }

        private void LateUpdate()
        {
            if (!_externalMount || !activeCamera)
                return;

            Vector3 shakeOffset = ComputeShakeOffset();
            activeCamera.transform.SetPositionAndRotation(
                _externalMount.position + shakeOffset,
                _externalMount.rotation * ComputeShakeRotation());
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Existing public API (preserved exactly)
        // ══════════════════════════════════════════════════════════════════════════

        public void SetExternalMount(Transform mount, float fovOverride = -1f)
        {
            if (mount) ClearMissionFocus();
            _externalMount = mount;

            if (_externalMount)
            {
                if (weaponHolder) weaponHolder.gameObject.SetActive(false);
                if (tpsBodyVisual) tpsBodyVisual.SetActive(false);
                if (fovOverride > 0f)
                    SetFovOverride(fovOverride);

                if (activeCamera)
                    activeCamera.transform.SetPositionAndRotation(_externalMount.position, _externalMount.rotation);
            }
            else
            {
                ClearFovOverride();
                ApplyMode(CurrentMode, forceNotify: false);
            }
        }

        public void SetCameraPolicy(LevelCameraPolicy policy)
        {
            cameraPolicy = policy;
            CameraViewMode enforced = ResolveModeForPolicy(CurrentMode);
            if (enforced != CurrentMode)
                ApplyMode(enforced, forceNotify: true);
        }

        public void ToggleCameraMode()
        {
            if (cameraPolicy != LevelCameraPolicy.Toggleable)
                return;

            CameraViewMode next = CurrentMode == CameraViewMode.FirstPerson
                ? CameraViewMode.ThirdPerson
                : CameraViewMode.FirstPerson;
            ApplyMode(next, forceNotify: true);
        }

        public void SetCameraMode(CameraViewMode mode)
        {
            CameraViewMode resolved = ResolveModeForPolicy(mode);
            if (resolved != CurrentMode)
                ApplyMode(resolved, forceNotify: true);
        }

        public void SetRotation(float yawDegrees, float pitchDegrees)
        {
            ClearSoftMagnetism();
            _yaw   = yawDegrees;
            _pitch = Mathf.Clamp(pitchDegrees, minPitch, maxPitch);
            ApplyPivotRotation();
        }

        public void SetMissionFocus(Transform target, float seconds, float turnSpeed = 95f)
        {
            if (!target || _externalMount) return;
            ClearSoftMagnetism();
            _missionFocus = target;
            _missionFocusUntil = Time.time + Mathf.Max(0.1f, seconds);
            _missionFocusTurnSpeed = Mathf.Max(1f, turnSpeed);
        }

        public void ClearMissionFocus()
        {
            _missionFocus = null;
        }

        public void SetFovOverride(float fov)
        {
            _targetFovOverride = fov;
        }

        public void ClearFovOverride()
        {
            _targetFovOverride = -1f;
        }

        /// <summary>
        /// Adds procedural upward pitch kick and horizontal yaw kick with smooth spring recovery.
        /// </summary>
        public void AddRecoil(float pitchKickDegrees, float yawKickDegrees)
        {
            _targetRecoil.x += pitchKickDegrees;
            _targetRecoil.y += yawKickDegrees;
        }

        /// <summary>Adds a subtle downward camera dip + trauma on landing from a jump or drop.</summary>
        public void TriggerLandingDip(float fallFactor)
        {
            float f = Mathf.Clamp01(fallFactor);
            float dip = Mathf.Lerp(0.055f, 0.16f, f);
            _landingDipOffset = Mathf.Max(_landingDipOffset, dip);
            AddTrauma(Mathf.Lerp(0.06f, 0.16f, f));
        }

        /// <summary>Adds a brief outward FOV punch on gunfire that decays rapidly.</summary>
        public void TriggerFireFovKick(float degrees)
        {
            if (degrees > 0f)
                _fireFovKick = Mathf.Min(3.5f, _fireFovKick + degrees);
        }

        /// <summary>Adds decaying squared-trauma shake (0..1 clamped). Decays in unscaled time.</summary>
        public void AddTrauma(float amount)
        {
            if (amount > 0f)
                _trauma = Mathf.Clamp01(_trauma + amount);
        }

        /// <summary>Triggers a real-time hit-stop; overlapping calls let only the newest restore Time.timeScale.</summary>
        public void TriggerHitStop(float duration = 0.055f, float slowScale = 0.22f)
        {
            if (duration <= 0f || Time.timeScale <= 0f || MobileTacticalFPS.UI.SettingsPanelController.IsOpen || !isActiveAndEnabled)
                return;
            if (!_hitStopActive)
                _preHitStopTimeScale = Time.timeScale;
            if (_hitStopRoutine != null)
                StopCoroutine(_hitStopRoutine);
            _hitStopRoutine = StartCoroutine(HitStopRoutine(duration, Mathf.Clamp(slowScale, 0.05f, 0.95f)));
        }

        private System.Collections.IEnumerator HitStopRoutine(float duration, float slowScale)
        {
            int myId = ++_hitStopId;
            _hitStopActive = true;
            Time.timeScale = slowScale;
            yield return new WaitForSecondsRealtime(duration);
            if (myId == _hitStopId)
            {
                _hitStopActive = false;
                _hitStopRoutine = null;
                if (Time.timeScale > 0f && !MobileTacticalFPS.UI.SettingsPanelController.IsOpen)
                    Time.timeScale = _preHitStopTimeScale > 0.01f ? _preHitStopTimeScale : 1f;
                _preHitStopTimeScale = 1f;
            }
        }

        /// <summary>
        /// Triggers smooth trauma-based explosion shake on the camera transform.
        /// </summary>
        public void AddExplosionShake(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f)
                return;

            AddTrauma(Mathf.Clamp01(intensity * 1.45f));
        }

        // ══════════════════════════════════════════════════════════════════════════
        // New COD-style public API
        // ══════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Smoothly scales manual look delta by 0.62 while aiming down sights,
        /// providing precision control identical to COD Mobile ADS feel.
        /// </summary>
        public void SetAdsActive(bool isAiming)
        {
            _adsActive = isAiming;
        }

        /// <summary>
        /// Sets a temporary look slowdown multiplier (clamped to [0.35, 1.0]).
        /// Automatically relaxes back to 1.0 if not refreshed each frame.
        /// </summary>
        public void SetLookSlowdownMultiplier(float multiplier)
        {
            _targetLookSlowdown   = Mathf.Clamp(multiplier, 0.35f, 1.0f);
            _slowdownRefreshTimer = SlowdownRelaxTime;
        }

        /// <summary>
        /// Registers a soft magnetism target. The camera itself advances the pull every frame
        /// with SmoothDamp and a hard max angular speed, never snapping yaw/pitch directly.
        /// </summary>
        public void SetSoftMagnetismTarget(Vector3 worldPoint, float maxAngleDegrees, float maxAngularSpeed, float smoothTime)
        {
            Camera cam = activeCamera;
            if (!cam)
                return;

            Vector3 toTarget = worldPoint - cam.transform.position;
            if (toTarget.sqrMagnitude < 0.0001f)
                return;

            Vector3 dir = toTarget.normalized;
            _magnetismTargetYaw   = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            _magnetismTargetPitch = -Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
            _magnetismMaxAngle    = Mathf.Max(0f, maxAngleDegrees);
            _magnetismMaxAngularSpeed = Mathf.Max(0.01f, maxAngularSpeed);
            _magnetismSmoothTime  = Mathf.Max(0.01f, smoothTime);
            _magnetismRefreshTimer = MagnetismRelaxTime;
            _hasMagnetismTarget   = true;
        }

        /// <summary>Cancels magnetism immediately (no residual pull or camera fight).</summary>
        public void ClearSoftMagnetism()
        {
            // Keep the visible view angle when the player turns away or the target
            // disappears. Dropping a nonzero offset here used to snap the camera back.
            if (_hasMagnetismTarget)
            {
                _yaw += _magnetismYawOffset;
                _pitch = Mathf.Clamp(_pitch + _magnetismPitchOffset, minPitch, maxPitch);
            }
            _hasMagnetismTarget      = false;
            _magnetismRefreshTimer   = 0f;
            _magnetismYawOffset      = 0f;
            _magnetismPitchOffset    = 0f;
            _magnetismYawVelocity    = 0f;
            _magnetismPitchVelocity  = 0f;
        }

        private void UpdateSoftMagnetism(float deltaTime, Vector2 lookInput)
        {
            if (!_hasMagnetismTarget)
                return;

            _magnetismRefreshTimer -= deltaTime;
            if (_magnetismRefreshTimer <= 0f)
            {
                ClearSoftMagnetism();
                return;
            }

            float yawDelta   = Mathf.DeltaAngle(_yaw,   _magnetismTargetYaw);
            float pitchDelta = Mathf.DeltaAngle(_pitch, _magnetismTargetPitch);

            // Player actively turning away from the target: release instantly, no resistance.
            bool opposingYaw   = Mathf.Abs(lookInput.x) > 0.0001f && lookInput.x * yawDelta < 0f;
            bool opposingPitch = Mathf.Abs(lookInput.y) > 0.0001f && (-lookInput.y) * pitchDelta < 0f;
            if (opposingYaw || opposingPitch)
            {
                ClearSoftMagnetism();
                return;
            }

            float desiredYawOffset = Mathf.Clamp(
                yawDelta, -_magnetismMaxAngle, _magnetismMaxAngle);
            float desiredPitchOffset = Mathf.Clamp(
                pitchDelta, -_magnetismMaxAngle, _magnetismMaxAngle);

            float prevYaw   = _magnetismYawOffset;
            float prevPitch = _magnetismPitchOffset;

            _magnetismYawOffset = Mathf.SmoothDampAngle(
                _magnetismYawOffset, desiredYawOffset, ref _magnetismYawVelocity, _magnetismSmoothTime, Mathf.Infinity, deltaTime);
            _magnetismPitchOffset = Mathf.SmoothDampAngle(
                _magnetismPitchOffset, desiredPitchOffset, ref _magnetismPitchVelocity, _magnetismSmoothTime, Mathf.Infinity, deltaTime);

            // Hard angular speed clamp (degrees per second).
            float maxStep = _magnetismMaxAngularSpeed * deltaTime;
            _magnetismYawOffset = prevYaw + Mathf.Clamp(_magnetismYawOffset - prevYaw, -maxStep, maxStep);
            _magnetismPitchOffset = prevPitch + Mathf.Clamp(_magnetismPitchOffset - prevPitch, -maxStep, maxStep);

            // Keep the assist offset itself within the configured cone.
            _magnetismYawOffset = Mathf.Clamp(_magnetismYawOffset, -_magnetismMaxAngle, _magnetismMaxAngle);
            _magnetismPitchOffset = Mathf.Clamp(_magnetismPitchOffset, -_magnetismMaxAngle, _magnetismMaxAngle);
        }

        /// <summary>
        /// Triggers a lightweight micro-shake on the camera — used for weapon fire and melee impact.
        /// Stacks additively with existing explosion shake.
        /// </summary>
        public void AddWeaponKickShake(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f)
                return;

            AddTrauma(Mathf.Clamp01(intensity * 3.6f));
        }

        // ══════════════════════════════════════════════════════════════════════════
        // Private helpers
        // ══════════════════════════════════════════════════════════════════════════

        private void ResolveInputSource()
        {
            if (inputSourceBehaviour is IPlayerInputSource assigned)
            {
                _inputSource = assigned;
                return;
            }

            _inputSource = GetComponent<IPlayerInputSource>();
        }

        private CameraViewMode ResolveModeForPolicy(CameraViewMode requested)
        {
            return cameraPolicy switch
            {
                LevelCameraPolicy.FPSOnly => CameraViewMode.FirstPerson,
                LevelCameraPolicy.TPSOnly => CameraViewMode.ThirdPerson,
                _                         => requested
            };
        }

        private void ApplyMode(CameraViewMode mode, bool forceNotify)
        {
            CurrentMode = mode;
            bool isFps = mode == CameraViewMode.FirstPerson;

            if (weaponHolder)
                weaponHolder.gameObject.SetActive(isFps);

            if (tpsBodyVisual)
                tpsBodyVisual.SetActive(!isFps);

            if (isFps && activeCamera)
            {
                activeCamera.transform.localPosition = Vector3.zero;
                activeCamera.transform.localRotation = Quaternion.identity;
            }

            if (forceNotify)
                CameraModeChanged?.Invoke(CurrentMode);
        }

        private void UpdateStrafeTilt(float deltaTime, bool missionFocusActive)
        {
            float targetTilt = (!missionFocusActive && CurrentMode == CameraViewMode.FirstPerson
                && !_adsActive && playerMotor && playerMotor.IsGrounded && _inputSource != null)
                ? -_inputSource.Move.x * maxStrafeTiltDegrees
                : 0f;
            _currentStrafeTilt = Mathf.Lerp(_currentStrafeTilt, targetTilt, 1f - Mathf.Exp(-strafeTiltSpeed * deltaTime));
        }

        private void UpdateEyeHeight(float deltaTime)
        {
            if (!cameraPivot)
                return;

            bool  crouching   = playerMotor && playerMotor.IsCrouching;
            float targetHeight = crouching ? crouchEyeHeight : standingEyeHeight;
            _currentEyeHeight  = Mathf.Lerp(_currentEyeHeight, targetHeight, 1f - Mathf.Exp(-eyeHeightLerpSpeed * deltaTime));
            _landingDipOffset  = Mathf.SmoothDamp(_landingDipOffset, 0f, ref _landingDipVelocity, 0.09f, Mathf.Infinity, deltaTime);

            float targetBob = 0f;
            if (CurrentMode == CameraViewMode.FirstPerson && playerMotor && playerMotor.IsGrounded && playerMotor.PlanarSpeed > 0.35f)
            {
                bool sprinting = playerMotor.IsSprinting;
                _headBobPhase += deltaTime * (sprinting ? sprintBobFrequency : walkBobFrequency);
                targetBob = Mathf.Sin(_headBobPhase)
                    * (sprinting ? sprintBobAmplitude : walkBobAmplitude)
                    * (_adsActive ? 0.15f : 1f);
            }
            else
            {
                _headBobPhase = 0f;
            }
            _headBobOffset = Mathf.Lerp(_headBobOffset, targetBob, 1f - Mathf.Exp(-14f * deltaTime));

            Vector3 lp = cameraPivot.localPosition;
            lp.y = _currentEyeHeight - _landingDipOffset + _headBobOffset;
            cameraPivot.localPosition = lp;
        }

        private void UpdateRecoilAndShake(float deltaTime)
        {
            _targetRecoil  = Vector2.Lerp(_targetRecoil,  Vector2.zero, 1f - Mathf.Exp(-recoilReturnSpeed  * deltaTime));
            _currentRecoil = Vector2.Lerp(_currentRecoil, _targetRecoil, 1f - Mathf.Exp(-recoilSnappiness * deltaTime));

            if (Time.timeScale <= 0f || MobileTacticalFPS.UI.SettingsPanelController.IsOpen)
                return;

            float realDt = Time.unscaledDeltaTime;
            if (_trauma > 0f)
            {
                _trauma = Mathf.Max(0f, _trauma - traumaDecay * realDt);
                _traumaClock += realDt;
            }

            if (_shakeTimer > 0f)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - realDt);
                if (_shakeTimer <= 0f)
                    _shakeIntensity = 0f;
            }

            if (_kickTimer > 0f)
            {
                _kickTimer = Mathf.Max(0f, _kickTimer - realDt);
                if (_kickTimer <= 0f)
                    _kickIntensity = 0f;
            }
        }

        private void ApplyPivotRotation()
        {
            float effectiveYaw   = _yaw   + _magnetismYawOffset + _currentRecoil.y;
            float effectivePitch = Mathf.Clamp(_pitch + _magnetismPitchOffset - _currentRecoil.x, -85f, 85f);

            transform.rotation = Quaternion.Euler(0f, effectiveYaw, 0f);
            if (cameraPivot)
                cameraPivot.localRotation = Quaternion.Euler(effectivePitch, 0f, _currentStrafeTilt);
        }

        private Vector3 ComputeShakeOffset()
        {
            if (_trauma <= 0.0001f)
                return Vector3.zero;

            float shake = _trauma * _trauma;
            float t = _traumaClock;
            return new Vector3(
                maxTraumaOffset.x * shake * Mathf.Sin(t * 23.7f),
                maxTraumaOffset.y * shake * Mathf.Sin(t * 31.3f + 1.1f),
                maxTraumaOffset.z * shake * Mathf.Sin(t * 17.9f + 2.4f));
        }

        private Quaternion ComputeShakeRotation()
        {
            if (_trauma <= 0.0001f)
                return Quaternion.identity;

            float shake = _trauma * _trauma;
            float t = _traumaClock;
            return Quaternion.Euler(
                maxTraumaPitchDegrees * shake * Mathf.Sin(t * 27.1f + 0.7f),
                maxTraumaYawDegrees * shake * Mathf.Sin(t * 19.3f + 1.9f),
                maxTraumaRollDegrees * shake * Mathf.Sin(t * 21.7f + 0.3f));
        }

        private void UpdateCameraPose(float deltaTime)
        {
            if (!activeCamera || !cameraPivot)
                return;

            Vector3 shakeOffset = ComputeShakeOffset();
            Quaternion shakeRot = ComputeShakeRotation();

            if (CurrentMode == CameraViewMode.FirstPerson)
            {
                activeCamera.transform.localPosition = shakeOffset;
                activeCamera.transform.localRotation = shakeRot;
                return;
            }

            // Third-person orbit with SphereCast obstacle pull-in.
            Vector3 pivotWorld = cameraPivot.position;
            Vector3 desiredLocal = tpsShoulderOffset;
            float   maxDist      = desiredLocal.magnitude;
            Vector3 worldDir     = cameraPivot.TransformDirection(desiredLocal.normalized);

            float hitDist = maxDist;
            int hitCount = Physics.SphereCastNonAlloc(
                pivotWorld,
                tpsSphereCastRadius,
                worldDir,
                _tpsHits,
                maxDist,
                tpsCollisionMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _tpsHits[i];
                if (!hit.collider || hit.collider.transform.IsChildOf(transform))
                    continue;
                hitDist = Mathf.Min(hitDist, Mathf.Max(tpsMinDistance, hit.distance - 0.1f));
            }

            _currentTpsDistance = Mathf.Lerp(_currentTpsDistance, hitDist, 1f - Mathf.Exp(-tpsCollisionSmooth * deltaTime));
            activeCamera.transform.position = pivotWorld + worldDir * _currentTpsDistance + cameraPivot.rotation * shakeOffset;
            activeCamera.transform.rotation = cameraPivot.rotation * shakeRot;
        }

        private void UpdateCameraFov(float deltaTime)
        {
            if (!activeCamera)
                return;

            _fireFovKick = Mathf.MoveTowards(_fireFovKick, 0f, 14f * deltaTime);

            float targetFov = _targetFovOverride > 0f
                ? _targetFovOverride
                : defaultFov + (playerMotor && playerMotor.IsSprinting ? sprintFovBoost : 0f);
            targetFov += _adsActive ? _fireFovKick * 0.55f : _fireFovKick;

            activeCamera.fieldOfView = Mathf.Lerp(
                activeCamera.fieldOfView,
                targetFov,
                1f - Mathf.Exp(-fovLerpSpeed * deltaTime));
        }
    }
}
