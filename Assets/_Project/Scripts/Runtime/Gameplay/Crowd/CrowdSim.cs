using System;
using WhereAreU.Gameplay.Backdrop;

namespace WhereAreU.Gameplay.Crowd
{
    /// <summary>
    /// Pure, deterministic, zero-GC simulation of decorative civilians fleeing to the left
    /// across one flat stretch of floor. People only appear outside the right edge of the view
    /// and disappear outside the left edge.
    /// </summary>
    public sealed class CrowdSim
    {
        /// <summary>
        /// Hard upper bound on simultaneous runners in a single zone.
        /// </summary>
        public const int MaxRunnersCap = 10;

        /// <summary>
        /// Immutable configuration snapshot for a <see cref="CrowdSim"/> instance.
        /// </summary>
        public struct Config
        {
            public float MinX;
            public float MaxX;
            public float FloorY;
            public int MaxRunners;
            public int VariantCount;
            public float MinSpeed;
            public float MaxSpeed;
            public float MinSpawnInterval;
            public float MaxSpawnInterval;
            public float OffscreenMargin;
            public int Seed;

            /// <summary>
            /// Default parameters matching M3 §5.3 (5–6.5 u/s fleeing left, max 10 runners).
            /// </summary>
            public static Config CreateDefault(float minX, float maxX, float floorY = 0f, int seed = 1431)
            {
                return new Config
                {
                    MinX = minX,
                    MaxX = maxX,
                    FloorY = floorY,
                    MaxRunners = MaxRunnersCap,
                    VariantCount = 4,
                    MinSpeed = 5.0f,
                    MaxSpeed = 6.5f,
                    MinSpawnInterval = 0.45f,
                    MaxSpawnInterval = 1.1f,
                    OffscreenMargin = 1.5f,
                    Seed = seed,
                };
            }
        }

        /// <summary>
        /// Snapshot of one crowd runner's state.
        /// </summary>
        public struct RunnerState
        {
            public bool Active;
            public float X;
            public float Y;
            public float Speed;
            public int Variant;
            public float AnimTime;
        }

        private const float FarCleanupBuffer = 40f;

        private readonly Config _config;
        private readonly RunnerState[] _runners;
        private BattleRandom _random;
        private float _spawnTimer;

        /// <summary>
        /// Maximum simultaneous runners in this zone (clamped to 1..10).
        /// </summary>
        public int Capacity => _runners.Length;

        /// <summary>
        /// Number of runners currently active.
        /// </summary>
        public int ActiveCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _runners.Length; i++)
                {
                    if (_runners[i].Active)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public CrowdSim(Config config)
        {
            var clampedMax = Math.Clamp(config.MaxRunners, 1, MaxRunnersCap);
            var minSpeed = Math.Max(0.5f, config.MinSpeed);
            var maxSpeed = Math.Max(minSpeed, config.MaxSpeed);
            var minInterval = Math.Max(0.05f, config.MinSpawnInterval);
            var maxInterval = Math.Max(minInterval, config.MaxSpawnInterval);

            _config = new Config
            {
                MinX = Math.Min(config.MinX, config.MaxX),
                MaxX = Math.Max(config.MinX, config.MaxX),
                FloorY = config.FloorY,
                MaxRunners = clampedMax,
                VariantCount = Math.Max(1, config.VariantCount),
                MinSpeed = minSpeed,
                MaxSpeed = maxSpeed,
                MinSpawnInterval = minInterval,
                MaxSpawnInterval = maxInterval,
                OffscreenMargin = Math.Max(0.5f, config.OffscreenMargin),
                Seed = config.Seed,
            };

            _runners = new RunnerState[clampedMax];
            _random = new BattleRandom(_config.Seed);
            _spawnTimer = _random.Range(0.05f, minInterval);
        }

        /// <summary>
        /// Read-only access to runner slot <paramref name="index"/>.
        /// </summary>
        public ref readonly RunnerState Get(int index)
        {
            return ref _runners[index];
        }

        /// <summary>
        /// Advances all runners by <paramref name="deltaTime"/> relative to the visible camera span
        /// <c>[viewLeftX, viewRightX]</c>. Never spawns or despawns inside the visible span.
        /// </summary>
        public void Step(float deltaTime, float viewLeftX, float viewRightX)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            var leftEdge = Math.Min(viewLeftX, viewRightX);
            var rightEdge = Math.Max(viewLeftX, viewRightX);
            var despawnX = leftEdge - _config.OffscreenMargin;
            var farLeftLimit = _config.MinX - FarCleanupBuffer;

            for (var i = 0; i < _runners.Length; i++)
            {
                if (!_runners[i].Active)
                {
                    continue;
                }

                _runners[i].X -= _runners[i].Speed * deltaTime;
                _runners[i].AnimTime += deltaTime;

                if (_runners[i].X < despawnX || _runners[i].X < farLeftLimit)
                {
                    _runners[i].Active = false;
                }
            }

            _spawnTimer -= deltaTime;
            if (_spawnTimer > 0f)
            {
                return;
            }

            _spawnTimer = _random.Range(_config.MinSpawnInterval, _config.MaxSpawnInterval);

            var spawnX = rightEdge + _config.OffscreenMargin;
            if (spawnX < _config.MinX || spawnX > _config.MaxX)
            {
                return;
            }

            for (var i = 0; i < _runners.Length; i++)
            {
                if (_runners[i].Active)
                {
                    continue;
                }

                _runners[i] = new RunnerState
                {
                    Active = true,
                    X = spawnX,
                    Y = _config.FloorY,
                    Speed = _random.Range(_config.MinSpeed, _config.MaxSpeed),
                    Variant = _random.Range(0, _config.VariantCount),
                    AnimTime = _random.NextFloat() * 0.5f,
                };
                break;
            }
        }
    }
}
