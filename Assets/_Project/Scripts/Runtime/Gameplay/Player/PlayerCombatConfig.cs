using UnityEngine;
using WhereAreU.Core.Audio;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// ScriptableObject holding all tunable attack combo, air attack, dodge, and buffer timings.
    /// Defaults match the short-sword + dash baseline in <c>Docs/PLAYER_ACTIONS_SKILLS_PLAN.md</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "Where Are U/Player/Player Combat Config", fileName = "PlayerCombatConfig_Default")]
    public sealed class PlayerCombatConfig : ScriptableObject
    {
        [Header("Ground 3-Hit Combo")]
        [Tooltip("Attack 1: rising slash.")]
        [SerializeField] private AttackSpec _attack1 = new()
        {
            StartupSeconds = 0.07f,
            ActiveSeconds = 0.07f,
            RecoverySeconds = 0.14f,
            ForwardSpeedDuringActive = 2f,
            HitboxOffset = new Vector2(0.65f, 0.05f),
            HitboxSize = new Vector2(1.0f, 0.8f),
            Damage = 1,
            Knockback = 2f,
            HitStopSeconds = 0.05f,
        };

        [Tooltip("Attack 2: back-slash.")]
        [SerializeField] private AttackSpec _attack2 = new()
        {
            StartupSeconds = 0.07f,
            ActiveSeconds = 0.07f,
            RecoverySeconds = 0.14f,
            ForwardSpeedDuringActive = 2f,
            HitboxOffset = new Vector2(0.65f, 0.05f),
            HitboxSize = new Vector2(1.0f, 0.8f),
            Damage = 1,
            Knockback = 2f,
            HitStopSeconds = 0.05f,
        };

        [Tooltip("Attack 3: overhead finisher.")]
        [SerializeField] private AttackSpec _attack3 = new()
        {
            StartupSeconds = 0.10f,
            ActiveSeconds = 0.10f,
            RecoverySeconds = 0.20f,
            ForwardSpeedDuringActive = 3f,
            HitboxOffset = new Vector2(0.75f, 0.10f),
            HitboxSize = new Vector2(1.3f, 1.0f),
            Damage = 2,
            Knockback = 6f,
            HitStopSeconds = 0.08f,
        };

        [Header("Air Attack")]
        [Tooltip("Single-hit airborne slash.")]
        [SerializeField] private AttackSpec _airAttack = new()
        {
            StartupSeconds = 0.06f,
            ActiveSeconds = 0.06f,
            RecoverySeconds = 0.12f,
            ForwardSpeedDuringActive = 0f,
            HitboxOffset = new Vector2(0.55f, -0.10f),
            HitboxSize = new Vector2(1.1f, 1.0f),
            Damage = 1,
            Knockback = 2f,
            HitStopSeconds = 0.04f,
        };

        [Header("Combo & Buffering")]
        [Tooltip("Duration in seconds a press that cannot start immediately is kept buffered.")]
        [SerializeField, Min(0.01f)] private float _inputBufferSeconds = 0.15f;

        [Tooltip("Window in seconds after an attack recovery ends before the ground combo resets to step 1.")]
        [SerializeField, Min(0.01f)] private float _comboResetSeconds = 0.30f;

        [Header("Dodge (Dash)")]
        [Tooltip("Dash startup phase duration in seconds.")]
        [SerializeField, Min(0.01f)] private float _dodgeStartupSeconds = 0.03f;

        [Tooltip("Dash active phase duration in seconds.")]
        [SerializeField, Min(0.01f)] private float _dodgeActiveSeconds = 0.12f;

        [Tooltip("Dash recovery phase duration in seconds.")]
        [SerializeField, Min(0.01f)] private float _dodgeRecoverySeconds = 0.03f;

        [Tooltip("Horizontal dash speed in world units per second during all three dash phases.")]
        [SerializeField, Min(0.1f)] private float _dodgeSpeed = 14f;

        [Tooltip("Cooldown in seconds measured from the end of the dash.")]
        [SerializeField, Min(0f)] private float _dodgeCooldownSeconds = 0.35f;

        [Tooltip("Maximum air dashes allowed per airtime (reset on landing).")]
        [SerializeField, Min(0)] private int _dodgeAirUsesPerJump = 1;

        [Tooltip("Optional sound effect played when starting a dash.")]
        [SerializeField] private SoundDefinition _dodgeSfx;

        [Header("Hurt")]
        [Tooltip("Speed the player is pushed away at when hit. X is away from the attacker.")]
        [SerializeField] private Vector2 _hurtPush = new(5f, 4f);

        [Tooltip("Seconds without control after a hit.")]
        [SerializeField, Min(0.05f)] private float _hurtStunSeconds = 0.3f;

        [Tooltip("Seconds during which the player cannot be hit again. Also used after coming back.")]
        [SerializeField, Min(0f)] private float _hurtSafeSeconds = 1f;

        [Tooltip("Seconds between losing the last heart and coming back at the checkpoint.")]
        [SerializeField, Min(0.1f)] private float _respawnSeconds = 1f;

        [Tooltip("Optional sound effect played when the player is hit.")]
        [SerializeField] private SoundDefinition _hurtSfx;

        public AttackSpec Attack1 => _attack1;
        public AttackSpec Attack2 => _attack2;
        public AttackSpec Attack3 => _attack3;
        public AttackSpec AirAttack => _airAttack;
        public float InputBufferSeconds => _inputBufferSeconds;
        public float ComboResetSeconds => _comboResetSeconds;
        public float DodgeStartupSeconds => _dodgeStartupSeconds;
        public float DodgeActiveSeconds => _dodgeActiveSeconds;
        public float DodgeRecoverySeconds => _dodgeRecoverySeconds;
        public float DodgeSpeed => _dodgeSpeed;
        public float DodgeCooldownSeconds => _dodgeCooldownSeconds;
        public int DodgeAirUsesPerJump => _dodgeAirUsesPerJump;
        public SoundDefinition DodgeSfx => _dodgeSfx;
        public Vector2 HurtPush => _hurtPush;
        public SoundDefinition HurtSfx => _hurtSfx;

        /// <summary>
        /// Returns the <see cref="AttackSpec"/> for ground combo step 1, 2, or 3.
        /// </summary>
        public AttackSpec GetAttackSpec(int step)
        {
            return step switch
            {
                2 => _attack2,
                3 => _attack3,
                _ => _attack1,
            };
        }

        /// <summary>
        /// Builds a plain C# <see cref="PlayerActionLogic.Config"/> snapshot for deterministic stepping.
        /// </summary>
        public PlayerActionLogic.Config ToLogicConfig()
        {
            return new PlayerActionLogic.Config
            {
                Attack1 = _attack1.ToTiming(),
                Attack2 = _attack2.ToTiming(),
                Attack3 = _attack3.ToTiming(),
                AirAttack = _airAttack.ToTiming(),
                Dodge = new PlayerActionLogic.ActionTiming(_dodgeStartupSeconds, _dodgeActiveSeconds, _dodgeRecoverySeconds),
                DodgeCooldown = _dodgeCooldownSeconds,
                DodgeAirUses = _dodgeAirUsesPerJump,
                InputBufferSeconds = _inputBufferSeconds,
                ComboResetSeconds = _comboResetSeconds,
            };
        }

        /// <summary>
        /// Builds the timers used when the player is hit.
        /// </summary>
        public PlayerHurtLogic.Config ToHurtConfig()
        {
            return new PlayerHurtLogic.Config(_hurtStunSeconds, _hurtSafeSeconds, _respawnSeconds);
        }

        private void OnValidate()
        {
            _attack1.ClampValid();
            _attack2.ClampValid();
            _attack3.ClampValid();
            _airAttack.ClampValid();
            _inputBufferSeconds = Mathf.Max(0.01f, _inputBufferSeconds);
            _comboResetSeconds = Mathf.Max(0.01f, _comboResetSeconds);
            _dodgeStartupSeconds = Mathf.Max(0.01f, _dodgeStartupSeconds);
            _dodgeActiveSeconds = Mathf.Max(0.01f, _dodgeActiveSeconds);
            _dodgeRecoverySeconds = Mathf.Max(0.01f, _dodgeRecoverySeconds);
            _dodgeSpeed = Mathf.Max(0.1f, _dodgeSpeed);
            _dodgeCooldownSeconds = Mathf.Max(0f, _dodgeCooldownSeconds);
            _dodgeAirUsesPerJump = Mathf.Max(0, _dodgeAirUsesPerJump);
            _hurtPush = Vector2.Max(Vector2.zero, _hurtPush);
            _hurtStunSeconds = Mathf.Max(0.05f, _hurtStunSeconds);
            _hurtSafeSeconds = Mathf.Max(0f, _hurtSafeSeconds);
            _respawnSeconds = Mathf.Max(0.1f, _respawnSeconds);
        }
    }
}
