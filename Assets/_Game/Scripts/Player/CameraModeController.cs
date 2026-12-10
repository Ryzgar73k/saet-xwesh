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

        private IPlayerInputSource _inputSource;
        private float _yaw;
        private float _pitch;
        private float _currentEyeHeight;
        private float _targetFovOverride = -1f;

        private Vector2 _targetRecoil;
        private Vector2 _currentRecoil;
        private float _shakeIntensity;
        private float _shakeTimer;
        private float _shakeDuration;

        private float _currentTpsDistance;
        private Transform _externalMount;

        public CameraViewMode CurrentMode { get; private set; }
        public LevelCameraPolicy Policy => cameraPolicy;
        public Camera ActiveCamera => activeCamera;
        public Transform CameraPivot => cameraPivot;
        public Transform WeaponHolder => weaponHolder;
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        public bool IsExternallyControlled => _externalMount != null;

        public event Action<CameraViewMode> CameraModeChanged;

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

            _yaw = transform.eulerAngles.y;
            _pitch = 0f;
            _currentEyeHeight = standingEyeHeight;
            _currentTpsDistance = tpsShoulderOffset.magnitude;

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

            if (_inputSource != null && _inputSource.CameraTogglePressed && cameraPolicy == LevelCameraPolicy.Toggleable)
            {
                ToggleCameraMode();
            }

            if (_inputSource != null)
            {
                Vector2 look = _inputSource.LookDelta;
                _yaw += look.x;
                _pitch = Mathf.Clamp(_pitch - look.y, minPitch, maxPitch);
            }

            UpdateEyeHeight(Time.deltaTime);
            UpdateRecoilAndShake(Time.deltaTime);
            ApplyPivotRotation();
            UpdateCameraPose(Time.deltaTime);
            UpdateCameraFov(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (!_externalMount || !activeCamera)
                return;

            Vector3 shakeOffset = ComputeShakeOffset();
            activeCamera.transform.SetPositionAndRotation(
                _externalMount.position + shakeOffset,
                _externalMount.rotation);
        }

        public void SetExternalMount(Transform mount, float fovOverride = -1f)
        {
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
            _yaw = yawDegrees;
            _pitch = Mathf.Clamp(pitchDegrees, minPitch, maxPitch);
            ApplyPivotRotation();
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

        /// <summary>
        /// Triggers lightweight trauma-free explosion shake on the camera transform.
        /// </summary>
        public void AddExplosionShake(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f)
                return;

            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeDuration = Mathf.Max(0.01f, duration);
            _shakeTimer = _shakeDuration;
        }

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
                _ => requested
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

        private void UpdateEyeHeight(float deltaTime)
        {
            if (!cameraPivot)
                return;

            bool crouching = playerMotor && playerMotor.IsCrouching;
            float targetHeight = crouching ? crouchEyeHeight : standingEyeHeight;
            _currentEyeHeight = Mathf.Lerp(_currentEyeHeight, targetHeight, 1f - Mathf.Exp(-eyeHeightLerpSpeed * deltaTime));

            Vector3 lp = cameraPivot.localPosition;
            lp.y = _currentEyeHeight;
            cameraPivot.localPosition = lp;
        }

        private void UpdateRecoilAndShake(float deltaTime)
        {
            _targetRecoil = Vector2.Lerp(_targetRecoil, Vector2.zero, 1f - Mathf.Exp(-recoilReturnSpeed * deltaTime));
            _currentRecoil = Vector2.Lerp(_currentRecoil, _targetRecoil, 1f - Mathf.Exp(-recoilSnappiness * deltaTime));

            if (_shakeTimer > 0f)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - deltaTime);
                if (_shakeTimer <= 0f)
                    _shakeIntensity = 0f;
            }
        }

        private void ApplyPivotRotation()
        {
            float effectiveYaw = _yaw + _currentRecoil.y;
            float effectivePitch = Mathf.Clamp(_pitch - _currentRecoil.x, -85f, 85f);

            transform.rotation = Quaternion.Euler(0f, effectiveYaw, 0f);
            if (cameraPivot)
                cameraPivot.localRotation = Quaternion.Euler(effectivePitch, 0f, 0f);
        }

        private Vector3 ComputeShakeOffset()
        {
            if (_shakeTimer > 0f && _shakeDuration > 0f)
            {
                float decay = _shakeTimer / _shakeDuration;
                return UnityEngine.Random.insideUnitSphere * (_shakeIntensity * decay);
            }

            return Vector3.zero;
        }

        private void UpdateCameraPose(float deltaTime)
        {
            if (!activeCamera || !cameraPivot)
                return;

            Vector3 shakeOffset = ComputeShakeOffset();

            if (CurrentMode == CameraViewMode.FirstPerson)
            {
                activeCamera.transform.localPosition = shakeOffset;
                activeCamera.transform.localRotation = Quaternion.identity;
                return;
            }

            // Third-person orbit with SphereCast obstacle pull-in.
            Vector3 pivotWorld = cameraPivot.position;
            Vector3 desiredLocal = tpsShoulderOffset;
            float maxDist = desiredLocal.magnitude;
            Vector3 worldDir = cameraPivot.TransformDirection(desiredLocal.normalized);

            float hitDist = maxDist;
            RaycastHit[] hits = Physics.SphereCastAll(
                pivotWorld,
                tpsSphereCastRadius,
                worldDir,
                maxDist,
                tpsCollisionMask,
                QueryTriggerInteraction.Ignore);

            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(transform))
                    continue;
                hitDist = Mathf.Min(hitDist, Mathf.Max(tpsMinDistance, hit.distance - 0.1f));
            }

            _currentTpsDistance = Mathf.Lerp(_currentTpsDistance, hitDist, 1f - Mathf.Exp(-tpsCollisionSmooth * deltaTime));
            activeCamera.transform.position = pivotWorld + worldDir * _currentTpsDistance + shakeOffset;
            activeCamera.transform.rotation = cameraPivot.rotation;
        }

        private void UpdateCameraFov(float deltaTime)
        {
            if (!activeCamera)
                return;

            float targetFov = _targetFovOverride > 0f
                ? _targetFovOverride
                : defaultFov + (playerMotor && playerMotor.IsSprinting ? sprintFovBoost : 0f);

            activeCamera.fieldOfView = Mathf.Lerp(
                activeCamera.fieldOfView,
                targetFov,
                1f - Mathf.Exp(-fovLerpSpeed * deltaTime));
        }
    }
}
