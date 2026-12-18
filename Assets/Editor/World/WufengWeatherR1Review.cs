using System;
using System.Collections.Generic;
using System.IO;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RailwayRenaissance.Editor.World
{
    [InitializeOnLoad]
    public static class WufengWeatherR1Review
    {
        const string PendingKey = "WufengWeatherR1Review.Pending";
        const string DiagPendingKey = "WufengWeatherR1Review.DiagPending";
        const string R13PendingKey = "WufengWeatherR1Review.R13Pending";
        const string R131PendingKey = "WufengWeatherR1Review.R131Pending";
        const string R132aPendingKey = "WufengWeatherR1Review.R132aPending";
        const string R133aPendingKey = "WufengWeatherR1Review.R133aPending";
        const string R133b1PendingKey = "WufengWeatherR1Review.R133b1Pending";
        const string R133b11PendingKey = "WufengWeatherR1Review.R133b11Pending";
        const string R133b12PendingKey = "WufengWeatherR1Review.R133b12Pending";
        const string R133b13PendingKey = "WufengWeatherR1Review.R133b13Pending";
        const string R133b2aPendingKey = "WufengWeatherR1Review.R133b2aPending";
        const string R133b2b1PendingKey = "WufengWeatherR1Review.R133b2b1Pending";
        const string R133b2b2PendingKey = "WufengWeatherR1Review.R133b2b2Pending";
        const string R133b2b3PendingKey = "WufengWeatherR1Review.R133b2b3Pending";
        const string OutputDir = "tools/world_review/r1_sky_lighting";
        const string DiagOutputDir = "tools/world_review/r121_diag";
        const string R13OutputDir = "tools/world_review/r13_sun_optics";
        const string R131OutputDir = "tools/world_review/r131_diag";
        const string R132aOutputDir = "tools/world_review/r132a_trace";
        const string R133aOutputDir = "tools/world_review/r133a_diag";
        const string R133b1OutputDir = "tools/world_review/r133b1_clouds";
        const string R133b11OutputDir = "tools/world_review/r133b11_clouds";
        const string R133b12OutputDir = "tools/world_review/r133b12_proto";
        const string R133b13OutputDir = "tools/world_review/r133b13_composition";
        const string R133b2aOutputDir = "tools/world_review/r133b2a_occlusion";
        const string R133b2b1OutputDir = "tools/world_review/r133b2b1_scattering";
        const string R133b2b2OutputDir = "tools/world_review/r133b2b2_atmo_scatter";
        const string R133b2b3OutputDir = "tools/world_review/r133b2b3_aerial";
        const string ScenePath = "Assets/Scenes/WufengCorridor_V1.unity";

        static readonly List<string> errors = new();
        static readonly List<string> report = new();
        static double deadline;
        static int step, waitFrames;
        static bool hookInstalled;

        static WufengCorridorTrainBridge bridge;
        static CorridorWeatherController weather;
        static CorridorAtmosphereController atmo;
        static CorridorSurfaceWaterSim water;
        static CorridorTerrainStreamer streamer;
        static Camera cam;
        static Vector3 outdoorSpot;
        static Vector3 fixedCamPos;
        static Vector3 fixedCamLook;
        static float fixedFov;

        static WufengWeatherR1Review()
        {
            if (SessionState.GetBool(PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += PlayUpdate;
            }
            else if (SessionState.GetBool(DiagPendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += DiagUpdate;
            }
            else if (SessionState.GetBool(R13PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R13Update;
            }
            else if (SessionState.GetBool(R131PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R131Update;
            }
            else if (SessionState.GetBool(R132aPendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R132aUpdate;
            }
            else if (SessionState.GetBool(R133aPendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R133aUpdate;
            }
            else if (SessionState.GetBool(R133b1PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R133b1Update;
            }
            else if (SessionState.GetBool(R133b11PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R133b11Update;
            }
            else if (SessionState.GetBool(R133b12PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R133b12Update;
            }
            else if (SessionState.GetBool(R133b13PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R133b13Update;
            }
            else if (SessionState.GetBool(R133b2aPendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R133b2aUpdate;
            }
            else if (SessionState.GetBool(R133b2b1PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R133b2b1Update;
            }
            else if (SessionState.GetBool(R133b2b2PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R133b2b2Update;
            }
            else if (SessionState.GetBool(R133b2b3PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 180.0;
                InstallLogHook();
                EditorApplication.update += R133b2b3Update;
            }
        }

        public static void Batch()
        {
            try
            {
                Directory.CreateDirectory(OutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, true);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R1_REVIEW_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void DiagnoseR121()
        {
            try
            {
                Directory.CreateDirectory(DiagOutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, true);
                SessionState.SetBool(R13PendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R121_DIAG_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void ReviewR13()
        {
            try
            {
                Directory.CreateDirectory(R13OutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, true);
                SessionState.SetBool(R131PendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R13_REVIEW_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void DiagnoseR131()
        {
            try
            {
                Directory.CreateDirectory(R131OutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                SessionState.SetBool(R131PendingKey, true);
                SessionState.SetBool(R132aPendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R131_DIAG_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void DiagnoseR132a()
        {
            try
            {
                Directory.CreateDirectory(R132aOutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                SessionState.SetBool(R131PendingKey, false);
                SessionState.SetBool(R132aPendingKey, true);
                SessionState.SetBool(R133aPendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R132A_DIAG_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void DiagnoseR133a()
        {
            try
            {
                Directory.CreateDirectory(R133aOutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                SessionState.SetBool(R131PendingKey, false);
                SessionState.SetBool(R132aPendingKey, false);
                SessionState.SetBool(R133aPendingKey, true);
                SessionState.SetBool(R133b1PendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R133A_DIAG_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void ReviewR133b1()
        {
            try
            {
                Directory.CreateDirectory(R133b1OutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                SessionState.SetBool(R131PendingKey, false);
                SessionState.SetBool(R132aPendingKey, false);
                SessionState.SetBool(R133aPendingKey, false);
                SessionState.SetBool(R133b1PendingKey, true);
                SessionState.SetBool(R133b11PendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R133B1_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void ReviewR133b11()
        {
            try
            {
                Directory.CreateDirectory(R133b11OutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                SessionState.SetBool(R131PendingKey, false);
                SessionState.SetBool(R132aPendingKey, false);
                SessionState.SetBool(R133aPendingKey, false);
                SessionState.SetBool(R133b1PendingKey, false);
                SessionState.SetBool(R133b11PendingKey, true);
                SessionState.SetBool(R133b12PendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R133B11_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        static void EnsureStormTextureImportSettings()
        {
            string[] paths = {
                "Assets/Resources/Sky/WF_StormCloudPanorama.png",
                "Assets/Resources/Sky/WF_StormCloudLayers.png"
            };
            foreach (var p in paths)
            {
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                bool dirty = false;
                if (imp.sRGBTexture) { imp.sRGBTexture = false; dirty = true; }
                if (imp.wrapModeU != TextureWrapMode.Repeat) { imp.wrapModeU = TextureWrapMode.Repeat; dirty = true; }
                if (imp.wrapModeV != TextureWrapMode.Clamp) { imp.wrapModeV = TextureWrapMode.Clamp; dirty = true; }
                if (imp.filterMode != FilterMode.Bilinear) { imp.filterMode = FilterMode.Bilinear; dirty = true; }
                if (imp.maxTextureSize != 4096) { imp.maxTextureSize = 4096; dirty = true; }
                if (imp.alphaIsTransparency) { imp.alphaIsTransparency = false; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
        }

        public static void ReviewR133b12()
        {
            try
            {
                EnsureStormTextureImportSettings();
                Directory.CreateDirectory(R133b12OutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                SessionState.SetBool(R131PendingKey, false);
                SessionState.SetBool(R132aPendingKey, false);
                SessionState.SetBool(R133aPendingKey, false);
                SessionState.SetBool(R133b1PendingKey, false);
                SessionState.SetBool(R133b11PendingKey, false);
                SessionState.SetBool(R133b12PendingKey, true);
                SessionState.SetBool(R133b13PendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R133B12_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void ReviewR133b13()
        {
            try
            {
                EnsureStormTextureImportSettings();
                Directory.CreateDirectory(R133b13OutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                SessionState.SetBool(R131PendingKey, false);
                SessionState.SetBool(R132aPendingKey, false);
                SessionState.SetBool(R133aPendingKey, false);
                SessionState.SetBool(R133b1PendingKey, false);
                SessionState.SetBool(R133b11PendingKey, false);
                SessionState.SetBool(R133b12PendingKey, false);
                SessionState.SetBool(R133b13PendingKey, true);
                SessionState.SetBool(R133b2aPendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R133B13_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void ReviewR133b2a()
        {
            try
            {
                EnsureStormTextureImportSettings();
                Directory.CreateDirectory(R133b2aOutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                SessionState.SetBool(R131PendingKey, false);
                SessionState.SetBool(R132aPendingKey, false);
                SessionState.SetBool(R133aPendingKey, false);
                SessionState.SetBool(R133b1PendingKey, false);
                SessionState.SetBool(R133b11PendingKey, false);
                SessionState.SetBool(R133b12PendingKey, false);
                SessionState.SetBool(R133b13PendingKey, false);
                SessionState.SetBool(R133b2aPendingKey, true);
                SessionState.SetBool(R133b2b1PendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R133B2A_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void ReviewR133b2b1()
        {
            try
            {
                EnsureStormTextureImportSettings();
                Directory.CreateDirectory(R133b2b1OutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                SessionState.SetBool(R131PendingKey, false);
                SessionState.SetBool(R132aPendingKey, false);
                SessionState.SetBool(R133aPendingKey, false);
                SessionState.SetBool(R133b1PendingKey, false);
                SessionState.SetBool(R133b11PendingKey, false);
                SessionState.SetBool(R133b12PendingKey, false);
                SessionState.SetBool(R133b13PendingKey, false);
                SessionState.SetBool(R133b2aPendingKey, false);
                SessionState.SetBool(R133b2b1PendingKey, true);
                SessionState.SetBool(R133b2b2PendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R133B2B1_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void ReviewR133b2b2()
        {
            try
            {
                EnsureStormTextureImportSettings();
                Directory.CreateDirectory(R133b2b2OutputDir);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                SessionState.SetBool(R131PendingKey, false);
                SessionState.SetBool(R132aPendingKey, false);
                SessionState.SetBool(R133aPendingKey, false);
                SessionState.SetBool(R133b1PendingKey, false);
                SessionState.SetBool(R133b11PendingKey, false);
                SessionState.SetBool(R133b12PendingKey, false);
                SessionState.SetBool(R133b13PendingKey, false);
                SessionState.SetBool(R133b2aPendingKey, false);
                SessionState.SetBool(R133b2b1PendingKey, false);
                SessionState.SetBool(R133b2b2PendingKey, true);
                SessionState.SetBool(R133b2b3PendingKey, false);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R133B2B2_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void ReviewR133b2b3()
        {
            try
            {
                EnsureStormTextureImportSettings();
                Directory.CreateDirectory(R133b2b3OutputDir);
                Directory.CreateDirectory(Path.Combine(R133b2b3OutputDir, "rot_frames"));
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(DiagPendingKey, false);
                SessionState.SetBool(R13PendingKey, false);
                SessionState.SetBool(R131PendingKey, false);
                SessionState.SetBool(R132aPendingKey, false);
                SessionState.SetBool(R133aPendingKey, false);
                SessionState.SetBool(R133b1PendingKey, false);
                SessionState.SetBool(R133b11PendingKey, false);
                SessionState.SetBool(R133b12PendingKey, false);
                SessionState.SetBool(R133b13PendingKey, false);
                SessionState.SetBool(R133b2aPendingKey, false);
                SessionState.SetBool(R133b2b1PendingKey, false);
                SessionState.SetBool(R133b2b2PendingKey, false);
                SessionState.SetBool(R133b2b3PendingKey, true);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 180.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WEATHER_R133B2B3_FAIL: " + e);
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

        static void LockCameraFrame()
        {
            if (cam == null) return;
            cam.fieldOfView = fixedFov;
            cam.transform.position = fixedCamPos;
            cam.transform.LookAt(fixedCamLook, Vector3.up);
        }

        static void PlayUpdate()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1 weather review");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedCamPos = outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f);
                        fixedCamLook = outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f);
                        fixedFov = cam.fieldOfView;

                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(15.2f);
                        }

                        // 固定一次基准地面水膜，确保 R1 仅对比天空与光照差异
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        LockCameraFrame();
                        step = 1;
                        waitFrames = 14;
                        break;

                    case 1:
                    {
                        LockCameraFrame();
                        var m = CaptureShot("R1_01_overcast_light_rain.png");
                        report.Add($"R1_01_OK cov={CorridorWeatherState.CloudCover:F2} thick={CorridorWeatherState.CloudThickness:F2} sunVis={CorridorWeatherState.SunVisibility:F2} sunI={(RenderSettings.sun != null ? RenderSettings.sun.intensity : 0f):F2} luma(full={m.full:F1},upper={m.upper:F1},gndMean={m.gndMean:F1},gndMed={m.gndMed:F1},gndP10={m.gndP10:F1},pctLt16={m.pctLt16:F1}%)");

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.MountainContinuousRain);
                        atmo?.ApplyTime(15.2f);
                        LockCameraFrame();
                        step = 2;
                        waitFrames = 14;
                        break;
                    }

                    case 2:
                    {
                        LockCameraFrame();
                        var m = CaptureShot("R1_02_mountain_continuous_rain.png");
                        report.Add($"R1_02_OK cov={CorridorWeatherState.CloudCover:F2} thick={CorridorWeatherState.CloudThickness:F2} sunVis={CorridorWeatherState.SunVisibility:F2} sunI={(RenderSettings.sun != null ? RenderSettings.sun.intensity : 0f):F2} luma(full={m.full:F1},upper={m.upper:F1},gndMean={m.gndMean:F1},gndMed={m.gndMed:F1},gndP10={m.gndP10:F1},pctLt16={m.pctLt16:F1}%)");

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(15.2f);
                        LockCameraFrame();
                        step = 3;
                        waitFrames = 14;
                        break;
                    }

                    case 3:
                    {
                        LockCameraFrame();
                        var m = CaptureShot("R1_03_sunshower.png");
                        report.Add($"R1_03_OK cov={CorridorWeatherState.CloudCover:F2} thick={CorridorWeatherState.CloudThickness:F2} sunVis={CorridorWeatherState.SunVisibility:F2} sunI={(RenderSettings.sun != null ? RenderSettings.sun.intensity : 0f):F2} luma(full={m.full:F1},upper={m.upper:F1},gndMean={m.gndMean:F1},gndMed={m.gndMed:F1},gndP10={m.gndP10:F1},pctLt16={m.pctLt16:F1}%)");

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.PostRainClearing);
                        atmo?.ApplyTime(15.2f);
                        LockCameraFrame();
                        step = 4;
                        waitFrames = 50;
                        break;
                    }

                    case 4:
                    {
                        LockCameraFrame();
                        var m = CaptureShot("R1_04_post_rain_clearing.png");
                        report.Add($"R1_04_OK cov={CorridorWeatherState.CloudCover:F2} thick={CorridorWeatherState.CloudThickness:F2} sunVis={CorridorWeatherState.SunVisibility:F2} sunI={(RenderSettings.sun != null ? RenderSettings.sun.intensity : 0f):F2} luma(full={m.full:F1},upper={m.upper:F1},gndMean={m.gndMean:F1},gndMed={m.gndMed:F1},gndP10={m.gndP10:F1},pctLt16={m.pctLt16:F1}%)");

                        Require(errors.Count == 0, $"Console errors recorded: {string.Join(" | ", errors)}");
                        report.Add("WUFENG_WEATHER_R1_REVIEW_OK");
                        File.WriteAllLines(Path.Combine(OutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(PendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static (float full, float upper, float gndMean, float gndMed, float gndP10, float pctLt16) CaptureShot(string filename)
        {
            if (cam == null) return (0f, 0f, 0f, 0f, 0f, 0f);
            CorridorWaterReflection.Current?.RenderNowForReview();
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            var px = tex.GetPixels32();
            double sumFull = 0, sumUpper = 0, sumGround = 0;
            int countFull = px.Length, countUpper = 0, countGround = 1280 * 360, countLt16 = 0;
            var gndVals = new float[countGround];
            int gi = 0;
            for (int y = 0; y < 720; y++)
            {
                int row = y * 1280;
                for (int x = 0; x < 1280; x++)
                {
                    var c = px[row + x];
                    double l = 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
                    sumFull += l;
                    if (y >= 540) { sumUpper += l; countUpper++; }
                    else if (y < 360)
                    {
                        sumGround += l;
                        gndVals[gi++] = (float)l;
                        if (l < 16.0) countLt16++;
                    }
                }
            }
            Array.Sort(gndVals, 0, gi);
            float gndMed = gi > 0 ? gndVals[gi / 2] : 0f;
            float gndP10 = gi > 0 ? gndVals[(int)(gi * 0.10f)] : 0f;
            float pctLt16 = gi > 0 ? (countLt16 * 100f / gi) : 0f;
            File.WriteAllBytes(Path.Combine(OutputDir, filename), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return ((float)(sumFull / countFull), (float)(sumUpper / Math.Max(1, countUpper)), (float)(sumGround / Math.Max(1, gi)), gndMed, gndP10, pctLt16);
        }

        static void DiagUpdate()
        {
            if (!SessionState.GetBool(DiagPendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.2.1 diag");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedCamPos = outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f);
                        fixedCamLook = outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f);
                        fixedFov = cam.fieldOfView;

                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(15.2f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(15.2f);
                        LockCameraFrame();
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        LockCameraFrame();
                        CaptureDiagShot("00_baseline.png", null);

                        CaptureDiagShot("A_no_cloud_shadow.png", () => Shader.SetGlobalFloat("_WufengCloudShadow", 0f));
                        atmo?.ApplyTime(15.2f);

                        var fx = UnityEngine.Object.FindAnyObjectByType<CorridorPrecipitationFX>();
                        var mistTf = fx != null ? fx.transform.Find("RainMist") : null;
                        bool prevFog = RenderSettings.fog;
                        CaptureDiagShot("B_no_rain_mist.png", () =>
                        {
                            if (mistTf != null) mistTf.gameObject.SetActive(false);
                            RenderSettings.fog = false;
                        });
                        if (mistTf != null) mistTf.gameObject.SetActive(true);
                        RenderSettings.fog = prevFog;

                        float prevWater = Shader.GetGlobalFloat("_WufengWaterSimOn");
                        CaptureDiagShot("C_no_water_sim.png", () => Shader.SetGlobalFloat("_WufengWaterSimOn", 0f));
                        Shader.SetGlobalFloat("_WufengWaterSimOn", prevWater);

                        float prevRefl = Shader.GetGlobalFloat("_WufengPlanarReflOn");
                        CaptureDiagShot("D_no_planar_refl.png", () => Shader.SetGlobalFloat("_WufengPlanarReflOn", 0f));
                        Shader.SetGlobalFloat("_WufengPlanarReflOn", prevRefl);

                        CaptureDiagShot("E_cam_shifted.png", () =>
                        {
                            cam.fieldOfView = fixedFov;
                            cam.transform.position = fixedCamPos + new Vector3(0.6f, 0.35f, 0.4f);
                            cam.transform.LookAt(fixedCamLook, Vector3.up);
                        });
                        LockCameraFrame();

                        report.Add("WUFENG_WEATHER_R121_DIAG_OK");
                        File.WriteAllLines(Path.Combine(DiagOutputDir, "diag_report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(DiagPendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void CaptureDiagShot(string filename, Action beforeRender)
        {
            if (cam == null) return;
            CorridorWaterReflection.Current?.RenderNowForReview();
            beforeRender?.Invoke();
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            var px = tex.GetPixels32();

            // ROI: bottom-left x in [0..360), screen top-down y in [650..715) => Unity bottom-up y in [5..70)
            double[] rowMean = new double[72];
            for (int y = 4; y <= 70; y++)
            {
                double sum = 0;
                int row = y * 1280;
                for (int x = 0; x < 360; x++)
                {
                    var c = px[row + x];
                    sum += 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
                }
                rowMean[y] = sum / 360.0;
            }
            double maxGrad = 0;
            int maxGradScreenY = -1;
            for (int y = 5; y <= 70; y++)
            {
                double g = Math.Abs(rowMean[y] - rowMean[y - 1]);
                if (g > maxGrad)
                {
                    maxGrad = g;
                    maxGradScreenY = 719 - y;
                }
            }

            File.WriteAllBytes(Path.Combine(DiagOutputDir, filename), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            report.Add($"{filename} roiMaxVertGrad={maxGrad:F3} atScreenY={maxGradScreenY}");
        }

        static void R13Update()
        {
            if (!SessionState.GetBool(R13PendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3 review");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedCamPos = outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f);
                        fixedCamLook = outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f);
                        fixedFov = cam.fieldOfView;

                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(16.3f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(16.3f);

                        AimR13Angle(0f, 10f);
                        step = 1;
                        waitFrames = 18;
                        break;

                    case 1:
                    {
                        Vector3 sunPosDir = VerifySunDirectionConsistency();
                        AimR13Angle(0f, 10f);
                        CaptureR13Shot("R13_01_toward_sun.png", sunPosDir);

                        AimR13Angle(90f, 4f);
                        step = 2;
                        waitFrames = 8;
                        break;
                    }

                    case 2:
                    {
                        Vector3 sunPosDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 4f);
                        CaptureR13Shot("R13_02_side_sun.png", sunPosDir);

                        AimR13Angle(180f, -4f);
                        step = 3;
                        waitFrames = 8;
                        break;
                    }

                    case 3:
                    {
                        Vector3 sunPosDir = VerifySunDirectionConsistency();
                        AimR13Angle(180f, -4f);
                        CaptureR13Shot("R13_03_away_sun.png", sunPosDir);

                        atmo?.ApplyTime(15.2f);
                        LockCameraFrame();
                        step = 4;
                        waitFrames = 10;
                        break;
                    }

                    case 4:
                    {
                        Vector3 sunPosDir = VerifySunDirectionConsistency();
                        LockCameraFrame();
                        CaptureR13Shot("R13_04_fixed_r1_frame.png", sunPosDir);

                        Require(errors.Count == 0, $"Console errors recorded: {string.Join(" | ", errors)}");
                        report.Add("WUFENG_WEATHER_R13_REVIEW_OK");
                        File.WriteAllLines(Path.Combine(R13OutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R13PendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static Vector3 VerifySunDirectionConsistency()
        {
            Require(RenderSettings.sun != null, "RenderSettings.sun is null");
            Vector3 lightToSun = -RenderSettings.sun.transform.forward.normalized;
            Vector4 globalSun = Shader.GetGlobalVector("_WufengSunDir");
            Vector3 globalDir = new Vector3(globalSun.x, globalSun.y, globalSun.z).normalized;
            float errGlobal = Vector3.Angle(lightToSun, globalDir);
            Require(errGlobal < 0.5f, $"Sun direction mismatch vs _WufengSunDir: {errGlobal:F3} deg");
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_SunDir"))
            {
                Vector4 skySun = RenderSettings.skybox.GetVector("_SunDir");
                Vector3 skyDir = new Vector3(skySun.x, skySun.y, skySun.z).normalized;
                float errSky = Vector3.Angle(lightToSun, skyDir);
                Require(errSky < 0.5f, $"Sun direction mismatch vs skybox _SunDir: {errSky:F3} deg");
            }
            return lightToSun;
        }

        static void AimR13Angle(float yawOffsetDeg, float pitchDeg)
        {
            if (cam == null || RenderSettings.sun == null) return;
            Vector3 sunDir = -RenderSettings.sun.transform.forward.normalized;
            Vector3 horz = new Vector3(sunDir.x, 0f, sunDir.z).normalized;
            Vector3 rotatedHorz = (Quaternion.AngleAxis(yawOffsetDeg, Vector3.up) * horz).normalized;
            Vector3 camPos = outdoorSpot + new Vector3(0f, 1.55f, 0f);
            Vector3 lookDir = (rotatedHorz * Mathf.Cos(pitchDeg * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(pitchDeg * Mathf.Deg2Rad)).normalized;
            cam.fieldOfView = fixedFov;
            cam.transform.position = camPos;
            cam.transform.LookAt(camPos + lookDir * 25f, Vector3.up);
        }

        static void CaptureR13Shot(string filename, Vector3 sunPosDir)
        {
            if (cam == null) return;
            CorridorWaterReflection.Current?.RenderNowForReview();
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            var wStats = ComputeWhiteStats(tex);
            File.WriteAllBytes(Path.Combine(R13OutputDir, filename), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            float dotSun = Vector3.Dot(cam.transform.forward.normalized, sunPosDir);
            float alt = atmo != null ? atmo.SunElevationDeg : 0f;
            float az = atmo != null ? atmo.SunAzimuthDeg : 0f;
            report.Add($"{filename} alt={alt:F1} az={az:F1} dotCamSun={dotSun:F3} sunI={RenderSettings.sun.intensity:F2} whiteFull={wStats.whiteFull:F2}% whiteTop33={wStats.whiteTop33:F2}% whiteSunROI={wStats.whiteSunROI:F2}% pure255={wStats.pure255:F2}%");
        }

        static void R131Update()
        {
            if (!SessionState.GetBool(R131PendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3.1 diag");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedFov = cam.fieldOfView;
                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(16.3f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(16.3f);
                        AimR13Angle(0f, 10f);
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        AimR13Angle(0f, 10f);
                        CaptureR131Shot("A1_disc_only.png", new Vector4(1, 0, 0, 0), shaftsOn: false, bloomOn: false, postFxOn: true);
                        CaptureR131Shot("A2_disc_mie.png", new Vector4(1, 1, 0, 0), shaftsOn: false, bloomOn: false, postFxOn: true);
                        CaptureR131Shot("A3_disc_mie_trans.png", new Vector4(1, 1, 1, 0), shaftsOn: false, bloomOn: false, postFxOn: true);
                        CaptureR131Shot("A4_disc_mie_trans_silver.png", new Vector4(1, 1, 1, 1), shaftsOn: false, bloomOn: false, postFxOn: true);
                        CaptureR131Shot("A5_with_shafts.png", new Vector4(1, 1, 1, 1), shaftsOn: true, bloomOn: false, postFxOn: true);
                        CaptureR131Shot("A6_with_bloom.png", new Vector4(1, 1, 1, 1), shaftsOn: true, bloomOn: true, postFxOn: true);
                        CaptureR131Shot("A7_pre_tonemap.png", new Vector4(1, 1, 1, 1), shaftsOn: true, bloomOn: true, postFxOn: false);

                        Shader.SetGlobalVector("_WufengSkyDebugMask", Vector4.one);
                        report.Add("WUFENG_WEATHER_R131_DIAG_OK");
                        File.WriteAllLines(Path.Combine(R131OutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R131PendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void CaptureR131Shot(string filename, Vector4 debugMask, bool shaftsOn, bool bloomOn, bool postFxOn)
        {
            if (cam == null) return;
            var sunGlow = UnityEngine.Object.FindAnyObjectByType<WufengSunGlow>();
            bool prevGlowEnabled = sunGlow != null && sunGlow.enabled;
            if (sunGlow != null) sunGlow.enabled = shaftsOn;

            var volumes = UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None);
            var bloomStates = new List<(UnityEngine.Rendering.Universal.Bloom b, bool prevActive)>();
            foreach (var v in volumes)
            {
                if (v.sharedProfile != null && v.sharedProfile.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var b))
                {
                    bloomStates.Add((b, b.active));
                    b.active = bloomOn;
                }
            }

            var urpCam = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool prevPost = urpCam != null && urpCam.renderPostProcessing;
            if (urpCam != null) urpCam.renderPostProcessing = postFxOn;

            Shader.SetGlobalVector("_WufengSkyDebugMask", debugMask);
            CorridorWaterReflection.Current?.RenderNowForReview();

            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            var stats = ComputeWhiteStats(tex);
            File.WriteAllBytes(Path.Combine(R131OutputDir, filename), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            if (urpCam != null) urpCam.renderPostProcessing = prevPost;
            foreach (var (b, prevActive) in bloomStates) b.active = prevActive;
            if (sunGlow != null) sunGlow.enabled = prevGlowEnabled;
            Shader.SetGlobalVector("_WufengSkyDebugMask", Vector4.one);

            report.Add($"{filename} whiteFull={stats.whiteFull:F2}% whiteTop33={stats.whiteTop33:F2}% whiteSunROI={stats.whiteSunROI:F2}% pure255={stats.pure255:F2}%");
        }

        static (float whiteFull, float whiteTop33, float whiteSunROI, float pure255) ComputeWhiteStats(Texture2D tex)
        {
            var px = tex.GetPixels32();
            int nFull = px.Length, cFull = 0, cPure = 0;
            int nTop = 0, cTop = 0;
            int nROI = 0, cROI = 0;
            for (int y = 0; y < 720; y++)
            {
                int screenY = 719 - y;
                int row = y * 1280;
                for (int x = 0; x < 1280; x++)
                {
                    var p = px[row + x];
                    bool w250 = p.r >= 250 && p.g >= 250 && p.b >= 250;
                    bool w255 = p.r == 255 && p.g == 255 && p.b == 255;
                    if (w250) cFull++;
                    if (w255) cPure++;
                    if (screenY < 240) { nTop++; if (w250) cTop++; }
                    if (x >= 380 && x <= 900 && screenY <= 320) { nROI++; if (w250) cROI++; }
                }
            }
            return (cFull * 100f / nFull, cTop * 100f / Math.Max(1, nTop), cROI * 100f / Math.Max(1, nROI), cPure * 100f / nFull);
        }

        static void R132aUpdate()
        {
            if (!SessionState.GetBool(R132aPendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3.2a trace");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedFov = cam.fieldOfView;
                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(16.3f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(16.3f);
                        AimR13Angle(0f, 10f);
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        AimR13Angle(0f, 10f);
                        Vector3 sunPosDir = -RenderSettings.sun.transform.forward.normalized;
                        Vector3 sunScreen = cam.WorldToScreenPoint(cam.transform.position + sunPosDir * 100f);
                        float sx = sunScreen.x * (1280f / Mathf.Max(1, cam.pixelWidth));
                        float sy = sunScreen.y * (720f / Mathf.Max(1, cam.pixelHeight)); // Unity bottom-up pixel Y
                        report.Add($"SUN_PROJ screen=({sx:F1}, {719f - sy:F1})");

                        CaptureR132aStage("A1_sky_base.png", traceMode: 1, debugMask: new Vector4(0, 0, 0, 0), shaftsOn: false, bloomOn: false, sx: sx, sy: sy);
                        CaptureR132aStage("A2_disc_only.png", traceMode: 2, debugMask: new Vector4(1, 0, 0, 0), shaftsOn: false, bloomOn: false, sx: sx, sy: sy);
                        CaptureR132aStage("A3_inner_halo.png", traceMode: 3, debugMask: new Vector4(0, 1, 0, 0), shaftsOn: false, bloomOn: false, sx: sx, sy: sy);
                        CaptureR132aStage("A4_outer_halo.png", traceMode: 4, debugMask: new Vector4(0, 1, 0, 0), shaftsOn: false, bloomOn: false, sx: sx, sy: sy);
                        CaptureR132aStage("A5_sky_plus_halo.png", traceMode: 5, debugMask: new Vector4(1, 1, 0, 0), shaftsOn: false, bloomOn: false, sx: sx, sy: sy);
                        CaptureR132aStage("A6_with_clouds.png", traceMode: 0, debugMask: new Vector4(1, 1, 0, 0), shaftsOn: false, bloomOn: false, sx: sx, sy: sy);
                        CaptureR132aStage("A7_with_rim_scatter.png", traceMode: 0, debugMask: new Vector4(1, 1, 1, 1), shaftsOn: true, bloomOn: false, sx: sx, sy: sy);
                        CaptureR132aStage("A8_final_postfx.png", traceMode: 0, debugMask: new Vector4(1, 1, 1, 1), shaftsOn: true, bloomOn: true, sx: sx, sy: sy);

                        Shader.SetGlobalFloat("_WufengSkyTraceMode", 0f);
                        Shader.SetGlobalVector("_WufengSkyDebugMask", Vector4.one);
                        report.Add("WUFENG_WEATHER_R132A_TRACE_OK");
                        File.WriteAllLines(Path.Combine(R132aOutputDir, "trace_report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R132aPendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void CaptureR132aStage(string filename, int traceMode, Vector4 debugMask, bool shaftsOn, bool bloomOn, float sx, float sy)
        {
            if (cam == null) return;
            var sunGlow = UnityEngine.Object.FindAnyObjectByType<WufengSunGlow>();
            bool prevGlow = sunGlow != null && sunGlow.enabled;
            if (sunGlow != null) sunGlow.enabled = shaftsOn;

            var volumes = UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None);
            var bloomStates = new List<(UnityEngine.Rendering.Universal.Bloom b, bool prevActive)>();
            foreach (var v in volumes)
            {
                if (v.sharedProfile != null && v.sharedProfile.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var b))
                {
                    bloomStates.Add((b, b.active));
                    b.active = bloomOn;
                }
            }

            var urpCam = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool prevPost = urpCam != null && urpCam.renderPostProcessing;

            Shader.SetGlobalFloat("_WufengSkyTraceMode", traceMode);
            Shader.SetGlobalVector("_WufengSkyDebugMask", debugMask);
            CorridorWaterReflection.Current?.RenderNowForReview();

            // 1. Capture HDR Linear (Pre-Tonemap)
            if (urpCam != null) urpCam.renderPostProcessing = false;
            var hdrRt = new RenderTexture(1280, 720, 24, RenderTextureFormat.DefaultHDR);
            var prevTarget = cam.targetTexture;
            cam.targetTexture = hdrRt;
            cam.Render();
            RenderTexture.active = hdrRt;
            var hdrTex = new Texture2D(1280, 720, TextureFormat.RGBAFloat, false, true);
            hdrTex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            hdrTex.Apply();
            string hdrRings = SampleRadialRingsHDR(hdrTex, sx, sy);
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(hdrTex);
            hdrRt.Release();
            UnityEngine.Object.DestroyImmediate(hdrRt);

            // 2. Capture Final Post-Tonemap sRGB
            if (urpCam != null) urpCam.renderPostProcessing = true;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            string srgbRings = SampleRadialRingsSRGB(tex, sx, sy);
            File.WriteAllBytes(Path.Combine(R132aOutputDir, filename), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prevTarget;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            if (urpCam != null) urpCam.renderPostProcessing = prevPost;
            foreach (var (b, prevActive) in bloomStates) b.active = prevActive;
            if (sunGlow != null) sunGlow.enabled = prevGlow;
            Shader.SetGlobalFloat("_WufengSkyTraceMode", 0f);
            Shader.SetGlobalVector("_WufengSkyDebugMask", Vector4.one);

            report.Add($"{filename} HDR=[{hdrRings}] | sRGB=[{srgbRings}]");
        }

        static string SampleRadialRingsHDR(Texture2D tex, float sx, float sy)
        {
            var px = tex.GetPixels();
            (float r0, float r1)[] bands = { (0f, 5f), (5f, 10f), (10f, 15f), (15f, 25f), (25f, 40f), (40f, 60f) };
            var parts = new List<string>();
            foreach (var (r0, r1) in bands)
            {
                var rs = new List<float>(); var gs = new List<float>(); var bs = new List<float>();
                int x0 = Mathf.Max(0, Mathf.FloorToInt(sx - r1)), x1 = Mathf.Min(1279, Mathf.CeilToInt(sx + r1));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(sy - r1)), y1 = Mathf.Min(719, Mathf.CeilToInt(sy + r1));
                for (int y = y0; y <= y1; y++)
                {
                    int row = y * 1280;
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = Mathf.Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy));
                        if (d >= r0 && d < r1)
                        {
                            var c = px[row + x];
                            rs.Add(c.r); gs.Add(c.g); bs.Add(c.b);
                        }
                    }
                }
                rs.Sort(); gs.Sort(); bs.Sort();
                int m = rs.Count / 2;
                parts.Add(rs.Count > 0 ? $"{r0:0}-{r1:0}:({rs[m]:F2},{gs[m]:F2},{bs[m]:F2})" : $"{r0:0}-{r1:0}:none");
            }
            return string.Join(" ", parts);
        }

        static string SampleRadialRingsSRGB(Texture2D tex, float sx, float sy)
        {
            var px = tex.GetPixels32();
            (float r0, float r1)[] bands = { (0f, 5f), (5f, 10f), (10f, 15f), (15f, 25f), (25f, 40f), (40f, 60f) };
            var parts = new List<string>();
            foreach (var (r0, r1) in bands)
            {
                var rs = new List<byte>(); var gs = new List<byte>(); var bs = new List<byte>();
                int x0 = Mathf.Max(0, Mathf.FloorToInt(sx - r1)), x1 = Mathf.Min(1279, Mathf.CeilToInt(sx + r1));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(sy - r1)), y1 = Mathf.Min(719, Mathf.CeilToInt(sy + r1));
                for (int y = y0; y <= y1; y++)
                {
                    int row = y * 1280;
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = Mathf.Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy));
                        if (d >= r0 && d < r1)
                        {
                            var c = px[row + x];
                            rs.Add(c.r); gs.Add(c.g); bs.Add(c.b);
                        }
                    }
                }
                rs.Sort(); gs.Sort(); bs.Sort();
                int m = rs.Count / 2;
                parts.Add(rs.Count > 0 ? $"{r0:0}-{r1:0}:#{rs[m]:X2}{gs[m]:X2}{bs[m]:X2}" : $"{r0:0}-{r1:0}:none");
            }
            return string.Join(" ", parts);
        }

        static void R133aUpdate()
        {
            if (!SessionState.GetBool(R133aPendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3.3-A diag");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedFov = cam.fieldOfView;
                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(16.3f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(16.3f);
                        AimR13Angle(0f, 10f);
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        AimR13Angle(0f, 10f);
                        float prevTimeScale = Time.timeScale;
                        Time.timeScale = 0f;
                        Shader.SetGlobalFloat("_WufengCloudClock", 0f);

                        var sun = RenderSettings.sun;
                        float baseSunInt = sun != null ? sun.intensity : 0.86f;
                        Color baseAmbSky = RenderSettings.ambientSkyColor;
                        Color baseAmbEq = RenderSettings.ambientEquatorColor;
                        Color baseAmbGnd = RenderSettings.ambientGroundColor;
                        float baseRefl = RenderSettings.reflectionIntensity;
                        float baseCloudShadow = Shader.GetGlobalFloat("_WufengCloudShadow");

                        var a1 = CaptureR133aShot("A1_no_direct_sun.png", () =>
                        {
                            if (sun != null) sun.intensity = 0f;
                            Shader.SetGlobalFloat("_WufengLightDiagMode", 1f);
                            WufengSunGlow.DisableShaftsForDiag = true;
                            Shader.SetGlobalVector("_WufengSkyDebugMask", Vector4.zero);
                        });
                        RestoreR133aState(sun, baseSunInt, baseAmbSky, baseAmbEq, baseAmbGnd, baseRefl, baseCloudShadow);

                        var a2 = CaptureR133aShot("A2_no_cloud_shadow.png", () =>
                        {
                            Shader.SetGlobalFloat("_WufengCloudShadow", 0f);
                        });
                        RestoreR133aState(sun, baseSunInt, baseAmbSky, baseAmbEq, baseAmbGnd, baseRefl, baseCloudShadow);

                        var a3 = CaptureR133aShot("A3_direct_sun_only.png", () =>
                        {
                            Shader.SetGlobalFloat("_WufengLightDiagMode", 3f);
                            RenderSettings.ambientSkyColor = Color.black;
                            RenderSettings.ambientEquatorColor = Color.black;
                            RenderSettings.ambientGroundColor = Color.black;
                            RenderSettings.reflectionIntensity = 0f;
                            WufengSunGlow.DisableShaftsForDiag = true;
                            Shader.SetGlobalFloat("_WufengSkyTraceMode", 2f);
                        });
                        RestoreR133aState(sun, baseSunInt, baseAmbSky, baseAmbEq, baseAmbGnd, baseRefl, baseCloudShadow);

                        var a4 = CaptureR133aShot("A4_diffuse_only.png", () =>
                        {
                            if (sun != null) sun.intensity = 0f;
                            Shader.SetGlobalFloat("_WufengLightDiagMode", 1f);
                            WufengSunGlow.DisableShaftsForDiag = true;
                            Shader.SetGlobalFloat("_WufengSkyTraceMode", 1f);
                        });
                        RestoreR133aState(sun, baseSunInt, baseAmbSky, baseAmbEq, baseAmbGnd, baseRefl, baseCloudShadow);

                        var a5 = CaptureR133aShot("A5_no_shafts.png", () =>
                        {
                            WufengSunGlow.DisableShaftsForDiag = true;
                        });
                        RestoreR133aState(sun, baseSunInt, baseAmbSky, baseAmbEq, baseAmbGnd, baseRefl, baseCloudShadow);

                        var a6 = CaptureR133aShot("A6_cloud_scatter_only.png", () =>
                        {
                            WufengSunGlow.DisableShaftsForDiag = true;
                            Shader.SetGlobalFloat("_WufengSkyTraceMode", 6f);
                        });
                        RestoreR133aState(sun, baseSunInt, baseAmbSky, baseAmbEq, baseAmbGnd, baseRefl, baseCloudShadow);

                        var a7 = CaptureR133aShot("A7_full_baseline.png", null);
                        RestoreR133aState(sun, baseSunInt, baseAmbSky, baseAmbEq, baseAmbGnd, baseRefl, baseCloudShadow);

                        Time.timeScale = prevTimeScale;

                        report.Add($"DELTA SunContribution(A7-A1) full={a7.full - a1.full:+0.0;-0.0;0.0} hill={a7.hillL - a1.hillL:+0.0;-0.0;0.0} gnd={a7.gndL - a1.gndL:+0.0;-0.0;0.0}");
                        report.Add($"DELTA CloudShadowLoss(A2-A7) full={a2.full - a7.full:+0.0;-0.0;0.0} hill={a2.hillL - a7.hillL:+0.0;-0.0;0.0} gnd={a2.gndL - a7.gndL:+0.0;-0.0;0.0}");
                        report.Add($"DELTA ShaftContribution(A7-A5) full={a7.full - a5.full:+0.0;-0.0;0.0} hill={a7.hillL - a5.hillL:+0.0;-0.0;0.0} gnd={a7.gndL - a5.gndL:+0.0;-0.0;0.0}");
                        report.Add("WUFENG_WEATHER_R133A_DIAG_OK");
                        File.WriteAllLines(Path.Combine(R133aOutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R133aPendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void RestoreR133aState(Light sun, float sunInt, Color ambSky, Color ambEq, Color ambGnd, float refl, float cloudShadow)
        {
            if (sun != null) sun.intensity = sunInt;
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGnd;
            RenderSettings.reflectionIntensity = refl;
            Shader.SetGlobalFloat("_WufengCloudShadow", cloudShadow);
            Shader.SetGlobalFloat("_WufengLightDiagMode", 0f);
            Shader.SetGlobalFloat("_WufengSkyTraceMode", 0f);
            Shader.SetGlobalVector("_WufengSkyDebugMask", Vector4.one);
            WufengSunGlow.DisableShaftsForDiag = false;
        }

        static (float full, float skyL, float hillL, float gndL) CaptureR133aShot(string filename, Action setup)
        {
            if (cam == null) return (0f, 0f, 0f, 0f);
            CorridorWaterReflection.Current?.RenderNowForReview();
            setup?.Invoke();
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();

            var px = tex.GetPixels32();
            double sumFull = 0;
            double[] sumR = new double[3], sumG = new double[3], sumB = new double[3], sumL = new double[3];
            int[] cnt = new int[3];
            for (int y = 0; y < 720; y++)
            {
                int screenY = 719 - y;
                int band = screenY < 240 ? 0 : (screenY < 480 ? 1 : 2);
                int row = y * 1280;
                for (int x = 0; x < 1280; x++)
                {
                    var c = px[row + x];
                    double l = 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
                    sumFull += l;
                    sumR[band] += c.r; sumG[band] += c.g; sumB[band] += c.b; sumL[band] += l;
                    cnt[band]++;
                }
            }
            float fullL = (float)(sumFull / px.Length);
            float skyL = (float)(sumL[0] / cnt[0]), hillL = (float)(sumL[1] / cnt[1]), gndL = (float)(sumL[2] / cnt[2]);
            double skyRB = (sumR[0] / cnt[0]) - (sumB[0] / cnt[0]);
            double hillRB = (sumR[1] / cnt[1]) - (sumB[1] / cnt[1]);
            double gndRB = (sumR[2] / cnt[2]) - (sumB[2] / cnt[2]);
            report.Add($"{filename} full={fullL:F1} skyRGB=({sumR[0]/cnt[0]:F1},{sumG[0]/cnt[0]:F1},{sumB[0]/cnt[0]:F1} RB={skyRB:+0.0;-0.0;0.0}) hillRGB=({sumR[1]/cnt[1]:F1},{sumG[1]/cnt[1]:F1},{sumB[1]/cnt[1]:F1} RB={hillRB:+0.0;-0.0;0.0}) gndRGB=({sumR[2]/cnt[2]:F1},{sumG[2]/cnt[2]:F1},{sumB[2]/cnt[2]:F1} RB={gndRB:+0.0;-0.0;0.0})");

            File.WriteAllBytes(Path.Combine(R133aOutputDir, filename), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return (fullL, skyL, hillL, gndL);
        }

        static void R133b1Update()
        {
            if (!SessionState.GetBool(R133b1PendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3.3-B1 review");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedCamPos = outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f);
                        fixedCamLook = outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f);
                        fixedFov = cam.fieldOfView;

                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(16.3f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(16.3f);
                        AimR13Angle(0f, 10f);
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        float prevTimeScale = Time.timeScale;
                        Time.timeScale = 0f;
                        Shader.SetGlobalFloat("_WufengCloudClock", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDirectScatterOff", 0f);

                        Vector3 sunPosDir = VerifySunDirectionConsistency();
                        AimR13Angle(0f, 10f);
                        double t0 = CaptureB1Shot("B1_01_toward_sun.png", sunPosDir);

                        Shader.SetGlobalFloat("_WufengCloudDirectScatterOff", 1f);
                        double t5 = CaptureB1Shot("B1_06_toward_sun_no_cloud_scatter.png", sunPosDir);
                        Shader.SetGlobalFloat("_WufengCloudDirectScatterOff", 0f);

                        AimR13Angle(90f, 4f);
                        double t1 = CaptureB1Shot("B1_02_side_sun.png", sunPosDir);

                        AimR13Angle(180f, -4f);
                        double t2 = CaptureB1Shot("B1_03_away_sun.png", sunPosDir);

                        AimR13Angle(0f, 42f);
                        double t3 = CaptureB1Shot("B1_04_look_up_sky.png", sunPosDir);

                        atmo?.ApplyTime(15.2f);
                        Vector3 fixedSunDir = VerifySunDirectionConsistency();
                        LockCameraFrame();
                        double t4 = CaptureB1Shot("B1_05_fixed_r1_frame.png", fixedSunDir);

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.PostRainClearing);
                        atmo?.ApplyTime(16.3f);
                        Vector3 clearSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 12f);
                        double t6 = CaptureB1Shot("B1_07_clear_sky_regression.png", clearSunDir);

                        Time.timeScale = prevTimeScale;
                        double avgMs = (t0 + t1 + t2 + t3 + t4 + t5 + t6) / 7.0;
                        Require(errors.Count == 0, $"Console errors recorded: {string.Join(" | ", errors)}");
                        report.Add($"AVG_FRAME_CPU_RENDER_MS={avgMs:F2}");
                        report.Add("WUFENG_WEATHER_R133B1_OK");
                        File.WriteAllLines(Path.Combine(R133b1OutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R133b1PendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static double CaptureB1Shot(string filename, Vector3 sunPosDir)
        {
            if (cam == null) return 0.0;
            CorridorWaterReflection.Current?.RenderNowForReview();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            sw.Stop();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();

            var wStats = ComputeWhiteStats(tex);
            var px = tex.GetPixels32();
            double sr = 0, sg = 0, sb = 0; int sc = 0;
            for (int y = 480; y < 720; y++)
            {
                int row = y * 1280;
                for (int x = 0; x < 1280; x++) { var c = px[row + x]; sr += c.r; sg += c.g; sb += c.b; sc++; }
            }
            sr /= Math.Max(1, sc); sg /= Math.Max(1, sc); sb /= Math.Max(1, sc);
            File.WriteAllBytes(Path.Combine(R133b1OutputDir, filename), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            float dotSun = Vector3.Dot(cam.transform.forward.normalized, sunPosDir);
            double ms = sw.Elapsed.TotalMilliseconds;
            report.Add($"{filename} dotCamSun={dotSun:F3} skyRGB=({sr:F1},{sg:F1},{sb:F1} RB={sr - sb:+0.0;-0.0;0.0}) whiteFull={wStats.whiteFull:F2}% whiteTop33={wStats.whiteTop33:F2}% whiteSunROI={wStats.whiteSunROI:F2}% pure255={wStats.pure255:F2}% renderMs={ms:F2}");
            return ms;
        }

        static void R133b11Update()
        {
            if (!SessionState.GetBool(R133b11PendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3.3-B1.1 review");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedCamPos = outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f);
                        fixedCamLook = outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f);
                        fixedFov = cam.fieldOfView;

                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(16.3f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(16.3f);
                        AimR13Angle(0f, 10f);
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        float prevTimeScale = Time.timeScale;
                        Time.timeScale = 0f;
                        Shader.SetGlobalFloat("_WufengCloudClock", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDirectScatterOff", 0f);

                        Vector3 sunPosDir = VerifySunDirectionConsistency();
                        AimR13Angle(0f, 10f);

                        string[] diagNames = {
                            "D1_macro.png", "D2_macro_meso.png", "D3_full_density.png",
                            "D4_optical_depth.png", "D5_sun_transmission.png", "D6_sunlit_vs_shaded.png",
                            "D7_cumulus_storm_occlusion.png"
                        };
                        for (int dm = 1; dm <= 7; dm++)
                        {
                            Shader.SetGlobalFloat("_WufengCloudDiagMode", dm);
                            CaptureB11Shot(diagNames[dm - 1], sunPosDir);
                        }
                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 0f);

                        CaptureB11Shot("D8_final_toward_sun.png", sunPosDir);

                        AimR13Angle(90f, 4f);
                        CaptureB11Shot("V2_side_sun.png", sunPosDir);

                        AimR13Angle(180f, -4f);
                        CaptureB11Shot("V3_away_sun.png", sunPosDir);

                        AimR13Angle(0f, 42f);
                        CaptureB11Shot("V4_look_up_sky.png", sunPosDir);

                        atmo?.ApplyTime(15.2f);
                        Vector3 fixedSunDir = VerifySunDirectionConsistency();
                        LockCameraFrame();
                        CaptureB11Shot("V5_fixed_r1_frame.png", fixedSunDir);

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.PostRainClearing);
                        atmo?.ApplyTime(16.3f);
                        Vector3 clearSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 12f);
                        CaptureB11Shot("V6_clear_sky_regression.png", clearSunDir);

                        Time.timeScale = prevTimeScale;
                        Require(errors.Count == 0, $"Console errors recorded: {string.Join(" | ", errors)}");
                        report.Add("WUFENG_WEATHER_R133B11_OK");
                        File.WriteAllLines(Path.Combine(R133b11OutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R133b11PendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void CaptureB11Shot(string filename, Vector3 sunPosDir)
        {
            if (cam == null) return;
            CorridorWaterReflection.Current?.RenderNowForReview();
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();

            var wStats = ComputeWhiteStats(tex);
            var px = tex.GetPixels32();
            double sr = 0, sg = 0, sb = 0; int sc = 0;
            for (int y = 480; y < 720; y++)
            {
                int row = y * 1280;
                for (int x = 0; x < 1280; x++) { var c = px[row + x]; sr += c.r; sg += c.g; sb += c.b; sc++; }
            }
            sr /= Math.Max(1, sc); sg /= Math.Max(1, sc); sb /= Math.Max(1, sc);
            File.WriteAllBytes(Path.Combine(R133b11OutputDir, filename), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            float dotSun = Vector3.Dot(cam.transform.forward.normalized, sunPosDir);
            report.Add($"{filename} dotCamSun={dotSun:F3} skyRGB=({sr:F1},{sg:F1},{sb:F1} RB={sr - sb:+0.0;-0.0;0.0}) whiteFull={wStats.whiteFull:F2}% whiteTop33={wStats.whiteTop33:F2}% whiteSunROI={wStats.whiteSunROI:F2}% pure255={wStats.pure255:F2}%");
        }

        static void R133b12Update()
        {
            if (!SessionState.GetBool(R133b12PendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3.3-B1.2 prototype review");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedCamPos = outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f);
                        fixedCamLook = outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f);
                        fixedFov = cam.fieldOfView;

                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(14.6f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(14.6f);
                        AimR13Angle(0f, 10f);
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        report.Clear();
                        float prevTimeScale = Time.timeScale;
                        Time.timeScale = 0f;
                        Shader.SetGlobalFloat("_WufengCloudClock", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDirectScatterOff", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 0f);

                        Vector3 sunPosDir = VerifySunDirectionConsistency();
                        AimR13Angle(0f, 10f);

                        Shader.SetGlobalFloat("_WufengStormCloudProtoMode", 0f);
                        CaptureB12Shot("P1_OptionA_procedural_toward_sun.png", sunPosDir, logSunRings: true);

                        Shader.SetGlobalFloat("_WufengStormCloudProtoMode", 1f);
                        CaptureB12Shot("P2_OptionB_relit_cumulus_toward_sun.png", sunPosDir, logSunRings: true);

                        Shader.SetGlobalFloat("_WufengStormCloudProtoMode", 2f);
                        CaptureB12Shot("P3_OptionC_art_storm_toward_sun.png", sunPosDir, logSunRings: true);

                        AimR13Angle(90f, 4f);
                        CaptureB12Shot("P4_OptionC_side_sun.png", sunPosDir, logSunRings: false);

                        AimR13Angle(180f, -4f);
                        CaptureB12Shot("P5_OptionC_away_sun.png", sunPosDir, logSunRings: false);

                        AimR13Angle(0f, 42f);
                        CaptureB12Shot("P6_OptionC_look_up_sky.png", sunPosDir, logSunRings: false);

                        atmo?.ApplyTime(15.2f);
                        Vector3 fixedSunDir = VerifySunDirectionConsistency();
                        LockCameraFrame();
                        CaptureB12Shot("P7_OptionC_fixed_r1_frame.png", fixedSunDir, logSunRings: false);

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.PostRainClearing);
                        atmo?.ApplyTime(16.3f);
                        Vector3 clearSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 12f);
                        CaptureB12Shot("P8_clear_sky_regression.png", clearSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengStormCloudProtoMode", 0f);
                        Time.timeScale = prevTimeScale;
                        Require(errors.Count == 0, $"Console errors recorded: {string.Join(" | ", errors)}");
                        report.Add("WUFENG_WEATHER_R133B12_OK");
                        File.WriteAllLines(Path.Combine(R133b12OutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R133b12PendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void CaptureB12Shot(string filename, Vector3 sunPosDir, bool logSunRings) =>
            CaptureProtoShot(R133b12OutputDir, filename, sunPosDir, logSunRings);

        static void CaptureProtoShot(string outputDir, string filename, Vector3 sunPosDir, bool logSunRings)
        {
            if (cam == null) return;
            CorridorWaterReflection.Current?.RenderNowForReview();
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();

            var wStats = ComputeWhiteStats(tex);
            var px = tex.GetPixels32();
            double sr = 0, sg = 0, sb = 0; int sc = 0;
            for (int y = 480; y < 720; y++)
            {
                int row = y * 1280;
                for (int x = 0; x < 1280; x++) { var c = px[row + x]; sr += c.r; sg += c.g; sb += c.b; sc++; }
            }
            sr /= Math.Max(1, sc); sg /= Math.Max(1, sc); sb /= Math.Max(1, sc);

            string ringInfo = "";
            if (logSunRings)
            {
                Vector3 sp = cam.WorldToScreenPoint(cam.transform.position + sunPosDir * 100f);
                if (sp.z > 0f)
                    ringInfo = " sunRings=[" + SampleRadialRingsSRGB(tex, sp.x, sp.y) + "]";
            }

            File.WriteAllBytes(Path.Combine(outputDir, filename), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            float dotSun = Vector3.Dot(cam.transform.forward.normalized, sunPosDir);
            report.Add($"{filename} dotCamSun={dotSun:F3} skyRGB=({sr:F1},{sg:F1},{sb:F1} RB={sr - sb:+0.0;-0.0;0.0}) whiteFull={wStats.whiteFull:F2}% whiteTop33={wStats.whiteTop33:F2}% whiteSunROI={wStats.whiteSunROI:F2}% pure255={wStats.pure255:F2}%{ringInfo}");
        }

        static void R133b13Update()
        {
            if (!SessionState.GetBool(R133b13PendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3.3-B1.3 composition review");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedCamPos = outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f);
                        fixedCamLook = outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f);
                        fixedFov = cam.fieldOfView;

                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(14.6f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(14.6f);
                        AimR13Angle(0f, 42f);
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        report.Clear();
                        float prevTimeScale = Time.timeScale;
                        Time.timeScale = 0f;
                        Shader.SetGlobalFloat("_WufengCloudClock", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDirectScatterOff", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 0f);
                        Shader.SetGlobalFloat("_WufengStormCloudProtoMode", 2f);

                        Vector3 sunPosDir = VerifySunDirectionConsistency();
                        AimR13Angle(0f, 42f);
                        CaptureProtoShot(R133b13OutputDir, "C1_look_up_ref_match.png", sunPosDir, logSunRings: true);

                        atmo?.ApplyTime(16.0f);
                        Vector3 lowSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(0f, 16f);
                        CaptureProtoShot(R133b13OutputDir, "C2_toward_sun_low.png", lowSunDir, logSunRings: true);

                        atmo?.ApplyTime(14.6f);
                        sunPosDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 8f);
                        CaptureProtoShot(R133b13OutputDir, "C3_side_sun.png", sunPosDir, logSunRings: false);

                        AimR13Angle(180f, 4f);
                        CaptureProtoShot(R133b13OutputDir, "C4_away_sun.png", sunPosDir, logSunRings: false);

                        atmo?.ApplyTime(15.2f);
                        Vector3 fixedSunDir = VerifySunDirectionConsistency();
                        LockCameraFrame();
                        CaptureProtoShot(R133b13OutputDir, "C5_fixed_r1_frame.png", fixedSunDir, logSunRings: false);

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.PostRainClearing);
                        atmo?.ApplyTime(16.3f);
                        Vector3 clearSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 12f);
                        CaptureProtoShot(R133b13OutputDir, "C6_clear_sky_regression.png", clearSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengStormCloudProtoMode", 0f);
                        Time.timeScale = prevTimeScale;
                        Require(errors.Count == 0, $"Console errors recorded: {string.Join(" | ", errors)}");
                        report.Add("WUFENG_WEATHER_R133B13_OK");
                        File.WriteAllLines(Path.Combine(R133b13OutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R133b13PendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void R133b2aUpdate()
        {
            if (!SessionState.GetBool(R133b2aPendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3.3-B2-A solar occlusion review");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedCamPos = outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f);
                        fixedCamLook = outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f);
                        fixedFov = cam.fieldOfView;

                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(14.6f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(14.6f);
                        AimR13Angle(0f, 42f);
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        report.Clear();
                        float prevTimeScale = Time.timeScale;
                        Time.timeScale = 0f;
                        Shader.SetGlobalFloat("_WufengCloudClock", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDirectScatterOff", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 0f);
                        Shader.SetGlobalFloat("_WufengStormCloudProtoMode", 0f);

                        (float hr, float pitch, string name)[] seq = {
                            (14.6f, 42f, "B2A_01_clear_gap.png"),
                            (15.2f, 34f, "B2A_02_thin_edge.png"),
                            (15.6f, 26f, "B2A_03_medium_cloud.png"),
                            (16.0f, 18f, "B2A_04_thick_core.png"),
                            (16.5f, 11f, "B2A_05_reemerging.png"),
                        };
                        foreach (var (hr, pitch, name) in seq)
                        {
                            atmo?.ApplyTime(hr);
                            Vector3 sDir = VerifySunDirectionConsistency();
                            AimR13Angle(0f, pitch);
                            CaptureProtoShot(R133b2aOutputDir, name, sDir, logSunRings: true);
                        }

                        atmo?.ApplyTime(14.6f);
                        Vector3 sideSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 8f);
                        CaptureProtoShot(R133b2aOutputDir, "B2A_06_side_sun_edges.png", sideSunDir, logSunRings: false);

                        atmo?.ApplyTime(15.2f);
                        Vector3 fixedSunDir = VerifySunDirectionConsistency();
                        LockCameraFrame();
                        CaptureProtoShot(R133b2aOutputDir, "B2A_07_fixed_r1_frame.png", fixedSunDir, logSunRings: false);

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.PostRainClearing);
                        atmo?.ApplyTime(16.3f);
                        Vector3 clearSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 12f);
                        CaptureProtoShot(R133b2aOutputDir, "B2A_08_clear_sky_regression.png", clearSunDir, logSunRings: false);

                        Time.timeScale = prevTimeScale;
                        Require(errors.Count == 0, $"Console errors recorded: {string.Join(" | ", errors)}");
                        report.Add("WUFENG_WEATHER_R133B2A_OK");
                        File.WriteAllLines(Path.Combine(R133b2aOutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R133b2aPendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void R133b2b1Update()
        {
            if (!SessionState.GetBool(R133b2b1PendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3.3-B2-B1 scattering review");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedCamPos = outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f);
                        fixedCamLook = outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f);
                        fixedFov = cam.fieldOfView;

                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(14.6f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(14.6f);
                        AimR13Angle(0f, 42f);
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        report.Clear();
                        float prevTimeScale = Time.timeScale;
                        Time.timeScale = 0f;
                        Shader.SetGlobalFloat("_WufengCloudClock", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDirectScatterOff", 0f);
                        Shader.SetGlobalFloat("_WufengStormCloudProtoMode", 0f);

                        Vector3 refSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(0f, 42f);

                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 11f);
                        CaptureProtoShot(R133b2b1OutputDir, "S1_direct_scattering.png", refSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 12f);
                        CaptureProtoShot(R133b2b1OutputDir, "S2_multiple_scattering.png", refSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 13f);
                        CaptureProtoShot(R133b2b1OutputDir, "S3_sky_ambient.png", refSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 14f);
                        CaptureProtoShot(R133b2b1OutputDir, "S4_edge_transmission.png", refSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 0f);
                        CaptureProtoShot(R133b2b1OutputDir, "S5_final_composite_ref.png", refSunDir, logSunRings: true);

                        AimR13Angle(90f, 8f);
                        CaptureProtoShot(R133b2b1OutputDir, "S6_side_sun.png", refSunDir, logSunRings: false);

                        atmo?.ApplyTime(16.0f);
                        Vector3 thickSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(0f, 18f);
                        CaptureProtoShot(R133b2b1OutputDir, "S7_thick_occlusion_check.png", thickSunDir, logSunRings: true);

                        atmo?.ApplyTime(15.2f);
                        Vector3 fixedSunDir = VerifySunDirectionConsistency();
                        LockCameraFrame();
                        CaptureProtoShot(R133b2b1OutputDir, "S8_fixed_r1_frame.png", fixedSunDir, logSunRings: false);

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.PostRainClearing);
                        atmo?.ApplyTime(16.3f);
                        Vector3 clearSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 12f);
                        CaptureProtoShot(R133b2b1OutputDir, "S9_clear_sky_regression.png", clearSunDir, logSunRings: false);

                        Time.timeScale = prevTimeScale;
                        Require(errors.Count == 0, $"Console errors recorded: {string.Join(" | ", errors)}");
                        report.Add("WUFENG_WEATHER_R133B2B1_OK");
                        File.WriteAllLines(Path.Combine(R133b2b1OutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R133b2b1PendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void R133b2b2Update()
        {
            if (!SessionState.GetBool(R133b2b2PendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3.3-B2-B2 atmospheric scattering review");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedCamPos = outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f);
                        fixedCamLook = outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f);
                        fixedFov = cam.fieldOfView;

                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(14.6f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(14.6f);
                        AimR13Angle(0f, 42f);
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        report.Clear();
                        float prevTimeScale = Time.timeScale;
                        Time.timeScale = 0f;
                        Shader.SetGlobalFloat("_WufengCloudClock", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDirectScatterOff", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 0f);
                        Shader.SetGlobalFloat("_WufengStormCloudProtoMode", 0f);

                        Vector3 refSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(0f, 42f);

                        Shader.SetGlobalFloat("_WufengWideScatterOff", 1f);
                        CaptureProtoShot(R133b2b2OutputDir, "A1_wide_scatter_OFF_ref.png", refSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengWideScatterOff", 0f);
                        CaptureProtoShot(R133b2b2OutputDir, "A2_wide_scatter_ON_ref.png", refSunDir, logSunRings: true);

                        atmo?.ApplyTime(16.0f);
                        Vector3 thickSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(0f, 18f);
                        CaptureProtoShot(R133b2b2OutputDir, "A3_thick_occlusion_check.png", thickSunDir, logSunRings: true);

                        atmo?.ApplyTime(14.6f);
                        refSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 8f);
                        CaptureProtoShot(R133b2b2OutputDir, "A4_side_sun.png", refSunDir, logSunRings: false);

                        AimR13Angle(180f, 4f);
                        CaptureProtoShot(R133b2b2OutputDir, "A5_away_sun.png", refSunDir, logSunRings: false);

                        atmo?.ApplyTime(15.2f);
                        Vector3 fixedSunDir = VerifySunDirectionConsistency();
                        LockCameraFrame();
                        CaptureProtoShot(R133b2b2OutputDir, "A6_fixed_r1_frame.png", fixedSunDir, logSunRings: false);

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.PostRainClearing);
                        atmo?.ApplyTime(16.3f);
                        Vector3 clearSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 12f);
                        CaptureProtoShot(R133b2b2OutputDir, "A7_clear_sky_regression.png", clearSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengWideScatterOff", 0f);
                        Time.timeScale = prevTimeScale;
                        Require(errors.Count == 0, $"Console errors recorded: {string.Join(" | ", errors)}");
                        report.Add("WUFENG_WEATHER_R133B2B2_OK");
                        File.WriteAllLines(Path.Combine(R133b2b2OutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R133b2b2PendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void R133b2b3Update()
        {
            if (!SessionState.GetBool(R133b2b3PendingKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Fail("Timeout waiting for R1.3.3-B2-B3 aerial perspective review");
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
                        atmo = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                        water = CorridorSurfaceWaterSim.EnsureInScene();
                        streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
                        cam = Camera.main;
                        Require(cam != null, "Main camera missing");

                        outdoorSpot = new Vector3(-11.5f, 0f, -6.0f);
                        outdoorSpot.y = GroundY(outdoorSpot.x, outdoorSpot.z, -1.2f);
                        bridge.StepOffTrain(outdoorSpot);
                        bridge.SetThirdPerson(true);

                        fixedCamPos = outdoorSpot + new Vector3(-3.8f, 1.85f, -3.5f);
                        fixedCamLook = outdoorSpot + new Vector3(0.2f, -0.15f, 2.2f);
                        fixedFov = cam.fieldOfView;

                        if (atmo != null)
                        {
                            atmo.AutoAdvance = false;
                            atmo.ApplyTime(14.6f);
                        }

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.OvercastLightRain);
                        water.StepForReview(8.0f);
                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.Sunshower);
                        atmo?.ApplyTime(14.6f);
                        AimR13Angle(90f, 8f);
                        step = 1;
                        waitFrames = 16;
                        break;

                    case 1:
                    {
                        report.Clear();
                        float prevTimeScale = Time.timeScale;
                        Time.timeScale = 0f;
                        Shader.SetGlobalFloat("_WufengCloudClock", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDirectScatterOff", 0f);
                        Shader.SetGlobalFloat("_WufengStormCloudProtoMode", 0f);
                        Shader.SetGlobalFloat("_WufengWideScatterOff", 0f);
                        Shader.SetGlobalFloat("_WufengAerialOff", 0f);

                        Vector3 refSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 8f);

                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 15f);
                        CaptureProtoShot(R133b2b3OutputDir, "D1_cloud_distance.png", refSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 16f);
                        CaptureProtoShot(R133b2b3OutputDir, "D2_air_transmittance.png", refSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 17f);
                        CaptureProtoShot(R133b2b3OutputDir, "D3_air_inscatter.png", refSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 0f);
                        Shader.SetGlobalFloat("_WufengAerialOff", 1f);
                        CaptureProtoShot(R133b2b3OutputDir, "D4_aerial_OFF.png", refSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengAerialOff", 0f);
                        CaptureProtoShot(R133b2b3OutputDir, "D5_aerial_ON.png", refSunDir, logSunRings: false);

                        AimR13Angle(0f, 42f);
                        CaptureProtoShot(R133b2b3OutputDir, "V1_toward_sun.png", refSunDir, logSunRings: true);

                        AimR13Angle(90f, 8f);
                        CaptureProtoShot(R133b2b3OutputDir, "V2_side_railway.png", refSunDir, logSunRings: false);

                        AimR13Angle(180f, 4f);
                        CaptureProtoShot(R133b2b3OutputDir, "V3_away_sun.png", refSunDir, logSunRings: false);

                        // 360-degree continuous camera rotation capture (72 frames, 5 deg step, 960x540)
                        string rotDir = Path.Combine(R133b2b3OutputDir, "rot_frames");
                        var rotRt = new RenderTexture(960, 540, 24);
                        var rotTex = new Texture2D(960, 540, TextureFormat.RGB24, false);
                        var prevTarget = cam.targetTexture;
                        for (int i = 0; i < 72; i++)
                        {
                            AimR13Angle(i * 5f, 18f);
                            CorridorWaterReflection.Current?.RenderNowForReview();
                            cam.targetTexture = rotRt;
                            cam.Render();
                            RenderTexture.active = rotRt;
                            rotTex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                            rotTex.Apply();
                            File.WriteAllBytes(Path.Combine(rotDir, $"frame_{i:D3}.png"), rotTex.EncodeToPNG());
                        }
                        RenderTexture.active = null;
                        cam.targetTexture = prevTarget;
                        UnityEngine.Object.DestroyImmediate(rotTex);
                        rotRt.Release();
                        UnityEngine.Object.DestroyImmediate(rotRt);
                        report.Add("rot_frames=72 (960x540, 5deg/step, pitch=18)");

                        atmo?.ApplyTime(15.2f);
                        Vector3 fixedSunDir = VerifySunDirectionConsistency();
                        LockCameraFrame();
                        CaptureProtoShot(R133b2b3OutputDir, "V4_fixed_r1_frame.png", fixedSunDir, logSunRings: false);

                        weather.ApplyR1LightingPreset(CorridorWeatherController.R1LightingScenario.PostRainClearing);
                        atmo?.ApplyTime(16.3f);
                        Vector3 clearSunDir = VerifySunDirectionConsistency();
                        AimR13Angle(90f, 12f);
                        CaptureProtoShot(R133b2b3OutputDir, "V5_clear_sky_regression.png", clearSunDir, logSunRings: false);

                        Shader.SetGlobalFloat("_WufengAerialOff", 0f);
                        Shader.SetGlobalFloat("_WufengCloudDiagMode", 0f);
                        Time.timeScale = prevTimeScale;
                        Require(errors.Count == 0, $"Console errors recorded: {string.Join(" | ", errors)}");
                        report.Add("WUFENG_WEATHER_R133B2B3_OK");
                        File.WriteAllLines(Path.Combine(R133b2b3OutputDir, "report.txt"), report);
                        Debug.Log(string.Join("\n", report));
                        SessionState.SetBool(R133b2b3PendingKey, false);
                        EditorApplication.isPlaying = false;
                        EditorApplication.Exit(0);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void Fail(string msg)
        {
            Debug.LogError("WUFENG_WEATHER_R1_REVIEW_FAIL: " + msg);
            SessionState.SetBool(PendingKey, false);
            SessionState.SetBool(DiagPendingKey, false);
            SessionState.SetBool(R13PendingKey, false);
            SessionState.SetBool(R131PendingKey, false);
            SessionState.SetBool(R132aPendingKey, false);
            SessionState.SetBool(R133aPendingKey, false);
            SessionState.SetBool(R133b1PendingKey, false);
            SessionState.SetBool(R133b11PendingKey, false);
            SessionState.SetBool(R133b12PendingKey, false);
            SessionState.SetBool(R133b13PendingKey, false);
            SessionState.SetBool(R133b2aPendingKey, false);
            SessionState.SetBool(R133b2b1PendingKey, false);
            SessionState.SetBool(R133b2b2PendingKey, false);
            SessionState.SetBool(R133b2b3PendingKey, false);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(1);
        }
    }
}
