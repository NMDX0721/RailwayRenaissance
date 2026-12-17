using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 雾峰线（浙东北纬 29.5°N）物理太阳轨迹、光学大气散射、昼夜自动站灯与 URP 后处理控制器。
    /// 严格独立于列车侧 CabDaylightEnvironment，通过标准光照与渲染接口协同共容。
    /// 世界方向约定：-Z 为正北，+X 为正东，+Z 为正南，-X 为正西。
    /// </summary>
    [ExecuteAlways]
    public sealed class CorridorAtmosphereController : MonoBehaviour
    {
        [System.Serializable]
        struct LampEntry
        {
            public Light light;
            public float peakIntensity;
        }

        public static CorridorAtmosphereController Current { get; private set; }

        [Header("Astronomical Solar Geometry (Zhejiang 29.5 N)")]
        [SerializeField, Range(-45f, 45f)] float latitudeDeg = 29.5f;
        [SerializeField, Range(-23.5f, 23.5f)] float declinationDeg = 12.5f; // 春末晴暖季（樱花尚存、茶青正茂）
        [SerializeField, Range(0f, 24f)] float hour = 9.5f;
        [SerializeField] bool autoAdvance;
        [SerializeField] float dayLengthMinutes = 16f;

        [Header("Scene References")]
        [SerializeField] Light sun;
        [SerializeField] Camera mainCam;
        [SerializeField] Material sky;
        [SerializeField] Volume postVolume;
        [SerializeField] List<LampEntry> lamps = new();

        Material runtimeSky;
        Texture2D cloudPanorama, cloudLayers, stormCloudPanorama, stormCloudLayers;
        ColorAdjustments colorAdj;
        WhiteBalance whiteBal;
        Bloom bloom;

        public float Hour => hour;
        public bool AutoAdvance { get => autoAdvance; set => autoAdvance = value; }
        public float SunElevationDeg { get; private set; }
        public float SunAzimuthDeg { get; private set; } // 顺时针自正北起：90°=东，180°=南，270°=西
        public Color SkyReflectionColor { get; private set; } = new(0.56f, 0.72f, 0.90f);
        public float NightLampFactor { get; private set; }

        public void Configure(Light sunLight, Camera cameraRef, Material skyMat, Volume volumeRef)
        {
            sun = sunLight;
            mainCam = cameraRef;
            if (skyMat != null)
            {
                runtimeSky = new Material(skyMat) { name = "WufengCorridorSky_Runtime" };
                sky = runtimeSky;
            }
            postVolume = volumeRef;
            CacheVolumeOverrides();
            ApplyTime(hour);
        }

        public void RegisterWarmLamp(Light lampLight, float peakIntensity)
        {
            if (lampLight == null) return;
            for (int i = 0; i < lamps.Count; i++)
            {
                if (lamps[i].light == lampLight)
                {
                    lamps[i] = new LampEntry { light = lampLight, peakIntensity = peakIntensity };
                    return;
                }
            }
            lamps.Add(new LampEntry { light = lampLight, peakIntensity = peakIntensity });
        }

        public void SetHour(float value)
        {
            hour = Mathf.Repeat(value, 24f);
            ApplyTime(hour);
        }

        public void SetAutoAdvance(bool enabled, float cycleMinutes = 16f)
        {
            autoAdvance = enabled;
            dayLengthMinutes = Mathf.Max(0.5f, cycleMinutes);
        }

        void OnEnable()
        {
            Current = this;
            CacheVolumeOverrides();
            if (Application.isPlaying && GetComponent<CorridorWeatherController>() == null)
                gameObject.AddComponent<CorridorWeatherController>();
            if (sun != null) ApplyTime(hour);
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        void Update()
        {
            if (sun == null) return;
            if (autoAdvance && Application.isPlaying)
                hour = Mathf.Repeat(hour + Time.deltaTime * 24f / Mathf.Max(30f, dayLengthMinutes * 60f), 24f);
            if (Application.isPlaying && (autoAdvance || CorridorWeatherController.Current != null))
                ApplyTime(hour);
        }

        void CacheVolumeOverrides()
        {
            if (postVolume == null || postVolume.sharedProfile == null) return;
            postVolume.sharedProfile.TryGet(out colorAdj);
            postVolume.sharedProfile.TryGet(out whiteBal);
            postVolume.sharedProfile.TryGet(out bloom);
        }

        public float ActiveLampAverageIntensity()
        {
            if (lamps.Count == 0) return 0f;
            float sum = 0f;
            int n = 0;
            for (int i = 0; i < lamps.Count; i++)
            {
                if (lamps[i].light == null) continue;
                sum += lamps[i].light.enabled ? lamps[i].light.intensity : 0f;
                n++;
            }
            return n > 0 ? sum / n : 0f;
        }

        static Color Hex(int rgb) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        static readonly float[] KeyAltitudes = { -10f, -4f, 1f, 9f, 30f, 55f };

        static Color Keyed(float altitude, params Color[] keys)
        {
            for (int i = 1; i < KeyAltitudes.Length; i++)
                if (altitude < KeyAltitudes[i])
                    return Color.Lerp(keys[i - 1], keys[i], Mathf.InverseLerp(KeyAltitudes[i - 1], KeyAltitudes[i], altitude));
            return keys[keys.Length - 1];
        }

        public void ApplyTime(float h)
        {
            if (sun == null) return;
            hour = Mathf.Repeat(h, 24f);

            // 1. 真实球面天文太阳方位角与高度角（北=-Z，东=+X）
            float lat = latitudeDeg * Mathf.Deg2Rad;
            float dec = declinationDeg * Mathf.Deg2Rad;
            float H = (hour - 12.0f) * 15.0f * Mathf.Deg2Rad;

            float sinAlt = Mathf.Clamp(Mathf.Sin(lat) * Mathf.Sin(dec) + Mathf.Cos(lat) * Mathf.Cos(dec) * Mathf.Cos(H), -1f, 1f);
            float altRad = Mathf.Asin(sinAlt);
            float altDeg = altRad * Mathf.Rad2Deg;

            float cosAlt = Mathf.Max(1e-4f, Mathf.Cos(altRad));
            float cosAz = Mathf.Clamp((Mathf.Sin(dec) - Mathf.Sin(lat) * sinAlt) / (Mathf.Cos(lat) * cosAlt), -1f, 1f);
            float azDeg = Mathf.Acos(cosAz) * Mathf.Rad2Deg;
            if (H > 0f) azDeg = 360f - azDeg;

            SunElevationDeg = altDeg;
            SunAzimuthDeg = azDeg;

            float azRad = azDeg * Mathf.Deg2Rad;
            Vector3 sunPosDir = new(Mathf.Sin(azRad) * cosAlt, sinAlt, -Mathf.Cos(azRad) * cosAlt);
            // 当太阳低于 -0.5° 时保留略高水平线微光方向避免全竖直穿模
            Vector3 lightPosDir = new(Mathf.Sin(azRad) * Mathf.Cos(Mathf.Max(altDeg, 0.5f) * Mathf.Deg2Rad),
                                      Mathf.Sin(Mathf.Max(altDeg, 0.5f) * Mathf.Deg2Rad),
                                      -Mathf.Cos(azRad) * Mathf.Cos(Mathf.Max(altDeg, 0.5f) * Mathf.Deg2Rad));

            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(-lightPosDir, Vector3.up);

            // 2. 新海诚风清透日光与魔幻时刻（晨昏粉金霞光 -> 上午清透暖白 -> 正午高饱和亮光）
            float dayVis = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2.5f, 8.0f, altDeg));
            float lowSun = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.0f, 26.0f, altDeg));

            Color sunsetSunCol = new(1.00f, 0.56f, 0.30f);
            Color goldenSunCol = new(1.00f, 0.80f, 0.54f);
            Color noonSunCol = new(1.00f, 0.97f, 0.91f);
            Color sunCol = altDeg < 10f
                ? Color.Lerp(sunsetSunCol, goldenSunCol, Mathf.InverseLerp(-1f, 10f, altDeg))
                : Color.Lerp(goldenSunCol, noonSunCol, Mathf.InverseLerp(10f, 38f, altDeg));

            float rain = CorridorWeatherState.RainIntensity;
            float snow = CorridorWeatherState.SnowIntensity;
            float storm = CorridorWeatherState.StormCloud;
            float sunVisibility = CorridorWeatherState.SunVisibility;
            float cloudDensity = CorridorWeatherState.CloudDensity;
            float cloudThickness = CorridorWeatherState.CloudThickness;
            float cloudAbsorption = CorridorWeatherState.CloudLightAbsorption;
            float cloudShadow = CorridorWeatherState.CloudShadowStrength;
            float overcast = Mathf.Clamp01(Mathf.InverseLerp(0.35f, 0.98f, CorridorWeatherState.CloudCover));
            float stormDark = Mathf.Clamp01(Mathf.Max(overcast * 0.58f, storm * 0.88f) * (1f - sunVisibility * 0.36f) + rain * 0.20f + snow * 0.26f);
            float overcastFactor = Mathf.Clamp01(Mathf.Max(storm, cloudThickness) * (1f - sunVisibility));
            float lightning = CorridorWeatherState.LightningFlash;

            // 云隙暖光 × 冷青雨幕：阴天/持续降雨压低直射光，太阳雨保留穿过云隙的暖金主光 (#FFE1B0) 形成冷暖对比
            Color rainGapSun = new Color(1.00f, 0.882f, 0.690f);
            Color overcastSun = new Color(0.76f, 0.84f, 0.94f);
            Color stormSunCol = Color.Lerp(overcastSun, rainGapSun, sunVisibility);
            sun.color = Color.Lerp(sunCol, snow > rain ? new Color(0.88f, 0.92f, 0.98f) : stormSunCol, Mathf.Max(stormDark, storm * 0.85f));
            float baseSunIntensity = Mathf.Lerp(0f, 1.08f, dayVis * (0.50f + 0.50f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 40f, altDeg))));
            float stormSunScale = Mathf.Lerp(1f, snow > rain ? 0.25f : Mathf.Lerp(0.14f, 0.96f, sunVisibility), Mathf.Max(stormDark, storm * 0.92f));
            sun.intensity = baseSunIntensity * stormSunScale + lightning * 0.75f;
            sun.enabled = sun.intensity > 0.01f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = Mathf.Lerp(0.38f, 0.62f, Mathf.InverseLerp(2f, 20f, altDeg)) * Mathf.Lerp(1f, Mathf.Lerp(0.14f, 0.68f, sunVisibility), Mathf.Max(stormDark, storm * 0.85f));
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            RenderSettings.sun = sun;

            // 3. 冷蓝阴影 × 清透青蓝空气透视雾（告别发灰阴影，拉出远山空气感）
            // ambient follows the sun's height too (same keys as the sky): cool and still bright enough to read the ground
            // through civil twilight, warm from the ground only while the sun is low
            Color daySky = new(0.44f, 0.66f, 0.96f);
            Color skyAmb = Keyed(altDeg, new Color(0.10f, 0.14f, 0.32f), new Color(0.36f, 0.38f, 0.66f), new Color(0.50f, 0.42f, 0.70f),
                                 new Color(0.52f, 0.54f, 0.82f), daySky, daySky);
            Color eqAmb = Keyed(altDeg, new Color(0.12f, 0.14f, 0.24f), new Color(0.38f, 0.32f, 0.50f), new Color(0.58f, 0.42f, 0.52f),
                                new Color(0.62f, 0.54f, 0.62f), new Color(0.58f, 0.76f, 0.90f), new Color(0.58f, 0.76f, 0.90f));
            Color groundAmb = Keyed(altDeg, new Color(0.05f, 0.06f, 0.10f), new Color(0.18f, 0.17f, 0.26f), new Color(0.26f, 0.21f, 0.28f),
                                    new Color(0.32f, 0.30f, 0.34f), new Color(0.28f, 0.40f, 0.48f), new Color(0.28f, 0.40f, 0.48f));

            Color weatherSkyTint = snow > rain
                ? new Color(0.74f, 0.82f, 0.94f) * Mathf.Lerp(0.38f, 0.94f, dayVis)
                : Color.Lerp(new Color(0.46f, 0.56f, 0.70f), new Color(0.639f, 0.733f, 0.839f), sunVisibility) * Mathf.Lerp(0.34f, 0.88f, dayVis);
            Color lightningTint = new Color(0.75f, 0.84f, 1.0f) * (lightning * 0.45f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(skyAmb, weatherSkyTint, stormDark * 0.75f) + lightningTint;
            RenderSettings.ambientEquatorColor = Color.Lerp(eqAmb, weatherSkyTint * 0.94f, stormDark * 0.72f) + lightningTint * 0.7f;
            RenderSettings.ambientGroundColor = Color.Lerp(groundAmb, weatherSkyTint * 0.68f, stormDark * 0.68f);
            RenderSettings.reflectionIntensity = Mathf.Lerp(0.58f, 0.30f, storm * (1f - sunVisibility * 0.45f));

            // sky and cloud colours follow the sun's height through painted keys: night, after sunset, sunset,
            // before sunset, afternoon, noon
            Color zenithCol = Keyed(altDeg, new Color(0.05f, 0.07f, 0.22f), Hex(0x232C60), Hex(0x303D78), Hex(0x344E91), Hex(0x245DA9), Hex(0x1556AE));
            Color midSkyCol = Keyed(altDeg, new Color(0.10f, 0.12f, 0.30f), Hex(0x4C4C86), Hex(0x777BA8), Hex(0x8D9FCA), Hex(0x629AD6), Hex(0x398EDB));
            Color horizonCol = Keyed(altDeg, new Color(0.16f, 0.16f, 0.30f), Hex(0xC9807A), Hex(0xF3B099), Hex(0xF5CCAC), Hex(0xBDD7E7), Hex(0x8CCDF3));
            Color cloudLit = Keyed(altDeg, new Color(0.30f, 0.32f, 0.50f), Hex(0xD9908C), Hex(0xFFD0A4), Hex(0xFFD9A8), Hex(0xFFF4DF), Hex(0xFCFAF5));
            Color cloudBack = Keyed(altDeg, new Color(0.14f, 0.16f, 0.32f), Hex(0x4E4C80), Hex(0x8885AF), Hex(0x9B9DBD), Hex(0x86A0C8), Hex(0x7C9ECF));
            Color stormZenith = Color.Lerp(new Color(0.19f, 0.26f, 0.36f), new Color(0.16f, 0.36f, 0.66f), sunVisibility) * Mathf.Lerp(0.35f, 1.0f, dayVis);
            Color stormMid = Color.Lerp(new Color(0.33f, 0.41f, 0.52f), new Color(0.34f, 0.56f, 0.80f), sunVisibility) * Mathf.Lerp(0.35f, 1.0f, dayVis);
            Color stormHorizon = Color.Lerp(new Color(0.47f, 0.55f, 0.64f), new Color(0.64f, 0.77f, 0.88f), sunVisibility) * Mathf.Lerp(0.35f, 1.0f, dayVis);
            Color weatherFogCol = snow > rain
                ? Color.Lerp(new Color(0.20f, 0.25f, 0.36f), new Color(0.78f, 0.85f, 0.95f), dayVis)
                : stormHorizon;
            float skyStormWeight = Mathf.Max(stormDark, Mathf.Max(storm, cloudThickness) * 0.90f);
            zenithCol = Color.Lerp(zenithCol, stormZenith, skyStormWeight * (sunVisibility > 0.5f ? 0.52f : 0.92f));
            midSkyCol = Color.Lerp(midSkyCol, stormMid, skyStormWeight * (sunVisibility > 0.5f ? 0.48f : 0.90f));
            horizonCol = Color.Lerp(horizonCol, stormHorizon, skyStormWeight * 0.88f);
            cloudLit = Color.Lerp(cloudLit, Color.Lerp(new Color(0.52f, 0.58f, 0.67f), new Color(1.00f, 0.96f, 0.88f), sunVisibility), Mathf.Max(storm, cloudThickness) * 0.86f);
            cloudBack = Color.Lerp(cloudBack, Color.Lerp(new Color(0.18f, 0.24f, 0.35f), new Color(0.404f, 0.486f, 0.596f), sunVisibility), Mathf.Max(storm, cloudAbsorption) * 0.90f);
            Color fogCol = Color.Lerp(horizonCol, midSkyCol, 0.22f);
            Shader.SetGlobalFloat("_WufengSkyDay", dayVis);
            Shader.SetGlobalFloat("_WufengEvening", lowSun * (1f - stormDark * 0.75f));
            Shader.SetGlobalColor("_WufengAirColor", Color.Lerp(midSkyCol, horizonCol, 0.30f).linear);
            Shader.SetGlobalColor("_WufengAmbientFill", RenderSettings.ambientSkyColor.linear);
            Shader.SetGlobalFloat("_WufengDiffuseBoost", overcastFactor * 0.95f);
            Shader.SetGlobalFloat("_WufengCloudShadow", cloudShadow * dayVis);
            // the land's colour toward sunset (rgb multiplies its own brightness, a = how far it goes)
            Color dusk = Keyed(altDeg, new Color(1f, 1f, 1f, 0f), new Color(0.98f, 0.98f, 1.55f, 0.55f), new Color(1.28f, 0.91f, 1.22f, 0.46f),
                               new Color(1.20f, 0.97f, 0.88f, 0.22f), new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f));
            dusk.a *= (1f - stormDark * 0.85f);
            Shader.SetGlobalVector("_WufengDusk", dusk);
            Shader.SetGlobalVector("_WufengSunDir", new Vector4(sunPosDir.x, sunPosDir.y, sunPosDir.z, 0f));

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogCol;
            float baseFog = Mathf.Lerp(0.00048f, 0.00038f, 1f - lowSun);
            RenderSettings.fogDensity = baseFog + CorridorWeatherState.FogBoost * 0.0036f + (rain * 0.0014f + snow * 0.0026f);

            SkyReflectionColor = Color.Lerp(skyAmb * 1.12f, Color.Lerp(midSkyCol, horizonCol, 0.55f), 0.52f) + lightningTint * 0.5f;

            // 4. 驱动新海诚手绘积云天空盒（兼容旧属性）
            Material activeSky = runtimeSky != null ? runtimeSky : sky;
            if (activeSky != null)
            {
                if (activeSky.HasProperty("_SunDir"))
                    activeSky.SetVector("_SunDir", new Vector4(sunPosDir.x, sunPosDir.y, sunPosDir.z, 0f));
                if (activeSky.HasProperty("_ZenithColor"))
                    activeSky.SetColor("_ZenithColor", zenithCol);
                if (activeSky.HasProperty("_MidSkyColor"))
                    activeSky.SetColor("_MidSkyColor", midSkyCol);
                if (activeSky.HasProperty("_HorizonColor"))
                    activeSky.SetColor("_HorizonColor", horizonCol);
                if (activeSky.HasProperty("_GroundColor"))
                    activeSky.SetColor("_GroundColor", Color.Lerp(new Color(0.16f, 0.22f, 0.34f), new Color(0.28f, 0.44f, 0.56f), dayVis));
                if (activeSky.HasProperty("_CloudLitColor"))
                    activeSky.SetColor("_CloudLitColor", cloudLit);
                if (activeSky.HasProperty("_CloudShadowColor"))
                    activeSky.SetColor("_CloudShadowColor", cloudBack);
                if (activeSky.HasProperty("_CloudRimColor"))
                    activeSky.SetColor("_CloudRimColor", Color.Lerp(new Color(1.00f, 0.58f, 0.36f), new Color(1.00f, 0.941f, 0.831f), 1f - lowSun));
                if (activeSky.HasProperty("_SunColor"))
                    activeSky.SetColor("_SunColor", sunCol);
                if (activeSky.HasProperty("_CloudCoverage"))
                    activeSky.SetFloat("_CloudCoverage", CorridorWeatherState.CloudCover);
                if (activeSky.HasProperty("_CloudDensity"))
                    activeSky.SetFloat("_CloudDensity", cloudDensity);
                if (activeSky.HasProperty("_CloudSpeed"))
                    activeSky.SetFloat("_CloudSpeed", Mathf.Lerp(0.012f, 0.055f, CorridorWeatherState.WindStrength));
                if (activeSky.HasProperty("_Exposure"))
                    activeSky.SetFloat("_Exposure", Mathf.Lerp(0.24f, 1.05f, dayVis));
                if (cloudPanorama == null) cloudPanorama = Resources.Load<Texture2D>("Sky/WF_CloudPanorama");
                if (cloudPanorama != null) Shader.SetGlobalTexture("_WufengCloudPanorama", cloudPanorama);
                else Shader.SetGlobalTexture("_WufengCloudPanorama", Texture2D.blackTexture);
                if (cloudLayers == null) cloudLayers = Resources.Load<Texture2D>("Sky/WF_CloudLayers");
                Shader.SetGlobalTexture("_WufengCloudLayers", cloudLayers != null ? cloudLayers : Texture2D.blackTexture);
                if (stormCloudPanorama == null) stormCloudPanorama = Resources.Load<Texture2D>("Sky/WF_StormCloudPanorama");
                Shader.SetGlobalTexture("_WufengStormCloudPanorama", stormCloudPanorama != null ? stormCloudPanorama : (cloudPanorama != null ? cloudPanorama : Texture2D.blackTexture));
                if (stormCloudLayers == null) stormCloudLayers = Resources.Load<Texture2D>("Sky/WF_StormCloudLayers");
                Shader.SetGlobalTexture("_WufengStormCloudLayers", stormCloudLayers != null ? stormCloudLayers : Texture2D.blackTexture);
                RenderSettings.skybox = activeSky;
            }

            // 5. 自动站灯（白天 SunElevation > 12° 熄灭以杜绝白天墙面光斑；黄昏/夜间及暴雨暴雪暗天渐亮）
            float nightFactor = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.0f, 12.0f, altDeg));
            NightLampFactor = Mathf.Max(nightFactor, Mathf.Clamp01((stormDark - 0.35f) * 1.4f));
            for (int i = 0; i < lamps.Count; i++)
            {
                var entry = lamps[i];
                if (entry.light == null) continue;
                float inten = entry.peakIntensity * NightLampFactor;
                entry.light.intensity = inten;
                entry.light.enabled = inten > 0.02f;
            }

            // 6. 新海诚式轻柔高光散射与清晰明暗对比（统一曝光、饱和度与泛光阈值）
            if (colorAdj != null)
            {
                colorAdj.postExposure.value = Mathf.Lerp(0.04f, -0.18f, dayVis) + overcastFactor * 0.04f + lightning * 0.18f;
                colorAdj.saturation.value = Mathf.Lerp(4f, -10f, storm * (1f - sunVisibility * 0.75f));
                colorAdj.contrast.value = Mathf.Lerp(7f, 4f, overcastFactor) + (storm * sunVisibility > 0.4f ? 2f : 0f);
            }
            if (whiteBal != null)
                whiteBal.temperature.value = Mathf.Lerp(0f, 4f, lowSun * dayVis) - overcastFactor * 10f;
            if (bloom != null)
            {
                bloom.threshold.value = Mathf.Lerp(1.24f, 1.16f, overcastFactor);
                bloom.intensity.value = Mathf.Lerp(0.16f, 0.24f, NightLampFactor * 0.4f + sunVisibility * 0.4f);
            }
        }
    }
}
