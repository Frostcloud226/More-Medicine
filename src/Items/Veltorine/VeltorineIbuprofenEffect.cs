using System.Collections.Generic;
using UnityEngine;

namespace more_medicine.Items.Veltorine
{
    /// <summary>
    /// Veltorine 布洛芬的服药状态，挂在 Body 上逐帧结算。
    ///
    /// 关键时序：Limb.Update 每帧把 pain 以 1/s 拉向 15 − skinHealth×0.15 + infection×0.1
    /// （受伤时是瞬间 +40~100 的 spike），Body.Update 又每帧用
    /// averagePain = max(limb.pain − curAdrenaline×0.5) 重算。
    /// 所以必须在 LateUpdate（Body.Update 之后）直接压 Limb.pain，才能盖住当帧的读数。
    ///
    /// 每次服用（2 片）：
    /// - sicknessAmount += 3（伤胃）。
    ///
    /// 600 秒药效窗口内每帧（LateUpdate）：
    /// - 全肢体 pain 每秒压 1.5（比游戏自身 1/s 的回落更快，能持续压低而不是被拉回去）；
    /// - skinHealth &lt; 100 的肢体，bleedAmount 抬到不低于 1.5（凝血变差），
    ///   也就是伤口在药效期间一直以 1.5×bleedingSpeedMultiplier 的速度渗血。
    ///   用「设下限」而不是「累加」：累加会被游戏 clamp 到 100 − skinHealth，
    ///   在轻伤肢体上等于把伤口直接拉满，血容量掉得太快。
    ///
    /// 300 秒滚动窗口内累计片数分级（照 VeltorineEffect.tabletTimes）：
    /// - ≥ 8 片：internalBleeding += 6、sicknessAmount += 10（胃出血）；
    /// - ≥ 14 片（整板）：再 internalBleeding += 12、overdoseIndex 抬到 180。
    /// 每档只触发一次（armed 布尔），窗口滑空后重新累计可再次触发。
    ///
    /// 数值都在常量里，便于调整。
    /// </summary>
    public class VeltorineIbuprofenEffect : MonoBehaviour
    {
        /// <summary>单次药效窗口（秒）。</summary>
        public const float EffectSeconds = 600f;

        /// <summary>窗口内每秒压掉的肢体疼痛（要快于游戏自身的 1/s 回落）。</summary>
        public const float PainDrainPerSecond = 1.5f;

        /// <summary>每次服药的伤胃量。</summary>
        public const float DoseSickness = 3f;

        /// <summary>
        /// 窗口内未愈合肢体出血量的下限（凝血变差）。
        /// bleedAmount 每 +1 约等于 bleedingSpeedMultiplier（默认 0.01）×1 点血容量/秒，
        /// 1.5 即药效期间每条未愈合肢体持续渗 0.015/秒（10 分钟约 9 点血容量）。
        /// </summary>
        public const float NsaidBleedFloor = 1.5f;

        /// <summary>过量计数的滚动窗口（秒）。</summary>
        public const float OverdoseWindowSeconds = 300f;

        /// <summary>第一档过量：窗口内累计片数。</summary>
        public const int GastricBleedingTablets = 8;

        public const float GastricBleedingInternal = 6f;

        public const float GastricBleedingSickness = 10f;

        /// <summary>第二档过量：窗口内累计片数（整板）。</summary>
        public const int WholeBoardTablets = 14;

        public const float WholeBoardInternal = 12f;

        public const int WholeBoardOverdoseIndex = 180;

        private Body body;
        private float effectLeft;
        private readonly List<float> tabletTimes = new List<float>();
        private bool gastricArmed = true;
        private bool boardArmed = true;

        private void Awake()
        {
            body = GetComponent<Body>();
        }

        /// <summary>服用一次（2 片）。</summary>
        public static void RecordIntake(Body body)
        {
            if (body == null || !body.alive)
            {
                return;
            }

            if (!body.TryGetComponent(out VeltorineIbuprofenEffect effect))
            {
                effect = body.gameObject.AddComponent<VeltorineIbuprofenEffect>();
            }

            effect.enabled = true;
            effect.OnIntake();
        }

        private void OnIntake()
        {
            float now = Time.time;
            tabletTimes.Add(now);
            tabletTimes.Add(now);
            tabletTimes.RemoveAll(t => now - t > OverdoseWindowSeconds);

            // 每次都伤胃。
            body.sicknessAmount += DoseSickness;

            int count = tabletTimes.Count;
            if (count < GastricBleedingTablets)
            {
                gastricArmed = true;
            }

            if (count < WholeBoardTablets)
            {
                boardArmed = true;
            }

            if (count >= GastricBleedingTablets && gastricArmed)
            {
                gastricArmed = false;
                body.internalBleeding += GastricBleedingInternal;
                body.sicknessAmount += GastricBleedingSickness;
                Plugin.Log?.LogInfo("veltorine ibuprofen: overdose -> gastric bleeding");
            }

            if (count >= WholeBoardTablets && boardArmed)
            {
                boardArmed = false;
                body.internalBleeding += WholeBoardInternal;
                body.overdoseIndex = Mathf.Max(body.overdoseIndex, WholeBoardOverdoseIndex);
                Plugin.Log?.LogInfo("veltorine ibuprofen: overdose -> whole board, internal bleeding worsens");
            }

            effectLeft = EffectSeconds;
        }

        private void LateUpdate()
        {
            if (body == null)
            {
                return;
            }

            if (!body.alive)
            {
                enabled = false;
                return;
            }

            float now = Time.time;
            float dt = Time.deltaTime;
            tabletTimes.RemoveAll(t => now - t > OverdoseWindowSeconds);

            if (effectLeft > 0f)
            {
                float painDrain = PainDrainPerSecond * dt;

                Limb[] limbs = body.limbs;
                if (limbs != null)
                {
                    foreach (Limb limb in limbs)
                    {
                        // 直接压 Limb.pain：在 Body.Update 之后写，下一帧 averagePain 才读得到。
                        limb.pain = Mathf.Max(0f, limb.pain - painDrain);

                        // 凝血代价：只对未愈合的肢体设出血下限，不去累加（累加会被游戏
                        // clamp 到 100 − skinHealth，轻伤肢体等于被拉满伤口）。
                        float bleedFloor = Mathf.Min(NsaidBleedFloor, 100f - limb.skinHealth);
                        if (bleedFloor > 0f && limb.bleedAmount < bleedFloor)
                        {
                            limb.bleedAmount = bleedFloor;
                        }
                    }
                }

                effectLeft -= dt;
            }

            // 计数窗口滑空前不能离场，否则短时间连吃的累计片数会被清零。
            // 这里只休眠不自毁：Destroy 与同帧的服药回调有竞态，休眠可随时被 OnIntake 唤醒。
            if (effectLeft <= 0f && tabletTimes.Count == 0)
            {
                enabled = false;
            }
        }
    }
}
