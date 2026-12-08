using System;
using System.Collections.Generic;
using UnityEngine;

namespace more_medicine.Core
{
    /// <summary>
    /// 一件自定义物品的完整描述。填好字段后交给 <see cref="ItemRegistrar.Register"/>，
    /// 注册器会统一处理 GlobalItems、语言、配方收尾、掉落池、运行时 prefab 与相关 Harmony 补丁。
    /// </summary>
    public sealed class CustomItem
    {
        public CustomItem(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("item id is required", nameof(id));
            }

            Id = id;
        }

        /// <summary>物品 id（也是 Resources.Load 路径与语言键前缀）。</summary>
        public string Id { get; }

        /// <summary>返回 ItemInfo / LiquidItemInfo 等；每次注册只调用一次。</summary>
        public Func<ItemInfo> Stats { get; set; }

        /// <summary>克隆用的源 prefab id（如 "combatpen"）。与 <see cref="BuildTemplate"/> 二选一。</summary>
        public string TemplateSourceId { get; set; }

        /// <summary>克隆源 prefab 后的额外配置（液体、位置等）。Id / condition 由注册器先写好。</summary>
        public Action<GameObject> ConfigureTemplate { get; set; }

        /// <summary>完全自建模板；设置后忽略 <see cref="TemplateSourceId"/>。</summary>
        public Func<GameObject> BuildTemplate { get; set; }

        /// <summary>
        /// 中文词条。键等于 Id 或 Id+"dsc" 进 lang.main，其余进 lang.other。
        /// </summary>
        public IReadOnlyDictionary<string, string> LocaleZh { get; set; }

        /// <summary>英文词条，规则同 <see cref="LocaleZh"/>。</summary>
        public IReadOnlyDictionary<string, string> LocaleEn { get; set; }

        /// <summary>返回合成配方；注册器会补 index / specific / ignoredId。</summary>
        public Func<Recipe> Recipe { get; set; }

        /// <summary>额外塞进的掉落池分类（如 "drug"）；null 表示不改掉落池。</summary>
        public string LootPoolCategory { get; set; }

        /// <summary>在原池基础上额外插入的份数（原池已含 1 份本体）。</summary>
        public int LootPoolExtraWeight { get; set; }

        /// <summary>守卫死亡时的追加掉落概率；0 表示不追加。</summary>
        public float GuardDropChance { get; set; }

        /// <summary>
        /// 克隆出的实例在 WaterContainerItem.Awake 前清空 stack，
        /// 避免 Unity 不深拷贝 LiquidStack 列表导致多实例共享同一份液体。
        /// </summary>
        public bool RebuildLiquidStackOnAwake { get; set; } = true;
    }
}
