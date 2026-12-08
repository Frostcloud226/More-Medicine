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

        /// <summary>大概价值（整数）。必须大于 0，否则商人不会进货。</summary>
        public int Value { get; set; }

        /// <summary>预装药液，可多选；合计必须大于 0 且不超过 100 mL。</summary>
        public List<LiquidStack> Contents { get; } = new List<LiquidStack>();
    }

    /// <summary>
    /// Draine 预装注射器清单：**新增或修改物品只改这个文件**。
    ///
    /// 规则：Contents 合计 &gt; 0 且 ≤ 100 mL；Value &gt; 0（商人会过滤 value ≤ 0 的物品）；
    /// 名字 / 简介 / 说明的中英文都要给，缺一条该支会被跳过并打印错误日志。
    /// 容器固定是原版注射器（id <c>syringe</c>），分类固定 <c>drug</c>，
    /// 因此刷新点就是商人库存与医疗物资箱 / 维生仓两处，且不提供合成配方。
    /// </summary>
    internal static class DraineSyringeDefinitions
    {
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
                Value = 6,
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
                Value = 6,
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
                Value = 6,
                Contents = { new LiquidStack("saline", 100f) },
            }
        };
    }
}
