using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Eloxine
{
    /// <summary>
    /// Eloxine盐酸纳洛酮应急注射笔：物品定义、配方、掉落、语言与运行时 prefab。
    /// 与肾上腺素笔（<see cref="EloxineItem"/>）同一套注册/生成/用尽转废弃壳流程，
    /// 药效走 <see cref="EloxineNaloxoneEffect"/>（阿片拮抗 + 戒断反跳情景判断）。
    /// </summary>
    internal static class EloxineNaloxoneItem
    {
        public const string Id = "eloxine_naloxone";

        /// <summary>10 mL 一次性容器：纳洛酮 8 mL + 生理盐水 2 mL。</summary>
        public const float Capacity = 10f;
        public const float NaloxoneMl = 8f;
        public const float SalineMl = 2f;

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            [Id] = "Eloxine盐酸纳洛酮应急注射笔",
            [Id + "dsc"] =
                "由Eloxine出品的盐酸纳洛酮应急注射笔，用于阿片类药物过量的紧急拮抗。",
            [Id + "dscmanual"] =
                "说明书上有写请向大腿或大臂注射，肢体末端与头部不建议注射（效果减半并有额外风险）；" +
                "体内没有阿片时不要使用，耐受者使用后可能出现急性戒断。",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            [Id] = "Eloxine Emergency Naloxone Autoinjector",
            [Id + "dsc"] =
                "An emergency naloxone autoinjector by Eloxine for reversing opioid overdose.",
            [Id + "dscmanual"] =
                "The manual says: inject into the thigh or upper arm. Distal extremities and the head " +
                "are not recommended (halved effect with extra risk). Do not use when no opioids are present; " +
                "tolerant patients may suffer acute withdrawal after use.",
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
                // 与肾上腺素笔同规格：医疗物资箱 / 维生仓 / 商人 drug 池，池内仅 1 份。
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
                    new LiquidStack("naloxone", NaloxoneMl),
                    new LiquidStack("saline", SalineMl),
                },
                useLimbAction = UseOnLimb,
                // 相对肾上腺素笔压价：原版 naloxone 只要 value 1，我们靠可合成 + 应急笔形态，
                // 15 仍有溢价但不至于碾压性价比。识别门槛与原版对齐 INT6。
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
                    new LiquidStack("naloxone", NaloxoneMl),
                    new LiquidStack("saline", SalineMl),
                };
            }

            clone.AddComponent<EloxineNaloxoneSpentWatcher>();
        }

        /// <summary>
        /// 注射部位：与肾上腺素笔一致——大腿/大臂/躯干完整；肢体末端与头部不推荐（减半 + 额外代价）。
        /// </summary>
        private enum InjectSite
        {
            Full,
            Half,
            Head,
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

            float naloxone = container.AmountOf("naloxone");
            if (naloxone <= 0f)
            {
                // 被灌成了别的东西：只按普通注射处理，不触发拮抗逻辑。
                Sound.Play("syringe", limb.body.transform.position);
                container.Inject(limb);
                ConvertToWasteIfEmptied(item, container);
                return;
            }

            Sound.Play("syringe", limb.body.transform.position);
            WoundView.view.AddImageToLimb(limb, Resources.Load<Sprite>("Special/injectionWound"), flip: false);

            InjectSite site = ClassifySite(limb);
            switch (site)
            {
                case InjectSite.Head:
                    // 头部不推荐：减半生效 + 额外风险。
                    EloxineNaloxoneEffect.Apply(limb.body, naloxone, 0.5f);
                    InjectHalfThenDiscardRest(container, limb);
                    ApplyHeadPenalty(limb);
                    break;
                case InjectSite.Half:
                    // 肢体末端不推荐：减半生效 + 注射处肌肉受损（药仍进循环）。
                    EloxineNaloxoneEffect.Apply(limb.body, naloxone, 0.5f);
                    InjectHalfThenDiscardRest(container, limb);
                    limb.muscleHealth = Mathf.Max(0f, limb.muscleHealth - 20f);
                    break;
                default:
                    // 大腿 / 大臂 / 躯干：完整效果。
                    EloxineNaloxoneEffect.Apply(limb.body, naloxone, 1f);
                    container.Inject(limb);
                    break;
            }

            ConvertToWasteIfEmptied(item, container);
        }

        private static InjectSite ClassifySite(Limb limb)
        {
            if (limb.isHead)
            {
                return InjectSite.Head;
            }

            Limb top = limb.body.GetTopOfExtremity(limb);
            if (top == null)
            {
                return InjectSite.Full;
            }

            // 大臂 / 大腿根节段完整；末端节段不推荐 → 减半。
            if (limb.isArm || limb.isLegLimb)
            {
                return (top == limb) ? InjectSite.Full : InjectSite.Half;
            }

            return (top == limb) ? InjectSite.Full : InjectSite.Half;
        }

        private static void ApplyHeadPenalty(Limb limb)
        {
            Body body = limb.body;
            limb.muscleHealth = Mathf.Max(0f, limb.muscleHealth - 30f);

            // 头部误打：与肾上腺素笔同档的严重后果（纳洛酮本身不致室颤，但错误部位仍很危险）。
            float roll = Random.value;
            if (roll < 0.55f)
            {
                body.fibrillationProgress += 25f;
                body.bloodPressureChangeFromMedicine += (Random.value < 0.5f) ? -45f : 45f;
            }
            else if (roll < 0.75f)
            {
                body.strokeAmount += 35f;
            }
            else if (roll < 0.85f)
            {
                if (Random.value < 0.5f)
                {
                    body.respiratoryRate = Mathf.Max(0f, body.respiratoryRate - 50f);
                }
                else
                {
                    body.consciousness = Mathf.Max(0f, body.consciousness - 40f);
                }
            }
        }

        private static void InjectHalfThenDiscardRest(WaterContainerItem container, Limb limb)
        {
            float total = container.CurrentTotal;
            if (total <= 0f)
            {
                return;
            }

            container.Inject(limb, total * 0.5f);
            DiscardLiquid(container);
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

            // 与肾上腺素笔共用同一个废弃壳，避免每种药各写一份 WasteItem。
            item.id = EloxineWasteItem.Id;
            item.condition = 0f;
            EloxineWasteItem.StripLiquidContainer(item.gameObject, immediate: false);
            Plugin.Log?.LogDebug($"eloxine_naloxone emptied at {item.transform.position} -> {EloxineWasteItem.Id}");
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
                INT = 11,
                category = Recipes.RecipeCategory.Medicine,
                result = new RecipeResult
                {
                    id = Id,
                    dontDrainResultLiquid = true,
                    resultCondition = 1f,
                },
                items = new List<RecipeItem>
                {
                    new RecipeItem(NaloxoneMl)
                    {
                        specificId = "naloxone",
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
    public sealed class EloxineNaloxoneSpentWatcher : MonoBehaviour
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
            if (item == null || item.id != EloxineNaloxoneItem.Id || container == null)
            {
                return;
            }

            if (container.CurrentTotal > 0f)
            {
                return;
            }

            EloxineNaloxoneItem.ConvertToWaste(item);
        }
    }
}
