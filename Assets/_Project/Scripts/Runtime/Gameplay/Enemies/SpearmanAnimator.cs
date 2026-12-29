using System;
using UnityEngine;
using WhereAreU.Gameplay.Backdrop;
using WhereAreU.Gameplay.Combat;

namespace WhereAreU.Gameplay.Enemies
{
    /// <summary>
    /// Shows the sprite for what a <see cref="Spearman"/> is doing. Attack frames are spread over the attack's real
    /// duration, so changing the numbers never makes the picture lie about when the spear hurts.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Spearman))]
    public sealed class SpearmanAnimator : MonoBehaviour
    {
        private const float FlashSeconds = 0.08f;
        private const float FadeSeconds = 0.6f;

        private static readonly Color s_hitTint = new(1f, 0.55f, 0.55f, 1f);

        [SerializeField] private SpriteRenderer _renderer;

        [Tooltip("The mark above his head when he notices the player.")]
        [SerializeField] private SpriteRenderer _noticeMark;

        [Header("Frames (drawn facing right)")]
        [SerializeField] private Sprite[] _idle = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _walk = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _windup = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _thrust = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _recover = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _hurt = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _down = Array.Empty<Sprite>();

        [Header("Speed (frames per second)")]
        [SerializeField, Min(0f)] private float _idleFps = 3f;
        [SerializeField, Min(0f)] private float _walkFps = 7f;
        [SerializeField, Min(0f)] private float _downFps = 8f;

        private Spearman _spearman;
        private Health _health;
        private float _clipTime;
        private Sprite[] _currentClip;
        private float _flashRemaining;

        private void Awake()
        {
            _spearman = GetComponent<Spearman>();
            _health = GetComponent<Health>();
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
        }

        private void Update()
        {
            var brain = _spearman.Brain;
            var sprite = PickSprite(brain);
            if (!ReferenceEquals(_renderer.sprite, sprite))
            {
                _renderer.sprite = sprite;
            }

            var isFacingLeft = brain.Facing < 0;
            if (_renderer.flipX != isFacingLeft)
            {
                _renderer.flipX = isFacingLeft;
            }

            var isNoticing = brain.State == SpearmanState.Notice;
            if (_noticeMark.enabled != isNoticing)
            {
                _noticeMark.enabled = isNoticing;
            }

            _flashRemaining -= Time.deltaTime;
            var color = _flashRemaining > 0f ? s_hitTint : Color.white;
            if (brain.State == SpearmanState.Down)
            {
                color.a = Mathf.Clamp01((Spearman.GoneSeconds - brain.TimeInState) / FadeSeconds);
            }

            if (_renderer.color != color)
            {
                _renderer.color = color;
            }
        }

        private Sprite PickSprite(SpearmanBrain brain)
        {
            switch (brain.State)
            {
                case SpearmanState.Windup:
                    return PickByProgress(_windup, brain.StateProgress);
                case SpearmanState.Thrust:
                    return PickByProgress(_thrust, brain.StateProgress);
                case SpearmanState.Recover:
                    return PickByProgress(_recover, brain.StateProgress);
                case SpearmanState.Stagger:
                    return PickByProgress(_hurt, brain.StateProgress);
                case SpearmanState.Down:
                    return _down[ParallaxMath.OneShotFrame(brain.TimeInState, _downFps, _down.Length)];
                default:
                    return Mathf.Abs(brain.WalkSpeed) > 0f ? PickLooping(_walk, _walkFps) : PickLooping(_idle, _idleFps);
            }
        }

        private Sprite PickLooping(Sprite[] frames, float fps)
        {
            _clipTime = ReferenceEquals(_currentClip, frames) ? _clipTime + Time.deltaTime : 0f;
            _currentClip = frames;
            return frames[ParallaxMath.FlipbookFrame(_clipTime, fps, frames.Length, 0)];
        }

        private static Sprite PickByProgress(Sprite[] frames, float progress)
        {
            return frames[Mathf.Min(frames.Length - 1, (int)(progress * frames.Length))];
        }

        private void OnDamaged(HitInfo _)
        {
            _flashRemaining = FlashSeconds;
        }
    }
}
