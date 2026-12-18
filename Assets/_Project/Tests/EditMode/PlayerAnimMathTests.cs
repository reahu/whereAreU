using NUnit.Framework;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Unit tests for <see cref="PlayerAnimMath.PhasedFrame"/> across 3- and 4-frame clips.
    /// </summary>
    public sealed class PlayerAnimMathTests
    {
        [Test]
        public void PhasedFrame_4FrameClip_MapsStartupActiveAndSplitsRecoveryEvenly()
        {
            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Startup, 0f, 0.07f, 4), Is.EqualTo(0));
            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Startup, 0.06f, 0.07f, 4), Is.EqualTo(0));

            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Active, 0f, 0.07f, 4), Is.EqualTo(1));
            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Active, 0.06f, 0.07f, 4), Is.EqualTo(1));

            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Recovery, 0f, 0.14f, 4), Is.EqualTo(2));
            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Recovery, 0.06f, 0.14f, 4), Is.EqualTo(2));
            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Recovery, 0.08f, 0.14f, 4), Is.EqualTo(3));
            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Recovery, 0.14f, 0.14f, 4), Is.EqualTo(3));
            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Recovery, 0.99f, 0.14f, 4), Is.EqualTo(3));
        }

        [Test]
        public void PhasedFrame_3FrameClip_MapsStartup0Active1Recovery2AndClamps()
        {
            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Startup, 0f, 0.03f, 3), Is.EqualTo(0));
            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Active, 0.05f, 0.12f, 3), Is.EqualTo(1));
            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Recovery, 0f, 0.03f, 3), Is.EqualTo(2));
            Assert.That(PlayerAnimMath.PhasedFrame(ActionPhase.Recovery, 0.50f, 0.03f, 3), Is.EqualTo(2));
        }
    }
}
