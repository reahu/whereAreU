using UnityEngine;

namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Single parallax backdrop layer driven by a parent <see cref="ParallaxRig"/>.
    /// Has no <c>Update</c> loop of its own so every layer updates in lockstep with the camera.
    /// </summary>
    public sealed class ParallaxLayer : MonoBehaviour
    {
        [Header("Parallax")]
        [Tooltip("Fraction of camera movement tracked by this layer (0 = world-locked, 1 = camera-locked, negative = foreground).")]
        [SerializeField] private Vector2 _follow = Vector2.one;

        [Tooltip("Wrap this layer horizontally around the camera using Tiled sprite rendering.")]
        [SerializeField] private bool _loopX;

        [Tooltip("Horizontal drift speed in world units per second (negative drifts right-to-left).")]
        [SerializeField] private float _autoScrollX;

        [Header("Pixel Alignment")]
        [Tooltip("Snap the layer position to the pixel grid after applying parallax.")]
        [SerializeField] private bool _pixelSnap = true;

        [Tooltip("Pixels per unit used for pixel snapping.")]
        [Min(1)]
        [SerializeField] private int _pixelsPerUnit = 64;

        [Tooltip("Camera view width in world units used to size Tiled looping renderers.")]
        [Min(1f)]
        [SerializeField] private float _referenceViewWidth = 20f;

        private SpriteRenderer _spriteRenderer;
        private Vector2 _anchorLocalPosition;
        private float _anchorLocalZ;
        private float _tileWidth;
        private float _scrollOffsetX;
        private bool _initialized;

        /// <summary>
        /// Follow factors along X and Y.
        /// </summary>
        public Vector2 Follow => _follow;

        /// <summary>
        /// Whether this layer tiles and wraps horizontally.
        /// </summary>
        public bool LoopX => _loopX;

        /// <summary>
        /// Horizontal auto-scroll speed in world units per second.
        /// </summary>
        public float AutoScrollX => _autoScrollX;

        /// <summary>
        /// Width of a single sprite tile in world units, or 0 when no sprite is attached.
        /// </summary>
        public float TileWidth
        {
            get
            {
                EnsureInitialized();
                return _tileWidth;
            }
        }

        /// <summary>
        /// Computes the Tiled renderer width required to cover <paramref name="viewWidth"/> without seams during wrapping.
        /// </summary>
        public static float ComputeTiledWidth(float tileWidth, float viewWidth = 20f)
        {
            if (tileWidth <= 0f)
            {
                return 0f;
            }

            return (Mathf.Ceil(viewWidth / tileWidth) + 2f) * tileWidth;
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnValidate()
        {
            if (_pixelsPerUnit < 1)
            {
                _pixelsPerUnit = 1;
            }

            if (_referenceViewWidth < 1f)
            {
                _referenceViewWidth = 1f;
            }
        }

        internal void Apply(Vector2 cameraDelta, float cameraX, float deltaTime)
        {
            EnsureInitialized();

            if (deltaTime != 0f && _autoScrollX != 0f)
            {
                _scrollOffsetX += _autoScrollX * deltaTime;
            }

            var target = ParallaxMath.LayerPosition(_anchorLocalPosition, cameraDelta, _follow);
            target.x += _scrollOffsetX;

            if (_loopX && _tileWidth > 0f)
            {
                var parent = transform.parent;
                var cameraLocalX = parent != null
                    ? parent.InverseTransformPoint(new Vector3(cameraX, 0f, 0f)).x
                    : cameraX;

                target.x = ParallaxMath.WrapX(target.x, cameraLocalX, _tileWidth);
            }

            if (_pixelSnap)
            {
                target = ParallaxMath.SnapToPixel(target, _pixelsPerUnit);
            }

            transform.localPosition = new Vector3(target.x, target.y, _anchorLocalZ);
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            TryGetComponent(out _spriteRenderer);

            var localPos = transform.localPosition;
            _anchorLocalPosition = new Vector2(localPos.x, localPos.y);
            _anchorLocalZ = localPos.z;
            _tileWidth = 0f;

            if (_spriteRenderer != null && _spriteRenderer.sprite != null)
            {
                var sprite = _spriteRenderer.sprite;
                if (sprite.pixelsPerUnit > 0f)
                {
                    _tileWidth = sprite.rect.width / sprite.pixelsPerUnit;
                    if (_loopX && _tileWidth > 0f)
                    {
                        var spriteHeight = sprite.rect.height / sprite.pixelsPerUnit;
                        _spriteRenderer.drawMode = SpriteDrawMode.Tiled;
                        _spriteRenderer.tileMode = SpriteTileMode.Continuous;
                        _spriteRenderer.size = new Vector2(ComputeTiledWidth(_tileWidth, _referenceViewWidth), spriteHeight);
                    }
                }
            }
        }
    }
}
