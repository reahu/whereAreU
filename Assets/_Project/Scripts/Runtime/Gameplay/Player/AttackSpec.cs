using System;
using UnityEngine;
using WhereAreU.Core.Audio;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Tunable timing, hitbox, movement, and impact parameters for a single melee attack step.
    /// </summary>
    [Serializable]
    public struct AttackSpec
    {
        [Tooltip("Wind-up duration in seconds before the hitbox activates.")]
        [Min(0.01f)] public float StartupSeconds;

        [Tooltip("Duration in seconds during which the hitbox queries targets.")]
        [Min(0.01f)] public float ActiveSeconds;

        [Tooltip("Follow-through duration in seconds (cancellable into next attack, dodge, skill, or jump).")]
        [Min(0.01f)] public float RecoverySeconds;

        [Tooltip("Forward horizontal speed in world units per second applied during the active window on the ground.")]
        [Min(0f)] public float ForwardSpeedDuringActive;

        [Tooltip("Hitbox centre offset in local space relative to the player root (mirrored by facing).")]
        public Vector2 HitboxOffset;

        [Tooltip("Hitbox width and height in world units.")]
        public Vector2 HitboxSize;

        [Tooltip("Damage dealt on hit.")]
        [Min(1)] public int Damage;

        [Tooltip("Horizontal knockback speed in units per second (signed by facing).")]
        [Min(0f)] public float Knockback;

        [Tooltip("Local attacker hitstop freeze duration in seconds when a hit lands.")]
        [Min(0f)] public float HitStopSeconds;

        [Tooltip("Optional sound effect played when this step lands a hit.")]
        public SoundDefinition HitSfx;

        public void ClampValid()
        {
            StartupSeconds = Mathf.Max(0.01f, StartupSeconds);
            ActiveSeconds = Mathf.Max(0.01f, ActiveSeconds);
            RecoverySeconds = Mathf.Max(0.01f, RecoverySeconds);
            ForwardSpeedDuringActive = Mathf.Max(0f, ForwardSpeedDuringActive);
            HitboxSize.x = Mathf.Max(0.05f, HitboxSize.x);
            HitboxSize.y = Mathf.Max(0.05f, HitboxSize.y);
            Damage = Mathf.Max(1, Damage);
            Knockback = Mathf.Max(0f, Knockback);
            HitStopSeconds = Mathf.Max(0f, HitStopSeconds);
        }

        public PlayerActionLogic.ActionTiming ToTiming()
        {
            return new PlayerActionLogic.ActionTiming(StartupSeconds, ActiveSeconds, RecoverySeconds);
        }
    }
}
