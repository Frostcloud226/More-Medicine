using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Eloxine
{
    /// <summary>
    /// Eloxine肾上腺素野外急救注射笔：物品定义、配方、掉落池、语言与运行时 prefab。
    /// 物品本体复用游戏自带的 combatpen prefab（运行时克隆并改 id），
    /// 这样 Resources.Load("eloxine")、存档读取、合成结果都能正常工作。
    /// 注册与 Harmony 接入统一走 <see cref="ItemRegistrar"/>。
    /// 打空后不再整支销毁，而是就地换成 <see cref="EloxineWasteItem"/>（废弃容器）。
    /// </summary>
    internal static class EloxineItem
    {
        public const string Id = "eloxine";

        /// <summary>10mL 一次性容器：肾上腺素 5mL + 氧脉素 2mL + 生理盐水 3mL。</summary>
        public const float Capacity = 10f;
        public const float EpinephrineMl = 5f;
        public const float OxylineMl = 2f;
        public const float SalineMl = 3f;

        // 平衡：针剂太猛，只在医疗物资箱 / 维生仓箱子 / 商人交易这三处走药品池，
        // 且池内只保留 InitializePool 的那 1 份（不额外加权），抽中概率显著低于其它药品。
        // 守卫死亡不再追加掉落。

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            [Id] = "Eloxine肾上腺素野外急救注射笔",
            // dsc = 默认显示的摘要；dscmanual = 按住 Shift 展开的说明书（补丁见 ItemRegistrarPatches）。
            [Id + "dsc"] =
                "由Eloxine出品的肾上腺素野外急救注射笔，用于野外紧急对抗休克与心搏骤停。",
            [Id + "dscmanual"] =
                "说明书上有写请向大腿注射，大臂不建议（效果减半），" +
                "肢体末端与头部也不建议（效果减半并有额外风险）。",
            // 全系共用的展开提示词条（进 lang.other）。
            ["eloxine_shifthint"] = "（按住 Shift 展开说明书）",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            [Id] = "Eloxine Field Emergency Epinephrine Autoinjector",
            [Id + "dsc"] =
                "A field emergency epinephrine autoinjector by Eloxine for fighting shock and " +
                "cardiac arrest in the field.",
            [Id + "dscmanual"] =
                "The manual says: inject into the thigh. The upper arm is not recommended " +
                "(halved effect); distal extremities and the head are also not recommended " +
                "(halved effect with extra risk).",
            ["eloxine_shifthint"] = "(Hold Shift to expand the manual)",
        };

        /// <summary>在 Plugin 启动时调用一次；后续生命周期由 ItemRegistrar 的补丁驱动。</summary>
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
                // 医疗物资箱 / 维生仓按 category 抽池，商人 8 类里也含 drug；
                // 不额外加权、不设守卫掉落，靠池内单份压低出现率。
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
                // 一次性容器：打空后不销毁，交给 EloxineSpentWatcher 换成废弃容器。
                // 这里关掉销毁，否则 condition 归零的那一帧整支就没了，来不及留下笔壳。
                destroyAtZeroCondition = false,
                combineable = true,
                weight = 0.05f,
                scaleWeightWithCondition = true,
                capacity = Capacity,
                autoFill = false,
                defaultContents = new List<LiquidStack>
                {
                    new LiquidStack("epinephrine", EpinephrineMl),
                    new LiquidStack("oxyline", OxylineMl),
                    new LiquidStack("saline", SalineMl),
                },
                useLimbAction = UseOnLimb,
                // 高价值：对应“稀有急救底牌”，商人售价/回收都按这个档走。
                // 与原版 naloxone（value 1）对比后仍保持高价，因为带部位规则与应急窗口。
                value = 45,
                tags = "medicine",
                rec = new Recognition(5),
            };
        }

        private static void ConfigureTemplate(GameObject clone)
        {
            WaterContainerItem container = clone.GetComponent<WaterContainerItem>();
            if (container != null)
            {
                container.stack = new List<LiquidStack>
                {
                    new LiquidStack("epinephrine", EpinephrineMl),
                    new LiquidStack("oxyline", OxylineMl),
                    new LiquidStack("saline", SalineMl),
                };
            }

            // 所有 Eloxine 实例都带上它：药液一被排空（注射 / 倒出 / 合成抽取）就换成废弃容器。
            clone.AddComponent<EloxineSpentWatcher>();
        }

        /// <summary>
        /// 注射部位：大腿/躯干完整；大臂、肢体末端、头部均不推荐（减半 + 额外代价），
        /// 没有“整支作废”的禁打位。大臂完整效果仅纳洛酮笔有。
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

            float epinephrine = container.AmountOf("epinephrine");
            float oxyline = container.AmountOf("oxyline");
            if (epinephrine <= 0f && oxyline <= 0f)
            {
                // 被灌成了别的东西：不触发应急逻辑，只按普通注射处理。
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
                    EloxineEffect.Apply(limb.body, epinephrine, oxyline, 0.5f);
                    InjectHalfThenDiscardRest(container, limb);
                    ApplyHeadPenalty(limb);
                    break;
                case InjectSite.Half:
                    // 大臂 / 肢体末端不推荐：减半生效 + 注射处肌肉受损（药仍进循环）。
                    EloxineEffect.Apply(limb.body, epinephrine, oxyline, 0.5f);
                    InjectHalfThenDiscardRest(container, limb);
                    limb.muscleHealth = Mathf.Max(0f, limb.muscleHealth - 20f);
                    break;
                default:
                    // 大腿 / 躯干：完整效果。
                    EloxineEffect.Apply(limb.body, epinephrine, oxyline, 1f);
                    container.Inject(limb);
                    break;
            }

            // 各部位结算后排空：就地变成废弃容器，留在原处（手里 / 槽位 / 地上）。
            ConvertToWasteIfEmptied(item, container);
        }

        private static InjectSite ClassifySite(Limb limb)
        {
            if (limb.isHead)
            {
                return InjectSite.Head;
            }

            Limb top = limb.body.GetTopOfExtremity(limb);

            // 躯干/骨盆：完整。
            if (top == null)
            {
                return InjectSite.Full;
            }

            // 大腿（isLegLimb 根节段）：完整；其余腿节段（小腿/脚）不推荐 → 减半。
            if (limb.isLegLimb)
            {
                return (top == limb) ? InjectSite.Full : InjectSite.Half;
            }

            // 大臂（isArm）与其它根节段：不推荐 → 减半；末端节段同样减半。
            // （大臂完整效果只属于纳洛酮笔。）
            return InjectSite.Half;
        }

        private static void ApplyHeadPenalty(Limb limb)
        {
            Body body = limb.body;
            limb.muscleHealth = Mathf.Max(0f, limb.muscleHealth - 30f);

            float roll = Random.value;
            if (roll < 0.60f)
            {
                // 心率失常 + 血压剧烈波动（±55 的目标偏移）。
                body.fibrillationProgress += 30f;
                body.bloodPressureChangeFromMedicine += (Random.value < 0.5f) ? -55f : 55f;
            }
            else if (roll < 0.80f)
            {
                body.strokeAmount += 40f;
            }
            else if (roll < 0.85f)
            {
                if (Random.value < 0.5f)
                {
                    body.respiratoryRate = Mathf.Max(0f, body.respiratoryRate - 60f);
                }
                else
                {
                    body.consciousness = Mathf.Max(0f, body.consciousness - 45f);
                }
            }
        }

        /// <summary>注入一半药液（原生效果按量结算），剩余随笔废弃、不再生效。</summary>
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

        /// <summary>
        /// 把打空的 Eloxine 就地换成废弃容器：只换 id + 拆掉液体能力，不销毁物体本身，
        /// 所以它不会被从手里 / 背包槽位里弹出去，也不会在地上凭空消失。
        /// </summary>
        public static void ConvertToWaste(Item item)
        {
            if (item == null || item.id != Id)
            {
                return;
            }

            item.id = EloxineWasteItem.Id;
            // 0% = 已用尽；废弃容器的 destroyAtZeroCondition = false，所以它会留下来。
            item.condition = 0f;
            EloxineWasteItem.StripLiquidContainer(item.gameObject, immediate: false);
            Plugin.Log?.LogDebug($"eloxine emptied at {item.transform.position} -> {EloxineWasteItem.Id}");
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
                    // 产物是“成品内容物”，不要让合成逻辑把默认液体倒空。
                    dontDrainResultLiquid = true,
                    resultCondition = 1f,
                },
                items = new List<RecipeItem>
                {
                    new RecipeItem(EpinephrineMl)
                    {
                        specificId = "epinephrine",
                        isLiquid = true,
                    },
                    new RecipeItem(OxylineMl)
                    {
                        specificId = "oxyline",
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

    /// <summary>
    /// 挂在每一支 Eloxine 上：只要药液被排空（注射、倒进别的容器、合成抽取都算），
    /// 就把这一支就地换成废弃容器，而不是让游戏把整支删掉。
    /// 换完后 id 已不是 Eloxine，Update 会直接返回，不会反复转换。
    /// </summary>
    public sealed class EloxineSpentWatcher : MonoBehaviour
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
            if (item == null || item.id != EloxineItem.Id || container == null)
            {
                return;
            }

            if (container.CurrentTotal > 0f)
            {
                return;
            }

            EloxineItem.ConvertToWaste(item);
        }
    }
}
