using UnityEngine;
using WhereAreU.Core.Audio;
using WhereAreU.Core.Events;
using WhereAreU.Core.Save;

namespace WhereAreU.Core.Settings
{
    /// <summary>
    /// Manages loading, applying, and saving <see cref="GameSettings"/> via <see cref="ISaveService"/>
    /// and <see cref="IAudioService"/>.
    /// </summary>
    public sealed class SettingsService
    {
        public const string SaveSlot = "settings";

        private ISaveService _saveService;
        private IAudioService _audioService;

        /// <summary>
        /// Currently active settings values.
        /// </summary>
        public GameSettings Current { get; private set; } = GameSettings.CreateDefault();

        /// <summary>
        /// Creates a <see cref="SettingsService"/> with optional explicit dependencies (for unit tests).
        /// Missing dependencies are resolved lazily from <see cref="Services"/> when invoked.
        /// </summary>
        public SettingsService(ISaveService saveService = null, IAudioService audioService = null)
        {
            _saveService = saveService;
            _audioService = audioService;
        }

        /// <summary>
        /// Loads persisted settings (or defaults if none exist) and applies them to runtime systems.
        /// </summary>
        public void LoadAndApply()
        {
            ResolveDependencies();

            if (_saveService != null && _saveService.TryLoad<GameSettings>(SaveSlot, out var loaded))
            {
                Current = loaded;
            }
            else
            {
                Current = GameSettings.CreateDefault();
            }

            Apply();
        }

        /// <summary>
        /// Updates master volume, applies changes, and persists settings.
        /// </summary>
        public void SetMasterVolume(float linear01)
        {
            Current.MasterVolume = linear01;
            ApplyAndSave();
        }

        /// <summary>
        /// Updates music volume, applies changes, and persists settings.
        /// </summary>
        public void SetMusicVolume(float linear01)
        {
            Current.MusicVolume = linear01;
            ApplyAndSave();
        }

        /// <summary>
        /// Updates SFX volume, applies changes, and persists settings.
        /// </summary>
        public void SetSfxVolume(float linear01)
        {
            Current.SfxVolume = linear01;
            ApplyAndSave();
        }

        /// <summary>
        /// Updates fullscreen preference, applies changes, and persists settings.
        /// </summary>
        public void SetFullscreen(bool fullscreen)
        {
            Current.Fullscreen = fullscreen;
            ApplyAndSave();
        }

        /// <summary>
        /// Applies current settings to <see cref="IAudioService"/> and display state, then raises <see cref="SettingsChanged"/>.
        /// </summary>
        public void Apply()
        {
            ResolveDependencies();

            if (_audioService != null)
            {
                _audioService.SetVolume(AudioChannel.Master, Current.MasterVolume);
                _audioService.SetVolume(AudioChannel.Music, Current.MusicVolume);
                _audioService.SetVolume(AudioChannel.Sfx, Current.SfxVolume);
            }

            if (Application.isPlaying && !Application.isBatchMode)
            {
                Screen.fullScreen = Current.Fullscreen;
            }

            EventBus<SettingsChanged>.Raise(new SettingsChanged());
        }

        private void ApplyAndSave()
        {
            Apply();
            if (_saveService != null)
            {
                _saveService.Save(SaveSlot, Current);
            }
        }

        private void ResolveDependencies()
        {
            if (_saveService == null)
            {
                Services.TryGet(out _saveService);
            }

            if (_audioService == null)
            {
                Services.TryGet(out _audioService);
            }
        }
    }
}
