using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Audio;
using WhereAreU.Core.Common;
using WhereAreU.Core.Events;
using WhereAreU.Core.Input;
using WhereAreU.Gameplay.Level;

namespace WhereAreU.Gameplay.Player
{
    /// <summary>
    /// Prototype Call mechanic (G4): pressing Q / D-pad Up shows "Where are you?" above Pich,
    /// expands a reach ring, gets an edge-marker answer from hiding people within 12 u,
    /// and draws patrolling spearmen within 8 u to investigate.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerCall : MonoBehaviour
    {
        private const int RingSegments = 36;
        private const float RingDurationSeconds = 0.65f;
        private const float RingStartRadius = 0.5f;
        private const float RingWidth = 0.06f;
        private const float BubbleWorldOffsetY = 1.15f;

        private static readonly Color s_ringColor = new(1f, 0.85f, 0.35f, 0.65f);

        [Header("Call Rules")]
        [SerializeField, Min(0.1f)] private float _cooldownSeconds = PlayerCallLogic.DefaultCooldownSeconds;
        [SerializeField, Min(1f)] private float _hidingRange = PlayerCallLogic.DefaultHidingRange;
        [SerializeField, Min(1f)] private float _enemyRange = PlayerCallLogic.DefaultEnemyRange;
        [SerializeField, Min(0.2f)] private float _bubbleSeconds = PlayerCallLogic.DefaultBubbleSeconds;
        [SerializeField, Min(0.2f)] private float _markerSeconds = PlayerCallLogic.DefaultMarkerSeconds;

        [Header("Audio (optional, no voices per G6)")]
        [SerializeField] private SoundDefinition _callSfx;

        private PlayerCallLogic _logic;
        private PlayerActions _actions;
        private PlayerVitals _vitals;
        private InputReader _input;
        private UnityEngine.Camera _camera;
        private LineRenderer _ringRenderer;
        private Material _ringMaterial;
        private Vector3[] _ringUnitPoints;
        private bool _isSubscribed;
        private float _ringElapsed;
        private bool _isRingActive;

        /// <summary>
        /// Underlying pure Call rule logic.
        /// </summary>
        public PlayerCallLogic Logic => _logic;

        private void OnValidate()
        {
            _cooldownSeconds = Mathf.Max(0.1f, _cooldownSeconds);
            _hidingRange = Mathf.Max(1f, _hidingRange);
            _enemyRange = Mathf.Max(1f, _enemyRange);
            _bubbleSeconds = Mathf.Max(0.2f, _bubbleSeconds);
            _markerSeconds = Mathf.Max(0.2f, _markerSeconds);
        }

        private void Awake()
        {
            _logic = new PlayerCallLogic(_cooldownSeconds, _hidingRange, _enemyRange);
            TryGetComponent(out _actions);
            TryGetComponent(out _vitals);
            CreateRingVisual();
        }

        private void OnEnable()
        {
            TryBindInput();
        }

        private void Start()
        {
            _camera = UnityEngine.Camera.main;
            TryBindInput();
        }

        private void OnDisable()
        {
            UnbindInput();
            if (_ringRenderer != null)
            {
                _ringRenderer.enabled = false;
                _isRingActive = false;
            }
        }

        private void OnDestroy()
        {
            if (_ringMaterial != null)
            {
                Destroy(_ringMaterial);
                _ringMaterial = null;
            }
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            _logic.Tick(dt);

            if (_isRingActive)
            {
                UpdateRing(dt);
            }
        }

        /// <summary>
        /// Attempts to trigger Call right now (used by input and tests).
        /// </summary>
        public bool TriggerCall()
        {
            var isHurt = _vitals != null && _vitals.IsHurt;
            var isDead = _vitals != null && _vitals.IsDead;
            var isBusy = _actions != null && _actions.CurrentAction != PlayerAction.None;

            if (!_logic.TryCall(isHurt, isDead, isBusy))
            {
                return false;
            }

            Vector2 origin = transform.position;
            StartRing();
            RaiseCallBubble(origin);
            NotifyResponders(origin);

            if (_callSfx != null && Services.TryGet<IAudioService>(out var audio))
            {
                audio.PlaySfx(_callSfx, transform.position);
            }

            return true;
        }

        private void TryBindInput()
        {
            if (_isSubscribed || !Services.TryGet<InputReader>(out var reader))
            {
                return;
            }

            _input = reader;
            _input.CallPressed += OnCallPressed;
            _isSubscribed = true;
        }

        private void UnbindInput()
        {
            if (!_isSubscribed || _input == null)
            {
                return;
            }

            _input.CallPressed -= OnCallPressed;
            _isSubscribed = false;
        }

        private void OnCallPressed()
        {
            if (_input != null && _input.IsGameplayEnabled)
            {
                TriggerCall();
            }
        }

        private void RaiseCallBubble(Vector2 origin)
        {
            var worldAbove = new Vector3(origin.x, origin.y + BubbleWorldOffsetY, 0f);
            var viewport = _camera != null
                ? (Vector2)_camera.WorldToViewportPoint(worldAbove)
                : new Vector2(0.5f, 0.55f);
            EventBus<PlayerCalled>.Raise(new PlayerCalled(viewport, _bubbleSeconds));
        }

        private void NotifyResponders(Vector2 origin)
        {
            var responders = CallResponderRegistry.Responders;
            var nearestHidingSqr = float.MaxValue;
            var nearestHidingPos = Vector2.zero;
            var foundHiding = false;

            for (var i = 0; i < responders.Count; i++)
            {
                var responder = responders[i];
                if (responder == null || !responder.CanRespondToCall)
                {
                    continue;
                }

                var pos = responder.CallPosition;
                if (responder.ResponderKind == CallResponderKind.HidingPerson)
                {
                    if (_logic.IsHidingPersonInRange(origin, pos))
                    {
                        responder.OnCallHeard(origin);
                        var sqr = (pos - origin).sqrMagnitude;
                        if (sqr < nearestHidingSqr)
                        {
                            nearestHidingSqr = sqr;
                            nearestHidingPos = pos;
                            foundHiding = true;
                        }
                    }
                }
                else if (responder.ResponderKind == CallResponderKind.Enemy)
                {
                    if (_logic.IsEnemyInRange(origin, pos))
                    {
                        responder.OnCallHeard(origin);
                    }
                }
            }

            if (foundHiding)
            {
                var direction = nearestHidingPos - origin;
                if (direction.sqrMagnitude > 1e-4f)
                {
                    direction.Normalize();
                }
                else
                {
                    direction = Vector2.up;
                }

                EventBus<CallAnswerMarkerRaised>.Raise(new CallAnswerMarkerRaised(direction, _markerSeconds));
            }
        }

        private void CreateRingVisual()
        {
            var ringObject = new GameObject("CallRing") { layer = 0 };
            ringObject.transform.SetParent(transform, false);
            ringObject.transform.localPosition = Vector3.zero;

            _ringRenderer = ringObject.AddComponent<LineRenderer>();
            _ringRenderer.useWorldSpace = false;
            _ringRenderer.loop = true;
            _ringRenderer.positionCount = RingSegments;
            _ringRenderer.startWidth = RingWidth;
            _ringRenderer.endWidth = RingWidth;
            _ringRenderer.sortingLayerName = SortingLayers.Effects;
            _ringRenderer.sortingOrder = 5;
            _ringRenderer.enabled = false;

            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _ringMaterial = new Material(shader);
                _ringRenderer.sharedMaterial = _ringMaterial;
            }

            _ringUnitPoints = new Vector3[RingSegments];
            for (var i = 0; i < RingSegments; i++)
            {
                var angle = (i / (float)RingSegments) * Mathf.PI * 2f;
                _ringUnitPoints[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            }
        }

        private void StartRing()
        {
            if (_ringRenderer == null)
            {
                return;
            }

            _ringElapsed = 0f;
            _isRingActive = true;
            _ringRenderer.enabled = true;
            UpdateRing(0f);
        }

        private void UpdateRing(float dt)
        {
            _ringElapsed += dt;
            var t = Mathf.Clamp01(_ringElapsed / RingDurationSeconds);
            if (t >= 1f)
            {
                _isRingActive = false;
                _ringRenderer.enabled = false;
                return;
            }

            var eased = 1f - (1f - t) * (1f - t);
            var radius = Mathf.Lerp(RingStartRadius, _hidingRange, eased);
            for (var i = 0; i < RingSegments; i++)
            {
                _ringRenderer.SetPosition(i, _ringUnitPoints[i] * radius);
            }

            var c = s_ringColor;
            c.a = s_ringColor.a * (1f - t);
            _ringRenderer.startColor = c;
            _ringRenderer.endColor = c;
        }
    }
}
