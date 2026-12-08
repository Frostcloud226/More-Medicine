using System;
using System.Collections.Generic;
using System.Linq;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Aegis
{
    /// <summary>
    /// Aegis 药用小瓶系列：注册密封 / 已打开基座，以及批量生成器表里的预灌装变体。
    ///
    /// 基座：
    /// - 安瓿瓶 ampoule / ampoule_open（25 mL）— 本体 category=waste，不进自然掉落；
    /// - 西林瓶 vial / vial_open（100 mL）、vial50 / vial50_open（50 mL）— 空瓶可自然生成。
    ///
    /// 批量预灌装见 <see cref="AegisBatchDefinitions"/>。
    /// 打开动作：usable + useAction → <see cref="AegisBehaviour.OpenInPlace"/>。
    ///
    /// 价格：容器价固定为安瓿 1 / 50 mL 西林瓶 3 / 100 mL 西林瓶 5（见 <see cref="AegisRules"/>），
    /// value 只写容器价；预灌装的药液价值由游戏按 LiquidStack 自动叠加。
    /// </summary>
    internal static class AegisVialSeries
    {
        public const float AmpouleCapacity = 25f;
        public const float Vial100Capacity = 100f;
        public const float Vial50Capacity = 50f;

        /// <summary>模板：原版注射器（带 WaterContainerItem / 刚体 / 碰撞体）。</summary>
        private const string TemplateSourceId = "syringe";

        public static void Register()
        {
            RegisterAmpoulePair();
            RegisterVialPair(
                AegisRules.Vial100Id,
                AegisRules.Vial100OpenId,
                Vial100Capacity,
                AegisRules.Vial100Price,
                naturalSpawn: true);
            RegisterVialPair(
                AegisRules.Vial50Id,
                AegisRules.Vial50OpenId,
                Vial50Capacity,
                AegisRules.Vial50Price,
                naturalSpawn: true);

            foreach (AegisBatchDef def in AegisBatchDefinitions.All)
            {
                if (!ValidateBatch(def))
                {
                    continue;
                }

                ItemRegistrar.Register(BuildBatch(def));
            }
        }

        private static bool ValidateBatch(AegisBatchDef def)
        {
            bool Fail(string why)
            {
                Plugin.Log?.LogError($"glassware batch '{def?.Id ?? "<null id>"}' skipped: {why}");
                return false;
            }

            if (def == null || string.IsNullOrEmpty(def.Id))
            {
                return Fail("id is required");
            }

            if (def.BaseId != AegisRules.AmpouleId
                && def.BaseId != AegisRules.Vial100Id
                && def.BaseId != AegisRules.Vial50Id)
            {
                return Fail($"BaseId must be ampoule | vial | vial50 (got '{def.BaseId}')");
            }

            if (ItemRegistrar.IsRegistered(def.Id))
            {
                return Fail("id already registered");
            }

            if (string.IsNullOrEmpty(def.NameZh) || string.IsNullOrEmpty(def.NameEn)
                || string.IsNullOrEmpty(def.DescZh) || string.IsNullOrEmpty(def.DescEn)
                || string.IsNullOrEmpty(def.ManualZh) || string.IsNullOrEmpty(def.ManualEn))
            {
                return Fail("name / description / manual (zh + en) are all required");
            }

            if (def.Contents == null || def.Contents.Count == 0)
            {
                return Fail("at least one liquid is required");
            }

            float cap = def.CapacityForBase();
            foreach (LiquidStack stack in def.Contents)
            {
                if (stack == null || string.IsNullOrEmpty(stack.liquidId) || stack.amount <= 0f)
                {
                    return Fail("every liquid needs a non-empty id and amount > 0");
                }

                if (!Liquids.Registry.ContainsKey(stack.liquidId))
                {
                    return Fail($"unknown liquid '{stack.liquidId}'");
                }
            }

            float total = def.Contents.Sum(s => s.amount);
            if (total > cap)
            {
                return Fail($"contents {total:0.#}mL exceeds capacity {cap:0.#}mL");
            }

            return true;
        }

        private static void RegisterAmpoulePair()
        {
            // 密封空瓶：不自然生成（waste），供控制台 / 打开目标 id 使用。
            ItemRegistrar.Register(new CustomItem(AegisRules.AmpouleId)
            {
                Stats = () => CreateStats(
                    id: AegisRules.AmpouleId,
                    capacity: AmpouleCapacity,
                    category: "waste",
                    usable: true,
                    value: AegisRules.AmpoulePrice,
                    untradeable: true,
                    openable: true),
                TemplateSourceId = TemplateSourceId,
                ConfigureTemplate = clone => ConfigureTemplate(clone, AegisRules.AmpouleId, null),
                LocaleZh = new Dictionary<string, string>
                {
                    [AegisRules.AmpouleId] = "安瓿瓶",
                    [AegisRules.AmpouleId + "dsc"] = "密封玻璃安瓿瓶，容量 25 mL。本体不会自然生成。",
                    [AegisRules.AmpouleId + "dscmanual"] =
                        "未掰断时任何容器都无法取得内部液体。在物品栏使用即可掰断瓶颈；掰断后变为「安瓿瓶（已打开）」，只能倒出、不能再灌入。",
                    [AegisRules.AmpouleId + "_shifthint"] = "（按住 Shift 展开说明书）",
                },
                LocaleEn = new Dictionary<string, string>
                {
                    [AegisRules.AmpouleId] = "Ampoule",
                    [AegisRules.AmpouleId + "dsc"] = "A sealed glass ampoule, 25 mL. Does not spawn naturally.",
                    [AegisRules.AmpouleId + "dscmanual"] =
                        "No container can draw the contents while sealed. Use the item in the inventory to snap the neck; it becomes an opened ampoule that can only pour out, never be refilled.",
                    [AegisRules.AmpouleId + "_shifthint"] = "(Hold Shift to expand the manual)",
                },
                LootPoolCategory = null,
                LootPoolExtraWeight = 0,
                GuardDropChance = 0f,
                RebuildLiquidStackOnAwake = true,
            });

            ItemRegistrar.Register(new CustomItem(AegisRules.AmpouleOpenId)
            {
                Stats = () => CreateStats(
                    id: AegisRules.AmpouleOpenId,
                    capacity: AmpouleCapacity,
                    category: "waste",
                    usable: false,
                    value: 0,
                    untradeable: true,
                    openable: false),
                TemplateSourceId = TemplateSourceId,
                ConfigureTemplate = clone => ConfigureTemplate(clone, AegisRules.AmpouleOpenId, null),
                LocaleZh = new Dictionary<string, string>
                {
                    [AegisRules.AmpouleOpenId] = "安瓿瓶（已打开）",
                    [AegisRules.AmpouleOpenId + "dsc"] = "瓶颈已掰断的安瓿瓶。其他容器可以取走剩余药液，但它自己不能再储存。",
                    [AegisRules.AmpouleOpenId + "dscmanual"] =
                        "已打开的安瓿瓶不能再次灌入液体，倒空后只能当垃圾处理。",
                    [AegisRules.AmpouleOpenId + "_shifthint"] = "（按住 Shift 展开说明书）",
                },
                LocaleEn = new Dictionary<string, string>
                {
                    [AegisRules.AmpouleOpenId] = "Opened Ampoule",
                    [AegisRules.AmpouleOpenId + "dsc"] =
                        "An ampoule with the neck snapped off. Other containers can draw what remains; it cannot store liquid again.",
                    [AegisRules.AmpouleOpenId + "dscmanual"] =
                        "An opened ampoule cannot be refilled. Once emptied it is only good for disposal.",
                    [AegisRules.AmpouleOpenId + "_shifthint"] = "(Hold Shift to expand the manual)",
                },
                LootPoolCategory = null,
                LootPoolExtraWeight = 0,
                GuardDropChance = 0f,
                RebuildLiquidStackOnAwake = true,
            });
        }

        private static void RegisterVialPair(
            string sealedId,
            string openId,
            float capacity,
            int containerValue,
            bool naturalSpawn)
        {
            string category = naturalSpawn ? "container" : "waste";
            string openCategory = "waste";

            ItemRegistrar.Register(new CustomItem(sealedId)
            {
                Stats = () => CreateStats(
                    id: sealedId,
                    capacity: capacity,
                    category: category,
                    usable: true,
                    value: containerValue,
                    untradeable: false,
                    openable: true),
                TemplateSourceId = TemplateSourceId,
                ConfigureTemplate = clone => ConfigureTemplate(clone, sealedId, null),
                LocaleZh = new Dictionary<string, string>
                {
                    [sealedId] = capacity >= 100f ? "西林瓶" : "西林瓶（50 mL）",
                    [sealedId + "dsc"] =
                        $"密封西林瓶，容量 {capacity:0} mL。" +
                        (naturalSpawn ? "空瓶可自然生成。" : string.Empty),
                    [sealedId + "dscmanual"] =
                        "胶塞完好时只有注射器（原版空注射器或 Draine 预装注射器）可以注入或抽取药液，且可反复使用。" +
                        "在物品栏使用可掰开胶塞：之后任意容器都能倾倒进出，但瓶体会慢慢漏液，无法长期保存。",
                    [sealedId + "_shifthint"] = "（按住 Shift 展开说明书）",
                },
                LocaleEn = new Dictionary<string, string>
                {
                    [sealedId] = capacity >= 100f ? "Vial" : "Vial (50 mL)",
                    [sealedId + "dsc"] =
                        $"A sealed vial, {capacity:0} mL." +
                        (naturalSpawn ? " Empty vials can spawn naturally." : string.Empty),
                    [sealedId + "dscmanual"] =
                        "While the rubber stopper is intact, only a syringe (plain empty syringe or a Draine prefilled syringe) " +
                        "may inject into or draw from the vial, and it can be reused. " +
                        "Use the item in the inventory to pop the stopper: any container can then pour, but the open vial leaks and will not keep.",
                    [sealedId + "_shifthint"] = "(Hold Shift to expand the manual)",
                },
                LootPoolCategory = naturalSpawn ? "container" : null,
                LootPoolExtraWeight = 0,
                GuardDropChance = 0f,
                RebuildLiquidStackOnAwake = true,
            });

            ItemRegistrar.Register(new CustomItem(openId)
            {
                Stats = () => CreateStats(
                    id: openId,
                    capacity: capacity,
                    category: openCategory,
                    usable: false,
                    value: 0,
                    untradeable: true,
                    openable: false),
                TemplateSourceId = TemplateSourceId,
                ConfigureTemplate = clone => ConfigureTemplate(clone, openId, null),
                LocaleZh = new Dictionary<string, string>
                {
                    [openId] = capacity >= 100f ? "西林瓶（已打开）" : "西林瓶（50 mL，已打开）",
                    [openId + "dsc"] = "胶塞已掰开的西林瓶。任意容器都可进出液体，但会慢慢漏。",
                    [openId + "dscmanual"] = "没有盖子的西林瓶无法长期储存药液；倒空后只能当垃圾。",
                    [openId + "_shifthint"] = "（按住 Shift 展开说明书）",
                },
                LocaleEn = new Dictionary<string, string>
                {
                    [openId] = capacity >= 100f ? "Opened Vial" : "Opened Vial (50 mL)",
                    [openId + "dsc"] = "A vial with the stopper popped. Any container can pour, but it leaks.",
                    [openId + "dscmanual"] =
                        "Without a cap the open vial cannot hold liquid for long; once emptied it is only good for disposal.",
                    [openId + "_shifthint"] = "(Hold Shift to expand the manual)",
                },
                LootPoolCategory = null,
                LootPoolExtraWeight = 0,
                GuardDropChance = 0f,
                RebuildLiquidStackOnAwake = true,
            });
        }

        private static CustomItem BuildBatch(AegisBatchDef def)
        {
            List<LiquidStack> contents = def.Contents.Select(s => new LiquidStack(s.liquidId, s.amount)).ToList();
            float capacity = def.CapacityForBase();

            return new CustomItem(def.Id)
            {
                // RebuildLiquidStackOnAwake=true 时实例会按 defaultContents 重建液体，
                // 因此预灌装必须写进 Stats.defaultContents，不能只写在模板 stack 上。
                //
                // value 只填容器价格：游戏会把 defaultContents / 实例 stack 里的药液价值
                // 自动叠加到 ItemInfo.GetValue 与 DefaultValue 上，这里不能再算一遍。
                Stats = () => CreateStats(
                    id: def.Id,
                    capacity: capacity,
                    category: def.BaseId == AegisRules.AmpouleId ? "drug" : "container",
                    usable: true,
                    value: AegisRules.ContainerPriceFor(def.BaseId),
                    untradeable: false,
                    openable: true,
                    defaultContents: contents),
                TemplateSourceId = TemplateSourceId,
                ConfigureTemplate = clone => ConfigureTemplate(clone, def.BaseId, contents),
                LocaleZh = BuildBatchLocale(def, chinese: true),
                LocaleEn = BuildBatchLocale(def, chinese: false),
                LootPoolCategory = def.BaseId == AegisRules.AmpouleId ? "drug" : "container",
                LootPoolExtraWeight = 0,
                GuardDropChance = 0f,
                RebuildLiquidStackOnAwake = true,
            };
        }

        private static Dictionary<string, string> BuildBatchLocale(AegisBatchDef def, bool chinese)
        {
            return new Dictionary<string, string>
            {
                [def.Id] = chinese ? def.NameZh : def.NameEn,
                [def.Id + "dsc"] = chinese ? def.DescZh : def.DescEn,
                [def.Id + "dscmanual"] = chinese ? def.ManualZh : def.ManualEn,
                [def.Id + "_shifthint"] = chinese
                    ? "（按住 Shift 展开说明书）"
                    : "(Hold Shift to expand the manual)",
            };
        }

        private static ItemInfo CreateStats(
            string id,
            float capacity,
            string category,
            bool usable,
            int value,
            bool untradeable,
            bool openable,
            List<LiquidStack> defaultContents = null)
        {
            var info = new LiquidItemInfo
            {
                category = category,
                slotRotation = -45f,
                usable = usable,
                usableOnLimb = false,
                destroyAtZeroCondition = false,
                combineable = true,
                weight = 0.15f,
                scaleWeightWithCondition = true,
                capacity = capacity,
                autoFill = false,
                defaultContents = defaultContents ?? new List<LiquidStack>(),
                value = value,
                untradeable = untradeable,
                tags = "medicine",
                rec = new Recognition(4),
            };

            if (usable && openable)
            {
                info.useAction = (body, item) => AegisBehaviour.OpenInPlace(item);
            }

            return info;
        }

        private static void ConfigureTemplate(GameObject clone, string spriteOwnerId, List<LiquidStack> contents)
        {
            // spriteOwnerId 可以是基座 id 或批量 id；统一经 SpriteKeyForId 归到真实 PNG key。
            string spriteKey = AegisBehaviour.SpriteKeyForId(spriteOwnerId);
            Sprite main = spriteKey != null ? SpriteLoader.Load(spriteKey) : null;
            Sprite fill = spriteKey != null ? SpriteLoader.LoadFill(spriteKey) : null;

            if (main == null)
            {
                Plugin.Log?.LogError(
                    $"aegis template '{clone.name}': no sprite for owner '{spriteOwnerId}' (key='{spriteKey}')");
            }
            else if (clone.TryGetComponent<SpriteRenderer>(out SpriteRenderer renderer))
            {
                renderer.sprite = main;
            }

            if (clone.TryGetComponent<WaterContainerItem>(out WaterContainerItem wat))
            {
                if (fill != null)
                {
                    wat.fillSprite = fill;
                }

                if (contents != null)
                {
                    wat.stack = contents.Select(s => new LiquidStack(s.liquidId, s.amount)).ToList();
                }
            }

            if (clone.GetComponent<AegisBehaviour>() == null)
            {
                clone.AddComponent<AegisBehaviour>();
            }

            Plugin.Log?.LogInfo(
                $"aegis template '{clone.name}': spriteOwner='{spriteOwnerId}' key='{spriteKey}' main={(main != null ? main.name : "null")}");
        }
    }
}
