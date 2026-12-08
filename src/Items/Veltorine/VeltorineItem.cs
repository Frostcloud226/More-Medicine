using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Veltorine
{
    /// <summary>
    /// Veltorine 口服药系列：氨氯地平降压药（板装 14 片）。
    ///
    /// - 只能口服；每次使用消耗 2 片，一板 7 次，吃完即毁。
    /// - 药效与过量规则见 <see cref="VeltorineEffect"/>。
    /// - 价格 / 配方：无合成配方，走 drug 掉落池（医疗物资箱、商人、维生舱等）。
    /// - 贴图暂复用原版安眠药盒（sleepingpills 模板），换图只需给 ConfigureTemplate 换 sprite。
    /// </summary>
    public static class VeltorineItem
    {
        public const string Id = "veltorine_amlodipine";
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
                    [Id] = "Veltorine 氨氯地平降压药",
                    [Id + "dsc"] = "一板 14 片氨氯地平片，每次口服 2 片。用于把过高的血压缓缓降下来并维持一段时间。",
                    [Id + "dscmanual"] =
                        "只能口服，每次服用消耗 2 片。服药后 10 分钟内血压先用 2 分钟降下约 25 mmHg，随后维持在该水平小幅波动。" +
                        "血压 ≥160/100 时服用无效（药片照常消耗）。" +
                        "短时间吃下 7 片会造成低血压；一板 14 片在短时间全部吃下，会有 70% 的概率在 5 分钟内心脏骤停（可用除颤仪救回）。",
                    [Id + "_shifthint"] = "（按住 Shift 展开说明书）",
                },
                LocaleEn = new Dictionary<string, string>
                {
                    [Id] = "Veltorine Amlodipine Antihypertensive",
                    [Id + "dsc"] =
                        "A blister board of 14 amlodipine tablets; take 2 at a time by mouth. Brings high blood pressure down gradually and holds it there for a while.",
                    [Id + "dscmanual"] =
                        "Oral only; each dose consumes 2 tablets. For 10 minutes after a dose, blood pressure falls by about 25 mmHg over the first 2 minutes, then holds with small fluctuations. " +
                        "Ineffective while blood pressure is at or above 160/100 (the tablets are still consumed). " +
                        "Taking 7 tablets in a short time causes hypotension; swallowing the whole board of 14 in a short time carries a 70% chance of cardiac arrest within 5 minutes (a defibrillator can bring you back).",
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

            VeltorineEffect.RecordIntake(body, body.bloodPressure >= VeltorineEffect.IneffectivePressure);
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
