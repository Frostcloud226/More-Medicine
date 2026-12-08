using System.Collections.Generic;

namespace more_medicine.Items.Aegis
{
    /// <summary>
    /// 一条 Aegis 批量生成器预灌装定义。填进 <see cref="AegisBatchDefinitions.All"/> 即可；
    /// 校验、注册、语言、掉落池由 <see cref="AegisVialSeries"/> 负责。
    ///
    /// 安瓿瓶本体不进自然掉落，只能通过本表（或控制台）出现；
    /// 西林瓶空瓶可自然生成，本表用于带药液的变体。
    /// </summary>
    internal sealed class AegisBatchDef
    {
        public AegisBatchDef(string id)
        {
            Id = id;
        }

        /// <summary>物品 id，如 "ampoule_saline"。也是 Resources.Load 与语言键前缀。</summary>
        public string Id { get; }

        /// <summary>基座类型：ampoule / vial / vial50（决定贴图、容量上限与打开后的 id）。</summary>
        public string BaseId { get; set; }

        public string NameZh { get; set; }

        public string NameEn { get; set; }

        public string DescZh { get; set; }

        public string DescEn { get; set; }

        public string ManualZh { get; set; }

        public string ManualEn { get; set; }

        /// <summary>
        /// 预装药液；合计须 &gt; 0 且不超过基座容量。
        /// 物品价格 = 基座容器价格（<see cref="AegisRules.ContainerPriceFor"/>）+ 这些药液的价值，
        /// 药液部分由游戏的 ItemInfo.GetValue / DefaultValue 自动计算，定义表里不再单独填价值。
        /// </summary>
        public List<LiquidStack> Contents { get; } = new List<LiquidStack>();

        public float CapacityForBase()
        {
            switch (BaseId)
            {
                case AegisRules.AmpouleId:
                    return AegisVialSeries.AmpouleCapacity;
                case AegisRules.Vial50Id:
                    return AegisVialSeries.Vial50Capacity;
                default:
                    return AegisVialSeries.Vial100Capacity;
            }
        }
    }

    /// <summary>
    /// 批量生成器清单：**新增预灌装玻璃器皿只改这个文件**。
    ///
    /// 规则：BaseId ∈ {ampoule, vial, vial50}；Contents 合计 &gt; 0 且 ≤ 基座容量；
    /// 中英文名字 / 简介 / 说明齐全，缺一条会跳过并打错误日志。
    /// 价格不在这里填：容器价由 BaseId 决定（安瓿 1 / 50 mL 西林瓶 3 / 100 mL 西林瓶 5），
    /// 药液价由游戏按 Contents 自动叠加。
    /// </summary>
    internal static class AegisBatchDefinitions
    {
        private const string HeparinNoteZh =
            "肝素为抗凝药：注射后 60 秒内持续降低血液粘稠度（每剂最多 −40），粘稠度降到 50 以下时肺栓塞会自行解除；" +
            "代价是全肢体出血风险上升（每剂最多 +15）。正在大出血时慎用。只能注射，口服无效。";

        private const string HeparinNoteEn =
            "Heparin is an anticoagulant: over 60 seconds after injection it steadily lowers blood viscosity (up to -40); " +
            "once viscosity falls below 50, pulmonary embolism clears on its own. The cost is increased bleeding in every limb (up to +15). " +
            "Avoid during active hemorrhage. Injection only; oral use is ineffective.";

        private const string TranexamicAcidNoteZh =
            "氨甲环酸为抗纤溶药：注射后 30 秒内持续减少内出血（每剂最多 −15）与全肢体出血（每肢最多 −6），不增加血液粘稠度，越早用越好。" +
            "已有肺栓塞或血液粘稠度 > 70 时禁用——会加重血栓并增加中风风险。只能注射，口服无效（另有口服片剂）。";

        private const string TranexamicAcidNoteEn =
            "Tranexamic acid is an antifibrinolytic: over 30 seconds after injection it steadily reduces internal bleeding (up to -15) " +
            "and bleeding in every limb (up to -6 per limb) without raising blood viscosity; earlier is better. " +
            "Contraindicated with pulmonary embolism or blood viscosity above 70 — it worsens thrombosis and raises stroke risk. " +
            "Injection only; oral use is ineffective (oral tablets exist separately).";

        public static readonly AegisBatchDef[] All =
        {
            new AegisBatchDef("ampoule_morphine")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 吗啡注射液（安瓿，25 mL）",
                NameEn = "Aegis Morphine Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 吗啡注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of morphine injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("morphine", 25f) },
            },
            new AegisBatchDef("vial50_saline")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 0.9%氯化钠注射液（西林瓶，50 mL）",
                NameEn = "Aegis 0.9% Sodium Chloride Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 0.9% 氯化钠注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with 0.9% sodium chloride injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("saline", 50f) },
            },
            new AegisBatchDef("vial_saline")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 0.9%氯化钠注射液（西林瓶，100 mL）",
                NameEn = "Aegis 0.9% Sodium Chloride Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 0.9% 氯化钠注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with 0.9% sodium chloride injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("saline", 100f) },
            },
            new AegisBatchDef("ampoule_opium")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 鸦片注射液（安瓿，25 mL）",
                NameEn = "Aegis Opium Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 鸦片注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Opium Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("opium", 25f) },
            },
            new AegisBatchDef("ampoule_heroin")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 海洛因注射液（安瓿，25 mL）",
                NameEn = "Aegis Heroin Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 海洛因注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Heroin Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("heroin", 25f) },
            },
            new AegisBatchDef("ampoule_fentanyl")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 芬太尼注射液（安瓿，25 mL）",
                NameEn = "Aegis Fentanyl Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 芬太尼注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Fentanyl Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("fentanyl", 25f) },
            },
            new AegisBatchDef("ampoule_naloxone")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 纳洛酮注射液（安瓿，25 mL）",
                NameEn = "Aegis Naloxone Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 纳洛酮注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Naloxone Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("naloxone", 25f) },
            },
            new AegisBatchDef("ampoule_chloroform")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 氯仿注射液（安瓿，25 mL）",
                NameEn = "Aegis Chloroform Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 氯仿注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Chloroform Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("chloroform", 25f) },
            },
            new AegisBatchDef("ampoule_lowgradestimulant")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 低阶兴奋剂注射液（安瓿，25 mL）",
                NameEn = "Aegis Low-Grade Stimulant Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 低阶兴奋剂注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Low-Grade Stimulant Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("lowgradestimulant", 25f) },
            },
            new AegisBatchDef("ampoule_midgradestimulant")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 中阶兴奋剂注射液（安瓿，25 mL）",
                NameEn = "Aegis Mid-Grade Stimulant Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 中阶兴奋剂注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Mid-Grade Stimulant Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("midgradestimulant", 25f) },
            },
            new AegisBatchDef("ampoule_highgradestimulant")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 高阶兴奋剂注射液（安瓿，25 mL）",
                NameEn = "Aegis High-Grade Stimulant Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 高阶兴奋剂注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of High-Grade Stimulant Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("highgradestimulant", 25f) },
            },
            new AegisBatchDef("ampoule_localanesthetic")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 局部麻醉剂注射液（安瓿，25 mL）",
                NameEn = "Aegis Local Anesthetic Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 局部麻醉剂注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Local Anesthetic Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("localanesthetic", 25f) },
            },
            new AegisBatchDef("ampoule_woundglue")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 伤口粘合胶（安瓿，25 mL）",
                NameEn = "Aegis Wound Glue (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 伤口粘合胶。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Wound Glue. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("woundglue", 25f) },
            },
            new AegisBatchDef("ampoule_antiserum")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 抗血清（安瓿，25 mL）",
                NameEn = "Aegis Antiserum (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 抗血清。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Antiserum. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("antiserum", 25f) },
            },
            new AegisBatchDef("ampoule_keratinbooster")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 角蛋白增强剂注射液（安瓿，25 mL）",
                NameEn = "Aegis Keratin Booster Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 角蛋白增强剂注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Keratin Booster Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("keratinbooster", 25f) },
            },
            new AegisBatchDef("ampoule_procoagulant")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 促凝剂注射液（安瓿，25 mL）",
                NameEn = "Aegis Procoagulant Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 促凝剂注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Procoagulant Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("procoagulant", 25f) },
            },
            new AegisBatchDef("ampoule_epinephrine")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 肾上腺素注射液（安瓿，25 mL）",
                NameEn = "Aegis Epinephrine Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 肾上腺素注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Epinephrine Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("epinephrine", 25f) },
            },
            new AegisBatchDef("ampoule_oxyline")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 氧脉素注射液（安瓿，25 mL）",
                NameEn = "Aegis Oxyline Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 氧脉素注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Oxyline Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("oxyline", 25f) },
            },
            new AegisBatchDef("ampoule_vasopressin")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 血管加压素注射液（安瓿，25 mL）",
                NameEn = "Aegis Vasopressin Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 血管加压素注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Vasopressin Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("vasopressin", 25f) },
            },
            new AegisBatchDef("ampoule_amiodarone")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 胺碘酮注射液（安瓿，25 mL）",
                NameEn = "Aegis Amiodarone Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 胺碘酮注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Amiodarone Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("amiodarone", 25f) },
            },
            new AegisBatchDef("ampoule_saline")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 0.9%氯化钠注射液（安瓿，25 mL）",
                NameEn = "Aegis 0.9% Sodium Chloride Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 0.9%氯化钠注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of 0.9% Sodium Chloride Injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("saline", 25f) },
            },
            new AegisBatchDef("ampoule_ringersolution")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 林格液（安瓿，25 mL）",
                NameEn = "Aegis Ringer's Solution (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 林格液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of Ringer's Solution. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。",
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled.",
                Contents = { new LiquidStack("ringersolution", 25f) },
            },
            new AegisBatchDef("vial50_morphine")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 吗啡注射液（西林瓶，50 mL）",
                NameEn = "Aegis Morphine Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 吗啡注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Morphine Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("morphine", 50f) },
            },
            new AegisBatchDef("vial50_opium")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 鸦片注射液（西林瓶，50 mL）",
                NameEn = "Aegis Opium Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 鸦片注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Opium Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("opium", 50f) },
            },
            new AegisBatchDef("vial50_heroin")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 海洛因注射液（西林瓶，50 mL）",
                NameEn = "Aegis Heroin Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 海洛因注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Heroin Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("heroin", 50f) },
            },
            new AegisBatchDef("vial50_chloroform")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 氯仿注射液（西林瓶，50 mL）",
                NameEn = "Aegis Chloroform Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 氯仿注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Chloroform Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("chloroform", 50f) },
            },
            new AegisBatchDef("vial50_lowgradestimulant")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 低阶兴奋剂注射液（西林瓶，50 mL）",
                NameEn = "Aegis Low-Grade Stimulant Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 低阶兴奋剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Low-Grade Stimulant Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("lowgradestimulant", 50f) },
            },
            new AegisBatchDef("vial50_midgradestimulant")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 中阶兴奋剂注射液（西林瓶，50 mL）",
                NameEn = "Aegis Mid-Grade Stimulant Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 中阶兴奋剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Mid-Grade Stimulant Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("midgradestimulant", 50f) },
            },
            new AegisBatchDef("vial50_highgradestimulant")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 高阶兴奋剂注射液（西林瓶，50 mL）",
                NameEn = "Aegis High-Grade Stimulant Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 高阶兴奋剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with High-Grade Stimulant Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("highgradestimulant", 50f) },
            },
            new AegisBatchDef("vial50_localanesthetic")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 局部麻醉剂注射液（西林瓶，50 mL）",
                NameEn = "Aegis Local Anesthetic Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 局部麻醉剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Local Anesthetic Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("localanesthetic", 50f) },
            },
            new AegisBatchDef("vial50_antiserum")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 抗血清（西林瓶，50 mL）",
                NameEn = "Aegis Antiserum (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 抗血清。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Antiserum. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("antiserum", 50f) },
            },
            new AegisBatchDef("vial50_antivenom")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 抗毒素（西林瓶，50 mL）",
                NameEn = "Aegis Antivenom (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 抗毒素。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Antivenom. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("antivenom", 50f) },
            },
            new AegisBatchDef("vial50_keratinbooster")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 角蛋白增强剂注射液（西林瓶，50 mL）",
                NameEn = "Aegis Keratin Booster Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 角蛋白增强剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Keratin Booster Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("keratinbooster", 50f) },
            },
            new AegisBatchDef("vial50_procoagulant")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 促凝剂注射液（西林瓶，50 mL）",
                NameEn = "Aegis Procoagulant Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 促凝剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Procoagulant Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("procoagulant", 50f) },
            },
            new AegisBatchDef("vial50_epinephrine")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 肾上腺素注射液（西林瓶，50 mL）",
                NameEn = "Aegis Epinephrine Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 肾上腺素注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Epinephrine Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("epinephrine", 50f) },
            },
            new AegisBatchDef("vial50_oxyline")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 氧脉素注射液（西林瓶，50 mL）",
                NameEn = "Aegis Oxyline Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 氧脉素注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Oxyline Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("oxyline", 50f) },
            },
            new AegisBatchDef("vial50_sodiumnitroprusside")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 硝普钠注射液（西林瓶，50 mL）",
                NameEn = "Aegis Sodium Nitroprusside Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 硝普钠注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Sodium Nitroprusside Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("sodiumnitroprusside", 50f) },
            },
            new AegisBatchDef("vial50_vasopressin")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 血管加压素注射液（西林瓶，50 mL）",
                NameEn = "Aegis Vasopressin Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 血管加压素注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Vasopressin Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("vasopressin", 50f) },
            },
            new AegisBatchDef("vial50_amiodarone")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 胺碘酮注射液（西林瓶，50 mL）",
                NameEn = "Aegis Amiodarone Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 胺碘酮注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Amiodarone Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("amiodarone", 50f) },
            },
            new AegisBatchDef("vial50_streptokinase")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 链激酶注射液（西林瓶，50 mL）",
                NameEn = "Aegis Streptokinase Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 链激酶注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Streptokinase Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("streptokinase", 50f) },
            },
            new AegisBatchDef("vial50_ringersolution")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 林格液（西林瓶，50 mL）",
                NameEn = "Aegis Ringer's Solution (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 林格液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with Ringer's Solution. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time.",
                Contents = { new LiquidStack("ringersolution", 50f) },
            },
            new AegisBatchDef("vial_morphine")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 吗啡注射液（西林瓶，100 mL）",
                NameEn = "Aegis Morphine Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 吗啡注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Morphine Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("morphine", 100f) },
            },
            new AegisBatchDef("vial_opium")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 鸦片注射液（西林瓶，100 mL）",
                NameEn = "Aegis Opium Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 鸦片注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Opium Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("opium", 100f) },
            },
            new AegisBatchDef("vial_heroin")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 海洛因注射液（西林瓶，100 mL）",
                NameEn = "Aegis Heroin Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 海洛因注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Heroin Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("heroin", 100f) },
            },
            new AegisBatchDef("vial_fentanyl")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 芬太尼注射液（西林瓶，100 mL）",
                NameEn = "Aegis Fentanyl Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 芬太尼注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Fentanyl Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("fentanyl", 100f) },
            },
            new AegisBatchDef("vial_chloroform")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 氯仿注射液（西林瓶，100 mL）",
                NameEn = "Aegis Chloroform Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 氯仿注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Chloroform Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("chloroform", 100f) },
            },
            new AegisBatchDef("vial_lowgradestimulant")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 低阶兴奋剂注射液（西林瓶，100 mL）",
                NameEn = "Aegis Low-Grade Stimulant Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 低阶兴奋剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Low-Grade Stimulant Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("lowgradestimulant", 100f) },
            },
            new AegisBatchDef("vial_midgradestimulant")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 中阶兴奋剂注射液（西林瓶，100 mL）",
                NameEn = "Aegis Mid-Grade Stimulant Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 中阶兴奋剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Mid-Grade Stimulant Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("midgradestimulant", 100f) },
            },
            new AegisBatchDef("vial_highgradestimulant")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 高阶兴奋剂注射液（西林瓶，100 mL）",
                NameEn = "Aegis High-Grade Stimulant Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 高阶兴奋剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with High-Grade Stimulant Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("highgradestimulant", 100f) },
            },
            new AegisBatchDef("vial_localanesthetic")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 局部麻醉剂注射液（西林瓶，100 mL）",
                NameEn = "Aegis Local Anesthetic Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 局部麻醉剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Local Anesthetic Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("localanesthetic", 100f) },
            },
            new AegisBatchDef("vial_antiserum")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 抗血清（西林瓶，100 mL）",
                NameEn = "Aegis Antiserum (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 抗血清。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Antiserum. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("antiserum", 100f) },
            },
            new AegisBatchDef("vial_keratinbooster")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 角蛋白增强剂注射液（西林瓶，100 mL）",
                NameEn = "Aegis Keratin Booster Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 角蛋白增强剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Keratin Booster Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("keratinbooster", 100f) },
            },
            new AegisBatchDef("vial_procoagulant")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 促凝剂注射液（西林瓶，100 mL）",
                NameEn = "Aegis Procoagulant Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 促凝剂注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Procoagulant Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("procoagulant", 100f) },
            },
            new AegisBatchDef("vial_epinephrine")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 肾上腺素注射液（西林瓶，100 mL）",
                NameEn = "Aegis Epinephrine Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 肾上腺素注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Epinephrine Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("epinephrine", 100f) },
            },
            new AegisBatchDef("vial_oxyline")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 氧脉素注射液（西林瓶，100 mL）",
                NameEn = "Aegis Oxyline Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 氧脉素注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Oxyline Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("oxyline", 100f) },
            },
            new AegisBatchDef("vial_sodiumnitroprusside")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 硝普钠注射液（西林瓶，100 mL）",
                NameEn = "Aegis Sodium Nitroprusside Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 硝普钠注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Sodium Nitroprusside Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("sodiumnitroprusside", 100f) },
            },
            new AegisBatchDef("vial_vasopressin")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 血管加压素注射液（西林瓶，100 mL）",
                NameEn = "Aegis Vasopressin Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 血管加压素注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Vasopressin Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("vasopressin", 100f) },
            },
            new AegisBatchDef("vial_amiodarone")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 胺碘酮注射液（西林瓶，100 mL）",
                NameEn = "Aegis Amiodarone Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 胺碘酮注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Amiodarone Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("amiodarone", 100f) },
            },
            new AegisBatchDef("vial_streptokinase")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 链激酶注射液（西林瓶，100 mL）",
                NameEn = "Aegis Streptokinase Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 链激酶注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Streptokinase Injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("streptokinase", 100f) },
            },
            new AegisBatchDef("vial_ringersolution")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 林格液（西林瓶，100 mL）",
                NameEn = "Aegis Ringer's Solution (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 林格液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with Ringer's Solution. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。",
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled.",
                Contents = { new LiquidStack("ringersolution", 100f) },
            },
            new AegisBatchDef("ampoule_heparin")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 肝素注射液（安瓿，25 mL）",
                NameEn = "Aegis Heparin Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 肝素注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of heparin injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。" + HeparinNoteZh,
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled. " + HeparinNoteEn,
                Contents = { new LiquidStack("heparin", 25f) },
            },
            new AegisBatchDef("vial50_heparin")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 肝素注射液（西林瓶，50 mL）",
                NameEn = "Aegis Heparin Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 肝素注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with heparin injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。" + HeparinNoteZh,
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time. " + HeparinNoteEn,
                Contents = { new LiquidStack("heparin", 50f) },
            },
            new AegisBatchDef("vial_heparin")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 肝素注射液（西林瓶，100 mL）",
                NameEn = "Aegis Heparin Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 肝素注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with heparin injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。" + HeparinNoteZh,
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled. " + HeparinNoteEn,
                Contents = { new LiquidStack("heparin", 100f) },
            },
            new AegisBatchDef("ampoule_tranexamicacid")
            {
                BaseId = AegisRules.AmpouleId,
                NameZh = "Aegis 氨甲环酸注射液（安瓿，25 mL）",
                NameEn = "Aegis Tranexamic Acid Injection (Ampoule, 25 mL)",
                DescZh = "密封安瓿瓶，内装 25 mL 氨甲环酸注射液。需在物品栏使用掰断后才能倒出。",
                DescEn = "A sealed ampoule containing 25 mL of tranexamic acid injection. Snap it open in the inventory before pouring.",
                ManualZh = "未掰断时任何容器都无法取到里面的液体。在物品栏对本物品使用即可掰断；掰断后只能倒出、不能再灌入。" + TranexamicAcidNoteZh,
                ManualEn = "No container can draw liquid while sealed. Use the item in the inventory to snap the neck; once opened it can only pour out, never be refilled. " + TranexamicAcidNoteEn,
                Contents = { new LiquidStack("tranexamicacid", 25f) },
            },
            new AegisBatchDef("vial50_tranexamicacid")
            {
                BaseId = AegisRules.Vial50Id,
                NameZh = "Aegis 氨甲环酸注射液（西林瓶，50 mL）",
                NameEn = "Aegis Tranexamic Acid Injection (50 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 50 mL，预装 氨甲环酸注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 50 mL multi-dose vial pre-filled with tranexamic acid injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液。" + TranexamicAcidNoteZh,
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time. " + TranexamicAcidNoteEn,
                Contents = { new LiquidStack("tranexamicacid", 50f) },
            },
            new AegisBatchDef("vial_tranexamicacid")
            {
                BaseId = AegisRules.Vial100Id,
                NameZh = "Aegis 氨甲环酸注射液（西林瓶，100 mL）",
                NameEn = "Aegis Tranexamic Acid Injection (100 mL Vial)",
                DescZh = "密封多剂量西林瓶，容量 100 mL，预装 氨甲环酸注射液。胶塞完好时可用注射器反复抽注。",
                DescEn = "A sealed 100 mL multi-dose vial pre-filled with tranexamic acid injection. While the stopper is intact, a syringe may draw from or inject into it repeatedly.",
                ManualZh = "胶塞未启时：原版注射器或 Draine 预装注射器可进出液体。在物品栏使用可撬开铝盖并拔出胶塞——之后任意容器都能倾倒，但开口瓶会缓慢漏液，且不能再次灌装。" + TranexamicAcidNoteZh,
                ManualEn = "While the stopper is intact, a plain syringe or a Draine prefilled syringe can enter or leave. Use the item in the inventory to pry off the aluminum cap and pull the stopper; any container can then pour, but the open vial leaks over time and cannot be refilled. " + TranexamicAcidNoteEn,
                Contents = { new LiquidStack("tranexamicacid", 100f) },
            }
        };
    }
}
