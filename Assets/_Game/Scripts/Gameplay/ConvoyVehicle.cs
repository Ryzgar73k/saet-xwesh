using System;
using System.Collections.Generic;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Mission;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace FpsGame.Gameplay
{
    public enum EndOfPathBehavior
    {
        EscapeAndFail = 0,
        Loop = 1
    }

    /// <summary>
    /// Drives one convoy vehicle along a Unity Splines <see cref="SplineContainer"/>
    /// (with optional legacy <see cref="ConvoyWaypointPath"/> fallback).
    /// Implements <see cref="IDamageable"/> (Bullet / Explosion / Rocket) and
    /// <see cref="IMissionTarget"/>, preserving kinematic path follow until destroyed,
    /// clamped blast shove, wreck smoke VFX, and vehicle-to-vehicle ram chain knockouts.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public class ConvoyVehicle : MonoBehaviour, IDamageable, IMissionTarget
    {
        [Header("Identity & Health")]
        [SerializeField] private string targetDisplayName = "Hummer";
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Range(0f, 2f)] private float bulletDamageMultiplier = 0f;
        [SerializeField, Range(0f, 2f)] private float explosionDamageMultiplier = 1f;
        [SerializeField, Range(0f, 2f)] private float rocketDamageMultiplier = 1f;

        [Header("Spline Path (Primary)")]
        [SerializeField] private SplineContainer splinePath;
        [SerializeField] private EndOfPathBehavior endOfPathBehavior = EndOfPathBehavior.EscapeAndFail;
        [SerializeField, Range(0f, 0.99f)] private float startProgressOffset = 0f;

        [Header("Legacy Waypoint Fallback")]
        [SerializeField] private ConvoyWaypointPath waypointPath;

        [Header("Movement & Grounding")]
        [SerializeField, Min(0f)] private float moveSpeed = 5f;
        [Tooltip("Konvoyun hareket etmeye başlamadan önce beklediği süre (oyuncuya mevzilenme zamanı verir).")]
        [SerializeField, Min(0f)] private float departureDelay = 12f;
        [Tooltip("Konvoyun rotayı tamamlaması için garanti edilen en kısa süre (sn). Otomatik hız sınırı uygulanır.")]
        [SerializeField, Min(0f)] private float minRouteSeconds = 55f;
        [SerializeField, Min(1f)] private float turnSpeed = 140f;
        [SerializeField, Min(0.1f)] private float waypointReachThreshold = 1.5f;
        [SerializeField] private float groundSnapOffset = 0.055f;
        [SerializeField] private LayerMask groundMask = ~0;

        [Header("Body & Blast Physics")]
        [SerializeField, Min(1f)] private float vehicleMass = 2500f;
        [SerializeField, Range(0.02f, 1f)] private float blastResponse = 0.65f;
        [SerializeField, Min(0f)] private float maxBlastHorizontalSpeed = 8f;
        [SerializeField, Min(0f)] private float maxBlastVerticalSpeed = 3.4f;
        [SerializeField, Min(0f)] private float blastTorqueStrength = 1.8f;

        [Header("Default Blast Impulse (When Knocked Out via IDamageable)")]
        [SerializeField, Min(0.5f)] private float defaultKnockoutBlastRadius = 8f;
        [SerializeField, Min(0f)] private float defaultKnockoutUpwardImpulse = 11f;
        [SerializeField, Min(0f)] private float defaultKnockoutExplosionForce = 11f;

        [Header("Overtake (pass wrecks on the left)")]
        [Tooltip("How far ahead a knocked-out convoy vehicle is spotted.")]
        [SerializeField, Min(0f)] private float overtakeLookAhead = 26f;
        [Tooltip("Distance travelled past a wreck before easing back into the lane.")]
        [SerializeField, Min(0f)] private float overtakeRejoinBehind = 8f;
        [Tooltip("Extra clearance kept between this vehicle and the wreck while passing.")]
        [SerializeField, Min(0f)] private float overtakeClearance = 3.1f;
        [Tooltip("Maximum sideways offset used while passing.")]
        [SerializeField, Min(0f)] private float overtakeMaxOffset = 6.5f;
        [Tooltip("How fast the vehicle slides into and out of the passing lane (m/s).")]
        [SerializeField, Min(0.1f)] private float overtakeLateralSpeed = 4.5f;
        [Tooltip("A wreck within this sideways distance of the lane counts as blocking.")]
        [SerializeField, Min(0f)] private float overtakeTriggerHalfWidth = 2.6f;

        [Header("Convoy Spacing & Anti-Stack")]
        [SerializeField, Min(4f)] private float minFollowingDistance = 12.5f;
        [SerializeField, Min(6f)] private float brakeDistance = 19.5f;
        [SerializeField, Min(1f)] private float laneCorridorHalfWidth = 3.8f;

        [Header("VFX")]
        [SerializeField] private GameObject wreckSmokePrefab;
        [SerializeField] private Vector3 wreckSmokeLocalOffset = new Vector3(0f, 1.3f, 0.8f);

        private Rigidbody _rigidbody;
        private Collider[] _ownColliders;
        private GameObject _headlightsRoot;
        private AudioSource _engineAudio;
        private ParticleSystem _dustPlume;
        private Material _dustMat;
        private Light _wreckFireLight;
        private float _wreckFireBaseIntensity;
        private float _wreckFirePhase;
        private float _currentHealth;
        private float _splineT;
        private int _waypointIndex;
        private bool _routeComplete;
        private bool _initialized;
        private bool _departureHeld;
        private bool _useSpline;
        private bool _wreckSmokeSpawned;
        private float _lateralOffset;
        private float _targetLateralOffset;
        private float _currentSpeedScale = 1f;

        private static readonly HashSet<ConvoyVehicle> ActiveVehicles = new HashSet<ConvoyVehicle>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveVehicles.Clear();
        }

        public string TargetDisplayName => targetDisplayName;
        public float MaxHealth => maxHealth;
        public float CurrentHealth => _currentHealth;
        public float BulletDamageMultiplier => bulletDamageMultiplier;
        public bool IsHitByBlast { get; private set; }
        public bool IsDefeated => IsHitByBlast;
        public bool HasEscaped { get; private set; }
        public bool IsEngineAudioPlaying => _engineAudio && _engineAudio.isPlaying;
        public bool IsDustPlumeEmitting => _dustPlume && _dustPlume.emission.rateOverTime.constant > 0.1f;
        public bool HasWreckFireLight => _wreckFireLight && _wreckFireLight.enabled;
        public bool RouteComplete => _routeComplete;
        public float SplineProgress => _splineT;
        public float LateralOffset => _lateralOffset;
        public Rigidbody Body => _rigidbody;

        public event Action<ConvoyVehicle> OnBlastHit;
        public event Action<ConvoyVehicle, DamageInfo> OnAttacked;
        public event Action<DamageInfo, float> OnDamaged;
        public event Action<IMissionTarget> TargetDefeated;
        public event Action<IMissionTarget> TargetEscaped;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _ownColliders = GetComponentsInChildren<Collider>(true);
            _currentHealth = Mathf.Max(1f, maxHealth);

            if (_rigidbody && vehicleMass > 0f)
                _rigidbody.mass = Mathf.Max(1f, vehicleMass);

            Transform hl = transform.Find("Hummer_Headlights");
            if (hl) _headlightsRoot = hl.gameObject;

            ConfigureKinematicBody();
        }

        private void OnEnable()
        {
            ActiveVehicles.Add(this);
        }

        private void OnDisable()
        {
            ActiveVehicles.Remove(this);
            StopEngineAudio();
        }

        private void Start()
        {
            if (!_departureConfiguredByScript)
                _departureAt = Time.time + Mathf.Max(0f, departureDelay);
            InitializePath();
            SnapToGround();
            InitializeEngineAudio();
            InitializeDustPlume();
            _initialized = true;
        }

        private void InitializeDustPlume()
        {
            if (_dustPlume) return;
            GameObject go = new GameObject("Hummer_TireDust");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.25f, -2.2f);
            _dustPlume = go.AddComponent<ParticleSystem>();
            var main = _dustPlume.main;
            main.playOnAwake = true;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.gravityModifier = -0.04f;
            main.startColor = new Color(0.62f, 0.54f, 0.44f, 0.24f);
            var emission = _dustPlume.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            var shape = _dustPlume.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.5f, 0.2f, 0.4f);
            var colOverLife = _dustPlume.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.78f, 0.65f, 0.48f), 0f), new GradientColorKey(new Color(0.58f, 0.50f, 0.44f), 1f) },
                new[] { new GradientAlphaKey(0.28f, 0f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (sh)
            {
                _dustMat = new Material(sh) { name = "Proc_ConvoyDust" };
                r.sharedMaterial = _dustMat;
            }
        }

        private void UpdateDustPlume()
        {
            if (!_dustPlume) return;
            var emission = _dustPlume.emission;
            bool moving = !IsHitByBlast && !HasEscaped && !_routeComplete && !_departureHeld && Time.time >= _departureAt && _currentSpeedScale > 0.05f;
            float speedFactor = Mathf.Clamp01(_currentSpeedScale * Mathf.Lerp(0.5f, 1.35f, Mathf.InverseLerp(1f, 3.5f, _alarmSpeedMultiplier)));
            float maxRate = _alarmSpeedMultiplier > 2.0f ? 22f : 12f;
            emission.rateOverTime = moving ? Mathf.Lerp(4f, maxRate, speedFactor) : 0f;
        }

        private void OnDestroy()
        {
            if (_dustMat) Destroy(_dustMat);
        }

        private void InitializeEngineAudio()
        {
            AudioClip clip = MobileTacticalFPS.Audio.ProceduralCombatAudio.GetDieselEngineLoopClip();
            if (!clip) return;
            GameObject go = new GameObject("Hummer_EngineAudio");
            go.transform.SetParent(transform, false);
            _engineAudio = go.AddComponent<AudioSource>();
            _engineAudio.clip = clip;
            _engineAudio.loop = true;
            _engineAudio.spatialBlend = 1f;
            _engineAudio.rolloffMode = AudioRolloffMode.Linear;
            _engineAudio.minDistance = 8f;
            _engineAudio.maxDistance = 68f;
            _engineAudio.volume = MobileTacticalFPS.Audio.AudioSettings.SfxVolume * 0.25f;
            _engineAudio.pitch = 0.85f;
            _engineAudio.Play();
        }

        private void UpdateEngineAudio()
        {
            if (!_engineAudio) return;
            if (IsHitByBlast || HasEscaped)
            {
                StopEngineAudio();
                return;
            }
            bool moving = !_departureHeld && Time.time >= _departureAt && !_routeComplete && _currentSpeedScale > 0.05f;
            float speedNorm = moving ? Mathf.Clamp01(_currentSpeedScale) : 0f;
            float panicBoost = Mathf.InverseLerp(1f, 3.5f, _alarmSpeedMultiplier);
            _engineAudio.pitch = Mathf.Lerp(0.82f, 1.45f, Mathf.Clamp01(speedNorm * 0.65f + panicBoost * 0.55f));
            _engineAudio.volume = MobileTacticalFPS.Audio.AudioSettings.SfxVolume * (moving ? Mathf.Lerp(0.25f, 0.36f, panicBoost) : 0.10f);
        }

        private void StopEngineAudio()
        {
            if (_engineAudio && _engineAudio.isPlaying)
                _engineAudio.Stop();
        }

        private float _departureAt;
        private bool _departureConfiguredByScript;
        private float _routeSpeedScale = 1f;
        private float _alarmSpeedMultiplier = 1f;
        private float _targetAlarmSpeedMultiplier = 1f;

        public float AlarmSpeedMultiplier => _alarmSpeedMultiplier;
        public float TargetAlarmSpeedMultiplier => _targetAlarmSpeedMultiplier;
        public bool IsInPanicEscape { get; private set; }
        public float BaseCruiseSpeed => Mathf.Max(0f, moveSpeed) * _routeSpeedScale;
        public float CurrentCruiseSpeed => EffectiveMoveSpeed() * _currentSpeedScale;

        public void SetAlarmSpeedMultiplier(float multiplier)
        {
            float clamped = Mathf.Max(0.1f, multiplier);
            if (IsInPanicEscape && clamped < _targetAlarmSpeedMultiplier)
                clamped = _targetAlarmSpeedMultiplier;
            _targetAlarmSpeedMultiplier = clamped;
            if (clamped > _alarmSpeedMultiplier)
            {
                // Immediate tactile kick so alarmed convoy surges forward, then ramps smoothly to full panic speed.
                _alarmSpeedMultiplier = Mathf.Max(_alarmSpeedMultiplier, Mathf.Lerp(1f, clamped, 0.55f));
            }
            else if (!IsInPanicEscape)
            {
                _alarmSpeedMultiplier = clamped;
            }
        }

        public void EnterPanicEscape(float panicMultiplier = 3.5f)
        {
            if (IsHitByBlast || HasEscaped) return;
            IsInPanicEscape = true;
            _targetAlarmSpeedMultiplier = Mathf.Max(_targetAlarmSpeedMultiplier, panicMultiplier);
            _alarmSpeedMultiplier = Mathf.Max(_alarmSpeedMultiplier, 2.2f);
            ReleaseDeparture(0f);
        }

        public void HoldDeparture()
        {
            _departureHeld = true;
        }

        public void ReleaseDeparture(float warningSeconds = 2f)
        {
            _departureConfiguredByScript = true;
            _departureAt = Time.time + Mathf.Max(0f, warningSeconds);
            _departureHeld = false;
        }

        public bool IsDepartureHeld => _departureHeld;

        private float EffectiveMoveSpeed()
        {
            return Mathf.Max(0f, moveSpeed) * _routeSpeedScale * _alarmSpeedMultiplier;
        }

        private Vector3 _lastSafeWreckPosition;
        private bool _hasSafeWreckPosition;
        private bool _wreckFrozen;

        /// <summary>
        /// A knocked-out vehicle becomes a dynamic rigidbody and can be launched past the
        /// terrain edge. If it falls out of the world it is restored to its last grounded
        /// position and frozen so the wreck never disappears below the map.
        /// </summary>
        private void KeepWreckInBounds()
        {
            if (!_rigidbody || _wreckFrozen)
                return;

            Vector3 p = _rigidbody.position;
            if (p.y > -6f)
            {
                _lastSafeWreckPosition = p;
                _hasSafeWreckPosition = true;
                return;
            }

            if (p.y < -25f)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
                if (_hasSafeWreckPosition)
                {
                    Vector3 restore = _lastSafeWreckPosition;
                    restore.y = ResolveGroundHeight(restore, restore.y) + 0.05f;
                    _rigidbody.position = restore;
                    transform.position = restore;
                }
                _rigidbody.isKinematic = true;
                _wreckFrozen = true;
            }
        }

        private void Update()
        {
            if (IsHitByBlast && _wreckFireLight)
            {
                float t = Time.time + _wreckFirePhase;
                float flicker = Mathf.Sin(t * 11.3f) * 0.9f + Mathf.Sin(t * 19.7f) * 0.55f;
                _wreckFireLight.intensity = Mathf.Max(2.5f, _wreckFireBaseIntensity + flicker);
            }
        }

        private void FixedUpdate()
        {
            if (!_initialized || !_rigidbody)
                return;

            if (IsHitByBlast)
            {
                StopEngineAudio();
                UpdateDustPlume();
                KeepWreckInBounds();
                return;
            }

            if (_routeComplete || HasEscaped || _departureHeld)
            {
                UpdateEngineAudio();
                UpdateDustPlume();
                return;
            }

            UpdateOvertakeState();
            UpdateEngineAudio();
            UpdateDustPlume();

            if (_useSpline)
                FollowSpline(Time.fixedDeltaTime);
            else
                FollowWaypoints(Time.fixedDeltaTime);
        }

        public void TakeDamage(DamageInfo damage)
        {
            if (damage.Amount <= 0f || HasEscaped)
                return;
            if (!IsHitByBlast && !HasEscaped)
                OnAttacked?.Invoke(this, damage);

            float mult = damage.Type switch
            {
                DamageType.Bullet => bulletDamageMultiplier,
                DamageType.Explosion => explosionDamageMultiplier,
                DamageType.Rocket => rocketDamageMultiplier,
                DamageType.Melee => 0f,
                _ => 1f
            };

            float effective = damage.Amount * mult;
            if (effective <= 0f)
                return;

            if (IsHitByBlast)
            {
                if (damage.Type == DamageType.Explosion || damage.Type == DamageType.Rocket)
                    Shove(damage.HitPoint, defaultKnockoutExplosionForce * 0.35f, defaultKnockoutUpwardImpulse * 0.25f);
                return;
            }

            _currentHealth = Mathf.Max(0f, _currentHealth - effective);
            OnDamaged?.Invoke(damage, _currentHealth);

            if (_currentHealth <= 0f)
            {
                ApplyBlastImpulse(
                    damage.HitPoint,
                    defaultKnockoutBlastRadius,
                    defaultKnockoutUpwardImpulse,
                    defaultKnockoutExplosionForce,
                    1f);
            }
        }

        /// <summary>
        /// Knocks out the vehicle immediately with physical impulse, or shoves an existing wreck.
        /// Never destroys or hides the GameObject.
        /// </summary>
        public void ApplyBlastImpulse(Vector3 explosionOrigin, float blastRadius, float upwardImpulse, float explosionForce, float strength = 1f)
        {
            if (HasEscaped) return;
            if (!_rigidbody)
                _rigidbody = GetComponent<Rigidbody>();

            float radius = Mathf.Max(0.1f, blastRadius);
            float distance = DistanceToPoint(explosionOrigin);
            float falloff = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(1f - distance / radius));
            float scale = Mathf.Max(0f, strength) * blastResponse * falloff;

            if (IsHitByBlast)
            {
                Shove(explosionOrigin, explosionForce * scale * 0.5f, upwardImpulse * scale * 0.5f);
                return;
            }

            _currentHealth = 0f;
            IsHitByBlast = true;
            _routeComplete = true;
            DisableHeadlights();
            StopEngineAudio();
            UpdateDustPlume();

            if (_rigidbody)
            {
                MakeDynamic();
                Shove(explosionOrigin, explosionForce * scale, upwardImpulse * scale);
                AddRandomTorque();
            }

            SpawnWreckSmoke();
            OnBlastHit?.Invoke(this);
            TargetDefeated?.Invoke(this);
        }

        // Vehicles no longer knock each other out on contact. A wreck is a
        // physical obstacle: trailing vehicles steer around it on the left
        // (UpdateOvertakeState) and stay alive, so a single detonation can
        // never chain-deactivate the rest of the convoy.

        private void InitializePath()
        {
            if (!splinePath)
                splinePath = GetComponentInParent<SplineContainer>();
            if (!splinePath)
            {
                SplineContainer[] containers = FindObjectsByType<SplineContainer>(FindObjectsInactive.Exclude);
                for (int i = 0; i < containers.Length; i++)
                {
                    SplineContainer candidate = containers[i];
                    if (!candidate || candidate.GetComponentInParent<MobileTacticalFPS.Gameplay.AirTarget>())
                        continue;
                    splinePath = candidate;
                    break;
                }
                if (splinePath)
                    Debug.LogWarning($"[ConvoyVehicle] '{name}' has no explicit splinePath assigned; auto-bound to '{splinePath.name}'.", this);
            }

            if (splinePath && splinePath.Spline != null && splinePath.Spline.Count >= 2)
            {
                _useSpline = true;
                _splineT = Mathf.Clamp(startProgressOffset, 0f, 0.99f);

                // Approximate route length by sampling so speed can be capped to minRouteSeconds.
                float routeLen = 0f;
                const int samples = 64;
                Vector3 prev = splinePath.EvaluatePosition(0f);
                for (int i = 1; i <= samples; i++)
                {
                    Vector3 cur = splinePath.EvaluatePosition(i / (float)samples);
                    routeLen += Vector3.Distance(prev, cur);
                    prev = cur;
                }
                _routeSpeedScale = (minRouteSeconds > 0.1f && moveSpeed > 0.01f && routeLen > 1f)
                    ? Mathf.Clamp01(routeLen / (minRouteSeconds * moveSpeed))
                    : 1f;
                if (splinePath.Evaluate(_splineT, out float3 pos, out float3 tangent, out float3 _))
                {
                    Vector3 worldPos = (Vector3)pos;
                    worldPos.y = ResolveGroundHeight(worldPos, worldPos.y);
                    _rigidbody.position = worldPos;
                    transform.position = worldPos;

                    Vector3 flatTan = new Vector3(tangent.x, 0f, tangent.z);
                    if (flatTan.sqrMagnitude > 0.0001f)
                    {
                        Quaternion rot = Quaternion.LookRotation(flatTan.normalized, Vector3.up);
                        _rigidbody.rotation = rot;
                        transform.rotation = rot;
                    }
                }
                return;
            }

            // Optional legacy waypoint fallback
            if (!waypointPath)
                waypointPath = GetComponentInParent<ConvoyWaypointPath>();
            if (!waypointPath)
                waypointPath = FindAnyObjectByType<ConvoyWaypointPath>();

            if (waypointPath && waypointPath.Count > 0)
            {
                _useSpline = false;
                int nearestIndex = FindNearestWaypointIndex(transform.position);
                int offset = Mathf.RoundToInt(Mathf.Clamp01(startProgressOffset) * waypointPath.Count);
                _waypointIndex = waypointPath.WrapIndex(nearestIndex + offset);
                if (startProgressOffset > 0f && _rigidbody)
                    _rigidbody.position = waypointPath.GetWaypointPosition(_waypointIndex);
            }
        }

        private void FollowSpline(float deltaTime)
        {
            if (!splinePath || splinePath.Spline == null || splinePath.Spline.Count < 2)
                return;

            // Smoothly ramp alarm/panic multiplier toward target while moving along spline.
            _alarmSpeedMultiplier = Mathf.MoveTowards(_alarmSpeedMultiplier, _targetAlarmSpeedMultiplier, 2.2f * deltaTime);

            // Compute live traffic speed scale BEFORE advancing _splineT so stopped vehicles truly halt
            float targetSpeedScale = ComputeLiveTrafficSpeedScale(deltaTime);
            _currentSpeedScale = Mathf.MoveTowards(_currentSpeedScale, targetSpeedScale, 3.5f * deltaTime);

            // Hold at the start line for departureDelay seconds so the player can set up an
            // ambush, then never let the convoy race through the whole route faster than
            // minRouteSeconds (a full route must stay defendable at every level).
            if (Time.time < _departureAt)
                return;

            float stepDist = EffectiveMoveSpeed() * _currentSpeedScale * deltaTime;

            if (stepDist > 0.0001f)
            {
                splinePath.Spline.GetPointAtLinearDistance(_splineT, stepDist, out float nextT);

                if (nextT >= 0.999f)
                {
                    if (endOfPathBehavior == EndOfPathBehavior.Loop)
                    {
                        nextT = 0f;
                    }
                    else
                    {
                        _splineT = 1f;
                        _routeComplete = true;
                        HasEscaped = true;
                        TargetEscaped?.Invoke(this);
                        return;
                    }
                }

                _splineT = nextT;
            }
            else if (Mathf.Approximately(_lateralOffset, _targetLateralOffset))
            {
                // Stopped cleanly with no lateral overtake slide needed
                return;
            }

            if (!splinePath.Evaluate(_splineT, out float3 pos, out float3 tangent, out float3 _))
                return;

            Vector3 flatDir = new Vector3(tangent.x, 0f, tangent.z);
            if (flatDir.sqrMagnitude < 0.0001f)
                flatDir = transform.forward;
            flatDir.y = 0f;
            flatDir.Normalize();

            // Slide sideways into the left passing lane while a wreck blocks
            // the route, then ease back to the spline once we are past it.
            float clampedTarget = _targetLateralOffset;
            if (Mathf.Abs(clampedTarget) > 0.05f)
            {
                Vector3 sideDir = Vector3.Cross(flatDir, Vector3.up) * Mathf.Sign(clampedTarget);
                float maxDist = Mathf.Abs(clampedTarget) + 1.4f;
                RaycastHit[] wallHits = Physics.RaycastAll((Vector3)pos + Vector3.up * 1.1f, sideDir, maxDist, groundMask, QueryTriggerInteraction.Ignore);
                foreach (RaycastHit wh in wallHits)
                {
                    if (!wh.collider || wh.collider.transform.IsChildOf(transform)) continue;
                    if (wh.collider.GetComponentInParent<ConvoyVehicle>()) continue;
                    if (wh.collider.GetComponentInParent<MobileTacticalFPS.Player.PlayerMotor>()) continue;
                    if (wh.collider.GetComponentInParent<MobileTacticalFPS.Gameplay.EnemySoldierAI>()) continue;
                    maxDist = Mathf.Min(maxDist, wh.distance);
                }
                clampedTarget = Mathf.Sign(clampedTarget) * Mathf.Max(0f, Mathf.Min(Mathf.Abs(clampedTarget), maxDist - 1.4f));
            }
            _lateralOffset = Mathf.MoveTowards(_lateralOffset, clampedTarget, overtakeLateralSpeed * deltaTime);
            Vector3 left = Vector3.Cross(flatDir, Vector3.up);
            Vector3 desiredPos = (Vector3)pos + left * _lateralOffset;
            desiredPos.y = ResolveGroundHeight(desiredPos, _rigidbody.position.y);

            Vector3 displacement = desiredPos - _rigidbody.position;
            displacement.y = 0f;
            if (displacement.sqrMagnitude > 0.0001f)
            {
                Quaternion desired = Quaternion.LookRotation(displacement.normalized, Vector3.up);
                Quaternion rot = Quaternion.RotateTowards(_rigidbody.rotation, desired, Mathf.Max(1f, turnSpeed) * deltaTime);
                _rigidbody.MoveRotation(rot);
            }

            _rigidbody.MovePosition(desiredPos);
        }

        /// <summary>
        /// Computes speed scale based on live vehicles ahead and wrecks.
        /// Returns 0f for full stop, 1f for full speed, or something in between.
        /// </summary>
        private float ComputeLiveTrafficSpeedScale(float deltaTime)
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
            Vector3 left = Vector3.Cross(forward, Vector3.up);

            float maxCheckDist = Mathf.Max(brakeDistance, minFollowingDistance, 9.5f);
            float targetScale = 1f;

            foreach (ConvoyVehicle other in ActiveVehicles)
            {
                if (!other || other == this)
                    continue;
                // A vehicle that already reached the end of the route has left the play
                // area; its parked model must not halt the rest of the convoy behind it.
                if (other.HasEscaped || (other.RouteComplete && !other.IsHitByBlast))
                    continue;

                Vector3 delta = other.transform.position - transform.position;
                delta.y = 0f;

                float ahead = Vector3.Dot(delta, forward);
                if (ahead <= 0f || ahead >= maxCheckDist)
                    continue;

                // Check lateral offset to see if this vehicle is in our lane corridor
                float lateral = Vector3.Dot(delta, left);
                if (Mathf.Abs(lateral) >= laneCorridorHalfWidth)
                    continue;

                if (other.IsHitByBlast)
                {
                    // This is a wreck - check if we need to pass it (lateral is already relative to our position).
                    if (ahead < 9.5f && Mathf.Abs(lateral) < 2.6f)
                    {
                        // Not clear yet - cap speed while sliding into passing lane
                        targetScale = Mathf.Min(targetScale, 0.35f);
                    }
                }
                else
                {
                    // Live vehicle ahead in our lane corridor
                    if (ahead <= minFollowingDistance)
                    {
                        // Too close - full stop to prevent stacking
                        return 0f;
                    }

                    if (ahead < brakeDistance)
                    {
                        float brakeFactor = Mathf.InverseLerp(minFollowingDistance, brakeDistance, ahead);
                        targetScale = Mathf.Min(targetScale, brakeFactor);
                    }
                }
            }

            return targetScale;
        }

        /// <summary>
        /// Detects knocked-out convoy vehicles sitting in our lane and requests
        /// a left-lane offset until we have fully passed them. Touching a wreck
        /// no longer knocks a live vehicle out, so the convoy keeps driving.
        /// </summary>
        private void UpdateOvertakeState()
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
            Vector3 left = Vector3.Cross(forward, Vector3.up);

            bool blocked = false;
            float desiredOffset = 0f;

            foreach (ConvoyVehicle other in ActiveVehicles)
            {
                if (!other || other == this || !other.IsHitByBlast)
                    continue;

                Vector3 delta = other.transform.position - transform.position;
                delta.y = 0f;

                float ahead = Vector3.Dot(delta, forward);
                if (ahead < -overtakeRejoinBehind || ahead > overtakeLookAhead)
                    continue;

                // Sideways distance of the wreck from our *lane* (not from the
                // current, possibly already offset, position).
                float laneLateral = Vector3.Dot(delta, left) + _lateralOffset;
                if (Mathf.Abs(laneLateral) > overtakeTriggerHalfWidth)
                    continue;

                // Start moving out only for wrecks still ahead; once out in the
                // passing lane, keep the offset until the wreck is well behind.
                if (ahead < 0.5f && _lateralOffset < 0.15f)
                    continue;

                blocked = true;
                desiredOffset = Mathf.Max(desiredOffset, laneLateral + overtakeClearance);
            }

            _targetLateralOffset = blocked ? Mathf.Clamp(desiredOffset, 0f, overtakeMaxOffset) : 0f;
        }

        private void FollowWaypoints(float deltaTime)
        {
            if (!waypointPath || waypointPath.Count == 0)
                return;

            if (Time.time < _departureAt)
                return;

            Transform targetTransform = waypointPath.GetWaypoint(_waypointIndex);
            if (!targetTransform)
                return;

            Vector3 position = _rigidbody.position;
            Vector3 toTarget = targetTransform.position - position;

            int safety = 0;
            while (FlatDistance(position, targetTransform.position) <= waypointReachThreshold && safety < waypointPath.Count)
            {
                safety++;
                if (!AdvanceWaypoint())
                    return;

                targetTransform = waypointPath.GetWaypoint(_waypointIndex);
                if (!targetTransform)
                    return;

                toTarget = targetTransform.position - position;
            }

            Vector3 flatTarget = new Vector3(toTarget.x, 0f, toTarget.z);
            if (flatTarget.sqrMagnitude < 0.0001f)
                return;

            Vector3 direction = flatTarget.normalized;
            Quaternion desiredRotation = Quaternion.LookRotation(direction, Vector3.up);
            Quaternion nextRotation = Quaternion.RotateTowards(_rigidbody.rotation, desiredRotation, Mathf.Max(1f, turnSpeed) * deltaTime);

            float previousOffset = _lateralOffset;
            _lateralOffset = Mathf.MoveTowards(_lateralOffset, _targetLateralOffset, overtakeLateralSpeed * deltaTime);
            Vector3 left = Vector3.Cross(direction, Vector3.up);

            // Apply speed scaling from traffic computation
            float targetSpeedScale = ComputeLiveTrafficSpeedScale(deltaTime);
            _currentSpeedScale = Mathf.MoveTowards(_currentSpeedScale, targetSpeedScale, 3.5f * deltaTime);

            float baseStep = EffectiveMoveSpeed() * deltaTime * _currentSpeedScale;
            Vector3 nextPosition = position + direction * baseStep;
            nextPosition += left * (_lateralOffset - previousOffset);
            nextPosition.y = ResolveGroundHeight(nextPosition, position.y);

            _rigidbody.MoveRotation(nextRotation);
            _rigidbody.MovePosition(nextPosition);
        }

        private bool AdvanceWaypoint()
        {
            if (_waypointIndex < waypointPath.Count - 1)
            {
                _waypointIndex++;
                return true;
            }

            if (endOfPathBehavior == EndOfPathBehavior.Loop)
            {
                _waypointIndex = waypointPath.WrapIndex(_waypointIndex + 1);
                return true;
            }

            _routeComplete = true;
            HasEscaped = true;
            TargetEscaped?.Invoke(this);
            return false;
        }

        private void MakeDynamic()
        {
            if (!_rigidbody)
                return;

            _rigidbody.isKinematic = false;
            _rigidbody.useGravity = true;
            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rigidbody.linearDamping = 0.25f;
            _rigidbody.angularDamping = 0.8f;
            _rigidbody.maxAngularVelocity = 7f;
        }

        private void ConfigureKinematicBody()
        {
            if (!_rigidbody)
                return;

            _rigidbody.isKinematic = true;
            _rigidbody.useGravity = false;
            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void Shove(Vector3 explosionOrigin, float horizontalStrength, float upwardStrength)
        {
            if (!_rigidbody || _rigidbody.isKinematic)
                return;

            Vector3 away = transform.position - explosionOrigin;
            away.y = 0f;
            away = away.sqrMagnitude < 0.0001f ? transform.forward : away.normalized;

            float horizontalSpeed = Mathf.Min(Mathf.Max(0f, horizontalStrength), maxBlastHorizontalSpeed);
            float verticalSpeed = Mathf.Min(Mathf.Max(0f, upwardStrength), maxBlastVerticalSpeed);

            Vector3 velocity = _rigidbody.linearVelocity;
            velocity.x = away.x * horizontalSpeed;
            velocity.z = away.z * horizontalSpeed;
            if (velocity.y < verticalSpeed)
                velocity.y = verticalSpeed;

            _rigidbody.linearVelocity = velocity;
        }

        private void AddRandomTorque()
        {
            if (!_rigidbody || _rigidbody.isKinematic)
                return;

            Vector3 torque = new Vector3(
                UnityEngine.Random.Range(-1f, 1f),
                UnityEngine.Random.Range(-1f, 1f),
                UnityEngine.Random.Range(-1f, 1f));

            _rigidbody.AddTorque(torque * Mathf.Max(0.05f, blastTorqueStrength), ForceMode.VelocityChange);
        }

        private void SpawnWreckSmoke()
        {
            if (!_wreckSmokeSpawned && wreckSmokePrefab)
            {
                _wreckSmokeSpawned = true;
                GameObject smoke = Instantiate(wreckSmokePrefab, transform);
                smoke.transform.localPosition = wreckSmokeLocalOffset;
                smoke.transform.localRotation = Quaternion.identity;
            }
            if (!_wreckFireLight)
            {
                GameObject fireGo = new GameObject("WreckFireLight");
                fireGo.transform.SetParent(transform, false);
                fireGo.transform.localPosition = wreckSmokeLocalOffset + Vector3.up * 0.35f;
                _wreckFireLight = fireGo.AddComponent<Light>();
                _wreckFireLight.type = LightType.Point;
                _wreckFireLight.range = 14f;
                _wreckFireLight.color = new Color(1f, 0.44f, 0.14f);
                _wreckFireBaseIntensity = 6.2f;
                _wreckFireLight.intensity = _wreckFireBaseIntensity;
                _wreckFireLight.shadows = LightShadows.None;
                _wreckFireLight.renderMode = LightRenderMode.Auto;
                _wreckFirePhase = UnityEngine.Random.Range(0f, 10f);
            }
        }

        private void DisableHeadlights()
        {
            if (!_headlightsRoot)
            {
                Transform hl = transform.Find("Hummer_Headlights");
                if (hl) _headlightsRoot = hl.gameObject;
            }
            if (_headlightsRoot)
                _headlightsRoot.SetActive(false);
        }

        private void SnapToGround()
        {
            if (!_rigidbody)
                return;

            Vector3 pos = _rigidbody.position;
            pos.y = ResolveGroundHeight(pos, pos.y);
            _rigidbody.position = pos;
        }

        private float ResolveGroundHeight(Vector3 position, float fallbackY)
        {
            Vector3 origin = position + Vector3.up * 4f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 20f, groundMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(transform))
                    continue;

                // Never snap on top of another convoy vehicle / wreck, player, or soldier.
                if (hit.collider.GetComponentInParent<ConvoyVehicle>())
                    continue;
                if (hit.collider.GetComponentInParent<MobileTacticalFPS.Player.PlayerMotor>())
                    continue;
                if (hit.collider.GetComponentInParent<MobileTacticalFPS.Gameplay.EnemySoldierAI>())
                    continue;

                // Never snap on top of any dynamic (non-kinematic) rigidbody
                Rigidbody otherRb = hit.collider.GetComponentInParent<Rigidbody>();
                if (otherRb && !otherRb.isKinematic)
                    continue;

                return hit.point.y + groundSnapOffset;
            }

            return fallbackY;
        }

        private int FindNearestWaypointIndex(Vector3 position)
        {
            int nearestIndex = 0;
            float nearestDistance = float.PositiveInfinity;

            for (int i = 0; i < waypointPath.Count; i++)
            {
                Transform wp = waypointPath.GetWaypoint(i);
                if (!wp)
                    continue;

                float dist = FlatDistance(position, wp.position);
                if (dist < nearestDistance)
                {
                    nearestDistance = dist;
                    nearestIndex = i;
                }
            }

            return nearestIndex;
        }

        public float DistanceToPoint(Vector3 point)
        {
            if (_ownColliders == null || _ownColliders.Length == 0)
                _ownColliders = GetComponentsInChildren<Collider>(true);

            float best = float.PositiveInfinity;
            bool found = false;

            foreach (Collider col in _ownColliders)
            {
                if (!col || !col.enabled)
                    continue;

                best = Mathf.Min(best, Vector3.Distance(col.ClosestPoint(point), point));
                found = true;
            }

            return found ? best : Vector3.Distance(transform.position, point);
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
