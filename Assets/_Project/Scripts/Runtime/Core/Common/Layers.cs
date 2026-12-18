using System;

namespace WhereAreU.Core.Common
{
    /// <summary>
    /// Project physics layer indices, names, and bitmask helpers.
    /// </summary>
    public static class Layers
    {
        public const int Player = 6;
        public const int World = 7;
        public const int Interactable = 8;
        public const int Trigger = 9;
        public const int Enemy = 10;

        public const string PlayerName = "Player";
        public const string WorldName = "World";
        public const string InteractableName = "Interactable";
        public const string TriggerName = "Trigger";
        public const string EnemyName = "Enemy";

        /// <summary>
        /// Builds a Unity layer bitmask from one or more layer indices.
        /// </summary>
        public static int Mask(params int[] layers)
        {
            if (layers == null)
            {
                throw new ArgumentNullException(nameof(layers));
            }

            var mask = 0;
            for (var i = 0; i < layers.Length; i++)
            {
                mask |= 1 << layers[i];
            }

            return mask;
        }
    }
}
