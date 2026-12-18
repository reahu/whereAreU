namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Three-phase timing window shared by every player attack, dodge, and skill.
    /// </summary>
    public enum ActionPhase
    {
        Startup = 0,
        Active = 1,
        Recovery = 2,
    }
}
