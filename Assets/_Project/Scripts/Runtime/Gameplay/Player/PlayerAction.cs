namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// High-level player action currently arbitrated by <see cref="PlayerActionLogic"/>.
    /// </summary>
    public enum PlayerAction
    {
        None = 0,
        Attack = 1,
        AirAttack = 2,
        Dodge = 3,
        Skill = 4,
    }
}
