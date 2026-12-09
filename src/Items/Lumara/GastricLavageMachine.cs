using System.Collections.Generic;
using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Lumara
{
    /// <summary>
    /// Lumara 便携式应急洗胃机：可复用主机（方案 A，设计稿 §3.1）。
    /// 每次使用消耗 25% 中型电池 + 1 根一次性管路，对自身即时结算（首版，§8.3）。
    /// 清除逻辑见 <see cref="GastricLavageRules"/>，摄入记录见 <see cref="GastricIngestionTracker"/>。
    /// </summary>
    internal static class GastricLavageMachine
    {
        public const string Id = "portable_gastric_lavage";

        /// <summary>贴图键，对应嵌入资源 more_medicine.assets.textures.gastric_lavage.png。</summary>
        private const string SpriteKey = "gastric_lavage";

        /// <summary>
        /// 世界尺寸倍率：2.5 kg 的台式设备不能和 0.05 kg 的注射笔一样大。
        /// 通过把 PPU 降到 32/2 = 16 实现（32px 贴图 → 2×2 世界单位）；
        /// 不能用 transform.localScale——游戏在 PickUpItem/DropItem 时会重置它。
        /// 物品栏/合成图标按纹理像素数归一化，不受此倍率影响。
        /// </summary>
        private const float WorldSizeMultiplier = 2f;

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            [Id] = "Lumara便携式应急洗胃机",
            [Id + "dsc"] =
                "由Lumara出品的便携式应急洗胃机。",
            [Id + "dscmanual"] =
                "重复使用设备，需中型电池与一次性洗胃管路。清除刚摄入、尚未吸收的胃内残留，" +
                "越早洗越干净：60 秒内 85%，之后依次降到 60%、35%、15%，超过 10 分钟无效。" +
                "腐蚀性（漂白剂）、碳氢化合物（油）禁洗，昏迷只能半量且有误吸风险；" +
                "洗胃会连带刺激食管并可能洗掉刚吃下的药。每次消耗 25% 电量与 1 根管路。",
            [Id + "_shifthint"] = "（按住 Shift 展开说明书）",
            ["gastric_lavage_cooldown"] = "洗胃机还在冷却中。",
            ["gastric_lavage_no_battery"] = "洗胃机没有安装电池。",
            ["gastric_lavage_dead_battery"] = "洗胃机的电池已经没电了。",
            ["gastric_lavage_no_tube"] = "没有一次性洗胃管路，先装上管路。",
            ["gastric_lavage_done"] = "洗胃完成：清除了胃内残留的<>%。",
            ["gastric_lavage_done_weak"] = "电量不足，只能弱洗：清除了胃内残留的<>%。",
            ["gastric_lavage_done_plain"] = "洗胃完成。",
            ["gastric_lavage_wasted"] = "胃里没有可清除的残留——白洗了，还刺激了胃。",
            ["gastric_lavage_caustic"] = "误食物有腐蚀性！洗胃造成二次损伤。",
            ["gastric_lavage_hydrocarbon"] = "误食物是碳氢化合物！洗胃会导致误吸。",
            ["gastric_lavage_note_unconscious"] = "伤员意识不清，有误吸风险。",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            [Id] = "Lumara Portable Emergency Gastric Lavage Machine",
            [Id + "dsc"] =
                "A portable emergency gastric lavage machine manufactured by Lumara.",
            [Id + "dscmanual"] =
                "Reusable device: requires a medium battery and a disposable lavage tubing set. " +
                "Clears stomach contents that were just ingested and not yet absorbed — the sooner " +
                "you lavage, the cleaner: 85% within 60 seconds, then 60%, 35%, 15%, and nothing " +
                "after 10 minutes. Contraindicated for corrosives (bleach) and hydrocarbons (oil); " +
                "unconscious patients get only half effectiveness with aspiration risk. The tube " +
                "irritates the esophagus and can wash out recently taken oral medicine. Each use " +
                "drains 25% battery and one tubing set.",
            [Id + "_shifthint"] = "(Hold Shift to expand the manual)",
            ["gastric_lavage_cooldown"] = "The lavage machine is still cooling down.",
            ["gastric_lavage_no_battery"] = "The lavage machine has no battery installed.",
            ["gastric_lavage_dead_battery"] = "The lavage machine's battery is dead.",
            ["gastric_lavage_no_tube"] = "No disposable lavage tubing found — insert a set first.",
            ["gastric_lavage_done"] = "Lavage complete: <>% of the gastric residue cleared.",
            ["gastric_lavage_done_weak"] =
                "Low battery — weak lavage: <>% of the gastric residue cleared.",
            ["gastric_lavage_done_plain"] = "Lavage complete.",
            ["gastric_lavage_wasted"] =
                "Nothing clearable in the stomach — a wasted lavage that only irritated it.",
            ["gastric_lavage_caustic"] = "Corrosive ingestion! The lavage caused secondary damage.",
            ["gastric_lavage_hydrocarbon"] =
                "Hydrocarbon ingestion! Lavage would cause aspiration.",
            ["gastric_lavage_note_unconscious"] =
                "The patient is unconscious — aspiration risk.",
        };

        public static void Register()
        {
            ItemRegistrar.Register(new CustomItem(Id)
            {
                Stats = CreateStats,
                // 与 AED 同档的带电医疗器械：克隆 aed prefab 以获得电池位、碰撞与刚体。
                TemplateSourceId = "aed",
                ConfigureTemplate = ConfigureTemplate,
                LocaleZh = Zh,
                LocaleEn = En,
                Recipe = CreateRecipe,
                // medical 池：医疗物资箱 / 商人（medical 在其 8 类里）；不进 drug 池避免刷屏。
                LootPoolCategory = "medical",
                LootPoolExtraWeight = 0,
                // 设计稿 §3：守卫极低概率。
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
                usable = true,
                usableOnLimb = false,
                // 电池设备：电量归零只代表没电，不销毁本体。
                destroyAtZeroCondition = false,
                weight = 2.5f,
                scaleWeightWithCondition = false,
                useAction = Use,
                value = 40,
                tags = "medicine",
                rec = new Recognition(10),
            };
        }

        private static void ConfigureTemplate(GameObject clone)
        {
            Sprite sprite = SpriteLoader.Load(SpriteKey, SpriteLoader.PixelsPerUnit / WorldSizeMultiplier);
            if (sprite == null)
            {
                Plugin.Log?.LogError($"gastric lavage template: sprite '{SpriteKey}' missing");
            }
            else if (clone.TryGetComponent<SpriteRenderer>(out SpriteRenderer renderer))
            {
                renderer.sprite = sprite;
            }

            // 拾取 / 悬停高亮走 Physics2D.OverlapPoint，命中的是碰撞体：
            // 视觉放大多少，碰撞区就得放大多少，否则点在外圈没反应。
            ScaleColliders(clone, WorldSizeMultiplier);

            Item item = clone.GetComponent<Item>();

            // 统一成中型电池（100 容量）满电出厂；克隆源缺电池组件时补一个。
            BatteryItem battery = clone.GetComponent<BatteryItem>();
            if (battery == null)
            {
                battery = clone.AddComponent<BatteryItem>();
            }

            battery.preset = BatteryItem.BatteryPreset.Medium;
            battery.notSpawnWithBattery = false;
            battery.batteryType = "mediumbattery";
            battery.maxAllowedCharge = GastricLavageRules.MediumBatteryCapacity;
            battery.maxCharge = GastricLavageRules.MediumBatteryCapacity;

            if (item != null)
            {
                item.battery = battery;
                item.condition = 1f;
            }

            if (clone.GetComponent<GastricLavageBehaviour>() == null)
            {
                clone.AddComponent<GastricLavageBehaviour>();
            }
        }

        /// <summary>按同一倍率放大克隆体上的全部 2D 碰撞体（尺寸与偏移一起缩放）。</summary>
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

        private static void Use(Body body, Item item)
        {
            if (body == null || item == null || item.id != Id)
            {
                return;
            }

            GastricLavageBehaviour behaviour = item.GetComponent<GastricLavageBehaviour>();
            if (behaviour == null)
            {
                behaviour = item.gameObject.AddComponent<GastricLavageBehaviour>();
            }

            // —— 前置检查：全部通过前不耗电、不耗管（设计稿 §6）——
            if (Time.time - behaviour.lastUseTime < GastricLavageRules.CooldownSeconds)
            {
                Alert(body, Locale.GetOther("gastric_lavage_cooldown"));
                return;
            }

            BatteryItem battery = item.battery != null ? item.battery : item.GetComponent<BatteryItem>();
            if (battery == null || !battery.hasBattery)
            {
                Alert(body, Locale.GetOther("gastric_lavage_no_battery"));
                return;
            }

            float charge = battery.GetCharge();
            if (charge <= 0f)
            {
                Alert(body, Locale.GetOther("gastric_lavage_dead_battery"));
                return;
            }

            if (!body.FindByIdThorough(GastricLavageTube.Id, out Item tube) || tube == null)
            {
                Alert(body, Locale.GetOther("gastric_lavage_no_tube"));
                return;
            }

            // —— 消耗（设计稿 §6：白洗 / 禁忌也要耗电、耗管）——
            behaviour.lastUseTime = Time.time;
            bool weak = charge < GastricLavageRules.BatteryThreshold;
            if (weak)
            {
                // 弱洗分支顺带耗尽电池：DrainCharge(x) 移除 x × 100 电量单位。
                battery.DrainCharge(charge * 0.01f);
            }
            else
            {
                battery.DrainCharge(GastricLavageRules.BatteryDrainNormal);
            }

            // 一次性管路：condition 归零后由原版销毁路径吃掉（与绷带同机制）。
            tube.condition = 0f;

            GastricLavageRules.LavageResult result = GastricLavageRules.Settle(body, weak);
            string message = Locale.GetOther(result.messageKey);
            if (result.percent >= 0)
            {
                message = message.Replace("<>", result.percent.ToString());
            }

            if (result.appendUnconsciousNote)
            {
                message += "\n" + Locale.GetOther("gastric_lavage_note_unconscious");
            }

            Alert(body, message);
            Sound.Play("drink", body.transform.position);
        }

        private static void Alert(Body body, string text)
        {
            PlayerCamera camera = PlayerCamera.main;
            if (camera != null && camera.body == body)
            {
                camera.DoAlert(text);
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
                    // 出厂满耐久（= 满电）；原版合成路径会给带电池物品卸电池，
                    // 所以成品需要自行装入一块中型电池。
                    resultCondition = 1f,
                },
                items = new List<RecipeItem>
                {
                    // 泵体 + 塑料 + 电路板 + 废管（设计稿 §3 配方行）。
                    new RecipeItem(0f) { specificId = "autopump" },
                    new RecipeItem(0f) { specificId = "plasticchunk" },
                    new RecipeItem(0f) { specificId = "circuitboard" },
                    new RecipeItem(0f) { specificId = "scraptube" },
                },
            };
        }
    }

    /// <summary>挂在每台洗胃机上：记录上次使用时刻，实现 10 秒冷却。</summary>
    public sealed class GastricLavageBehaviour : MonoBehaviour
    {
        public float lastUseTime = -10000f;
    }
}
