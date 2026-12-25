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

        [Header("Opt-In Spline/Loop Telegraphed Air Attack")]
        [SerializeField] private bool enableSplineOrLoopAirAttack = false;
        [SerializeField, Min(1f)] private float airAttackInterval = 7.5f;
        [SerializeField, Min(0.2f)] private float airTelegraphDuration = 1.35f;
        [SerializeField, Min(1f)] private float airAttackDamage = 5.5f;
        [SerializeField, Min(1)] private int airAttackBurstShots = 3;
        [SerializeField, Min(1f)] private float airAttackSuppressionThreshold = 25f;
        [SerializeField, Min(10f)] private float airAttackRange = 220f;
        [SerializeField] private string airAttackThreatBanner = "HAVA SALDIRISI GELİYOR · SİPER AL";

        private Rigidbody _rb;
        private SphereCollider _generousCollider;
        private GameObject _activeSmoke;
        private float _splineLength;
        private float _distanceAlongSpline;
        private int _pingPongDir = 1;
        private Vector3 _lastTangent;
        private float _currentBankAngle;
        private float _hoverPhase;
        private float _hoverBaseY;
        private bool _hoverBaseYCaptured;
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
        private float _telegraphDamageTaken;
        private float _nextSplineAirAttackAt;
        private GameObject _telegraphIndicator;
        private Renderer _telegraphRenderer;
        private Material _telegraphMaterial;
        private Light _damageFireLight;
        private float _damageFirePhase;
        private ParticleSystem _stageSmokePs;
        private Material _stageSmokeMat;
        private LineRenderer _airTracer;
        private Material _airTracerMat;
        private float _airTracerHideAt;
        private MissionSequenceController _sequence;
        private MissionPresentationController _presentation;
        private MissionManager _missionManager;
        private HealthComponent _playerHealth;

        [Header("Fair Fight Timing")]
        [Tooltip("Spline targets cannot escape (fail the mission) before this many seconds of active flight; they turn back instead.")]
        [SerializeField, Min(0f)] private float minEscapeSeconds = 60f;

        private static float _lastGlobalDroneRocketTime = -10f;
        private const float GlobalMinDroneVolleyGap = 3.4f;
        private static Material _sharedRocketBodyMat;
        private static Material _sharedRocketTrailMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _lastGlobalDroneRocketTime = -10f;
            _sharedRocketBodyMat = null;
            _sharedRocketTrailMat = null;
        }

        public string TargetDisplayName => targetDisplayName;
        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; }
        public bool IsDefeated { get; private set; }
        public bool HasEscaped { get; private set; }
        public bool IsCrashing => IsDefeated && !_hasHitGround;
        public bool HasImpactedGround => _hasHitGround;
        public int DamageStage { get; private set; }
        public bool IsTelegraphing => _isTelegraphing;
        public int TelegraphCount { get; private set; }
        public int AttacksFiredCount { get; private set; }
        public bool WasAttackSuppressed { get; private set; }
        public float ProgressNormalized => _splineLength > 0.01f ? Mathf.Clamp01(_distanceAlongSpline / _splineLength) : 0f;

        public void ConfigureAirCombat(bool enableAirAttack, float interval, float telegraphSec,
            float damage, int burstShots, float suppressionThreshold, float range = 220f,
            string threatBanner = null)
        {
            enableSplineOrLoopAirAttack = enableAirAttack;
            airAttackInterval = Mathf.Max(1f, interval);
            airTelegraphDuration = Mathf.Max(0.2f, telegraphSec);
            airAttackDamage = Mathf.Max(0.5f, damage);
            airAttackBurstShots = Mathf.Max(1, burstShots);
            airAttackSuppressionThreshold = Mathf.Max(1f, suppressionThreshold);
            airAttackRange = Mathf.Max(10f, range);
            if (!string.IsNullOrEmpty(threatBanner)) airAttackThreatBanner = threatBanner;
            _nextSplineAirAttackAt = Time.time + UnityEngine.Random.Range(airAttackInterval * 0.55f, airAttackInterval);
        }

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
            _sequence = FindAnyObjectByType<MissionSequenceController>();
            _presentation = FindAnyObjectByType<MissionPresentationController>();
            _missionManager = FindAnyObjectByType<MissionManager>();
            if (useLoopedFlightPath && HasValidLoop())
                InitializeLoopPosition();
            else
                InitializeSplinePosition();
            _hoverPhase = Random.Range(0f, Mathf.PI * 2f);
            _hoverBaseY = transform.position.y;
            _hoverBaseYCaptured = true;

            // Randomize drone patrol parameters
            _orbitAngle = Random.Range(0f, 360f);
            _orbitDir = Random.value > 0.5f ? 1f : -1f;
            _nextWaypointPickTime = Time.time + Random.Range(0.5f, randomWaypointInterval);
            // First volley respects the authored fire interval (never the old hard-coded 3.2-8.5 s)
            // so drones do not all open fire at once right after spawn.
            float firstMin = Mathf.Max(0.5f, minFireInterval);
            float firstMax = Mathf.Max(firstMin, maxFireInterval);
            _nextRocketTime = Time.time + Random.Range(firstMin, firstMax);
            _nextSplineAirAttackAt = Time.time + Random.Range(airAttackInterval * 0.55f, airAttackInterval);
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
            UpdateDamageFireFlicker();
            if (_airTracer && _airTracer.enabled && Time.time >= _airTracerHideAt)
                _airTracer.enabled = false;

            if (IsDefeated || HasEscaped)
                return;

            UpdateFlight(Time.deltaTime);
            if (movementMode != AirMovementMode.ChasePlayer && enableSplineOrLoopAirAttack)
                UpdateSplineOrLoopAirAttack(Time.deltaTime);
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
                    if (!_hoverBaseYCaptured)
                    {
                        _hoverBaseY = transform.position.y;
                        _hoverBaseYCaptured = true;
                    }
                    Vector3 p = transform.position;
                    p.y = _hoverBaseY + Mathf.Sin(Time.time * hoverBobFrequency + _hoverPhase) * hoverBobAmplitude;
                    transform.position = p;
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
                {
                    _chaseTarget = motor.transform;
                    _playerHealth = motor.GetComponent<HealthComponent>();
                }
                if (!_chaseTarget)
                    return;
            }
            if (!_playerHealth)
                _playerHealth = _chaseTarget.GetComponent<HealthComponent>();
            if (!_missionManager)
                _missionManager = FindAnyObjectByType<MissionManager>();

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

            bool combatBlocked = (_sequence && _sequence.IsObserveOrBriefingActive)
                                 || (_playerHealth && _playerHealth.IsDead)
                                 || (_missionManager && _missionManager.State != MissionState.InProgress);

            if (telegraphing)
            {
                if (combatBlocked)
                {
                    EndAttackTelegraph();
                }
                else
                {
                    _telegraphTimer -= dt;
                    UpdateTelegraphVisual();
                    if (_telegraphTimer <= 0f)
                    {
                        EndAttackTelegraph();
                        if (_chaseTarget && (!requireLineOfSightToFire || HasClearLineOfSightToPlayer()))
                        {
                            AttacksFiredCount++;
                            FireDroneRocket();
                        }
                        _nextRocketTime = Time.time + Random.Range(minFireInterval, maxFireInterval);
                    }
                }
            }
            else if (!combatBlocked &&
                     Time.time >= _nextRocketTime && Time.time >= _lastGlobalDroneRocketTime + GlobalMinDroneVolleyGap && flatDistance < 48f)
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
            _telegraphDamageTaken = 0f;
            TelegraphCount++;
            _telegraphTimer = movementMode == AirMovementMode.ChasePlayer ? attackTelegraphDuration : airTelegraphDuration;
            _orbitDir = -_orbitDir;

            // Visual telegraph: glowing charge orb at the aircraft nose while it winds up its attack.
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

            // Audio + HUD telegraph warning
            ProceduralCombatAudio.PlayAirTelegraphTone();
            if (!_presentation) _presentation = FindAnyObjectByType<MissionPresentationController>();
            string banner = movementMode == AirMovementMode.ChasePlayer
                ? "DRONE ROKET KİLİDİ · SİPER AL"
                : airAttackThreatBanner;
            _presentation?.ShowThreat(0.95f, banner, Mathf.Max(1.0f, _telegraphTimer));

            if (AudioManager.Instance)
            {
                AudioClip cue = AudioManager.Instance.MineBeepClip;
                if (!cue)
                    cue = AudioManager.Instance.RpgLaunchClip;
                if (cue)
                    AudioManager.Instance.PlayAt(cue, transform.position, 0.72f, 0.02f, 0.8f);
            }
        }

        private void UpdateSplineOrLoopAirAttack(float dt)
        {
            if (!_sequence) _sequence = FindAnyObjectByType<MissionSequenceController>();
            if (!_missionManager) _missionManager = FindAnyObjectByType<MissionManager>();
            if ((_sequence && _sequence.IsObserveOrBriefingActive) ||
                (_missionManager && _missionManager.State != MissionState.InProgress))
            {
                if (_isTelegraphing) EndAttackTelegraph();
                return;
            }

            if (!_chaseTarget)
            {
                PlayerMotor motor = FindAnyObjectByType<PlayerMotor>();
                if (motor)
                {
                    _chaseTarget = motor.transform;
                    _playerHealth = motor.GetComponent<HealthComponent>();
                }
                if (!_chaseTarget) return;
            }
            if (_playerHealth && _playerHealth.IsDead)
            {
                if (_isTelegraphing) EndAttackTelegraph();
                return;
            }

            float dist = Vector3.Distance(transform.position, _chaseTarget.position);
            if (_isTelegraphing)
            {
                _telegraphTimer -= dt;
                UpdateTelegraphVisual();
                if (_telegraphTimer <= 0f)
                {
                    EndAttackTelegraph();
                    FireSplineAirAttackBurst();
                    _nextSplineAirAttackAt = Time.time + airAttackInterval;
                }
            }
            else if (Time.time >= _nextSplineAirAttackAt && dist <= airAttackRange)
            {
                BeginAttackTelegraph();
            }
        }

        private void FireSplineAirAttackBurst()
        {
            if (!_chaseTarget) return;
            Vector3 origin = transform.position + transform.forward * 1.4f + Vector3.down * 0.5f;
            Vector3 target = _chaseTarget.position + Vector3.up * 1.1f;
            Vector3 dir = (target - origin).normalized;
            float dist = Vector3.Distance(origin, target);
            Vector3 end = target;

            RaycastHit[] hits = Physics.RaycastAll(origin, dir, dist + 6f, ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (!col || col.transform.IsChildOf(transform) || col.GetComponentInParent<AirTarget>() != null) continue;
                end = hits[i].point;
                if (col.transform.IsChildOf(_chaseTarget))
                {
                    if (!_playerHealth) _playerHealth = _chaseTarget.GetComponent<HealthComponent>();
                    _playerHealth?.TakeDamage(new DamageInfo
                    {
                        Amount = airAttackDamage * Mathf.Max(1, airAttackBurstShots) * 0.55f,
                        Type = DamageType.Bullet,
                        Source = gameObject,
                        Victim = _chaseTarget.gameObject,
                        HitPoint = hits[i].point,
                        HitNormal = hits[i].normal,
                        Direction = dir
                    });
                }
                else
                {
                    ImpactVfxSpawner.SpawnImpact(hits[i].point, hits[i].normal, ImpactSurface.Concrete);
                }
                break;
            }

            ShowAirTracer(origin, end);
            AttacksFiredCount++;
            if (AudioManager.Instance && AudioManager.Instance.HmgShotClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.HmgShotClip, origin, 0.58f, 0.08f, 0.72f);
        }

        private void ShowAirTracer(Vector3 start, Vector3 end)
        {
            if (!_airTracer)
            {
                GameObject go = new GameObject("AirAttackTracer");
                go.transform.SetParent(transform, false);
                _airTracer = go.AddComponent<LineRenderer>();
                _airTracer.positionCount = 2;
                _airTracer.startWidth = 0.11f;
                _airTracer.endWidth = 0.04f;
                _airTracer.useWorldSpace = true;
                _airTracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _airTracer.receiveShadows = false;
                Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh)
                {
                    _airTracerMat = new Material(sh) { name = "Proc_AirTracer" };
                    _airTracer.sharedMaterial = _airTracerMat;
                }
                _airTracer.startColor = new Color(1f, 0.85f, 0.25f, 0.95f);
                _airTracer.endColor = new Color(1f, 0.28f, 0.08f, 0.55f);
            }
            _airTracer.SetPosition(0, start);
            _airTracer.SetPosition(1, end);
            _airTracer.enabled = true;
            _airTracerHideAt = Time.time + 0.14f;
        }

        private void UpdateTelegraphVisual()
        {
            if (!_telegraphIndicator || !_telegraphRenderer || !_telegraphMaterial)
                return;

            float dur = movementMode == AirMovementMode.ChasePlayer ? attackTelegraphDuration : airTelegraphDuration;
            float progress = dur > 0.001f
                ? Mathf.Clamp01(1f - _telegraphTimer / dur)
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
            if (_stageSmokeMat)
                Destroy(_stageSmokeMat);
            if (_airTracerMat)
                Destroy(_airTracerMat);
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

            RaycastHit[] hits = Physics.RaycastAll(dronePos, direction, distance, ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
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

            // Suppression check: landing enough damage during telegraph cancels the air attack.
            if (_isTelegraphing && CurrentHealth > 0f)
            {
                _telegraphDamageTaken += finalDamage;
                if (_telegraphDamageTaken >= airAttackSuppressionThreshold)
                {
                    WasAttackSuppressed = true;
                    EndAttackTelegraph();
                    _nextSplineAirAttackAt = Time.time + airAttackInterval * 1.15f;
                    _nextRocketTime = Time.time + Mathf.Max(minFireInterval, 3.5f);
                    if (!_presentation) _presentation = FindAnyObjectByType<MissionPresentationController>();
                    _presentation?.ShowThreat(0.2f, "SALDIRI BASTIRILDI!", 1.4f);
                }
            }

            // Graduated damage stages: Stage 1 (<=65% smoke), Stage 2 (<=35% heavy smoke + fire light)
            UpdateDamageStage();

            // Apply damage juke boost for evasive maneuvers
            if (evasionAmplitude > 0.01f)
            {
                _damageJukeBoost = Mathf.Max(_damageJukeBoost, 2.5f);
            }

            if (CurrentHealth <= 0f)
                BeginCrash(info);
        }

        private void UpdateDamageStage()
        {
            float ratio = maxHealth > 0.01f ? CurrentHealth / maxHealth : 0f;
            if (ratio <= 0f)
            {
                DamageStage = 3;
                return;
            }
            if (ratio <= 0.35f && DamageStage < 2)
            {
                DamageStage = 2;
                EnsureDamageSmoke(heavy: true);
                EnsureDamageFireLight();
            }
            else if (ratio <= 0.65f && DamageStage < 1)
            {
                DamageStage = 1;
                EnsureDamageSmoke(heavy: false);
            }
        }

        private void EnsureDamageSmoke(bool heavy)
        {
            if (!_activeSmoke && wreckSmokeVfxPrefab)
                _activeSmoke = Instantiate(wreckSmokeVfxPrefab, transform.position, Quaternion.identity, transform);

            if (!_stageSmokePs)
            {
                GameObject go = new GameObject("AirDamageSmoke");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.zero;
                _stageSmokePs = go.AddComponent<ParticleSystem>();
                var main = _stageSmokePs.main;
                main.playOnAwake = true;
                main.loop = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 32;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.6f);
                main.gravityModifier = -0.08f;
                var emission = _stageSmokePs.emission;
                emission.enabled = true;
                emission.rateOverTime = heavy ? 22f : 10f;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh)
                {
                    _stageSmokeMat = new Material(sh) { name = "Proc_AirDamageSmoke" };
                    r.sharedMaterial = _stageSmokeMat;
                }
            }
            var mainMod = _stageSmokePs.main;
            mainMod.startColor = heavy ? new Color(0.14f, 0.12f, 0.12f, 0.78f) : new Color(0.38f, 0.36f, 0.36f, 0.55f);
            var em = _stageSmokePs.emission;
            em.rateOverTime = heavy ? 22f : 10f;
        }

        private void EnsureDamageFireLight()
        {
            if (_damageFireLight) return;
            GameObject go = new GameObject("AirDamageFireLight");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            _damageFireLight = go.AddComponent<Light>();
            _damageFireLight.type = LightType.Point;
            _damageFireLight.color = new Color(1f, 0.45f, 0.12f);
            _damageFireLight.range = 10f;
            _damageFireLight.intensity = 4.5f;
            _damageFireLight.shadows = LightShadows.None;
            _damageFirePhase = Random.Range(0f, 6.28f);
        }

        private void UpdateDamageFireFlicker()
        {
            if (!_damageFireLight || !_damageFireLight.enabled) return;
            float flicker = 0.72f + 0.28f * Mathf.Sin(Time.time * 18f + _damageFirePhase);
            _damageFireLight.intensity = (IsDefeated ? 6.0f : 4.2f) * flicker;
        }

        private void BeginCrash(DamageInfo fatalInfo)
        {
            if (IsDefeated)
                return;

            IsDefeated = true;
            DamageStage = 3;
            EndAttackTelegraph();
            EnsureDamageSmoke(heavy: true);
            EnsureDamageFireLight();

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
            EndAttackTelegraph();
            TargetEscaped?.Invoke(this);
        }
    }
}
