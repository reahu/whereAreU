using System;
using UnityEngine.UIElements;
using WhereAreU.Core;
using WhereAreU.Core.Settings;

namespace WhereAreU.UI.Screens
{
    /// <summary>
    /// Settings modal screen binding volume sliders and fullscreen toggle to <see cref="SettingsService"/>.
    /// </summary>
    public sealed class SettingsScreen : UIScreen
    {
        private const string MasterSliderName = "master-slider";
        private const string MusicSliderName = "music-slider";
        private const string SfxSliderName = "sfx-slider";
        private const string FullscreenToggleName = "fullscreen-toggle";
        private const string BackButtonName = "back-button";

        private readonly Slider _masterSlider;
        private readonly Slider _musicSlider;
        private readonly Slider _sfxSlider;
        private readonly Toggle _fullscreenToggle;
        private readonly Button _backButton;
        private readonly Action _onClose;

        public SettingsScreen(VisualElement root, Action onClose) : base(root)
        {
            _onClose = onClose;
            _masterSlider = root.Q<Slider>(MasterSliderName);
            _musicSlider = root.Q<Slider>(MusicSliderName);
            _sfxSlider = root.Q<Slider>(SfxSliderName);
            _fullscreenToggle = root.Q<Toggle>(FullscreenToggleName);
            _backButton = root.Q<Button>(BackButtonName);

            _masterSlider?.RegisterValueChangedCallback(OnMasterVolumeChanged);
            _musicSlider?.RegisterValueChangedCallback(OnMusicVolumeChanged);
            _sfxSlider?.RegisterValueChangedCallback(OnSfxVolumeChanged);
            _fullscreenToggle?.RegisterValueChangedCallback(OnFullscreenChanged);

            if (_backButton != null)
            {
                _backButton.clicked += OnBackClicked;
            }
        }

        /// <inheritdoc />
        public override void Dispose()
        {
            _masterSlider?.UnregisterValueChangedCallback(OnMasterVolumeChanged);
            _musicSlider?.UnregisterValueChangedCallback(OnMusicVolumeChanged);
            _sfxSlider?.UnregisterValueChangedCallback(OnSfxVolumeChanged);
            _fullscreenToggle?.UnregisterValueChangedCallback(OnFullscreenChanged);

            if (_backButton != null)
            {
                _backButton.clicked -= OnBackClicked;
            }
        }

        protected override void OnShow()
        {
            if (!Services.TryGet<SettingsService>(out var settings))
            {
                return;
            }

            var current = settings.Current;
            _masterSlider?.SetValueWithoutNotify(current.MasterVolume);
            _musicSlider?.SetValueWithoutNotify(current.MusicVolume);
            _sfxSlider?.SetValueWithoutNotify(current.SfxVolume);
            _fullscreenToggle?.SetValueWithoutNotify(current.Fullscreen);
        }

        private static void OnMasterVolumeChanged(ChangeEvent<float> evt)
        {
            if (Services.TryGet<SettingsService>(out var settings))
            {
                settings.SetMasterVolume(evt.newValue);
            }
        }

        private static void OnMusicVolumeChanged(ChangeEvent<float> evt)
        {
            if (Services.TryGet<SettingsService>(out var settings))
            {
                settings.SetMusicVolume(evt.newValue);
            }
        }

        private static void OnSfxVolumeChanged(ChangeEvent<float> evt)
        {
            if (Services.TryGet<SettingsService>(out var settings))
            {
                settings.SetSfxVolume(evt.newValue);
            }
        }

        private static void OnFullscreenChanged(ChangeEvent<bool> evt)
        {
            if (Services.TryGet<SettingsService>(out var settings))
            {
                settings.SetFullscreen(evt.newValue);
            }
        }

        private void OnBackClicked()
        {
            _onClose?.Invoke();
        }
    }
}
