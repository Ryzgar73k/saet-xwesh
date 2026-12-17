using System;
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
        ReachPoint,
        PlantMines,
        DefeatTargets,
        HoldArea,
        MountEmplacement,
        Extract
    }

    [Serializable]
    public sealed class MissionPhase
    {
        public string objective;
        public MissionPhaseKind kind;
        public Transform location;
        [Min(0.5f)] public float radius = 3f;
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

        private MissionManager _mission;
        private MissionHudController _hud;
        private MinePlantingController _mines;
        private PlayerMotor _player;
        private int _phaseIndex = -1;
        private float _holdElapsed;
        private float _subtitleUntil;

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
            if (!radioSource) radioSource = GetComponent<AudioSource>();
            if (_mines) _mines.SetDetonationEnabled(false);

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
                if (waypointVisual && waypointVisual.gameObject.activeSelf)
                    waypointVisual.gameObject.SetActive(false);
                if (radioSubtitleText && radioSubtitleText.gameObject.activeSelf)
                    radioSubtitleText.gameObject.SetActive(false);
                return;
            }

            MissionPhase phase = phases[_phaseIndex];
            if (radioSubtitleText && radioSubtitleText.gameObject.activeSelf && Time.time >= _subtitleUntil)
                radioSubtitleText.gameObject.SetActive(false);

            UpdateWaypoint(phase);
            bool complete = EvaluatePhase(phase, out float progress);
            if (_hud) _hud.SetObjectivePhase(phase.objective, progress);
            if (complete) EnterPhase(_phaseIndex + 1);
        }

        private void EnterPhase(int index)
        {
            _phaseIndex = index;
            _holdElapsed = 0f;
            if (!IsRunning)
            {
                if (waypointVisual) waypointVisual.gameObject.SetActive(false);
                if (radioSubtitleText) radioSubtitleText.gameObject.SetActive(false);
                _mission.CompleteSequence();
                return;
            }

            MissionPhase phase = phases[index];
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
