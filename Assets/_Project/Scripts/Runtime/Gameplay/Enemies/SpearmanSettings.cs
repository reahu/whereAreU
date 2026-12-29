using System;
using UnityEngine;

namespace WhereAreU.Gameplay.Enemies
{
    /// <summary>
    /// Numbers that decide how a spearman behaves. Distances in world units, times in seconds.
    /// </summary>
    [Serializable]
    public struct SpearmanSettings
    {
        [Header("Patrol")]
        [Tooltip("How far he walks to each side of his post. 0 makes him stand guard and look around.")]
        [Min(0f)] public float PatrolRange;
        [Min(0f)] public float PatrolSpeed;
        [Tooltip("Pause before turning round.")]
        [Min(0.1f)] public float PatrolPause;

        [Header("Seeing the player")]
        [Tooltip("How far he sees in the direction he faces.")]
        [Min(0f)] public float SightRange;
        [Tooltip("How close the player can come behind his back before he turns round.")]
        [Min(0f)] public float HearingRange;
        [Tooltip("Largest height difference at which he notices the player.")]
        [Min(0f)] public float SenseHeight;
        [Tooltip("How long he stands still after noticing the player.")]
        [Min(0f)] public float NoticeSeconds;
        [Tooltip("Farther away than this, the player is out of sight.")]
        [Min(0f)] public float LoseRange;
        [Tooltip("How long he looks around before going back to his post.")]
        [Min(0f)] public float LoseSeconds;

        [Header("Fight")]
        [Min(0f)] public float ChaseSpeed;
        [Tooltip("Distance between the two bodies at which he starts an attack.")]
        [Min(0f)] public float AttackRange;
        [Tooltip("Largest height difference at which he starts an attack.")]
        [Min(0f)] public float AttackHeight;
        [Tooltip("Warning before every attack. Below 0.4 the attack feels unfair.")]
        [Min(0.1f)] public float WindupSeconds;
        [Tooltip("How long the spear hurts.")]
        [Min(0.02f)] public float ThrustSeconds;
        [Tooltip("Step forward during the attack.")]
        [Min(0f)] public float ThrustSpeed;
        [Tooltip("How long he is open to attack afterwards. A full combo needs about 0.5.")]
        [Min(0f)] public float RecoverSeconds;
        [Tooltip("How long a hit knocks him off balance.")]
        [Min(0f)] public float StaggerSeconds;

        /// <summary>
        /// Starting values from <c>Docs/DANGER_PLAN.md</c>.
        /// </summary>
        public static SpearmanSettings Default => new()
        {
            PatrolRange = 3f,
            PatrolSpeed = 1.4f,
            PatrolPause = 0.9f,
            SightRange = 7f,
            HearingRange = 2.5f,
            SenseHeight = 2.5f,
            NoticeSeconds = 0.35f,
            LoseRange = 10f,
            LoseSeconds = 2f,
            ChaseSpeed = 2.6f,
            AttackRange = 1.9f,
            AttackHeight = 0.9f,
            WindupSeconds = 0.5f,
            ThrustSeconds = 0.14f,
            ThrustSpeed = 2f,
            RecoverSeconds = 0.8f,
            StaggerSeconds = 0.4f,
        };
    }
}
