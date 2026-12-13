using UnityEngine;
using UnityEngine.UI;

namespace more_medicine.UI
{
    public enum MonitorWaveKind
    {
        Ecg,
        Pleth,
        Respiratory,
    }

    /// <summary>
    /// 监护仪的单条滚动波形。三种信号共用同一套顶点绘制：
    /// ECG 直接复用游戏 <see cref="Body.GetECGHeight"/>，
    /// 血氧脉搏波和呼吸波分别由 <see cref="PlethWaveGenerator"/>
    /// 与 <see cref="RespirationWaveGenerator"/> 采样。
    /// 不依赖原版 ECGVisualizer，也不需要预制体或贴图。
    /// </summary>
    public sealed class MonitorWaveGraphic : MaskableGraphic
    {
        public MonitorWaveKind Kind = MonitorWaveKind.Ecg;
        public float SampleInterval = 0.028f;
        public int MaxSamples = 300;
        public Color32 TraceColor = new Color32(70, 255, 120, 255);
        public float TraceThickness = 1.6f;
        public float VerticalMargin = 5f;
        public float AmplitudeScale = 0.9f;
        public float GlowStrength = 0.18f;
        public float GlowWidth = 3.2f;

        private readonly PlethWaveGenerator pleth = new PlethWaveGenerator();
        private readonly RespirationWaveGenerator respiration = new RespirationWaveGenerator();

        private float[] samples;
        private int head;
        private int count;
        private float sampleTimer;
        private Body body;

        protected override void Awake()
        {
            base.Awake();
            samples = new float[Mathf.Max(2, MaxSamples)];
            raycastTarget = false;
            color = Color.white;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            ResetTrace();
        }

        private void Update()
        {
            Body current = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            if (current != body)
            {
                body = current;
                ResetTrace();
            }

            if (body == null || samples == null)
            {
                return;
            }

            float interval = Mathf.Max(0.005f, SampleInterval);
            sampleTimer += Time.unscaledDeltaTime;
            int guard = 0;
            bool dirty = false;
            while (sampleTimer >= interval && guard++ < 8)
            {
                sampleTimer -= interval;
                samples[head] = SampleSignal(interval);
                head = (head + 1) % samples.Length;
                if (count < samples.Length)
                {
                    count++;
                }

                dirty = true;
            }

            if (dirty)
            {
                SetVerticesDirty();
            }
        }

        public void ResetTrace()
        {
            head = 0;
            count = 0;
            sampleTimer = 0f;
            pleth.Reset();
            respiration.Reset();
            SetVerticesDirty();
        }

        private float SampleSignal(float dt)
        {
            switch (Kind)
            {
                case MonitorWaveKind.Pleth:
                    return pleth.Sample(body, dt);
                case MonitorWaveKind.Respiratory:
                    return respiration.Sample(body, dt);
                default:
                    // 心电直接复用游戏原版的身体曲线。
                    return body.GetECGHeight(0f);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            if (rect.width <= 1f || rect.height <= 1f || samples == null || count < 2)
            {
                return;
            }

            float step = Mathf.Max(0.01f, (rect.width - 8f) / Mathf.Max(1, samples.Length - 1));
            float margin = Mathf.Min(VerticalMargin, rect.height * 0.2f);
            float yMin = rect.yMin + margin;
            float yMax = rect.yMax - margin;

            Color32 glow = TraceColor;
            glow.a = (byte)Mathf.Clamp(TraceColor.a * GlowStrength, 0f, 255f);

            // 先画整条辉光，再画主线，避免后一段的辉光压住前一段的实线。
            DrawTrace(vh, rect, step, yMin, yMax, glow, TraceThickness * GlowWidth);
            DrawTrace(vh, rect, step, yMin, yMax, TraceColor, TraceThickness);
        }

        private void DrawTrace(
            VertexHelper vh,
            Rect rect,
            float step,
            float yMin,
            float yMax,
            Color32 color,
            float thickness)
        {
            Vector2 previous = default;
            for (int i = 0; i < count; i++)
            {
                int index = (head - count + i + samples.Length * 2) % samples.Length;
                float value = Mathf.Clamp(samples[index] * AmplitudeScale, -1f, 1f);
                Vector2 point = new Vector2(
                    rect.xMax - 4f - (count - 1 - i) * step,
                    Mathf.Lerp(yMin, yMax, (value + 1f) * 0.5f));

                if (i > 0)
                {
                    AddLine(vh, previous, point, thickness, color);
                }

                previous = point;
            }
        }

        private static void AddLine(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color32 color)
        {
            Vector2 direction = b - a;
            float length = direction.magnitude;
            if (length < 0.001f)
            {
                return;
            }

            Vector2 normal = new Vector2(-direction.y, direction.x) / length * (thickness * 0.5f);
            int start = vh.currentVertCount;
            AddVert(vh, a - normal, color);
            AddVert(vh, a + normal, color);
            AddVert(vh, b + normal, color);
            AddVert(vh, b - normal, color);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }

        private static void AddVert(VertexHelper vh, Vector2 position, Color32 color)
        {
            UIVertex vertex = UIVertex.simpleVert;
            vertex.color = color;
            vertex.position = position;
            vh.AddVert(vertex);
        }
    }
}
