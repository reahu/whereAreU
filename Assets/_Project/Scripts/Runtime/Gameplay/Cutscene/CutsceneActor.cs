using System;
using UnityEngine;
using WhereAreU.Gameplay.Backdrop;

namespace WhereAreU.Gameplay.Cutscene
{
    /// <summary>
    /// A character or prop moved by cutscene steps. Art faces right and is flipped to face left.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class CutsceneActor : MonoBehaviour
    {
        /// <summary>
        /// Frames of one animation.
        /// </summary>
        [Serializable]
        public struct ClipEntry
        {
            public CutsceneClip Clip;

            [Tooltip("Frames in order. The animation loops.")]
            public Sprite[] Frames;

            [Tooltip("Frames per second.")]
            [Min(0f)]
            public float Fps;
        }

        [Tooltip("Name used by cutscene steps to find this actor.")]
        [SerializeField] private string _id;

        [Tooltip("Animations this actor can play.")]
        [SerializeField] private ClipEntry[] _clips = Array.Empty<ClipEntry>();

        private SpriteRenderer _renderer;
        private int _clipIndex = -1;
        private int _frameIndex = -1;
        private float _clipTime;
        private Vector2 _moveStart;

        /// <summary>
        /// Name used by cutscene steps to find this actor.
        /// </summary>
        public string Id => _id;

        /// <summary>
        /// The animation now playing.
        /// </summary>
        public CutsceneClip CurrentClip { get; private set; }

        /// <summary>
        /// Direction the actor looks: 1 is right, -1 is left.
        /// </summary>
        public int Facing => Renderer.flipX ? -1 : 1;

        /// <summary>
        /// True while the actor is drawn.
        /// </summary>
        public bool IsVisible => Renderer.enabled;

        private SpriteRenderer Renderer
        {
            get
            {
                if (_renderer == null)
                {
                    _renderer = GetComponent<SpriteRenderer>();
                }

                return _renderer;
            }
        }

        /// <summary>
        /// True when this actor has frames for <paramref name="clip"/>.
        /// </summary>
        public bool HasClip(CutsceneClip clip)
        {
            return FindClip(clip) >= 0;
        }

        /// <summary>
        /// Shows or hides the actor.
        /// </summary>
        public void SetVisible(bool visible)
        {
            Renderer.enabled = visible;
        }

        /// <summary>
        /// Turns the actor. 0 keeps the current direction.
        /// </summary>
        public void Face(float direction)
        {
            if (!Mathf.Approximately(direction, 0f))
            {
                Renderer.flipX = direction < 0f;
            }
        }

        /// <summary>
        /// Plays an animation from its first frame, or does nothing if it is already playing.
        /// </summary>
        public void Play(CutsceneClip clip)
        {
            var index = FindClip(clip);
            CurrentClip = clip;
            if (index < 0 || index == _clipIndex)
            {
                return;
            }

            _clipIndex = index;
            _clipTime = 0f;
            _frameIndex = -1;
            ApplyFrame();
        }

        /// <summary>
        /// Moves the actor instantly.
        /// </summary>
        public void SetPosition(Vector2 position)
        {
            transform.position = new Vector3(position.x, position.y, transform.position.z);
        }

        /// <summary>
        /// Remembers where a move starts and looks towards <paramref name="target"/>.
        /// </summary>
        public void BeginMove(Vector2 target)
        {
            _moveStart = transform.position;
            Face(target.x - _moveStart.x);
        }

        /// <summary>
        /// Places the actor part of the way along a move started with <see cref="BeginMove"/>.
        /// </summary>
        public void MoveTo(Vector2 target, float progress)
        {
            SetPosition(Vector2.Lerp(_moveStart, target, progress));
        }

        private void Update()
        {
            _clipTime += Time.deltaTime;
            ApplyFrame();
        }

        private void ApplyFrame()
        {
            if (_clipIndex < 0)
            {
                return;
            }

            var clip = _clips[_clipIndex];
            var frame = ParallaxMath.FlipbookFrame(_clipTime, clip.Fps, clip.Frames.Length, 0);
            if (frame == _frameIndex)
            {
                return;
            }

            _frameIndex = frame;
            Renderer.sprite = clip.Frames[frame];
        }

        private int FindClip(CutsceneClip clip)
        {
            for (var i = 0; i < _clips.Length; i++)
            {
                if (_clips[i].Clip == clip && _clips[i].Frames != null && _clips[i].Frames.Length > 0)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
