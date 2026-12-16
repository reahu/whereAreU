namespace WhereAreU.Core.Game
{
    /// <summary>
    /// High-level game lifecycle controller shared across Core, Gameplay, and UI.
    /// </summary>
    public interface IGameFlow
    {
        /// <summary>
        /// Current high-level lifecycle state.
        /// </summary>
        GameState CurrentState { get; }

        /// <summary>
        /// Starts a new game by loading the opening level and entering the Playing state.
        /// </summary>
        void StartNewGame();

        /// <summary>
        /// Returns to the main menu scene and enters the MainMenu state.
        /// </summary>
        void ReturnToMainMenu();

        /// <summary>
        /// Toggles between Playing and Paused states. Ignored outside gameplay.
        /// </summary>
        void TogglePause();

        /// <summary>
        /// Exits the application (or stops Play Mode in the Editor).
        /// </summary>
        void QuitGame();
    }
}
