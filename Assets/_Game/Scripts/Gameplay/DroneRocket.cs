using System.Collections.Generic;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Player;
using UnityEngine;

namespace MobileTacticalFPS.Gameplay
{
    /// <summary>
    /// Slow homing explosive rocket fired by assault drones. It deliberately
    /// caps its turn rate so the player can dodge it by strafing, and it only
    /// damages the player (never fellow drones).
    /// </summary>
    [DisallowMultipleComponent]
    public class DroneRocket : MonoBehaviour
    {
        private Transform _target;
        private GameObject _owner;
        private Vector3 _velocity;
        private float _speed;
        private float _damage;
        private float _radius;
        private float _spawnTime;
        private bool _exploded;

        public void Launch(Transform target, float speed, float damage, float radius, GameObject owner)
        {
            _target = target;
            _speed = Mathf.Max(4f, speed);
            _damage = Mathf.Max(1f, damage);
            _radius = Mathf.Max(1f, radius);
            _owner = owner;
            _spawnTime = Time.time;
            _velocity = transform.forward * _speed;
        }

        private void Update()
        {
            if (_exploded)
                return;

            if (!_target)
            {
                Explode(transform.position);
                return;
            }

            if (Time.time - _spawnTime > 9f)
            {
                Explode(transform.position);
                return;
            }

            Vector3 aimPoint = _target.position + Vector3.up * 0.95f;
            Vector3 desired = (aimPoint - transform.position).sqrMagnitude > 0.01f
                ? (aimPoint - transform.position).normalized * _speed
                : _velocity;

            _velocity = Vector3.Lerp(_velocity, desired, 1f - Mathf.Exp(-2.4f * Time.deltaTime));
            if (_velocity.sqrMagnitude < 0.01f)
                return;

            Vector3 direction = _velocity.normalized;
            float step = _velocity.magnitude * Time.deltaTime;

            if (Physics.SphereCast(transform.position, 0.18f, direction, out RaycastHit hit, step + 0.2f,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                if (!_owner || !hit.collider.transform.IsChildOf(_owner.transform))
                {
                    Explode(hit.point);
                    return;
                }
            }

            transform.position += _velocity * Time.deltaTime;
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

            if ((aimPoint - transform.position).sqrMagnitude < 1.1f * 1.1f)
                Explode(transform.position);
        }

        private void Explode(Vector3 point)
        {
            if (_exploded)
                return;
            _exploded = true;

            HashSet<HealthComponent> damaged = new HashSet<HealthComponent>();
            Collider[] hits = Physics.OverlapSphere(point, _radius, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider col in hits)
            {
                if (!col)
                    continue;

                PlayerMotor motor = col.GetComponentInParent<PlayerMotor>();
                if (!motor)
                    continue;

                HealthComponent health = motor.GetComponent<HealthComponent>();
                if (!health || !damaged.Add(health))
                    continue;

                health.TakeDamage(new DamageInfo
                {
                    Amount = _damage,
                    HitPoint = point,
                    HitNormal = Vector3.up,
                    Direction = (motor.transform.position - point).normalized,
                    Source = _owner ? _owner : gameObject,
                    Type = DamageType.Explosion
                });
            }

            if (AudioManager.Instance && AudioManager.Instance.ExplosionClip)
                AudioManager.Instance.PlayAt(AudioManager.Instance.ExplosionClip, point, 0.7f, 0.08f, 0.8f);

            Destroy(gameObject);
        }
    }
}
