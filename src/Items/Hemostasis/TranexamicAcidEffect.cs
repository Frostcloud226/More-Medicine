using UnityEngine;

namespace more_medicine.Items.Hemostasis
{
    /// <summary>
    /// 氨甲环酸（TXA）的抗纤溶状态，挂在 Body 上逐帧结算。
    ///
    /// 单次给药按剂量换算（设计值：50 mL → 30 秒内 −15 内出血、每肢 −6 出血），
    /// 在 30 秒内均匀施加：
    /// - internalBleeding 持续下降（每剂最多 −15）；
    /// - 全肢体 bleedAmount 持续下降（每剂每肢最多 −6）；
    /// - **不增加 bloodViscosity**，因此不会像促凝剂/因子Ⅶ那样带来高粘稠与中风代价。
    ///
    /// 禁忌：已有肺栓塞（hasPulmonaryEmbolism）或 bloodViscosity &gt; 70 时给药，
    /// 药效作废并 strokeAmount += 10 —— 把「越早越好」做成真正的用药判断。
    ///
    /// 同一身体重复给药会累加剩余量并刷新 30 秒时钟。
    /// </summary>
    public sealed class TranexamicAcidEffect : MonoBehaviour
    {
        public const float DurationSeconds = 30f;
        public const float MaxInternalDrop = 15f;
        public const float MaxLimbBleedDrop = 6f;

        /// <summary>每 mL 的内出血降幅（50 mL → 15）。</summary>
        public const float InternalDropPerMl = 0.3f;

        /// <summary>每 mL 给每条肢体减少的出血量（50 mL → 每肢 6）。</summary>
        public const float LimbBleedDropPerMl = 0.12f;

        /// <summary>禁忌时增加的中风风险。</summary>
        public const float ContraindicationStroke = 10f;

        private Body body;
        private float left;
        private float internalLeft;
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

            // 已形成血栓 / 高粘稠：TXA 会加重血栓，药效直接作废。
            if (body.hasPulmonaryEmbolism || body.bloodViscosity > 70f)
            {
                body.strokeAmount += ContraindicationStroke;
                body.sicknessAmount += 4f;
                Plugin.Log?.LogInfo("txa: contraindicated (PE / viscosity > 70) -> stroke risk");
                return;
            }

            if (!body.TryGetComponent(out TranexamicAcidEffect effect))
            {
                effect = body.gameObject.AddComponent<TranexamicAcidEffect>();
            }

            effect.enabled = true;
            effect.AddDose(ml);
        }

        private void AddDose(float ml)
        {
            float dose = Mathf.Clamp(ml, 0f, 100f);
            internalLeft = Mathf.Min(MaxInternalDrop, internalLeft + dose * InternalDropPerMl);
            limbBleedLeft = Mathf.Min(MaxLimbBleedDrop, limbBleedLeft + dose * LimbBleedDropPerMl);
            left = DurationSeconds;
            Plugin.Log?.LogInfo($"txa: dose {dose:0.#} mL (internal -{internalLeft:0.#}, limb -{limbBleedLeft:0.#}/limb)");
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

            if (left <= 0f && internalLeft <= 0f && limbBleedLeft <= 0f)
            {
                enabled = false;
                return;
            }

            float dt = Time.deltaTime;
            float step = Mathf.Min(dt, Mathf.Max(left, 0f));

            float internalStep = left > 0f ? internalLeft * step / left : internalLeft;
            float bleedStep = left > 0f ? limbBleedLeft * step / left : limbBleedLeft;

            body.internalBleeding = Mathf.Max(0f, body.internalBleeding - internalStep);
            foreach (Limb limb in body.limbs)
            {
                limb.bleedAmount = Mathf.Max(0f, limb.bleedAmount - bleedStep);
            }

            internalLeft = Mathf.Max(0f, internalLeft - internalStep);
            limbBleedLeft = Mathf.Max(0f, limbBleedLeft - bleedStep);
            left = Mathf.Max(0f, left - dt);
        }
    }
}
