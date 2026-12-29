using NUnit.Framework;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Timers of <see cref="PlayerHurtLogic"/> and losing control through <see cref="PlayerActionLogic.Interrupt"/>.
    /// </summary>
    public sealed class PlayerHurtLogicTests
    {
        private const float Dt = 0.02f;
        private const float Stun = 0.3f;
        private const float Safe = 1f;
        private const float RespawnWait = 1f;
        private const float TimeTolerance = Dt * 1.5f;

        private PlayerHurtLogic _logic;

        [SetUp]
        public void CreateLogic()
        {
            _logic = new PlayerHurtLogic(new PlayerHurtLogic.Config(Stun, Safe, RespawnWait));
        }

        [Test]
        public void Unhurt_HasControlAndCanBeHit()
        {
            _logic.Step(Dt);
            Assert.That(_logic.HasNoControl, Is.False);
            Assert.That(_logic.IsSafe, Is.False);
            Assert.That(_logic.IsVisible, Is.True);
        }

        [Test]
        public void Hurt_TakesControlBrieflyAndProtectsLonger()
        {
            _logic.Hurt(isLethal: false);
            var stunned = 0f;
            var safe = 0f;
            var hiddenSteps = 0;
            for (var i = 0; i < 100; i++)
            {
                stunned += _logic.HasNoControl ? Dt : 0f;
                safe += _logic.IsSafe ? Dt : 0f;
                hiddenSteps += _logic.IsVisible ? 0 : 1;
                Assert.That(_logic.Step(Dt), Is.False, "Only a dead player comes back.");
            }

            Assert.That(stunned, Is.EqualTo(Stun).Within(TimeTolerance));
            Assert.That(safe, Is.EqualTo(Safe).Within(TimeTolerance));
            Assert.That(hiddenSteps, Is.InRange(15, 35), "Blinking hides the character about half of the time.");
            Assert.That(_logic.IsVisible, Is.True, "Must end visible.");
        }

        [Test]
        public void LethalHurt_WaitsThenComesBackSafe()
        {
            _logic.Hurt(isLethal: true);
            var waited = 0f;
            do
            {
                Assert.That(_logic.HasNoControl, Is.True);
                Assert.That(_logic.IsSafe, Is.True);
                Assert.That(_logic.IsVisible, Is.True);
                waited += Dt;
            }
            while (!_logic.Step(Dt));

            Assert.That(waited, Is.EqualTo(RespawnWait).Within(TimeTolerance));

            _logic.Respawn();
            Assert.That(_logic.IsDead, Is.False);
            Assert.That(_logic.HasNoControl, Is.False);
            Assert.That(_logic.IsSafe, Is.True);
        }

        [Test]
        public void Interrupt_EndsTheActionAndForgetsBufferedPresses()
        {
            var actions = new PlayerActionLogic(PlayerActionLogic.Config.CreateDefault(), initialFacing: 1);
            var press = new PlayerActionLogic.StepInput { AttackPressed = true, Grounded = true, Dt = Dt };
            actions.Step(in press);
            actions.Step(in press);
            Assert.That(actions.CurrentAction, Is.EqualTo(PlayerAction.Attack));

            actions.Interrupt();
            Assert.That(actions.CurrentAction, Is.EqualTo(PlayerAction.None));

            var nothing = new PlayerActionLogic.StepInput { Grounded = true, Dt = Dt };
            for (var i = 0; i < 20; i++)
            {
                actions.Step(in nothing);
                Assert.That(actions.CurrentAction, Is.EqualTo(PlayerAction.None));
            }
        }
    }
}
