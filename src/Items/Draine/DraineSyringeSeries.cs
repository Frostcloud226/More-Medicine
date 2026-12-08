using System;
using System.Collections.Generic;
using System.Linq;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Draine
{
    /// <summary>
    /// Draine 预装注射器系列的注册逻辑：读取 <see cref="DraineSyringeDefinitions.All"/>，
    /// 逐条校验后交给 <see cref="ItemRegistrar"/>，并生成容器 prefab、语言词条与打空回收。
    ///
    /// 每条定义只需提供：预装药液（可多选，合计封顶 100 mL）、物品名字、
    /// 简介、Shift 展开的说明内容；容器统一是原版注射器（id <c>syringe</c>），
    /// 容器价统一为 <see cref="ContainerValue"/>，药液价由游戏按 Contents 自动叠加。
    ///
    /// 刷新点只有两处，且都由 category = <c>drug</c> 自动覆盖：
    /// 商人库存（8 类随机抽池，要求 value &gt; 0）与医疗物资箱 / 维生仓（按类别抽 ItemLootPool）。
    /// 不提供合成配方。
    /// </summary>
    internal static class DraineSyringeSeries
    {
        /// <summary>容器：原版空注射器（100 mL）。</summary>
        public const string ContainerId = "syringe";

        /// <summary>
        /// 容器价格，与游戏原版空注射器的 <c>ItemInfo.value</c>（6）保持一致。
        /// 预装注射器的 <c>value</c> 只写这一份容器价；内部药液价值由游戏的
        /// <c>ItemInfo.GetValue</c> / <c>DefaultValue</c> 按 LiquidStack 自动叠加，
        /// 因此定义表里不再单独填价格，避免重复计价。
        /// </summary>
        public const int ContainerValue = 6;

        /// <summary>单支封顶容量（mL）。</summary>
        public const float Capacity = 100f;

        /// <summary>
        /// 物品分类。商人抽池的 8 类里含 drug，医疗物资箱 / 维生仓也按药品池抽，
        /// 所以这一个分类同时覆盖两处刷新点。
        /// </summary>
        public const string LootCategory = "drug";

        /// <summary>系列内已注册的 id，打空判定用。</summary>
        private static readonly HashSet<string> registeredIds = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>在 Plugin 启动时调用一次；后续生命周期由 ItemRegistrar 的补丁驱动。</summary>
        public static void Register()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (DraineSyringeDef def in DraineSyringeDefinitions.All)
            {
                if (!Validate(def, seen))
                {
                    continue;
                }

                seen.Add(def.Id);
                registeredIds.Add(def.Id);
                ItemRegistrar.Register(Build(def));
            }
        }

        /// <summary>该 id 是否属于本系列（打空变回空注射器的判定）。</summary>
        public static bool IsDraineId(string id)
        {
            return id != null && registeredIds.Contains(id);
        }

        /// <summary>
        /// 能否当「注射器」用（向密封西林瓶抽 / 注）：
        /// 原版空注射器，或本系列批量注册表里任一预装 id。
        /// 打空后 ConvertToPlainSyringe 会变成 <see cref="ContainerId"/>，仍在此列。
        /// </summary>
        public static bool IsSyringeLike(string id)
        {
            return !string.IsNullOrEmpty(id) && (id == ContainerId || IsDraineId(id));
        }

        /// <summary>把打空的预装注射器就地变回原版空注射器（保留物体本身，可重新灌装）。</summary>
        public static void ConvertToPlainSyringe(Item item)
        {
            if (item == null || !IsDraineId(item.id))
            {
                return;
            }

            item.id = ContainerId;
            Plugin.Log?.LogDebug($"draine syringe emptied at {item.transform.position} -> {ContainerId}");
        }

        private static bool Validate(DraineSyringeDef def, HashSet<string> seen)
        {
            bool Fail(string why)
            {
                Plugin.Log?.LogError($"draine '{def?.Id ?? "<null id>"}' skipped: {why}");
                return false;
            }

            if (def == null || string.IsNullOrEmpty(def.Id))
            {
                return Fail("id is required");
            }

            if (seen.Contains(def.Id))
            {
                return Fail("duplicate id in definition table");
            }

            if (ItemRegistrar.IsRegistered(def.Id))
            {
                return Fail("id already registered by something else");
            }

            if (string.IsNullOrEmpty(def.NameZh) || string.IsNullOrEmpty(def.NameEn) ||
                string.IsNullOrEmpty(def.DescZh) || string.IsNullOrEmpty(def.DescEn) ||
                string.IsNullOrEmpty(def.ManualZh) || string.IsNullOrEmpty(def.ManualEn))
            {
                return Fail("name / description / manual (zh + en) are all required");
            }

            if (def.Contents == null || def.Contents.Count == 0)
            {
                return Fail("at least one liquid is required");
            }

            foreach (LiquidStack stack in def.Contents)
            {
                if (stack == null || string.IsNullOrEmpty(stack.liquidId) || stack.amount <= 0f)
                {
                    return Fail("every liquid needs a non-empty id and an amount > 0");
                }

                if (!Liquids.Registry.TryGetValue(stack.liquidId, out LiquidType liquid))
                {
                    return Fail($"unknown liquid '{stack.liquidId}'");
                }

                if (!liquid.injectable)
                {
                    Plugin.Log?.LogWarning(
                        $"draine '{def.Id}': liquid '{stack.liquidId}' is not injectable, injecting it will do nothing");
                }
            }

            float total = def.Contents.Sum(s => s.amount);
            if (total > Capacity)
            {
                return Fail($"contents total {total:0.#}mL exceeds the {Capacity:0.#}mL cap");
            }

            return true;
        }

        private static CustomItem Build(DraineSyringeDef def)
        {
            // 每件物品都要拿到自己的液体副本：defaultContents 与模板 stack 不能共享同一份 LiquidStack。
            List<LiquidStack> contents = def.Contents.Select(s => new LiquidStack(s.liquidId, s.amount)).ToList();

            return new CustomItem(def.Id)
            {
                Stats = () => CreateStats(def, contents),
                TemplateSourceId = ContainerId,
                ConfigureTemplate = clone => ConfigureTemplate(clone, contents),
                LocaleZh = BuildLocale(def, chinese: true),
                LocaleEn = BuildLocale(def, chinese: false),
                // 无配方：只走商人 + 医疗物资箱两处。
                Recipe = null,
                LootPoolCategory = LootCategory,
                LootPoolExtraWeight = 0,
                GuardDropChance = 0f,
                RebuildLiquidStackOnAwake = true,
            };
        }

        private static ItemInfo CreateStats(DraineSyringeDef def, List<LiquidStack> contents)
        {
            return new LiquidItemInfo
            {
                // drug 同时落在商人类别与医疗物资箱的药品池里。
                category = LootCategory,
                slotRotation = -45f,
                usable = false,
                usableOnLimb = true,
                // 打空不销毁，交给 DraineSpentWatcher 就地换成普通空注射器。
                destroyAtZeroCondition = false,
                combineable = true,
                weight = 0.25f,
                scaleWeightWithCondition = true,
                capacity = Capacity,
                autoFill = false,
                defaultContents = contents,
                // 与原版注射器一致：注射小游戏按比例注入。
                useLimbAction = InjectWithSyringeMinigame,
                // 只写容器价；药液价由游戏按 stack 自动叠加。
                value = ContainerValue,
                tags = "medicine",
                rec = new Recognition(4),
            };
        }

        private static void InjectWithSyringeMinigame(Limb limb, Item item)
        {
            WaterContainerItem wat = item.GetComponent<WaterContainerItem>();
            MinigameBase.main.StartMinigame(new SyringeMinigame(mult =>
            {
                wat.Inject(limb, mult * Capacity);
            }, limb, wat.AverageColor()), item);
        }

        private static void ConfigureTemplate(GameObject clone, List<LiquidStack> contents)
        {
            WaterContainerItem container = clone.GetComponent<WaterContainerItem>();
            if (container != null)
            {
                container.stack = contents.Select(s => new LiquidStack(s.liquidId, s.amount)).ToList();
            }

            clone.AddComponent<DraineSpentWatcher>();
        }

        private static Dictionary<string, string> BuildLocale(DraineSyringeDef def, bool chinese)
        {
            return new Dictionary<string, string>
            {
                [def.Id] = chinese ? def.NameZh : def.NameEn,
                [def.Id + "dsc"] = chinese ? def.DescZh : def.DescEn,
                [def.Id + "dscmanual"] = chinese ? def.ManualZh : def.ManualEn,
                // 展开提示：每个系列自己一份，不蹭 Eloxine 的词条键。
                [def.Id + "_shifthint"] = chinese
                    ? "（按住 Shift 展开说明书）"
                    : "(Hold Shift to expand the manual)",
            };
        }
    }

    /// <summary>
    /// 挂在每一支 Draine 预装注射器上：药液一旦被排空（注射、倒出、合成抽走都算），
    /// 就把本体就地变成原版空注射器（id <c>syringe</c>），而不是让整支凭空消失。
    /// 换完后 id 已不属于本系列，Update 会直接返回，不会反复转换。
    /// </summary>
    public sealed class DraineSpentWatcher : MonoBehaviour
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
            if (item == null || container == null || !DraineSyringeSeries.IsDraineId(item.id))
            {
                return;
            }

            if (container.CurrentTotal > 0f)
            {
                return;
            }

            DraineSyringeSeries.ConvertToPlainSyringe(item);
        }
    }
}
