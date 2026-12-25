using System;
using UnityEngine;

namespace MobileTacticalFPS.Combat
{
    [DisallowMultipleComponent]
    public class HealthComponent : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] private float maxHealth = 100f;

        [Header("Regeneration (CoD-style)")]
        [Tooltip("When enabled, health starts coming back after regenDelaySeconds without taking damage.")]
        [SerializeField] private bool regenEnabled = true;
        [Tooltip("Seconds without damage before regeneration starts.")]
        [SerializeField, Min(0f)] private float regenDelaySeconds = 5f;
        [Tooltip("Health restored per second once regeneration is active.")]
        [SerializeField, Min(0.1f)] private float regenPerSecond = 14f;

        private float _currentHealth;
        private float _lastDamageTime = -999f;

        public float MaxHealth => maxHealth;
        public float CurrentHealth => _currentHealth;
        public float HealthNormalized => maxHealth > 0f ? Mathf.Clamp01(_currentHealth / maxHealth) : 0f;
        public bool IsDead { get; private set; }
        public bool IsRegenerating { get; private set; }

        public event Action<DamageInfo, float> OnDamaged;
        public event Action<DamageInfo> OnDied;
        /// <summary>Raised whenever health increases through regeneration (new value).</summary>
        public event Action<float> OnHealed;

        private void Awake()
        {
            _currentHealth = maxHealth;
            IsDead = false;
            IsRegenerating = false;
        }

        private void Update()
        {
            if (!regenEnabled || IsDead)
                return;

            if (_currentHealth >= maxHealth || Time.time - _lastDamageTime < regenDelaySeconds)
            {
                IsRegenerating = false;
                return;
            }

            IsRegenerating = true;
            float before = _currentHealth;
            _currentHealth = Mathf.Min(maxHealth, _currentHealth + regenPerSecond * Time.deltaTime);
            if (_currentHealth > before)
                OnHealed?.Invoke(_currentHealth);
        }

        public void TakeDamage(DamageInfo damage)
        {
            if (IsDead || !(damage.Amount > 0f))
                return;

            _currentHealth = Mathf.Max(0f, _currentHealth - damage.Amount);
            _lastDamageTime = Time.time;
            IsRegenerating = false;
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
            IsRegenerating = false;
            _lastDamageTime = -999f;
        }
    }
}
