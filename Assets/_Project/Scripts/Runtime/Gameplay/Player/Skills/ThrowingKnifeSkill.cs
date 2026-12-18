using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Audio;

namespace WhereAreU.Gameplay.Player.Skills
{
    /// <summary>
    /// Starter Skill 2: releases a pooled throwing knife straight forward from the hand at 16 u/s
    /// for up to 10 u. Stands still on the ground; preserves air control while airborne.
    /// </summary>
    [CreateAssetMenu(menuName = "Where Are U/Player/Skills/Throwing Knife", fileName = "SkillDef_ThrowingKnife")]
    public sealed class ThrowingKnifeSkill : PlayerSkillDefinition
    {
        [Header("Throwing Knife")]
        [Tooltip("Hand spawn offset relative to the player root (mirrored horizontally by facing).")]
        [SerializeField] private Vector2 _spawnOffset = new(0.45f, 0.15f);

        [Tooltip("Horizontal flight speed in world units per second.")]
        [SerializeField, Min(1f)] private float _knifeSpeed = 16f;

        [Tooltip("Maximum horizontal travel distance before deactivating.")]
        [SerializeField, Min(0.5f)] private float _maxDistance = 10f;

        [Tooltip("Damage dealt on hitting the first enemy.")]
        [SerializeField, Min(1)] private int _damage = 1;

        [Tooltip("Horizontal knockback speed in world units per second.")]
        [SerializeField, Min(0f)] private float _knockback = 2f;

        [Tooltip("Local hitstop duration on knife impact (0 by default for ranged hits).")]
        [SerializeField, Min(0f)] private float _hitStopSeconds = 0f;

        public ThrowingKnifeSkill()
        {
            ApplyDefaults();
        }

        private void Reset()
        {
            ApplyDefaults();
        }

        private void ApplyDefaults()
        {
            SetDefaults(
                displayName: "Throwing Knife",
                clip: PlayerClip.SkillThrow,
                startupSeconds: 0.10f,
                activeSeconds: 0.04f,
                recoverySeconds: 0.16f,
                cooldownSeconds: 1.2f,
                usableInAir: true,
                oncePerAirtime: false,
                invulnerableDuringActive: false);
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            _knifeSpeed = Mathf.Max(1f, _knifeSpeed);
            _maxDistance = Mathf.Max(0.5f, _maxDistance);
            _damage = Mathf.Max(1, _damage);
            _knockback = Mathf.Max(0f, _knockback);
            _hitStopSeconds = Mathf.Max(0f, _hitStopSeconds);
        }

        public override ISkillRunner CreateRunner(SkillContext context)
        {
            return new Runner(this, context);
        }

        private sealed class Runner : ISkillRunner
        {
            private readonly ThrowingKnifeSkill _def;
            private readonly SkillContext _ctx;
            private bool _releasedThisCast;

            public Runner(ThrowingKnifeSkill def, SkillContext ctx)
            {
                _def = def;
                _ctx = ctx;
            }

            public void Begin()
            {
                _releasedThisCast = false;
            }

            public void FixedTick(float dt, ActionPhase phase)
            {
                var inputScale = _ctx.Motor.IsGrounded ? 0f : 1f;
                _ctx.Motor.SetConstraints(new MotorConstraints(
                    inputScale: inputScale,
                    hasOverrideVelocity: false,
                    overrideVelocity: Vector2.zero,
                    ignoreGravity: false,
                    lockFacing: true,
                    blockJump: true));

                if (phase == ActionPhase.Active && !_releasedThisCast)
                {
                    _releasedThisCast = true;
                    var facing = _ctx.Actions.Facing;
                    var root = (Vector2)_ctx.OwnerTransform.position;
                    var origin = new Vector2(
                        root.x + _def._spawnOffset.x * facing,
                        root.y + _def._spawnOffset.y);

                    _ctx.TryLaunchKnife(
                        origin,
                        facing,
                        _def._knifeSpeed,
                        _def._maxDistance,
                        _def._damage,
                        _def._knockback,
                        _def._hitStopSeconds,
                        _def.Sfx);

                    if (_def.Sfx != null && Services.TryGet<IAudioService>(out var audio))
                    {
                        audio.PlaySfx(_def.Sfx, origin);
                    }
                }
            }

            public void End()
            {
                _ctx.Motor.SetConstraints(MotorConstraints.None);
            }
        }
    }
}
