using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Lumara
{
    /// <summary>
    /// Lumara 便携式应急洗胃机一次性管路：洗胃机的耗材（方案 A，设计稿 §3.1）。
    /// 没有管路机器不能开机；每次洗胃消耗 1 根。只在洗胃时被机器消耗，
    /// 自身不可直接使用。
    /// </summary>
    internal static class GastricLavageTube
    {
        public const string Id = "portable_gastric_lavage_tube";

        /// <summary>贴图键，对应嵌入资源 more_medicine.assets.textures.gastric_lavage_tube.png。</summary>
        private const string SpriteKey = "gastric_lavage_tube";

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            [Id] = "Lumara便携式应急洗胃机一次性管路",
            [Id + "dsc"] =
                "配合Lumara便携式应急洗胃机使用的一次性洗胃管路。",
            [Id + "dscmanual"] =
                "一次性耗材：每根管路只支持一次洗胃，用完即弃，重复使用会造成感染。" +
                "洗胃机在没有装管路时无法开机——出发前多备几根。",
            [Id + "_shifthint"] = "（按住 Shift 展开说明书）",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            [Id] = "Lumara Disposable Tubing for Portable Emergency Gastric Lavage Machine",
            [Id + "dsc"] =
                "A disposable gastric lavage tubing set for the Lumara portable emergency " +
                "gastric lavage machine.",
            [Id + "dscmanual"] =
                "Single-use consumable: one set supports exactly one lavage and is discarded " +
                "afterwards — reusing it causes infection. The lavage machine will not start " +
                "without a tubing set installed; pack a few spares before you set out.",
            [Id + "_shifthint"] = "(Hold Shift to expand the manual)",
        };

        public static void Register()
        {
            ItemRegistrar.Register(new CustomItem(Id)
            {
                Stats = CreateStats,
                // 与机器同为医疗物资池；克隆 scraptube（同为管状材料件）换贴图。
                TemplateSourceId = "scraptube",
                ConfigureTemplate = ConfigureTemplate,
                LocaleZh = Zh,
                LocaleEn = En,
                Recipe = CreateRecipe,
                LootPoolCategory = "medical",
                LootPoolExtraWeight = 0,
                GuardDropChance = 0.02f,
                RebuildLiquidStackOnAwake = false,
            });
        }

        private static ItemInfo CreateStats()
        {
            return new ItemInfo
            {
                category = "medical",
                slotRotation = 0f,
                usable = false,
                usableOnLimb = false,
                // 消耗品：condition 归零即销毁（与绷带同机制），由洗胃机触发。
                destroyAtZeroCondition = true,
                weight = 0.1f,
                scaleWeightWithCondition = false,
                value = 8,
                tags = "medicine",
                rec = new Recognition(6),
            };
        }

        private static void ConfigureTemplate(GameObject clone)
        {
            Sprite sprite = SpriteLoader.Load(SpriteKey);
            if (sprite == null)
            {
                Plugin.Log?.LogError($"gastric lavage tube template: sprite '{SpriteKey}' missing");
            }
            else if (clone.TryGetComponent<SpriteRenderer>(out SpriteRenderer renderer))
            {
                renderer.sprite = sprite;
            }

            // 克隆源是材料件，理论上有液体/电池组件；防御性拆掉，
            // 免得管路被当成容器或带电设备参与交互。
            StripEquipmentComponents(clone);
        }

        /// <summary>拆掉液体容器与电池能力，保持管路是纯粹的消耗品。</summary>
        private static void StripEquipmentComponents(GameObject clone)
        {
            for (int i = clone.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = clone.transform.GetChild(i);
                if (child != null && child.name == "LiquidFill")
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            WaterContainerItem container = clone.GetComponent<WaterContainerItem>();
            if (container != null)
            {
                Object.DestroyImmediate(container);
            }

            BatteryItem battery = clone.GetComponent<BatteryItem>();
            if (battery != null)
            {
                Object.DestroyImmediate(battery);
            }

            Item item = clone.GetComponent<Item>();
            if (item != null)
            {
                item.battery = null;
            }
        }

        private static Recipe CreateRecipe()
        {
            return new Recipe
            {
                INT = 10,
                category = Recipes.RecipeCategory.Medicine,
                result = new RecipeResult
                {
                    id = Id,
                    resultCondition = 1f,
                },
                items = new List<RecipeItem>
                {
                    // 塑料 + 废管：PVC 管路的简易复刻。
                    new RecipeItem(0f) { specificId = "plasticchunk" },
                    new RecipeItem(0f) { specificId = "scraptube" },
                },
            };
        }
    }
}
