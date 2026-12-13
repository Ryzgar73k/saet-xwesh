using System.Collections;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Player;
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

        private void Start()
        {
            if (!target)
            {
                PlayerMotor motor = FindAnyObjectByType<PlayerMotor>();
                if (motor)
                    target = motor.transform;
            }

            StartCoroutine(AlertRoutine());
        }

        private IEnumerator AlertRoutine()
        {
            EnemySoldierAI[] enemies = FindObjectsByType<EnemySoldierAI>(FindObjectsSortMode.None);
            foreach (EnemySoldierAI enemy in enemies)
            {
                if (!enemy)
                    continue;

                float delay = Random.Range(minAlertDelay, Mathf.Max(minAlertDelay, maxAlertDelay));
                StartCoroutine(AlertOne(enemy, delay));
            }

            if (!keepAlerting)
                yield break;

            while (true)
            {
                yield return new WaitForSeconds(reAlertInterval);
                if (!target)
                    continue;

                foreach (EnemySoldierAI enemy in enemies)
                {
                    if (enemy && !enemy.IsDefeated)
                        enemy.TriggerAlert(target.position);
                }
            }
        }

        private IEnumerator AlertOne(EnemySoldierAI enemy, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (enemy && target)
                enemy.TriggerAlert(target.position);
        }
    }
}
