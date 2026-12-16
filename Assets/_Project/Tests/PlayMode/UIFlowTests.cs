using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using WhereAreU.Core;
using WhereAreU.Core.Common;
using WhereAreU.Core.Game;
using WhereAreU.Core.Scenes;
using WhereAreU.UI;

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// PlayMode tests verifying UI Toolkit screen transitions across MainMenu, Playing HUD, Pause, and Settings.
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
        public IEnumerator MainMenu_StartNewGame_PauseAndResume_DisplaysExpectedScreens()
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

            // 2. StartNewGame loads Level_01 and displays HUD.
            flow.StartNewGame();
            yield return WaitUntilState(flow, GameState.Playing);

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneNames.Level_01));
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
