using more_medicine.Core;
using UnityEngine;

namespace more_medicine.Items.Aegis
{
    /// <summary>
    /// 挂在每件 Aegis 药用小瓶上：
    /// 1) 打开后立刻换贴图（id 已由 <see cref="OpenInPlace"/> 改好）；
    /// 2) 已打开的西林瓶按容量比例缓慢漏液。
    /// </summary>
    public sealed class AegisBehaviour : MonoBehaviour
    {
        private Item item;
        private WaterContainerItem container;

        private void Awake()
        {
            item = GetComponent<Item>();
            container = GetComponent<WaterContainerItem>();
        }

        /// <summary>
        /// 物品 id → 嵌入贴图 key。
        /// 注意：贴图 key ≠ 物品 id——50 mL 西林瓶没有独立 PNG，与 100 mL 共用
        /// <c>vial</c> / <c>vial_open</c>；批量 id（如 vial_morphine、vial50_saline）先归到基座。
        /// </summary>
        public static string SpriteKeyForId(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            // 已打开：物品 id 可以是 vial50_open，贴图仍是 vial_open。
            if (id == AegisRules.AmpouleOpenId)
            {
                return AegisRules.AmpouleOpenId;
            }

            if (id == AegisRules.Vial100OpenId || id == AegisRules.Vial50OpenId)
            {
                return AegisRules.Vial100OpenId;
            }

            // 密封 / 批量预灌装：先归基座，再映射到实际存在的 PNG key。
            if (id == AegisRules.AmpouleId || AegisRules.IsSealedAmpoule(id))
            {
                return AegisRules.AmpouleId;
            }

            // 必须在 vial_ 前缀判断前排除 vial50*：vial50 不以 "vial_" 开头，
            // 但若有人写 StartsWith("vial") 会误吞；这里用精确前缀 "vial50_"。
            if (id == AegisRules.Vial50Id
                || id.StartsWith(AegisRules.Vial50Id + "_", System.StringComparison.Ordinal))
            {
                return AegisRules.Vial100Id;
            }

            if (id == AegisRules.Vial100Id
                || id.StartsWith(AegisRules.Vial100Id + "_", System.StringComparison.Ordinal))
            {
                return AegisRules.Vial100Id;
            }

            return null;
        }

        /// <summary>就地把密封瓶换成已打开版本：只改 id + 贴图，保留液体与背包槽位。</summary>
        public static void OpenInPlace(Item target)
        {
            if (target == null)
            {
                return;
            }

            string openId = AegisRules.OpenIdFor(target.id);
            if (openId == null)
            {
                return;
            }

            string spriteKey = SpriteKeyForId(openId);
            target.id = openId;

            Sprite main = SpriteLoader.Load(spriteKey);
            Sprite fill = SpriteLoader.LoadFill(spriteKey);

            if (main != null && target.TryGetComponent<SpriteRenderer>(out SpriteRenderer renderer))
            {
                renderer.sprite = main;
            }

            if (target.TryGetComponent<WaterContainerItem>(out WaterContainerItem wat) && fill != null)
            {
                wat.fillSprite = fill;
            }

            Sound.Play("glass", target.transform.position);
            Plugin.Log?.LogDebug($"glassware opened -> {openId} at {target.transform.position}");
        }

        private void Update()
        {
            if (item == null || container == null)
            {
                return;
            }

            // 已打开的西林瓶：没盖子，液体慢慢漏掉。
            if (AegisRules.IsOpenVial(item.id) && container.CurrentTotal > 0f && container.Capacity > 0f)
            {
                float leak = container.Capacity * AegisRules.OpenVialLeakFractionPerSecond * Time.deltaTime;
                if (leak > 0f)
                {
                    container.Drain(container.CalculateDrain(leak));
                }
            }
        }
    }
}
