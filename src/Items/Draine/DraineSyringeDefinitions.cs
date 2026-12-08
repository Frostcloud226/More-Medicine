using System.Collections.Generic;

namespace more_medicine.Items.Draine
{
    /// <summary>
    /// 一条 Draine 预装注射器的定义。填进 <see cref="DraineSyringeDefinitions.All"/> 即可，
    /// 校验、注册、语言、掉落池、打空变回空注射器都由 <see cref="DraineSyringeSeries"/> 负责。
    /// </summary>
    internal sealed class DraineSyringeDef
    {
        public DraineSyringeDef(string id)
        {
            Id = id;
        }

        /// <summary>物品 id，如 "draine_saline"。也是 Resources.Load 路径与语言键前缀。</summary>
        public string Id { get; }

        /// <summary>物品名字（中文）。</summary>
        public string NameZh { get; set; }

        /// <summary>物品名字（英文）。</summary>
        public string NameEn { get; set; }

        /// <summary>简介（中文），进 hover 摘要。</summary>
        public string DescZh { get; set; }

        /// <summary>简介（英文）。</summary>
        public string DescEn { get; set; }

        /// <summary>按住 Shift 展开的说明内容（中文）。</summary>
        public string ManualZh { get; set; }

        /// <summary>按住 Shift 展开的说明内容（英文）。</summary>
        public string ManualEn { get; set; }

        /// <summary>
        /// 预装药液，可多选；合计必须大于 0 且不超过 100 mL。
        /// 物品价格 = 容器价（与游戏原版空注射器一致，见 <see cref="DraineSyringeSeries.ContainerValue"/>）
        /// + 这些药液的价值；药液部分由游戏的 ItemInfo.GetValue / DefaultValue 自动计算。
        /// </summary>
        public List<LiquidStack> Contents { get; } = new List<LiquidStack>();
    }

    /// <summary>
    /// Draine 预装注射器清单：**新增或修改物品只改这个文件**。
    ///
    /// 规则：Contents 合计 &gt; 0 且 ≤ 100 mL；
    /// 名字 / 简介 / 说明的中英文都要给，缺一条该支会被跳过并打印错误日志。
    /// 价格不在这里填：容器固定是原版注射器（id <c>syringe</c>），容器价统一 6，
    /// 内部药液的价值由游戏按 Contents 自动叠加。
    /// 分类固定 <c>drug</c>，因此刷新点就是商人库存与医疗物资箱 / 维生仓两处，且不提供合成配方。
    /// </summary>
    internal static class DraineSyringeDefinitions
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

        public static readonly DraineSyringeDef[] All =
        {
            new DraineSyringeDef("draine_antivenom")
            {
                NameZh = "Draine抗毒血清预装注射器",
                NameEn = "Draine Prefilled Antivenom Syringe",
                DescZh = "Draine出品的预装抗毒血清注射器，预灌装有100 mL抗毒血清。",
                DescEn = "A prefilled antivenom syringe by Draine, factory-filled with 100 mL of antivenom.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("antivenom", 100f) },
            },
            new DraineSyringeDef("draine_localanesthetic")
            {
                NameZh = "Draine局部麻药预装注射器",
                NameEn = "Draine Prefilled Local Anesthetic Syringe",
                DescZh = "Draine出品的预装局部麻药注射器，预灌装有100 mL局部麻药。",
                DescEn = "A prefilled local anesthetic syringe by Draine, factory-filled with 100 mL of local anesthetic.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("localanesthetic", 100f) },
            },
            new DraineSyringeDef("draine_saline")
            {
                NameZh = "Draine生理盐水预装注射器",
                NameEn = "Draine Prefilled Saline Syringe",
                DescZh = "Draine出品的预装生理盐水注射器，预灌装有100 mL生理盐水。",
                DescEn = "A prefilled saline syringe by Draine, factory-filled with 100 mL of saline.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("saline", 100f) },
            },
            new DraineSyringeDef("draine_morphine")
            {
                NameZh = "Draine吗啡预装注射器",
                NameEn = "Draine Prefilled Morphine Syringe",
                DescZh = "Draine出品的预装吗啡注射器，预灌装有100 mL吗啡。",
                DescEn = "A prefilled morphine syringe by Draine, factory-filled with 100 mL of morphine.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("morphine", 100f) },
            },
            new DraineSyringeDef("draine_opium")
            {
                NameZh = "Draine鸦片预装注射器",
                NameEn = "Draine Prefilled Opium Syringe",
                DescZh = "Draine出品的预装鸦片注射器，预灌装有100 mL鸦片。",
                DescEn = "A prefilled opium syringe by Draine, factory-filled with 100 mL of opium.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("opium", 100f) },
            },
            new DraineSyringeDef("draine_heroin")
            {
                NameZh = "Draine海洛因预装注射器",
                NameEn = "Draine Prefilled Heroin Syringe",
                DescZh = "Draine出品的预装海洛因注射器，预灌装有100 mL海洛因。",
                DescEn = "A prefilled heroin syringe by Draine, factory-filled with 100 mL of heroin.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("heroin", 100f) },
            },
            new DraineSyringeDef("draine_fentanyl")
            {
                NameZh = "Draine芬太尼预装注射器",
                NameEn = "Draine Prefilled Fentanyl Syringe",
                DescZh = "Draine出品的预装芬太尼注射器，预灌装有100 mL芬太尼。",
                DescEn = "A prefilled fentanyl syringe by Draine, factory-filled with 100 mL of fentanyl.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("fentanyl", 100f) },
            },
            new DraineSyringeDef("draine_naloxone")
            {
                NameZh = "Draine纳洛酮预装注射器",
                NameEn = "Draine Prefilled Naloxone Syringe",
                DescZh = "Draine出品的预装纳洛酮注射器，预灌装有100 mL纳洛酮。",
                DescEn = "A prefilled naloxone syringe by Draine, factory-filled with 100 mL of naloxone.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("naloxone", 100f) },
            },
            new DraineSyringeDef("draine_lowgradestimulant")
            {
                NameZh = "Draine低阶兴奋剂预装注射器",
                NameEn = "Draine Prefilled Low-Grade Stimulant Syringe",
                DescZh = "Draine出品的预装低阶兴奋剂注射器，预灌装有100 mL低阶兴奋剂。",
                DescEn = "A prefilled low-grade stimulant syringe by Draine, factory-filled with 100 mL of low-grade stimulant.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("lowgradestimulant", 100f) },
            },
            new DraineSyringeDef("draine_midgradestimulant")
            {
                NameZh = "Draine中阶兴奋剂预装注射器",
                NameEn = "Draine Prefilled Mid-Grade Stimulant Syringe",
                DescZh = "Draine出品的预装中阶兴奋剂注射器，预灌装有100 mL中阶兴奋剂。",
                DescEn = "A prefilled mid-grade stimulant syringe by Draine, factory-filled with 100 mL of mid-grade stimulant.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("midgradestimulant", 100f) },
            },
            new DraineSyringeDef("draine_highgradestimulant")
            {
                NameZh = "Draine高阶兴奋剂预装注射器",
                NameEn = "Draine Prefilled High-Grade Stimulant Syringe",
                DescZh = "Draine出品的预装高阶兴奋剂注射器，预灌装有100 mL高阶兴奋剂。",
                DescEn = "A prefilled high-grade stimulant syringe by Draine, factory-filled with 100 mL of high-grade stimulant.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("highgradestimulant", 100f) },
            },
            new DraineSyringeDef("draine_woundglue")
            {
                NameZh = "Draine伤口粘合胶预装注射器",
                NameEn = "Draine Prefilled Wound Glue Syringe",
                DescZh = "Draine出品的预装伤口粘合胶注射器，预灌装有100 mL伤口粘合胶。",
                DescEn = "A prefilled wound glue syringe by Draine, factory-filled with 100 mL of wound glue.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("woundglue", 100f) },
            },
            new DraineSyringeDef("draine_keratinbooster")
            {
                NameZh = "Draine角蛋白增强剂预装注射器",
                NameEn = "Draine Prefilled Keratin Booster Syringe",
                DescZh = "Draine出品的预装角蛋白增强剂注射器，预灌装有100 mL角蛋白增强剂。",
                DescEn = "A prefilled keratin booster syringe by Draine, factory-filled with 100 mL of keratin booster.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("keratinbooster", 100f) },
            },
            new DraineSyringeDef("draine_procoagulant")
            {
                NameZh = "Draine促凝剂预装注射器",
                NameEn = "Draine Prefilled Procoagulant Syringe",
                DescZh = "Draine出品的预装促凝剂注射器，预灌装有100 mL促凝剂。",
                DescEn = "A prefilled procoagulant syringe by Draine, factory-filled with 100 mL of procoagulant.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("procoagulant", 100f) },
            },
            new DraineSyringeDef("draine_epinephrine")
            {
                NameZh = "Draine肾上腺素预装注射器",
                NameEn = "Draine Prefilled Epinephrine Syringe",
                DescZh = "Draine出品的预装肾上腺素注射器，预灌装有100 mL肾上腺素。",
                DescEn = "A prefilled epinephrine syringe by Draine, factory-filled with 100 mL of epinephrine.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("epinephrine", 100f) },
            },
            new DraineSyringeDef("draine_oxyline")
            {
                NameZh = "Draine氧脉素预装注射器",
                NameEn = "Draine Prefilled Oxyline Syringe",
                DescZh = "Draine出品的预装氧脉素注射器，预灌装有100 mL氧脉素。",
                DescEn = "A prefilled oxyline syringe by Draine, factory-filled with 100 mL of oxyline.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("oxyline", 100f) },
            },
            new DraineSyringeDef("draine_vasopressin")
            {
                NameZh = "Draine血管加压素预装注射器",
                NameEn = "Draine Prefilled Vasopressin Syringe",
                DescZh = "Draine出品的预装血管加压素注射器，预灌装有100 mL血管加压素。",
                DescEn = "A prefilled vasopressin syringe by Draine, factory-filled with 100 mL of vasopressin.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("vasopressin", 100f) },
            },
            new DraineSyringeDef("draine_amiodarone")
            {
                NameZh = "Draine胺碘酮预装注射器",
                NameEn = "Draine Prefilled Amiodarone Syringe",
                DescZh = "Draine出品的预装胺碘酮注射器，预灌装有100 mL胺碘酮。",
                DescEn = "A prefilled amiodarone syringe by Draine, factory-filled with 100 mL of amiodarone.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。",
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled.",
                Contents = { new LiquidStack("amiodarone", 100f) },
            },
            new DraineSyringeDef("draine_heparin")
            {
                NameZh = "Draine肝素预装注射器",
                NameEn = "Draine Prefilled Heparin Syringe",
                DescZh = "Draine出品的预装肝素注射器，预灌装有100 mL肝素。",
                DescEn = "A prefilled heparin syringe by Draine, factory-filled with 100 mL of heparin.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。" + HeparinNoteZh,
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled. " + HeparinNoteEn,
                Contents = { new LiquidStack("heparin", 100f) },
            },
            new DraineSyringeDef("draine_tranexamicacid")
            {
                NameZh = "Draine氨甲环酸预装注射器",
                NameEn = "Draine Prefilled Tranexamic Acid Syringe",
                DescZh = "Draine出品的预装氨甲环酸注射器，预灌装有100 mL氨甲环酸。",
                DescEn = "A prefilled tranexamic acid syringe by Draine, factory-filled with 100 mL of tranexamic acid.",
                ManualZh = "抽取后对准肢体注射即可；整支 100mL 可分次使用，剩余药液会一直留在针筒里。打空后针筒会变回普通空注射器，可以重新灌装。" + TranexamicAcidNoteZh,
                ManualEn = "Draw and inject into a limb. The full 100mL may be used in several doses; the rest stays in the barrel. Once emptied, the barrel turns back into a plain empty syringe that can be refilled. " + TranexamicAcidNoteEn,
                Contents = { new LiquidStack("tranexamicacid", 100f) },
            }
        };
    }
}
