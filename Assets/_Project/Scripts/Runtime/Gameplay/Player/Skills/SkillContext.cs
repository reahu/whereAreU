using UnityEngine;
using WhereAreU.Core.Audio;
using WhereAreU.Gameplay.Combat;

namespace WhereAreU.Gameplay.Player.Skills
{
    /// <summary>
    /// Shared dependencies passed once to every <see cref="ISkillRunner"/> at <c>Awake</c>.
    /// </summary>
    public sealed class SkillContext
    {
        private readonly ThrownKnife[] _knifePool;

        public Transform OwnerTransform { get; }
        public PlayerMotor2D Motor { get; }
        public PlayerActions Actions { get; }
        public PlayerFx Fx { get; }

        public SkillContext(
            Transform ownerTransform,
            PlayerMotor2D motor,
            PlayerActions actions,
            PlayerFx fx,
            ThrownKnife[] knifePool)
        {
            OwnerTransform = ownerTransform;
            Motor = motor;
            Actions = actions;
            Fx = fx;
            _knifePool = knifePool ?? System.Array.Empty<ThrownKnife>();
        }

        /// <summary>
        /// Launches the first inactive knife from the pool. Returns false if all knives are already in flight.
        /// </summary>
        public bool TryLaunchKnife(
            Vector2 origin,
            int facing,
            float speed,
            float maxDistance,
            int damage,
            float knockbackSpeed,
            float hitStopSeconds,
            SoundDefinition hitSfx)
        {
            for (var i = 0; i < _knifePool.Length; i++)
            {
                var knife = _knifePool[i];
                if (knife != null && !knife.IsActive)
                {
                    knife.Launch(origin, facing, speed, maxDistance, damage, knockbackSpeed, hitStopSeconds, hitSfx, Actions);
                    return true;
                }
            }

            return false;
        }
    }
}
