using UnityEngine;

namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Animates a backdrop archer in sync with its side's looping arrow-volley <see cref="ParticleSystem"/>.
    /// Zero GC allocations per frame and assigns <see cref="SpriteRenderer.sprite"/> only on frame change.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class VolleyArcher : MonoBehaviour
    {
        private const float MaxOffsetSeconds = 0.1f;

        [Header("Volley Sync")]
        [Tooltip("Arrow volley ParticleSystem for this archer's side.")]
        [SerializeField] private ParticleSystem _volley;

        [Tooltip("Four shoot poses: 0 = nock, 1 = full draw, 2 = release, 3 = lower bow.")]
        [SerializeField] private Sprite[] _frames;

        private SpriteRenderer _renderer;
        private float _burstTime;
        private float _loopDuration;
        private float _timeOffset;
        private bool _initialized;
        private int _lastFrameIndex = -1;

        public ParticleSystem Volley => _volley;
        public Sprite[] Frames => _frames;

        private void Start()
        {
            EnsureInitialized();
            ApplyCurrentVolleyTime();
        }

        private void Update()
        {
            ApplyCurrentVolleyTime();
        }

        /// <summary>
        /// Evaluates the volley clock and updates the displayed shoot frame if it changed.
        /// Safe to invoke from preview capture before <c>Start</c>.
        /// </summary>
        public void ApplyCurrentVolleyTime()
        {
            EnsureInitialized();
            if (_volley == null || _frames == null || _frames.Length == 0 || _renderer == null)
            {
                return;
            }

            var frameIndex = ParallaxMath.VolleyShootFrame(_volley.time, _burstTime, _loopDuration, _timeOffset);
            if (frameIndex >= _frames.Length)
            {
                frameIndex = _frames.Length - 1;
            }

            if (frameIndex == _lastFrameIndex)
            {
                return;
            }

            _lastFrameIndex = frameIndex;
            var sprite = _frames[frameIndex];
            if (sprite != null)
            {
                _renderer.sprite = sprite;
            }
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _renderer = GetComponent<SpriteRenderer>();
            _timeOffset = ComputeDeterministicOffset(gameObject.name);

            if (_volley != null)
            {
                var main = _volley.main;
                _loopDuration = main.duration;

                var emission = _volley.emission;
                _burstTime = emission.burstCount > 0 ? emission.GetBurst(0).time : 0f;
            }

            _initialized = true;
        }

        private static float ComputeDeterministicOffset(string objectName)
        {
            var hash = 2166136261u;
            if (!string.IsNullOrEmpty(objectName))
            {
                for (var i = 0; i < objectName.Length; i++)
                {
                    hash ^= objectName[i];
                    hash *= 16777619u;
                }
            }

            // Map uniformly to [-MaxOffsetSeconds, +MaxOffsetSeconds].
            var unit = (hash & 0xFFFFu) / 65535f;
            return (unit * 2f - 1f) * MaxOffsetSeconds;
        }
    }
}
