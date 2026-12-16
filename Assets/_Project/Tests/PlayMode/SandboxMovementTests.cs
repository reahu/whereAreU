using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using WhereAreU.Core.Events;
using WhereAreU.Gameplay.Player;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// PlayMode integration tests in <c>Sandbox_Movement</c> driving <see cref="PlayerMotor2D"/> intents directly.
    /// </summary>
    public sealed class SandboxMovementTests
    {
        private const string SandboxScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_Movement.unity";

        private static IEnumerator LoadSandboxAndGetPlayer(System.Action<PlayerMotor2D> onReady)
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

            // Wait one frame so Start() runs (raising PlayerSpawned) before taking manual motor control.
            yield return null;

            var motor = Object.FindAnyObjectByType<PlayerMotor2D>();
            Assert.That(motor != null, Is.True, "PF_Player with PlayerMotor2D must exist in Sandbox_Movement.");

            if (motor.TryGetComponent<PlayerController>(out var controller))
            {
                controller.enabled = false;
            }

            onReady(motor);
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

        [UnityTest]
        public IEnumerator MoveRight_ForHalfSecond_IncreasesXPosition()
        {
            PlayerMotor2D motor = null;
            yield return LoadSandboxAndGetPlayer(m => motor = m);
            yield return WaitForLanding(motor);

            var startX = motor.transform.position.x;
            motor.SetMoveInput(Vector2.right);

            var elapsed = 0f;
            while (elapsed < 0.5f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            motor.SetMoveInput(Vector2.zero);
            Assert.That(motor.transform.position.x, Is.GreaterThan(startX + 0.5f));
        }

        [UnityTest]
        public IEnumerator SideView_LandsGroundedAndJumpIncreasesY()
        {
            PlayerMotor2D motor = null;
            yield return LoadSandboxAndGetPlayer(m => motor = m);
            yield return WaitForLanding(motor);

            Assert.That(motor.IsGrounded, Is.True, "Player should be grounded after landing on Sandbox floor.");

            var groundedY = motor.transform.position.y;
            motor.RequestJump();

            var peakY = groundedY;
            var elapsed = 0f;
            while (elapsed < 0.35f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
                if (motor.transform.position.y > peakY)
                {
                    peakY = motor.transform.position.y;
                }
            }

            Assert.That(peakY, Is.GreaterThan(groundedY + 0.5f), "Jump should raise the player's Y position.");
        }

        [UnityTest]
        public IEnumerator Interactor_RaisesInteractionTargetChangedWhenWalkingIntoRange()
        {
            PlayerMotor2D motor = null;
            yield return LoadSandboxAndGetPlayer(m => motor = m);
            yield return WaitForLanding(motor);

            var detectedTarget = false;
            var receivedPrompt = string.Empty;

            void OnTargetChanged(InteractionTargetChanged evt)
            {
                if (evt.HasTarget)
                {
                    detectedTarget = true;
                    receivedPrompt = evt.Prompt;
                }
            }

            EventBus<InteractionTargetChanged>.Subscribe(OnTargetChanged);
            try
            {
                motor.SetMoveInput(Vector2.right);

                var elapsed = 0f;
                while (!detectedTarget && elapsed < 2.0f)
                {
                    yield return new WaitForFixedUpdate();
                    elapsed += Time.fixedDeltaTime;
                }

                motor.SetMoveInput(Vector2.zero);

                Assert.That(detectedTarget, Is.True, "Expected InteractionTargetChanged with HasTarget=true.");
                Assert.That(receivedPrompt, Is.Not.Empty);
            }
            finally
            {
                EventBus<InteractionTargetChanged>.Unsubscribe(OnTargetChanged);
            }
        }
    }
}
