using System;
using UnityEngine;
using WhereAreU.Core.Events;
using WhereAreU.Gameplay.Backdrop;

namespace WhereAreU.Gameplay.Level
{
    /// <summary>
    /// A student hiding on a roof (R8). Answers Pich's Call while hidden; when Pich approaches,
    /// stands up and runs off to the left like the fleeing crowd. Decorative only (no collider, no text).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class HidingStudent : MonoBehaviour, ICallResponder
    {
        private const float CallTwitchSeconds = 0.25f;
        private const float CallTwitchOffsetUnits = 2f / 64f;

        [Header("Animation")]
        [Tooltip("Sitting frames while hiding.")]
        [SerializeField] private Sprite[] _sitFrames = Array.Empty<Sprite>();

        [Tooltip("Running frames drawn facing right (flipped left when fleeing).")]
        [SerializeField] private Sprite[] _runFrames = Array.Empty<Sprite>();

        [SerializeField, Min(0.5f)] private float _sitFps = 1f;
        [SerializeField, Min(1f)] private float _runFps = 12f;

        [Header("Flee Behaviour")]
        [Tooltip("Distance at which Pich startles the student into running away.")]
        [SerializeField, Min(0.5f)] private float _fleeDistance = 2.5f;

        [Tooltip("Running speed to the left once startled.")]
        [SerializeField, Min(1f)] private float _runSpeed = 6f;

        [Tooltip("Horizontal distance left of start after which the student disables off-screen.")]
        [SerializeField, Min(5f)] private float _despawnDistance = 25f;

        private SpriteRenderer _renderer;
        private Transform _player;
        private Vector3 _startPosition;
        private float _clipTime;
        private float _twitchRemaining;
        private Sprite _lastSprite;
        private bool _isFleeing;

        /// <inheritdoc />
        public CallResponderKind ResponderKind => CallResponderKind.HidingPerson;

        /// <inheritdoc />
        public Vector2 CallPosition => transform.position;

        /// <inheritdoc />
        public bool CanRespondToCall => !_isFleeing && gameObject.activeInHierarchy;

        /// <summary>
        /// True once Pich came close and the student started running away.
        /// </summary>
        public bool IsFleeing => _isFleeing;

        private void Awake()
        {
            gameObject.layer = 0;
            _renderer = GetComponent<SpriteRenderer>();
            _startPosition = transform.position;
            ApplyFrame(_sitFrames, _sitFps);
        }

        private void OnEnable()
        {
            CallResponderRegistry.Register(this);
            EventBus<PlayerSpawned>.Subscribe(OnPlayerSpawned);
            EventBus<PlayerDespawned>.Subscribe(OnPlayerDespawned);
        }

        private void OnDisable()
        {
            CallResponderRegistry.Unregister(this);
            EventBus<PlayerSpawned>.Unsubscribe(OnPlayerSpawned);
            EventBus<PlayerDespawned>.Unsubscribe(OnPlayerDespawned);
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            _clipTime += dt;

            if (_isFleeing)
            {
                var pos = transform.position;
                pos.x -= _runSpeed * dt;
                transform.position = pos;
                ApplyFrame(_runFrames, _runFps);

                if (_startPosition.x - pos.x >= _despawnDistance)
                {
                    gameObject.SetActive(false);
                }

                return;
            }

            if (_twitchRemaining > 0f)
            {
                _twitchRemaining = Mathf.Max(0f, _twitchRemaining - dt);
                var lift = _twitchRemaining > 0f ? CallTwitchOffsetUnits : 0f;
                transform.position = new Vector3(_startPosition.x, _startPosition.y + lift, _startPosition.z);
            }

            ApplyFrame(_sitFrames, _sitFps);

            if (_player != null)
            {
                var sqrDist = ((Vector2)_player.position - (Vector2)transform.position).sqrMagnitude;
                if (sqrDist <= _fleeDistance * _fleeDistance)
                {
                    BeginFlee();
                }
            }
        }

        /// <inheritdoc />
        public void OnCallHeard(Vector2 callOrigin)
        {
            if (!_isFleeing)
            {
                _twitchRemaining = CallTwitchSeconds;
            }
        }

        private void BeginFlee()
        {
            _isFleeing = true;
            _twitchRemaining = 0f;
            _clipTime = 0f;
            transform.position = _startPosition;
            _renderer.flipX = true;
            ApplyFrame(_runFrames, _runFps);
        }

        private void ApplyFrame(Sprite[] frames, float fps)
        {
            if (frames == null || frames.Length == 0 || _renderer == null)
            {
                return;
            }

            var sprite = frames[ParallaxMath.FlipbookFrame(_clipTime, fps, frames.Length, 0)];
            if (!ReferenceEquals(_lastSprite, sprite))
            {
                _lastSprite = sprite;
                _renderer.sprite = sprite;
            }
        }

        private void OnPlayerSpawned(PlayerSpawned evt)
        {
            _player = evt.Player;
        }

        private void OnPlayerDespawned(PlayerDespawned _)
        {
            _player = null;
        }
    }
}
