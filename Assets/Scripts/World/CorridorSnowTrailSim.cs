using System;
using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 视点跟随式高精度积雪踩踏足迹与湿靴印场（PC 512x512 @ 0.125 m = 64m 窗口；移动端 256x256）。
    /// R = 雪地压陷深度 (0..1), G = 挤出雪埂 (0..1), B = 湿靴印/融水暗印 (0..1)。
    /// 支持主角靴印、0.20 m 五鼠小爪印、列车轮轨雪槽以及降雪自然回填。
    /// </summary>
    public sealed class CorridorSnowTrailSim : MonoBehaviour
    {
        public static CorridorSnowTrailSim Current { get; private set; }

        [SerializeField] float worldSpanM = 64f;

        int res;
        float texelSize;
        int originX, originZ;
        bool initialized;
        bool dirty;

        Color32[] pixels;
        Color32[] scratch;
        Texture2D trailTex;
        float refillAccum;

        static readonly int ShaderTrailMapId = Shader.PropertyToID("_WufengSnowTrailMap");
        static readonly int ShaderTrailRectId = Shader.PropertyToID("_WufengSnowTrailRect");
        static readonly int ShaderTrailOnId = Shader.PropertyToID("_WufengSnowTrailOn");

        public static CorridorSnowTrailSim EnsureInScene()
        {
            if (Current != null) return Current;
            var host = CorridorWeatherController.EnsureInScene();
            return host.GetComponent<CorridorSnowTrailSim>() ?? host.gameObject.AddComponent<CorridorSnowTrailSim>();
        }

        void OnEnable()
        {
            Current = this;
            if (!initialized && Application.isPlaying)
                Initialize();
        }

        void OnDisable()
        {
            if (Current == this)
            {
                Shader.SetGlobalFloat(ShaderTrailOnId, 0f);
                Current = null;
            }
            if (trailTex != null) Destroy(trailTex);
            trailTex = null;
            initialized = false;
        }

        void Initialize()
        {
            res = Application.isMobilePlatform ? 256 : 512;
            texelSize = worldSpanM / res;
            pixels = new Color32[res * res];
            scratch = new Color32[res * res];
            trailTex = new Texture2D(res, res, TextureFormat.RGBA32, false, true)
            {
                name = "Wufeng_SnowTrail",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Vector3 eye = FocusPos();
            originX = Mathf.FloorToInt((eye.x - worldSpanM * 0.5f) / texelSize);
            originZ = Mathf.FloorToInt((eye.z - worldSpanM * 0.5f) / texelSize);
            trailTex.SetPixels32(pixels);
            trailTex.Apply(false, false);
            initialized = true;
            PushGlobals();
        }

        static Vector3 FocusPos()
        {
            var cam = Camera.main;
            return cam != null ? cam.transform.position : new Vector3(0f, 0f, 8.6f);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (!initialized) Initialize();
            if (!initialized) return;

            Vector3 eye = FocusPos();
            int targetX = Mathf.FloorToInt((eye.x - worldSpanM * 0.5f) / texelSize);
            int targetZ = Mathf.FloorToInt((eye.z - worldSpanM * 0.5f) / texelSize);
            int dx = targetX - originX;
            int dz = targetZ - originZ;

            int scrollThresh = res / 16; // 4m
            if (Mathf.Abs(dx) >= scrollThresh || Mathf.Abs(dz) >= scrollThresh)
                Scroll(targetX, targetZ, dx, dz);

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            StepDecayAndRefill(dt);

            if (dirty)
            {
                trailTex.SetPixels32(pixels);
                trailTex.Apply(false, false);
                dirty = false;
            }
            PushGlobals();
        }

        /// <summary>供自动化验收主动推进降雪回填。</summary>
        public void StepRefillForReview(float seconds)
        {
            if (!initialized) Initialize();
            StepDecayAndRefill(seconds, forceInterval: true);
            trailTex.SetPixels32(pixels);
            trailTex.Apply(false, false);
            dirty = false;
            PushGlobals();
        }

        void StepDecayAndRefill(float dt, bool forceInterval = false)
        {
            refillAccum += dt;
            if (!forceInterval && refillAccum < 0.25f) return;
            float elapsed = refillAccum;
            refillAccum = 0f;

            float snowRefill = CorridorWeatherState.SnowIntensity * 0.045f * elapsed;
            float snowMelt = CorridorWeatherState.SnowAccumulation < 0.02f ? 0.25f * elapsed : CorridorWeatherState.SnowMeltRate * 0.4f * elapsed;
            float wetDry = (0.045f + CorridorWeatherState.WindStrength * 0.04f) * elapsed;

            byte snowDrop = (byte)Mathf.Clamp(Mathf.RoundToInt((snowRefill + snowMelt) * 255f), 0, 255);
            byte wetDrop = (byte)Mathf.Clamp(Mathf.RoundToInt(wetDry * 255f), 0, 255);
            if (snowDrop == 0 && wetDrop == 0) return;

            bool changed = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                if (p.r == 0 && p.g == 0 && p.b == 0) continue;
                if (snowDrop > 0)
                {
                    p.r = p.r > snowDrop ? (byte)(p.r - snowDrop) : (byte)0;
                    p.g = p.g > snowDrop ? (byte)(p.g - snowDrop) : (byte)0;
                }
                if (wetDrop > 0)
                    p.b = p.b > wetDrop ? (byte)(p.b - wetDrop) : (byte)0;
                pixels[i] = p;
                changed = true;
            }
            if (changed) dirty = true;
        }

        void Scroll(int newOriginX, int newOriginZ, int dx, int dz)
        {
            Array.Copy(pixels, scratch, pixels.Length);
            for (int z = 0; z < res; z++)
            {
                int sz = z + dz;
                for (int x = 0; x < res; x++)
                {
                    int sx = x + dx;
                    pixels[z * res + x] = (sx >= 0 && sx < res && sz >= 0 && sz < res)
                        ? scratch[sz * res + sx]
                        : new Color32(0, 0, 0, 255);
                }
            }
            originX = newOriginX;
            originZ = newOriginZ;
            dirty = true;
        }

        /// <summary>在积雪地面压印带方向的靴印/五鼠爪印，或在干地留下湿靴印。</summary>
        public void StampFootprint(Vector3 worldPos, Vector3 forward, float halfWidth, float halfLength, float depth01, bool isSnow, float wetBoot01)
        {
            if (!initialized) return;
            float ox = originX * texelSize;
            float oz = originZ * texelSize;
            float reach = Mathf.Max(halfWidth, halfLength) + texelSize * 2f;

            int minX = Mathf.Clamp(Mathf.FloorToInt((worldPos.x - reach - ox) / texelSize), 0, res - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt((worldPos.x + reach - ox) / texelSize), 0, res - 1);
            int minZ = Mathf.Clamp(Mathf.FloorToInt((worldPos.z - reach - oz) / texelSize), 0, res - 1);
            int maxZ = Mathf.Clamp(Mathf.CeilToInt((worldPos.z + reach - oz) / texelSize), 0, res - 1);

            Vector2 fwd2 = new Vector2(forward.x, forward.z);
            if (fwd2.sqrMagnitude < 1e-4f) fwd2 = Vector2.up;
            fwd2.Normalize();
            Vector2 right2 = new Vector2(-fwd2.y, fwd2.x);

            for (int z = minZ; z <= maxZ; z++)
            {
                float wz = oz + (z + 0.5f) * texelSize - worldPos.z;
                for (int x = minX; x <= maxX; x++)
                {
                    float wx = ox + (x + 0.5f) * texelSize - worldPos.x;
                    float along = wx * fwd2.x + wz * fwd2.y;
                    float across = wx * right2.x + wz * right2.y;

                    float q = Mathf.Sqrt((across / halfWidth) * (across / halfWidth) + (along / halfLength) * (along / halfLength));
                    if (q > 1.45f) continue;

                    int idx = z * res + x;
                    var c = pixels[idx];

                    if (isSnow && depth01 > 0.01f)
                    {
                        if (q <= 1.0f)
                        {
                            float indent = Mathf.SmoothStep(1f, 0.25f, q) * depth01;
                            byte rVal = (byte)Mathf.Clamp(Mathf.RoundToInt(indent * 255f), 0, 255);
                            if (rVal > c.r) c.r = rVal;
                        }
                        else
                        {
                            float rim = Mathf.Sin((q - 1.0f) / 0.45f * Mathf.PI) * depth01 * 0.85f;
                            byte gVal = (byte)Mathf.Clamp(Mathf.RoundToInt(rim * 255f), 0, 255);
                            if (gVal > c.g) c.g = gVal;
                        }
                    }

                    if (wetBoot01 > 0.02f && q <= 1.0f)
                    {
                        float wet = Mathf.SmoothStep(1f, 0.3f, q) * wetBoot01;
                        byte bVal = (byte)Mathf.Clamp(Mathf.RoundToInt(wet * 255f), 0, 255);
                        if (bVal > c.b) c.b = bVal;
                    }

                    pixels[idx] = c;
                    dirty = true;
                }
            }
        }

        /// <summary>列车通过时在双轨位置压出连续轮轨雪槽。</summary>
        public void StampRailTrough(Vector3 centerPos, Vector3 forward, float halfGauge = 0.75f)
        {
            if (!initialized || CorridorWeatherState.SnowAccumulation < 0.06f) return;
            Vector3 fwd = new Vector3(forward.x, 0f, forward.z).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            StampFootprint(centerPos - right * halfGauge, fwd, 0.28f, 0.45f, 0.85f, isSnow: true, wetBoot01: 0f);
            StampFootprint(centerPos + right * halfGauge, fwd, 0.28f, 0.45f, 0.85f, isSnow: true, wetBoot01: 0f);
        }

        public float SampleIndentAt(Vector3 worldPos)
        {
            if (!initialized) return 0f;
            float ox = originX * texelSize;
            float oz = originZ * texelSize;
            int ix = Mathf.Clamp(Mathf.FloorToInt((worldPos.x - ox) / texelSize), 0, res - 1);
            int iz = Mathf.Clamp(Mathf.FloorToInt((worldPos.z - oz) / texelSize), 0, res - 1);
            return pixels[iz * res + ix].r / 255f;
        }

        void PushGlobals()
        {
            if (trailTex == null) return;
            Shader.SetGlobalTexture(ShaderTrailMapId, trailTex);
            Shader.SetGlobalVector(ShaderTrailRectId, new Vector4(originX * texelSize, originZ * texelSize, 1f / worldSpanM, 1f / worldSpanM));
            Shader.SetGlobalFloat(ShaderTrailOnId, 1f);
        }
    }
}
