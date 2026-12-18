using UnityEngine;

namespace WhereAreU.Gameplay.Combat
{
    /// <summary>
    /// Training dummy target that reacts visually to <see cref="Health"/> damage and depletion
    /// (tint flash, 2 px knockback shove, burst sprite, and automatic refill) and exposes
    /// per-instance hit/damage counters for testing and tuning.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health))]
    public sealed class TrainingDummy : MonoBehaviour
    {
        private const float FlashDuration = 0.08f;
        private const float ShoveOutDuration = 0.06f;
        private const float ShoveReturnDuration = 0.10f;
        private const float ShoveDistanceUnits = 2f / 64f;
        private const float BurstDuration = 1.0f;
        private const float AutoRefillDelay = 2.0f;

        private static readonly Color s_hitTint = new(1f, 0.55f, 0.55f, 1f);

        [Header("Visuals")]
        [Tooltip("SpriteRenderer driven exclusively by this TrainingDummy.")]
        [SerializeField] private SpriteRenderer _spriteRenderer;

        [Tooltip("Default upright straw dummy sprite.")]
        [SerializeField] private Sprite _idleSprite;

        [Tooltip("Tilted reaction sprite shown briefly on impact.")]
        [SerializeField] private Sprite _hitSprite;

        [Tooltip("Bursting straw sprite shown when health is depleted.")]
        [SerializeField] private Sprite _burstSprite;

        private Health _health;
        private Transform _visualTransform;
        private Vector3 _restLocalPosition;

        private float _flashTimer;
        private float _shoveTimer;
        private float _shoveSign = 1f;
        private float _burstTimer;
        private float _refillTimer;
        private bool _inBurst;
        private bool _needsRefill;
        private Sprite _lastAppliedSprite;
        private Color _lastAppliedColor = Color.white;

        /// <summary>
        /// Total number of hits landed on this dummy instance since creation.
        /// </summary>
        public int HitsTaken { get; private set; }

        /// <summary>
        /// Total damage taken by this dummy instance since creation.
        /// </summary>
        public int DamageTaken { get; private set; }

        /// <summary>
        /// Underlying health component.
        /// </summary>
        public Health Health => _health;

        private void Awake()
        {
            _health = GetComponent<Health>();

            if (_spriteRenderer == null)
            {
                var visual = transform.Find("Visual");
                if (visual != null)
                {
                    visual.TryGetComponent(out _spriteRenderer);
                }

                if (_spriteRenderer == null)
                {
                    TryGetComponent(out _spriteRenderer);
                }
            }

            if (_spriteRenderer != null)
            {
                _visualTransform = _spriteRenderer.transform;
                _restLocalPosition = _visualTransform.localPosition;
                _lastAppliedSprite = _spriteRenderer.sprite;
                _lastAppliedColor = _spriteRenderer.color;
            }
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.Damaged += OnDamaged;
                _health.Depleted += OnDepleted;
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.Depleted -= OnDepleted;
            }
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_flashTimer > 0f)
            {
                _flashTimer = Mathf.Max(0f, _flashTimer - dt);
            }

            if (_shoveTimer > 0f)
            {
                _shoveTimer = Mathf.Max(0f, _shoveTimer - dt);
                ApplyShoveOffset();
            }

            if (_inBurst)
            {
                _burstTimer -= dt;
                if (_burstTimer <= 0f)
                {
                    _inBurst = false;
                    _needsRefill = false;
                    _health.ResetToFull();
                }
            }
            else if (_needsRefill)
            {
                _refillTimer -= dt;
                if (_refillTimer <= 0f)
                {
                    _needsRefill = false;
                    _health.ResetToFull();
                }
            }

            UpdateVisualAppearance();
        }

        private void OnDamaged(HitInfo hit)
        {
            HitsTaken++;
            DamageTaken += hit.Damage;

            _flashTimer = FlashDuration;
            _shoveTimer = ShoveOutDuration + ShoveReturnDuration;
            _shoveSign = hit.Knockback.x < -0.001f ? -1f : 1f;
            _needsRefill = true;
            _refillTimer = AutoRefillDelay;

            ApplyShoveOffset();
            UpdateVisualAppearance();
        }

        private void OnDepleted()
        {
            _inBurst = true;
            _burstTimer = BurstDuration;
            _needsRefill = false;
            UpdateVisualAppearance();
        }

        private void ApplyShoveOffset()
        {
            if (_visualTransform == null)
            {
                return;
            }

            var total = ShoveOutDuration + ShoveReturnDuration;
            var elapsed = total - _shoveTimer;
            float offset;
            if (_shoveTimer <= 0f)
            {
                offset = 0f;
            }
            else if (elapsed < ShoveOutDuration)
            {
                offset = Mathf.Lerp(0f, ShoveDistanceUnits, elapsed / ShoveOutDuration);
            }
            else
            {
                var returnT = (elapsed - ShoveOutDuration) / ShoveReturnDuration;
                offset = Mathf.Lerp(ShoveDistanceUnits, 0f, Mathf.Clamp01(returnT));
            }

            var pos = _restLocalPosition;
            pos.x += offset * _shoveSign;
            _visualTransform.localPosition = pos;
        }

        private void UpdateVisualAppearance()
        {
            if (_spriteRenderer == null)
            {
                return;
            }

            var desiredColor = _flashTimer > 0f ? s_hitTint : Color.white;
            if (_lastAppliedColor != desiredColor)
            {
                _spriteRenderer.color = desiredColor;
                _lastAppliedColor = desiredColor;
            }

            Sprite desiredSprite;
            if (_inBurst && _burstSprite != null)
            {
                desiredSprite = _burstSprite;
            }
            else if ((_flashTimer > 0f || _shoveTimer > 0f) && _hitSprite != null)
            {
                desiredSprite = _hitSprite;
            }
            else
            {
                desiredSprite = _idleSprite;
            }

            if (desiredSprite != null && !ReferenceEquals(_lastAppliedSprite, desiredSprite))
            {
                _spriteRenderer.sprite = desiredSprite;
                _lastAppliedSprite = desiredSprite;
            }
        }
    }
}
