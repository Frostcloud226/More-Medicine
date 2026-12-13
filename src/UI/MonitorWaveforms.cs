using UnityEngine;

namespace more_medicine.UI
{
    /// <summary>
    /// 血氧脉搏波（plethysmogram）的采样函数。
    /// 以 <see cref="Body.heartProg"/> 为心搏相位，叠加收缩峰、重搏切迹和舒张期回落；
    /// 血氧越低波幅越小，室颤/停搏时几乎拉平。不依赖原版贴图或曲线。
    /// </summary>
    internal sealed class PlethWaveGenerator
    {
        public void Reset()
        {
        }

        public float Sample(Body body, float dt)
        {
            if (body == null)
            {
                return -0.72f;
            }

            // 相对于心电 QRS 延迟约 1/3 个心动周期，更接近真实的脉搏波传导延迟。
            float phase = Mathf.Repeat(body.heartProg - 0.34f, 1f);
            float pulse = PulseShape(phase);

            // 血氧 100% 时满波幅；血氧 50% 以下接近一条直线。
            float perfusion = Mathf.Clamp01((body.bloodOxygen - 50f) / 50f);
            float amplitude = perfusion * perfusion;

            if (body.inCardiacArrest)
            {
                amplitude = 0.015f;
            }
            else if (body.fibrillationProgress >= 75f)
            {
                amplitude = 0.03f;
            }
            else if (body.fibrillationProgress > 40f)
            {
                amplitude *= Mathf.Lerp(1f, 0.35f, (body.fibrillationProgress - 40f) / 35f);
            }

            float wander = Mathf.Sin(Time.unscaledTime * 0.85f) * 0.015f;
            float value = -0.72f + (pulse * 1.45f + wander) * amplitude;
            return Mathf.Clamp(value, -1f, 1f);
        }

        /// <summary>单个心动周期的脉搏波形：主峰、重搏波、舒张期基线。</summary>
        private static float PulseShape(float phase)
        {
            float systolic = Mathf.Exp(-Mathf.Pow((phase - 0.13f) / 0.055f, 2f));
            float dicrotic = 0.38f * Mathf.Exp(-Mathf.Pow((phase - 0.36f) / 0.085f, 2f));
            float diastolic = 0.10f * Mathf.Exp(-Mathf.Pow((phase - 0.72f) / 0.13f, 2f));
            return Mathf.Clamp01(systolic + dicrotic + diastolic);
        }
    }

    /// <summary>
    /// 呼吸波（阻抗呼吸图）的采样函数。
    /// 用 <see cref="Body.respiratoryRate"/> 换算成每分钟呼吸次数驱动相位，
    /// 叠加谐波、基线漂移和轻微噪声；呼吸停止或停搏时逐渐拉平。
    /// </summary>
    internal sealed class RespirationWaveGenerator
    {
        private const float TwoPi = Mathf.PI * 2f;

        private float phase;
        private float noisePhase;
        private float amplitude = 1f;

        public void Reset()
        {
            phase = 0f;
            noisePhase = 0f;
            amplitude = 1f;
        }

        public float Sample(Body body, float dt)
        {
            if (body == null)
            {
                return -0.18f;
            }

            // Body.respiratoryRate 是显示值的 4 倍，例如 100 -> 25/min。
            float breathsPerMinute = Mathf.Clamp(body.respiratoryRate * 0.25f, 0f, 60f);
            float breathRate = breathsPerMinute / 60f;

            phase = Mathf.Repeat(phase + breathRate * dt, 1f);
            noisePhase += dt;

            bool breathing = body.alive
                             && body.breathing
                             && !body.inCardiacArrest
                             && breathsPerMinute > 1.5f;

            float target = breathing ? Mathf.Clamp01(breathsPerMinute / 10f) : 0.03f;
            amplitude = Mathf.MoveTowards(amplitude, target, dt * 1.5f);

            float shape = 0.70f * Mathf.Sin(phase * TwoPi)
                          + 0.16f * Mathf.Sin(phase * TwoPi * 2f + 0.65f)
                          + 0.06f * Mathf.Sin(phase * TwoPi * 3f + 1.35f);

            float drift = (Mathf.PerlinNoise(noisePhase * 0.45f, 7.31f) - 0.5f) * 0.22f;
            float tremor = Mathf.Sin(noisePhase * 11.7f + 0.8f) * 0.018f
                           + Mathf.Sin(noisePhase * 23.1f + 2.4f) * 0.009f;

            float value = -0.18f + (shape * 0.82f + drift + tremor) * amplitude;
            return Mathf.Clamp(value, -1f, 1f);
        }
    }
}
