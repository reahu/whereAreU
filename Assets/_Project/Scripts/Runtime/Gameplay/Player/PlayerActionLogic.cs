using System;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Pure, deterministic, zero-GC arbiter for all player combat actions (3-hit ground combo,
    /// air attack, evasive dash, and up to two skill slots). Holds no <c>UnityEngine.Object</c>
    /// references and steps strictly via fixed <c>dt</c>.
    /// </summary>
    public sealed class PlayerActionLogic
    {
        public const int MaxSkillSlots = 2;
        private const float TimeEpsilon = 1e-6f;
        private const float MoveDirectionThreshold = 0.01f;

        /// <summary>
        /// Three-phase durations in seconds for a single action.
        /// </summary>
        public readonly struct ActionTiming
        {
            public float Startup { get; }
            public float Active { get; }
            public float Recovery { get; }

            public ActionTiming(float startup, float active, float recovery)
            {
                Startup = startup > 0.001f ? startup : 0.001f;
                Active = active > 0.001f ? active : 0.001f;
                Recovery = recovery > 0.001f ? recovery : 0.001f;
            }
        }

        /// <summary>
        /// Plain C# timing and rule descriptor for one equipped skill slot.
        /// </summary>
        public readonly struct SkillSpec
        {
            public bool Configured { get; }
            public ActionTiming Timing { get; }
            public float CooldownSeconds { get; }
            public bool UsableInAir { get; }
            public bool OncePerAirtime { get; }
            public bool InvulnerableDuringActive { get; }

            public SkillSpec(
                ActionTiming timing,
                float cooldownSeconds,
                bool usableInAir,
                bool oncePerAirtime,
                bool invulnerableDuringActive)
            {
                Configured = true;
                Timing = timing;
                CooldownSeconds = cooldownSeconds > 0f ? cooldownSeconds : 0f;
                UsableInAir = usableInAir;
                OncePerAirtime = oncePerAirtime;
                InvulnerableDuringActive = invulnerableDuringActive;
            }
        }

        /// <summary>
        /// Plain C# configuration snapshot driving <see cref="PlayerActionLogic"/>.
        /// </summary>
        public struct Config
        {
            public ActionTiming Attack1;
            public ActionTiming Attack2;
            public ActionTiming Attack3;
            public ActionTiming AirAttack;
            public ActionTiming Dodge;
            public float DodgeCooldown;
            public int DodgeAirUses;
            public float InputBufferSeconds;
            public float ComboResetSeconds;
            public SkillSpec Skill0;
            public SkillSpec Skill1;

            /// <summary>
            /// Returns the baseline short-sword + dash + Lunge Strike / Throwing Knife defaults.
            /// </summary>
            public static Config CreateDefault()
            {
                return new Config
                {
                    Attack1 = new ActionTiming(0.07f, 0.07f, 0.14f),
                    Attack2 = new ActionTiming(0.07f, 0.07f, 0.14f),
                    Attack3 = new ActionTiming(0.10f, 0.10f, 0.20f),
                    AirAttack = new ActionTiming(0.06f, 0.06f, 0.12f),
                    Dodge = new ActionTiming(0.03f, 0.12f, 0.03f),
                    DodgeCooldown = 0.35f,
                    DodgeAirUses = 1,
                    InputBufferSeconds = 0.15f,
                    ComboResetSeconds = 0.30f,
                    Skill0 = new SkillSpec(
                        new ActionTiming(0.08f, 0.20f, 0.12f),
                        cooldownSeconds: 3.0f,
                        usableInAir: true,
                        oncePerAirtime: true,
                        invulnerableDuringActive: true),
                    Skill1 = new SkillSpec(
                        new ActionTiming(0.10f, 0.04f, 0.16f),
                        cooldownSeconds: 1.2f,
                        usableInAir: true,
                        oncePerAirtime: false,
                        invulnerableDuringActive: false),
                };
            }
        }

        /// <summary>
        /// Per-step inputs supplied to <see cref="Step"/>.
        /// </summary>
        public struct StepInput
        {
            public bool AttackPressed;
            public bool DodgePressed;
            public bool Skill0Pressed;
            public bool Skill1Pressed;
            public bool JumpPressed;
            public bool Grounded;
            public float MoveX;
            public float Dt;
        }

        private enum BufferedIntent
        {
            None = 0,
            Attack = 1,
            Dodge = 2,
            Skill0 = 3,
            Skill1 = 4,
        }

        private Config _config;
        private readonly float[] _skillCooldownRemaining = new float[MaxSkillSlots];
        private readonly bool[] _skillAirUsed = new bool[MaxSkillSlots];
        private readonly bool[] _skillLocked = new bool[MaxSkillSlots];

        private BufferedIntent _bufferedIntent;
        private float _bufferAge;
        private int _nextComboStep = 1;
        private float _comboResetTimer;
        private int _airDodgesUsed;
        private float _hitStopRemaining;

        public PlayerAction CurrentAction { get; private set; } = PlayerAction.None;
        public int AttackStep { get; private set; }
        public int ActiveSkillSlot { get; private set; } = -1;
        public ActionPhase Phase { get; private set; } = ActionPhase.Startup;
        public float TimeInPhase { get; private set; }
        public int Facing { get; private set; } = 1;
        public bool IsInvulnerable { get; private set; }
        public float DodgeCooldownRemaining { get; private set; }
        public float HitStopRemaining => _hitStopRemaining;
        public bool IsHitStopped => _hitStopRemaining > 0f;
        public int SwingId { get; private set; }

        public bool ActionStartedThisStep { get; private set; }
        public bool ActionEndedThisStep { get; private set; }
        public bool ActiveStartedThisStep { get; private set; }
        public bool ActiveEndedThisStep { get; private set; }
        public bool JumpCancelTriggeredThisStep { get; private set; }

        /// <summary>
        /// Duration in seconds of the current action's active phase (0 when idle).
        /// </summary>
        public float CurrentPhaseDuration => GetPhaseDuration(CurrentAction, AttackStep, ActiveSkillSlot, Phase);

        public PlayerActionLogic(Config config, int initialFacing = 1)
        {
            _config = config;
            Facing = initialFacing < 0 ? -1 : 1;
        }

        /// <summary>
        /// Configures or updates one skill slot (0 or 1) at initialization time.
        /// </summary>
        public void SetSkillSpec(int slot, SkillSpec spec)
        {
            if (slot == 0)
            {
                _config.Skill0 = spec;
            }
            else if (slot == 1)
            {
                _config.Skill1 = spec;
            }
        }

        /// <summary>
        /// Locks or unlocks a skill slot. A locked slot cannot be triggered.
        /// </summary>
        public void SetSkillLocked(int slot, bool locked)
        {
            if (slot >= 0 && slot < MaxSkillSlots)
            {
                _skillLocked[slot] = locked;
            }
        }

        /// <summary>
        /// True when <paramref name="slot"/> is currently locked.
        /// </summary>
        public bool IsSkillLocked(int slot)
        {
            return slot >= 0 && slot < MaxSkillSlots && _skillLocked[slot];
        }

        /// <summary>
        /// Syncs facing while idle (for example when the motor changes facing outside an action).
        /// </summary>
        public void SyncFacingWhenIdle(int facing)
        {
            if (CurrentAction == PlayerAction.None && facing != 0)
            {
                Facing = facing < 0 ? -1 : 1;
            }
        }

        /// <summary>
        /// Freezes the current action's own timeline for <paramref name="seconds"/> without altering world time.
        /// </summary>
        public void TriggerHitStop(float seconds)
        {
            if (seconds > _hitStopRemaining)
            {
                _hitStopRemaining = seconds;
            }
        }

        /// <summary>
        /// Remaining cooldown in seconds for skill <paramref name="slot"/> (0 when ready).
        /// </summary>
        public float GetSkillCooldownRemaining(int slot)
        {
            if (slot < 0 || slot >= MaxSkillSlots)
            {
                return 0f;
            }

            return _skillCooldownRemaining[slot];
        }

        /// <summary>
        /// Normalized cooldown for skill <paramref name="slot"/> (1 = just cast, 0 = ready).
        /// </summary>
        public float GetSkillCooldown01(int slot)
        {
            if (slot < 0 || slot >= MaxSkillSlots)
            {
                return 0f;
            }

            var spec = GetSkillSpec(slot);
            if (!spec.Configured || spec.CooldownSeconds <= 0f)
            {
                return 0f;
            }

            var ratio = _skillCooldownRemaining[slot] / spec.CooldownSeconds;
            if (ratio <= 0f) return 0f;
            if (ratio >= 1f) return 1f;
            return ratio;
        }

        /// <summary>
        /// Ends the current action at once and forgets any buffered press. Cooldowns keep running.
        /// </summary>
        public void Interrupt()
        {
            _bufferedIntent = BufferedIntent.None;
            _bufferAge = 0f;
            _hitStopRemaining = 0f;

            if (CurrentAction != PlayerAction.None)
            {
                FinishCurrentAction(grounded: false, allowComboWindow: false);
            }
        }

        /// <summary>
        /// Advances the action state machine by one fixed step.
        /// </summary>
        public void Step(in StepInput input)
        {
            ActionStartedThisStep = false;
            ActionEndedThisStep = false;
            ActiveStartedThisStep = false;
            ActiveEndedThisStep = false;
            JumpCancelTriggeredThisStep = false;

            var dt = input.Dt > 0f ? input.Dt : 0f;

            // 1. Tick cooldowns.
            if (DodgeCooldownRemaining > 0f)
            {
                DodgeCooldownRemaining = Math.Max(0f, DodgeCooldownRemaining - dt);
            }

            for (var i = 0; i < MaxSkillSlots; i++)
            {
                if (_skillCooldownRemaining[i] > 0f)
                {
                    _skillCooldownRemaining[i] = Math.Max(0f, _skillCooldownRemaining[i] - dt);
                }
            }

            // 2. Reset airtime counters on landing.
            if (input.Grounded)
            {
                _airDodgesUsed = 0;
                for (var i = 0; i < MaxSkillSlots; i++)
                {
                    _skillAirUsed[i] = false;
                }
            }

            // 3. Apply local hitstop freeze to the action timeline only.
            var actionDt = dt;
            if (_hitStopRemaining > 0f && actionDt > 0f)
            {
                if (_hitStopRemaining >= actionDt)
                {
                    _hitStopRemaining -= actionDt;
                    actionDt = 0f;
                }
                else
                {
                    actionDt -= _hitStopRemaining;
                    _hitStopRemaining = 0f;
                }
            }

            // 4. Age any previously buffered intent and drop expired presses.
            if (_bufferedIntent != BufferedIntent.None)
            {
                _bufferAge += actionDt;
                if (_bufferAge > _config.InputBufferSeconds + TimeEpsilon)
                {
                    _bufferedIntent = BufferedIntent.None;
                    _bufferAge = 0f;
                }
            }

            // 5. Record incoming press (newest wins; buffer age starts at 0).
            var incoming = ReadIncomingIntent(in input);
            if (incoming != BufferedIntent.None)
            {
                _bufferedIntent = incoming;
                _bufferAge = 0f;
            }

            // 6. Landing cancels an air attack immediately.
            if (CurrentAction == PlayerAction.AirAttack && input.Grounded)
            {
                if (Phase == ActionPhase.Active)
                {
                    ActiveEndedThisStep = true;
                }

                FinishCurrentAction(input.Grounded, allowComboWindow: false);
            }

            // 7. Advance current action phases.
            if (CurrentAction != PlayerAction.None && actionDt > 0f)
            {
                TimeInPhase += actionDt;
                AdvancePhases(in input);
            }

            // 8. Tick idle combo reset timer and track facing while idle.
            if (CurrentAction == PlayerAction.None)
            {
                if (_comboResetTimer > 0f && !ActionEndedThisStep)
                {
                    _comboResetTimer = Math.Max(0f, _comboResetTimer - dt);
                    if (_comboResetTimer <= TimeEpsilon)
                    {
                        _comboResetTimer = 0f;
                        _nextComboStep = 1;
                    }
                }

                if (Math.Abs(input.MoveX) > MoveDirectionThreshold)
                {
                    Facing = input.MoveX > 0f ? 1 : -1;
                }
            }

            // 9. Jump cancels grounded attack recovery.
            if (input.JumpPressed &&
                CurrentAction == PlayerAction.Attack &&
                Phase == ActionPhase.Recovery)
            {
                FinishCurrentAction(input.Grounded, allowComboWindow: false);
                JumpCancelTriggeredThisStep = true;
            }

            // 10. Attempt to start buffered intent if currently permitted.
            if (_bufferedIntent != BufferedIntent.None)
            {
                if (TryExecuteIntent(_bufferedIntent, input.Grounded, input.MoveX))
                {
                    _bufferedIntent = BufferedIntent.None;
                    _bufferAge = 0f;
                }
                else if (CurrentAction == PlayerAction.None)
                {
                    // Refused while idle (e.g. cooldown or airtime limit): do not hold in buffer.
                    _bufferedIntent = BufferedIntent.None;
                    _bufferAge = 0f;
                }
            }
        }

        private void AdvancePhases(in StepInput input)
        {
            while (CurrentAction != PlayerAction.None)
            {
                var duration = CurrentPhaseDuration;
                if (TimeInPhase + TimeEpsilon < duration)
                {
                    break;
                }

                var overflow = Math.Max(0f, TimeInPhase - duration);

                if (Phase == ActionPhase.Startup)
                {
                    Phase = ActionPhase.Active;
                    TimeInPhase = overflow;
                    ActiveStartedThisStep = true;
                    UpdateInvulnerability();
                }
                else if (Phase == ActionPhase.Active)
                {
                    ActiveEndedThisStep = true;

                    // Buffered Attack during Attack 1 or 2 skips recovery and chains immediately on this step.
                    if (_bufferedIntent == BufferedIntent.Attack &&
                        CurrentAction == PlayerAction.Attack &&
                        AttackStep < 3 &&
                        input.Grounded)
                    {
                        var nextStep = AttackStep + 1;
                        _bufferedIntent = BufferedIntent.None;
                        _bufferAge = 0f;
                        StartAttack(nextStep, input.MoveX);
                        break;
                    }

                    Phase = ActionPhase.Recovery;
                    TimeInPhase = overflow;
                    UpdateInvulnerability();

                    // Yield to step 10 so buffered recovery cancels (dodge / skill) trigger before recovery advances further.
                    if (_bufferedIntent != BufferedIntent.None && CanCancelAttackRecovery(_bufferedIntent, input.Grounded))
                    {
                        break;
                    }
                }
                else
                {
                    FinishCurrentAction(input.Grounded, allowComboWindow: CurrentAction == PlayerAction.Attack);
                    break;
                }
            }
        }

        private bool TryExecuteIntent(BufferedIntent intent, bool grounded, float moveX)
        {
            if (CurrentAction == PlayerAction.None)
            {
                return TryStartFromIdle(intent, grounded, moveX);
            }

            if ((CurrentAction == PlayerAction.Attack || CurrentAction == PlayerAction.AirAttack) &&
                Phase == ActionPhase.Recovery)
            {
                return TryCancelAttackRecovery(intent, grounded, moveX);
            }

            return false;
        }

        private bool TryStartFromIdle(BufferedIntent intent, bool grounded, float moveX)
        {
            switch (intent)
            {
                case BufferedIntent.Attack:
                    if (grounded)
                    {
                        StartAttack(_nextComboStep, moveX);
                    }
                    else
                    {
                        StartAirAttack(moveX);
                    }

                    return true;

                case BufferedIntent.Dodge:
                    if (!CanStartDodge(grounded))
                    {
                        return false;
                    }

                    StartDodge(grounded, moveX);
                    return true;

                case BufferedIntent.Skill0:
                    return TryStartSkill(0, grounded, moveX);

                case BufferedIntent.Skill1:
                    return TryStartSkill(1, grounded, moveX);

                default:
                    return false;
            }
        }

        private bool CanCancelAttackRecovery(BufferedIntent intent, bool grounded)
        {
            if (CurrentAction != PlayerAction.Attack && CurrentAction != PlayerAction.AirAttack)
            {
                return false;
            }

            return intent switch
            {
                BufferedIntent.Dodge => CanStartDodge(grounded),
                BufferedIntent.Skill0 => CanStartSkill(0, grounded),
                BufferedIntent.Skill1 => CanStartSkill(1, grounded),
                BufferedIntent.Attack => CurrentAction == PlayerAction.Attack && AttackStep < 3 && grounded,
                _ => false,
            };
        }

        private bool TryCancelAttackRecovery(BufferedIntent intent, bool grounded, float moveX)
        {
            switch (intent)
            {
                case BufferedIntent.Attack:
                    if (CurrentAction == PlayerAction.Attack && AttackStep < 3 && grounded)
                    {
                        StartAttack(AttackStep + 1, moveX);
                        return true;
                    }

                    return false;

                case BufferedIntent.Dodge:
                    if (!CanStartDodge(grounded))
                    {
                        return false;
                    }

                    _nextComboStep = 1;
                    _comboResetTimer = 0f;
                    StartDodge(grounded, moveX);
                    return true;

                case BufferedIntent.Skill0:
                    if (!CanStartSkill(0, grounded))
                    {
                        return false;
                    }

                    _nextComboStep = 1;
                    _comboResetTimer = 0f;
                    return TryStartSkill(0, grounded, moveX);

                case BufferedIntent.Skill1:
                    if (!CanStartSkill(1, grounded))
                    {
                        return false;
                    }

                    _nextComboStep = 1;
                    _comboResetTimer = 0f;
                    return TryStartSkill(1, grounded, moveX);

                default:
                    return false;
            }
        }

        private bool CanStartDodge(bool grounded)
        {
            if (DodgeCooldownRemaining > TimeEpsilon)
            {
                return false;
            }

            if (!grounded && _airDodgesUsed >= _config.DodgeAirUses)
            {
                return false;
            }

            return true;
        }

        private bool CanStartSkill(int slot, bool grounded)
        {
            if (slot < 0 || slot >= MaxSkillSlots)
            {
                return false;
            }

            if (_skillLocked[slot])
            {
                return false;
            }

            var spec = GetSkillSpec(slot);
            if (!spec.Configured)
            {
                return false;
            }

            if (_skillCooldownRemaining[slot] > TimeEpsilon)
            {
                return false;
            }

            if (!grounded)
            {
                if (!spec.UsableInAir)
                {
                    return false;
                }

                if (spec.OncePerAirtime && _skillAirUsed[slot])
                {
                    return false;
                }
            }

            return true;
        }

        private void StartAttack(int step, float moveX)
        {
            ApplyFacingFromInput(moveX);
            CurrentAction = PlayerAction.Attack;
            AttackStep = step < 1 ? 1 : (step > 3 ? 3 : step);
            ActiveSkillSlot = -1;
            Phase = ActionPhase.Startup;
            TimeInPhase = 0f;
            _comboResetTimer = 0f;
            SwingId++;
            ActionStartedThisStep = true;
            UpdateInvulnerability();
        }

        private void StartAirAttack(float moveX)
        {
            ApplyFacingFromInput(moveX);
            CurrentAction = PlayerAction.AirAttack;
            AttackStep = 0;
            ActiveSkillSlot = -1;
            Phase = ActionPhase.Startup;
            TimeInPhase = 0f;
            _nextComboStep = 1;
            _comboResetTimer = 0f;
            SwingId++;
            ActionStartedThisStep = true;
            UpdateInvulnerability();
        }

        private void StartDodge(bool grounded, float moveX)
        {
            ApplyFacingFromInput(moveX);
            if (!grounded)
            {
                _airDodgesUsed++;
            }

            CurrentAction = PlayerAction.Dodge;
            AttackStep = 0;
            ActiveSkillSlot = -1;
            Phase = ActionPhase.Startup;
            TimeInPhase = 0f;
            _nextComboStep = 1;
            _comboResetTimer = 0f;
            ActionStartedThisStep = true;
            UpdateInvulnerability();
        }

        private bool TryStartSkill(int slot, bool grounded, float moveX)
        {
            if (!CanStartSkill(slot, grounded))
            {
                return false;
            }

            ApplyFacingFromInput(moveX);
            var spec = GetSkillSpec(slot);
            if (!grounded && spec.OncePerAirtime)
            {
                _skillAirUsed[slot] = true;
            }

            _skillCooldownRemaining[slot] = spec.CooldownSeconds;
            CurrentAction = PlayerAction.Skill;
            AttackStep = 0;
            ActiveSkillSlot = slot;
            Phase = ActionPhase.Startup;
            TimeInPhase = 0f;
            _nextComboStep = 1;
            _comboResetTimer = 0f;
            SwingId++;
            ActionStartedThisStep = true;
            UpdateInvulnerability();
            return true;
        }

        private void FinishCurrentAction(bool grounded, bool allowComboWindow)
        {
            if (CurrentAction == PlayerAction.Dodge)
            {
                DodgeCooldownRemaining = _config.DodgeCooldown;
            }
            else if (CurrentAction == PlayerAction.Attack && allowComboWindow && grounded && AttackStep < 3)
            {
                _nextComboStep = AttackStep + 1;
                _comboResetTimer = _config.ComboResetSeconds;
            }
            else
            {
                _nextComboStep = 1;
                _comboResetTimer = 0f;
            }

            CurrentAction = PlayerAction.None;
            AttackStep = 0;
            ActiveSkillSlot = -1;
            Phase = ActionPhase.Startup;
            TimeInPhase = 0f;
            IsInvulnerable = false;
            ActionEndedThisStep = true;
        }

        private void ApplyFacingFromInput(float moveX)
        {
            if (Math.Abs(moveX) > MoveDirectionThreshold)
            {
                Facing = moveX > 0f ? 1 : -1;
            }
        }

        private void UpdateInvulnerability()
        {
            if (CurrentAction == PlayerAction.Dodge)
            {
                IsInvulnerable = true;
                return;
            }

            if (CurrentAction == PlayerAction.Skill && Phase == ActionPhase.Active)
            {
                IsInvulnerable = GetSkillSpec(ActiveSkillSlot).InvulnerableDuringActive;
                return;
            }

            IsInvulnerable = false;
        }

        private SkillSpec GetSkillSpec(int slot)
        {
            return slot switch
            {
                0 => _config.Skill0,
                1 => _config.Skill1,
                _ => default,
            };
        }

        private float GetPhaseDuration(PlayerAction action, int attackStep, int skillSlot, ActionPhase phase)
        {
            ActionTiming timing;
            switch (action)
            {
                case PlayerAction.Attack:
                    timing = attackStep switch
                    {
                        2 => _config.Attack2,
                        3 => _config.Attack3,
                        _ => _config.Attack1,
                    };
                    break;

                case PlayerAction.AirAttack:
                    timing = _config.AirAttack;
                    break;

                case PlayerAction.Dodge:
                    timing = _config.Dodge;
                    break;

                case PlayerAction.Skill:
                    timing = GetSkillSpec(skillSlot).Timing;
                    break;

                default:
                    return 0f;
            }

            return phase switch
            {
                ActionPhase.Startup => timing.Startup,
                ActionPhase.Active => timing.Active,
                _ => timing.Recovery,
            };
        }

        private static BufferedIntent ReadIncomingIntent(in StepInput input)
        {
            if (input.DodgePressed) return BufferedIntent.Dodge;
            if (input.Skill0Pressed) return BufferedIntent.Skill0;
            if (input.Skill1Pressed) return BufferedIntent.Skill1;
            if (input.AttackPressed) return BufferedIntent.Attack;
            return BufferedIntent.None;
        }
    }
}
