namespace more_medicine.Items.Lumara
{
    /// <summary>心电监护仪的调参入口：电池、阈值、HUD 刷新频率都集中在这里。</summary>
    internal static class EcgMonitorRules
    {
        public const float MediumBatteryCapacity = 100f;

        /// <summary>中电池满电连续监护约 15 分钟。</summary>
        public const float BatteryLifeSeconds = 900f;

        /// <summary>BatteryItem.DrainCharge(1) 会移除 100 个电量单位，因此每秒扣 1/900。</summary>
        public const float BatteryDrainPerSecond = 1f / BatteryLifeSeconds;

        public const float LowBatteryFraction = 0.20f;
        public const float WornCheckInterval = 0.5f;
        public const float HudUpdateInterval = 0.1f;

        /// <summary>中/高优先级报警播放结束后的静音间隔，之后才会重复播放。</summary>
        public const float AlarmRepeatGapSeconds = 2f;

        public const float HeartRateLow = 50f;
        public const float HeartRateVeryLow = 40f;
        public const float HeartRateHigh = 130f;
        public const float HeartRateVeryHigh = 160f;
        public const float SpO2Low = 94f;
        public const float SpO2VeryLow = 90f;
        public const float SpO2Critical = 80f;
        public const float RespiratoryLow = 8f;
        public const float RespiratoryVeryLow = 6f;
        public const float RespiratoryHigh = 26f;
        public const float RespiratoryVeryHigh = 30f;
    }
}
