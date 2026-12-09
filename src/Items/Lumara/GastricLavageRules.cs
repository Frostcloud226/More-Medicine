using System.Collections.Generic;
using UnityEngine;

namespace more_medicine.Items.Lumara
{
    /// <summary>
    /// 洗胃结算：只清「这次误食留在胃里的那部分」，不做全局 sickness 乘算。
    /// 全部数值来自 docs/设计稿件区/便携洗胃机设计.md（§3 规格 / §4 清除范围 /
    /// §5 时间窗 / §6 禁忌 / §9 平衡）。
    /// </summary>
    internal static class GastricLavageRules
    {
        /// <summary>中型电池容量（BatteryItem.Medium 的 maxCharge）。</summary>
        public const float MediumBatteryCapacity = 100f;

        /// <summary>正常洗涤的电量门槛（GetCharge 单位，中电池的 25%）。</summary>
        public const float BatteryThreshold = 25f;

        /// <summary>
        /// 正常洗涤耗电：DrainCharge(0.25) 恒定移除 25 个电量单位
        /// （BatteryItem.DrainCharge 内部 change × 100 = 电量单位），即中电池的 25%。
        /// </summary>
        public const float BatteryDrainNormal = 0.25f;

        /// <summary>使用间隔（设计稿 §8.3：首版即时 + 10 秒冷却）。</summary>
        public const float CooldownSeconds = 10f;

        /// <summary>时间窗内、未触发禁忌时的基础清除上限（设计稿 §5 黄金 60 秒 85%）。</summary>
        public const float NormalCap = 0.85f;

        /// <summary>电量 &lt; 25% 的弱洗上限（设计稿 §6：30% 清除）。</summary>
        public const float WeakCap = 0.30f;

        /// <summary>意识 &lt; 55 时的清除上限（设计稿 §6：50% 清除 + 误吸风险）。</summary>
        public const float UnconsciousCap = 0.50f;

        /// <summary>酒精吸收太快（设计稿 §4.1：30%）。</summary>
        public const float AlcoholCap = 0.30f;

        /// <summary>氯仿·清醒时（设计稿 §4.1：清醒 50% / 昏迷 0%）。</summary>
        public const float ChloroformCap = 0.50f;

        /// <summary>汞延迟脑伤害的救回比例（设计稿 §4.1：50% × 时间系数）。</summary>
        public const float BrainRecoveryFactor = 0.50f;

        /// <summary>插管刺激（设计稿 §4：pain 不清，反而 +8）。</summary>
        public const float IntubationPain = 8f;

        public sealed class LavageResult
        {
            /// <summary>提示词条键（lang.other）。</summary>
            public string messageKey;

            /// <summary>清除百分比；-1 表示词条不含 &lt;&gt; 占位符。</summary>
            public int percent = -1;

            /// <summary>追加「意识不清」提示行。</summary>
            public bool appendUnconsciousNote;
        }

        /// <summary>时间窗衰减（设计稿 §5：85/60/35/15%，对应 timeFactor 1.0/0.7/0.4/0.18）。</summary>
        public static float TimeFactor(float ageSeconds)
        {
            if (ageSeconds <= 60f)
            {
                return 1f;
            }

            if (ageSeconds <= 180f)
            {
                return 0.7f;
            }

            if (ageSeconds <= 300f)
            {
                return 0.4f;
            }

            return 0.18f;
        }

        /// <summary>
        /// 洗胃结算。调用前电量与管路已消耗（设计稿 §6：白洗 / 禁忌也要耗电耗材）。
        /// 结算后记录一次性消费，同一批残留不能被洗第二次。
        /// </summary>
        public static LavageResult Settle(Body body, bool weakBattery)
        {
            GastricIngestionTracker tracker = GastricIngestionTracker.Get(body);
            List<IngestionRecord> active = tracker != null
                ? tracker.DrainActive(Time.time)
                : new List<IngestionRecord>();

            bool caustic = false;
            bool hydrocarbon = false;
            bool oralDrugPresent = false;
            foreach (IngestionRecord record in active)
            {
                caustic |= record.caustic;
                hydrocarbon |= record.hydrocarbon;
                oralDrugPresent |= record.oralDrug || record.overdoseDelta > 0;
            }

            // 禁忌优先（设计稿 §6.1）：腐蚀性 / 碳氢化合物根本不能洗。
            if (caustic)
            {
                AggravateCaustic(body);
                return new LavageResult { messageKey = "gastric_lavage_caustic" };
            }

            if (hydrocarbon)
            {
                AggravateHydrocarbon(body);
                return new LavageResult { messageKey = "gastric_lavage_hydrocarbon" };
            }

            // 没有任何摄入记录（或都是纯水这类无后果摄入）：白洗。
            if (active.Count == 0)
            {
                WastedWash(body);
                return new LavageResult { messageKey = "gastric_lavage_wasted" };
            }

            bool unconscious = body.consciousness < 55f;
            float now = Time.time;
            float cleared = 0f;
            float sicknessDenom = 0f;
            float radiationCleared = 0f;
            float radiationDenom = 0f;
            float brainRecovery = 0f;

            foreach (IngestionRecord record in active)
            {
                float factor = BaseFactor(record);
                if (unconscious)
                {
                    // 昏迷 + 氯仿：0%（气道风险，设计稿 §4.1）；其它情况 50% 上限 + 误吸惩罚。
                    factor = Mathf.Min(factor, record.chloroform ? 0f : UnconsciousCap);
                }

                if (weakBattery)
                {
                    factor = Mathf.Min(factor, WeakCap);
                }

                float timeFactor = TimeFactor(now - record.time);
                // 活性炭已吸附的部分不重复清（charcoalAdsorbed 默认 0 时与改动前完全一致）。
                cleared += Mathf.Max(0f, record.sicknessDelta - record.charcoalAdsorbed) * factor * timeFactor;
                if (record.sicknessDelta > 0f)
                {
                    sicknessDenom += record.sicknessDelta;
                }

                radiationCleared += record.radiationDelta * factor * timeFactor;
                if (record.radiationDelta > 0f)
                {
                    radiationDenom += record.radiationDelta;
                }

                // brainDelta 为负（本应扣掉的脑健康），减去它 = 救回一部分。
                brainRecovery += -record.brainDelta * BrainRecoveryFactor * timeFactor;
            }

            body.sicknessAmount = Mathf.Max(0f, body.sicknessAmount - cleared);
            body.radiationSickness = Mathf.Max(0f, body.radiationSickness - radiationCleared);
            if (brainRecovery > 0f)
            {
                body.brainHealth = Mathf.Min(100f, body.brainHealth + brainRecovery);
            }

            // 只有「喝出来的过量」才清零；注射过量没有口服记录，保持不动（设计稿 §4）。
            if (oralDrugPresent && body.overdoseIndex > 0)
            {
                body.overdoseIndex = 0;
            }

            // 插管刺激（设计稿 §4：pain +8）。
            if (body.limbs != null && body.limbs.Length > 0 && body.limbs[0] != null)
            {
                body.limbs[0].pain += IntubationPain;
            }

            if (unconscious)
            {
                // 误吸风险（设计稿 §6）。
                body.respiratoryRate = Mathf.Max(0f, body.respiratoryRate - 15f);
                body.sicknessAmount += 10f;
            }

            int percent = -1;
            if (sicknessDenom > 0.01f)
            {
                percent = Mathf.RoundToInt(cleared / sicknessDenom * 100f);
            }
            else if (radiationDenom > 0.01f)
            {
                percent = Mathf.RoundToInt(radiationCleared / radiationDenom * 100f);
            }

            string key;
            if (percent < 0)
            {
                key = "gastric_lavage_done_plain";
            }
            else
            {
                key = weakBattery ? "gastric_lavage_done_weak" : "gastric_lavage_done";
            }

            return new LavageResult
            {
                messageKey = key,
                percent = percent,
                appendUnconsciousNote = unconscious,
            };
        }

        /// <summary>单条记录的清除上限（设计稿 §4.1 差异表）。</summary>
        private static float BaseFactor(IngestionRecord record)
        {
            if (record.caustic || record.hydrocarbon)
            {
                return 0f;
            }

            if (record.alcohol)
            {
                return AlcoholCap;
            }

            if (record.chloroform)
            {
                return ChloroformCap;
            }

            return NormalCap;
        }

        /// <summary>腐蚀性摄入：0% 清除 + 二次损伤（设计稿 §6）。</summary>
        private static void AggravateCaustic(Body body)
        {
            body.internalBleeding += 8f;
            body.sicknessAmount += 15f;
            if (body.limbs != null && body.limbs.Length > 0 && body.limbs[0] != null)
            {
                body.limbs[0].pain += 15f;
            }
        }

        /// <summary>碳氢化合物：0% 清除 + 误吸（设计稿 §6）。</summary>
        private static void AggravateHydrocarbon(Body body)
        {
            body.respiratoryRate = Mathf.Max(0f, body.respiratoryRate - 20f);
            body.sicknessAmount += 20f;
            if (body.limbs != null && body.limbs.Length > 0 && body.limbs[0] != null)
            {
                body.limbs[0].pain += IntubationPain;
            }
        }

        /// <summary>没有可清的胃内残留：白洗，刺激胃（设计稿 §6「没有误食」行）。</summary>
        private static void WastedWash(Body body)
        {
            body.sicknessAmount += 8f;
            if (body.limbs != null && body.limbs.Length > 0 && body.limbs[0] != null)
            {
                body.limbs[0].pain += 5f;
            }
        }
    }
}
