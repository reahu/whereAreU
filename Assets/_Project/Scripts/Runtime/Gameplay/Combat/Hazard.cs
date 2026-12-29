using UnityEngine;

namespace WhereAreU.Gameplay.Combat
{
    /// <summary>
    /// A trigger that hurts whatever stays inside it. The target's own safe time after a hit limits how often.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public sealed class Hazard : MonoBehaviour
    {
        [Tooltip("Hearts lost per hit.")]
        [SerializeField, Min(1)] private int _damage = 1;

        private void OnTriggerStay2D(Collider2D other)
        {
            if (!other.TryGetComponent<IDamageable>(out var target))
            {
                return;
            }

            var away = other.bounds.center.x < transform.position.x ? -1f : 1f;
            target.ReceiveHit(new HitInfo(_damage, new Vector2(away, 0f), 0f, 0));
        }
    }
}
