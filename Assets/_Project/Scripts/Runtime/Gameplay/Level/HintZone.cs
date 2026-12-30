using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Events;
using WhereAreU.Core.Input;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Gameplay.Level
{
    /// <summary>
    /// Trigger zone that displays a localized control hint while the player is inside,
    /// and hides it permanently after the player performs <see cref="_completeAction"/> once.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public sealed class HintZone : MonoBehaviour
    {
        private const float MoveCompleteThreshold = 0.1f;

        [Tooltip("Story.csv key for the hint text (e.g. 'hint.jump').")]
        [SerializeField] private string _textKey = "hint.jump";

        [Tooltip("Action that permanently dismisses this hint once performed.")]
        [SerializeField] private HintAction _completeAction = HintAction.Jump;

        private InputReader _input;
        private bool _isSubscribed;
        private bool _isPlayerInside;
        private bool _isCompleted;

        /// <summary>
        /// Story.csv key displayed while inside this zone.
        /// </summary>
        public string TextKey => _textKey;

        /// <summary>
        /// Action that permanently dismisses this hint.
        /// </summary>
        public HintAction CompleteAction => _completeAction;

        /// <summary>
        /// True once the player has performed <see cref="CompleteAction"/>.
        /// </summary>
        public bool IsCompleted => _isCompleted;

        private void OnEnable()
        {
            TryBindInput();
        }

        private void Start()
        {
            TryBindInput();
        }

        private void OnDisable()
        {
            UnbindInput();
            if (_isPlayerInside)
            {
                _isPlayerInside = false;
                EventBus<HintChanged>.Raise(new HintChanged(string.Empty));
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_isCompleted || !IsPlayer(other))
            {
                return;
            }

            TryBindInput();
            _isPlayerInside = true;
            EventBus<HintChanged>.Raise(new HintChanged(_textKey));
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!_isPlayerInside || !IsPlayer(other))
            {
                return;
            }

            _isPlayerInside = false;
            EventBus<HintChanged>.Raise(new HintChanged(string.Empty));
        }

        /// <summary>
        /// Marks the hint as done and hides it immediately if currently visible.
        /// </summary>
        public void MarkCompleted()
        {
            if (_isCompleted)
            {
                return;
            }

            _isCompleted = true;
            UnbindInput();

            if (_isPlayerInside)
            {
                _isPlayerInside = false;
                EventBus<HintChanged>.Raise(new HintChanged(string.Empty));
            }
        }

        private void TryBindInput()
        {
            if (_isSubscribed || _isCompleted || !Services.TryGet<InputReader>(out var reader))
            {
                return;
            }

            _input = reader;
            switch (_completeAction)
            {
                case HintAction.Move:
                    _input.Move += OnMove;
                    break;
                case HintAction.Jump:
                    _input.JumpPressed += OnActionPressed;
                    break;
                case HintAction.Dodge:
                    _input.DodgePressed += OnActionPressed;
                    break;
                case HintAction.Attack:
                    _input.AttackPressed += OnActionPressed;
                    break;
                case HintAction.Call:
                    _input.CallPressed += OnActionPressed;
                    break;
            }

            _isSubscribed = true;
        }

        private void UnbindInput()
        {
            if (!_isSubscribed || _input == null)
            {
                return;
            }

            switch (_completeAction)
            {
                case HintAction.Move:
                    _input.Move -= OnMove;
                    break;
                case HintAction.Jump:
                    _input.JumpPressed -= OnActionPressed;
                    break;
                case HintAction.Dodge:
                    _input.DodgePressed -= OnActionPressed;
                    break;
                case HintAction.Attack:
                    _input.AttackPressed -= OnActionPressed;
                    break;
                case HintAction.Call:
                    _input.CallPressed -= OnActionPressed;
                    break;
            }

            _isSubscribed = false;
        }

        private void OnMove(Vector2 value)
        {
            if (_input != null && _input.IsGameplayEnabled && Mathf.Abs(value.x) > MoveCompleteThreshold)
            {
                MarkCompleted();
            }
        }

        private void OnActionPressed()
        {
            if (_input != null && _input.IsGameplayEnabled)
            {
                MarkCompleted();
            }
        }

        private static bool IsPlayer(Collider2D collider)
        {
            return collider.TryGetComponent<PlayerMotor2D>(out _);
        }
    }
}
