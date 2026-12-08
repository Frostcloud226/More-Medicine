using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Veltorine
{
    /// <summary>
    /// Veltorine 口服药系列：硫酸阿托品片（板装 14 片）。
    ///
    /// - 只能口服；每次使用消耗 2 片，一板 7 次，吃完即毁。
    /// - 药效与过量规则见 <see cref="VeltorineAtropineEffect"/>。
    /// - 价格 / 配方：无合成配方，走 drug 掉落池（医疗物资箱、商人、维生舱等）。
    /// - 贴图暂复用原版安眠药盒（sleepingpills 模板），换图只需给 ConfigureTemplate 换 sprite。
    /// </summary>
    public static class VeltorineAtropineItem
    {
        public const string Id = "veltorine_atropine";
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
                    [Id] = "Veltorine 硫酸阿托品片",
                    [Id + "dsc"] =
                        "一板 14 片硫酸阿托品片，每次口服 2 片。抗胆碱能、加快心率；吃多了会口干发热，整板吞下极其危险。",
                    [Id + "dscmanual"] =
                        "只能口服，每次服用消耗 2 片。每次服药会轻微口干，并把心率抬到 95 以上。" +
                        "5 分钟内累计吃到 7 片：全身发热（体温升到约 38.6 ℃），口渴与心率进一步加重。" +
                        "同一窗口内累计 10 片：心率过速（心率抬到 150 以上），发热与口渴继续加重。" +
                        "同一窗口内整板 14 片：立刻室颤；约 1 分钟后昏迷并出现呼吸抑制。呼吸抑制最多持续约 1 分钟，" +
                        "心跳真正停跳就提前结束；昏迷本身约 2 分钟，之后药效解除。",
                    [Id + "_shifthint"] = "（按住 Shift 展开说明书）",
                },
                LocaleEn = new Dictionary<string, string>
                {
                    [Id] = "Veltorine Atropine Sulfate Tablets",
                    [Id + "dsc"] =
                        "A blister board of 14 atropine sulfate tablets; take 2 at a time by mouth. Anticholinergic and heart-rate raising; overdosing brings dry mouth and fever, and swallowing the whole board is extremely dangerous.",
                    [Id + "dscmanual"] =
                        "Oral only; each dose consumes 2 tablets. Every dose causes mild dry mouth and pushes the heart rate above 95. " +
                        "7 tablets within 5 minutes: the whole body heats up (core temperature rises to about 38.6 °C), thirst and heart rate worsen. " +
                        "10 tablets in the same window: tachycardia (heart rate above 150), with fever and thirst worsening further. " +
                        "All 14 tablets in the same window: immediate ventricular fibrillation; about 1 minute later you fall unconscious with respiratory depression. " +
                        "The respiratory depression lasts up to about 1 minute and ends early once the heart truly stops; the coma itself lasts about 2 minutes, after which the drug releases you.",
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

            VeltorineAtropineEffect.RecordIntake(body);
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
