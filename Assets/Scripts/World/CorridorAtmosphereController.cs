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
            {
                hour = Mathf.Repeat(hour + Time.deltaTime * 24f / Mathf.Max(30f, dayLengthMinutes * 60f), 24f);
                ApplyTime(hour);
            }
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
            Color goldenSunCol = new(1.00f, 0.84f, 0.60f);
            Color noonSunCol = new(1.00f, 0.97f, 0.91f);
            Color sunCol = altDeg < 10f
                ? Color.Lerp(sunsetSunCol, goldenSunCol, Mathf.InverseLerp(-1f, 10f, altDeg))
                : Color.Lerp(goldenSunCol, noonSunCol, Mathf.InverseLerp(10f, 38f, altDeg));

            sun.color = sunCol;
            sun.intensity = Mathf.Lerp(0f, 1.24f, dayVis * (0.50f + 0.50f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 40f, altDeg))));
            sun.enabled = sun.intensity > 0.01f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = Mathf.Lerp(0.40f, 0.64f, Mathf.InverseLerp(2f, 20f, altDeg));
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            RenderSettings.sun = sun;

            // 3. 冷蓝阴影 × 清透青蓝空气透视雾（告别发灰阴影，拉出远山空气感）
            Color nightSky = new(0.10f, 0.14f, 0.32f);
            Color duskSky = new(0.46f, 0.36f, 0.64f);
            Color daySky = new(0.44f, 0.66f, 0.96f);
            Color skyAmb = altDeg < 6f
                ? Color.Lerp(nightSky, duskSky, Mathf.InverseLerp(-6f, 6f, altDeg))
                : Color.Lerp(duskSky, daySky, Mathf.InverseLerp(6f, 26f, altDeg));

            Color eqAmb = Color.Lerp(new Color(0.12f, 0.14f, 0.24f),
                                     Color.Lerp(new Color(0.54f, 0.42f, 0.50f), new Color(0.58f, 0.76f, 0.90f), 1f - lowSun),
                                     dayVis);
            Color groundAmb = Color.Lerp(new Color(0.05f, 0.06f, 0.10f), new Color(0.28f, 0.40f, 0.48f), dayVis);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyAmb;
            RenderSettings.ambientEquatorColor = eqAmb;
            RenderSettings.ambientGroundColor = groundAmb;

            Color zenithCol = altDeg < 5f
                ? Color.Lerp(new Color(0.05f, 0.07f, 0.22f), new Color(0.10f, 0.14f, 0.40f), Mathf.InverseLerp(-6f, 5f, altDeg))
                : Color.Lerp(new Color(0.10f, 0.14f, 0.40f), new Color(0.06f, 0.28f, 0.74f), Mathf.InverseLerp(5f, 24f, altDeg));
            Color midSkyCol = altDeg < 5f
                ? Color.Lerp(new Color(0.14f, 0.16f, 0.38f), new Color(0.76f, 0.36f, 0.56f), Mathf.InverseLerp(-6f, 5f, altDeg))
                : Color.Lerp(new Color(0.76f, 0.36f, 0.56f), new Color(0.22f, 0.64f, 0.96f), Mathf.InverseLerp(5f, 24f, altDeg));
            Color horizonCol = altDeg < 5f
                ? Color.Lerp(new Color(0.16f, 0.16f, 0.30f), new Color(1.00f, 0.68f, 0.34f), Mathf.InverseLerp(-6f, 5f, altDeg))
                : Color.Lerp(new Color(1.00f, 0.68f, 0.34f), new Color(0.78f, 0.93f, 1.00f), Mathf.InverseLerp(5f, 24f, altDeg));
            Color fogCol = altDeg < 5f
                ? Color.Lerp(new Color(0.12f, 0.14f, 0.26f), new Color(0.86f, 0.54f, 0.48f), Mathf.InverseLerp(-6f, 5f, altDeg))
                : Color.Lerp(new Color(0.86f, 0.58f, 0.52f), new Color(0.62f, 0.84f, 0.98f), Mathf.InverseLerp(5f, 24f, altDeg));

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogDensity = Mathf.Lerp(0.00062f, 0.00052f, 1f - lowSun);

            SkyReflectionColor = Color.Lerp(skyAmb * 1.18f, horizonCol, 0.45f);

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
                    activeSky.SetColor("_CloudLitColor", Color.Lerp(new Color(1.00f, 0.72f, 0.62f), new Color(1.00f, 0.99f, 0.98f), 1f - lowSun * 0.75f));
                if (activeSky.HasProperty("_CloudShadowColor"))
                    activeSky.SetColor("_CloudShadowColor", Color.Lerp(new Color(0.28f, 0.26f, 0.48f), new Color(0.48f, 0.66f, 0.86f), dayVis * (1f - lowSun * 0.6f)));
                if (activeSky.HasProperty("_CloudRimColor"))
                    activeSky.SetColor("_CloudRimColor", Color.Lerp(new Color(1.00f, 0.58f, 0.36f), new Color(1.00f, 0.96f, 0.88f), 1f - lowSun));
                if (activeSky.HasProperty("_SunColor"))
                    activeSky.SetColor("_SunColor", sunCol);
                if (activeSky.HasProperty("_Exposure"))
                    activeSky.SetFloat("_Exposure", Mathf.Lerp(0.24f, 1.05f, dayVis));
                RenderSettings.skybox = activeSky;
            }

            // 5. 自动站灯（白天 SunElevation > 12° 熄灭以杜绝白天墙面光斑；黄昏/夜间渐亮）
            NightLampFactor = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.0f, 12.0f, altDeg));
            for (int i = 0; i < lamps.Count; i++)
            {
                var entry = lamps[i];
                if (entry.light == null) continue;
                float inten = entry.peakIntensity * NightLampFactor;
                entry.light.intensity = inten;
                entry.light.enabled = inten > 0.02f;
            }

            // 6. 新海诚式轻柔高光散射与清晰明暗对比
            if (colorAdj != null)
                colorAdj.postExposure.value = Mathf.Lerp(0.06f, -0.10f, dayVis);
            if (whiteBal != null)
                whiteBal.temperature.value = Mathf.Lerp(2f, 10f, lowSun * dayVis);
            if (bloom != null)
                bloom.intensity.value = Mathf.Lerp(0.24f, 0.36f, NightLampFactor * 0.55f + lowSun * 0.45f);
        }
    }
}
