using UnityEngine;

namespace WhereAreU.Gameplay.Combat
{
    /// <summary>
    /// Immutable description of a single combat strike delivered to an <see cref="IDamageable"/>.
    /// </summary>
    public readonly struct HitInfo
    {
        public int Damage { get; }
        public Vector2 Knockback { get; }
        public float HitStopSeconds { get; }
        public int SwingId { get; }

        public HitInfo(int damage, Vector2 knockback, float hitStopSeconds, int swingId)
        {
            Damage = damage;
            Knockback = knockback;
            HitStopSeconds = hitStopSeconds;
            SwingId = swingId;
        }
    }
}
