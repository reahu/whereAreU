using System;
using Unity.Profiling;
using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Common;
using WhereAreU.Core.Game;
using WhereAreU.Gameplay.Backdrop;

namespace WhereAreU.Gameplay.Crowd
{
    /// <summary>
    /// Decorative zone of civilians fleeing to the left behind Pich across one flat stretch of floor.
    /// Pre-allocates at most 10 renderers in <see cref="Awake"/>, uses no colliders or gameplay layers,
    /// and allocates 0 B per frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CrowdZone : MonoBehaviour
    {
        private const float DefaultHalfViewWidth = 10f;

        private static readonly ProfilerMarker s_crowdMarker = new("Level.Crowd");

        /// <summary>
        /// Running animation frames for one civilian variant.
        /// </summary>
        [Serializable]
        public struct RunnerLook
        {
            [Tooltip("Running frames drawn facing right (flipped left automatically).")]
            public Sprite[] RunFrames;
        }

        [Header("Flat Floor Span")]
        [Tooltip("Leftmost world X covered by this flat floor stretch.")]
        [SerializeField] private float _minX = -20f;

        [Tooltip("Rightmost world X where fleeing civilians may enter from off-screen right.")]
        [SerializeField] private float _maxX = 20f;

        [Tooltip("World Y of the floor the runners stand on.")]
        [SerializeField] private float _floorY;

        [Header("Simulation")]
        [Tooltip("Maximum simultaneous runners in this zone (capped at 10).")]
        [SerializeField, Range(1, CrowdSim.MaxRunnersCap)] private int _maxRunners = 8;

        [Tooltip("Minimum running speed to the left (units/s).")]
        [SerializeField, Min(0.5f)] private float _minSpeed = 5.0f;

        [Tooltip("Maximum running speed to the left (units/s).")]
        [SerializeField, Min(0.5f)] private float _maxSpeed = 6.5f;

        [Tooltip("Shortest time between runners appearing off-screen right.")]
        [SerializeField, Min(0.05f)] private float _minSpawnInterval = 0.45f;

        [Tooltip("Longest time between runners appearing off-screen right.")]
        [SerializeField, Min(0.05f)] private float _maxSpawnInterval = 1.1f;

        [Tooltip("Distance outside the screen edges where runners appear and disappear.")]
        [SerializeField, Min(0.5f)] private float _offscreenMargin = 1.5f;

        [Tooltip("Deterministic seed for this zone's BattleRandom stream.")]
        [SerializeField] private int _seed = 1431;

        [Header("Visuals")]
        [Tooltip("Running sprite sets (students and messenger).")]
        [SerializeField] private RunnerLook[] _looks = Array.Empty<RunnerLook>();

        [Tooltip("Playback speed of the running flipbook.")]
        [SerializeField, Min(1f)] private float _runFps = 12f;

        [Tooltip("Sorting layer for the runners (Characters behind Pich, or Background for the raised walkway).")]
        [SerializeField] private string _sortingLayerName = SortingLayers.Characters;

        [Tooltip("Base sorting order on the chosen sorting layer (must stay below 0 on Characters).")]
        [SerializeField] private int _sortingOrder = -8;

        [Tooltip("Uniform sprite scale for runners (use < 1 on background walkways for depth).")]
        [SerializeField, Range(0.25f, 2f)] private float _runnerScale = 1f;

        [Tooltip("Slightly darker tint so Pich always stands out clearly in front.")]
        [SerializeField] private Color _tint = new(0.76f, 0.72f, 0.74f, 1f);

        private CrowdSim _sim;
        private SpriteRenderer[] _renderers = Array.Empty<SpriteRenderer>();
        private Transform[] _transforms = Array.Empty<Transform>();
        private Sprite[] _lastSprites = Array.Empty<Sprite>();
        private bool[] _lastVisible = Array.Empty<bool>();
        private UnityEngine.Camera _camera;

        /// <summary>
        /// Underlying pure C# simulation (for inspection and tests).
        /// </summary>
        public CrowdSim Sim => _sim;

        /// <summary>Leftmost world X covered by this zone.</summary>
        public float MinX => _minX;

        /// <summary>Rightmost world X covered by this zone.</summary>
        public float MaxX => _maxX;

        /// <summary>World Y of the surface runners stand on.</summary>
        public float FloorY => _floorY;

        /// <summary>Sorting layer name used by this zone's runner sprites.</summary>
        public string SortingLayerName => string.IsNullOrWhiteSpace(_sortingLayerName)
            ? SortingLayers.Characters
            : _sortingLayerName;

        private void OnValidate()
        {
            _maxRunners = Mathf.Clamp(_maxRunners, 1, CrowdSim.MaxRunnersCap);
            _minSpeed = Mathf.Max(0.5f, _minSpeed);
            _maxSpeed = Mathf.Max(_minSpeed, _maxSpeed);
            _minSpawnInterval = Mathf.Max(0.05f, _minSpawnInterval);
            _maxSpawnInterval = Mathf.Max(_minSpawnInterval, _maxSpawnInterval);
            _offscreenMargin = Mathf.Max(0.5f, _offscreenMargin);
            _runFps = Mathf.Max(1f, _runFps);
            _runnerScale = Mathf.Clamp(_runnerScale, 0.25f, 2f);
            if (string.IsNullOrWhiteSpace(_sortingLayerName))
            {
                _sortingLayerName = SortingLayers.Characters;
            }

            if (string.Equals(_sortingLayerName, SortingLayers.Characters, StringComparison.Ordinal) && _sortingOrder >= 0)
            {
                _sortingOrder = -2;
            }
        }

        private void Awake()
        {
            gameObject.layer = 0;

            var variantCount = _looks != null && _looks.Length > 0 ? _looks.Length : 1;
            _sim = new CrowdSim(new CrowdSim.Config
            {
                MinX = _minX,
                MaxX = _maxX,
                FloorY = _floorY,
                MaxRunners = _maxRunners,
                VariantCount = variantCount,
                MinSpeed = _minSpeed,
                MaxSpeed = _maxSpeed,
                MinSpawnInterval = _minSpawnInterval,
                MaxSpawnInterval = _maxSpawnInterval,
                OffscreenMargin = _offscreenMargin,
                Seed = _seed,
            });

            var capacity = _sim.Capacity;
            _renderers = new SpriteRenderer[capacity];
            _transforms = new Transform[capacity];
            _lastSprites = new Sprite[capacity];
            _lastVisible = new bool[capacity];

            for (var i = 0; i < capacity; i++)
            {
                var runnerObject = new GameObject($"Runner_{i:00}") { layer = 0 };
                var runnerTransform = runnerObject.transform;
                runnerTransform.SetParent(transform, false);
                runnerTransform.localScale = new Vector3(_runnerScale, _runnerScale, 1f);

                var renderer = runnerObject.AddComponent<SpriteRenderer>();
                renderer.sortingLayerName = SortingLayerName;
                renderer.sortingOrder = _sortingOrder - (i % 3);
                renderer.color = _tint;
                renderer.flipX = true;
                renderer.enabled = false;

                _renderers[i] = renderer;
                _transforms[i] = runnerTransform;
            }
        }

        private void Start()
        {
            _camera = UnityEngine.Camera.main;
        }

        private void Update()
        {
            using (s_crowdMarker.Auto())
            {
                if (_sim == null || _looks == null || _looks.Length == 0)
                {
                    return;
                }

                // Stay hidden while the opening cutscene runs its own scripted crowd.
                if (Services.TryGet<IGameFlow>(out var flow) && flow.CurrentState == GameState.Cutscene)
                {
                    HideAll();
                    return;
                }

                GetViewBounds(out var viewLeftX, out var viewRightX);
                _sim.Step(Time.deltaTime, viewLeftX, viewRightX);
                ApplyRunners();
            }
        }

        private void GetViewBounds(out float leftX, out float rightX)
        {
            if (_camera != null)
            {
                var centerX = _camera.transform.position.x;
                var halfWidth = _camera.orthographic
                    ? _camera.orthographicSize * _camera.aspect
                    : DefaultHalfViewWidth;
                if (halfWidth < 1f)
                {
                    halfWidth = DefaultHalfViewWidth;
                }

                leftX = centerX - halfWidth;
                rightX = centerX + halfWidth;
                return;
            }

            leftX = _minX;
            rightX = _minX + DefaultHalfViewWidth * 2f;
        }

        private void ApplyRunners()
        {
            for (var i = 0; i < _sim.Capacity; i++)
            {
                ref readonly var runner = ref _sim.Get(i);
                var renderer = _renderers[i];
                if (!runner.Active)
                {
                    if (_lastVisible[i])
                    {
                        _lastVisible[i] = false;
                        renderer.enabled = false;
                    }

                    continue;
                }

                var frames = _looks[runner.Variant % _looks.Length].RunFrames;
                if (frames == null || frames.Length == 0)
                {
                    continue;
                }

                var frameIdx = ParallaxMath.FlipbookFrame(runner.AnimTime, _runFps, frames.Length, 0);
                var sprite = frames[frameIdx];
                if (!ReferenceEquals(_lastSprites[i], sprite))
                {
                    _lastSprites[i] = sprite;
                    renderer.sprite = sprite;
                }

                if (!_lastVisible[i])
                {
                    _lastVisible[i] = true;
                    renderer.enabled = true;
                }

                var snapped = ParallaxMath.SnapToPixel(new Vector2(runner.X, runner.Y), 64);
                _transforms[i].position = new Vector3(snapped.x, snapped.y, 0f);
            }
        }

        private void HideAll()
        {
            for (var i = 0; i < _renderers.Length; i++)
            {
                if (_lastVisible[i])
                {
                    _lastVisible[i] = false;
                    _renderers[i].enabled = false;
                }
            }
        }
    }
}
