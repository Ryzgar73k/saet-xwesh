using System.Collections;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.UI;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    /// <summary>
    /// Holds optional pre-placed alarm reinforcement soldiers inactive during clean stealth.
    /// When the shared alarm fires, deploys them after a short tactical delay without
    /// altering clean-stealth patrol counts or waking extraction guards.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AlarmReinforcementController : MonoBehaviour
    {
        [SerializeField] private GameObject[] reinforcementSoldiers;
        [SerializeField, Min(0f)] private float deployDelaySeconds = 2.2f;
        [SerializeField] private string alarmGroupId = "L01_Reinforcements";
        [SerializeField, Min(1f)] private float reinforcementMaxHealth = 75f;
        [SerializeField, Min(1f)] private float reinforcementDamagePerShot = 5.5f;
        [SerializeField, Min(0.2f)] private float reinforcementBurstCooldown = 1.65f;

        private bool _deployQueued;
        private Coroutine _deployRoutine;
        private MissionPresentationController _presentation;

        public bool ReinforcementsDeployed { get; private set; }
        public int DeployedCount { get; private set; }
        public int ConfiguredCount => reinforcementSoldiers != null ? reinforcementSoldiers.Length : 0;

        public void Configure(GameObject[] soldiers, float delaySeconds = 2.2f)
        {
            reinforcementSoldiers = soldiers;
            deployDelaySeconds = Mathf.Max(0f, delaySeconds);
            DeactivateAll();
        }

        private void Awake()
        {
            _presentation = GetComponent<MissionPresentationController>();
            if (!ReinforcementsDeployed)
                DeactivateAll();
        }

        private void DeactivateAll()
        {
            if (reinforcementSoldiers == null) return;
            foreach (GameObject go in reinforcementSoldiers)
                if (go) go.SetActive(false);
        }

        public void DeployReinforcements(Vector3 threatPosition)
        {
            if (_deployQueued || ReinforcementsDeployed) return;
            if (reinforcementSoldiers == null || reinforcementSoldiers.Length == 0) return;
            _deployQueued = true;
            _deployRoutine = StartCoroutine(DeployAfterDelay(threatPosition));
        }

        private IEnumerator DeployAfterDelay(Vector3 threatPosition)
        {
            if (deployDelaySeconds > 0f)
                yield return new WaitForSeconds(deployDelaySeconds);

            int count = 0;
            foreach (GameObject go in reinforcementSoldiers)
            {
                if (!go) continue;
                go.SetActive(true);
                EnemySoldierAI ai = go.GetComponent<EnemySoldierAI>();
                if (ai)
                {
                    ai.SetAlarmGroupId(alarmGroupId);
                    ai.ActivateAsReinforcement(threatPosition);
                }
                count++;
            }
            DeployedCount = count;
            ReinforcementsDeployed = count > 0;
            _deployRoutine = null;

            if (ReinforcementsDeployed)
            {
                if (!_presentation) _presentation = GetComponent<MissionPresentationController>();
                _presentation?.Announce("Komuta: Alarm üzerine doğudan takviye birlik yaklaşıyor!", 5f);
                _presentation?.ShowThreat(1f, "ALARM · TAKVİYE BİRLİK GELİYOR", 4f);
            }
        }
    }
}
