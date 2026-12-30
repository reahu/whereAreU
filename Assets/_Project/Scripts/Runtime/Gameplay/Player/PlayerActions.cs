using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Audio;
using WhereAreU.Core.Common;
using WhereAreU.Gameplay.Combat;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Runtime combat action host for the player. Owns <see cref="PlayerActionLogic"/>, queues
    /// presses from <see cref="PlayerController"/> or tests, applies <see cref="MotorConstraints"/>
    /// per phase, executes active-window hitbox queries with per-swing hit deduplication and local
    /// hitstop, and coordinates <see cref="PlayerFx"/> and optional skill runners.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMotor2D))]
    public sealed class PlayerActions : MonoBehaviour
    {
        private const int MaxTargetsPerSwing = 8;

        private static readonly ProfilerMarker s_actionsMarker = new("Player.Actions");

        /// <summary>
        /// Internal dispatch hook implemented by <c>PlayerSkills</c> so <see cref="PlayerActions"/>
        /// drives skill runners without coupling Phase B to Phase C.
        /// </summary>
        public interface ISkillHooks
        {
            void OnSkillBegin(int slot);
            void OnSkillFixedTick(int slot, float dt, ActionPhase phase);
            void OnSkillEnd(int slot);
            PlayerClip GetSkillClip(int slot);
        }

        [Header("Configuration")]
        [Tooltip("Tunable attack combo, air attack, dodge, and buffer configuration.")]
        [SerializeField] private PlayerCombatConfig _config;

        private PlayerMotor2D _motor;
        private PlayerFx _fx;
        private PlayerActionLogic _logic;
        private ISkillHooks _skillHooks;

        private ContactFilter2D _enemyFilter;
        private readonly List<Collider2D> _overlapBuffer = new(16);
        private readonly IDamageable[] _hitTargets = new IDamageable[MaxTargetsPerSwing];
        private int _hitTargetCount;
        private int _trackedSwingId = -1;

        private bool _queuedAttack;
        private bool _queuedDodge;
        private bool _queuedSkill0;
        private bool _queuedSkill1;
        private bool _queuedJump;

        private int _activeSkillRunnerSlot = -1;
        private bool _wasInDodge;
        private bool _isBlocked;
        private MotorConstraints _blockedConstraints;

        public PlayerCombatConfig Config => _config;
        public PlayerAction CurrentAction => _logic != null ? _logic.CurrentAction : PlayerAction.None;
        public int CurrentStep => _logic != null ? _logic.AttackStep : 0;
        public int ActiveSkillSlot => _logic != null ? _logic.ActiveSkillSlot : -1;
        public ActionPhase Phase => _logic != null ? _logic.Phase : ActionPhase.Startup;
        public float TimeInPhase => _logic != null ? _logic.TimeInPhase : 0f;
        public float CurrentPhaseDuration => _logic != null ? _logic.CurrentPhaseDuration : 0f;
        public int Facing => _logic != null ? _logic.Facing : (_motor != null ? _motor.FacingDirection : 1);
        public bool IsInvulnerable => _logic != null && _logic.IsInvulnerable;
        public bool IsHitStopped => _logic != null && _logic.IsHitStopped;
        public int CurrentSwingId => _logic != null ? _logic.SwingId : 0;
        public PlayerMotor2D Motor => _motor;
        public PlayerFx Fx => _fx;

        /// <summary>
        /// Queues an attack press to be processed on the next fixed step.
        /// </summary>
        public void RequestAttack()
        {
            _queuedAttack = true;
        }

        /// <summary>
        /// Queues a dodge press to be processed on the next fixed step.
        /// </summary>
        public void RequestDodge()
        {
            _queuedDodge = true;
        }

        /// <summary>
        /// Queues a skill cast for slot 0 or 1 to be processed on the next fixed step.
        /// </summary>
        public void RequestSkill(int slot)
        {
            if (slot == 0)
            {
                _queuedSkill0 = true;
            }
            else if (slot == 1)
            {
                _queuedSkill1 = true;
            }
        }

        /// <summary>
        /// Notifies the action arbiter that jump was pressed so grounded attack recovery can cancel into a jump.
        /// </summary>
        public void NotifyJumpPressed()
        {
            _queuedJump = true;
        }

        /// <summary>
        /// Takes control away: ends the current action, ignores presses and applies <paramref name="constraints"/>
        /// to the motor until <see cref="Unblock"/>. Cooldowns keep running.
        /// </summary>
        public void Block(in MotorConstraints constraints)
        {
            _blockedConstraints = constraints;
            if (_isBlocked)
            {
                return;
            }

            _isBlocked = true;
            EnsureLogic();
            _logic.Interrupt();
            _wasInDodge = false;
            EndSkillRunner();
        }

        /// <summary>
        /// Gives control back after <see cref="Block"/>.
        /// </summary>
        public void Unblock()
        {
            _isBlocked = false;
        }

        /// <summary>
        /// Registers skill runner hooks and timing specs during <c>Awake</c>.
        /// </summary>
        public void RegisterSkillHooks(ISkillHooks hooks)
        {
            _skillHooks = hooks;
        }

        /// <summary>
        /// Configures a skill slot's timing and cooldown spec inside the underlying <see cref="PlayerActionLogic"/>.
        /// </summary>
        public void ConfigureSkillSlot(int slot, PlayerActionLogic.SkillSpec spec)
        {
            EnsureLogic();
            _logic.SetSkillSpec(slot, spec);
        }

        /// <summary>
        /// Locks or unlocks skill <paramref name="slot"/> inside the underlying <see cref="PlayerActionLogic"/>.
        /// </summary>
        public void SetSkillLocked(int slot, bool locked)
        {
            EnsureLogic();
            _logic.SetSkillLocked(slot, locked);
        }

        /// <summary>
        /// True when skill <paramref name="slot"/> is currently locked.
        /// </summary>
        public bool IsSkillLocked(int slot)
        {
            return _logic != null && _logic.IsSkillLocked(slot);
        }

        /// <summary>
        /// Returns normalized cooldown in [0, 1] for skill <paramref name="slot"/> (1 = just used, 0 = ready).
        /// </summary>
        public float GetSkillCooldown01(int slot)
        {
            return _logic != null ? _logic.GetSkillCooldown01(slot) : 0f;
        }

        /// <summary>
        /// Resolves the animation clip for an active skill slot.
        /// </summary>
        public PlayerClip GetActiveSkillClip()
        {
            if (_skillHooks != null && ActiveSkillSlot >= 0)
            {
                return _skillHooks.GetSkillClip(ActiveSkillSlot);
            }

            return ActiveSkillSlot == 1 ? PlayerClip.SkillThrow : PlayerClip.SkillLunge;
        }

        /// <summary>
        /// Clears the per-swing hit deduplication list for the current swing id.
        /// </summary>
        public void ResetSwingHits()
        {
            _hitTargetCount = 0;
            for (var i = 0; i < _hitTargets.Length; i++)
            {
                _hitTargets[i] = null;
            }

            _trackedSwingId = CurrentSwingId;
        }

        /// <summary>
        /// Queries an axis-aligned box on the <see cref="Layers.Enemy"/> layer (triggers included)
        /// and applies at most one hit per target for the current swing.
        /// </summary>
        public int QueryBoxAndApplyHit(
            Vector2 worldCenter,
            Vector2 size,
            int damage,
            float knockbackSpeed,
            float hitStopSeconds,
            SoundDefinition hitSfx)
        {
            if (_trackedSwingId != CurrentSwingId)
            {
                ResetSwingHits();
            }

            _overlapBuffer.Clear();
            var count = Physics2D.OverlapBox(worldCenter, size, 0f, _enemyFilter, _overlapBuffer);
            var landed = 0;

            for (var i = 0; i < count; i++)
            {
                var col = _overlapBuffer[i];
                if (col == null)
                {
                    continue;
                }

                var impactPoint = col.ClosestPoint(worldCenter);
                if (TryApplyHitToCollider(col, impactPoint, damage, knockbackSpeed, hitStopSeconds, hitSfx, deduplicateSwing: true))
                {
                    landed++;
                }
            }

            return landed;
        }

        /// <summary>
        /// Attempts to apply a combat hit to <paramref name="col"/>, optionally enforcing one-hit-per-swing
        /// deduplication, local attacker hitstop, hit spark VFX, and optional SFX.
        /// </summary>
        public bool TryApplyHitToCollider(
            Collider2D col,
            Vector2 impactPoint,
            int damage,
            float knockbackSpeed,
            float hitStopSeconds,
            SoundDefinition hitSfx,
            bool deduplicateSwing,
            int explicitFacing = 0)
        {
            if (col == null)
            {
                return false;
            }

            if (!col.TryGetComponent<IDamageable>(out var damageable))
            {
                damageable = col.GetComponentInParent<IDamageable>();
                if (damageable == null)
                {
                    return false;
                }
            }

            if (deduplicateSwing && HasHitTargetThisSwing(damageable))
            {
                return false;
            }

            var sign = explicitFacing != 0 ? (explicitFacing > 0 ? 1 : -1) : Facing;
            var hitInfo = new HitInfo(damage, new Vector2(sign * knockbackSpeed, 0f), hitStopSeconds, CurrentSwingId);
            if (!damageable.ReceiveHit(in hitInfo))
            {
                return false;
            }

            if (deduplicateSwing && _hitTargetCount < _hitTargets.Length)
            {
                _hitTargets[_hitTargetCount++] = damageable;
            }

            if (hitStopSeconds > 0f && _logic != null)
            {
                _logic.TriggerHitStop(hitStopSeconds);
            }

            if (_fx != null)
            {
                _fx.SpawnHitSpark(new Vector3(impactPoint.x, impactPoint.y, 0f));
            }

            PlayOptionalSfx(hitSfx, impactPoint);
            return true;
        }

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor2D>();
            TryGetComponent(out _fx);

            _enemyFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = Layers.Mask(Layers.Enemy),
                useTriggers = true,
            };

            EnsureLogic();
        }

        private void EnsureLogic()
        {
            if (_logic != null)
            {
                return;
            }

            var logicConfig = _config != null
                ? _config.ToLogicConfig()
                : PlayerActionLogic.Config.CreateDefault();
            var initialFacing = _motor != null ? _motor.FacingDirection : 1;
            _logic = new PlayerActionLogic(logicConfig, initialFacing);
        }

        private void FixedUpdate()
        {
            using (s_actionsMarker.Auto())
            {
                EnsureLogic();

                if (_isBlocked)
                {
                    StepWhileBlocked();
                    return;
                }

                if (_logic.CurrentAction == PlayerAction.None)
                {
                    _logic.SyncFacingWhenIdle(_motor.FacingDirection);
                }

                var previousAction = _logic.CurrentAction;
                var previousSkillSlot = _logic.ActiveSkillSlot;

                var stepInput = new PlayerActionLogic.StepInput
                {
                    AttackPressed = _queuedAttack,
                    DodgePressed = _queuedDodge,
                    Skill0Pressed = _queuedSkill0,
                    Skill1Pressed = _queuedSkill1,
                    JumpPressed = _queuedJump,
                    Grounded = _motor.IsGrounded,
                    MoveX = _motor.MoveInputX,
                    Dt = Time.fixedDeltaTime,
                };

                ClearQueuedPresses();

                _logic.Step(in stepInput);

                // End active skill runner if a skill just finished or transitioned out.
                if (_activeSkillRunnerSlot >= 0 &&
                    (_logic.CurrentAction != PlayerAction.Skill ||
                     _logic.ActiveSkillSlot != _activeSkillRunnerSlot ||
                     _logic.ActionStartedThisStep))
                {
                    EndSkillRunner();
                }

                // Handle dodge exit speed clamp.
                if (_wasInDodge && _logic.CurrentAction != PlayerAction.Dodge)
                {
                    _wasInDodge = false;
                    _motor.ClampHorizontalSpeedToMax();
                }

                // Handle jump cancel of attack recovery.
                if (_logic.JumpCancelTriggeredThisStep)
                {
                    _motor.SetConstraints(MotorConstraints.None);
                    _motor.RequestJump();
                }

                // Handle newly started actions.
                if (_logic.ActionStartedThisStep)
                {
                    _motor.SetFacing(_logic.Facing);
                    ResetSwingHits();

                    if (_logic.CurrentAction == PlayerAction.Dodge)
                    {
                        _wasInDodge = true;
                        if (_fx != null)
                        {
                            var feetPos = transform.position + new Vector3(0f, -0.5f, 0f);
                            _fx.SpawnDashDust(feetPos, _logic.Facing < 0);
                        }

                        if (_config != null)
                        {
                            PlayOptionalSfx(_config.DodgeSfx, transform.position);
                        }
                    }
                    else if (_logic.CurrentAction == PlayerAction.Skill && _logic.ActiveSkillSlot >= 0)
                    {
                        _activeSkillRunnerSlot = _logic.ActiveSkillSlot;
                        _skillHooks?.OnSkillBegin(_activeSkillRunnerSlot);
                    }
                }

                ApplyConstraintsAndExecuteStep(Time.fixedDeltaTime, previousAction, previousSkillSlot);
                UpdateSlashVisual();
            }
        }

        private void StepWhileBlocked()
        {
            ClearQueuedPresses();
            _logic.Step(new PlayerActionLogic.StepInput { Grounded = _motor.IsGrounded, Dt = Time.fixedDeltaTime });
            _motor.SetConstraints(in _blockedConstraints);
            UpdateSlashVisual();
        }

        private void ClearQueuedPresses()
        {
            _queuedAttack = false;
            _queuedDodge = false;
            _queuedSkill0 = false;
            _queuedSkill1 = false;
            _queuedJump = false;
        }

        private void EndSkillRunner()
        {
            if (_activeSkillRunnerSlot < 0)
            {
                return;
            }

            var finishedSlot = _activeSkillRunnerSlot;
            _activeSkillRunnerSlot = -1;
            _skillHooks?.OnSkillEnd(finishedSlot);
        }

        private void ApplyConstraintsAndExecuteStep(float dt, PlayerAction previousAction, int previousSkillSlot)
        {
            switch (_logic.CurrentAction)
            {
                case PlayerAction.None:
                    _motor.SetConstraints(MotorConstraints.None);
                    break;

                case PlayerAction.Attack:
                {
                    var spec = GetCurrentAttackSpec();
                    if (_logic.Phase == ActionPhase.Active)
                    {
                        var forwardVx = _logic.IsHitStopped ? 0f : _logic.Facing * spec.ForwardSpeedDuringActive;
                        var currentVy = _motor.Velocity.y;
                        _motor.SetConstraints(new MotorConstraints(
                            inputScale: 0f,
                            hasOverrideVelocity: true,
                            overrideVelocity: new Vector2(forwardVx, currentVy),
                            ignoreGravity: false,
                            lockFacing: true,
                            blockJump: true));

                        ExecuteAttackHitbox(spec);
                    }
                    else if (_logic.Phase == ActionPhase.Startup)
                    {
                        _motor.SetConstraints(new MotorConstraints(
                            inputScale: 0f,
                            hasOverrideVelocity: false,
                            overrideVelocity: Vector2.zero,
                            ignoreGravity: false,
                            lockFacing: true,
                            blockJump: true));
                    }
                    else
                    {
                        // Recovery: horizontal input halted, facing locked, jump allowed for cancel.
                        _motor.SetConstraints(new MotorConstraints(
                            inputScale: 0f,
                            hasOverrideVelocity: false,
                            overrideVelocity: Vector2.zero,
                            ignoreGravity: false,
                            lockFacing: true,
                            blockJump: false));
                    }

                    break;
                }

                case PlayerAction.AirAttack:
                {
                    // Air control and gravity stay normal; only facing is locked.
                    _motor.SetConstraints(new MotorConstraints(
                        inputScale: 1f,
                        hasOverrideVelocity: false,
                        overrideVelocity: Vector2.zero,
                        ignoreGravity: false,
                        lockFacing: true,
                        blockJump: true));

                    if (_logic.Phase == ActionPhase.Active)
                    {
                        ExecuteAttackHitbox(GetCurrentAttackSpec());
                    }

                    break;
                }

                case PlayerAction.Dodge:
                {
                    var dashSpeed = _config != null ? _config.DodgeSpeed : 14f;
                    _motor.SetConstraints(new MotorConstraints(
                        inputScale: 0f,
                        hasOverrideVelocity: true,
                        overrideVelocity: new Vector2(_logic.Facing * dashSpeed, 0f),
                        ignoreGravity: true,
                        lockFacing: true,
                        blockJump: true));
                    break;
                }

                case PlayerAction.Skill:
                {
                    if (_activeSkillRunnerSlot >= 0 && !_logic.IsHitStopped)
                    {
                        _skillHooks?.OnSkillFixedTick(_activeSkillRunnerSlot, dt, _logic.Phase);
                    }
                    else if (_logic.IsHitStopped)
                    {
                        _motor.SetConstraints(new MotorConstraints(
                            inputScale: 0f,
                            hasOverrideVelocity: true,
                            overrideVelocity: Vector2.zero,
                            ignoreGravity: true,
                            lockFacing: true,
                            blockJump: true));
                    }

                    break;
                }
            }
        }

        private void ExecuteAttackHitbox(in AttackSpec spec)
        {
            var rootPos = (Vector2)transform.position;
            var worldCenter = new Vector2(
                rootPos.x + spec.HitboxOffset.x * _logic.Facing,
                rootPos.y + spec.HitboxOffset.y);

            QueryBoxAndApplyHit(
                worldCenter,
                spec.HitboxSize,
                spec.Damage,
                spec.Knockback,
                spec.HitStopSeconds,
                spec.HitSfx);
        }

        private AttackSpec GetCurrentAttackSpec()
        {
            if (_config == null)
            {
                return new AttackSpec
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
            }

            return _logic.CurrentAction == PlayerAction.AirAttack
                ? _config.AirAttack
                : _config.GetAttackSpec(_logic.AttackStep);
        }

        private void UpdateSlashVisual()
        {
            if (_fx == null)
            {
                return;
            }

            var recoveryDuration = _logic.CurrentAction == PlayerAction.Attack || _logic.CurrentAction == PlayerAction.AirAttack
                ? GetCurrentAttackSpec().RecoverySeconds
                : 0.14f;

            _fx.UpdateSlash(
                _logic.CurrentAction,
                _logic.AttackStep,
                _logic.Phase,
                _logic.TimeInPhase,
                recoveryDuration,
                _logic.Facing);
        }

        private bool HasHitTargetThisSwing(IDamageable target)
        {
            for (var i = 0; i < _hitTargetCount; i++)
            {
                if (ReferenceEquals(_hitTargets[i], target))
                {
                    return true;
                }
            }

            return false;
        }

        private static void PlayOptionalSfx(SoundDefinition sfx, Vector3 position)
        {
            if (sfx == null)
            {
                return;
            }

            if (Services.TryGet<IAudioService>(out var audio))
            {
                audio.PlaySfx(sfx, position);
            }
        }
    }
}
