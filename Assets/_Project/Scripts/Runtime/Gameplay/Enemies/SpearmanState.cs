namespace WhereAreU.Gameplay.Enemies
{
    /// <summary>
    /// What a spearman is doing.
    /// </summary>
    public enum SpearmanState
    {
        /// <summary>Walks around his post.</summary>
        Patrol,

        /// <summary>Has just seen the player and stands still.</summary>
        Notice,

        /// <summary>Walks towards the player.</summary>
        Chase,

        /// <summary>Pulls the spear back. This is the warning before every attack.</summary>
        Windup,

        /// <summary>The spear is out and hurts.</summary>
        Thrust,

        /// <summary>Pulls the spear in, open to attack.</summary>
        Recover,

        /// <summary>Knocked off balance by a hit.</summary>
        Stagger,

        /// <summary>Beaten.</summary>
        Down,

        /// <summary>Walks towards a heard call, waits briefly, then returns to his post.</summary>
        Investigate,
    }
}
