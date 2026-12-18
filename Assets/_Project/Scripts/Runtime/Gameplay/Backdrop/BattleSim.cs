using System;
using UnityEngine;

namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Opposing sides along the Angkor War battle line.
    /// </summary>
    public enum BattleSide
    {
        Siam = 0,
        Khmer = 1,
    }

    /// <summary>
    /// Finite-state machine states for a melee soldier driven by <see cref="BattleSim"/>.
    /// </summary>
    public enum SoldierBehaviorState
    {
        Reserve = 0,
        Advance = 1,
        Duel = 2,
        Attack = 3,
        Stagger = 4,
        Dying = 5,
        Down = 6,
        Fading = 7,
        Respawn = 8,
    }

    /// <summary>
    /// Event kinds stored in <see cref="BattleSim"/>'s fixed diagnostic ring buffer.
    /// </summary>
    public enum BattleEventKind
    {
        Advance = 0,
        DuelStart = 1,
        Attack = 2,
        HitStagger = 3,
        Kill = 4,
        Respawn = 5,
        Reserve = 6,
    }

    /// <summary>
    /// Immutable combat event record for deterministic replay checks and unit tests.
    /// </summary>
    public readonly struct BattleEvent
    {
        public float Time { get; }
        public BattleEventKind Kind { get; }
        public int SoldierIndex { get; }
        public BattleSide Side { get; }
        public int Zone { get; }
        public int Lane { get; }

        public BattleEvent(float time, BattleEventKind kind, int soldierIndex, BattleSide side, int zone, int lane)
        {
            Time = time;
            Kind = kind;
            SoldierIndex = soldierIndex;
            Side = side;
            Zone = zone;
            Lane = lane;
        }
    }

    /// <summary>
    /// Per-soldier simulation state snapshot applied to a <see cref="BattleSoldier"/> renderer.
    /// </summary>
    public struct SoldierState
    {
        public BattleSide Side;
        public int Zone;
        public int Lane;
        public SoldierBehaviorState State;
        public float TimeInState;
        public float X;
        public float Y;
        public float TargetX;
        public float TargetY;
        public float AttackTimer;
        public float Alpha;
        public int OpponentIndex;
        public int SortingOrder;
    }

    /// <summary>
    /// Pure C# deterministic melee battle-line simulation with zero per-step GC allocations.
    /// Drives duelling spearmen, hits, staggers, deaths, fade-outs, and rear reinforcements.
    /// </summary>
    public sealed class BattleSim
    {
        public const int EventRingCapacity = 64;
        private const float MaxSubStepSeconds = 0.1f;
        private const int MaxSubStepsPerCall = 8;

        /// <summary>
        /// Initial side and zone assignment for a single soldier passed into <see cref="BattleSim"/>.
        /// </summary>
        public readonly struct SoldierDescriptor
        {
            public BattleSide Side { get; }
            public int Zone { get; }

            public SoldierDescriptor(BattleSide side, int zone)
            {
                Side = side;
                Zone = zone;
            }
        }

        /// <summary>
        /// Geometry, pacing, and probability parameters for <see cref="BattleSim"/>.
        /// </summary>
        public sealed class Config
        {
            public float[] ZoneCenters = { 0f };
            public float[] LaneXOffsets = { -0.4f, 0f, 0.4f };
            public int[] LaneYOffsetsPixels = { 4, 0, -4 };
            public int[] LaneSortingOrders = { -50, -49, -48 };
            public float BaseY = 0.25f;
            public int PixelsPerUnit = 64;
            public float DuelGap = 0.55f;
            public float ReserveOffsetX = 2.6f;
            public int ReserveLaneIndex = 1;
            public float RearSpawnOffsetX = 6f;
            public float RearSpawnJitter = 0.5f;
            public int FallenSortingOrder = -53;
            public float WalkSpeed = 0.9f;
            public float AttackFps = 10f;
            public int AttackFrameCount = 4;
            public int AttackHitFrame = 2;
            public float DieFps = 8f;
            public int DieFrameCount = 4;
            public float StaggerHalfDuration = 0.12f;
            public int StaggerRecoilPixels = 2;
            public float DownSeconds = 2f;
            public float FadeSeconds = 1f;
            public float RespawnFadeSeconds = 0.6f;
            public float AttackTimerMin = 0.6f;
            public float AttackTimerMax = 1.6f;
            public float PostKillAttackTimerMin = 0.8f;
            public float PostKillAttackTimerMax = 1.4f;
            public float PostStaggerMinAttackTimer = 0.4f;
            public float KillChance = 0.22f;
            public float SiamKillBias = 1f;
            public float KhmerKillBias = 1f;
            public int Seed = 1431;

            public static Config CreateDefault(int seed = 1431)
            {
                return new Config { Seed = seed };
            }
        }

        private readonly float[] _zoneCenters;
        private readonly float[] _laneXOffsets;
        private readonly float[] _laneYOffsetsUnits;
        private readonly int[] _laneSortingOrders;
        private readonly float _baseY;
        private readonly float _duelGapHalf;
        private readonly float _reserveOffsetX;
        private readonly int _reserveLaneIndex;
        private readonly float _rearSpawnOffsetX;
        private readonly float _rearSpawnJitter;
        private readonly int _fallenSortingOrder;
        private readonly float _walkSpeed;
        private readonly float _attackFps;
        private readonly int _attackFrameCount;
        private readonly int _attackHitFrame;
        private readonly float _attackDuration;
        private readonly float _dieDuration;
        private readonly float _staggerHalfDuration;
        private readonly float _staggerTotalDuration;
        private readonly float _staggerRecoilUnits;
        private readonly float _downSeconds;
        private readonly float _fadeSeconds;
        private readonly float _respawnFadeSeconds;
        private readonly float _attackTimerMin;
        private readonly float _attackTimerMax;
        private readonly float _postKillAttackTimerMin;
        private readonly float _postKillAttackTimerMax;
        private readonly float _postStaggerMinAttackTimer;
        private readonly float _killChance;
        private readonly float _siamKillBias;
        private readonly float _khmerKillBias;

        private readonly SoldierState[] _soldiers;
        private readonly bool[] _hitResolved;
        private readonly bool[] _advancingToReserve;
        private readonly float[] _staggerBaseX;
        private readonly int[] _laneOccupants; // indexed by ((zone * 2 + side) * laneCount + lane) -> soldier index or -1
        private readonly int[] _outOfFightCounts; // indexed by (zone * 2 + side)
        private readonly int[] _killsBySide; // indexed by (int)BattleSide
        private readonly BattleEvent[] _eventRing;

        private BattleRandom _random;
        private float _elapsedTime;
        private int _eventWriteIndex;
        private int _eventCount;
        private int _totalEventsRecorded;

        public int Count => _soldiers.Length;
        public float ElapsedTime => _elapsedTime;
        public int EventCount => _eventCount;
        public int TotalEventsRecorded => _totalEventsRecorded;
        public int ZoneCount => _zoneCenters.Length;
        public int LaneCount => _laneXOffsets.Length;

        public BattleSim(Config config, SoldierDescriptor[] descriptors)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (descriptors == null)
            {
                throw new ArgumentNullException(nameof(descriptors));
            }

            var zoneCount = config.ZoneCenters != null && config.ZoneCenters.Length > 0 ? config.ZoneCenters.Length : 1;
            var laneCount = config.LaneXOffsets != null && config.LaneXOffsets.Length > 0 ? config.LaneXOffsets.Length : 1;
            var ppu = Math.Max(1, config.PixelsPerUnit);

            _zoneCenters = new float[zoneCount];
            for (var z = 0; z < zoneCount; z++)
            {
                _zoneCenters[z] = config.ZoneCenters != null && z < config.ZoneCenters.Length ? config.ZoneCenters[z] : 0f;
            }

            _laneXOffsets = new float[laneCount];
            _laneYOffsetsUnits = new float[laneCount];
            _laneSortingOrders = new int[laneCount];
            for (var l = 0; l < laneCount; l++)
            {
                _laneXOffsets[l] = config.LaneXOffsets != null && l < config.LaneXOffsets.Length ? config.LaneXOffsets[l] : 0f;
                var yPx = config.LaneYOffsetsPixels != null && l < config.LaneYOffsetsPixels.Length ? config.LaneYOffsetsPixels[l] : 0;
                _laneYOffsetsUnits[l] = yPx / (float)ppu;
                _laneSortingOrders[l] = config.LaneSortingOrders != null && l < config.LaneSortingOrders.Length ? config.LaneSortingOrders[l] : -50 + l;
            }

            _baseY = config.BaseY;
            _duelGapHalf = Math.Max(0.05f, config.DuelGap * 0.5f);
            _reserveOffsetX = Math.Max(0.1f, config.ReserveOffsetX);
            _reserveLaneIndex = Math.Clamp(config.ReserveLaneIndex, 0, laneCount - 1);
            _rearSpawnOffsetX = Math.Max(_reserveOffsetX, config.RearSpawnOffsetX);
            _rearSpawnJitter = Math.Max(0f, config.RearSpawnJitter);
            _fallenSortingOrder = config.FallenSortingOrder;
            _walkSpeed = Math.Max(0.01f, config.WalkSpeed);

            _attackFps = Math.Max(1f, config.AttackFps);
            _attackFrameCount = Math.Max(1, config.AttackFrameCount);
            _attackHitFrame = Math.Clamp(config.AttackHitFrame, 0, _attackFrameCount - 1);
            _attackDuration = _attackFrameCount / _attackFps;

            var dieFps = Math.Max(1f, config.DieFps);
            var dieFrameCount = Math.Max(1, config.DieFrameCount);
            _dieDuration = dieFrameCount / dieFps;

            _staggerHalfDuration = Math.Max(0.01f, config.StaggerHalfDuration);
            _staggerTotalDuration = _staggerHalfDuration * 2f;
            _staggerRecoilUnits = Math.Max(0, config.StaggerRecoilPixels) / (float)ppu;

            _downSeconds = Math.Max(0f, config.DownSeconds);
            _fadeSeconds = Math.Max(0.01f, config.FadeSeconds);
            _respawnFadeSeconds = Math.Max(0.01f, config.RespawnFadeSeconds);
            _attackTimerMin = Math.Max(0.05f, config.AttackTimerMin);
            _attackTimerMax = Math.Max(_attackTimerMin, config.AttackTimerMax);
            _postKillAttackTimerMin = Math.Max(0.05f, config.PostKillAttackTimerMin);
            _postKillAttackTimerMax = Math.Max(_postKillAttackTimerMin, config.PostKillAttackTimerMax);
            _postStaggerMinAttackTimer = Math.Max(0.05f, config.PostStaggerMinAttackTimer);
            _killChance = Mathf.Clamp01(config.KillChance);
            _siamKillBias = Math.Max(0f, config.SiamKillBias);
            _khmerKillBias = Math.Max(0f, config.KhmerKillBias);

            _random = new BattleRandom(config.Seed);
            _soldiers = new SoldierState[descriptors.Length];
            _hitResolved = new bool[descriptors.Length];
            _advancingToReserve = new bool[descriptors.Length];
            _staggerBaseX = new float[descriptors.Length];
            _laneOccupants = new int[zoneCount * 2 * laneCount];
            _outOfFightCounts = new int[zoneCount * 2];
            _killsBySide = new int[2];
            _eventRing = new BattleEvent[EventRingCapacity];

            for (var i = 0; i < _laneOccupants.Length; i++)
            {
                _laneOccupants[i] = -1;
            }

            InitializeSoldiers(descriptors);
        }

        public ref readonly SoldierState Get(int index)
        {
            return ref _soldiers[index];
        }

        public int KillsOf(BattleSide side)
        {
            return _killsBySide[(int)side];
        }

        /// <summary>
        /// Returns an event from the ring buffer ordered from oldest (<c>0</c>) to newest (<c>EventCount - 1</c>).
        /// </summary>
        public ref readonly BattleEvent GetEvent(int chronologicalIndex)
        {
            if (chronologicalIndex < 0 || chronologicalIndex >= _eventCount)
            {
                throw new ArgumentOutOfRangeException(nameof(chronologicalIndex));
            }

            var start = _eventCount == EventRingCapacity ? _eventWriteIndex : 0;
            var slot = (start + chronologicalIndex) % EventRingCapacity;
            return ref _eventRing[slot];
        }

        /// <summary>
        /// Advances the simulation by <paramref name="dt"/> seconds using capped sub-steps
        /// so frame hitches never skip hit frames or overshoot stand points.
        /// </summary>
        public void Step(float dt)
        {
            if (dt <= 0f || _soldiers.Length == 0)
            {
                return;
            }

            var stepCount = (int)Math.Ceiling(dt / MaxSubStepSeconds);
            if (stepCount < 1)
            {
                stepCount = 1;
            }

            float subDt;
            if (stepCount > MaxSubStepsPerCall)
            {
                stepCount = MaxSubStepsPerCall;
                subDt = MaxSubStepSeconds;
            }
            else
            {
                subDt = dt / stepCount;
            }

            for (var s = 0; s < stepCount; s++)
            {
                StepSubStep(subDt);
            }
        }

        public float GetLaneCenterX(int zone, int lane)
        {
            return _zoneCenters[zone] + _laneXOffsets[lane];
        }

        public float GetStandPointX(int zone, int lane, BattleSide side)
        {
            var center = GetLaneCenterX(zone, lane);
            return side == BattleSide.Siam ? center - _duelGapHalf : center + _duelGapHalf;
        }

        public float GetLaneY(int lane)
        {
            return _baseY + _laneYOffsetsUnits[lane];
        }

        public float GetReserveX(int zone, BattleSide side)
        {
            var center = _zoneCenters[zone];
            return side == BattleSide.Siam ? center - _reserveOffsetX : center + _reserveOffsetX;
        }

        public float GetRearSpawnExtremeX(int zone, BattleSide side)
        {
            var center = _zoneCenters[zone];
            var extent = _rearSpawnOffsetX + _rearSpawnJitter;
            return side == BattleSide.Siam ? center - extent : center + extent;
        }

        private void InitializeSoldiers(SoldierDescriptor[] descriptors)
        {
            var laneCount = _laneXOffsets.Length;
            var reserveY = GetLaneY(_reserveLaneIndex);
            var reserveOrder = _laneSortingOrders[_reserveLaneIndex];

            for (var i = 0; i < descriptors.Length; i++)
            {
                var side = descriptors[i].Side;
                var zone = Math.Clamp(descriptors[i].Zone, 0, _zoneCenters.Length - 1);
                var assignedLane = FindFreeLane(zone, side);

                if (assignedLane >= 0)
                {
                    SetLaneOccupant(zone, side, assignedLane, i);
                    var standX = GetStandPointX(zone, assignedLane, side);
                    var standY = GetLaneY(assignedLane);

                    _soldiers[i] = new SoldierState
                    {
                        Side = side,
                        Zone = zone,
                        Lane = assignedLane,
                        State = SoldierBehaviorState.Duel,
                        TimeInState = 0f,
                        X = standX,
                        Y = standY,
                        TargetX = standX,
                        TargetY = standY,
                        AttackTimer = _random.Range(_attackTimerMin, _attackTimerMax),
                        Alpha = 1f,
                        OpponentIndex = -1,
                        SortingOrder = _laneSortingOrders[assignedLane],
                    };
                }
                else
                {
                    var reserveX = GetReserveX(zone, side);
                    _soldiers[i] = new SoldierState
                    {
                        Side = side,
                        Zone = zone,
                        Lane = -1,
                        State = SoldierBehaviorState.Reserve,
                        TimeInState = 0f,
                        X = reserveX,
                        Y = reserveY,
                        TargetX = reserveX,
                        TargetY = reserveY,
                        AttackTimer = 0f,
                        Alpha = 1f,
                        OpponentIndex = -1,
                        SortingOrder = reserveOrder,
                    };
                }
            }

            // Pair initial lane opponents.
            for (var z = 0; z < _zoneCenters.Length; z++)
            {
                for (var l = 0; l < laneCount; l++)
                {
                    var siamIndex = GetLaneOccupant(z, BattleSide.Siam, l);
                    var khmerIndex = GetLaneOccupant(z, BattleSide.Khmer, l);
                    if (siamIndex >= 0 && khmerIndex >= 0)
                    {
                        _soldiers[siamIndex].OpponentIndex = khmerIndex;
                        _soldiers[khmerIndex].OpponentIndex = siamIndex;
                    }
                }
            }
        }

        private void StepSubStep(float dt)
        {
            _elapsedTime += dt;

            for (var i = 0; i < _soldiers.Length; i++)
            {
                ref var s = ref _soldiers[i];
                s.TimeInState += dt;

                switch (s.State)
                {
                    case SoldierBehaviorState.Reserve:
                        StepReserve(i, ref s);
                        break;
                    case SoldierBehaviorState.Advance:
                        StepAdvance(i, ref s, dt);
                        break;
                    case SoldierBehaviorState.Duel:
                        StepDuel(i, ref s, dt);
                        break;
                    case SoldierBehaviorState.Attack:
                        StepAttack(i, ref s);
                        break;
                    case SoldierBehaviorState.Stagger:
                        StepStagger(ref s);
                        break;
                    case SoldierBehaviorState.Dying:
                        StepDying(ref s);
                        break;
                    case SoldierBehaviorState.Down:
                        StepDown(ref s);
                        break;
                    case SoldierBehaviorState.Fading:
                        StepFading(i, ref s);
                        break;
                    case SoldierBehaviorState.Respawn:
                        StepRespawn(i, ref s, dt);
                        break;
                }
            }
        }

        private void StepReserve(int index, ref SoldierState s)
        {
            var freeLane = FindFreeLane(s.Zone, s.Side);
            if (freeLane < 0)
            {
                return;
            }

            SetLaneOccupant(s.Zone, s.Side, freeLane, index);
            s.Lane = freeLane;
            s.TargetX = GetStandPointX(s.Zone, freeLane, s.Side);
            s.TargetY = GetLaneY(freeLane);
            s.SortingOrder = _laneSortingOrders[freeLane];
            s.State = SoldierBehaviorState.Advance;
            s.TimeInState = 0f;
            _advancingToReserve[index] = false;
            RecordEvent(BattleEventKind.Advance, index, s.Side, s.Zone, freeLane);
        }

        private void StepAdvance(int index, ref SoldierState s, float dt)
        {
            var arrived = MoveToward(ref s.X, ref s.Y, s.TargetX, s.TargetY, _walkSpeed * dt);
            if (!arrived)
            {
                return;
            }

            if (_advancingToReserve[index])
            {
                _advancingToReserve[index] = false;
                s.State = SoldierBehaviorState.Reserve;
                s.TimeInState = 0f;
                s.SortingOrder = _laneSortingOrders[_reserveLaneIndex];
                RecordEvent(BattleEventKind.Reserve, index, s.Side, s.Zone, -1);
                return;
            }

            s.State = SoldierBehaviorState.Duel;
            s.TimeInState = 0f;
            s.AttackTimer = _random.Range(_attackTimerMin, _attackTimerMax);
            TryPairWithLaneOpponent(index, ref s);
            RecordEvent(BattleEventKind.DuelStart, index, s.Side, s.Zone, s.Lane);
        }

        private void StepDuel(int index, ref SoldierState s, float dt)
        {
            if (s.OpponentIndex < 0)
            {
                TryPairWithLaneOpponent(index, ref s);
            }

            s.AttackTimer -= dt;
            if (s.AttackTimer > 0f)
            {
                return;
            }

            if (s.OpponentIndex < 0 || !IsCombatActive(_soldiers[s.OpponentIndex].State))
            {
                s.AttackTimer = 0f;
                return;
            }

            s.State = SoldierBehaviorState.Attack;
            s.TimeInState = 0f;
            _hitResolved[index] = false;
            RecordEvent(BattleEventKind.Attack, index, s.Side, s.Zone, s.Lane);
        }

        private void StepAttack(int index, ref SoldierState s)
        {
            var frame = ParallaxMath.OneShotFrame(s.TimeInState, _attackFps, _attackFrameCount);
            if (!_hitResolved[index] && frame >= _attackHitFrame)
            {
                _hitResolved[index] = true;
                ResolveHit(index, ref s);
                if (s.State != SoldierBehaviorState.Attack)
                {
                    return;
                }
            }

            if (s.TimeInState >= _attackDuration)
            {
                s.State = SoldierBehaviorState.Duel;
                s.TimeInState = 0f;
                s.AttackTimer = _random.Range(_attackTimerMin, _attackTimerMax);
            }
        }

        private void ResolveHit(int attackerIndex, ref SoldierState attacker)
        {
            var oppIndex = attacker.OpponentIndex;
            if (oppIndex < 0 || oppIndex >= _soldiers.Length)
            {
                return;
            }

            ref var opponent = ref _soldiers[oppIndex];
            if (!IsCombatActive(opponent.State))
            {
                return;
            }

            var bias = attacker.Side == BattleSide.Siam ? _siamKillBias : _khmerKillBias;
            var effectiveKillChance = Mathf.Clamp01(_killChance * bias);
            var oppZoneSideKey = ZoneSideKey(opponent.Zone, opponent.Side);
            var oppAlreadyOut = _outOfFightCounts[oppZoneSideKey] > 0;

            if (!oppAlreadyOut && _random.NextFloat() < effectiveKillChance)
            {
                KillSoldier(attackerIndex, ref attacker, oppIndex, ref opponent);
            }
            else
            {
                StaggerSoldier(oppIndex, ref opponent);
            }
        }

        private void KillSoldier(
            int attackerIndex,
            ref SoldierState attacker,
            int victimIndex,
            ref SoldierState victim)
        {
            var lane = victim.Lane;
            if (lane >= 0 && GetLaneOccupant(victim.Zone, victim.Side, lane) == victimIndex)
            {
                SetLaneOccupant(victim.Zone, victim.Side, lane, -1);
            }

            victim.Lane = -1;
            victim.OpponentIndex = -1;
            victim.State = SoldierBehaviorState.Dying;
            victim.TimeInState = 0f;
            victim.SortingOrder = _fallenSortingOrder;
            victim.Alpha = 1f;
            // Snap victim back to stand X if killed mid-stagger so the body never drifts.
            victim.X = victim.TargetX;
            _outOfFightCounts[ZoneSideKey(victim.Zone, victim.Side)]++;

            _killsBySide[(int)attacker.Side]++;

            attacker.OpponentIndex = -1;
            attacker.State = SoldierBehaviorState.Duel;
            attacker.TimeInState = 0f;
            attacker.AttackTimer = _random.Range(_postKillAttackTimerMin, _postKillAttackTimerMax);

            RecordEvent(BattleEventKind.Kill, victimIndex, victim.Side, victim.Zone, lane);
        }

        private void StaggerSoldier(int victimIndex, ref SoldierState victim)
        {
            if (victim.State == SoldierBehaviorState.Stagger)
            {
                victim.TimeInState = 0f;
            }
            else
            {
                _staggerBaseX[victimIndex] = victim.TargetX;
                victim.State = SoldierBehaviorState.Stagger;
                victim.TimeInState = 0f;
            }

            if (victim.AttackTimer < _postStaggerMinAttackTimer)
            {
                victim.AttackTimer = _postStaggerMinAttackTimer;
            }

            RecordEvent(BattleEventKind.HitStagger, victimIndex, victim.Side, victim.Zone, victim.Lane);
        }

        private void StepStagger(ref SoldierState s)
        {
            var recoilDir = s.Side == BattleSide.Siam ? -1f : 1f;
            var t = s.TimeInState;

            if (t < _staggerHalfDuration)
            {
                var p = t / _staggerHalfDuration;
                s.X = s.TargetX + recoilDir * (_staggerRecoilUnits * p);
                return;
            }

            if (t < _staggerTotalDuration)
            {
                var p = (t - _staggerHalfDuration) / _staggerHalfDuration;
                s.X = s.TargetX + recoilDir * (_staggerRecoilUnits * (1f - p));
                return;
            }

            s.X = s.TargetX;
            s.State = SoldierBehaviorState.Duel;
            s.TimeInState = 0f;
            var nextTimer = _random.Range(_attackTimerMin, _attackTimerMax);
            s.AttackTimer = nextTimer < _postStaggerMinAttackTimer ? _postStaggerMinAttackTimer : nextTimer;
        }

        private void StepDying(ref SoldierState s)
        {
            if (s.TimeInState + 1e-5f >= _dieDuration)
            {
                s.State = SoldierBehaviorState.Down;
                s.TimeInState = 0f;
            }
        }

        private void StepDown(ref SoldierState s)
        {
            if (s.TimeInState + 1e-5f >= _downSeconds)
            {
                s.State = SoldierBehaviorState.Fading;
                s.TimeInState = 0f;
            }
        }

        private void StepFading(int index, ref SoldierState s)
        {
            var progress = Mathf.Clamp01(s.TimeInState / _fadeSeconds);
            s.Alpha = 1f - progress;

            if (s.TimeInState + 1e-5f < _fadeSeconds)
            {
                return;
            }

            // Transition to Respawn at the rear spawn point with deterministic jitter.
            var jitter = _rearSpawnJitter > 0f ? _random.Range(-_rearSpawnJitter, _rearSpawnJitter) : 0f;
            var center = _zoneCenters[s.Zone];
            var spawnX = s.Side == BattleSide.Siam
                ? center - _rearSpawnOffsetX + jitter
                : center + _rearSpawnOffsetX + jitter;
            var reserveX = GetReserveX(s.Zone, s.Side);
            var reserveY = GetLaneY(_reserveLaneIndex);

            s.X = spawnX;
            s.Y = reserveY;
            s.TargetX = reserveX;
            s.TargetY = reserveY;
            s.Alpha = 0f;
            s.SortingOrder = _laneSortingOrders[_reserveLaneIndex];
            s.State = SoldierBehaviorState.Respawn;
            s.TimeInState = 0f;
            _advancingToReserve[index] = true;
            RecordEvent(BattleEventKind.Respawn, index, s.Side, s.Zone, -1);
        }

        private void StepRespawn(int index, ref SoldierState s, float dt)
        {
            MoveToward(ref s.X, ref s.Y, s.TargetX, s.TargetY, _walkSpeed * dt);
            s.Alpha = Mathf.Clamp01(s.TimeInState / _respawnFadeSeconds);

            if (s.TimeInState + 1e-5f < _respawnFadeSeconds)
            {
                return;
            }

            s.Alpha = 1f;
            var zoneSideKey = ZoneSideKey(s.Zone, s.Side);
            if (_outOfFightCounts[zoneSideKey] > 0)
            {
                _outOfFightCounts[zoneSideKey]--;
            }

            var freeLane = FindFreeLane(s.Zone, s.Side);
            if (freeLane >= 0)
            {
                SetLaneOccupant(s.Zone, s.Side, freeLane, index);
                s.Lane = freeLane;
                s.TargetX = GetStandPointX(s.Zone, freeLane, s.Side);
                s.TargetY = GetLaneY(freeLane);
                s.SortingOrder = _laneSortingOrders[freeLane];
                s.State = SoldierBehaviorState.Advance;
                s.TimeInState = 0f;
                _advancingToReserve[index] = false;
                RecordEvent(BattleEventKind.Advance, index, s.Side, s.Zone, freeLane);
                return;
            }

            s.State = SoldierBehaviorState.Advance;
            s.TimeInState = 0f;
            _advancingToReserve[index] = true;
        }

        private void TryPairWithLaneOpponent(int index, ref SoldierState s)
        {
            if (s.Lane < 0)
            {
                return;
            }

            var enemySide = s.Side == BattleSide.Siam ? BattleSide.Khmer : BattleSide.Siam;
            var enemyIndex = GetLaneOccupant(s.Zone, enemySide, s.Lane);
            if (enemyIndex < 0)
            {
                return;
            }

            ref var enemy = ref _soldiers[enemyIndex];
            if (!IsCombatActive(enemy.State))
            {
                return;
            }

            s.OpponentIndex = enemyIndex;
            enemy.OpponentIndex = index;
        }

        private static bool IsCombatActive(SoldierBehaviorState state)
        {
            return state == SoldierBehaviorState.Duel ||
                   state == SoldierBehaviorState.Attack ||
                   state == SoldierBehaviorState.Stagger;
        }

        private static bool MoveToward(ref float x, ref float y, float targetX, float targetY, float maxDistance)
        {
            var dx = targetX - x;
            var dy = targetY - y;
            var distSq = dx * dx + dy * dy;
            if (distSq <= maxDistance * maxDistance || distSq <= 1e-10f)
            {
                x = targetX;
                y = targetY;
                return true;
            }

            var invDist = maxDistance / Mathf.Sqrt(distSq);
            x += dx * invDist;
            y += dy * invDist;
            return false;
        }

        private int FindFreeLane(int zone, BattleSide side)
        {
            var laneCount = _laneXOffsets.Length;
            var baseOffset = ZoneSideKey(zone, side) * laneCount;
            for (var l = 0; l < laneCount; l++)
            {
                if (_laneOccupants[baseOffset + l] < 0)
                {
                    return l;
                }
            }

            return -1;
        }

        private int GetLaneOccupant(int zone, BattleSide side, int lane)
        {
            return _laneOccupants[ZoneSideKey(zone, side) * _laneXOffsets.Length + lane];
        }

        private void SetLaneOccupant(int zone, BattleSide side, int lane, int soldierIndex)
        {
            _laneOccupants[ZoneSideKey(zone, side) * _laneXOffsets.Length + lane] = soldierIndex;
        }

        private static int ZoneSideKey(int zone, BattleSide side)
        {
            return zone * 2 + (int)side;
        }

        private void RecordEvent(BattleEventKind kind, int soldierIndex, BattleSide side, int zone, int lane)
        {
            _eventRing[_eventWriteIndex] = new BattleEvent(_elapsedTime, kind, soldierIndex, side, zone, lane);
            _eventWriteIndex = (_eventWriteIndex + 1) % EventRingCapacity;
            if (_eventCount < EventRingCapacity)
            {
                _eventCount++;
            }

            _totalEventsRecorded++;
        }
    }
}
