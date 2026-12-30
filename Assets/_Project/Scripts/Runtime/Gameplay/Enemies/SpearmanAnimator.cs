using System;
using UnityEngine;
using WhereAreU.Core.Events;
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
        private const float BrightFlashSeconds = 0.06f;
        private const float StingFlashSeconds = 0.10f;
        private const float MinShudderSeconds = 0.08f;
        private const float RecoilSeconds = 0.18f;
        private const float ShudderAmplitudeUnits = 2f / 64f;
        private const float RecoilDistanceUnits = 3f / 64f;
        private const float ShudderFrequency = 60f;
        private const float PixelSize = 1f / 64f;
        private const float FadeSeconds = 0.6f;

        private static readonly int s_colorPropertyId = Shader.PropertyToID("_Color");
        private static readonly Color s_brightFlashColor = new(3.0f, 2.5f, 2.3f, 1f);
        private static readonly Color s_stingFlashColor = new(1.55f, 0.62f, 0.58f, 1f);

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
        private Transform _visualTransform;
        private Vector3 _restVisualPosition;
        private MaterialPropertyBlock _propertyBlock;
        private Color _lastShaderTint = Color.white;
        private float _clipTime;
        private Sprite[] _currentClip;
        private float _flashElapsed;
        private float _flashDuration;
        private float _shudderRemaining;
        private float _shudderElapsed;
        private float _recoilRemaining;
        private float _recoilSign = 1f;
        private int _hitPulseCount;

        private void Awake()
        {
            _spearman = GetComponent<Spearman>();
            _health = GetComponent<Health>();
            _propertyBlock = new MaterialPropertyBlock();

            if (_renderer != null)
            {
                _visualTransform = _renderer.transform;
                _restVisualPosition = _visualTransform.localPosition;
            }
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
            EventBus<PlayerRespawned>.Subscribe(OnPlayerRespawned);
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            EventBus<PlayerRespawned>.Unsubscribe(OnPlayerRespawned);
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

            var dt = Time.deltaTime;
            UpdateHitFlash(dt, brain);
            UpdateVisualRecoil(dt);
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
                    return _hurt.Length >= 2
                        ? (brain.StateProgress < 0.55f ? _hurt[0] : _hurt[1])
                        : PickByProgress(_hurt, brain.StateProgress);
                case SpearmanState.Down:
                    return _down[ParallaxMath.OneShotFrame(brain.TimeInState, _downFps, _down.Length)];
                default:
                    return Mathf.Abs(brain.WalkSpeed) > 0f ? PickLooping(_walk, _walkFps) : PickLooping(_idle, _idleFps);
            }
        }

        private void UpdateHitFlash(float dt, SpearmanBrain brain)
        {
            var shaderTint = Color.white;
            if (_flashElapsed < _flashDuration)
            {
                _flashElapsed += dt;
                if (_flashElapsed < BrightFlashSeconds)
                {
                    shaderTint = s_brightFlashColor;
                }
                else if (_flashElapsed < _flashDuration)
                {
                    var t = (_flashElapsed - BrightFlashSeconds) / StingFlashSeconds;
                    shaderTint = Color.Lerp(s_stingFlashColor, Color.white, Mathf.Clamp01(t));
                }
            }

            if (_lastShaderTint != shaderTint)
            {
                _lastShaderTint = shaderTint;
                _renderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(s_colorPropertyId, shaderTint);
                _renderer.SetPropertyBlock(_propertyBlock);
            }

            var color = Color.white;
            if (brain.State == SpearmanState.Down)
            {
                color.a = Mathf.Clamp01((Spearman.GoneSeconds - brain.TimeInState) / FadeSeconds);
            }

            if (_renderer.color != color)
            {
                _renderer.color = color;
            }
        }

        private void UpdateVisualRecoil(float dt)
        {
            if (_visualTransform == null)
            {
                return;
            }

            var offsetX = 0f;
            if (_shudderRemaining > 0f || _spearman.IsInHitStop)
            {
                _shudderRemaining = Mathf.Max(0f, _shudderRemaining - dt);
                _shudderElapsed += dt;
                var phase = ((int)(_shudderElapsed * ShudderFrequency) + _hitPulseCount) % 2 == 0 ? 1f : -1f;
                offsetX = phase * _recoilSign * ShudderAmplitudeUnits;
            }
            else if (_recoilRemaining > 0f)
            {
                _recoilRemaining = Mathf.Max(0f, _recoilRemaining - dt);
                var t = _recoilRemaining / RecoilSeconds;
                offsetX = _recoilSign * RecoilDistanceUnits * t;
            }

            var snappedX = Mathf.Round(offsetX / PixelSize) * PixelSize;
            var targetPosition = new Vector3(_restVisualPosition.x + snappedX, _restVisualPosition.y, _restVisualPosition.z);
            if (_visualTransform.localPosition != targetPosition)
            {
                _visualTransform.localPosition = targetPosition;
            }
        }

        private Sprite PickLooping(Sprite[] frames, float fps)
        {
            if (!_spearman.IsInHitStop)
            {
                _clipTime = ReferenceEquals(_currentClip, frames) ? _clipTime + Time.deltaTime : 0f;
                _currentClip = frames;
            }

            return frames[ParallaxMath.FlipbookFrame(_clipTime, fps, frames.Length, 0)];
        }

        private static Sprite PickByProgress(Sprite[] frames, float progress)
        {
            return frames[Mathf.Min(frames.Length - 1, (int)(progress * frames.Length))];
        }

        private void OnDamaged(HitInfo hit)
        {
            _flashElapsed = 0f;
            _flashDuration = BrightFlashSeconds + StingFlashSeconds;
            _shudderRemaining = Mathf.Max(MinShudderSeconds, hit.HitStopSeconds);
            _shudderElapsed = 0f;
            _recoilRemaining = RecoilSeconds;
            _recoilSign = hit.Knockback.x == 0f ? -_spearman.Brain.Facing : (hit.Knockback.x > 0f ? 1f : -1f);
            _hitPulseCount++;
        }

        private void OnPlayerRespawned(PlayerRespawned _)
        {
            _flashElapsed = _flashDuration;
            _shudderRemaining = 0f;
            _recoilRemaining = 0f;

            if (_visualTransform != null)
            {
                _visualTransform.localPosition = _restVisualPosition;
            }

            if (_lastShaderTint != Color.white)
            {
                _lastShaderTint = Color.white;
                _renderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(s_colorPropertyId, Color.white);
                _renderer.SetPropertyBlock(_propertyBlock);
            }
        }
    }
}
