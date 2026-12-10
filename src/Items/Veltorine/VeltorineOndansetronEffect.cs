using System.Collections.Generic;
using UnityEngine;

namespace more_medicine.Items.Veltorine
{
    /// <summary>
    /// Veltorine 昂丹司琼的服药状态，挂在 Body 上逐帧结算。
    ///
    /// 每次服用（2 片）：
    /// - 立刻压低恶心：sicknessAmount −25（Mathf.Max 兜底到 0，不写负值，
    ///   否则同帧的游戏侧 clamp 会把这次扣减吞掉）；
    /// - 心情 +2。
    ///
    /// 180 秒药效窗口内每帧（LateUpdate，Body.Update 之后）：
    /// - 恶心每秒再压 0.4（同样 Mathf.Max 兜底到 0）——这是对抗「病因持续回涨」的
    ///   持续压力，不是第二份 −25；数值给大会变成「3 分钟免疫恶心」；
    /// - 呕吐计时由 <see cref="VeltorineOndansetronPatches"/> 每秒排空，
    ///   窗口内真正止吐（ActiveInWindow 就是给它看的开关）。
    ///
    /// 300 秒滚动窗口内累计片数分级（照 VeltorineEffect.tabletTimes，无效剂量也计入）：
    /// - ≥ 8 片：sicknessAmount += 10，并在 30 秒内把意识压在 90 以下（头晕）；
    /// - ≥ 12 片：纤颤进度 +5、overdoseIndex 抬到 120（心律风险）。
    /// 每档只触发一次（armed 布尔），窗口滑空后重新累计可再次触发。
    ///
    /// 数值都在常量里，便于调整。
    /// </summary>
    public class VeltorineOndansetronEffect : MonoBehaviour
    {
        /// <summary>单次药效窗口（秒）。</summary>
        public const float EffectSeconds = 180f;

        /// <summary>每次服药立刻压掉的恶心值（Mathf.Max 兜底到 0）。</summary>
        public const float DoseSicknessCut = 25f;

        /// <summary>每次服药的心情补偿。</summary>
        public const float DoseHappiness = 2f;

        /// <summary>窗口内每秒持续压掉的恶心值（对抗病因回涨，不是第二份 −25）。</summary>
        public const float SicknessDrainPerSecond = 0.4f;

        /// <summary>过量计数的滚动窗口（秒）。</summary>
        public const float OverdoseWindowSeconds = 300f;

        /// <summary>第一档过量：窗口内累计片数。</summary>
        public const int NauseaWorsenTablets = 8;

        public const float NauseaWorsenSickness = 10f;

        /// <summary>第一档过量后的意识上限（头晕）与持续时间。</summary>
        public const float ConsciousnessCap = 90f;

        public const float DizzySeconds = 30f;

        /// <summary>第二档过量：窗口内累计片数。</summary>
        public const int ArrhythmiaTablets = 12;

        public const float ArrhythmiaFibrillation = 5f;

        public const int ArrhythmiaOverdoseIndex = 120;

        private Body body;
        private float effectLeft;
        private float dizzyLeft;
        private readonly List<float> tabletTimes = new List<float>();
        private bool nauseaArmed = true;
        private bool arrhythmiaArmed = true;

        /// <summary>药效窗口是否仍有效；Vomiter 补丁按它决定排不排空呕吐计时。</summary>
        public bool ActiveInWindow => effectLeft > 0f && body != null && body.alive;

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

            if (!body.TryGetComponent(out VeltorineOndansetronEffect effect))
            {
                effect = body.gameObject.AddComponent<VeltorineOndansetronEffect>();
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

            // 立刻压低恶心：Mathf.Max 兜底，不给游戏留负值去 clamp。
            body.sicknessAmount = Mathf.Max(0f, body.sicknessAmount - DoseSicknessCut);
            body.happiness += DoseHappiness;

            int count = tabletTimes.Count;
            if (count < NauseaWorsenTablets)
            {
                nauseaArmed = true;
            }

            if (count < ArrhythmiaTablets)
            {
                arrhythmiaArmed = true;
            }

            if (count >= NauseaWorsenTablets && nauseaArmed)
            {
                nauseaArmed = false;
                body.sicknessAmount += NauseaWorsenSickness;
                dizzyLeft = DizzySeconds;
                Plugin.Log?.LogInfo("veltorine ondansetron: overdose -> nausea worsened");
            }

            if (count >= ArrhythmiaTablets && arrhythmiaArmed)
            {
                arrhythmiaArmed = false;
                body.fibrillationProgress += ArrhythmiaFibrillation;
                body.overdoseIndex = Mathf.Max(body.overdoseIndex, ArrhythmiaOverdoseIndex);
                Plugin.Log?.LogInfo("veltorine ondansetron: overdose -> fibrillation risk");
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
                body.sicknessAmount = Mathf.Max(0f, body.sicknessAmount - SicknessDrainPerSecond * dt);
                effectLeft -= dt;
            }

            // 头晕：必须逐帧压住，一次性写 consciousness 会被 Body.Update 当帧重算掉。
            if (dizzyLeft > 0f)
            {
                body.consciousness = Mathf.Min(body.consciousness, ConsciousnessCap);
                dizzyLeft -= dt;
            }

            // 计数窗口滑空前不能离场，否则短时间连吃的累计片数会被清零。
            // 这里只休眠不自毁：Destroy 与同帧的服药回调有竞态，休眠可随时被 OnIntake 唤醒。
            if (effectLeft <= 0f && dizzyLeft <= 0f && tabletTimes.Count == 0)
            {
                enabled = false;
            }
        }
    }
}
