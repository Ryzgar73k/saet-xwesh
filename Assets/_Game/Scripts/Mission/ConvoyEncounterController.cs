using System.Collections.Generic;
using FpsGame.Gameplay;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Player;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    /// <summary>Convoy departure, early breach and visible guard awareness.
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
        [SerializeField, Min(1f)] private float guardShotDamage = 28f;
        [SerializeField, Min(0.1f)] private float guardShotInterval = 0.7f;
        [SerializeField, Min(0f)] private float breachedDepartureDelay = 0.5f;
        [SerializeField] private bool showVisionArcs = true;

        private MissionSequenceController _sequence;
        private MissionPresentationController _presentation;
        private MissionManager _mission;
        private PlayerMotor _player;
        private HealthComponent _health;
        private readonly List<LineRenderer> _arcs = new List<LineRenderer>();
        private Material _arcMaterial;
        private float _exposure;
        private float _nextShotAt;
        private bool _attackedEarly;
        private float _preparationStartedAt = -1f;
        private bool _approachWarned;
        private bool _convoyReleased;
        private float _compromisedAt = -1f;

        public void ConfigureSight(float stagingRange, float battleRange)
        {
            stagingSightRange = Mathf.Max(1f, stagingRange);
            combatSightRange = Mathf.Max(stagingSightRange, battleRange);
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

        private void Awake()
        {
            _sequence = GetComponent<MissionSequenceController>();
            _presentation = GetComponent<MissionPresentationController>();
            _mission = GetComponent<MissionManager>();
            _player = FindAnyObjectByType<PlayerMotor>();
            if (_player) _health = _player.GetComponent<HealthComponent>();
            _sequence.PhaseEntered += OnPhaseEntered;
            if (vehicles != null)
                foreach (ConvoyVehicle vehicle in vehicles)
                    if (vehicle)
                    {
                        vehicle.HoldDeparture();
                        vehicle.OnAttacked += OnVehicleAttacked;
                    }
            if (showVisionArcs) CreateVisionArcs();
        }

        private void OnDestroy()
        {
            if (_sequence) _sequence.PhaseEntered -= OnPhaseEntered;
            if (vehicles != null)
                foreach (ConvoyVehicle vehicle in vehicles)
                    if (vehicle) vehicle.OnAttacked -= OnVehicleAttacked;
            if (_arcMaterial) Destroy(_arcMaterial);
        }

        private void OnVehicleAttacked(ConvoyVehicle vehicle, DamageInfo info)
        {
            if (_sequence && !_sequence.IsTargetPhase) _attackedEarly = true;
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
            if (!phase.releaseConvoyOnEnter || vehicles == null || _compromisedAt >= 0f) return;
            if (_convoyReleased) return;
            foreach (ConvoyVehicle vehicle in vehicles)
                if (vehicle && !vehicle.IsDefeated) vehicle.ReleaseDeparture(2f);
            _convoyReleased = true;
        }

        private void Update()
        {
            if (!_mission || _mission.State != MissionState.InProgress || !_sequence.IsRunning)
            {
                SetArcsActive(false);
                return;
            }
            if (!_player || !_health || _health.IsDead || vehicles == null) return;
            if (_compromisedAt >= 0f && Time.time - _compromisedAt >= 5f)
            {
                _mission.FailSequence("Pusu açığa çıktı: konvoy mayın hattına girmedi.");
                return;
            }
            if (_convoyReleased && !_approachWarned && _preparationStartedAt >= 0f &&
                !_sequence.IsTargetPhase && IsConvoyNearBend())
            {
                _approachWarned = true;
                _presentation?.Announce("Komuta: Konvoy viraja yaklaştı. Mayınları tamamla ve güney sipere çekil!", 5f);
                _presentation?.ShowThreat(0.35f, "KONVOY VİRAJDA · SİPERE ÇEKİL", 5f);
            }
            bool combat = _sequence.IsTargetPhase;
            if (!combat && _convoyReleased && _compromisedAt < 0f && trapExitGate)
            {
                foreach (ConvoyVehicle vehicle in vehicles)
                    if (vehicle && (vehicle.HasEscaped ||
                        (!vehicle.IsDefeated && HasCrossedGate(vehicle, trapExitGate))))
                    {
                        _mission.FailSequence("Mayınlar zamanında hazır değildi; öncü araç pusu hattını geçti.");
                        return;
                    }
            }
            UpdateVisionArcs(combat ? combatSightRange : stagingSightRange);

            ConvoyVehicle observer = null;
            bool damagedEarly = _attackedEarly;
            bool roadBreach = !combat && !_convoyReleased && earlyExposureZone &&
                earlyExposureZone.bounds.Contains(_player.transform.position + Vector3.up);
            foreach (ConvoyVehicle vehicle in vehicles)
            {
                if (!vehicle) continue;
                if (!combat && (vehicle.IsDefeated || vehicle.CurrentHealth < vehicle.MaxHealth - 0.01f))
                    damagedEarly = true;
                if (!observer && CanSeePlayer(vehicle, combat ? combatSightRange : stagingSightRange))
                    observer = vehicle;
            }
            if (!combat && observer && _convoyReleased && _compromisedAt < 0f)
            {
                _compromisedAt = Time.time;
                foreach (ConvoyVehicle vehicle in vehicles)
                    if (vehicle && !vehicle.IsDefeated) vehicle.HoldDeparture();
                _presentation?.Announce("Komuta: Fark edildin! Konvoy pusu hattına girmiyor; siper al!", 5f);
                _presentation?.ShowThreat(1f, "PUSU AÇIĞA ÇIKTI · SİPERE GİR", 5f);
            }
            if (!combat && _compromisedAt < 0f &&
                (damagedEarly || roadBreach || (observer && !_convoyReleased)))
            {
                if (_sequence.EnterNextCombatEarly())
                {
                    foreach (ConvoyVehicle vehicle in vehicles)
                        if (vehicle && !vehicle.IsDefeated)
                            vehicle.ReleaseDeparture(breachedDepartureDelay);
                    _presentation?.Announce(observer
                        ? "Komuta: Konvoy seni gördü! Sipere kaç, ateş altındasın!"
                        : roadBreach
                            ? "Komuta: Açık yoldasın! Konvoy hızlandı; hemen sipere kaç!"
                            : "Komuta: Erken saldırı! Konvoy harekete geçti!", 5f);
                }
            }
            if (observer)
            {
                _exposure = Mathf.Min(exposedSecondsToFire, _exposure + Time.deltaTime);
                _presentation?.ShowThreat(_exposure / exposedSecondsToFire,
                    _exposure >= exposedSecondsToFire * 0.7f
                        ? "KONVOY ATEŞ AÇIYOR · SİPERE GİR"
                        : "KONVOY SENİ GÖRDÜ · SİPERE GİR");
                if (_exposure >= exposedSecondsToFire && Time.time >= _nextShotAt)
                {
                    _nextShotAt = Time.time + guardShotInterval;
                    if (AudioManager.Instance && AudioManager.Instance.RifleShotClip)
                        AudioManager.Instance.PlayAt(AudioManager.Instance.RifleShotClip,
                            observer.transform.position + Vector3.up * 2f, 1f, 0.04f);
                    _health.TakeDamage(new DamageInfo
                    {
                        Amount = guardShotDamage,
                        Type = DamageType.Bullet,
                        Source = observer.gameObject,
                        Victim = _player.gameObject,
                        HitPoint = _player.transform.position + Vector3.up,
                        Direction = (_player.transform.position - observer.transform.position).normalized
                    });
                }
            }
            else _exposure = Mathf.Max(0f, _exposure - Time.deltaTime * 2f);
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
            Vector3 target = _player.transform.position + Vector3.up * 1.2f;
            Vector3 ray = target - eye;
            float distance = ray.magnitude;
            if (distance > range || distance < 0.01f || Mathf.Abs(ray.y) > 4f) return false;
            Vector3 flatRay = Vector3.ProjectOnPlane(ray, Vector3.up).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(vehicle.transform.forward, Vector3.up).normalized;
            if (distance > closeNoticeRange &&
                Vector3.Dot(flatRay, forward) < Mathf.Cos(visionAngle * 0.5f * Mathf.Deg2Rad))
                return false;

            RaycastHit[] hits = Physics.RaycastAll(eye, ray / distance, distance,
                ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider first = null;
            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.GetComponentInParent<ConvoyVehicle>() == vehicle ||
                    hit.distance >= nearest) continue;
                nearest = hit.distance;
                first = hit.collider;
            }
            return first && first.GetComponentInParent<PlayerMotor>() == _player;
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
                Color color = _exposure > 0f ? new Color(1f, 0.18f, 0.12f, 0.8f)
                    : new Color(1f, 0.7f, 0.12f, 0.6f);
                arc.startColor = color;
                arc.endColor = color;
                Vector3 origin = vehicle.transform.position + Vector3.up * 0.15f;
                arc.SetPosition(0, origin);
                for (int j = 0; j < 13; j++)
                {
                    float angle = -visionAngle * 0.5f + visionAngle * j / 12f;
                    Vector3 direction = Quaternion.Euler(0f, angle, 0f) * vehicle.transform.forward;
                    arc.SetPosition(j + 1, origin + direction * range);
                }
                arc.SetPosition(14, origin);
            }
        }
    }
}
