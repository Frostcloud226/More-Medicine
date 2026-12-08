using UnityEngine;

namespace more_medicine.Items.Nitroprusside
{
    /// <summary>
    /// 硝普钠药液（原版液体 id：sodiumnitroprusside）的行为规则。
    ///
    /// 生产 / 获取途径保持原样不动：
    /// - 迷你桶随机液体（Liquids.Registry 全池随机）；
    /// - Aegis 硝普钠注射液（50 / 100 mL 西林瓶，见 AegisBatchDefinitions）；
    /// - 原版硝普钠瓶。
    ///
    /// 这里只改「怎么起效」：
    /// - 注射效果沿用原版公式：bloodPressureChangeFromMedicine += (mL/20)×120（正值降压）；
    /// - 口服完全无效：onDrink 置空，原版硝普钠瓶也不再允许直接服用，
    ///   必须像它的物品说明写的那样，另备注射器抽取后注射；
    /// - 短时间注射过多会低血压甚至心脏骤停（见 <see cref="NitroprussideOverdose"/>）。
    /// </summary>
    public static class NitroprussideSolution
    {
        public const string LiquidId = "sodiumnitroprusside";
        public const string BottleItemId = "sodiumnitroprusside";

        public static void Register()
        {
            PatchLiquid();
        }

        /// <summary>改写原版硝普钠液体的两个回调：口服作废，注射降压并记录过量。</summary>
        private static void PatchLiquid()
        {
            if (!Liquids.Registry.TryGetValue(LiquidId, out LiquidType liquid))
            {
                Plugin.Log?.LogError($"nitroprusside: liquid '{LiquidId}' not found in Liquids.Registry");
                return;
            }

            liquid.onDrink = (float ml, Body body) =>
            {
                // 不能口服：口服完全无效（不降压、不加生病）。
            };

            liquid.onHealthUse = (float ml, Limb limb) =>
            {
                // 原版降压逻辑：20 mL 等效 120 点药效偏移（正值 = 压低血压目标）。
                float num = ml / 20f;
                limb.body.bloodPressureChangeFromMedicine += num * 120f;
                NitroprussideOverdose.Record(limb.body, ml);
            };

            Plugin.Log?.LogInfo("nitroprusside: liquid patched (inject-only, overdose tracked)");
        }

        /// <summary>
        /// 原版硝普钠瓶的“使用”就是口服；既然口服无效，这里禁掉该动作，
        /// 避免玩家一按使用就白白倒掉 50 mL。药液仍可按原版方式抽进注射器。
        /// </summary>
        public static void DisableOralUseOnVanillaBottle()
        {
            if (Item.GlobalItems == null
                || !Item.GlobalItems.TryGetValue(BottleItemId, out ItemInfo info)
                || info == null)
            {
                return;
            }

            info.usable = false;
            info.useAction = null;
        }
    }
}
