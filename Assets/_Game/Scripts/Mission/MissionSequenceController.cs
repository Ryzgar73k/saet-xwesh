using System;
using MobileTacticalFPS.Combat;
using FpsGame.Gameplay;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using MobileTacticalFPS.Weapons;
using TMPro;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    public enum MissionPhaseKind
    {
        ReachPoint = 0,
        PlantMines = 1,
        DefeatTargets = 2,
        HoldArea = 3,
        MountEmplacement = 4,
        Extract = 5,
        Observe = 6
    }

    [Serializable]
    public sealed class MissionPhase
    {
        public string objective;
        public MissionPhaseKind kind;
        public Transform location;
        public Transform observationTarget;
        [Min(0.5f)] public float radius = 3f;
        [Min(0f)] public float cameraFocusSeconds = 2.2f;
        [Min(1)] public int requiredMines = 1;
        public Vector3 mineAreaHalfExtents;
        [Min(0.1f)] public float holdSeconds = 10f;
        public MonoBehaviour[] targets;
        public GameObject[] activateOnEnter;
        public bool releaseConvoyOnEnter;
        public AudioClip radioClip;
        [TextArea(1, 3)] public string radioSubtitle;
        [Min(1f)] public float subtitleSeconds = 5f;
    }

    /// <summary>
    /// Scene-owned, ordered mission beats. Only a phase's conditions can advance it;
    /// MissionManager retains health, failure and result-screen ownership.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MissionManager))]
    public sealed class MissionSequenceController : MonoBehaviour
    {
        [SerializeField] private MissionPhase[] phases;
        [SerializeField] private ConvoyVehicle[] heldConvoy;
        [SerializeField] private Transform waypointVisual;
        [SerializeField] private TMP_Text radioSubtitleText;
        [SerializeField] private AudioSource radioSource;
        [Header("Convoy Guard Response")]
        [SerializeField, Min(1f)] private float stagingSpotRange = 8f;
        [SerializeField, Min(1f)] private float combatSpotRange = 14f;
        [SerializeField, Min(0.1f)] private float guardAimSeconds = 0.9f;
        [SerializeField, Min(0f)] private float breachedDepartureDelay = 0.5f;

        private MissionManager _mission;
        private MissionHudController _hud;
        private MinePlantingController _mines;
        private PlayerMotor _player;
        private CameraModeController _camera;
        private WeaponController _weapons;
        private int _phaseIndex = -1;
        private float _holdElapsed;
        private float _subtitleUntil;
        private float _phaseEnteredAt;
        private float _nextGuidanceAt;
        private bool _showingGuidance;
        private bool _convoyAlerted;
        private float _guardFireAt;
        private bool _observationControlHeld;
        private bool _movementWasLocked;
        private bool _weaponsWereLocked;
        private bool _plantingUnlocked;

        public bool IsRunning => _phaseIndex >= 0 && phases != null && _phaseIndex < phases.Length;
        public bool IsTargetPhase => IsRunning && phases[_phaseIndex].kind == MissionPhaseKind.DefeatTargets;
        public string CurrentObjective => IsRunning ? phases[_phaseIndex].objective : string.Empty;

        public void Configure(MissionPhase[] orderedPhases, ConvoyVehicle[] convoy,
            Transform marker, TMP_Text subtitle, AudioSource source)
        {
            phases = orderedPhases;
            heldConvoy = convoy;
            waypointVisual = marker;
            radioSubtitleText = subtitle;
            radioSource = source;
        }

        private void Awake()
        {
            _mission = GetComponent<MissionManager>();
            _hud = FindAnyObjectByType<MissionHudController>();
            _mines = FindAnyObjectByType<MinePlantingController>();
            _player = FindAnyObjectByType<PlayerMotor>();
            if (_player)
            {
                _camera = _player.GetComponent<CameraModeController>();
                _weapons = _player.GetComponent<WeaponController>();
            }
            if (!radioSource) radioSource = GetComponent<AudioSource>();
            if (_mines) _mines.SetDetonationEnabled(false);

            if (_mines && phases != null)
                foreach (MissionPhase phase in phases)
                    if (phase.kind == MissionPhaseKind.PlantMines && phase.location)
                    {
                        _mines.SetPlacementArea(phase.location.position, phase.mineAreaHalfExtents);
                        _mines.SetPlantingEnabled(false);
                        break;
                    }

            if (heldConvoy != null)
                foreach (ConvoyVehicle vehicle in heldConvoy)
                    if (vehicle) vehicle.HoldDeparture();

            if (waypointVisual) waypointVisual.gameObject.SetActive(false);
            if (radioSubtitleText) radioSubtitleText.gameObject.SetActive(false);
        }

        private void Start()
        {
            if (phases == null || phases.Length == 0)
            {
                Debug.LogError("[MissionSequence] No phases configured.", this);
                return;
            }
            EnterPhase(0);
        }

        private void Update()
        {
            if (!IsRunning || !_mission || _mission.State != MissionState.InProgress)
            {
                ReleaseObservationControl(false);
                if (waypointVisual && waypointVisual.gameObject.activeSelf)
                    waypointVisual.gameObject.SetActive(false);
                if (radioSubtitleText && radioSubtitleText.gameObject.activeSelf)
                    radioSubtitleText.gameObject.SetActive(false);
                return;
            }

            MissionPhase phase = phases[_phaseIndex];
            if (_observationControlHeld && (!_camera || !_camera.IsMissionFocusActive))
                ReleaseObservationControl(true);
            if (UpdateConvoyGuardFire()) return;
            if (TryTriggerConvoyBreach()) return;
            if (TryCatchUp()) return;
            if (radioSubtitleText && !_showingGuidance && radioSubtitleText.gameObject.activeSelf && Time.time >= _subtitleUntil)
                radioSubtitleText.gameObject.SetActive(false);

            UpdateWaypoint(phase);
            bool complete = EvaluatePhase(phase, out float progress);
            if (_hud) _hud.SetObjectivePhase(phase.objective, progress);
            UpdateGuidance(phase);
            if (complete) EnterPhase(_phaseIndex + 1);
        }

        private void EnterPhase(int index)
        {
            ReleaseObservationControl(_mission && _mission.State == MissionState.InProgress);
            _phaseIndex = index;
            _holdElapsed = 0f;
            _phaseEnteredAt = Time.time;
            _nextGuidanceAt = Time.time;
            _showingGuidance = false;
            if (!IsRunning)
            {
                if (waypointVisual) waypointVisual.gameObject.SetActive(false);
                if (radioSubtitleText) radioSubtitleText.gameObject.SetActive(false);
                _mission.CompleteSequence();
                return;
            }

            MissionPhase phase = phases[index];
            if (phase.kind == MissionPhaseKind.PlantMines || phase.kind == MissionPhaseKind.DefeatTargets)
                _plantingUnlocked = true;
            if (_mines && !_mines.PlantingEnabled && _plantingUnlocked)
                _mines.SetPlantingEnabled(true);
            if (phase.kind == MissionPhaseKind.Observe && phase.observationTarget && _camera)
            {
                _movementWasLocked = _player && _player.IsMovementLocked;
                _weaponsWereLocked = _weapons && _weapons.IsExternallyLocked;
                if (_player) _player.SetMovementLocked(true);
                if (_weapons) _weapons.SetExternalLock(true);
                _observationControlHeld = true;
                _camera.SetMissionFocus(phase.observationTarget, phase.cameraFocusSeconds);
                if (!_camera.IsMissionFocusActive) ReleaseObservationControl(true);
            }
            if (phase.activateOnEnter != null)
            {
                foreach (GameObject item in phase.activateOnEnter)
                    if (item) item.SetActive(true);
                _mission.RefreshTargets();
            }
            if (phase.releaseConvoyOnEnter && heldConvoy != null)
                foreach (ConvoyVehicle vehicle in heldConvoy)
                    if (vehicle) vehicle.ReleaseDeparture(2f);
            if (_mines) _mines.SetDetonationEnabled(phase.kind == MissionPhaseKind.DefeatTargets);

            if (radioSource)
            {
                radioSource.Stop();
                radioSource.clip = phase.radioClip;
                if (phase.radioClip) radioSource.Play();
            }
            if (radioSubtitleText)
            {
                radioSubtitleText.text = phase.radioSubtitle ?? string.Empty;
                _subtitleUntil = Time.time + Mathf.Max(phase.subtitleSeconds,
                    phase.radioClip ? phase.radioClip.length : 0f);
                radioSubtitleText.gameObject.SetActive(!string.IsNullOrWhiteSpace(phase.radioSubtitle));
            }
            UpdateWaypoint(phase);
            if (_hud) _hud.SetObjectivePhase(phase.objective, 0f);
        }

        private void ReleaseObservationControl(bool restoreInput)
        {
            if (!_observationControlHeld) return;
            _observationControlHeld = false;
            if (_camera) _camera.ClearMissionFocus();
            if (restoreInput)
            {
                if (_player) _player.SetMovementLocked(_movementWasLocked);
                if (_weapons) _weapons.SetExternalLock(_weaponsWereLocked);
            }
        }

        private void OnDisable()
        {
            ReleaseObservationControl(_mission && _mission.State == MissionState.InProgress);
        }

        private bool TryCatchUp()
        {
            if (!_player || !IsRunning || phases[_phaseIndex].kind != MissionPhaseKind.ReachPoint)
                return false;

            Vector3 position = _player.transform.position;
            for (int i = _phaseIndex + 1; i < phases.Length; i++)
            {
                MissionPhase next = phases[i];
                if ((next.kind == MissionPhaseKind.ReachPoint || next.kind == MissionPhaseKind.Extract) &&
                    next.location && FlatDistance(position, next.location.position) <= next.radius)
                {
                    EnterPhase(i + 1);
                    return true;
                }

                if (next.kind == MissionPhaseKind.PlantMines)
                {
                    if (next.location && InsideArea(position, next.location.position,
                        next.mineAreaHalfExtents))
                    {
                        EnterPhase(i);
                        return true;
                    }
                    break; // Planting is mandatory even if a later marker was visited.
                }

                if (next.kind != MissionPhaseKind.ReachPoint && next.kind != MissionPhaseKind.Extract)
                    break;
            }
            return false;
        }

        private bool TryTriggerConvoyBreach()
        {
            if (_convoyAlerted || !_player || heldConvoy == null ||
                phases[_phaseIndex].kind == MissionPhaseKind.DefeatTargets)
                return false;

            int combatIndex = -1;
            for (int i = _phaseIndex + 1; i < phases.Length; i++)
                if (phases[i].kind == MissionPhaseKind.DefeatTargets && phases[i].releaseConvoyOnEnter)
                {
                    combatIndex = i;
                    break;
                }
            if (combatIndex < 0) return false;

            foreach (ConvoyVehicle vehicle in heldConvoy)
            {
                if (!vehicle) continue;
                bool attacked = vehicle.IsDefeated || vehicle.CurrentHealth < vehicle.MaxHealth - 0.01f;
                bool spotted = GuardCanSeePlayer(vehicle, stagingSpotRange);
                if (!attacked && !spotted)
                    continue;

                // Being spotted or attacking early starts the live fight. Only a
                // confirmed line of sight starts the guards' firing timer.
                if (spotted)
                {
                    _convoyAlerted = true;
                    _guardFireAt = Time.time + guardAimSeconds;
                }
                EnterPhase(combatIndex);
                foreach (ConvoyVehicle departing in heldConvoy)
                    if (departing && !departing.IsDefeated)
                        departing.ReleaseDeparture(breachedDepartureDelay);
                if (radioSubtitleText)
                {
                    radioSubtitleText.text = spotted
                        ? "Komuta: Konvoy seni gördü! Ateş altındasın, sipere kaç!"
                        : "Komuta: Erken ateş açtın! Konvoy harekete geçiyor!";
                    radioSubtitleText.gameObject.SetActive(true);
                    _subtitleUntil = Time.time + 5f;
                }
                return true;
            }
            return false;
        }

        private bool UpdateConvoyGuardFire()
        {
            if (!_player || heldConvoy == null || (!_convoyAlerted && !IsTargetPhase))
                return false;
            HealthComponent health = _player.GetComponent<HealthComponent>();
            if (!health || health.IsDead) return false;

            ConvoyVehicle shooter = null;
            foreach (ConvoyVehicle vehicle in heldConvoy)
                if (GuardCanSeePlayer(vehicle, combatSpotRange))
                {
                    shooter = vehicle;
                    break;
                }

            if (!shooter)
            {
                if (_convoyAlerted) _guardFireAt = Time.time + guardAimSeconds; // Cover breaks aim.
                return false;
            }
            if (!_convoyAlerted)
            {
                _convoyAlerted = true;
                _guardFireAt = Time.time + guardAimSeconds;
            }
            if (Time.time < _guardFireAt) return false;

            health.TakeDamage(new DamageInfo
            {
                Amount = health.MaxHealth,
                Type = DamageType.Bullet,
                Source = shooter.gameObject,
                Victim = _player.gameObject,
                HitPoint = _player.transform.position + Vector3.up,
                Direction = (_player.transform.position - shooter.transform.position).normalized
            });
            return true;
        }

        private bool GuardCanSeePlayer(ConvoyVehicle vehicle, float range)
        {
            if (!vehicle || vehicle.IsDefeated || vehicle.HasEscaped || !vehicle.gameObject.activeInHierarchy)
                return false;

            Vector3 eye = vehicle.transform.position + Vector3.up * 2.4f + vehicle.transform.forward * 1.5f;
            Vector3 target = _player.transform.position + Vector3.up * 1.2f;
            Vector3 ray = target - eye;
            if (ray.sqrMagnitude > range * range || Mathf.Abs(ray.y) > 4f) return false;

            RaycastHit[] hits = Physics.RaycastAll(eye, ray.normalized, ray.magnitude,
                ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider first = null;
            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.GetComponentInParent<ConvoyVehicle>() == vehicle ||
                    hit.distance >= nearest)
                    continue;
                nearest = hit.distance;
                first = hit.collider;
            }
            return first && first.GetComponentInParent<PlayerMotor>() == _player;
        }

        private static bool InsideArea(Vector3 point, Vector3 center, Vector3 halfExtents)
        {
            return Mathf.Abs(point.x - center.x) <= halfExtents.x &&
                   Mathf.Abs(point.z - center.z) <= halfExtents.z;
        }

        private void UpdateGuidance(MissionPhase phase)
        {
            if (!radioSubtitleText || Time.time < _subtitleUntil ||
                Time.time < _phaseEnteredAt + 8f || Time.time < _nextGuidanceAt)
                return;
            _nextGuidanceAt = Time.time + 0.5f;

            string hint = string.Empty;
            if ((phase.kind == MissionPhaseKind.ReachPoint || phase.kind == MissionPhaseKind.Extract) &&
                phase.location && _player)
            {
                float distance = FlatDistance(_player.transform.position, phase.location.position);
                hint = $"İŞARET {distance:0} m {DirectionHint(phase.location.position)}";
            }
            else if (phase.kind == MissionPhaseKind.Observe && _player && phase.location)
            {
                hint = FlatDistance(_player.transform.position, phase.location.position) > phase.radius + 1f
                    ? "GÖZLEM NOKTASINA GERİ DÖN"
                    : _observationControlHeld
                        ? "KONVOYUN YOLUNU İNCELE"
                        : "KONVOYA BAKIŞINI TUT VE GÜZERGÂHI GÖZLE";
            }
            else if (phase.kind == MissionPhaseKind.PlantMines && _mines && phase.location)
            {
                int planted = _mines.CountPlantedMinesInArea(phase.location.position,
                    phase.mineAreaHalfExtents);
                if (_mines.RemainingMines == 0 && planted < phase.requiredMines)
                {
                    _mission.FailSequence("Yolda yeterli mayın yok; görev yeniden başlatılmalı.");
                    return;
                }
                if (_player && !InsideArea(_player.transform.position,
                    phase.location.position, phase.mineAreaHalfExtents))
                    hint = $"İŞARETLİ PUSU BÖLGESİNE İLERLE · {FlatDistance(_player.transform.position, phase.location.position):0} m";
                else if (!_mines.IsMineEquipped)
                    hint = "MAYINI SEÇ VE YOLUN ÜZERİNE İLERLE";
                else if (_mines.CanPlantNow)
                    hint = $"YOLA {phase.requiredMines - planted} MAYIN DAHA KUR";
                else
                    hint = "KIRMIZI ÖNİZLEMEDE MAYIN KURULMAZ; YOLDA DÜZ ZEMİNE BAK";
            }
            else if (phase.kind == MissionPhaseKind.DefeatTargets && _mines && _mines.PlantedMineCount > 0)
                hint = "KONVOY YAKLAŞINCA KURULU MAYINLARI PATLAT";

            if (!string.IsNullOrEmpty(hint))
            {
                _showingGuidance = true;
                radioSubtitleText.text = hint;
                radioSubtitleText.gameObject.SetActive(true);
            }
        }

        private string DirectionHint(Vector3 destination)
        {
            Camera camera = Camera.main;
            if (!camera && _player) camera = _player.GetComponentInChildren<Camera>();
            if (!camera) return "UZAKTA";

            Vector3 toTarget = Vector3.ProjectOnPlane(destination - camera.transform.position, Vector3.up);
            Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            if (toTarget.sqrMagnitude < 0.01f || forward.sqrMagnitude < 0.01f) return "ÖNÜNDE";
            toTarget.Normalize();
            forward.Normalize();
            float ahead = Vector3.Dot(forward, toTarget);
            if (ahead < -0.5f) return "ARKANDA";
            float side = Vector3.Dot(camera.transform.right, toTarget);
            if (side > 0.3f) return "SAĞINDA";
            if (side < -0.3f) return "SOLUNDA";
            return "ÖNÜNDE";
        }

        private void UpdateWaypoint(MissionPhase phase)
        {
            if (!waypointVisual) return;
            bool show = phase.location && (phase.kind == MissionPhaseKind.ReachPoint ||
                phase.kind == MissionPhaseKind.PlantMines || phase.kind == MissionPhaseKind.HoldArea ||
                phase.kind == MissionPhaseKind.Extract);
            waypointVisual.gameObject.SetActive(show);
            if (show) waypointVisual.position = phase.location.position + Vector3.up * 2.2f;
        }

        private bool EvaluatePhase(MissionPhase phase, out float progress)
        {
            progress = 0f;
            switch (phase.kind)
            {
                case MissionPhaseKind.ReachPoint:
                case MissionPhaseKind.Extract:
                {
                    if (!_player || !phase.location) return false;
                    float distance = FlatDistance(_player.transform.position, phase.location.position);
                    progress = Mathf.Clamp01(1f - distance / Mathf.Max(phase.radius * 4f, 1f));
                    return distance <= phase.radius;
                }
                case MissionPhaseKind.Observe:
                {
                    if (!_player || !phase.location || !phase.observationTarget ||
                        !_camera || !_camera.ActiveCamera)
                        return false;
                    bool inPosition = FlatDistance(_player.transform.position,
                        phase.location.position) <= phase.radius + 1f;
                    Vector3 toward = phase.observationTarget.position - _camera.ActiveCamera.transform.position;
                    bool watching = toward.sqrMagnitude > 0.01f &&
                        Vector3.Angle(_camera.ActiveCamera.transform.forward, toward) <= 23f;
                    if (!_observationControlHeld && inPosition && watching)
                        _holdElapsed += Time.deltaTime;
                    else if (!inPosition || !watching)
                        _holdElapsed = Mathf.Max(0f, _holdElapsed - Time.deltaTime * 2f);
                    progress = Mathf.Clamp01(_holdElapsed / Mathf.Max(0.1f, phase.holdSeconds));
                    return _holdElapsed >= phase.holdSeconds;
                }
                case MissionPhaseKind.PlantMines:
                {
                    if (!_mines || !phase.location) return false;
                    int planted = _mines.CountPlantedMinesInArea(phase.location.position,
                        phase.mineAreaHalfExtents);
                    progress = Mathf.Clamp01((float)planted / Mathf.Max(1, phase.requiredMines));
                    return planted >= phase.requiredMines;
                }
                case MissionPhaseKind.DefeatTargets:
                {
                    if (phase.targets == null || phase.targets.Length == 0) return false;
                    int defeated = 0;
                    foreach (MonoBehaviour behaviour in phase.targets)
                    {
                        if (!(behaviour is IMissionTarget target)) return false;
                        if (target.HasEscaped)
                        {
                            _mission.FailSequence(target.TargetDisplayName + " kaçış noktasına ulaştı!");
                            return false;
                        }
                        if (target.IsDefeated) defeated++;
                    }
                    progress = (float)defeated / phase.targets.Length;
                    return defeated == phase.targets.Length;
                }
                case MissionPhaseKind.HoldArea:
                {
                    if (!_player || !phase.location) return false;
                    bool inside = FlatDistance(_player.transform.position, phase.location.position) <= phase.radius;
                    if (inside) _holdElapsed += Time.deltaTime;
                    progress = Mathf.Clamp01(_holdElapsed / Mathf.Max(0.1f, phase.holdSeconds));
                    return _holdElapsed >= phase.holdSeconds;
                }
                case MissionPhaseKind.MountEmplacement:
                    progress = EmplacementWeapon.ActiveMounted ? 1f : 0f;
                    return EmplacementWeapon.ActiveMounted;
                default:
                    return false;
            }
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }
    }
}
