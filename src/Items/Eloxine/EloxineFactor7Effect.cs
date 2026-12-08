using UnityEngine;

namespace more_medicine.Items.Eloxine
{
    /// <summary>
    /// Eloxine重组凝血因子Ⅶ注射笔药效，挂在 Body 上：
    /// <list type="bullet">
    /// <item><b>内出血主适应症</b>：任意部位注射，约 30s 把 <c>internalBleeding</c> 压到轻微档（≤5）。</item>
    /// <item><b>外出血次适应症</b>：必须扎在出血肢体，约 50s 把该肢体重度出血压到轻度。</item>
    /// <item><b>误用</b>：没有内出血、或外出血扎错部位 → 粘稠大增 + 中风风险大增。</item>
    /// </list>
    /// 定位是稀缺的「大型内出血快速控制」底牌，外出血只是有限附带收益。
    /// </summary>
    public class EloxineFactor7Effect : MonoBehaviour
    {
        /// <summary>内出血：从注射时水平压到轻微档所需秒数。</summary>
        public const float InternalControlSeconds = 30f;

        /// <summary>外出血：从注射时水平压到轻度档所需秒数。</summary>
        public const float ExternalControlSeconds = 50f;

        /// <summary>轻微内出血目标（Moodle 阈值以上一点即可，压到 5 视为控制）。</summary>
        public const float MildInternalBleeding = 5f;

        /// <summary>轻度外出血目标（WoundView：≤3.75 为最轻档图标）。</summary>
        public const float LightBleedAmount = 3.75f;

        /// <summary>内出血适应症阈值（&gt;5 才算有内出血）。</summary>
        public const float InternalIndication = 5f;

        /// <summary>外出血适应症阈值（该肢有可见出血才值得扎）。</summary>
        public const float ExternalIndication = 3.75f;

        private Body body;
        private float internalLeft;
        private float internalStart;
        private float externalLeft;
        private float externalStart;
        private Limb externalLimb;

        /// <summary>成功控制内出血：粘稠 +1.25（按 potency 缩放）。</summary>
        public const float InternalViscosityGain = 1.25f;

        /// <summary>外出血对症（有限收益）：粘稠略增。</summary>
        public const float ExternalViscosityGain = 1f;

        /// <summary>误用：粘稠 +2.25。</summary>
        public const float MisuseViscosityGain = 2.25f;

        /// <summary>误用：中风进度大幅上抬（从 0 起即可逼近/越过 Moodle 线）。</summary>
        public const float MisuseStrokeGain = 60f;

        public static void Apply(Body body, Limb limb, float potency)
        {
            if (body == null || !body.alive || limb == null)
            {
                return;
            }

            if (!body.TryGetComponent(out EloxineFactor7Effect effect))
            {
                effect = body.gameObject.AddComponent<EloxineFactor7Effect>();
            }

            effect.Dose(limb, Mathf.Clamp(potency, 0.35f, 1f));
        }

        private void Awake()
        {
            body = GetComponent<Body>();
        }

        private void Dose(Limb limb, float potency)
        {
            if (body == null)
            {
                return;
            }

            bool hasInternal = body.internalBleeding > InternalIndication;
            bool hasExternalHere = limb != null && limb.bleedAmount > ExternalIndication;

            if (hasInternal)
            {
                // 主适应症：任意部位 → 30s 压到轻微内出血。
                body.bloodViscosity += InternalViscosityGain * potency;
                StartInternalControl(potency);

                // 扎对出血肢体时顺带处理该处外出血（有限附带，不改变主路径）。
                if (hasExternalHere)
                {
                    StartExternalControl(limb, potency);
                }
            }
            else if (hasExternalHere)
            {
                // 次适应症：只对该肢体的外出血有效，50s 重度 → 轻度。
                body.bloodViscosity += ExternalViscosityGain * potency;
                StartExternalControl(limb, potency);
            }
            else
            {
                // 误用：没内出血还扎，或外出血扎错地方（当前肢体无可见出血）。
                body.bloodViscosity += MisuseViscosityGain * potency;
                body.strokeAmount = Mathf.Min(100f, body.strokeAmount + MisuseStrokeGain * potency);
                body.sicknessAmount += 4f * potency;
            }

            Plugin.Log?.LogDebug(
                $"eloxine_factor7 dose internal={hasInternal} ext={hasExternalHere} " +
                $"ib={body.internalBleeding:0.#} viscosity={body.bloodViscosity:0.#} stroke={body.strokeAmount:0.#}");
        }

        private void StartInternalControl(float potency)
        {
            internalStart = Mathf.Max(body.internalBleeding, MildInternalBleeding);
            // 略快于标称 30s：高 potency 压得更干脆，低 potency 稍慢。
            internalLeft = InternalControlSeconds * Mathf.Lerp(1.15f, 1f, potency);
            if (internalLeft <= 0f)
            {
                body.internalBleeding = MildInternalBleeding;
                internalLeft = 0f;
            }
        }

        private void StartExternalControl(Limb limb, float potency)
        {
            externalLimb = limb;
            externalStart = Mathf.Max(limb.bleedAmount, LightBleedAmount);
            externalLeft = ExternalControlSeconds * Mathf.Lerp(1.15f, 1f, potency);
            if (externalLeft <= 0f)
            {
                limb.bleedAmount = LightBleedAmount;
                externalLeft = 0f;
            }
        }

        private void Update()
        {
            if (body == null || !body.alive)
            {
                Destroy(this);
                return;
            }

            if (internalLeft > 0f)
            {
                internalLeft -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(internalLeft / InternalControlSeconds);
                // 缓出：前段压得快，后段收尾到轻微档。
                float eased = 1f - (1f - t) * (1f - t);
                body.internalBleeding = Mathf.Lerp(internalStart, MildInternalBleeding, eased);
                if (internalLeft <= 0f)
                {
                    body.internalBleeding = Mathf.Min(body.internalBleeding, MildInternalBleeding);
                    internalLeft = 0f;
                }
            }

            if (externalLeft > 0f)
            {
                if (externalLimb == null || !externalLimb.gameObject.activeInHierarchy)
                {
                    externalLimb = null;
                    externalLeft = 0f;
                }
                else
                {
                    externalLeft -= Time.deltaTime;
                    float t = 1f - Mathf.Clamp01(externalLeft / ExternalControlSeconds);
                    float eased = 1f - (1f - t) * (1f - t);
                    externalLimb.bleedAmount = Mathf.Lerp(externalStart, LightBleedAmount, eased);
                    if (externalLeft <= 0f)
                    {
                        externalLimb.bleedAmount = Mathf.Min(externalLimb.bleedAmount, LightBleedAmount);
                        externalLeft = 0f;
                        externalLimb = null;
                    }
                }
            }

            if (internalLeft <= 0f && externalLeft <= 0f)
            {
                Destroy(this);
            }
        }
    }
}
