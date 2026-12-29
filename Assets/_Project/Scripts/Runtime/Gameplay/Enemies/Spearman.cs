using System.Collections.Generic;
using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Audio;
using WhereAreU.Core.Common;
using WhereAreU.Core.Events;
using WhereAreU.Gameplay.Combat;
using WhereAreU.Gameplay.Level;

namespace WhereAreU.Gameplay.Enemies
{
    /// <summary>
    /// A spearman's body: looks for the player, moves as <see cref="SpearmanBrain"/> decides and hurts with the spear.
    /// He returns to his post when the player dies. Once beaten, he stays beaten.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    [RequireComponent(typeof(Health))]
    public sealed class Spearman : MonoBehaviour, ICallResponder
    {
        /// <summary>
        /// Seconds after being beaten until he is gone.
        /// </summary>
        public const float GoneSeconds = 2.2f;

        private const float PushDeceleration = 13f;
        private const float MaxHitStopSeconds = 0.08f;
        private const float StaggerHopSpeed = 2.6f;
        private const float DownHopSpeed = 3.0f;
        private const float FloorProbeDepth = 0.4f;
        private const float WallProbeDistance = 0.2f;

        [SerializeField] private SpearmanConfig _config;

        [Tooltip("Direction he faces at his post. 1 is right, -1 is left.")]
        [SerializeField, Range(-1, 1)] private int _startFacing = -1;

        private readonly List<Collider2D> _overlaps = new(4);
        private Rigidbody2D _body;
        private Collider2D _collider;
        private Health _health;
        private SpearmanBrain _brain;
        private ContactFilter2D _playerFilter;
        private int _worldMask;
        private Vector2 _home;
        private float _pushSpeed;
        private float _hitStopRemaining;
        private float _pendingHopSpeed;
        private bool _hasHitThisThrust;

        /// <summary>
        /// His decisions, for animation and tests.
        /// </summary>
        public SpearmanBrain Brain => _brain;

        /// <summary>
        /// His health.
        /// </summary>
        public Health Health => _health;

        /// <summary>
        /// True while paused briefly on the impact frame of a blow.
        /// </summary>
        public bool IsInHitStop => _hitStopRemaining > 0f;

        /// <inheritdoc />
        public CallResponderKind ResponderKind => CallResponderKind.Enemy;

        /// <inheritdoc />
        public Vector2 CallPosition => transform.position;

        /// <inheritdoc />
        public bool CanRespondToCall => _brain != null && _brain.State == SpearmanState.Patrol && gameObject.activeInHierarchy;

        /// <inheritdoc />
        public void OnCallHeard(Vector2 callOrigin)
        {
            if (_brain != null)
            {
                _brain.Hear(callOrigin.x);
            }
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();
            _health = GetComponent<Health>();
            _worldMask = Layers.Mask(Layers.World);
            _playerFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = Layers.Mask(Layers.Player),
                useTriggers = false,
            };

            _home = transform.position;
            _brain = new SpearmanBrain(_config.Settings, _home.x, _startFacing);
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
            EventBus<PlayerRespawned>.Subscribe(OnPlayerRespawned);
            CallResponderRegistry.Register(this);
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            EventBus<PlayerRespawned>.Unsubscribe(OnPlayerRespawned);
            CallResponderRegistry.Unregister(this);
        }

        private void FixedUpdate()
        {
            if (_hitStopRemaining > 0f)
            {
                _hitStopRemaining = Mathf.Max(0f, _hitStopRemaining - Time.fixedDeltaTime);
                _body.linearVelocity = new Vector2(0f, _body.linearVelocity.y);
                return;
            }

            var previousState = _brain.State;
            _brain.Step(Look(), Time.fixedDeltaTime);

            if (_brain.State != previousState)
            {
                OnStateEntered(_brain.State);
            }

            var velocityY = _body.linearVelocity.y;
            if (_pendingHopSpeed > 0f)
            {
                if (Mathf.Abs(velocityY) < 0.25f)
                {
                    velocityY = _pendingHopSpeed;
                }

                _pendingHopSpeed = 0f;
            }

            _pushSpeed = Mathf.MoveTowards(_pushSpeed, 0f, PushDeceleration * Time.fixedDeltaTime);
            _body.linearVelocity = new Vector2(_brain.WalkSpeed + _pushSpeed, velocityY);

            if (_brain.State == SpearmanState.Thrust && !_hasHitThisThrust)
            {
                _hasHitThisThrust = Strike();
            }
            else if (_brain.State == SpearmanState.Down && _brain.TimeInState >= GoneSeconds)
            {
                gameObject.SetActive(false);
            }
        }

        private void OnStateEntered(SpearmanState state)
        {
            if (state == SpearmanState.Notice)
            {
                PlaySfx(_config.NoticeSfx);
            }
            else if (state == SpearmanState.Thrust)
            {
                _hasHitThisThrust = false;
                PlaySfx(_config.ThrustSfx);
            }
        }

        private SpearmanBrain.Senses Look()
        {
            var bounds = _collider.bounds;
            var senses = new SpearmanBrain.Senses
            {
                X = _body.position.x,
                CanWalkLeft = CanWalk(bounds, -1f),
                CanWalkRight = CanWalk(bounds, 1f),
            };

            Vector2 eyes = bounds.center;
            if (Physics2D.OverlapCircle(eyes, _config.Settings.LoseRange, _playerFilter, _overlaps) == 0)
            {
                return senses;
            }

            var target = _overlaps[0];
            Vector2 targetCenter = target.bounds.center;
            senses.ToTarget = targetCenter - eyes;
            senses.HasTarget = target.TryGetComponent<Health>(out var targetHealth)
                && !targetHealth.IsDepleted
                && !Physics2D.Linecast(eyes, targetCenter, _worldMask);
            return senses;
        }

        private bool CanWalk(Bounds bounds, float side)
        {
            var frontX = bounds.center.x + side * bounds.extents.x;
            var hasWall = Physics2D.Raycast(new Vector2(frontX, bounds.center.y), new Vector2(side, 0f), WallProbeDistance, _worldMask);
            if (hasWall)
            {
                return false;
            }

            var toe = new Vector2(frontX + side * WallProbeDistance, bounds.min.y + 0.1f);
            return Physics2D.Raycast(toe, Vector2.down, FloorProbeDepth, _worldMask);
        }

        private bool Strike()
        {
            var offset = _config.SpearOffset;
            var center = new Vector2(_body.position.x + offset.x * _brain.Facing, _body.position.y + offset.y);
            var count = Physics2D.OverlapBox(center, _config.SpearSize, 0f, _playerFilter, _overlaps);
            for (var i = 0; i < count; i++)
            {
                if (_overlaps[i].TryGetComponent<IDamageable>(out var target)
                    && target.ReceiveHit(new HitInfo(_config.Damage, new Vector2(_brain.Facing, 0f), 0f, 0)))
                {
                    return true;
                }
            }

            return false;
        }

        private void OnDamaged(HitInfo hit)
        {
            var attackerSide = hit.Knockback.x == 0f ? _brain.Facing : (hit.Knockback.x > 0f ? -1 : 1);
            _brain.TakeHit(_health.IsDepleted, attackerSide);

            if (_brain.State is SpearmanState.Stagger or SpearmanState.Down)
            {
                _hitStopRemaining = Mathf.Clamp(hit.HitStopSeconds, 0f, MaxHitStopSeconds);
                _pushSpeed = hit.Knockback.x;
                _pendingHopSpeed = _brain.State == SpearmanState.Down ? DownHopSpeed : StaggerHopSpeed;
            }
        }

        private void OnPlayerRespawned(PlayerRespawned _)
        {
            if (_brain.State == SpearmanState.Down)
            {
                return;
            }

            _brain.Reset();
            _health.ResetToFull();
            _pushSpeed = 0f;
            _hitStopRemaining = 0f;
            _pendingHopSpeed = 0f;
            _body.linearVelocity = Vector2.zero;
            _body.position = _home;
            transform.position = _home;
        }

        private void PlaySfx(SoundDefinition sound)
        {
            if (sound != null && Services.TryGet<IAudioService>(out var audioService))
            {
                audioService.PlaySfx(sound, transform.position);
            }
        }
    }
}
