using System;
using HarmonyLib;
using UnityEngine;

namespace more_medicine.Core
{
    // 所有「按注册表驱动」的 Harmony 入口集中在这里，新物品不必再写补丁类。
    //
    // 注意（本机 BepInEx 自带 Harmony 2.9 的行为）：PatchAll 对“只有方法级 [HarmonyPatch]、
    // 没有类级 [HarmonyPatch]”的类会在构造时提前返回，补丁被静默跳过。
    // 因此每个补丁必须写成独立的类 + 类级 [HarmonyPatch] 目标。

    /// <summary>物品表初始化完成后注册全部自定义物品（不替换原方法，避免和其它 mod 冲突）。</summary>
    [HarmonyPatch(typeof(Item), "SetupItems")]
    internal static class AfterSetupItemsPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                ItemRegistrar.EnsureRegisteredAll();
                ItemRegistrar.EnsureRecipesAll();
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"custom item setup failed: {e}");
            }
        }
    }

    /// <summary>配方表每次重开都会重建，补回所有自定义配方。</summary>
    [HarmonyPatch(typeof(Recipes), "SetUpRecipes")]
    internal static class AfterSetUpRecipesPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                ItemRegistrar.EnsureRecipesAll();
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"custom recipe setup failed: {e}");
            }
        }
    }

    /// <summary>切换语言会重新读 json，补回我们注入的词条。</summary>
    [HarmonyPatch(typeof(Locale), "LoadLanguage")]
    internal static class AfterLoadLanguagePatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                ItemRegistrar.EnsureLocalesAll();
                ItemRegistrar.RefreshNamesAll();
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"custom locale setup failed: {e}");
            }
        }
    }

    /// <summary>
    /// 游戏没有自定义物品的资源文件：所有 Resources.Load(id) 都返回运行时模板。
    /// Utils.Create / 存档读取 / 控制台刷物品都走这里，因此不需要改它们的调用点。
    ///
    /// 必须补在非泛型的 Load(string, Type) 上：它是 Load(string) 与 Load&lt;T&gt;(string)
    /// 唯一的公共出口。直接补 Load&lt;GameObject&gt; 会因 Mono 泛型共享代码把其它
    /// Load&lt;T&gt;（比如 TMP 的 Load&lt;TMP_Settings&gt;）一起打坏，导致全游戏文字消失。
    /// </summary>
    [HarmonyPatch(typeof(Resources), "Load", new Type[] { typeof(string), typeof(Type) })]
    internal static class ResourcesLoadPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(string path, ref UnityEngine.Object __result)
        {
            if (!ItemRegistrar.IsRegistered(path))
            {
                return true;
            }

            // 模板可能因为换场景/重开世界被销毁，这里按需重建。
            if (!ItemRegistrar.TryGetTemplate(path, out GameObject template))
            {
                return true;
            }

            __result = template;
            return false;
        }
    }

    /// <summary>合成界面用 Resources.Load&lt;GameObject&gt;(id) 取图标。</summary>
    [HarmonyPatch(typeof(Recipe), "resultSprite", MethodType.Getter)]
    internal static class RecipeResultSpritePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Recipe __instance, ref (Sprite, Color) __result)
        {
            if (__instance?.result == null || !ItemRegistrar.IsRegistered(__instance.result.id))
            {
                return true;
            }

            if (!ItemRegistrar.TryGetTemplate(__instance.result.id, out GameObject template))
            {
                return true;
            }

            SpriteRenderer renderer = template.GetComponent<SpriteRenderer>();
            __result = (renderer != null ? renderer.sprite : null, Color.white);
            return false;
        }
    }

    /// <summary>
    /// 克隆模板时 Unity 不会深拷贝非 [Serializable] 的 LiquidStack 列表；
    /// 显式清空让 Awake 按 defaultContents 重新生成，避免多个实例共享同一份液体。
    /// </summary>
    [HarmonyPatch(typeof(WaterContainerItem), "Awake")]
    internal static class WaterContainerAwakePatch
    {
        [HarmonyPrefix]
        private static void Prefix(WaterContainerItem __instance)
        {
            if (__instance == null)
            {
                return;
            }

            Item item = __instance.GetComponent<Item>();
            if (item != null && ItemRegistrar.ShouldRebuildLiquidStack(item.id))
            {
                __instance.stack = null;
            }
        }
    }

    /// <summary>战斗注射笔可能掉落的地方（守卫）按注册表追加判定。</summary>
    [HarmonyPatch(typeof(GuardScript), "Die")]
    internal static class AfterGuardDiePatch
    {
        [HarmonyPostfix]
        private static void Postfix(GuardScript __instance)
        {
            try
            {
                ItemRegistrar.TryGuardDrops(__instance);
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"guard drop failed: {e}");
            }
        }
    }

    /// <summary>
    /// 自定义注射笔的悬浮说明：dsc 只是摘要，按住 expanddesc（默认 Shift）时
    /// 在摘要后拼上 dscmanual 说明书；未展开时补一行展开提示。
    /// ItemHoverDescription 每帧被 hover 路径调用，因此按住 Shift 即时生效。
    /// </summary>
    [HarmonyPatch(typeof(PlayerCamera), "ItemHoverDescription")]
    internal static class ItemHoverDescriptionPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Item item, ref (string, string) __result)
        {
            try
            {
                if (item == null || !item.Stats.rec.recognizable || !ItemRegistrar.IsRegistered(item.id))
                {
                    return;
                }

                string shortDesc = item.Stats.description;
                if (string.IsNullOrEmpty(shortDesc) || !__result.Item2.StartsWith(shortDesc, System.StringComparison.Ordinal))
                {
                    return;
                }

                string manualKey = item.id + "dscmanual";
                string manual = Locale.GetOther(manualKey);
                if (string.IsNullOrEmpty(manual) || manual == manualKey)
                {
                    return;
                }

                // 玩家可关掉“总是展开说明”；两种展开来源都认。
                bool expand = Input.GetKey(KeyBinds.GetBind("expanddesc")) || PlayerCamera.alwaysExpandDescriptions;
                string rest = __result.Item2.Substring(shortDesc.Length);

                if (expand)
                {
                    __result.Item2 = shortDesc + "\n\n" + manual + rest;
                }
                else
                {
                    // 展开提示词条按系列取：先找本物品自己的 <id>_shifthint，
                    // 没有再退回 Eloxine 注册的共用键（老词条，行为保持不变）。
                    string hintKey = item.id + "_shifthint";
                    string hint = Locale.GetOther(hintKey);
                    if (string.IsNullOrEmpty(hint) || hint == hintKey)
                    {
                        hintKey = "eloxine_shifthint";
                        hint = Locale.GetOther(hintKey);
                        if (string.IsNullOrEmpty(hint) || hint == hintKey)
                        {
                            return;
                        }
                    }

                    __result.Item2 = shortDesc + hint + rest;
                }
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"expand description failed: {e}");
            }
        }
    }
}
