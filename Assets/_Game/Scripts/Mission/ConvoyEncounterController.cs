using System.Collections.Generic;
using FpsGame.Gameplay;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    /// <summary>Single alarm coordinator for Level 01: convoy sight, tower searchlight,
    /// early attack, vehicle speed/return fire, resident soldiers and the stealth HUD.
    /// Phase evaluation remains in MissionSequenceController.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MissionSequenceController))]
    public sealed class ConvoyEncounterController : MonoBehaviour
    {
        [SerializeField] private ConvoyVehicle[] vehicles;
        [SerializeField] private Collider earlyExposureZone;
        [SerializeField] private Transform bendApproachGate;
        [SerializeField] private Transform trapExitGate;
        [SerializeField, Min(1f)] private float stagingSightRange = 9f;
        [SerializeField, Min(1f)] private float combatSightRange = 14f;
        [SerializeField, Range(20f, 180f)] private float visionAngle = 120f;
        [SerializeField, Min(0f)] private float closeNoticeRange = 3.5f;
        [SerializeField, Min(0.2f)] private float exposedSecondsToFire = 1.5f;
        [SerializeField, Min(0.2f)] private float suspicionSeconds = 1.4f;
        [SerializeField, Min(0.2f)] private float searchlightSecondsToAlarm = 1.4f;
        [SerializeField, Min(0f)] private float suspicionDecayPerSecond = 0.45f;
        [SerializeField, Range(1f, 4.5f)] private float alarmSpeedMultiplier = 2.40f;
        [SerializeField, Min(1f)] private float guardShotDamage = 28f;
        [SerializeField, Min(0.1f)] private float guardShotInterval = 0.7f;
        [SerializeField] private bool showVisionArcs = true;
        [SerializeField] private AudioClip alarmSpottedClip;
        [SerializeField] private AudioClip alarmEarlyClip;
        [SerializeField] private AlarmReinforcementController reinforcementController;

        private MissionSequenceController _sequence;
        private MissionPresentationController _presentation;
        private MissionManager _mission;
        private PlayerMotor _player;
        private HealthComponent _health;
        private PlayerHudController _hud;
        private TowerSearchlight[] _searchlights;
        private readonly List<LineRenderer> _arcs = new List<LineRenderer>();
        private readonly List<TowerSearchlight> _seeingTowers = new List<TowerSearchlight>();
        private readonly List<GameObject> _activeTracers = new List<GameObject>();
        private Material _arcMaterial;
        private float _exposure;
        private float _nextShotAt;
        private bool _attackedEarly;
        private float _preparationStartedAt = -1f;
        private bool _approachWarned;
        private bool _convoyReleased;
        private bool _alarmed;
        private bool _soldiersAlarmed;
        private float _detection;
        private float _alertLockUntil;
        private bool _ambushReadyAnnounced;
        private AudioSource _ambushAlarmGuard;

        public bool IsAlarmed => _alarmed;
        public string LastAlarmReason { get; private set; } = string.Empty;
        public float Detection01 => _detection;
        public float SearchlightExposure01 => _detection;
        public bool HasAlarmedSoldiers => _soldiersAlarmed;
        public float SuspicionSeconds => suspicionSeconds;
        public float SearchlightSecondsToAlarm => searchlightSecondsToAlarm;
        public float AlarmSpeedMultiplierValue => alarmSpeedMultiplier;

        public bool AllVehiclesDefeated()
        {
            if (vehicles == null || vehicles.Length == 0) return false;
            foreach (ConvoyVehicle v in vehicles)
                if (v && !v.IsDefeated) return false;
            return true;
        }

        public void NotifyGunshot(Vector3 muzzlePosition, float hearRange = 22f)
        {
            if (!_mission || _mission.State != MissionState.InProgress || !_sequence.IsRunning) return;
            if (AllVehiclesDefeated() || (_sequence != null && _sequence.PhaseIndex >= 6)) return;
            if (_alarmed || vehicles == null) return;
            foreach (ConvoyVehicle vehicle in vehicles)
            {
                if (!vehicle || vehicle.IsDefeated || vehicle.HasEscaped) continue;
                if (Vector3.Distance(vehicle.transform.position, muzzlePosition) <= hearRange)
                {
                    _detection = Mathf.Min(1f, _detection + 0.55f);
                    if (_detection >= 1f)
                        RaiseAlarm(false, "gunshot:" + vehicle.name);
                    break;
                }
            }
        }

        public void ConfigureSight(float stagingRange, float battleRange)
        {
            stagingSightRange = Mathf.Max(1f, stagingRange);
            combatSightRange = Mathf.Max(stagingSightRange, battleRange);
        }

        public void ConfigureAlarm(float speedMultiplier, float secondsToSpot,
            float secondsUnderSearchlight, AudioClip spottedClip, AudioClip earlyClip)
        {
            alarmSpeedMultiplier = Mathf.Clamp(speedMultiplier, 1f, 4.5f);
            suspicionSeconds = Mathf.Max(0.2f, secondsToSpot);
            searchlightSecondsToAlarm = Mathf.Max(0.2f, secondsUnderSearchlight);
            alarmSpottedClip = spottedClip;
            alarmEarlyClip = earlyClip;
        }

        public void Configure(ConvoyVehicle[] convoy) => vehicles = convoy;

        public void ConfigureEarlyExposureZone(Collider zone) => earlyExposureZone = zone;

        // A gate faces along the convoy's travel direction. Its plane is crossed
        // when a vehicle moves from behind it to in front of it.
        public void ConfigureRoadGates(Transform approach, Transform trapExit)
        {
            bendApproachGate = approach;
            trapExitGate = trapExit;
        }

        public void ConfigureGuard(float damage, float interval, float exposureSeconds)
        {
            guardShotDamage = Mathf.Max(1f, damage);
            guardShotInterval = Mathf.Max(0.1f, interval);
            exposedSecondsToFire = Mathf.Max(0.2f, exposureSeconds);
        }

        public void ConfigureReinforcements(AlarmReinforcementController controller) =>
            reinforcementController = controller;

        private void Awake()
        {
            _sequence = GetComponent<MissionSequenceController>();
            _presentation = GetComponent<MissionPresentationController>();
            _mission = GetComponent<MissionManager>();
            _player = FindAnyObjectByType<PlayerMotor>();
            if (_player) _health = _player.GetComponent<HealthComponent>();
            _hud = FindAnyObjectByType<PlayerHudController>();
            _searchlights = FindObjectsByType<TowerSearchlight>(FindObjectsInactive.Include);
            _sequence.PhaseEntered += OnPhaseEntered;
            if (vehicles != null)
                foreach (ConvoyVehicle vehicle in vehicles)
                    if (vehicle)
                    {
                        vehicle.HoldDeparture();
                        vehicle.OnAttacked += OnVehicleAttacked;
                        vehicle.OnBlastHit += OnVehicleDestroyed;
                    }
            if (showVisionArcs) CreateVisionArcs();
            if (_hud) _hud.SetStealthState(false, 0f, false);
        }

        private void OnEnable()
        {
            EnemySoldierAI.OnPlayerSpotted -= OnSoldierSpotted;
            EnemySoldierAI.OnPlayerSpotted += OnSoldierSpotted;
        }

        private void OnDisable()
        {
            EnemySoldierAI.OnPlayerSpotted -= OnSoldierSpotted;
            CleanupActiveTracers();
        }

        private void OnDestroy()
        {
            if (_sequence) _sequence.PhaseEntered -= OnPhaseEntered;
            EnemySoldierAI.OnPlayerSpotted -= OnSoldierSpotted;
            CleanupActiveTracers();
            if (vehicles != null)
                foreach (ConvoyVehicle vehicle in vehicles)
                    if (vehicle)
                    {
                        vehicle.OnAttacked -= OnVehicleAttacked;
                        vehicle.OnBlastHit -= OnVehicleDestroyed;
                    }
            if (_arcMaterial) Destroy(_arcMaterial);
            if (_convoyTracerMat) { Destroy(_convoyTracerMat); _convoyTracerMat = null; }
        }

        private void CleanupActiveTracers()
        {
            for (int i = _activeTracers.Count - 1; i >= 0; i--)
                if (_activeTracers[i]) Destroy(_activeTracers[i]);
            _activeTracers.Clear();
        }

        private void OnVehicleAttacked(ConvoyVehicle vehicle, DamageInfo info)
        {
            if (!_sequence || _sequence.IsTargetPhase) return;
            if (AllVehiclesDefeated() || _sequence.PhaseIndex >= 6) return;
            _attackedEarly = true;
        }

        private void OnVehicleDestroyed(ConvoyVehicle destroyed)
        {
            if (!_mission || _mission.State != MissionState.InProgress || vehicles == null) return;
            bool anySurvivor = false;
            foreach (ConvoyVehicle v in vehicles)
            {
                if (!v || v == destroyed || v.IsDefeated || v.HasEscaped) continue;
                anySurvivor = true;
                v.EnterPanicEscape(3.5f);
            }
            if (anySurvivor && _sequence && _sequence.PhaseIndex == 5 && _presentation)
            {
                _presentation.ShowThreat(1f, "SAĞ KALAN ARAÇ PANİKLE KAÇIYOR!", 4.5f);
            }
        }

        private void OnSoldierSpotted(EnemySoldierAI soldier, Vector3 playerPosition)
        {
            if (!soldier || soldier.IsDefeated) return;
            if (!_mission || _mission.State != MissionState.InProgress || !_sequence.IsRunning) return;
            if (_player && _health && _health.IsDead) return;
            // Once the convoy ambush is resolved, infantry alerts must not replay the
            // "finish planting mines" convoy alarm.
            if (AllVehiclesDefeated() || _sequence.PhaseIndex >= 6) return;
            // Any resident soldier seeing the player opens the same shared alarm as the
            // convoy or the tower searchlight (convoy speed, guards, HUD and radio).
            if (!_alarmed) RaiseAlarm(false, "soldier:" + soldier.name);
        }

        private void OnPhaseEntered(MissionPhase phase, int index)
        {
            if (phase.kind == MissionPhaseKind.PlantMines)
            {
                _preparationStartedAt = Time.time;
                // The convoy is already on the north road while the player works.
                // Terrain, not an artificial countdown, conceals its approach.
                if (!_convoyReleased && vehicles != null)
                {
                    foreach (ConvoyVehicle vehicle in vehicles)
                        if (vehicle && !vehicle.IsDefeated) vehicle.ReleaseDeparture(0f);
                    _convoyReleased = true;
                }
            }
            if (!phase.releaseConvoyOnEnter || vehicles == null || _convoyReleased) return;
            foreach (ConvoyVehicle vehicle in vehicles)
                if (vehicle && !vehicle.IsDefeated) vehicle.ReleaseDeparture(2f);
            _convoyReleased = true;
        }

        private void Update()
        {
            if (!_mission || _mission.State != MissionState.InProgress || !_sequence.IsRunning)
            {
                SetArcsActive(false);
                if (_hud) _hud.SetStealthState(false, 0f, false);
                return;
            }
            if (!_player || !_health || _health.IsDead || vehicles == null) return;

            bool ambushResolved = AllVehiclesDefeated() || _sequence.PhaseIndex >= 6;
            if (ambushResolved)
            {
                SetArcsActive(false);
                if (_hud) _hud.SetStealthState(false, 0f, false);
                return;
            }

            if (_convoyReleased && !_approachWarned && _preparationStartedAt >= 0f &&
                !_sequence.IsTargetPhase && IsConvoyNearBend())
            {
                _approachWarned = true;
                if (_presentation && !_presentation.IsRadioPlaying)
                    _presentation.Announce("Komuta: Konvoy viraja yaklaştı. Mayınları tamamla ve güney sipere çekil!", 5f);
                if (Time.time >= _alertLockUntil && _presentation)
                    _presentation.ShowThreat(0.35f, "KONVOY VİRAJDA · SİPERE ÇEKİL", 5f);
            }

            bool combat = _sequence.IsTargetPhase;
            // In Phase 5 (detonateAllMines), announce "vehicles are on the mine line" only
            // once the lead vehicle is actually approaching the mine strip.
            if (combat && _sequence.CurrentPhase != null && _sequence.CurrentPhase.detonateAllMines &&
                !_ambushReadyAnnounced && IsLeadVehicleNearMineLine(-6f))
            {
                _ambushReadyAnnounced = true;
                if (_presentation)
                    _presentation.PlayAlert(_sequence.CurrentPhase.radioClip,
                        string.IsNullOrWhiteSpace(_sequence.CurrentPhase.radioSubtitle)
                            ? "Komuta: Üç araç mayın hattında. Tek komutla üç mayını patlat!"
                            : _sequence.CurrentPhase.radioSubtitle,
                        5f, "ÜÇ ARAÇ MAYIN HATTINDA · [F / SOL TIK] PATLAT");
                _alertLockUntil = Time.time + 2.5f;
            }
            if (!combat && _convoyReleased && trapExitGate)
            {
                foreach (ConvoyVehicle vehicle in vehicles)
                    if (vehicle && (vehicle.HasEscaped ||
                        (!vehicle.IsDefeated && HasCrossedGate(vehicle, trapExitGate))))
                    {
                        _mission.FailSequence("Öncü araç mayın hattını geçti! Pusu zamanında hazırlanamadı.");
                        return;
                    }
            }

            _seeingTowers.Clear();
            if (_searchlights != null)
                foreach (TowerSearchlight searchlight in _searchlights)
                    if (searchlight && searchlight.TryDetect(_player, out _))
                        _seeingTowers.Add(searchlight);
            bool towerSpotted = _seeingTowers.Count > 0;

            bool hostile = _alarmed || combat;
            float sightRange = hostile ? combatSightRange : stagingSightRange;
            UpdateVisionArcs(sightRange);

            ConvoyVehicle observer = null;
            bool damagedEarly = _attackedEarly;
            bool roadBreach = !combat && !_convoyReleased && earlyExposureZone &&
                earlyExposureZone.bounds.Contains(_player.transform.position + Vector3.up);
            foreach (ConvoyVehicle vehicle in vehicles)
            {
                if (!vehicle) continue;
                if (!combat && (vehicle.IsDefeated || vehicle.CurrentHealth < vehicle.MaxHealth - 0.01f))
                    damagedEarly = true;
                if (!observer && CanSeePlayer(vehicle, sightRange))
                    observer = vehicle;
            }

            // Crossing the road is a routing mistake, not proof that the convoy
            // saw a shot. Visibility and the searchlights handle detection below.
            if (roadBreach && Time.time >= _alertLockUntil && _presentation)
                _presentation.ShowThreat(0f, "GÖZLEM TAMAMLANMADI · SİPERE DÖN", 0.3f);
            bool earlyAttack = !combat && damagedEarly;
            if (!_alarmed)
            {
                float vehicleRate = observer ? 1f / suspicionSeconds : 0f;
                float towerRate = towerSpotted ? 1f / searchlightSecondsToAlarm : 0f;
                float fillRate = Mathf.Max(vehicleRate, towerRate);
                if (fillRate > 0f)
                {
                    _detection = Mathf.Min(1f, _detection + fillRate * Time.deltaTime);
                    if (Time.time >= _nextStealthTickAt)
                    {
                        ProceduralCombatAudio.PlayStealthTick(_detection);
                        _nextStealthTickAt = Time.time + Mathf.Lerp(0.42f, 0.14f, _detection);
                    }
                }
                else
                {
                    _detection = Mathf.Max(0f, _detection - suspicionDecayPerSecond * Time.deltaTime);
                }

                if (earlyAttack)
                    RaiseAlarm(true, "early:vehicleDamaged");
                else if (_detection >= 1f)
                    RaiseAlarm(false, "meter:observer=" + (observer ? observer.name : "-") +
                        ",towers=" + _seeingTowers.Count + ",player=" + _player.transform.position.ToString("F1"));
            }
            else
            {
                _detection = 1f;
            }

            if (observer && (_alarmed || combat))
            {
                _exposure = Mathf.Min(exposedSecondsToFire, _exposure + Time.deltaTime);
                float ratio = _exposure / exposedSecondsToFire;
                if (Time.time >= _alertLockUntil && _presentation)
                    _presentation.ShowThreat(ratio,
                        ratio >= 0.7f
                            ? "KONVOY ATEŞ AÇIYOR · ÇÖMEL [C] / SİPERE GİR"
                            : "KONVOY SENİ GÖRDÜ · ÇÖMEL [C] / SİPERE GİR");
                if (_exposure >= exposedSecondsToFire && Time.time >= _nextShotAt)
                {
                    _nextShotAt = Time.time + guardShotInterval;
                    Vector3 shotOrigin = observer.transform.position + Vector3.up * 2f;
                    Vector3 shotTarget = _player.transform.position + Vector3.up * 1.0f;
                    if (AudioManager.Instance && AudioManager.Instance.RifleShotClip)
                        AudioManager.Instance.PlayAt(AudioManager.Instance.RifleShotClip,
                            shotOrigin, 1f, 0.04f);
                    StartCoroutine(SpawnConvoyTracer(shotOrigin, shotTarget));
                    _health.TakeDamage(new DamageInfo
                    {
                        Amount = guardShotDamage,
                        Type = DamageType.Bullet,
                        Source = observer.gameObject,
                        Victim = _player.gameObject,
                        HitPoint = shotTarget,
                        Direction = (shotTarget - shotOrigin).normalized
                    });
                }
            }
            else
            {
                _exposure = Mathf.Max(0f, _exposure - Time.deltaTime * 2f);
                if (!_alarmed && (observer || towerSpotted) && Time.time >= _alertLockUntil && _presentation)
                {
                    string warning = !observer && towerSpotted
                        ? "PROJEKTÖR SENİ TARADI · SİPERE GİR"
                        : "KONVOY SENİ GÖRÜYOR · SİPERE GİR";
                    _presentation.ShowThreat(_detection, warning, 0.3f);
                }
            }

            UpdateStealthHud(hostile);
            if (_searchlights != null)
            {
                foreach (TowerSearchlight tower in _searchlights)
                {
                    if (!tower) continue;
                    if (_alarmed && tower.IsFocusing)
                        tower.SetAlertLevel(1f, true);
                    else if (_seeingTowers.Contains(tower))
                        tower.SetAlertLevel(_detection, _alarmed);
                    else
                        tower.SetAlertLevel(_alarmed ? 0.45f : 0f, false);
                }
            }
        }

        private void RaiseAlarm(bool early, string reason = "")
        {
            if (_alarmed) return;
            if (AllVehiclesDefeated() || (_sequence != null && _sequence.PhaseIndex >= 6)) return;
            _alarmed = true;
            ProceduralCombatAudio.PlayAlarmStinger();
            LastAlarmReason = reason ?? string.Empty;
            _detection = 1f;
            _alertLockUntil = Time.time + 2.5f;
            // Only towers that actually see the player at the alarm moment lock onto the
            // last seen point for a short search; they never track through cover.
            if (!early && _player)
            {
                Vector3 lastSeen = _player.transform.position;
                if (_seeingTowers != null)
                    foreach (TowerSearchlight searchlight in _seeingTowers)
                        if (searchlight) searchlight.FocusOnLastSeen(lastSeen, 4f);
            }
            if (vehicles != null)
            {
                foreach (ConvoyVehicle vehicle in vehicles)
                {
                    if (!vehicle || vehicle.IsDefeated) continue;
                    vehicle.SetAlarmSpeedMultiplier(alarmSpeedMultiplier);
                    vehicle.ReleaseDeparture(0f);
                }
            }
            _convoyReleased = true;
            AlertExistingSoldiers();
            if (!reinforcementController)
                reinforcementController = GetComponent<AlarmReinforcementController>();
            if (reinforcementController && _player)
                reinforcementController.DeployReinforcements(_player.transform.position);
            AudioClip clip = early ? alarmEarlyClip : alarmSpottedClip;
            string subtitle = early
                ? "Komuta: Erken saldırı! Konvoy hızlandı. Mayınları hemen tamamla!"
                : "Komuta: Alarm! Fark edildin. Mayınları tamamla ve sipere çekil!";
            string threat = early
                ? "ALARM · KONVOY HIZLANDI · MAYINLARI TAMAMLA"
                : "ALARM · FARK EDİLDİN · SİPERE ÇEKİL";
            // If alarm triggers during Phase 0/1/2, unlock PlantMines immediately so the
            // player is never softlocked out of planting while the convoy races in.
            if (_sequence && _sequence.PhaseIndex < 3)
                _sequence.AdvanceToPlantMinesOnAlarm();
            else if (_sequence && _sequence.PhaseIndex == 4)
                _sequence.EnterNextCombatEarly(true);
            if (_presentation)
                _presentation.PlayAlert(clip, subtitle, 6f, threat);
        }

        public bool IsLeadVehicleNearMineLine(float xThreshold = -6f)
        {
            if (vehicles == null) return false;
            foreach (ConvoyVehicle vehicle in vehicles)
            {
                if (!vehicle || vehicle.IsDefeated || vehicle.HasEscaped) continue;
                if (vehicle.transform.position.x >= xThreshold) return true;
            }
            return false;
        }

        public int CountAlignedVehiclesOverSites(Transform[] sites, float radius = 6f)
        {
            if (vehicles == null || sites == null) return 0;
            int count = 0;
            foreach (Transform site in sites)
            {
                if (!site) continue;
                foreach (ConvoyVehicle vehicle in vehicles)
                {
                    if (!vehicle || vehicle.IsDefeated || vehicle.HasEscaped) continue;
                    if (MissionSequenceController.FlatDistance(vehicle.transform.position, site.position) <= radius)
                    {
                        count++;
                        break;
                    }
                }
            }
            return count;
        }

        private float _nextStealthTickAt;
        private Material _convoyTracerMat;

        private System.Collections.IEnumerator SpawnConvoyTracer(Vector3 start, Vector3 end)
        {
            if (!_convoyTracerMat)
            {
                Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (shader)
                    _convoyTracerMat = new Material(shader) { color = new Color(1f, 0.68f, 0.22f, 0.9f) };
            }
            GameObject go = new GameObject("ConvoyTracer");
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = 0.06f;
            lr.endWidth = 0.025f;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startColor = new Color(1f, 0.85f, 0.35f, 0.95f);
            lr.endColor = new Color(1f, 0.45f, 0.12f, 0.55f);
            if (_convoyTracerMat) lr.sharedMaterial = _convoyTracerMat;
            _activeTracers.Add(go);
            yield return new WaitForSeconds(0.09f);
            _activeTracers.Remove(go);
            if (go) Destroy(go);
        }

        private void AlertExistingSoldiers()
        {
            if (_soldiersAlarmed) return;
            _soldiersAlarmed = true;
            Vector3 threat = _player ? _player.transform.position : transform.position;
            foreach (DormantEnemyGroup group in FindObjectsByType<DormantEnemyGroup>(FindObjectsInactive.Include))
                if (group && group.RespondsToAlarm) group.RaiseAlarm(threat);
        }

        private void UpdateStealthHud(bool hostile)
        {
            if (!_hud) return;
            bool alerted = _alarmed || hostile;
            float meter = alerted ? 1f : _detection;
            string label;
            if (alerted)
            {
                bool escaping = false;
                if (vehicles != null)
                    foreach (ConvoyVehicle v in vehicles)
                        if (v && !v.IsDefeated && v.IsInPanicEscape) { escaping = true; break; }
                label = escaping ? "ALARM · KONVOY KAÇIYOR" : "ALARM · TAKVİYE AKTİF";
            }
            else if (_detection >= 0.25f)
            {
                label = "ŞÜPHELİ · SİPERE GİR";
            }
            else if (_player)
            {
                float pz = _player.transform.position.z;
                bool inCover = pz < 6.5f || (pz < 12f && _player.IsCrouching);
                label = inCover ? "GİZLİ · SİPERDE" : "GİZLİ · AÇIKTA";
            }
            else
            {
                label = "GİZLİ";
            }
            _hud.SetStealthState(true, meter, alerted, label);
        }

        private bool IsConvoyNearBend()
        {
            if (!bendApproachGate) return false;
            foreach (ConvoyVehicle vehicle in vehicles)
                if (vehicle && !vehicle.IsDefeated && !vehicle.HasEscaped &&
                    HasCrossedGate(vehicle, bendApproachGate))
                    return true;
            return false;
        }

        private static bool HasCrossedGate(ConvoyVehicle vehicle, Transform gate) =>
            Vector3.Dot(vehicle.transform.position - gate.position, gate.forward) >= 0f;

        private bool CanSeePlayer(ConvoyVehicle vehicle, float range)
        {
            if (!vehicle || vehicle.IsDefeated || vehicle.HasEscaped || !vehicle.gameObject.activeInHierarchy)
                return false;
            Vector3 eye = vehicle.transform.position + Vector3.up * 2.4f + vehicle.transform.forward * 1.5f;
            float height = Mathf.Max(0.8f, _player.CurrentHeight);
            Vector3 sampleCenter = _player.transform.position + Vector3.up * (height * 0.55f);
            Vector3 baseRay = sampleCenter - eye;
            float baseDist = baseRay.magnitude;
            if (baseDist > range || baseDist < 0.01f || Mathf.Abs(baseRay.y) > 4.5f) return false;
            Vector3 flatRay = Vector3.ProjectOnPlane(baseRay, Vector3.up).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(vehicle.transform.forward, Vector3.up).normalized;
            if (baseDist > closeNoticeRange &&
                Vector3.Dot(flatRay, forward) < Mathf.Cos(visionAngle * 0.5f * Mathf.Deg2Rad))
                return false;

            // Multi-height LOS check so crouching never makes the player immune on flat ground.
            float[] heights = { height * 0.25f, height * 0.55f, height * 0.85f };
            for (int i = 0; i < heights.Length; i++)
            {
                Vector3 target = _player.transform.position + Vector3.up * heights[i];
                Vector3 ray = target - eye;
                float distance = ray.magnitude;
                if (distance < 0.01f || distance > range) continue;
                RaycastHit[] hits = Physics.RaycastAll(eye, ray / distance, distance,
                    ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
                float nearest = float.PositiveInfinity;
                Collider first = null;
                foreach (RaycastHit hit in hits)
                {
                    if (!hit.collider || hit.collider.GetComponentInParent<ConvoyVehicle>() == vehicle ||
                        hit.distance >= nearest) continue;
                    nearest = hit.distance;
                    first = hit.collider;
                }
                if (first && first.GetComponentInParent<PlayerMotor>() == _player)
                    return true;
            }
            return false;
        }

        private void CreateVisionArcs()
        {
            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) return;
            _arcMaterial = new Material(shader);
            if (vehicles == null) return;
            foreach (ConvoyVehicle vehicle in vehicles)
            {
                if (!vehicle) { _arcs.Add(null); continue; }
                GameObject go = new GameObject("GuardVisionArc");
                go.transform.SetParent(vehicle.transform, false);
                LineRenderer arc = go.AddComponent<LineRenderer>();
                arc.sharedMaterial = _arcMaterial;
                arc.useWorldSpace = true;
                arc.positionCount = 15;
                arc.widthMultiplier = 0.065f;
                arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                arc.receiveShadows = false;
                _arcs.Add(arc);
            }
        }

        private void SetArcsActive(bool active)
        {
            foreach (LineRenderer arc in _arcs)
                if (arc) arc.enabled = active;
        }

        private void UpdateVisionArcs(float range)
        {
            for (int i = 0; i < _arcs.Count && i < vehicles.Length; i++)
            {
                LineRenderer arc = _arcs[i];
                ConvoyVehicle vehicle = vehicles[i];
                if (!arc || !vehicle) continue;
                arc.enabled = !vehicle.IsDefeated && !vehicle.HasEscaped;
                if (!arc.enabled) continue;
                Color color = _alarmed || _exposure > 0f
                    ? new Color(1f, 0.18f, 0.12f, 0.8f)
                    : new Color(1f, 0.7f, 0.12f, 0.6f);
                arc.startColor = color;
                arc.endColor = color;
                Vector3 origin = vehicle.transform.position + Vector3.up * 0.15f;
                arc.SetPosition(0, origin);
                for (int j = 0; j < 13; j++)
                {
                    float angle = -visionAngle * 0.5f + visionAngle * j / 12f;
                    Vector3 direction = Quaternion.Euler(0f, angle, 0f) * vehicle.transform.forward;
                    float drawDist = range;
                    Vector3 rayOrigin = origin + Vector3.up * 0.75f;
                    RaycastHit[] hits = Physics.RaycastAll(rayOrigin, direction, range, ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
                    foreach (RaycastHit hit in hits)
                    {
                        if (!hit.collider || hit.distance >= drawDist) continue;
                        if (hit.collider.GetComponentInParent<ConvoyVehicle>()) continue;
                        if (hit.collider.GetComponentInParent<PlayerMotor>()) continue;
                        if (hit.collider.GetComponentInParent<EnemySoldierAI>()) continue;
                        drawDist = hit.distance;
                    }
                    arc.SetPosition(j + 1, origin + direction * drawDist);
                }
                arc.SetPosition(14, origin);
            }
        }
    }
}
