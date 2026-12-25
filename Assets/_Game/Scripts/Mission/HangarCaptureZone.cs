using System;
using System.Collections;
using System.Collections.Generic;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    public enum HangarRaidPhase
    {
        None = 0,
        ExteriorClearance = 1,
        InfiltrationCapture = 2,
        CounterAttackDefense = 3,
        Completed = 4
    }

    /// <summary>
    /// Capture zone for hangar/warehouse securing objectives.
    /// Implements IMissionTarget for integration with MissionManager.
    /// </summary>
    [DisallowMultipleComponent]
    public class HangarCaptureZone : MonoBehaviour, IMissionTarget, IMissionStageSource
    {
        [Header("Capture Zone Settings")]
        [SerializeField] private string targetDisplayName = "HANGAR KONTROL NOKTASI";
        [SerializeField, Min(2f)] private float captureRadius = 8.5f;
        [SerializeField, Min(1f)] private float captureDuration = 5.0f;
        [SerializeField] private bool requireNearbyGuardsCleared = true;
        [SerializeField, Min(5f)] private float guardClearRadius = 24f;

        [Header("Three-Phase Taktiksel Görev (Level 08)")]
        [SerializeField] private bool useThreePhaseRaid = false;
        [Tooltip("Bu yarıçap dışındaki ilk nöbetçiler Aşama 1 'Çevre Temizliği' hedefleridir.")]
        [SerializeField, Min(3f)] private float hangarInteriorRadius = 13f;
        [SerializeField] private GameObject reinforcementPrefab;
        [SerializeField] private Transform reinforcementEntranceA;
        [SerializeField] private Transform reinforcementEntranceB;
        [SerializeField, Min(0.5f)] private float reinforcementSpawnSpread = 2.2f;
        [SerializeField] private AudioClip exteriorRadioClip;
        [SerializeField] private AudioClip captureRadioClip;
        [SerializeField] private AudioClip counterAttackRadioClip;

        [Header("Visual Feedback")]
        [SerializeField] private Color captureColorEmerald = new Color(0.18f, 0.95f, 0.45f, 1f);
        [SerializeField] private Color captureColorAmber = new Color(1f, 0.72f, 0.16f, 1f);
        [SerializeField] private Color captureColorCyan = new Color(0.24f, 0.65f, 1f, 1f);
        [SerializeField] private Color captureColorRed = new Color(1f, 0.22f, 0.18f, 1f);
        [SerializeField, Min(0.1f)] private float ringHeight = 0.15f;

        private float _progress;
        private bool _isCapturing;
        private PlayerMotor _playerMotor;
        private MissionHudController _missionHud;
        private PlayerHudController _playerHud;
        private LineRenderer _captureRing;
        private Transform _captureRingTransform;
        private Material _ringMaterial;
        private EnemySoldierAI[] _cachedGuards;

        private readonly List<EnemySoldierAI> _exteriorGuards = new List<EnemySoldierAI>();
        private readonly List<EnemySoldierAI> _interiorGuards = new List<EnemySoldierAI>();
        private List<EnemySoldierAI> _waveGuards = new List<EnemySoldierAI>();
        private MissionManager _missionManager;
        private MissionPresentationController _presentation;
        private int _pendingWaveSpawns;
        private int _totalWaveGuards;
        private bool _captureNoticeShown;
        private float _lastHudRefreshTime = -1f;
        private readonly List<Coroutine> _waveCoroutines = new List<Coroutine>();
        private bool _reinforcementConfigError;

        public string TargetDisplayName => targetDisplayName;
        public bool IsDefeated { get; private set; }
        public bool HasEscaped => false;
        public bool IsCapturing => _isCapturing;
        public float CaptureProgress => _progress;
        public string CaptureStatusText { get; private set; }
        public HangarRaidPhase RaidPhase { get; private set; } = HangarRaidPhase.None;
        public bool UseThreePhaseRaid => useThreePhaseRaid;
        public int ExteriorGuardsRemaining { get; private set; }
        public int InteriorGuardsRemaining { get; private set; }
        public int WaveGuardsRemaining { get; private set; }

        public void ConfigureRaidRadio(AudioClip exterior, AudioClip capture, AudioClip counterAttack)
        {
            exteriorRadioClip = exterior;
            captureRadioClip = capture;
            counterAttackRadioClip = counterAttack;
        }

        public bool IsStageComplete(int stageId)
        {
            return stageId switch
            {
                1 => RaidPhase == HangarRaidPhase.InfiltrationCapture || RaidPhase == HangarRaidPhase.CounterAttackDefense || RaidPhase == HangarRaidPhase.Completed,
                2 => RaidPhase == HangarRaidPhase.CounterAttackDefense || RaidPhase == HangarRaidPhase.Completed,
                3 => RaidPhase == HangarRaidPhase.Completed || IsDefeated,
                _ => IsDefeated
            };
        }

        public float StageProgress(int stageId)
        {
            switch (stageId)
            {
                case 1:
                    if (IsStageComplete(1)) return 1f;
                    int extTotal = Mathf.Max(1, _exteriorGuards.Count);
                    return Mathf.Clamp01(1f - (float)CountAlive(_exteriorGuards) / extTotal);
                case 2:
                    if (IsStageComplete(2)) return 1f;
                    if (RaidPhase != HangarRaidPhase.InfiltrationCapture) return 0f;
                    return Mathf.Clamp01(_progress);
                case 3:
                    if (IsStageComplete(3)) return 1f;
                    if (RaidPhase != HangarRaidPhase.CounterAttackDefense || _totalWaveGuards <= 0) return 0f;
                    return Mathf.Clamp01(1f - (float)(CountAlive(_waveGuards) + _pendingWaveSpawns) / _totalWaveGuards);
                default:
                    return IsDefeated ? 1f : 0f;
            }
        }

        public event Action<IMissionTarget> TargetDefeated;
#pragma warning disable CS0067
        public event Action<IMissionTarget> TargetEscaped;
#pragma warning restore CS0067

        private void Awake()
        {
            // Build procedural glowing tactical ground ring
            BuildCaptureRing();

            _progress = 0f;
            IsDefeated = false;
        }

        private void Start()
        {
            // Cache references once
            _playerMotor = FindAnyObjectByType<PlayerMotor>();
            _missionHud = FindAnyObjectByType<MissionHudController>();
            _playerHud = FindAnyObjectByType<PlayerHudController>();
            _missionManager = FindAnyObjectByType<MissionManager>();
            _presentation = FindAnyObjectByType<MissionPresentationController>();
            _cachedGuards = FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude);

            if (useThreePhaseRaid)
            {
                if (_missionManager)
                    captureDuration = Mathf.Max(1f, _missionManager.HangarCaptureDuration);
                InitializeThreePhaseRaid();
            }
        }

        private void InitializeThreePhaseRaid()
        {
            _exteriorGuards.Clear();
            _interiorGuards.Clear();
            _waveGuards.Clear();

            Vector3 center = transform.position;
            foreach (EnemySoldierAI guard in _cachedGuards)
            {
                if (!guard)
                    continue;
                Vector3 delta = guard.transform.position - center;
                delta.y = 0f;
                if (delta.magnitude > hangarInteriorRadius)
                    _exteriorGuards.Add(guard);
                else
                    _interiorGuards.Add(guard);
            }

            ExteriorGuardsRemaining = _exteriorGuards.Count;
            InteriorGuardsRemaining = _interiorGuards.Count;
            WaveGuardsRemaining = 0;
            _pendingWaveSpawns = 0;
            _totalWaveGuards = 0;

            if (_exteriorGuards.Count > 0)
            {
                RaidPhase = HangarRaidPhase.ExteriorClearance;
            }
            else
            {
                RaidPhase = HangarRaidPhase.InfiltrationCapture;
            }

            PublishObjectiveHud(true);
        }

        private void OnDisable()
        {
            StopWaveCoroutines();
        }

        private void OnDestroy()
        {
            StopWaveCoroutines();
            if (_ringMaterial)
                Destroy(_ringMaterial);
        }

        private void StopWaveCoroutines()
        {
            for (int i = 0; i < _waveCoroutines.Count; i++)
            {
                if (_waveCoroutines[i] != null)
                    StopCoroutine(_waveCoroutines[i]);
            }
            _waveCoroutines.Clear();
        }

        private void BuildCaptureRing()
        {
            GameObject ringObj = new GameObject("HangarCaptureRing");
            ringObj.transform.SetParent(transform, false);
            ringObj.layer = gameObject.layer;

            _captureRing = ringObj.AddComponent<LineRenderer>();
            _captureRing.positionCount = 33; // 32 segments + closing point
            _captureRing.startWidth = 0.25f;
            _captureRing.endWidth = 0.12f;
            _captureRing.useWorldSpace = false;
            _captureRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _captureRing.receiveShadows = false;
            _captureRing.loop = true;

            // Create material for the ring and store reference for cleanup in OnDestroy
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader)
            {
                _ringMaterial = new Material(shader);
                _ringMaterial.color = new Color(0.24f, 0.65f, 1f, 0.7f);
                _ringMaterial.SetColor("_EmissionColor", new Color(0.24f, 0.65f, 1f, 1f));
                _ringMaterial.EnableKeyword("_EMISSION");
                _captureRing.sharedMaterial = _ringMaterial;
            }

            // Position ring at local ground height
            _captureRingTransform = ringObj.transform;
            _captureRingTransform.localPosition = new Vector3(0f, ringHeight, 0f);

            UpdateRingVisuals();
        }

        private void UpdateRingVisuals()
        {
            if (!_captureRing)
                return;

            // Build circle points
            float radius = captureRadius;
            int segments = 32;
            float angleStep = (Mathf.PI * 2f) / segments;

            for (int i = 0; i < _captureRing.positionCount; i++)
            {
                float angle = i * angleStep;
                float x = radius * Mathf.Cos(angle);
                float z = radius * Mathf.Sin(angle);
                _captureRing.SetPosition(i, new Vector3(x, 0f, z));
            }
        }

        private void Update()
        {
            if (IsDefeated)
                return;

            // Find references if not cached
            if (!_playerMotor)
                _playerMotor = FindAnyObjectByType<PlayerMotor>();
            if (!_missionHud)
                _missionHud = FindAnyObjectByType<MissionHudController>();
            if (!_playerHud)
                _playerHud = FindAnyObjectByType<PlayerHudController>();

            if (!_playerMotor)
                return;

            if (useThreePhaseRaid)
            {
                UpdateThreePhaseRaid();
                return;
            }

            if (!_missionManager)
                _missionManager = FindAnyObjectByType<MissionManager>();
            if (_missionManager && _missionManager.State != MissionState.InProgress)
            {
                _isCapturing = false;
                if (_missionHud)
                    _missionHud.SetCaptureProgress(false, 0f, string.Empty);
                return;
            }

            // A dead player can never capture the hangar: stop progress and hide the bar.
            HealthComponent playerHealth = _playerMotor.GetComponent<HealthComponent>();
            if (playerHealth && playerHealth.IsDead)
            {
                _isCapturing = false;
                if (_missionHud)
                    _missionHud.SetCaptureProgress(false, 0f, string.Empty);
                return;
            }

            // Check flat distance to player
            float playerDist = Vector3.Distance(
                new Vector3(_playerMotor.transform.position.x, 0f, _playerMotor.transform.position.z),
                new Vector3(transform.position.x, 0f, transform.position.z));

            bool playerInside = playerDist <= captureRadius;

            if (playerInside)
            {
                // Check for nearby guards blocking capture
                int nearbyGuards = CountAliveGuardsWithinRadius();

                if (requireNearbyGuardsCleared && nearbyGuards > 0)
                {
                    // Blocked by nearby guards
                    _isCapturing = false;
                    _progress = Mathf.Max(0f, _progress - Time.deltaTime * 0.3f);

                    // Amber-red ring, show capture progress with guard count
                    UpdateRingVisualColor(captureColorRed);
                    CaptureStatusText = $"HANGARI TEMİZLE ({nearbyGuards} NÖBETÇİ)";

                    if (_missionHud)
                        _missionHud.SetCaptureProgress(true, _progress, CaptureStatusText);
                }
                else
                {
                    // Capture in progress
                    _isCapturing = true;
                    _progress += Time.deltaTime / captureDuration;

                    // Emerald ring, show capture progress percentage
                    UpdateRingVisualColor(captureColorEmerald);
                    int progressPercent = Mathf.RoundToInt(_progress * 100f);
                    CaptureStatusText = $"HANGAR ELE GEÇİRİLİYOR %{progressPercent}";

                    if (_missionHud)
                        _missionHud.SetCaptureProgress(true, _progress, CaptureStatusText);

                    // Check for capture completion
                    if (_progress >= 1f)
                    {
                        CompleteCapture();
                    }
                }
            }
            else
            {
                // Player left zone - decay progress
                _isCapturing = false;
                if (_progress > 0f)
                {
                    _progress -= Time.deltaTime * 0.4f;
                    if (_progress <= 0.01f)
                    {
                        _progress = 0f;
                        CaptureStatusText = string.Empty;
                        if (_missionHud)
                            _missionHud.SetCaptureProgress(false, 0f, string.Empty);
                    }
                    else
                    {
                        CaptureStatusText = "BÖLGEDEN AYRILDINIZ";
                        if (_missionHud)
                            _missionHud.SetCaptureProgress(true, _progress, CaptureStatusText);
                    }
                }
                else if (_missionHud)
                {
                    CaptureStatusText = string.Empty;
                    _missionHud.SetCaptureProgress(false, 0f, string.Empty);
                }

                // Return to cyan ring when not capturing
                UpdateRingVisualColor(captureColorCyan);
            }
        }

        // ── Three-phase hangar raid ───────────────────────────────────────────

        private void UpdateThreePhaseRaid()
        {
            if (RaidPhase == HangarRaidPhase.None || RaidPhase == HangarRaidPhase.Completed)
                return;

            if (_missionManager == null)
                _missionManager = FindAnyObjectByType<MissionManager>();

            if (_missionManager && _missionManager.State != MissionState.InProgress)
            {
                if (_isCapturing)
                    _isCapturing = false;
                if (_missionHud)
                    _missionHud.SetCaptureProgress(false, 0f, string.Empty);
                return;
            }

            HealthComponent playerHealth = _playerMotor.GetComponent<HealthComponent>();
            if (playerHealth && playerHealth.IsDead)
            {
                _isCapturing = false;
                if (_missionHud)
                    _missionHud.SetCaptureProgress(false, 0f, string.Empty);
                return;
            }

            switch (RaidPhase)
            {
                case HangarRaidPhase.ExteriorClearance:
                    UpdateExteriorClearance();
                    break;
                case HangarRaidPhase.InfiltrationCapture:
                    UpdateInfiltrationCapture();
                    break;
                case HangarRaidPhase.CounterAttackDefense:
                    UpdateCounterAttackDefense();
                    break;
            }
        }

        private static int CountAlive(List<EnemySoldierAI> guards)
        {
            int alive = 0;
            for (int i = 0; i < guards.Count; i++)
                if (guards[i] && !guards[i].IsDefeated)
                    alive++;
            return alive;
        }

        private void UpdateExteriorClearance()
        {
            ExteriorGuardsRemaining = CountAlive(_exteriorGuards);
            InteriorGuardsRemaining = CountAlive(_interiorGuards);

            if (ExteriorGuardsRemaining <= 0)
            {
                RaidPhase = HangarRaidPhase.InfiltrationCapture;
                _progress = 0f;
                _isCapturing = false;
                if (_playerHud)
                    _playerHud.ShowKillConfirm("AŞAMA 2: HANGARA SIZ!");
                if (!_presentation) _presentation = FindAnyObjectByType<MissionPresentationController>();
                if (captureRadioClip && _presentation)
                    _presentation.PlayAlert(captureRadioClip, "Komuta: Dış avlu temiz! Hangara sız ve kontrol noktasını ele geçir.", 5f, "AŞAMA 2: HANGARA SIZ");
                if (AudioManager.Instance && AudioManager.Instance.MineBeepClip)
                    AudioManager.Instance.PlayUi(AudioManager.Instance.MineBeepClip, 0.7f);
                PublishObjectiveHud(true);
                return;
            }

            _isCapturing = false;
            PublishObjectiveHud(false);
        }

        private void UpdateInfiltrationCapture()
        {
            InteriorGuardsRemaining = CountAlive(_interiorGuards);
            Vector3 playerPos = _playerMotor.transform.position;
            Vector3 center = transform.position;
            Vector2 a = new Vector2(playerPos.x - center.x, playerPos.z - center.z);
            bool playerInside = a.magnitude <= captureRadius;

            if (InteriorGuardsRemaining > 0)
            {
                _isCapturing = false;
                _progress = Mathf.Max(0f, _progress - Time.deltaTime * 0.25f);
                UpdateRingVisualColor(captureColorRed);
                string label = playerInside
                    ? $"HANGAR İÇİNDEKİ BİRLİKLER ({InteriorGuardsRemaining})"
                    : $"HANGARA GİRİŞ YOK — İÇERİDE {InteriorGuardsRemaining} BİRLİK";
                if (_missionHud)
                    _missionHud.SetCaptureProgress(true, Mathf.Clamp01(_progress), label);
                PublishObjectiveHud(false);
                return;
            }

            if (playerInside)
            {
                _isCapturing = true;
                _progress = Mathf.Clamp01(_progress + Time.deltaTime / Mathf.Max(1f, captureDuration));
                UpdateRingVisualColor(captureColorEmerald);
                int pct = Mathf.RoundToInt(_progress * 100f);
                string label = $"HANGAR ELE GEÇİRİLİYOR %{pct}";
                CaptureStatusText = label;
                if (_missionHud)
                    _missionHud.SetCaptureProgress(true, _progress, label);
                PublishObjectiveHud(false);

                if (_progress >= 1f)
                    BeginCounterAttack();
            }
            else
            {
                _isCapturing = false;
                if (_progress > 0f)
                {
                    _progress = Mathf.Max(0f, _progress - Time.deltaTime * 0.25f);
                    if (_missionHud)
                        _missionHud.SetCaptureProgress(true, _progress, "BÖLGEDEN AYRILDINIZ — ELE GEÇİRME DURDU");
                }
                else if (_missionHud)
                {
                    _missionHud.SetCaptureProgress(true, 0f, "HANGAR KONTROL NOKTASINA GİRİN");
                }
                UpdateRingVisualColor(captureColorCyan);
                PublishObjectiveHud(false);
            }
        }

        private void UpdateCounterAttackDefense()
        {
            if (_reinforcementConfigError)
            {
                CaptureStatusText = "TAKVİYE YAPILANDIRMA HATASI";
                if (_missionHud)
                    _missionHud.SetCaptureProgress(true, 0f, CaptureStatusText);
                UpdateRingVisualColor(captureColorRed);
                PublishObjectiveHud(false);
                return;
            }

            WaveGuardsRemaining = CountAlive(_waveGuards);
            int remainingTotal = WaveGuardsRemaining + _pendingWaveSpawns;

            if (remainingTotal <= 0 && _totalWaveGuards > 0)
            {
                CompleteCapture();
                return;
            }

            float defeatedRatio = _totalWaveGuards > 0
                ? Mathf.Clamp01(1f - (float)remainingTotal / _totalWaveGuards)
                : 0f;
            string label = _pendingWaveSpawns > 0
                ? $"KARŞI SALDIRI — TAKVİYE GELİYOR (KALAN: {remainingTotal})"
                : $"KARŞI SALDIRI — PÜSKÜRT (KALAN: {remainingTotal})";
            CaptureStatusText = label;
            if (_missionHud)
                _missionHud.SetCaptureProgress(true, defeatedRatio, label);
            UpdateRingVisualColor(captureColorAmber);
            PublishObjectiveHud(false);
        }

        private void BeginCounterAttack()
        {
            if (IsDefeated || RaidPhase == HangarRaidPhase.CounterAttackDefense || RaidPhase == HangarRaidPhase.Completed)
                return;

            RaidPhase = HangarRaidPhase.CounterAttackDefense;
            _isCapturing = false;
            CaptureStatusText = string.Empty;
            _progress = 1f;
            _reinforcementConfigError = false;

            if (!reinforcementPrefab || !reinforcementPrefab.GetComponentInChildren<EnemySoldierAI>(true))
            {
                _reinforcementConfigError = true;
                _totalWaveGuards = 0;
                _pendingWaveSpawns = 0;
                _waveGuards.Clear();
                Debug.LogError("[HangarCaptureZone] reinforcementPrefab is missing or has no EnemySoldierAI component; aborting counter-attack auto-complete.", this);
                PublishObjectiveHud(true);
                return;
            }

            MatchManagerSafe(out int waveSize, out float firstDelay, out float secondDelay, out float stagger);
            _totalWaveGuards = waveSize * 2;
            _pendingWaveSpawns = _totalWaveGuards;
            _waveGuards.Clear();

            if (_playerHud)
                _playerHud.ShowKillConfirm("AŞAMA 3: KARŞI SALDIRI!");
            if (!_presentation) _presentation = FindAnyObjectByType<MissionPresentationController>();
            if (counterAttackRadioClip && _presentation)
                _presentation.PlayAlert(counterAttackRadioClip, "Komuta: Karşı saldırı dalgaları girişlerden yaklaşıyor! Mevzini koru.", 5f, "AŞAMA 3: KARŞI SALDIRI");
            if (AudioManager.Instance && AudioManager.Instance.MineBeepClip)
                AudioManager.Instance.PlayUi(AudioManager.Instance.MineBeepClip, 0.9f);

            StopWaveCoroutines();
            _waveCoroutines.Add(StartCoroutine(SpawnWaveAfterDelay(reinforcementEntranceA, firstDelay, waveSize, stagger, "A")));
            _waveCoroutines.Add(StartCoroutine(SpawnWaveAfterDelay(reinforcementEntranceB, secondDelay, waveSize, stagger, "B")));
            PublishObjectiveHud(true);
        }

        private void MatchManagerSafe(out int waveSize, out float firstDelay, out float secondDelay, out float spawnStagger)
        {
            if (_missionManager == null)
                _missionManager = FindAnyObjectByType<MissionManager>();

            if (_missionManager != null)
            {
                waveSize = Mathf.Max(1, _missionManager.CounterAttackWaveSize);
                firstDelay = Mathf.Max(0f, _missionManager.CounterAttackFirstDelay);
                secondDelay = Mathf.Max(firstDelay, _missionManager.CounterAttackSecondDelay);
                spawnStagger = Mathf.Max(0f, _missionManager.CounterAttackSpawnStagger);
                return;
            }

            waveSize = 2;
            firstDelay = 2.5f;
            secondDelay = 9f;
            spawnStagger = 0.9f;
        }

        private IEnumerator SpawnWaveAfterDelay(Transform entrance, float delay, int count, float stagger, string waveTag)
        {
            yield return new WaitForSeconds(delay);
            if (IsDefeated || (_missionManager && _missionManager.State != MissionState.InProgress))
                yield break;

            Vector3 fallback = transform.position + Vector3.back * (captureRadius + 2f);
            Vector3 basePos = entrance ? entrance.position : fallback;

            for (int i = 0; i < count; i++)
            {
                if (IsDefeated || (_missionManager && _missionManager.State != MissionState.InProgress))
                    yield break;
                SpawnReinforcement(basePos, waveTag + "_" + (i + 1));
                if (i < count - 1 && stagger > 0f)
                {
                    yield return new WaitForSeconds(stagger);
                    if (IsDefeated || (_missionManager && _missionManager.State != MissionState.InProgress))
                        yield break;
                }
            }
        }

        private void SpawnReinforcement(Vector3 basePos, string label)
        {
            _pendingWaveSpawns = Mathf.Max(0, _pendingWaveSpawns - 1);
            if (!reinforcementPrefab)
                return;

            Vector2 circle = UnityEngine.Random.insideUnitCircle * reinforcementSpawnSpread;
            Vector3 desired = basePos + new Vector3(circle.x, 0f, circle.y);
            if (UnityEngine.AI.NavMesh.SamplePosition(desired, out UnityEngine.AI.NavMeshHit hit, 4f, UnityEngine.AI.NavMesh.AllAreas) ||
                UnityEngine.AI.NavMesh.SamplePosition(basePos, out hit, 12f, UnityEngine.AI.NavMesh.AllAreas))
            {
                // Preserve the baked surface height. The entrance marker can sit above it.
                desired = hit.position;
            }
            else
            {
                Debug.LogError("[HangarCaptureZone] Reinforcement entrance has no nearby NavMesh: " + label);
                desired = basePos;
            }

            Vector3 threat = _playerMotor ? _playerMotor.transform.position : transform.position;
            Vector3 look = threat - desired;
            look.y = 0f;
            Quaternion rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look.normalized, Vector3.up) : Quaternion.identity;

            GameObject go = Instantiate(reinforcementPrefab, desired, rot);
            go.name = "HangarReinforcement_" + label;
            EnemySoldierAI ai = go.GetComponent<EnemySoldierAI>();
            if (ai)
            {
                ai.ActivateAsReinforcement(threat);
                _waveGuards.Add(ai);
            }
        }

        private void PublishObjectiveHud(bool immediate)
        {
            if (!_missionHud)
                _missionHud = FindAnyObjectByType<MissionHudController>();
            if (!_missionHud)
                return;

            if (!immediate && Time.time - _lastHudRefreshTime < 0.12f)
                return;
            _lastHudRefreshTime = Time.time;

            switch (RaidPhase)
            {
                case HangarRaidPhase.ExteriorClearance:
                {
                    int total = Mathf.Max(1, _exteriorGuards.Count);
                    int remaining = CountAlive(_exteriorGuards);
                    float p = 1f - (float)remaining / total;
                    _missionHud.SetObjectivePhase($"AŞAMA 1/3: ÇEVRE TEMİZLİĞİ  ({remaining} NÖBETÇİ)", p);
                    break;
                }
                case HangarRaidPhase.InfiltrationCapture:
                    _missionHud.SetObjectivePhase($"AŞAMA 2/3: HANGARI ELE GEÇİR  %{Mathf.RoundToInt(Mathf.Clamp01(_progress) * 100f)}", Mathf.Clamp01(_progress));
                    if (!_captureNoticeShown && immediate)
                    {
                        _captureNoticeShown = true;
                        if (_missionHud)
                            _missionHud.SetCaptureProgress(true, 0f, "HANGAR KONTROL NOKTASINA GİRİN");
                    }
                    break;
                case HangarRaidPhase.CounterAttackDefense:
                {
                    int remaining = CountAlive(_waveGuards) + _pendingWaveSpawns;
                    float p = _totalWaveGuards > 0 ? Mathf.Clamp01(1f - (float)remaining / _totalWaveGuards) : 0f;
                    _missionHud.SetObjectivePhase($"AŞAMA 3/3: KARŞI SALDIRIYI PÜSKÜRT  (KALAN: {remaining})", p);
                    break;
                }
                case HangarRaidPhase.Completed:
                    _missionHud.SetObjectivePhase("GÖREV TAMAMLANDI: HANGAR GÜVENDE", 1f);
                    break;
            }
        }

        private float _nextGuardRefreshTime;

        private int CountAliveGuardsWithinRadius()
        {
            // Re-scan once per second: guards enabled or spawned after Start must block the
            // capture too, and destroyed guards must drop out of the count.
            if (_cachedGuards == null || Time.time >= _nextGuardRefreshTime)
            {
                _nextGuardRefreshTime = Time.time + 1f;
                _cachedGuards = FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude);
            }

            Vector3 center = transform.position;
            int count = 0;
            for (int i = 0; i < _cachedGuards.Length; i++)
            {
                EnemySoldierAI guard = _cachedGuards[i];
                if (!guard || guard.IsDefeated)
                    continue;

                // Flat distance: a guard on a roof or another floor still belongs to the hangar,
                // and vertical offset must not make a nearby guard invisible to the player.
                Vector3 delta = guard.transform.position - center;
                delta.y = 0f;
                if (delta.sqrMagnitude <= guardClearRadius * guardClearRadius)
                    count++;
            }
            return count;
        }

        private void UpdateRingVisualColor(Color color)
        {
            if (!_captureRing || !_ringMaterial)
                return;

            _captureRing.startColor = color;
            _captureRing.endColor = color;

            // Adjust emission based on progress
            float emissionAlpha = 0.5f + (_progress * 0.5f);
            Color emission = new Color(color.r, color.g, color.b, emissionAlpha);
            _ringMaterial.SetColor("_EmissionColor", emission);
        }

        private void CompleteCapture()
        {
            if (IsDefeated)
                return;

            StopWaveCoroutines();
            IsDefeated = true;
            _isCapturing = false;
            _progress = 1f;
            CaptureStatusText = string.Empty;
            if (useThreePhaseRaid)
            {
                RaidPhase = HangarRaidPhase.Completed;
                PublishObjectiveHud(true);
            }

            // Hide capture bar
            if (_missionHud)
                _missionHud.SetCaptureProgress(false, 1f, string.Empty);

            // Show kill confirm
            if (_playerHud)
                _playerHud.ShowKillConfirm(useThreePhaseRaid ? "KARŞI SALDIRI PÜSKÜRTÜLDÜ — HANGAR GÜVENDE!" : "HANGAR ELE GEÇİRİLDİ!");

            // Play SFX
            if (AudioManager.Instance && AudioManager.Instance.MineBeepClip)
                AudioManager.Instance.PlayUi(AudioManager.Instance.MineBeepClip, 0.8f);

            // Change ring to cyan
            UpdateRingVisualColor(captureColorCyan);

            // Invoke target defeated event
            TargetDefeated?.Invoke(this);
        }
    }
}
