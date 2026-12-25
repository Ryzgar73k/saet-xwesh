using System;
using FpsGame.Gameplay;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using MobileTacticalFPS.VFX;
using UnityEngine;

namespace MobileTacticalFPS.Gameplay
{
    /// <summary>
    /// Elevated watchtower sentry operating a TowerSearchlight. Implements IDamageable
    /// (intentionally NOT EnemySoldierAI so resident patrol target count stays unchanged).
    /// Killing the sentry disables the tower searchlight cleanly.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WatchtowerSentry : MonoBehaviour, IDamageable
    {
        [SerializeField] private TowerSearchlight towerSearchlight;
        [SerializeField] private Transform towerRoot;
        [SerializeField, Min(1f)] private float maxHealth = 60f;
        [SerializeField, Min(5f)] private float fireRange = 58f;
        [SerializeField, Min(1f)] private float damagePerShot = 7f;
        [SerializeField, Min(0.1f)] private float reactionDelay = 0.85f;
        [SerializeField, Min(0.2f)] private float burstCooldown = 2.0f;
        [SerializeField, Min(1)] private int shotsPerBurst = 2;
        [SerializeField, Min(0.05f)] private float timeBetweenBurstShots = 0.16f;
        [SerializeField, Range(0f, 12f)] private float shotSpreadDegrees = 4.2f;
        [SerializeField] private float headshotLocalY = 1.38f;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private LayerMask sightMask = ~0;
        [SerializeField] private bool autonomousWithoutEncounter = true;

        private float _currentHealth;
        private bool _provoked;
        private bool _isDead;
        private bool _hasTargetLock;
        private float _lockElapsed;
        private float _nextBurstAt;
        private float _nextShotAt;
        private int _burstRemaining;
        private Vector3 _baseLocalPos;
        private float _collapseProgress;
        private Light _muzzleLight;
        private float _muzzleTimer;
        private LineRenderer _tracerLine;
        private Material _tracerMat;
        private float _tracerHideAt;
        private PlayerMotor _player;
        private HealthComponent _playerHealth;
        private ConvoyEncounterController _encounter;
        private MissionSequenceController _sequence;
        private MissionManager _mission;
        private MissionPresentationController _presentation;
        private PlayerHudController _hud;
        private Transform _cachedTowerRoot;
        private Transform _cachedTowerParent;

        public bool IsDead => _isDead;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => maxHealth;
        public float HeadshotLocalY => headshotLocalY;
        public int ShotsFiredCount { get; private set; }
        public bool IsEngaging => !_isDead && _hasTargetLock;
        public TowerSearchlight Searchlight => towerSearchlight;

        public event Action<WatchtowerSentry> OnSentryKilled;

        public void Configure(TowerSearchlight searchlight, Transform visuals = null)
        {
            towerSearchlight = searchlight;
            if (visuals) visualRoot = visuals;
        }

        public void ConfigureCombat(float hp, float range, float dmg, float reaction, float burstCd, int shots, float spread, bool autonomous = true)
        {
            maxHealth = Mathf.Max(1f, hp);
            _currentHealth = maxHealth;
            fireRange = Mathf.Max(5f, range);
            damagePerShot = Mathf.Max(0.5f, dmg);
            reactionDelay = Mathf.Max(0.1f, reaction);
            burstCooldown = Mathf.Max(0.25f, burstCd);
            shotsPerBurst = Mathf.Max(1, shots);
            shotSpreadDegrees = Mathf.Max(0f, spread);
            autonomousWithoutEncounter = autonomous;
        }

        private void Awake()
        {
            _currentHealth = maxHealth;
            _baseLocalPos = transform.localPosition;
            if (!visualRoot) visualRoot = transform.Find("VisualRoot") ?? transform;
            CreateTracer();
        }

        private void Start()
        {
            _player = FindAnyObjectByType<PlayerMotor>();
            if (_player) _playerHealth = _player.GetComponent<HealthComponent>();
            _encounter = FindAnyObjectByType<ConvoyEncounterController>();
            _sequence = FindAnyObjectByType<MissionSequenceController>();
            _mission = FindAnyObjectByType<MissionManager>();
            _presentation = FindAnyObjectByType<MissionPresentationController>();
            _hud = FindAnyObjectByType<PlayerHudController>();
        }

        private void OnDisable()
        {
            if (_muzzleLight) _muzzleLight.enabled = false;
            _muzzleTimer = 0f;
            if (_tracerLine) _tracerLine.enabled = false;
        }

        private void OnDestroy()
        {
            if (_tracerMat) Destroy(_tracerMat);
            if (_muzzleLight) Destroy(_muzzleLight.gameObject);
        }

        private Transform ResolveTowerRoot()
        {
            if (towerRoot) return towerRoot;
            Transform parent = transform.parent;
            if (!parent) return transform;
            if (_cachedTowerRoot && _cachedTowerParent == parent)
                return _cachedTowerRoot;
            _cachedTowerParent = parent;
            string pn = parent.name;
            bool looksLikeContainer =
                string.Equals(pn, "Towers", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pn, "Level", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pn, "Environment", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pn, "World", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pn, "Props", StringComparison.OrdinalIgnoreCase);
            if (looksLikeContainer ||
                parent.GetComponentsInChildren<WatchtowerSentry>(true).Length > 1 ||
                parent.GetComponentsInChildren<TowerSearchlight>(true).Length > 1)
            {
                _cachedTowerRoot = transform;
            }
            else
            {
                _cachedTowerRoot = parent;
            }
            return _cachedTowerRoot;
        }

        private void Update()
        {
            if (_muzzleTimer > 0f && _muzzleLight)
            {
                _muzzleTimer -= Time.unscaledDeltaTime;
                if (_muzzleTimer <= 0f)
                {
                    _muzzleTimer = 0f;
                    _muzzleLight.enabled = false;
                }
                else
                {
                    _muzzleLight.intensity = 6f * (_muzzleTimer / 0.055f);
                }
            }

            if (_tracerLine && _tracerLine.enabled && Time.time >= _tracerHideAt)
                _tracerLine.enabled = false;

            if (_isDead)
            {
                if (_collapseProgress < 1f && visualRoot)
                {
                    _collapseProgress = Mathf.Min(1f, _collapseProgress + Time.deltaTime * 2.8f);
                    float eased = 1f - (1f - _collapseProgress) * (1f - _collapseProgress);
                    visualRoot.localRotation = Quaternion.Euler(-84f * eased, 0f, 0f);
                    visualRoot.localPosition = new Vector3(0f, -0.35f * eased, 0f);
                }
                return;
            }

            if (!_player) _player = FindAnyObjectByType<PlayerMotor>();
            if (_player && !_playerHealth) _playerHealth = _player.GetComponent<HealthComponent>();
            if (!_encounter) _encounter = FindAnyObjectByType<ConvoyEncounterController>();
            if (!_sequence) _sequence = FindAnyObjectByType<MissionSequenceController>();
            if (!_mission) _mission = FindAnyObjectByType<MissionManager>();

            if (!_player || (_playerHealth && _playerHealth.IsDead))
            {
                TrackSpotlightIdle(Time.deltaTime);
                return;
            }

            bool missionActive = !_mission || _mission.State == MissionState.InProgress;
            bool observeBlocking = _sequence && _sequence.IsObserveOrBriefingActive;
            bool combatActive;
            if (!missionActive || observeBlocking)
            {
                combatActive = false;
            }
            else if (_encounter)
            {
                bool inConvoyPhases = !_sequence || _sequence.PhaseIndex <= 5;
                combatActive = _provoked || (inConvoyPhases &&
                    (_encounter.IsAlarmed ||
                        (towerSearchlight && !towerSearchlight.IsDisabled &&
                         _encounter.Detection01 >= 0.65f &&
                         towerSearchlight.TryDetect(_player, out _))));
            }
            else
            {
                bool lightSpotted = towerSearchlight && !towerSearchlight.IsDisabled && towerSearchlight.TryDetect(_player, out _);
                float flatDist = Vector3.Distance(
                    new Vector3(transform.position.x, 0f, transform.position.z),
                    new Vector3(_player.transform.position.x, 0f, _player.transform.position.z));
                combatActive = _provoked || (autonomousWithoutEncounter && (lightSpotted || flatDist <= fireRange));
            }

            if (!combatActive)
            {
                _hasTargetLock = false;
                _lockElapsed = 0f;
                _burstRemaining = 0;
                if (!_encounter && towerSearchlight && !towerSearchlight.IsDisabled && towerSearchlight.CurrentAlertLevel > 0f)
                    towerSearchlight.SetAlertLevel(0f, false);
                transform.localPosition = Vector3.Lerp(transform.localPosition, _baseLocalPos, Time.deltaTime * 4f);
                TrackSpotlightIdle(Time.deltaTime);
                return;
            }

            Vector3 eye = transform.position + Vector3.up * 1.45f;
            Vector3 target = _player.transform.position + Vector3.up * Mathf.Clamp(_player.CurrentHeight * 0.65f, 0.7f, 1.35f);
            Vector3 toPlayer = target - eye;
            float dist = toPlayer.magnitude;
            bool canSee = dist <= fireRange && HasClearLineOfSight(eye, toPlayer.normalized, dist);

            if (!canSee)
            {
                _hasTargetLock = false;
                _lockElapsed = 0f;
                _burstRemaining = 0;
                transform.localPosition = Vector3.Lerp(transform.localPosition, _baseLocalPos, Time.deltaTime * 4f);
                FaceWorldPoint(target, Time.deltaTime, 5f);
                return;
            }

            // Step slightly forward toward balcony railing while engaging
            Vector3 flatDir = new Vector3(toPlayer.x, 0f, toPlayer.z).normalized;
            FaceWorldPoint(target, Time.deltaTime, 9f);
            Vector3 stepTarget = _baseLocalPos + (transform.parent ? transform.parent.InverseTransformDirection(flatDir) * 0.25f : Vector3.zero);
            transform.localPosition = Vector3.Lerp(transform.localPosition, stepTarget, Time.deltaTime * 5f);

            if (!_hasTargetLock)
            {
                _hasTargetLock = true;
                _lockElapsed = 0f;
                if (towerSearchlight && !towerSearchlight.IsDisabled)
                    towerSearchlight.SetAlertLevel(1f, true);
                if (!_presentation) _presentation = FindAnyObjectByType<MissionPresentationController>();
                if (_presentation) _presentation.ShowThreat(1f, "KULE NÖBETÇİSİ ATEŞ AÇIYOR · SİPERE GİR", 1.2f);
            }

            _lockElapsed += Time.deltaTime;
            if (_lockElapsed < reactionDelay) return;

            if (_burstRemaining <= 0)
            {
                if (Time.time >= _nextBurstAt)
                    _burstRemaining = Mathf.Max(1, shotsPerBurst);
                return;
            }

            if (Time.time >= _nextShotAt)
            {
                FireShot(eye, target);
                _burstRemaining--;
                if (_burstRemaining > 0)
                    _nextShotAt = Time.time + timeBetweenBurstShots;
                else
                    _nextBurstAt = Time.time + burstCooldown;
            }
        }

        private void TrackSpotlightIdle(float dt)
        {
            if (!towerSearchlight || towerSearchlight.IsDisabled) return;
            Vector3 dir = towerSearchlight.BeamDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            Quaternion wanted = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, wanted, dt * 4f);
        }

        private void FaceWorldPoint(Vector3 point, float dt, float speed)
        {
            Vector3 delta = point - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.001f) return;
            Quaternion wanted = Quaternion.LookRotation(delta.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, wanted, dt * speed);
        }

        private bool HasClearLineOfSight(Vector3 origin, Vector3 dir, float distance)
        {
            Transform ignoredRoot = ResolveTowerRoot();
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, distance, sightMask & ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (!col) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (ignoredRoot && col.transform.IsChildOf(ignoredRoot) && col.GetComponentInParent<PlayerMotor>() == null)
                    continue;
                if (_player && col.transform.IsChildOf(_player.transform))
                    return true;
                return false;
            }
            return true;
        }

        private void FireShot(Vector3 origin, Vector3 target)
        {
            Vector3 baseDir = (target - origin).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, baseDir);
            if (right.sqrMagnitude < 0.001f) right = transform.right;
            else right.Normalize();
            Vector3 up = Vector3.Cross(baseDir, right).normalized;
            Vector3 dir = (Quaternion.AngleAxis(UnityEngine.Random.Range(-shotSpreadDegrees, shotSpreadDegrees), right)
                * (Quaternion.AngleAxis(UnityEngine.Random.Range(-shotSpreadDegrees, shotSpreadDegrees), up) * baseDir)).normalized;

            float maxDist = fireRange + 12f;
            Vector3 tracerEnd = origin + dir * maxDist;
            Transform ignoredRoot = ResolveTowerRoot();
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, maxDist, sightMask & ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (!col || col.transform.IsChildOf(transform)) continue;
                if (ignoredRoot && col.transform.IsChildOf(ignoredRoot) && col.GetComponentInParent<PlayerMotor>() == null)
                    continue;
                tracerEnd = hits[i].point;
                if (_player && col.transform.IsChildOf(_player.transform))
                {
                    if (_playerHealth)
                    {
                        _playerHealth.TakeDamage(new DamageInfo
                        {
                            Amount = damagePerShot,
                            Type = DamageType.Bullet,
                            Source = gameObject,
                            Victim = _player.gameObject,
                            HitPoint = hits[i].point,
                            HitNormal = hits[i].normal,
                            Direction = dir
                        });
                    }
                }
                else
                {
                    ImpactVfxSpawner.SpawnImpact(hits[i].point, hits[i].normal, ImpactSurface.Concrete);
                }
                break;
            }

            if (_tracerLine)
            {
                _tracerLine.SetPosition(0, origin);
                _tracerLine.SetPosition(1, tracerEnd);
                _tracerLine.enabled = true;
                _tracerHideAt = Time.time + 0.08f;
            }

            TriggerMuzzleLight(origin);
            if (AudioManager.Instance && AudioManager.Instance.RifleShotClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.RifleShotClip, origin, 0.52f, 0.06f, 0.85f);
            ShotsFiredCount++;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (_isDead || info.Amount <= 0f) return;
            float mult = 1f;
            if (info.Type == DamageType.Bullet)
            {
                Vector3 localHit = transform.InverseTransformPoint(info.HitPoint);
                if (localHit.y >= headshotLocalY) mult = 2f;
            }
            _provoked = true;
            _currentHealth = Mathf.Max(0f, _currentHealth - info.Amount * mult);
            if (_currentHealth <= 0f)
                Die();
        }

        private void Die()
        {
            if (_isDead) return;
            _isDead = true;
            _burstRemaining = 0;
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
                c.enabled = false;
            if (_muzzleLight) _muzzleLight.enabled = false;
            if (_tracerLine) _tracerLine.enabled = false;
            if (towerSearchlight) towerSearchlight.DisableLight();
            if (!_hud) _hud = FindAnyObjectByType<PlayerHudController>();
            _hud?.ShowKillConfirm("KULE NÖBETÇİSİ İMHA · PROJEKTÖR KAPANDI");
            OnSentryKilled?.Invoke(this);
        }

        private void TriggerMuzzleLight(Vector3 worldPos)
        {
            if (!_muzzleLight)
            {
                GameObject go = new GameObject("SentryMuzzleLight");
                _muzzleLight = go.AddComponent<Light>();
                _muzzleLight.type = LightType.Point;
                _muzzleLight.range = 8f;
                _muzzleLight.color = new Color(1f, 0.68f, 0.25f);
                _muzzleLight.shadows = LightShadows.None;
                _muzzleLight.renderMode = LightRenderMode.Auto;
            }
            _muzzleLight.transform.position = worldPos;
            _muzzleLight.intensity = 6f;
            _muzzleLight.enabled = true;
            _muzzleTimer = 0.055f;
        }

        private void CreateTracer()
        {
            GameObject go = new GameObject("SentryTracer");
            go.transform.SetParent(transform, false);
            _tracerLine = go.AddComponent<LineRenderer>();
            _tracerLine.positionCount = 2;
            _tracerLine.startWidth = 0.055f;
            _tracerLine.endWidth = 0.02f;
            _tracerLine.useWorldSpace = true;
            _tracerLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _tracerLine.receiveShadows = false;
            _tracerLine.enabled = false;
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (sh)
            {
                _tracerMat = new Material(sh) { name = "Proc_SentryTracer" };
                _tracerLine.sharedMaterial = _tracerMat;
            }
            _tracerLine.startColor = new Color(1f, 0.88f, 0.36f, 0.95f);
            _tracerLine.endColor = new Color(1f, 0.42f, 0.14f, 0.45f);
        }
    }
}
