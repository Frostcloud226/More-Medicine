using System.Collections.Generic;
using more_medicine.Items.Lumara;
using UnityEngine;

namespace more_medicine.Items.FirstAid
{
    /// <summary>
    /// 活性炭结算：在自己的 60 秒窗口内，从摄入记录里按来源系数「吸附」固定预算的 sickness，
    /// 并顺带清掉一部分口服药物过量。数值全部来自 docs/设计稿件区/活性炭设计.md（§4 效果规则 / §5.2 常量）。
    ///
    /// 与洗胃机的分工：洗胃机把记录一次性消费掉（DrainActive），活性炭只读快照（ActiveRecords）
    /// 并把吸附量写回 record.charcoalAdsorbed——这样同一批残留不会被「炭吸一遍、再洗一遍」双份收益。
    /// </summary>
    public static class ActivatedCarbonRules
    {
        /// <summary>本物品自己的有效窗口（设计稿 §4.3：与洗胃机的 600 秒记录窗口无关）。</summary>
        public const float WindowSeconds = 60f;

        /// <summary>每包吸附预算（sickness 点，设计稿 §4.3：固定预算而非百分比清空）。</summary>
        public const float DoseSicknessBudget = 30f;

        /// <summary>口服过量清除比例（设计稿 §4.5：0.6 让炭严格弱于洗胃机的清零）。</summary>
        public const float OralOverdoseFactor = 0.6f;

        /// <summary>氯仿吸附系数（设计稿 §4.4：有机溶剂只能部分吸附）。</summary>
        public const float ChloroformFactor = 0.5f;

        /// <summary>白吃一包的恶心惩罚（设计稿 §4.6：不是零成本）。</summary>
        public const float WastedSickness = 2f;

        /// <summary>不能口服给药的意识门槛（设计稿 §4.1：误吸风险，不通过则不消耗）。</summary>
        public const float UnconsciousThreshold = 55f;

        public sealed class CarbonResult
        {
            /// <summary>提示词条键（lang.other）。</summary>
            public string messageKey;

            /// <summary>清除点数；-1 表示词条不含 &lt;&gt; 占位符。</summary>
            public int amount = -1;

            /// <summary>追加「吸附了一部分口服药物过量」提示行。</summary>
            public bool appendOverdoseNote;

            /// <summary>追加腐蚀性警告行（记录本身吸不了，只提醒）。</summary>
            public bool aggravateCaustic;

            /// <summary>追加碳氢化合物警告行。</summary>
            public bool aggravateHydrocarbon;
        }

        /// <summary>
        /// 活性炭结算。调用前一包已经消耗（设计稿 §4.2：只要前置检查通过就消耗）。
        /// 记录不消费——吃完炭还能洗胃。
        /// </summary>
        public static CarbonResult Settle(Body body)
        {
            float now = Time.time;
            GastricIngestionTracker tracker = GastricIngestionTracker.Get(body);
            List<IngestionRecord> all = tracker != null
                ? tracker.ActiveRecords(now)
                : new List<IngestionRecord>();

            // 摄入记录本身是 10 分钟窗口，这里再按本物品的 60 秒窗口切一刀（设计稿 §4.3）。
            var inWindow = new List<IngestionRecord>();
            bool hasOutOfWindow = false;
            foreach (IngestionRecord record in all)
            {
                if (now - record.time <= WindowSeconds)
                {
                    inWindow.Add(record);
                }
                else
                {
                    hasOutOfWindow = true;
                }
            }

            // 窗口内记录的禁忌 / 不可吸附标记（设计稿 §4.4）。
            bool caustic = false;
            bool hydrocarbon = false;
            bool metal = false;
            bool alcohol = false;
            bool radiation = false;
            foreach (IngestionRecord record in inWindow)
            {
                caustic |= record.caustic;
                hydrocarbon |= record.hydrocarbon;
                metal |= record.metal;
                alcohol |= record.alcohol;
                radiation |= record.radioactive;
            }

            // 吸附预算按记录顺序分配；charcoalAdsorbed 记在记录上，
            // 单条记录的容量上限是 factor × sicknessDelta，防止无限刷炭吸干一切。
            float budget = DoseSicknessBudget;
            float taken = 0f;
            foreach (IngestionRecord record in inWindow)
            {
                float factor = AdsorbFactor(record);
                float capacity = Mathf.Max(0f, factor * record.sicknessDelta - record.charcoalAdsorbed);
                if (capacity <= 0f)
                {
                    continue;
                }

                float take = Mathf.Min(capacity, budget);
                record.charcoalAdsorbed += take;
                budget -= take;
                taken += take;
                if (budget <= 0f)
                {
                    break;
                }
            }

            // 判据用 oralDrug 记录：overdoseIndex 只在注射 / 定时 op 里涨，
            // 喝下瞬间的快照差值恒为 0，与洗胃机保持同一判据（设计稿 §4.5）。
            // 只清口服来源——注射过量不产生记录，天然清不到。
            bool oralDrugRecent = inWindow.Exists(r => r.oralDrug);
            int overdoseCleared = 0;
            if (oralDrugRecent && body.overdoseIndex > 0)
            {
                // Max(1, ...)：overdoseIndex == 1 时也要真清掉一点，不依赖 round(0.6) 的巧合。
                overdoseCleared = Mathf.Min(
                    body.overdoseIndex,
                    Mathf.Max(1, Mathf.RoundToInt(body.overdoseIndex * OralOverdoseFactor)));
                body.overdoseIndex -= overdoseCleared;
            }

            var result = new CarbonResult
            {
                appendOverdoseNote = overdoseCleared > 0,
                aggravateCaustic = caustic,
                aggravateHydrocarbon = hydrocarbon,
            };

            if (taken > 0f)
            {
                body.sicknessAmount = Mathf.Max(0f, body.sicknessAmount - taken);
                result.messageKey = "activated_carbon_done";
                // Max(1, ...)：吞下止痛药这类只涨过量不涨 sickness 的记录会造出
                // sicknessDelta ≈ 0 的摄入，取整后不能显示「吸附了约 0 点」。
                result.amount = Mathf.Max(1, Mathf.RoundToInt(taken));
                return result;
            }

            // 只清了过量、没吸到 sickness（如口服药记录 sicknessDelta 为 0）：
            // 这包算「做成了事」，主提示直接报过量，不进白吃分支、不扣恶心。
            if (overdoseCleared > 0)
            {
                result.messageKey = "activated_carbon_overdose";
                return result;
            }

            // —— 一条都没吸到、也没清到过量（设计稿 §4.6 / §4.7 优先级）——
            if (inWindow.Count == 0)
            {
                if (hasOutOfWindow)
                {
                    // 毒物已吸收：消耗了但不加惩罚。
                    result.messageKey = "activated_carbon_too_late";
                    return result;
                }

                // 窗口内外都没有记录：白吃，添点恶心。
                body.sicknessAmount += WastedSickness;
                result.messageKey = "activated_carbon_nothing";
                return result;
            }

            // 窗口内有记录但全部不可吸附：按腐蚀性 → 油 → 重金属 → 酒精 → 辐射给解释，不加惩罚。
            if (caustic)
            {
                result.messageKey = "activated_carbon_caustic";
            }
            else if (hydrocarbon)
            {
                result.messageKey = "activated_carbon_hydrocarbon";
            }
            else if (metal)
            {
                result.messageKey = "activated_carbon_metal";
            }
            else if (alcohol)
            {
                result.messageKey = "activated_carbon_alcohol";
            }
            else if (radiation)
            {
                result.messageKey = "activated_carbon_radiation";
            }
            else
            {
                // 有记录、也都能吸，但已被先前几包吸干：同样是白吃一包。
                body.sicknessAmount += WastedSickness;
                result.messageKey = "activated_carbon_nothing";
            }

            return result;
        }

        /// <summary>单条记录的吸附系数（设计稿 §4.4 来源差异表）。</summary>
        private static float AdsorbFactor(IngestionRecord record)
        {
            // 重金属 / 酒精 / 辐射 / 腐蚀性 / 油：活性炭的业务范围之外。
            if (record.metal || record.alcohol || record.radioactive || record.caustic || record.hydrocarbon)
            {
                return 0f;
            }

            if (record.chloroform)
            {
                return ChloroformFactor;
            }

            // 霉菌 / 变质食物 / 脏水 / 口服药物等有机毒：主力场景。
            return 1f;
        }
    }
}
