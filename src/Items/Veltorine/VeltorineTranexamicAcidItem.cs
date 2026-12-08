using System.Collections.Generic;
using more_medicine.Core;
using more_medicine.Items.Hemostasis;
using UnityEngine;

namespace more_medicine.Items.Veltorine
{
    /// <summary>
    /// Veltorine 口服药系列：氨甲环酸片（板装 14 片）。
    ///
    /// - 只能口服；每次使用消耗 2 片，一板 7 次，吃完即毁。
    /// - 每次 2 片 ≈ 12.5 mL 氨甲环酸注射液：走 <see cref="TranexamicAcidEffect"/>，
    ///   30 秒内缓慢减少内出血与肢体出血，不增加血液粘稠度。
    /// - 与注射液共用同一套禁忌：已有肺栓塞或粘稠度 &gt; 70 时给药会加重血栓。
    /// - 贴图暂复用原版安眠药盒（sleepingpills 模板）。
    /// </summary>
    public static class VeltorineTranexamicAcidItem
    {
        public const string Id = "veltorine_tranexamicacid";
        public const float TotalTablets = 14f;
        public const float TabletsPerUse = 2f;

        /// <summary>每次 2 片等效的注射液体积（mL）。</summary>
        public const float MlPerUse = 12.5f;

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
                    [Id] = "Veltorine 氨甲环酸片",
                    [Id + "dsc"] =
                        "一板 14 片氨甲环酸片，每次口服 2 片。用于内出血与创伤性出血的早期辅助；不升血液粘稠，但已形成血栓时有害。",
                    [Id + "dscmanual"] =
                        "只能口服，每次服用消耗 2 片（约等于 12.5 mL 氨甲环酸注射液）。" +
                        "服药后 30 秒内持续减少内出血（每剂最多 −3.75）与全肢体出血（每肢最多 −1.5），不增加血液粘稠度。" +
                        "越早用越好；出血已止时收益很低。" +
                        "已有肺栓塞或血液粘稠度 > 70 时禁用——会加重血栓并增加中风风险。",
                    [Id + "_shifthint"] = "（按住 Shift 展开说明书）",
                },
                LocaleEn = new Dictionary<string, string>
                {
                    [Id] = "Veltorine Tranexamic Acid Tablets",
                    [Id + "dsc"] =
                        "A blister board of 14 tranexamic acid tablets; take 2 at a time by mouth. An early adjunct for internal and traumatic bleeding; it does not raise blood viscosity, but it is harmful once a thrombus has formed.",
                    [Id + "dscmanual"] =
                        "Oral only; each dose consumes 2 tablets (roughly equivalent to 12.5 mL of tranexamic acid injection). " +
                        "Over 30 seconds after a dose, internal bleeding falls by up to 3.75 and bleeding in every limb by up to 1.5 per limb, without raising blood viscosity. " +
                        "Earlier is better; once bleeding has stopped the benefit is small. " +
                        "Contraindicated with pulmonary embolism or blood viscosity above 70 — it worsens thrombosis and raises stroke risk.",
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

            float tablets = Mathf.Round(item.condition * TotalTablets);
            if (tablets < TabletsPerUse)
            {
                return;
            }

            tablets -= TabletsPerUse;
            item.condition = tablets <= 0f ? 0f : tablets / TotalTablets;
            Sound.Play("pills", body.transform.position);

            TranexamicAcidEffect.Apply(body, MlPerUse);
        }

        private static void ConfigureTemplate(GameObject clone)
        {
            // 模板是原版液体药盒；本物品是板装药片，拆掉 WaterContainerItem。
            if (clone.TryGetComponent(out WaterContainerItem wat))
            {
                Object.DestroyImmediate(wat);
            }
        }
    }
}
