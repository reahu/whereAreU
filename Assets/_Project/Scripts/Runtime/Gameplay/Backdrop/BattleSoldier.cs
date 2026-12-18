using UnityEngine;

namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Passive sprite view for a single melee spearman driven by <see cref="BattleLineDirector"/>.
    /// Has no <c>Update</c> loop and updates renderer state only when values change.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class BattleSoldier : MonoBehaviour
    {
        [Header("Assignment")]
        [Tooltip("Army side this soldier fights for.")]
        [SerializeField] private BattleSide _side = BattleSide.Siam;

        [Tooltip("Zero-based melee zone index managed by BattleLineDirector.")]
        [Min(0)]
        [SerializeField] private int _zone;

        [Header("Sprite Clips")]
        [Tooltip("Ready / guard stance frames (looping).")]
        [SerializeField] private Sprite[] _ready;

        [Tooltip("Walk cycle frames (looping).")]
        [SerializeField] private Sprite[] _walk;

        [Tooltip("Spear lunge attack frames (played once; frame index 2 is the hit frame).")]
        [SerializeField] private Sprite[] _attack;

        [Tooltip("Death fall frames (played once, holding the last frame).")]
        [SerializeField] private Sprite[] _die;

        [Header("Playback")]
        [Tooltip("Playback speed (fps) for the Ready clip.")]
        [Min(0f)]
        [SerializeField] private float _readyFps = 4f;

        [Tooltip("Playback speed (fps) for the Walk clip.")]
        [Min(0f)]
        [SerializeField] private float _walkFps = 7f;

        [Tooltip("Playback speed (fps) for the Attack clip.")]
        [Min(0f)]
        [SerializeField] private float _attackFps = 10f;

        [Tooltip("Playback speed (fps) for the Die clip.")]
        [Min(0f)]
        [SerializeField] private float _dieFps = 8f;

        [Tooltip("Whether the authored sprite faces right (+X).")]
        [SerializeField] private bool _spriteFacesRight = true;

        [Tooltip("Pixels per unit used to snap local position to the pixel grid.")]
        [Min(1)]
        [SerializeField] private int _pixelsPerUnit = 64;

        private SpriteRenderer _renderer;
        private Sprite _appliedSprite;
        private bool _hasAppliedState;
        private bool _appliedFlipX;
        private float _appliedAlpha = -1f;
        private int _appliedSortingOrder = int.MinValue;
        private int _startFrameOffset;
        private float _baseLocalZ;

        public BattleSide Side => _side;
        public int Zone => _zone;
        public Sprite[] ReadyFrames => _ready;
        public Sprite[] WalkFrames => _walk;
        public Sprite[] AttackFrames => _attack;
        public Sprite[] DieFrames => _die;
        public float AttackFps => _attackFps;
        public float DieFps => _dieFps;

        private void Awake()
        {
            EnsureCached();
        }

        private void OnValidate()
        {
            if (_zone < 0) _zone = 0;
            if (_readyFps < 0f) _readyFps = 0f;
            if (_walkFps < 0f) _walkFps = 0f;
            if (_attackFps < 0f) _attackFps = 0f;
            if (_dieFps < 0f) _dieFps = 0f;
            if (_pixelsPerUnit < 1) _pixelsPerUnit = 1;
        }

        internal void Apply(in SoldierState state)
        {
            EnsureCached();
            if (_renderer == null)
            {
                return;
            }

            var sprite = ResolveSprite(in state);
            if (sprite != null && sprite != _appliedSprite)
            {
                _renderer.sprite = sprite;
                _appliedSprite = sprite;
            }

            var faceRight = state.Side == BattleSide.Siam;
            var wantFlipX = _spriteFacesRight != faceRight;
            if (!_hasAppliedState || wantFlipX != _appliedFlipX)
            {
                _renderer.flipX = wantFlipX;
                _appliedFlipX = wantFlipX;
            }

            if (!_hasAppliedState || !Mathf.Approximately(state.Alpha, _appliedAlpha))
            {
                var color = _renderer.color;
                color.a = state.Alpha;
                _renderer.color = color;
                _appliedAlpha = state.Alpha;
            }

            if (!_hasAppliedState || state.SortingOrder != _appliedSortingOrder)
            {
                _renderer.sortingOrder = state.SortingOrder;
                _appliedSortingOrder = state.SortingOrder;
            }

            var snapped = ParallaxMath.SnapToPixel(new Vector2(state.X, state.Y), _pixelsPerUnit);
            transform.localPosition = new Vector3(snapped.x, snapped.y, _baseLocalZ);
            _hasAppliedState = true;
        }

        private void EnsureCached()
        {
            if (_renderer != null)
            {
                return;
            }

            _renderer = GetComponent<SpriteRenderer>();
            _baseLocalZ = transform.localPosition.z;
            _startFrameOffset = ComputeDeterministicOffset();
        }

        private Sprite ResolveSprite(in SoldierState state)
        {
            switch (state.State)
            {
                case SoldierBehaviorState.Reserve:
                case SoldierBehaviorState.Duel:
                    return PickLooping(_ready, state.TimeInState, _readyFps);

                case SoldierBehaviorState.Stagger:
                    return _ready != null && _ready.Length > 0 ? _ready[0] : null;

                case SoldierBehaviorState.Advance:
                case SoldierBehaviorState.Respawn:
                    return PickLooping(_walk, state.TimeInState, _walkFps);

                case SoldierBehaviorState.Attack:
                    return PickOneShot(_attack, state.TimeInState, _attackFps);

                case SoldierBehaviorState.Dying:
                    return PickOneShot(_die, state.TimeInState, _dieFps);

                case SoldierBehaviorState.Down:
                case SoldierBehaviorState.Fading:
                    return _die != null && _die.Length > 0 ? _die[_die.Length - 1] : null;

                default:
                    return null;
            }
        }

        private Sprite PickLooping(Sprite[] frames, float timeInState, float fps)
        {
            if (frames == null || frames.Length == 0)
            {
                return null;
            }

            var index = ParallaxMath.FlipbookFrame(timeInState, fps, frames.Length, _startFrameOffset);
            return frames[index];
        }

        private static Sprite PickOneShot(Sprite[] frames, float timeInState, float fps)
        {
            if (frames == null || frames.Length == 0)
            {
                return null;
            }

            var index = ParallaxMath.OneShotFrame(timeInState, fps, frames.Length);
            return frames[index];
        }

        private int ComputeDeterministicOffset()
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
            return (int)(hash & 0x7FFFFFFFu);
        }
    }
}
