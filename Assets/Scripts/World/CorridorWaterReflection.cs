using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 水洼实时平面倒影系统（《言叶之庭》式新海诚雨景核心）：
    /// 仅在地面湿润或存在积水时启用，以视点附近地面高程为镜像面渲染半分辨率反射贴图
    /// （包含 NF-5K 列车、发光樱花暖窗、红砖墙、主角、山林与云霞），供 AnimeTerrain / AnimeStation 采样。
    /// </summary>
    public sealed class CorridorWaterReflection : MonoBehaviour
    {
        public static CorridorWaterReflection Current { get; private set; }

        Camera reflCam;
        RenderTexture reflRT;
        CorridorTerrainStreamer streamer;
        int frameSkip;
        bool isRendering;

        static readonly int ReflTexId = Shader.PropertyToID("_WufengPlanarReflTex");
        static readonly int ReflOnId = Shader.PropertyToID("_WufengPlanarReflOn");

        public static CorridorWaterReflection EnsureInScene()
        {
            if (Current != null) return Current;
            var host = CorridorWeatherController.EnsureInScene();
            return host.GetComponent<CorridorWaterReflection>() ?? host.gameObject.AddComponent<CorridorWaterReflection>();
        }

        void OnEnable()
        {
            Current = this;
        }

        void OnDisable()
        {
            if (Current == this)
            {
                Shader.SetGlobalFloat(ReflOnId, 0f);
                Current = null;
            }
            if (reflCam != null) Destroy(reflCam.gameObject);
            if (reflRT != null)
            {
                reflRT.Release();
                Destroy(reflRT);
            }
            reflCam = null;
            reflRT = null;
        }

        void EnsureResources()
        {
            if (reflRT == null)
            {
                bool mobile = Application.isMobilePlatform;
                int w = mobile ? 384 : 640;
                int h = mobile ? 216 : 360;
                reflRT = new RenderTexture(w, h, 16, RenderTextureFormat.DefaultHDR)
                {
                    name = "Wufeng_PlanarRefl",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                reflRT.Create();
            }

            if (reflCam == null)
            {
                var go = new GameObject("Wufeng_PlanarReflCam");
                go.transform.SetParent(transform, false);
                reflCam = go.AddComponent<Camera>();
                reflCam.enabled = false;
                reflCam.allowHDR = true;
                reflCam.allowMSAA = false;
                reflCam.useOcclusionCulling = false;
            }
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            bool active = CorridorWeatherState.GlobalWetness > 0.12f
                       || (CorridorSurfaceWaterSim.Current != null && CorridorSurfaceWaterSim.Current.MaxDepthM > 0.001f);
            if (!active)
            {
                Shader.SetGlobalFloat(ReflOnId, 0f);
                return;
            }

            frameSkip++;
            if (frameSkip < 2) return;
            frameSkip = 0;

            RenderReflection(Camera.main);
        }

        public void RenderNowForReview()
        {
            RenderReflection(Camera.main);
        }

        void RenderReflection(Camera mainCam)
        {
            if (mainCam == null || isRendering) return;
            EnsureResources();
            if (streamer == null) streamer = FindAnyObjectByType<CorridorTerrainStreamer>();

            // 以视点前方 4 米处的地面高程作为水平镜像面
            Vector3 probe = mainCam.transform.position + mainCam.transform.forward * 4f;
            float planeY = mainCam.transform.position.y - 1.5f;
            if (streamer != null && streamer.TrySampleHeight(probe, out float gy))
                planeY = gy + 0.015f;

            isRendering = true;
            bool prevInvert = GL.invertCulling;
            try
            {
                reflCam.CopyFrom(mainCam);
                reflCam.enabled = false;
                reflCam.targetTexture = reflRT;
                // 剔除 UI 与 TransparentFX 层避免粒子遮挡倒影
                reflCam.cullingMask = mainCam.cullingMask & ~(1 << 5);

                Vector3 n = Vector3.up;
                float d = -planeY;
                Vector4 plane = new Vector4(n.x, n.y, n.z, d);
                Matrix4x4 reflMat = CalcReflectionMatrix(plane);

                reflCam.worldToCameraMatrix = mainCam.worldToCameraMatrix * reflMat;
                Vector4 clipPlane = CameraSpacePlane(reflCam.worldToCameraMatrix, new Vector3(0f, planeY, 0f), n, 1f);
                reflCam.projectionMatrix = mainCam.CalculateObliqueMatrix(clipPlane);

                Vector3 camPos = mainCam.transform.position;
                Vector3 reflPos = reflMat.MultiplyPoint(camPos);
                reflCam.transform.position = reflPos;
                Vector3 euler = mainCam.transform.eulerAngles;
                reflCam.transform.eulerAngles = new Vector3(-euler.x, euler.y, -euler.z);

                GL.invertCulling = true;
                reflCam.Render();
            }
            finally
            {
                GL.invertCulling = prevInvert;
                isRendering = false;
            }

            Shader.SetGlobalTexture(ReflTexId, reflRT);
            Shader.SetGlobalFloat(ReflOnId, 1f);
        }

        static Vector4 CameraSpacePlane(Matrix4x4 worldToCam, Vector3 pos, Vector3 normal, float sideSign)
        {
            Vector3 offsetPos = pos + normal * 0.02f;
            Vector3 cpos = worldToCam.MultiplyPoint(offsetPos);
            Vector3 cnormal = worldToCam.MultiplyVector(normal).normalized * sideSign;
            return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
        }

        static Matrix4x4 CalcReflectionMatrix(Vector4 p)
        {
            Matrix4x4 m = Matrix4x4.identity;
            m.m00 = 1f - 2f * p.x * p.x;
            m.m01 = -2f * p.x * p.y;
            m.m02 = -2f * p.x * p.z;
            m.m03 = -2f * p.w * p.x;

            m.m10 = -2f * p.y * p.x;
            m.m11 = 1f - 2f * p.y * p.y;
            m.m12 = -2f * p.y * p.z;
            m.m13 = -2f * p.w * p.y;

            m.m20 = -2f * p.z * p.x;
            m.m21 = -2f * p.z * p.y;
            m.m22 = 1f - 2f * p.z * p.z;
            m.m23 = -2f * p.w * p.z;
            return m;
        }
    }
}
