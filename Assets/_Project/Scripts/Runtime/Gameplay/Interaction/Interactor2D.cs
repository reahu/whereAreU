using System.Collections.Generic;
using UnityEngine;
using WhereAreU.Core;
using WhereAreU.Core.Common;
using WhereAreU.Core.Events;
using WhereAreU.Core.Input;

namespace WhereAreU.Gameplay.Interaction
{
    /// <summary>
    /// Detects nearby <see cref="IInteractable"/> colliders on the <see cref="Layers.Interactable"/> layer
    /// in <see cref="FixedUpdate"/>, selects the closest eligible target, notifies UI only on changes,
    /// and invokes interaction on <see cref="InputReader.InteractPressed"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Interactor2D : MonoBehaviour
    {
        [Header("Detection")]
        [Tooltip("Overlap circle radius in world units for finding interactables.")]
        [SerializeField, Min(0.1f)] private float _radius = 1.5f;

        [Tooltip("Local-space offset applied to the overlap circle center.")]
        [SerializeField] private Vector2 _offset;

        private readonly List<Collider2D> _overlapResults = new(16);
        private ContactFilter2D _contactFilter;

        private InputReader _input;
        private bool _isSubscribedToInput;

        private IInteractable _currentTarget;
        private string _currentPrompt = string.Empty;

        /// <summary>
        /// The currently focused interactable, or null if none is in range.
        /// </summary>
        public IInteractable CurrentTarget => _currentTarget;

        private void Awake()
        {
            _contactFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = Layers.Mask(Layers.Interactable),
                useTriggers = true,
            };
        }

        private void OnEnable()
        {
            TryBindInput();
        }

        private void Start()
        {
            TryBindInput();
        }

        private void OnDisable()
        {
            UnbindInput();
            UpdateTarget(null);
        }

        private void FixedUpdate()
        {
            var origin = (Vector2)transform.position + _offset;
            _overlapResults.Clear();
            var hitCount = Physics2D.OverlapCircle(origin, _radius, _contactFilter, _overlapResults);

            IInteractable nearest = null;
            var nearestSqrDist = float.PositiveInfinity;

            for (var i = 0; i < hitCount; i++)
            {
                var collider = _overlapResults[i];
                if (collider == null)
                {
                    continue;
                }

                if (!collider.TryGetComponent<IInteractable>(out var candidate))
                {
                    continue;
                }

                if (!candidate.CanInteract(this))
                {
                    continue;
                }

                var sqrDist = ((Vector2)collider.transform.position - origin).sqrMagnitude;
                if (sqrDist < nearestSqrDist)
                {
                    nearestSqrDist = sqrDist;
                    nearest = candidate;
                }
            }

            UpdateTarget(nearest);
        }

        private void OnValidate()
        {
            _radius = Mathf.Max(0.1f, _radius);
        }

        private void TryBindInput()
        {
            if (_isSubscribedToInput)
            {
                return;
            }

            if (!Services.TryGet<InputReader>(out var reader))
            {
                return;
            }

            _input = reader;
            _input.InteractPressed += OnInteractPressed;
            _isSubscribedToInput = true;
        }

        private void UnbindInput()
        {
            if (!_isSubscribedToInput || _input == null)
            {
                return;
            }

            _input.InteractPressed -= OnInteractPressed;
            _isSubscribedToInput = false;
        }

        private void OnInteractPressed()
        {
            if (_currentTarget != null && _currentTarget.CanInteract(this))
            {
                _currentTarget.Interact(this);
            }
        }

        private void UpdateTarget(IInteractable next)
        {
            var nextPrompt = next != null ? next.Prompt ?? string.Empty : string.Empty;
            if (ReferenceEquals(_currentTarget, next) && string.Equals(_currentPrompt, nextPrompt))
            {
                return;
            }

            _currentTarget = next;
            _currentPrompt = nextPrompt;
            EventBus<InteractionTargetChanged>.Raise(
                new InteractionTargetChanged(_currentTarget != null, _currentPrompt));
        }
    }
}
