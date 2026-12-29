using System;
using NUnit.Framework;
using UnityEngine;
using WhereAreU.Gameplay.Enemies;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// The rules that keep a fight with a spearman fair, stepped without a scene.
    /// </summary>
    public sealed class SpearmanBrainTests
    {
        private const float Dt = 0.02f;
        private const float TimeTolerance = Dt * 1.5f;

        private SpearmanSettings _settings;
        private SpearmanBrain _brain;
        private SpearmanBrain.Senses _senses;

        [SetUp]
        public void StandAtHomeLookingRight()
        {
            _settings = SpearmanSettings.Default;
            _brain = new SpearmanBrain(_settings, homeX: 0f, facing: 1);
            _senses = new SpearmanBrain.Senses { CanWalkLeft = true, CanWalkRight = true };
        }

        [Test]
        public void Patrol_WalksBothWaysWithoutLeavingHisPost()
        {
            var smallest = 0f;
            var largest = 0f;
            for (var i = 0; i < 1000; i++)
            {
                Step();
                smallest = Mathf.Min(smallest, _senses.X);
                largest = Mathf.Max(largest, _senses.X);
            }

            Assert.That(largest, Is.EqualTo(_settings.PatrolRange).Within(0.1f));
            Assert.That(smallest, Is.EqualTo(-_settings.PatrolRange).Within(0.1f));
            Assert.That(_brain.State, Is.EqualTo(SpearmanState.Patrol));
        }

        [Test]
        public void Patrol_TurnsRoundAtALedge()
        {
            _senses.CanWalkRight = false;
            for (var i = 0; i < 200; i++)
            {
                Step();
                Assert.That(_senses.X, Is.LessThanOrEqualTo(0f));
            }

            Assert.That(_senses.X, Is.LessThan(-1f));
        }

        [TestCase(6.5f, 0f, true, TestName = "Sees the player ahead")]
        [TestCase(7.5f, 0f, false, TestName = "Does not see too far")]
        [TestCase(-2f, 0f, true, TestName = "Hears the player close behind")]
        [TestCase(-3f, 0f, false, TestName = "Can be passed behind his back")]
        [TestCase(4f, 3f, false, TestName = "Does not look up high")]
        public void Patrol_NoticesOnlyWhatIsInRange(float x, float y, bool shouldNotice)
        {
            LookAt(x, y);
            Step();
            Assert.That(_brain.State, Is.EqualTo(shouldNotice ? SpearmanState.Notice : SpearmanState.Patrol));
        }

        [Test]
        public void Patrol_DoesNotNoticeThroughAWall()
        {
            LookAt(3f);
            _senses.HasTarget = false;
            Step();
            Assert.That(_brain.State, Is.EqualTo(SpearmanState.Patrol));
        }

        [Test]
        public void Chase_StopsAtALedge()
        {
            LookAt(5f);
            StepUntil(SpearmanState.Chase);
            _senses.CanWalkRight = false;
            var x = _senses.X;
            Step();
            Assert.That(_senses.X, Is.EqualTo(x));
            Assert.That(_brain.State, Is.EqualTo(SpearmanState.Chase));
        }

        [Test]
        public void Chase_GoesBackToHisPostWhenThePlayerIsGone()
        {
            LookAt(5f);
            StepUntil(SpearmanState.Chase);
            _senses.HasTarget = false;
            Assert.That(StepUntil(SpearmanState.Patrol), Is.EqualTo(_settings.LoseSeconds).Within(TimeTolerance));
        }

        [Test]
        public void Chase_DoesNotAttackAPlayerHighAbove()
        {
            LookAt(1f, 2f);
            StepUntil(SpearmanState.Chase);
            for (var i = 0; i < 100; i++)
            {
                Step();
                Assert.That(_brain.State, Is.EqualTo(SpearmanState.Chase));
            }
        }

        [Test]
        public void Attack_AlwaysWarnsHitsAndRestsForTheFullTime()
        {
            LookAt(1.5f);
            StepUntil(SpearmanState.Windup);
            Assert.That(StepUntil(SpearmanState.Thrust), Is.EqualTo(_settings.WindupSeconds).Within(TimeTolerance));
            Assert.That(StepUntil(SpearmanState.Recover), Is.EqualTo(_settings.ThrustSeconds).Within(TimeTolerance));
            Assert.That(StepUntil(SpearmanState.Chase), Is.EqualTo(_settings.RecoverSeconds).Within(TimeTolerance));
        }

        [Test]
        public void Attack_CannotTurnWhenThePlayerDashesThrough()
        {
            LookAt(1.5f);
            StepUntil(SpearmanState.Windup);
            LookAt(-1.5f);

            while (_brain.State != SpearmanState.Chase)
            {
                Assert.That(_brain.Facing, Is.EqualTo(1), $"Turned during {_brain.State}.");
                Step();
            }

            Step();
            Assert.That(_brain.Facing, Is.EqualTo(-1));
        }

        [TestCase(SpearmanState.Windup)]
        [TestCase(SpearmanState.Thrust)]
        public void Hit_DoesNotStopAnAttackThatHasBegun(SpearmanState state)
        {
            LookAt(1.5f);
            StepUntil(state);
            _brain.TakeHit(isLethal: false, attackerSide: 1);
            Assert.That(_brain.State, Is.EqualTo(state));
        }

        [TestCase(SpearmanState.Notice)]
        [TestCase(SpearmanState.Recover)]
        public void Hit_KnocksHimOffBalanceAndTurnsHimToTheAttacker(SpearmanState state)
        {
            LookAt(1.5f);
            StepUntil(state);
            _brain.TakeHit(isLethal: false, attackerSide: -1);
            Assert.That(_brain.State, Is.EqualTo(SpearmanState.Stagger));
            Assert.That(_brain.Facing, Is.EqualTo(-1));
            Assert.That(StepUntil(SpearmanState.Chase), Is.EqualTo(_settings.StaggerSeconds).Within(TimeTolerance));
        }

        [Test]
        public void LastHit_StopsAnythingAndHeStaysDown()
        {
            LookAt(1.5f);
            StepUntil(SpearmanState.Windup);
            _brain.TakeHit(isLethal: true, attackerSide: -1);
            Assert.That(_brain.Facing, Is.EqualTo(-1), "Turns to face the fatal blow so he collapses away from the attacker.");
            for (var i = 0; i < 200; i++)
            {
                Step();
                Assert.That(_brain.State, Is.EqualTo(SpearmanState.Down));
                Assert.That(_brain.WalkSpeed, Is.EqualTo(0f));
            }
        }

        [Test]
        public void Reset_StartsAgainAtHisPost()
        {
            LookAt(-1.5f);
            StepUntil(SpearmanState.Windup);
            Assert.That(_brain.Facing, Is.EqualTo(-1));
            _brain.Reset();
            Assert.That(_brain.State, Is.EqualTo(SpearmanState.Patrol));
            Assert.That(_brain.Facing, Is.EqualTo(1));
        }

        [Test]
        public void Hear_WorksOnlyWhilePatrollingAndReturnsToPost()
        {
            Assert.That(_brain.Hear(4f), Is.True);
            Assert.That(_brain.State, Is.EqualTo(SpearmanState.Investigate));

            // Walk to the call spot, wait 1.5 s, and return to home post.
            var maxX = 0f;
            var seconds = 0f;
            while (_brain.State == SpearmanState.Investigate && seconds < 15f)
            {
                Step();
                maxX = Mathf.Max(maxX, _senses.X);
                seconds += Dt;
            }

            Assert.That(maxX, Is.GreaterThanOrEqualTo(3.7f), "Should walk to the heard position.");
            Assert.That(_brain.State, Is.EqualTo(SpearmanState.Patrol), "Should return to patrolling after waiting.");
            Assert.That(_senses.X, Is.EqualTo(0f).Within(0.35f), "Should return to his post.");

            // Ignored while chasing, winding up, staggering, or down.
            LookAt(3f);
            StepUntil(SpearmanState.Chase);
            Assert.That(_brain.Hear(-3f), Is.False);
            Assert.That(_brain.State, Is.EqualTo(SpearmanState.Chase));

            LookAt(1.5f);
            StepUntil(SpearmanState.Windup);
            Assert.That(_brain.Hear(-3f), Is.False);
            Assert.That(_brain.State, Is.EqualTo(SpearmanState.Windup));
        }

        [Test]
        public void Hear_SeeingThePlayerAlwaysBeatsInvestigating()
        {
            Assert.That(_brain.Hear(5f), Is.True);
            Assert.That(_brain.State, Is.EqualTo(SpearmanState.Investigate));
            Step();

            LookAt(3f);
            Step();
            Assert.That(_brain.State, Is.EqualTo(SpearmanState.Notice));
        }

        private void LookAt(float x, float y = 0f)
        {
            _senses.HasTarget = true;
            _senses.ToTarget = new Vector2(x, y);
        }

        private void Step()
        {
            _brain.Step(in _senses, Dt);
            _senses.X += _brain.WalkSpeed * Dt;
        }

        private float StepUntil(SpearmanState state)
        {
            var seconds = 0f;
            while (_brain.State != state)
            {
                Step();
                seconds += Dt;
                if (seconds > 10f)
                {
                    throw new InvalidOperationException($"Never reached {state}; stuck in {_brain.State}.");
                }
            }

            return seconds;
        }
    }
}
