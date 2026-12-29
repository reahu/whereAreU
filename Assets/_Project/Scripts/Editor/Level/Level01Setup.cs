using UnityEngine;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Editor.Level
{
    /// <summary>
    /// Idempotent editor setup helpers for <c>Level_01</c> and its player components.
    /// </summary>
    internal static class Level01Setup
    {
        /// <summary>
        /// Ensures <see cref="PlayerCall"/> is attached to <c>PF_Player.prefab</c>.
        /// Returns true when the component was added.
        /// </summary>
        internal static bool EnsurePlayerCanCall(GameObject player)
        {
            if (player.TryGetComponent<PlayerCall>(out _))
            {
                return false;
            }

            player.AddComponent<PlayerCall>();
            return true;
        }
    }
}
