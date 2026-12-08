using System.Collections.Generic;
using UnityEngine;

namespace more_medicine.Items.Veltorine
{
    /// <summary>
    /// Veltorine 硫酸阿托品的服药状态，挂在 Body 上逐帧结算。
    ///
    /// 每次服用（2 片）：
    /// - 轻微口干：口渴值下降 6；
    /// - 心率抬高：心率不低于 95。
    ///
    /// 300 秒滚动窗口内累计片数分级（同一窗口内的剂量叠加）：
    /// - ≥ 7 片：全身发热，体温推向 38.6 ℃，口渴与心率加重（心率不低于 125）；
    /// - ≥ 10 片：心率过速（心率不低于 150），体温推向 39.4 ℃，口渴进一步加快；
    /// - ≥ 14 片（整板）：立刻强制室颤；约 60 秒后强制昏迷 + 呼吸抑制，
    ///   并一直持续到游戏判定死亡。
    ///
    /// 心率 / 体温都在 LateUpdate 里直接推 Body 的字段（Body.Update 当帧已结算完），
    /// 因此能盖住当帧的生理回落；窗口滑空后组件休眠，把调节交还身体。
    ///
    /// 数值都在常量里，便于调整。
    /// </summary>
    public class VeltorineAtropineEffect : MonoBehaviour
    {
        public const float WindowSeconds = 300f;

        public const int FeverTablets = 7;
        public const int TachycardiaTablets = 10;
        public const int WholeBoardTablets = 14;

        /// <summary>每次服药后的心率下限（次/分）。</summary>
        public const float DoseHeartRate = 95f;

        public const float FeverHeartRate = 125f;
        public const float TachycardiaHeartRate = 150f;

        public const float FeverTemperature = 38.6f;
        public const float TachycardiaTemperature = 39.4f;

        /// <summary>体温每秒向目标推进的幅度；要略大于游戏自身的散热回落。</summary>
        public const float TemperatureRiseRate = 0.35f;

        public const float DryMouthThirst = 6f;
        public const float FeverThirstDrain = 0.04f;
        public const float TachycardiaThirstDrain = 0.12f;

        /// <summary>整板吞下后到昏迷的延迟。</summary>
        public const float ComaDelaySeconds = 60f;

        /// <summary>呼吸抑制后的呼吸频率；低于 10 会被游戏判定为不能自主呼吸。</summary>
        public const float ComaRespiratoryRate = 8f;

        private Body body;
        private readonly List<float> tabletTimes = new List<float>();
        private bool wholeBoardTaken;
        private float wholeBoardTime;
        private bool comatose;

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

            if (!body.TryGetComponent(out VeltorineAtropineEffect effect))
            {
                effect = body.gameObject.AddComponent<VeltorineAtropineEffect>();
            }

            effect.enabled = true;
            effect.OnIntake();
        }

        private void OnIntake()
        {
            float now = Time.time;
            tabletTimes.Add(now);
            tabletTimes.Add(now);
            tabletTimes.RemoveAll(t => now - t > WindowSeconds);

            // 每次服用都口干（口渴值越低越渴），并把心率抬起来。
            body.thirst = Mathf.Max(-50f, body.thirst - DryMouthThirst);

            int count = tabletTimes.Count;

            // 过量不适：让游戏的“生病 / 药物过量”读数有反应。
            if (count >= TachycardiaTablets)
            {
                body.sicknessAmount += 6f;
                body.overdoseIndex = Mathf.Max(body.overdoseIndex, 180);
            }
            else if (count >= FeverTablets)
            {
                body.sicknessAmount += 3f;
                body.overdoseIndex = Mathf.Max(body.overdoseIndex, 120);
            }

            if (count >= WholeBoardTablets && !wholeBoardTaken)
            {
                wholeBoardTaken = true;
                wholeBoardTime = now;
                body.TryStartFibrillation(forced: true);
                body.sicknessAmount += 10f;
                Plugin.Log?.LogInfo("veltorine atropine: whole board -> forced fibrillation");
            }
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
            tabletTimes.RemoveAll(t => now - t > WindowSeconds);
            float dt = Time.deltaTime;

            // 整板：室颤已经接管循环，不再推心率 / 体温，只等 1 分钟后的昏迷。
            if (wholeBoardTaken)
            {
                if (now - wholeBoardTime >= ComaDelaySeconds)
                {
                    if (!comatose)
                    {
                        comatose = true;
                        body.sicknessAmount += 20f;
                        Plugin.Log?.LogInfo("veltorine atropine: coma + respiratory depression");
                    }

                    // 持续压到游戏判定死亡：深昏迷 + 呼吸抑制。
                    body.consciousness = 0f;
                    body.respiratoryRate = Mathf.Min(body.respiratoryRate, ComaRespiratoryRate);
                }

                return;
            }

            int count = tabletTimes.Count;
            if (count <= 0)
            {
                enabled = false;
                return;
            }

            float heartRateFloor = DoseHeartRate;
            float temperatureTarget = 0f;
            float thirstDrain = 0f;

            if (count >= TachycardiaTablets)
            {
                heartRateFloor = TachycardiaHeartRate;
                temperatureTarget = TachycardiaTemperature;
                thirstDrain = TachycardiaThirstDrain;
            }
            else if (count >= FeverTablets)
            {
                heartRateFloor = FeverHeartRate;
                temperatureTarget = FeverTemperature;
                thirstDrain = FeverThirstDrain;
            }

            // 不干扰其它原因（室颤 / 心脏骤停）造成的心率崩溃。
            if (body.fibrillationProgress <= 0f && !body.inCardiacArrest)
            {
                if (body.heartRate < heartRateFloor)
                {
                    body.heartRate = heartRateFloor;
                }

                // 阿托品拮抗迷走张力：不让血压反射把心率往回压，
                // 否则药效结束时 heartRatePressureOffset 会停在 −30，反跳成心动过缓。
                if (body.heartRatePressureOffset < 0f)
                {
                    body.heartRatePressureOffset = 0f;
                }
            }

            if (temperatureTarget > 0f)
            {
                // 只升温不降温：环境本来就更热时不该把体温“压”回目标值。
                if (body.temperature < temperatureTarget)
                {
                    body.temperature = Mathf.Min(
                        temperatureTarget,
                        body.temperature + TemperatureRiseRate * dt);
                }

                body.thirst = Mathf.Max(-50f, body.thirst - thirstDrain * dt);
            }
        }
    }
}
