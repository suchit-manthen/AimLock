using AimLock.Core;
using UnityEngine;

namespace AimLock.Bots
{
    /// <summary>
    /// Smooth Aim Lab-inspired strafing and vertical-arc motion for Simple Tracking drills.
    /// Deterministic via SeededRng so drills can be replayed with the same seed.
    /// </summary>
    public sealed class TrackingMotion : MonoBehaviour
    {
        private Vector3 _center;
        private Vector3 _halfExtents;
        private float _minSpeed;
        private float _maxSpeed;
        private SeededRng _rng;

        private Vector3 _velocity;
        private float _dirChangeTimer;
        private bool _active;

        public void StartMotion(Vector3 center, Vector3 halfExtents, float minSpeed, float maxSpeed, SeededRng rng)
        {
            _center = center;
            _halfExtents = halfExtents;
            _minSpeed = minSpeed;
            _maxSpeed = maxSpeed;
            _rng = rng ?? new SeededRng();
            _active = true;

            transform.position = center;
            PickNewVelocity(forceFlipX: false);
        }

        public void StopMotion()
        {
            _active = false;
        }

        private void PickNewVelocity(bool forceFlipX)
        {
            float speed = _rng.RangeFloat(_minSpeed, _maxSpeed);
            float dirX;
            if (forceFlipX && Mathf.Abs(_velocity.x) > 0.01f)
            {
                dirX = -Mathf.Sign(_velocity.x);
            }
            else
            {
                dirX = _rng.NextDouble() < 0.5 ? -1f : 1f;
            }

            float dirY = _rng.RangeFloat(-0.35f, 0.35f);
            float dirZ = _rng.RangeFloat(-0.18f, 0.18f);
            Vector3 dir = new Vector3(dirX, dirY, dirZ).normalized;
            _velocity = dir * speed;
            _dirChangeTimer = _rng.RangeFloat(0.65f, 1.85f);
        }

        private void Update()
        {
            if (!_active) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.1f) return;

            Vector3 pos = transform.position + _velocity * dt;

            // Bounce cleanly off arena bounds
            if (pos.x < _center.x - _halfExtents.x)
            {
                pos.x = _center.x - _halfExtents.x;
                _velocity.x = Mathf.Abs(_velocity.x);
            }
            else if (pos.x > _center.x + _halfExtents.x)
            {
                pos.x = _center.x + _halfExtents.x;
                _velocity.x = -Mathf.Abs(_velocity.x);
            }

            if (pos.y < _center.y - _halfExtents.y)
            {
                pos.y = _center.y - _halfExtents.y;
                _velocity.y = Mathf.Abs(_velocity.y);
            }
            else if (pos.y > _center.y + _halfExtents.y)
            {
                pos.y = _center.y + _halfExtents.y;
                _velocity.y = -Mathf.Abs(_velocity.y);
            }

            if (pos.z < _center.z - _halfExtents.z)
            {
                pos.z = _center.z - _halfExtents.z;
                _velocity.z = Mathf.Abs(_velocity.z);
            }
            else if (pos.z > _center.z + _halfExtents.z)
            {
                pos.z = _center.z + _halfExtents.z;
                _velocity.z = -Mathf.Abs(_velocity.z);
            }

            transform.position = pos;

            _dirChangeTimer -= dt;
            if (_dirChangeTimer <= 0f)
            {
                PickNewVelocity(forceFlipX: true);
            }
        }
    }
}
