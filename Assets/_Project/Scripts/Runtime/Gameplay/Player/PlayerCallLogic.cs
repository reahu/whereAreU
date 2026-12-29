using UnityEngine;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Pure, deterministic logic for Pich's Call prototype: cooldown, hearing radii,
    /// and blocking while hurt, dead, or mid-action.
    /// </summary>
    public sealed class PlayerCallLogic
    {
        public const float DefaultCooldownSeconds = 2f;
        public const float DefaultHidingRange = 12f;
        public const float DefaultEnemyRange = 8f;
        public const float DefaultBubbleSeconds = 1f;
        public const float DefaultMarkerSeconds = 1.5f;

        private readonly float _cooldownSeconds;
        private readonly float _hidingRangeSqr;
        private readonly float _enemyRangeSqr;

        /// <summary>
        /// Seconds until Pich can call again (0 when ready).
        /// </summary>
        public float CooldownRemaining { get; private set; }

        /// <summary>
        /// Range within which people in hiding answer Pich's call (units).
        /// </summary>
        public float HidingRange { get; }

        /// <summary>
        /// Range within which patrolling enemies hear Pich's call (units).
        /// </summary>
        public float EnemyRange { get; }

        public PlayerCallLogic(
            float cooldownSeconds = DefaultCooldownSeconds,
            float hidingRange = DefaultHidingRange,
            float enemyRange = DefaultEnemyRange)
        {
            _cooldownSeconds = Mathf.Max(0f, cooldownSeconds);
            HidingRange = Mathf.Max(0f, hidingRange);
            EnemyRange = Mathf.Max(0f, enemyRange);
            _hidingRangeSqr = HidingRange * HidingRange;
            _enemyRangeSqr = EnemyRange * EnemyRange;
        }

        /// <summary>
        /// True when Call is off cooldown and Pich is free to call.
        /// </summary>
        public bool CanCall(bool isHurt, bool isDead, bool isBusy)
        {
            return CooldownRemaining <= 0f && !isHurt && !isDead && !isBusy;
        }

        /// <summary>
        /// Attempts to trigger a call. Starts the cooldown and returns true when permitted.
        /// </summary>
        public bool TryCall(bool isHurt, bool isDead, bool isBusy)
        {
            if (!CanCall(isHurt, isDead, isBusy))
            {
                return false;
            }

            CooldownRemaining = _cooldownSeconds;
            return true;
        }

        /// <summary>
        /// Advances the cooldown timer by <paramref name="deltaTime"/> seconds.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (CooldownRemaining > 0f && deltaTime > 0f)
            {
                CooldownRemaining = Mathf.Max(0f, CooldownRemaining - deltaTime);
            }
        }

        /// <summary>
        /// True when a hiding person at <paramref name="target"/> can hear a call from <paramref name="origin"/>.
        /// </summary>
        public bool IsHidingPersonInRange(Vector2 origin, Vector2 target)
        {
            return (target - origin).sqrMagnitude <= _hidingRangeSqr;
        }

        /// <summary>
        /// True when an enemy at <paramref name="target"/> can hear a call from <paramref name="origin"/>.
        /// </summary>
        public bool IsEnemyInRange(Vector2 origin, Vector2 target)
        {
            return (target - origin).sqrMagnitude <= _enemyRangeSqr;
        }
    }
}
