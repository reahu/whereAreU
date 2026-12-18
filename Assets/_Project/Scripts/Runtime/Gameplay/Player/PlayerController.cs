using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Events;
using WhereAreU.Core.Input;
using WhereAreU.Core.StateMachine;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Reads <see cref="InputReader"/> in <see cref="Update"/>, forwards intents to <see cref="PlayerMotor2D"/>,
    /// manages the player locomotion state machine, and broadcasts spawn/despawn events.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMotor2D))]
    public sealed class PlayerController : MonoBehaviour
    {
        private const float MoveThreshold = 0.05f;

        private PlayerMotor2D _motor;
        private PlayerActions _actions;
        private InputReader _input;
        private bool _isSubscribedToInput;

        private readonly StateMachine _stateMachine = new();
        private LocomotionState _idleState;
        private LocomotionState _moveState;
        private LocomotionState _jumpState;
        private LocomotionState _fallState;

        /// <summary>
        /// Current locomotion state of the player.
        /// </summary>
        public PlayerLocomotionState CurrentState { get; private set; } = PlayerLocomotionState.Idle;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor2D>();
            TryGetComponent(out _actions);
            _idleState = new LocomotionState(this, PlayerLocomotionState.Idle);
            _moveState = new LocomotionState(this, PlayerLocomotionState.Move);
            _jumpState = new LocomotionState(this, PlayerLocomotionState.Jump);
            _fallState = new LocomotionState(this, PlayerLocomotionState.Fall);
        }

        private void OnEnable()
        {
            TryBindInput();
        }

        private void Start()
        {
            TryBindInput();
            _stateMachine.ChangeState(_idleState);
            EventBus<PlayerSpawned>.Raise(new PlayerSpawned(transform));
        }

        private void OnDisable()
        {
            UnbindInput();
        }

        private void OnDestroy()
        {
            UnbindInput();
            EventBus<PlayerDespawned>.Raise(new PlayerDespawned());
        }

        private void Update()
        {
            if (_input != null && _input.IsGameplayEnabled)
            {
                _motor.SetMoveInput(_input.MoveValue);
            }

            UpdateLocomotionState();
            _stateMachine.Tick(Time.deltaTime);
        }

        private void FixedUpdate()
        {
            _stateMachine.FixedTick(Time.fixedDeltaTime);
        }

        private void TryBindInput()
        {
            if (_isSubscribedToInput)
            {
                return;
            }

            if (!Services.TryGet<InputReader>(out var reader))
            {
                return;
            }

            _input = reader;
            _input.JumpPressed += OnJumpPressed;
            _input.JumpReleased += OnJumpReleased;
            _input.AttackPressed += OnAttackPressed;
            _input.DodgePressed += OnDodgePressed;
            _input.Skill1Pressed += OnSkill1Pressed;
            _input.Skill2Pressed += OnSkill2Pressed;
            _isSubscribedToInput = true;
        }

        private void UnbindInput()
        {
            if (!_isSubscribedToInput || _input == null)
            {
                return;
            }

            _input.JumpPressed -= OnJumpPressed;
            _input.JumpReleased -= OnJumpReleased;
            _input.AttackPressed -= OnAttackPressed;
            _input.DodgePressed -= OnDodgePressed;
            _input.Skill1Pressed -= OnSkill1Pressed;
            _input.Skill2Pressed -= OnSkill2Pressed;
            _isSubscribedToInput = false;
        }

        private void OnJumpPressed()
        {
            _actions?.NotifyJumpPressed();
            _motor.RequestJump();
        }

        private void OnJumpReleased()
        {
            _motor.ReleaseJump();
        }

        private void OnAttackPressed()
        {
            _actions?.RequestAttack();
        }

        private void OnDodgePressed()
        {
            _actions?.RequestDodge();
        }

        private void OnSkill1Pressed()
        {
            _actions?.RequestSkill(0);
        }

        private void OnSkill2Pressed()
        {
            _actions?.RequestSkill(1);
        }

        private void UpdateLocomotionState()
        {
            LocomotionState desired;
            if (!_motor.IsGrounded)
            {
                desired = _motor.VerticalSpeed >= 0f ? _jumpState : _fallState;
            }
            else if (_motor.HorizontalSpeed > MoveThreshold)
            {
                desired = _moveState;
            }
            else
            {
                desired = _idleState;
            }

            if (!ReferenceEquals(_stateMachine.CurrentState, desired))
            {
                _stateMachine.ChangeState(desired);
            }
        }

        private sealed class LocomotionState : IState
        {
            private readonly PlayerController _owner;
            private readonly PlayerLocomotionState _stateId;

            public LocomotionState(PlayerController owner, PlayerLocomotionState stateId)
            {
                _owner = owner;
                _stateId = stateId;
            }

            public void Enter()
            {
                _owner.CurrentState = _stateId;
            }

            public void Exit()
            {
            }

            public void Tick(float deltaTime)
            {
            }

            public void FixedTick(float fixedDeltaTime)
            {
            }
        }
    }
}
