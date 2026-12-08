using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Eloxine
{
    /// <summary>
    /// Eloxine重组凝血因子Ⅶ注射笔：物品定义、配方、掉落、语言与运行时 prefab。
    /// 稀缺定位——快速控制大型内出血；外出血需扎对部位且收益有限。
    /// 药效走 <see cref="EloxineFactor7Effect"/>，用尽后转统一 <see cref="EloxineWasteItem"/>。
    /// </summary>
    internal static class EloxineFactor7Item
    {
        public const string Id = "eloxine_factor7";

        /// <summary>10 mL 一次性容器：重组凝血因子Ⅶ（促凝剂代）7 mL + 生理盐水 3 mL。</summary>
        public const float Capacity = 10f;
        public const float FactorMl = 7f;
        public const float SalineMl = 3f;

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            [Id] = "Eloxine重组凝血因子Ⅶ注射笔",
            [Id + "dsc"] =
                "由Eloxine出品的重组凝血因子Ⅶ注射笔，用于快速控制大型内出血。",
            [Id + "dscmanual"] =
                "说明书上有写：内出血时任意部位注射均可，约半分钟把内出血压到轻微；" +
                "外出血须直接扎在出血部位，效果较慢且有限。" +
                "没有内出血、或外出血时扎错部位，会显著升高血液粘稠与中风风险。稀缺急救物资，勿作日常消耗。",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            [Id] = "Eloxine Recombinant Coagulation Factor VII Autoinjector",
            [Id + "dsc"] =
                "An Eloxine recombinant factor VII autoinjector for rapid control of major internal bleeding.",
            [Id + "dscmanual"] =
                "The manual says: inject anywhere for internal bleeding (controlled to mild in about 30 seconds); " +
                "for external bleeding inject directly into the bleeding limb (slower and limited). " +
                "If there is no internal bleeding, or the wrong site is used for external bleeding, " +
                "blood viscosity and stroke risk rise sharply. Rare emergency stock—not for routine use.",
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
                Recipe = CreateRecipe,
                // 稀缺：药品池仅 InitializePool 的 1 份、不额外加权、不进守卫掉落。
                LootPoolCategory = "drug",
                LootPoolExtraWeight = 0,
                GuardDropChance = 0f,
                RebuildLiquidStackOnAwake = true,
            });
        }

        private static ItemInfo CreateStats()
        {
            return new LiquidItemInfo
            {
                category = "drug",
                slotRotation = 0f,
                usable = false,
                usableOnLimb = true,
                destroyAtZeroCondition = false,
                combineable = true,
                weight = 0.05f,
                scaleWeightWithCondition = true,
                capacity = Capacity,
                autoFill = false,
                defaultContents = new List<LiquidStack>
                {
                    // 促凝剂作因子载体液体；真正疗效由 EloxineFactor7Effect 接管，
                    // 注入路径故意不走原生 onHealthUse，以免粘稠被 +1.75 打乱。
                    new LiquidStack("procoagulant", FactorMl),
                    new LiquidStack("saline", SalineMl),
                },
                useLimbAction = UseOnLimb,
                // 稀缺大型内出血底牌：压过纳洛酮（15），与肾上腺素笔同级或略高。
                value = 50,
                tags = "medicine",
                rec = new Recognition(7),
            };
        }

        private static void ConfigureTemplate(GameObject clone)
        {
            WaterContainerItem container = clone.GetComponent<WaterContainerItem>();
            if (container != null)
            {
                container.stack = new List<LiquidStack>
                {
                    new LiquidStack("procoagulant", FactorMl),
                    new LiquidStack("saline", SalineMl),
                };
            }

            clone.AddComponent<EloxineFactor7SpentWatcher>();
        }

        private static void UseOnLimb(Limb limb, Item item)
        {
            if (limb == null || limb.body == null || limb.prostheticInfo.hasProsthetic || item == null)
            {
                return;
            }

            if (!item.TryGetComponent(out WaterContainerItem container) || container.CurrentTotal <= 0f)
            {
                return;
            }

            float factor = container.AmountOf("procoagulant");
            if (factor <= 0f)
            {
                // 被灌成别的液体：只按普通注射处理，不触发凝血逻辑。
                Sound.Play("syringe", limb.body.transform.position);
                container.Inject(limb);
                ConvertToWasteIfEmptied(item, container);
                return;
            }

            Sound.Play("syringe", limb.body.transform.position);
            WoundView.view.AddImageToLimb(limb, Resources.Load<Sprite>("Special/injectionWound"), flip: false);

            float potency = Mathf.Clamp01(factor / FactorMl);
            EloxineFactor7Effect.Apply(limb.body, limb, potency);

            // 疗效完全自定义：排空药液但不走原生 procoagulant.onHealthUse（避免粘稠数值被叠加打乱）。
            DiscardLiquid(container);
            ConvertToWasteIfEmptied(item, container);
        }

        private static void DiscardLiquid(WaterContainerItem container)
        {
            if (container.CurrentTotal <= 0f)
            {
                return;
            }

            container.Drain(container.CalculateDrain(container.CurrentTotal));
        }

        public static void ConvertToWaste(Item item)
        {
            if (item == null || item.id != Id)
            {
                return;
            }

            item.id = EloxineWasteItem.Id;
            item.condition = 0f;
            EloxineWasteItem.StripLiquidContainer(item.gameObject, immediate: false);
            Plugin.Log?.LogDebug($"eloxine_factor7 emptied at {item.transform.position} -> {EloxineWasteItem.Id}");
        }

        private static void ConvertToWasteIfEmptied(Item item, WaterContainerItem container)
        {
            if (container != null && container.CurrentTotal <= 0f)
            {
                ConvertToWaste(item);
            }
        }

        private static Recipe CreateRecipe()
        {
            return new Recipe
            {
                // 高于普通笔：接近原版促凝剂 INT14，体现生物制剂门槛。
                INT = 13,
                category = Recipes.RecipeCategory.Medicine,
                result = new RecipeResult
                {
                    id = Id,
                    dontDrainResultLiquid = true,
                    resultCondition = 1f,
                },
                items = new List<RecipeItem>
                {
                    new RecipeItem(FactorMl)
                    {
                        specificId = "procoagulant",
                        isLiquid = true,
                    },
                    new RecipeItem(SalineMl)
                    {
                        specificId = "saline",
                        isLiquid = true,
                    },
                },
            };
        }
    }

    /// <summary>药液一被排空就就地换成统一的 <see cref="EloxineWasteItem"/>。</summary>
    public sealed class EloxineFactor7SpentWatcher : MonoBehaviour
    {
        private Item item;
        private WaterContainerItem container;

        private void Awake()
        {
            item = GetComponent<Item>();
            container = GetComponent<WaterContainerItem>();
        }

        private void Update()
        {
            if (item == null || item.id != EloxineFactor7Item.Id || container == null)
            {
                return;
            }

            if (container.CurrentTotal > 0f)
            {
                return;
            }

            EloxineFactor7Item.ConvertToWaste(item);
        }
    }
}
