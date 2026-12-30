namespace WhereAreU.Core.Player
{
    /// <summary>
    /// Read-only HUD contract for querying the player's equipped skills and normalized cooldowns
    /// without coupling <c>WhereAreU.UI</c> to <c>WhereAreU.Gameplay</c>.
    /// </summary>
    public interface IPlayerSkillReadout
    {
        /// <summary>
        /// Number of skill slots exposed to the HUD.
        /// </summary>
        int SlotCount { get; }

        /// <summary>
        /// Display name of the skill in <paramref name="slot"/> (empty if unassigned).
        /// </summary>
        string GetSlotName(int slot);

        /// <summary>
        /// Normalized cooldown remaining for <paramref name="slot"/>: 1 = just cast, 0 = ready.
        /// </summary>
        float GetCooldown01(int slot);

        /// <summary>
        /// True when <paramref name="slot"/> is unlocked and should be shown on the HUD.
        /// </summary>
        bool IsSlotUnlocked(int slot);
    }
}
