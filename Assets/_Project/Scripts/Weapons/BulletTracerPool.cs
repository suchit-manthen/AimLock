using UnityEngine;

namespace AimLock.Weapons
{
    /// <summary>
    /// Minimal, Valorant/CS2-style traveling bullet tracer pool (zero GC per shot):
    /// - Starts ~2.0m downrange from the muzzle so no thick line ever flashes across the camera lens
    /// - Renders a razor-thin (~4mm), short (~2.2m) fast-moving streak that zips to the impact in ~45-65ms
    /// - Leaves a tiny, subtle wall impact mark that fades gently
    /// </summary>
    public sealed class BulletTracerPool : MonoBehaviour
    {
        private const int PoolSize = 10;

        public bool TracersEnabled { get; set; } = true;

        private struct TracerSlot
        {
            public LineRenderer Line;
            public GameObject ImpactDot;
            public Vector3 Origin;
            public Vector3 Direction;
            public float TotalDist;
            public float TravelDist;
            public float Speed;
            public float StreakLength;
            public float StreakAlpha;
            public float ImpactRemainingSec;
            public bool ActiveStreak;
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
            // Enable alpha transparency on URP Unlit if supported
            if (_tracerMat.HasProperty("_Surface"))
            {
                _tracerMat.SetFloat("_Surface", 1f); // Transparent
                _tracerMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _tracerMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _tracerMat.SetInt("_ZWrite", 0);
                _tracerMat.renderQueue = 3000;
            }

            _impactMat = new Material(unlit);
            _impactMat.color = new Color(0.85f, 0.80f, 0.72f, 0.75f);

            _slots = new TracerSlot[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var lineGo = new GameObject($"Tracer_{i}");
                lineGo.transform.SetParent(transform, false);
                var lr = lineGo.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.0014f; // Razor-thin trailing tail
                lr.endWidth = 0.0042f;   // Subtle crisp tip
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = _tracerMat;
                lr.enabled = false;

                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dot.name = $"Impact_{i}";
                dot.transform.SetParent(transform, false);
                dot.transform.localScale = Vector3.one * 0.032f;
                Destroy(dot.GetComponent<Collider>());
                dot.GetComponent<Renderer>().sharedMaterial = _impactMat;
                dot.SetActive(false);

                _slots[i] = new TracerSlot
                {
                    Line = lr,
                    ImpactDot = dot
                };
            }
        }

        public void SpawnTracer(Vector3 muzzleWorld, Vector3 endWorld, Color color, bool showImpactDot, bool emphasizeMovingError = false)
        {
            if (_slots == null || _slots.Length == 0) return;

            Vector3 delta = endWorld - muzzleWorld;
            float fullDist = delta.magnitude;
            if (fullDist < 0.6f) return;

            Vector3 dir = delta / fullDist;

            // Start downrange away from camera lens so tracers never visually obstruct the crosshair
            float skipStart = Mathf.Min(2.0f, fullDist * 0.22f);
            Vector3 startPos = muzzleWorld + dir * skipStart;
            float travelTotal = Mathf.Max(0.2f, fullDist - skipStart);

            ref TracerSlot slot = ref _slots[_nextIndex];
            _nextIndex = (_nextIndex + 1) % _slots.Length;

            slot.Origin = startPos;
            slot.Direction = dir;
            slot.TotalDist = travelTotal;
            slot.TravelDist = 0f;
            slot.Speed = Mathf.Max(220f, travelTotal / 0.052f); // Crisp ~50ms zip across the range
            slot.StreakLength = Mathf.Min(2.2f, travelTotal * 0.42f);
            slot.StreakAlpha = emphasizeMovingError ? 0.62f : 0.42f;
            slot.BaseColor = color;
            slot.ActiveStreak = TracersEnabled;

            if (TracersEnabled)
            {
                slot.Line.endWidth = emphasizeMovingError ? 0.0052f : 0.0038f;
                slot.Line.startWidth = 0.0012f;
                slot.Line.SetPosition(0, startPos);
                slot.Line.SetPosition(1, startPos + dir * Mathf.Min(0.4f, travelTotal));
                slot.Line.startColor = new Color(color.r, color.g, color.b, 0.05f);
                slot.Line.endColor = new Color(color.r, color.g, color.b, slot.StreakAlpha);
                slot.Line.enabled = true;
            }
            else
            {
                slot.Line.enabled = false;
            }

            if (showImpactDot)
            {
                slot.ImpactDot.transform.position = endWorld - dir * 0.015f;
                slot.ImpactDot.SetActive(true);
                slot.ImpactRemainingSec = 0.28f;
            }
            else
            {
                slot.ImpactDot.SetActive(false);
                slot.ImpactRemainingSec = 0f;
            }
        }

        private void Update()
        {
            if (_slots == null) return;
            float dt = Time.unscaledDeltaTime;

            for (int i = 0; i < _slots.Length; i++)
            {
                ref TracerSlot s = ref _slots[i];

                if (s.ActiveStreak)
                {
                    s.TravelDist += s.Speed * dt;
                    float head = Mathf.Min(s.TravelDist, s.TotalDist);
                    float tail = Mathf.Max(0f, s.TravelDist - s.StreakLength);

                    if (tail >= s.TotalDist)
                    {
                        s.ActiveStreak = false;
                        s.Line.enabled = false;
                    }
                    else
                    {
                        s.Line.SetPosition(0, s.Origin + s.Direction * tail);
                        s.Line.SetPosition(1, s.Origin + s.Direction * head);
                        float fade = 1f - Mathf.Clamp01(tail / Mathf.Max(0.1f, s.TotalDist));
                        Color c = s.BaseColor;
                        s.Line.startColor = new Color(c.r, c.g, c.b, 0.04f * fade);
                        s.Line.endColor = new Color(c.r, c.g, c.b, s.StreakAlpha * fade);
                    }
                }

                if (s.ImpactRemainingSec > 0f)
                {
                    s.ImpactRemainingSec -= dt;
                    if (s.ImpactRemainingSec <= 0f)
                    {
                        s.ImpactDot.SetActive(false);
                    }
                }
            }
        }
    }
}
