using System;
using UnityEngine;

namespace MobileTacticalFPS.Combat
{
    [DisallowMultipleComponent]
    public class HealthComponent : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] private float maxHealth = 100f;

        private float _currentHealth;

        public float MaxHealth => maxHealth;
        public float CurrentHealth => _currentHealth;
        public float HealthNormalized => maxHealth > 0f ? Mathf.Clamp01(_currentHealth / maxHealth) : 0f;
        public bool IsDead { get; private set; }

        public event Action<DamageInfo, float> OnDamaged;
        public event Action<DamageInfo> OnDied;

        private void Awake()
        {
            _currentHealth = maxHealth;
            IsDead = false;
        }

        public void TakeDamage(DamageInfo damage)
        {
            if (IsDead || damage.Amount <= 0f)
                return;

            _currentHealth = Mathf.Max(0f, _currentHealth - damage.Amount);
            OnDamaged?.Invoke(damage, _currentHealth);

            if (_currentHealth <= 0f)
            {
                IsDead = true;
                OnDied?.Invoke(damage);
            }
        }

        public void ResetHealth()
        {
            _currentHealth = maxHealth;
            IsDead = false;
        }
    }
}
