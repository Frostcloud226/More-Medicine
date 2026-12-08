using HarmonyLib;
using UnityEngine;

namespace more_medicine.Items.Aegis
{
    /// <summary>
    /// Aegis 药用小瓶液体存取补丁：把 <see cref="AegisRules"/> 接到原版倾倒 / 合成路径上。
    /// 必须是独立类 + 类级 [HarmonyPatch]（本机 Harmony 对纯方法级注解会静默跳过）。
    ///
    /// 入口有多层，缺一层都可能漏：
    /// - CanCombine / CombineItems：背包拖拽合成前
    /// - StartLiquidTransfer：倾倒 UI 打开前
    /// - LiquidTransfer.Finish：倾倒 UI 确认时
    /// - CombineLiquids：真正搬液体时（最终闸门）
    /// - AddLiquid：安瓿瓶禁止一切灌入
    /// </summary>
    [HarmonyPatch(typeof(Body), "CanCombine")]
    internal static class AegisCanCombinePatch
    {
        /// <summary>
        /// 原版对「同 id、双 combineable、condition&gt;0」会直接 return true，
        /// 完全不进水容器分支；用 Prefix 直接短路，不依赖 Postfix 改写结果。
        /// </summary>
        [HarmonyPrefix]
        private static bool Prefix(Item it1, Item it2, ref bool __result)
        {
            if (it1 == null || it2 == null)
            {
                return true;
            }

            if (!it1.TryGetComponent<WaterContainerItem>(out WaterContainerItem to)
                || !it2.TryGetComponent<WaterContainerItem>(out WaterContainerItem from))
            {
                return true;
            }

            if (AegisRules.AllowTransfer(to, from))
            {
                return true;
            }

            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Body), "CombineItems")]
    internal static class AegisCombineItemsPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Item it1, Item it2)
        {
            if (it1 == null || it2 == null)
            {
                return true;
            }

            if (!it1.TryGetComponent<WaterContainerItem>(out WaterContainerItem to)
                || !it2.TryGetComponent<WaterContainerItem>(out WaterContainerItem from))
            {
                return true;
            }

            return AegisRules.AllowTransfer(to, from);
        }
    }

    [HarmonyPatch(typeof(Body), "CombineLiquids")]
    internal static class AegisCombineLiquidsPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(WaterContainerItem wat1, WaterContainerItem wat2)
        {
            // wat1 = 目标（接收），wat2 = 来源（倒出）。
            return AegisRules.AllowTransfer(wat1, wat2);
        }
    }

    [HarmonyPatch(typeof(PlayerCamera), "StartLiquidTransfer")]
    internal static class AegisStartTransferPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(WaterContainerItem wat1, WaterContainerItem wat2)
        {
            return AegisRules.AllowTransfer(wat1, wat2);
        }
    }

    /// <summary>倾倒进度条确认：即使 UI 已经开着，最终搬液体前再拦一次。</summary>
    [HarmonyPatch(typeof(LiquidTransfer), "Finish")]
    internal static class AegisLiquidTransferFinishPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(LiquidTransfer __instance)
        {
            if (__instance == null)
            {
                return true;
            }

            return AegisRules.AllowTransfer(__instance.transferTo, __instance.transferFrom);
        }
    }

    /// <summary>
    /// 安瓿瓶（密封 / 已打开）禁止一切 AddLiquid：其它路径（液体管理器灌入等）也拦住。
    /// 西林瓶不在这里拦，以便注射器仍可向密封瓶注入。
    /// </summary>
    [HarmonyPatch(typeof(WaterContainerItem), "AddLiquid")]
    internal static class AegisAddLiquidPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(WaterContainerItem __instance, ref float __result)
        {
            Item item = __instance != null ? __instance.GetComponent<Item>() : null;
            if (item == null)
            {
                return true;
            }

            if (AegisRules.CanReceiveBlind(item.id))
            {
                return true;
            }

            __result = 0f;
            return false;
        }
    }

    /// <summary>
    /// Aegis 玻璃器皿定价：容器价固定为 1 / 3 / 5，药液价按实例内 LiquidStack 追加。
    ///
    /// 原版 <c>ItemInfo.GetValue</c> 算的是 <c>value * item.condition + 药液价值</c>，
    /// 而水容器的 condition 恰好被 <c>WaterContainerItem.UpdateCondition</c> 写成
    /// 「当前液量 / 容量」：空瓶 condition=0，半瓶 condition&lt;1，容器价会被抹掉或打折。
    /// 这里对 Aegis 玻璃器皿重算为 <c>容器价 + min(药液价值, 50)</c>，
    /// 既保证空瓶仍值 1 / 3 / 5，也和商人库存用的 <c>DefaultValue</c>（value + 药液价）对齐。
    /// 已打开的空瓶容器价为 0，本补丁直接跳过，残留药液仍由原版逻辑计价。
    /// </summary>
    [HarmonyPatch(typeof(ItemInfo), "GetValue")]
    internal static class AegisContainerValuePatch
    {
        [HarmonyPostfix]
        private static void Postfix(ItemInfo __instance, Item item, ref int __result)
        {
            if (__instance == null || item == null)
            {
                return;
            }

            int containerValue = AegisRules.ContainerPriceOf(item.id);
            if (containerValue <= 0)
            {
                return;
            }

            // 与原版一致：药液部分封顶 50。
            float liquidValue = Mathf.Min(AegisRules.LiquidValueOf(item), 50f);
            __result = Mathf.RoundToInt(containerValue + liquidValue);
        }
    }
}
