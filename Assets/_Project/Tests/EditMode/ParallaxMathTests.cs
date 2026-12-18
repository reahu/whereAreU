using NUnit.Framework;
using UnityEngine;
using WhereAreU.Gameplay.Backdrop;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Unit tests for <see cref="ParallaxMath"/> pure parallax, wrapping, pixel-snapping, and flipbook functions.
    /// </summary>
    public sealed class ParallaxMathTests
    {
        [Test]
        public void LayerPosition_RespectsZeroFullAndHalfFollow()
        {
            var anchor = new Vector2(3f, -2f);
            var delta = new Vector2(10f, 4f);

            Assert.That(ParallaxMath.LayerPosition(anchor, delta, Vector2.zero), Is.EqualTo(anchor));
            Assert.That(ParallaxMath.LayerPosition(anchor, delta, Vector2.one), Is.EqualTo(anchor + delta));
            Assert.That(ParallaxMath.LayerPosition(anchor, delta, new Vector2(0.5f, 0.5f)), Is.EqualTo(new Vector2(8f, 0f)));
        }

        [TestCase(0f, 0f, 20f)]
        [TestCase(0f, 35f, 20f)]
        [TestCase(12.5f, -57.25f, 20f)]
        [TestCase(-140f, 83.1f, 40f)]
        [TestCase(27.3f, 27.3f, 15f)]
        public void WrapX_StaysWithinHalfTileOfCameraAndShiftsByWholeTiles(float layerX, float cameraX, float tileWidth)
        {
            var wrapped = ParallaxMath.WrapX(layerX, cameraX, tileWidth);
            var distanceToCamera = Mathf.Abs(wrapped - cameraX);
            var tileShift = (layerX - wrapped) / tileWidth;

            Assert.That(distanceToCamera, Is.LessThanOrEqualTo(tileWidth * 0.5f + 1e-4f));
            Assert.That(tileShift, Is.EqualTo(Mathf.Round(tileShift)).Within(1e-4f));
        }

        [Test]
        public void SnapToPixel_RoundsToOneOverSixtyFour()
        {
            const int Ppu = 64;
            var snapped = ParallaxMath.SnapToPixel(new Vector2(1.01f, -2.02f), Ppu);

            Assert.That(snapped.x, Is.EqualTo(Mathf.Round(1.01f * Ppu) / Ppu).Within(1e-6f));
            Assert.That(snapped.y, Is.EqualTo(Mathf.Round(-2.02f * Ppu) / Ppu).Within(1e-6f));
            Assert.That(Mathf.Round(snapped.x * Ppu), Is.EqualTo(snapped.x * Ppu).Within(1e-5f));
            Assert.That(Mathf.Round(snapped.y * Ppu), Is.EqualTo(snapped.y * Ppu).Within(1e-5f));
        }

        [Test]
        public void FlipbookFrame_WrapsAroundAcrossCyclesAndStartOffsets()
        {
            Assert.That(ParallaxMath.FlipbookFrame(0f, 8f, 4, 0), Is.EqualTo(0));
            Assert.That(ParallaxMath.FlipbookFrame(0.5f, 8f, 4, 0), Is.EqualTo(0));
            Assert.That(ParallaxMath.FlipbookFrame(0.625f, 8f, 4, 0), Is.EqualTo(1));
            Assert.That(ParallaxMath.FlipbookFrame(0.125f, 8f, 4, 3), Is.EqualTo(0));
            Assert.That(ParallaxMath.FlipbookFrame(1.25f, 6f, 6, 2), Is.EqualTo(3));
            Assert.That(ParallaxMath.FlipbookFrame(10f, 8f, 1, 5), Is.EqualTo(0));
        }

        [Test]
        public void OneShotFrame_AdvancesThroughClipAndClampsAtLastFrame()
        {
            Assert.That(ParallaxMath.OneShotFrame(-0.5f, 10f, 4), Is.EqualTo(0));
            Assert.That(ParallaxMath.OneShotFrame(0f, 10f, 4), Is.EqualTo(0));
            Assert.That(ParallaxMath.OneShotFrame(0.09f, 10f, 4), Is.EqualTo(0));
            Assert.That(ParallaxMath.OneShotFrame(0.1f, 10f, 4), Is.EqualTo(1));
            Assert.That(ParallaxMath.OneShotFrame(0.2f, 10f, 4), Is.EqualTo(2));
            Assert.That(ParallaxMath.OneShotFrame(0.3f, 10f, 4), Is.EqualTo(3));
            Assert.That(ParallaxMath.OneShotFrame(10f, 10f, 4), Is.EqualTo(3));
            Assert.That(ParallaxMath.OneShotFrame(1e9f, 10f, 4), Is.EqualTo(3));
            Assert.That(ParallaxMath.OneShotFrame(0.5f, 0f, 4), Is.EqualTo(0));
            Assert.That(ParallaxMath.OneShotFrame(0.5f, 10f, 1), Is.EqualTo(0));
            Assert.That(ParallaxMath.OneShotFrame(0.5f, 10f, 0), Is.EqualTo(0));
        }
    }
}
