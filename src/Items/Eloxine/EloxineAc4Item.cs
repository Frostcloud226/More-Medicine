using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Eloxine
{
    /// <summary>
    /// Eloxine AC4型强效兴奋剂注射笔：标称 10 mL，实际按近 100 mL 医用级兴奋剂原生结算。
    /// 显示层只装 10 mL 高级兴奋剂（容器容量也是 10 mL，纯粹给玩家看）；
    /// 使用时不走容器 Inject（那只会按 10 mL / 24s 结算），而是直接调用原生
    /// <c>highgradestimulant.onHealthUse(100 mL)</c> —— 240s 原生强效兴奋剂窗口（亢奋 moodle）。
    /// 部位规则同 AC3：躯干/大臂/大腿全额，其余减半；无论扎哪肌肉 −5。
    /// 用尽后转统一 <see cref="EloxineWasteItem"/>。
    /// </summary>
    internal static class EloxineAc4Item
    {
        public const string Id = "eloxine_ac4";

        /// <summary>10 mL 一次性容器：全装医用级兴奋剂。标称容量，只是给玩家看的。</summary>
        public const float Capacity = 10f;
        public const float StimulantMl = 10f;

        /// <summary>
        /// 实际结算用量：满额直接按 100 mL 走原生 onHealthUse（100/100×240s = 240s 窗口），
        /// 非推荐部位减半为 50 mL（120s）。与标称 10 mL 无关——那只是包装上的数字。
        /// </summary>
        public const float EffectiveInjectMl = 100f;

        /// <summary>无论推荐与否，注射部位固定肌肉惩罚。</summary>
        public const float MusclePenalty = 5f;

        private const string StimulantLiquidId = "highgradestimulant";

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            [Id] = "Eloxine AC4型强效兴奋剂注射笔",
            [Id + "dsc"] =
                "由Eloxine出品的AC4型强效兴奋剂注射笔。",
            [Id + "dscmanual"] =
                "容量10mL。建议向躯干、上臂或大腿注射，其它部位药效减半；" +
                "注射部位肌肉会受到一过性损伤。",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            [Id] = "Eloxine AC4 High-Grade Stimulant Autoinjector",
            [Id + "dsc"] =
                "An AC4 high-grade stimulant autoinjector by Eloxine.",
            [Id + "dscmanual"] =
                "10 mL capacity. Inject into the torso, upper arm, or thigh; other sites " +
                "halve the effect. The injected limb takes a brief muscle hit.",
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
                // 强效定位：药品池仅 InitializePool 的 1 份（AC3 是 3 份）、守卫低概率携带。
                LootPoolCategory = "drug",
                LootPoolExtraWeight = 0,
                GuardDropChance = 0.02f,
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
                    // 全装医用级兴奋剂：既是显示内容，也是配方原料；
                    // 疗效不走容器 Inject（那只会按这 10mL 结算 24s），见 UseOnLimb。
                    new LiquidStack(StimulantLiquidId, StimulantMl),
                },
                useLimbAction = UseOnLimb,
                // 比 AC3（8）贵、比制式战斗笔（10）稀有：价值 15。
                value = 15,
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
                    new LiquidStack(StimulantLiquidId, StimulantMl),
                };
            }

            clone.AddComponent<EloxineAc4SpentWatcher>();
        }

        /// <summary>推荐位：躯干 / 大臂根 / 大腿根 → 全额；其余（含头、末端）→ 减半。</summary>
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

            float stimulant = container.AmountOf(StimulantLiquidId);
            if (stimulant <= 0f)
            {
                // 被灌成别的液体：只普通注射，不触发 AC4 逻辑。
                Sound.Play("syringe", limb.body.transform.position);
                container.Inject(limb);
                ConvertToWasteIfEmptied(item, container);
                return;
            }

            Sound.Play("syringe", limb.body.transform.position);
            WoundView.view.AddImageToLimb(limb, Resources.Load<Sprite>("Special/injectionWound"), flip: false);

            // 标称 10mL 只是显示：按剩余比例 + 部位折算后，直接按近 100mL 走原生结算。
            bool recommended = IsRecommendedSite(limb);
            float potency = Mathf.Clamp01(stimulant / StimulantMl);
            float effectiveMl = EffectiveInjectMl * potency * (recommended ? 1f : 0.5f);

            if (Liquids.Registry.TryGetValue(StimulantLiquidId, out LiquidType liquid) && liquid.injectable)
            {
                // 原生路径：100mL → DoTimedOp 240s（每秒 HighGradeStimulantStep，
                // 含肾上腺素 +25/s、耐力 +3/s、意识 +3.5/s），亢奋 moodle 持续到窗口结束。
                liquid.onHealthUse(effectiveMl, limb);
            }

            // 设计：不管扎哪里，该部位瞬时掉 5 肌肉健康度。
            limb.muscleHealth = Mathf.Max(0f, limb.muscleHealth - MusclePenalty);

            // 显示层的 10mL 直接排空：疗效已按 effectiveMl 结算过，
            // 不能走容器 Inject（那会再按剩余液体量算一遍，变成 10mL/24s）。
            DiscardLiquid(container);
            ConvertToWasteIfEmptied(item, container);

            Plugin.Log?.LogDebug(
                $"eloxine_ac4 used on {limb.shortName} recommended={recommended} " +
                $"effectiveMl={effectiveMl:0.#} window={effectiveMl / 100f * 240f:0.#}s " +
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
            Plugin.Log?.LogDebug($"eloxine_ac4 emptied at {item.transform.position} -> {EloxineWasteItem.Id}");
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
                    // 标称 10mL 一支：合成也只收 10mL——实际推注量不在配方里体现。
                    new RecipeItem(StimulantMl)
                    {
                        specificId = StimulantLiquidId,
                        isLiquid = true,
                    },
                },
            };
        }
    }

    /// <summary>药液一被排空就就地换成统一的 <see cref="EloxineWasteItem"/>。</summary>
    public sealed class EloxineAc4SpentWatcher : MonoBehaviour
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
            if (item == null || item.id != EloxineAc4Item.Id || container == null)
            {
                return;
            }

            if (container.CurrentTotal > 0f)
            {
                return;
            }

            EloxineAc4Item.ConvertToWaste(item);
        }
    }
}
