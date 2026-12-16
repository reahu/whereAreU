namespace WhereAreU.Core.StateMachine
{
    /// <summary>
    /// Contract for states executed by <see cref="StateMachine"/>.
    /// </summary>
    public interface IState
    {
        /// <summary>
        /// Called once when the state becomes active.
        /// </summary>
        void Enter();

        /// <summary>
        /// Called once immediately before leaving the state.
        /// </summary>
        void Exit();

        /// <summary>
        /// Called each frame while the state is active.
        /// </summary>
        void Tick(float deltaTime);

        /// <summary>
        /// Called each fixed physics step while the state is active.
        /// </summary>
        void FixedTick(float fixedDeltaTime);
    }
}
