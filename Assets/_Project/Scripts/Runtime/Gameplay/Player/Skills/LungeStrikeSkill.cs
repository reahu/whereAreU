using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Audio;

namespace WhereAreU.Gameplay.Player.Skills
{
    /// <summary>
    /// Starter Skill 1: low coil followed by a straight horizontal thrust at 15 u/s with gravity off
    /// and active-phase invulnerability, sweeping a hitbox through every enemy once.
    /// </summary>
    [CreateAssetMenu(menuName = "Where Are U/Player/Skills/Lunge Strike", fileName = "SkillDef_LungeStrike")]
    public sealed class LungeStrikeSkill : PlayerSkillDefinition
    {
        [Header("Lunge Strike")]
        [Tooltip("Horizontal thrust speed in world units per second during active.")]
        [SerializeField, Min(1f)] private float _lungeSpeed = 15f;

        [Tooltip("Height of the swept hitbox covering the player's body in world units.")]
        [SerializeField, Min(0.1f)] private float _sweepHeight = 0.9f;

        [Tooltip("Base horizontal width added to the per-step swept distance.")]
        [SerializeField, Min(0.1f)] private float _bodyWidth = 0.8f;

        [Tooltip("Damage dealt to each enemy hit along the thrust.")]
        [SerializeField, Min(1)] private int _damage = 2;

        [Tooltip("Horizontal knockback speed in world units per second.")]
        [SerializeField, Min(0f)] private float _knockback = 6f;

        [Tooltip("Local hitstop freeze duration in seconds on impact.")]
        [SerializeField, Min(0f)] private float _hitStopSeconds = 0.05f;

        public LungeStrikeSkill()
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
                displayName: "Lunge Strike",
                clip: PlayerClip.SkillLunge,
                startupSeconds: 0.08f,
                activeSeconds: 0.20f,
                recoverySeconds: 0.12f,
                cooldownSeconds: 3.0f,
                usableInAir: true,
                oncePerAirtime: true,
                invulnerableDuringActive: true);
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            _lungeSpeed = Mathf.Max(1f, _lungeSpeed);
            _sweepHeight = Mathf.Max(0.1f, _sweepHeight);
            _bodyWidth = Mathf.Max(0.1f, _bodyWidth);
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
            private readonly LungeStrikeSkill _def;
            private readonly SkillContext _ctx;
            private float _lastX;
            private bool _hasLastX;

            public Runner(LungeStrikeSkill def, SkillContext ctx)
            {
                _def = def;
                _ctx = ctx;
            }

            public void Begin()
            {
                _lastX = _ctx.OwnerTransform.position.x;
                _hasLastX = true;

                if (_def.Sfx != null && Services.TryGet<IAudioService>(out var audio))
                {
                    audio.PlaySfx(_def.Sfx, _ctx.OwnerTransform.position);
                }
            }

            public void FixedTick(float dt, ActionPhase phase)
            {
                var facing = _ctx.Actions.Facing;

                if (phase == ActionPhase.Startup)
                {
                    _lastX = _ctx.OwnerTransform.position.x;
                    _hasLastX = true;
                    _ctx.Motor.SetConstraints(new MotorConstraints(
                        inputScale: 0f,
                        hasOverrideVelocity: true,
                        overrideVelocity: Vector2.zero,
                        ignoreGravity: true,
                        lockFacing: true,
                        blockJump: true));
                    return;
                }

                if (phase == ActionPhase.Active)
                {
                    _ctx.Motor.SetConstraints(new MotorConstraints(
                        inputScale: 0f,
                        hasOverrideVelocity: true,
                        overrideVelocity: new Vector2(facing * _def._lungeSpeed, 0f),
                        ignoreGravity: true,
                        lockFacing: true,
                        blockJump: true));

                    var currentPos = (Vector2)_ctx.OwnerTransform.position;
                    var prevX = _hasLastX ? _lastX : currentPos.x;
                    var predictedEndX = currentPos.x + facing * _def._lungeSpeed * dt;
                    var minX = Mathf.Min(prevX, Mathf.Min(currentPos.x, predictedEndX)) - _def._bodyWidth * 0.5f;
                    var maxX = Mathf.Max(prevX, Mathf.Max(currentPos.x, predictedEndX)) + _def._bodyWidth * 0.5f;
                    var boxCenter = new Vector2((minX + maxX) * 0.5f, currentPos.y);
                    var boxSize = new Vector2(Mathf.Max(_def._bodyWidth, maxX - minX), _def._sweepHeight);

                    _ctx.Actions.QueryBoxAndApplyHit(
                        boxCenter,
                        boxSize,
                        _def._damage,
                        _def._knockback,
                        _def._hitStopSeconds,
                        _def.Sfx);

                    _lastX = currentPos.x;
                    _hasLastX = true;
                    return;
                }

                // Recovery: decelerate smoothly to rest.
                _ctx.Motor.SetConstraints(new MotorConstraints(
                    inputScale: 0f,
                    hasOverrideVelocity: false,
                    overrideVelocity: Vector2.zero,
                    ignoreGravity: false,
                    lockFacing: true,
                    blockJump: true));
            }

            public void End()
            {
                _hasLastX = false;
                _ctx.Motor.ClampHorizontalSpeedToMax();
                _ctx.Motor.SetConstraints(MotorConstraints.None);
            }
        }
    }
}
