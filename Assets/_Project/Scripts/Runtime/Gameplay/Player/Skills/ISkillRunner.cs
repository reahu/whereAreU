namespace WhereAreU.Gameplay.Player.Skills
{
    /// <summary>
    /// Stateful per-slot execution runner created once in <c>Awake</c> by a <see cref="PlayerSkillDefinition"/>.
    /// Timing and cooldowns are always arbitrated by <see cref="PlayerActionLogic"/>.
    /// </summary>
    public interface ISkillRunner
    {
        void Begin();
        void FixedTick(float dt, ActionPhase phase);
        void End();
    }
}
