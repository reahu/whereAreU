using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using WhereAreU.Gameplay.Player;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// PlayMode integration tests verifying <see cref="PlayerAnimator"/> transitions between
    /// <see cref="PlayerClip.Idle"/>, <see cref="PlayerClip.Run"/>, <see cref="PlayerClip.Jump"/>,
    /// and <see cref="PlayerClip.Fall"/>, plus horizontal <c>flipX</c> facing with zero unexpected logs.
    /// </summary>
    public sealed class PlayerAnimatorPlayModeTests
    {
        private const string SandboxScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_Movement.unity";

        private static IEnumerator LoadSandboxAndGetPlayer(
            System.Action<PlayerMotor2D, PlayerAnimator> onReady)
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

            var animator = motor.GetComponent<PlayerAnimator>();
            Assert.That(animator != null, Is.True, "PF_Player must have a PlayerAnimator component.");

            if (motor.TryGetComponent<PlayerController>(out var controller))
            {
                controller.enabled = false;
            }

            onReady(motor, animator);
        }

        private static IEnumerator WaitForLanding(PlayerMotor2D motor, float maxSeconds = 1.5f)
        {
            var elapsed = 0f;
            while (!motor.IsGrounded && elapsed < maxSeconds)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            yield return null;
        }

        private static bool SpriteBelongsToClip(PlayerAnimator animator, PlayerClip clip, Sprite sprite)
        {
            if (sprite == null || !animator.TryGetClip(clip, out var entry) || entry.Frames == null)
            {
                return false;
            }

            for (var i = 0; i < entry.Frames.Length; i++)
            {
                if (ReferenceEquals(entry.Frames[i], sprite))
                {
                    return true;
                }
            }

            return false;
        }

        [UnityTest]
        public IEnumerator Locomotion_StandingMovingAndFlipping_PlaysIdleAndRunWithCorrectFacing()
        {
            PlayerMotor2D motor = null;
            PlayerAnimator animator = null;
            yield return LoadSandboxAndGetPlayer((m, a) =>
            {
                motor = m;
                animator = a;
            });
            yield return WaitForLanding(motor);

            var renderer = animator.TargetRenderer;
            Assert.That(renderer != null, Is.True, "PlayerAnimator must target Visual's SpriteRenderer.");

            // Standing still -> Idle
            motor.SetMoveInput(Vector2.zero);
            yield return new WaitForFixedUpdate();
            yield return null;

            Assert.That(animator.CurrentClip, Is.EqualTo(PlayerClip.Idle));
            Assert.That(SpriteBelongsToClip(animator, PlayerClip.Idle, renderer.sprite), Is.True,
                "Standing still should display an Idle clip sprite.");

            // Move right -> Run, flipX = false
            motor.SetMoveInput(Vector2.right);
            var elapsed = 0f;
            while (elapsed < 0.25f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            yield return null;
            Assert.That(animator.CurrentClip, Is.EqualTo(PlayerClip.Run));
            Assert.That(renderer.flipX, Is.False, "Moving right should not flip the right-facing sprite.");
            Assert.That(SpriteBelongsToClip(animator, PlayerClip.Run, renderer.sprite), Is.True,
                "Moving right should display a Run clip sprite.");

            // Move left -> Run, flipX = true
            motor.SetMoveInput(Vector2.left);
            elapsed = 0f;
            while (elapsed < 0.35f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            yield return null;
            Assert.That(animator.CurrentClip, Is.EqualTo(PlayerClip.Run));
            Assert.That(renderer.flipX, Is.True, "Moving left should set flipX = true.");
            Assert.That(SpriteBelongsToClip(animator, PlayerClip.Run, renderer.sprite), Is.True,
                "Moving left should display a Run clip sprite.");

            motor.SetMoveInput(Vector2.zero);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator JumpAndFall_SwitchesToJumpWhileAscendingAndFallWhileDescending()
        {
            PlayerMotor2D motor = null;
            PlayerAnimator animator = null;
            yield return LoadSandboxAndGetPlayer((m, a) =>
            {
                motor = m;
                animator = a;
            });
            yield return WaitForLanding(motor);

            var renderer = animator.TargetRenderer;
            Assert.That(renderer != null, Is.True);

            motor.RequestJump();

            var sawJump = false;
            var sawFall = false;
            var elapsed = 0f;
            while (elapsed < 1.5f && (!sawJump || !sawFall))
            {
                yield return new WaitForFixedUpdate();
                yield return null;
                elapsed += Time.fixedDeltaTime;

                if (!sawJump && animator.CurrentClip == PlayerClip.Jump)
                {
                    Assert.That(SpriteBelongsToClip(animator, PlayerClip.Jump, renderer.sprite), Is.True,
                        "Jump state must render a Jump clip sprite.");
                    sawJump = true;
                }
                else if (sawJump && !sawFall && animator.CurrentClip == PlayerClip.Fall)
                {
                    Assert.That(SpriteBelongsToClip(animator, PlayerClip.Fall, renderer.sprite), Is.True,
                        "Fall state must render a Fall clip sprite.");
                    sawFall = true;
                }
            }

            Assert.That(sawJump, Is.True, "Jumping should transition PlayerAnimator to Jump.");
            Assert.That(sawFall, Is.True, "Descending after jump apex should transition PlayerAnimator to Fall.");

            LogAssert.NoUnexpectedReceived();
        }
    }
}
