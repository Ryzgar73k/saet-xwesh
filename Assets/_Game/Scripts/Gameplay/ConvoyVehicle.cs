using System;
using UnityEngine;

namespace FpsGame.Gameplay
{
    /// <summary>
    /// Drives one convoy vehicle along a <see cref="ConvoyWaypointPath"/>.
    ///
    /// While untouched the vehicle follows its path kinematically (Rigidbody
    /// stays kinematic and is moved/rotated by this component). When a mine
    /// explodes nearby, <see cref="ApplyBlastImpulse"/> is called: the rig is
    /// turned into a normal dynamic Rigidbody, the path follow stops and the
    /// vehicle is tipped/slid outwards. The vehicle is never destroyed or hidden,
    /// so <c>SpawnSelection.convoyTarget</c> and other scene references stay valid.
    /// A vehicle can only be knocked out once (<see cref="IsHitByBlast"/>), but a
    /// knocked-out vehicle still collides with the others: a crash transfers part
    /// of its momentum and can knock a second vehicle out of the convoy.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public class ConvoyVehicle : MonoBehaviour
    {
        [Header("Path")]
        [Tooltip("Path followed by this vehicle. Falls back to a parent or scene path if left empty.")]
        [SerializeField] private ConvoyWaypointPath waypointPath;

        [Tooltip("Driving speed along the path in meters per second.")]
        [SerializeField, Min(0f)] private float moveSpeed = 5f;

        [Tooltip("How fast the vehicle can turn towards the next waypoint, in degrees per second.")]
        [SerializeField, Min(1f)] private float turnSpeed = 80f;

        [Tooltip("Distance at which a waypoint counts as reached and the vehicle targets the next one.")]
        [SerializeField, Min(0.1f)] private float waypointReachThreshold = 1.5f;

        [Tooltip("Vertical offset above the ground raycast hit the vehicle body is placed at.")]
        [SerializeField] private float groundSnapOffset = 0.05f;

        [Tooltip("Loop back to the first waypoint after the last one. Disable for a one-way route.")]
        [SerializeField] private bool loopPath = true;

        [Tooltip("Normalized (0-1) progress offset along the path. Above 0, the vehicle starts at this progress " +
                 "(relative to its nearest waypoint) - use it to spread the 3 Hummers out. 0 = keep the scene position.")]
        [SerializeField, Range(0f, 1f)] private float startProgressOffset = 0f;

        [Tooltip("Layers treated as drivable ground when snapping the vehicle to the surface.")]
        [SerializeField] private LayerMask groundMask = ~0;

        [Header("Body")]
        [Tooltip("Rigidbody mass used once the vehicle is knocked out. Heavy vehicles shove each other instead of bouncing like props.")]
        [SerializeField, Min(1f)] private float vehicleMass = 2500f;

        [Header("Blast Response")]
        [Tooltip("How much of the mine's blast strength actually reaches the vehicle. Tuned so a Hummer slides a few meters and can crash into its neighbour, but never flies off into the sky.")]
        [SerializeField, Range(0.02f, 1f)] private float blastResponse = 0.65f;

        [Tooltip("Hard cap on the horizontal speed a blast can give this vehicle, in m/s.")]
        [SerializeField, Min(0f)] private float maxBlastHorizontalSpeed = 8f;

        [Tooltip("Hard cap on the upward speed a blast can give this vehicle, in m/s.")]
        [SerializeField, Min(0f)] private float maxBlastVerticalSpeed = 3.4f;

        [Tooltip("Random spin strength applied when the vehicle is caught in a blast.")]
        [SerializeField, Min(0f)] private float blastTorqueStrength = 1.8f;

        [Header("Vehicle Collisions")]
        [Tooltip("Minimum relative speed (m/s) at which a knocked-out vehicle can bump another vehicle out of the convoy.")]
        [SerializeField, Min(0f)] private float ramImpactSpeed = 1.2f;

        [Tooltip("Fraction of the ramming vehicle's speed transferred to the vehicle it hits.")]
        [SerializeField, Range(0f, 1f)] private float ramMomentumTransfer = 0.7f;

        private Rigidbody _rigidbody;
        private int _waypointIndex;
        private bool _routeComplete;
        private bool _initialized;

        /// <summary>True once a blast has damaged this vehicle. One vehicle can only be hit once.</summary>
        public bool IsHitByBlast { get; private set; }

        /// <summary>Raised the moment this vehicle is hit by a blast (after physics is applied).</summary>
        public event Action<ConvoyVehicle> OnBlastHit;

        public ConvoyWaypointPath Path => waypointPath;
        public Rigidbody Body => _rigidbody;
        public int CurrentWaypointIndex => _waypointIndex;
        public bool RouteComplete => _routeComplete;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            if (_rigidbody && vehicleMass > 0f)
                _rigidbody.mass = Mathf.Max(1f, vehicleMass);
            ConfigureKinematicBody();
        }

        private void Start()
        {
            InitializePath();
            ApplyStartProgressOffset();
            SnapToGround();
            _initialized = true;
        }

        private void FixedUpdate()
        {
            if (!_initialized || IsHitByBlast || _routeComplete || !_rigidbody)
                return;

            FollowPath(Time.fixedDeltaTime);
        }

        /// <summary>
        /// Applies the blast impact once. The vehicle stops following its path,
        /// becomes a dynamic Rigidbody and is tipped/slid upwards and outwards
        /// with a little random spin. The final speed is clamped, so a Hummer
        /// never launches into the sky. Never destroys or hides the GameObject.
        /// A vehicle that is already out of the convoy is still shoved around by
        /// later blasts (no second hit is counted).
        /// </summary>
        public void ApplyBlastImpulse(Vector3 explosionOrigin, float blastRadius, float upwardImpulse, float explosionForce, float strength = 1f)
        {
            if (!_rigidbody)
                _rigidbody = GetComponent<Rigidbody>();

            float radius = Mathf.Max(0.1f, blastRadius);
            float distance = DistanceToPoint(explosionOrigin);
            float falloff = Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(1f - distance / radius));
            float scale = Mathf.Max(0f, strength) * blastResponse * falloff;

            if (IsHitByBlast)
            {
                // Already out of the convoy: only shove the wreck, never count
                // a second hit (the mission counts knocked-out vehicles).
                Shove(explosionOrigin, explosionForce * scale * 0.5f, upwardImpulse * scale * 0.5f);
                return;
            }

            if (!_rigidbody)
            {
                Debug.LogWarning($"[ConvoyVehicle] '{name}' has no Rigidbody; blast impulse skipped.", this);
                IsHitByBlast = true;
                _routeComplete = true;
                OnBlastHit?.Invoke(this);
                return;
            }

            IsHitByBlast = true;
            _routeComplete = true;
            MakeDynamic();

            Shove(explosionOrigin, explosionForce * scale, upwardImpulse * scale);
            AddRandomTorque();

            OnBlastHit?.Invoke(this);
        }

        /// <summary>
        /// Called by another convoy vehicle that crashed into this one. The hit
        /// vehicle is knocked out of the convoy and pushed away from the contact
        /// point with a fraction of the ramming speed. Never destroys the rig.
        /// </summary>
        public void ApplyRamImpact(Vector3 contactPoint, Vector3 incomingVelocity)
        {
            if (IsHitByBlast)
                return;

            if (!_rigidbody)
                _rigidbody = GetComponent<Rigidbody>();

            if (!_rigidbody)
                return;

            IsHitByBlast = true;
            _routeComplete = true;
            MakeDynamic();

            Vector3 away = transform.position - contactPoint;
            away.y = 0f;

            if (away.sqrMagnitude < 0.0001f)
            {
                away = new Vector3(-incomingVelocity.x, 0f, -incomingVelocity.z);
            }

            away = away.sqrMagnitude > 0.0001f ? away.normalized : transform.forward;

            float speed = Mathf.Min(incomingVelocity.magnitude * ramMomentumTransfer, maxBlastHorizontalSpeed);
            float lift = Mathf.Min(speed * 0.35f, maxBlastVerticalSpeed * 0.6f);

            _rigidbody.linearVelocity = away * speed + Vector3.up * lift;
            AddRandomTorque();

            OnBlastHit?.Invoke(this);
        }

        private void OnCollisionEnter(Collision collision)
        {
            // Only a vehicle that is already flying/knocked out can knock another
            // one out — untouched vehicles follow the path kinematically and are
            // handled by the blast/ram code above.
            if (!IsHitByBlast || !collision.collider)
                return;

            ConvoyVehicle other = collision.collider.GetComponentInParent<ConvoyVehicle>();
            if (!other || other == this || other.IsHitByBlast)
                return;

            if (collision.relativeVelocity.magnitude < ramImpactSpeed)
                return;

            Vector3 contact = collision.contactCount > 0
                ? collision.GetContact(0).point
                : collision.collider.bounds.center;

            other.ApplyRamImpact(contact, _rigidbody ? _rigidbody.linearVelocity : collision.relativeVelocity);
        }

        private void MakeDynamic()
        {
            if (!_rigidbody)
                return;

            _rigidbody.isKinematic = false;
            _rigidbody.useGravity = true;
            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rigidbody.linearDamping = 0.2f;
            _rigidbody.angularDamping = 0.8f;
            _rigidbody.maxAngularVelocity = 7f;
        }

        /// <summary>
        /// Replaces the horizontal velocity with a clamped push away from the
        /// blast and guarantees a small upward hop. This keeps the response
        /// predictable regardless of Rigidbody mass or explosion distance.
        /// </summary>
        private void Shove(Vector3 explosionOrigin, float horizontalStrength, float upwardStrength)
        {
            if (!_rigidbody || _rigidbody.isKinematic)
                return;

            Vector3 away = transform.position - explosionOrigin;
            away.y = 0f;

            if (away.sqrMagnitude < 0.0001f)
                away = transform.forward;
            else
                away.Normalize();

            float horizontalSpeed = Mathf.Min(Mathf.Max(0f, horizontalStrength), maxBlastHorizontalSpeed);
            float verticalSpeed = Mathf.Min(Mathf.Max(0f, upwardStrength), maxBlastVerticalSpeed);

            Vector3 velocity = _rigidbody.linearVelocity;
            velocity.x = away.x * horizontalSpeed;
            velocity.z = away.z * horizontalSpeed;

            if (velocity.y < verticalSpeed)
                velocity.y = verticalSpeed;

            _rigidbody.linearVelocity = velocity;
        }

        private void AddRandomTorque()
        {
            if (!_rigidbody || _rigidbody.isKinematic)
                return;

            Vector3 torque = new Vector3(
                UnityEngine.Random.Range(-1f, 1f),
                UnityEngine.Random.Range(-1f, 1f),
                UnityEngine.Random.Range(-1f, 1f));

            _rigidbody.AddTorque(torque * Mathf.Max(0.05f, blastTorqueStrength), ForceMode.VelocityChange);
        }

        private void ConfigureKinematicBody()
        {
            if (!_rigidbody)
                return;

            _rigidbody.isKinematic = true;
            _rigidbody.useGravity = false;
            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void InitializePath()
        {
            if (!waypointPath)
                waypointPath = GetComponentInParent<ConvoyWaypointPath>();

            if (!waypointPath)
                waypointPath = FindAnyObjectByType<ConvoyWaypointPath>();

            if (!waypointPath || waypointPath.Count == 0)
            {
                Debug.LogWarning($"[ConvoyVehicle] No ConvoyWaypointPath with waypoints found for '{name}'.", this);
                return;
            }

            int nearestIndex = FindNearestWaypointIndex(transform.position);
            int offset = Mathf.RoundToInt(Mathf.Clamp01(startProgressOffset) * waypointPath.Count);
            _waypointIndex = waypointPath.WrapIndex(nearestIndex + offset);
        }

        private void ApplyStartProgressOffset()
        {
            if (startProgressOffset <= 0f || !waypointPath || waypointPath.Count == 0 || !_rigidbody)
                return;

            // InitializePath already added the normalized offset to the nearest
            // waypoint index; move onto that waypoint so the spacing is real.
            _rigidbody.position = waypointPath.GetWaypointPosition(_waypointIndex);
        }

        private void FollowPath(float deltaTime)
        {
            if (!waypointPath || waypointPath.Count == 0)
                return;

            Transform targetTransform = waypointPath.GetWaypoint(_waypointIndex);
            if (!targetTransform)
                return;

            Vector3 position = _rigidbody.position;
            Vector3 toTarget = targetTransform.position - position;

            // Advance through any waypoints already within reach (and maybe the
            // first lap's start offset node) before steering this frame.
            int safety = 0;
            while (FlatDistance(position, targetTransform.position) <= waypointReachThreshold &&
                   safety < waypointPath.Count)
            {
                safety++;

                if (!AdvanceWaypoint())
                    return;

                targetTransform = waypointPath.GetWaypoint(_waypointIndex);
                if (!targetTransform)
                    return;

                toTarget = targetTransform.position - position;
            }

            Vector3 flatTarget = new Vector3(toTarget.x, 0f, toTarget.z);
            if (flatTarget.sqrMagnitude < 0.0001f)
                return;

            Vector3 direction = flatTarget.normalized;
            Quaternion desiredRotation = Quaternion.LookRotation(direction, Vector3.up);
            Quaternion nextRotation = Quaternion.RotateTowards(
                _rigidbody.rotation,
                desiredRotation,
                Mathf.Max(1f, turnSpeed) * deltaTime);

            Vector3 nextPosition = position + direction * (Mathf.Max(0f, moveSpeed) * deltaTime);
            nextPosition.y = ResolveGroundHeight(nextPosition, position.y);

            _rigidbody.MoveRotation(nextRotation);
            _rigidbody.MovePosition(nextPosition);
        }

        private bool AdvanceWaypoint()
        {
            if (!waypointPath || waypointPath.Count == 0)
                return false;

            if (_waypointIndex < waypointPath.Count - 1)
            {
                _waypointIndex++;
                return true;
            }

            if (loopPath)
            {
                _waypointIndex = waypointPath.WrapIndex(_waypointIndex + 1);
                return true;
            }

            _routeComplete = true;
            return false;
        }

        private void SnapToGround()
        {
            if (!_rigidbody)
                return;

            Vector3 position = _rigidbody.position;
            position.y = ResolveGroundHeight(position, position.y);
            _rigidbody.position = position;
        }

        /// <summary>
        /// Casts down onto the drivable surface, skipping the vehicle's own
        /// colliders, and returns the Y the vehicle should sit at.
        /// </summary>
        private float ResolveGroundHeight(Vector3 position, float fallbackY)
        {
            Vector3 origin = position + Vector3.up * 4f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 20f, groundMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(transform))
                    continue;

                return hit.point.y + groundSnapOffset;
            }

            return fallbackY;
        }

        private int FindNearestWaypointIndex(Vector3 position)
        {
            int nearestIndex = 0;
            float nearestDistance = float.PositiveInfinity;

            for (int i = 0; i < waypointPath.Count; i++)
            {
                Transform waypoint = waypointPath.GetWaypoint(i);
                if (!waypoint)
                    continue;

                float distance = FlatDistance(position, waypoint.position);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearestIndex = i;
                }
            }

            return nearestIndex;
        }

        /// <summary>
        /// Shortest distance from a world point to this vehicle's own colliders.
        /// Measuring to the collider instead of the pivot means a mine planted
        /// next to a long Hummer is still a direct hit.
        /// </summary>
        public float DistanceToPoint(Vector3 point)
        {
            Collider[] colliders = GetComponentsInChildren<Collider>();
            float best = float.PositiveInfinity;
            bool found = false;

            foreach (Collider col in colliders)
            {
                if (!col || !col.enabled)
                    continue;

                best = Mathf.Min(best, Vector3.Distance(col.ClosestPoint(point), point));
                found = true;
            }

            return found ? best : Vector3.Distance(transform.position, point);
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
