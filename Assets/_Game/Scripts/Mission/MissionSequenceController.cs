using System;
using FpsGame.Gameplay;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    // Explicit values preserve phases already serialized in scenes.
    public enum MissionPhaseKind
    {
        ReachPoint = 0, PlantMines = 1, DefeatTargets = 2,
        HoldArea = 3, MountEmplacement = 4, Extract = 5,
        Observe = 6, ExternalStage = 7
    }

    public interface IMissionStageSource
    {
        bool IsStageComplete(int stageId);
        float StageProgress(int stageId);
    }

    [Serializable]
    public sealed class MissionPhase
    {
        public string objective;
        public MissionPhaseKind kind;
        public Transform location;
        public Transform routeVia;
        [Min(0.5f)] public float routeViaRadius = 3f;
        public Transform observationTarget;
        [Min(0.5f)] public float radius = 3f;
        [Min(0f)] public float cameraFocusSeconds = 2.2f;
        [Min(1)] public int requiredMines = 1;
        public Vector3 mineAreaHalfExtents;
        public Transform[] mineSites;
        [Min(0.5f)] public float mineSiteRadius = 4f;
        public bool snapMinesToSites;
        public bool plantSitesInOrder;
        public bool detonateAllMines;
        public bool lockUntilRadioEnds;
        [Tooltip("Observe fazında kamera odak ve telsiz brifingi bitince otomatik ilerler.")]
        public bool autoAdvanceAfterFocus;
        [Min(0.1f)] public float holdSeconds = 10f;
        public MonoBehaviour[] targets;
        public MonoBehaviour stageSource;
        public int stageId;
        public GameObject[] activateOnEnter;
        public bool releaseConvoyOnEnter;
        public AudioClip radioClip;
        [TextArea(1, 3)] public string radioSubtitle;
        [Min(1f)] public float subtitleSeconds = 5f;
    }

    /// <summary>Evaluates ordered phase conditions. Presentation and encounter reactions
    /// subscribe to PhaseEntered; terminal outcomes are arbitrated by MissionManager.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MissionManager))]
    public sealed class MissionSequenceController : MonoBehaviour
    {
        [SerializeField] private MissionPhase[] phases;
        private MissionManager _mission;
        private MinePlantingController _mines;
        private PlayerMotor _player;
        private MissionPresentationController _presentation;
        private MobileTacticalFPS.Combat.HealthComponent _playerHealth;
        private int _phaseIndex = -1;
        private float _holdElapsed;
        private bool _plantingUnlocked;
        private bool _suppressNextRadio;
        private ConvoyVehicle[] _vehicles;
        private readonly System.Collections.Generic.HashSet<int> _phasesWithAssignedTargets = new System.Collections.Generic.HashSet<int>();
        private readonly System.Collections.Generic.HashSet<int> _warnedEmptyTargetPhases = new System.Collections.Generic.HashSet<int>();

        public event Action<MissionPhase, int> PhaseEntered;
        public event Action<MissionPhase, float> PhaseProgressed;
        public bool IsRunning => _phaseIndex >= 0 && phases != null && _phaseIndex < phases.Length;
        public bool IsTargetPhase => IsRunning && phases[_phaseIndex].kind == MissionPhaseKind.DefeatTargets;
        public bool IsObserveOrBriefingActive => IsRunning && CurrentPhase != null && CurrentPhase.kind == MissionPhaseKind.Observe;
        public MissionPhase CurrentPhase => IsRunning ? phases[_phaseIndex] : null;
        public int PhaseIndex => _phaseIndex;
        public string CurrentObjective => CurrentPhase?.objective ?? string.Empty;
        public PlayerMotor Player => _player;
        public MinePlantingController Mines => _mines;
        public bool ConsumeSuppressNextRadio()
        {
            bool value = _suppressNextRadio;
            _suppressNextRadio = false;
            return value;
        }
        public MissionPhase[] Phases => phases;

        public void Configure(MissionPhase[] orderedPhases) => phases = orderedPhases;

        private void Awake()
        {
            _mission = GetComponent<MissionManager>();
            _presentation = GetComponent<MissionPresentationController>();
            _mines = FindAnyObjectByType<MinePlantingController>();
            _player = FindAnyObjectByType<PlayerMotor>();
            if (_player) _playerHealth = _player.GetComponent<MobileTacticalFPS.Combat.HealthComponent>();
            _vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Include);
            _phasesWithAssignedTargets.Clear();
            if (phases != null)
            {
                for (int i = 0; i < phases.Length; i++)
                {
                    MissionPhase phase = phases[i];
                    if (phase?.targets == null) continue;
                    foreach (MonoBehaviour b in phase.targets)
                        if (b) { _phasesWithAssignedTargets.Add(i); break; }
                }
            }
            if (_mines && phases != null)
                foreach (MissionPhase phase in phases)
                    if (phase.kind == MissionPhaseKind.PlantMines && phase.location)
                    {
                        _mines.SetPlacementArea(phase.location.position, phase.mineAreaHalfExtents);
                        _mines.SetPlacementSites(phase.mineSites, phase.mineSiteRadius,
                            phase.snapMinesToSites, phase.plantSitesInOrder, phase.detonateAllMines);
                        _mines.SetPlantingEnabled(false);
                        _mines.SetDetonationEnabled(false);
                        break;
                    }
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
                return;
            if (_player && _playerHealth && _playerHealth.IsDead)
                return;
            if (TryCatchUp()) return;
            MissionPhase phase = CurrentPhase;
            // Unlock detonation if the convoy enters the mine zone while the player is
            // still running back to cover after planting all mines.
            if (phase.kind == MissionPhaseKind.ReachPoint && _mines && _mines.PlantedMineCount > 0 &&
                !_mines.DetonationEnabled && IsNextPhaseDetonateAmbush() && IsAnyLiveVehiclePastX(-5f))
            {
                _mines.SetDetonationEnabled(true);
            }
            bool complete = EvaluatePhase(phase, out float progress);
            PhaseProgressed?.Invoke(phase, progress);
            if (complete) EnterPhase(_phaseIndex + 1);
        }

        private bool IsNextPhaseDetonateAmbush()
        {
            if (!IsRunning) return false;
            for (int i = _phaseIndex + 1; i < phases.Length; i++)
                if (phases[i].kind == MissionPhaseKind.DefeatTargets && phases[i].detonateAllMines)
                    return true;
                else if (phases[i].kind != MissionPhaseKind.ReachPoint)
                    break;
            return false;
        }

        private bool IsAnyLiveVehiclePastX(float xThreshold)
        {
            if (_vehicles == null) return false;
            foreach (ConvoyVehicle v in _vehicles)
                if (v && !v.IsDefeated && !v.HasEscaped && v.transform.position.x >= xThreshold)
                    return true;
            return false;
        }

        public bool AdvanceToPlantMinesOnAlarm()
        {
            if (!IsRunning || !_mission || _mission.State != MissionState.InProgress)
                return false;
            for (int i = _phaseIndex + 1; i < phases.Length; i++)
            {
                if (phases[i].kind == MissionPhaseKind.PlantMines)
                {
                    _suppressNextRadio = true;
                    EnterPhase(i);
                    return true;
                }
            }
            return false;
        }

        public bool EnterNextCombatEarly(bool suppressRadio = false)
        {
            if (!IsRunning || !_mission || _mission.State != MissionState.InProgress)
                return false;
            // While mines are being planted the alarm accelerates the convoy and wakes
            // the garrison, but the preparation phase itself continues normally.
            if (phases[_phaseIndex].kind == MissionPhaseKind.PlantMines)
                return false;
            for (int i = _phaseIndex + 1; i < phases.Length; i++)
            {
                // Early fire raises the alarm immediately, but it must never skip the
                // mine preparation phase. The player still has to finish the ambush.
                if (phases[i].kind == MissionPhaseKind.PlantMines)
                    return false;
                if (phases[i].kind == MissionPhaseKind.DefeatTargets && phases[i].releaseConvoyOnEnter)
                {
                    _suppressNextRadio = suppressRadio;
                    EnterPhase(i);
                    return true;
                }
            }
            return false;
        }

        private bool AreTargetsDefeated(MissionPhase phase, int phaseIndex)
        {
            if (phase == null || phase.targets == null || phase.targets.Length == 0) return false;
            bool anyValid = false;
            foreach (MonoBehaviour behaviour in phase.targets)
            {
                if (!behaviour) continue;
                anyValid = true;
                if (!(behaviour is MobileTacticalFPS.Mission.IMissionTarget target)) return false;
                if (!target.IsDefeated) return false;
            }
            if (!anyValid && !_phasesWithAssignedTargets.Contains(phaseIndex))
            {
                if (_warnedEmptyTargetPhases.Add(phaseIndex))
                    Debug.LogWarning($"[MissionSequence] Phase {phaseIndex} ('{phase.objective}') has only null target slots; refusing to skip.", this);
                return false;
            }
            return true;
        }

        private void EnterPhase(int index)
        {
            _phaseIndex = index;
            _holdElapsed = 0f;
            if (!IsRunning)
            {
                _mission.CompleteSequence();
                return;
            }
            MissionPhase phase = phases[index];
            // Skip already-cleared DefeatTargets phases without cutting in a 1-frame radio clip.
            if (phase.kind == MissionPhaseKind.DefeatTargets && AreTargetsDefeated(phase, index))
            {
                ActivatePhaseObjects(phase);
                _suppressNextRadio = false;
                EnterPhase(index + 1);
                return;
            }
            ActivatePhaseObjects(phase);
            if (phase.kind == MissionPhaseKind.PlantMines || phase.kind == MissionPhaseKind.DefeatTargets)
                _plantingUnlocked = true;
            if (_mines)
            {
                if (_plantingUnlocked) _mines.SetPlantingEnabled(true);
                _mines.SetDetonationEnabled(phase.kind == MissionPhaseKind.DefeatTargets);
            }
            PhaseEntered?.Invoke(phase, index);
            PhaseProgressed?.Invoke(phase, 0f);
        }

        private void ActivatePhaseObjects(MissionPhase phase)
        {
            if (phase == null || phase.activateOnEnter == null || phase.activateOnEnter.Length == 0) return;
            foreach (GameObject item in phase.activateOnEnter)
                if (item)
                {
                    DormantEnemyGroup waitingGroup = item.GetComponent<DormantEnemyGroup>();
                    if (waitingGroup) waitingGroup.Awaken();
                    else item.SetActive(true);
                }
            _mission.RefreshTargets();
        }

        private bool TryCatchUp()
        {
            if (!_player || CurrentPhase.kind != MissionPhaseKind.ReachPoint) return false;
            Vector3 position = _player.transform.position;
            for (int i = _phaseIndex + 1; i < phases.Length; i++)
            {
                MissionPhase next = phases[i];
                if (next.kind == MissionPhaseKind.ReachPoint && next.location &&
                    FlatDistance(position, next.location.position) <= next.radius)
                {
                    for (int skipped = _phaseIndex; skipped <= i; skipped++)
                        ActivatePhaseObjects(phases[skipped]);
                    EnterPhase(i + 1);
                    return true;
                }
                // Never skip observation, planting or a fight because the player reached
                // a later location. A wrong route remains recoverable until exposed.
                if (next.kind != MissionPhaseKind.ReachPoint) break;
            }
            return false;
        }

        private bool EvaluatePhase(MissionPhase phase, out float progress)
        {
            progress = 0f;
            switch (phase.kind)
            {
                case MissionPhaseKind.ReachPoint:
                case MissionPhaseKind.Extract:
                    if (!_player || !phase.location) return false;
                    float distance = FlatDistance(_player.transform.position, phase.location.position);
                    progress = Mathf.Clamp01(1f - distance / Mathf.Max(phase.radius * 4f, 1f));
                    return distance <= phase.radius;
                case MissionPhaseKind.Observe:
                    if (phase.autoAdvanceAfterFocus)
                    {
                        bool holdingFocus = _presentation && (_presentation.IsCameraFocusActive || _presentation.IsBriefingHeld);
                        if (holdingFocus)
                        {
                            float elapsedFocus = _presentation.ElapsedInCurrentPhase;
                            float expected = Mathf.Max(0.5f, phase.cameraFocusSeconds);
                            progress = Mathf.Clamp01(elapsedFocus / (expected + Mathf.Max(0.1f, phase.holdSeconds))) * 0.9f;
                            return false;
                        }
                        _holdElapsed += Time.deltaTime;
                        progress = Mathf.Clamp01(0.9f + 0.1f * (_holdElapsed / Mathf.Max(0.1f, phase.holdSeconds)));
                        return _holdElapsed >= Mathf.Max(0.1f, phase.holdSeconds);
                    }
                    if (!_player || !phase.location || !phase.observationTarget ||
                        !_presentation || !_presentation.ActiveCamera) return false;
                    Vector3 pp = _player.transform.position;
                    bool inCoveredWalk = pp.x >= -48f && pp.x <= -18f && pp.z >= 2f && pp.z <= 12f;
                    bool inPosition = FlatDistance(pp, phase.location.position) <= phase.radius + 3.5f || inCoveredWalk;
                    Vector3 observationPoint = phase.observationTarget.position;
                    Vector3 sight = observationPoint - _presentation.ActiveCamera.transform.position;
                    bool watching = sight.sqrMagnitude > 0.01f &&
                        Vector3.Angle(_presentation.ActiveCamera.transform.forward, sight) <= 48f &&
                        HasClearObservationSight(_presentation.ActiveCamera.transform.position,
                            observationPoint, phase.observationTarget);
                    if (!_presentation.IsCameraFocusActive && inPosition && watching)
                        _holdElapsed += Time.deltaTime;
                    else if (!inPosition || !watching)
                        _holdElapsed = Mathf.Max(0f, _holdElapsed - Time.deltaTime * 0.45f);
                    progress = Mathf.Clamp01(_holdElapsed / Mathf.Max(0.1f, phase.holdSeconds));
                    return _holdElapsed >= phase.holdSeconds;
                case MissionPhaseKind.PlantMines:
                    if (!_mines || !phase.location) return false;
                    int planted = phase.mineSites != null && phase.mineSites.Length > 0
                        ? _mines.CountFilledSites(phase.mineSites, phase.mineSiteRadius)
                        : _mines.CountPlantedMinesInArea(phase.location.position, phase.mineAreaHalfExtents);
                    int required = phase.mineSites != null && phase.mineSites.Length > 0
                        ? phase.mineSites.Length : phase.requiredMines;
                    progress = Mathf.Clamp01((float)planted / Mathf.Max(1, required));
                    if (planted < required && _mines.RemainingMines == 0)
                        _mission.FailSequence("Gerekli mayın noktaları doldurulamadı.");
                    return planted >= required;
                case MissionPhaseKind.DefeatTargets:
                    if (phase.targets == null || phase.targets.Length == 0) return false;
                    int defeated = 0;
                    bool anyLiveOrAssigned = false;
                    foreach (MonoBehaviour behaviour in phase.targets)
                    {
                        if (!behaviour) { defeated++; continue; }
                        anyLiveOrAssigned = true;
                        if (!(behaviour is IMissionTarget target)) return false;
                        if (target.IsDefeated) defeated++;
                        else if (target.HasEscaped)
                            _mission.FailSequence(target.TargetDisplayName + " kaçış noktasına ulaştı!");
                    }
                    if (!anyLiveOrAssigned && !_phasesWithAssignedTargets.Contains(_phaseIndex))
                    {
                        if (_warnedEmptyTargetPhases.Add(_phaseIndex))
                            Debug.LogWarning($"[MissionSequence] Phase {_phaseIndex} ('{phase.objective}') has only null target slots; refusing to auto-complete.", this);
                        return false;
                    }
                    progress = (float)defeated / phase.targets.Length;
                    return defeated == phase.targets.Length;
                case MissionPhaseKind.HoldArea:
                    if (!_player || !phase.location) return false;
                    if (FlatDistance(_player.transform.position, phase.location.position) <= phase.radius)
                        _holdElapsed += Time.deltaTime;
                    progress = Mathf.Clamp01(_holdElapsed / Mathf.Max(0.1f, phase.holdSeconds));
                    return _holdElapsed >= phase.holdSeconds;
                case MissionPhaseKind.MountEmplacement:
                    progress = EmplacementWeapon.ActiveMounted ? 1f : 0f;
                    return EmplacementWeapon.ActiveMounted;
                case MissionPhaseKind.ExternalStage:
                    if (!(phase.stageSource is IMissionStageSource stage)) return false;
                    progress = Mathf.Clamp01(stage.StageProgress(phase.stageId));
                    return stage.IsStageComplete(phase.stageId);
                default:
                    return false;
            }
        }

        public static float FlatDistance(Vector3 a, Vector3 b) =>
            Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        private bool HasClearObservationSight(Vector3 eye, Vector3 targetPoint, Transform target)
        {
            Vector3 direction = targetPoint - eye;
            float distance = direction.magnitude;
            if (distance < 0.01f) return false;
            RaycastHit[] hits = Physics.RaycastAll(eye, direction / distance, distance,
                ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider first = null;
            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.distance >= nearest ||
                    (_player && hit.collider.transform.IsChildOf(_player.transform))) continue;
                nearest = hit.distance;
                first = hit.collider;
            }
            // Observation targets may sit on a child pivot (for example a tower
            // searchlight on its tower), so hitting the target's own structure counts
            // as clear sight while any other wall or prop still blocks it.
            return !first || first.transform.IsChildOf(target) || target.IsChildOf(first.transform);
        }
    }
}
