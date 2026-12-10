namespace more_medicine.Items.RouteFixes
{
    /// <summary>
    /// 胺碘酮 / 血管加压素的口服途径修复。
    ///
    /// 原版现状（game-source/Liquids.cs）：
    /// - amiodarone：抗纤颤效果挂在 onHealthUse（注射），onDrink 只加 sicknessAmount；
    /// - vasopressin：注射是 bloodPressureChangeFromMedicine -= ml/20×120，
    ///   口服只有 −ml/20×10（1/12 的强度）。
    /// 两种原版瓶 usable = true、usableOnLimb = false，玩家一按「使用」就是白喝。
    ///
    /// 这里照 NitroprussideSolution 的写法：
    /// - 两个液体的 onDrink 置成空实现（这两药只能注射，口服无效）；
    /// - 原版瓶禁用「使用」动作（见 <see cref="OralRouteFixesPatches"/>），
    ///   药液仍可按原版方式抽进注射器注射。
    /// </summary>
    public static class OralRouteFixes
    {
        /// <summary>要改成「口服无效」的原版药液 id。</summary>
        public static readonly string[] LiquidIds = { "amiodarone", "vasopressin" };

        /// <summary>要禁用「使用」动作的原版物品 id（与药液同名）。</summary>
        public static readonly string[] BottleItemIds = { "amiodarone", "vasopressin" };

        public static void Register()
        {
            // Liquids.Registry 是静态字段、初始化一次且不会被重建，
            // 所以在 Plugin.Awake 里改 onDrink 是安全的：改的就是同一份 LiquidType 实例。
            foreach (string liquidId in LiquidIds)
            {
                PatchOralUseless(liquidId);
            }
        }

        /// <summary>把某药液的口服回调置空：这两药只能注射，口服无效。</summary>
        private static void PatchOralUseless(string liquidId)
        {
            if (!Liquids.Registry.TryGetValue(liquidId, out LiquidType liquid) || liquid == null)
            {
                Plugin.Log?.LogError($"oral route fix: liquid '{liquidId}' not found in Liquids.Registry");
                return;
            }

            liquid.onDrink = (float ml, Body body) =>
            {
                // 口服无效：胺碘酮不抗纤颤、血管加压素不升压，也不白送 sickness。
            };

            Plugin.Log?.LogInfo($"oral route fix: '{liquidId}' onDrink disabled (inject-only)");
        }

        /// <summary>
        /// 原版胺碘酮 / 血管加压素瓶的「使用」就是口服；既然口服无效，禁掉该动作，
        /// 避免玩家一按使用就白白倒掉 50 mL。药液仍可按原版方式抽进注射器。
        /// </summary>
        public static void DisableOralUseOnVanillaBottles()
        {
            if (Item.GlobalItems == null)
            {
                return;
            }

            foreach (string itemId in BottleItemIds)
            {
                if (!Item.GlobalItems.TryGetValue(itemId, out ItemInfo info) || info == null)
                {
                    continue;
                }

                info.usable = false;
                info.useAction = null;
            }
        }
    }
}
