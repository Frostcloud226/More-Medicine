using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Hemostasis
{
    /// <summary>
    /// 本模组新增的两支药液：肝素（heparin）与氨甲环酸（tranexamicacid）。
    ///
    /// 注册顺序很重要：必须在 Aegis / Draine 系列注册**之前**调用，
    /// 因为那两个系列在注册时会用 <c>Liquids.Registry</c> 校验预装药液是否存在。
    ///
    /// 获取途径（与原版液体一致）：
    /// - 加进 <c>Liquids.Registry</c> 后，世界生成的迷你桶会像原版液体一样随机灌入；
    /// - Aegis 安瓿 / 西林瓶预灌装（见 <c>AegisBatchDefinitions</c>）；
    /// - Draine 预装注射器（见 <c>DraineSyringeDefinitions</c>）。
    ///
    /// 两支都只能注射：口服只增加生病 / 反胃，不产生药效。
    /// 同时加进 <c>Liquids.DangerList</c>，避免它们被随机灌进「不明罐头」。
    /// </summary>
    public static class MoreLiquids
    {
        public const string HeparinId = "heparin";
        public const string TranexamicAcidId = "tranexamicacid";

        public static void Register()
        {
            RegisterLocale();
            RegisterHeparin();
            RegisterTranexamicAcid();
            MarkDangerous();
        }

        private static void RegisterLocale()
        {
            LocaleExtras.Add(
                HeparinId,
                "肝素",
                "Heparin");
            LocaleExtras.Add(
                HeparinId + "dsc",
                "抗凝药液。注射后 60 秒内持续降低血液粘稠度，粘稠度降到 50 以下时肺栓塞会自行解除；代价是全肢体出血风险上升。只能注射，口服无效。",
                "Anticoagulant solution. Over 60 seconds after injection it lowers blood viscosity; once viscosity falls below 50, pulmonary embolism clears on its own. The cost is increased bleeding in every limb. Injection only; oral use is ineffective.");

            LocaleExtras.Add(
                TranexamicAcidId,
                "氨甲环酸",
                "Tranexamic Acid");
            LocaleExtras.Add(
                TranexamicAcidId + "dsc",
                "抗纤溶药液。注射后 30 秒内持续减少内出血与全肢体出血，不增加血液粘稠度；已有肺栓塞或高粘稠时禁用。只能注射，口服无效（另有口服片剂）。",
                "Antifibrinolytic solution. Over 30 seconds after injection it reduces internal and limb bleeding without raising blood viscosity; contraindicated with pulmonary embolism or high viscosity. Injection only; oral use is ineffective (oral tablets exist separately).");
        }

        private static void RegisterHeparin()
        {
            if (Liquids.Registry.ContainsKey(HeparinId))
            {
                Plugin.Log?.LogWarning($"liquid '{HeparinId}' already exists, leaving it untouched");
                return;
            }

            Liquids.Registry[HeparinId] = new LiquidType
            {
                localeName = HeparinId,
                color = new Color32(190, 226, 240, 255),
                valuePerLiter = 70f,
                injectable = true,
                injectionSickness = 0f,
                onHealthUse = (ml, limb) =>
                {
                    if (limb != null)
                    {
                        HeparinEffect.Apply(limb.body, ml);
                    }
                },
                onDrink = (ml, body) =>
                {
                    // 肝素口服不吸收：只留下反胃与生病。
                    body.sicknessAmount += ml * 0.05f;
                    body.talker?.EatBad();
                },
            };

            Plugin.Log?.LogInfo($"registered liquid '{HeparinId}'");
        }

        private static void RegisterTranexamicAcid()
        {
            if (Liquids.Registry.ContainsKey(TranexamicAcidId))
            {
                Plugin.Log?.LogWarning($"liquid '{TranexamicAcidId}' already exists, leaving it untouched");
                return;
            }

            Liquids.Registry[TranexamicAcidId] = new LiquidType
            {
                localeName = TranexamicAcidId,
                color = new Color32(224, 238, 186, 255),
                valuePerLiter = 45f,
                injectable = true,
                injectionSickness = 0f,
                onHealthUse = (ml, limb) =>
                {
                    if (limb != null)
                    {
                        TranexamicAcidEffect.Apply(limb.body, ml);
                    }
                },
                onDrink = (ml, body) =>
                {
                    // 药液按注射剂设计：口服不产生药效，只留反胃。
                    body.sicknessAmount += ml * 0.05f;
                    body.talker?.EatBad();
                },
            };

            Plugin.Log?.LogInfo($"registered liquid '{TranexamicAcidId}'");
        }

        /// <summary>不让这两种注射药液随机出现在不明罐头里；迷你桶不受影响。</summary>
        private static void MarkDangerous()
        {
            AddDangerous(HeparinId);
            AddDangerous(TranexamicAcidId);
        }

        private static void AddDangerous(string id)
        {
            if (!Liquids.DangerList.Contains(id))
            {
                Liquids.DangerList.Add(id);
            }
        }
    }
}
