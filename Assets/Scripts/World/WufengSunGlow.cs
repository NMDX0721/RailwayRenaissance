using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 室外画风的光晕与树影光束：只在主摄像机位于车外、站房外时生效，车内画面保持原样。
    /// 光晕用运行时优先级更高的后期体积（不改项目里的体积配置），光束是一遍叠加着色（WufengShafts）。
    /// 开关与站区共用 "StationAnime"。
    /// </summary>
    public sealed class WufengSunGlow : MonoBehaviour
    {
        public static bool DisableShaftsForDiag { get; set; }
        static readonly string[] Cars = { "CabInterior_Blockout", "Car2_Intermediate", "Car3_Tail" };

        Volume volume;
        VolumeProfile profile;
        Material shafts;
        Mesh triangle;
        TrainExteriorAnime train;
        Bounds house;
        bool hasHouse, measured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var s in root.GetComponentsInChildren<CorridorTerrainStreamer>(true))
                    if (s.GetComponent<WufengSunGlow>() == null) s.gameObject.AddComponent<WufengSunGlow>();
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            if (volume != null) volume.weight = 0f;
        }

        void Start()
        {
            var shader = Resources.Load<Shader>("Shaders/WufengShafts");
            if (shader != null && shader.isSupported)
            {
                shafts = new Material(shader);
                shafts.SetFloat("_ShaftStrength", 2.4f);
                triangle = new Mesh { name = "Wufeng_ShaftTriangle", vertices = new Vector3[3], triangles = new[] { 0, 1, 2 } };
            }
            var go = new GameObject("Wufeng_SunGlow_Volume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.weight = 0f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.18f);
            bloom.intensity.Override(0.24f);
            bloom.scatter.Override(0.66f);
        }

        void Draw(ScriptableRenderContext context, Camera cam)
        {
            if (global::GameMainUI.OverlayWorldCovered) return;
            if (volume == null || cam != Camera.main) return;
            bool on = WufengAnimeInterior.On && !Indoors(cam.transform.position);
            float sunVis = CorridorWeatherState.SunVisibility;
            float rain = CorridorWeatherState.RainIntensity;
            float storm = CorridorWeatherState.StormCloud;
            float shaftFactor = Mathf.Clamp01(Mathf.InverseLerp(0.15f, 0.75f, sunVis));
            float sunshowerBoost = (rain > 0.15f && sunVis > 0.5f) ? Mathf.Lerp(1.0f, 1.35f, Mathf.Clamp01(rain * sunVis * 1.6f)) : 1.0f;
            volume.weight = on ? Mathf.Lerp(0.35f, 1.0f, shaftFactor) : 0f;
            if (!on || shafts == null || shaftFactor <= 0.01f || DisableShaftsForDiag) return;
            shafts.SetFloat("_ShaftStrength", 2.0f * shaftFactor * sunshowerBoost * (1f - storm * (1f - sunVis) * 0.6f));
            cam.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            var draw = new RenderParams(shafts)
            {
                camera = cam,
                worldBounds = new Bounds(cam.transform.position, Vector3.one * 100f),
                shadowCastingMode = ShadowCastingMode.Off
            };
            Graphics.RenderMesh(draw, triangle, 0, Matrix4x4.identity);
        }

        bool Indoors(Vector3 eye)
        {
            if (train == null) train = FindAnyObjectByType<TrainExteriorAnime>();
            if (train != null && train.Inside(eye)) return true;
            if (!measured) MeasureHouse();
            return hasHouse && house.Contains(eye);
        }

        void MeasureHouse()
        {
            measured = true;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(Cars, root.name) >= 0) continue;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != "Interior") continue;
                    foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (!hasHouse) { house = r.bounds; hasHouse = true; }
                        else house.Encapsulate(r.bounds);
                    }
                }
            }
        }

        void OnDestroy()
        {
            if (shafts != null) Destroy(shafts);
            if (triangle != null) Destroy(triangle);
            if (profile != null) Destroy(profile);
            if (volume != null) Destroy(volume.gameObject);
        }
    }
}
