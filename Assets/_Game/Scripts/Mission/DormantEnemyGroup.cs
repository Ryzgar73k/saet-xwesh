using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Player;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    /// <summary>
    /// Coordinates a phase's resident soldiers. They are alive and use their real
    /// perception from scene load (detection range, field of view, proximity and line
    /// of sight); this component only handles phase activation and the shared alarm.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DormantEnemyGroup : MonoBehaviour
    {
        [Tooltip("Global alarm raised by the convoy or tower puts this group on alert as well.")]
        [SerializeField] private bool respondsToAlarm = true;
        [SerializeField] private string alarmGroupId;

        private EnemySoldierAI[] _soldiers;
        private bool _awake;

        public bool RespondsToAlarm => respondsToAlarm;
        public bool IsAwake => _awake;

        public void ConfigureAlarmResponse(bool responds) => respondsToAlarm = responds;

        private void Awake()
        {
            if (string.IsNullOrEmpty(alarmGroupId)) alarmGroupId = gameObject.name;
            _soldiers = GetComponentsInChildren<EnemySoldierAI>(true);
            foreach (EnemySoldierAI soldier in _soldiers)
                if (soldier)
                {
                    soldier.enabled = true;
                    soldier.SetAlarmGroupId(alarmGroupId);
                }
        }

        public void Awaken()
        {
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
            _awake = true;
            if (_soldiers == null) _soldiers = GetComponentsInChildren<EnemySoldierAI>(true);
            // The counterattack must advance after a quiet detonation, even when
            // its patrol begins beyond ordinary sight range.
            PlayerMotor player = respondsToAlarm ? FindAnyObjectByType<PlayerMotor>() : null;
            foreach (EnemySoldierAI soldier in _soldiers)
                if (soldier && !soldier.IsDefeated)
                {
                    soldier.enabled = true;
                    if (player && !soldier.IsAlerted)
                        soldier.TriggerAlert(player.transform.position);
                }
        }

        /// <summary>Puts the group's existing soldiers on the shared alarm with a command
        /// alert that does not propagate locally, so an alarm never bleeds into a
        /// neighbouring group. No new soldiers are spawned.</summary>
        public void RaiseAlarm(Vector3 threatPosition)
        {
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
            if (_soldiers == null) _soldiers = GetComponentsInChildren<EnemySoldierAI>(true);
            _awake = true;
            foreach (EnemySoldierAI soldier in _soldiers)
                if (soldier && !soldier.IsDefeated)
                {
                    soldier.enabled = true;
                    if (!soldier.IsAlerted)
                        soldier.TriggerAlert(threatPosition);
                }
        }
    }
}
