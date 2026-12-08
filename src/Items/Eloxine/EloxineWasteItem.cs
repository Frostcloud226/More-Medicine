using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Eloxine
{
    /// <summary>
    /// 全系 Eloxine 笔打空后统一留下的废弃容器（肾上腺素笔、纳洛酮笔等共用）。
    /// 它刻意没有配方、没有掉落池权重、没有守卫掉落、也不可交易：
    /// 只能由用空的 Eloxine 就地转换而来。
    /// 运行时模板在克隆 combatpen 之后直接拆掉 WaterContainerItem，
    /// 因此它连“液体容器”这个概念都不存在——既不能注射，也灌不进任何液体。
    /// </summary>
    internal static class EloxineWasteItem
    {
        public const string Id = "eloxine_waste";

        /// <summary>废弃容器整体压暗，和未使用的新笔区分开。</summary>
        public static readonly Color Tint = new Color(0.58f, 0.55f, 0.52f, 1f);

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            [Id] = "Eloxine废弃注射笔",
            [Id + "dsc"] =
                "一个已经打空的Eloxine注射笔。",
            [Id + "dscmanual"] =
                "药液已经打空，由于该笔没有可重复使用的设计，无法替换针头或灌入药液，只能当做垃圾处理。",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            [Id] = "Discarded Eloxine Autoinjector",
            [Id + "dsc"] =
                "A spent Eloxine autoinjector.",
            [Id + "dscmanual"] =
                "The medication has been fully discharged. As this autoinjector is not designed " +
                "to be reusable, the needle cannot be replaced and it cannot be refilled; it can " +
                "only be disposed of as waste.",
        };

        public static void Register()
        {
            ItemRegistrar.Register(new CustomItem(Id)
            {
                Stats = CreateStats,
                TemplateSourceId = "combatpen",
                ConfigureTemplate = ConfigureTemplate,
                LocaleZh = Zh,
                LocaleEn = En,
                // 没有液体组件，也就不需要按 defaultContents 重建 stack。
                RebuildLiquidStackOnAwake = false,
            });
        }

        private static ItemInfo CreateStats()
        {
            return new ItemInfo
            {
                // 独立分类：游戏里的掉落池按 category 建表，而尸体 / 建筑 / 商人只认
                // medical / food / water / tool / drug / container / utility / custom 这几类，
                // 所以 "waste" 永远不会被任何随机掉落抽到。
                category = "waste",
                slotRotation = 0f,
                usable = false,
                usableOnLimb = false,
                // 用尽但不再销毁：普通 ItemInfo（不是 LiquidItemInfo），连 capacity / autoFill 都没有。
                destroyAtZeroCondition = false,
                combineable = false,
                weight = 0.05f,
                scaleWeightWithCondition = false,
                value = 0,
                // untradeable 同时挡住商人库存与水晶的随机掉落。
                untradeable = true,
                tags = "",
                rec = new Recognition(0),
            };
        }

        private static void ConfigureTemplate(GameObject clone)
        {
            StripLiquidContainer(clone, immediate: true);

            Item item = clone.GetComponent<Item>();
            if (item != null)
            {
                item.condition = 0f;
            }
        }

        /// <summary>
        /// 拆掉物体上一切“能装液体”的东西：WaterContainerItem 组件、它生成的液面贴图子物体，
        /// 并把精灵压暗。模板上必须立刻拆（immediate），否则之后克隆出的每个实例都会带着组件；
        /// 场景里已有的物体用延迟 Destroy 即可，避免在游戏逻辑回调里立即销毁组件。
        /// </summary>
        public static void StripLiquidContainer(GameObject go, bool immediate)
        {
            if (go == null)
            {
                return;
            }

            // 液面贴图是 WaterContainerItem.Start 建的独立子物体，组件没了它也不会自己消失。
            // 模板本身也可能已经生成过一个，所以按名字全部清掉。
            for (int i = go.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = go.transform.GetChild(i);
                if (child == null || child.name != "LiquidFill")
                {
                    continue;
                }

                if (immediate)
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
                else
                {
                    // 先关掉再延迟销毁：本帧渲染时组件的 OnWillRenderObject 还会碰到这个 renderer。
                    child.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(child.gameObject);
                }
            }

            WaterContainerItem container = go.GetComponent<WaterContainerItem>();
            if (container != null)
            {
                if (immediate)
                {
                    UnityEngine.Object.DestroyImmediate(container);
                }
                else
                {
                    UnityEngine.Object.Destroy(container);
                }
            }

            SpriteRenderer renderer = go.GetComponent<SpriteRenderer>();
            if (renderer != null)
            {
                renderer.color = Tint;
            }
        }
    }
}
