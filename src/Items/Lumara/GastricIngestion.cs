using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace more_medicine.Items.Lumara
{
    /// <summary>
    /// 一次口服摄入的结算凭据：记录这次吃/喝对身体状态的贡献量。
    /// 洗胃只按这些记录清除「胃内残留」，绝不对全局状态做乘算（设计稿 §1/§10）。
    /// </summary>
    public sealed class IngestionRecord
    {
        /// <summary>摄入时刻（Time.time，秒）。</summary>
        public float time;

        /// <summary>本次摄入造成的 sicknessAmount 增量（Drink/Eat 前后快照差值）。</summary>
        public float sicknessDelta;

        /// <summary>辐射增量；延迟起效的辐射水按液量估算潜在总量（设计稿 §8.1）。</summary>
        public float radiationDelta;

        /// <summary>脑健康增量（负 = 本应损失）；汞按液量估算潜在损失。</summary>
        public float brainDelta;

        /// <summary>overdoseIndex 增量（喝出来的过量）。</summary>
        public int overdoseDelta;

        /// <summary>本次摄入的液体总量 mL（食物为 0）。</summary>
        public float ml;

        /// <summary>腐蚀性摄入（漂白剂）：洗胃是二次伤害。</summary>
        public bool caustic;

        /// <summary>碳氢化合物（油）：洗胃会误吸。</summary>
        public bool hydrocarbon;

        public bool radioactive;

        /// <summary>重金属（汞）：活性炭吸附不了，洗胃更有意义。</summary>
        public bool metal;

        public bool alcohol;

        public bool chloroform;

        /// <summary>喝下去的是药类液体（口服途径），用于过量清零判定。</summary>
        public bool oralDrug;

        public bool fromFood;

        /// <summary>
        /// 已被活性炭吸附掉的 sickness 量（活性炭设计稿 §4.3）。
        /// 洗胃结算时要先扣掉这部分，避免「炭吸一遍、再洗一遍」双份收益。
        /// </summary>
        public float charcoalAdsorbed;
    }

    /// <summary>
    /// 挂在 Body 上：保存最近 10 分钟内的摄入记录，供洗胃结算取用。
    /// 记录不进存档——超过时间窗自动失效，读档丢失也只影响 10 分钟内的窗口。
    /// </summary>
    public sealed class GastricIngestionTracker : MonoBehaviour
    {
        /// <summary>记录保留窗口（设计稿 §8.1：只保留最近 10 分钟）。</summary>
        public const float WindowSeconds = 600f;

        private readonly List<IngestionRecord> records = new List<IngestionRecord>();

        public static GastricIngestionTracker Get(Body body)
        {
            if (body == null)
            {
                return null;
            }

            if (!body.TryGetComponent(out GastricIngestionTracker tracker))
            {
                tracker = body.gameObject.AddComponent<GastricIngestionTracker>();
            }

            return tracker;
        }

        public void Add(IngestionRecord record)
        {
            if (record == null)
            {
                return;
            }

            Prune(Time.time);
            records.Add(record);
        }

        /// <summary>
        /// 取出并清空窗口内的全部记录。洗胃结算后胃已排空，
        /// 记录一次性消费掉，避免同一批残留被洗第二次。
        /// </summary>
        public List<IngestionRecord> DrainActive(float now)
        {
            Prune(now);
            var active = new List<IngestionRecord>(records);
            records.Clear();
            return active;
        }

        /// <summary>
        /// 只取快照、不消费记录：活性炭按自己的短窗口挑记录结算（活性炭设计稿 §6），
        /// 吃完炭胃里还有残留，洗胃机仍要能洗。返回的元素是同一批 record 引用，
        /// 便于把 charcoalAdsorbed 写回去。
        /// </summary>
        public List<IngestionRecord> ActiveRecords(float now)
        {
            Prune(now);
            return new List<IngestionRecord>(records);
        }

        private void Prune(float now)
        {
            records.RemoveAll(r => now - r.time > WindowSeconds);
        }
    }

    /// <summary>
    /// 喝液体（含药片冲服）时在 onDrink 前后做身体状态快照，把差值记成一次摄入。
    /// 补丁位置对应设计稿 §8.1 的 WaterContainerItem.Drink。
    /// </summary>
    [HarmonyPatch(typeof(WaterContainerItem), "Drink")]
    internal static class WaterContainerDrinkIngestionPatch
    {
        /// <summary>
        /// Drink 进行中的嵌套深度：霉菌 / 奶粉等 onDrink 内部会调 Body.Eat，
        /// 此时 Eat 的差值已包含在 Drink 快照里，不能再立一条记录（否则双记）。
        /// </summary>
        private static int drinkDepth;

        private sealed class Snapshot
        {
            public string[] liquidIds;
            public float[] amounts;
            public float sickness;
            public float radiation;
            public float brain;
            public int overdose;
        }

        [HarmonyPrefix]
        private static void Prefix(WaterContainerItem __instance, Body body, ref Snapshot __state)
        {
            drinkDepth++;
            __state = null;
            if (body == null || __instance == null || __instance.stack == null)
            {
                return;
            }

            List<LiquidStack> stack = __instance.stack;
            var snap = new Snapshot
            {
                liquidIds = new string[stack.Count],
                amounts = new float[stack.Count],
                sickness = body.sicknessAmount,
                radiation = body.radiationSickness,
                brain = body.brainHealth,
                overdose = body.overdoseIndex,
            };

            for (int i = 0; i < stack.Count; i++)
            {
                snap.liquidIds[i] = stack[i].liquidId;
                snap.amounts[i] = stack[i].amount;
            }

            __state = snap;
        }

        [HarmonyPostfix]
        private static void Postfix(WaterContainerItem __instance, Body body, Snapshot __state)
        {
            try
            {
                Record(__instance, body, __state);
            }
            catch (System.Exception e)
            {
                Plugin.Log?.LogError($"ingestion record failed: {e}");
            }
            finally
            {
                drinkDepth--;
            }
        }

        /// <summary>供 Eat 补丁判断自己是否被包在一次 Drink 里。</summary>
        internal static bool IsNested => drinkDepth > 0;

        private static void Record(WaterContainerItem container, Body body, Snapshot snap)
        {
            if (snap == null || body == null || container == null || container.stack == null)
            {
                return;
            }

            // 按 liquidId 汇总喝前 / 喝后的量；差值 = 本次各液体的实际摄入 mL。
            var before = new Dictionary<string, float>();
            for (int i = 0; i < snap.liquidIds.Length; i++)
            {
                string id = snap.liquidIds[i];
                before[id] = before.TryGetValue(id, out float sum) ? sum + snap.amounts[i] : snap.amounts[i];
            }

            var after = new Dictionary<string, float>();
            foreach (LiquidStack stack in container.stack)
            {
                after[stack.liquidId] = after.TryGetValue(stack.liquidId, out float sum) ? sum + stack.amount : stack.amount;
            }

            var rec = new IngestionRecord { time = Time.time, fromFood = false };
            float totalMl = 0f;
            foreach (KeyValuePair<string, float> pair in before)
            {
                after.TryGetValue(pair.Key, out float remain);
                float consumed = pair.Value - remain;
                if (consumed <= 0.01f)
                {
                    continue;
                }

                totalMl += consumed;
                IngestionClassifier.Classify(pair.Key, rec);
                IngestionClassifier.ApplyDelayedEstimate(pair.Key, consumed, rec);
            }

            rec.ml = totalMl;
            rec.sicknessDelta = Mathf.Max(0f, body.sicknessAmount - snap.sickness);
            rec.radiationDelta = Mathf.Max(0f, body.radiationSickness - snap.radiation);
            rec.brainDelta = body.brainHealth - snap.brain;
            rec.overdoseDelta = body.overdoseIndex - snap.overdose;

            // 纯喝水等无后果的摄入不立记录：洗胃判定只需要「有没有值得清的东西」。
            bool notable = totalMl > 0f
                && (rec.caustic || rec.hydrocarbon || rec.radioactive || rec.alcohol || rec.chloroform
                    || rec.oralDrug || rec.sicknessDelta > 0f || rec.radiationDelta > 0f
                    || rec.brainDelta < 0f || rec.overdoseDelta > 0);
            if (!notable)
            {
                return;
            }

            GastricIngestionTracker.Get(body)?.Add(rec);
        }
    }

    /// <summary>
    /// 吃食物时记录 sickness 等差值（设计稿 §8.1 的 Body.Eat）。
    /// 只补 3 参重载——2 参重载内部转发到这里，补一处即可。
    /// </summary>
    [HarmonyPatch(typeof(Body), "Eat", new System.Type[] { typeof(float), typeof(float), typeof(int) })]
    internal static class BodyEatIngestionPatch
    {
        private sealed class Snapshot
        {
            public float sickness;
            public float radiation;
            public float brain;
            public int overdose;
        }

        [HarmonyPrefix]
        private static void Prefix(Body __instance, ref Snapshot __state)
        {
            __state = null;
            if (__instance == null)
            {
                return;
            }

            __state = new Snapshot
            {
                sickness = __instance.sicknessAmount,
                radiation = __instance.radiationSickness,
                brain = __instance.brainHealth,
                overdose = __instance.overdoseIndex,
            };
        }

        [HarmonyPostfix]
        private static void Postfix(Body __instance, Snapshot __state)
        {
            try
            {
                // 被包在一次 Drink 里（霉菌/奶粉的 onDrink 内调 Eat）：差值已归 Drink 记录。
                if (__state == null || __instance == null || WaterContainerDrinkIngestionPatch.IsNested)
                {
                    return;
                }

                float sicknessDelta = Mathf.Max(0f, __instance.sicknessAmount - __state.sickness);
                int overdoseDelta = __instance.overdoseIndex - __state.overdose;
                float brainDelta = __instance.brainHealth - __state.brain;
                if (sicknessDelta <= 0f && overdoseDelta <= 0 && brainDelta >= 0f)
                {
                    return;
                }

                GastricIngestionTracker.Get(__instance)?.Add(new IngestionRecord
                {
                    time = Time.time,
                    sicknessDelta = sicknessDelta,
                    overdoseDelta = overdoseDelta,
                    brainDelta = brainDelta,
                    fromFood = true,
                });
            }
            catch (System.Exception e)
            {
                Plugin.Log?.LogError($"eat ingestion record failed: {e}");
            }
        }
    }

    /// <summary>摄入液体的分类与延迟伤害估算（设计稿 §4.1 / §8.1）。</summary>
    internal static class IngestionClassifier
    {
        /// <summary>
        /// 口服途径的药类液体：喝下去的过量可以在洗胃时清零，
        /// 注射途径不经过 Drink，不会产生这些记录（设计稿 §4）。
        /// </summary>
        private static readonly HashSet<string> OralDrugLiquids = new HashSet<string>
        {
            "sleepingpills",
            "antidepressants",
            "painkillers",
            "morphine",
            "opium",
            "heroin",
            "fentanyl",
            "antibiotics",
            "naloxone",
            "naltrexone",
            "antirad",
            "lowgradestimulant",
            "midgradestimulant",
            "highgradestimulant",
        };

        public static void Classify(string liquidId, IngestionRecord rec)
        {
            switch (liquidId)
            {
                case "bleach":
                    rec.caustic = true;
                    break;
                case "oil":
                    rec.hydrocarbon = true;
                    break;
                case "radwater":
                    rec.radioactive = true;
                    break;
                case "mercury":
                    rec.metal = true;
                    break;
                case "alcohol":
                    rec.alcohol = true;
                    break;
                case "chloroform":
                    rec.chloroform = true;
                    break;
            }

            if (OralDrugLiquids.Contains(liquidId))
            {
                rec.oralDrug = true;
            }
        }

        /// <summary>
        /// 延迟起效的液体在喝下瞬间差值为 0，按液量估算「本次摄入的潜在总量」：
        /// 辐射水 +0.35/s × 45×(ml/100)s = 15.75×(ml/100)；
        /// 汞 -0.05 脑健康/s × 200×(ml/100)s = -10×(ml/100)。
        /// </summary>
        public static void ApplyDelayedEstimate(string liquidId, float ml, IngestionRecord rec)
        {
            float scaled = ml / 100f;
            switch (liquidId)
            {
                case "radwater":
                    rec.radiationDelta = Mathf.Max(rec.radiationDelta, 15.75f * scaled);
                    break;
                case "mercury":
                    rec.brainDelta = Mathf.Min(rec.brainDelta, -10f * scaled);
                    break;
            }
        }
    }
}
