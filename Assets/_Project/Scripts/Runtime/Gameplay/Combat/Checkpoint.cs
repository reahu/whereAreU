using UnityEngine;
using WhereAreU.Core.Events;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Gameplay.Combat
{
    /// <summary>
    /// A lamp. The player comes back at the last one touched. Each lamp refills the hearts the first time.
    /// Its object name identifies it in the save file, so names must be unique in a scene.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public sealed class Checkpoint : MonoBehaviour
    {
        private const float PlayerHeightAboveFloor = 0.5f;

        [SerializeField] private SpriteRenderer _renderer;
        [SerializeField] private Sprite _unlit;
        [SerializeField] private Sprite _lit;

        /// <summary>
        /// True once the player has touched this lamp.
        /// </summary>
        public bool IsLit { get; private set; }

        private void Awake()
        {
            _renderer.sprite = _unlit;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.TryGetComponent<PlayerVitals>(out var player) || player.IsDead)
            {
                return;
            }

            player.SetRespawnPoint((Vector2)transform.position + new Vector2(0f, PlayerHeightAboveFloor));
            if (IsLit)
            {
                return;
            }

            IsLit = true;
            _renderer.sprite = _lit;
            player.HealToFull();
            EventBus<CheckpointReached>.Raise(new CheckpointReached(gameObject.scene.name, name));
        }
    }
}
