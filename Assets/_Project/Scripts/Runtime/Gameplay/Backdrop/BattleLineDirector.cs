using Unity.Profiling;
using UnityEngine;

namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Owns the deterministic <see cref="BattleSim"/> instance for <c>BattleLine</c> and pushes
    /// per-frame state into each child <see cref="BattleSoldier"/> with zero GC allocations.
    /// </summary>
    public sealed class BattleLineDirector : MonoBehaviour
    {
        private static readonly ProfilerMarker s_battleMarker = new("Backdrop.Battle");

        [Header("Zones and Lanes")]
        [Tooltip("Local X centres of melee zones along BattleLine.")]
        [SerializeField] private float[] _zoneCenters = { 0f };

        [Tooltip("Horizontal lane offsets from each zone centre.")]
        [SerializeField] private float[] _laneXOffsets = { -0.4f, 0f, 0.4f };

        [Tooltip("Vertical lane offsets in pixels from Base Y.")]
        [SerializeField] private int[] _laneYOffsetsPixels = { 4, 0, -4 };

        [Tooltip("Sorting orders for each depth lane (back to front).")]
        [SerializeField] private int[] _laneSortingOrders = { -50, -49, -48 };

        [Tooltip("Base local Y of BattleLine soldiers.")]
        [SerializeField] private float _baseY = 0.25f;

        [Tooltip("Pixels per unit used for pixel snapping and recoil conversion.")]
        [Min(1)]
        [SerializeField] private int _pixelsPerUnit = 64;

        [Tooltip("Horizontal spacing between opposing duellists in a lane (world units).")]
        [Min(0.1f)]
        [SerializeField] private float _duelGap = 0.55f;

        [Tooltip("Distance from zone centre to each side's reserve waiting point.")]
        [Min(0.5f)]
        [SerializeField] private float _reserveOffsetX = 2.6f;

        [Tooltip("Lane index used for reserve and respawning soldiers.")]
        [Min(0)]
        [SerializeField] private int _reserveLaneIndex = 1;

        [Tooltip("Distance from zone centre to each side's rear reinforcement spawn point.")]
        [Min(1f)]
        [SerializeField] private float _rearSpawnOffsetX = 6f;

        [Tooltip("Deterministic +/- horizontal spawn jitter around the rear spawn point.")]
        [Min(0f)]
        [SerializeField] private float _rearSpawnJitter = 0.5f;

        [Tooltip("Sorting order assigned to fallen soldiers (behind all living units and elephants).")]
        [SerializeField] private int _fallenSortingOrder = -53;

        [Header("Movement and Timing")]
        [Tooltip("Soldier advance/reinforcement speed in world units per second (kept under 1 u/s).")]
        [Min(0.05f)]
        [SerializeField] private float _walkSpeed = 0.9f;

        [Tooltip("Seconds a fallen soldier lies on the ground before fading out (K1).")]
        [Min(0f)]
        [SerializeField] private float _downSeconds = 2f;

        [Tooltip("Seconds over which a fallen soldier fades to alpha 0 before respawning (K1).")]
        [Min(0.05f)]
        [SerializeField] private float _fadeSeconds = 1f;

        [Tooltip("Seconds over which a reinforcement fades in from alpha 0 to 1 while walking.")]
        [Min(0.05f)]
        [SerializeField] private float _respawnFadeSeconds = 0.6f;

        [Tooltip("Minimum delay between attacks while duelling.")]
        [Min(0.1f)]
        [SerializeField] private float _attackTimerMin = 0.6f;

        [Tooltip("Maximum delay between attacks while duelling.")]
        [Min(0.1f)]
        [SerializeField] private float _attackTimerMax = 1.6f;

        [Header("Combat Odds")]
        [Tooltip("Base kill probability per melee hit before side bias.")]
        [Range(0f, 1f)]
        [SerializeField] private float _killChance = 0.22f;

        [Tooltip("Kill chance multiplier for Siamese attackers (K3).")]
        [Min(0f)]
        [SerializeField] private float _siamKillBias = 1f;

        [Tooltip("Kill chance multiplier for Khmer attackers (K3).")]
        [Min(0f)]
        [SerializeField] private float _khmerKillBias = 1f;

        [Tooltip("Deterministic PRNG seed for the battle simulation (default 1431).")]
        [SerializeField] private int _seed = 1431;

        private BattleSoldier[] _soldiers;
        private BattleSim _sim;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Update()
        {
            using (s_battleMarker.Auto())
            {
                var dt = Time.deltaTime;
                if (dt <= 0f)
                {
                    return;
                }

                EnsureInitialized();
                if (_sim == null)
                {
                    return;
                }

                _sim.Step(dt);
                ApplyAll();
            }
        }

        private void OnValidate()
        {
            if (_pixelsPerUnit < 1) _pixelsPerUnit = 1;
            if (_duelGap < 0.1f) _duelGap = 0.1f;
            if (_reserveOffsetX < 0.5f) _reserveOffsetX = 0.5f;
            if (_rearSpawnOffsetX < _reserveOffsetX) _rearSpawnOffsetX = _reserveOffsetX;
            if (_rearSpawnJitter < 0f) _rearSpawnJitter = 0f;
            if (_walkSpeed < 0.05f) _walkSpeed = 0.05f;
            if (_downSeconds < 0f) _downSeconds = 0f;
            if (_fadeSeconds < 0.05f) _fadeSeconds = 0.05f;
            if (_respawnFadeSeconds < 0.05f) _respawnFadeSeconds = 0.05f;
            if (_attackTimerMin < 0.1f) _attackTimerMin = 0.1f;
            if (_attackTimerMax < _attackTimerMin) _attackTimerMax = _attackTimerMin;
            if (_siamKillBias < 0f) _siamKillBias = 0f;
            if (_khmerKillBias < 0f) _khmerKillBias = 0f;
        }

        /// <summary>
        /// Steps the battle deterministically for <paramref name="seconds"/> and applies the resulting
        /// pose to every soldier. Used by preview capture and automated tests.
        /// </summary>
        public void Simulate(float seconds, float step = 1f / 30f)
        {
            EnsureInitialized();
            if (_sim == null)
            {
                return;
            }

            if (seconds > 0f)
            {
                var stepSize = step > 0f ? step : 1f / 30f;
                var remaining = seconds;
                while (remaining > 1e-6f)
                {
                    var dt = remaining < stepSize ? remaining : stepSize;
                    _sim.Step(dt);
                    remaining -= dt;
                }
            }

            ApplyAll();
        }

        /// <summary>
        /// Returns total kills scored by <paramref name="side"/> since simulation start.
        /// </summary>
        public int KillsOf(BattleSide side)
        {
            return _sim != null ? _sim.KillsOf(side) : 0;
        }

        private void EnsureInitialized()
        {
            if (_sim != null)
            {
                return;
            }

            var found = GetComponentsInChildren<BattleSoldier>(includeInactive: false);
            if (found == null || found.Length == 0)
            {
                _soldiers = System.Array.Empty<BattleSoldier>();
                return;
            }

            // Order deterministically by sibling index using an in-place insertion sort (zero extra alloc).
            for (var i = 1; i < found.Length; i++)
            {
                var current = found[i];
                var currentOrder = current.transform.GetSiblingIndex();
                var j = i - 1;
                while (j >= 0 && found[j].transform.GetSiblingIndex() > currentOrder)
                {
                    found[j + 1] = found[j];
                    j--;
                }

                found[j + 1] = current;
            }

            _soldiers = found;

            var descriptors = new BattleSim.SoldierDescriptor[_soldiers.Length];
            var attackFps = 10f;
            var attackFrameCount = 4;
            var dieFps = 8f;
            var dieFrameCount = 4;

            for (var i = 0; i < _soldiers.Length; i++)
            {
                var soldier = _soldiers[i];
                descriptors[i] = new BattleSim.SoldierDescriptor(soldier.Side, soldier.Zone);

                if (i == 0)
                {
                    if (soldier.AttackFps > 0f) attackFps = soldier.AttackFps;
                    if (soldier.AttackFrames != null && soldier.AttackFrames.Length > 0) attackFrameCount = soldier.AttackFrames.Length;
                    if (soldier.DieFps > 0f) dieFps = soldier.DieFps;
                    if (soldier.DieFrames != null && soldier.DieFrames.Length > 0) dieFrameCount = soldier.DieFrames.Length;
                }
            }

            var config = new BattleSim.Config
            {
                ZoneCenters = _zoneCenters,
                LaneXOffsets = _laneXOffsets,
                LaneYOffsetsPixels = _laneYOffsetsPixels,
                LaneSortingOrders = _laneSortingOrders,
                BaseY = _baseY,
                PixelsPerUnit = _pixelsPerUnit,
                DuelGap = _duelGap,
                ReserveOffsetX = _reserveOffsetX,
                ReserveLaneIndex = _reserveLaneIndex,
                RearSpawnOffsetX = _rearSpawnOffsetX,
                RearSpawnJitter = _rearSpawnJitter,
                FallenSortingOrder = _fallenSortingOrder,
                WalkSpeed = _walkSpeed,
                AttackFps = attackFps,
                AttackFrameCount = attackFrameCount,
                DieFps = dieFps,
                DieFrameCount = dieFrameCount,
                DownSeconds = _downSeconds,
                FadeSeconds = _fadeSeconds,
                RespawnFadeSeconds = _respawnFadeSeconds,
                AttackTimerMin = _attackTimerMin,
                AttackTimerMax = _attackTimerMax,
                KillChance = _killChance,
                SiamKillBias = _siamKillBias,
                KhmerKillBias = _khmerKillBias,
                Seed = _seed,
            };

            _sim = new BattleSim(config, descriptors);
            ApplyAll();
        }

        private void ApplyAll()
        {
            if (_sim == null || _soldiers == null)
            {
                return;
            }

            for (var i = 0; i < _soldiers.Length; i++)
            {
                _soldiers[i].Apply(_sim.Get(i));
            }
        }
    }
}
