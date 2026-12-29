namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Animation clip identifiers played by <see cref="PlayerAnimator"/>.
    /// Locomotion clips come first; action and skill clips append cleanly without restructuring.
    /// </summary>
    public enum PlayerClip
    {
        Idle = 0,
        Run = 1,
        Jump = 2,
        Fall = 3,
        Attack1 = 4,
        Attack2 = 5,
        Attack3 = 6,
        AirAttack = 7,
        Dodge = 8,
        SkillLunge = 9,
        SkillThrow = 10,
        Hurt = 11,
        Down = 12,
    }
}
