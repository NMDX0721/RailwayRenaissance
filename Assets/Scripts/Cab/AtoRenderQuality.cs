using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RailwayRenaissance.Cab
{
    // Play-session anti-aliasing for the ATO line scenes. The track is thin geometry repeating to the horizon (rails, sleepers, fasteners),
    // which TAA smears and shakes while the camera rides the body, so use hardware MSAA instead. MSAA is a property of the shared URP asset,
    // so the original value is put back when this component goes away (play mode exit, scene change, quit).
    public sealed class AtoRenderQuality : MonoBehaviour
    {
        /// <summary>Switch the project's screen-space ambient occlusion feature (added disabled by AtoSsaoSetup) on or off.</summary>
        public static bool SetAmbientOcclusion(bool on)
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return false;
            var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var list = field?.GetValue(urp) as ScriptableRendererData[];
            if (list == null) return false;
            bool found = false;
            foreach (var data in list)
                if (data != null)
                    foreach (var feature in data.rendererFeatures)
                        if (feature is ScreenSpaceAmbientOcclusion) { feature.SetActive(on); found = true; }
            return found;
        }
        public static bool AmbientOcclusionActive
        {
            get
            {
                var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var list = urp != null ? field?.GetValue(urp) as ScriptableRendererData[] : null;
                if (list != null) foreach (var data in list) if (data != null) foreach (var f in data.rendererFeatures) if (f is ScreenSpaceAmbientOcclusion) return f.isActive;
                return false;
            }
        }
        bool originalAo;

        // 0 smooth, 1 balanced, 2 high (default): the original always-on setting (8x MSAA at 1.5x supersampling, 4 cascades to 120 m), which
        // costs several times the others on a 4K screen. F4 steps through them with the performance overlay (F3) up.
        public static readonly string[] LevelNames = { "流畅", "均衡", "高画质" };
        static readonly int[] LevelMsaa = { 2, 4, 8 }, LevelCascades = { 1, 2, 4 };
        static readonly float[] LevelScale = { 1f, 1f, 1.5f }, LevelDistance = { 25f, 35f, 120f };
        static int level = -1;
        // Phones and tablets start on 流畅: the night saloon runs dozens of point/spot lights, some shadowed, which the PC default (8x MSAA at 1.5x) cannot carry there.
        public static int Level { get { if (level < 0) level = Mathf.Clamp(PlayerPrefs.GetInt("AtoQuality", Application.isMobilePlatform ? 0 : 2), 0, 2); return level; } private set { level = value; } }
        // Mobile cap on the render scale per level: a 2560x1600 tablet at 1.5x would draw 9 MP a frame.
        static readonly float[] MobileScaleCap = { .75f, .85f, 1f };
        public static void CycleLevel() { Level = (Level + 1) % 3; PlayerPrefs.SetInt("AtoQuality", Level); foreach (var q in FindObjectsByType<AtoRenderQuality>(FindObjectsSortMode.None)) q.ApplyLevel(); }
        UniversalRenderPipelineAsset asset;
        int originalSamples;
        UniversalAdditionalCameraData cameraData;
        AntialiasingMode originalMode;
        [SerializeField] float hazeDensity = 0.0018f;
        [SerializeField] float renderScale = 1.5f;     // supersampling: sharper rails and cab detail than any post filter
        int origCascades; float origShadowDistance, origScale;
        bool applied;
        AnisotropicFiltering originalAniso;
        bool originalFog; FogMode originalFogMode; float originalFogDensity; Color originalFogColor;

        void OnEnable()
        {
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null)
            {
                originalSamples = asset.msaaSampleCount;
                origCascades = asset.shadowCascadeCount; origShadowDistance = asset.shadowDistance; origScale = asset.renderScale;
            }
            var cam = Camera.main;
            if (cam != null)
            {
                cam.allowMSAA = true;
                cameraData = cam.GetUniversalAdditionalCameraData();
                originalMode = cameraData.antialiasing;
                cameraData.antialiasing = AntialiasingMode.None;
            }
            // Thin repeating detail (sleeper stripes, bed grain) shimmers most far away: filter textures anisotropically and let
            // distance haze take the contrast out of it before it can alias. Both are put back in Restore.
            originalAniso = QualitySettings.anisotropicFiltering;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            originalFog = RenderSettings.fog; originalFogMode = RenderSettings.fogMode;
            originalFogDensity = RenderSettings.fogDensity; originalFogColor = RenderSettings.fogColor;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = hazeDensity;
            var env = FindAnyObjectByType<CabDaylightEnvironment>();
            RenderSettings.fogColor = env != null ? env.HorizonColor : new Color(.72f, .75f, .77f);   // haze follows the sky horizon; the time-of-day system keeps it in step
            originalAo = AmbientOcclusionActive;
            applied = true;
            ApplyLevel();
        }

        void ApplyLevel()
        {
            if (!applied) return;
            if (asset != null)
            {
                asset.msaaSampleCount = LevelMsaa[Level];
                asset.shadowCascadeCount = LevelCascades[Level]; asset.shadowDistance = LevelDistance[Level];
                asset.renderScale = Application.isMobilePlatform ? Mathf.Min(LevelScale[Level], MobileScaleCap[Level]) : LevelScale[Level];
            }
            SetAmbientOcclusion(Level > 0);   // contact shadows under seats, in corners and along the ceiling
            SetLocalShadows(Level > 0);       // 流畅: the saloon's shadowed spot lights (and any other point/spot shadows) go shadowless; the baked floor AO keeps the seats grounded
        }

        // Point/spot lights whose shadows the 流畅 level switched off, with what they had; given back on a higher level and in Restore.
        readonly System.Collections.Generic.List<(Light light, LightShadows shadows)> unshadowed = new System.Collections.Generic.List<(Light, LightShadows)>();
        void SetLocalShadows(bool on)
        {
            if (on) { foreach (var (l, s) in unshadowed) if (l != null) l.shadows = s; unshadowed.Clear(); return; }
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (l.type != LightType.Directional && l.shadows != LightShadows.None) { unshadowed.Add((l, l.shadows)); l.shadows = LightShadows.None; }
        }

        void OnDisable() => Restore();
        void OnDestroy() => Restore();
        void OnApplicationQuit() => Restore();

        void Restore()
        {
            if (!applied) return;
            applied = false;
            if (asset != null)
            {
                asset.msaaSampleCount = originalSamples;
                asset.shadowCascadeCount = origCascades; asset.shadowDistance = origShadowDistance; asset.renderScale = origScale;
            }
            if (cameraData != null) cameraData.antialiasing = originalMode;
            SetAmbientOcclusion(originalAo);
            SetLocalShadows(true);
            QualitySettings.anisotropicFiltering = originalAniso;
            RenderSettings.fog = originalFog; RenderSettings.fogMode = originalFogMode;
            RenderSettings.fogDensity = originalFogDensity; RenderSettings.fogColor = originalFogColor;
        }
    }
}
