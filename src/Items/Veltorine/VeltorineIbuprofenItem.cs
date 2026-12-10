using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Veltorine
{
    /// <summary>
    /// Veltorine 口服药系列：布洛芬片（板装 14 片）。
    ///
    /// - 只能口服；每次使用消耗 2 片，一板 7 次，吃完即毁。
    /// - 非阿片全身镇痛：10 分钟窗口内持续压低全肢体疼痛，不成瘾，可与阿片叠用以减少阿片用量。
    /// - 代价是凝血变差（伤口渗血加快）与伤胃；过量导致胃出血（内出血上升）。
    /// - 药效与过量规则见 <see cref="VeltorineIbuprofenEffect"/>。
    /// - 价格 / 配方：无合成配方，走 drug 掉落池（医疗物资箱、商人、维生舱等）。
    /// - 贴图暂复用原版安眠药盒（sleepingpills 模板），换图只需给 ConfigureTemplate 换 sprite。
    /// </summary>
    public static class VeltorineIbuprofenItem
    {
        public const string Id = "veltorine_ibuprofen";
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
                    [Id] = "Veltorine 布洛芬片",
                    [Id + "dsc"] =
                        "一板 14 片布洛芬片，每次口服 2 片。非阿片全身镇痛，10 分钟内持续压痛、不成瘾；伤胃、让伤口更难凝血。",
                    [Id + "dscmanual"] =
                        "只能口服，每次服用消耗 2 片。服药后 10 分钟内持续镇痛（比自身痛觉回落更快），不成瘾，可与阿片叠用以减少阿片用量。" +
                        "每次服药会恶心一下（伤胃）；药效期间未愈合的伤口渗血会更难止住。" +
                        "活动性出血或刚包扎时慎用。" +
                        "5 分钟内累计吃到 8 片：胃出血风险上升（内出血 +6，恶心加重）。" +
                        "同一窗口内整板 14 片：内出血再 +12，过量读数明显升高。",
                    [Id + "_shifthint"] = "（按住 Shift 展开说明书）",
                },
                LocaleEn = new Dictionary<string, string>
                {
                    [Id] = "Veltorine Ibuprofen Tablets",
                    [Id + "dsc"] =
                        "A blister board of 14 ibuprofen tablets; take 2 at a time by mouth. A non-opioid systemic analgesic that keeps pain down for 10 minutes without causing addiction; it upsets the stomach and makes wounds harder to clot.",
                    [Id + "dscmanual"] =
                        "Oral only; each dose consumes 2 tablets. For 10 minutes after a dose it keeps pain suppressed (faster than your own pain decay), is not addictive, and can be combined with opioids to cut opioid use. " +
                        "Every dose upsets the stomach a little; while it lasts, open wounds bleed harder to stanch. " +
                        "Use caution with active bleeding or freshly dressed wounds. " +
                        "8 tablets within 5 minutes: rising risk of gastric bleeding (internal bleeding +6, worse nausea). " +
                        "The whole board of 14 in the same window: internal bleeding +12 more, with the overdose reading climbing sharply.",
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

            VeltorineIbuprofenEffect.RecordIntake(body);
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
