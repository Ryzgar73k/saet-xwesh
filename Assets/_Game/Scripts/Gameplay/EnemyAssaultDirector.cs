using System.Collections;
using System.Collections.Generic;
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
        [SerializeField, Range(1, 8)] private int maxSimultaneousAttackers = 4;
        [SerializeField] private bool stealthEncounterMode = false;
        [SerializeField, Min(0.2f)] private float slotRefreshInterval = 0.55f;
        [SerializeField, Min(10f)] private float activeEngagementRadius = 75f;

        public static EnemyAssaultDirector ActiveInstance { get; private set; }

        private EnemySoldierAI[] _cachedEnemies;
        private PlayerHudController _playerHud;
        private readonly HashSet<EnemySoldierAI> _pendingAlerts = new HashSet<EnemySoldierAI>();
        private readonly List<EnemySoldierAI> _aliveEnemiesBuffer = new List<EnemySoldierAI>();
        private readonly List<EnemySoldierAI> _nearbyEnemiesBuffer = new List<EnemySoldierAI>();
        private float _stealthHudTimer;

        private const float StealthHudUpdateInterval = 0.12f;

        private void OnEnable()
        {
            ActiveInstance = this;
        }

        private void OnDisable()
        {
            if (ActiveInstance == this)
                ActiveInstance = null;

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

            // Cache enemies once at start
            RefreshEnemyCache();

            // Start tactical coordinator loop
            StartCoroutine(TacticalCoordinatorRoutine());
        }

        private void Update()
        {
            if (!stealthEncounterMode)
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

        private void UpdateTacticalPacing()
        {
            if (_cachedEnemies == null || _cachedEnemies.Length == 0)
                return;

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

            // Sort by priority: already-alerted with LOS first, then nearest distance to player
            _aliveEnemiesBuffer.Sort((a, b) =>
            {
                bool aAlerted = a.IsAlerted;
                bool bAlerted = b.IsAlerted;
                float aDist = Vector3.Distance(a.transform.position, playerPos);
                float bDist = Vector3.Distance(b.transform.position, playerPos);

                // Priority 1: Already alerted soldiers
                if (aAlerted != bAlerted)
                    return bAlerted ? 1 : -1;

                // Priority 2: Soldiers with line of sight (if both alerted)
                if (aAlerted && bAlerted && a.HasLineOfSight != b.HasLineOfSight)
                    return a.HasLineOfSight ? -1 : 1;

                // Priority 3: Distance to player
                return aDist.CompareTo(bDist);
            });

            // Grant attack slots based on tactical pacing
            for (int i = 0; i < _aliveEnemiesBuffer.Count; i++)
            {
                _aliveEnemiesBuffer[i].HasAttackSlot = i < maxSimultaneousAttackers;
            }

            // Handle non-stealth mode (Levels 6, 7, 9)
            if (!stealthEncounterMode)
            {
                GrantTacticalAlerts(_aliveEnemiesBuffer, playerPos);
            }
            else
            {
                // Handle stealth mode (Level 8)
                UpdateStealthHUD(_aliveEnemiesBuffer);
            }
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
                        float staggerDelay = 0.6f + (i * 1.2f); // 0.6s, 1.8s, 3.0s, etc.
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
            if (!_playerHud)
                _playerHud = FindAnyObjectByType<PlayerHudController>();

            if (!_playerHud)
                return;

            // Compute max stealth detection
            float maxDetection = 0f;
            bool anyAlerted = false;
            string label = "GİZLİ";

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
                label = "ALARMDA";
            }
            else if (maxDetection >= 0.75f)
            {
                label = "ŞÜPHELİ";
            }
            else if (maxDetection >= 0.25f)
            {
                label = "GİZLİ (ŞÜPHE)";
            }

            // Update HUD
            _playerHud.SetStealthState(true, maxDetection, anyAlerted, label);
        }
    }
}
