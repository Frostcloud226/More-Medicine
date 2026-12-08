using UnityEngine;

namespace more_medicine.Items.Hemostasis
{
    /// <summary>
    /// 肝素药液的抗凝状态，挂在 Body 上逐帧结算。
    ///
    /// 单次注射按剂量换算（设计值：25 mL → −25 粘稠 / 每肢 +9 出血；
    /// 50 mL → −40 粘稠 / 每肢 +15 出血），在 60 秒内均匀施加：
    /// - bloodViscosity 持续下降（每剂最多 −40）；粘稠度降到 50 以下时，
    ///   原版的半秒结算会自动清除肺栓塞；
    /// - 全肢体 bleedAmount 持续上升（每剂最多 +15），作为抗凝的出血代价；
    /// - 不直接清除肺栓塞、也不直接加中风，交给原版字段与判定。
    ///
    /// 同一身体重复注射会累加剩余量并刷新 60 秒时钟。
    /// </summary>
    public sealed class HeparinEffect : MonoBehaviour
    {
        public const float DurationSeconds = 60f;
        public const float MaxViscosityDrop = 40f;
        public const float MaxLimbBleedGain = 15f;

        /// <summary>每 mL 的粘稠度降幅（25 mL → 25）。</summary>
        public const float ViscosityPerMl = 1f;

        /// <summary>每 mL 给每条肢体增加的出血量（25 mL → 9，50 mL 封顶 15）。</summary>
        public const float LimbBleedPerMl = 0.36f;

        private Body body;
        private float left;
        private float viscosityLeft;
        private float limbBleedLeft;

        private void Awake()
        {
            body = GetComponent<Body>();
        }

        public static void Apply(Body body, float ml)
        {
            if (body == null || !body.alive || ml <= 0f)
            {
                return;
            }

            if (!body.TryGetComponent(out HeparinEffect effect))
            {
                effect = body.gameObject.AddComponent<HeparinEffect>();
            }

            effect.enabled = true;
            effect.AddDose(ml);
        }

        private void AddDose(float ml)
        {
            float dose = Mathf.Clamp(ml, 0f, 100f);
            viscosityLeft = Mathf.Min(MaxViscosityDrop, viscosityLeft + dose * ViscosityPerMl);
            limbBleedLeft = Mathf.Min(MaxLimbBleedGain, limbBleedLeft + dose * LimbBleedPerMl);
            left = DurationSeconds;
            Plugin.Log?.LogInfo($"heparin: dose {dose:0.#} mL (viscosity -{viscosityLeft:0.#}, bleed +{limbBleedLeft:0.#}/limb)");
        }

        private void LateUpdate()
        {
            if (body == null)
            {
                return;
            }

            if (!body.alive)
            {
                enabled = false;
                return;
            }

            if (left <= 0f && viscosityLeft <= 0f && limbBleedLeft <= 0f)
            {
                enabled = false;
                return;
            }

            float dt = Time.deltaTime;
            float step = Mathf.Min(dt, Mathf.Max(left, 0f));

            // 按剩余时间均摊，重复注射时不会瞬间把剩余量一次性倾泻。
            float viscosityStep = left > 0f ? viscosityLeft * step / left : viscosityLeft;
            float bleedStep = left > 0f ? limbBleedLeft * step / left : limbBleedLeft;

            body.bloodViscosity = Mathf.Max(-100f, body.bloodViscosity - viscosityStep);
            foreach (Limb limb in body.limbs)
            {
                // 已愈合的肢体（skinHealth 100）会被原版夹回 0，只会加重有伤口的肢体。
                limb.bleedAmount = Mathf.Min(100f, limb.bleedAmount + bleedStep);
            }

            viscosityLeft = Mathf.Max(0f, viscosityLeft - viscosityStep);
            limbBleedLeft = Mathf.Max(0f, limbBleedLeft - bleedStep);
            left = Mathf.Max(0f, left - dt);
        }
    }
}
