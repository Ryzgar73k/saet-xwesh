using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Player;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    /// <summary>
    /// Keeps a phase's soldiers physically present from scene load, while delaying
    /// their patrol until the phase begins. Trespass or damage wakes them early.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DormantEnemyGroup : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float trespassRadius = 24f;
        [Tooltip("Global alarm raised by the convoy or tower wakes this group and puts its soldiers on alert.")]
        [SerializeField] private bool respondsToAlarm = true;

        private EnemySoldierAI[] _soldiers;
        private PlayerMotor _player;
        private bool _awake;

        public bool RespondsToAlarm => respondsToAlarm;

        public void ConfigureAlarmResponse(bool responds) => respondsToAlarm = responds;

        private void Awake()
        {
            _soldiers = GetComponentsInChildren<EnemySoldierAI>(true);
            foreach (EnemySoldierAI soldier in _soldiers)
            {
                if (!soldier) continue;
                // The soldiers stay visibly present and walk their patrol route from the
                // start, but stay passive (no perception/combat) until woken below.
                soldier.enabled = true;
                soldier.SetPassivePatrol(true);
                soldier.Damaged += OnSoldierDamaged;
            }
        }

        private void Start() => _player = FindAnyObjectByType<PlayerMotor>();

        private void OnDestroy()
        {
            if (_soldiers == null) return;
            foreach (EnemySoldierAI soldier in _soldiers)
                if (soldier) soldier.Damaged -= OnSoldierDamaged;
        }

        private void Update()
        {
            if (_awake || !_player || _soldiers == null) return;
            Vector3 playerPosition = _player.transform.position;
            foreach (EnemySoldierAI soldier in _soldiers)
            {
                if (!soldier || soldier.IsDefeated) continue;
                if (MissionSequenceController.FlatDistance(playerPosition,
                    soldier.transform.position) > trespassRadius) continue;
                Awaken();
                return;
            }
        }

        private void OnSoldierDamaged(MobileTacticalFPS.Combat.DamageInfo _) => Awaken();

        public void Awaken()
        {
            if (_awake) return;
            _awake = true;
            if (_soldiers == null) return;
            foreach (EnemySoldierAI soldier in _soldiers)
                if (soldier && !soldier.IsDefeated)
                {
                    soldier.enabled = true;
                    soldier.SetPassivePatrol(false);
                }
        }

        /// <summary>Wakes the group and visibly puts its existing soldiers on alert.
        /// No new soldiers are spawned; alarm propagation stays local to the group.</summary>
        public void RaiseAlarm(Vector3 threatPosition)
        {
            if (_soldiers == null) _soldiers = GetComponentsInChildren<EnemySoldierAI>(true);
            _awake = true;
            foreach (EnemySoldierAI soldier in _soldiers)
                if (soldier && !soldier.IsDefeated)
                {
                    soldier.enabled = true;
                    soldier.SetPassivePatrol(false);
                    if (!soldier.IsAlerted)
                        soldier.TriggerLocalizedAlarm(threatPosition);
                }
        }
    }
}
