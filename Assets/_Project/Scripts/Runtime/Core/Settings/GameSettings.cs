using System;
using UnityEngine;
using WhereAreU.Core.Save;

namespace WhereAreU.Core.Settings
{
    /// <summary>
    /// Serializable user preferences persisted in the <c>settings</c> save slot.
    /// </summary>
    [Serializable]
    public sealed class GameSettings : IVersionedSaveData
    {
        public const int CurrentVersion = 1;

        [SerializeField] private int _version = CurrentVersion;
        [SerializeField] private float _masterVolume = 1f;
        [SerializeField] private float _musicVolume = 0.8f;
        [SerializeField] private float _sfxVolume = 1f;
        [SerializeField] private bool _fullscreen = true;

        public int Version
        {
            get => _version;
            set => _version = value;
        }

        public float MasterVolume
        {
            get => _masterVolume;
            set => _masterVolume = Mathf.Clamp01(value);
        }

        public float MusicVolume
        {
            get => _musicVolume;
            set => _musicVolume = Mathf.Clamp01(value);
        }

        public float SfxVolume
        {
            get => _sfxVolume;
            set => _sfxVolume = Mathf.Clamp01(value);
        }

        public bool Fullscreen
        {
            get => _fullscreen;
            set => _fullscreen = value;
        }

        /// <summary>
        /// Creates a new settings instance populated with default values.
        /// </summary>
        public static GameSettings CreateDefault()
        {
            return new GameSettings();
        }

        /// <inheritdoc />
        public void Migrate()
        {
            if (_version < 1)
            {
                // Version 0 files lacked explicit volume defaults if zero-initialized.
                if (_masterVolume <= 0f && _musicVolume <= 0f && _sfxVolume <= 0f)
                {
                    _masterVolume = 1f;
                    _musicVolume = 0.8f;
                    _sfxVolume = 1f;
                }

                _version = CurrentVersion;
            }

            _masterVolume = Mathf.Clamp01(_masterVolume);
            _musicVolume = Mathf.Clamp01(_musicVolume);
            _sfxVolume = Mathf.Clamp01(_sfxVolume);
        }
    }
}
