using System;
using UnityEngine;

namespace WhereAreU.Gameplay.Combat
{
    /// <summary>
    /// Reusable health pool implementing <see cref="IDamageable"/> with plain C# events
    /// for damaged and depleted notifications.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour, IDamageable
    {
        [Tooltip("Maximum hit points for this target.")]
        [SerializeField, Min(1)] private int _max = 6;

        /// <summary>
        /// Maximum hit points.
        /// </summary>
        public int Max => _max;

        /// <summary>
        /// Current remaining hit points.
        /// </summary>
        public int Current { get; private set; }

        /// <summary>
        /// True when current hit points have reached zero.
        /// </summary>
        public bool IsDepleted => Current <= 0;

        /// <summary>
        /// Set by the owner of this health. Hits are ignored while it returns true.
        /// </summary>
        public Func<bool> IsProtected { get; set; }

        /// <summary>
        /// Raised whenever a valid hit reduces current health.
        /// </summary>
        public event Action<HitInfo> Damaged;

        /// <summary>
        /// Raised once when a hit reduces current health to zero.
        /// </summary>
        public event Action Depleted;

        private void Awake()
        {
            Current = Mathf.Max(1, _max);
        }

        private void OnValidate()
        {
            _max = Mathf.Max(1, _max);
        }

        /// <summary>
        /// Restores current hit points back to <see cref="Max"/>.
        /// </summary>
        public void ResetToFull()
        {
            Current = Mathf.Max(1, _max);
        }

        /// <inheritdoc />
        public bool ReceiveHit(in HitInfo hit)
        {
            if (hit.Damage <= 0 || Current <= 0 || (IsProtected != null && IsProtected()))
            {
                return false;
            }

            Current = Mathf.Max(0, Current - hit.Damage);
            Damaged?.Invoke(hit);

            if (Current == 0)
            {
                Depleted?.Invoke();
            }

            return true;
        }
    }
}
