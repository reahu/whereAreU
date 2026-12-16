using System;
using UnityEngine;
using UnityEngine.Audio;
using WhereAreU.Core.Common;

namespace WhereAreU.Core.Audio
{
    /// <summary>
    /// Runtime audio service providing dual-source unscaled music crossfades, a fixed-size SFX voice pool,
    /// and AudioMixer volume routing. Operates cleanly even before a mixer asset is assigned.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioService : MonoBehaviour, IAudioService
    {
        public const string MasterVolumeParam = "MasterVolume";
        public const string MusicVolumeParam = "MusicVolume";
        public const string SfxVolumeParam = "SfxVolume";

        private const float MinLinearVolume = 0.0001f;

        [Header("Mixer Routing")]
        [Tooltip("Main project AudioMixer exposing MasterVolume, MusicVolume, and SfxVolume.")]
        [SerializeField] private AudioMixer _mixer;

        [Tooltip("Mixer group used by the dual music crossfade sources.")]
        [SerializeField] private AudioMixerGroup _musicMixerGroup;

        [Tooltip("Default mixer group used by pooled SFX sources.")]
        [SerializeField] private AudioMixerGroup _sfxMixerGroup;

        [Header("SFX Pool")]
        [Tooltip("Number of pooled AudioSources allocated for sound effects. Oldest voice is stolen when full.")]
        [SerializeField, Min(1)] private int _sfxPoolSize = 16;

        private AudioSource _activeMusic;
        private AudioSource _fadingMusic;
        private float _fadeDuration;
        private float _fadeElapsed;
        private bool _isCrossfading;

        private AudioSource[] _sfxPool;
        private float[] _sfxPlayTimestamps;
        private bool _warnedMissingMixer;

        /// <summary>
        /// Converts a linear 0..1 volume scalar into mixer decibels using <c>20 * log10(max(v, 0.0001))</c>.
        /// </summary>
        public static float LinearToDecibels(float linear01)
        {
            var clamped = Mathf.Clamp01(linear01);
            return 20f * Mathf.Log10(Mathf.Max(clamped, MinLinearVolume));
        }

        private void Awake()
        {
            InitializeMusicSources();
            InitializeSfxPool();

            if (_mixer == null && !_warnedMissingMixer)
            {
                _warnedMissingMixer = true;
                Log.Warn("[AudioService] No AudioMixer assigned. Volume parameters will be skipped until MainMixer.mixer is configured.", this);
            }

            Services.Register<IAudioService>(this);
        }

        private void OnDestroy()
        {
            Services.Unregister<IAudioService>(this);
        }

        private void Update()
        {
            if (!_isCrossfading)
            {
                return;
            }

            _fadeElapsed += Time.unscaledDeltaTime;
            var t = _fadeDuration > 0f ? Mathf.Clamp01(_fadeElapsed / _fadeDuration) : 1f;

            if (_activeMusic != null && _activeMusic.clip != null)
            {
                _activeMusic.volume = t;
            }

            if (_fadingMusic != null && _fadingMusic.isPlaying)
            {
                _fadingMusic.volume = 1f - t;
            }

            if (t >= 1f)
            {
                if (_fadingMusic != null)
                {
                    _fadingMusic.Stop();
                    _fadingMusic.clip = null;
                    _fadingMusic.volume = 0f;
                }

                _isCrossfading = false;
            }
        }

        private void OnValidate()
        {
            if (_sfxPoolSize < 1)
            {
                _sfxPoolSize = 1;
            }
        }

        /// <inheritdoc />
        public void PlayMusic(AudioClip clip, float fadeSeconds = 0.5f)
        {
            if (clip == null)
            {
                StopMusic(fadeSeconds);
                return;
            }

            if (_activeMusic.isPlaying && _activeMusic.clip == clip)
            {
                return;
            }

            SwapMusicSources();

            _activeMusic.clip = clip;
            _activeMusic.volume = fadeSeconds <= 0f ? 1f : 0f;
            _activeMusic.Play();

            if (fadeSeconds <= 0f)
            {
                _fadingMusic.Stop();
                _fadingMusic.clip = null;
                _fadingMusic.volume = 0f;
                _isCrossfading = false;
            }
            else
            {
                _fadeDuration = fadeSeconds;
                _fadeElapsed = 0f;
                _isCrossfading = true;
            }
        }

        /// <inheritdoc />
        public void StopMusic(float fadeSeconds = 0.5f)
        {
            if (!_activeMusic.isPlaying && !_fadingMusic.isPlaying)
            {
                return;
            }

            if (fadeSeconds <= 0f)
            {
                _activeMusic.Stop();
                _activeMusic.clip = null;
                _activeMusic.volume = 0f;
                _fadingMusic.Stop();
                _fadingMusic.clip = null;
                _fadingMusic.volume = 0f;
                _isCrossfading = false;
                return;
            }

            SwapMusicSources();
            _activeMusic.Stop();
            _activeMusic.clip = null;
            _activeMusic.volume = 0f;

            _fadeDuration = fadeSeconds;
            _fadeElapsed = 0f;
            _isCrossfading = true;
        }

        /// <inheritdoc />
        public void PlaySfx(SoundDefinition sound, Vector3? position = null)
        {
            if (sound == null)
            {
                return;
            }

            var clip = sound.PickRandomClip();
            if (clip == null)
            {
                return;
            }

            var slotIndex = AcquireSfxSlot();
            var source = _sfxPool[slotIndex];

            source.Stop();
            source.clip = clip;
            source.volume = sound.Volume;
            source.pitch = sound.SamplePitch();
            source.outputAudioMixerGroup = sound.MixerGroup != null ? sound.MixerGroup : _sfxMixerGroup;

            if (position.HasValue)
            {
                source.transform.position = position.Value;
                source.spatialBlend = 1f;
            }
            else
            {
                source.transform.localPosition = Vector3.zero;
                source.spatialBlend = 0f;
            }

            _sfxPlayTimestamps[slotIndex] = Time.unscaledTime;
            source.Play();
        }

        /// <inheritdoc />
        public void SetVolume(AudioChannel channel, float linear01)
        {
            if (_mixer == null)
            {
                return;
            }

            var parameterName = channel switch
            {
                AudioChannel.Master => MasterVolumeParam,
                AudioChannel.Music => MusicVolumeParam,
                AudioChannel.Sfx => SfxVolumeParam,
                _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null),
            };

            _mixer.SetFloat(parameterName, LinearToDecibels(linear01));
        }

        private void InitializeMusicSources()
        {
            _activeMusic = CreateChildSource("MusicSource_A", loop: true, _musicMixerGroup);
            _fadingMusic = CreateChildSource("MusicSource_B", loop: true, _musicMixerGroup);
        }

        private void InitializeSfxPool()
        {
            var count = Mathf.Max(1, _sfxPoolSize);
            _sfxPool = new AudioSource[count];
            _sfxPlayTimestamps = new float[count];

            var poolRoot = new GameObject("SfxPool");
            poolRoot.transform.SetParent(transform, false);

            for (var i = 0; i < count; i++)
            {
                var child = new GameObject($"SfxSource_{i:00}");
                child.transform.SetParent(poolRoot.transform, false);
                var source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.outputAudioMixerGroup = _sfxMixerGroup;
                _sfxPool[i] = source;
                _sfxPlayTimestamps[i] = float.NegativeInfinity;
            }
        }

        private AudioSource CreateChildSource(string childName, bool loop, AudioMixerGroup group)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.outputAudioMixerGroup = group;
            return source;
        }

        private void SwapMusicSources()
        {
            (_activeMusic, _fadingMusic) = (_fadingMusic, _activeMusic);
        }

        private int AcquireSfxSlot()
        {
            var oldestIndex = 0;
            var oldestTime = float.PositiveInfinity;

            for (var i = 0; i < _sfxPool.Length; i++)
            {
                if (!_sfxPool[i].isPlaying)
                {
                    return i;
                }

                if (_sfxPlayTimestamps[i] < oldestTime)
                {
                    oldestTime = _sfxPlayTimestamps[i];
                    oldestIndex = i;
                }
            }

            return oldestIndex;
        }
    }
}
