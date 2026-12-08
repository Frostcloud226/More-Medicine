using UnityEngine;

namespace more_medicine.Items.Eloxine
{
    /// <summary>
    /// Eloxine盐酸纳洛酮应急注射笔的药效。挂在 Body 上：
    /// 注射瞬间打一发强效拮抗（拉高 <c>antagonistAmount</c>、直接削减体内阿片），
    /// 随后交给游戏原生 <see cref="Painkillers"/> 继续按秒清除。
    ///
    /// 情景判断（医学常识 → 游戏数值）：
    /// <list type="bullet">
    /// <item><b>阿片过量</b>（接收值高、意识被压）：抢救成功——快速把接收值拉回安全区。</item>
    /// <item><b>耐受者 / 非过量</b>：阿片被强行清掉但耐受还在 → 戒断反跳（不适、疼痛、幸福下降）。</item>
    /// <item><b>体内几乎没有阿片</b>：白打一针，只留下恶心等副作用。</item>
    /// <item><b>拮抗剂仍在起效时再打</b>：收益极低（redose 窗口）。</item>
    /// </list>
    /// </summary>
    public class EloxineNaloxoneEffect : MonoBehaviour
    {
        /// <summary>拮抗剂持续期内再打第二针：收益按此比例打折。</summary>
        public const float RedoseWindowSeconds = 40f;

        private Body body;
        private float redoseLeft;
        private int doses;

        /// <summary>保留接口：当前无“整支作废”禁打位；若日后恢复肌肉腐蚀惩罚可再挂。</summary>
        public static void ApplyMuscleDrain(Limb limb, float seconds)
        {
            if (limb == null || limb.body == null || !limb.body.alive)
            {
                return;
            }

            // 复用肾上腺素笔的排水组件：只关心“按秒扣肌肉”，不关心窗口逻辑。
            EloxineEffect.ApplyMuscleDrain(limb, seconds);
        }

        public static void Apply(Body body, float naloxoneMl, float potencyMult)
        {
            if (body == null || !body.alive)
            {
                return;
            }

            if (!body.TryGetComponent(out EloxineNaloxoneEffect effect))
            {
                effect = body.gameObject.AddComponent<EloxineNaloxoneEffect>();
            }

            effect.Dose(naloxoneMl, potencyMult);
        }

        private void Awake()
        {
            body = GetComponent<Body>();
        }

        private void Dose(float naloxoneMl, float potencyMult)
        {
            if (body == null)
            {
                return;
            }

            Painkillers pk = body.GetComponent<Painkillers>();
            if (pk == null)
            {
                pk = body.gameObject.AddComponent<Painkillers>();
            }

            float beforeAmount = pk.opiateAmount;
            float beforeReception = pk.actualOpiateReception;
            float beforeTolerance = pk.opiateTolerance;

            // 浓度按笔内纳洛酮毫升数折算（满支 NaloxoneMl → 1.0）。
            float dose = Mathf.Clamp01(naloxoneMl / EloxineNaloxoneItem.NaloxoneMl) * Mathf.Clamp(potencyMult, 0.35f, 1f);

            bool redosing = redoseLeft > 0f;
            doses++;

            // —— 拮抗爆发 ——
            // 原生液体：1 mL 纳洛酮 → antagonistAmount +0.5（100 mL 注射器才 +50）。
            // 应急笔是浓缩剂量：满支额外 +40 量级，足够按 8/s 连清约 40 秒。
            float antagonistBurst = 40f * dose;
            if (redosing)
            {
                antagonistBurst *= 0.35f;
            }

            pk.antagonistAmount += antagonistBurst;

            // 即时削减体内阿片：过量抢救不能只等 antagonist 每秒 8 点慢慢排。
            float clear = 30f * dose;
            if (redosing)
            {
                clear *= 0.4f;
            }

            pk.opiateAmount = Mathf.Max(0f, pk.opiateAmount - clear);

            // —— 情景分支 ——
            bool wasOverdose = beforeReception >= 25f;
            bool hasOpiates = beforeAmount >= 8f || beforeReception >= 10f;
            bool chronic = beforeTolerance >= 30f;

            if (wasOverdose)
            {
                // 抢救：把接收值从过量区硬拉回来（不等 5/s 的自然 MoveTowards）。
                float pull = 45f * dose;
                pk.actualOpiateReception = Mathf.Max(
                    pk.opiateAmount - pk.opiateTolerance,
                    pk.actualOpiateReception - pull);

                // 过量症状缓解：恶心回落；意识若被阿片压住，抬一点。
                body.sicknessAmount = Mathf.Max(0f, body.sicknessAmount - 18f * dose);
                if (body.consciousness < 55f)
                {
                    body.consciousness = Mathf.Min(100f, body.consciousness + 22f * dose);
                }

                // 抢救后短暂虚弱（真实急救后常有一段“腿软”）。
                body.stamina = Mathf.Max(0f, body.stamina - 10f * dose);
            }
            else if (!hasOpiates)
            {
                // 白打：没有阿片可拮抗，纯副作用。
                body.sicknessAmount += 10f * dose;
                body.happiness -= 4f * dose;
                foreach (Limb limb in body.limbs)
                {
                    limb.pain = Mathf.Min(100f, limb.pain + 4f * dose);
                }
            }
            else
            {
                // 非过量但体内有阿片 / 耐受者：强行清除 → 戒断反跳。
                // 接收值 = 阿片 − 耐受；阿片被砍而耐受还在，会快速掉到负区（游戏原生戒断）。
                body.sicknessAmount += 12f * dose;
                body.happiness -= 10f * dose;
                body.stamina = Mathf.Max(0f, body.stamina - 12f * dose);
                foreach (Limb limb in body.limbs)
                {
                    limb.pain = Mathf.Min(100f, limb.pain + 7f * dose);
                }

                if (chronic)
                {
                    // 高耐受：更凶的急性戒断（游戏在接收值 < −34 时会强制室颤，这里只加不适、不直接推死）。
                    body.sicknessAmount += 8f * dose;
                    body.happiness -= 6f * dose;
                }
            }

            // 纳洛酮本身常见一过性恶心。
            body.sicknessAmount += 4f;

            redoseLeft = RedoseWindowSeconds;

            Plugin.Log?.LogDebug(
                $"eloxine_naloxone dose#{doses} ml={naloxoneMl:0.#} mult={potencyMult:0.##} " +
                $"od={wasOverdose} chronic={chronic} redose={redosing} " +
                $"amount {beforeAmount:0.#}->{pk.opiateAmount:0.#} " +
                $"recv {beforeReception:0.#}->{pk.actualOpiateReception:0.#} " +
                $"ant={pk.antagonistAmount:0.#}");
        }

        private void Update()
        {
            if (body == null)
            {
                return;
            }

            if (!body.alive)
            {
                Destroy(this);
                return;
            }

            if (redoseLeft > 0f)
            {
                redoseLeft -= Time.deltaTime;
            }
        }
    }
}
