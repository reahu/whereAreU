namespace WhereAreU.Gameplay.Level
{
    /// <summary>
    /// Distinguishes friendly listeners (answered at 12 u with a screen-edge marker) from enemies
    /// (alerted at 8 u to come investigate).
    /// </summary>
    public enum CallResponderKind
    {
        HidingPerson = 0,
        Enemy = 1,
    }
}
