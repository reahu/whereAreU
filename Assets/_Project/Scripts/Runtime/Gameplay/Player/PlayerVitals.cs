using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Audio;
using WhereAreU.Core.Common;
using WhereAreU.Core.Events;
using WhereAreU.Gameplay.Combat;
using WhereAreU.Gameplay.Interaction;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// What happens when the player is hit: pushed away, blinking, dying and coming back at the last checkpoint.
    /// Runs before <see cref="PlayerActions"/>, so losing control takes effect in the same step.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-20)]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(PlayerActions))]
    public sealed class PlayerVitals : MonoBehaviour
    {
        private Health _health;
        private PlayerActions _actions;
        private PlayerMotor2D _motor;
        private PlayerAnimator _animator;
        private Interactor2D _interactor;
        private PlayerHurtLogic _logic;

        private Vector2 _respawnPosition;
        private int _respawnFacing;
        private float _pushSpeedX;
        private bool _hadControl = true;

        /// <summary>
        /// The player's hearts.
        /// </summary>
        public Health Health => _health;

        /// <summary>
        /// True while the hurt pose should be shown.
        /// </summary>
        public bool IsHurt => _logic != null && _logic.HasNoControl;

        /// <summary>
        /// True from the last lost heart until the player is back.
        /// </summary>
        public bool IsDead => _logic != null && _logic.IsDead;

        /// <summary>
        /// Sets where the player comes back after dying.
        /// </summary>
        public void SetRespawnPoint(Vector2 position)
        {
            _respawnPosition = position;
            _respawnFacing = _motor.FacingDirection;
        }

        /// <summary>
        /// Refills all hearts.
        /// </summary>
        public void HealToFull()
        {
            _health.ResetToFull();
            RaiseHealthChanged();
        }

        private void Awake()
        {
            _health = GetComponent<Health>();
            _actions = GetComponent<PlayerActions>();
            _motor = GetComponent<PlayerMotor2D>();
            TryGetComponent(out _animator);
            TryGetComponent(out _interactor);

            if (_actions.Config == null)
            {
                Log.Error("[PlayerVitals] PlayerActions needs a PlayerCombatConfig.", this);
                enabled = false;
                return;
            }

            _logic = new PlayerHurtLogic(_actions.Config.ToHurtConfig());
            _health.IsProtected = IsProtected;
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
        }

        private void Start()
        {
            SetRespawnPoint(transform.position);
            RaiseHealthChanged();
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
        }

        private void FixedUpdate()
        {
            if (_logic.Step(Time.fixedDeltaTime))
            {
                Respawn();
            }

            if (_logic.HasNoControl)
            {
                HoldControl();
            }
            else if (!_hadControl)
            {
                _hadControl = true;
                _actions.Unblock();
            }
        }

        private void Update()
        {
            var renderer = _animator != null ? _animator.TargetRenderer : null;
            if (renderer != null && renderer.enabled != _logic.IsVisible)
            {
                renderer.enabled = _logic.IsVisible;
            }
        }

        private bool IsProtected()
        {
            return _logic.IsSafe || _actions.IsInvulnerable;
        }

        private void OnDamaged(HitInfo hit)
        {
            var config = _actions.Config;
            _logic.Hurt(_health.IsDepleted);
            _hadControl = false;

            var push = config.HurtPush;
            _pushSpeedX = hit.Knockback.x < 0f ? -push.x : push.x;
            // Turned towards the attacker, so the hurt pose always flies backwards.
            _motor.SetFacing(_pushSpeedX < 0f ? 1 : -1);
            _motor.Launch(new Vector2(_pushSpeedX, push.y));
            HoldControl();

            if (_actions.Fx != null)
            {
                _actions.Fx.SpawnHitSpark(transform.position);
            }

            if (config.HurtSfx != null && Services.TryGet<IAudioService>(out var audioService))
            {
                audioService.PlaySfx(config.HurtSfx, transform.position);
            }

            RaiseHealthChanged();
            if (_logic.IsDead)
            {
                SetInteraction(false);
                EventBus<PlayerDied>.Raise(new PlayerDied());
            }
        }

        private void HoldControl()
        {
            _actions.Block(new MotorConstraints(
                inputScale: 0f,
                hasOverrideVelocity: _logic.IsStunned,
                overrideVelocity: new Vector2(_pushSpeedX, _motor.Velocity.y),
                ignoreGravity: false,
                lockFacing: true,
                blockJump: true));
        }

        private void Respawn()
        {
            _logic.Respawn();
            _motor.Teleport(_respawnPosition);
            _motor.SetFacing(_respawnFacing);
            SetInteraction(true);
            HealToFull();
            EventBus<PlayerRespawned>.Raise(new PlayerRespawned());
        }

        private void SetInteraction(bool isEnabled)
        {
            if (_interactor != null)
            {
                _interactor.enabled = isEnabled;
            }
        }

        private void RaiseHealthChanged()
        {
            EventBus<PlayerHealthChanged>.Raise(new PlayerHealthChanged(_health.Current, _health.Max));
        }
    }
}
