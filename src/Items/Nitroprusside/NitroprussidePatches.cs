using System;
using HarmonyLib;

namespace more_medicine.Items.Nitroprusside
{
    /// <summary>
    /// 物品表初始化后禁掉原版硝普钠瓶的“服用”动作（口服无效，只能抽进注射器打）。
    /// 只动使用方式，不改注册 / 生成逻辑。
    /// 补丁必须是独立类 + 类级 [HarmonyPatch]，否则会被 Harmony 静默跳过。
    /// </summary>
    [HarmonyPatch(typeof(Item), "SetupItems")]
    internal static class NitroprussideBottlePatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                NitroprussideSolution.DisableOralUseOnVanillaBottle();
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"nitroprusside bottle fix failed: {e}");
            }
        }
    }
}
