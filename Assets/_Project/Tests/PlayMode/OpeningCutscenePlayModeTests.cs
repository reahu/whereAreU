using System;
using System.Collections;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using WhereAreU.Core;
using WhereAreU.Core.Common;
using WhereAreU.Core.Events;
using WhereAreU.Core.Game;
using WhereAreU.Core.Input;
using WhereAreU.Gameplay.Cutscene;
using WhereAreU.Gameplay.Player;
using WhereAreU.UI;
using Object = UnityEngine.Object;

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// Plays the opening cutscene in the real <c>Level_01</c>, faster than real time.
    /// </summary>
    public sealed class OpeningCutscenePlayModeTests
    {
        private const float FastStep = 0.1f;
        private const float SettleSeconds = 0.6f;

        private CutsceneDirector _director;
        private IGameFlow _flow;
        private UIRouter _router;

        [UnityTearDown]
        public IEnumerator ReturnToMainMenuScene()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.MainMenu, LoadSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator Watching_ShowsEveryKindOfScreenThenGivesControl()
        {
            yield return LoadLevel();
            Assert.That(_flow.CurrentState, Is.EqualTo(GameState.Cutscene));
            Assert.That(Services.Get<InputReader>().IsGameplayEnabled, Is.False);
            Assert.That(Object.FindAnyObjectByType<PlayerController>() == null, Is.True, "The player should be off during the cutscene.");

            var lines = 0;
            var pictures = 0;
            var sawTitle = false;
            var lastLine = string.Empty;
            var wasPictureVisible = false;
            while (_flow.CurrentState == GameState.Cutscene)
            {
                for (var i = 0; i < 20; i++)
                {
                    _director.Advance(FastStep);
                    var line = _router.Cutscene.LineText;
                    if (line.Length > 0 && line != lastLine)
                    {
                        lines++;
                        Assert.That(line, Does.Not.StartWith("["), "A line has no text.");
                    }

                    lastLine = line;
                    pictures += _router.Cutscene.IsPictureVisible && !wasPictureVisible ? 1 : 0;
                    wasPictureVisible = _router.Cutscene.IsPictureVisible;
                    sawTitle |= _router.Cutscene.IsOverlayVisible(CutsceneOverlay.Title);
                }

                yield return null;
            }

            Assert.That(lines, Is.EqualTo(19), "The notice and 18 spoken lines.");
            Assert.That(pictures, Is.EqualTo(5));
            Assert.That(sawTitle, Is.True);
            LogAssert.NoUnexpectedReceived();
            yield return AssertPlayerHasControl();
        }

        [UnityTest]
        public IEnumerator Skipping_DuringEveryStepType_EndsLikeWatching()
        {
            yield return LoadLevel();
            while (_flow.CurrentState == GameState.Cutscene)
            {
                for (var i = 0; i < 50; i++)
                {
                    _director.Advance(FastStep);
                }

                yield return null;
            }

            yield return new WaitForSeconds(SettleSeconds);
            var watched = DescribeResult();
            var steps = _director.Definition.Steps;

            foreach (CutsceneStepType type in Enum.GetValues(typeof(CutsceneStepType)))
            {
                var index = -1;
                for (var i = 0; i < steps.Count && index < 0; i++)
                {
                    index = steps[i].Type == type ? i : -1;
                }

                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"The opening has no {type} step.");

                yield return LoadLevel();
                while (_director.CurrentStepIndex < index)
                {
                    _director.Advance(FastStep);
                }

                EventBus<CutsceneSkipRequested>.Raise(new CutsceneSkipRequested());
                yield return null;
                yield return null;
                Assert.That(_flow.CurrentState, Is.EqualTo(GameState.Playing), $"Skipping during {type} should end the cutscene.");

                yield return new WaitForSeconds(SettleSeconds);
                Assert.That(DescribeResult(), Is.EqualTo(watched), $"Skipped during {type}, step {index}.");
            }
        }

        [UnityTest]
        public IEnumerator Skipping_AtTheVeryStart_DoesNotSweepTheCamera()
        {
            yield return LoadLevel();
            EventBus<CutsceneSkipRequested>.Raise(new CutsceneSkipRequested());
            while (_flow.CurrentState == GameState.Cutscene)
            {
                yield return null;
            }

            yield return null;
            var camera = Camera.main;
            Assert.That(camera != null, Is.True);
            var start = camera.transform.position;
            yield return new WaitForSeconds(SettleSeconds);
            Assert.That(Vector3.Distance(start, camera.transform.position), Is.LessThan(0.1f), "The camera should already be in place.");
            yield return AssertPlayerHasControl();
        }

        [UnityTest]
        public IEnumerator Pausing_FreezesTheCutsceneAndResumingContinues()
        {
            yield return LoadLevel();
            var walk = Enumerable.Range(0, _director.Definition.Steps.Count)
                .First(i => _director.Definition.Steps[i].Type == CutsceneStepType.Move);
            while (_director.CurrentStepIndex <= walk)
            {
                _director.Advance(FastStep);
            }

            var hero = _director.Actors.First(actor => actor.Id == "hero");
            _flow.TogglePause();
            Assert.That(_flow.CurrentState, Is.EqualTo(GameState.Paused));
            var x = hero.transform.position.x;
            var step = _director.CurrentStepIndex;

            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(hero.transform.position.x, Is.EqualTo(x));
            Assert.That(_director.CurrentStepIndex, Is.EqualTo(step));

            _flow.TogglePause();
            Assert.That(_flow.CurrentState, Is.EqualTo(GameState.Cutscene));
            yield return new WaitForSeconds(0.2f);
            Assert.That(hero.transform.position.x, Is.LessThan(x), "Pich should keep walking left.");
        }

        private IEnumerator LoadLevel()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Level_01, LoadSceneMode.Single);
            yield return null;

            _flow = Services.Get<IGameFlow>();
            _router = Services.Get<UIRouter>();
            _director = Object.FindAnyObjectByType<CutsceneDirector>();
            Assert.That(_director != null && _director.IsRunning, Is.True, "Level_01 should start its cutscene.");
        }

        private IEnumerator AssertPlayerHasControl()
        {
            Assert.That(_flow.CurrentState, Is.EqualTo(GameState.Playing));
            Assert.That(Services.Get<InputReader>().IsGameplayEnabled, Is.True);
            Assert.That(_router.Hud.IsVisible, Is.True);

            var motor = Object.FindAnyObjectByType<PlayerMotor2D>();
            Assert.That(motor != null, Is.True);
            yield return new WaitForSeconds(0.2f);
            Assert.That(motor.IsGrounded, Is.True);

            // The controller copies real input every frame, so it is switched off to steer the motor by hand.
            motor.GetComponent<PlayerController>().enabled = false;
            var startX = motor.transform.position.x;
            motor.SetMoveInput(Vector2.right);
            yield return new WaitForSeconds(0.4f);
            Assert.That(motor.transform.position.x, Is.GreaterThan(startX + 0.5f), "The player should be able to run.");
        }

        private string DescribeResult()
        {
            var result = new StringBuilder();
            foreach (var actor in _director.Actors)
            {
                result.AppendLine($"{actor.Id}: {actor.transform.position.x:0.00} {actor.IsVisible} {actor.Facing} {actor.CurrentClip}");
            }

            var motor = Object.FindAnyObjectByType<PlayerMotor2D>();
            var light = Object.FindObjectsByType<Light2D>().First(found => found.lightType == Light2D.LightType.Global);
            var objective = _router.GetComponent<UIDocument>().rootVisualElement.Q<Label>("objective-label");
            result.AppendLine($"player: {motor.transform.position.x:0.0} {motor.transform.position.y:0.0} {motor.FacingDirection}");
            result.AppendLine($"camera: {Camera.main.transform.position:0.0}");
            result.AppendLine($"light: {light.color}");
            result.AppendLine($"objective: {objective.text} {objective.style.display}");
            result.AppendLine($"line: '{_router.Cutscene.LineText}' picture: {_router.Cutscene.IsPictureVisible}");
            foreach (CutsceneOverlay overlay in Enum.GetValues(typeof(CutsceneOverlay)))
            {
                result.AppendLine($"{overlay}: {_router.Cutscene.IsOverlayVisible(overlay)}");
            }

            return result.ToString();
        }
    }
}
