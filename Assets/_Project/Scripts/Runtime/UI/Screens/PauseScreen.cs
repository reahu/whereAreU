using System;
using UnityEngine.UIElements;
using WhereAreU.Core;
using WhereAreU.Core.Game;

namespace WhereAreU.UI.Screens
{
    /// <summary>
    /// Pause overlay wiring Resume, Settings, and Main Menu buttons to <see cref="IGameFlow"/> and <see cref="UIRouter"/>.
    /// </summary>
    public sealed class PauseScreen : UIScreen
    {
        private const string ResumeButtonName = "resume-button";
        private const string SettingsButtonName = "settings-button";
        private const string MainMenuButtonName = "main-menu-button";

        private readonly Button _resumeButton;
        private readonly Button _settingsButton;
        private readonly Button _mainMenuButton;
        private readonly Action _onOpenSettings;

        public PauseScreen(VisualElement root, Action onOpenSettings) : base(root)
        {
            _onOpenSettings = onOpenSettings;
            _resumeButton = root.Q<Button>(ResumeButtonName);
            _settingsButton = root.Q<Button>(SettingsButtonName);
            _mainMenuButton = root.Q<Button>(MainMenuButtonName);

            if (_resumeButton != null)
            {
                _resumeButton.clicked += OnResumeClicked;
            }

            if (_settingsButton != null)
            {
                _settingsButton.clicked += OnSettingsClicked;
            }

            if (_mainMenuButton != null)
            {
                _mainMenuButton.clicked += OnMainMenuClicked;
            }
        }

        /// <inheritdoc />
        public override void Dispose()
        {
            if (_resumeButton != null)
            {
                _resumeButton.clicked -= OnResumeClicked;
            }

            if (_settingsButton != null)
            {
                _settingsButton.clicked -= OnSettingsClicked;
            }

            if (_mainMenuButton != null)
            {
                _mainMenuButton.clicked -= OnMainMenuClicked;
            }
        }

        private static void OnResumeClicked()
        {
            if (Services.TryGet<IGameFlow>(out var flow))
            {
                flow.TogglePause();
            }
        }

        private void OnSettingsClicked()
        {
            _onOpenSettings?.Invoke();
        }

        private static void OnMainMenuClicked()
        {
            if (Services.TryGet<IGameFlow>(out var flow))
            {
                flow.ReturnToMainMenu();
            }
        }
    }
}
