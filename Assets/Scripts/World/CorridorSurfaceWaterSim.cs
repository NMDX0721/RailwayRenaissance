using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 视点跟随式 2D 浅水物理模拟器（Virtual Pipe Model）：
    /// PC 端使用 ComputeShader (256x256 @ 0.5 m) 配合 AsyncGPUReadback；
    /// Android 或无 ComputeShader 环境自动运行同方程 CPU 双缓冲求解器 (128x128 @ 0.75 m)。
    /// 全局输出 _WufengWaterSimMap (R=水深m, G=vx, B=vz, A=局部湿润度) 供地形与站台着色器渲染。
    /// </summary>
    public sealed class CorridorSurfaceWaterSim : MonoBehaviour
    {
        public static CorridorSurfaceWaterSim Current { get; private set; }

        const float FixedSimDt = 1f / 30f;
        const int MaxImpulses = 8;

        struct ImpulseEntry
        {
            public Vector4 data; // xy=worldXZ, z=radius, w=strength
            public float life;
        }

        [Header("Grid Configuration")]
        [SerializeField] int pcGridRes = 256;
        [SerializeField] float pcCellSize = 0.5f;
        [SerializeField] int mobileGridRes = 128;
        [SerializeField] float mobileCellSize = 0.75f;

        int gridRes;
        float cellSize;
        float worldSpan;
        int originCellX, originCellZ;
        bool initialized;
        bool usingGpu;
        bool siteWasBuilding;

        ComputeShader compute;
        int kScroll, kAddRain, kFlux, kUpdate;
        RenderTexture depthA, depthB, pipeFlux, pipeFluxScratch, terrainMaskRT, packedOutRT, packedScratchRT;
        Texture2D terrainMaskTex, drainMaskTex;
        Color[] terrainMaskCpu;
        byte[] drainMaskCpu;
        float[] cpuDrain;

        // CPU 求解器 / GPU 异步回读镜像
        float[] cpuTerrainH, cpuShelter, cpuInfil, cpuRough;
        float[] cpuDepthA, cpuDepthB, cpuWet;
        float[] cpuFluxL, cpuFluxR, cpuFluxB, cpuFluxT;
        float[] cpuVx, cpuVz;
        Texture2D cpuPackedTex;
        Color[] cpuPackedPixels;
        bool readbackPending;
        int windowGeneration;      // 每次窗口平移或重建就加一，用来丢弃平移前发出的回读
        int readbackGeneration;

        CorridorTerrainStreamer streamer;
        RailwayCorridorAlignment alignment;
        float accumulator;
        float nextSummaryScanTime;
        int readbackCounter;

        readonly ImpulseEntry[] impulses = new ImpulseEntry[MaxImpulses];
        readonly Vector4[] shaderImpulses = new Vector4[MaxImpulses];
        int impulseWriteIdx;

        // 诊断指标（供 UI 与自动化验收）
        public bool UsingGpu => usingGpu;
        public int GridRes => gridRes;
        public float CellSize => cellSize;
        public float TotalWaterVolumeM3 { get; private set; }
        /// <summary>GPU 回读完成次数（评审脚本用它确认读到的是最终步之后的结果）。</summary>
        public int ReadbackSerial { get; private set; }
        public float MaxDepthM { get; private set; }
        public bool DisableEvapAndInfiltrationForTest { get; set; }

        static readonly int ShaderWaterMapId = Shader.PropertyToID("_WufengWaterSimMap");
        static readonly int ShaderWaterRectId = Shader.PropertyToID("_WufengWaterSimRect");
        static readonly int ShaderWaterOnId = Shader.PropertyToID("_WufengWaterSimOn");
        static readonly int ShaderDrainMaskId = Shader.PropertyToID("_WufengDrainMask");

        public static CorridorSurfaceWaterSim EnsureInScene()
        {
            if (Current != null) return Current;
            var host = CorridorWeatherController.EnsureInScene();
            return host.GetComponent<CorridorSurfaceWaterSim>() ?? host.gameObject.AddComponent<CorridorSurfaceWaterSim>();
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
                Shader.SetGlobalFloat(ShaderWaterOnId, 0f);
                Current = null;
            }
            ReleaseBuffers();
        }

        void Initialize()
        {
            bool mobile = Application.isMobilePlatform;
            gridRes = mobile ? mobileGridRes : pcGridRes;
            cellSize = mobile ? mobileCellSize : pcCellSize;
            worldSpan = gridRes * cellSize;

            streamer = FindAnyObjectByType<CorridorTerrainStreamer>();
            alignment = FindAnyObjectByType<RailwayCorridorAlignment>();

            bool canGpu = !mobile
                && SystemInfo.supportsComputeShaders
                && SystemInfo.IsFormatSupported(GraphicsFormat.R32_SFloat, GraphicsFormatUsage.LoadStore)
                && SystemInfo.IsFormatSupported(GraphicsFormat.R32G32B32A32_SFloat, GraphicsFormatUsage.LoadStore)
                && SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.LoadStore);

            if (canGpu)
                compute = Resources.Load<ComputeShader>("Shaders/CorridorSurfaceWater");
            usingGpu = canGpu && compute != null;

            AllocateBuffers();
            Vector3 eye = FocusWorldPos();
            CenterOn(eye, fullRebuild: true);
            initialized = true;
            PushShaderGlobals();
        }

        void AllocateBuffers()
        {
            int total = gridRes * gridRes;
            cpuTerrainH = new float[total];
            cpuShelter = new float[total];
            cpuInfil = new float[total];
            cpuRough = new float[total];
            cpuDrain = new float[total];
            cpuDepthA = new float[total];
            cpuDepthB = new float[total];
            cpuWet = new float[total];
            cpuVx = new float[total];
            cpuVz = new float[total];
            terrainMaskCpu = new Color[total];
            drainMaskCpu = new byte[total];

            terrainMaskTex = new Texture2D(gridRes, gridRes, TextureFormat.RGBAFloat, false, true)
            {
                name = "Wufeng_WaterTerrainMask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };

            drainMaskTex = new Texture2D(gridRes, gridRes, TextureFormat.R8, false, true)
            {
                name = "Wufeng_DrainMask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            if (usingGpu)
            {
                kScroll = compute.FindKernel("CS_ScrollWindow");
                kAddRain = compute.FindKernel("CS_AddRainAndImpulse");
                kFlux = compute.FindKernel("CS_ComputeFlux");
                kUpdate = compute.FindKernel("CS_UpdateWaterAndPack");

                depthA = CreateRW(GraphicsFormat.R32_SFloat, FilterMode.Bilinear, "WaterDepthA");
                depthB = CreateRW(GraphicsFormat.R32_SFloat, FilterMode.Bilinear, "WaterDepthB");
                pipeFlux = CreateRW(GraphicsFormat.R32G32B32A32_SFloat, FilterMode.Point, "PipeFlux");
                pipeFluxScratch = CreateRW(GraphicsFormat.R32G32B32A32_SFloat, FilterMode.Point, "PipeFluxScratch");
                terrainMaskRT = CreateRW(GraphicsFormat.R32G32B32A32_SFloat, FilterMode.Point, "TerrainMaskRT");
                packedOutRT = CreateRW(GraphicsFormat.R16G16B16A16_SFloat, FilterMode.Bilinear, "PackedWaterOut");
                packedScratchRT = CreateRW(GraphicsFormat.R16G16B16A16_SFloat, FilterMode.Bilinear, "PackedWaterScratch");
                // 新建 RenderTexture 内容未定义：求解器第一步会读到 depthA/pipeFlux/packedOutRT.a，必须先清零
                foreach (var rt in new[] { depthA, depthB, pipeFlux, pipeFluxScratch, terrainMaskRT, packedOutRT, packedScratchRT }) ClearRT(rt);
            }
            else
            {
                cpuFluxL = new float[total];
                cpuFluxR = new float[total];
                cpuFluxB = new float[total];
                cpuFluxT = new float[total];
                cpuPackedPixels = new Color[total];
                cpuPackedTex = new Texture2D(gridRes, gridRes, TextureFormat.RGBAHalf, false, true)
                {
                    name = "Wufeng_WaterSimCPU",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
            }
        }

        static void ClearRT(RenderTexture rt)
        {
            if (rt == null) return;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = prev;
        }

        RenderTexture CreateRW(GraphicsFormat fmt, FilterMode filter, string rtName)
        {
            var rt = new RenderTexture(gridRes, gridRes, 0, fmt)
            {
                name = rtName,
                enableRandomWrite = true,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = filter
            };
            rt.Create();
            return rt;
        }

        void ReleaseBuffers()
        {
            initialized = false;
            DestroyTex(ref depthA);
            DestroyTex(ref depthB);
            DestroyTex(ref pipeFlux);
            DestroyTex(ref pipeFluxScratch);
            DestroyTex(ref terrainMaskRT);
            DestroyTex(ref packedOutRT);
            DestroyTex(ref packedScratchRT);
            if (terrainMaskTex != null) Destroy(terrainMaskTex);
            if (drainMaskTex != null) Destroy(drainMaskTex);
            if (cpuPackedTex != null) Destroy(cpuPackedTex);
            terrainMaskTex = null;
            drainMaskTex = null;
            cpuPackedTex = null;
        }

        static void DestroyTex(ref RenderTexture rt)
        {
            if (rt == null) return;
            rt.Release();
            Destroy(rt);
            rt = null;
        }

        Vector3 FocusWorldPos()
        {
            var cam = Camera.main;
            if (cam != null) return cam.transform.position;
            var prot = FindAnyObjectByType<CorridorProtagonist>();
            if (prot != null) return prot.transform.position;
            return new Vector3(0f, 0f, 8.6f);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (!initialized) Initialize();
            if (!initialized) return;

            // 从平板进入时场景分帧搭建：占位图与地形起伏在搭建结束后才定型，所以搭建结束的那一刻重采一遍地形与遮蔽蒙版
            if (WufengSite.Building) siteWasBuilding = true;
            else if (siteWasBuilding)
            {
                siteWasBuilding = false;
                CenterOn(FocusWorldPos(), fullRebuild: true);
            }

            Vector3 focus = FocusWorldPos();
            int targetCellX = Mathf.FloorToInt((focus.x - worldSpan * 0.5f) / cellSize);
            int targetCellZ = Mathf.FloorToInt((focus.z - worldSpan * 0.5f) / cellSize);
            int dx = targetCellX - originCellX;
            int dz = targetCellZ - originCellZ;

            int scrollThreshold = Mathf.Max(8, gridRes / 16);
            if (Mathf.Abs(dx) >= scrollThreshold || Mathf.Abs(dz) >= scrollThreshold)
                ScrollTo(targetCellX, targetCellZ, dx, dz);

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            DecayImpulses(dt);

            accumulator += dt;
            int steps = 0;
            while (accumulator >= FixedSimDt && steps < 2)
            {
                StepPhysics(FixedSimDt);
                accumulator -= FixedSimDt;
                steps++;
            }
            if (steps == 0 && accumulator > FixedSimDt * 0.5f)
            {
                StepPhysics(accumulator);
                accumulator = 0f;
            }
        }

        /// <summary>供自动化验收主动推进指定秒数的浅水模拟。</summary>
        public void StepForReview(float seconds)
        {
            if (!initialized) Initialize();
            int n = Mathf.Max(1, Mathf.CeilToInt(seconds / FixedSimDt));
            float stepDt = seconds / n;
            for (int i = 0; i < n; i++)
                StepPhysics(stepDt);
        }

        /// <summary>向指定世界位置注入水波冲量（踩水/落地/五鼠）。</summary>
        public void InjectImpulse(Vector3 worldPos, float radius, float strength)
        {
            impulses[impulseWriteIdx] = new ImpulseEntry
            {
                data = new Vector4(worldPos.x, worldPos.z, radius, strength),
                life = 0.18f
            };
            impulseWriteIdx = (impulseWriteIdx + 1) % MaxImpulses;
        }

        /// <summary>在网格范围内直接注水（用于雨水、或自动化验收指定坡地定量注水）。</summary>
        public void ClearWaterForTest()
        {
            if (!initialized) return;
            Array.Clear(cpuDepthA, 0, cpuDepthA.Length);
            Array.Clear(cpuDepthB, 0, cpuDepthB.Length);
            Array.Clear(cpuWet, 0, cpuWet.Length);
            if (usingGpu)
            {
                Graphics.SetRenderTarget(depthA); GL.Clear(false, true, Color.clear);
                Graphics.SetRenderTarget(depthB); GL.Clear(false, true, Color.clear);
                Graphics.SetRenderTarget(pipeFlux); GL.Clear(false, true, Color.clear);
                Graphics.SetRenderTarget(packedOutRT); GL.Clear(false, true, Color.clear);
                Graphics.SetRenderTarget(null);
            }
            else
            {
                Array.Clear(cpuFluxL, 0, cpuFluxL.Length);
                Array.Clear(cpuFluxR, 0, cpuFluxR.Length);
                Array.Clear(cpuFluxB, 0, cpuFluxB.Length);
                Array.Clear(cpuFluxT, 0, cpuFluxT.Length);
                Array.Clear(cpuPackedPixels, 0, cpuPackedPixels.Length);
                cpuPackedTex.SetPixels(cpuPackedPixels);
                cpuPackedTex.Apply(false, false);
            }
            TotalWaterVolumeM3 = 0f;
            MaxDepthM = 0f;
            PushShaderGlobals();
        }

        public void InjectWaterDisc(Vector3 worldPos, float radius, float addDepthM)
        {
            if (!initialized) return;
            float ox = originCellX * cellSize;
            float oz = originCellZ * cellSize;
            int minX = Mathf.Clamp(Mathf.FloorToInt((worldPos.x - radius - ox) / cellSize), 0, gridRes - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt((worldPos.x + radius - ox) / cellSize), 0, gridRes - 1);
            int minZ = Mathf.Clamp(Mathf.FloorToInt((worldPos.z - radius - oz) / cellSize), 0, gridRes - 1);
            int maxZ = Mathf.Clamp(Mathf.CeilToInt((worldPos.z + radius - oz) / cellSize), 0, gridRes - 1);

            for (int z = minZ; z <= maxZ; z++)
            {
                float wz = oz + (z + 0.5f) * cellSize;
                for (int x = minX; x <= maxX; x++)
                {
                    float wx = ox + (x + 0.5f) * cellSize;
                    float dist = Vector2.Distance(new Vector2(wx, wz), new Vector2(worldPos.x, worldPos.z));
                    if (dist <= radius)
                        cpuDepthA[z * gridRes + x] += addDepthM;
                }
            }

            if (usingGpu)
            {
                // 若当前在 GPU 模式下注入测试水量，使用临时纹理同步到 GPU
                var tex = new Texture2D(gridRes, gridRes, TextureFormat.RFloat, false, true);
                var cols = new Color[gridRes * gridRes];
                for (int i = 0; i < cols.Length; i++) cols[i] = new Color(cpuDepthA[i], 0f, 0f, 1f);
                tex.SetPixels(cols);
                tex.Apply(false, false);
                Graphics.Blit(tex, depthA);
                Destroy(tex);
            }
            RecomputeCpuSummary();
        }

        public bool TrySampleWater(Vector3 worldPos, out float depthM, out Vector2 velocityMps, out float wetness)
        {
            depthM = 0f;
            velocityMps = Vector2.zero;
            wetness = CorridorWeatherState.GlobalWetness;
            if (!initialized) return false;

            float ox = originCellX * cellSize;
            float oz = originCellZ * cellSize;
            float fx = (worldPos.x - ox) / cellSize - 0.5f;
            float fz = (worldPos.z - oz) / cellSize - 0.5f;
            if (fx < 0f || fz < 0f || fx >= gridRes - 1 || fz >= gridRes - 1) return false;

            int ix = (int)fx;
            int iz = (int)fz;
            float tx = fx - ix;
            float tz = fz - iz;
            int i00 = iz * gridRes + ix;
            int i10 = i00 + 1;
            int i01 = i00 + gridRes;
            int i11 = i01 + 1;

            depthM = Mathf.Lerp(Mathf.Lerp(cpuDepthA[i00], cpuDepthA[i10], tx), Mathf.Lerp(cpuDepthA[i01], cpuDepthA[i11], tx), tz);
            float vx = Mathf.Lerp(Mathf.Lerp(cpuVx[i00], cpuVx[i10], tx), Mathf.Lerp(cpuVx[i01], cpuVx[i11], tx), tz);
            float vz = Mathf.Lerp(Mathf.Lerp(cpuVz[i00], cpuVz[i10], tx), Mathf.Lerp(cpuVz[i01], cpuVz[i11], tx), tz);
            velocityMps = new Vector2(vx, vz);
            wetness = Mathf.Lerp(Mathf.Lerp(cpuWet[i00], cpuWet[i10], tx), Mathf.Lerp(cpuWet[i01], cpuWet[i11], tx), tz);
            return true;
        }

        void DecayImpulses(float dt)
        {
            for (int i = 0; i < MaxImpulses; i++)
            {
                if (impulses[i].life > 0f)
                {
                    impulses[i].life -= dt;
                    if (impulses[i].life <= 0f) impulses[i].data = Vector4.zero;
                }
            }
        }

        void CenterOn(Vector3 focus, bool fullRebuild)
        {
            windowGeneration++;
            originCellX = Mathf.FloorToInt((focus.x - worldSpan * 0.5f) / cellSize);
            originCellZ = Mathf.FloorToInt((focus.z - worldSpan * 0.5f) / cellSize);
            if (fullRebuild)
            {
                Array.Clear(cpuDepthA, 0, cpuDepthA.Length);
                Array.Clear(cpuDepthB, 0, cpuDepthB.Length);
                SampleTerrainRegion(0, gridRes - 1, 0, gridRes - 1);
                UploadTerrainMask();
            }
            PushShaderGlobals();
        }

        void ScrollTo(int newOriginX, int newOriginZ, int dx, int dz)
        {
            windowGeneration++;
            if (Mathf.Abs(dx) >= gridRes || Mathf.Abs(dz) >= gridRes)
            {
                originCellX = newOriginX;
                originCellZ = newOriginZ;
                Array.Clear(cpuDepthA, 0, cpuDepthA.Length);
                SampleTerrainRegion(0, gridRes - 1, 0, gridRes - 1);
                UploadTerrainMask();
                if (usingGpu)
                {
                    Graphics.SetRenderTarget(depthA); GL.Clear(false, true, Color.clear);
                    Graphics.SetRenderTarget(pipeFlux); GL.Clear(false, true, Color.clear);
                    Graphics.SetRenderTarget(null);
                }
                else
                {
                    Array.Clear(cpuFluxL, 0, cpuFluxL.Length);
                    Array.Clear(cpuFluxR, 0, cpuFluxR.Length);
                    Array.Clear(cpuFluxB, 0, cpuFluxB.Length);
                    Array.Clear(cpuFluxT, 0, cpuFluxT.Length);
                }
                PushShaderGlobals();
                return;
            }

            // 平移 CPU 地形与水深缓冲
            ShiftArray(cpuTerrainH, dx, dz, 0f);
            ShiftArray(cpuShelter, dx, dz, 0f);
            ShiftArray(cpuInfil, dx, dz, 0.00018f);
            ShiftArray(cpuRough, dx, dz, 0.45f);
            ShiftArray(cpuDrain, dx, dz, 0f);
            ShiftArray(cpuDepthA, dx, dz, 0f);
            ShiftArray(cpuWet, dx, dz, CorridorWeatherState.GlobalWetness);
            RebuildPackedMasks(); // 打包的地形/排水蒙版必须跟着标量数组一起平移，否则新原点下整块内部错位

            if (!usingGpu)
            {
                ShiftArray(cpuFluxL, dx, dz, 0f);
                ShiftArray(cpuFluxR, dx, dz, 0f);
                ShiftArray(cpuFluxB, dx, dz, 0f);
                ShiftArray(cpuFluxT, dx, dz, 0f);
            }
            else
            {
                int groups = Mathf.CeilToInt(gridRes / 8f);
                compute.SetInt("_GridRes", gridRes);
                compute.SetInts("_ScrollDelta", dx, dz);
                compute.SetTexture(kScroll, "_WaterDepthA", depthA);
                compute.SetTexture(kScroll, "_WaterDepthB", depthB);
                compute.SetTexture(kScroll, "_PipeFlux", pipeFlux);
                compute.SetTexture(kScroll, "_PipeFluxScratch", pipeFluxScratch);
                compute.SetTexture(kScroll, "_PackedWaterOut", packedOutRT);
                compute.SetTexture(kScroll, "_PackedWaterScratch", packedScratchRT);
                compute.SetFloat("_ScrollFillWet", CorridorWeatherState.GlobalWetness);
                compute.Dispatch(kScroll, groups, groups, 1);
                (packedOutRT, packedScratchRT) = (packedScratchRT, packedOutRT);   // 湿润度跟着水网格一起平移
                (depthA, depthB) = (depthB, depthA);
                (pipeFlux, pipeFluxScratch) = (pipeFluxScratch, pipeFlux);
            }

            originCellX = newOriginX;
            originCellZ = newOriginZ;

            // 仅对新滑入行列采样地形
            if (dx > 0) SampleTerrainRegion(gridRes - dx, gridRes - 1, 0, gridRes - 1);
            else if (dx < 0) SampleTerrainRegion(0, -dx - 1, 0, gridRes - 1);
            if (dz > 0) SampleTerrainRegion(0, gridRes - 1, gridRes - dz, gridRes - 1);
            else if (dz < 0) SampleTerrainRegion(0, gridRes - 1, 0, -dz - 1);

            UploadTerrainMask();
            PushShaderGlobals();
        }

        void RebuildPackedMasks()
        {
            for (int i = 0; i < terrainMaskCpu.Length; i++)
            {
                terrainMaskCpu[i] = new Color(cpuTerrainH[i], cpuShelter[i], cpuInfil[i], cpuRough[i]);
                drainMaskCpu[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(cpuDrain[i] * 255f), 0, 255);
            }
        }

        void ShiftArray(float[] buf, int dx, int dz, float fillValue)
        {
            Array.Copy(buf, cpuDepthB, buf.Length);
            for (int z = 0; z < gridRes; z++)
            {
                int sz = z + dz;
                for (int x = 0; x < gridRes; x++)
                {
                    int sx = x + dx;
                    buf[z * gridRes + x] = (sx >= 0 && sx < gridRes && sz >= 0 && sz < gridRes)
                        ? cpuDepthB[sz * gridRes + sx]
                        : fillValue;
                }
            }
        }

        struct TrackPt { public Vector2 xz, right; public float s; }
        TrackPt[] localTrack;

        void BuildLocalTrack(float cx, float cz)
        {
            if (alignment == null) alignment = FindAnyObjectByType<RailwayCorridorAlignment>();
            if (alignment == null) { localTrack = null; return; }
            alignment.EnsureBuilt();
            double bestS = 0.0;
            float bestD2 = float.MaxValue;
            for (double s = -120.0; s <= 8200.0; s += 40.0)
            {
                var p = alignment.SampleAt(s).Position;
                float d2 = (p.x - cx) * (p.x - cx) + (p.z - cz) * (p.z - cz);
                if (d2 < bestD2) { bestD2 = d2; bestS = s; }
            }
            for (double s = Math.Max(-120.0, bestS - 40.0); s <= Math.Min(8200.0, bestS + 40.0); s += 2.0)
            {
                var p = alignment.SampleAt(s).Position;
                float d2 = (p.x - cx) * (p.x - cx) + (p.z - cz) * (p.z - cz);
                if (d2 < bestD2) { bestD2 = d2; bestS = s; }
            }
            const int HalfN = 55;
            localTrack = new TrackPt[HalfN * 2 + 1];
            for (int i = -HalfN; i <= HalfN; i++)
            {
                double s = Math.Clamp(bestS + i * 2.0, -120.0, 8200.0);
                var smp = alignment.SampleAt(s);
                localTrack[i + HalfN] = new TrackPt
                {
                    xz = new Vector2(smp.Position.x, smp.Position.z),
                    right = new Vector2(smp.Right.x, smp.Right.z).normalized,
                    s = (float)s
                };
            }
        }

        float SampleDrainDitch(float wx, float wz)
        {
            if (localTrack == null || localTrack.Length == 0) return 0f;
            float bestD2 = float.MaxValue;
            int bestIdx = 0;
            for (int i = 0; i < localTrack.Length; i++)
            {
                float dx = wx - localTrack[i].xz.x;
                float dz = wz - localTrack[i].xz.y;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestD2) { bestD2 = d2; bestIdx = i; }
            }
            if (bestD2 > 64f) return 0f;
            var pt = localTrack[bestIdx];
            float lat = (wx - pt.xz.x) * pt.right.x + (wz - pt.xz.y) * pt.right.y;

            // 站台区段 (K0: -55..55, K8: 7955..8045) 右侧为站台，不切水沟；其余两侧路基坡脚 |lat| in [3.9, 5.1] 设排水侧沟
            bool inStation = (pt.s >= -58f && pt.s <= 58f) || (pt.s >= 7952f && pt.s <= 8048f);
            if (inStation && lat > 0f) return 0f;

            float absLat = Mathf.Abs(lat);
            // 雾峰站西侧有会让线 (lat = -5.2)，站区西侧排水沟放在路基外侧 [-8.6, -7.4]；区间常规放在 [3.9, 5.1]
            float center = (pt.s >= -70f && pt.s <= 150f && lat < 0f) ? 8.0f : 4.5f;
            float distFromDitch = Mathf.Abs(absLat - center);
            return Mathf.Clamp01(1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.72f, distFromDitch)));
        }

        void SampleTerrainRegion(int minX, int maxX, int minZ, int maxZ)
        {
            if (streamer == null) streamer = FindAnyObjectByType<CorridorTerrainStreamer>();
            float ox = originCellX * cellSize;
            float oz = originCellZ * cellSize;
            BuildLocalTrack(ox + worldSpan * 0.5f, oz + worldSpan * 0.5f);

            for (int z = minZ; z <= maxZ; z++)
            {
                float wz = oz + (z + 0.5f) * cellSize;
                for (int x = minX; x <= maxX; x++)
                {
                    float wx = ox + (x + 0.5f) * cellSize;
                    int idx = z * gridRes + x;

                    float h = 0f;
                    if (streamer != null && streamer.TrySampleHeight(new Vector3(wx, 0f, wz), out float ty))
                        h = ty;

                    float ditch = SampleDrainDitch(wx, wz);
                    h -= ditch * 0.28f; // 实时刻出 28 cm 深梯形铁路排水侧沟
                    cpuTerrainH[idx] = h;
                    cpuDrain[idx] = ditch;
                    drainMaskCpu[idx] = (byte)Mathf.Clamp(Mathf.RoundToInt(ditch * 255f), 0, 255);

                    // 低成本实时屋顶/车棚遮蔽检测（仅在建筑占位格或站区附近执行向上射线）
                    bool blocked = !WufengSite.Clear(wx, wz, 0.25f);
                    float shelter = 0f;
                    float infil = 0.00018f; // 泥土自然渗透率：细雨初期先被土壤吸收，中大雨持续才在低洼汇水
                    float rough = 0.45f;
                    if (ditch > 0.25f)
                    {
                        infil = 0.000004f; // 混凝土/浆砌石排水沟几乎不渗水，利于汇流排走
                        rough = 0.14f;
                    }
                    else if (blocked)
                    {
                        infil = 0.00001f; // 硬化站台/路基低渗透
                        rough = 0.18f;
                        if (Physics.Raycast(new Vector3(wx, h + 0.4f, wz), Vector3.up, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            shelter = 1f;
                    }
                    cpuShelter[idx] = shelter;
                    cpuInfil[idx] = infil;
                    cpuRough[idx] = rough;
                    terrainMaskCpu[idx] = new Color(h, shelter, infil, rough);
                }
            }
        }

        void UploadTerrainMask()
        {
            terrainMaskTex.SetPixels(terrainMaskCpu);
            terrainMaskTex.Apply(false, false);
            if (drainMaskTex != null)
            {
                drainMaskTex.LoadRawTextureData(drainMaskCpu);
                drainMaskTex.Apply(false, false);
            }
            if (usingGpu)
                Graphics.Blit(terrainMaskTex, terrainMaskRT);
        }

        void StepPhysics(float dt)
        {
            float rainRate = DisableEvapAndInfiltrationForTest ? 0f : CorridorWeatherState.RainIntensity * 0.0014f;
            float meltRate = DisableEvapAndInfiltrationForTest ? 0f : CorridorWeatherState.SnowMeltRate * 0.015f;
            float sunBoost = CorridorAtmosphereController.Current != null
                ? Mathf.Clamp01(CorridorAtmosphereController.Current.SunElevationDeg / 40f)
                : 0.4f;
            float evapRate = DisableEvapAndInfiltrationForTest ? 0f
                : (0.000012f + sunBoost * 0.000045f + CorridorWeatherState.WindStrength * 0.000025f) * (1f - CorridorWeatherState.RainIntensity * 0.9f);

            int impCount = 0;
            for (int i = 0; i < MaxImpulses; i++)
            {
                if (impulses[i].life > 0f)
                    shaderImpulses[impCount++] = impulses[i].data;
            }

            Vector4 umbrellaDisc = CorridorUmbrella.Current != null && CorridorUmbrella.Current.IsOpen
                ? CorridorUmbrella.Current.GetWorldDisc()
                : Vector4.zero;

            if (usingGpu)
            {
                StepGpu(dt, rainRate, meltRate, evapRate, impCount, umbrellaDisc);
            }
            else
            {
                StepCpu(dt, rainRate, meltRate, evapRate, impCount, umbrellaDisc);
            }
            PushShaderGlobals();
        }

        void StepGpu(float dt, float rainRate, float meltRate, float evapRate, int impCount, Vector4 umbrellaDisc)
        {
            int groups = Mathf.CeilToInt(gridRes / 8f);
            float ox = originCellX * cellSize;
            float oz = originCellZ * cellSize;

            compute.SetInt("_GridRes", gridRes);
            compute.SetVector("_GridRect", new Vector4(ox, oz, cellSize, 1f / worldSpan));
            compute.SetFloat("_DeltaTime", dt);
            compute.SetFloat("_RainRate", rainRate);
            compute.SetFloat("_MeltRate", meltRate);
            compute.SetFloat("_EvapRate", evapRate);
            compute.SetInt("_DisableLoss", DisableEvapAndInfiltrationForTest ? 1 : 0);
            compute.SetFloat("_Gravity", 9.81f);
            compute.SetFloat("_Damping", 0.985f);
            compute.SetVector("_UmbrellaDisc", umbrellaDisc);
            compute.SetInt("_ImpulseCount", impCount);
            if (impCount > 0)
                compute.SetVectorArray("_Impulses", shaderImpulses);

            compute.SetTexture(kAddRain, "_TerrainAndMask", terrainMaskRT);
            compute.SetTexture(kAddRain, "_WaterDepthA", depthA);
            compute.Dispatch(kAddRain, groups, groups, 1);

            compute.SetTexture(kFlux, "_TerrainAndMask", terrainMaskRT);
            compute.SetTexture(kFlux, "_WaterDepthA", depthA);
            compute.SetTexture(kFlux, "_PipeFlux", pipeFlux);
            compute.Dispatch(kFlux, groups, groups, 1);

            compute.SetTexture(kUpdate, "_TerrainAndMask", terrainMaskRT);
            compute.SetTexture(kUpdate, "_WaterDepthA", depthA);
            compute.SetTexture(kUpdate, "_WaterDepthB", depthB);
            compute.SetTexture(kUpdate, "_PipeFlux", pipeFlux);
            compute.SetTexture(kUpdate, "_PackedWaterOut", packedOutRT);
            compute.Dispatch(kUpdate, groups, groups, 1);

            (depthA, depthB) = (depthB, depthA);

            readbackCounter++;
            if (!readbackPending && readbackCounter >= 4)
            {
                readbackCounter = 0;
                readbackPending = true;
                readbackGeneration = windowGeneration;
                AsyncGPUReadback.Request(packedOutRT, 0, TextureFormat.RGBAFloat, OnGpuReadback); // GetData<Color> 按 32 位浮点解码，所以回读格式必须是 RGBAFloat
            }
        }

        /// <summary>评审用：立刻发起一次回读。返回“ReadbackSerial 达到该值即代表这次回读完成”；已有回读在途则返回 -1，下一帧再试。CPU 路径同步完成，直接返回当前值。</summary>
        public int RequestReadbackNow()
        {
            if (!usingGpu) return ReadbackSerial;
            if (readbackPending) return -1;
            readbackPending = true;
            readbackGeneration = windowGeneration;
            AsyncGPUReadback.Request(packedOutRT, 0, TextureFormat.RGBAFloat, OnGpuReadback);
            return ReadbackSerial + 1;
        }

        void OnGpuReadback(AsyncGPUReadbackRequest req)
        {
            readbackPending = false;
            if (req.hasError || !initialized) return;
            if (readbackGeneration != windowGeneration) return;   // 请求之后窗口已经平移，这份快照的下标对不上了
            ReadbackSerial++;
            var data = req.GetData<Color>();
            int len = Mathf.Min(data.Length, cpuDepthA.Length);
            double vol = 0;
            float maxD = 0f;
            float cellArea = cellSize * cellSize;
            for (int i = 0; i < len; i++)
            {
                Color c = data[i];
                cpuDepthA[i] = c.r;
                cpuVx[i] = (c.g - 0.5f) * 8f;
                cpuVz[i] = (c.b - 0.5f) * 8f;
                cpuWet[i] = c.a;
                vol += c.r * cellArea;
                if (c.r > maxD) maxD = c.r;
            }
            TotalWaterVolumeM3 = (float)vol;
            MaxDepthM = maxD;
        }

        void StepCpu(float dt, float rainRate, float meltRate, float evapRate, int impCount, Vector4 umbrellaDisc)
        {
            float ox = originCellX * cellSize;
            float oz = originCellZ * cellSize;
            float area = cellSize * cellSize;
            float accel = dt * area * 9.81f / cellSize;

            // 1. 补雨 + 伞下屏蔽/滴水 + 踩水冲量
            for (int z = 0; z < gridRes; z++)
            {
                float wz = oz + (z + 0.5f) * cellSize;
                for (int x = 0; x < gridRes; x++)
                {
                    float wx = ox + (x + 0.5f) * cellSize;
                    int i = z * gridRes + x;
                    float shelter = cpuShelter[i];
                    float uBlock = 0f, uDrip = 0f;
                    if (umbrellaDisc.w > 0.5f)
                    {
                        float du = Vector2.Distance(new Vector2(wx, wz), new Vector2(umbrellaDisc.x, umbrellaDisc.y));
                        float ru = Mathf.Max(umbrellaDisc.z, 0.3f);
                        if (du < ru) uBlock = 1f;
                        else if (du < ru + cellSize * 1.15f) uDrip = 1.65f;
                    }
                    float open = Mathf.Clamp01(1f - Mathf.Max(shelter, uBlock));
                    float d = cpuDepthA[i] + (rainRate * (open + uDrip) + meltRate * (1f - shelter)) * dt;
                    for (int k = 0; k < impCount; k++)
                    {
                        Vector4 imp = shaderImpulses[k];
                        float r = Mathf.Max(imp.z, 0.25f);
                        float dist = Vector2.Distance(new Vector2(wx, wz), new Vector2(imp.x, imp.y));
                        if (dist < r * 2.2f)
                        {
                            // 与 ComputeShader 一致的体积守恒扰动（墨西哥帽剖面，幅度不超过现有水深的 25%）
                            float sigma = r * 0.55f;
                            float u = dist * dist / (2f * sigma * sigma);
                            float psi = (1f - u) * Mathf.Exp(-u);
                            float amp = Mathf.Min(imp.w * dt, 0.25f * d);
                            d = Mathf.Max(0f, d + psi * amp);
                        }
                    }
                    cpuDepthA[i] = Mathf.Max(0f, d);
                }
            }

            // 2. 管道通量
            for (int z = 0; z < gridRes; z++)
            for (int x = 0; x < gridRes; x++)
            {
                int i = z * gridRes + x;
                float d0 = cpuDepthA[i];
                float t0 = cpuTerrainH[i] + d0;
                float damp = Mathf.Clamp01(0.985f - cpuRough[i] * 0.04f);

                float fL = x > 0 ? Mathf.Max(0f, cpuFluxL[i] * damp + accel * (t0 - (cpuTerrainH[i - 1] + cpuDepthA[i - 1]))) : 0f;
                float fR = x < gridRes - 1 ? Mathf.Max(0f, cpuFluxR[i] * damp + accel * (t0 - (cpuTerrainH[i + 1] + cpuDepthA[i + 1]))) : 0f;
                float fB = z > 0 ? Mathf.Max(0f, cpuFluxB[i] * damp + accel * (t0 - (cpuTerrainH[i - gridRes] + cpuDepthA[i - gridRes]))) : 0f;
                float fT = z < gridRes - 1 ? Mathf.Max(0f, cpuFluxT[i] * damp + accel * (t0 - (cpuTerrainH[i + gridRes] + cpuDepthA[i + gridRes]))) : 0f;

                float outVol = (fL + fR + fB + fT) * dt;
                float avail = d0 * area;
                if (outVol > 1e-7f && outVol > avail)
                {
                    float k = avail / outVol;
                    fL *= k; fR *= k; fB *= k; fT *= k;
                }
                cpuFluxL[i] = fL; cpuFluxR[i] = fR; cpuFluxB[i] = fB; cpuFluxT[i] = fT;
            }

            // 3. 更新水深、流速与打包
            double vol = 0;
            float maxD = 0f;
            for (int z = 0; z < gridRes; z++)
            for (int x = 0; x < gridRes; x++)
            {
                int i = z * gridRes + x;
                float inL = x > 0 ? cpuFluxR[i - 1] : 0f;
                float inR = x < gridRes - 1 ? cpuFluxL[i + 1] : 0f;
                float inB = z > 0 ? cpuFluxT[i - gridRes] : 0f;
                float inT = z < gridRes - 1 ? cpuFluxB[i + gridRes] : 0f;
                float net = (inL + inR + inB + inT) - (cpuFluxL[i] + cpuFluxR[i] + cpuFluxB[i] + cpuFluxT[i]);
                float dOld = cpuDepthA[i];
                float dNew = Mathf.Max(0f, dOld + net * dt / area);

                float avgD = Mathf.Max(0.004f, 0.5f * (dOld + dNew));
                float vx = Mathf.Clamp(0.5f * ((inL - cpuFluxL[i]) + (cpuFluxR[i] - inR)) / (cellSize * avgD), -4f, 4f);
                float vz = Mathf.Clamp(0.5f * ((inB - cpuFluxB[i]) + (cpuFluxT[i] - inT)) / (cellSize * avgD), -4f, 4f);

                float infil = DisableEvapAndInfiltrationForTest ? 0f : cpuInfil[i] * dt;
                float evap = DisableEvapAndInfiltrationForTest ? 0f : evapRate * (1f - cpuShelter[i] * 0.55f) * dt;
                dNew = Mathf.Max(0f, dNew - (infil + evap));
                cpuDepthB[i] = dNew;
                cpuVx[i] = vx;
                cpuVz[i] = vz;

                float w = dNew > 0.0012f ? 1f : Mathf.Clamp01(cpuWet[i] - evapRate * 0.65f * dt);
                if (cpuShelter[i] < 0.5f && rainRate > 1e-5f) w = Mathf.Max(w, Mathf.Clamp01(cpuWet[i] + rainRate * 25f * dt));
                cpuWet[i] = w;

                cpuPackedPixels[i] = new Color(dNew, Mathf.Clamp01(vx * 0.125f + 0.5f), Mathf.Clamp01(vz * 0.125f + 0.5f), w);
                vol += dNew * area;
                if (dNew > maxD) maxD = dNew;
            }
            Array.Copy(cpuDepthB, cpuDepthA, cpuDepthA.Length);
            TotalWaterVolumeM3 = (float)vol;
            MaxDepthM = maxD;

            cpuPackedTex.SetPixels(cpuPackedPixels);
            cpuPackedTex.Apply(false, false);
        }

        void RecomputeCpuSummary()
        {
            double vol = 0;
            float maxD = 0f;
            float area = cellSize * cellSize;
            for (int i = 0; i < cpuDepthA.Length; i++)
            {
                vol += cpuDepthA[i] * area;
                if (cpuDepthA[i] > maxD) maxD = cpuDepthA[i];
            }
            TotalWaterVolumeM3 = (float)vol;
            MaxDepthM = maxD;
        }

        void PushShaderGlobals()
        {
            Texture tex = usingGpu ? (Texture)packedOutRT : cpuPackedTex;
            if (tex == null) return;
            Shader.SetGlobalTexture(ShaderWaterMapId, tex);
            if (drainMaskTex != null) Shader.SetGlobalTexture(ShaderDrainMaskId, drainMaskTex);
            Shader.SetGlobalVector(ShaderWaterRectId, new Vector4(originCellX * cellSize, originCellZ * cellSize, 1f / worldSpan, 1f / worldSpan));
            Shader.SetGlobalFloat(ShaderWaterOnId, 1f);
        }
    }
}
