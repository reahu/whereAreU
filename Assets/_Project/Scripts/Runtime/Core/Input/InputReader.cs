using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WhereAreU.Core.Input
{
    /// <summary>
    /// Plain C# facade over the generated <see cref="GameInput"/> wrapper.
    /// Exposes typed input events, cached state, and exclusive Player/UI action-map switching.
    /// </summary>
    public sealed class InputReader : GameInput.IPlayerActions, IDisposable
    {
        private const string KeyboardMouseGroup = "Keyboard&Mouse";
        private const string GamepadGroup = "Gamepad";

        private readonly GameInput _input;
        private bool _disposed;
        private bool _isUsingGamepad;

        /// <summary>
        /// Current movement vector from the Player action map.
        /// </summary>
        public Vector2 MoveValue { get; private set; }

        /// <summary>
        /// Whether Sprint is currently held.
        /// </summary>
        public bool IsSprinting { get; private set; }

        /// <summary>
        /// Whether Crouch is currently held.
        /// </summary>
        public bool IsCrouching { get; private set; }

        /// <summary>
        /// Whether the Player gameplay action map is currently enabled.
        /// </summary>
        public bool IsGameplayEnabled => !_disposed && _input.Player.enabled;

        /// <summary>
        /// Whether the UI action map is currently enabled.
        /// </summary>
        public bool IsUIEnabled => !_disposed && _input.UI.enabled;

        /// <summary>
        /// Whether the UI Submit button (Enter, gamepad A) is currently held.
        /// </summary>
        public bool IsSubmitHeld => IsUIEnabled && _input.UI.Submit.IsPressed();

        /// <summary>
        /// True when the most recent player input came from a gamepad.
        /// </summary>
        public bool IsUsingGamepad => _isUsingGamepad;

        public event Action<Vector2> Move;
        public event Action JumpPressed;
        public event Action JumpReleased;
        public event Action AttackPressed;
        public event Action DodgePressed;
        public event Action Skill1Pressed;
        public event Action Skill2Pressed;
        public event Action CallPressed;
        public event Action InteractPressed;
        public event Action<bool> SprintChanged;
        public event Action<bool> CrouchChanged;
        public event Action PausePressed;
        public event Action CancelPressed;
        public event Action<bool> InputDeviceChanged;

        /// <summary>
        /// Creates a new <see cref="InputReader"/> with all action maps initially disabled.
        /// </summary>
        public InputReader()
        {
            _input = new GameInput();
            _input.Player.SetCallbacks(this);
            _input.UI.Cancel.performed += OnCancelPerformed;
            DisableAll();
        }

        /// <summary>
        /// Enables the Player action map and disables the UI action map.
        /// </summary>
        public void EnableGameplayInput()
        {
            ThrowIfDisposed();
            _input.UI.Disable();
            _input.Player.Enable();
        }

        /// <summary>
        /// Enables the UI action map and disables the Player action map.
        /// </summary>
        public void EnableUIInput()
        {
            ThrowIfDisposed();
            _input.Player.Disable();
            ResetGameplayState();
            _input.UI.Enable();
        }

        /// <summary>
        /// Disables both Player and UI action maps and clears held gameplay input state.
        /// </summary>
        public void DisableAll()
        {
            if (_disposed)
            {
                return;
            }

            _input.Player.Disable();
            _input.UI.Disable();
            ResetGameplayState();
        }

        /// <summary>
        /// Unsubscribes all callbacks, disables all action maps, and releases underlying input resources.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            DisableAll();
            _input.Player.RemoveCallbacks(this);
            _input.UI.Cancel.performed -= OnCancelPerformed;
            if (Application.isPlaying)
            {
                _input.Dispose();
            }
            else if (_input.asset != null)
            {
                UnityEngine.Object.DestroyImmediate(_input.asset);
            }

            _disposed = true;
        }

        /// <summary>
        /// Returns true when <paramref name="actionName"/> matches an action in the Player map.
        /// </summary>
        public bool HasPlayerAction(string actionName)
        {
            if (_disposed || string.IsNullOrEmpty(actionName))
            {
                return false;
            }

            return _input.Player.Get().FindAction(actionName, throwIfNotFound: false) != null;
        }

        /// <summary>
        /// Returns a short readable button name for a Player action in the active (or specified) device scheme.
        /// </summary>
        public string GetActionDisplayName(string actionName, bool? useGamepadOverride = null)
        {
            if (_disposed || string.IsNullOrEmpty(actionName))
            {
                return string.Empty;
            }

            var action = _input.Player.Get().FindAction(actionName, throwIfNotFound: false);
            if (action == null)
            {
                return string.Empty;
            }

            var useGamepad = useGamepadOverride ?? _isUsingGamepad;
            var canonical = action.name;
            if (string.Equals(canonical, "Move", StringComparison.OrdinalIgnoreCase))
            {
                return useGamepad ? "Left Stick" : "A / D";
            }

            if (string.Equals(canonical, "Jump", StringComparison.OrdinalIgnoreCase))
            {
                return useGamepad ? "A" : "Space";
            }

            if (string.Equals(canonical, "Dodge", StringComparison.OrdinalIgnoreCase))
            {
                return useGamepad ? "RB" : "K";
            }

            if (string.Equals(canonical, "Attack", StringComparison.OrdinalIgnoreCase))
            {
                return useGamepad ? "X" : "J";
            }

            if (string.Equals(canonical, "Call", StringComparison.OrdinalIgnoreCase))
            {
                return useGamepad ? "D-Pad Up" : "Q";
            }

            if (string.Equals(canonical, "Interact", StringComparison.OrdinalIgnoreCase))
            {
                return useGamepad ? "Y" : "E";
            }

            if (string.Equals(canonical, "Skill1", StringComparison.OrdinalIgnoreCase))
            {
                return useGamepad ? "RT" : "U";
            }

            if (string.Equals(canonical, "Skill2", StringComparison.OrdinalIgnoreCase))
            {
                return useGamepad ? "LT" : "I";
            }

            var group = useGamepad ? GamepadGroup : KeyboardMouseGroup;
            var display = action.GetBindingDisplayString(
                InputBinding.DisplayStringOptions.DontIncludeInteractions,
                group: group);
            return !string.IsNullOrEmpty(display) ? display : canonical;
        }

        /// <summary>
        /// Replaces every <c>{action}</c> token in <paramref name="template"/> with the active device's button name.
        /// </summary>
        public string FormatActionTokens(string template)
        {
            return ControlHintFormatter.Format(template, token => GetActionDisplayName(token));
        }

        public void OnMove(InputAction.CallbackContext context)
        {
            TrackDevice(context);
            MoveValue = context.ReadValue<Vector2>();
            Move?.Invoke(MoveValue);
        }

        public void OnLook(InputAction.CallbackContext context)
        {
        }

        public void OnAttack(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                TrackDevice(context);
                AttackPressed?.Invoke();
            }
        }

        public void OnInteract(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                TrackDevice(context);
                InteractPressed?.Invoke();
            }
        }

        public void OnCrouch(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                TrackDevice(context);
                SetCrouching(true);
            }
            else if (context.canceled)
            {
                SetCrouching(false);
            }
        }

        public void OnJump(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                TrackDevice(context);
                JumpPressed?.Invoke();
            }
            else if (context.canceled)
            {
                JumpReleased?.Invoke();
            }
        }

        public void OnPrevious(InputAction.CallbackContext context)
        {
        }

        public void OnNext(InputAction.CallbackContext context)
        {
        }

        public void OnSprint(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                TrackDevice(context);
                SetSprinting(true);
            }
            else if (context.canceled)
            {
                SetSprinting(false);
            }
        }

        public void OnPause(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                TrackDevice(context);
                PausePressed?.Invoke();
            }
        }

        public void OnDodge(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                TrackDevice(context);
                DodgePressed?.Invoke();
            }
        }

        public void OnSkill1(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                TrackDevice(context);
                Skill1Pressed?.Invoke();
            }
        }

        public void OnSkill2(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                TrackDevice(context);
                Skill2Pressed?.Invoke();
            }
        }

        public void OnCall(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                TrackDevice(context);
                CallPressed?.Invoke();
            }
        }

        private void TrackDevice(InputAction.CallbackContext context)
        {
            var device = context.control?.device;
            if (device == null)
            {
                return;
            }

            bool isGamepad;
            if (device is Gamepad)
            {
                isGamepad = true;
            }
            else if (device is Keyboard or Mouse)
            {
                isGamepad = false;
            }
            else
            {
                return;
            }

            if (_isUsingGamepad == isGamepad)
            {
                return;
            }

            _isUsingGamepad = isGamepad;
            InputDeviceChanged?.Invoke(_isUsingGamepad);
        }

        private void OnCancelPerformed(InputAction.CallbackContext context)
        {
            CancelPressed?.Invoke();
        }

        private void SetSprinting(bool value)
        {
            if (IsSprinting == value)
            {
                return;
            }

            IsSprinting = value;
            SprintChanged?.Invoke(value);
        }

        private void SetCrouching(bool value)
        {
            if (IsCrouching == value)
            {
                return;
            }

            IsCrouching = value;
            CrouchChanged?.Invoke(value);
        }

        private void ResetGameplayState()
        {
            if (MoveValue != Vector2.zero)
            {
                MoveValue = Vector2.zero;
                Move?.Invoke(Vector2.zero);
            }

            SetSprinting(false);
            SetCrouching(false);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(InputReader));
            }
        }
    }
}
