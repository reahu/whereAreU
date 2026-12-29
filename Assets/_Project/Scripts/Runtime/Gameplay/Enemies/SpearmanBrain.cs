using UnityEngine;

namespace WhereAreU.Gameplay.Enemies
{
    /// <summary>
    /// Every decision a spearman makes. Plain C# without scene objects, stepped with a fixed time step,
    /// so a whole fight can be tested without a scene.
    /// </summary>
    public sealed class SpearmanBrain
    {
        /// <summary>
        /// Seconds a spearman pauses to look around after walking to a heard call.
        /// </summary>
        public const float InvestigateWaitSeconds = 1.5f;

        // Closer than this he keeps his direction, so he does not flicker when the player stands on top of him.
        private const float MinTurnDistance = 0.2f;
        private const float InvestigateArriveDistance = 0.25f;
        private const float TimeEpsilon = 1e-4f;

        private enum InvestigatePhase
        {
            WalkingToSource = 0,
            Waiting = 1,
            ReturningToPost = 2,
        }

        /// <summary>
        /// What the spearman can tell about the world in one step.
        /// </summary>
        public struct Senses
        {
            /// <summary>His own position.</summary>
            public float X;

            /// <summary>True when the player is alive with nothing solid in between.</summary>
            public bool HasTarget;

            /// <summary>From the middle of his body to the middle of the player's.</summary>
            public Vector2 ToTarget;

            /// <summary>True when there is floor and no wall on his left.</summary>
            public bool CanWalkLeft;

            /// <summary>True when there is floor and no wall on his right.</summary>
            public bool CanWalkRight;
        }

        private readonly SpearmanSettings _settings;
        private readonly float _homeX;
        private readonly int _homeFacing;
        private float _pauseRemaining;
        private float _lostFor;
        private float _investigateTargetX;
        private float _investigateWaitRemaining;
        private InvestigatePhase _investigatePhase;

        public SpearmanBrain(SpearmanSettings settings, float homeX, int facing)
        {
            _settings = settings;
            _homeX = homeX;
            _homeFacing = facing < 0 ? -1 : 1;
            Reset();
        }

        public SpearmanState State { get; private set; }

        /// <summary>
        /// Seconds since <see cref="State"/> began.
        /// </summary>
        public float TimeInState { get; private set; }

        /// <summary>
        /// 1 faces right, -1 faces left.
        /// </summary>
        public int Facing { get; private set; }

        /// <summary>
        /// Walking speed for this step. Negative walks left.
        /// </summary>
        public float WalkSpeed { get; private set; }

        /// <summary>
        /// How much of the current state's fixed duration has passed, from 0 to 1. 0 for states without one.
        /// </summary>
        public float StateProgress
        {
            get
            {
                var duration = GetDuration(State);
                return duration > 0f ? Mathf.Clamp01(TimeInState / duration) : 0f;
            }
        }

        /// <summary>
        /// Goes back to patrolling, as at the start.
        /// </summary>
        public void Reset()
        {
            Facing = _homeFacing;
            WalkSpeed = 0f;
            Enter(SpearmanState.Patrol);
        }

        /// <summary>
        /// Advances by one fixed step.
        /// </summary>
        public void Step(in Senses senses, float deltaTime)
        {
            TimeInState += deltaTime;
            WalkSpeed = 0f;
            var isStateOver = TimeInState + TimeEpsilon >= GetDuration(State);

            switch (State)
            {
                case SpearmanState.Patrol:
                    if (Notices(in senses))
                    {
                        FaceTarget(in senses);
                        Enter(SpearmanState.Notice);
                    }
                    else
                    {
                        Patrol(in senses, deltaTime);
                    }

                    break;
                case SpearmanState.Chase:
                    Chase(in senses, deltaTime);
                    break;
                case SpearmanState.Windup:
                    if (isStateOver)
                    {
                        Enter(SpearmanState.Thrust);
                    }

                    break;
                case SpearmanState.Thrust:
                    if (isStateOver)
                    {
                        Enter(SpearmanState.Recover);
                    }
                    else
                    {
                        Walk(in senses, _settings.ThrustSpeed);
                    }

                    break;
                case SpearmanState.Notice:
                case SpearmanState.Recover:
                case SpearmanState.Stagger:
                    if (isStateOver)
                    {
                        Enter(SpearmanState.Chase);
                    }

                    break;
                case SpearmanState.Investigate:
                    Investigate(in senses, deltaTime);
                    break;
            }
        }

        /// <summary>
        /// Sends a patrolling spearman to inspect a sound heard at world <paramref name="sourceX"/>.
        /// Ignored in every state other than <see cref="SpearmanState.Patrol"/>.
        /// </summary>
        public bool Hear(float sourceX)
        {
            if (State != SpearmanState.Patrol)
            {
                return false;
            }

            _investigateTargetX = sourceX;
            _investigatePhase = InvestigatePhase.WalkingToSource;
            _investigateWaitRemaining = 0f;
            Enter(SpearmanState.Investigate);
            return true;
        }

        /// <summary>
        /// Reacts to a hit. A hit never stops a warning or a thrust, unless it is the last one.
        /// </summary>
        /// <param name="isLethal">True when no health is left.</param>
        /// <param name="attackerSide">1 when the hit came from the right, -1 from the left.</param>
        public void TakeHit(bool isLethal, int attackerSide)
        {
            if (State == SpearmanState.Down)
            {
                return;
            }

            if (isLethal)
            {
                Facing = attackerSide < 0 ? -1 : 1;
                Enter(SpearmanState.Down);
            }
            else if (State != SpearmanState.Windup && State != SpearmanState.Thrust)
            {
                Facing = attackerSide < 0 ? -1 : 1;
                Enter(SpearmanState.Stagger);
            }
        }

        private void Patrol(in Senses senses, float deltaTime)
        {
            if (_pauseRemaining > 0f)
            {
                _pauseRemaining -= deltaTime;
                if (_pauseRemaining <= 0f)
                {
                    Facing = -Facing;
                }

                return;
            }

            var isAtEnd = (senses.X - _homeX) * Facing >= _settings.PatrolRange;
            if (isAtEnd || !CanWalk(in senses))
            {
                _pauseRemaining = _settings.PatrolPause;
                return;
            }

            Walk(in senses, _settings.PatrolSpeed);
        }

        private void Investigate(in Senses senses, float deltaTime)
        {
            if (Notices(in senses))
            {
                FaceTarget(in senses);
                Enter(SpearmanState.Notice);
                return;
            }

            switch (_investigatePhase)
            {
                case InvestigatePhase.WalkingToSource:
                {
                    var delta = _investigateTargetX - senses.X;
                    if (Mathf.Abs(delta) <= InvestigateArriveDistance)
                    {
                        _investigatePhase = InvestigatePhase.Waiting;
                        _investigateWaitRemaining = InvestigateWaitSeconds;
                        return;
                    }

                    Facing = delta < 0f ? -1 : 1;
                    if (!CanWalk(in senses))
                    {
                        _investigatePhase = InvestigatePhase.Waiting;
                        _investigateWaitRemaining = InvestigateWaitSeconds;
                        return;
                    }

                    Walk(in senses, _settings.PatrolSpeed);
                    break;
                }
                case InvestigatePhase.Waiting:
                    _investigateWaitRemaining -= deltaTime;
                    if (_investigateWaitRemaining <= TimeEpsilon)
                    {
                        _investigatePhase = InvestigatePhase.ReturningToPost;
                    }

                    break;
                case InvestigatePhase.ReturningToPost:
                {
                    var homeDelta = _homeX - senses.X;
                    if (Mathf.Abs(homeDelta) <= InvestigateArriveDistance)
                    {
                        Enter(SpearmanState.Patrol);
                        return;
                    }

                    Facing = homeDelta < 0f ? -1 : 1;
                    if (!CanWalk(in senses))
                    {
                        Enter(SpearmanState.Patrol);
                        return;
                    }

                    Walk(in senses, _settings.PatrolSpeed);
                    break;
                }
            }
        }

        private void Chase(in Senses senses, float deltaTime)
        {
            var distance = Mathf.Abs(senses.ToTarget.x);
            if (!senses.HasTarget || distance > _settings.LoseRange)
            {
                _lostFor += deltaTime;
                if (_lostFor >= _settings.LoseSeconds)
                {
                    Enter(SpearmanState.Patrol);
                }

                return;
            }

            _lostFor = 0f;
            FaceTarget(in senses);
            if (distance > _settings.AttackRange)
            {
                Walk(in senses, _settings.ChaseSpeed);
            }
            else if (Mathf.Abs(senses.ToTarget.y) <= _settings.AttackHeight)
            {
                Enter(SpearmanState.Windup);
            }
        }

        private bool Notices(in Senses senses)
        {
            if (!senses.HasTarget || Mathf.Abs(senses.ToTarget.y) > _settings.SenseHeight)
            {
                return false;
            }

            var range = senses.ToTarget.x * Facing >= 0f ? _settings.SightRange : _settings.HearingRange;
            return Mathf.Abs(senses.ToTarget.x) <= range;
        }

        private void FaceTarget(in Senses senses)
        {
            if (Mathf.Abs(senses.ToTarget.x) > MinTurnDistance)
            {
                Facing = senses.ToTarget.x < 0f ? -1 : 1;
            }
        }

        private void Walk(in Senses senses, float speed)
        {
            WalkSpeed = CanWalk(in senses) ? Facing * speed : 0f;
        }

        private bool CanWalk(in Senses senses)
        {
            return Facing < 0 ? senses.CanWalkLeft : senses.CanWalkRight;
        }

        private float GetDuration(SpearmanState state)
        {
            return state switch
            {
                SpearmanState.Notice => _settings.NoticeSeconds,
                SpearmanState.Windup => _settings.WindupSeconds,
                SpearmanState.Thrust => _settings.ThrustSeconds,
                SpearmanState.Recover => _settings.RecoverSeconds,
                SpearmanState.Stagger => _settings.StaggerSeconds,
                _ => 0f,
            };
        }

        private void Enter(SpearmanState state)
        {
            State = state;
            TimeInState = 0f;
            _pauseRemaining = 0f;
            _lostFor = 0f;
        }
    }
}
