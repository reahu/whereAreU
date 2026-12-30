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
        private MotorConstraints _constraints = MotorConstraints.None;

        /// <summary>
        /// Current horizontal movement intent in [-1, 1].
        /// </summary>
        public float MoveInputX => _moveInputX;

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

        /// <summary>
        /// Applies per-step action constraints. Pass <see cref="MotorConstraints.None"/> for normal movement.
        /// </summary>
        public void SetConstraints(in MotorConstraints constraints)
        {
            _constraints = constraints;
        }

        /// <summary>
        /// Explicitly sets the player's horizontal facing sign (+1 right, -1 left).
        /// </summary>
        public void SetFacing(int facing)
        {
            if (facing != 0)
            {
                FacingDirection = facing > 0 ? 1 : -1;
            }
        }

        /// <summary>
        /// Clamps current horizontal body velocity to <see cref="PlayerConfig.MaxSpeed"/> (used at dash end).
        /// </summary>
        public void ClampHorizontalSpeedToMax()
        {
            if (_body == null || _config == null)
            {
                return;
            }

            var v = _body.linearVelocity;
            var max = _config.MaxSpeed;
            if (Mathf.Abs(v.x) > max)
            {
                v.x = Mathf.Sign(v.x) * max;
                _body.linearVelocity = v;
            }
        }

        /// <summary>
        /// Replaces the current velocity, for example when a hit throws the player back.
        /// </summary>
        public void Launch(Vector2 velocity)
        {
            _body.linearVelocity = velocity;
            _jumpBufferTimer = 0f;
            _coyoteTimer = 0f;
            _jumpReleaseRequested = false;
        }

        /// <summary>
        /// Moves the player at once to <paramref name="position"/>, standing still.
        /// </summary>
        public void Teleport(Vector2 position)
        {
            Launch(Vector2.zero);
            _body.position = position;
            transform.position = position;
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

            // A sleeping body gets no trigger messages, so standing still in a hazard would be safe.
            _body.sleepMode = RigidbodySleepMode2D.NeverSleep;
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
            _body.gravityScale = _constraints.IgnoreGravity ? 0f : _config.GravityScale;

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

            if (_constraints.HasOverrideVelocity)
            {
                velocity = _constraints.OverrideVelocity;
                if (_constraints.BlockJump)
                {
                    _jumpReleaseRequested = false;
                }
            }
            else
            {
                var targetSpeed = _moveInputX * _constraints.InputScale * _config.MaxSpeed;
                var isAccelerating = Mathf.Abs(targetSpeed) > 0.01f &&
                                     (Mathf.Abs(velocity.x) < 0.01f || Mathf.Sign(targetSpeed) == Mathf.Sign(velocity.x));
                var baseRate = isAccelerating ? _config.Acceleration : _config.Deceleration;
                var control = IsGrounded ? 1f : _config.AirControlMultiplier;
                velocity.x = Mathf.MoveTowards(velocity.x, targetSpeed, baseRate * control * dt);

                if (!_constraints.BlockJump && _jumpBufferTimer > 0f && _coyoteTimer > 0f)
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

                if (!_constraints.IgnoreGravity && velocity.y < -_config.MaxFallSpeed)
                {
                    velocity.y = -_config.MaxFallSpeed;
                }
            }

            _body.linearVelocity = velocity;

            if (!_constraints.LockFacing && Mathf.Abs(_moveInputX) > 0.01f)
            {
                FacingDirection = _moveInputX > 0f ? 1 : -1;
            }
        }
    }
}
