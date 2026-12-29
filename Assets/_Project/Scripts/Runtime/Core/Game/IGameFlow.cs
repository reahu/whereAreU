using System;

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
        /// Optional UI hook invoked on Cancel before GameFlow resumes from Pause; return true to consume Cancel.
        /// </summary>
        Func<bool> CancelInterceptor { get; set; }

        /// <summary>
        /// Starts a new game by loading the opening level and entering the Playing state.
        /// </summary>
        void StartNewGame();

        /// <summary>
        /// Loads a level scene by name and enters gameplay (or the level's opening cutscene).
        /// </summary>
        void LoadLevel(string sceneName);

        /// <summary>
        /// Returns to the main menu scene and enters the MainMenu state.
        /// </summary>
        void ReturnToMainMenu();

        /// <summary>
        /// Pauses gameplay or a cutscene, or resumes whichever was paused. Ignored in menus and scene changes.
        /// </summary>
        void TogglePause();

        /// <summary>
        /// Enters the Cutscene state: gameplay input off, time running. Safe to call while a level is still loading.
        /// </summary>
        void BeginCutscene();

        /// <summary>
        /// Ends the cutscene and gives control to the player.
        /// </summary>
        void EndCutscene();

        /// <summary>
        /// Exits the application (or stops Play Mode in the Editor).
        /// </summary>
        void QuitGame();
    }
}
