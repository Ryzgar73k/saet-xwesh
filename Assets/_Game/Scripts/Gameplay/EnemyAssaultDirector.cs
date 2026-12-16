using System.Collections;
using MobileTacticalFPS.Gameplay;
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
        [SerializeField, Range(1, 8)] private int maxSimultaneousAttackers = 4;
        [SerializeField] private bool stealthEncounterMode = false;
        [SerializeField, Min(0.2f)] private float slotRefreshInterval = 0.55f;
        [SerializeField, Min(10f)] private float activeEngagementRadius = 75f;

        public static EnemyAssaultDirector ActiveInstance { get; private set; }

        private EnemySoldierAI[] _cachedEnemies;
        private float _nextRefreshTime;
        private int _initialWaveCount;
        private float _initialWaveTimer;

        private void OnEnable()
        {
            ActiveInstance = this;
        }

        private void OnDisable()
        {
            if (ActiveInstance == this)
                ActiveInstance = null;
        }

        private void Start()
        {
            if (!target)
            {
                PlayerMotor motor = FindAnyObjectByType<PlayerMotor>();
                if (motor)
                    target = motor.transform;
            }

            // Cache enemies once at start
            RefreshEnemyCache();

            // Start tactical coordinator loop
            StartCoroutine(TacticalCoordinatorRoutine());
        }

        private void RefreshEnemyCache()
        {
            _cachedEnemies = FindObjectsByType<EnemySoldierAI>(FindObjectsInactive.Exclude);
        }

        private IEnumerator TacticalCoordinatorRoutine()
        {
            while (true)
            {
                yield return null;

                // Refresh cache periodically to handle new spawns/deaths
                if (_cachedEnemies == null || _cachedEnemies.Length == 0 || Time.frameCount % 60 == 0)
                {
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
            var aliveEnemies = new System.Collections.Generic.List<EnemySoldierAI>();
            foreach (var enemy in _cachedEnemies)
            {
                if (enemy && !enemy.IsDefeated)
                    aliveEnemies.Add(enemy);
            }

            if (aliveEnemies.Count == 0)
                return;

            // Get player position
            Vector3 playerPos = target ? target.position : Vector3.zero;

            // Sort by priority: already-alerted with LOS first, then nearest distance to player
            aliveEnemies.Sort((a, b) =>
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
            for (int i = 0; i < aliveEnemies.Count; i++)
            {
                if (i < maxSimultaneousAttackers)
                {
                    aliveEnemies[i].HasAttackSlot = true;
                }
                else
                {
                    aliveEnemies[i].HasAttackSlot = false;
                }
            }

            // Handle non-stealth mode (Levels 6, 7, 9)
            if (!stealthEncounterMode)
            {
                GrantTacticalAlerts(aliveEnemies, playerPos);
            }
            else
            {
                // Handle stealth mode (Level 8)
                UpdateStealthHUD(aliveEnemies);
            }
        }

        private void GrantTacticalAlerts(System.Collections.Generic.List<EnemySoldierAI> aliveEnemies, Vector3 playerPos)
        {
            // Find enemies within engagement radius
            var nearbyEnemies = new System.Collections.Generic.List<EnemySoldierAI>();
            foreach (var enemy in aliveEnemies)
            {
                if (enemy && Vector3.Distance(enemy.transform.position, playerPos) <= activeEngagementRadius)
                    nearbyEnemies.Add(enemy);
            }

            // Alert only up to maxSimultaneousAttackers nearest alive soldiers
            // Staggered gently by 0.6s-1.8s on initial wave
            if (nearbyEnemies.Count > 0)
            {
                // Sort by distance for staggering
                nearbyEnemies.Sort((a, b) =>
                {
                    float aDist = Vector3.Distance(a.transform.position, playerPos);
                    float bDist = Vector3.Distance(b.transform.position, playerPos);
                    return aDist.CompareTo(bDist);
                });

                // Alert up to maxSimultaneousAttackers with staggered delays
                int alertCount = Mathf.Min(maxSimultaneousAttackers, nearbyEnemies.Count);
                for (int i = 0; i < alertCount; i++)
                {
                    if (nearbyEnemies[i] && !nearbyEnemies[i].IsAlerted)
                    {
                        float staggerDelay = 0.6f + (i * 1.2f); // 0.6s, 1.8s, 3.0s, etc.
                        StartCoroutine(AlertOne(nearbyEnemies[i], staggerDelay));
                    }
                }
            }
        }

        private IEnumerator AlertOne(EnemySoldierAI enemy, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (enemy && target)
                enemy.TriggerAlert(target.position);
        }

        private void UpdateStealthHUD(System.Collections.Generic.List<EnemySoldierAI> aliveEnemies)
        {
            // Find MissionHudController and PlayerHudController
            MissionHudController missionHud = FindAnyObjectByType<MissionHudController>();
            PlayerHudController playerHud = FindAnyObjectByType<PlayerHudController>();

            if (!missionHud && !playerHud)
                return;

            // Compute max stealth detection
            float maxDetection = 0f;
            bool anyAlerted = false;
            string label = "GİZLİ";

            foreach (var enemy in aliveEnemies)
            {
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
            if (playerHud)
                playerHud.SetStealthState(true, maxDetection, anyAlerted, label);

            // Update capture progress if applicable
            if (missionHud)
            {
                HangarCaptureZone captureZone = FindAnyObjectByType<HangarCaptureZone>();
                if (captureZone && captureZone.enabled)
                {
                    missionHud.SetCaptureProgress(captureZone.enabled, captureZone.CaptureProgress, captureZone.CaptureStatusText);
                }
            }
        }
    }
}
