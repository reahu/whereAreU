using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Modulates a 2D fire light's intensity smoothly using deterministic Perlin noise.
    /// </summary>
    [RequireComponent(typeof(Light2D))]
    public sealed class FireFlicker : MonoBehaviour
    {
        [Header("Flicker")]
        [Tooltip("Minimum light intensity.")]
        [Min(0f)]
        [SerializeField] private float _minIntensity = 0.8f;

        [Tooltip("Maximum light intensity.")]
        [Min(0f)]
        [SerializeField] private float _maxIntensity = 1.5f;

        [Tooltip("Perlin noise sampling speed in cycles per second.")]
        [Min(0.1f)]
        [SerializeField] private float _frequency = 6f;

        private Light2D _light;
        private float _seed;

        private void Awake()
        {
            _light = GetComponent<Light2D>();
            _seed = ComputeSeed();
        }

        private void Update()
        {
            if (_light == null)
            {
                return;
            }

            var sample = Mathf.PerlinNoise(_seed, Time.time * _frequency);
            _light.intensity = Mathf.Lerp(_minIntensity, _maxIntensity, sample);
        }

        private void OnValidate()
        {
            if (_minIntensity < 0f)
            {
                _minIntensity = 0f;
            }

            if (_maxIntensity < _minIntensity)
            {
                _maxIntensity = _minIntensity;
            }

            if (_frequency < 0.1f)
            {
                _frequency = 0.1f;
            }
        }

        private float ComputeSeed()
        {
            var hash = 2166136261u;
            var objName = gameObject.name;
            for (var i = 0; i < objName.Length; i++)
            {
                hash ^= objName[i];
                hash *= 16777619u;
            }

            hash ^= (uint)transform.GetSiblingIndex();
            hash *= 16777619u;

            return (hash % 10000u) * 0.137f;
        }
    }
}
