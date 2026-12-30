using System;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Timers for being hurt: no control, safe time after a hit, and the wait before coming back.
    /// Plain C#, stepped with a fixed time step.
    /// </summary>
    public sealed class PlayerHurtLogic
    {
        private const float BlinksPerSecond = 10f;

        /// <summary>
        /// Durations in seconds.
        /// </summary>
        public readonly struct Config
        {
            public float StunSeconds { get; }
            public float SafeSeconds { get; }
            public float RespawnSeconds { get; }

            public Config(float stunSeconds, float safeSeconds, float respawnSeconds)
            {
                StunSeconds = stunSeconds;
                SafeSeconds = safeSeconds;
                RespawnSeconds = respawnSeconds;
            }
        }

        private readonly Config _config;
        private float _stunRemaining;
        private float _safeRemaining;
        private float _respawnRemaining;

        public PlayerHurtLogic(Config config)
        {
            _config = config;
        }

        /// <summary>
        /// True from the last lost heart until <see cref="Respawn"/>.
        /// </summary>
        public bool IsDead { get; private set; }

        /// <summary>
        /// True while being pushed away by a hit.
        /// </summary>
        public bool IsStunned => _stunRemaining > 0f;

        /// <summary>
        /// True while the player cannot control the character.
        /// </summary>
        public bool HasNoControl => IsDead || IsStunned;

        /// <summary>
        /// True while hits must be ignored.
        /// </summary>
        public bool IsSafe => IsDead || _safeRemaining > 0f;

        /// <summary>
        /// False during the hidden half of each blink.
        /// </summary>
        public bool IsVisible => IsDead || _safeRemaining <= 0f || (int)(_safeRemaining * BlinksPerSecond * 2f) % 2 == 0;

        /// <summary>
        /// Starts the reaction to a hit that was taken.
        /// </summary>
        public void Hurt(bool isLethal)
        {
            _stunRemaining = _config.StunSeconds;
            _safeRemaining = _config.SafeSeconds;

            if (isLethal)
            {
                IsDead = true;
                _respawnRemaining = _config.RespawnSeconds;
            }
        }

        /// <summary>
        /// Advances the timers. Returns true on every step from the moment a dead player should come back.
        /// </summary>
        public bool Step(float deltaTime)
        {
            _stunRemaining = Math.Max(0f, _stunRemaining - deltaTime);

            if (!IsDead)
            {
                _safeRemaining = Math.Max(0f, _safeRemaining - deltaTime);
                return false;
            }

            _respawnRemaining -= deltaTime;
            return _respawnRemaining <= 0f;
        }

        /// <summary>
        /// Ends death and starts a new safe time.
        /// </summary>
        public void Respawn()
        {
            IsDead = false;
            _stunRemaining = 0f;
            _safeRemaining = _config.SafeSeconds;
        }
    }
}
