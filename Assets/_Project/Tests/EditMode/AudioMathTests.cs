using NUnit.Framework;
using WhereAreU.Core.Audio;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Unit tests covering <see cref="AudioService.LinearToDecibels"/> boundary conversions.
    /// </summary>
    public sealed class AudioMathTests
    {
        [Test]
        public void LinearToDecibels_ZeroAndNegativeClampToMinus80Db()
        {
            Assert.That(AudioService.LinearToDecibels(0f), Is.EqualTo(-80f).Within(0.01f));
            Assert.That(AudioService.LinearToDecibels(-0.5f), Is.EqualTo(-80f).Within(0.01f));
        }

        [Test]
        public void LinearToDecibels_OneAndAboveClampToZeroDb()
        {
            Assert.That(AudioService.LinearToDecibels(1f), Is.EqualTo(0f).Within(0.001f));
            Assert.That(AudioService.LinearToDecibels(2.5f), Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void LinearToDecibels_MidRangeFollowsLogarithmicCurve()
        {
            Assert.That(AudioService.LinearToDecibels(0.5f), Is.EqualTo(-6.0206f).Within(0.01f));
            Assert.That(AudioService.LinearToDecibels(0.1f), Is.EqualTo(-20f).Within(0.01f));
        }
    }
}
