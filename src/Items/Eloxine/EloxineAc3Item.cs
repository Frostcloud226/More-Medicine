using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Eloxine
{
    /// <summary>
    /// Eloxine AC3型兴奋剂注射笔：民用长效提神笔。
    /// 只给亢奋（<c>caffeinated</c> / 精力 Moodle），不触发肾上腺素、氧脉素等；
    /// 亢奋时效长于原版战斗笔。推荐躯干/大臂/大腿，其余部位减半；
    /// 无论扎哪都会让注射部位瞬时 −5 肌肉健康度。
    /// 比制式战斗笔便宜、更常见。用尽后转统一 <see cref="EloxineWasteItem"/>。
    /// </summary>
    internal static class EloxineAc3Item
    {
        public const string Id = "eloxine_ac3";

        /// <summary>10 mL 一次性容器：高级兴奋剂 7 mL + 生理盐水 2 mL。</summary>
        public const float Capacity = 10f;
        public const float StimulantMl = 7f;
        public const float SalineMl = 3f;

        /// <summary>满支亢奋秒数（原版战斗笔高级兴奋剂窗口约 144s，本笔更长）。</summary>
        public const float FullCaffeinatedSeconds = 300f;

        /// <summary>无论推荐与否，注射部位固定肌肉惩罚。</summary>
        public const float MusclePenalty = 5f;

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            [Id] = "Eloxine AC3型兴奋剂注射笔",
            [Id + "dsc"] =
                "由Eloxine出品的AC3型兴奋剂注射笔，市售民用提神，提供 5 分钟精力。",
            [Id + "dscmanual"] =
                "不会推高肾上腺素或血氧。说明书上有写请向躯干、大臂或大腿注射，其它部位药效减半；" +
                "无论注射何处，该部位肌肉都会受到一过性损伤。比制式战斗笔便宜，也更容易见到。",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            [Id] = "Eloxine AC3 Stimulant Autoinjector",
            [Id + "dsc"] =
                "An AC3 stimulant autoinjector by Eloxine—a civilian pick-me-up that grants " +
                "5 minutes of energized state.",
            [Id + "dscmanual"] =
                "It does not spike adrenaline or blood oxygen. Inject into the torso, upper arm, " +
                "or thigh; other sites halve the effect. The injected limb always takes a brief " +
                "muscle hit. Cheaper and more common than the standard combat pen.",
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
                // 民用定位：药品池额外 2 份（共 3 份）、守卫也小概率带，比制式战斗笔更常见。
                // （原版 combatpen 会进守卫腰带掉落，本笔同样进但概率略低。）
                LootPoolCategory = "drug",
                LootPoolExtraWeight = 2,
                GuardDropChance = 0.05f,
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
                    // 高级兴奋剂仅作载体与配方原料；疗效不走原生 onHealthUse
                    //（原生 HighGradeStimulantStep 会加肾上腺素，本笔只要亢奋）。
                    new LiquidStack("highgradestimulant", StimulantMl),
                    new LiquidStack("saline", SalineMl),
                },
                useLimbAction = UseOnLimb,
                // 民用定位：比制式战斗笔（value 10）便宜 → 8。
                value = 8,
                tags = "medicine",
                rec = new Recognition(6),
            };
        }

        private static void ConfigureTemplate(GameObject clone)
        {
            WaterContainerItem container = clone.GetComponent<WaterContainerItem>();
            if (container != null)
            {
                container.stack = new List<LiquidStack>
                {
                    new LiquidStack("highgradestimulant", StimulantMl),
                    new LiquidStack("saline", SalineMl),
                };
            }

            clone.AddComponent<EloxineAc3SpentWatcher>();
        }

        /// <summary>推荐位：躯干 / 大臂根 / 大腿根 → 完整；其余（含头、末端）→ 减半。</summary>
        private static bool IsRecommendedSite(Limb limb)
        {
            if (limb == null || limb.isHead)
            {
                return false;
            }

            Limb top = limb.body.GetTopOfExtremity(limb);

            // 躯干 / 骨盆。
            if (top == null)
            {
                return true;
            }

            // 大臂、大腿根节段。
            return (limb.isArm || limb.isLegLimb) && top == limb;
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

            float stimulant = container.AmountOf("highgradestimulant");
            if (stimulant <= 0f)
            {
                // 被灌成别的液体：只普通注射，不触发 AC3 逻辑。
                Sound.Play("syringe", limb.body.transform.position);
                container.Inject(limb);
                ConvertToWasteIfEmptied(item, container);
                return;
            }

            Sound.Play("syringe", limb.body.transform.position);
            WoundView.view.AddImageToLimb(limb, Resources.Load<Sprite>("Special/injectionWound"), flip: false);

            float potency = Mathf.Clamp01(stimulant / StimulantMl);
            if (!IsRecommendedSite(limb))
            {
                potency *= 0.5f;
            }

            // 只给亢奋：不碰 adrenaline / oxyline / 原生 HighGradeStimulantStep。
            float seconds = FullCaffeinatedSeconds * Mathf.Clamp(potency, 0.35f, 1f);
            limb.body.caffeinated = Mathf.Max(limb.body.caffeinated, seconds);

            // 设计：不管扎哪里，该部位瞬时掉 5 肌肉健康度。
            limb.muscleHealth = Mathf.Max(0f, limb.muscleHealth - MusclePenalty);

            // 排空但不 Inject，避免原生高级兴奋剂/盐水副作用叠加。
            DiscardLiquid(container);
            ConvertToWasteIfEmptied(item, container);

            Plugin.Log?.LogDebug(
                $"eloxine_ac3 used on {limb.shortName} recommended={IsRecommendedSite(limb)} " +
                $"potency={potency:0.##} caffeinated={limb.body.caffeinated:0.#} " +
                $"muscle={limb.muscleHealth:0.#}");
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
            Plugin.Log?.LogDebug($"eloxine_ac3 emptied at {item.transform.position} -> {EloxineWasteItem.Id}");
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
                INT = 12,
                category = Recipes.RecipeCategory.Medicine,
                result = new RecipeResult
                {
                    id = Id,
                    dontDrainResultLiquid = true,
                    resultCondition = 1f,
                },
                items = new List<RecipeItem>
                {
                    new RecipeItem(StimulantMl)
                    {
                        specificId = "highgradestimulant",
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
    public sealed class EloxineAc3SpentWatcher : MonoBehaviour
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
            if (item == null || item.id != EloxineAc3Item.Id || container == null)
            {
                return;
            }

            if (container.CurrentTotal > 0f)
            {
                return;
            }

            EloxineAc3Item.ConvertToWaste(item);
        }
    }
}
