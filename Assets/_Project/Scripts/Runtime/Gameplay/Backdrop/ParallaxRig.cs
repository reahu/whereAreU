using Unity.Cinemachine;
using Unity.Profiling;
using UnityEngine;

namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Root controller for a parallax backdrop prefab. Collects child <see cref="ParallaxLayer"/>s
    /// once in <c>Awake</c> and updates them right after <see cref="CinemachineBrain"/> (or in
    /// <c>LateUpdate</c> when no brain is present) with zero per-frame allocations.
    /// </summary>
    public sealed class ParallaxRig : MonoBehaviour
    {
        private static readonly ProfilerMarker s_parallaxMarker = new("Backdrop.Parallax");

        [Header("Anchor")]
        [Tooltip("World camera position where every child layer sits at its authored editor position.")]
        [SerializeField] private Vector2 _anchorCameraPosition;

        private ParallaxLayer[] _layers;
        private CinemachineBrain _brain;
        private UnityEngine.Camera _camera;
        private bool _hasBrain;
        private bool _isSubscribed;

        /// <summary>
        /// World camera position at which layers align with their authored positions.
        /// </summary>
        public Vector2 AnchorCameraPosition => _anchorCameraPosition;

        private void Reset()
        {
            var pos = transform.position;
            _anchorCameraPosition = new Vector2(pos.x, pos.y);
        }

        private void Awake()
        {
            EnsureLayersCached();
        }

        private void OnEnable()
        {
            if (!_isSubscribed)
            {
                CinemachineCore.CameraUpdatedEvent.AddListener(OnCinemachineCameraUpdated);
                _isSubscribed = true;
            }
        }

        private void OnDisable()
        {
            if (_isSubscribed)
            {
                CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCinemachineCameraUpdated);
                _isSubscribed = false;
            }
        }

        private void Start()
        {
            _brain = FindAnyObjectByType<CinemachineBrain>();
            _hasBrain = _brain != null;

            if (_hasBrain)
            {
                _camera = _brain.OutputCamera != null
                    ? _brain.OutputCamera
                    : _brain.GetComponent<UnityEngine.Camera>();

                if (_camera == null)
                {
                    _camera = UnityEngine.Camera.main;
                }
            }
            else
            {
                _camera = UnityEngine.Camera.main;
            }

            if (_camera != null)
            {
                ApplyInternal(_camera.transform.position, 0f);
            }
        }

        private void LateUpdate()
        {
            if (_hasBrain && _brain != null)
            {
                return;
            }

            if (_camera == null)
            {
                return;
            }

            ApplyInternal(_camera.transform.position, Time.deltaTime);
        }

        /// <summary>
        /// Deterministic preview and test entry point that positions every layer for
        /// <paramref name="cameraPosition"/> without advancing time-based drift.
        /// </summary>
        public void ApplyFor(Vector3 cameraPosition)
        {
            ApplyInternal(cameraPosition, 0f);
        }

        private void OnCinemachineCameraUpdated(CinemachineBrain brain)
        {
            if (!_hasBrain || _brain == null || brain != _brain)
            {
                return;
            }

            var outputCamera = brain.OutputCamera != null ? brain.OutputCamera : _camera;
            if (outputCamera == null)
            {
                return;
            }

            ApplyInternal(outputCamera.transform.position, Time.deltaTime);
        }

        private void ApplyInternal(Vector3 cameraPosition, float deltaTime)
        {
            using (s_parallaxMarker.Auto())
            {
                EnsureLayersCached();

                var cameraDelta = new Vector2(
                    cameraPosition.x - _anchorCameraPosition.x,
                    cameraPosition.y - _anchorCameraPosition.y);

                for (var i = 0; i < _layers.Length; i++)
                {
                    var layer = _layers[i];
                    if (layer != null)
                    {
                        layer.Apply(cameraDelta, cameraPosition.x, deltaTime);
                    }
                }
            }
        }

        private void EnsureLayersCached()
        {
            if (_layers == null)
            {
                _layers = GetComponentsInChildren<ParallaxLayer>(includeInactive: false);
            }
        }
    }
}
