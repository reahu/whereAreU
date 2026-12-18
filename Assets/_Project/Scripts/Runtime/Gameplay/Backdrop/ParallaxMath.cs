using UnityEngine;

namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Pure math helpers for side-scrolling parallax layers, horizontal tile wrapping,
    /// pixel-grid snapping, and deterministic flipbook frame indexing.
    /// </summary>
    public static class ParallaxMath
    {
        /// <summary>
        /// Computes a layer's target position from its anchor, camera displacement, and follow factors.
        /// </summary>
        public static Vector2 LayerPosition(Vector2 anchor, Vector2 cameraDelta, Vector2 follow)
        {
            return new Vector2(
                anchor.x + cameraDelta.x * follow.x,
                anchor.y + cameraDelta.y * follow.y);
        }

        /// <summary>
        /// Wraps <paramref name="layerX"/> by an integer multiple of <paramref name="tileWidth"/>
        /// so it stays within half a tile of <paramref name="cameraX"/>.
        /// </summary>
        public static float WrapX(float layerX, float cameraX, float tileWidth)
        {
            if (tileWidth <= 0f)
            {
                return layerX;
            }

            return layerX - tileWidth * Mathf.Round((layerX - cameraX) / tileWidth);
        }

        /// <summary>
        /// Rounds a world-space 2D position to the nearest <c>1 / ppu</c> pixel grid increment.
        /// </summary>
        public static Vector2 SnapToPixel(Vector2 position, int ppu)
        {
            if (ppu <= 0)
            {
                return position;
            }

            return new Vector2(
                Mathf.Round(position.x * ppu) / ppu,
                Mathf.Round(position.y * ppu) / ppu);
        }

        /// <summary>
        /// Computes a wrapped 0-based flipbook frame index for the given elapsed time and rate.
        /// </summary>
        public static int FlipbookFrame(float time, float fps, int frameCount, int startFrame)
        {
            if (frameCount <= 1)
            {
                return 0;
            }

            var step = fps > 0f ? Mathf.FloorToInt(time * fps) : 0;
            var wrapped = (startFrame + step) % frameCount;
            return wrapped < 0 ? wrapped + frameCount : wrapped;
        }

        /// <summary>
        /// Computes a 0-based frame index for a non-looping clip, clamping at the last frame.
        /// </summary>
        public static int OneShotFrame(float timeInState, float fps, int frameCount)
        {
            if (frameCount <= 1 || timeInState <= 0f || fps <= 0f)
            {
                return 0;
            }

            var scaled = timeInState * fps;
            var lastFrame = frameCount - 1;
            if (scaled >= lastFrame)
            {
                return lastFrame;
            }

            return Mathf.FloorToInt(scaled);
        }

        /// <summary>
        /// Computes the 0-based shoot frame index for an archer synced to a looping arrow volley:
        /// 0 = nock/ready, 1 = full draw (burst - 0.35 s to burst), 2 = release (burst to burst + 0.2 s),
        /// 3 = lower bow (burst + 0.2 s to burst + 0.5 s). Wraps cleanly around the loop boundary.
        /// </summary>
        public static int VolleyShootFrame(float loopTime, float burstTime, float loopDuration, float offset)
        {
            if (loopDuration <= 0f)
            {
                return 0;
            }

            var halfLoop = loopDuration * 0.5f;
            var delta = (loopTime - (burstTime + offset)) % loopDuration;
            if (delta < -halfLoop)
            {
                delta += loopDuration;
            }
            else if (delta >= halfLoop)
            {
                delta -= loopDuration;
            }

            if (delta >= -0.35f && delta < 0f)
            {
                return 1;
            }

            if (delta >= 0f && delta < 0.2f)
            {
                return 2;
            }

            if (delta >= 0.2f && delta < 0.5f)
            {
                return 3;
            }

            return 0;
        }
    }
}
