using UnityEngine;
using WhereAreU.Core.Audio;

namespace WhereAreU.Gameplay.Enemies
{
    /// <summary>
    /// Everything about a spearman that can be tuned in the Inspector.
    /// </summary>
    [CreateAssetMenu(menuName = "Where Are U/Enemies/Spearman Config", fileName = "SpearmanConfig_Default")]
    public sealed class SpearmanConfig : ScriptableObject
    {
        [Tooltip("How he moves, sees and fights.")]
        [SerializeField] private SpearmanSettings _settings = SpearmanSettings.Default;

        [Header("Spear")]
        [Tooltip("Middle of the hurting area, from his feet, when he faces right.")]
        [SerializeField] private Vector2 _spearOffset = new(1.05f, 0.5f);

        [Tooltip("Size of the hurting area.")]
        [SerializeField] private Vector2 _spearSize = new(1.5f, 0.35f);

        [Tooltip("Hearts lost per hit.")]
        [SerializeField, Min(1)] private int _damage = 1;

        [Header("Sounds (optional)")]
        [Tooltip("Played when he notices the player.")]
        [SerializeField] private SoundDefinition _noticeSfx;

        [Tooltip("Played when the spear shoots out.")]
        [SerializeField] private SoundDefinition _thrustSfx;

        public SpearmanSettings Settings => _settings;
        public Vector2 SpearOffset => _spearOffset;
        public Vector2 SpearSize => _spearSize;
        public int Damage => _damage;
        public SoundDefinition NoticeSfx => _noticeSfx;
        public SoundDefinition ThrustSfx => _thrustSfx;
    }
}
