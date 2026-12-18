using System.Collections.Generic;
using NUnit.Framework;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Deterministic EditMode unit tests for <see cref="PlayerActionLogic"/> stepped at fixed <c>dt = 0.02</c>.
    /// </summary>
    public sealed class PlayerActionLogicTests
    {
        private const float Dt = 0.02f;

        private static PlayerActionLogic CreateDefaultLogic()
        {
            return new PlayerActionLogic(PlayerActionLogic.Config.CreateDefault(), initialFacing: 1);
        }

        private static PlayerActionLogic.StepInput IdleInput(bool grounded = true, float moveX = 0f)
        {
            return new PlayerActionLogic.StepInput
            {
                Grounded = grounded,
                MoveX = moveX,
                Dt = Dt,
            };
        }

        [Test]
        public void GroundAttack1_RunsExactPhasesAndNeverBecomesInvulnerable()
        {
            var logic = CreateDefaultLogic();

            // Step 0: press Attack -> starts Attack 1 Startup.
            var press = IdleInput();
            press.AttackPressed = true;
            logic.Step(in press);

            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Attack));
            Assert.That(logic.AttackStep, Is.EqualTo(1));
            Assert.That(logic.Phase, Is.EqualTo(ActionPhase.Startup));
            Assert.That(logic.IsInvulnerable, Is.False);

            var startupSteps = 0;
            var activeSteps = 0;
            var recoverySteps = 0;
            var totalElapsed = 0f;

            for (var step = 1; step <= 30 && logic.CurrentAction != PlayerAction.None; step++)
            {
                switch (logic.Phase)
                {
                    case ActionPhase.Startup: startupSteps++; break;
                    case ActionPhase.Active: activeSteps++; break;
                    case ActionPhase.Recovery: recoverySteps++; break;
                }

                Assert.That(logic.IsInvulnerable, Is.False);
                var input = IdleInput();
                logic.Step(in input);
                totalElapsed += Dt;
            }

            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.None));
            Assert.That(startupSteps, Is.GreaterThan(0));
            Assert.That(activeSteps, Is.GreaterThan(0));
            Assert.That(recoverySteps, Is.GreaterThan(0));
            // 0.07 + 0.07 + 0.14 = 0.28 s -> exact 14 fixed steps of 0.02 s.
            Assert.That(totalElapsed, Is.EqualTo(0.28f).Within(1e-4f));
        }

        [Test]
        public void BufferedCombo_Chains1To2To3OnActiveEndAndWaitsAfterAttack3Recovery()
        {
            var logic = CreateDefaultLogic();

            var press = IdleInput();
            press.AttackPressed = true;
            logic.Step(in press);
            Assert.That(logic.AttackStep, Is.EqualTo(1));

            // Advance until Attack 1 enters Active, then buffer Attack 2.
            while (logic.Phase != ActionPhase.Active)
            {
                var stepIn = IdleInput();
                logic.Step(in stepIn);
            }

            var buffer2 = IdleInput();
            buffer2.AttackPressed = true;
            logic.Step(in buffer2);

            // Step until Active ends; Attack 2 must start on that exact step (skipping recovery).
            while (!logic.ActiveEndedThisStep)
            {
                var stepIn = IdleInput();
                logic.Step(in stepIn);
            }

            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Attack));
            Assert.That(logic.AttackStep, Is.EqualTo(2));
            Assert.That(logic.Phase, Is.EqualTo(ActionPhase.Startup));

            // Advance to Attack 2 Active and buffer Attack 3.
            while (logic.Phase != ActionPhase.Active)
            {
                var stepIn = IdleInput();
                logic.Step(in stepIn);
            }

            var buffer3 = IdleInput();
            buffer3.AttackPressed = true;
            logic.Step(in buffer3);

            while (!logic.ActiveEndedThisStep)
            {
                var stepIn = IdleInput();
                logic.Step(in stepIn);
            }

            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Attack));
            Assert.That(logic.AttackStep, Is.EqualTo(3));
            Assert.That(logic.Phase, Is.EqualTo(ActionPhase.Startup));

            // Advance into Attack 3 Active and press Attack near end of recovery; must NOT cancel Attack 3 recovery.
            while (logic.Phase != ActionPhase.Recovery)
            {
                var stepIn = IdleInput();
                logic.Step(in stepIn);
            }

            // Advance 0.10 s into Attack 3's 0.20 s recovery, then press Attack (within 0.15 s buffer of end).
            for (var i = 0; i < 5; i++)
            {
                var stepIn = IdleInput();
                logic.Step(in stepIn);
            }

            Assert.That(logic.AttackStep, Is.EqualTo(3));
            Assert.That(logic.Phase, Is.EqualTo(ActionPhase.Recovery));

            var bufferReset = IdleInput();
            bufferReset.AttackPressed = true;
            logic.Step(in bufferReset);

            // Still in Attack 3 recovery right after pressing!
            Assert.That(logic.AttackStep, Is.EqualTo(3));
            Assert.That(logic.Phase, Is.EqualTo(ActionPhase.Recovery));

            // Step remaining recovery; once Attack 3 finishes, buffered press starts Attack 1.
            var safety = 0;
            while (logic.AttackStep == 3 && safety++ < 20)
            {
                var stepIn = IdleInput();
                logic.Step(in stepIn);
            }

            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Attack));
            Assert.That(logic.AttackStep, Is.EqualTo(1));
            Assert.That(logic.Phase, Is.EqualTo(ActionPhase.Startup));
        }

        [Test]
        public void ComboReset_PressAfter031SecondsStartsAttack1NotAttack2()
        {
            var logic = CreateDefaultLogic();

            var press = IdleInput();
            press.AttackPressed = true;
            logic.Step(in press);

            while (logic.CurrentAction != PlayerAction.None)
            {
                var stepIn = IdleInput();
                logic.Step(in stepIn);
            }

            // Wait 0.32 s (> 0.30 s combo reset window).
            for (var i = 0; i < 16; i++)
            {
                var stepIn = IdleInput();
                logic.Step(in stepIn);
            }

            var nextPress = IdleInput();
            nextPress.AttackPressed = true;
            logic.Step(in nextPress);

            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Attack));
            Assert.That(logic.AttackStep, Is.EqualTo(1));
        }

        [Test]
        public void AirAttack_StartsAirborneAndEndsImmediatelyOnLanding()
        {
            var logic = CreateDefaultLogic();

            var airPress = IdleInput(grounded: false);
            airPress.AttackPressed = true;
            logic.Step(in airPress);

            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.AirAttack));
            Assert.That(logic.Phase, Is.EqualTo(ActionPhase.Startup));

            // Advance into Active while airborne.
            while (logic.Phase != ActionPhase.Active)
            {
                var airStep = IdleInput(grounded: false);
                logic.Step(in airStep);
            }

            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.AirAttack));

            // Land -> returns to None on that exact step.
            var landStep = IdleInput(grounded: true);
            logic.Step(in landStep);

            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.None));
            Assert.That(logic.ActionEndedThisStep, Is.True);
        }

        [Test]
        public void InputBuffer_PressInStartupStartsWhenAllowedAndPressOlderThan015SecondsIsDropped()
        {
            // Case A: Attack pressed late in Attack 1 startup (0.04 s in, active ends at 0.14 s -> age 0.10 s <= 0.15 s) chains to Attack 2.
            var logicA = CreateDefaultLogic();
            var startA = IdleInput();
            startA.AttackPressed = true;
            logicA.Step(in startA);

            var step1 = IdleInput();
            logicA.Step(in step1);
            var step2 = IdleInput();
            step2.AttackPressed = true; // still in startup (0.04 s)
            logicA.Step(in step2);
            Assert.That(logicA.Phase, Is.EqualTo(ActionPhase.Startup));

            var chained = false;
            for (var i = 0; i < 12; i++)
            {
                var s = IdleInput();
                logicA.Step(in s);
                if (logicA.AttackStep == 2)
                {
                    chained = true;
                    break;
                }
            }

            Assert.That(chained, Is.True, "Press buffered within 0.15 s during startup should trigger when allowed.");

            // Case B: Dodge pressed at start of Attack 3 (Startup 0.10 + Active 0.10 = 0.20 s > 0.15 s) must expire before recovery.
            var logicB = CreateDefaultLogic();
            // Trigger Attack 3 directly via a config with long startup+active (0.20 s).
            var customCfg = PlayerActionLogic.Config.CreateDefault();
            customCfg.Attack1 = new PlayerActionLogic.ActionTiming(0.10f, 0.10f, 0.20f);
            logicB = new PlayerActionLogic(customCfg);

            var startB = IdleInput();
            startB.AttackPressed = true;
            logicB.Step(in startB);

            // Press dodge immediately on step 1 (0.02 s into a 0.20 s startup+active -> age 0.18 s > 0.15 s at recovery).
            var earlyDodge = IdleInput();
            earlyDodge.DodgePressed = true;
            logicB.Step(in earlyDodge);
            Assert.That(logicB.CurrentAction, Is.EqualTo(PlayerAction.Attack));

            var sawDodge = false;
            for (var i = 0; i < 25; i++)
            {
                var s = IdleInput();
                logicB.Step(in s);
                if (logicB.CurrentAction == PlayerAction.Dodge)
                {
                    sawDodge = true;
                }
            }

            Assert.That(sawDodge, Is.False, "Buffered press older than 0.15 s must be dropped.");
        }

        [Test]
        public void Dodge_CancelsAttackRecoveryIsInvulnerableRespectsCooldownAndAirLimit()
        {
            var logic = CreateDefaultLogic();

            // Start Attack 1 and enter recovery; Dodge must cancel recovery.
            var atk = IdleInput();
            atk.AttackPressed = true;
            logic.Step(in atk);

            // Pressing dodge during startup must not cancel immediately.
            var earlyDodge = IdleInput();
            earlyDodge.DodgePressed = true;
            logic.Step(in earlyDodge);
            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Attack));

            // Advance until recovery -> buffered dodge starts (age ~0.12 s <= 0.15 s).
            while (logic.CurrentAction == PlayerAction.Attack)
            {
                var s = IdleInput();
                logic.Step(in s);
            }

            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Dodge));

            // Invulnerable for the entire dodge (all 3 phases).
            while (logic.CurrentAction == PlayerAction.Dodge)
            {
                Assert.That(logic.IsInvulnerable, Is.True);
                var s = IdleInput();
                logic.Step(in s);
            }

            Assert.That(logic.IsInvulnerable, Is.False);
            Assert.That(logic.DodgeCooldownRemaining, Is.EqualTo(0.35f).Within(1e-4f));

            // Refused before 0.35 s cooldown elapses.
            for (var i = 0; i < 16; i++) // 0.32 s
            {
                var s = IdleInput();
                logic.Step(in s);
            }

            var tooSoon = IdleInput();
            tooSoon.DodgePressed = true;
            logic.Step(in tooSoon);
            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.None));

            // After >= 0.35 s (2 more steps = 0.36 s), air dodge succeeds once.
            for (var i = 0; i < 2; i++)
            {
                var s = IdleInput(grounded: false);
                logic.Step(in s);
            }

            var airDodge1 = IdleInput(grounded: false);
            airDodge1.DodgePressed = true;
            logic.Step(in airDodge1);
            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Dodge));

            // Finish air dodge and wait out cooldown while staying airborne.
            for (var i = 0; i < 35; i++)
            {
                var s = IdleInput(grounded: false);
                logic.Step(in s);
            }

            // Second air dodge refused until landing.
            var airDodge2 = IdleInput(grounded: false);
            airDodge2.DodgePressed = true;
            logic.Step(in airDodge2);
            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.None));

            // Landing resets air dodge allowance.
            var land = IdleInput(grounded: true);
            logic.Step(in land);
            var airDodge3 = IdleInput(grounded: false);
            airDodge3.DodgePressed = true;
            logic.Step(in airDodge3);
            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Dodge));
        }

        [Test]
        public void Skills_RefusedOnCooldownAndDuringDodge_CancelAttackRecovery_CooldownFallsLinearly()
        {
            var logic = CreateDefaultLogic();

            // Skill 0 cancels Attack 1 recovery.
            var atk = IdleInput();
            atk.AttackPressed = true;
            logic.Step(in atk);

            while (logic.Phase != ActionPhase.Recovery)
            {
                var s = IdleInput();
                logic.Step(in s);
            }

            var skillPress = IdleInput();
            skillPress.Skill0Pressed = true;
            logic.Step(in skillPress);

            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Skill));
            Assert.That(logic.ActiveSkillSlot, Is.EqualTo(0));
            // Cooldown starts immediately when cast begins (3.0 s -> normalized 1.0).
            Assert.That(logic.GetSkillCooldown01(0), Is.EqualTo(1f).Within(1e-4f));

            // Step 1.5 s (75 steps) -> cooldown01 falls linearly to 0.5.
            for (var i = 0; i < 75; i++)
            {
                var s = IdleInput();
                logic.Step(in s);
            }

            Assert.That(logic.GetSkillCooldown01(0), Is.EqualTo(0.5f).Within(1e-3f));

            // Refused while still on cooldown.
            var retryWhileCooling = IdleInput();
            retryWhileCooling.Skill0Pressed = true;
            logic.Step(in retryWhileCooling);
            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.None));

            // Finish remaining cooldown (75 steps -> 0.0).
            for (var i = 0; i < 75; i++)
            {
                var s = IdleInput();
                logic.Step(in s);
            }

            Assert.That(logic.GetSkillCooldown01(0), Is.EqualTo(0f).Within(1e-4f));

            // Refused during Dodge.
            var dodge = IdleInput();
            dodge.DodgePressed = true;
            logic.Step(in dodge);
            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Dodge));

            var skillDuringDodge = IdleInput();
            skillDuringDodge.Skill1Pressed = true;
            logic.Step(in skillDuringDodge);
            Assert.That(logic.CurrentAction, Is.EqualTo(PlayerAction.Dodge));
        }

        [Test]
        public void HitStop_005Seconds_DelaysAttackEndByExactly005Seconds()
        {
            const float FineDt = 0.005f;

            var baseline = CreateDefaultLogic();
            var withHitStop = CreateDefaultLogic();

            var press = new PlayerActionLogic.StepInput { AttackPressed = true, Grounded = true, Dt = FineDt };
            baseline.Step(in press);
            withHitStop.Step(in press);

            var baselineTime = 0f;
            while (baseline.CurrentAction != PlayerAction.None)
            {
                var s = new PlayerActionLogic.StepInput { Grounded = true, Dt = FineDt };
                baseline.Step(in s);
                baselineTime += FineDt;
            }

            var hitStopTime = 0f;
            var appliedHitStop = false;
            while (withHitStop.CurrentAction != PlayerAction.None)
            {
                if (!appliedHitStop && withHitStop.Phase == ActionPhase.Active)
                {
                    withHitStop.TriggerHitStop(0.05f);
                    appliedHitStop = true;
                }

                var s = new PlayerActionLogic.StepInput { Grounded = true, Dt = FineDt };
                withHitStop.Step(in s);
                hitStopTime += FineDt;
            }

            Assert.That(appliedHitStop, Is.True);
            Assert.That(hitStopTime - baselineTime, Is.EqualTo(0.05f).Within(1e-4f));
        }

        [Test]
        public void Determinism_IdenticalInputScriptProducesIdenticalStateTrace()
        {
            var traceA = RunScriptedTrace();
            var traceB = RunScriptedTrace();

            Assert.That(traceA.Count, Is.EqualTo(traceB.Count));
            for (var i = 0; i < traceA.Count; i++)
            {
                Assert.That(traceA[i], Is.EqualTo(traceB[i]), $"Diverged at step {i}.");
            }
        }

        private static List<string> RunScriptedTrace()
        {
            var logic = CreateDefaultLogic();
            var trace = new List<string>(120);

            for (var step = 0; step < 120; step++)
            {
                var input = new PlayerActionLogic.StepInput
                {
                    Grounded = step < 60 || step >= 80,
                    MoveX = step % 25 < 12 ? 1f : -1f,
                    AttackPressed = step == 2 || step == 7 || step == 14 || step == 63,
                    DodgePressed = step == 30 || step == 68,
                    Skill0Pressed = step == 45,
                    Skill1Pressed = step == 90,
                    Dt = Dt,
                };

                logic.Step(in input);
                if (logic.ActiveStartedThisStep && logic.CurrentAction == PlayerAction.Attack && logic.AttackStep == 2)
                {
                    logic.TriggerHitStop(0.05f);
                }

                trace.Add(
                    $"{logic.CurrentAction}:{logic.AttackStep}:{logic.ActiveSkillSlot}:{logic.Phase}:{logic.TimeInPhase:F4}:{logic.Facing}:{logic.IsInvulnerable}:{logic.GetSkillCooldown01(0):F3}");
            }

            return trace;
        }
    }
}
