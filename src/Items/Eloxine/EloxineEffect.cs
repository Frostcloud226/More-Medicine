using UnityEngine;

namespace more_medicine.Items.Eloxine
{
    /// <summary>
    /// Eloxine 的应急状态逻辑。挂在 Body 上，逐帧结算：
    /// 一段约 45 秒的“应急窗口”（维持肾上腺素、升血氧/血压、压制疼痛、回体力），
    /// 窗口结束后进入反跳（虚脱、低血压、疼痛回升），并留下约 90 秒的不应期。
    /// 在心动过速 / 肾上腺素偏高 / 不应期内使用，会累积心律失常风险。
    /// 另可对单个肢体挂“肌肉腐蚀”（打错部位时按秒扣肌肉健康度）。
    /// </summary>
    public class EloxineEffect : MonoBehaviour
    {
        public const float WindowSeconds = 45f;
        public const float CrashSeconds = 25f;
        public const float RefractorySeconds = 90f;

        private Body body;
        private float windowLeft;
        private float crashLeft;
        private float refractoryLeft;
        private int doses;
        private Limb drainLimb;
        private float drainLeft;

        public static void Apply(Body body, float epinephrineMl, float oxylineMl, float potencyMult)
        {
            if (body == null || !body.alive)
            {
                return;
            }

            if (!body.TryGetComponent(out EloxineEffect effect))
            {
                effect = body.gameObject.AddComponent<EloxineEffect>();
            }

            effect.Dose(epinephrineMl, oxylineMl, potencyMult);
        }

        /// <summary>打错部位：肾上腺素不生效，注射部位肌肉按 1/s 持续扣减，共 <paramref name="seconds"/> 秒。</summary>
        public static void ApplyMuscleDrain(Limb limb, float seconds)
        {
            if (limb == null || limb.body == null || !limb.body.alive)
            {
                return;
            }

            if (!limb.body.TryGetComponent(out EloxineEffect effect))
            {
                effect = limb.body.gameObject.AddComponent<EloxineEffect>();
            }

            effect.drainLimb = limb;
            effect.drainLeft = seconds;
        }

        private void Awake()
        {
            body = GetComponent<Body>();
        }

        private void Dose(float epinephrineMl, float oxylineMl, float potencyMult)
        {
            if (body == null)
            {
                return;
            }

            float potency = Mathf.Clamp01(epinephrineMl / EloxineItem.EpinephrineMl) * 0.75f
                            + Mathf.Clamp01(oxylineMl / EloxineItem.OxylineMl) * 0.25f;

            bool alreadyActive = windowLeft > 0f;
            bool refractory = refractoryLeft > 0f;
            bool tachycardic = body.heartRate > 150f || body.curAdrenaline > 55f;
            bool misuse = alreadyActive || refractory || tachycardic;

            doses++;

            float added = WindowSeconds * Mathf.Clamp(potency, 0.35f, 1f) * potencyMult;
            if (alreadyActive)
            {
                added *= 0.5f;
            }

            if (refractory)
            {
                added *= 0.6f;
            }

            windowLeft += added;
            crashLeft = 0f;

            // 即时效果：升压 + 强心 + 少量止痛/回体力。
            // 负的 bloodPressureChangeFromMedicine 会抬高血压目标（血管加压素同向）。
            body.bloodPressureChangeFromMedicine -= 30f * potencyMult;
            body.adrenaline = Mathf.Max(body.adrenaline, 95f);
            body.bloodOxygen = Mathf.Min(100f, body.bloodOxygen + 10f * potencyMult);
            body.stamina = Mathf.Min(100f, body.stamina + 15f * potencyMult);
            foreach (Limb limb in body.limbs)
            {
                limb.pain = Mathf.Max(0f, limb.pain - 12f * potencyMult);
            }

            if (misuse)
            {
                // 用错时机：升压药变成心律失常的推手。
                float risk = 10f;
                if (alreadyActive)
                {
                    risk += 8f;
                }

                if (refractory)
                {
                    risk += 8f;
                }

                body.fibrillationProgress += risk;
                body.sicknessAmount += 6f;
                if (doses >= 3 && body.fibrillationProgress > 25f)
                {
                    body.TryStartFibrillation(forced: true);
                }
            }
        }

        private void Update()
        {
            if (body == null)
            {
                return;
            }

            if (!body.alive)
            {
                Destroy(this);
                return;
            }

            float dt = Time.deltaTime;

            if (drainLeft > 0f)
            {
                if (drainLimb == null)
                {
                    drainLeft = 0f;
                }
                else
                {
                    drainLimb.muscleHealth = Mathf.Max(0f, drainLimb.muscleHealth - dt);
                    drainLeft -= dt;
                    if (drainLeft <= 0f)
                    {
                        drainLeft = 0f;
                        drainLimb = null;
                    }
                }
            }

            if (refractoryLeft > 0f)
            {
                refractoryLeft -= dt;
            }

            if (windowLeft > 0f)
            {
                windowLeft -= dt;

                // 应急窗口：把身体按“还能跑、还能打”的方向托住。
                body.adrenaline = Mathf.Max(body.adrenaline, 82f);
                body.bloodOxygen = Mathf.Min(100f, body.bloodOxygen + 2.2f * dt);
                body.respiratoryRate = Mathf.Min(100f, body.respiratoryRate + 3f * dt);
                body.stamina = Mathf.Min(100f, body.stamina + 0.9f * dt);
                if (body.fibrillationProgress > 0f)
                {
                    body.fibrillationProgress = Mathf.Max(0f, body.fibrillationProgress - 1.2f * dt);
                }

                foreach (Limb limb in body.limbs)
                {
                    limb.pain = Mathf.Max(0f, limb.pain - 0.30f * dt);
                }

                if (windowLeft <= 0f)
                {
                    BeginCrash();
                }

                return;
            }

            if (crashLeft > 0f)
            {
                crashLeft -= dt;
                // 反跳期：体力持续流失，血压目标被压低（正的偏移 = 降压）。
                body.stamina = Mathf.Max(0f, body.stamina - 0.45f * dt);
                if (crashLeft <= 0f)
                {
                    crashLeft = 0f;
                }
            }
        }

        private void BeginCrash()
        {
            windowLeft = 0f;
            crashLeft = CrashSeconds;
            refractoryLeft = RefractorySeconds;

            // 肾上腺素被“用干”后的反跳。
            body.adrenaline = Mathf.Min(body.adrenaline, 15f);
            body.bloodPressureChangeFromMedicine += 35f;
            body.shock += 10f;
            body.sicknessAmount += 12f;
            body.stamina = Mathf.Max(0f, body.stamina - 20f);
            foreach (Limb limb in body.limbs)
            {
                limb.pain = Mathf.Min(100f, limb.pain + 8f);
            }

            if (body.heartRate > 170f)
            {
                body.fibrillationProgress += 8f;
            }
        }
    }
}
