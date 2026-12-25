using System;
using System.Collections;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using UnityEngine;
using UnityEngine.AI;

namespace MobileTacticalFPS.Gameplay
{
    public enum EnemySoldierState
    {
        PatrolGuard = 0,
        AlertAdvance = 1,
        Attack = 2,
        Dead = 3
    }

    /// <summary>
    /// Mobile-friendly 4-state NavMesh infantry AI (PatrolGuard, AlertAdvance, Attack, Dead).
    /// Performs line-of-sight raycasts (blocks shooting through cover/walls), controlled 2-3 round bursts
    /// with tracer feedback, 2x headshot multiplier, and modular limb animation without heavy rigs.
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemySoldierAI : MonoBehaviour, IDamageable, IMissionTarget
    {
        [Header("Identity & Health")]
        [SerializeField] private string targetDisplayName = "Düşman Asker";
        [SerializeField, Min(1f)] private float maxHealth = 90f;
        [SerializeField, Min(1f)] private float headshotMultiplier = 2f;
        [SerializeField] private float headshotLocalY = 1.38f;

        [Header("Perception & Combat")]
        [SerializeField, Min(4f)] private float detectionRange = 40f;
        [SerializeField, Range(30f, 360f)] private float fieldOfView = 150f;
        [SerializeField, Min(1f)] private float proximityAlertRadius = 9f;
        [SerializeField, Min(3f)] private float preferredAttackRange = 22f;
        [SerializeField, Min(0.1f)] private float losCheckInterval = 0.2f;
        [SerializeField, Min(0.1f)] private float pathUpdateInterval = 0.35f;
        [SerializeField] private LayerMask sightAndShotMask = ~0;
        [Tooltip("Silah sesini duyabileceği azami mesafe (m). Sahne bazında ayarlanabilir.")]
        [SerializeField, Min(1f)] private float gunshotHearingRadius = 22f;

        [Header("Burst Fire (Mobile Balanced)")]
        [SerializeField, Min(0f)] private float firstShotReactionDelay = 0.45f;
        [SerializeField, Min(1)] private int shotsPerBurst = 3;
        [SerializeField, Min(0.05f)] private float timeBetweenBurstShots = 0.14f;
        [SerializeField, Min(0.2f)] private float burstCooldown = 1.35f;
        [SerializeField, Min(1f)] private float damagePerShot = 7f;
        [SerializeField, Min(0f)] private float shotSpreadDegrees = 3.8f;

        [Header("Fire Desynchronization")]
        [Tooltip("İlk ateş tepki gecikmesine eklenecek rastgele üst sınır (sn).")]
        [SerializeField, Min(0f)] private float reactionDelayRandomness = 0.45f;
        [Tooltip("Burst cooldown süresine eklenecek rastgele üst sınır (sn).")]
        [SerializeField, Min(0f)] private float burstCooldownRandomness = 0.85f;
        [Tooltip("Burst başına atış sayısının +/- rastgele sapması.")]
        [SerializeField, Min(0)] private int burstShotJitter = 1;
        [Tooltip("Yakın takım arkadaşının alarmını alma gecikmesinin azami rastgele değeri (sn).")]
        [SerializeField, Min(0f)] private float allyAlarmReactDelay = 1.1f;

        [Header("Patrol")]
        [SerializeField] private Transform[] patrolWaypoints;
        [SerializeField, Min(0f)] private float waypointWaitSeconds = 1.2f;

        [Header("Modular Rig & VFX")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform eyePoint;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private Transform leftArmPivot;
        [SerializeField] private Transform rightArmPivot;
        [SerializeField] private Transform leftLegPivot;
        [SerializeField] private Transform rightLegPivot;
        [SerializeField] private GameObject muzzleFlashPrefab;

        [Header("Tactical Pacing & Hybrid Stealth")]
        [SerializeField] private bool stealthModeEnabled = false;
        [SerializeField, Range(40f, 150f)] private float stealthFov = 92f;
        [SerializeField, Min(4f)] private float stealthSightRange = 22f;
        [SerializeField, Min(0.2f)] private float detectionFillRate = 0.62f;
        [SerializeField, Min(0.2f)] private float detectionDecayRate = 0.45f;
        [SerializeField, Min(4f)] private float localAlarmRadius = 18f;
        [SerializeField] private bool useCombatSlotBudget = true;

        [Header("Non-Slot Tactical Maneuver")]
        [Tooltip("Saldırı token'ı olmadığında siper değiştirme / yan açılmaya başlama aralığı (sn).")]
        [SerializeField, Min(0.5f)] private float coverMoveInterval = 2.6f;
        [Tooltip("Siper / yan açılma hareketinin süresi (sn).")]
        [SerializeField, Min(0.3f)] private float coverMoveDuration = 2.2f;
        [Tooltip("Yan açılma sırasında hedefe göre yana kayma mesafesi (m).")]
        [SerializeField, Min(1f)] private float flankMoveDistance = 5.5f;

        private NavMeshAgent _agent;
        private PlayerMotor _playerMotor;
        private HealthComponent _playerHealth;
        private Transform _playerTransform;
        private LineRenderer _tracerLine;
        private Material _tracerMat;
        private Coroutine _tracerRoutine;

        private float _currentHealth;
        private float _nextLosCheckTime;
        private float _lastStealthTick = -1f;
        private float _nextPathUpdateTime;
        private float _stateTimer;
        private float _nextBurstTime;
        private int _burstShotsRemaining;
        private float _nextBurstShotTime;
        private int _patrolIndex;
        private float _patrolWaitTimer;
        private float _walkCycle;
        private bool _hasLineOfSight;
        private bool _alerted;
        private Vector3 _lastKnownPlayerPos;
        private float _lastKnownPosUpdatedAt;
        private float _lastSawPlayerAt = -999f;
        private float _alertMemorySeconds = 14f;
        private float _deathAnimProgress = 1f;
        private bool _isCollapsing;
        private Vector3 _deathFallLocalAxis = Vector3.right;
        private float _deathFallSign = 1f;
        private float _deathCollapseDuration = 0.36f;
        private bool _deathDustSpawned;
        private float _flinchTimer;

        public Vector3 LastDeathFallLocalAxis => _deathFallLocalAxis;
        public float LastDeathFallSign => _deathFallSign;
        private Light _muzzleLight;
        private float _muzzleLightTimer;
        private TMPro.TextMeshPro _alertIcon;
        private float _alertIconHideAt;

        public float HeadshotLocalY => headshotLocalY;

        // Stealth state
        private float _stealthDetection;
        private Vector3 _repositionTarget;
        private float _repositionUntil;
        private bool _isRepositioning;
        private float _nextCoverMoveUntil;
        private float _nextCoverMoveTime;
        private bool _coverMoveInProgress;
        private string _alarmGroupId;

        public void SetAlarmGroupId(string groupId) => _alarmGroupId = groupId;
        public string AlarmGroupId => _alarmGroupId;
        private bool _reactedDelayRolled;
        private float _pendingAllyAlarmUntil = -1f;
        private Vector3 _pendingAllyAlarmPos;
        private bool _hasPendingAllyAlarm;
        private MissionSequenceController _sequence;
        private MissionManager _missionManager;
        private bool _wasSeeingPlayer;
        private float _baseAgentSpeed = -1f;
        private int _suppressiveShotsRemaining;
        private float _nextSuppressiveShotAt;

        public int SuppressiveShotsFiredCount { get; private set; }
        public int SuppressiveShotsQueued => _suppressiveShotsRemaining;

        /// <summary>Raised the first frame a soldier sees the player.
        /// Scene alarm coordinators subscribe to this to open the shared alarm.</summary>
        public static event Action<EnemySoldierAI, Vector3> OnPlayerSpotted;

        public string TargetDisplayName => targetDisplayName;
        public EnemySoldierState CurrentState { get; private set; } = EnemySoldierState.PatrolGuard;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsDefeated => CurrentState == EnemySoldierState.Dead;
        public bool HasEscaped => false;
        public bool HasLineOfSight => _hasLineOfSight;
        public int PatrolWaypointCount => patrolWaypoints != null ? patrolWaypoints.Length : 0;

        public bool HasAttackSlot { get; set; } = true;
        public bool IsAlerted => _alerted;
        public bool StealthModeEnabled => stealthModeEnabled;
        public float StealthDetectionNormalized => _stealthDetection;

        public event Action<IMissionTarget> TargetDefeated;
#pragma warning disable CS0067
        public event Action<IMissionTarget> TargetEscaped;
#pragma warning restore CS0067
        public event Action<DamageInfo> Damaged;

        private void Awake()
        {
            _currentHealth = maxHealth;
            _agent = GetComponent<NavMeshAgent>();
            _sequence = FindAnyObjectByType<MissionSequenceController>();
            _missionManager = FindAnyObjectByType<MissionManager>();
            if (!visualRoot) visualRoot = transform.Find("VisualRoot") ?? transform;
            if (!eyePoint) eyePoint = transform.Find("VisualRoot/HeadPivot") ?? transform;
            if (!muzzlePoint) muzzlePoint = transform.Find("VisualRoot/RightArmPivot/WeaponMuzzle") ?? transform;

            CreateTracerLine();
        }

        private void Start()
        {
            ResolvePlayer();
            if (_agent) _baseAgentSpeed = _agent.speed;
            _nextCoverMoveTime = Time.time + UnityEngine.Random.Range(0f, coverMoveInterval);
            if (patrolWaypoints != null && patrolWaypoints.Length > 0 && patrolWaypoints[0] && _agent && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.SetDestination(patrolWaypoints[0].position);
            }
        }

        private void OnDestroy()
        {
            if (_tracerMat)
                Destroy(_tracerMat);
            if (_muzzleLight)
            {
                Destroy(_muzzleLight.gameObject);
                _muzzleLight = null;
            }
        }

        private void OnDisable()
        {
            if (_muzzleLight) _muzzleLight.enabled = false;
            _muzzleLightTimer = 0f;
            if (_tracerLine) _tracerLine.enabled = false;
            _tracerRoutine = null;
            if (_alertIcon) _alertIcon.gameObject.SetActive(false);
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
                    _muzzleLight.intensity = 5.5f * (_muzzleLightTimer / 0.055f);
                }
            }

            if (CurrentState == EnemySoldierState.Dead)
            {
                if (_alertIcon && _alertIcon.gameObject.activeSelf)
                    _alertIcon.gameObject.SetActive(false);
                UpdateDeathCollapse(Time.deltaTime);
                return;
            }

            UpdateAlertIcon();

            if (visualRoot)
            {
                if (_flinchTimer > 0f)
                {
                    _flinchTimer = Mathf.Max(0f, _flinchTimer - Time.deltaTime);
                    visualRoot.localRotation = Quaternion.Euler(-11f * (_flinchTimer / 0.14f), 0f, 0f);
                }
                else if (visualRoot.localRotation != Quaternion.identity)
                {
                    visualRoot.localRotation = Quaternion.identity;
                }
            }

            TickPendingAllyAlarm();

            ResolvePlayer();
            if (!_missionManager) _missionManager = FindAnyObjectByType<MissionManager>();
            if (_missionManager && _missionManager.State != MissionState.InProgress)
            {
                _burstShotsRemaining = 0;
                _suppressiveShotsRemaining = 0;
                _hasLineOfSight = false;
                if (_agent && _agent.enabled && _agent.isOnNavMesh)
                    _agent.isStopped = true;
                UpdateProceduralLimbs(Time.deltaTime, aiming: false);
                return;
            }
            if (_sequence && _sequence.IsObserveOrBriefingActive)
            {
                UpdateProceduralLimbs(Time.deltaTime, aiming: false);
                return;
            }
            if (!_playerTransform || (_playerHealth && _playerHealth.IsDead))
            {
                SetState(EnemySoldierState.PatrolGuard);
                UpdatePatrol(Time.deltaTime);
                UpdateProceduralLimbs(Time.deltaTime, aiming: false);
                return;
            }

            // In stealth mode before alert, use gradual stealth detection only (bypass instant EvaluatePerception).
            // The expensive raycast/FOV evaluation is throttled by losCheckInterval; the accumulated
            // elapsed time is passed in so detection speed stays identical.
            if (stealthModeEnabled && !_alerted)
            {
                if (Time.time >= _nextLosCheckTime)
                {
                    float elapsed = _lastStealthTick > 0f
                        ? Mathf.Min(0.5f, Time.time - _lastStealthTick)
                        : Time.deltaTime;
                    _lastStealthTick = Time.time;
                    _nextLosCheckTime = Time.time + losCheckInterval;
                    UpdateStealthDetection(elapsed);
                }
            }
            else if (Time.time >= _nextLosCheckTime)
            {
                _nextLosCheckTime = Time.time + losCheckInterval;
                EvaluatePerception();
            }

            switch (CurrentState)
            {
                case EnemySoldierState.PatrolGuard:
                    UpdatePatrol(Time.deltaTime);
                    UpdateProceduralLimbs(Time.deltaTime, aiming: false);
                    break;
                case EnemySoldierState.AlertAdvance:
                    UpdateAdvance(Time.deltaTime);
                    UpdateProceduralLimbs(Time.deltaTime, aiming: _hasLineOfSight);
                    break;
                case EnemySoldierState.Attack:
                    UpdateAttack(Time.deltaTime);
                    UpdateProceduralLimbs(Time.deltaTime, aiming: true);
                    break;
            }

            // Handle tactical repositioning after burst
            if (_isRepositioning && _agent && _agent.enabled && _agent.isOnNavMesh)
            {
                UpdateRepositioning(Time.deltaTime);
            }
        }

        public void SetPatrolWaypoints(Transform[] waypoints)
        {
            patrolWaypoints = waypoints;
            _patrolIndex = 0;
            if (CurrentState == EnemySoldierState.PatrolGuard && _agent && _agent.enabled && _agent.isOnNavMesh && waypoints != null && waypoints.Length > 0 && waypoints[0])
            {
                _agent.SetDestination(waypoints[0].position);
            }
        }

        private void TickPendingAllyAlarm()
        {
            if (!_hasPendingAllyAlarm || IsDefeated)
                return;
            if (Time.time < _pendingAllyAlarmUntil)
                return;

            _hasPendingAllyAlarm = false;
            TriggerAlert(_pendingAllyAlarmPos);
        }

        public float GunshotHearingRadius
        {
            get => gunshotHearingRadius;
            set => gunshotHearingRadius = Mathf.Max(1f, value);
        }

        public void ConfigureCombatBalance(float hp, float dmgPerShot, float burstCd)
        {
            maxHealth = Mathf.Max(1f, hp);
            _currentHealth = Mathf.Min(_currentHealth > 0f ? _currentHealth : maxHealth, maxHealth);
            damagePerShot = Mathf.Max(0.5f, dmgPerShot);
            burstCooldown = Mathf.Max(0.2f, burstCd);
        }

        public float LocalAlarmRadius
        {
            get => localAlarmRadius;
            set => localAlarmRadius = Mathf.Max(4f, value);
        }

        public bool UseCombatSlotBudget
        {
            get => useCombatSlotBudget;
            set => useCombatSlotBudget = value;
        }

        public bool HasPendingAllyAlarm => _hasPendingAllyAlarm;

        /// <summary>
        /// Karşı saldırı takviyesi olarak sahaya giren askeri agresif moda alır.
        /// </summary>
        public void ActivateAsReinforcement(Vector3 threatPosition)
        {
            if (IsDefeated)
                return;

            stealthModeEnabled = false;
            useCombatSlotBudget = true;
            _hasPendingAllyAlarm = false;
            _stealthDetection = 0f;
            _nextCoverMoveTime = Time.time + UnityEngine.Random.Range(0.5f, coverMoveInterval);
            TriggerAlert(threatPosition);
        }

        public void TriggerAlert(Vector3 threatPosition)
        {
            if (IsDefeated)
                return;

            _alerted = true;
            _lastKnownPlayerPos = threatPosition;
            _alertIconHideAt = Time.time + 1.6f;
            if (CurrentState == EnemySoldierState.PatrolGuard)
                SetState(EnemySoldierState.AlertAdvance);
        }

        public void TriggerLocalizedAlarm(Vector3 threatPosition)
        {
            if (IsDefeated)
                return;

            _alerted = true;
            _lastKnownPlayerPos = threatPosition;
            _alertIconHideAt = Time.time + 1.6f;

            // Subtle alert cue (never a full rifle shot: that reads as phantom gunfire through walls).
            if (AudioManager.Instance && AudioManager.Instance.PlayerHitClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.PlayerHitClip, transform.position, 0.12f, 0.18f, 0.85f);

            // Alert nearby guards within local alarm radius gradually (never instant hive-mind),
            // staying strictly inside the same alarm group when groups are assigned.
            EnemySoldierAI[] nearbyGuards = GetGuardCache();
            foreach (EnemySoldierAI guard in nearbyGuards)
            {
                if (guard == null || guard == this || guard.IsDefeated || guard.IsAlerted)
                    continue;
                if (!string.IsNullOrEmpty(_alarmGroupId) && !string.IsNullOrEmpty(guard._alarmGroupId) &&
                    !string.Equals(_alarmGroupId, guard._alarmGroupId, StringComparison.Ordinal))
                    continue;

                float dist = Vector3.Distance(transform.position, guard.transform.position);
                if (dist <= localAlarmRadius)
                {
                    float delay = Mathf.Lerp(0.15f, allyAlarmReactDelay, Mathf.Clamp01(dist / localAlarmRadius))
                                  + UnityEngine.Random.Range(0f, 0.25f);
                    guard.ScheduleAllyAlarm(threatPosition, delay);
                }
            }

            // An alerted guard in patrol must react immediately, regardless of the
            // stealth flag (which serialized instances may or may not override).
            if (CurrentState == EnemySoldierState.PatrolGuard)
            {
                SetState(EnemySoldierState.AlertAdvance);
            }
        }

        public void ScheduleAllyAlarm(Vector3 threatPosition, float delay)
        {
            if (IsDefeated || _alerted)
                return;

            _hasPendingAllyAlarm = true;
            _pendingAllyAlarmPos = threatPosition;
            _pendingAllyAlarmUntil = Time.time + Mathf.Max(0.05f, delay);
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDefeated || info.Amount <= 0f)
                return;

            float mult = 1f;
            if (info.Type == DamageType.Bullet)
            {
                Vector3 localHit = transform.InverseTransformPoint(info.HitPoint);
                if (localHit.y >= headshotLocalY)
                    mult = headshotMultiplier;
            }
            else if (info.Type == DamageType.Melee && !_alerted)
            {
                mult = 2.2f; // Unaware stealth melee takedown (50 * 2.2 = 110 >= 90 HP)
            }

            float previousHealth = _currentHealth;
            _currentHealth = Mathf.Max(0f, _currentHealth - info.Amount * mult);
            if (_currentHealth > 0f)
                _flinchTimer = 0.14f;
            Damaged?.Invoke(info);

            // Stealth takedown: a lethal melee blow on an unaware guard is always silent.
            bool silentStealthKill = _currentHealth <= 0f
                                     && info.Type == DamageType.Melee
                                     && !_alerted;
            Vector3 fatalDir = info.Direction.sqrMagnitude > 0.001f
                ? info.Direction
                : (info.Source ? (transform.position - info.Source.transform.position) : transform.forward);
            bool dramaticKill = mult > 1.5f || info.Type == DamageType.Explosion || info.Type == DamageType.Rocket;
            if (silentStealthKill)
            {
                Die(fatalDir, dramaticKill);
                return;
            }

            if (_currentHealth > 0f && previousHealth > 0f)
            {
                Vector3 threat = info.Source ? info.Source.transform.position : transform.position;
                bool wasUnalerted = !_alerted;
                TriggerLocalizedAlarm(threat);
                if (wasUnalerted && info.Source && info.Source.GetComponentInParent<PlayerMotor>())
                    OnPlayerSpotted?.Invoke(this, threat);
            }

            if (_currentHealth <= 0f)
            {
                Die(fatalDir, dramaticKill);
                return;
            }
        }

        // Shared 1-second guard cache so alarm / gunshot propagation never scans the whole
        // scene on every shot. Reset on subsystem registration for Fast Enter Play Mode.
        private static EnemySoldierAI[] s_guardCache;
        private static float s_guardCacheUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            s_guardCache = null;
            s_guardCacheUntil = 0f;
            OnPlayerSpotted = null;
        }

        private static EnemySoldierAI[] GetGuardCache()
        {
            if (s_guardCache == null || Time.time >= s_guardCacheUntil || Time.time < s_guardCacheUntil - 2f)
            {
                s_guardCache = FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude);
                s_guardCacheUntil = Time.time + 1f;
            }
            return s_guardCache;
        }

        private void Die() => Die(transform.forward, false);

        private void Die(Vector3 hitDir, bool dramatic)
        {
            if (IsDefeated)
                return;

            CurrentState = EnemySoldierState.Dead;
            _hasLineOfSight = false;
            _burstShotsRemaining = 0;
            _stealthDetection = 0f;
            _isRepositioning = false;
            _coverMoveInProgress = false;
            _hasPendingAllyAlarm = false;

            Vector3 flatDir = new Vector3(hitDir.x, 0f, hitDir.z);
            if (flatDir.sqrMagnitude < 0.0001f) flatDir = transform.forward;
            else flatDir.Normalize();
            Vector3 localDir = transform.InverseTransformDirection(flatDir);
            Vector3 fallAxis = Vector3.Cross(Vector3.up, localDir);
            if (fallAxis.sqrMagnitude < 0.0001f) fallAxis = Vector3.right;
            _deathFallLocalAxis = fallAxis.normalized;
            _deathFallSign = _deathFallLocalAxis.x >= 0f ? 1f : -1f;
            _deathCollapseDuration = dramatic ? 0.27f : 0.38f;
            _deathDustSpawned = false;

            if (_agent)
            {
                if (_agent.enabled && _agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                    _agent.ResetPath();
                }
                _agent.enabled = false;
            }

            foreach (Collider col in GetComponentsInChildren<Collider>(true))
                col.enabled = false;

            _isCollapsing = true;
            _deathAnimProgress = 0f;
            if (_muzzleLight) _muzzleLight.enabled = false;
            _muzzleLightTimer = 0f;
            if (_alertIcon) _alertIcon.gameObject.SetActive(false);

            TargetDefeated?.Invoke(this);
        }

        private void EvaluatePerception()
        {
            Vector3 playerEye = GetPlayerTargetPoint();
            Vector3 origin = eyePoint ? eyePoint.position : (transform.position + Vector3.up * 1.55f);
            Vector3 toPlayer = playerEye - origin;
            float dist = toPlayer.magnitude;

            if (dist > detectionRange)
            {
                _hasLineOfSight = false;
                _wasSeeingPlayer = false;
                return;
            }

            Vector3 flatToPlayer = new Vector3(toPlayer.x, 0f, toPlayer.z);
            float angle = flatToPlayer.sqrMagnitude > 0.01f
                ? Vector3.Angle(transform.forward, flatToPlayer.normalized)
                : 0f;

            bool withinConeOrAlert = _alerted || dist <= proximityAlertRadius || angle <= fieldOfView * 0.5f;
            if (!withinConeOrAlert)
            {
                _hasLineOfSight = false;
                _wasSeeingPlayer = false;
                return;
            }

            _hasLineOfSight = HasClearRayToPlayer(origin, toPlayer.normalized, dist);
            if (_hasLineOfSight)
            {
                if (!_wasSeeingPlayer)
                    OnPlayerSpotted?.Invoke(this, _playerTransform.position);
                _wasSeeingPlayer = true;
                _alerted = true;
                _lastSawPlayerAt = Time.time;
                _lastKnownPlayerPos = _playerTransform.position;

                if (dist <= preferredAttackRange)
                    SetState(EnemySoldierState.Attack);
                else
                    SetState(EnemySoldierState.AlertAdvance);
            }
            else
            {
                _wasSeeingPlayer = false;
                if (_alerted && CurrentState == EnemySoldierState.Attack)
                {
                    if (_hasLineOfSight == false && Vector3.Distance(transform.position, _lastKnownPlayerPos) <= preferredAttackRange + 10f && _suppressiveShotsRemaining == 0)
                    {
                        _suppressiveShotsRemaining = 2;
                        _nextSuppressiveShotAt = Time.time + 0.18f;
                    }
                    SetState(EnemySoldierState.AlertAdvance);
                }
            }
        }

        private void UpdateStealthDetection(float dt)
        {
            if (!_playerTransform)
                return;

            // Compute effective sight range (reduced when player crouches)
            float effectiveSightRange = stealthSightRange;
            bool playerCrouching = _playerMotor && _playerMotor.IsCrouching;
            if (playerCrouching)
            {
                effectiveSightRange = stealthSightRange * 0.65f;
            }

            // Compute effective proximity radius
            float effectiveProximityRadius = playerCrouching ? 3.5f : 6.5f;

            Vector3 playerEye = GetPlayerTargetPoint();
            Vector3 origin = eyePoint ? eyePoint.position : (transform.position + Vector3.up * 1.55f);
            Vector3 toPlayer = playerEye - origin;
            float dist = toPlayer.magnitude;
            float flatDist = new Vector3(toPlayer.x, 0f, toPlayer.z).magnitude;

            // Check if player is within effective range
            if (dist > effectiveSightRange && flatDist > effectiveProximityRadius)
            {
                // Decay detection when player is out of range
                _stealthDetection = Mathf.Max(0f, _stealthDetection - detectionDecayRate * dt);
                return;
            }

            // Check if player is within FOV (for vision cone detection)
            Vector3 flatToPlayer = new Vector3(toPlayer.x, 0f, toPlayer.z);
            float angle = flatToPlayer.sqrMagnitude > 0.01f
                ? Vector3.Angle(transform.forward, flatToPlayer.normalized)
                : 0f;

            // Check for clear ray to player
            bool hasLineOfSight = HasClearRayToPlayer(origin, toPlayer.normalized, dist);

            // Compute distance factor (closer = faster detection)
            float distanceFactor = 1f - Mathf.Clamp01(flatDist / effectiveSightRange);

            // Vision cone check (with reduced FOV for stealth)
            bool withinCone = angle <= stealthFov * 0.5f;

            // Proximity check (for when player is behind cover or very close)
            bool withinProximity = flatDist <= effectiveProximityRadius;

            if ((withinCone || withinProximity) && hasLineOfSight)
            {
                float fillAmount = detectionFillRate * Mathf.Lerp(0.4f, 1.35f, distanceFactor) * (playerCrouching ? 0.55f : 1.0f) * dt;
                _stealthDetection = Mathf.Min(1f, _stealthDetection + fillAmount);

                if (_stealthDetection >= 1f)
                {
                    OnPlayerSpotted?.Invoke(this, _playerTransform.position);
                    TriggerLocalizedAlarm(_playerTransform.position);
                }
            }
            else
            {
                // Decay detection when player is not in view
                _stealthDetection = Mathf.Max(0f, _stealthDetection - detectionDecayRate * dt);
            }
        }

        private bool HasClearRayToPlayer(Vector3 origin, Vector3 dir, float distance)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, distance, sightAndShotMask & ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider)
                    continue;
                if (hit.collider.transform.IsChildOf(transform))
                    continue;
                if (_playerTransform && hit.collider.transform.IsChildOf(_playerTransform))
                    return true;

                // Blocked by solid world geometry, barricade, or vehicle
                return false;
            }

            return true;
        }

        private void UpdatePatrol(float dt)
        {
            if (patrolWaypoints == null || patrolWaypoints.Length == 0 || !_agent || !_agent.enabled || !_agent.isOnNavMesh)
                return;

            if (!_agent.pathPending && _agent.remainingDistance <= Mathf.Max(0.4f, _agent.stoppingDistance + 0.25f))
            {
                _patrolWaitTimer += dt;
                if (_patrolWaitTimer >= waypointWaitSeconds)
                {
                    _patrolWaitTimer = 0f;
                    _patrolIndex = (_patrolIndex + 1) % patrolWaypoints.Length;
                    if (patrolWaypoints[_patrolIndex])
                        _agent.SetDestination(patrolWaypoints[_patrolIndex].position);
                }
            }
        }

        private void UpdateAdvance(float dt)
        {
            if (!_agent || !_agent.enabled || !_agent.isOnNavMesh)
                return;

            if (_agent.isStopped)
                _agent.isStopped = false;

            if (Time.time >= _nextPathUpdateTime)
            {
                _nextPathUpdateTime = Time.time + pathUpdateInterval;
                if (_hasLineOfSight && _playerTransform)
                {
                    _lastKnownPlayerPos = _playerTransform.position;
                    _lastKnownPosUpdatedAt = Time.time;
                }
                else if (_playerTransform)
                {
                    // Realistic tactical search / radio update: maintain heightened memory for 14s
                    // (refresh every 1.8s while memory is hot, 3.5s afterwards) so guards stay relentless.
                    float distToLast = Vector3.Distance(transform.position, _lastKnownPlayerPos);
                    float refreshInterval = (Time.time - _lastSawPlayerAt <= _alertMemorySeconds) ? 1.8f : 3.5f;
                    if (distToLast <= 3.0f || Time.time - _lastKnownPosUpdatedAt >= refreshInterval)
                    {
                        _lastKnownPlayerPos = _playerTransform.position;
                        _lastKnownPosUpdatedAt = Time.time;
                    }
                }
                _agent.SetDestination(_lastKnownPlayerPos);
            }

            if (_suppressiveShotsRemaining > 0 && Time.time >= _nextSuppressiveShotAt &&
                (!useCombatSlotBudget || EnemyAssaultDirector.ActiveInstance == null || HasAttackSlot))
            {
                FireSuppressiveShot();
                _suppressiveShotsRemaining--;
                _nextSuppressiveShotAt = Time.time + 0.16f;
            }

            FacePoint(_hasLineOfSight && _playerTransform ? _playerTransform.position : _lastKnownPlayerPos, dt, 6f);
        }

        private void FireSuppressiveShot()
        {
            Vector3 origin = muzzlePoint ? muzzlePoint.position : (transform.position + Vector3.up * 1.4f);
            Vector3 target = _lastKnownPlayerPos + Vector3.up * 1.15f;
            Vector3 baseDir = target - origin;
            float dist = baseDir.magnitude;
            if (dist < 0.2f) return;
            baseDir /= dist;

            Vector3 localRight = Vector3.Cross(Vector3.up, baseDir);
            if (localRight.sqrMagnitude < 0.0001f) localRight = transform.right;
            else localRight.Normalize();
            Vector3 localUp = Vector3.Cross(baseDir, localRight).normalized;
            float spread = shotSpreadDegrees * 1.4f;
            Vector3 shotDir = (Quaternion.AngleAxis(UnityEngine.Random.Range(-spread, spread), localRight)
                * (Quaternion.AngleAxis(UnityEngine.Random.Range(-spread, spread), localUp) * baseDir)).normalized;

            float maxDist = Mathf.Min(dist + 12f, detectionRange + 15f);
            Vector3 tracerEnd = origin + shotDir * maxDist;
            RaycastHit[] hits = Physics.RaycastAll(origin, shotDir, maxDist, sightAndShotMask & ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(transform)) continue;
                tracerEnd = hit.point;
                if (_playerTransform && hit.collider.transform.IsChildOf(_playerTransform))
                {
                    if (_playerHealth)
                        _playerHealth.TakeDamage(new DamageInfo { Amount = damagePerShot, HitPoint = hit.point, HitNormal = hit.normal, Direction = shotDir, Source = gameObject, Type = DamageType.Bullet });
                }
                else
                {
                    MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnImpact(hit.point, hit.normal, MobileTacticalFPS.VFX.ImpactSurface.Concrete);
                }
                break;
            }

            if (muzzleFlashPrefab && muzzlePoint)
                Instantiate(muzzleFlashPrefab, origin, muzzlePoint.rotation);
            TriggerEnemyMuzzleLight(origin);
            if (AudioManager.Instance && AudioManager.Instance.RifleShotClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.RifleShotClip, origin, 0.30f, 0.08f, 0.85f);
            ShowTracer(origin, tracerEnd);
            SuppressiveShotsFiredCount++;
        }

        private void UpdateAttack(float dt)
        {
            Vector3 targetPos = _playerTransform ? _playerTransform.position : _lastKnownPlayerPos;

            // Tactical budget check: if no attack slot, don't fire! Instead change cover / flank.
            if (useCombatSlotBudget && EnemyAssaultDirector.ActiveInstance != null && !HasAttackSlot)
            {
                _burstShotsRemaining = 0;
                UpdateNonSlotManeuver(dt, targetPos);
                return;
            }

            _coverMoveInProgress = false;

            if (!_isRepositioning && _agent && _agent.enabled && _agent.isOnNavMesh && !_agent.isStopped)
            {
                _agent.isStopped = true;
            }

            FacePoint(targetPos, dt, 9f);

            if (!_hasLineOfSight || _isRepositioning)
                return;

            if (Time.time < _stateTimer)
                return;

            if (_burstShotsRemaining <= 0)
            {
                if (Time.time >= _nextBurstTime)
                {
                    int jitter = burstShotJitter > 0 ? UnityEngine.Random.Range(-burstShotJitter, burstShotJitter + 1) : 0;
                    _burstShotsRemaining = Mathf.Max(1, shotsPerBurst + jitter);
                }
                return;
            }

            if (Time.time >= _nextBurstShotTime)
            {
                FireAtPlayer();
                _burstShotsRemaining--;
                if (_burstShotsRemaining > 0)
                {
                    _nextBurstShotTime = Time.time + timeBetweenBurstShots + UnityEngine.Random.Range(0f, 0.05f);
                }
                else
                {
                    _nextBurstTime = Time.time + burstCooldown + UnityEngine.Random.Range(0f, burstCooldownRandomness);

                    // Tactical repositioning after burst (50% chance)
                    if (UnityEngine.Random.value >= 0.5f && _agent && _agent.enabled && _agent.isOnNavMesh)
                    {
                        StartTacticalReposition();
                    }
                }
            }
        }

        private void UpdateNonSlotManeuver(float dt, Vector3 playerPos)
        {
            if (!_agent || !_agent.enabled || !_agent.isOnNavMesh)
                return;

            FacePoint(playerPos, dt, 5f);

            if (_coverMoveInProgress && Time.time >= _nextCoverMoveUntil)
            {
                _coverMoveInProgress = false;
                if (_agent.isOnNavMesh)
                    _agent.isStopped = true;
            }

            if (_coverMoveInProgress)
                return;

            if (Time.time < _nextCoverMoveTime)
                return;

            _nextCoverMoveTime = Time.time + coverMoveInterval + UnityEngine.Random.Range(0f, 1.4f);

            Vector3 toPlayer = playerPos - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.01f)
                return;

            Vector3 forward = toPlayer.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            float dist = toPlayer.magnitude;
            float sideSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;

            // Prefer a flanking advance (toward + sideways); back off if too close.
            float forwardOffset = dist > preferredAttackRange * 0.85f
                ? UnityEngine.Random.Range(2.0f, 5.0f)
                : UnityEngine.Random.Range(-3.0f, 1.0f);
            Vector3 candidate = transform.position
                                + side * sideSign * UnityEngine.Random.Range(flankMoveDistance * 0.6f, flankMoveDistance)
                                + forward * forwardOffset;

            Vector3 destination;
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                destination = hit.position;
            else
                return;

            _agent.isStopped = false;
            _agent.SetDestination(destination);
            _coverMoveInProgress = true;
            _nextCoverMoveUntil = Time.time + coverMoveDuration + UnityEngine.Random.Range(0f, 0.8f);
        }

        private void TriggerEnemyMuzzleLight(Vector3 worldPos)
        {
            if (!_muzzleLight)
            {
                GameObject go = new GameObject("EnemyMuzzleLight");
                _muzzleLight = go.AddComponent<Light>();
                _muzzleLight.type = LightType.Point;
                _muzzleLight.range = 7.5f;
                _muzzleLight.color = new Color(1f, 0.65f, 0.25f);
                _muzzleLight.shadows = LightShadows.None;
                _muzzleLight.renderMode = LightRenderMode.Auto;
            }
            _muzzleLight.transform.position = worldPos;
            _muzzleLight.intensity = 5.5f;
            _muzzleLight.enabled = true;
            _muzzleLightTimer = 0.055f;
        }

        private void EnsureAlertIcon()
        {
            if (_alertIcon) return;
            GameObject go = new GameObject("OverheadAlertIcon");
            go.transform.SetParent(transform, false);
            float height = eyePoint ? (eyePoint.localPosition.y + 0.48f) : 2.02f;
            go.transform.localPosition = new Vector3(0f, height, 0f);
            _alertIcon = go.AddComponent<TMPro.TextMeshPro>();
            _alertIcon.fontSize = 3.2f;
            _alertIcon.alignment = TMPro.TextAlignmentOptions.Center;
            _alertIcon.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            _alertIcon.rectTransform.sizeDelta = new Vector2(1.2f, 1.2f);
            _alertIcon.fontStyle = TMPro.FontStyles.Bold;
            go.SetActive(false);
        }

        private void UpdateAlertIcon()
        {
            bool showAlarm = _alerted && Time.time < _alertIconHideAt;
            bool showSuspicion = !_alerted && _stealthDetection > 0.12f;
            if (!showAlarm && !showSuspicion)
            {
                if (_alertIcon && _alertIcon.gameObject.activeSelf)
                    _alertIcon.gameObject.SetActive(false);
                return;
            }
            EnsureAlertIcon();
            if (!_alertIcon) return;
            if (!_alertIcon.gameObject.activeSelf) _alertIcon.gameObject.SetActive(true);
            _alertIcon.text = showAlarm ? "!" : "?";
            _alertIcon.color = showAlarm ? new Color(1f, 0.22f, 0.16f, 1f) : new Color(1f, 0.78f, 0.18f, 1f);
            Camera cam = Camera.main;
            if (cam)
            {
                Vector3 toCam = _alertIcon.transform.position - cam.transform.position;
                if (toCam.sqrMagnitude > 0.01f)
                    _alertIcon.transform.rotation = Quaternion.LookRotation(toCam);
            }
        }

        private void StartTacticalReposition()
        {
            if (!_agent || !_agent.enabled || !_agent.isOnNavMesh)
                return;

            // Sample a nearby NavMesh point 3-5m sideways
            Vector3 sideOffset = transform.right * UnityEngine.Random.Range(-5f, 5f);
            Vector3 targetPos = transform.position + sideOffset;

            if (!NavMesh.SamplePosition(targetPos, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                return;

            _repositionTarget = hit.position;
            _isRepositioning = true;
            _repositionUntil = Time.time + 1.5f;
            _agent.isStopped = false;
            _agent.SetDestination(_repositionTarget);
        }

        private void UpdateRepositioning(float dt)
        {
            if (!_agent || !_agent.enabled || !_agent.isOnNavMesh)
            {
                _isRepositioning = false;
                return;
            }

            if (Time.time >= _repositionUntil)
            {
                _isRepositioning = false;
                return;
            }

            // Face the player while repositioning
            if (_playerTransform)
                FacePoint(_playerTransform.position, dt, 6f);
        }

        private void FireAtPlayer()
        {
            if (!_playerTransform || (_playerHealth && _playerHealth.IsDead))
                return;

            Vector3 origin = muzzlePoint ? muzzlePoint.position : (transform.position + Vector3.up * 1.4f);
            Vector3 playerTarget = GetPlayerTargetPoint();
            Vector3 toTarget = playerTarget - origin;
            float distToTarget = toTarget.magnitude;
            if (distToTarget < 0.01f) return;
            Vector3 baseDir = toTarget / distToTarget;

            // Ensure muzzle actually clears waist-high cover instead of shooting endlessly into it.
            RaycastHit[] muzzleHits = Physics.RaycastAll(origin, baseDir, distToTarget, sightAndShotMask & ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            Array.Sort(muzzleHits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit mh in muzzleHits)
            {
                if (!mh.collider || mh.collider.transform.IsChildOf(transform)) continue;
                if (!mh.collider.transform.IsChildOf(_playerTransform))
                {
                    StartTacticalReposition();
                    return;
                }
                break;
            }

            float spread = shotSpreadDegrees;

            // FIX: Crouching makes player HARDER to hit (spread *= 1.25f)
            if (_playerMotor && _playerMotor.IsCrouching)
                spread *= 1.25f;

            // FIX: Sprinting/strafing makes player HARDER to hit (spread *= 1.20f)
            if (_playerMotor && _playerMotor.PlanarSpeed > 4f)
                spread *= 1.20f;

            // Apply spread in the shot's local right/up frame so east-west shots keep vertical spread.
            Vector3 localRight = Vector3.Cross(Vector3.up, baseDir);
            if (localRight.sqrMagnitude < 0.0001f) localRight = transform.right;
            else localRight.Normalize();
            Vector3 localUp = Vector3.Cross(baseDir, localRight).normalized;
            float sx = UnityEngine.Random.Range(-spread, spread);
            float sy = UnityEngine.Random.Range(-spread, spread);
            Vector3 shotDir = (Quaternion.AngleAxis(sx, localRight) * (Quaternion.AngleAxis(sy, localUp) * baseDir)).normalized;
            float maxDist = detectionRange + 15f;
            Vector3 tracerEnd = origin + shotDir * maxDist;

            RaycastHit[] hits = Physics.RaycastAll(origin, shotDir, maxDist, sightAndShotMask & ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(transform))
                    continue;

                tracerEnd = hit.point;
                if (_playerTransform && hit.collider.transform.IsChildOf(_playerTransform))
                {
                    if (_playerHealth)
                    {
                        _playerHealth.TakeDamage(new DamageInfo
                        {
                            Amount = damagePerShot,
                            HitPoint = hit.point,
                            HitNormal = hit.normal,
                            Direction = shotDir,
                            Source = gameObject,
                            Type = DamageType.Bullet
                        });
                    }
                }
                else
                {
                    MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnImpact(
                        hit.point, hit.normal, MobileTacticalFPS.VFX.ImpactSurface.Concrete);
                }
                break;
            }

            if (muzzleFlashPrefab && muzzlePoint)
                Instantiate(muzzleFlashPrefab, origin, muzzlePoint.rotation);
            TriggerEnemyMuzzleLight(origin);

            if (AudioManager.Instance && AudioManager.Instance.RifleShotClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.RifleShotClip, origin, 0.34f, 0.08f, 0.88f);

            ShowTracer(origin, tracerEnd);
        }

        private void SetState(EnemySoldierState next)
        {
            if (CurrentState == next || CurrentState == EnemySoldierState.Dead)
                return;

            CurrentState = next;
            if (next == EnemySoldierState.Attack)
            {
                _stateTimer = Time.time + firstShotReactionDelay + UnityEngine.Random.Range(0f, reactionDelayRandomness);
                _burstShotsRemaining = 0;
                _nextBurstTime = _stateTimer + UnityEngine.Random.Range(0.05f, 0.45f);
            }
        }

        private void UpdateProceduralLimbs(float dt, bool aiming)
        {
            float speed = (_agent && _agent.enabled) ? _agent.velocity.magnitude : 0f;
            float swing = 0f;
            if (speed > 0.15f)
            {
                _walkCycle += dt * Mathf.Max(4f, speed * 2.4f);
                swing = Mathf.Sin(_walkCycle) * 28f;
            }
            else
            {
                _walkCycle = 0f;
            }

            if (leftLegPivot) leftLegPivot.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (rightLegPivot) rightLegPivot.localRotation = Quaternion.Euler(-swing, 0f, 0f);

            if (aiming)
            {
                if (rightArmPivot) rightArmPivot.localRotation = Quaternion.Slerp(rightArmPivot.localRotation, Quaternion.Euler(-74f, 0f, 0f), dt * 10f);
                if (leftArmPivot) leftArmPivot.localRotation = Quaternion.Slerp(leftArmPivot.localRotation, Quaternion.Euler(-58f, 22f, 0f), dt * 10f);
            }
            else
            {
                if (rightArmPivot) rightArmPivot.localRotation = Quaternion.Slerp(rightArmPivot.localRotation, Quaternion.Euler(-swing * 0.55f, 0f, 0f), dt * 8f);
                if (leftArmPivot) leftArmPivot.localRotation = Quaternion.Slerp(leftArmPivot.localRotation, Quaternion.Euler(swing * 0.55f, 0f, 0f), dt * 8f);
            }
        }

        private void UpdateDeathCollapse(float dt)
        {
            if (!_isCollapsing || !visualRoot)
                return;

            _deathAnimProgress = Mathf.Min(1f, _deathAnimProgress + dt / Mathf.Max(0.1f, _deathCollapseDuration));
            float ease = 1f - Mathf.Pow(1f - _deathAnimProgress, 3f);
            visualRoot.localRotation = Quaternion.AngleAxis(86f * ease, _deathFallLocalAxis);
            visualRoot.localPosition = new Vector3(0f, Mathf.Lerp(0f, 0.14f, ease), 0f);

            if (_deathAnimProgress >= 0.85f && !_deathDustSpawned)
            {
                _deathDustSpawned = true;
                MobileTacticalFPS.VFX.ImpactVfxSpawner.SpawnImpact(
                    transform.position + Vector3.up * 0.12f, Vector3.up, MobileTacticalFPS.VFX.ImpactSurface.Dirt);
            }

            if (_deathAnimProgress >= 1f)
                _isCollapsing = false;
        }

        private void FacePoint(Vector3 point, float dt, float speed)
        {
            Vector3 flat = point - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.001f)
                return;

            Quaternion target = Quaternion.LookRotation(flat.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-speed * dt));
        }

        private Vector3 GetPlayerTargetPoint()
        {
            if (!_playerTransform)
                return transform.position + transform.forward * 10f;

            // Aim at the actual center of the player's current capsule so a
            // crouching player is not silently "under" the aim point.
            float height = _playerMotor ? _playerMotor.CurrentHeight : 1.8f;
            return _playerTransform.position + Vector3.up * (height * 0.62f);
        }

        private void ResolvePlayer()
        {
            if (!_playerTransform || !_playerMotor)
            {
                PlayerMotor motor = FindAnyObjectByType<PlayerMotor>();
                if (motor)
                {
                    _playerMotor = motor;
                    _playerTransform = motor.transform;
                    _playerHealth = motor.GetComponent<HealthComponent>();
                }
            }
        }

        private void CreateTracerLine()
        {
            GameObject go = new GameObject("EnemyTracerLine");
            go.transform.SetParent(transform, false);
            _tracerLine = go.AddComponent<LineRenderer>();
            _tracerLine.enabled = false;
            _tracerLine.positionCount = 2;
            _tracerLine.startWidth = 0.02f;
            _tracerLine.endWidth = 0.008f;
            _tracerLine.useWorldSpace = true;
            _tracerLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _tracerLine.receiveShadows = false;

            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (s)
            {
                _tracerMat = new Material(s);
                Color c = new Color(1f, 0.42f, 0.16f, 0.35f);
                _tracerMat.color = c;
                _tracerLine.sharedMaterial = _tracerMat;
            }
            _tracerLine.startColor = new Color(1f, 0.72f, 0.2f, 0.40f);
            _tracerLine.endColor = new Color(1f, 0.28f, 0.12f, 0.10f);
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
            yield return new WaitForSeconds(0.06f);
            if (_tracerLine)
                _tracerLine.enabled = false;
            _tracerRoutine = null;
        }

        // Public static helper for gunshot sound notification
        public static void NotifyGunshotSound(Vector3 position, float hearingRadius = 22f)
        {
            EnemySoldierAI[] guards = GetGuardCache();
            foreach (EnemySoldierAI guard in guards)
            {
                if (guard == null || guard.IsDefeated)
                    continue;

                float effectiveRadius = guard.gunshotHearingRadius > 0f
                    ? Mathf.Min(hearingRadius, guard.gunshotHearingRadius)
                    : hearingRadius;
                float dist = Vector3.Distance(position, guard.transform.position);
                if (dist > effectiveRadius)
                    continue;

                if (guard.stealthModeEnabled && !guard._alerted)
                {
                    // Stealth guards within hearing radius grow suspicious, then raise the alarm.
                    guard._stealthDetection = Mathf.Min(1f, guard._stealthDetection + 0.45f);
                    if (guard._stealthDetection >= 1f)
                    {
                        OnPlayerSpotted?.Invoke(guard, position);
                        guard.TriggerLocalizedAlarm(position);
                    }
                }
                else if (!guard._alerted)
                {
                    // Non-stealth guards investigate gunfire in their vicinity.
                    guard.TriggerAlert(position);
                }
            }
        }
    }
}
