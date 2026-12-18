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
        // costs several times the others on a 4K screen. Chosen on the settings page (自定义 = the player's own mix); F4 steps through the three presets.
        public const int Custom = 3;
        public static readonly string[] LevelNames = { "流畅", "均衡", "高画质", "自定义" };
        static readonly int[] LevelMsaa = { 2, 4, 8 }, LevelCascades = { 1, 2, 4 };
        static readonly float[] LevelScale = { 1f, 1f, 1.5f }, LevelDistance = { 25f, 35f, 120f };
        static int level = -1;
        // Phones and tablets start on 流畅: the night saloon runs dozens of point/spot lights, some shadowed, which the PC default (8x MSAA at 1.5x) cannot carry there.
        public static int Level { get { if (level < 0) level = Mathf.Clamp(PlayerPrefs.GetInt("AtoQuality", Application.isMobilePlatform ? 0 : 2), 0, Custom); return level; } private set { level = value; } }
        // Mobile cap on the render scale per level: a 2560x1600 tablet at 1.5x would draw 9 MP a frame.
        static readonly float[] MobileScaleCap = { .75f, .85f, 1f };
        public static void CycleLevel() => SetLevel(Level >= 2 ? 0 : Level + 1);
        public static void SetLevel(int value) { Level = Mathf.Clamp(value, 0, Custom); PlayerPrefs.SetInt("AtoQuality", Level); PlayerPrefs.Save(); Reapply(); }
        static void Reapply() { foreach (var q in FindObjectsByType<AtoRenderQuality>(FindObjectsSortMode.None)) q.ApplyLevel(); }

        /// <summary>The individual choices a level stands for.</summary>
        public enum Option { Msaa, ScalePercent, ShadowDistance, Cascades, AmbientOcclusion, LocalShadows }
        static int Preset(int preset, Option option)
        {
            switch (option)
            {
                case Option.Msaa: return LevelMsaa[preset];
                case Option.ScalePercent:   // 手机/平板上预设的有效渲染比例是被 MobileScaleCap 封顶后的值，自定义混合要从它起步，别的选项才不会跳
                    return Mathf.RoundToInt((Application.isMobilePlatform ? Mathf.Min(LevelScale[preset], MobileScaleCap[Mathf.Min(preset, 2)]) : LevelScale[preset]) * 100f);
                case Option.ShadowDistance: return Mathf.RoundToInt(LevelDistance[preset]);
                case Option.Cascades: return LevelCascades[preset];
                default: return preset > 0 ? 1 : 0;
            }
        }
        static string Key(Option option) => "AtoCustom." + option;

        // The one list of what can be chosen: the settings page is built from it, so it holds no values of its own.
        static readonly int[] ScaleChoices = { 67, 77, 100, 125, 150 };
        /// <summary>The steps offered for an option: every preset's value among them, anti-aliasing limited to what this GPU supports.</summary>
        public static int[] Choices(Option option)
        {
            if (option == Option.AmbientOcclusion || option == Option.LocalShadows) return new[] { 0, 1 };
            var values = new System.Collections.Generic.SortedSet<int>();
            for (int preset = 0; preset < Custom; preset++) values.Add(Preset(preset, option));
            if (option == Option.ScalePercent) values.UnionWith(ScaleChoices);
            if (option == Option.ShadowDistance) values.Add((values.Min + values.Max) / 20 * 10);
            if (option == Option.Msaa) { values.Add(1); values.RemoveWhere(v => v > 1 && !Supports(v)); }
            var list = new int[values.Count]; values.CopyTo(list); return list;
        }
        static bool Supports(int samples)
        {
            var target = new RenderTextureDescriptor(16, 16, RenderTextureFormat.Default, 24) { msaaSamples = samples };
            return SystemInfo.GetRenderTextureSupportedMSAASampleCount(target) == samples;
        }
        public static string Word(Option option, int value)
        {
            switch (option)
            {
                case Option.Msaa: return value > 1 ? value + "×" : "关";
                case Option.ScalePercent: return value + "%";
                case Option.ShadowDistance: return value + " 米";
                case Option.Cascades: return value + " 级";
                default: return value > 0 ? "开" : "关";
            }
        }
        /// <summary>What the render pipeline is really using right now, read back from it, with the pixel size it draws at.</summary>
        public static string InForce()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var cam = Camera.main;
            if (urp == null) return "";
            float scale = urp.renderScale; int wide = cam != null ? cam.pixelWidth : Screen.width, high = cam != null ? cam.pixelHeight : Screen.height;
            return "绘制 " + Mathf.RoundToInt(wide * scale) + "×" + Mathf.RoundToInt(high * scale)
                + "　抗锯齿 " + Word(Option.Msaa, urp.msaaSampleCount)
                + "　阴影 " + Word(Option.ShadowDistance, Mathf.RoundToInt(urp.shadowDistance)) + " " + Word(Option.Cascades, urp.shadowCascadeCount)
                + "\n画面 " + wide + "×" + high + " · " + SystemInfo.graphicsDeviceName;
        }
        /// <summary>The value in force now: the preset's, or the player's own under 自定义.</summary>
        public static int Get(Option option) => Level < Custom ? Preset(Level, option) : PlayerPrefs.GetInt(Key(option), Preset(2, option));
        /// <summary>Changing one choice while on a preset starts the custom mix from that preset, so nothing else jumps.</summary>
        public static void Set(Option option, int value)
        {
            if (Get(option) == value) return;
            if (Level < Custom) foreach (Option o in System.Enum.GetValues(typeof(Option))) PlayerPrefs.SetInt(Key(o), Preset(Level, o));
            PlayerPrefs.SetInt(Key(option), value);
            SetLevel(Custom);
        }
        UniversalRenderPipelineAsset asset;
        int originalSamples;
        UniversalAdditionalCameraData cameraData;
        AntialiasingMode originalMode;
        [SerializeField] float hazeDensity = 0.0018f;
        [SerializeField] float renderScale = 1.5f;     // supersampling: sharper rails and cab detail than any post filter
        int origCascades; float origShadowDistance, origScale;
        UpscalingFilterSelection origFilter;
        bool applied;
        AnisotropicFiltering originalAniso;
        bool originalFog; FogMode originalFogMode; float originalFogDensity; Color originalFogColor;

        void OnEnable()
        {
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null)
            {
                originalSamples = asset.msaaSampleCount;
                origCascades = asset.shadowCascadeCount; origShadowDistance = asset.shadowDistance; origScale = asset.renderScale; origFilter = asset.upscalingFilter;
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
                asset.msaaSampleCount = Get(Option.Msaa);
                asset.shadowCascadeCount = Get(Option.Cascades); asset.shadowDistance = Get(Option.ShadowDistance);
                float scale = Get(Option.ScalePercent) / 100f;
                asset.renderScale = Application.isMobilePlatform ? Mathf.Min(scale, MobileScaleCap[Mathf.Min(Level, 2)]) : scale;
                asset.upscalingFilter = scale < .999f ? UpscalingFilterSelection.FSR : origFilter;   // below native: edge-aware upscale rather than a plain stretch
            }
            SetAmbientOcclusion(Get(Option.AmbientOcclusion) > 0);   // contact shadows under seats, in corners and along the ceiling
            SetLocalShadows(Get(Option.LocalShadows) > 0);           // off (流畅): the saloon's shadowed spot lights go shadowless; the baked floor AO keeps the seats grounded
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
                asset.shadowCascadeCount = origCascades; asset.shadowDistance = origShadowDistance; asset.renderScale = origScale; asset.upscalingFilter = origFilter;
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
