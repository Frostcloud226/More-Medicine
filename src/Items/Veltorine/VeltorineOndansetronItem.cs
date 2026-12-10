using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Veltorine
{
    /// <summary>
    /// Veltorine 口服药系列：昂丹司琼止吐片（板装 14 片）。
    ///
    /// - 只能口服；每次使用消耗 2 片，一板 7 次，吃完即毁。
    /// - 药效与过量规则见 <see cref="VeltorineOndansetronEffect"/>；
    ///   窗口内压呕吐计时的补丁见 <see cref="VeltorineOndansetronPatches"/>。
    /// - 只压症状不治病因：感染 / 败血症引起的呕吐照样会回来。
    /// - 价格 / 配方：无合成配方，走 drug 掉落池（医疗物资箱、商人、维生舱等）。
    /// - 贴图暂复用原版安眠药盒（sleepingpills 模板），换图只需给 ConfigureTemplate 换 sprite。
    /// </summary>
    public static class VeltorineOndansetronItem
    {
        public const string Id = "veltorine_ondansetron";
        public const float TotalTablets = 14f;
        public const float TabletsPerUse = 2f;

        /// <summary>模板：原版安眠药盒（盒装药片造型，克隆后拆掉其液体容器组件）。</summary>
        private const string TemplateSourceId = "sleepingpills";

        public static void Register()
        {
            ItemRegistrar.Register(new CustomItem(Id)
            {
                Stats = () => new ItemInfo
                {
                    category = "drug",
                    slotRotation = -45f,
                    usable = true,
                    usableOnLimb = false,
                    destroyAtZeroCondition = true,
                    combineable = true,
                    weight = 0.05f,
                    scaleWeightWithCondition = true,
                    value = 10,
                    tags = "medicine",
                    rec = new Recognition(5),
                    useAction = OnUse,
                },
                TemplateSourceId = TemplateSourceId,
                ConfigureTemplate = ConfigureTemplate,
                LocaleZh = new Dictionary<string, string>
                {
                    [Id] = "Veltorine 昂丹司琼止吐片",
                    [Id + "dsc"] =
                        "一板 14 片昂丹司琼止吐片，每次口服 2 片。立刻压低恶心并止住呕吐；只压症状不治病因，短时间吃多了会恶心加重、心律风险。",
                    [Id + "dscmanual"] =
                        "只能口服，每次服用消耗 2 片。服药立刻压低恶心，约 1 分钟内把已积累的呕吐止住，药效持续 3 分钟。" +
                        "对感染 / 败血症引起的呕吐只是压症状，治不了病因，药效过了照样吐。" +
                        "5 分钟内累计吃到 8 片：恶心反而加重、头晕。" +
                        "同一窗口内累计 12 片：出现心律风险（纤颤进度 +5）。",
                    [Id + "_shifthint"] = "（按住 Shift 展开说明书）",
                },
                LocaleEn = new Dictionary<string, string>
                {
                    [Id] = "Veltorine Ondansetron Tablets",
                    [Id + "dsc"] =
                        "A blister board of 14 ondansetron tablets; take 2 at a time by mouth. It crushes nausea and stops vomiting on the spot; it only masks symptoms, never the cause, and taking too much too fast brings worse nausea and heart-rhythm risk.",
                    [Id + "dscmanual"] =
                        "Oral only; each dose consumes 2 tablets. A dose drops nausea immediately and clears an already-built-up vomiting urge within about 1 minute; the effect lasts 3 minutes. " +
                        "For vomiting caused by infection or sepsis it only suppresses the symptom, never the underlying cause — once it wears off you vomit again. " +
                        "8 tablets within 5 minutes: nausea actually gets worse, plus dizziness. " +
                        "12 tablets in the same window: heart-rhythm risk (fibrillation progress +5).",
                    [Id + "_shifthint"] = "(Hold Shift to expand the manual)",
                },
                LootPoolCategory = "drug",
                LootPoolExtraWeight = 0,
                GuardDropChance = 0f,
                RebuildLiquidStackOnAwake = false,
            });
        }

        private static void OnUse(Body body, Item item)
        {
            if (body == null || !body.alive || item == null)
            {
                return;
            }

            // condition 以 14 片为满；按片数取整，避免浮点误差留下 0.0001 片的“空板”。
            float tablets = Mathf.Round(item.condition * TotalTablets);
            if (tablets < TabletsPerUse)
            {
                return;
            }

            tablets -= TabletsPerUse;
            item.condition = tablets <= 0f ? 0f : tablets / TotalTablets;
            Sound.Play("pills", body.transform.position);

            VeltorineOndansetronEffect.RecordIntake(body);
        }

        private static void ConfigureTemplate(GameObject clone)
        {
            // 模板是原版液体药盒；本物品是板装药片，拆掉 WaterContainerItem，
            // 否则它的 Start 会按 condition = 总量/容量 把耐久写成 NaN。
            if (clone.TryGetComponent(out WaterContainerItem wat))
            {
                Object.DestroyImmediate(wat);
            }
        }
    }
}
