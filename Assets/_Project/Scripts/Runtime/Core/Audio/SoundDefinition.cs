using UnityEngine;
using UnityEngine.Audio;

namespace WhereAreU.Core.Audio
{
    /// <summary>
    /// Reusable sound effect configuration holding clip variations, volume, pitch range, and target mixer group.
    /// </summary>
    [CreateAssetMenu(menuName = "Where Are U/Audio/Sound Definition", fileName = "SFX_New")]
    public sealed class SoundDefinition : ScriptableObject
    {
        [Header("Clips")]
        [Tooltip("Candidate audio clips; one is selected at random on each play.")]
        [SerializeField] private AudioClip[] _clips;

        [Header("Playback")]
        [Tooltip("Linear playback volume multiplier (0 to 1).")]
        [SerializeField, Range(0f, 1f)] private float _volume = 1f;

        [Tooltip("Minimum random pitch multiplier.")]
        [SerializeField, Range(0.1f, 3f)] private float _minPitch = 0.95f;

        [Tooltip("Maximum random pitch multiplier.")]
        [SerializeField, Range(0.1f, 3f)] private float _maxPitch = 1.05f;

        [Header("Routing")]
        [Tooltip("Optional override mixer group. Uses the default SFX group when unset.")]
        [SerializeField] private AudioMixerGroup _mixerGroup;

        public float Volume => _volume;
        public float MinPitch => _minPitch;
        public float MaxPitch => _maxPitch;
        public AudioMixerGroup MixerGroup => _mixerGroup;

        /// <summary>
        /// Picks a random non-null clip from this definition, or null if none are assigned.
        /// </summary>
        public AudioClip PickRandomClip()
        {
            if (_clips == null || _clips.Length == 0)
            {
                return null;
            }

            var index = Random.Range(0, _clips.Length);
            return _clips[index];
        }

        /// <summary>
        /// Samples a random pitch between <see cref="MinPitch"/> and <see cref="MaxPitch"/>.
        /// </summary>
        public float SamplePitch()
        {
            return Random.Range(_minPitch, _maxPitch);
        }

        private void OnValidate()
        {
            _volume = Mathf.Clamp01(_volume);
            _minPitch = Mathf.Clamp(_minPitch, 0.1f, 3f);
            _maxPitch = Mathf.Clamp(_maxPitch, _minPitch, 3f);
        }
    }
}
