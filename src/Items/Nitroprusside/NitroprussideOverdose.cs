using System.Collections.Generic;
using UnityEngine;

namespace more_medicine.Items.Nitroprusside
{
    /// <summary>
    /// 硝普钠注射过量追踪：挂在 Body 上，按 60 秒滚动窗口累计注入量。
    ///
    /// 原版推荐剂量是 10 mL/分钟（见液体说明），窗口内远超该速率即视为过量：
    /// - 累计 ≥ 30 mL：低血压发作（血压压到 85 并延长降压约 4 分钟）；
    /// - 累计 ≥ 60 mL：50% 概率强制室颤——不除颤将在约 2~3 分钟内心脏骤停。
    ///
    /// 窗口滑出阈值后自动重新武装，可再次发作。数值都在常量里，便于调整。
    /// </summary>
    public class NitroprussideOverdose : MonoBehaviour
    {
        public const float WindowSeconds = 60f;
        public const float HypotensionMl = 30f;
        public const float ArrestMl = 60f;
        public const float ArrestChance = 0.5f;

        /// <summary>低血压发作时血压被压到的上限。</summary>
        public const float HypotensionCap = 85f;

        /// <summary>低血压发作后维持降压的时长（秒）。</summary>
        public const float HypotensionSeconds = 240f;

        private readonly List<(float time, float ml)> doses = new List<(float, float)>();
        private bool hypotensionArmed = true;
        private bool arrestArmed = true;

        public static void Record(Body body, float ml)
        {
            if (body == null || !body.alive || ml <= 0f)
            {
                return;
            }

            if (!body.TryGetComponent(out NitroprussideOverdose tracker))
            {
                tracker = body.gameObject.AddComponent<NitroprussideOverdose>();
            }

            tracker.AddDose(ml);
        }

        private void AddDose(float ml)
        {
            float now = Time.time;
            doses.Add((now, ml));
            Prune(now);
            float total = 0f;
            foreach ((float time, float amount) in doses)
            {
                total += amount;
            }

            if (total < HypotensionMl)
            {
                hypotensionArmed = true;
            }

            if (total < ArrestMl)
            {
                arrestArmed = true;
            }

            if (total >= HypotensionMl && hypotensionArmed)
            {
                hypotensionArmed = false;
                TriggerHypotension();
            }

            if (total >= ArrestMl && arrestArmed)
            {
                arrestArmed = false;
                TryTriggerArrest();
            }
        }

        private void Prune(float now)
        {
            doses.RemoveAll(d => now - d.time > WindowSeconds);
        }

        private void TriggerHypotension()
        {
            Body body = GetComponent<Body>();
            if (body == null)
            {
                return;
            }

            // 立刻压进低血压区间，再用原版药效偏移把血压目标压住一段时间。
            body.bloodPressure = Mathf.Min(body.bloodPressure, HypotensionCap);
            body.bloodPressureChangeFromMedicine += HypotensionSeconds;
            body.sicknessAmount += 8f;
            Plugin.Log?.LogInfo("nitroprusside overdose: hypotension episode");
        }

        private void TryTriggerArrest()
        {
            Body body = GetComponent<Body>();
            if (body == null)
            {
                return;
            }

            if (Random.value < ArrestChance)
            {
                // 强制室颤：进度按难度 fibrillationrate 爬到 100 后停跳，除颤可救回。
                body.TryStartFibrillation(forced: true);
                body.sicknessAmount += 12f;
                Plugin.Log?.LogInfo("nitroprusside overdose: forced fibrillation");
            }
            else
            {
                Plugin.Log?.LogInfo("nitroprusside overdose: arrest roll missed");
            }
        }
    }
}
