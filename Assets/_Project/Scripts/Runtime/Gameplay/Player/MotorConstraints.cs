using UnityEngine;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Per-step motor overrides applied by <see cref="PlayerActions"/> while an action is running.
    /// <see cref="None"/> preserves unmodified <see cref="PlayerMotor2D"/> locomotion behaviour.
    /// </summary>
    public readonly struct MotorConstraints
    {
        public float InputScale { get; }
        public bool HasOverrideVelocity { get; }
        public Vector2 OverrideVelocity { get; }
        public bool IgnoreGravity { get; }
        public bool LockFacing { get; }
        public bool BlockJump { get; }

        /// <summary>
        /// Unconstrained locomotion state (identical to baseline <see cref="PlayerMotor2D"/>).
        /// </summary>
        public static MotorConstraints None => new(1f, false, Vector2.zero, false, false, false);

        public MotorConstraints(
            float inputScale,
            bool hasOverrideVelocity,
            Vector2 overrideVelocity,
            bool ignoreGravity,
            bool lockFacing,
            bool blockJump)
        {
            InputScale = inputScale;
            HasOverrideVelocity = hasOverrideVelocity;
            OverrideVelocity = overrideVelocity;
            IgnoreGravity = ignoreGravity;
            LockFacing = lockFacing;
            BlockJump = blockJump;
        }
    }
}
