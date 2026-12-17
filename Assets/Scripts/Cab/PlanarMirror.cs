using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RailwayRenaissance.Cab
{
    // Real planar reflection for a wall mirror: a second camera at the mirrored pose renders the room into a texture that the mirror shader samples in screen space.
    // It only renders while a camera is close to the mirror and looking at its front side.
    [ExecuteAlways]
    public sealed class PlanarMirror : MonoBehaviour
    {
        public Transform plane;            // forward = mirror normal (into the room), position on the glass
        public Renderer glass;
        public float maxDistance = 4.5f;
        public int height = 640;
        public float clipOffset = .004f;
        static readonly int Tex = Shader.PropertyToID("_ReflectionTex"), Has = Shader.PropertyToID("_HasReflection");
        Camera cam; RenderTexture rt; MaterialPropertyBlock block; static bool busy;
        static readonly Plane[] overlayFrustum = new Plane[6];
        static Camera frustumCamera;
        static int frustumFrame = -1;
        void OnEnable() { RenderPipelineManager.beginCameraRendering += OnBegin; }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBegin;
            if (cam != null) DestroyImmediate(cam.gameObject);
            if (rt != null) { rt.Release(); DestroyImmediate(rt); }
            if (glass != null) { block ??= new MaterialPropertyBlock(); glass.GetPropertyBlock(block); block.SetFloat(Has, 0); glass.SetPropertyBlock(block); }
        }
        void OnBegin(ScriptableRenderContext ctx, Camera src)
        {
            if (busy || global::GameMainUI.OverlayWorldCovered || plane == null || glass == null) return;
            if (src == cam || src.cameraType == CameraType.Reflection || src.cameraType == CameraType.Preview) return;
            var n = plane.forward; var p = plane.position;
            float side = Vector3.Dot(src.transform.position - p, n);
            if (side <= .02f || (src.transform.position - p).sqrMagnitude > maxDistance * maxDistance) return;
            if (global::GameMainUI.OverlayActive && src.cameraType == CameraType.Game)
            {
                if (frustumCamera != src || frustumFrame != Time.frameCount)
                {
                    GeometryUtility.CalculateFrustumPlanes(src, overlayFrustum);
                    frustumCamera = src;
                    frustumFrame = Time.frameCount;
                }
                if (!GeometryUtility.TestPlanesAABB(overlayFrustum, glass.bounds)) return;
            }
            int w = Mathf.RoundToInt(height * src.aspect);
            if (rt == null || rt.height != height || rt.width != w)
            {
                if (rt != null) { rt.Release(); DestroyImmediate(rt); }
                rt = new RenderTexture(w, height, 24, RenderTextureFormat.DefaultHDR) { name = "PlanarMirror", filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            }
            if (cam == null)
            {
                var go = new GameObject("PlanarMirrorCamera") { hideFlags = HideFlags.HideAndDontSave };
                cam = go.AddComponent<Camera>(); cam.enabled = false;
                go.AddComponent<UniversalAdditionalCameraData>();
            }
            cam.CopyFrom(src); cam.enabled = false; cam.targetTexture = null;
            var data = cam.GetUniversalAdditionalCameraData(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None;
            data.requiresDepthOption = CameraOverrideOption.Off; data.requiresColorOption = CameraOverrideOption.Off;
            // Mirrored pose: a right-handed camera at the mirrored position with the mirrored forward and up sees the image of the room; the shader flips u.
            Vector3 Reflect(Vector3 v) => v - 2f * Vector3.Dot(v, n) * n;
            var pos = src.transform.position; float dist = Vector3.Dot(pos - p, n);
            cam.transform.SetPositionAndRotation(pos - 2f * dist * n, Quaternion.LookRotation(Reflect(src.transform.forward), Reflect(src.transform.up)));
            // Oblique near plane = the mirror plane, so nothing behind the glass (the wall, the glass itself) is drawn into the reflection.
            var w2c = cam.worldToCameraMatrix;
            var cp = w2c.MultiplyPoint(p + n * clipOffset); var cn = w2c.MultiplyVector(n).normalized;   // kept half-space = the room side of the glass
            var clip = new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn));
            cam.projectionMatrix = cam.CalculateObliqueMatrix(clip);
            busy = true;
            try
            {
                var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            }
            finally { busy = false; }
            block ??= new MaterialPropertyBlock(); glass.GetPropertyBlock(block); block.SetTexture(Tex, rt); block.SetFloat(Has, 1); glass.SetPropertyBlock(block);
        }
    }
}
