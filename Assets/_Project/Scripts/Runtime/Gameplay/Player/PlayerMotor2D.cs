using UnityEngine;
using WhereAreU.Core.Common;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Side-view 2D physics motor consuming movement and jump intents and driving a <see cref="Rigidbody2D"/>
    /// strictly inside <see cref="FixedUpdate"/> via <see cref="Rigidbody2D.linearVelocity"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerMotor2D : MonoBehaviour
    {
        private const float MinGroundNormalAngle = 45f;
        private const float MaxGroundNormalAngle = 135f;

        [Header("Configuration")]
        [Tooltip("Movement and jump parameters driving this motor.")]
        [SerializeField] private PlayerConfig _config;

        private Rigidbody2D _body;
        private ContactFilter2D _groundFilter;

        private float _moveInputX;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private bool _jumpReleaseRequested;

        /// <summary>
        /// True when the collider touches a surface on the World layer within walkable normal angles.
        /// </summary>
        public bool IsGrounded { get; private set; }

        /// <summary>
        /// Current signed facing direction (+1 right, -1 left).
        /// </summary>
        public int FacingDirection { get; private set; } = 1;

        /// <summary>
        /// Current body linear velocity.
        /// </summary>
        public Vector2 Velocity => _body != null ? _body.linearVelocity : Vector2.zero;

        /// <summary>
        /// Absolute horizontal speed in world units per second.
        /// </summary>
        public float HorizontalSpeed => Mathf.Abs(Velocity.x);

        /// <summary>
        /// Signed vertical velocity in world units per second.
        /// </summary>
        public float VerticalSpeed => Velocity.y;

        /// <summary>
        /// Sets the desired directional movement intent (horizontal axis is used in side-view).
        /// </summary>
        public void SetMoveInput(Vector2 moveInput)
        {
            _moveInputX = Mathf.Clamp(moveInput.x, -1f, 1f);
        }

        /// <summary>
        /// Buffers a jump intent to execute immediately if grounded/within coyote time, or on landing.
        /// </summary>
        public void RequestJump()
        {
            if (_config == null)
            {
                return;
            }

            _jumpBufferTimer = _config.JumpBufferTime;
        }

        /// <summary>
        /// Signals that the jump button was released, triggering a variable-height jump cut if ascending.
        /// </summary>
        public void ReleaseJump()
        {
            _jumpReleaseRequested = true;
        }

        private void Reset()
        {
            if (TryGetComponent<Rigidbody2D>(out var body))
            {
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                body.constraints = RigidbodyConstraints2D.FreezeRotation;
            }
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _groundFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = Layers.Mask(Layers.World),
                useTriggers = false,
                useNormalAngle = true,
                minNormalAngle = MinGroundNormalAngle,
                maxNormalAngle = MaxGroundNormalAngle,
            };

            if (_config != null)
            {
                _body.gravityScale = _config.GravityScale;
            }
            else
            {
                Log.Warn("[PlayerMotor2D] No PlayerConfig assigned.", this);
            }
        }

        private void FixedUpdate()
        {
            if (_config == null)
            {
                return;
            }

            var dt = Time.fixedDeltaTime;
            _body.gravityScale = _config.GravityScale;

            IsGrounded = _body.IsTouching(_groundFilter);
            if (IsGrounded)
            {
                _coyoteTimer = _config.CoyoteTime;
            }
            else
            {
                _coyoteTimer = Mathf.Max(0f, _coyoteTimer - dt);
            }

            if (_jumpBufferTimer > 0f)
            {
                _jumpBufferTimer = Mathf.Max(0f, _jumpBufferTimer - dt);
            }

            var velocity = _body.linearVelocity;

            var targetSpeed = _moveInputX * _config.MaxSpeed;
            var isAccelerating = Mathf.Abs(targetSpeed) > 0.01f &&
                                 (Mathf.Abs(velocity.x) < 0.01f || Mathf.Sign(targetSpeed) == Mathf.Sign(velocity.x));
            var baseRate = isAccelerating ? _config.Acceleration : _config.Deceleration;
            var control = IsGrounded ? 1f : _config.AirControlMultiplier;
            velocity.x = Mathf.MoveTowards(velocity.x, targetSpeed, baseRate * control * dt);

            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f)
            {
                velocity.y = _config.JumpVelocity;
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
                IsGrounded = false;
            }

            if (_jumpReleaseRequested)
            {
                _jumpReleaseRequested = false;
                if (velocity.y > 0f)
                {
                    velocity.y *= _config.JumpCutMultiplier;
                }
            }

            if (velocity.y < -_config.MaxFallSpeed)
            {
                velocity.y = -_config.MaxFallSpeed;
            }

            _body.linearVelocity = velocity;

            if (Mathf.Abs(_moveInputX) > 0.01f)
            {
                FacingDirection = _moveInputX > 0f ? 1 : -1;
            }
        }
    }
}
