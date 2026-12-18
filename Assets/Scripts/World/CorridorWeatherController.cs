using System;
using UnityEngine;
using RailwayRenaissance.Cab;
using RailwayRenaissance.UI.Tablet.Apps;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 雾峰线动态天气控制器：默认开启自动连续气象演进，驱动大气、天空、风场、水物理、积雪、粒子与列车粘着。
    /// 不新建独立 RenderSettings 写入循环，由 CorridorAtmosphereController 统一消费。
    /// </summary>
    [ExecuteAlways]
    public sealed class CorridorWeatherController : MonoBehaviour
    {
        public static CorridorWeatherController Current { get; private set; }

        public static event Action<float> OnThunder;

        public enum R1LightingScenario
        {
            OvercastLightRain,
            MountainContinuousRain,
            Sunshower,
            PostRainClearing
        }

        struct WeatherTarget
        {
            public float rain;
            public float snow;
            public float cloud;
            public float cloudDensity;
            public float cloudThickness;
            public float cloudAbsorption;
            public float cloudShadow;
            public float sunVisibility;
            public float stormCloud;
            public float sunBreak;
            public float wind;
            public float tempC;
            public float fog;
        }

        [SerializeField] WeatherPreset targetPreset = WeatherPreset.Clear;
        [SerializeField] bool autoCycle = true;
        [SerializeField] float transitionSeconds = 18f;

        WeatherTarget currentVals;
        WeatherTarget targetVals;
        float windAngleRad = 0.6435f;
        float nextAutoSwitchTime = 42f;
        float nextLightningTime = 14f;
        float lightningPulse;
        float thunderDelay = -1f;
        float thunderStrength;
        bool subscribedDayEnd;
        int simSeed = 20261214;

        static readonly int ShaderWetnessId = Shader.PropertyToID("_WufengWetness");
        static readonly int ShaderSnowAmountId = Shader.PropertyToID("_WufengSnowAmount");
        static readonly int ShaderRainId = Shader.PropertyToID("_WufengRainIntensity");
        static readonly int ShaderSnowId = Shader.PropertyToID("_WufengSnowIntensity");
        static readonly int ShaderWindVecId = Shader.PropertyToID("_WufengWindVec");
        static readonly int ShaderLightningId = Shader.PropertyToID("_WufengLightning");
        static readonly int ShaderStormCloudId = Shader.PropertyToID("_WufengStormCloud");
        static readonly int ShaderSunBreakId = Shader.PropertyToID("_WufengSunBreak");
        static readonly int ShaderCloudThicknessId = Shader.PropertyToID("_WufengCloudThickness");
        static readonly int ShaderCloudAbsorptionId = Shader.PropertyToID("_WufengCloudAbsorption");
        static readonly int ShaderSunVisibilityId = Shader.PropertyToID("_WufengSunVisibility");

        public WeatherPreset TargetPreset => targetPreset;
        public bool AutoCycle
        {
            get => autoCycle;
            set
            {
                autoCycle = value;
                CorridorWeatherState.AutoCycleEnabled = value;
                if (value) nextAutoSwitchTime = Time.time + 36f;
            }
        }

        public static CorridorWeatherController EnsureInScene()
        {
            if (Current != null) return Current;
            var atmo = CorridorAtmosphereController.Current ?? FindAnyObjectByType<CorridorAtmosphereController>();
            if (atmo != null)
                return atmo.GetComponent<CorridorWeatherController>() ?? atmo.gameObject.AddComponent<CorridorWeatherController>();

            var go = new GameObject("CorridorWeatherController");
            return go.AddComponent<CorridorWeatherController>();
        }

        public static void LockForReview(WeatherPreset? preset)
        {
            var ctrl = EnsureInScene();
            if (preset.HasValue)
            {
                CorridorWeatherState.LockedForReview = true;
                ctrl.autoCycle = false;
                CorridorWeatherState.AutoCycleEnabled = false;
                ctrl.SetTargetPreset(preset.Value, immediate: true);
                if (preset.Value == WeatherPreset.Clear)
                    CorridorWeatherState.ResetToClear();
                ctrl.PushGlobals();
                CorridorAtmosphereController.Current?.ApplyTime(CorridorAtmosphereController.Current.Hour);
            }
            else
            {
                CorridorWeatherState.LockedForReview = false;
            }
        }

        void OnEnable()
        {
            Current = this;
            if (currentVals.cloud <= 0.001f && targetPreset == WeatherPreset.Clear)
            {
                currentVals = TargetFor(WeatherPreset.Clear);
                targetVals = currentVals;
            }
            CorridorWeatherState.AutoCycleEnabled = autoCycle;
            SyncDayEndHook();
            PushGlobals();
        }

        void OnDisable()
        {
            if (subscribedDayEnd)
            {
                TabletRDAAppUI.OnDayEnded -= HandleDayEnded;
                subscribedDayEnd = false;
            }
            if (Current == this) Current = null;
        }

        void SyncDayEndHook()
        {
            if (subscribedDayEnd || !Application.isPlaying) return;
            TabletRDAAppUI.OnDayEnded += HandleDayEnded;
            subscribedDayEnd = true;
        }

        void HandleDayEnded()
        {
            CorridorWeatherState.CharacterWetness = 0f;
            CorridorWeatherState.CharacterChill = 0f;
            if (autoCycle && !CorridorWeatherState.LockedForReview)
                PickNextAutoPreset(immediate: false);
        }

        public void SetTargetPreset(WeatherPreset preset, bool immediate = false)
        {
            targetPreset = preset;
            targetVals = TargetFor(preset);
            CorridorWeatherState.Preset = preset;

            if (immediate)
            {
                currentVals = targetVals;
                CorridorWeatherState.GlobalWetness = preset switch
                {
                    WeatherPreset.HeavyRain => 0.95f,
                    WeatherPreset.LightRain => 0.24f,
                    WeatherPreset.LightSnow => 0.18f,
                    WeatherPreset.HeavySnow => 0.22f,
                    _ => 0f
                };
                CorridorWeatherState.SnowAccumulation = preset switch
                {
                    WeatherPreset.HeavySnow => 0.90f,
                    WeatherPreset.LightSnow => 0.55f,
                    _ => 0f
                };
                CorridorWeatherState.LightningFlash = 0f;
                SyncStateFromCurrent();
                PushGlobals();
                CorridorAtmosphereController.Current?.ApplyTime(CorridorAtmosphereController.Current.Hour);
            }
        }

        public void ApplyR1LightingPreset(R1LightingScenario scenario)
        {
            CorridorWeatherState.LockedForReview = true;
            autoCycle = false;
            CorridorWeatherState.AutoCycleEnabled = false;

            switch (scenario)
            {
                case R1LightingScenario.OvercastLightRain:
                    targetPreset = WeatherPreset.LightRain;
                    currentVals = new WeatherTarget
                    {
                        rain = 0.30f, snow = 0f, cloud = 0.92f,
                        cloudDensity = 1.25f, cloudThickness = 0.62f, cloudAbsorption = 0.38f,
                        cloudShadow = 0.18f, sunVisibility = 0.22f,
                        stormCloud = 0.72f, sunBreak = 0.22f,
                        wind = 0.46f, tempC = 11.0f, fog = 0.36f
                    };
                    CorridorWeatherState.GlobalWetness = 0.40f;
                    break;
                case R1LightingScenario.MountainContinuousRain:
                    targetPreset = WeatherPreset.HeavyRain;
                    currentVals = new WeatherTarget
                    {
                        rain = 0.88f, snow = 0f, cloud = 0.99f,
                        cloudDensity = 1.80f, cloudThickness = 0.96f, cloudAbsorption = 0.82f,
                        cloudShadow = 0.15f, sunVisibility = 0.06f,
                        stormCloud = 0.98f, sunBreak = 0.06f,
                        wind = 0.74f, tempC = 9.0f, fog = 0.78f
                    };
                    CorridorWeatherState.GlobalWetness = 0.82f;
                    break;
                case R1LightingScenario.Sunshower:
                    targetPreset = WeatherPreset.LightRain;
                    currentVals = new WeatherTarget
                    {
                        rain = 0.45f, snow = 0f, cloud = 0.76f,
                        cloudDensity = 1.45f, cloudThickness = 0.78f, cloudAbsorption = 0.62f,
                        cloudShadow = 0.88f, sunVisibility = 0.86f,
                        stormCloud = 0.78f, sunBreak = 0.86f,
                        wind = 0.50f, tempC = 13.5f, fog = 0.42f
                    };
                    CorridorWeatherState.GlobalWetness = 0.58f;
                    break;
                case R1LightingScenario.PostRainClearing:
                    targetPreset = WeatherPreset.PartlyCloudy;
                    currentVals = new WeatherTarget
                    {
                        rain = 0f, snow = 0f, cloud = 0.40f,
                        cloudDensity = 0.90f, cloudThickness = 0.12f, cloudAbsorption = 0.12f,
                        cloudShadow = 0.28f, sunVisibility = 0.98f,
                        stormCloud = 0.10f, sunBreak = 0.98f,
                        wind = 0.28f, tempC = 16.5f, fog = 0.03f
                    };
                    CorridorWeatherState.GlobalWetness = 0.42f;
                    break;
            }

            targetVals = currentVals;
            CorridorWeatherState.SnowAccumulation = 0f;
            CorridorWeatherState.LightningFlash = 0f;
            SyncStateFromCurrent();
            PushGlobals();
            CorridorAtmosphereController.Current?.ApplyTime(CorridorAtmosphereController.Current.Hour);
        }

        public void CyclePreset()
        {
            int next = ((int)targetPreset + 1) % 7;
            autoCycle = false;
            CorridorWeatherState.AutoCycleEnabled = false;
            SetTargetPreset((WeatherPreset)next, immediate: false);
        }

        public void ToggleAutoCycle()
        {
            AutoCycle = !AutoCycle;
        }

        /// <summary>供自动化验收或时间快进手动推进天气演化。</summary>
        public void StepSimulation(float dt)
        {
            if (dt <= 0f) return;

            if (Application.isPlaying && autoCycle && !CorridorWeatherState.LockedForReview && Time.time >= nextAutoSwitchTime)
                PickNextAutoPreset(immediate: false);

            float rate = transitionSeconds > 0.1f ? dt / transitionSeconds : 1f;
            currentVals.rain = Mathf.MoveTowards(currentVals.rain, targetVals.rain, rate * 1.15f);
            currentVals.snow = Mathf.MoveTowards(currentVals.snow, targetVals.snow, rate * 1.0f);
            currentVals.cloud = Mathf.MoveTowards(currentVals.cloud, targetVals.cloud, rate * 0.85f);
            currentVals.cloudDensity = Mathf.MoveTowards(currentVals.cloudDensity, targetVals.cloudDensity, rate * 0.95f);
            currentVals.cloudThickness = Mathf.MoveTowards(currentVals.cloudThickness, targetVals.cloudThickness, rate * 0.85f);
            currentVals.cloudAbsorption = Mathf.MoveTowards(currentVals.cloudAbsorption, targetVals.cloudAbsorption, rate * 0.85f);
            currentVals.cloudShadow = Mathf.MoveTowards(currentVals.cloudShadow, targetVals.cloudShadow, rate * 0.85f);
            currentVals.sunVisibility = Mathf.MoveTowards(currentVals.sunVisibility, targetVals.sunVisibility, rate * 0.95f);
            currentVals.stormCloud = Mathf.MoveTowards(currentVals.stormCloud, targetVals.stormCloud, rate * 0.85f);
            currentVals.sunBreak = Mathf.MoveTowards(currentVals.sunBreak, targetVals.sunBreak, rate * 0.95f);
            currentVals.wind = Mathf.MoveTowards(currentVals.wind, targetVals.wind, rate * 0.9f);
            currentVals.tempC = Mathf.MoveTowards(currentVals.tempC, targetVals.tempC, rate * 14f);
            currentVals.fog = Mathf.MoveTowards(currentVals.fog, targetVals.fog, rate * 0.9f);

            // 风向随时间缓慢偏转
            windAngleRad += Mathf.Sin(Time.time * 0.045f) * 0.015f * dt;
            CorridorWeatherState.WindDirection = new Vector2(Mathf.Cos(windAngleRad), Mathf.Sin(windAngleRad)).normalized;

            // 滞后累积：湿润度受雨强平衡上限约束（小雨稳态仅 ~0.35，暴雨才接近 1.0），杜绝小雨泡透
            float sunDry = CorridorAtmosphereController.Current != null
                ? Mathf.Clamp01(CorridorAtmosphereController.Current.SunElevationDeg / 35f) * 0.015f
                : 0.008f;
            float wetCap = Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.85f, currentVals.rain)) * 0.85f + 0.15f * Mathf.Clamp01(currentVals.rain * 3f) + CorridorWeatherState.SnowMeltRate * 2f);
            float wetGain = currentVals.rain > 0.01f && CorridorWeatherState.GlobalWetness < wetCap
                ? currentVals.rain * 0.085f + CorridorWeatherState.SnowMeltRate * 0.5f
                : 0f;
            float wetLoss = currentVals.rain > 0.01f
                ? (CorridorWeatherState.GlobalWetness > wetCap ? 0.025f : 0f)
                : (0.008f + sunDry + currentVals.wind * 0.01f);
            CorridorWeatherState.GlobalWetness = Mathf.Clamp01(CorridorWeatherState.GlobalWetness + (wetGain - wetLoss) * dt);

            float snowGain = currentVals.snow * 0.032f;
            float meltTrigger = Mathf.Max(0f, currentVals.tempC - 1.2f) * 0.0045f + currentVals.rain * 0.035f;
            float prevSnow = CorridorWeatherState.SnowAccumulation;
            CorridorWeatherState.SnowAccumulation = Mathf.Clamp01(prevSnow + (snowGain - meltTrigger) * dt);
            CorridorWeatherState.SnowMeltRate = Mathf.Max(0f, prevSnow - CorridorWeatherState.SnowAccumulation) / Mathf.Max(0.001f, dt);

            // 暴雨远雷与闪光
            if (currentVals.rain > 0.65f && !CorridorWeatherState.LockedForReview)
            {
                if (Time.time >= nextLightningTime)
                {
                    lightningPulse = 1f;
                    nextLightningTime = Time.time + UnityEngine.Random.Range(11f, 26f);
                    thunderDelay = UnityEngine.Random.Range(0.7f, 2.4f);
                    thunderStrength = Mathf.Clamp01(currentVals.rain);
                }
            }
            if (lightningPulse > 0f)
                lightningPulse = Mathf.MoveTowards(lightningPulse, 0f, dt * 4.2f);
            if (thunderDelay > 0f)
            {
                thunderDelay -= dt;
                if (thunderDelay <= 0f)
                {
                    thunderDelay = -1f;
                    OnThunder?.Invoke(thunderStrength);
                }
            }
            CorridorWeatherState.LightningFlash = lightningPulse;

            SyncStateFromCurrent();
            PushGlobals();
        }

        void Update()
        {
            if (!Application.isPlaying)
            {
                PushGlobals();
                return;
            }
            StepSimulation(Mathf.Min(Time.deltaTime, 0.1f));
        }

        void SyncStateFromCurrent()
        {
            float diurnalOffset = 0f;
            if (CorridorAtmosphereController.Current != null)
            {
                float h = CorridorAtmosphereController.Current.Hour;
                diurnalOffset = Mathf.Sin((h - 9f) / 24f * Mathf.PI * 2f) * 2.4f;
            }

            CorridorWeatherState.Preset = targetPreset;
            CorridorWeatherState.AutoCycleEnabled = autoCycle;
            CorridorWeatherState.RainIntensity = currentVals.rain;
            CorridorWeatherState.SnowIntensity = currentVals.snow;
            CorridorWeatherState.CloudCover = currentVals.cloud;
            CorridorWeatherState.CloudDensity = currentVals.cloudDensity;
            CorridorWeatherState.CloudThickness = currentVals.cloudThickness;
            CorridorWeatherState.CloudLightAbsorption = currentVals.cloudAbsorption;
            CorridorWeatherState.CloudShadowStrength = currentVals.cloudShadow;
            CorridorWeatherState.SunVisibility = currentVals.sunVisibility;
            CorridorWeatherState.StormCloud = currentVals.stormCloud;
            CorridorWeatherState.SunBreak = currentVals.sunVisibility;
            CorridorWeatherState.WindStrength = currentVals.wind;
            CorridorWeatherState.AmbientTempC = currentVals.tempC + diurnalOffset;
            CorridorWeatherState.FogBoost = currentVals.fog;
            CorridorWeatherState.RailGripMultiplier = ComputeRailGrip(
                currentVals.rain,
                CorridorWeatherState.GlobalWetness,
                CorridorWeatherState.SnowAccumulation,
                CorridorWeatherState.AmbientTempC);
        }

        public static float ComputeRailGrip(float rain, float wetness, float snowAcc, float tempC)
        {
            float grip = 1.0f;
            if (wetness > 0.03f || rain > 0.02f)
            {
                // 铁路「湿轨陷阱」：毛毛雨/初湿阶段混合粉尘粘着最低 (~0.42)，大雨冲刷后回升至 ~0.62
                float lightFilm = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.25f, Mathf.Max(rain, wetness * 0.6f)))
                                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.85f, rain)));
                float heavyWash = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.85f, rain));
                float wetGrip = Mathf.Lerp(0.76f, 0.42f, lightFilm);
                wetGrip = Mathf.Lerp(wetGrip, 0.62f, heavyWash);
                grip = Mathf.Min(grip, wetGrip);
            }
            if (snowAcc > 0.05f || tempC < 0.8f)
            {
                float snowFactor = Mathf.Clamp01(snowAcc * 1.2f + Mathf.InverseLerp(0.8f, -4f, tempC) * 0.45f);
                grip = Mathf.Min(grip, Mathf.Lerp(0.72f, 0.46f, snowFactor));
            }
            return Mathf.Clamp(grip, 0.35f, 1.0f);
        }

        void PickNextAutoPreset(bool immediate)
        {
            simSeed = unchecked(simSeed * 1664525 + 1013904223);
            float r = ((simSeed >> 8) & 0xFFFF) / 65535f;
            WeatherPreset next = targetPreset switch
            {
                WeatherPreset.Clear => r < 0.45f ? WeatherPreset.PartlyCloudy : (r < 0.72f ? WeatherPreset.Overcast : (r < 0.88f ? WeatherPreset.LightRain : WeatherPreset.LightSnow)),
                WeatherPreset.PartlyCloudy => r < 0.35f ? WeatherPreset.Clear : (r < 0.70f ? WeatherPreset.Overcast : WeatherPreset.LightRain),
                WeatherPreset.Overcast => r < 0.28f ? WeatherPreset.PartlyCloudy : (r < 0.62f ? WeatherPreset.LightRain : (r < 0.82f ? WeatherPreset.HeavyRain : WeatherPreset.LightSnow)),
                WeatherPreset.LightRain => r < 0.35f ? WeatherPreset.HeavyRain : (r < 0.75f ? WeatherPreset.Overcast : WeatherPreset.Clear),
                WeatherPreset.HeavyRain => r < 0.65f ? WeatherPreset.LightRain : WeatherPreset.Overcast,
                WeatherPreset.LightSnow => r < 0.40f ? WeatherPreset.HeavySnow : (r < 0.75f ? WeatherPreset.Overcast : WeatherPreset.Clear),
                WeatherPreset.HeavySnow => r < 0.65f ? WeatherPreset.LightSnow : WeatherPreset.Overcast,
                _ => WeatherPreset.PartlyCloudy
            };
            nextAutoSwitchTime = Time.time + UnityEngine.Random.Range(42f, 88f);
            SetTargetPreset(next, immediate);
        }

        static WeatherTarget TargetFor(WeatherPreset preset) => preset switch
        {
            WeatherPreset.Clear => new WeatherTarget { rain = 0f, snow = 0f, cloud = 0.32f, cloudDensity = 0.88f, cloudThickness = 0.10f, cloudAbsorption = 0.10f, cloudShadow = 0.25f, sunVisibility = 1.0f, stormCloud = 0f, sunBreak = 1.0f, wind = 0.22f, tempC = 17.5f, fog = 0f },
            WeatherPreset.PartlyCloudy => new WeatherTarget { rain = 0f, snow = 0f, cloud = 0.56f, cloudDensity = 1.00f, cloudThickness = 0.20f, cloudAbsorption = 0.18f, cloudShadow = 0.42f, sunVisibility = 0.86f, stormCloud = 0.15f, sunBreak = 0.86f, wind = 0.35f, tempC = 15.0f, fog = 0.08f },
            WeatherPreset.Overcast => new WeatherTarget { rain = 0f, snow = 0f, cloud = 0.88f, cloudDensity = 1.25f, cloudThickness = 0.60f, cloudAbsorption = 0.36f, cloudShadow = 0.18f, sunVisibility = 0.24f, stormCloud = 0.68f, sunBreak = 0.24f, wind = 0.48f, tempC = 12.2f, fog = 0.28f },
            WeatherPreset.LightRain => new WeatherTarget { rain = 0.34f, snow = 0f, cloud = 0.92f, cloudDensity = 1.32f, cloudThickness = 0.68f, cloudAbsorption = 0.44f, cloudShadow = 0.20f, sunVisibility = 0.22f, stormCloud = 0.78f, sunBreak = 0.22f, wind = 0.55f, tempC = 10.5f, fog = 0.42f },
            WeatherPreset.HeavyRain => new WeatherTarget { rain = 0.95f, snow = 0f, cloud = 0.99f, cloudDensity = 1.82f, cloudThickness = 0.96f, cloudAbsorption = 0.84f, cloudShadow = 0.15f, sunVisibility = 0.06f, stormCloud = 0.98f, sunBreak = 0.06f, wind = 0.88f, tempC = 8.4f, fog = 0.78f },
            WeatherPreset.LightSnow => new WeatherTarget { rain = 0f, snow = 0.40f, cloud = 0.88f, cloudDensity = 1.30f, cloudThickness = 0.65f, cloudAbsorption = 0.40f, cloudShadow = 0.16f, sunVisibility = 0.18f, stormCloud = 0.70f, sunBreak = 0.18f, wind = 0.38f, tempC = -0.8f, fog = 0.50f },
            WeatherPreset.HeavySnow => new WeatherTarget { rain = 0f, snow = 0.96f, cloud = 0.98f, cloudDensity = 1.75f, cloudThickness = 0.92f, cloudAbsorption = 0.78f, cloudShadow = 0.12f, sunVisibility = 0.05f, stormCloud = 0.92f, sunBreak = 0.05f, wind = 0.78f, tempC = -4.2f, fog = 0.82f },
            _ => new WeatherTarget { rain = 0f, snow = 0f, cloud = 0.32f, cloudDensity = 0.88f, cloudThickness = 0.10f, cloudAbsorption = 0.10f, cloudShadow = 0.25f, sunVisibility = 1.0f, stormCloud = 0f, sunBreak = 1.0f, wind = 0.22f, tempC = 17.5f, fog = 0f }
        };

        void PushGlobals()
        {
            Shader.SetGlobalFloat(ShaderWetnessId, CorridorWeatherState.GlobalWetness);
            Shader.SetGlobalFloat(ShaderSnowAmountId, CorridorWeatherState.SnowAccumulation);
            Shader.SetGlobalFloat(ShaderRainId, CorridorWeatherState.RainIntensity);
            Shader.SetGlobalFloat(ShaderSnowId, CorridorWeatherState.SnowIntensity);
            Shader.SetGlobalFloat(ShaderStormCloudId, CorridorWeatherState.StormCloud);
            Shader.SetGlobalFloat(ShaderSunBreakId, CorridorWeatherState.SunBreak);
            Shader.SetGlobalFloat(ShaderCloudThicknessId, CorridorWeatherState.CloudThickness);
            Shader.SetGlobalFloat(ShaderCloudAbsorptionId, CorridorWeatherState.CloudLightAbsorption);
            Shader.SetGlobalFloat(ShaderSunVisibilityId, CorridorWeatherState.SunVisibility);
            Vector2 wdir = CorridorWeatherState.WindDirection;
            float wstr = CorridorWeatherState.WindStrength;
            Shader.SetGlobalVector(ShaderWindVecId, new Vector4(wdir.x, wdir.y, wstr, 1f));
            Shader.SetGlobalFloat(ShaderLightningId, CorridorWeatherState.LightningFlash);
        }
    }
}
