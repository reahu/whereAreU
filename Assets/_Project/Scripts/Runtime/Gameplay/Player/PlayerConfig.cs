using UnityEngine;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// ScriptableObject holding tunable side-view player movement and jump parameters.
    /// Gravity and initial jump velocity are derived from <see cref="JumpHeight"/> and <see cref="TimeToApex"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Where Are U/Player/Player Config", fileName = "PlayerConfig_Default")]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Header("Horizontal Movement")]
        [Tooltip("Maximum horizontal run speed in world units per second.")]
        [SerializeField, Min(0.1f)] private float _maxSpeed = 7f;

        [Tooltip("Ground horizontal acceleration in units per second squared.")]
        [SerializeField, Min(0.1f)] private float _acceleration = 45f;

        [Tooltip("Ground horizontal deceleration when stopping or reversing.")]
        [SerializeField, Min(0.1f)] private float _deceleration = 55f;

        [Tooltip("Multiplier applied to horizontal acceleration/deceleration while airborne.")]
        [SerializeField, Range(0.1f, 1f)] private float _airControlMultiplier = 0.75f;

        [Header("Jump (Side-View)")]
        [Tooltip("Target apex height of a full jump in world units.")]
        [SerializeField, Min(0.25f)] private float _jumpHeight = 3.25f;

        [Tooltip("Seconds to reach jump apex. Gravity and jump velocity are derived from this and Jump Height.")]
        [SerializeField, Min(0.05f)] private float _timeToApex = 0.36f;

        [Tooltip("Grace period after walking off a ledge during which a jump still succeeds.")]
        [SerializeField, Range(0f, 0.5f)] private float _coyoteTime = 0.1f;

        [Tooltip("Window before landing during which an early jump press is buffered.")]
        [SerializeField, Range(0f, 0.5f)] private float _jumpBufferTime = 0.1f;

        [Tooltip("Terminal downward fall speed in world units per second.")]
        [SerializeField, Min(1f)] private float _maxFallSpeed = 18f;

        [Tooltip("Multiplier applied to upward velocity when the jump button is released early.")]
        [SerializeField, Range(0.1f, 1f)] private float _jumpCutMultiplier = 0.5f;

        public float MaxSpeed => _maxSpeed;
        public float Acceleration => _acceleration;
        public float Deceleration => _deceleration;
        public float AirControlMultiplier => _airControlMultiplier;
        public float JumpHeight => _jumpHeight;
        public float TimeToApex => _timeToApex;
        public float CoyoteTime => _coyoteTime;
        public float JumpBufferTime => _jumpBufferTime;
        public float MaxFallSpeed => _maxFallSpeed;
        public float JumpCutMultiplier => _jumpCutMultiplier;

        /// <summary>
        /// Derived downward gravity acceleration in world units per second squared (negative).
        /// </summary>
        public float Gravity => -(2f * _jumpHeight) / (_timeToApex * _timeToApex);

        /// <summary>
        /// Derived upward launch speed needed to reach <see cref="JumpHeight"/> in <see cref="TimeToApex"/>.
        /// </summary>
        public float JumpVelocity => (2f * _jumpHeight) / _timeToApex;

        /// <summary>
        /// Equivalent <see cref="Rigidbody2D.gravityScale"/> relative to <see cref="Physics2D.gravity"/>.
        /// </summary>
        public float GravityScale =>
            Mathf.Abs(Physics2D.gravity.y) > 0.0001f
                ? Mathf.Abs(Gravity / Physics2D.gravity.y)
                : 1f;

        private void OnValidate()
        {
            _maxSpeed = Mathf.Max(0.1f, _maxSpeed);
            _acceleration = Mathf.Max(0.1f, _acceleration);
            _deceleration = Mathf.Max(0.1f, _deceleration);
            _airControlMultiplier = Mathf.Clamp(_airControlMultiplier, 0.1f, 1f);
            _jumpHeight = Mathf.Max(0.25f, _jumpHeight);
            _timeToApex = Mathf.Max(0.05f, _timeToApex);
            _coyoteTime = Mathf.Clamp(_coyoteTime, 0f, 0.5f);
            _jumpBufferTime = Mathf.Clamp(_jumpBufferTime, 0f, 0.5f);
            _maxFallSpeed = Mathf.Max(1f, _maxFallSpeed);
            _jumpCutMultiplier = Mathf.Clamp(_jumpCutMultiplier, 0.1f, 1f);
        }
    }
}
