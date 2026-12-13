using System.Linq;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using more_medicine.Items.Aegis;
using more_medicine.Items.Draine;
using more_medicine.Items.Eloxine;
using more_medicine.Items.FirstAid;
using more_medicine.Items.Hemostasis;
using more_medicine.Items.Lumara;
using more_medicine.Items.Nitroprusside;
using more_medicine.Items.RouteFixes;
using more_medicine.Items.Veltorine;

namespace more_medicine
{
    [BepInPlugin(PluginInfo.PLUGIN_GUID, PluginInfo.PLUGIN_NAME, PluginInfo.PLUGIN_VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            Harmony harmony = new Harmony(PluginInfo.PLUGIN_GUID);
            // PatchAll() 只扫描当前程序集（more_medicine），不会干扰其它 mod。
            harmony.PatchAll();

            // 新物品在这里挂上定义；补丁与生命周期由 Core.ItemRegistrar 统一驱动。
            // 所有 Eloxine 笔用尽后都就地变成同一个废弃壳，所以只注册一份。
            EloxineItem.Register();
            EloxineWasteItem.Register();
            EloxineNaloxoneItem.Register();
            EloxineFactor7Item.Register();
            EloxineAc3Item.Register();
            EloxineAc4Item.Register();

            // 本模组新增药液：肝素 / 氨甲环酸。必须先注册进 Liquids.Registry，
            // 下面的 Aegis / Draine 系列在注册时会用它校验预装药液。
            MoreLiquids.Register();

            // Draine 预装注射器系列：整张表批量注册（药液 / 名字 / 价值 / 简介 / 说明见定义表）。
            DraineSyringeSeries.Register();

            // Aegis 药用小瓶系列（安瓿瓶 / 西林瓶）：基座 + 批量预灌装 + 开盖 / 存取规则。
            AegisVialSeries.Register();

            // 硝普钠药液行为规则：只能注射、不能口服，短时间注射过多会低血压甚至心脏骤停。
            // 生产 / 获取途径（迷你桶、Aegis 西林瓶、原版瓶）保持原样不动。
            NitroprussideSolution.Register();

            // Veltorine 口服药系列：氨氯地平降压药、硫酸阿托品片、氨甲环酸片、
            // 昂丹司琼止吐片、布洛芬片（板装 14 片）。
            VeltorineItem.Register();
            VeltorineAtropineItem.Register();
            VeltorineTranexamicAcidItem.Register();
            VeltorineOndansetronItem.Register();
            VeltorineIbuprofenItem.Register();

            // 胺碘酮 / 血管加压素口服途径修复：口服置空 + 禁用原版瓶「使用」动作
            // （补丁在 PatchAll 时已挂上，这里只改 Liquids.Registry 里的 onDrink）。
            OralRouteFixes.Register();

            // Lumara 医疗器械系列：便携式应急洗胃机（可复用主机）+ 一次性管路（耗材）。
            // 摄入记录与洗胃结算的 Harmony 补丁在 PatchAll 时已挂上。
            GastricLavageMachine.Register();
            GastricLavageTube.Register();

            // Lumara 便携式心电监护仪（demo）：可穿戴急救监护胸带，
            // 心率/血氧/呼吸 + 心跳音/分级报警音 + 小 HUD。
            EcgMonitor.Register();

            // 急救耗材系列：活性炭（口服吸附剂）。洗胃机清「胃」，活性炭吸「毒」，
            // 共用同一套摄入记录（GastricIngestionTracker），结算互不双份收益。
            ActivatedCarbon.Register();

            // 自检：列出实际挂上的补丁。数量为 0 说明注解写法被 Harmony 静默跳过。
            string patched = string.Join(", ", harmony.GetPatchedMethods()
                .Select(m => $"{m.DeclaringType?.Name}::{m.Name}"));
            Log.LogInfo($"patched {harmony.GetPatchedMethods().Count()} method(s): {patched}");

            Log.LogInfo($"Plugin {PluginInfo.PLUGIN_GUID} is loaded!");
        }
    }
}
