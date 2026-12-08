using more_medicine.Items.Draine;
using UnityEngine;

namespace more_medicine.Items.Aegis
{
    /// <summary>
    /// Aegis 药用小瓶（安瓿瓶 / 西林瓶）的存取与开瓶规则。
    ///
    /// 安瓿瓶：
    /// - 密封：任何容器都不能取液，也不能灌入。
    /// - 掰开后：其他容器可以取走内部液体；本体不能再存入，只当垃圾。
    ///
    /// 西林瓶：
    /// - 密封（带胶塞）：仅注射器可注入 / 抽取，且可反复使用；普通容器不可倾倒。
    ///   注射器 = 原版 syringe + Draine 预装注射器批量注册表（见 DraineSyringeSeries.IsSyringeLike）。
    /// - 掰开胶塞后：任意容器可进出液体，但会慢慢漏，无法长期储存。
    /// </summary>
    public static class AegisRules
    {
        public const string AmpouleId = "ampoule";
        public const string AmpouleOpenId = "ampoule_open";
        public const string Vial100Id = "vial";
        public const string Vial100OpenId = "vial_open";
        public const string Vial50Id = "vial50";
        public const string Vial50OpenId = "vial50_open";

        /// <summary>
        /// 容器价格（写入 ItemInfo.value 的部分）。
        /// 预灌装物品的 value 只写容器本身；内部药液价值由游戏的
        /// <c>ItemInfo.GetValue</c> / <c>DefaultValue</c> 按 LiquidStack 自动叠加，
        /// 因此这里不能再把药液价格揉进 value，否则会重复计价。
        /// 实例总价的最终修正见 <see cref="AegisContainerValuePatch"/>。
        /// </summary>
        public const int AmpoulePrice = 1;
        public const int Vial50Price = 3;
        public const int Vial100Price = 5;

        /// <summary>按基座 id 取容器价格；未知 id 返回 0。</summary>
        public static int ContainerPriceFor(string baseId)
        {
            switch (baseId)
            {
                case AmpouleId:
                    return AmpoulePrice;
                case Vial50Id:
                    return Vial50Price;
                case Vial100Id:
                    return Vial100Price;
                default:
                    return 0;
            }
        }

        /// <summary>
        /// 按**实例 id** 取容器价格：密封基座 / 预灌装批量 id 返回 1 / 3 / 5；
        /// 已打开 id 与其他物品返回 0（打开后只剩玻璃垃圾，价值全在残留药液里）。
        /// </summary>
        public static int ContainerPriceOf(string id)
        {
            if (string.IsNullOrEmpty(id) || IsOpenVersion(id))
            {
                return 0;
            }

            // 前缀一律带下划线：vial50_ 与 vial_ 不重叠，这里的顺序只是从窄到宽便于阅读。
            if (id == Vial50Id || id.StartsWith(Vial50Id + "_", System.StringComparison.Ordinal))
            {
                return Vial50Price;
            }

            if (id == Vial100Id || id.StartsWith(Vial100Id + "_", System.StringComparison.Ordinal))
            {
                return Vial100Price;
            }

            if (id == AmpouleId || id.StartsWith(AmpouleId + "_", System.StringComparison.Ordinal))
            {
                return AmpoulePrice;
            }

            return 0;
        }

        /// <summary>
        /// 按原版公式估算实例内药液的价值（元 / 升 × 升），不封顶；
        /// 只用于价格补丁，调用方仍需按原版上限截断。
        /// </summary>
        public static float LiquidValueOf(Item item)
        {
            if (item == null || !item.TryGetComponent(out WaterContainerItem container) || container.stack == null)
            {
                return 0f;
            }

            float total = 0f;
            foreach (LiquidStack stack in container.stack)
            {
                if (stack != null
                    && !string.IsNullOrEmpty(stack.liquidId)
                    && Liquids.Registry.TryGetValue(stack.liquidId, out LiquidType liquid))
                {
                    total += stack.amount * 0.001f * liquid.valuePerLiter;
                }
            }

            return total;
        }

        /// <summary>开盖后西林瓶的漏液速率（占容量的比例 / 秒）。</summary>
        public const float OpenVialLeakFractionPerSecond = 0.004f;

        private static readonly System.Collections.Generic.Dictionary<string, string> openById =
            new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.Ordinal)
            {
                [AmpouleId] = AmpouleOpenId,
                [Vial100Id] = Vial100OpenId,
                [Vial50Id] = Vial50OpenId,
            };

        /// <summary>批量预灌装 id → 对应的已打开 id（未打开时为 null）。</summary>
        public static string OpenIdFor(string sealedId)
        {
            if (string.IsNullOrEmpty(sealedId))
            {
                return null;
            }

            if (openById.TryGetValue(sealedId, out string open))
            {
                return open;
            }

            // 批量生成器条目：前缀匹配（如 ampoule_saline → ampoule_open）。
            if (sealedId.StartsWith(AmpouleId + "_", System.StringComparison.Ordinal))
            {
                return AmpouleOpenId;
            }

            if (sealedId.StartsWith(Vial100Id + "_", System.StringComparison.Ordinal))
            {
                return Vial100OpenId;
            }

            if (sealedId.StartsWith(Vial50Id + "_", System.StringComparison.Ordinal))
            {
                return Vial50OpenId;
            }

            return null;
        }

        public static bool IsOpenable(string id)
        {
            return OpenIdFor(id) != null && !IsOpenVersion(id);
        }

        public static bool IsOpenVersion(string id)
        {
            return id == AmpouleOpenId || id == Vial100OpenId || id == Vial50OpenId;
        }

        public static bool IsSealedAmpoule(string id)
        {
            if (string.IsNullOrEmpty(id) || id == AmpouleOpenId)
            {
                return false;
            }

            return id == AmpouleId || id.StartsWith(AmpouleId + "_", System.StringComparison.Ordinal);
        }

        public static bool IsOpenAmpoule(string id)
        {
            return id == AmpouleOpenId;
        }

        public static bool IsSealedVial(string id)
        {
            if (string.IsNullOrEmpty(id) || IsOpenVersion(id))
            {
                return false;
            }

            return id == Vial100Id || id == Vial50Id
                   || id.StartsWith(Vial100Id + "_", System.StringComparison.Ordinal)
                   || id.StartsWith(Vial50Id + "_", System.StringComparison.Ordinal);
        }

        public static bool IsOpenVial(string id)
        {
            return id == Vial100OpenId || id == Vial50OpenId;
        }

        private static string IdOf(Component c)
        {
            return c != null ? c.GetComponent<Item>()?.id : null;
        }

        /// <summary>
        /// 能否对密封西林瓶抽 / 注：原版空注射器，或 Draine 批量注册表内的预装注射器。
        /// </summary>
        private static bool IsSyringeId(string id)
        {
            return DraineSyringeSeries.IsSyringeLike(id);
        }

        /// <summary>
        /// 是否允许把 from 的液体倒入 to（CombineItems / CombineLiquids / 倾倒 UI 共用）。
        /// 规则按「是否已打开」判定；任一侧 id 取不到时默认拒绝涉及玻璃器皿的误配，
        /// 但纯原版容器（两边都不是玻璃器皿）仍走原版逻辑放行。
        /// </summary>
        public static bool AllowTransfer(WaterContainerItem to, WaterContainerItem from)
        {
            if (to == null || from == null)
            {
                return true;
            }

            string toId = IdOf(to);
            string fromId = IdOf(from);

            bool toGlass = IsGlasswareId(toId);
            bool fromGlass = IsGlasswareId(fromId);
            if (!toGlass && !fromGlass)
            {
                return true;
            }

            // id 缺失却挂在 WaterContainer 上：按玻璃器皿保守拒绝，避免静默放行。
            if ((toGlass && string.IsNullOrEmpty(toId)) || (fromGlass && string.IsNullOrEmpty(fromId)))
            {
                return false;
            }

            // 安瓿瓶：密封取不出也灌不进；掰开后只能出不能进。
            if (IsSealedAmpoule(toId) || IsOpenAmpoule(toId))
            {
                return false;
            }

            if (IsSealedAmpoule(fromId))
            {
                return false;
            }

            // 西林瓶密封：只有和注射器配对才允许进出。
            if (IsSealedVial(toId) || IsSealedVial(fromId))
            {
                return IsSyringeId(toId) || IsSyringeId(fromId);
            }

            // 已打开的西林瓶与其它容器：允许（漏液由 AegisBehaviour 单独处理）。
            return true;
        }

        /// <summary>是否 Aegis 玻璃器皿族（含批量 id 与开盖 id）。</summary>
        public static bool IsGlasswareId(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            return IsSealedAmpoule(id)
                   || IsOpenAmpoule(id)
                   || IsSealedVial(id)
                   || IsOpenVial(id)
                   || OpenIdFor(id) != null;
        }

        /// <summary>
        /// WaterContainerItem.AddLiquid 能否直接灌入（不看来源）。
        /// 安瓿瓶一律拒绝；西林瓶在 Combine 层再限制「仅注射器」。
        /// </summary>
        public static bool CanReceiveBlind(string containerId)
        {
            if (IsSealedAmpoule(containerId) || IsOpenAmpoule(containerId))
            {
                return false;
            }

            return true;
        }
    }
}
