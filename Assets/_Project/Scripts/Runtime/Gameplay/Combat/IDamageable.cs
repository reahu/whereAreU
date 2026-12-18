namespace WhereAreU.Gameplay.Combat
{
    /// <summary>
    /// Contract for any target that can receive combat hits.
    /// </summary>
    public interface IDamageable
    {
        /// <summary>
        /// Applies <paramref name="hit"/> to the target. Returns false if the hit was ignored
        /// (for example while invulnerable or already depleted).
        /// </summary>
        bool ReceiveHit(in HitInfo hit);
    }
}
