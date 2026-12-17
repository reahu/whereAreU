using UnityEngine;

namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Moves a decorative backdrop unit back and forth along local X within <c>[_minX, _maxX]</c>,
    /// flipping the sprite on turnaround and optionally adding a pixel-snapped 1-pixel bob.
    /// Uses scaled time so units pause when gameplay is paused.
    /// </summary>
    public sealed class BackdropWalker : MonoBehaviour
    {
        /// <summary>
        /// Pure simulation state for <see cref="Step"/> so movement bounds can be unit tested.
        /// </summary>
        public readonly struct StepState
        {
            public float X { get; }
            public int Direction { get; }
            public float PauseRemaining { get; }
            public float BobPhase { get; }

            public StepState(float x, int direction, float pauseRemaining, float bobPhase)
            {
                X = x;
                Direction = direction >= 0 ? 1 : -1;
                PauseRemaining = pauseRemaining > 0f ? pauseRemaining : 0f;
                BobPhase = bobPhase;
            }
        }

        [Header("Patrol Bounds")]
        [Tooltip("Minimum local X position allowed for this unit.")]
        [SerializeField] private float _minX = -2f;

        [Tooltip("Maximum local X position allowed for this unit.")]
        [SerializeField] private float _maxX = 2f;

        [Tooltip("Horizontal walk speed in world units per second.")]
        [Min(0f)]
        [SerializeField] private float _speed = 0.45f;

        [Tooltip("Optional pause duration in seconds when reaching either end.")]
        [Min(0f)]
        [SerializeField] private float _pauseSeconds = 0.6f;

        [Tooltip("Whether the unit begins walking toward +X.")]
        [SerializeField] private bool _startMovingRight = true;

        [Tooltip("Whether the sprite's authored default facing is to the right (+X).")]
        [SerializeField] private bool _spriteFacesRight = true;

        [Header("Bob")]
        [Tooltip("Add a 1-pixel vertical bob while walking, snapped to the pixel grid.")]
        [SerializeField] private bool _enableBob = true;

        [Tooltip("Bob cycle frequency in radians per second.")]
        [Min(0f)]
        [SerializeField] private float _bobFrequency = 6f;

        [Tooltip("Pixels per unit used to snap the 1-pixel bob.")]
        [Min(1)]
        [SerializeField] private int _pixelsPerUnit = 64;

        private SpriteRenderer _renderer;
        private StepState _state;
        private float _baseLocalY;
        private float _baseLocalZ;

        /// <summary>
        /// Pure stepping function advancing a walker along <c>[minX, maxX]</c> with optional end pauses.
        /// </summary>
        public static StepState Step(
            StepState state,
            float deltaTime,
            float minX,
            float maxX,
            float speed,
            float pauseSeconds)
        {
            if (minX > maxX)
            {
                (minX, maxX) = (maxX, minX);
            }

            var x = Mathf.Clamp(state.X, minX, maxX);
            var dir = state.Direction >= 0 ? 1 : -1;
            var pause = Mathf.Max(0f, state.PauseRemaining);
            var bobPhase = state.BobPhase;

            if (deltaTime <= 0f || speed <= 0f || Mathf.Approximately(minX, maxX))
            {
                return new StepState(x, dir, pause, bobPhase);
            }

            var remainingDt = deltaTime;
            var clampedPause = Mathf.Max(0f, pauseSeconds);

            // Handle multiple bounces cleanly even for large deltaTime values.
            var safety = 0;
            while (remainingDt > 0f && safety < 16)
            {
                safety++;

                if (pause > 0f)
                {
                    if (pause >= remainingDt)
                    {
                        pause -= remainingDt;
                        remainingDt = 0f;
                        break;
                    }

                    remainingDt -= pause;
                    pause = 0f;
                }

                var travel = dir * speed * remainingDt;
                var nextX = x + travel;

                if (nextX >= maxX)
                {
                    var usedDt = speed > 0f ? (maxX - x) / speed : remainingDt;
                    bobPhase += Mathf.Max(0f, usedDt);
                    x = maxX;
                    dir = -1;
                    pause = clampedPause;
                    remainingDt = Mathf.Max(0f, remainingDt - Mathf.Max(0f, usedDt));
                    if (clampedPause <= 0f && usedDt <= 0f)
                    {
                        break;
                    }
                }
                else if (nextX <= minX)
                {
                    var usedDt = speed > 0f ? (x - minX) / speed : remainingDt;
                    bobPhase += Mathf.Max(0f, usedDt);
                    x = minX;
                    dir = 1;
                    pause = clampedPause;
                    remainingDt = Mathf.Max(0f, remainingDt - Mathf.Max(0f, usedDt));
                    if (clampedPause <= 0f && usedDt <= 0f)
                    {
                        break;
                    }
                }
                else
                {
                    x = nextX;
                    bobPhase += remainingDt;
                    remainingDt = 0f;
                }
            }

            return new StepState(Mathf.Clamp(x, minX, maxX), dir, pause, bobPhase);
        }

        private void Awake()
        {
            TryGetComponent(out _renderer);
            var pos = transform.localPosition;
            _baseLocalY = pos.y;
            _baseLocalZ = pos.z;
            var clampedX = Mathf.Clamp(pos.x, Mathf.Min(_minX, _maxX), Mathf.Max(_minX, _maxX));
            _state = new StepState(clampedX, _startMovingRight ? 1 : -1, 0f, 0f);
            ApplyTransformAndFacing();
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            _state = Step(_state, dt, _minX, _maxX, _speed, _pauseSeconds);
            ApplyTransformAndFacing();
        }

        private void OnValidate()
        {
            if (_minX > _maxX)
            {
                (_minX, _maxX) = (_maxX, _minX);
            }

            if (_speed < 0f)
            {
                _speed = 0f;
            }

            if (_pauseSeconds < 0f)
            {
                _pauseSeconds = 0f;
            }

            if (_bobFrequency < 0f)
            {
                _bobFrequency = 0f;
            }

            if (_pixelsPerUnit < 1)
            {
                _pixelsPerUnit = 1;
            }
        }

        private void ApplyTransformAndFacing()
        {
            var y = _baseLocalY;
            if (_enableBob && _state.PauseRemaining <= 0f && _speed > 0f)
            {
                var bobUp = Mathf.Sin(_state.BobPhase * _bobFrequency) > 0f;
                if (bobUp)
                {
                    y += 1f / _pixelsPerUnit;
                }
            }

            var snapped = ParallaxMath.SnapToPixel(new Vector2(_state.X, y), _pixelsPerUnit);
            transform.localPosition = new Vector3(snapped.x, snapped.y, _baseLocalZ);

            if (_renderer != null)
            {
                _renderer.flipX = _spriteFacesRight ? _state.Direction < 0 : _state.Direction > 0;
            }
        }
    }
}
