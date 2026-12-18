using UnityEngine;

namespace RailwayRenaissance.World
{
    public enum WeatherPreset
    {
        Clear = 0,
        PartlyCloudy = 1,
        Overcast = 2,
        LightRain = 3,
        HeavyRain = 4,
        LightSnow = 5,
        HeavySnow = 6
    }

    /// <summary>
    /// 雾峰线 3D 走廊全系统共享的实时气象快照（只读对外，由 CorridorWeatherController 统一驱动）。
    /// 隐性淋湿/寒意仅由角色与音效系统内部消费，严禁在 UI 外显。
    /// </summary>
    public static class CorridorWeatherState
    {
        public static WeatherPreset Preset { get; internal set; } = WeatherPreset.Clear;
        public static bool AutoCycleEnabled { get; internal set; } = true;
        public static bool LockedForReview { get; internal set; }

        public static float RainIntensity { get; internal set; }
        public static float SnowIntensity { get; internal set; }
        public static float CloudCover { get; internal set; } = 0.35f;
        public static float CloudDensity { get; internal set; } = 1.0f;
        public static float CloudThickness { get; internal set; } = 0.15f;
        public static float CloudLightAbsorption { get; internal set; } = 0.15f;
        public static float CloudShadowStrength { get; internal set; } = 0.30f;
        public static float SunVisibility { get; internal set; } = 1.0f;
        public static float StormCloud { get; internal set; }
        public static float SunBreak { get; internal set; } = 1.0f;
        public static float WindStrength { get; internal set; } = 0.25f;
        public static Vector2 WindDirection { get; internal set; } = new Vector2(0.80f, 0.60f);
        public static float AmbientTempC { get; internal set; } = 16.5f;
        public static float LightningFlash { get; internal set; }
        public static float FogBoost { get; internal set; }

        public static float GlobalWetness { get; internal set; }
        public static float SnowAccumulation { get; internal set; }
        public static float SnowMeltRate { get; internal set; }

        /// <summary>
        /// 轮轨粘着系数乘数（1.0 = 干轨）。遵循铁路工程「湿轨陷阱」：
        /// 细雨初湿混合粉尘形成低附着泥膜（最低 ~0.42）；暴雨冲刷后回升至 ~0.62；积雪/严寒 ~0.48..0.58。
        /// </summary>
        public static float RailGripMultiplier { get; internal set; } = 1.0f;

        // 内部隐数值：严禁在 UI 进度条或数字面板外显
        public static float CharacterWetness { get; internal set; }
        public static float CharacterChill { get; internal set; }
        public static bool CharacterSheltered { get; internal set; }
        public static bool CharacterUnderCover { get; internal set; }   // 在车里或头顶有屋顶（不含雨伞）：雪地脚印等依赖地面的效果用它，不受撑伞影响
        public static bool UmbrellaOpen { get; internal set; }

        public static bool IsRaining => RainIntensity > 0.04f;
        public static bool IsSnowing => SnowIntensity > 0.04f;
        public static bool IsPrecipitating => IsRaining || IsSnowing;

        public static string PresetDisplayName(WeatherPreset preset) => preset switch
        {
            WeatherPreset.Clear => "晴朗",
            WeatherPreset.PartlyCloudy => "多云",
            WeatherPreset.Overcast => "阴云",
            WeatherPreset.LightRain => "细雨",
            WeatherPreset.HeavyRain => "暴雨",
            WeatherPreset.LightSnow => "小雪",
            WeatherPreset.HeavySnow => "暴雪",
            _ => "晴朗"
        };

        public static string CurrentDisplayName => PresetDisplayName(Preset);

        public static void ResetToClear()
        {
            Preset = WeatherPreset.Clear;
            RainIntensity = 0f;
            SnowIntensity = 0f;
            CloudCover = 0.32f;
            CloudDensity = 0.90f;
            CloudThickness = 0.12f;
            CloudLightAbsorption = 0.12f;
            CloudShadowStrength = 0.28f;
            SunVisibility = 1.0f;
            StormCloud = 0f;
            SunBreak = 1.0f;
            WindStrength = 0.22f;
            WindDirection = new Vector2(0.80f, 0.60f);
            AmbientTempC = 17.5f;
            LightningFlash = 0f;
            FogBoost = 0f;
            GlobalWetness = 0f;
            SnowAccumulation = 0f;
            SnowMeltRate = 0f;
            RailGripMultiplier = 1.0f;
            CharacterWetness = 0f;
            CharacterChill = 0f;
            CharacterSheltered = false;
            CharacterUnderCover = false;
            UmbrellaOpen = false;
        }
    }
}
