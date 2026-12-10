using System;
using HarmonyLib;
using UnityEngine;

namespace more_medicine.Items.Veltorine
{
    /// <summary>
    /// 昂丹司琼窗口内压住呕吐：给 Vomiter.Update 加 postfix，把 vomitTime 每秒排空。
    /// vomitTime 是 private [SerializeField]，用缓存的 FieldRef 取 ref 直接改。
    /// 原版只以 sickness×0.01/s 的速度累积 vomitTime，1.2/s 的排空足以让窗口内不再吐。
    /// 补丁必须是独立类 + 类级 [HarmonyPatch]，否则会被 Harmony 静默跳过。
    /// </summary>
    [HarmonyPatch(typeof(Vomiter), "Update")]
    internal static class VeltorineOndansetronPatches
    {
        /// <summary>窗口内每秒排空的呕吐计时（秒）。</summary>
        public const float DrainPerSecond = 1.2f;

        /// <summary>缓存的字段引用：避免每帧反射查找 vomitTime。</summary>
        private static readonly AccessTools.FieldRef<Vomiter, float> vomitTimeRef =
            AccessTools.FieldRefAccess<Vomiter, float>("vomitTime");

        [HarmonyPostfix]
        private static void Postfix(Vomiter __instance)
        {
            try
            {
                if (__instance == null
                    || !__instance.TryGetComponent(out Body body)
                    || body == null
                    || !body.TryGetComponent(out VeltorineOndansetronEffect effect)
                    || !effect.ActiveInWindow)
                {
                    return;
                }

                ref float vt = ref vomitTimeRef(__instance);
                vt = Mathf.Max(0f, vt - DrainPerSecond * Time.deltaTime);
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"veltorine ondansetron vomit patch failed: {e}");
            }
        }
    }
}
