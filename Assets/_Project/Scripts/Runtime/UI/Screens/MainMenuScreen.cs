using System;
using UnityEngine.UIElements;
using WhereAreU.Core;
using WhereAreU.Core.Game;

namespace WhereAreU.UI.Screens
{
    /// <summary>
    /// Main menu screen wiring Start, Settings, and Quit actions to <see cref="IGameFlow"/> and <see cref="UIRouter"/>.
    /// </summary>
    public sealed class MainMenuScreen : UIScreen
    {
        private const string StartButtonName = "start-button";
        private const string SettingsButtonName = "settings-button";
        private const string QuitButtonName = "quit-button";

        private readonly Button _startButton;
        private readonly Button _settingsButton;
        private readonly Button _quitButton;
        private readonly Action _onOpenSettings;

        public MainMenuScreen(VisualElement root, Action onOpenSettings) : base(root)
        {
            _onOpenSettings = onOpenSettings;
            _startButton = root.Q<Button>(StartButtonName);
            _settingsButton = root.Q<Button>(SettingsButtonName);
            _quitButton = root.Q<Button>(QuitButtonName);

            if (_startButton != null)
            {
                _startButton.clicked += OnStartClicked;
            }

            if (_settingsButton != null)
            {
                _settingsButton.clicked += OnSettingsClicked;
            }

            if (_quitButton != null)
            {
                _quitButton.clicked += OnQuitClicked;
            }
        }

        /// <inheritdoc />
        public override void Dispose()
        {
            if (_startButton != null)
            {
                _startButton.clicked -= OnStartClicked;
            }

            if (_settingsButton != null)
            {
                _settingsButton.clicked -= OnSettingsClicked;
            }

            if (_quitButton != null)
            {
                _quitButton.clicked -= OnQuitClicked;
            }
        }

        private static void OnStartClicked()
        {
            if (Services.TryGet<IGameFlow>(out var flow))
            {
                flow.StartNewGame();
            }
        }

        private void OnSettingsClicked()
        {
            _onOpenSettings?.Invoke();
        }

        private static void OnQuitClicked()
        {
            if (Services.TryGet<IGameFlow>(out var flow))
            {
                flow.QuitGame();
            }
        }
    }
}
