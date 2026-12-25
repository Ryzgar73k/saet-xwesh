using System.Collections.Generic;
using FpsGame.Gameplay;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Combat;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.VFX;
using UnityEngine;

namespace MobileTacticalFPS.Weapons
{
    /// <summary>
    /// Ballistic RPG-7 projectile with continuous SphereCast collision detection
    /// (prevents tunneling through moving vehicles), smoke trail, explosion VFX/SFX,
    /// area damage (IDamageable), vehicle blast impulse, and camera shake.
    /// </summary>
    [DisallowMultipleComponent]
    public class RocketProjectile : MonoBehaviour
    {
        private static readonly HashSet<RocketProjectile> ActiveRockets = new HashSet<RocketProjectile>();
        public static int ActiveCount => ActiveRockets.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveRockets.Clear();
        }

        [SerializeField] private float collisionRadius = 0.18f;
        [SerializeField] private float maxLifetime = 6f;

        private Vector3 _velocity;
        private float _gravityDrop = 2.4f;
        private float _explosionRadius = 8f;
        private float _explosionDamage = 120f;
        private float _explosionForce = 12f;
        private float _explosionUpward = 11f;
        private float _spawnTime;
        private Transform _ownerRoot;
        private GameObject _explosionVfxPrefab;
        private AudioClip _explosionClip;
        private LayerMask _hitMask = ~0;
        private bool _detonated;
        private ConvoyVehicle[] _vehicles = System.Array.Empty<ConvoyVehicle>();

        public event System.Action<DamageInfo> HitConfirmed;

        private void OnEnable()
        {
            ActiveRockets.Add(this);
        }

        private void OnDisable()
        {
            ActiveRockets.Remove(this);
        }

        public void Launch(
            Vector3 direction,
            float speed,
            float gravityDrop,
            float explosionRadius,
            float explosionDamage,
            float explosionForce,
            float explosionUpward,
            Transform ownerRoot,
            LayerMask hitMask,
            GameObject explosionVfxPrefab,
            AudioClip explosionClip,
            float maxRange = 0f)
        {
            _velocity = direction.normalized * Mathf.Max(5f, speed);
            _gravityDrop = Mathf.Max(0f, gravityDrop);
            _explosionRadius = Mathf.Max(0.5f, explosionRadius);
            _explosionDamage = Mathf.Max(1f, explosionDamage);
            _explosionForce = Mathf.Max(0f, explosionForce);
            _explosionUpward = Mathf.Max(0f, explosionUpward);
            _ownerRoot = ownerRoot;
            _hitMask = hitMask;
            _explosionVfxPrefab = explosionVfxPrefab;
            _explosionClip = explosionClip;
            _spawnTime = Time.time;
            if (maxRange > 0.5f)
                maxLifetime = Mathf.Clamp(maxRange / Mathf.Max(5f, speed) + 0.35f, 1f, 12f);
            _vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude);

            if (_velocity.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
        }

        private void Update()
        {
            if (_detonated)
                return;

            if (Time.time - _spawnTime >= maxLifetime)
            {
                Detonate(transform.position, Vector3.up);
                return;
            }

            float dt = Time.deltaTime;
            _velocity.y -= _gravityDrop * dt;

            Vector3 step = _velocity * dt;
            float dist = step.magnitude;
            if (dist > 0.0001f)
            {
                Vector3 dir = step / dist;
                if (_velocity.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

                int rayMask = _hitMask & ~Physics.IgnoreRaycastLayer;
                Vector3 prevPos = transform.position;
                RaycastHit[] hits = Physics.SphereCastAll(prevPos, collisionRadius, dir, dist, rayMask, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                foreach (RaycastHit hit in hits)
                {
                    if (!hit.collider)
                        continue;
                    if (_ownerRoot && hit.collider.transform.IsChildOf(_ownerRoot))
                        continue;

                    Detonate(hit.point, hit.normal);
                    return;
                }

                Vector3 nextPos = prevPos + step;
                transform.position = nextPos;

                // Convoy vehicles may carry no colliders (their hulls are visual only),
                // so a rocket would otherwise sail through them and detonate on the
                // ground behind, dealing only splash damage. Treat the visible hull as
                // a hit proxy along the swept segment so a fast rocket cannot tunnel through.
                if (TryHitVehicleHull(prevPos, nextPos, dir, dist, out Vector3 hullHitPoint))
                {
                    transform.position = hullHitPoint;
                    Detonate(hullHitPoint, -dir);
                    return;
                }
            }
        }

        private bool TryHitVehicleHull(Vector3 startPoint, Vector3 endPoint, Vector3 dir, float stepDist, out Vector3 hitPoint)
        {
            hitPoint = endPoint;
            if (_vehicles.Length == 0)
                return false;

            Ray segmentRay = new Ray(startPoint, dir);
            foreach (ConvoyVehicle vehicle in _vehicles)
            {
                if (!vehicle || vehicle.IsHitByBlast || vehicle.HasEscaped)
                    continue;

                if (!TryGetHullBounds(vehicle, out Bounds hull))
                    continue;

                // Expand by the projectile radius so a near-miss grazes the hull.
                hull.Expand(collisionRadius * 2f);
                if (hull.Contains(endPoint))
                {
                    hitPoint = endPoint;
                    return true;
                }
                if (hull.IntersectRay(segmentRay, out float hitDist) && hitDist >= 0f && hitDist <= stepDist)
                {
                    hitPoint = startPoint + dir * hitDist;
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetHullBounds(ConvoyVehicle vehicle, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Renderer renderer in vehicle.GetComponentsInChildren<Renderer>())
            {
                if (!renderer || !renderer.enabled)
                    continue;
                if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
                    continue;
                string rName = renderer.name;
                if (rName.StartsWith("Headlight_") || rName.StartsWith("Taillight_"))
                    continue;

                if (!found)
                {
                    bounds = renderer.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return found;
        }

        public void Detonate(Vector3 point, Vector3 normal)
        {
            if (_detonated)
                return;
            _detonated = true;

            // 1. Apply damage & impulse to all ConvoyVehicles using collider distance
            HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();
            ConvoyVehicle[] vehicles = FindObjectsByType<ConvoyVehicle>(FindObjectsInactive.Exclude);
            foreach (ConvoyVehicle vehicle in vehicles)
            {
                if (!vehicle)
                    continue;

                float dist = vehicle.DistanceToPoint(point);
                if (dist > _explosionRadius)
                    continue;

                float falloff = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(1f - dist / _explosionRadius));
                GameObject vehicleGo = vehicle.gameObject;
                DamageInfo dmg = new DamageInfo
                {
                    Amount = _explosionDamage * falloff,
                    HitPoint = point,
                    HitNormal = normal,
                    Direction = (vehicle.transform.position - point).normalized,
                    Source = _ownerRoot ? _ownerRoot.gameObject : gameObject,
                    Type = DamageType.Rocket,
                    Victim = vehicleGo,
                    VictimWasDead = vehicle.IsHitByBlast || vehicle.HasEscaped
                };

                vehicle.TakeDamage(dmg);
                damagedTargets.Add(vehicle);
                if (!dmg.VictimWasDead)
                    HitConfirmed?.Invoke(dmg);
            }

            // 2. Any non-vehicle IDamageable or loose Rigidbody within explosionRadius
            Collider[] cols = Physics.OverlapSphere(point, _explosionRadius, _hitMask, QueryTriggerInteraction.Ignore);
            HashSet<Rigidbody> pushedBodies = new HashSet<Rigidbody>();
            foreach (Collider col in cols)
            {
                if (!col)
                    continue;

                // Never damage, push or stagger the shooter with their own rocket.
                if (_ownerRoot && col.transform.IsChildOf(_ownerRoot))
                    continue;

                IDamageable dmgTarget = col.GetComponentInParent<IDamageable>();
                if (dmgTarget != null && damagedTargets.Add(dmgTarget))
                {
                    Component victimComp = dmgTarget as Component;
                    GameObject victimGo = victimComp ? victimComp.gameObject : col.gameObject;
                    bool wasDead = false;
                    HealthComponent victimHealth = victimComp ? victimComp.GetComponentInParent<HealthComponent>() : null;
                    if (victimHealth)
                        wasDead = victimHealth.IsDead;
                    float dist = Vector3.Distance(point, col.bounds.ClosestPoint(point));
                    float radius = Mathf.Max(0.01f, _explosionRadius);
                    float falloff = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(1f - dist / radius));
                    DamageInfo dmg = new DamageInfo
                    {
                        Amount = _explosionDamage * falloff,
                        HitPoint = point,
                        HitNormal = normal,
                        Direction = (col.transform.position - point).normalized,
                        Source = _ownerRoot ? _ownerRoot.gameObject : gameObject,
                        Type = DamageType.Rocket,
                        Victim = victimGo,
                        VictimWasDead = wasDead
                    };
                    dmgTarget.TakeDamage(dmg);
                    if (!wasDead)
                        HitConfirmed?.Invoke(dmg);
                }

                Rigidbody rb = col.attachedRigidbody;
                if (rb && !rb.isKinematic && pushedBodies.Add(rb) && !col.GetComponentInParent<ConvoyVehicle>())
                {
                    rb.AddExplosionForce(_explosionForce, point, _explosionRadius, 1.5f, ForceMode.VelocityChange);
                }
            }

            // 3. VFX, SFX, and Camera Shake
            if (_explosionVfxPrefab)
                Instantiate(_explosionVfxPrefab, point + normal * 0.1f, Quaternion.identity);

            ImpactVfxSpawner.SpawnBlastShockwave(point, _explosionRadius * 1.15f);
            if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, 4.0f, _hitMask, QueryTriggerInteraction.Ignore))
                ImpactVfxSpawner.SpawnBlastScorch(point, Mathf.Clamp(_explosionRadius * 0.6f, 2.4f, 4.5f));

            AudioManager audio = AudioManager.Instance;
            AudioClip clip = _explosionClip ? _explosionClip : (audio ? audio.ExplosionClip : null);
            if (audio && clip)
                audio.PlayAt(clip, point, 1f, 0.05f, 0.75f);

            CameraModeController camCtrl = _ownerRoot
                ? _ownerRoot.GetComponent<CameraModeController>()
                : FindAnyObjectByType<CameraModeController>();
            if (camCtrl)
            {
                float playerDist = Vector3.Distance(camCtrl.transform.position, point);
                float shakeScale = Mathf.Clamp01(1f - playerDist / (_explosionRadius * 7f));
                camCtrl.AddExplosionShake(0.45f * Mathf.Max(0.25f, shakeScale), 0.35f);
            }

            Destroy(gameObject);
        }
    }
}
