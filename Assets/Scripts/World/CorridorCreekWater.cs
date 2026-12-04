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

        [SerializeField] Material waterMaterial;

        public void Bind(Material mat)
        {
            waterMaterial = mat;
            SyncAtmosphere();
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
        }
    }
}
