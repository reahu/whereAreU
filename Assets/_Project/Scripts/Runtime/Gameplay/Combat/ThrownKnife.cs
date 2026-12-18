using System.Collections.Generic;
using UnityEngine;
using WhereAreU.Core.Audio;
using WhereAreU.Core.Common;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Gameplay.Combat
{
    /// <summary>
    /// Pooled straight-line throwing knife projectile. Uses raycast stepping on
    /// <see cref="Layers.World"/> | <see cref="Layers.Enemy"/> with zero <see cref="Rigidbody2D"/>
    /// overhead and zero per-frame GC allocations.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ThrownKnife : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private ContactFilter2D _hitFilter;
        private readonly List<RaycastHit2D> _hitBuffer = new(8);

        private PlayerActions _owner;
        private Vector2 _position;
        private Vector2 _direction;
        private int _facing;
        private float _speed;
        private float _maxDistance;
        private float _traveled;
        private int _damage;
        private float _knockbackSpeed;
        private float _hitStopSeconds;
        private SoundDefinition _hitSfx;

        /// <summary>
        /// True while this pooled knife is in flight.
        /// </summary>
        public bool IsActive => gameObject.activeSelf;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _hitFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = Layers.Mask(Layers.World, Layers.Enemy),
                useTriggers = true,
            };
        }

        /// <summary>
        /// Activates and launches this pooled knife from <paramref name="origin"/> along <paramref name="facing"/>.
        /// </summary>
        public void Launch(
            Vector2 origin,
            int facing,
            float speed,
            float maxDistance,
            int damage,
            float knockbackSpeed,
            float hitStopSeconds,
            SoundDefinition hitSfx,
            PlayerActions owner)
        {
            if (_renderer == null)
            {
                _renderer = GetComponent<SpriteRenderer>();
            }

            _owner = owner;
            _facing = facing < 0 ? -1 : 1;
            _direction = new Vector2(_facing, 0f);
            _position = origin;
            _speed = speed;
            _maxDistance = maxDistance;
            _traveled = 0f;
            _damage = damage;
            _knockbackSpeed = knockbackSpeed;
            _hitStopSeconds = hitStopSeconds;
            _hitSfx = hitSfx;

            transform.position = new Vector3(origin.x, origin.y, 0f);
            _renderer.flipX = _facing < 0;
            gameObject.SetActive(true);
        }

        private void FixedUpdate()
        {
            var step = _speed * Time.fixedDeltaTime;
            if (step <= 0f)
            {
                return;
            }

            var remaining = _maxDistance - _traveled;
            if (remaining <= 0f)
            {
                Deactivate();
                return;
            }

            var castDistance = Mathf.Min(step, remaining);
            _hitBuffer.Clear();
            var hitCount = Physics2D.Raycast(_position, _direction, _hitFilter, _hitBuffer, castDistance);

            if (hitCount > 0)
            {
                var closestIndex = -1;
                var closestDistance = float.PositiveInfinity;

                for (var i = 0; i < hitCount; i++)
                {
                    var col = _hitBuffer[i].collider;
                    if (col == null)
                    {
                        continue;
                    }

                    var layer = col.gameObject.layer;
                    if (layer != Layers.World && layer != Layers.Enemy)
                    {
                        continue;
                    }

                    if (_hitBuffer[i].distance < closestDistance)
                    {
                        closestDistance = _hitBuffer[i].distance;
                        closestIndex = i;
                    }
                }

                if (closestIndex >= 0)
                {
                    var hit = _hitBuffer[closestIndex];
                    var hitCol = hit.collider;
                    if (hitCol.gameObject.layer == Layers.Enemy && _owner != null)
                    {
                        _owner.TryApplyHitToCollider(
                            hitCol,
                            hit.point,
                            _damage,
                            _knockbackSpeed,
                            _hitStopSeconds,
                            _hitSfx,
                            deduplicateSwing: false,
                            explicitFacing: _facing);
                    }

                    transform.position = new Vector3(hit.point.x, hit.point.y, 0f);
                    Deactivate();
                    return;
                }
            }

            _position += _direction * castDistance;
            _traveled += castDistance;
            transform.position = new Vector3(_position.x, _position.y, 0f);

            if (_traveled >= _maxDistance - 1e-4f)
            {
                Deactivate();
            }
        }

        private void Deactivate()
        {
            gameObject.SetActive(false);
        }
    }
}
