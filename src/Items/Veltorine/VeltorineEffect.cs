using System.Collections.Generic;
using UnityEngine;

namespace more_medicine.Items.Veltorine
{
    /// <summary>
    /// Veltorine 氨氯地平的服药状态，挂在 Body 上逐帧结算。
    ///
    /// 单次药效（共 10 分钟）：
    /// - 前 2 分钟血压线性下降 25 mmHg（以服药瞬间的血压为基准，下限 80，避开原版 &lt;78 触发室颤的红线）；
    /// - 之后保持在该水平（±2 mmHg 小幅波动），直到 10 分钟结束自然回升；
    /// - 降压期间血压被「压」在目标以下：药物阻止回升，但失血等其它原因仍可继续降压。
    ///
    /// 血压 ≥ 160 时服用无效（药片照常消耗，不进药效）。
    ///
    /// 过量（300 秒滚动窗口内累计片数，无效剂量也计入）：
    /// - ≥ 7 片：低血压发作（血压压到 85 并维持约 4 分钟）；
    /// - ≥ 14 片：70% 概率强制室颤——不除颤将在约 2~3 分钟内心脏骤停。
    ///
    /// 数值都在常量里，便于调整。
    /// </summary>
    public class VeltorineEffect : MonoBehaviour
    {
        /// <summary>血压 ≥ 该值时服用无效（游戏内读数约 160/105）。</summary>
        public const float IneffectivePressure = 160f;

        public const float TotalSeconds = 600f;
        public const float RampSeconds = 120f;
        public const float DropMmHg = 25f;

        /// <summary>降压目标下限；低于 78 会触发原版自动室颤机制。</summary>
        public const float GoalFloor = 80f;

        public const float NoiseMmHg = 2f;

        public const float WindowSeconds = 300f;
        public const int HypotensionTablets = 7;
        public const int ArrestTablets = 14;
        public const float ArrestChance = 0.7f;

        public const float HypotensionCap = 85f;
        public const float HypotensionSeconds = 240f;

        private Body body;
        private float baseline;
        private float effectLeft;
        private float hypotensionLeft;
        private readonly List<float> tabletTimes = new List<float>();
        private bool hypotensionArmed = true;
        private bool arrestArmed = true;

        private void Awake()
        {
            body = GetComponent<Body>();
        }

        /// <summary>
        /// 服用一次（2 片）。<paramref name="ineffective"/> 表示血压过高、本次无效；
        /// 无效剂量照常消耗并计入过量窗口。
        /// </summary>
        public static void RecordIntake(Body body, bool ineffective)
        {
            if (body == null || !body.alive)
            {
                return;
            }

            if (!body.TryGetComponent(out VeltorineEffect effect))
            {
                effect = body.gameObject.AddComponent<VeltorineEffect>();
            }

            effect.enabled = true;
            effect.OnIntake(ineffective);
        }

        private void OnIntake(bool ineffective)
        {
            float now = Time.time;
            tabletTimes.Add(now);
            tabletTimes.Add(now);
            tabletTimes.RemoveAll(t => now - t > WindowSeconds);

            int count = tabletTimes.Count;
            if (count < HypotensionTablets)
            {
                hypotensionArmed = true;
            }

            if (count < ArrestTablets)
            {
                arrestArmed = true;
            }

            if (count >= HypotensionTablets && hypotensionArmed)
            {
                hypotensionArmed = false;
                hypotensionLeft = HypotensionSeconds;
                body.sicknessAmount += 6f;
                Plugin.Log?.LogInfo("veltorine overdose: hypotension episode");
            }

            if (count >= ArrestTablets && arrestArmed)
            {
                arrestArmed = false;
                if (Random.value < ArrestChance)
                {
                    body.TryStartFibrillation(forced: true);
                    body.sicknessAmount += 10f;
                    Plugin.Log?.LogInfo("veltorine overdose: forced fibrillation");
                }
                else
                {
                    Plugin.Log?.LogInfo("veltorine overdose: arrest roll missed");
                }
            }

            if (ineffective)
            {
                Plugin.Log?.LogInfo("veltorine: dose ineffective (BP >= 160)");
                return;
            }

            // 再服一剂：刷新 10 分钟药效时钟，基准血压沿用首剂，保持降压幅度一致。
            if (effectLeft <= 0f)
            {
                baseline = body.bloodPressure;
            }

            effectLeft = TotalSeconds;
        }

        private void LateUpdate()
        {
            if (body == null)
            {
                return;
            }

            float desired = body.bloodPressure;

            if (effectLeft > 0f)
            {
                float goal = Mathf.Max(baseline - DropMmHg, GoalFloor);
                float elapsed = TotalSeconds - effectLeft;
                desired = elapsed < RampSeconds
                    ? Mathf.Lerp(baseline, goal, elapsed / RampSeconds)
                    : goal + Noise();
            }

            if (hypotensionLeft > 0f)
            {
                desired = Mathf.Min(desired, HypotensionCap);
            }

            // 只向下压：不阻止失血等其它原因继续降压。
            if (body.bloodPressure > desired)
            {
                body.bloodPressure = Mathf.Lerp(
                    body.bloodPressure,
                    desired,
                    1f - Mathf.Exp(-3f * Time.deltaTime));
            }

            effectLeft -= Time.deltaTime;
            hypotensionLeft -= Time.deltaTime;

            // 计数窗口滑空前不能离场，否则短时间连吃的累计片数会被清零。
            // 这里只休眠不自毁：Destroy 与同帧的服药回调有竞态，休眠可随时被 OnIntake 唤醒。
            tabletTimes.RemoveAll(t => Time.time - t > WindowSeconds);
            if (effectLeft <= 0f && hypotensionLeft <= 0f && tabletTimes.Count == 0)
            {
                enabled = false;
            }
        }

        /// <summary>平顶期的 ±<see cref="NoiseMmHg"/> 平滑小幅波动。</summary>
        private static float Noise()
        {
            return Mathf.Sin(Time.time * 0.35f) * NoiseMmHg * 0.6f
                   + Mathf.Sin(Time.time * 0.13f + 2.1f) * NoiseMmHg * 0.4f;
        }
    }
}
