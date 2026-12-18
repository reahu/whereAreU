using System;
using UnityEngine;

namespace WhereAreU.Gameplay.Combat
{
    /// <summary>
    /// Plays a short <see cref="Sprite"/> sequence once at a fixed frame rate and then
    /// deactivates its <see cref="GameObject"/> for zero-GC object pooling.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class OneShotSpriteFx : MonoBehaviour
    {
        [Tooltip("Ordered sprite frames played once from index 0 to the end.")]
        [SerializeField] private Sprite[] _frames = Array.Empty<Sprite>();

        [Tooltip("Playback rate in frames per second.")]
        [SerializeField, Min(1f)] private float _fps = 24f;

        private SpriteRenderer _renderer;
        private float _elapsed;
        private int _lastFrameIndex = -1;
        private bool _playing;

        /// <summary>
        /// True while the one-shot animation is actively running.
        /// </summary>
        public bool IsPlaying => _playing && gameObject.activeSelf;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
        }

        /// <summary>
        /// Activates this pooled effect at <paramref name="worldPosition"/> and starts playback from frame 0.
        /// </summary>
        public void Play(Vector3 worldPosition, bool flipX = false)
        {
            if (_frames == null || _frames.Length == 0)
            {
                gameObject.SetActive(false);
                return;
            }

            if (_renderer == null)
            {
                _renderer = GetComponent<SpriteRenderer>();
            }

            transform.position = worldPosition;
            if (_renderer.flipX != flipX)
            {
                _renderer.flipX = flipX;
            }

            _elapsed = 0f;
            _lastFrameIndex = 0;
            _playing = true;
            _renderer.sprite = _frames[0];
            gameObject.SetActive(true);
        }

        private void Update()
        {
            if (!_playing || _frames == null || _frames.Length == 0)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            var frameIndex = Mathf.FloorToInt(_elapsed * _fps);
            if (frameIndex >= _frames.Length)
            {
                _playing = false;
                gameObject.SetActive(false);
                return;
            }

            if (frameIndex != _lastFrameIndex)
            {
                _lastFrameIndex = frameIndex;
                var sprite = _frames[frameIndex];
                if (sprite != null && !ReferenceEquals(_renderer.sprite, sprite))
                {
                    _renderer.sprite = sprite;
                }
            }
        }
    }
}
