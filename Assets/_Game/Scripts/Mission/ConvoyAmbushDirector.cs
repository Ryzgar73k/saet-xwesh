using System;
using System.Collections.Generic;
using FpsGame.Gameplay;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.VFX;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    /// <summary>
    /// Shared convoy ambush encounter director for Levels 02, 06 and 07 (does NOT replace Level 01's
    /// stealth ConvoyEncounterController). Coordinates:
    /// - Panic acceleration of surviving vehicles after first hit or vehicle destruction
    /// - Radio/HUD alert banner + optional AlarmReinforcementController deployment
    /// - Periodic line-of-sight return fire with visible tracers and cover blocking
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ConvoyAmbushDirector : MonoBehaviour
    {
        [Header("Convoy & Alarm")]
        [SerializeField] private ConvoyVehicle[] vehicles;
        [SerializeField, Range(1.1f, 3.5f)] private float panicSpeedMultiplier = 1.6f;
        [SerializeField] private AudioClip panicRadioClip;
        [SerializeField] private string panicAnnouncement = "Komuta: İlk vuruş! Kalan araçlar panikle hızlanıyor ve geri ateş açıyor!";
        [SerializeField] private string panicThreatBanner = "KONVOY PANİKTE · SİPER AL";
        [SerializeField] private AlarmReinforcementController reinforcementController;

        [Header("Return Fire (Mobile Balanced)")]
        [SerializeField] private bool enableReturnFire = true;
        [SerializeField, Min(5f)] private float fireRange = 72f;
        [SerializeField, Min(0.5f)] private float shotDamage = 4.5f;
        [SerializeField, Min(0.4f)] private float fireInterval = 2.1f;
        [SerializeField, Range(0f, 12f)] private float spreadDegrees = 4.8f;
        [SerializeField] private LayerMask sightMask = ~0;

        private MissionManager _mission;
        private MissionSequenceController _sequence;
        private MissionPresentationController _presentation;
        private PlayerMotor _player;
        private HealthComponent _playerHealth;
        private readonly List<LineRenderer> _tracers = new List<LineRenderer>();
        private readonly List<float> _tracerHideAt = new List<float>();
        private Material _tracerMat;
        private float _nextFireAt;
        private int _nextShooterIdx;
        private bool _departureReleased;

        public bool IsConvoyAlerted { get; private set; }
        public int PanicTriggeredCount { get; private set; }
        public int ReturnFireShotsFired { get; private set; }
        public bool HasAlarmedReinforcements { get; private set; }
        public float PanicSpeedMultiplier => panicSpeedMultiplier;

        public void Configure(ConvoyVehicle[] convoyVehicles, float panicMultiplier,
            AudioClip panicClip = null, string announcement = null, string threatBanner = null,
            AlarmReinforcementController reinforcements = null,
            bool returnFire = true, float returnDamage = 4.5f, float returnInterval = 2.1f)
        {
            Subscribe(false);
            vehicles = convoyVehicles;
            if (isActiveAndEnabled)
                Subscribe(true);
            panicSpeedMultiplier = Mathf.Clamp(panicMultiplier, 1.1f, 3.5f);
            if (panicClip) panicRadioClip = panicClip;
            if (!string.IsNullOrEmpty(announcement)) panicAnnouncement = announcement;
            if (!string.IsNullOrEmpty(threatBanner)) panicThreatBanner = threatBanner;
            reinforcementController = reinforcements;
            enableReturnFire = returnFire;
            shotDamage = Mathf.Max(0.5f, returnDamage);
            fireInterval = Mathf.Max(0.4f, returnInterval);
        }

        private void Awake()
        {
            _mission = GetComponent<MissionManager>() ?? FindAnyObjectByType<MissionManager>();
            _sequence = GetComponent<MissionSequenceController>() ?? FindAnyObjectByType<MissionSequenceController>();
            _presentation = GetComponent<MissionPresentationController>() ?? FindAnyObjectByType<MissionPresentationController>();
            if (!reinforcementController) reinforcementController = GetComponent<AlarmReinforcementController>();
            if (vehicles == null || vehicles.Length == 0)
                vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude);
        }

        private void OnEnable()
        {
            Subscribe(true);
        }

        private void OnDisable()
        {
            Subscribe(false);
        }

        private void OnDestroy()
        {
            if (_tracerMat) Destroy(_tracerMat);
        }

        private void Start()
        {
            _player = FindAnyObjectByType<PlayerMotor>();
            if (_player) _playerHealth = _player.GetComponent<HealthComponent>();
            if (vehicles != null)
            {
                foreach (ConvoyVehicle v in vehicles)
                    if (v) v.HoldDeparture();
            }
        }

        private void Subscribe(bool on)
        {
            if (vehicles == null) return;
            foreach (ConvoyVehicle v in vehicles)
            {
                if (!v) continue;
                v.OnAttacked -= HandleVehicleAttacked;
                v.OnBlastHit -= HandleVehicleDestroyed;
                if (on)
                {
                    v.OnAttacked += HandleVehicleAttacked;
                    v.OnBlastHit += HandleVehicleDestroyed;
                }
            }
        }

        private void HandleVehicleAttacked(ConvoyVehicle vehicle, DamageInfo info)
        {
            TriggerConvoyPanic(vehicle, destroyed: false);
        }

        private void HandleVehicleDestroyed(ConvoyVehicle vehicle)
        {
            TriggerConvoyPanic(vehicle, destroyed: true);
        }

        public void TriggerConvoyPanic(ConvoyVehicle source, bool destroyed)
        {
            if (_mission && _mission.State != MissionState.InProgress) return;
            bool firstAlert = !IsConvoyAlerted;
            IsConvoyAlerted = true;
            PanicTriggeredCount++;

            if (vehicles != null)
            {
                foreach (ConvoyVehicle v in vehicles)
                {
                    if (!v || v == source || v.IsDefeated || v.HasEscaped) continue;
                    v.EnterPanicEscape(panicSpeedMultiplier);
                }
            }

            if (firstAlert)
            {
                _nextFireAt = Time.time + 1.15f;
                ProceduralCombatAudio.PlayAlarmStinger();
                if (!_presentation) _presentation = FindAnyObjectByType<MissionPresentationController>();
                if (_presentation)
                {
                    if (panicRadioClip)
                        _presentation.PlayAlert(panicRadioClip, panicAnnouncement, 4.5f, panicThreatBanner);
                    else
                    {
                        _presentation.Announce(panicAnnouncement, 4.5f);
                        _presentation.ShowThreat(0.9f, panicThreatBanner, 4.0f);
                    }
                }

                if (reinforcementController && !HasAlarmedReinforcements)
                {
                    HasAlarmedReinforcements = true;
                    Vector3 threatPos = _player ? _player.transform.position : (source ? source.transform.position : transform.position);
                    reinforcementController.DeployReinforcements(threatPos);
                }
            }
            else if (destroyed && HasAnyAliveVehicle())
            {
                if (_presentation)
                    _presentation.ShowThreat(1f, "SAĞ KALAN ARAÇ KAÇIYOR · DURDUR!", 3.2f);
            }
        }

        private bool HasAnyAliveVehicle()
        {
            if (vehicles == null) return false;
            foreach (ConvoyVehicle v in vehicles)
                if (v && !v.IsDefeated && !v.HasEscaped) return true;
            return false;
        }

        private void Update()
        {
            UpdateTracers();

            if (_mission && _mission.State != MissionState.InProgress) return;
            if (!_sequence) _sequence = GetComponent<MissionSequenceController>() ?? FindAnyObjectByType<MissionSequenceController>();

            // Hold convoy at starting positions during opening briefing / observe lock.
            if (_sequence && _sequence.IsObserveOrBriefingActive) return;

            if (!_departureReleased && vehicles != null)
            {
                foreach (ConvoyVehicle v in vehicles)
                    if (v && !v.IsDefeated && !v.HasEscaped)
                        v.ReleaseDeparture(0f);
                _departureReleased = true;
            }

            if (!enableReturnFire || !IsConvoyAlerted || Time.time < _nextFireAt) return;
            if (!_player) _player = FindAnyObjectByType<PlayerMotor>();
            if (_player && !_playerHealth) _playerHealth = _player.GetComponent<HealthComponent>();
            if (!_player || (_playerHealth && _playerHealth.IsDead)) return;

            ConvoyVehicle shooter = PickReadyShooter();
            if (!shooter) return;

            FireReturnShot(shooter);
            _nextFireAt = Time.time + fireInterval;
        }

        private ConvoyVehicle PickReadyShooter()
        {
            if (vehicles == null || vehicles.Length == 0) return null;
            for (int i = 0; i < vehicles.Length; i++)
            {
                int idx = (_nextShooterIdx + i) % vehicles.Length;
                ConvoyVehicle v = vehicles[idx];
                if (!v || v.IsDefeated || v.HasEscaped) continue;
                float dist = Vector3.Distance(v.transform.position, _player.transform.position);
                if (dist > fireRange) continue;
                if (!HasLineOfSight(v, out _)) continue;
                _nextShooterIdx = (idx + 1) % vehicles.Length;
                return v;
            }
            return null;
        }

        private bool HasLineOfSight(ConvoyVehicle v, out Vector3 origin)
        {
            origin = v.transform.position + Vector3.up * 2.1f;
            Vector3 target = _player.transform.position + Vector3.up * Mathf.Clamp(_player.CurrentHeight * 0.65f, 0.7f, 1.35f);
            Vector3 dir = target - origin;
            float dist = dir.magnitude;
            if (dist <= 0.1f) return true;
            RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, dist, sightMask & ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                if (!h.collider) continue;
                if (h.collider.transform.IsChildOf(v.transform)) continue;
                return h.collider.transform.IsChildOf(_player.transform);
            }
            return true;
        }

        private void FireReturnShot(ConvoyVehicle shooter)
        {
            Vector3 origin = shooter.transform.position + Vector3.up * 2.1f;
            Vector3 target = _player.transform.position + Vector3.up * Mathf.Clamp(_player.CurrentHeight * 0.65f, 0.7f, 1.35f);
            Vector3 baseDir = (target - origin).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, baseDir);
            right = right.sqrMagnitude < 0.001f ? shooter.transform.right : right.normalized;
            Vector3 up = Vector3.Cross(baseDir, right).normalized;
            Vector3 dir = (Quaternion.AngleAxis(UnityEngine.Random.Range(-spreadDegrees, spreadDegrees), right)
                * (Quaternion.AngleAxis(UnityEngine.Random.Range(-spreadDegrees, spreadDegrees), up) * baseDir)).normalized;

            Vector3 end = origin + dir * (fireRange + 10f);
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, fireRange + 10f, sightMask & ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                if (!h.collider) continue;
                if (h.collider.transform.IsChildOf(shooter.transform)) continue;
                end = h.point;
                if (h.collider.transform.IsChildOf(_player.transform))
                {
                    if (_playerHealth)
                    {
                        _playerHealth.TakeDamage(new DamageInfo
                        {
                            Amount = shotDamage,
                            Type = DamageType.Bullet,
                            Source = shooter.gameObject,
                            Victim = _player.gameObject,
                            HitPoint = h.point,
                            HitNormal = h.normal,
                            Direction = dir
                        });
                    }
                }
                else
                {
                    ImpactVfxSpawner.SpawnImpact(h.point, h.normal, ImpactSurface.Concrete);
                }
                break;
            }

            SpawnTracer(origin, end);
            ReturnFireShotsFired++;
            if (_presentation)
                _presentation.ShowThreat(0.85f, "KONVOY KARŞI ATEŞ AÇIYOR · SİPER AL", 1.1f);
            if (AudioManager.Instance && AudioManager.Instance.HmgShotClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.HmgShotClip, origin, 0.42f, 0.08f, 0.8f);
        }

        private void SpawnTracer(Vector3 start, Vector3 end)
        {
            if (!_tracerMat)
            {
                Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh) _tracerMat = new Material(sh) { name = "Proc_ConvoyReturnTracer" };
            }
            LineRenderer lr = null;
            int idx = -1;
            for (int i = 0; i < _tracers.Count; i++)
            {
                if (_tracers[i] && !_tracers[i].enabled) { lr = _tracers[i]; idx = i; break; }
            }
            if (!lr)
            {
                GameObject go = new GameObject("ConvoyReturnTracer_" + _tracers.Count);
                go.transform.SetParent(transform, false);
                lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.065f;
                lr.endWidth = 0.025f;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                if (_tracerMat) lr.sharedMaterial = _tracerMat;
                lr.startColor = new Color(1f, 0.86f, 0.34f, 0.95f);
                lr.endColor = new Color(1f, 0.36f, 0.10f, 0.45f);
                idx = _tracers.Count;
                _tracers.Add(lr);
                _tracerHideAt.Add(0f);
            }
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.enabled = true;
            _tracerHideAt[idx] = Time.time + 0.09f;
        }

        private void UpdateTracers()
        {
            for (int i = 0; i < _tracers.Count; i++)
                if (_tracers[i] && _tracers[i].enabled && Time.time >= _tracerHideAt[i])
                    _tracers[i].enabled = false;
        }
    }
}
