using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 溪流动态反射与日照响应器：同步 CorridorAtmosphereController 天空反射色与光照强弱到 WufengCreekWater 着色器。
    /// </summary>
    [ExecuteAlways]
    public sealed class CorridorCreekWater : MonoBehaviour
    {
        static readonly int SkyReflectId = Shader.PropertyToID("_SkyReflectColor");
        static readonly int FlowSpeedId = Shader.PropertyToID("_FlowSpeed");
        static readonly int WaveAmpId = Shader.PropertyToID("_WaveAmp");
        static readonly int FoamColorId = Shader.PropertyToID("_FoamColor");

        [SerializeField] Material waterMaterial;
        float baseY;
        bool baseYCaptured;

        public void Bind(Material mat)
        {
            waterMaterial = mat;
            SyncAtmosphere();
        }

        void Awake()
        {
            baseY = transform.position.y;
            baseYCaptured = true;
        }

        void LateUpdate()
        {
            SyncAtmosphere();
        }

        public void SyncAtmosphere()
        {
            if (waterMaterial == null || !waterMaterial.HasProperty(SkyReflectId))
                return;

            Color refl = CorridorAtmosphereController.Current != null
                ? CorridorAtmosphereController.Current.SkyReflectionColor
                : Color.Lerp(RenderSettings.ambientSkyColor, RenderSettings.fogColor, 0.45f);
            waterMaterial.SetColor(SkyReflectId, refl);

            if (!Application.isPlaying) return;
            float rain = CorridorWeatherState.RainIntensity;
            float snow = CorridorWeatherState.SnowAccumulation;
            if (waterMaterial.HasProperty(FlowSpeedId))
                waterMaterial.SetFloat(FlowSpeedId, Mathf.Lerp(1.15f, 2.05f, rain) * Mathf.Lerp(1f, 0.65f, snow));
            if (waterMaterial.HasProperty(WaveAmpId))
                waterMaterial.SetFloat(WaveAmpId, Mathf.Lerp(0.022f, 0.044f, rain));
            if (waterMaterial.HasProperty(FoamColorId))
            {
                Color warmFoam = new Color(0.92f, 0.96f, 0.98f, 0.90f);
                Color frostFoam = new Color(0.84f, 0.91f, 1.00f, 0.94f);
                waterMaterial.SetColor(FoamColorId, Color.Lerp(warmFoam, frostFoam, snow));
            }
            if (baseYCaptured)
            {
                var p = transform.position;
                float targetY = baseY + rain * 0.10f + CorridorWeatherState.SnowMeltRate * 0.05f;
                transform.position = new Vector3(p.x, Mathf.Lerp(p.y, targetY, Time.deltaTime * 1.5f), p.z);
            }
        }
    }
}
