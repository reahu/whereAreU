using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using WhereAreU.Core;
using WhereAreU.Core.Common;
using WhereAreU.Core.Events;
using WhereAreU.Core.Game;
using WhereAreU.Core.Scenes;
using WhereAreU.UI;

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// PlayMode tests verifying UI Toolkit screen transitions across MainMenu, the opening cutscene,
    /// Playing HUD, Pause, and Settings.
    /// </summary>
    public sealed class UIFlowTests
    {
        private static IEnumerator WaitUntilState(IGameFlow flow, GameState expected, float timeoutSeconds = 5f)
        {
            var elapsed = 0f;
            while (flow.CurrentState != expected && elapsed < timeoutSeconds)
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
        }

        [UnityTest]
        public IEnumerator MainMenu_StartNewGame_CutscenePauseAndResume_DisplaysExpectedScreens()
        {
            yield return null;

            var flow = Services.Get<IGameFlow>();
            var router = Services.Get<UIRouter>();
            Assert.That(router != null, Is.True, "UIRouter should be registered by [Systems]/[UI].");
            Assert.That(Services.TryGet<IScreenFader>(out _), Is.True, "IScreenFader should be registered by UIRouter.");

            // 1. Return to MainMenu and verify MainMenu screen is shown.
            flow.ReturnToMainMenu();
            yield return WaitUntilState(flow, GameState.MainMenu);

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneNames.MainMenu));
            Assert.That(router.MainMenu.IsVisible, Is.True);
            Assert.That(router.Hud.IsVisible, Is.False);
            Assert.That(router.Pause.IsVisible, Is.False);

            // Verify Settings modal stacks over MainMenu and pops cleanly.
            router.OpenSettings();
            Assert.That(router.Settings.IsVisible, Is.True);
            Assert.That(router.MainMenu.IsVisible, Is.False);
            Assert.That(router.PopModal(), Is.True);
            Assert.That(router.Settings.IsVisible, Is.False);
            Assert.That(router.MainMenu.IsVisible, Is.True);

            // 2. StartNewGame loads Level_01 and plays the opening cutscene.
            flow.StartNewGame();
            yield return WaitUntilState(flow, GameState.Cutscene);

            Assert.That(flow.CurrentState, Is.EqualTo(GameState.Cutscene));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneNames.Level_01));
            Assert.That(router.Cutscene.IsVisible, Is.True);
            Assert.That(router.MainMenu.IsVisible, Is.False);
            Assert.That(router.Hud.IsVisible, Is.False);

            var root = router.GetComponent<UIDocument>().rootVisualElement;
            Assert.That(root.focusController.focusedElement, Is.Null, "Enter must not press the hidden Start button.");

            // Pausing is refused until the scene change has finished.
            var loader = Services.Get<SceneLoader>();
            while (loader.IsLoading)
            {
                yield return null;
            }

            yield return null;
            flow.TogglePause();
            Assert.That(router.Pause.IsVisible, Is.True);
            Assert.That(router.Cutscene.IsVisible, Is.False);
            flow.TogglePause();
            Assert.That(flow.CurrentState, Is.EqualTo(GameState.Cutscene), "Resuming should continue the cutscene.");
            Assert.That(router.Cutscene.IsVisible, Is.True);

            // Skipping the cutscene displays the HUD.
            EventBus<CutsceneSkipRequested>.Raise(new CutsceneSkipRequested());
            yield return WaitUntilState(flow, GameState.Playing);

            Assert.That(router.Cutscene.IsVisible, Is.False);
            Assert.That(router.Hud.IsVisible, Is.True);
            Assert.That(router.MainMenu.IsVisible, Is.False);
            Assert.That(router.Pause.IsVisible, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            // 3. Pause shows PauseScreen and freezes timeScale; resume restores both.
            flow.TogglePause();
            Assert.That(flow.CurrentState, Is.EqualTo(GameState.Paused));
            Assert.That(router.Pause.IsVisible, Is.True);
            Assert.That(router.Hud.IsVisible, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            flow.TogglePause();
            Assert.That(flow.CurrentState, Is.EqualTo(GameState.Playing));
            Assert.That(router.Pause.IsVisible, Is.False);
            Assert.That(router.Hud.IsVisible, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }
    }
}
