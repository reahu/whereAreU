using System;
using UnityEngine;
using WhereAreU.Core.Common;
using WhereAreU.Core.Events;
using WhereAreU.Gameplay.Backdrop;

namespace WhereAreU.Gameplay.Level
{
    /// <summary>
    /// A student hiding on a roof (R8). Answers Pich's Call while hidden; when Pich approaches,
    /// stands up, drops down off roofs/steps with gravity, and runs off to the left along solid ground
    /// like the fleeing crowd. Decorative only (no collider, no Rigidbody2D, no text).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class HidingStudent : MonoBehaviour, ICallResponder
    {
        private const float CallTwitchSeconds = 0.25f;
        private const float CallTwitchOffsetUnits = 2f / 64f;
        private const float MaxStepDt = 0.05f;
        private const float GroundProbeHeight = 0.14f;
        private const float GroundSnapDistance = 0.12f;
        private const float WallProbeHeight = 0.45f;
        private const float BodyHalfWidth = 0.25f;
        private const float OffscreenDespawnMargin = 2f;
        private const float VoidDespawnDrop = 25f;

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

        [Tooltip("Downward gravity when dropping off roofs or steps.")]
        [SerializeField, Min(1f)] private float _gravity = 50f;

        [Tooltip("Maximum downward falling speed (units/s).")]
        [SerializeField, Min(1f)] private float _maxFallSpeed = 18f;

        [Tooltip("Small upward hop when stepping off a roof or step ledge.")]
        [SerializeField, Min(0f)] private float _ledgeHopSpeed = 2.5f;

        [Tooltip("Upward jump velocity if a solid step blocks the flee path on the ground.")]
        [SerializeField, Min(0f)] private float _stepJumpSpeed = 17.5f;

        [Tooltip("Horizontal distance left of start after which the student may disable off-screen.")]
        [SerializeField, Min(5f)] private float _despawnDistance = 25f;

        private SpriteRenderer _renderer;
        private Transform _player;
        private UnityEngine.Camera _camera;
        private Vector3 _startPosition;
        private float _clipTime;
        private float _twitchRemaining;
        private float _verticalVelocity;
        private Sprite _lastSprite;
        private bool _isFleeing;
        private bool _isGrounded;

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

        /// <summary>
        /// True while fleeing and standing on a solid World surface.
        /// </summary>
        public bool IsGrounded => _isGrounded;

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
            var dt = Mathf.Min(Time.deltaTime, MaxStepDt);
            if (dt <= 0f)
            {
                return;
            }

            _clipTime += dt;

            if (_isFleeing)
            {
                StepFlee(dt);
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
            _verticalVelocity = 0f;
            transform.position = _startPosition;
            _renderer.flipX = true;

            var worldMask = Layers.Mask(Layers.World);
            var groundHit = Physics2D.Raycast(
                new Vector2(_startPosition.x, _startPosition.y + GroundProbeHeight),
                Vector2.down,
                GroundProbeHeight + GroundSnapDistance,
                worldMask);
            if (groundHit.collider != null && groundHit.fraction > 0f && groundHit.normal.y > 0.5f)
            {
                _isGrounded = true;
                transform.position = new Vector3(_startPosition.x, groundHit.point.y, _startPosition.z);
            }
            else
            {
                _isGrounded = false;
            }

            ApplyFrame(_runFrames, _runFps);
        }

        private void StepFlee(float dt)
        {
            var pos = transform.position;
            var worldMask = Layers.Mask(Layers.World);

            var moveDist = _runSpeed * dt;
            var nextX = pos.x - moveDist;

            // Never clip through solid walls; hop over climbable steps when grounded.
            var wallHit = Physics2D.Raycast(
                new Vector2(pos.x, pos.y + WallProbeHeight),
                Vector2.left,
                moveDist + BodyHalfWidth,
                worldMask);
            if (wallHit.collider != null && wallHit.fraction > 0f)
            {
                nextX = Mathf.Max(nextX, wallHit.point.x + BodyHalfWidth);
                if (_isGrounded && _stepJumpSpeed > 0f)
                {
                    _verticalVelocity = _stepJumpSpeed;
                    _isGrounded = false;
                }
            }

            var nextY = pos.y;
            if (_isGrounded)
            {
                var groundHit = Physics2D.Raycast(
                    new Vector2(nextX, pos.y + GroundProbeHeight),
                    Vector2.down,
                    GroundProbeHeight + GroundSnapDistance,
                    worldMask);

                if (groundHit.collider != null && groundHit.fraction > 0f && groundHit.normal.y > 0.5f)
                {
                    nextY = groundHit.point.y;
                    _verticalVelocity = 0f;
                }
                else
                {
                    // Stepped off a roof or step ledge: brief natural hop, then fall under gravity.
                    _isGrounded = false;
                    _verticalVelocity = Mathf.Max(_ledgeHopSpeed - _gravity * dt, -_maxFallSpeed);
                    nextY = pos.y + _verticalVelocity * dt;
                }
            }
            else
            {
                _verticalVelocity = Mathf.Max(_verticalVelocity - _gravity * dt, -_maxFallSpeed);
                nextY = pos.y + _verticalVelocity * dt;

                if (_verticalVelocity <= 0f)
                {
                    var probeStartY = pos.y + GroundProbeHeight;
                    var probeDistance = probeStartY - nextY + 0.02f;
                    var landHit = Physics2D.Raycast(
                        new Vector2(nextX, probeStartY),
                        Vector2.down,
                        probeDistance,
                        worldMask);

                    if (landHit.collider != null && landHit.fraction > 0f && landHit.normal.y > 0.5f)
                    {
                        nextY = landHit.point.y;
                        _verticalVelocity = 0f;
                        _isGrounded = true;
                    }
                }
            }

            pos.x = nextX;
            pos.y = nextY;
            transform.position = pos;

            if (_isGrounded)
            {
                ApplyFrame(_runFrames, _runFps);
            }
            else
            {
                ApplyStaticFrame(_runFrames, 0);
            }

            if (pos.y < _startPosition.y - VoidDespawnDrop || ShouldDespawn(pos.x))
            {
                gameObject.SetActive(false);
            }
        }

        private bool ShouldDespawn(float x)
        {
            if (_startPosition.x - x < _despawnDistance)
            {
                return false;
            }

            if (_camera == null)
            {
                _camera = UnityEngine.Camera.main;
            }

            if (_camera != null && _camera.orthographic)
            {
                var halfWidth = _camera.orthographicSize * _camera.aspect;
                var viewLeftX = _camera.transform.position.x - halfWidth;
                if (x > viewLeftX - OffscreenDespawnMargin && _startPosition.x - x < _despawnDistance * 3f)
                {
                    return false;
                }
            }

            return true;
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

        private void ApplyStaticFrame(Sprite[] frames, int index)
        {
            if (frames == null || frames.Length == 0 || _renderer == null)
            {
                return;
            }

            var clamped = Mathf.Clamp(index, 0, frames.Length - 1);
            var sprite = frames[clamped];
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
