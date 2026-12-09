using System.Collections.Generic;
using more_medicine.Core;
using more_medicine.Items.Lumara;
using UnityEngine;

namespace more_medicine.Items.FirstAid
{
    /// <summary>
    /// 急救耗材系列：活性炭（口服吸附剂）。
    ///
    /// - 随身急救的低配搭档：轻（0.1 kg）、便宜、即时生效，但只有 60 秒窗口；
    /// - 克隆原版 charcoal 模板（同为 0.1 kg 的炭块堆，无液体 / 电池组件）；
    /// - 一包一次，用完销毁；昏迷不能口服（不消耗），其余情况无论有没有东西可吸都消耗；
    /// - 结算逻辑见 <see cref="ActivatedCarbonRules"/>，摄入记录与洗胃机共用
    ///   <see cref="GastricIngestionTracker"/>。
    /// </summary>
    internal static class ActivatedCarbon
    {
        public const string Id = "activated_carbon";

        /// <summary>贴图键，对应嵌入资源 more_medicine.assets.textures.activated_carbon.png。</summary>
        private const string SpriteKey = "activated_carbon";

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            [Id] = "活性炭",
            [Id + "dsc"] =
                "一小包口服活性炭，用于吸附刚吞下的有机毒物与部分口服药物过量。",
            [Id + "dscmanual"] =
                "急救用口服吸附剂：误食后立刻吞服，60 秒内有效，每包最多吸附约 30 点胃肠道毒物，" +
                "并清掉一部分刚吃下的药物过量。只对有机毒物与口服药物有效——重金属、酒精、辐射吸不了，" +
                "腐蚀性与油还属于禁忌。意识不清时不能口服给药（误吸风险）。",
            [Id + "_shifthint"] = "（按住 Shift 展开说明书）",
            ["activated_carbon_done"] = "活性炭生效：吸附了约<>点胃肠道毒物。",
            ["activated_carbon_overdose"] = "吸附掉了一部分口服药物过量。",
            ["activated_carbon_nothing"] = "胃里没有可吸附的东西——白吃了，还添了点恶心。",
            ["activated_carbon_too_late"] = "毒物已经被吸收，活性炭来不及了。",
            ["activated_carbon_metal"] = "活性炭吸附不了重金属，这种情况该用洗胃机。",
            ["activated_carbon_alcohol"] = "酒精吸收太快，活性炭来不及吸附它。",
            ["activated_carbon_radiation"] = "放射性物质不是活性炭能处理的。",
            ["activated_carbon_caustic"] = "腐蚀性摄入不适合用活性炭：吸不了，还会掩盖病情。",
            ["activated_carbon_hydrocarbon"] = "碳氢化合物（油）吸不住，口服下去反而有误吸风险。",
            ["activated_carbon_unconscious"] = "意识不清，无法口服活性炭（误吸风险）。先保护气道。",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            [Id] = "Activated Carbon",
            [Id + "dsc"] =
                "A sachet of oral activated charcoal for adsorbing freshly swallowed organic poisons and part of an oral drug overdose.",
            [Id + "dscmanual"] =
                "Emergency oral adsorbent: swallow immediately after ingestion. Effective within 60 seconds; " +
                "each sachet adsorbs up to about 30 points of gastrointestinal toxin and clears part of a " +
                "recently taken oral drug overdose. Works only on organic poisons and oral drugs — heavy metals, " +
                "alcohol and radiation cannot be adsorbed, and corrosives or hydrocarbons are contraindicated. " +
                "Do not administer orally while unconscious (aspiration risk).",
            [Id + "_shifthint"] = "(Hold Shift to expand the manual)",
            ["activated_carbon_done"] = "Activated carbon worked: about <> points of gastrointestinal toxin adsorbed.",
            ["activated_carbon_overdose"] = "Part of the oral drug overdose was adsorbed.",
            ["activated_carbon_nothing"] =
                "Nothing adsorbable in the stomach — a wasted sachet that only brought on some nausea.",
            ["activated_carbon_too_late"] =
                "The poison has already been absorbed; activated carbon is too late.",
            ["activated_carbon_metal"] =
                "Activated carbon cannot adsorb heavy metals — use the lavage machine instead.",
            ["activated_carbon_alcohol"] =
                "Alcohol is absorbed too fast for activated carbon to catch it.",
            ["activated_carbon_radiation"] =
                "Radioactive material is not something activated carbon can handle.",
            ["activated_carbon_caustic"] =
                "Corrosive ingestion is not suitable for activated carbon: it cannot adsorb it and will mask the damage.",
            ["activated_carbon_hydrocarbon"] =
                "Hydrocarbons (oil) will not stick — taking it orally only adds aspiration risk.",
            ["activated_carbon_unconscious"] =
                "Unconscious — oral activated carbon cannot be given (aspiration risk). Secure the airway first.",
        };

        public static void Register()
        {
            ItemRegistrar.Register(new CustomItem(Id)
            {
                Stats = CreateStats,
                // 同为 0.1 kg 的炭块堆：无液体 / 电池组件，是最省事的世界模型（设计稿 §3）。
                TemplateSourceId = "charcoal",
                ConfigureTemplate = ConfigureTemplate,
                LocaleZh = Zh,
                LocaleEn = En,
                Recipe = CreateRecipe,
                // medical 池：医疗物资箱 / 商人（medical 在其 8 类里）；额外 1 份避免刷屏。
                LootPoolCategory = "medical",
                LootPoolExtraWeight = 1,
                // 设计稿 §3：守卫死亡极低概率。
                GuardDropChance = 0.02f,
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
                // 一包一次：condition 归零后由原版销毁路径吃掉（设计稿 §3）。
                destroyAtZeroCondition = true,
                weight = 0.1f,
                // 重量固定 0.1 kg，不随剩余耐久折算（整包用完即毁，没有「剩半包」状态）。
                scaleWeightWithCondition = false,
                useAction = Use,
                value = 5,
                tags = "medicine",
                rec = new Recognition(3),
            };
        }

        private static void ConfigureTemplate(GameObject clone)
        {
            // 模板是原版木炭块：只换贴图，碰撞 / 刚体等世界组件照抄。
            Sprite sprite = SpriteLoader.Load(SpriteKey);
            if (sprite == null)
            {
                Plugin.Log?.LogError($"activated carbon template: sprite '{SpriteKey}' missing");
            }
            else if (clone.TryGetComponent<SpriteRenderer>(out SpriteRenderer renderer))
            {
                renderer.sprite = sprite;
            }
        }

        private static void Use(Body body, Item item)
        {
            if (body == null || item == null || item.id != Id)
            {
                return;
            }

            // —— 前置检查（设计稿 §4.1）：喂不进嘴就是喂不进，不消耗，别让玩家白扔一包。
            // 与洗胃机刻意区分：洗胃机昏迷可以半量但会误吸，活性炭直接拒绝口服。
            if (body.consciousness < ActivatedCarbonRules.UnconsciousThreshold)
            {
                Alert(body, Locale.GetOther("activated_carbon_unconscious"));
                return;
            }

            // —— 消耗（设计稿 §4.2）：前置检查通过就消耗，白吃 / 禁忌也照样消耗 ——
            item.condition = 0f;

            ActivatedCarbonRules.CarbonResult result = ActivatedCarbonRules.Settle(body);
            string message = Locale.GetOther(result.messageKey);
            if (result.amount >= 0)
            {
                message = message.Replace("<>", result.amount.ToString());
            }

            // 「做成了事」= 吸到了 sickness 或清掉了过量；只有这两种主提示才追加禁忌警告，
            // 否则主提示本身就在讲腐蚀性 / 油，会重复。
            bool effective = result.messageKey == "activated_carbon_done"
                || result.messageKey == "activated_carbon_overdose";

            // 过量行只在它不是主提示时追加（只清过量时它就是主提示，再追加就重复了）。
            if (result.appendOverdoseNote && result.messageKey != "activated_carbon_overdose")
            {
                message += "\n" + Locale.GetOther("activated_carbon_overdose");
            }

            if (effective)
            {
                if (result.aggravateCaustic)
                {
                    message += "\n" + Locale.GetOther("activated_carbon_caustic");
                }

                if (result.aggravateHydrocarbon)
                {
                    message += "\n" + Locale.GetOther("activated_carbon_hydrocarbon");
                }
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
                // INT 4：把木炭磨碎、用帆布包成小包——游戏里的「土法活性炭」（设计稿 §3）。
                INT = 4,
                category = Recipes.RecipeCategory.Medicine,
                result = new RecipeResult
                {
                    id = Id,
                    // 出厂满耐久（整包未拆封）。
                    resultCondition = 1f,
                },
                items = new List<RecipeItem>
                {
                    new RecipeItem(0f) { specificId = "charcoal" },
                    new RecipeItem(0f) { specificId = "canvas" },
                },
            };
        }
    }
}
