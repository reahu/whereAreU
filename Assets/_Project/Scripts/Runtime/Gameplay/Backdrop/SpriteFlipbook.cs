using UnityEngine;

namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Deterministic sprite flipbook animator for backdrop units and wall fires.
    /// Reassigns <see cref="SpriteRenderer.sprite"/> only when the frame index changes
    /// and allocates zero bytes per frame.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SpriteFlipbook : MonoBehaviour
    {
        [Header("Animation")]
        [Tooltip("Ordered animation frames played in a loop.")]
        [SerializeField] private Sprite[] _frames;

        [Tooltip("Playback speed in frames per second.")]
        [Min(0f)]
        [SerializeField] private float _fps = 7f;

        [Tooltip("Offset the starting frame deterministically from object name and sibling index.")]
        [SerializeField] private bool _randomStart = true;

        private SpriteRenderer _renderer;
        private int _startFrame;
        private int _lastFrameIndex = -1;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _startFrame = ComputeStartFrame();
            ApplyFrame(0f);
        }

        private void Update()
        {
            ApplyFrame(Time.time);
        }

        private void OnValidate()
        {
            if (_fps < 0f)
            {
                _fps = 0f;
            }
        }

        private void ApplyFrame(float time)
        {
            if (_frames == null || _frames.Length == 0 || _renderer == null)
            {
                return;
            }

            var frameIndex = ParallaxMath.FlipbookFrame(time, _fps, _frames.Length, _startFrame);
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

        private int ComputeStartFrame()
        {
            if (!_randomStart || _frames == null || _frames.Length <= 1)
            {
                return 0;
            }

            // Deterministic FNV-1a hash of name + sibling index so previews repeat identically.
            var hash = 2166136261u;
            var objName = gameObject.name;
            for (var i = 0; i < objName.Length; i++)
            {
                hash ^= objName[i];
                hash *= 16777619u;
            }

            hash ^= (uint)transform.GetSiblingIndex();
            hash *= 16777619u;

            return (int)(hash % (uint)_frames.Length);
        }
    }
}
