using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using WhereAreU.Core;
using WhereAreU.Core.Game;
using WhereAreU.Gameplay.Combat;
using WhereAreU.Gameplay.Player;
using WhereAreU.Gameplay.Player.Skills;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// PlayMode integration tests for player attacks, combo damage, dodge, and pause freezing
    /// running in <c>Sandbox_Movement</c> with <see cref="PlayerController"/> disabled.
    /// </summary>
    public sealed class PlayerCombatPlayModeTests
    {
        private const string SandboxScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_Movement.unity";

        private static IEnumerator LoadSandboxAndGetActors(
            System.Action<PlayerMotor2D, PlayerActions, TrainingDummy> onReady)
        {
#if UNITY_EDITOR
            var op = EditorSceneManager.LoadSceneAsyncInPlayMode(
                SandboxScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            while (op != null && !op.isDone)
            {
                yield return null;
            }
#else
            yield return null;
#endif

            yield return null;

            var motor = Object.FindAnyObjectByType<PlayerMotor2D>();
            Assert.That(motor != null, Is.True, "PF_Player with PlayerMotor2D must exist in Sandbox_Movement.");

            var actions = motor.GetComponent<PlayerActions>();
            Assert.That(actions != null, Is.True, "PF_Player must have PlayerActions.");

            if (motor.TryGetComponent<PlayerController>(out var controller))
            {
                controller.enabled = false;
            }

            var dummyGo = GameObject.Find("TrainingDummy_01");
            Assert.That(dummyGo != null, Is.True, "TrainingDummy_01 must exist in Sandbox_Movement.");
            var dummy = dummyGo.GetComponent<TrainingDummy>();
            Assert.That(dummy != null, Is.True);

            onReady(motor, actions, dummy);
        }

        private static IEnumerator WaitForLanding(PlayerMotor2D motor, float maxSeconds = 1.5f)
        {
            var elapsed = 0f;
            while (!motor.IsGrounded && elapsed < maxSeconds)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }
        }

        private static void PlacePlayerNearDummy(PlayerMotor2D motor, TrainingDummy dummy, float offsetX, int facing)
        {
            var body = motor.GetComponent<Rigidbody2D>();
            var pos = new Vector3(dummy.transform.position.x + offsetX, 0.5f, 0f);
            motor.transform.position = pos;
            if (body != null)
            {
                body.position = pos;
                body.linearVelocity = Vector2.zero;
            }

            motor.SetMoveInput(Vector2.zero);
            motor.SetFacing(facing);
        }

        [UnityTest]
        public IEnumerator ThreeHitCombo_FacingDummy_Deals4DamageIn3Hits()
        {
            PlayerMotor2D motor = null;
            PlayerActions actions = null;
            TrainingDummy dummy = null;
            yield return LoadSandboxAndGetActors((m, a, d) => { motor = m; actions = a; dummy = d; });
            yield return WaitForLanding(motor);

            // Stand 0.8 u right of dummy, facing left toward it.
            PlacePlayerNearDummy(motor, dummy, offsetX: 0.8f, facing: -1);
            yield return new WaitForFixedUpdate();

            // Attack 1
            actions.RequestAttack();
            var elapsed = 0f;
            while (actions.CurrentAction != PlayerAction.Attack && elapsed < 0.2f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            Assert.That(actions.CurrentStep, Is.EqualTo(1));

            // Wait for Attack 1 Active, then buffer Attack 2.
            while (actions.Phase != ActionPhase.Active && elapsed < 0.5f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            actions.RequestAttack();

            // Wait for Attack 2 Active, then buffer Attack 3.
            while (!(actions.CurrentStep == 2 && actions.Phase == ActionPhase.Active) && elapsed < 1.0f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            Assert.That(actions.CurrentStep, Is.EqualTo(2));
            actions.RequestAttack();

            // Wait for Attack 3 to complete and return to None.
            while (!(actions.CurrentStep == 3) && elapsed < 1.5f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            Assert.That(actions.CurrentStep, Is.EqualTo(3));

            while (actions.CurrentAction != PlayerAction.None && elapsed < 2.5f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            Assert.That(dummy.HitsTaken, Is.EqualTo(3), "3-hit combo should land 3 hits.");
            Assert.That(dummy.DamageTaken, Is.EqualTo(4), "3-hit combo (1+1+2) should deal 4 total damage.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AttackingFacingAwayFromDummy_DealsNoDamage()
        {
            PlayerMotor2D motor = null;
            PlayerActions actions = null;
            TrainingDummy dummy = null;
            yield return LoadSandboxAndGetActors((m, a, d) => { motor = m; actions = a; dummy = d; });
            yield return WaitForLanding(motor);

            // Stand 0.8 u right of dummy, facing right (away from dummy).
            PlacePlayerNearDummy(motor, dummy, offsetX: 0.8f, facing: 1);
            yield return new WaitForFixedUpdate();

            actions.RequestAttack();
            var elapsed = 0f;
            while (elapsed < 0.4f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            Assert.That(dummy.HitsTaken, Is.EqualTo(0));
            Assert.That(dummy.DamageTaken, Is.EqualTo(0));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator GroundDashMovesAtLeast22Units_AndAirDashHoldsYWithin005Units()
        {
            PlayerMotor2D motor = null;
            PlayerActions actions = null;
            TrainingDummy dummy = null;
            yield return LoadSandboxAndGetActors((m, a, d) => { motor = m; actions = a; dummy = d; });
            yield return WaitForLanding(motor);

            // Ground dash rightward from x = 0.
            var body = motor.GetComponent<Rigidbody2D>();
            motor.transform.position = new Vector3(0f, 0.5f, 0f);
            body.position = new Vector2(0f, 0.5f);
            body.linearVelocity = Vector2.zero;
            motor.SetFacing(1);
            yield return new WaitForFixedUpdate();

            var startX = motor.transform.position.x;
            actions.RequestDodge();

            var elapsed = 0f;
            while (elapsed < 0.25f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            var moved = motor.transform.position.x - startX;
            Assert.That(moved, Is.GreaterThanOrEqualTo(2.2f), $"Ground dash should move >= 2.2 u, moved {moved:F2} u.");

            // Wait out dodge cooldown (> 0.35 s).
            elapsed = 0f;
            while (elapsed < 0.45f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            // Jump into air, then trigger air dash and verify Y stays flat during active.
            motor.RequestJump();
            elapsed = 0f;
            while (elapsed < 0.16f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            Assert.That(motor.IsGrounded, Is.False, "Player should be airborne before air dash.");
            actions.RequestDodge();

            var activeStarted = false;
            var activeStartY = 0f;
            var maxDeltaY = 0f;
            elapsed = 0f;
            while (elapsed < 0.30f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;

                if (actions.CurrentAction == PlayerAction.Dodge && actions.Phase == ActionPhase.Active)
                {
                    if (!activeStarted)
                    {
                        activeStarted = true;
                        activeStartY = motor.transform.position.y;
                    }
                    else
                    {
                        var dy = Mathf.Abs(motor.transform.position.y - activeStartY);
                        if (dy > maxDeltaY)
                        {
                            maxDeltaY = dy;
                        }
                    }
                }
            }

            Assert.That(activeStarted, Is.True, "Air dash must enter Active phase.");
            Assert.That(maxDeltaY, Is.LessThan(0.05f), $"Air dash Y drift during active must be < 0.05 u (actual {maxDeltaY:F4} u).");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PausingThroughGameFlowDuringAttack_FreezesActionPhase()
        {
            PlayerMotor2D motor = null;
            PlayerActions actions = null;
            TrainingDummy dummy = null;
            yield return LoadSandboxAndGetActors((m, a, d) => { motor = m; actions = a; dummy = d; });
            yield return WaitForLanding(motor);

            var flow = Services.Get<IGameFlow>();
            Assert.That(flow.CurrentState, Is.EqualTo(GameState.Playing));

            actions.RequestAttack();
            yield return new WaitForFixedUpdate();
            Assert.That(actions.CurrentAction, Is.EqualTo(PlayerAction.Attack));

            var phaseBeforePause = actions.Phase;
            var timeInPhaseBeforePause = actions.TimeInPhase;

            try
            {
                flow.TogglePause();
                Assert.That(flow.CurrentState, Is.EqualTo(GameState.Paused));

                yield return new WaitForSecondsRealtime(0.2f);

                Assert.That(actions.CurrentAction, Is.EqualTo(PlayerAction.Attack));
                Assert.That(actions.Phase, Is.EqualTo(phaseBeforePause), "Attack phase must stay frozen while paused.");
                Assert.That(actions.TimeInPhase, Is.EqualTo(timeInPhaseBeforePause).Within(1e-4f));
            }
            finally
            {
                if (flow.CurrentState == GameState.Paused)
                {
                    flow.TogglePause();
                }
            }

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator LungeStrike_ThroughDummy_AddsExactlyOneHitAndEndsOnFarSide()
        {
            PlayerMotor2D motor = null;
            PlayerActions actions = null;
            TrainingDummy dummy = null;
            yield return LoadSandboxAndGetActors((m, a, d) => { motor = m; actions = a; dummy = d; });
            yield return WaitForLanding(motor);

            // Place player 1.2 u right of dummy, facing left so a 3 u lunge passes cleanly through the dummy.
            var dummyX = dummy.transform.position.x;
            PlacePlayerNearDummy(motor, dummy, offsetX: 1.2f, facing: -1);
            yield return new WaitForFixedUpdate();

            var hitsBefore = dummy.HitsTaken;
            actions.RequestSkill(0);

            var elapsed = 0f;
            while (elapsed < 0.65f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            Assert.That(dummy.HitsTaken - hitsBefore, Is.EqualTo(1), "Lunge Strike through a dummy must hit it exactly once.");
            Assert.That(motor.transform.position.x, Is.LessThan(dummyX - 0.3f),
                $"Player should end on the far (left) side of the dummy at x={dummyX}, actual x={motor.transform.position.x:F2}.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ThrowingKnife_HitsDummyAt5Units_DeactivatesWithin1Second_AndStopsOnWall()
        {
            PlayerMotor2D motor = null;
            PlayerActions actions = null;
            TrainingDummy dummy = null;
            yield return LoadSandboxAndGetActors((m, a, d) => { motor = m; actions = a; dummy = d; });
            yield return WaitForLanding(motor);

            var skills = motor.GetComponent<PlayerSkills>();
            Assert.That(skills != null, Is.True);

            // 1. Throw at dummy 5 u away (player at dummy.x + 5, facing left).
            PlacePlayerNearDummy(motor, dummy, offsetX: 5.0f, facing: -1);
            yield return new WaitForFixedUpdate();

            var dmgBefore = dummy.DamageTaken;
            actions.RequestSkill(1);

            var elapsed = 0f;
            while (dummy.DamageTaken == dmgBefore && elapsed < 0.6f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            Assert.That(dummy.DamageTaken - dmgBefore, Is.EqualTo(1),
                "Throwing Knife at dummy 5 u away should add 1 damage within 0.6 s.");

            // Wait up to 1 s total and verify every pooled knife is inactive again.
            while (elapsed < 1.0f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            for (var i = 0; i < skills.KnifePool.Length; i++)
            {
                Assert.That(skills.KnifePool[i].IsActive, Is.False, $"Pooled knife {i} should be inactive within 1 s.");
            }

            // Wait out 1.2 s cooldown before wall test.
            var cdWait = 0f;
            while (cdWait < 0.6f)
            {
                yield return new WaitForFixedUpdate();
                cdWait += Time.fixedDeltaTime;
            }

            // 2. Throw directly into RightWall (x = 15) from x = 13.5 facing right; dummy takes no damage and knife deactivates.
            var body = motor.GetComponent<Rigidbody2D>();
            var wallStart = new Vector3(13.5f, 0.5f, 0f);
            motor.transform.position = wallStart;
            body.position = wallStart;
            body.linearVelocity = Vector2.zero;
            motor.SetFacing(1);
            yield return new WaitForFixedUpdate();

            var dmgBeforeWall = dummy.DamageTaken;
            actions.RequestSkill(1);

            elapsed = 0f;
            while (elapsed < 0.5f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            Assert.That(dummy.DamageTaken, Is.EqualTo(dmgBeforeWall), "Knife thrown at wall must deal no damage.");
            for (var i = 0; i < skills.KnifePool.Length; i++)
            {
                Assert.That(skills.KnifePool[i].IsActive, Is.False, "Knife thrown at wall must deactivate on contact.");
            }

            LogAssert.NoUnexpectedReceived();
        }
    }
}
