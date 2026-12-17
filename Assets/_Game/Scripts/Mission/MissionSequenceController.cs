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
        [Header("Convoy Guard Response")]
        [SerializeField, Min(1f)] private float stagingSpotRange = 8f;
        [SerializeField, Min(1f)] private float combatSpotRange = 14f;
        [SerializeField, Min(0.1f)] private float guardAimSeconds = 0.9f;
        [SerializeField, Min(0f)] private float breachedDepartureDelay = 0.5f;

        private MissionManager _mission;
        private MissionHudController _hud;
        private MinePlantingController _mines;
        private PlayerMotor _player;
        private int _phaseIndex = -1;
        private float _holdElapsed;
        private float _subtitleUntil;
        private float _phaseEnteredAt;
        private float _nextGuidanceAt;
        private bool _showingGuidance;
        private bool _convoyAlerted;
        private float _guardFireAt;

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

            if (_mines && phases != null)
                foreach (MissionPhase phase in phases)
                    if (phase.kind == MissionPhaseKind.PlantMines && phase.location)
                    {
                        _mines.SetPlacementArea(phase.location.position, phase.mineAreaHalfExtents);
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
                if (waypointVisual && waypointVisual.gameObject.activeSelf)
                    waypointVisual.gameObject.SetActive(false);
                if (radioSubtitleText && radioSubtitleText.gameObject.activeSelf)
                    radioSubtitleText.gameObject.SetActive(false);
                return;
            }

            MissionPhase phase = phases[_phaseIndex];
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
                    if (next.location && (InsideArea(position, next.location.position, next.mineAreaHalfExtents) ||
                        (_mines && _mines.CountPlantedMinesInArea(next.location.position,
                            next.mineAreaHalfExtents) > 0)))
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
                if (!GuardCanSeePlayer(vehicle, stagingSpotRange))
                    continue;

                // Reaching the guarded convoy exposes the ambush. It immediately
                // becomes a live fight; standing in sight lets the guards shoot.
                _convoyAlerted = true;
                _guardFireAt = Time.time + guardAimSeconds;
                EnterPhase(combatIndex);
                foreach (ConvoyVehicle departing in heldConvoy)
                    if (departing && !departing.IsDefeated)
                        departing.ReleaseDeparture(breachedDepartureDelay);
                if (radioSubtitleText)
                {
                    radioSubtitleText.text = "Komuta: Konvoy seni gördü! Ateş altındasın, sipere kaç!";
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
