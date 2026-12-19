using UnityEngine;

namespace AimLock.Bots
{
    public enum TargetShape
    {
        Sphere = 0,
        SquareTile = 1,
        TrackingCapsule = 2
    }

    /// <summary>
    /// Represents a shootable floating target in the Range (Gridshot ball, Microshot small ball, Square tile, or Tracking target).
    /// Zero GC allocations during hit/respawn.
    /// </summary>
    public sealed class AimTarget : MonoBehaviour
    {
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Collider targetCollider;

        public TargetShape Shape { get; private set; }
        public int GridCellIndex { get; set; } = -1;
        public float SpawnTime { get; private set; }
        public bool IsTrackingTarget { get; private set; }
        public bool IsAlive { get; private set; }

        private Material _defaultMaterial;
        private Material _highlightMaterial;
        private float _flashTimer;
        private Vector3 _baseScale = Vector3.one;
        private float _popTimer;
        private bool _isTrackedNow;

        private void Awake()
        {
            if (targetRenderer == null) targetRenderer = GetComponentInChildren<Renderer>();
            if (targetCollider == null) targetCollider = GetComponentInChildren<Collider>();
        }

        public void ConfigureMaterials(Material defaultMat, Material highlightMat)
        {
            _defaultMaterial = defaultMat;
            _highlightMaterial = highlightMat;
            if (targetRenderer != null && _defaultMaterial != null)
            {
                targetRenderer.sharedMaterial = _defaultMaterial;
            }
        }

        public void Spawn(Vector3 position, Vector3 scale, TargetShape shape, bool isTracking, int gridCellIndex = -1)
        {
            Shape = shape;
            IsTrackingTarget = isTracking;
            GridCellIndex = gridCellIndex;
            _baseScale = scale;
            SpawnTime = Time.unscaledTime;
            IsAlive = true;
            _flashTimer = 0f;
            _isTrackedNow = false;
            _popTimer = 0.06f;

            transform.position = position;
            transform.rotation = Quaternion.identity;
            transform.localScale = scale * 0.7f;

            if (targetRenderer != null && _defaultMaterial != null)
            {
                targetRenderer.sharedMaterial = _defaultMaterial;
            }
            if (targetCollider != null)
            {
                targetCollider.enabled = true;
            }

            gameObject.SetActive(true);
        }

        public void Despawn()
        {
            IsAlive = false;
            _isTrackedNow = false;
            if (targetCollider != null) targetCollider.enabled = false;
            gameObject.SetActive(false);
        }

        public void TriggerHitFlash(float durationSec = 0.08f)
        {
            _flashTimer = durationSec;
            if (targetRenderer != null && _highlightMaterial != null)
            {
                targetRenderer.sharedMaterial = _highlightMaterial;
            }
        }

        public void SetTrackingHighlight(bool onTarget)
        {
            if (_isTrackedNow == onTarget) return;
            _isTrackedNow = onTarget;
            if (targetRenderer != null)
            {
                targetRenderer.sharedMaterial = onTarget && _highlightMaterial != null
                    ? _highlightMaterial
                    : _defaultMaterial;
            }
        }

        private void Update()
        {
            if (_popTimer > 0f)
            {
                _popTimer -= Time.unscaledDeltaTime;
                float t = 1f - Mathf.Clamp01(_popTimer / 0.06f);
                transform.localScale = Vector3.Lerp(_baseScale * 0.7f, _baseScale, t);
            }

            if (!IsTrackingTarget && _flashTimer > 0f)
            {
                _flashTimer -= Time.unscaledDeltaTime;
                if (_flashTimer <= 0f && targetRenderer != null && _defaultMaterial != null)
                {
                    targetRenderer.sharedMaterial = _defaultMaterial;
                }
            }
        }
    }
}
