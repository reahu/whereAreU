using UnityEngine;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Pure animation-mapping helpers that derive frame indices from action phases
    /// so gameplay timing never depends on art frame counts.
    /// </summary>
    public static class PlayerAnimMath
    {
        /// <summary>
        /// Maps a three-phase action window onto a clip of <paramref name="frameCount"/> frames:
        /// index 0 during Startup, index 1 during Active (the strike/release frame),
        /// remaining frames split evenly across Recovery, clamped at the last frame.
        /// </summary>
        public static int PhasedFrame(
            ActionPhase phase,
            float timeInPhase,
            float phaseDuration,
            int frameCount)
        {
            if (frameCount <= 1)
            {
                return 0;
            }

            switch (phase)
            {
                case ActionPhase.Startup:
                    return 0;

                case ActionPhase.Active:
                    return 1;

                case ActionPhase.Recovery:
                default:
                {
                    var recoveryFrames = frameCount - 2;
                    if (recoveryFrames <= 0)
                    {
                        return frameCount - 1;
                    }

                    if (phaseDuration <= 0f)
                    {
                        return frameCount - 1;
                    }

                    var t = Mathf.Clamp01(timeInPhase / phaseDuration);
                    var offset = Mathf.FloorToInt(t * recoveryFrames);
                    if (offset >= recoveryFrames)
                    {
                        offset = recoveryFrames - 1;
                    }

                    return 2 + offset;
                }
            }
        }
    }
}
