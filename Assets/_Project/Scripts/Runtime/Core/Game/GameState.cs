namespace WhereAreU.Core.Game
{
    /// <summary>
    /// High-level lifecycle states managed by the game flow state machine.
    /// </summary>
    public enum GameState
    {
        Boot,
        MainMenu,
        Playing,
        Paused,
        Cutscene,
    }
}
