using UnityEngine;
using RailwayRenaissance.World;

namespace RailwayRenaissance.Cab
{
    public enum WiperMode
    {
        Off = 0,
        Auto = 1,
        Fast = 2
    }

    /// <summary>
    /// NF-5K 驾驶室前挡风玻璃雨滴/霜雾与极坐标刮雨器控制器（运行时叠加透明层，不修改原车体 Mesh）。
    /// </summary>
    public sealed class CabWindshieldWeather : MonoBehaviour
    {
        public static CabWindshieldWeather Current { get; private set; }

        [SerializeField] WiperMode mode = WiperMode.Auto;

        GameObject paneGo;
        Mesh paneMesh;
        Material paneMat;
        CabEngineState engine;
        float wiperAngle;
        float wiperDir = 1f;

        public WiperMode Mode
        {
            get => mode;
            set => mode = value;
        }
        public float CurrentWiperAngleRad => wiperAngle;

        static readonly int RainId = Shader.PropertyToID("_RainIntensity");
        static readonly int SnowId = Shader.PropertyToID("_SnowIntensity");
        static readonly int FrostId = Shader.PropertyToID("_FrostAmount");
        static readonly int SpeedId = Shader.PropertyToID("_TrainSpeed");
        static readonly int AngleId = Shader.PropertyToID("_WiperAngle");

        public static CabWindshieldWeather EnsureInScene()
        {
            if (Current != null) return Current;
            var eng = FindAnyObjectByType<CabEngineState>();
            if (eng != null)
                return eng.GetComponent<CabWindshieldWeather>() ?? eng.gameObject.AddComponent<CabWindshieldWeather>();
            return null;
        }

        public void CycleMode()
        {
            mode = (WiperMode)(((int)mode + 1) % 3);
        }

        public string ModeLabel => mode switch
        {
            WiperMode.Off => "关闭",
            WiperMode.Auto => "自动感应",
            WiperMode.Fast => "高速连续",
            _ => "自动感应"
        };

        void OnEnable()
        {
            Current = this;
            engine = GetComponent<CabEngineState>() ?? FindAnyObjectByType<CabEngineState>();
            if (Application.isPlaying) BuildOverlay();
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
            if (paneGo != null) Destroy(paneGo);
            if (paneMesh != null) Destroy(paneMesh);
            if (paneMat != null) Destroy(paneMat);
        }

        void BuildOverlay()
        {
            if (paneGo != null) return;
            // 着色器放在 Resources 下，播放器构建才会带上它（Shader.Find 不会保留没有任何引用的着色器）
            Shader s = Resources.Load<Shader>("Shaders/CabWindshieldWeather");
            if (s == null) s = Shader.Find("RailwayRenaissance/CabWindshieldWeather");
            if (s == null) return;

            paneMat = new Material(s) { name = "WF_CabWindshieldWeatherMat" };
            paneMesh = new Mesh { name = "WF_CabWindshieldQuad" };
            paneMesh.vertices = new[]
            {
                new Vector3(-1.18f, -0.46f, 0f),
                new Vector3(1.18f, -0.46f, 0f),
                new Vector3(1.18f, 0.46f, 0f),
                new Vector3(-1.18f, 0.46f, 0f)
            };
            paneMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            paneMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };

            paneGo = new GameObject("CabWindshieldWeatherOverlay");
            // AtoCameraViews 司机视角在车体 (0.08, 1.42, 1.10) 朝 -Z 看向前窗，前挡玻璃位于 z ≈ 0.16..0.24
            // 图元尺寸和位置是按车体坐标系写的；CabEngineState 可能挂在带 -90° 旋转和 100 倍缩放的控制台预制体根上，所以挂到车体 Transform
            var rail = FindAnyObjectByType<CabRailMotion>();
            Transform parent = rail != null && rail.Vehicle != null ? rail.Vehicle : transform;
            paneGo.transform.SetParent(parent, false);
            paneGo.transform.localPosition = new Vector3(0f, 1.50f, 0.24f);
            paneGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            paneGo.AddComponent<MeshFilter>().sharedMesh = paneMesh;
            var mr = paneGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = paneMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        void Update()
        {
            if (!Application.isPlaying || paneMat == null) return;

            float rain = CorridorWeatherState.RainIntensity;
            float snow = CorridorWeatherState.SnowIntensity;
            float frost = Mathf.Clamp01(Mathf.InverseLerp(2.5f, -4f, CorridorWeatherState.AmbientTempC) * (0.4f + snow * 0.6f));
            float speed = engine != null ? engine.CurrentSpeedKmh / 3.6f : 0f;

            float sweepSpeed = mode switch
            {
                WiperMode.Off => 0f,
                WiperMode.Fast => 3.8f,
                WiperMode.Auto => (rain > 0.05f || snow > 0.05f) ? Mathf.Lerp(1.5f, 3.6f, Mathf.Max(rain, snow)) : 0f,
                _ => 0f
            };

            if (sweepSpeed > 0.01f)
            {
                wiperAngle += wiperDir * sweepSpeed * Time.deltaTime;
                if (wiperAngle > 0.88f) { wiperAngle = 0.88f; wiperDir = -1f; }
                else if (wiperAngle < -0.88f) { wiperAngle = -0.88f; wiperDir = 1f; }
            }
            else
            {
                wiperAngle = Mathf.MoveTowards(wiperAngle, -0.88f, Time.deltaTime * 2.2f);
            }

            bool visible = rain > 0.02f || snow > 0.02f || frost > 0.04f;
            if (paneGo != null && paneGo.activeSelf != visible)
                paneGo.SetActive(visible);

            paneMat.SetFloat(RainId, rain);
            paneMat.SetFloat(SnowId, snow);
            paneMat.SetFloat(FrostId, frost);
            paneMat.SetFloat(SpeedId, speed);
            paneMat.SetFloat(AngleId, wiperAngle);
        }
    }
}
