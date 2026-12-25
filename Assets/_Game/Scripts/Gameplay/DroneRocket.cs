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
            float distToTarget = Vector3.Distance(transform.position, aimPoint);
            Vector3 desired;

            // Disable homing when within terminal distance for ballistic flight
            if (distToTarget > 5.5f)
            {
                Vector3 aimDirection = (aimPoint - transform.position).sqrMagnitude > 0.01f
                    ? (aimPoint - transform.position).normalized * _speed
                    : _velocity;

                // Soft homing turn rate
                _velocity = Vector3.Lerp(_velocity, aimDirection, 1f - Mathf.Exp(-1.05f * Time.deltaTime));
                desired = _velocity;
            }
            else
            {
                // Ballistic terminal flight - no more homing
                desired = _velocity;
            }

            if (desired.sqrMagnitude < 0.01f)
                return;

            Vector3 direction = desired.normalized;
            float step = desired.magnitude * Time.deltaTime;

            RaycastHit[] sphereHits = Physics.SphereCastAll(transform.position, 0.18f, direction, step + 0.2f,
                    ~Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
            if (sphereHits.Length > 0)
            {
                System.Array.Sort(sphereHits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < sphereHits.Length; i++)
                {
                    Collider hitCol = sphereHits[i].collider;
                    if (!hitCol)
                        continue;
                    if (!_owner || !hitCol.transform.IsChildOf(_owner.transform))
                    {
                        Explode(sphereHits[i].point);
                        return;
                    }
                }
            }

            transform.position += desired * Time.deltaTime;
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

            // Terminal proximity: explode when the warhead actually reaches the target.
            // The previous expression compared against 1.21 metres because a squared
            // distance was never computed, so rockets with a fast step could tunnel past.
            if (distToTarget < 1.2f || distToTarget <= step + 0.6f)
                Explode(transform.position + direction * Mathf.Min(step, distToTarget));
        }

        private void Explode(Vector3 point)
        {
            if (_exploded)
                return;
            _exploded = true;

            HashSet<HealthComponent> damaged = new HashSet<HealthComponent>();
            Collider[] hits = Physics.OverlapSphere(point, _radius, ~0, QueryTriggerInteraction.Ignore);

            // Player position for cover check
            Vector3 playerPos = Vector3.zero;
            bool hasPlayerTarget = false;
            if (_target)
            {
                PlayerMotor motor = _target.GetComponent<PlayerMotor>();
                if (motor)
                {
                    playerPos = motor.transform.position;
                    hasPlayerTarget = true;
                }
            }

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

                // Check for cover between explosion and player
                float damageMultiplier = 1f;
                if (hasPlayerTarget)
                {
                    // Raycast from explosion to player position
                    Vector3 explosionPos = point + Vector3.up * 0.25f;
                    Vector3 playerEyePos = playerPos + Vector3.up * 1.0f;

                    if (Physics.Linecast(explosionPos, playerEyePos, out RaycastHit coverHit, ~0, QueryTriggerInteraction.Ignore))
                    {
                        // Check if the hit is a solid obstacle (not player or owner)
                        Transform hitTransform = coverHit.collider.transform;
                        if (!hitTransform.IsChildOf(motor.transform) && (!_owner || !hitTransform.IsChildOf(_owner.transform)))
                        {
                            // Solid obstacle between blast and player - reduce damage
                            damageMultiplier = 0.2f;
                        }
                    }
                }

                health.TakeDamage(new DamageInfo
                {
                    Amount = _damage * damageMultiplier,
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
