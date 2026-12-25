using System.Collections;
using System.Collections.Generic;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using UnityEngine;

namespace MobileTacticalFPS.Gameplay
{
    /// <summary>
    /// Makes a whole assault force converge on the player: every soldier is
    /// alerted with a staggered delay so the pressure ramps up instead of all
    /// 35 opening fire at the same instant.
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemyAssaultDirector : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField, Min(0f)] private float minAlertDelay = 0.5f;
        [SerializeField, Min(0f)] private float maxAlertDelay = 7f;
        [SerializeField] private bool keepAlerting = true;
        [SerializeField, Min(1f)] private float reAlertInterval = 8f;

        [Header("Tactical Slot Pacing & Stealth")]
        [Tooltip("Aynı anda aktif ateş edebilecek azami bot sayısı (saldırı token'ı). Diğerleri siper değiştirir / yan açıya ilerler.")]
        [SerializeField, Range(1, 8)] private int maxSimultaneousAttackers = 3;
        [SerializeField] private bool stealthEncounterMode = false;
        [SerializeField, Min(0.2f)] private float slotRefreshInterval = 0.55f;
        [SerializeField, Min(10f)] private float activeEngagementRadius = 75f;
        [Tooltip("Bir asker aynı anda en fazla bu kadar saniye ateş önceliği (slot) tutar; sonra sıradaki askere devredilir.")]
        [SerializeField, Min(1f)] private float maxSlotHoldSeconds = 6.5f;
        [Tooltip("Slot için değerlendirilecek azami mesafe (m).")]
        [SerializeField, Min(10f)] private float slotMaxRange = 55f;

        private readonly Dictionary<EnemySoldierAI, float> _slotHoldSince = new Dictionary<EnemySoldierAI, float>();
        private readonly Dictionary<EnemySoldierAI, float> _slotCooldownUntil = new Dictionary<EnemySoldierAI, float>();
        private const float SlotReleaseCooldownSeconds = 1.5f;
        private Coroutine _coordinatorRoutine;
        private bool _started;

        public static EnemyAssaultDirector ActiveInstance { get; private set; }

        private EnemySoldierAI[] _cachedEnemies;
        private PlayerHudController _playerHud;
        private readonly HashSet<EnemySoldierAI> _pendingAlerts = new HashSet<EnemySoldierAI>();
        private readonly List<EnemySoldierAI> _aliveEnemiesBuffer = new List<EnemySoldierAI>();
        private readonly List<EnemySoldierAI> _nearbyEnemiesBuffer = new List<EnemySoldierAI>();
        private float _stealthHudTimer;
        private bool _convoyOwnsStealthHud;

        private const float StealthHudUpdateInterval = 0.12f;

        private void OnEnable()
        {
            ActiveInstance = this;
            if (_started && _coordinatorRoutine == null)
                _coordinatorRoutine = StartCoroutine(TacticalCoordinatorRoutine());
        }

        private void OnDisable()
        {
            if (ActiveInstance == this)
                ActiveInstance = null;

            StopAllCoroutines();
            _coordinatorRoutine = null;
            _pendingAlerts.Clear();
        }

        private void Start()
        {
            if (!target)
            {
                PlayerMotor motor = FindAnyObjectByType<PlayerMotor>();
                if (motor)
                    target = motor.transform;
            }

            _playerHud = FindAnyObjectByType<PlayerHudController>();
            // ConvoyEncounterController is the single stealth HUD owner on its scenes.
            _convoyOwnsStealthHud = FindAnyObjectByType<ConvoyEncounterController>() != null;

            // Cache enemies once at start
            RefreshEnemyCache();

            // Start tactical coordinator loop
            _started = true;
            _coordinatorRoutine = StartCoroutine(TacticalCoordinatorRoutine());
        }

        private void Update()
        {
            if (!stealthEncounterMode || _convoyOwnsStealthHud)
                return;

            _stealthHudTimer += Time.deltaTime;
            if (_stealthHudTimer < StealthHudUpdateInterval)
                return;

            _stealthHudTimer = 0f;

            if (_cachedEnemies == null || _cachedEnemies.Length == 0)
                return;

            _aliveEnemiesBuffer.Clear();
            for (int i = 0; i < _cachedEnemies.Length; i++)
            {
                EnemySoldierAI enemy = _cachedEnemies[i];
                if (enemy && !enemy.IsDefeated)
                    _aliveEnemiesBuffer.Add(enemy);
            }

            UpdateStealthHUD(_aliveEnemiesBuffer);
        }

        private void RefreshEnemyCache()
        {
            _cachedEnemies = FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude);
        }

        private IEnumerator TacticalCoordinatorRoutine()
        {
            int tickCount = 0;

            while (true)
            {
                yield return new WaitForSeconds(slotRefreshInterval);
                tickCount++;

                // Refresh cache every 4 ticks or when null/empty to handle new spawns/deaths
                if (_cachedEnemies == null || _cachedEnemies.Length == 0 || tickCount >= 4)
                {
                    tickCount = 0;
                    RefreshEnemyCache();
                }

                if (_cachedEnemies == null || _cachedEnemies.Length == 0)
                    continue;

                UpdateTacticalPacing();
            }
        }

        private MobileTacticalFPS.Mission.MissionManager _missionManager;

        private void UpdateTacticalPacing()
        {
            if (_cachedEnemies == null || _cachedEnemies.Length == 0)
                return;

            // Once the mission is over (completed/failed) the director must stop ordering
            // new attacks: the player is already locked out of movement and weapons.
            if (!_missionManager)
                _missionManager = FindAnyObjectByType<MobileTacticalFPS.Mission.MissionManager>();
            if (_missionManager && _missionManager.State != MobileTacticalFPS.Mission.MissionState.InProgress)
            {
                ClearAllAttackSlots();
                return;
            }

            // Filter to alive soldiers
            _aliveEnemiesBuffer.Clear();
            for (int i = 0; i < _cachedEnemies.Length; i++)
            {
                EnemySoldierAI enemy = _cachedEnemies[i];
                if (enemy && !enemy.IsDefeated)
                    _aliveEnemiesBuffer.Add(enemy);
            }

            if (_aliveEnemiesBuffer.Count == 0)
                return;

            // Get player position
            Vector3 playerPos = target ? target.position : Vector3.zero;

            // Sort by priority: soldiers actually in Attack state with line of sight and in
            // range come first (so hidden/far guards can never park on the slots), then
            // alerted, then nearest to the player.
            _aliveEnemiesBuffer.Sort((a, b) =>
            {
                bool aEngaged = IsSlotEligible(a, playerPos);
                bool bEngaged = IsSlotEligible(b, playerPos);
                if (aEngaged != bEngaged)
                    return aEngaged ? -1 : 1;

                bool aAlerted = a.IsAlerted;
                bool bAlerted = b.IsAlerted;
                if (aAlerted != bAlerted)
                    return aAlerted ? -1 : 1;

                // Fair rotation: a soldier that has held a slot longer than maxSlotHoldSeconds
                // or is on release cooldown drops behind equally-qualified waiting soldiers,
                // so the same few men cannot monopolise or ping-pong the attack slots.
                bool aCooling = IsOnSlotCooldown(a);
                bool bCooling = IsOnSlotCooldown(b);
                if (aCooling != bCooling)
                    return aCooling ? 1 : -1;

                bool aStale = HasHeldSlotTooLong(a);
                bool bStale = HasHeldSlotTooLong(b);
                if (aStale != bStale)
                    return aStale ? 1 : -1;

                float aDist = Vector3.Distance(a.transform.position, playerPos);
                float bDist = Vector3.Distance(b.transform.position, playerPos);
                return aDist.CompareTo(bDist);
            });

            // Grant attack slots based on tactical pacing
            for (int i = 0; i < _aliveEnemiesBuffer.Count; i++)
            {
                EnemySoldierAI e = _aliveEnemiesBuffer[i];
                bool grant = i < maxSimultaneousAttackers;
                if (grant)
                {
                    e.HasAttackSlot = true;
                    _slotCooldownUntil.Remove(e);
                    if (!_slotHoldSince.ContainsKey(e))
                        _slotHoldSince[e] = Time.time;
                }
                else
                {
                    if (e.HasAttackSlot)
                    {
                        if (HasHeldSlotTooLong(e))
                            _slotCooldownUntil[e] = Time.time + SlotReleaseCooldownSeconds;
                        _slotHoldSince.Remove(e);
                    }
                    e.HasAttackSlot = false;
                }
            }

            // Prune dead / destroyed / expired entries from the hold and cooldown tables.
            if (_slotHoldSince.Count > 0)
            {
                _slotHoldOnceBuffer.Clear();
                foreach (var kv in _slotHoldSince)
                    if (kv.Key == null || kv.Key.IsDefeated) _slotHoldOnceBuffer.Add(kv.Key);
                for (int i = 0; i < _slotHoldOnceBuffer.Count; i++)
                    _slotHoldSince.Remove(_slotHoldOnceBuffer[i]);
            }
            if (_slotCooldownUntil.Count > 0)
            {
                _slotHoldOnceBuffer.Clear();
                foreach (var kv in _slotCooldownUntil)
                    if (kv.Key == null || kv.Key.IsDefeated || Time.time >= kv.Value) _slotHoldOnceBuffer.Add(kv.Key);
                for (int i = 0; i < _slotHoldOnceBuffer.Count; i++)
                    _slotCooldownUntil.Remove(_slotHoldOnceBuffer[i]);
            }

            // Handle non-stealth mode (Levels 6, 7, 9)
            if (!stealthEncounterMode)
            {
                GrantTacticalAlerts(_aliveEnemiesBuffer, playerPos);
            }
            else if (!_convoyOwnsStealthHud)
            {
                // Handle stealth mode (Level 8); convoy scenes own the HUD themselves.
                UpdateStealthHUD(_aliveEnemiesBuffer);
            }
        }

        private readonly List<EnemySoldierAI> _slotHoldOnceBuffer = new List<EnemySoldierAI>();

        private bool IsSlotEligible(EnemySoldierAI e, Vector3 playerPos)
        {
            if (e == null || !e.IsAlerted)
                return false;
            if (e.CurrentState != EnemySoldierState.Attack || !e.HasLineOfSight)
                return false;
            return Vector3.Distance(e.transform.position, playerPos) <= slotMaxRange;
        }

        private bool HasHeldSlotTooLong(EnemySoldierAI e)
        {
            return e != null && _slotHoldSince.TryGetValue(e, out float since) && Time.time - since >= maxSlotHoldSeconds;
        }

        private bool IsOnSlotCooldown(EnemySoldierAI e)
        {
            return e != null && _slotCooldownUntil.TryGetValue(e, out float until) && Time.time < until;
        }

        private void ClearAllAttackSlots()
        {
            if (_cachedEnemies != null)
            {
                for (int i = 0; i < _cachedEnemies.Length; i++)
                {
                    if (_cachedEnemies[i])
                        _cachedEnemies[i].HasAttackSlot = false;
                }
            }
            _slotHoldSince.Clear();
            _slotCooldownUntil.Clear();
        }

        private void GrantTacticalAlerts(List<EnemySoldierAI> aliveEnemies, Vector3 playerPos)
        {
            // Find enemies within engagement radius
            _nearbyEnemiesBuffer.Clear();
            for (int i = 0; i < aliveEnemies.Count; i++)
            {
                EnemySoldierAI enemy = aliveEnemies[i];
                if (enemy && Vector3.Distance(enemy.transform.position, playerPos) <= activeEngagementRadius)
                    _nearbyEnemiesBuffer.Add(enemy);
            }

            // Alert only up to maxSimultaneousAttackers nearest alive soldiers
            // Staggered gently by 0.6s-1.8s on initial wave
            if (_nearbyEnemiesBuffer.Count > 0)
            {
                // Sort by distance for staggering
                _nearbyEnemiesBuffer.Sort((a, b) =>
                {
                    float aDist = Vector3.Distance(a.transform.position, playerPos);
                    float bDist = Vector3.Distance(b.transform.position, playerPos);
                    return aDist.CompareTo(bDist);
                });

                // Alert up to maxSimultaneousAttackers with staggered delays
                int alertCount = Mathf.Min(maxSimultaneousAttackers, _nearbyEnemiesBuffer.Count);
                for (int i = 0; i < alertCount; i++)
                {
                    EnemySoldierAI candidate = _nearbyEnemiesBuffer[i];
                    if (candidate && !candidate.IsAlerted && !_pendingAlerts.Contains(candidate))
                    {
                        float staggerDelay = 0.8f + (i * 1.5f); // 0.8s, 2.3s, 3.8s, 5.3s
                        _pendingAlerts.Add(candidate);
                        StartCoroutine(AlertOne(candidate, staggerDelay));
                    }
                }
            }
        }

        private IEnumerator AlertOne(EnemySoldierAI enemy, float delay)
        {
            try
            {
                yield return new WaitForSeconds(delay);
                if (!_missionManager)
                    _missionManager = FindAnyObjectByType<MobileTacticalFPS.Mission.MissionManager>();
                if (_missionManager && _missionManager.State != MobileTacticalFPS.Mission.MissionState.InProgress)
                    yield break;
                if (enemy && !enemy.IsDefeated && target)
                    enemy.TriggerAlert(target.position);
            }
            finally
            {
                _pendingAlerts.Remove(enemy);
            }
        }

        private void UpdateStealthHUD(List<EnemySoldierAI> aliveEnemies)
        {
            if (_convoyOwnsStealthHud)
                return;
            if (!_playerHud)
                _playerHud = FindAnyObjectByType<PlayerHudController>();

            if (!_playerHud)
                return;

            // Compute max stealth detection
            float maxDetection = 0f;
            bool anyAlerted = false;
            bool isCrouching = target && target.GetComponent<PlayerMotor>() is PlayerMotor pm && pm.IsCrouching;
            string label = isCrouching ? "GİZLİ · SİPERDE" : "GİZLİ · AÇIKTA";

            for (int i = 0; i < aliveEnemies.Count; i++)
            {
                EnemySoldierAI enemy = aliveEnemies[i];
                if (enemy && enemy.StealthModeEnabled)
                {
                    maxDetection = Mathf.Max(maxDetection, enemy.StealthDetectionNormalized);
                    if (enemy.IsAlerted)
                        anyAlerted = true;
                }
            }

            // Determine label based on detection level
            if (anyAlerted)
            {
                label = "ALARM · ÇATIŞMA AKTİF";
            }
            else if (maxDetection >= 0.25f)
            {
                label = "ŞÜPHELİ · SİPERE GİR";
            }

            // Update HUD
            _playerHud.SetStealthState(true, maxDetection, anyAlerted, label);
        }
    }
}
