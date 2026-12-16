using UnityEngine;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Bridges <see cref="PlayerMotor2D"/> state to an optional <see cref="Animator"/> using hashed parameters
    /// and flips the <see cref="SpriteRenderer"/> to match facing direction.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMotor2D))]
    public sealed class PlayerAnimator : MonoBehaviour
    {
        private static readonly int s_speedHash = Animator.StringToHash("Speed");
        private static readonly int s_isGroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int s_verticalSpeedHash = Animator.StringToHash("VerticalSpeed");

        [Header("Visual References")]
        [Tooltip("Optional Animator driven by motor speed, grounded state, and vertical speed.")]
        [SerializeField] private Animator _animator;

        [Tooltip("Optional SpriteRenderer flipped horizontally to face movement direction.")]
        [SerializeField] private SpriteRenderer _spriteRenderer;

        private PlayerMotor2D _motor;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor2D>();

            if (_animator == null)
            {
                TryGetComponent(out _animator);
            }

            if (_spriteRenderer == null)
            {
                TryGetComponent(out _spriteRenderer);
            }
        }

        private void Update()
        {
            if (_spriteRenderer != null)
            {
                _spriteRenderer.flipX = _motor.FacingDirection < 0;
            }

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetFloat(s_speedHash, _motor.HorizontalSpeed);
                _animator.SetBool(s_isGroundedHash, _motor.IsGrounded);
                _animator.SetFloat(s_verticalSpeedHash, _motor.VerticalSpeed);
            }
        }
    }
}
