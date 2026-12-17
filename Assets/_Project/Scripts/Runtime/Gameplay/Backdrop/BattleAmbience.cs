using UnityEngine;
using UnityEngine.Audio;
using WhereAreU.Core;
using WhereAreU.Core.Audio;

namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Plays an optional looping ambient battle bed and intermittent battlefield one-shots
    /// (drums, gongs, conch shells) through <see cref="IAudioService"/>.
    /// When no clips are assigned it does nothing and logs nothing.
    /// </summary>
    public sealed class BattleAmbience : MonoBehaviour
    {
        [Header("Ambient Bed")]
        [Tooltip("Optional looping ambience bed clip routed to the SFX mixer group.")]
        [SerializeField] private AudioClip _bedClip;

        [Tooltip("Mixer group for the ambient bed (typically MainMixer/SFX).")]
        [SerializeField] private AudioMixerGroup _sfxMixerGroup;

        [Tooltip("Linear volume of the ambient bed.")]
        [Range(0f, 1f)]
        [SerializeField] private float _bedVolume = 0.35f;

        [Header("One-Shots")]
        [Tooltip("Optional distant battle one-shots played at random intervals.")]
        [SerializeField] private SoundDefinition[] _oneShots;

        [Tooltip("Min and max seconds between one-shot triggers.")]
        [SerializeField] private Vector2 _intervalRange = new(3f, 8f);

        private AudioSource _bedSource;
        private float _nextOneShotTime;
        private bool _hasValidOneShots;

        private void Start()
        {
            if (_bedClip != null)
            {
                if (!TryGetComponent(out _bedSource))
                {
                    _bedSource = gameObject.AddComponent<AudioSource>();
                }

                _bedSource.clip = _bedClip;
                _bedSource.loop = true;
                _bedSource.playOnAwake = false;
                _bedSource.spatialBlend = 0f;
                _bedSource.volume = _bedVolume;
                _bedSource.outputAudioMixerGroup = _sfxMixerGroup;
                _bedSource.Play();
            }

            _hasValidOneShots = HasAnyAssignedOneShot();
            if (_hasValidOneShots)
            {
                ScheduleNextOneShot();
            }
        }

        private void Update()
        {
            if (!_hasValidOneShots || Time.time < _nextOneShotTime)
            {
                return;
            }

            ScheduleNextOneShot();

            if (!Services.TryGet<IAudioService>(out var audioService))
            {
                return;
            }

            var sound = PickRandomOneShot();
            if (sound != null)
            {
                audioService.PlaySfx(sound);
            }
        }

        private void OnValidate()
        {
            _bedVolume = Mathf.Clamp01(_bedVolume);
            if (_intervalRange.x < 0.25f)
            {
                _intervalRange.x = 0.25f;
            }

            if (_intervalRange.y < _intervalRange.x)
            {
                _intervalRange.y = _intervalRange.x;
            }
        }

        private bool HasAnyAssignedOneShot()
        {
            if (_oneShots == null || _oneShots.Length == 0)
            {
                return false;
            }

            for (var i = 0; i < _oneShots.Length; i++)
            {
                if (_oneShots[i] != null)
                {
                    return true;
                }
            }

            return false;
        }

        private SoundDefinition PickRandomOneShot()
        {
            if (_oneShots == null || _oneShots.Length == 0)
            {
                return null;
            }

            var start = Random.Range(0, _oneShots.Length);
            for (var offset = 0; offset < _oneShots.Length; offset++)
            {
                var candidate = _oneShots[(start + offset) % _oneShots.Length];
                if (candidate != null)
                {
                    return candidate;
                }
            }

            return null;
        }

        private void ScheduleNextOneShot()
        {
            var delay = Random.Range(_intervalRange.x, _intervalRange.y);
            _nextOneShotTime = Time.time + delay;
        }
    }
}
