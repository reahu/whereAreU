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
        private readonly GameInput _input;
        private bool _disposed;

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

        public event Action<Vector2> Move;
        public event Action JumpPressed;
        public event Action JumpReleased;
        public event Action AttackPressed;
        public event Action DodgePressed;
        public event Action Skill1Pressed;
        public event Action Skill2Pressed;
        public event Action InteractPressed;
        public event Action<bool> SprintChanged;
        public event Action<bool> CrouchChanged;
        public event Action PausePressed;
        public event Action CancelPressed;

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

        public void OnMove(InputAction.CallbackContext context)
        {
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
                AttackPressed?.Invoke();
            }
        }

        public void OnInteract(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                InteractPressed?.Invoke();
            }
        }

        public void OnCrouch(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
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
                PausePressed?.Invoke();
            }
        }

        public void OnDodge(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                DodgePressed?.Invoke();
            }
        }

        public void OnSkill1(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                Skill1Pressed?.Invoke();
            }
        }

        public void OnSkill2(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                Skill2Pressed?.Invoke();
            }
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
