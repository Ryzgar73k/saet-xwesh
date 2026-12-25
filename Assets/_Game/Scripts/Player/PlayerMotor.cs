using MobileTacticalFPS.Input;
using UnityEngine;

namespace MobileTacticalFPS.Player
{
    /// <summary>
    /// Lightweight Unity CharacterController locomotion for mobile/PC FPS-TPS.
    /// Handles walk, sprint, crouch (with ceiling clearance check), gravity, and slope grounding.
    /// Zero MotionCore dependency.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MonoBehaviour inputSourceBehaviour;

        [Header("Speeds")]
        [SerializeField, Min(0.5f)] private float walkSpeed = 4.5f;
        [SerializeField, Min(0.5f)] private float sprintSpeed = 6.8f;
        [SerializeField, Min(0.5f)] private float crouchSpeed = 2.85f;
        [SerializeField, Min(1f)] private float groundAcceleration = 24f;
        [SerializeField, Min(1f)] private float groundDeceleration = 30f;
        [SerializeField, Min(1f)] private float airAcceleration = 6f;

        [Header("Crouch & Capsule")]
        [SerializeField, Min(0.8f)] private float standingHeight = 1.8f;
        [SerializeField, Min(0.5f)] private float crouchHeight = 1.1f;
        [SerializeField, Min(1f)] private float crouchLerpSpeed = 12f;
        [SerializeField] private LayerMask ceilingCheckMask = ~0;

        [Header("Gravity")]
        [SerializeField] private float gravity = -20f;
        [SerializeField] private float groundedStickVelocity = -2f;

        [Header("Jump")]
        [SerializeField, Min(0.1f)] private float jumpHeight = 1.35f;
        [SerializeField, Min(0f)] private float jumpBufferSeconds = 0.12f;

        private float _jumpBufferedAt = -10f;
        private float _groundedGraceUntil = -10f;

        private CharacterController _controller;
        private IPlayerInputSource _inputSource;
        private Vector3 _planarVelocity;
        private float _verticalVelocity;
        private bool _isCrouching;
        private float _capsuleRadius;
        private readonly RaycastHit[] _groundHits = new RaycastHit[8];

        public bool IsGrounded => _controller && (_controller.isGrounded || _groundedGraceUntil >= Time.time || HasGroundBeneath());
        public bool IsCrouching => _isCrouching;
        public bool IsSprinting { get; private set; }
        public bool IsMovementLocked { get; private set; }
        public float PlanarSpeed => _planarVelocity.magnitude;
        public float CurrentHeight => _controller ? _controller.height : standingHeight;

        public void SetMovementLocked(bool locked)
        {
            IsMovementLocked = locked;
            if (locked)
            {
                _planarVelocity = Vector3.zero;
                _verticalVelocity = 0f;
                IsSprinting = false;
                _jumpBufferedAt = -10f;
            }
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _capsuleRadius = _controller.radius;
            ApplyHeightImmediate(standingHeight);
            ResolveInputSource();
        }

        private void Start()
        {
            if (!GetComponent<MobileTacticalFPS.Audio.PlayerFootstepController>())
                gameObject.AddComponent<MobileTacticalFPS.Audio.PlayerFootstepController>();
        }

        private void Update()
        {
            if (IsMovementLocked || Time.deltaTime <= 0f)
                return;

            if (_inputSource == null)
                ResolveInputSource();

            UpdateCrouchState();
            UpdateMovement(Time.deltaTime);
            UpdateCapsuleHeight(Time.deltaTime);
        }

        private void ResolveInputSource()
        {
            if (inputSourceBehaviour is IPlayerInputSource assigned)
            {
                _inputSource = assigned;
                return;
            }

            _inputSource = GetComponent<IPlayerInputSource>();
        }

        private void UpdateCrouchState()
        {
            if (_inputSource == null)
                return;

            bool prevCrouch = _isCrouching;
            bool desiredCrouch = _inputSource.IsCrouching;
            if (!desiredCrouch && _isCrouching && !CanStandUp())
            {
                // Keep crouched while obstacle is overhead.
                _isCrouching = true;
                _inputSource.SetCrouching(true);
                return;
            }

            _isCrouching = desiredCrouch;
            if (_isCrouching != prevCrouch)
                MobileTacticalFPS.Audio.ProceduralCombatAudio.PlayCrouchRustle(transform.position, _isCrouching);
        }

        private bool CanStandUp()
        {
            float clearance = standingHeight - _controller.height;
            if (clearance <= 0.02f)
                return true;

            Vector3 origin = transform.position + Vector3.up * (_controller.height - _capsuleRadius);
            float castDistance = clearance + 0.04f;
            if (Physics.SphereCast(origin, _capsuleRadius * 0.9f, Vector3.up, out RaycastHit hit, castDistance, ceilingCheckMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider && !hit.collider.transform.IsChildOf(transform))
                    return false;
            }

            return true;
        }

        private void UpdateMovement(float deltaTime)
        {
            Vector2 moveInput = _inputSource != null ? _inputSource.Move : Vector2.zero;
            bool sprintInput = _inputSource != null && _inputSource.Sprint;

            if (_inputSource != null && _inputSource.JumpPressed)
                _jumpBufferedAt = Time.time;

            bool grounded = _controller.isGrounded || HasGroundBeneath();
            if (grounded)
                _groundedGraceUntil = Time.time + 0.08f;

            if (grounded && Time.time - _jumpBufferedAt <= jumpBufferSeconds)
            {
                if (_isCrouching && !CanStandUp())
                {
                    _jumpBufferedAt = -10f;
                }
                else
                {
                    if (_isCrouching)
                    {
                        _isCrouching = false;
                        _inputSource?.SetCrouching(false);
                    }
                    _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                    _jumpBufferedAt = -10f;
                }
            }

            IsSprinting = sprintInput && !_isCrouching && moveInput.sqrMagnitude > 0.04f;

            float targetSpeed = _isCrouching
                ? crouchSpeed
                : (IsSprinting ? sprintSpeed : walkSpeed);

            Vector3 moveDir = transform.right * moveInput.x + transform.forward * moveInput.y;
            if (moveDir.sqrMagnitude > 1f)
                moveDir.Normalize();

            Vector3 targetVelocity = moveDir * targetSpeed;
            bool deceleratingOrReversing = targetVelocity.sqrMagnitude < _planarVelocity.sqrMagnitude
                || Vector3.Dot(_planarVelocity, targetVelocity) < 0f;
            float accel = _controller.isGrounded
                ? (deceleratingOrReversing ? groundDeceleration : groundAcceleration)
                : airAcceleration;
            _planarVelocity = Vector3.MoveTowards(_planarVelocity, targetVelocity, accel * deltaTime);

            if (_controller.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = groundedStickVelocity;
            else
                _verticalVelocity += gravity * deltaTime;

            Vector3 totalMove = _planarVelocity + Vector3.up * _verticalVelocity;
            _controller.Move(totalMove * deltaTime);
        }

        private bool HasGroundBeneath()
        {
            if (!_controller || _verticalVelocity > 0.1f)
                return false;
            Vector3 origin = transform.position + Vector3.up * 0.25f;
            int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, 0.43f, ceilingCheckMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                if (_groundHits[i].collider && !_groundHits[i].collider.transform.IsChildOf(transform))
                    return true;
            }
            return false;
        }

        private void UpdateCapsuleHeight(float deltaTime)
        {
            float targetHeight = _isCrouching ? crouchHeight : standingHeight;
            if (Mathf.Abs(_controller.height - targetHeight) < 0.002f)
                return;

            float nextHeight = Mathf.Lerp(_controller.height, targetHeight, 1f - Mathf.Exp(-crouchLerpSpeed * deltaTime));
            ApplyHeightImmediate(nextHeight);
        }

        private void ApplyHeightImmediate(float height)
        {
            _controller.height = height;
            _controller.center = new Vector3(0f, height * 0.5f, 0f);
        }
    }
}
