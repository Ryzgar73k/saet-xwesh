using MobileTacticalFPS.Player;
using UnityEngine;

namespace MobileTacticalFPS.Audio
{
    /// <summary>
    /// Distance-driven procedural footstep and landing audio paired with PlayerMotor.
    /// Attached automatically by PlayerMotor.Start() so all levels inherit it.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMotor))]
    public class PlayerFootstepController : MonoBehaviour
    {
        [SerializeField, Min(0.5f)] private float walkStride = 1.75f;
        [SerializeField, Min(0.5f)] private float sprintStride = 1.45f;
        [SerializeField, Min(0.5f)] private float crouchStride = 2.15f;

        private PlayerMotor _motor;
        private CameraModeController _camera;
        private float _distanceAccum;
        private float _airTime;
        private bool _wasGrounded = true;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _camera = GetComponent<CameraModeController>();
        }

        private void Update()
        {
            if (!_motor || _motor.IsMovementLocked)
                return;

            bool grounded = _motor.IsGrounded;
            if (grounded && !_wasGrounded && _airTime > 0.22f)
            {
                float factor = Mathf.Clamp01(_airTime / 0.85f);
                ProceduralCombatAudio.PlayLanding(transform.position, factor);
                _camera?.TriggerLandingDip(factor);
                _distanceAccum = 0f;
            }

            if (!grounded)
            {
                _airTime += Time.deltaTime;
                _wasGrounded = false;
                return;
            }

            _airTime = 0f;
            _wasGrounded = true;

            float speed = _motor.PlanarSpeed;
            if (speed < 0.45f)
            {
                _distanceAccum = Mathf.Min(_distanceAccum, 0.3f);
                return;
            }

            _distanceAccum += speed * Time.deltaTime;
            float stride = _motor.IsCrouching ? crouchStride : (_motor.IsSprinting ? sprintStride : walkStride);
            if (_distanceAccum >= stride)
            {
                _distanceAccum -= stride;
                ProceduralCombatAudio.PlayFootstep(
                    transform.position,
                    IsStandingOnAsphalt(),
                    _motor.IsSprinting,
                    _motor.IsCrouching);
            }
        }

        private bool IsStandingOnAsphalt()
        {
            Vector3 p = transform.position;
            // Fast corridor match for Level 01 asphalt ribbon (no extra MeshCollider needed)
            if ((Mathf.Abs(p.z - 18f) <= 5.2f && p.x >= -46f && p.x <= 112f)
                || (Mathf.Abs(p.x + 42f) <= 5.2f && p.z >= 14f && p.z <= 192f))
                return true;

            Vector3 origin = p + Vector3.up * 0.35f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 0.9f, ~0, QueryTriggerInteraction.Ignore))
            {
                string n = hit.collider ? hit.collider.name : string.Empty;
                return n.IndexOf("Road", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Asphalt", System.StringComparison.OrdinalIgnoreCase) >= 0;
            }
            return false;
        }
    }
}
