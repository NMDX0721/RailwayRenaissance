using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RailwayRenaissance.Cab;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// 动态天气、GPU/CPU 浅水物理、积雪足迹、实用雨伞与 NF-5K 列车联动多帧实景验收入口：
    /// RailwayRenaissance.World.EditorTools.WufengWeatherWaterReview.Batch
    /// </summary>
    [InitializeOnLoad]
    public static class WufengWeatherWaterReview
    {
        const string PendingKey = "WufengWeatherWaterReview.Pending";
        const string OutputDir = "tools/world_review/weather_water_v1";
        const string ScenePath = "Assets/Scenes/WufengCorridor_V1.unity";

        static readonly List<string> errors = new();
        static readonly List<string> report = new();
        static double deadline;
        static int step, waitFrames;
        static bool hookInstalled;

        static WufengCorridorTrainBridge bridge;
        static CorridorWeatherController weather;
        static CorridorSurfaceWaterSim water;
        static CorridorSnowTrailSim snowTrail;
        static CorridorUmbrella umbrella;
        static CabSimulationDriver driver;
        static CabWindshieldWeather wiper;
        static CorridorTerrainStreamer streamer;
        static Camera cam;
        static Vector3 outdoorSpot;
        static float volBefore;
        static int readbackTarget = -1, readbackWaitFrames;

        static WufengWeatherWaterReview()
        {
            if (SessionState.GetBool(PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += PlayUpdate;
            }
        }

        public static void Batch()
        {
            try
            {
                Directory.CreateDirectory(OutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, true);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_WATER_REVIEW_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        static void InstallLogHook()
        {
            if (hookInstalled) return;
            hookInstalled = true;
            errors.Clear();
            Application.logMessageReceived += (cond, trace, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    errors.Add($"[{type}] {cond}");
            };
        }

        static void Require(bool cond, string msg)
        {
            if (!cond) throw new InvalidOperationException(msg);
        }

        static float GroundY(float x, float z, float fallback)
        {
            if (streamer != null && streamer.TrySampleHeight(new Vector3(x, 0f, z), out float ty))
                return ty;
            return fallback;
        }

        static void AimCamera(Vector3 pos, Vector3 lookAt)
        {
            if (cam == null) return;
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, Vector3.up);
        }

        static void PlayUpdate()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for weather/water review");
                return;
            }
            if (waitFrames > 0)
            {
                waitFrames--;
                return;
            }

            try
            {
                switch (step)
                {
                    case 0:
                        bridge = UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
                        if (bridge == null) return;
                        weather = CorridorWeatherController.EnsureInScene();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        snowTrail = CorridorSnowTrailSim.EnsureInScene();
                        umbrella = CorridorUmbrella.EnsureInScene();
                        driver = UnityEngine.Object.FindAnyObjectByType<CabSimulationDriver>();
                        wiper = CabWindshieldWeather.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;

                        // 选在雾峰站西侧开阔草坡/站前空地（确保露天地表不被站棚遮挡）
                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);

                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);
                        CorridorWeatherController.LockForReview(WeatherPreset.Clear);
                        weather.StepSimulation(0.5f);
                        step = 1;
                        waitFrames = 12;
                        break;

                    case 1:
                        // 1. 晴朗室外基准 + 确认第三人称绝无第一人称手残留
                        Require(!CabHands.IsBodyActive, "Expected CabHands hidden during third-person outdoor walk");

                        // 2. 水物理质量守恒测试（关闭蒸发下渗）
                        water.DisableEvapAndInfiltrationForTest = true;
                        water.InjectWaterDisc(outdoorSpot + new Vector3(1.5f, 0f, 1.5f), 2.8f, 0.085f);
                        volBefore = water.TotalWaterVolumeM3;
                        Require(volBefore > 0.05f, $"Expected injected water volume > 0.05, got {volBefore}");
                        water.StepForReview(4.0f);
                        // GPU 后端的体积由异步回读更新：不能在同一回调里直接读，拆到下一个状态等最终步之后的回读
                        readbackTarget = -1;
                        readbackWaitFrames = 0;
                        step = 101;
                        break;

                    case 101:
                    {
                        if (readbackTarget < 0) readbackTarget = water.RequestReadbackNow();
                        if (readbackTarget < 0 || water.ReadbackSerial < readbackTarget)
                        {
                            if (++readbackWaitFrames > 600) Fail("Timeout waiting for the GPU water readback");
                            break;
                        }
                        float volAfter = water.TotalWaterVolumeM3;
                        float relErr = Mathf.Abs(volAfter - volBefore) / Mathf.Max(volBefore, 1e-5f);
                        Require(relErr < 0.05f, $"Water conservation error too high: before={volBefore:F4} after={volAfter:F4} err={relErr:P2}");
                        water.DisableEvapAndInfiltrationForTest = false;
                        water.ClearWaterForTest();
                        report.Add($"WATER_CONSERVATION_OK gpu={water.UsingGpu} before={volBefore:F3} after={volAfter:F3} err={relErr:P2}");

                        // 切到初雨点斑阶段（无人工倒水、清空测试残留水量）
                        CorridorWeatherController.LockForReview(WeatherPreset.LightRain);
                        weather.StepSimulation(0.8f);
                        AimCamera(outdoorSpot + new Vector3(-3.2f, 1.65f, -3.2f), outdoorSpot + new Vector3(0f, 0.1f, 0.5f));
                        step = 2;
                        waitFrames = 18;
                        break;
                    }

                    case 2:
                        AimCamera(outdoorSpot + new Vector3(-3.2f, 1.65f, -3.2f), outdoorSpot + new Vector3(0f, 0.1f, 0.5f));
                        CaptureShot("01_stage1_drizzle_spots.png");
                        report.Add($"STAGE1_DRIZZLE_OK wet={CorridorWeatherState.GlobalWetness:F2}");

                        // 3. 切中大雨积累：微地形低洼先聚小水洼 + 顺坡水痕
                        CorridorWeatherController.LockForReview(WeatherPreset.HeavyRain);
                        weather.StepSimulation(6.0f);
                        water.StepForReview(10.0f);
                        AimCamera(outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f), outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f));
                        step = 3;
                        waitFrames = 26;
                        break;

                    case 3:
                        AimCamera(outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f), outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f));
                        CaptureShot("02_stage2_rain_micro_puddles.png");

                        // 4. 暴雨持续汇聚（扩展低洼透明水洼 + 踩水冲量）
                        water.StepForReview(18.0f);
                        Vector3 puddleSpot = outdoorSpot + new Vector3(-0.5f, 0f, 2.2f);
                        water.InjectImpulse(puddleSpot, 0.55f, 1.5f);
                        CorridorFootstepFluidFX.Current?.PlayMessageSplashForTest(puddleSpot);
                        water.StepForReview(0.35f);
                        AimCamera(puddleSpot + new Vector3(-2.6f, 1.35f, -2.8f), puddleSpot);
                        step = 7;
                        waitFrames = 10;
                        break;

                    case 7:
                        Vector3 puddleLook = outdoorSpot + new Vector3(-0.5f, 0f, 2.2f);
                        AimCamera(puddleLook + new Vector3(-2.6f, 1.35f, -2.8f), puddleLook);
                        CaptureShot("03_stage3_heavy_rain_puddles.png");
                        report.Add($"HEAVY_RAIN_OK maxDepth={water.MaxDepthM:F4}m wet={CorridorWeatherState.GlobalWetness:F2}");

                        // 5. 暴雨中第三人称撑伞（验证遮蔽护盾 + 零第一人称手残留）
                        umbrella.SetOpen(false, instant: true);
                        float wetStart = CorridorWeatherState.CharacterWetness;
                        for (int i = 0; i < 10; i++) umbrella.StepExposureForReview(0.5f);
                        float wetExposed = CorridorWeatherState.CharacterWetness;
                        Require(wetExposed > wetStart + 0.01f, $"Expected exposed wetness to rise: start={wetStart:F3} exposed={wetExposed:F3}");

                        umbrella.SetOpen(true, instant: true);
                        Require(umbrella.IsOpen && CorridorWeatherState.UmbrellaOpen, "Expected umbrella to open");
                        float wetBeforeShield = CorridorWeatherState.CharacterWetness;
                        umbrella.StepExposureForReview(1.0f);
                        Require(CorridorWeatherState.CharacterWetness <= wetBeforeShield + 0.001f, "Expected umbrella to prevent wetness increase");
                        report.Add($"UMBRELLA_OK exposedWet={wetExposed:F3} shieldedWet={CorridorWeatherState.CharacterWetness:F3}");
                        step = 4;
                        waitFrames = 14;
                        break;

                    case 4:
                        Require(!CabHands.IsBodyActive, "Expected CabHands hidden when holding umbrella in 3P");
                        Vector3 actorPos = bridge.WalkingProtagonist != null ? bridge.WalkingProtagonist.transform.position : outdoorSpot;
                        Vector3 actorFwd = bridge.WalkingProtagonist != null ? bridge.WalkingProtagonist.transform.forward : Vector3.forward;
                        AimCamera(actorPos - actorFwd * 2.6f + Vector3.right * 1.15f + Vector3.up * 1.75f, actorPos + Vector3.up * 1.35f);
                        CaptureShot("04_umbrella_third_person.png");

                        // 6. 暴雪 + 踩踏一串清晰雪地脚印 + 降雪回填测试
                        umbrella.SetOpen(false, instant: true);
                        CorridorWeatherController.LockForReview(WeatherPreset.HeavySnow);
                        weather.StepSimulation(12.0f);
                        Vector3 sampleFp = actorPos;
                        for (int k = 0; k < 7; k++)
                        {
                            float side = (k % 2 == 0 ? -0.16f : 0.16f);
                            Vector3 fp = actorPos + actorFwd * (0.45f * k - 1.2f) + Vector3.right * side;
                            snowTrail.StampFootprint(fp, actorFwd, 0.18f, 0.30f, 0.96f, isSnow: true, wetBoot01: 0f);
                            if (k == 3) sampleFp = fp;
                        }
                        float indentBefore = snowTrail.SampleIndentAt(sampleFp);
                        Require(indentBefore > 0.6f, $"Expected snow footprint indent > 0.6, got {indentBefore}");
                        step = 5;
                        waitFrames = 24;
                        break;

                    case 5:
                        Vector3 snowActor = bridge.WalkingProtagonist != null ? bridge.WalkingProtagonist.transform.position : outdoorSpot;
                        Vector3 snowFwd = bridge.WalkingProtagonist != null ? bridge.WalkingProtagonist.transform.forward : Vector3.forward;
                        Vector3 checkFp = snowActor + snowFwd * (0.45f * 3 - 1.2f) + Vector3.right * 0.16f;
                        AimCamera(snowActor - snowFwd * 3.2f + Vector3.right * 1.4f + Vector3.up * 2.15f, snowActor + snowFwd * 0.4f + Vector3.up * 0.25f);
                        CaptureShot("05_heavy_snow_footprints.png");

                        snowTrail.StepRefillForReview(25.0f);
                        float indentAfter = snowTrail.SampleIndentAt(checkFp);
                        Require(indentAfter < 0.6f, $"Expected snow refill to reduce indent, got {indentAfter:F2}");
                        report.Add($"SNOW_TRAIL_OK afterRefill={indentAfter:F2}");

                        // 7. 细雨湿轨陷阱 + 驾驶室前挡雨滴与极坐标刮雨器
                        CorridorWeatherController.LockForReview(WeatherPreset.LightRain);
                        weather.StepSimulation(4.0f);
                        float lightRainGrip = CorridorWeatherState.RailGripMultiplier;
                        Require(lightRainGrip < 0.52f, $"Expected wet rail phenomenon grip < 0.52, got {lightRainGrip:F2}");
                        if (driver != null)
                        {
                            driver.Advance(0.05);
                            Require(driver.Input.RailGrip < 0.55, $"Expected CabSimulationDriver RailGrip < 0.55, got {driver.Input.RailGrip:F2}");
                        }
                        if (wiper != null) wiper.Mode = WiperMode.Fast;
                        bridge.StepOnTrain(0);
                        step = 6;
                        waitFrames = 18;
                        break;

                    case 6:
                        CaptureShot("06_cab_windshield_wiper.png");
                        report.Add($"CAB_LINK_OK lightRainGrip={CorridorWeatherState.RailGripMultiplier:F2} wiperAngle={(wiper != null ? wiper.CurrentWiperAngleRad : 0f):F2}");

                        Require(errors.Count == 0, $"Console errors recorded: {string.Join(" | ", errors)}");
                        report.Add("WUFENG_WEATHER_WATER_REVIEW_OK");
                        File.WriteAllLines(Path.Combine(OutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(PendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static float indentBeforeForReport(CorridorSnowTrailSim sim, Vector3 p, float fallback) => fallback;

        static void CaptureShot(string filename)
        {
            if (cam == null) return;
            if (CorridorWeatherState.GlobalWetness > 0.12f || (water != null && water.MaxDepthM > 0.001f))
                CorridorWaterReflection.Current?.RenderNowForReview();
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(OutputDir, filename), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        static void Fail(string msg)
        {
            Debug.LogError("WUFENG_WEATHER_WATER_REVIEW_FAIL: " + msg);
            SessionState.SetBool(PendingKey, false);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(1);
        }
    }
}
