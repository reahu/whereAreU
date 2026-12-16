using System;
using System.Collections.Generic;

namespace WhereAreU.Core.StateMachine
{
    /// <summary>
    /// Generic finite state machine that queues re-entrant transitions requested during Enter or Exit.
    /// </summary>
    public sealed class StateMachine
    {
        private readonly Queue<IState> _pendingTransitions = new();
        private bool _isTransitioning;

        /// <summary>
        /// The currently active state, or null before the first transition.
        /// </summary>
        public IState CurrentState { get; private set; }

        /// <summary>
        /// Raised after each transition completes, passing (previousState, nextState).
        /// </summary>
        public event Action<IState, IState> StateChanged;

        /// <summary>
        /// Transitions to <paramref name="next"/>. Calls made during Enter or Exit are queued instead of re-entering.
        /// </summary>
        public void ChangeState(IState next)
        {
            if (_isTransitioning)
            {
                _pendingTransitions.Enqueue(next);
                return;
            }

            _isTransitioning = true;
            try
            {
                var target = next;
                while (true)
                {
                    var previous = CurrentState;
                    if (previous != null)
                    {
                        previous.Exit();
                    }

                    CurrentState = target;

                    if (target != null)
                    {
                        target.Enter();
                    }

                    StateChanged?.Invoke(previous, target);

                    if (_pendingTransitions.Count == 0)
                    {
                        break;
                    }

                    target = _pendingTransitions.Dequeue();
                }
            }
            finally
            {
                _isTransitioning = false;
            }
        }

        /// <summary>
        /// Forwards a frame tick to the active state.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (CurrentState != null)
            {
                CurrentState.Tick(deltaTime);
            }
        }

        /// <summary>
        /// Forwards a fixed physics tick to the active state.
        /// </summary>
        public void FixedTick(float fixedDeltaTime)
        {
            if (CurrentState != null)
            {
                CurrentState.FixedTick(fixedDeltaTime);
            }
        }
    }
}
