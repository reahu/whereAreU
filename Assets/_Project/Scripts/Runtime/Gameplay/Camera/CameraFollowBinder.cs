using Unity.Cinemachine;
using UnityEngine;
using WhereAreU.Core.Events;

namespace WhereAreU.Gameplay.Camera
{
    /// <summary>
    /// Subscribes to <see cref="PlayerSpawned"/> / <see cref="PlayerDespawned"/> to bind
    /// <see cref="CinemachineCamera.Follow"/> and invalidates <see cref="CinemachineConfiner2D"/> cache on bounds updates.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CinemachineCamera))]
    public sealed class CameraFollowBinder : MonoBehaviour
    {
        private CinemachineCamera _cinemachineCamera;
        private CinemachineConfiner2D _confiner;

        private void Awake()
        {
            _cinemachineCamera = GetComponent<CinemachineCamera>();
            TryGetComponent(out _confiner);
        }

        private void OnEnable()
        {
            EventBus<PlayerSpawned>.Subscribe(OnPlayerSpawned);
            EventBus<PlayerDespawned>.Subscribe(OnPlayerDespawned);
            EventBus<PlayerRespawned>.Subscribe(OnPlayerRespawned);
        }

        private void OnDisable()
        {
            EventBus<PlayerSpawned>.Unsubscribe(OnPlayerSpawned);
            EventBus<PlayerDespawned>.Unsubscribe(OnPlayerDespawned);
            EventBus<PlayerRespawned>.Unsubscribe(OnPlayerRespawned);
        }

        /// <summary>
        /// Updates the 2D confiner bounding collider and invalidates its cached shape.
        /// </summary>
        public void SetBounds(Collider2D boundingShape)
        {
            if (_confiner == null)
            {
                return;
            }

            _confiner.BoundingShape2D = boundingShape;
            _confiner.InvalidateBoundingShapeCache();
        }

        private void OnPlayerSpawned(PlayerSpawned evt)
        {
            if (_cinemachineCamera != null)
            {
                _cinemachineCamera.Follow = evt.Player;

                // Start on the player instead of gliding over from wherever the camera was.
                _cinemachineCamera.PreviousStateIsValid = false;
            }
        }

        private void OnPlayerRespawned(PlayerRespawned _)
        {
            if (_cinemachineCamera != null)
            {
                _cinemachineCamera.PreviousStateIsValid = false;
            }
        }

        private void OnPlayerDespawned(PlayerDespawned _)
        {
            if (_cinemachineCamera != null)
            {
                _cinemachineCamera.Follow = null;
            }
        }
    }
}
