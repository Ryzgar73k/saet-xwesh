using System;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.VFX;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using Random = UnityEngine.Random;

namespace MobileTacticalFPS.Gameplay
{
    public enum AirMovementMode
    {
        SplineFlight = 0,
        HoverPatrol = 1,
        ChasePlayer = 2
    }

    public enum AirEndBehavior
    {
        Loop = 0,
        EscapeAndFail = 1
    }

    /// <summary>
    /// Unified airborne target controller (L3 Drone, L4 Helicopter, L5 Fighter Jet, L7 Gunship).
    /// Supports SplineFlight (with banking/roll) and HoverPatrol (with sinusoidal hover motion),
    /// damage-type multipliers, spinning rotors, crash physics with smoke trail, and ground impact VFX.
    /// </summary>
    [DisallowMultipleComponent]
    public class AirTarget : MonoBehaviour, IDamageable, IMissionTarget
    {
        [Serializable]
        public struct RotorSpinEntry
        {
            public Transform rotor;
            public Vector3 localAxis;
            public float degreesPerSecond;
        }

        [Header("Identity & Mission")]
        [SerializeField] private string targetDisplayName = "Hava Hedefi";
        [SerializeField] private AirMovementMode movementMode = AirMovementMode.SplineFlight;
        [SerializeField] private AirEndBehavior endOfPathBehavior = AirEndBehavior.EscapeAndFail;

        [Header("Spline Flight")]
        [SerializeField] private SplineContainer splineContainer;
        [SerializeField, Range(0f, 1f)] private float startNormalizedT = 0f;
        [SerializeField, Min(0.5f)] private float speed = 15f;
        [SerializeField] private bool alignToSplineTangent = true;
        [SerializeField, Min(0.1f)] private float turnSmoothSpeed = 7f;
        [SerializeField, Range(0f, 5f)] private float bankSensitivity = 1.4f;
        [SerializeField, Range(0f, 75f)] private float maxBankAngle = 38f;
        [SerializeField] private Vector3 modelForwardOffsetEuler = Vector3.zero;
        [SerializeField, Min(0f)] private float maxPitchAngle = 12f;
        [SerializeField, Min(0f)] private float pitchSensitivity = 0.35f;

        [Header("Looped Curved Flight (Helicopter)")]
        [Tooltip("When enabled, the target follows a closed Catmull-Rom loop through loopWaypoints instead of the spline ping-pong.")]
        [SerializeField] private bool useLoopedFlightPath = false;
        [Tooltip("Closed loop waypoints in world space. At least 3 points are required.")]
        [SerializeField] private Vector3[] loopWaypoints = new Vector3[0];
        [Tooltip("Normalized lap position (0-1) where the aircraft slows down / hovers so the player can aim.")]
        [SerializeField, Range(0f, 1f)] private float loopSlowdownCenterT = 0.62f;
        [Tooltip("Half width of the slowdown window in normalized lap units.")]
        [SerializeField, Range(0.02f, 0.5f)] private float loopSlowdownHalfWidth = 0.16f;
        [Tooltip("Speed multiplier at the center of the slowdown window (0.1 = near hover).")]
        [SerializeField, Range(0.02f, 1f)] private float loopSlowdownSpeedFactor = 0.1f;
        [Tooltip("How fast the speed factor changes per second.")]
        [SerializeField, Min(0.1f)] private float loopSpeedChangeRate = 1.8f;

        [Header("Hover Patrol")]
        [SerializeField, Min(0f)] private float hoverBobAmplitude = 0.75f;
        [SerializeField, Min(0.1f)] private float hoverBobFrequency = 1.7f;
        [SerializeField] private bool hoverPingPong = false;

        [Header("Chase Assault")]
        [SerializeField, Min(1f)] private float chaseSpeed = 9.5f;
        [SerializeField, Min(2f)] private float chasePreferredDistance = 14f;
        [SerializeField, Min(0f)] private float chaseHeightOffset = 4.5f;
        [SerializeField, Min(0f)] private float chaseWeaveAmplitude = 3.4f;
        [SerializeField, Min(0.05f)] private float chaseWeaveFrequency = 0.85f;
        [SerializeField, Min(0.5f)] private float chaseRocketInterval = 5f;
        [SerializeField, Min(1f)] private float chaseRocketSpeed = 18f;
        [SerializeField, Min(1f)] private float chaseRocketDamage = 12f;
        [SerializeField, Min(0.5f)] private float chaseRocketRadius = 4.5f;
        [Tooltip("Drone slows down and shows a glowing charge indicator for this many seconds before launching a rocket.")]
        [SerializeField, Min(0.1f)] private float attackTelegraphDuration = 1.1f;
        [Tooltip("Speed multiplier while the drone is telegraphing its rocket attack.")]
        [SerializeField, Range(0.05f, 1f)] private float telegraphSlowFactor = 0.22f;
        [Tooltip("How quickly the drone's velocity blends toward its desired attack arc (lower = wider, more readable arcs).")]
        [SerializeField, Min(0.2f)] private float chaseSteerResponse = 2.0f;
        [SerializeField] private Color telegraphGlowColor = new Color(1f, 0.28f, 0.08f, 1f);

        [Header("Health & Damage Multipliers")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0f)] private float bulletMultiplier = 1f;
        [SerializeField, Min(0f)] private float rocketMultiplier = 3f;
        [SerializeField, Min(0f)] private float explosionMultiplier = 2f;
        [SerializeField, Min(0f)] private float generousHitRadius = 0f;

        [Header("Rotors / Propellers")]
        [SerializeField] private RotorSpinEntry[] spinningRotors;

        [Header("Crash Physics & VFX")]
        [SerializeField] private GameObject wreckSmokeVfxPrefab;
        [SerializeField] private GameObject crashExplosionVfxPrefab;
        [SerializeField] private float crashSpinTorque = 160f;
        [SerializeField, Min(0f)] private float crashCameraShakeIntensity = 0.35f;
        [SerializeField, Min(0f)] private float crashCameraShakeDuration = 0.45f;
        [SerializeField, Min(0.2f)] private float crashDestroyDelayAfterImpact = 7f;

        [Header("Tactical Air Pacing & Evasion")]
        [SerializeField, Min(1f)] private float minFireInterval = 6.5f;
        [SerializeField, Min(2f)] private float maxFireInterval = 11.0f;
        [SerializeField, Min(0.5f)] private float randomWaypointInterval = 3.2f;
        [SerializeField, Min(0f)] private float evasionAmplitude = 0f;
        [SerializeField, Min(0.1f)] private float evasionFrequency = 0.7f;
        [SerializeField] private bool requireLineOfSightToFire = true;

        private Rigidbody _rb;
        private SphereCollider _generousCollider;
        private GameObject _activeSmoke;
        private float _splineLength;
        private float _distanceAlongSpline;
        private int _pingPongDir = 1;
        private Vector3 _lastTangent;
        private float _currentBankAngle;
        private float _hoverPhase;
        private bool _hasHitGround;
        private bool _hasSpawnedCrashExplosion;
        private Transform _chaseTarget;
        private float _nextRocketTime;
        private float _nextWaypointPickTime;
        private float _orbitAngle;
        private float _orbitDir;
        private float _damageJukeBoost;
        private float _flightTime;

        // Looped curved flight state
        private float _loopT;
        private float _loopLength;
        private float _loopSpeedScale = 1f;
        private float _prevLoopSpeed;
        private float _currentPitchAngle;
        private bool _loopInitialized;
        private const int LoopLengthSamples = 256;

        // Chase steering / attack telegraph state
        private Vector3 _chaseVelocity;
        private float _prevChaseSpeed;
        private float _telegraphTimer;
        private bool _isTelegraphing;
        private GameObject _telegraphIndicator;
        private Renderer _telegraphRenderer;
        private Material _telegraphMaterial;

        [Header("Fair Fight Timing")]
        [Tooltip("Spline targets cannot escape (fail the mission) before this many seconds of active flight; they turn back instead.")]
        [SerializeField, Min(0f)] private float minEscapeSeconds = 60f;

        private static float _lastGlobalDroneRocketTime = -10f;
        private const float GlobalMinDroneVolleyGap = 3.4f;
        private static Material _sharedRocketBodyMat;
        private static Material _sharedRocketTrailMat;

        public string TargetDisplayName => targetDisplayName;
        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; }
        public bool IsDefeated { get; private set; }
        public bool HasEscaped { get; private set; }
        public bool IsCrashing => IsDefeated && !_hasHitGround;
        public bool HasImpactedGround => _hasHitGround;
        public float ProgressNormalized => _splineLength > 0.01f ? Mathf.Clamp01(_distanceAlongSpline / _splineLength) : 0f;

        /// <summary>Current flight speed (cruise speed on the route, chase speed while pursuing).</summary>
        public float CurrentSpeed
        {
            get
            {
                if (movementMode == AirMovementMode.ChasePlayer)
                    return chaseSpeed * (_isTelegraphing ? telegraphSlowFactor : 1f);
                if (useLoopedFlightPath && HasValidLoop())
                    return speed * _loopSpeedScale;
                return speed;
            }
        }

        public event Action<IMissionTarget> TargetDefeated;
        public event Action<IMissionTarget> TargetEscaped;
        public event Action<DamageInfo> Damaged;

        private void Awake()
        {
            CurrentHealth = maxHealth;
            EnsurePhysicsComponents();
            if (useLoopedFlightPath && HasValidLoop())
                InitializeLoopPosition();
            else
                InitializeSplinePosition();
            _hoverPhase = Random.Range(0f, Mathf.PI * 2f);

            // Randomize drone patrol parameters
            _orbitAngle = Random.Range(0f, 360f);
            _orbitDir = Random.value > 0.5f ? 1f : -1f;
            _nextWaypointPickTime = Time.time + Random.Range(0.5f, randomWaypointInterval);
            // First volley respects the authored fire interval (never the old hard-coded 3.2-8.5 s)
            // so drones do not all open fire at once right after spawn.
            float firstMin = Mathf.Max(0.5f, minFireInterval);
            float firstMax = Mathf.Max(firstMin, maxFireInterval);
            _nextRocketTime = Time.time + Random.Range(firstMin, firstMax);
        }

        private void EnsurePhysicsComponents()
        {
            _rb = GetComponent<Rigidbody>();
            if (!_rb)
                _rb = gameObject.AddComponent<Rigidbody>();

            _rb.isKinematic = true;
            _rb.useGravity = false;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;

            if (generousHitRadius > 0.05f)
            {
                bool hasTriggerOrAssist = false;
                foreach (SphereCollider sc in GetComponents<SphereCollider>())
                {
                    if (sc.radius >= generousHitRadius * 0.9f)
                    {
                        hasTriggerOrAssist = true;
                        _generousCollider = sc;
                        break;
                    }
                }

                if (!hasTriggerOrAssist)
                {
                    _generousCollider = gameObject.AddComponent<SphereCollider>();
                    _generousCollider.radius = generousHitRadius;
                    _generousCollider.isTrigger = false;
                }
            }
            else if (GetComponentInChildren<Collider>() == null)
            {
                SphereCollider fallback = gameObject.AddComponent<SphereCollider>();
                fallback.radius = 1.25f;
            }
        }

        private void InitializeSplinePosition()
        {
            if (!splineContainer || splineContainer.Spline == null)
                return;

            _splineLength = Mathf.Max(0.1f, splineContainer.CalculateLength());
            _distanceAlongSpline = Mathf.Clamp01(startNormalizedT) * _splineLength;
            EvaluateSplinePose(_distanceAlongSpline / _splineLength, immediate: true, deltaTime: 0.016f);
        }

        private void Update()
        {
            UpdateRotors(Time.deltaTime);

            if (IsDefeated || HasEscaped)
                return;

            UpdateFlight(Time.deltaTime);
        }

        private void UpdateRotors(float dt)
        {
            if (spinningRotors == null || _hasHitGround)
                return;

            float spinScale = IsDefeated ? 0.35f : 1f;
            for (int i = 0; i < spinningRotors.Length; i++)
            {
                RotorSpinEntry entry = spinningRotors[i];
                if (!entry.rotor)
                    continue;

                Vector3 axis = entry.localAxis.sqrMagnitude > 0.001f ? entry.localAxis.normalized : Vector3.up;
                entry.rotor.Rotate(axis, entry.degreesPerSecond * spinScale * dt, Space.Self);
            }
        }

        private void UpdateFlight(float dt)
        {
            if (movementMode == AirMovementMode.ChasePlayer)
            {
                UpdateChase(dt);
                return;
            }

            if (useLoopedFlightPath && HasValidLoop())
            {
                UpdateLoopedFlight(dt);
                return;
            }

            if (!splineContainer || splineContainer.Spline == null || _splineLength <= 0.01f)
            {
                if (movementMode == AirMovementMode.HoverPatrol)
                {
                    float bob = Mathf.Sin(Time.time * hoverBobFrequency + _hoverPhase) * hoverBobAmplitude * dt;
                    transform.position += Vector3.up * bob;
                }
                return;
            }

            if (movementMode == AirMovementMode.HoverPatrol && hoverPingPong)
            {
                _distanceAlongSpline += speed * _pingPongDir * dt;
                if (_distanceAlongSpline >= _splineLength)
                {
                    _distanceAlongSpline = _splineLength;
                    _pingPongDir = -1;
                }
                else if (_distanceAlongSpline <= 0f)
                {
                    _distanceAlongSpline = 0f;
                    _pingPongDir = 1;
                }
            }
            else
            {
                _flightTime += dt;
                _distanceAlongSpline += speed * _pingPongDir * dt;
                if (_distanceAlongSpline >= _splineLength)
                {
                    // A spline target may only escape once it has actually been in play for
                    // minEscapeSeconds; before that it turns around and keeps fighting (this is
                    // what turned the L4 helicopter into an 11-second fail timer).
                    if (endOfPathBehavior == AirEndBehavior.Loop)
                    {
                        _distanceAlongSpline %= _splineLength;
                    }
                    else if (_flightTime < minEscapeSeconds)
                    {
                        _distanceAlongSpline = _splineLength;
                        _pingPongDir = -1;
                    }
                    else
                    {
                        _distanceAlongSpline = _splineLength;
                        EvaluateSplinePose(1f, immediate: false, dt);
                        TriggerEscaped();
                        return;
                    }
                }
                else if (_distanceAlongSpline <= 0f)
                {
                    _distanceAlongSpline = 0f;
                    _pingPongDir = 1;
                }
            }

            float t = Mathf.Clamp01(_distanceAlongSpline / _splineLength);
            EvaluateSplinePose(t, immediate: false, dt);
        }

        private void EvaluateSplinePose(float t, bool immediate, float deltaTime)
        {
            splineContainer.Evaluate(t, out float3 pos, out float3 tangent, out float3 up);
            Vector3 worldPos = pos;

            if (movementMode == AirMovementMode.HoverPatrol && hoverBobAmplitude > 0.001f)
            {
                worldPos.y += Mathf.Sin(Time.time * hoverBobFrequency + _hoverPhase) * hoverBobAmplitude;
            }

            // Apply evasion juke based on damage taken
            if (evasionAmplitude > 0.01f)
            {
                float time = Time.time * evasionFrequency;
                float sideOffset = Mathf.Sin(time) * evasionAmplitude * 0.5f;
                float upOffset = Mathf.Cos(time * 1.3f) * evasionAmplitude * 0.4f;

                // Add decayed damage juke boost on top
                if (_damageJukeBoost > 0.01f)
                {
                    float jukeTime = Time.time * 8f;
                    worldPos.x += Mathf.Sin(jukeTime) * _damageJukeBoost * 1.5f;
                    worldPos.z += Mathf.Cos(jukeTime) * _damageJukeBoost * 1.5f;
                    worldPos.y += Mathf.Sin(jukeTime * 1.7f) * _damageJukeBoost * 0.8f;
                    _damageJukeBoost = Mathf.MoveTowards(_damageJukeBoost, 0f, deltaTime * 2f);
                }

                worldPos.x += sideOffset;
                worldPos.y += upOffset;
            }

            transform.position = worldPos;

            Vector3 fwd = new Vector3(tangent.x, tangent.y, tangent.z);
            if (fwd.sqrMagnitude < 0.0001f)
                return;

            fwd.Normalize();

            // Orientation must follow the actual travel direction along the spline.
            // When the route ping-pongs (dir < 0) the nose has to face the reverse
            // tangent instead of pointing forward while flying backwards.
            if (_pingPongDir < 0)
                fwd = -fwd;

            if (!alignToSplineTangent)
                return;

            Vector3 upVec = new Vector3(up.x, up.y, up.z);
            if (upVec.sqrMagnitude < 0.001f)
                upVec = Vector3.up;

            float yawRate = ComputeYawRate(_lastTangent, fwd, deltaTime);
            ApplyAircraftOrientation(fwd, upVec, yawRate, 0f, immediate, deltaTime);
        }

        private bool HasValidLoop()
        {
            return loopWaypoints != null && loopWaypoints.Length >= 3;
        }

        private void InitializeLoopPosition()
        {
            _loopLength = Mathf.Max(1f, ComputeLoopLength());
            _splineLength = _loopLength;
            _loopT = Mathf.Repeat(startNormalizedT, 1f);
            _distanceAlongSpline = _loopT * _splineLength;
            _loopSpeedScale = 1f;
            _prevLoopSpeed = speed;
            _currentPitchAngle = 0f;
            _currentBankAngle = 0f;
            _lastTangent = SampleLoopTangent(_loopT);
            _loopInitialized = true;

            transform.position = SampleLoop(_loopT);
            Quaternion rot = Quaternion.LookRotation(_lastTangent, Vector3.up) * Quaternion.Euler(modelForwardOffsetEuler);
            transform.rotation = rot;
        }

        private float ComputeLoopLength()
        {
            float length = 0f;
            Vector3 prev = SampleLoop(0f);
            for (int i = 1; i <= LoopLengthSamples; i++)
            {
                Vector3 cur = SampleLoop(i / (float)LoopLengthSamples);
                length += Vector3.Distance(prev, cur);
                prev = cur;
            }
            return length;
        }

        private Vector3 SampleLoop(float t)
        {
            int n = loopWaypoints.Length;
            float f = Mathf.Repeat(t, 1f) * n;
            int seg = Mathf.FloorToInt(f) % n;
            float u = f - Mathf.Floor(f);

            Vector3 p0 = loopWaypoints[(seg - 1 + n) % n];
            Vector3 p1 = loopWaypoints[seg % n];
            Vector3 p2 = loopWaypoints[(seg + 1) % n];
            Vector3 p3 = loopWaypoints[(seg + 2) % n];

            float u2 = u * u;
            float u3 = u2 * u;
            return 0.5f * ((2f * p1) + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
        }

        private Vector3 SampleLoopTangent(float t)
        {
            const float eps = 0.002f;
            Vector3 tangent = SampleLoop(t + eps) - SampleLoop(t - eps);
            if (tangent.sqrMagnitude < 1e-6f)
                return _lastTangent.sqrMagnitude > 0.01f ? _lastTangent.normalized : Vector3.forward;
            return tangent.normalized;
        }

        private void UpdateLoopedFlight(float dt)
        {
            if (!_loopInitialized)
                InitializeLoopPosition();

            _flightTime += dt;
            float t = Mathf.Repeat(_loopT, 1f);

            // Smooth slowdown window: speed eases down to loopSlowdownSpeedFactor near the
            // configured lap position and back up, giving the player a predictable 1-2 s
            // aiming window every lap while the helicopter keeps flying forward.
            float delta = Mathf.Abs(Mathf.DeltaAngle(t * 360f, loopSlowdownCenterT * 360f)) / 180f;
            float w = Mathf.Clamp01(1f - delta / Mathf.Max(0.0001f, loopSlowdownHalfWidth));
            float slowWeight = w * w * (3f - 2f * w);
            float targetScale = Mathf.Lerp(1f, loopSlowdownSpeedFactor, slowWeight);
            _loopSpeedScale = Mathf.MoveTowards(_loopSpeedScale, targetScale, loopSpeedChangeRate * dt);

            float currentSpeed = speed * _loopSpeedScale;
            float step = currentSpeed * dt;
            _loopT = Mathf.Repeat(_loopT + (step / _loopLength), 1f);
            _distanceAlongSpline = _loopT * _splineLength;

            Vector3 worldPos = SampleLoop(_loopT);
            transform.position = worldPos;

            Vector3 tangent = SampleLoopTangent(_loopT);
            float yawRate = ComputeYawRate(_lastTangent, tangent, dt);

            // Convert forward acceleration into a gentle nose-down / nose-up pitch.
            float accel = dt > 0.0001f ? (currentSpeed - _prevLoopSpeed) / dt : 0f;
            _prevLoopSpeed = currentSpeed;
            float targetPitch = Mathf.Clamp(accel * pitchSensitivity, -maxPitchAngle, maxPitchAngle);

            ApplyAircraftOrientation(tangent, Vector3.up, yawRate, targetPitch, false, dt);
        }

        private float ComputeYawRate(Vector3 prevDir, Vector3 currDir, float dt)
        {
            if (dt <= 0.0001f || prevDir.sqrMagnitude < 0.01f || currDir.sqrMagnitude < 0.01f)
                return 0f;

            Vector3 prevFlat = new Vector3(prevDir.x, 0f, prevDir.z);
            Vector3 currFlat = new Vector3(currDir.x, 0f, currDir.z);
            if (prevFlat.sqrMagnitude < 0.0001f || currFlat.sqrMagnitude < 0.0001f)
                return 0f;

            return Vector3.SignedAngle(prevFlat.normalized, currFlat.normalized, Vector3.up) / dt;
        }

        private void ApplyAircraftOrientation(Vector3 forward, Vector3 upHint, float yawRateDegPerSec, float targetPitchDeg, bool immediate, float dt)
        {
            if (forward.sqrMagnitude < 0.0001f)
                return;

            forward.Normalize();
            if (upHint.sqrMagnitude < 0.001f)
                upHint = Vector3.up;
            upHint.Normalize();

            float targetBank = Mathf.Clamp(-yawRateDegPerSec * bankSensitivity * 0.6f, -maxBankAngle, maxBankAngle);
            _lastTangent = forward;

            float blend = immediate ? 1f : 1f - Mathf.Exp(-turnSmoothSpeed * dt);
            _currentBankAngle = immediate ? targetBank : Mathf.Lerp(_currentBankAngle, targetBank, blend);
            _currentPitchAngle = immediate ? targetPitchDeg : Mathf.Lerp(_currentPitchAngle, targetPitchDeg, blend);

            Quaternion baseRot = Quaternion.LookRotation(forward, upHint);
            Quaternion bankRot = Quaternion.AngleAxis(_currentBankAngle, Vector3.forward);
            Quaternion pitchRot = Quaternion.AngleAxis(_currentPitchAngle, Vector3.right);
            Quaternion modelOffset = Quaternion.Euler(modelForwardOffsetEuler);
            Quaternion targetRot = baseRot * bankRot * pitchRot * modelOffset;

            transform.rotation = immediate
                ? targetRot
                : Quaternion.Slerp(transform.rotation, targetRot, blend);
        }

        private void UpdateChase(float dt)
        {
            if (!_chaseTarget)
            {
                PlayerMotor motor = FindAnyObjectByType<PlayerMotor>();
                if (motor)
                    _chaseTarget = motor.transform;
                if (!_chaseTarget)
                    return;
            }

            Vector3 targetPos = _chaseTarget.position + Vector3.up * 1.1f;
            Vector3 toTarget = targetPos - transform.position;
            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
            float flatDistance = flat.magnitude;
            Vector3 approach = flatDistance > 0.01f ? flat / flatDistance : transform.forward;

            // Pick new orbit direction periodically; the weave itself is phase-continuous so
            // there is no sudden anchor jump or stutter when the timer fires.
            if (Time.time >= _nextWaypointPickTime)
            {
                _orbitDir = -_orbitDir;
                _nextWaypointPickTime = Time.time + randomWaypointInterval * Random.Range(0.8f, 1.25f);
            }

            // Smooth, readable strafing arc around the hold anchor
            float phase = Time.time * chaseWeaveFrequency + _hoverPhase;
            Vector3 side = Vector3.Cross(Vector3.up, approach).normalized;
            float weave = Mathf.Sin(phase) * chaseWeaveAmplitude
                          + Mathf.Sin(phase * 0.5f + 1.3f) * (chaseWeaveAmplitude * 0.2f);
            float vertical = chaseHeightOffset + Mathf.Sin(phase * 0.8f + _hoverPhase) * 1.1f;

            Vector3 holdAnchor = targetPos - approach * chasePreferredDistance + side * weave + Vector3.up * vertical;

            bool telegraphing = _isTelegraphing;
            float speedMultiplier = telegraphing ? telegraphSlowFactor : 1f;

            // Proportional steering toward the anchor gives gentle deceleration into the hold
            // point instead of hard ClampMagnitude snaps.
            Vector3 toAnchor = holdAnchor - transform.position;
            Vector3 desiredVelocity = Vector3.ClampMagnitude(toAnchor * 1.6f, chaseSpeed * speedMultiplier);

            float steerRate = chaseSteerResponse * (telegraphing ? 1.6f : 1f);
            float blend = 1f - Mathf.Exp(-steerRate * dt);
            _chaseVelocity = Vector3.Lerp(_chaseVelocity, desiredVelocity, blend);
            transform.position += _chaseVelocity * dt;

            // Face travel direction; while hovering in the telegraph window, aim at the player.
            Vector3 faceDir = telegraphing && _chaseVelocity.sqrMagnitude < 0.36f
                ? (targetPos - transform.position)
                : _chaseVelocity;
            if (faceDir.sqrMagnitude < 0.01f)
                faceDir = _lastTangent;
            faceDir.y = 0f;

            float currentSpeed = _chaseVelocity.magnitude;
            float accel = dt > 0.0001f ? (currentSpeed - _prevChaseSpeed) / dt : 0f;
            _prevChaseSpeed = currentSpeed;
            float targetPitch = Mathf.Clamp(accel * pitchSensitivity, -maxPitchAngle, maxPitchAngle);

            if (faceDir.sqrMagnitude > 0.0001f)
            {
                Vector3 newDir = faceDir.normalized;
                float yawRate = ComputeYawRate(_lastTangent, newDir, dt);
                ApplyAircraftOrientation(newDir, Vector3.up, yawRate, targetPitch, false, dt);
            }

            if (telegraphing)
            {
                _telegraphTimer -= dt;
                UpdateTelegraphVisual();
                if (_telegraphTimer <= 0f)
                {
                    EndAttackTelegraph();
                    if (_chaseTarget && (!requireLineOfSightToFire || HasClearLineOfSightToPlayer()))
                        FireDroneRocket();
                    _nextRocketTime = Time.time + Random.Range(minFireInterval, maxFireInterval);
                }
            }
            else if (Time.time >= _nextRocketTime && Time.time >= _lastGlobalDroneRocketTime + GlobalMinDroneVolleyGap && flatDistance < 48f)
            {
                if (!requireLineOfSightToFire || HasClearLineOfSightToPlayer())
                    BeginAttackTelegraph();
            }
        }

        private void BeginAttackTelegraph()
        {
            if (_isTelegraphing)
                return;

            _isTelegraphing = true;
            _telegraphTimer = attackTelegraphDuration;
            _orbitDir = -_orbitDir;

            // Visual telegraph: glowing charge orb at the drone's nose while it slows and aims.
            if (!_telegraphIndicator)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (shader)
                {
                    _telegraphMaterial = new Material(shader);
                    _telegraphMaterial.color = telegraphGlowColor;
                    if (_telegraphMaterial.HasProperty("_BaseColor"))
                        _telegraphMaterial.SetColor("_BaseColor", telegraphGlowColor);

                    GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    glow.name = "AttackTelegraphGlow";
                    Collider col = glow.GetComponent<Collider>();
                    if (col)
                        Destroy(col);
                    glow.transform.SetParent(transform, false);
                    glow.transform.localPosition = new Vector3(0f, 0f, 1.3f);
                    glow.transform.localScale = Vector3.one * 0.12f;

                    _telegraphRenderer = glow.GetComponent<Renderer>();
                    if (_telegraphRenderer)
                    {
                        _telegraphRenderer.sharedMaterial = _telegraphMaterial;
                        _telegraphRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        _telegraphRenderer.receiveShadows = false;
                    }

                    _telegraphIndicator = glow;
                }
            }

            if (_telegraphIndicator)
                _telegraphIndicator.SetActive(true);

            // Audio telegraph: rising warning beep so the player hears the attack wind-up.
            if (AudioManager.Instance)
            {
                AudioClip cue = AudioManager.Instance.MineBeepClip;
                if (!cue)
                    cue = AudioManager.Instance.RpgLaunchClip;
                if (cue)
                    AudioManager.Instance.PlayAt(cue, transform.position, 0.85f, 0.02f, 0.8f);
            }
        }

        private void UpdateTelegraphVisual()
        {
            if (!_telegraphIndicator || !_telegraphRenderer || !_telegraphMaterial)
                return;

            float progress = attackTelegraphDuration > 0.001f
                ? Mathf.Clamp01(1f - _telegraphTimer / attackTelegraphDuration)
                : 1f;
            float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 28f);
            float scale = Mathf.Lerp(0.15f, 0.55f, progress) * pulse;
            _telegraphIndicator.transform.localScale = Vector3.one * scale;

            Color c = Color.Lerp(telegraphGlowColor, Color.white, progress * 0.65f);
            _telegraphMaterial.color = c;
            if (_telegraphMaterial.HasProperty("_BaseColor"))
                _telegraphMaterial.SetColor("_BaseColor", c);
        }

        private void EndAttackTelegraph()
        {
            _isTelegraphing = false;
            _telegraphTimer = 0f;
            if (_telegraphIndicator)
                _telegraphIndicator.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_telegraphMaterial)
                Destroy(_telegraphMaterial);
        }

        private bool HasClearLineOfSightToPlayer()
        {
            if (!_chaseTarget)
                return false;

            Vector3 dronePos = transform.position + Vector3.up * 0.5f;
            Vector3 playerPos = _chaseTarget.position + Vector3.up * 1f;
            Vector3 direction = playerPos - dronePos;
            float distance = direction.magnitude;

            if (distance <= 0.001f)
                return true;

            direction /= distance;

            RaycastHit[] hits = Physics.RaycastAll(dronePos, direction, distance, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                Collider hitCollider = hits[i].collider;
                if (!hitCollider)
                    continue;

                if (hitCollider.transform.IsChildOf(transform))
                    continue;

                if (hitCollider.GetComponentInParent<AirTarget>() != null)
                    continue;

                // First non-drone hit determines LOS
                return hitCollider.transform.IsChildOf(_chaseTarget);
            }

            return true;
        }

        private static Material GetSharedRocketBodyMaterial()
        {
            if (!_sharedRocketBodyMat)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");
                if (shader)
                {
                    _sharedRocketBodyMat = new Material(shader);
                    Color hot = new Color(1f, 0.45f, 0.12f, 1f);
                    if (_sharedRocketBodyMat.HasProperty("_BaseColor"))
                        _sharedRocketBodyMat.SetColor("_BaseColor", hot);
                    if (_sharedRocketBodyMat.HasProperty("_Color"))
                        _sharedRocketBodyMat.SetColor("_Color", hot);
                }
            }

            return _sharedRocketBodyMat;
        }

        private static Material GetSharedRocketTrailMaterial()
        {
            if (!_sharedRocketTrailMat)
            {
                Shader trailShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (trailShader)
                    _sharedRocketTrailMat = new Material(trailShader);
            }

            return _sharedRocketTrailMat;
        }

        private void FireDroneRocket()
        {
            if (!_chaseTarget)
                return;

            Vector3 spawn = transform.position + transform.forward * 1.2f;
            Vector3 aim = _chaseTarget.position + Vector3.up * 1f;
            Vector3 direction = (aim - spawn).sqrMagnitude > 0.01f ? (aim - spawn).normalized : transform.forward;

            GameObject rocketGo = new GameObject("DroneRocket");
            rocketGo.transform.SetPositionAndRotation(spawn, Quaternion.LookRotation(direction, Vector3.up));

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            body.name = "RocketBody";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(rocketGo.transform, false);
            body.transform.localScale = new Vector3(0.22f, 0.22f, 0.5f);
            Renderer renderer = body.GetComponent<Renderer>();
            if (renderer)
            {
                Material bodyMat = GetSharedRocketBodyMaterial();
                if (bodyMat)
                    renderer.sharedMaterial = bodyMat;
            }

            TrailRenderer trail = rocketGo.AddComponent<TrailRenderer>();
            trail.time = 0.35f;
            trail.startWidth = 0.18f;
            trail.endWidth = 0.02f;
            trail.minVertexDistance = 0.05f;
            Material trailMat = GetSharedRocketTrailMaterial();
            if (trailMat)
                trail.sharedMaterial = trailMat;

            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.6f, 0.2f), 0f), new GradientColorKey(new Color(0.4f, 0.38f, 0.35f), 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;

            DroneRocket rocket = rocketGo.AddComponent<DroneRocket>();
            rocket.Launch(_chaseTarget, chaseRocketSpeed, chaseRocketDamage, chaseRocketRadius, gameObject);

            // Subtle 3D launch SFX instead of UI mine beep
            if (AudioManager.Instance && AudioManager.Instance.RpgLaunchClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.RpgLaunchClip, spawn, 0.22f, 0.08f, 0.75f);

            // Update global coordinator
            _lastGlobalDroneRocketTime = Time.time;
        }

        public void SetSpline(SplineContainer container, float normalizedStart = 0f)
        {
            splineContainer = container;
            startNormalizedT = Mathf.Clamp01(normalizedStart);
            InitializeSplinePosition();
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDefeated || HasEscaped)
                return;

            float mult = info.Type switch
            {
                DamageType.Bullet => bulletMultiplier,
                DamageType.Rocket => rocketMultiplier,
                DamageType.Explosion => explosionMultiplier,
                _ => 1f
            };

            float finalDamage = Mathf.Max(0f, info.Amount * mult);
            if (finalDamage <= 0.01f)
                return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - finalDamage);
            Damaged?.Invoke(info);

            if (info.HitPoint.sqrMagnitude > 0.01f)
                ImpactVfxSpawner.SpawnImpact(info.HitPoint, info.HitNormal.sqrMagnitude > 0.001f ? info.HitNormal : Vector3.up, ImpactSurface.Metal);
            ProceduralCombatAudio.PlayHitmarker(false, CurrentHealth <= 0f);

            // Start light damage smoke once below 50% HP so wounded aircraft stay readable in the sky.
            if (CurrentHealth > 0f && CurrentHealth <= maxHealth * 0.5f && !_activeSmoke && wreckSmokeVfxPrefab)
                _activeSmoke = Instantiate(wreckSmokeVfxPrefab, transform.position, Quaternion.identity, transform);

            // Apply damage juke boost for evasive maneuvers
            if (evasionAmplitude > 0.01f)
            {
                _damageJukeBoost = Mathf.Max(_damageJukeBoost, 2.5f);
            }

            if (CurrentHealth <= 0f)
                BeginCrash(info);
        }

        private void BeginCrash(DamageInfo fatalInfo)
        {
            if (IsDefeated)
                return;

            IsDefeated = true;
            EndAttackTelegraph();

            if (_rb)
            {
                _rb.isKinematic = false;
                _rb.useGravity = true;

                Vector3 forwardCarry = (_lastTangent.sqrMagnitude > 0.01f ? _lastTangent.normalized : transform.forward) * Mathf.Clamp(speed * 0.45f, 3f, 16f);
                Vector3 hitPush = fatalInfo.Direction.sqrMagnitude > 0.01f
                    ? fatalInfo.Direction.normalized * (fatalInfo.Type == DamageType.Rocket || fatalInfo.Type == DamageType.Explosion ? 7f : 3f)
                    : Vector3.zero;
                _rb.linearVelocity = forwardCarry + hitPush + Vector3.down * 2.5f;

                Vector3 torque = new Vector3(
                    Random.Range(-0.4f, 0.7f),
                    Random.Range(-1f, 1f),
                    Random.Range(-1f, 1f)).normalized * crashSpinTorque * Mathf.Deg2Rad;
                _rb.AddTorque(torque, ForceMode.VelocityChange);
            }

            if (wreckSmokeVfxPrefab)
            {
                _activeSmoke = Instantiate(wreckSmokeVfxPrefab, transform.position, Quaternion.identity, transform);
            }

            if (crashCameraShakeIntensity > 0f && crashCameraShakeDuration > 0f)
            {
                CameraModeController camCtrl = FindAnyObjectByType<CameraModeController>();
                if (camCtrl)
                    camCtrl.AddExplosionShake(crashCameraShakeIntensity * 0.45f, crashCameraShakeDuration * 0.65f);
            }

            TargetDefeated?.Invoke(this);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsDefeated || _hasHitGround)
                return;

            // Ignore player projectiles / other aircraft collisions until hitting terrain or solid world geometry.
            if (collision.collider && collision.collider.GetComponentInParent<AirTarget>())
                return;

            _hasHitGround = true;
            TriggerGroundImpact(collision.contacts.Length > 0 ? collision.contacts[0].point : transform.position);
        }

        private void TriggerGroundImpact(Vector3 point)
        {
            if (_hasSpawnedCrashExplosion)
                return;

            _hasSpawnedCrashExplosion = true;

            if (crashExplosionVfxPrefab)
                Instantiate(crashExplosionVfxPrefab, point + Vector3.up * 0.35f, Quaternion.identity);

            ImpactVfxSpawner.SpawnBlastScorch(point, 3.6f);
            ImpactVfxSpawner.SpawnBlastShockwave(point, 10f);

            if (AudioManager.Instance && AudioManager.Instance.ExplosionClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.ExplosionClip, point, 0.95f, 0.06f, 0.85f);

            if (crashCameraShakeIntensity > 0f && crashCameraShakeDuration > 0f)
            {
                CameraModeController camCtrl = FindAnyObjectByType<CameraModeController>();
                if (camCtrl)
                    camCtrl.AddExplosionShake(crashCameraShakeIntensity, crashCameraShakeDuration);
            }

            Destroy(gameObject, crashDestroyDelayAfterImpact);
        }

        private void TriggerEscaped()
        {
            if (IsDefeated || HasEscaped)
                return;

            HasEscaped = true;
            TargetEscaped?.Invoke(this);
        }
    }
}
