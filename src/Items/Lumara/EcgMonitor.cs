using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Lumara
{
    /// <summary>
    /// Lumara 便携式心电监护仪（demo）：可穿戴急救监护胸带。
    /// 穿戴即开机，持续监听心率 / 血氧 / 呼吸，用声音和一个小 HUD 提示；
    /// 中电池约 15 分钟耗尽，重 2.5 kg，脱下即停止。
    /// 具体行为在 <see cref="EcgMonitorBehaviour"/>，参数在 <see cref="EcgMonitorRules"/>。
    /// </summary>
    internal static class EcgMonitor
    {
        public const string Id = "portable_ecg_monitor";

        /// <summary>贴图键，对应嵌入资源 more_medicine.assets.textures.ecg_monitor.png。</summary>
        private const string SpriteKey = "ecg_monitor";

        /// <summary>胸带主机比注射器大，但比洗胃机小；32px @ PPU 32/1.5 = 1.5 世界单位。</summary>
        private const float WorldSizeMultiplier = 1.5f;

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            [Id] = "Lumara便携式心电监护仪",
            [Id + "dsc"] = "Lumara出品的可穿戴急救心电监护仪。",
            [Id + "dscmanual"] =
                "穿在胸前的急救监护胸带，穿戴即开机。持续显示心率、血氧和呼吸频率，" +
                "并按心跳发出监护音；心率、血氧或呼吸越过阈值时会发出对应级别的报警音。" +
                "中电池满电约能维持 15 分钟，重 2.5 kg，会持续发声，适合在感觉不对时临时穿上，" +
                "而不是全天候佩戴。不测量血压，也不替代芯片的完整医疗面板。" +
                "脱下后立即停止监护；电量耗尽后需要换一块中型电池。",
            [Id + "_shifthint"] = "（按住 Shift 展开说明书）",
            ["ecg_monitor_no_battery"] = "监护仪没有安装电池。",
            ["ecg_monitor_low_battery"] = "监护仪电量低，尽快换电池。",
            ["ecg_monitor_asystole"] = "监护仪：心脏停搏！",
            ["ecg_monitor_vf"] = "监护仪：室颤/室速！",
            ["ecg_monitor_critical"] = "监护仪：心率 <1>，血氧 <2>%，呼吸 <3>/m。",
            ["ecg_monitor_warning"] = "监护仪：心率 <1>，血氧 <2>%，呼吸 <3>/m。",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            [Id] = "Lumara Portable ECG Monitor",
            [Id + "dsc"] = "A wearable emergency ECG monitor manufactured by Lumara.",
            [Id + "dscmanual"] =
                "A chest-worn emergency monitor. Putting it on powers it up. It shows heart rate, " +
                "blood oxygen and respiratory rate, beeps with every heartbeat, and sounds a " +
                "priority alarm when a vital crosses its threshold. A full medium battery lasts " +
                "about 15 minutes; it weighs 2.5 kg and is deliberately noisy. Wear it when " +
                "something feels wrong, not all day. It does not measure blood pressure and does " +
                "not replace the chip's full health panel. Taking it off stops monitoring; once " +
                "the battery is dead, insert a fresh medium battery.",
            [Id + "_shifthint"] = "(Hold Shift to expand the manual)",
            ["ecg_monitor_no_battery"] = "The monitor has no battery installed.",
            ["ecg_monitor_low_battery"] = "The monitor battery is low — replace it soon.",
            ["ecg_monitor_asystole"] = "ECG MONITOR: ASYSTOLE",
            ["ecg_monitor_vf"] = "ECG MONITOR: VF/VT",
            ["ecg_monitor_critical"] = "ECG MONITOR: HR <1>, SpO2 <2>%, RR <3>/m.",
            ["ecg_monitor_warning"] = "ECG MONITOR: HR <1>, SpO2 <2>%, RR <3>/m.",
        };

        public static void Register()
        {
            ItemRegistrar.Register(new CustomItem(Id)
            {
                Stats = CreateStats,
                // 克隆 AED 拿电池位、碰撞体和刚体；贴图与行为在 ConfigureTemplate 里换掉。
                TemplateSourceId = "aed",
                ConfigureTemplate = ConfigureTemplate,
                LocaleZh = Zh,
                LocaleEn = En,
                Recipe = CreateRecipe,
                LootPoolCategory = "medical",
                LootPoolExtraWeight = 0,
                GuardDropChance = 0.01f,
                RebuildLiquidStackOnAwake = false,
            });
        }

        private static ItemInfo CreateStats()
        {
            return new ItemInfo
            {
                category = "medical",
                slotRotation = -45f,
                usable = false,
                usableOnLimb = false,
                // 电池耗尽只代表没电，不销毁本体。
                destroyAtZeroCondition = false,
                weight = 2.5f,
                scaleWeightWithCondition = false,
                wearable = true,
                wearableCanBeHeld = true,
                desiredWearLimb = "UpTorso",
                // 胸带占胸前槽；和腰包/腹甲互斥，但不抢自动泵的 outertorso。
                wearSlotId = "torsofront",
                wearableVisualOffset = 20,
                wearableHitDurabilityLossMultiplier = 0f,
                value = 45,
                tags = "medicine",
                rec = new Recognition(12),
            };
        }

        private static void ConfigureTemplate(GameObject clone)
        {
            Sprite sprite = SpriteLoader.Load(SpriteKey, SpriteLoader.PixelsPerUnit / WorldSizeMultiplier);
            if (sprite == null)
            {
                Plugin.Log?.LogError($"ECG monitor template: sprite '{SpriteKey}' missing");
            }
            else if (clone.TryGetComponent<SpriteRenderer>(out SpriteRenderer renderer))
            {
                renderer.sprite = sprite;
            }

            ScaleColliders(clone, WorldSizeMultiplier);

            Item item = clone.GetComponent<Item>();

            BatteryItem battery = clone.GetComponent<BatteryItem>();
            if (battery == null)
            {
                battery = clone.AddComponent<BatteryItem>();
            }

            battery.preset = BatteryItem.BatteryPreset.Medium;
            battery.notSpawnWithBattery = false;
            battery.batteryType = "mediumbattery";
            battery.maxAllowedCharge = EcgMonitorRules.MediumBatteryCapacity;
            battery.maxCharge = EcgMonitorRules.MediumBatteryCapacity;

            if (item != null)
            {
                item.battery = battery;
                item.condition = 1f;
            }

            if (clone.GetComponent<EcgMonitorBehaviour>() == null)
            {
                clone.AddComponent<EcgMonitorBehaviour>();
            }
        }

        private static void ScaleColliders(GameObject clone, float factor)
        {
            foreach (Collider2D collider in clone.GetComponents<Collider2D>())
            {
                switch (collider)
                {
                    case BoxCollider2D box:
                        box.size *= factor;
                        box.offset *= factor;
                        break;
                    case CircleCollider2D circle:
                        circle.radius *= factor;
                        circle.offset *= factor;
                        break;
                    case CapsuleCollider2D capsule:
                        capsule.size *= factor;
                        capsule.offset *= factor;
                        break;
                    case PolygonCollider2D polygon:
                        Vector2[] points = polygon.points;
                        for (int i = 0; i < points.Length; i++)
                        {
                            points[i] *= factor;
                        }

                        polygon.points = points;
                        break;
                }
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
                    // 出厂满电；原版合成路径会给带电池物品卸电池，成品需另装中型电池。
                    resultCondition = 1f,
                },
                items = new List<RecipeItem>
                {
                    new RecipeItem(0f) { specificId = "circuitboard" },
                    new RecipeItem(0f) { specificId = "plasticchunk" },
                    new RecipeItem(0f) { specificId = "bundleofwires" },
                    new RecipeItem(0f) { specificId = "lcdscreen" },
                },
            };
        }
    }
}
