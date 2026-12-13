using System;
using System.Collections.Generic;
using more_medicine.Core;
using more_medicine.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace more_medicine.Items.Lumara
{
    /// <summary>
    /// 挂在监护仪物品上：穿戴时持续读取 Body 的心率/血氧/呼吸，
    /// 用心跳音、分级报警音和床旁监护仪式面板提示；脱下或没电立即停止。
    /// </summary>
    public sealed class EcgMonitorBehaviour : MonoBehaviour
    {
        private enum AlarmLevel
        {
            None = 0,
            Low = 1,
            Medium = 2,
            High = 3,
            Critical = 4,
            Vf = 5,
            Asystole = 6,
        }

        private static readonly Color ColorGood = new Color(0.35f, 1f, 0.55f, 1f);
        private static readonly Color ColorWarn = new Color(1f, 0.78f, 0.25f, 1f);
        private static readonly Color ColorBad = new Color(1f, 0.3f, 0.25f, 1f);
        private static readonly Color ColorMuted = new Color(0.6f, 0.75f, 0.68f, 1f);
        private static readonly Color ColorCriticalBg = new Color(0.55f, 0.07f, 0.07f, 0.95f);
        private static readonly Color ColorWarningBg = new Color(0.48f, 0.32f, 0.04f, 0.95f);
        private static readonly Color ColorIdleBg = new Color(0.05f, 0.09f, 0.08f, 0.8f);

        // 参考床旁监护仪：黑底、蓝色功能条、绿/青/黄三条波形与对应的大数字。
        private static readonly Color ColorPanelBg = new Color(0.002f, 0.01f, 0.007f, 0.97f);
        private static readonly Color ColorTab = new Color(0.08f, 0.32f, 0.58f, 1f);
        private static readonly Color ColorTabActive = new Color(0.22f, 0.5f, 0.76f, 1f);
        private static readonly Color ColorTabLine = new Color(0.02f, 0.12f, 0.25f, 1f);
        private static readonly Color ColorBar = new Color(0.13f, 0.38f, 0.66f, 1f);
        private static readonly Color ColorDivider = new Color(0.16f, 0.45f, 0.75f, 1f);
        private static readonly Color ColorSeparator = new Color(0.11f, 0.3f, 0.48f, 1f);
        private static readonly Color ColorEventBox = new Color(0.008f, 0.02f, 0.015f, 1f);
        private static readonly Color ColorEcg = new Color(0.22f, 1f, 0.42f, 1f);
        private static readonly Color ColorPleth = new Color(0.25f, 0.9f, 0.96f, 1f);
        private static readonly Color ColorResp = new Color(0.86f, 0.89f, 0.33f, 1f);
        private static readonly Color ColorBattery = new Color(1f, 0.72f, 0.22f, 1f);
        private static readonly Color ColorFaint = new Color(0.42f, 0.6f, 0.56f, 1f);

        private Item item;
        private BatteryItem battery;

        // 一条监护音轨 + 两条报警总线：
        // 通知总线（低/中/高只留最高等级）和紧急总线（室颤/停搏）可以同时响。
        private AudioSource monitorSource;
        private AudioSource notificationSource;
        private AudioSource emergencySource;

        private AudioClip heartbeatClip;
        private AudioClip spo2PulseClip;
        private AudioClip powerOnClip;
        private AudioClip powerOffClip;
        private AudioClip alarmLowClip;
        private AudioClip alarmMediumClip;
        private AudioClip alarmHighClip;
        private AudioClip alarmAsystoleClip;
        private AudioClip alarmBatteryLowClip;

        private AlarmLevel notificationLevel;
        private bool emergencyActive;
        private bool notificationWaitingForRepeat;
        private float notificationRepeatAt;

        private bool worn;
        private bool hasHeartProg;
        private float lastHeartProg;
        private float wornCheckTimer;
        private float hudUpdateTimer;
        private AlarmLevel alarmLevel;
        private float announceCooldown;
        private bool lowBatteryAnnounced;
        private bool noBatteryAnnounced;
        private bool deadAnnounced;

        private GameObject hudRoot;
        private TextMeshProUGUI patientText;
        private TextMeshProUGUI patientSubText;
        private TextMeshProUGUI clockText;
        private TextMeshProUGUI hrText;
        private TextMeshProUGUI spo2Text;
        private TextMeshProUGUI prText;
        private TextMeshProUGUI rrText;
        private TextMeshProUGUI batteryText;
        private TextMeshProUGUI batterySubText;
        private TextMeshProUGUI statusText;
        private MonitorWaveGraphic waveGraphic;
        private MonitorWaveGraphic plethGraphic;
        private MonitorWaveGraphic respGraphic;

        private readonly GameObject[] eventRows = new GameObject[3];
        private readonly Image[] eventBackgrounds = new Image[3];
        private readonly TextMeshProUGUI[] eventTexts = new TextMeshProUGUI[3];
        private readonly List<MonitorEvent> activeEvents = new List<MonitorEvent>(6);

        private readonly struct MonitorEvent
        {
            public readonly string Text;
            public readonly Color Color;

            public MonitorEvent(string text, Color color)
            {
                Text = text;
                Color = color;
            }
        }

        private void Start()
        {
            item = GetComponent<Item>();
            if (item == null)
            {
                enabled = false;
                return;
            }

            battery = item.battery != null ? item.battery : GetComponent<BatteryItem>();

            monitorSource = GetOrCreateSource("EcgMonitorTone", false);
            monitorSource.volume = 1f;
            notificationSource = GetOrCreateSource("EcgAlarmNotification", true);
            emergencySource = GetOrCreateSource("EcgAlarmEmergency", true);

            heartbeatClip = AudioLoader.Load("heartbeat");
            spo2PulseClip = AudioLoader.Load("spo2_pulse");
            powerOnClip = AudioLoader.Load("power_on");
            powerOffClip = AudioLoader.Load("power_off");
            alarmLowClip = AudioLoader.Load("alarm_low");
            alarmMediumClip = AudioLoader.Load("alarm_medium");
            alarmHighClip = AudioLoader.Load("alarm_high");
            alarmAsystoleClip = AudioLoader.Load("alarm_asystole");
            alarmBatteryLowClip = AudioLoader.Load("alarm_battery_low");

            wornCheckTimer = 0f;
        }

        private void Update()
        {
            if (item == null)
            {
                return;
            }

            if (PauseHandler.paused || (WorldGeneration.world != null && WorldGeneration.world.cutsceneActive))
            {
                StopAllAudio();
                HideHud();
                return;
            }

            wornCheckTimer -= Time.unscaledDeltaTime;
            if (wornCheckTimer <= 0f)
            {
                wornCheckTimer = EcgMonitorRules.WornCheckInterval;
                UpdateWornState();
            }

            if (!worn)
            {
                StopAlarmVoices();
                HideHud();
                return;
            }

            if (!HasPower())
            {
                StopAlarmVoices();
                HideHud();
                UpdateNoPowerState();
                return;
            }

            deadAnnounced = false;
            BatteryItem batteryItem = battery;
            if (batteryItem != null)
            {
                batteryItem.DrainCharge(Time.deltaTime * EcgMonitorRules.BatteryDrainPerSecond);
                if (item.condition <= EcgMonitorRules.LowBatteryFraction && !lowBatteryAnnounced)
                {
                    lowBatteryAnnounced = true;
                    // 具体报警音和文字交给 UpdateAlarm 的 Low 级，避免同一秒响两次。
                }
            }

            Body body = CurrentBody();
            if (body == null || !body.alive)
            {
                StopAllAudio();
                HideHud();
                return;
            }

            UpdateHeartbeat(body);
            UpdateAlarm(body);
            UpdateHud(body);
        }

        private void UpdateWornState()
        {
            bool nowWorn = IsWorn();
            if (nowWorn == worn)
            {
                return;
            }

            worn = nowWorn;
            if (worn)
            {
                lowBatteryAnnounced = false;
                noBatteryAnnounced = false;
                deadAnnounced = false;
                hasHeartProg = false;
                alarmLevel = AlarmLevel.None;
                announceCooldown = 0f;
                notificationLevel = AlarmLevel.None;
                emergencyActive = false;
                StopAlarmVoices();

                if (!HasBattery())
                {
                    if (!noBatteryAnnounced)
                    {
                        noBatteryAnnounced = true;
                        AnnounceKey("ecg_monitor_no_battery", false);
                    }

                    return;
                }

                if (!HasPower())
                {
                    AnnounceKey("ecg_monitor_low_battery", false);
                    return;
                }

                PlayOneShot(powerOnClip, 0.9f);
                EnsureHud();
            }
            else
            {
                StopAlarmVoices();
                PlayOneShot(powerOffClip, 0.9f);
                HideHud();
            }
        }

        private void UpdateNoPowerState()
        {
            if (!HasBattery())
            {
                if (!noBatteryAnnounced)
                {
                    noBatteryAnnounced = true;
                    AnnounceKey("ecg_monitor_no_battery", false);
                }

                return;
            }

            if (!deadAnnounced)
            {
                deadAnnounced = true;
                AnnounceKey("ecg_monitor_low_battery", false);
                PlayOneShot(alarmBatteryLowClip, 0.7f);
            }
        }

        private void UpdateHeartbeat(Body body)
        {
            // 室颤/停搏时没有规则的心搏音，交给报警音。
            if (body.heartRate < 20f || body.fibrillationProgress >= 75f)
            {
                hasHeartProg = false;
                return;
            }

            if (!hasHeartProg)
            {
                lastHeartProg = body.heartProg;
                hasHeartProg = true;
                return;
            }

            if (body.heartProg < lastHeartProg)
            {
                PlayOneShot(heartbeatClip, 0.9f);
                // 血氧脉音作为第二音，音量压低，避免盖过主心跳音。
                PlayOneShot(spo2PulseClip, 0.35f);
            }

            lastHeartProg = body.heartProg;
        }

        private void UpdateAlarm(Body body)
        {
            AlarmLevel level = EvaluateAlarm(body);
            // 低电量可能在更高等级报警结束后才轮到它，也提示一次。
            if (level > alarmLevel || (level == AlarmLevel.Low && alarmLevel != AlarmLevel.Low))
            {
                AnnounceAlarm(level, body);
            }

            alarmLevel = level;
            UpdateAlarmVoices(body);
        }

        /// <summary>
        /// 通知总线（低/中/高）只保留最高等级，不允许低/中/高叠加；
        /// 紧急总线（室颤/停搏）独立，可以和通知总线同时响。
        /// 现实中室颤用的就是“紧急情况”那条音，所以 VF 也走紧急总线。
        /// </summary>
        private void UpdateAlarmVoices(Body body)
        {
            bool asystole = body.inCardiacArrest;
            bool vf = !asystole && body.fibrillationProgress >= 75f;
            emergencyActive = asystole || vf;

            bool arrhythmia = !emergencyActive
                && (body.fibrillationProgress >= 50f || body.fibrillationRising);
            bool hrSevere = !emergencyActive && (body.heartRate > 160f || body.heartRate < 40f);
            bool hrModerate = !emergencyActive && !hrSevere && (body.heartRate > 130f || body.heartRate < 50f);
            float respiratoryRate = body.respiratoryRate * 0.25f;
            bool respCritical = respiratoryRate < 6f || respiratoryRate > 30f;
            bool respWarning = !respCritical && (respiratoryRate < 8f || respiratoryRate > 26f);
            bool spo2Severe = body.bloodOxygen < 90f;
            bool spo2Moderate = !spo2Severe && body.bloodOxygen < 94f;
            bool batteryLow = battery != null && item.condition <= EcgMonitorRules.LowBatteryFraction;

            AlarmLevel notification = AlarmLevel.None;
            if (hrSevere || spo2Severe || respCritical || arrhythmia)
            {
                notification = AlarmLevel.High;
            }
            else if (hrModerate || spo2Moderate || respWarning)
            {
                notification = AlarmLevel.Medium;
            }
            else if (batteryLow)
            {
                notification = AlarmLevel.Low;
            }

            notificationLevel = notification;

            // 两条总线同时响时稍微压一点总音量，避免通知音盖住紧急音。
            float scale = emergencyActive && notification != AlarmLevel.None ? 0.9f : 1f;
            UpdateNotificationVoice(notification, scale);
            SetVoice(emergencySource, emergencyActive, alarmAsystoleClip, 0.50f, scale);
        }

        /// <summary>
        /// 通知音播放策略：低优先级继续循环；中/高优先级整段播放一次，
        /// 结束后静音 <see cref="EcgMonitorRules.AlarmRepeatGapSeconds"/> 秒再重复。
        /// 等级变化时立即切换，不等当前间隔走完。
        /// </summary>
        private void UpdateNotificationVoice(AlarmLevel level, float scale)
        {
            if (notificationSource == null)
            {
                return;
            }

            AudioClip clip = NotificationClip(level);
            if (level == AlarmLevel.None || clip == null)
            {
                if (notificationSource.isPlaying)
                {
                    notificationSource.Stop();
                }

                // 清掉 clip，下一次同级报警重新出现时立刻从第一遍开始播放，
                // 不会误进入“等待重复间隔”的状态。
                notificationSource.clip = null;
                notificationWaitingForRepeat = false;
                notificationRepeatAt = 0f;
                return;
            }

            bool repeatWithGap = level == AlarmLevel.Medium || level == AlarmLevel.High;
            float volume = Mathf.Clamp01(0.55f * scale);

            if (notificationSource.clip != clip)
            {
                notificationSource.Stop();
                notificationSource.clip = clip;
                notificationSource.loop = !repeatWithGap;
                notificationSource.volume = volume;
                notificationSource.Play();
                notificationWaitingForRepeat = false;
                notificationRepeatAt = 0f;
                return;
            }

            notificationSource.volume = volume;

            if (!repeatWithGap)
            {
                notificationSource.loop = true;
                notificationWaitingForRepeat = false;
                notificationRepeatAt = 0f;
                if (!notificationSource.isPlaying)
                {
                    notificationSource.Play();
                }

                return;
            }

            // 中/高优先级：loop 关闭，播完后进入 2 秒静音间隔。
            notificationSource.loop = false;
            if (notificationSource.isPlaying)
            {
                notificationWaitingForRepeat = false;
                return;
            }

            if (!notificationWaitingForRepeat)
            {
                notificationWaitingForRepeat = true;
                notificationRepeatAt = Time.unscaledTime + EcgMonitorRules.AlarmRepeatGapSeconds;
                return;
            }

            if (Time.unscaledTime >= notificationRepeatAt)
            {
                notificationSource.Play();
                notificationWaitingForRepeat = false;
                notificationRepeatAt = 0f;
            }
        }

        private AudioClip NotificationClip(AlarmLevel level)
        {
            switch (level)
            {
                case AlarmLevel.High:
                    return alarmHighClip;
                case AlarmLevel.Medium:
                    return alarmMediumClip;
                case AlarmLevel.Low:
                    return alarmLowClip;
                default:
                    return null;
            }
        }

        private AlarmLevel EvaluateAlarm(Body body)
        {
            if (body.inCardiacArrest)
            {
                return AlarmLevel.Asystole;
            }

            if (body.fibrillationProgress >= 75f)
            {
                return AlarmLevel.Vf;
            }

            float respiratoryRate = body.respiratoryRate * 0.25f;

            if (body.fibrillationProgress >= 50f || body.fibrillationRising)
            {
                return AlarmLevel.High;
            }

            if (body.bloodOxygen < EcgMonitorRules.SpO2Critical
                || body.heartRate > EcgMonitorRules.HeartRateVeryHigh
                || body.heartRate < EcgMonitorRules.HeartRateVeryLow)
            {
                return AlarmLevel.High;
            }

            if (body.bloodOxygen < EcgMonitorRules.SpO2VeryLow
                || respiratoryRate < EcgMonitorRules.RespiratoryVeryLow
                || respiratoryRate > EcgMonitorRules.RespiratoryVeryHigh)
            {
                return AlarmLevel.High;
            }

            if (body.heartRate > EcgMonitorRules.HeartRateHigh
                || body.heartRate < EcgMonitorRules.HeartRateLow
                || body.bloodOxygen < EcgMonitorRules.SpO2Low
                || respiratoryRate < EcgMonitorRules.RespiratoryLow
                || respiratoryRate > EcgMonitorRules.RespiratoryHigh)
            {
                return AlarmLevel.Medium;
            }

            if (battery != null && item.condition <= EcgMonitorRules.LowBatteryFraction)
            {
                return AlarmLevel.Low;
            }

            return AlarmLevel.None;
        }

        private void AnnounceAlarm(AlarmLevel level, Body body)
        {
            if (level == AlarmLevel.Asystole)
            {
                AnnounceKey("ecg_monitor_asystole", true);
                return;
            }

            if (level == AlarmLevel.Vf)
            {
                AnnounceKey("ecg_monitor_vf", true);
                return;
            }

            if (level == AlarmLevel.Low)
            {
                if (Time.unscaledTime >= announceCooldown)
                {
                    announceCooldown = Time.unscaledTime + 15f;
                    AnnounceKey("ecg_monitor_low_battery", false);
                }

                return;
            }

            if (Time.unscaledTime < announceCooldown)
            {
                return;
            }

            announceCooldown = Time.unscaledTime + 15f;
            string key = level >= AlarmLevel.High ? "ecg_monitor_critical" : "ecg_monitor_warning";
            string text = Locale.GetOther(key)
                .Replace("<1>", Mathf.RoundToInt(body.heartRate).ToString())
                .Replace("<2>", Mathf.RoundToInt(body.bloodOxygen).ToString())
                .Replace("<3>", Mathf.RoundToInt(body.respiratoryRate * 0.25f).ToString());
            Announce(text, level >= AlarmLevel.High);
        }

        private void UpdateHud(Body body)
        {
            if (hudRoot == null)
            {
                EnsureHud();
            }

            if (hudRoot == null)
            {
                return;
            }

            bool visible = worn
                           && HasPower()
                           && body.alive
                           && body.conscious
                           && !PauseHandler.paused
                           && !IsMenuOpen();
            if (hudRoot.activeSelf != visible)
            {
                hudRoot.SetActive(visible);
            }

            if (!visible)
            {
                return;
            }

            hudUpdateTimer -= Time.deltaTime;
            if (hudUpdateTimer > 0f)
            {
                return;
            }

            hudUpdateTimer = EcgMonitorRules.HudUpdateInterval;

            int heartRate = Mathf.RoundToInt(body.heartRate);
            int spo2 = Mathf.RoundToInt(body.bloodOxygen);
            int respiratoryRate = Mathf.RoundToInt(body.respiratoryRate * 0.25f);
            int batteryPercent = Mathf.Clamp(Mathf.RoundToInt(item.condition * 100f), 0, 100);

            if (clockText != null)
            {
                clockText.text = DateTime.Now.ToString("HH:mm");
            }

            if (patientText != null)
            {
                int specimen = WoundView.specimenId;
                patientText.text = CharacterName(body.charType) + "  #" + (specimen > 0 ? specimen.ToString() : "--");
            }

            if (patientSubText != null)
            {
                string firmware = string.IsNullOrEmpty(WoundView.firmwareVer) ? "UNI-HEALTH" : WoundView.firmwareVer;
                float weight = Units.ConvertWeight(body.weightOffset * 0.34f + 50f + body.weightVisualOffset);
                patientSubText.text = firmware + "   WT " + weight.ToString("0.#") + Units.WeightUnit();
            }

            if (hrText != null)
            {
                hrText.text = heartRate.ToString();
                hrText.color = heartRate > EcgMonitorRules.HeartRateVeryHigh || heartRate < EcgMonitorRules.HeartRateVeryLow
                    ? ColorBad
                    : heartRate > EcgMonitorRules.HeartRateHigh || heartRate < EcgMonitorRules.HeartRateLow
                        ? ColorWarn
                        : ColorEcg;
            }

            if (spo2Text != null)
            {
                spo2Text.text = spo2.ToString();
                spo2Text.color = spo2 < EcgMonitorRules.SpO2VeryLow
                    ? ColorBad
                    : spo2 < EcgMonitorRules.SpO2Low ? ColorWarn : ColorPleth;
            }

            if (prText != null)
            {
                bool pulseValid = !body.inCardiacArrest
                                  && body.fibrillationProgress < 75f
                                  && body.heartRate >= 20f;
                prText.text = pulseValid ? heartRate.ToString() : "---";
                prText.color = ColorPleth;
            }

            if (rrText != null)
            {
                rrText.text = respiratoryRate.ToString();
                rrText.color = respiratoryRate < EcgMonitorRules.RespiratoryVeryLow
                               || respiratoryRate > EcgMonitorRules.RespiratoryVeryHigh
                    ? ColorBad
                    : respiratoryRate < EcgMonitorRules.RespiratoryLow
                      || respiratoryRate > EcgMonitorRules.RespiratoryHigh
                        ? ColorWarn
                        : ColorResp;
            }

            if (batteryText != null)
            {
                batteryText.text = batteryPercent.ToString();
                batteryText.color = batteryPercent <= 20 ? ColorBad : batteryPercent <= 40 ? ColorWarn : ColorBattery;
            }

            if (batterySubText != null)
            {
                int minutes = Mathf.Max(0, Mathf.CeilToInt(item.condition * EcgMonitorRules.BatteryLifeSeconds / 60f));
                batterySubText.text = "~" + minutes + " MIN";
                batterySubText.color = batteryPercent <= 20 ? ColorBad : ColorFaint;
            }

            if (statusText != null)
            {
                statusText.text = GetAlarmStatusLabel(body, batteryPercent);
                statusText.color = alarmLevel >= AlarmLevel.High ? ColorBad : alarmLevel >= AlarmLevel.Low ? ColorWarn : ColorGood;
            }

            UpdateEventRows(body);
        }

        private void UpdateEventRows(Body body)
        {
            List<MonitorEvent> events = GetActiveEvents(body);

            if (events.Count == 0)
            {
                SetEventRow(0, "无活动报警 / NO ACTIVE ALARMS", ColorIdleBg, true);
                for (int i = 1; i < eventRows.Length; i++)
                {
                    SetEventRow(i, string.Empty, ColorIdleBg, false);
                }

                return;
            }

            for (int i = 0; i < eventRows.Length; i++)
            {
                bool active = i < events.Count;
                SetEventRow(
                    i,
                    active ? events[i].Text : string.Empty,
                    active ? events[i].Color : ColorIdleBg,
                    active);
            }
        }

        private void SetEventRow(int index, string text, Color color, bool active)
        {
            if (index < 0 || index >= eventRows.Length || eventRows[index] == null)
            {
                return;
            }

            eventRows[index].SetActive(active);
            if (!active)
            {
                return;
            }

            if (eventBackgrounds[index] != null)
            {
                eventBackgrounds[index].color = color;
            }

            if (eventTexts[index] != null)
            {
                eventTexts[index].text = text;
            }
        }

        private List<MonitorEvent> GetActiveEvents(Body body)
        {
            activeEvents.Clear();

            bool asystole = body.inCardiacArrest;
            bool vf = !asystole && body.fibrillationProgress >= 75f;
            bool arrhythmia = !asystole && !vf
                && (body.fibrillationProgress >= 50f || body.fibrillationRising);
            bool hrSevere = !asystole && (body.heartRate > 160f || body.heartRate < 40f);
            bool hrModerate = !asystole && !hrSevere && (body.heartRate > 130f || body.heartRate < 50f);
            float respiratoryRate = body.respiratoryRate * 0.25f;
            bool respCritical = respiratoryRate < 6f || respiratoryRate > 30f;
            bool respWarning = !respCritical && (respiratoryRate < 8f || respiratoryRate > 26f);
            bool spo2Severe = body.bloodOxygen < 90f;
            bool spo2Moderate = !spo2Severe && body.bloodOxygen < 94f;
            bool batteryLow = battery != null && item.condition <= EcgMonitorRules.LowBatteryFraction;

            if (asystole)
            {
                AddEvent("心脏停搏 / ASYSTOLE", ColorCriticalBg);
            }
            else if (vf)
            {
                AddEvent("室颤 / VF", ColorCriticalBg);
            }

            if (respCritical)
            {
                AddEvent("窒息 / APNEA", ColorCriticalBg);
            }
            else if (respWarning)
            {
                AddEvent("呼吸抑制 / HYPOVENTILATION", ColorWarningBg);
            }

            if (spo2Severe)
            {
                AddEvent("严重低氧 / HYPOXEMIA", ColorCriticalBg);
            }
            else if (spo2Moderate)
            {
                AddEvent("低氧 / LOW SpO2", ColorWarningBg);
            }

            if (hrSevere)
            {
                AddEvent(
                    body.heartRate > 160f ? "心动过速 / TACHYCARDIA" : "心动过缓 / BRADYCARDIA",
                    ColorCriticalBg);
            }
            else if (hrModerate)
            {
                AddEvent(
                    body.heartRate > 130f ? "心动过速 / TACHYCARDIA" : "心动过缓 / BRADYCARDIA",
                    ColorWarningBg);
            }

            if (arrhythmia)
            {
                AddEvent("心律失常 / ARRHYTHMIA", ColorWarningBg);
            }

            if (batteryLow)
            {
                AddEvent("低电量 / LOW BATTERY", ColorWarningBg);
            }

            return activeEvents;
        }

        private void AddEvent(string text, Color color)
        {
            if (activeEvents.Count < 3)
            {
                activeEvents.Add(new MonitorEvent(text, color));
            }
        }

        private static string CharacterName(int charType)
        {
            switch (charType)
            {
                case 0:
                    return "EXPERIMENT";
                case 1:
                    return "MILKY";
                case 2:
                    return "DUNE";
                default:
                    return "PATIENT";
            }
        }

        private string GetAlarmStatusLabel(Body body, int batteryPercent)
        {
            if (emergencyActive)
            {
                string emergency = body.inCardiacArrest ? "ASYSTOLE" : "VF";
                return notificationLevel != AlarmLevel.None
                    ? emergency + " + " + NotificationName(notificationLevel)
                    : emergency;
            }

            if (notificationLevel != AlarmLevel.None)
            {
                if (notificationLevel == AlarmLevel.Low && batteryPercent <= 20)
                {
                    return "LOW BATTERY";
                }

                return NotificationName(notificationLevel);
            }

            return GetStatusLabel(body, batteryPercent);
        }

        private static string NotificationName(AlarmLevel level)
        {
            switch (level)
            {
                case AlarmLevel.High:
                    return "HIGH";
                case AlarmLevel.Medium:
                    return "MEDIUM";
                case AlarmLevel.Low:
                    return "LOW";
                default:
                    return "";
            }
        }

        private string GetStatusLabel(Body body, int batteryPercent)
        {
            if (battery == null || !battery.hasBattery)
            {
                return "NO BATTERY";
            }

            if (batteryPercent <= 0)
            {
                return "NO POWER";
            }

            if (body.inCardiacArrest)
            {
                return "ASYSTOLE";
            }

            if (body.fibrillationProgress >= 75f)
            {
                return "VF";
            }

            if (body.fibrillationProgress >= 50f)
            {
                return "ARRHYTHMIA";
            }

            if (batteryPercent <= 20)
            {
                return "LOW BATTERY";
            }

            return "MONITORING";
        }

        private static bool IsMenuOpen()
        {
            PlayerCamera camera = PlayerCamera.main;
            if (camera == null)
            {
                return true;
            }

            if (camera.woundView != null && camera.woundView.activeSelf)
            {
                return true;
            }

            if (camera.craftingPanel != null && camera.craftingPanel.activeSelf)
            {
                return true;
            }

            if (camera.tradeMenu != null && camera.tradeMenu.activeSelf)
            {
                return true;
            }

            return WorldGeneration.world != null && WorldGeneration.world.cutsceneActive;
        }

        private void EnsureHud()
        {
            if (hudRoot != null)
            {
                return;
            }

            PlayerCamera camera = PlayerCamera.main;
            if (camera == null || camera.mainCanvas == null)
            {
                return;
            }

            TMP_FontAsset font = camera.statusText != null ? camera.statusText.font : TMP_Settings.defaultFontAsset;

            const float width = 620f;
            const float height = 452f;
            const float margin = 8f;
            const float waveWidth = 404f;
            const float columnX = 418f;
            const float columnWidth = 194f;
            const float ecgTop = 70f;
            const float ecgHeight = 104f;
            const float plethTop = 178f;
            const float plethHeight = 76f;
            const float respTop = 258f;
            const float respHeight = 72f;
            const float lowerTop = 334f;
            const float lowerHeight = 74f;
            const float statusTop = 412f;

            GameObject root = new GameObject("EcgMonitorHud", typeof(RectTransform));
            root.transform.SetParent(camera.mainCanvas.transform, false);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0f, 1f);
            rootRect.anchorMax = new Vector2(0f, 1f);
            rootRect.pivot = new Vector2(0f, 1f);
            rootRect.sizeDelta = new Vector2(width, height);

            Image background = root.AddComponent<Image>();
            background.color = ColorPanelBg;
            background.raycastTarget = false;

            Outline border = root.AddComponent<Outline>();
            border.effectColor = new Color(ColorDivider.r, ColorDivider.g, ColorDivider.b, 0.65f);
            border.effectDistance = new Vector2(1f, -1f);

            // 所有内容放在 Content 里，窗口缩放时只缩放 Content，布局坐标保持不变。
            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(root.transform, false);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(0f, 1f);
            contentRect.pivot = new Vector2(0f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(width, height);

            MonitorHudWindow window = root.AddComponent<MonitorHudWindow>();
            window.Content = contentRect;
            window.BaseSize = new Vector2(width, height);
            window.Initialize();

            // 顶部蓝色功能条：只做视觉分区，不绑定按钮。
            CreateImage(content.transform, "TabBar", Vector2.zero, new Vector2(450f, 28f), ColorTab);
            string[] tabLabels = { "PATIENT", "MONITOR", "PRINT", "PARAMS", "EXIT" };
            float[] tabWidths = { 88f, 100f, 92f, 92f, 78f };
            float tabX = 0f;
            for (int i = 0; i < tabLabels.Length; i++)
            {
                CreateImage(
                    content.transform,
                    "Tab" + i,
                    new Vector2(tabX, 0f),
                    new Vector2(tabWidths[i], 28f),
                    i == 0 ? ColorTabActive : ColorTab);
                CreateLabel(
                    content.transform,
                    font,
                    "TabText" + i,
                    tabLabels[i],
                    new Vector2(tabX, 0f),
                    new Vector2(tabWidths[i], 28f),
                    8.5f,
                    Color.white,
                    FontStyles.Bold,
                    TextAlignmentOptions.Center);
                CreateImage(
                    content.transform,
                    "TabSep" + i,
                    new Vector2(tabX + tabWidths[i] - 1f, 0f),
                    new Vector2(1f, 28f),
                    ColorTabLine);
                tabX += tabWidths[i];
            }

            CreateImage(
                content.transform,
                "TabBarEnd",
                new Vector2(449f, 0f),
                new Vector2(1f, 28f),
                ColorDivider);

            clockText = CreateLabel(
                content.transform,
                font,
                "Clock",
                "12:34",
                new Vector2(510f, 3f),
                new Vector2(100f, 20f),
                11f,
                Color.white,
                FontStyles.Bold,
                TextAlignmentOptions.TopRight);

            // 患者信息带：保留原来的角色名、标本号、固件和体重。
            CreateImage(
                content.transform,
                "PatientBand",
                new Vector2(0f, -28f),
                new Vector2(width, 38f),
                new Color(0.006f, 0.02f, 0.015f, 1f));
            patientText = CreateLabel(
                content.transform,
                font,
                "Patient",
                "PATIENT",
                new Vector2(10f, -31f),
                new Vector2(380f, 18f),
                12f,
                Color.white,
                FontStyles.Bold);
            patientSubText = CreateLabel(
                content.transform,
                font,
                "PatientSub",
                "",
                new Vector2(10f, -48f),
                new Vector2(380f, 11f),
                7.5f,
                ColorFaint);
            CreateLabel(
                content.transform,
                font,
                "Brand",
                "LUMARA  MONITOR",
                new Vector2(360f, -33f),
                new Vector2(250f, 14f),
                9f,
                ColorEcg,
                FontStyles.Bold,
                TextAlignmentOptions.TopRight);
            CreateImage(
                content.transform,
                "PatientLine",
                new Vector2(0f, -66f),
                new Vector2(width, 1f),
                ColorSeparator);

            // 三条波形：ECG 复用游戏曲线，脉搏波和呼吸波由 UI 层自己采样。
            waveGraphic = CreateWavePanel(
                content.transform,
                font,
                "EcgWave",
                MonitorWaveKind.Ecg,
                margin,
                ecgTop,
                waveWidth,
                ecgHeight,
                ColorEcg,
                "ECG II",
                "1 mV");
            plethGraphic = CreateWavePanel(
                content.transform,
                font,
                "PlethWave",
                MonitorWaveKind.Pleth,
                margin,
                plethTop,
                waveWidth,
                plethHeight,
                ColorPleth,
                "PLETH",
                "SpO2");
            respGraphic = CreateWavePanel(
                content.transform,
                font,
                "RespWave",
                MonitorWaveKind.Respiratory,
                margin,
                respTop,
                waveWidth,
                respHeight,
                ColorResp,
                "RESP",
                "IMP");

            // 波形区和参数区之间的蓝色粗分隔条。
            CreateImage(
                content.transform,
                "ChartDivider",
                new Vector2(414f, -66f),
                new Vector2(4f, 342f),
                ColorDivider);

            // 右侧参数栏：蓝色侧条 + 三段参数 + 电池格。
            CreateImage(
                content.transform,
                "ParamBar",
                new Vector2(columnX, -66f),
                new Vector2(16f, 342f),
                ColorBar);
            CreateImage(
                content.transform,
                "ColSep1",
                new Vector2(columnX, -(ecgTop + ecgHeight)),
                new Vector2(columnWidth, 1f),
                ColorSeparator);
            CreateImage(
                content.transform,
                "ColSep2",
                new Vector2(columnX, -(plethTop + plethHeight)),
                new Vector2(columnWidth, 1f),
                ColorSeparator);
            CreateImage(
                content.transform,
                "ColSep3",
                new Vector2(columnX, -(respTop + respHeight)),
                new Vector2(columnWidth, 1f),
                ColorSeparator);
            CreateImage(
                content.transform,
                "ColSep4",
                new Vector2(columnX, -(lowerTop + lowerHeight)),
                new Vector2(columnWidth, 1f),
                ColorSeparator);

            CreateRotatedLabel(
                content.transform,
                font,
                "BarEcg",
                "ECG",
                new Vector2(columnX + 8f, ecgTop + ecgHeight * 0.5f),
                54f,
                10f,
                6.5f,
                Color.white);
            CreateRotatedLabel(
                content.transform,
                font,
                "BarSpo2",
                "SpO2",
                new Vector2(columnX + 8f, plethTop + plethHeight * 0.5f),
                48f,
                10f,
                6.5f,
                Color.white);
            CreateRotatedLabel(
                content.transform,
                font,
                "BarResp",
                "RESP",
                new Vector2(columnX + 8f, respTop + respHeight * 0.5f),
                46f,
                10f,
                6.5f,
                Color.white);
            CreateRotatedLabel(
                content.transform,
                font,
                "BarBat",
                "BAT",
                new Vector2(columnX + 8f, lowerTop + lowerHeight * 0.5f),
                36f,
                10f,
                6.5f,
                Color.white);

            // HR 大数字。
            CreateLabel(
                content.transform,
                font,
                "HrTag",
                "HR",
                new Vector2(440f, -74f),
                new Vector2(70f, 12f),
                9f,
                ColorEcg,
                FontStyles.Bold);
            CreateLabel(
                content.transform,
                font,
                "HrUnit",
                "bpm",
                new Vector2(548f, -74f),
                new Vector2(64f, 12f),
                7.5f,
                Dim(ColorEcg, 0.75f),
                FontStyles.Normal,
                TextAlignmentOptions.TopRight);
            CreateLabel(
                content.transform,
                font,
                "HrMax",
                "150",
                new Vector2(440f, -91f),
                new Vector2(30f, 9f),
                6.5f,
                Dim(ColorEcg, 0.55f));
            CreateLabel(
                content.transform,
                font,
                "HrMin",
                "50",
                new Vector2(440f, -103f),
                new Vector2(30f, 9f),
                6.5f,
                Dim(ColorEcg, 0.55f));
            hrText = CreateLabel(
                content.transform,
                font,
                "HrValue",
                "0",
                new Vector2(454f, -84f),
                new Vector2(130f, 56f),
                50f,
                ColorEcg,
                FontStyles.Bold,
                TextAlignmentOptions.Left);
            CreateLabel(
                content.transform,
                font,
                "HrSource",
                "SRC: ECG",
                new Vector2(480f, -160f),
                new Vector2(132f, 9f),
                6f,
                Dim(ColorEcg, 0.55f),
                FontStyles.Normal,
                TextAlignmentOptions.TopRight);

            // SpO2 大数字 + 脉率小数字。
            CreateLabel(
                content.transform,
                font,
                "Spo2Tag",
                "SpO2",
                new Vector2(440f, -182f),
                new Vector2(70f, 12f),
                9f,
                ColorPleth,
                FontStyles.Bold);
            CreateLabel(
                content.transform,
                font,
                "Spo2Unit",
                "%",
                new Vector2(548f, -182f),
                new Vector2(64f, 12f),
                8f,
                Dim(ColorPleth, 0.75f),
                FontStyles.Normal,
                TextAlignmentOptions.TopRight);
            spo2Text = CreateLabel(
                content.transform,
                font,
                "Spo2Value",
                "0",
                new Vector2(440f, -193f),
                new Vector2(84f, 40f),
                36f,
                ColorPleth,
                FontStyles.Bold,
                TextAlignmentOptions.Left);
            CreateLabel(
                content.transform,
                font,
                "Spo2Percent",
                "%",
                new Vector2(526f, -204f),
                new Vector2(18f, 20f),
                10f,
                ColorPleth,
                FontStyles.Bold,
                TextAlignmentOptions.Left);
            CreateLabel(
                content.transform,
                font,
                "PrTag",
                "PR",
                new Vector2(546f, -184f),
                new Vector2(58f, 10f),
                6.5f,
                Dim(ColorPleth, 0.75f),
                FontStyles.Bold);
            prText = CreateLabel(
                content.transform,
                font,
                "PrValue",
                "0",
                new Vector2(546f, -194f),
                new Vector2(58f, 22f),
                16f,
                ColorPleth,
                FontStyles.Bold,
                TextAlignmentOptions.Left);
            CreateLabel(
                content.transform,
                font,
                "PrUnit",
                "bpm",
                new Vector2(546f, -215f),
                new Vector2(58f, 9f),
                6f,
                Dim(ColorPleth, 0.6f));
            CreateLabel(
                content.transform,
                font,
                "Spo2Source",
                "SRC: PLETH",
                new Vector2(480f, -240f),
                new Vector2(132f, 9f),
                6f,
                Dim(ColorPleth, 0.55f),
                FontStyles.Normal,
                TextAlignmentOptions.TopRight);

            // 呼吸率大数字。
            CreateLabel(
                content.transform,
                font,
                "RrTag",
                "RR",
                new Vector2(440f, -262f),
                new Vector2(70f, 12f),
                9f,
                ColorResp,
                FontStyles.Bold);
            CreateLabel(
                content.transform,
                font,
                "RrUnit",
                "/min",
                new Vector2(548f, -262f),
                new Vector2(64f, 12f),
                7.5f,
                Dim(ColorResp, 0.75f),
                FontStyles.Normal,
                TextAlignmentOptions.TopRight);
            rrText = CreateLabel(
                content.transform,
                font,
                "RrValue",
                "0",
                new Vector2(442f, -270f),
                new Vector2(110f, 42f),
                34f,
                ColorResp,
                FontStyles.Bold,
                TextAlignmentOptions.Left);
            CreateLabel(
                content.transform,
                font,
                "RrSource",
                "SRC: IMP",
                new Vector2(480f, -316f),
                new Vector2(132f, 9f),
                6f,
                Dim(ColorResp, 0.55f),
                FontStyles.Normal,
                TextAlignmentOptions.TopRight);

            // 电池格：借参考图左下 NIBP 格的位置显示电量与剩余分钟数。
            CreateLabel(
                content.transform,
                font,
                "BatTag",
                "BAT",
                new Vector2(440f, -338f),
                new Vector2(70f, 12f),
                9f,
                ColorBattery,
                FontStyles.Bold);
            CreateLabel(
                content.transform,
                font,
                "BatUnit",
                "%",
                new Vector2(548f, -338f),
                new Vector2(64f, 12f),
                8f,
                Dim(ColorBattery, 0.75f),
                FontStyles.Normal,
                TextAlignmentOptions.TopRight);
            batteryText = CreateLabel(
                content.transform,
                font,
                "Battery",
                "100",
                new Vector2(440f, -349f),
                new Vector2(100f, 36f),
                27f,
                ColorBattery,
                FontStyles.Bold,
                TextAlignmentOptions.Left);
            batterySubText = CreateLabel(
                content.transform,
                font,
                "BatterySub",
                "~15 MIN",
                new Vector2(440f, -388f),
                new Vector2(66f, 12f),
                6.5f,
                ColorFaint);
            CreateLabel(
                content.transform,
                font,
                "BatChemistry",
                "MEDIUM",
                new Vector2(510f, -388f),
                new Vector2(102f, 10f),
                6f,
                Dim(ColorBattery, 0.55f),
                FontStyles.Normal,
                TextAlignmentOptions.TopRight);

            // 左下事件格：保留原来的三行报警事件，只是换了位置和外观。
            CreateImage(
                content.transform,
                "EventPanel",
                new Vector2(margin, -lowerTop),
                new Vector2(waveWidth, lowerHeight),
                ColorEventBox);
            CreateImage(
                content.transform,
                "EventBar",
                new Vector2(margin, -lowerTop),
                new Vector2(16f, lowerHeight),
                ColorBar);
            CreateImage(
                content.transform,
                "EventTopLine",
                new Vector2(margin, -lowerTop),
                new Vector2(waveWidth, 1f),
                ColorSeparator);
            CreateImage(
                content.transform,
                "EventRightLine",
                new Vector2(margin + waveWidth - 1f, -lowerTop),
                new Vector2(1f, lowerHeight),
                ColorSeparator);
            CreateImage(
                content.transform,
                "EventBottomLine",
                new Vector2(margin, -(lowerTop + lowerHeight - 1f)),
                new Vector2(waveWidth, 1f),
                ColorSeparator);
            CreateLabel(
                content.transform,
                font,
                "EventHeader",
                "EVENTS",
                new Vector2(margin + 22f, -(lowerTop + 4f)),
                new Vector2(100f, 10f),
                7f,
                ColorFaint,
                FontStyles.Bold);
            CreateRotatedLabel(
                content.transform,
                font,
                "BarEvent",
                "EVT",
                new Vector2(margin + 8f, lowerTop + lowerHeight * 0.5f),
                34f,
                10f,
                6f,
                Color.white);

            for (int i = 0; i < eventRows.Length; i++)
            {
                GameObject row = new GameObject("EventRow" + i, typeof(RectTransform));
                row.transform.SetParent(content.transform, false);
                RectTransform rowRect = row.GetComponent<RectTransform>();
                rowRect.anchorMin = new Vector2(0f, 1f);
                rowRect.anchorMax = new Vector2(0f, 1f);
                rowRect.pivot = new Vector2(0f, 1f);
                rowRect.anchoredPosition = new Vector2(margin + 22f, -(lowerTop + 15f + i * 18f));
                rowRect.sizeDelta = new Vector2(waveWidth - 26f, 16f);

                Image rowBackground = row.AddComponent<Image>();
                rowBackground.color = ColorIdleBg;
                rowBackground.raycastTarget = false;
                eventTexts[i] = CreateLabel(
                    row.transform,
                    font,
                    "EventText" + i,
                    "",
                    new Vector2(5f, 0f),
                    new Vector2(waveWidth - 36f, 16f),
                    9.5f,
                    Color.white,
                    FontStyles.Bold,
                    TextAlignmentOptions.Left);

                eventRows[i] = row;
                eventBackgrounds[i] = rowBackground;
                row.SetActive(false);
            }

            // 底部状态条：报警等级 / 组合状态。
            CreateImage(
                content.transform,
                "StatusLine",
                new Vector2(0f, -statusTop),
                new Vector2(width, 1f),
                ColorDivider);
            statusText = CreateLabel(
                content.transform,
                font,
                "Status",
                "MONITORING",
                new Vector2(10f, -416f),
                new Vector2(430f, 22f),
                9f,
                ColorGood,
                FontStyles.Bold,
                TextAlignmentOptions.Left);
            CreateLabel(
                content.transform,
                font,
                "FooterBrand",
                "LUMARA  MONITOR",
                new Vector2(440f, -418f),
                new Vector2(172f, 14f),
                7f,
                ColorFaint,
                FontStyles.Normal,
                TextAlignmentOptions.TopRight);

            // 顶部透明拖动层：覆盖功能栏和患者信息带，不挡波形区的游戏点击。
            Image dragArea = CreateImage(
                content.transform,
                "DragArea",
                Vector2.zero,
                new Vector2(width, 66f),
                new Color(0f, 0f, 0f, 0f));
            dragArea.raycastTarget = true;
            SetUiLayer(dragArea.gameObject);
            MonitorHudDragHandle dragHandle = dragArea.gameObject.AddComponent<MonitorHudDragHandle>();
            dragHandle.Window = window;

            // 右下角缩放手柄：挂在 root 上，不随内容缩放，保持 18px 的点击区。
            GameObject gripObject = new GameObject("ResizeGrip", typeof(RectTransform));
            gripObject.transform.SetParent(root.transform, false);
            RectTransform gripRect = gripObject.GetComponent<RectTransform>();
            gripRect.anchorMin = new Vector2(1f, 0f);
            gripRect.anchorMax = new Vector2(1f, 0f);
            gripRect.pivot = new Vector2(1f, 0f);
            gripRect.anchoredPosition = new Vector2(-3f, 3f);
            gripRect.sizeDelta = new Vector2(18f, 18f);

            Image gripImage = gripObject.AddComponent<Image>();
            gripImage.color = new Color(ColorBar.r, ColorBar.g, ColorBar.b, 0.9f);
            gripImage.raycastTarget = true;
            SetUiLayer(gripObject);
            CreateLabel(
                gripObject.transform,
                font,
                "ResizeGripText",
                "///",
                Vector2.zero,
                new Vector2(18f, 18f),
                7f,
                Color.white,
                FontStyles.Bold,
                TextAlignmentOptions.Center);
            MonitorHudResizeHandle resizeHandle = gripObject.AddComponent<MonitorHudResizeHandle>();
            resizeHandle.Window = window;

            root.transform.SetAsLastSibling();
            root.SetActive(false);
            hudRoot = root;
        }

        private static MonitorWaveGraphic CreateWavePanel(
            Transform parent,
            TMP_FontAsset font,
            string name,
            MonitorWaveKind kind,
            float x,
            float top,
            float width,
            float height,
            Color traceColor,
            string title,
            string detail)
        {
            const float gutter = 42f;

            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x + gutter, -top);
            rect.sizeDelta = new Vector2(width - gutter, height);

            MonitorWaveGraphic graphic = go.AddComponent<MonitorWaveGraphic>();
            graphic.Kind = kind;
            graphic.TraceColor = traceColor;
            graphic.raycastTarget = false;

            CreateLabel(
                parent,
                font,
                name + "Title",
                title,
                new Vector2(x + 6f, -(top + 3f)),
                new Vector2(gutter - 8f, 12f),
                8.5f,
                traceColor,
                FontStyles.Bold);
            CreateLabel(
                parent,
                font,
                name + "Detail",
                detail,
                new Vector2(x + 6f, -(top + 16f)),
                new Vector2(gutter - 8f, 10f),
                6.5f,
                Dim(traceColor, 0.6f));
            CreateImage(
                parent,
                name + "Gutter",
                new Vector2(x + gutter - 2f, -top),
                new Vector2(1f, height),
                Dim(ColorSeparator, 0.55f));
            CreateImage(
                parent,
                name + "Line",
                new Vector2(x, -(top + height)),
                new Vector2(width, 1f),
                ColorSeparator);

            return graphic;
        }

        private static Image CreateImage(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            Image image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// 把可点击的拖动/缩放控件放到 UI 层，
        /// 这样游戏自己的 UIUtil.IsPointerOverUIElement 会挡住世界点击。
        /// </summary>
        private static void SetUiLayer(GameObject go)
        {
            int layer = LayerMask.NameToLayer("UI");
            if (layer >= 0)
            {
                go.layer = layer;
            }
        }

        private static TextMeshProUGUI CreateLabel(
            Transform parent,
            TMP_FontAsset font,
            string name,
            string text,
            Vector2 position,
            Vector2 size,
            float fontSize,
            Color color,
            FontStyles style = FontStyles.Normal,
            TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                label.font = font;
            }

            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.color = color;
            label.alignment = alignment;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            return label;
        }

        private static TextMeshProUGUI CreateRotatedLabel(
            Transform parent,
            TMP_FontAsset font,
            string name,
            string text,
            Vector2 center,
            float length,
            float thickness,
            float fontSize,
            Color color)
        {
            TextMeshProUGUI label = CreateLabel(
                parent,
                font,
                name,
                text,
                Vector2.zero,
                new Vector2(length, thickness),
                fontSize,
                color,
                FontStyles.Bold,
                TextAlignmentOptions.Center);
            RectTransform rect = label.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(center.x, -center.y);
            rect.localEulerAngles = new Vector3(0f, 0f, -90f);
            return label;
        }

        private static Color Dim(Color color, float alpha)
        {
            color.a *= alpha;
            return color;
        }

        private void HideHud()
        {
            if (hudRoot != null && hudRoot.activeSelf)
            {
                hudRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            StopAllAudio();

            if (hudRoot != null)
            {
                Destroy(hudRoot);
                hudRoot = null;
            }
        }

        private bool IsWorn()
        {
            Body body = CurrentBody();
            return body != null && item != null && body.HasWearable(item);
        }

        private bool HasBattery()
        {
            return battery != null && battery.hasBattery;
        }

        private bool HasPower()
        {
            return HasBattery() && battery.hasCharge;
        }

        private static Body CurrentBody()
        {
            PlayerCamera camera = PlayerCamera.main;
            return camera != null ? camera.body : null;
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (clip == null || monitorSource == null)
            {
                return;
            }

            monitorSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private void StopAlarmVoices()
        {
            AudioSource[] sources =
            {
                notificationSource,
                emergencySource,
            };

            foreach (AudioSource audioSource in sources)
            {
                if (audioSource != null)
                {
                    audioSource.Stop();
                }
            }

            // 下次报警重新出现时立即播放，而不是先等一遍 2 秒间隔。
            if (notificationSource != null)
            {
                notificationSource.clip = null;
            }

            notificationWaitingForRepeat = false;
            notificationRepeatAt = 0f;
        }

        private void StopAllAudio()
        {
            StopAlarmVoices();
            if (monitorSource != null)
            {
                monitorSource.Stop();
            }
        }

        private static void SetVoice(AudioSource voice, bool active, AudioClip clip, float volume, float scale)
        {
            if (voice == null)
            {
                return;
            }

            if (!active || clip == null)
            {
                if (voice.isPlaying)
                {
                    voice.Stop();
                }

                return;
            }

            if (voice.clip != clip)
            {
                voice.Stop();
                voice.clip = clip;
            }

            voice.loop = true;
            voice.volume = Mathf.Clamp01(volume * scale);
            if (!voice.isPlaying)
            {
                voice.Play();
            }
        }

        private AudioSource GetOrCreateSource(string childName, bool loop)
        {
            Transform child = transform.Find(childName);
            if (child == null)
            {
                GameObject childObject = new GameObject(childName);
                child = childObject.transform;
                child.SetParent(transform, false);
            }

            AudioSource audioSource = child.GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = child.gameObject.AddComponent<AudioSource>();
            }

            audioSource.playOnAwake = false;
            audioSource.loop = loop;
            audioSource.spatialBlend = 0f;
            audioSource.dopplerLevel = 0f;
            audioSource.volume = 0f;
            if (WorldGeneration.world != null)
            {
                audioSource.outputAudioMixerGroup = WorldGeneration.world.soundMixerGroup;
            }

            return audioSource;
        }

        private static void AnnounceKey(string key, bool important)
        {
            Announce(Locale.GetOther(key), important);
        }

        private static void Announce(string text, bool important)
        {
            PlayerCamera camera = PlayerCamera.main;
            if (camera != null)
            {
                camera.DoAlert(text, important);
            }
        }
    }
}
