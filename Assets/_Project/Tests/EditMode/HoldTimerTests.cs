using NUnit.Framework;
using WhereAreU.UI;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Unit tests for the hold-to-skip timer.
    /// </summary>
    public sealed class HoldTimerTests
    {
        [Test]
        public void Tick_FiresOnceAfterTheFullHold()
        {
            var timer = new HoldTimer(1f);
            Assert.That(timer.Tick(false, 0.1f), Is.False);
            Assert.That(timer.Tick(true, 0.6f), Is.False);
            Assert.That(timer.Progress01, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(timer.Tick(true, 0.6f), Is.True);
            Assert.That(timer.Tick(true, 0.6f), Is.False, "One hold should fire only once.");
        }

        [Test]
        public void Tick_LettingGoStartsAgain()
        {
            var timer = new HoldTimer(1f);
            timer.Tick(false, 0.1f);
            timer.Tick(true, 0.9f);
            timer.Tick(false, 0.1f);
            Assert.That(timer.Progress01, Is.EqualTo(0f));
            Assert.That(timer.Tick(true, 0.9f), Is.False);
        }

        [Test]
        public void Tick_IgnoresAPressThatStartedOnAnotherScreen()
        {
            var timer = new HoldTimer(1f);
            Assert.That(timer.Tick(true, 5f), Is.False);
            timer.Tick(false, 0.1f);
            Assert.That(timer.Tick(true, 1f), Is.True);

            timer.Reset();
            Assert.That(timer.Tick(true, 5f), Is.False);
        }
    }
}
