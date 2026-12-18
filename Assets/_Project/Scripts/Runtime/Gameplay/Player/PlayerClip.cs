namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Animation clip identifiers played by <see cref="PlayerAnimator"/>.
    /// Locomotion clips come first; future action and skill clips append to this enum.
    /// </summary>
    public enum PlayerClip
    {
        Idle = 0,
        Run = 1,
        Jump = 2,
        Fall = 3,
    }
}
