using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

// Night saloon frame-time bench (MASTER_TASKS 1, "Play 模式帧率实测"): the aisle view at night with the saloon lights on, timed per light mode,
// per quality level and at two tablet resolutions, then with one cost switched off at a time. Nothing in the scene or the assets is saved.
// Report: tools/ato_track/review/perf/saloon_perf.txt (and "SALOONPERF" lines in the log).
// Batch, WITHOUT -quit (it enters play mode and exits itself): -executeMethod SaloonPerfProbe.Run
// The times are this PC's GPU drawing an off-screen target, not a tablet: compare the ratios (tablet resolution, level 0, each cost),
// then confirm on the device with the F3 overlay (AtoPerfHud).
[InitializeOnLoad]
public static class SaloonPerfProbe
{
    const string Key = "SaloonPerfProbe.Pending";
    const string Report = "tools/ato_track/review/perf/saloon_perf.txt";
    static IEnumerator<bool> script; static double deadline; static int last;
    static readonly StringBuilder lines = new StringBuilder();

    static SaloonPerfProbe() { if (SessionState.GetBool(Key, false)) Start(); }
    [MenuItem("Tools/Ato/Saloon Perf Probe")]
    public static void Run() { if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; SessionState.SetBool(Key, true); EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single); Start(); EditorApplication.isPlaying = true; }
    static void Start() { script = null; lines.Clear(); deadline = EditorApplication.timeSinceStartup + 900; EditorApplication.update -= Tick; EditorApplication.update += Tick; }
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("saloon probe timed out");
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            EditorApplication.QueuePlayerLoopUpdate();
            if (Time.frameCount == last || Time.frameCount < 10) return;
            last = Time.frameCount;
            script ??= Script();
            if (!script.MoveNext()) { Log("finished"); Finish(0); }
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(Report)); File.WriteAllText(Report, lines.ToString()); } catch (Exception e) { Debug.LogException(e); }
        SessionState.SetBool(Key, false); EditorApplication.update -= Tick;
        if (Application.isBatchMode) { EditorApplication.isPlaying = false; EditorApplication.Exit(code); }
        else EditorApplication.isPlaying = false;
    }
    static void Log(string text) { Debug.Log("SALOONPERF " + text); lines.AppendLine(text); }
    static IEnumerable<bool> Wait(double seconds) { double end = EditorApplication.timeSinceStartup + seconds; while (EditorApplication.timeSinceStartup < end) yield return true; }

    static (int all, int shadowed, int points, int spots) CountLights()
    {
        int all = 0, sh = 0, pt = 0, sp = 0;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (!l.enabled || !l.gameObject.activeInHierarchy || l.type == LightType.Directional || l.intensity <= 0f) continue;
            all++; if (l.shadows != LightShadows.None) sh++; if (l.type == LightType.Point) pt++; else if (l.type == LightType.Spot) sp++;
        }
        return (all, sh, pt, sp);
    }

    static IEnumerator<bool> Script()
    {
        AtoLineLauncher.Open(() => { });
        for (int i = 0; i < 600 && !AtoLineLauncher.Running; i++) yield return true;
        foreach (var f in Wait(2)) yield return f;
        var views = Object.FindAnyObjectByType<AtoCameraViews>(); var cam = Camera.main;
        var lighting = Object.FindAnyObjectByType<CabInteriorLighting>();
        if (views == null || cam == null || lighting == null) { Log("missing views/camera/lighting: " + (views != null) + "/" + (cam != null) + "/" + (lighting != null)); yield break; }
        Object.FindAnyObjectByType<CabDaylightEnvironment>()?.SetHour(22f);   // night: the saloon lights carry the picture
        lighting.SetSupply(true, true); lighting.SetSaloonAll(true); lighting.SetSaloonBrightness(1f);
        views.Show(5);   // 客舱漫步: down the aisle from the front of car 1
        foreach (var f in Wait(1.5)) yield return f;

        var asset = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        var add = cam.GetUniversalAdditionalCameraData();
        Log($"{DateTime.Now:yyyy-MM-dd HH:mm}  gpu {SystemInfo.graphicsDeviceName}  asset {asset.name}  hdr {asset.supportsHDR}  quality level {AtoRenderQuality.LevelNames[AtoRenderQuality.Level]}");

        var draw = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
        var tex = new Texture2D(1, 1);
        RenderTexture rt = null;
        void Target(int w, int h) { if (rt != null && rt.width == w && rt.height == h) return; if (rt != null) { cam.targetTexture = null; rt.Release(); } rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 }; }
        double Time1(int n)
        {
            cam.targetTexture = rt; RenderTexture.active = rt;
            for (int i = 0; i < 3; i++) cam.Render();   // warm-up
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++) cam.Render();
            tex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); sw.Stop();
            return sw.Elapsed.TotalMilliseconds / n;
        }
        void SetLevel(int want) { for (int g = 0; g < 3 && AtoRenderQuality.Level != want; g++) AtoRenderQuality.CycleLevel(); }

        // 1. Light modes at the PC resolution and the current level.
        var resolutions = new[] { ("PC 2560x1440", 2560, 1440), ("平板 2560x1600", 2560, 1600), ("平板 1920x1200", 1920, 1200) };
        var modes = new[] { SaloonLightMode.Standard, SaloonLightMode.Reading, SaloonLightMode.Sleep };
        int level0 = AtoRenderQuality.Level;
        foreach (var mode in modes)
        {
            lighting.SetSaloonMode(mode); yield return true; yield return true;
            var c = CountLights();
            Log($"[模式 {CabInteriorLighting.ModeLabel(mode)}] 生效光源 {c.all}（投影 {c.shadowed}，点光 {c.points}，聚光 {c.spots}）");
        }

        // 2. Each resolution x level x mode.
        foreach (var (rname, w, h) in resolutions)
        {
            Target(w, h);
            for (int lv = 2; lv >= 0; lv--)
            {
                SetLevel(lv); yield return true; yield return true;
                foreach (var mode in modes)
                {
                    lighting.SetSaloonMode(mode); yield return true; yield return true;
                    Log($"[{rname}] 画质 {AtoRenderQuality.LevelNames[lv]}  模式 {CabInteriorLighting.ModeLabel(mode)}  {Time1(20):F2} ms  draws {draw.LastValue}");
                }
            }
        }

        // 3. Costs, one at a time, at tablet resolution, level 1 (均衡: SSAO and local shadows still on), standard mode: what a tablet tier would cut first.
        Target(2560, 1600); SetLevel(1); lighting.SetSaloonMode(SaloonLightMode.Standard); yield return true; yield return true;
        double baseMs = Time1(20);
        Log($"[平板 2560x1600 均衡 标准] 基线 {baseMs:F2} ms");
        void Cost(string what, double ms) => Log($"  关掉 {what}: {ms:F2} ms（省 {baseMs - ms:F2} ms，{(baseMs > 0 ? (baseMs - ms) / baseMs * 100 : 0):F0}%）");
        {
            var shadowed = new List<(Light, LightShadows)>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type != LightType.Directional && l.shadows != LightShadows.None) { shadowed.Add((l, l.shadows)); l.shadows = LightShadows.None; }
            yield return true; Cost($"附加光阴影（{shadowed.Count} 盏）", Time1(20));
            foreach (var (l, s) in shadowed) l.shadows = s;
        }
        {
            var list = (ScriptableRendererData[])typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(asset);
            var ssao = new List<(ScriptableRendererFeature, bool)>();
            foreach (var d in list) if (d != null) foreach (var feat in d.rendererFeatures) if (feat is ScreenSpaceAmbientOcclusion) { ssao.Add((feat, feat.isActive)); feat.SetActive(false); }
            yield return true; Cost("SSAO", Time1(20));
            foreach (var (feat, on) in ssao) feat.SetActive(on);
            yield return true;
        }
        { int m = asset.msaaSampleCount; asset.msaaSampleCount = 1; yield return true; Cost("MSAA", Time1(20)); asset.msaaSampleCount = m; }
        { add.renderPostProcessing = false; yield return true; Cost("后处理（Bloom/调色）", Time1(20)); add.renderPostProcessing = true; }
        { float s = asset.renderScale; asset.renderScale = .75f; yield return true; Cost("渲染分辨率 → 0.75", Time1(20)); asset.renderScale = s; }
        {
            var off = new List<Light>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.enabled && (l.name.StartsWith("Saloon_Seat_Fill_") || l.name.StartsWith("Saloon_Rack_Fill_") || l.name.StartsWith("Saloon_Ceiling_Glow_"))) { off.Add(l); l.enabled = false; }
            yield return true; Cost($"补光（座椅/行李架/天花辉光 {off.Count} 盏）", Time1(20));
            foreach (var l in off) l.enabled = true;
        }
        {
            var off = new List<Light>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.type != LightType.Directional) { off.Add(l); l.enabled = false; }
            yield return true; Cost($"全部附加光（{off.Count} 盏）", Time1(20));
            foreach (var l in off) l.enabled = true;
        }
        { int mask = cam.cullingMask; cam.cullingMask = 0; yield return true; Log($"  什么都不画: {Time1(20):F2} ms"); cam.cullingMask = mask; }

        SetLevel(level0); lighting.SetSaloonMode(SaloonLightMode.Standard);
        cam.targetTexture = null; RenderTexture.active = null; if (rt != null) rt.Release();
        draw.Dispose();
    }
}
