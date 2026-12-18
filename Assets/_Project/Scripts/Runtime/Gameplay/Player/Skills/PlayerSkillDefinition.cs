using UnityEngine;
using WhereAreU.Core.Audio;

namespace WhereAreU.Gameplay.Player.Skills
{
    /// <summary>
    /// Base ScriptableObject defining timing, cooldown, air-use rules, animation clip, and
    /// runner factory for an equippable player martial skill.
    /// </summary>
    public abstract class PlayerSkillDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Display name shown on the HUD skill slot.")]
        [SerializeField] private string _displayName = "Skill";

        [Tooltip("PlayerClip played via phased mapping while this skill executes.")]
        [SerializeField] private PlayerClip _clip = PlayerClip.SkillLunge;

        [Header("Timing & Cooldown")]
        [Tooltip("Wind-up duration in seconds before the active window.")]
        [SerializeField, Min(0.01f)] private float _startupSeconds = 0.08f;

        [Tooltip("Active execution duration in seconds.")]
        [SerializeField, Min(0.01f)] private float _activeSeconds = 0.16f;

        [Tooltip("Recovery duration in seconds after active ends.")]
        [SerializeField, Min(0.01f)] private float _recoverySeconds = 0.12f;

        [Tooltip("Cooldown in seconds starting when the skill cast begins.")]
        [SerializeField, Min(0f)] private float _cooldownSeconds = 2.0f;

        [Header("Air & Defence Rules")]
        [Tooltip("Whether this skill can be activated while airborne.")]
        [SerializeField] private bool _usableInAir = true;

        [Tooltip("If usable in air, restricts activation to once per airtime until landing.")]
        [SerializeField] private bool _oncePerAirtime;

        [Tooltip("Grants invulnerability during the active phase.")]
        [SerializeField] private bool _invulnerableDuringActive;

        [Header("Audio (Optional)")]
        [Tooltip("Optional sound effect played when this skill fires or impacts.")]
        [SerializeField] private SoundDefinition _sfx;

        public string DisplayName => _displayName;
        public PlayerClip Clip => _clip;
        public float StartupSeconds => _startupSeconds;
        public float ActiveSeconds => _activeSeconds;
        public float RecoverySeconds => _recoverySeconds;
        public float CooldownSeconds => _cooldownSeconds;
        public bool UsableInAir => _usableInAir;
        public bool OncePerAirtime => _oncePerAirtime;
        public bool InvulnerableDuringActive => _invulnerableDuringActive;
        public SoundDefinition Sfx => _sfx;

        /// <summary>
        /// Converts this asset's timing and rule fields into a plain C# <see cref="PlayerActionLogic.SkillSpec"/>.
        /// </summary>
        public PlayerActionLogic.SkillSpec ToSkillSpec()
        {
            return new PlayerActionLogic.SkillSpec(
                new PlayerActionLogic.ActionTiming(_startupSeconds, _activeSeconds, _recoverySeconds),
                _cooldownSeconds,
                _usableInAir,
                _oncePerAirtime,
                _invulnerableDuringActive);
        }

        /// <summary>
        /// Creates a stateful runner for this skill. Invoked once per equipped slot during <c>Awake</c>.
        /// </summary>
        public abstract ISkillRunner CreateRunner(SkillContext context);

        protected void SetDefaults(
            string displayName,
            PlayerClip clip,
            float startupSeconds,
            float activeSeconds,
            float recoverySeconds,
            float cooldownSeconds,
            bool usableInAir,
            bool oncePerAirtime,
            bool invulnerableDuringActive)
        {
            _displayName = displayName;
            _clip = clip;
            _startupSeconds = startupSeconds;
            _activeSeconds = activeSeconds;
            _recoverySeconds = recoverySeconds;
            _cooldownSeconds = cooldownSeconds;
            _usableInAir = usableInAir;
            _oncePerAirtime = oncePerAirtime;
            _invulnerableDuringActive = invulnerableDuringActive;
        }

        protected virtual void OnValidate()
        {
            _startupSeconds = Mathf.Max(0.01f, _startupSeconds);
            _activeSeconds = Mathf.Max(0.01f, _activeSeconds);
            _recoverySeconds = Mathf.Max(0.01f, _recoverySeconds);
            _cooldownSeconds = Mathf.Max(0f, _cooldownSeconds);
        }
    }
}
