using System;
using UnityEngine;
using WhereAreU.Gameplay.Backdrop;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Zero-GC sprite-clip animation driver for the player. Plays <see cref="Sprite"/> clips
    /// indexed by <see cref="PlayerClip"/>, updates <see cref="SpriteRenderer.sprite"/> and
    /// <see cref="SpriteRenderer.flipX"/> only when they change, and retains optional
    /// <see cref="Animator"/> parameter forwarding.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMotor2D))]
    public sealed class PlayerAnimator : MonoBehaviour
    {
        private const float MoveThreshold = 0.05f;
        private const string VisualChildName = "Visual";

        private static readonly int s_speedHash = Animator.StringToHash("Speed");
        private static readonly int s_isGroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int s_verticalSpeedHash = Animator.StringToHash("VerticalSpeed");

        /// <summary>
        /// Single clip entry in the serialized player clip table.
        /// </summary>
        [Serializable]
        public struct ClipEntry
        {
            [Tooltip("Clip identifier in the player animation table.")]
            public PlayerClip Clip;

            [Tooltip("Ordered sprite frames for this clip.")]
            public Sprite[] Frames;

            [Tooltip("Playback rate in frames per second.")]
            [Min(0f)]
            public float Fps;

            [Tooltip("Whether the clip loops or clamps on its last frame.")]
            public bool Loop;
        }

        [Header("Visual References")]
        [Tooltip("Optional Animator driven by motor speed, grounded state, and vertical speed.")]
        [SerializeField] private Animator _animator;

        [Tooltip("SpriteRenderer driven by sprite clips and flipped horizontally to match facing direction.")]
        [SerializeField] private SpriteRenderer _spriteRenderer;

        [Header("Sprite Clips")]
        [Tooltip("Serialized clip table indexed by PlayerClip. Future action clips append here.")]
        [SerializeField] private ClipEntry[] _clips = Array.Empty<ClipEntry>();

        private PlayerMotor2D _motor;
        private PlayerController _controller;
        private PlayerActions _actions;
        private PlayerVitals _vitals;
        private int[] _clipLookup = Array.Empty<int>();

        private PlayerClip _currentClip;
        private int _currentFrameIndex;
        private float _stateTime;
        private bool _hasAppliedClip;
        private Sprite _lastAppliedSprite;
        private bool _hasAppliedFlip;
        private bool _lastAppliedFlipX;

        /// <summary>
        /// The clip currently selected by this animator.
        /// </summary>
        public PlayerClip CurrentClip => _currentClip;

        /// <summary>
        /// Current 0-based frame index within <see cref="CurrentClip"/>.
        /// </summary>
        public int CurrentFrameIndex => _currentFrameIndex;

        /// <summary>
        /// Target <see cref="SpriteRenderer"/> driven by this animator.
        /// </summary>
        public SpriteRenderer TargetRenderer => _spriteRenderer;

        /// <summary>
        /// Looks up a configured clip entry from the serialized table.
        /// </summary>
        public bool TryGetClip(PlayerClip clip, out ClipEntry entry)
        {
            if (_clips != null)
            {
                for (var i = 0; i < _clips.Length; i++)
                {
                    if (_clips[i].Clip == clip)
                    {
                        entry = _clips[i];
                        return true;
                    }
                }
            }

            entry = default;
            return false;
        }

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor2D>();
            TryGetComponent(out _controller);
            TryGetComponent(out _actions);
            TryGetComponent(out _vitals);

            if (_animator == null)
            {
                TryGetComponent(out _animator);
            }

            if (_spriteRenderer == null)
            {
                var visual = transform.Find(VisualChildName);
                if (visual != null)
                {
                    visual.TryGetComponent(out _spriteRenderer);
                }

                if (_spriteRenderer == null)
                {
                    TryGetComponent(out _spriteRenderer);
                }
            }

            BuildClipLookup();
        }

        private void OnEnable()
        {
            _hasAppliedClip = false;
            _hasAppliedFlip = false;
            _stateTime = 0f;
            _lastAppliedSprite = null;
        }

        private void Update()
        {
            if (_spriteRenderer != null)
            {
                var facing = _actions != null && _actions.CurrentAction != PlayerAction.None
                    ? _actions.Facing
                    : _motor.FacingDirection;
                var desiredFlipX = facing < 0;
                if (!_hasAppliedFlip || _lastAppliedFlipX != desiredFlipX)
                {
                    if (_spriteRenderer.flipX != desiredFlipX)
                    {
                        _spriteRenderer.flipX = desiredFlipX;
                    }

                    _lastAppliedFlipX = desiredFlipX;
                    _hasAppliedFlip = true;
                }

                UpdateSpriteClip(Time.deltaTime);
            }

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetFloat(s_speedHash, _motor.HorizontalSpeed);
                _animator.SetBool(s_isGroundedHash, _motor.IsGrounded);
                _animator.SetFloat(s_verticalSpeedHash, _motor.VerticalSpeed);
            }
        }

        private void BuildClipLookup()
        {
            if (_clips == null || _clips.Length == 0)
            {
                _clipLookup = Array.Empty<int>();
                return;
            }

            var maxId = -1;
            for (var i = 0; i < _clips.Length; i++)
            {
                var id = (int)_clips[i].Clip;
                if (id > maxId)
                {
                    maxId = id;
                }
            }

            if (maxId < 0)
            {
                _clipLookup = Array.Empty<int>();
                return;
            }

            _clipLookup = new int[maxId + 1];
            for (var i = 0; i < _clipLookup.Length; i++)
            {
                _clipLookup[i] = -1;
            }

            for (var i = 0; i < _clips.Length; i++)
            {
                var id = (int)_clips[i].Clip;
                if (id >= 0 && id < _clipLookup.Length)
                {
                    _clipLookup[id] = i;
                }
            }
        }

        private void UpdateSpriteClip(float deltaTime)
        {
            var isActionActive = _actions != null && _actions.CurrentAction != PlayerAction.None;
            var desiredClip = isActionActive ? ResolveActionClip() : ResolveLocomotionClip();
            if (!_hasAppliedClip || desiredClip != _currentClip)
            {
                _currentClip = desiredClip;
                _stateTime = 0f;
                _hasAppliedClip = true;
            }
            else if (!isActionActive)
            {
                _stateTime += deltaTime;
            }

            var clipId = (int)_currentClip;
            if (clipId < 0 || clipId >= _clipLookup.Length)
            {
                return;
            }

            var tableIndex = _clipLookup[clipId];
            if (tableIndex < 0)
            {
                return;
            }

            var entry = _clips[tableIndex];
            var frames = entry.Frames;
            if (frames == null || frames.Length == 0)
            {
                return;
            }

            int frameIndex;
            if (isActionActive)
            {
                frameIndex = PlayerAnimMath.PhasedFrame(
                    _actions.Phase,
                    _actions.TimeInPhase,
                    _actions.CurrentPhaseDuration,
                    frames.Length);
            }
            else
            {
                frameIndex = entry.Loop
                    ? ParallaxMath.FlipbookFrame(_stateTime, entry.Fps, frames.Length, 0)
                    : ParallaxMath.OneShotFrame(_stateTime, entry.Fps, frames.Length);
            }

            _currentFrameIndex = frameIndex;
            var targetSprite = frames[frameIndex];
            if (targetSprite != null && !ReferenceEquals(_lastAppliedSprite, targetSprite))
            {
                if (!ReferenceEquals(_spriteRenderer.sprite, targetSprite))
                {
                    _spriteRenderer.sprite = targetSprite;
                }

                _lastAppliedSprite = targetSprite;
            }
        }

        private PlayerClip ResolveActionClip()
        {
            return _actions.CurrentAction switch
            {
                PlayerAction.Attack => _actions.CurrentStep switch
                {
                    2 => PlayerClip.Attack2,
                    3 => PlayerClip.Attack3,
                    _ => PlayerClip.Attack1,
                },
                PlayerAction.AirAttack => PlayerClip.AirAttack,
                PlayerAction.Dodge => PlayerClip.Dodge,
                PlayerAction.Skill => _actions.GetActiveSkillClip(),
                _ => PlayerClip.Idle,
            };
        }

        private PlayerClip ResolveLocomotionClip()
        {
            if (_vitals != null && _vitals.IsHurt)
            {
                return _vitals.IsDead ? PlayerClip.Down : PlayerClip.Hurt;
            }

            if (_controller != null && _controller.isActiveAndEnabled)
            {
                return _controller.CurrentState switch
                {
                    PlayerLocomotionState.Move => PlayerClip.Run,
                    PlayerLocomotionState.Jump => PlayerClip.Jump,
                    PlayerLocomotionState.Fall => PlayerClip.Fall,
                    _ => PlayerClip.Idle,
                };
            }

            if (!_motor.IsGrounded)
            {
                return _motor.VerticalSpeed >= 0f ? PlayerClip.Jump : PlayerClip.Fall;
            }

            return _motor.HorizontalSpeed > MoveThreshold ? PlayerClip.Run : PlayerClip.Idle;
        }
    }
}
