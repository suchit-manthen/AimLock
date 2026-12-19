using UnityEngine;

namespace AimLock.Weapons
{
    /// <summary>
    /// Zero-GC pooled glowing bullet tracers & impact sparks so players immediately see
    /// where inaccurate moving shots fly (inspired by Valorant tracers & wall impacts).
    /// </summary>
    public sealed class BulletTracerPool : MonoBehaviour
    {
        private const int PoolSize = 10;

        private struct TracerSlot
        {
            public LineRenderer Line;
            public GameObject ImpactDot;
            public Renderer ImpactRenderer;
            public float RemainingSec;
            public float MaxSec;
            public Color BaseColor;
        }

        private TracerSlot[] _slots;
        private int _nextIndex;
        private Material _tracerMat;
        private Material _impactMat;

        private void Awake()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");

            _tracerMat = new Material(unlit);
            _tracerMat.color = Color.white;

            _impactMat = new Material(unlit);
            _impactMat.color = new Color(1f, 0.78f, 0.35f, 1f);

            _slots = new TracerSlot[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var lineGo = new GameObject($"Tracer_{i}");
                lineGo.transform.SetParent(transform, false);
                var lr = lineGo.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.018f;
                lr.endWidth = 0.008f;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = _tracerMat;
                lr.enabled = false;

                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dot.name = $"Impact_{i}";
                dot.transform.SetParent(transform, false);
                dot.transform.localScale = Vector3.one * 0.09f;
                Destroy(dot.GetComponent<Collider>());
                var rend = dot.GetComponent<Renderer>();
                rend.sharedMaterial = _impactMat;
                dot.SetActive(false);

                _slots[i] = new TracerSlot
                {
                    Line = lr,
                    ImpactDot = dot,
                    ImpactRenderer = rend,
                    RemainingSec = 0f,
                    MaxSec = 0.14f
                };
            }
        }

        public void SpawnTracer(Vector3 startWorld, Vector3 endWorld, Color color, bool showImpactDot)
        {
            if (_slots == null || _slots.Length == 0) return;

            ref TracerSlot slot = ref _slots[_nextIndex];
            _nextIndex = (_nextIndex + 1) % _slots.Length;

            slot.BaseColor = color;
            slot.MaxSec = 0.15f;
            slot.RemainingSec = slot.MaxSec;

            slot.Line.SetPosition(0, startWorld);
            slot.Line.SetPosition(1, endWorld);
            slot.Line.startColor = color;
            slot.Line.endColor = new Color(color.r, color.g, color.b, 0.15f);
            slot.Line.enabled = true;

            if (showImpactDot)
            {
                slot.ImpactDot.transform.position = endWorld;
                slot.ImpactDot.SetActive(true);
            }
            else
            {
                slot.ImpactDot.SetActive(false);
            }
        }

        private void Update()
        {
            if (_slots == null) return;
            float dt = Time.unscaledDeltaTime;

            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].RemainingSec <= 0f) continue;

                _slots[i].RemainingSec -= dt;
                if (_slots[i].RemainingSec <= 0f)
                {
                    _slots[i].Line.enabled = false;
                    _slots[i].ImpactDot.SetActive(false);
                }
                else
                {
                    float a = Mathf.Clamp01(_slots[i].RemainingSec / _slots[i].MaxSec);
                    Color c = _slots[i].BaseColor;
                    _slots[i].Line.startColor = new Color(c.r, c.g, c.b, a);
                    _slots[i].Line.endColor = new Color(c.r, c.g, c.b, a * 0.25f);
                }
            }
        }
    }
}
