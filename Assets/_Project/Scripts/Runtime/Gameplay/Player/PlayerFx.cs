using System;
using UnityEngine;
using WhereAreU.Gameplay.Combat;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Manages the player's slash child <see cref="SpriteRenderer"/> and pre-allocated pools
    /// for hit sparks (4) and dash dust (2). Zero allocations after <see cref="Awake"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerFx : MonoBehaviour
    {
        private const int HitSparkPoolSize = 4;
        private const int DashDustPoolSize = 2;

        [Header("Slash Overlay")]
        [Tooltip("Child SpriteRenderer under Visual that displays attack slash arcs.")]
        [SerializeField] private SpriteRenderer _slashRenderer;

        [Tooltip("Slash frames for Attack 1.")]
        [SerializeField] private Sprite[] _slash1Frames = Array.Empty<Sprite>();

        [Tooltip("Slash frames for Attack 2.")]
        [SerializeField] private Sprite[] _slash2Frames = Array.Empty<Sprite>();

        [Tooltip("Slash frames for Attack 3.")]
        [SerializeField] private Sprite[] _slash3Frames = Array.Empty<Sprite>();

        [Tooltip("Slash frames for Air Attack.")]
        [SerializeField] private Sprite[] _slashAirFrames = Array.Empty<Sprite>();

        [Header("Pooled One-Shot FX Prefabs")]
        [Tooltip("Prefab for pooled hit sparks (4 instances created in Awake).")]
        [SerializeField] private OneShotSpriteFx _hitSparkPrefab;

        [Tooltip("Prefab for pooled dash dust puffs (2 instances created in Awake).")]
        [SerializeField] private OneShotSpriteFx _dashDustPrefab;

        private OneShotSpriteFx[] _hitSparkPool = Array.Empty<OneShotSpriteFx>();
        private OneShotSpriteFx[] _dashDustPool = Array.Empty<OneShotSpriteFx>();
        private int _nextSparkIndex;
        private int _nextDustIndex;
        private Sprite _lastSlashSprite;
        private bool _slashVisible;
        private bool _lastSlashFlipX;

        public SpriteRenderer SlashRenderer => _slashRenderer;
        public OneShotSpriteFx HitSparkPrefab => _hitSparkPrefab;
        public OneShotSpriteFx DashDustPrefab => _dashDustPrefab;

        private void Awake()
        {
            if (_slashRenderer == null)
            {
                var slashTransform = transform.Find("Visual/SlashFx");
                if (slashTransform != null)
                {
                    slashTransform.TryGetComponent(out _slashRenderer);
                }
            }

            if (_slashRenderer != null)
            {
                _slashRenderer.enabled = false;
                _slashVisible = false;
            }

            _hitSparkPool = CreatePool(_hitSparkPrefab, HitSparkPoolSize);
            _dashDustPool = CreatePool(_dashDustPrefab, DashDustPoolSize);
        }

        private void OnDestroy()
        {
            DestroyPool(_hitSparkPool);
            DestroyPool(_dashDustPool);
        }

        /// <summary>
        /// Updates the slash overlay child to match the current attack step, phase, and facing.
        /// </summary>
        public void UpdateSlash(
            PlayerAction action,
            int attackStep,
            ActionPhase phase,
            float timeInPhase,
            float recoveryDuration,
            int facing)
        {
            if (_slashRenderer == null)
            {
                return;
            }

            var isSlashAction = action == PlayerAction.Attack || action == PlayerAction.AirAttack;
            var isVisiblePhase = phase == ActionPhase.Active || phase == ActionPhase.Recovery;
            if (!isSlashAction || !isVisiblePhase)
            {
                if (_slashVisible)
                {
                    _slashRenderer.enabled = false;
                    _slashVisible = false;
                }

                return;
            }

            var frames = GetSlashFrames(action, attackStep);
            if (frames == null || frames.Length == 0)
            {
                if (_slashVisible)
                {
                    _slashRenderer.enabled = false;
                    _slashVisible = false;
                }

                return;
            }

            var frameIndex = ResolveSlashFrameIndex(phase, timeInPhase, recoveryDuration, frames.Length);
            var sprite = frames[frameIndex];
            var flipX = facing < 0;

            if (!_slashVisible)
            {
                _slashRenderer.enabled = true;
                _slashVisible = true;
            }

            if (_lastSlashFlipX != flipX || _slashRenderer.flipX != flipX)
            {
                _slashRenderer.flipX = flipX;
                _lastSlashFlipX = flipX;
            }

            if (sprite != null && !ReferenceEquals(_lastSlashSprite, sprite))
            {
                _slashRenderer.sprite = sprite;
                _lastSlashSprite = sprite;
            }
        }

        /// <summary>
        /// Plays the next pooled hit spark at <paramref name="worldPosition"/>.
        /// </summary>
        public void SpawnHitSpark(Vector3 worldPosition)
        {
            if (_hitSparkPool.Length == 0)
            {
                return;
            }

            var fx = _hitSparkPool[_nextSparkIndex];
            _nextSparkIndex = (_nextSparkIndex + 1) % _hitSparkPool.Length;
            if (fx != null)
            {
                fx.Play(worldPosition, flipX: false);
            }
        }

        /// <summary>
        /// Plays the next pooled dash dust puff at <paramref name="worldPosition"/>.
        /// </summary>
        public void SpawnDashDust(Vector3 worldPosition, bool flipX)
        {
            if (_dashDustPool.Length == 0)
            {
                return;
            }

            var fx = _dashDustPool[_nextDustIndex];
            _nextDustIndex = (_nextDustIndex + 1) % _dashDustPool.Length;
            if (fx != null)
            {
                fx.Play(worldPosition, flipX);
            }
        }

        private Sprite[] GetSlashFrames(PlayerAction action, int step)
        {
            if (action == PlayerAction.AirAttack)
            {
                return _slashAirFrames;
            }

            return step switch
            {
                2 => _slash2Frames,
                3 => _slash3Frames,
                _ => _slash1Frames,
            };
        }

        private static int ResolveSlashFrameIndex(
            ActionPhase phase,
            float timeInPhase,
            float recoveryDuration,
            int frameCount)
        {
            if (frameCount <= 1 || phase == ActionPhase.Active)
            {
                return 0;
            }

            if (frameCount == 2)
            {
                return 1;
            }

            var remaining = frameCount - 1;
            var t = recoveryDuration > 0f ? Mathf.Clamp01(timeInPhase / recoveryDuration) : 1f;
            var idx = 1 + Mathf.FloorToInt(t * remaining);
            return idx >= frameCount ? frameCount - 1 : idx;
        }

        private static OneShotSpriteFx[] CreatePool(OneShotSpriteFx prefab, int count)
        {
            if (prefab == null || count <= 0)
            {
                return Array.Empty<OneShotSpriteFx>();
            }

            var pool = new OneShotSpriteFx[count];
            for (var i = 0; i < count; i++)
            {
                var instance = Instantiate(prefab);
                instance.gameObject.SetActive(false);
                pool[i] = instance;
            }

            return pool;
        }

        private static void DestroyPool(OneShotSpriteFx[] pool)
        {
            if (pool == null)
            {
                return;
            }

            for (var i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null)
                {
                    Destroy(pool[i].gameObject);
                }
            }
        }
    }
}
