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

        private EnemySoldierAI[] _soldiers;
        private PlayerMotor _player;
        private bool _awake;

        private void Awake()
        {
            _soldiers = GetComponentsInChildren<EnemySoldierAI>(true);
            foreach (EnemySoldierAI soldier in _soldiers)
            {
                if (!soldier) continue;
                soldier.enabled = false;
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
                if (soldier && !soldier.IsDefeated) soldier.enabled = true;
        }
    }
}
