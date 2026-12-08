using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace more_medicine.Core
{
    /// <summary>
    /// 自定义物品统一注册入口。新物品只需 <c>ItemRegistrar.Register(new CustomItem(...){ ... })</c>
    /// 一次调用；物品表 / 配方 / 语言 / 掉落 / prefab / 补丁都由这里收口，
    /// 避免再踩 Eloxine 早期那种「少补一步就静默失效」的坑。
    /// </summary>
    public static class ItemRegistrar
    {
        private static readonly Dictionary<string, CustomItem> items = new Dictionary<string, CustomItem>(StringComparer.Ordinal);
        private static readonly Dictionary<string, GameObject> templates = new Dictionary<string, GameObject>(StringComparer.Ordinal);

        public static IEnumerable<CustomItem> All => items.Values;

        public static void Register(CustomItem item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (items.ContainsKey(item.Id))
            {
                Plugin.Log?.LogWarning($"item '{item.Id}' already registered, ignoring duplicate");
                return;
            }

            items[item.Id] = item;
            Plugin.Log?.LogInfo($"queued custom item '{item.Id}'");
        }

        public static bool IsRegistered(string id)
        {
            return id != null && items.ContainsKey(id);
        }

        public static bool TryGet(string id, out CustomItem item)
        {
            if (id == null)
            {
                item = null;
                return false;
            }

            return items.TryGetValue(id, out item);
        }

        /// <summary>物品表就绪后：写入 GlobalItems、语言、名字、掉落池、prefab 并自检。</summary>
        public static void EnsureRegisteredAll()
        {
            if (Item.GlobalItems == null || items.Count == 0)
            {
                return;
            }

            foreach (CustomItem item in items.Values)
            {
                if (!Item.GlobalItems.ContainsKey(item.Id))
                {
                    if (item.Stats == null)
                    {
                        Plugin.Log?.LogError($"item '{item.Id}' has no Stats factory");
                        continue;
                    }

                    Item.GlobalItems[item.Id] = item.Stats();
                    Plugin.Log?.LogInfo($"registered item '{item.Id}'");
                }
            }

            EnsureLocalesAll();
            RefreshNamesAll();
            RebuildLootPools();

            foreach (CustomItem item in items.Values)
            {
                EnsureTemplate(item.Id);
                VerifyPrefabVisible(item.Id);
            }
        }

        /// <summary>配方表重建后补回所有自定义配方。</summary>
        public static void EnsureRecipesAll()
        {
            if (Recipes.recipes == null)
            {
                return;
            }

            foreach (CustomItem item in items.Values)
            {
                EnsureRecipe(item);
            }
        }

        /// <summary>语言重载后补回词条并刷新显示名。</summary>
        public static void EnsureLocalesAll()
        {
            foreach (CustomItem item in items.Values)
            {
                EnsureLocale(item);
            }

            // 新增药液等非物品词条也在这里统一补回去。
            LocaleExtras.Apply();
        }

        public static void RefreshNamesAll()
        {
            foreach (CustomItem item in items.Values)
            {
                RefreshNames(item);
            }
        }

        public static void EnsureRecipe(CustomItem item)
        {
            if (item?.Recipe == null || Recipes.recipes == null)
            {
                return;
            }

            if (Recipes.recipes.Any(r => r != null && r.result != null && r.result.id == item.Id))
            {
                return;
            }

            Recipe recipe = item.Recipe();
            if (recipe == null || recipe.result == null || recipe.result.id != item.Id)
            {
                Plugin.Log?.LogError($"recipe factory for '{item.Id}' returned null or wrong result id");
                return;
            }

            // 复刻 SetUpRecipes 末尾的收尾逻辑（索引 / specific / ignoredId）。
            recipe.index = Recipes.recipes.Count;
            if (recipe.items != null)
            {
                foreach (RecipeItem ingredient in recipe.items)
                {
                    if (!string.IsNullOrEmpty(ingredient.specificId))
                    {
                        ingredient.specific = true;
                    }

                    ingredient.ignoredId = recipe.result.id;
                }
            }

            Recipes.recipes.Add(recipe);
            Plugin.Log?.LogInfo($"registered recipe for '{item.Id}'");
        }

        public static void EnsureLocale(CustomItem item)
        {
            if (item == null)
            {
                return;
            }

            Language lang = Locale.currentLang;
            if (lang == null)
            {
                return;
            }

            bool chinese = Locale.currentLangName != null && Locale.currentLangName.StartsWith("zh");
            IReadOnlyDictionary<string, string> table = chinese ? item.LocaleZh : item.LocaleEn;
            if (table == null)
            {
                return;
            }

            foreach (KeyValuePair<string, string> pair in table)
            {
                // Id 与 Id+"dsc" 是物品名/描述，进 main；其余（提示语等）进 other。
                if (pair.Key == item.Id || pair.Key == item.Id + "dsc")
                {
                    if (lang.main != null)
                    {
                        lang.main[pair.Key] = pair.Value;
                    }
                }
                else if (lang.other != null)
                {
                    lang.other[pair.Key] = pair.Value;
                }
            }
        }

        public static void RefreshNames(CustomItem item)
        {
            if (item == null || Item.GlobalItems == null || !Item.GlobalItems.TryGetValue(item.Id, out ItemInfo info))
            {
                return;
            }

            if (Locale.currentLang == null)
            {
                // 会触发 LoadLanguage 的后缀补丁，把我们的词条一起塞进去。
                Locale.LoadLanguage();
            }

            info.fullName = Locale.GetItem(item.Id);
            info.description = Locale.GetItem(item.Id + "dsc");
            info.SetTags();
        }

        /// <summary>
        /// 重建掉落池：只要有任何自定义物品声明了类别就先 <see cref="ItemLootPool.InitializePool"/>
        /// （把 GlobalItems 里全部物品按 category 收进池），再给声明了额外权重的物品追加份数。
        /// 权重为 0 也要重建——SetupItems 末尾那次 InitializePool 发生在我们注册之前。
        /// </summary>
        public static void RebuildLootPools()
        {
            bool any = items.Values.Any(i => !string.IsNullOrEmpty(i.LootPoolCategory));
            if (!any)
            {
                return;
            }

            ItemLootPool.InitializePool();
            if (ItemLootPool.pool == null)
            {
                return;
            }

            foreach (CustomItem item in items.Values)
            {
                if (item.LootPoolExtraWeight <= 0 || string.IsNullOrEmpty(item.LootPoolCategory))
                {
                    continue;
                }

                if (!ItemLootPool.pool.TryGetValue(item.LootPoolCategory, out List<string> pool))
                {
                    continue;
                }

                for (int i = 0; i < item.LootPoolExtraWeight; i++)
                {
                    pool.Add(item.Id);
                }
            }
        }

        public static void EnsureTemplate(string id)
        {
            if (string.IsNullOrEmpty(id) || !items.TryGetValue(id, out CustomItem item))
            {
                return;
            }

            if (templates.TryGetValue(id, out GameObject existing) && existing != null)
            {
                return;
            }

            if (Item.GlobalItems == null || !Item.GlobalItems.ContainsKey(id))
            {
                return;
            }

            GameObject clone = BuildTemplateObject(item);
            if (clone == null)
            {
                return;
            }

            templates[id] = clone;
            Plugin.Log?.LogInfo($"created runtime prefab for '{id}'");
        }

        public static bool TryGetTemplate(string id, out GameObject template)
        {
            template = null;
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            EnsureTemplate(id);
            if (templates.TryGetValue(id, out GameObject found) && found != null)
            {
                template = found;
                return true;
            }

            return false;
        }

        public static bool ShouldRebuildLiquidStack(string id)
        {
            return TryGet(id, out CustomItem item) && item.RebuildLiquidStackOnAwake;
        }

        /// <summary>守卫死亡时按各物品的 GuardDropChance 追加掉落。</summary>
        public static void TryGuardDrops(GuardScript guard)
        {
            if (guard == null)
            {
                return;
            }

            foreach (CustomItem item in items.Values)
            {
                if (item.GuardDropChance <= 0f)
                {
                    continue;
                }

                if (!TryGetTemplate(item.Id, out _))
                {
                    continue;
                }

                if (UnityEngine.Random.value >= item.GuardDropChance)
                {
                    continue;
                }

                Utils.Create(item.Id, guard.transform.position, UnityEngine.Random.value * 360f);
            }
        }

        private static GameObject BuildTemplateObject(CustomItem item)
        {
            GameObject clone;

            if (item.BuildTemplate != null)
            {
                clone = item.BuildTemplate();
                if (clone == null)
                {
                    Plugin.Log?.LogError($"BuildTemplate for '{item.Id}' returned null");
                    return null;
                }
            }
            else if (!string.IsNullOrEmpty(item.TemplateSourceId))
            {
                GameObject source = Resources.Load<GameObject>(item.TemplateSourceId);
                if (source == null)
                {
                    Plugin.Log?.LogError($"failed to load source prefab '{item.TemplateSourceId}', item '{item.Id}' will not spawn");
                    return null;
                }

                clone = UnityEngine.Object.Instantiate(source);
                clone.name = item.Id;

                Item itemComponent = clone.GetComponent<Item>();
                if (itemComponent != null)
                {
                    itemComponent.id = item.Id;
                    itemComponent.condition = 1f;
                }

                item.ConfigureTemplate?.Invoke(clone);

                // 远离地图，避免被玩家看到或捡到。
                clone.transform.position = new Vector3(0f, -50000f, 0f);
            }
            else
            {
                Plugin.Log?.LogError($"item '{item.Id}' has neither TemplateSourceId nor BuildTemplate");
                return null;
            }

            // BuildTemplate 路径也统一补 id（若组件还在）。
            Item finalItem = clone.GetComponent<Item>();
            if (finalItem != null && string.IsNullOrEmpty(finalItem.id))
            {
                finalItem.id = item.Id;
            }

            if (item.BuildTemplate != null)
            {
                item.ConfigureTemplate?.Invoke(clone);
            }

            return clone;
        }

        /// <summary>
        /// 世界启动时自检：确认泛型 Resources.Load&lt;GameObject&gt;(id) 也能拿到模板，
        /// 并实际克隆一次检查 id / 液体 / 条件是否正确。
        /// </summary>
        private static void VerifyPrefabVisible(string id)
        {
            try
            {
                GameObject probe = Resources.Load<GameObject>(id);
                if (probe == null)
                {
                    Plugin.Log?.LogWarning($"generic Resources.Load<GameObject>(\"{id}\") returned null");
                    return;
                }

                Plugin.Log?.LogInfo($"generic load of '{id}' ok ({probe.name})");

                GameObject test = UnityEngine.Object.Instantiate(probe);
                Item testItem = test.GetComponent<Item>();
                WaterContainerItem testContainer = test.GetComponent<WaterContainerItem>();
                string contents = testContainer == null || testContainer.stack == null
                    ? "null"
                    : string.Join("+", testContainer.stack.Select(s => $"{s.liquidId}:{s.amount}"));
                Plugin.Log?.LogInfo($"clone check: id={testItem?.id}, contents={contents}, condition={testItem?.condition}");
                UnityEngine.Object.Destroy(test);
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"{id} clone self-check threw: {e}");
            }
        }
    }
}
