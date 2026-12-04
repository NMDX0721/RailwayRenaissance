using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using RailwayRenaissance.UI.Tablet.Apps;
using Debug = UnityEngine.Debug;

/// <summary>
/// 探索层/RDA 帧率评审：在 1920×1080 下跑几百帧，输出平均帧时间、generateVisualContent 耗时、GC 次数。
/// 批处理：-executeMethod ExplorePerf.Batch（不能加 -nographics）。结果写入 tools/compile/explore_perf.txt。
/// </summary>
[InitializeOnLoad]
public static class ExplorePerf
{
    private const string PendingKey = "ExplorePerf.Pending";
    private static int stage, startFrame, frames;
    private static double deadline, accDt, maxDt, drawMs0;
    private static int draws0, gc0;
    private static GameMainUI ui;
    private static UIDocument document;
    private static RenderTexture target;
    private static ExploreMapView view;
    private static string report = "";

    static ExplorePerf() { if (SessionState.GetBool(PendingKey, false)) StartChecking(); }

    [MenuItem("Tools/Tablet/Run Explore Perf")]
    public static void Batch()
    {
        SessionState.SetBool(PendingKey, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        StartChecking();
        EditorApplication.isPlaying = true;
    }

    private static void StartChecking()
    {
        stage = 0; startFrame = 0;
        deadline = EditorApplication.timeSinceStartup + 240.0;
        EditorApplication.update -= Check;
        EditorApplication.update += Check;
    }

    private static void Begin() { frames = 0; accDt = 0; maxDt = 0; drawMs0 = ExploreMapView.PerfDrawMs; draws0 = ExploreMapView.PerfDraws; gc0 = GC.CollectionCount(0); }

    private static void End(string label, int needFrames)
    {
        double ms = accDt / Math.Max(1, frames) * 1000.0;
        double draw = (ExploreMapView.PerfDrawMs - drawMs0) / Math.Max(1, ExploreMapView.PerfDraws - draws0);
        string line = $"{label}: frames={frames} avgFrame={ms:F2}ms ({1000.0 / Math.Max(0.01, ms):F0}fps) maxFrame={maxDt * 1000.0:F1}ms drawAvg={draw:F2}ms draws={ExploreMapView.PerfDraws - draws0} gc0={GC.CollectionCount(0) - gc0}";
        report += line + "\n";
        Debug.Log("EXPLORE_PERF " + line);
    }

    private static void Check()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("explore perf timed out");
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;

            if (measuring && target != null)
            {   // 读回 1 像素强制等 GPU，量到含 GPU 的真实帧时间
                var prev = RenderTexture.active; RenderTexture.active = target;
                if (probe == null) probe = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = prev;
            }
            if (measuring && Time.frameCount != lastFrame)
            {
                lastFrame = Time.frameCount;
                accDt += Time.unscaledDeltaTime; maxDt = Math.Max(maxDt, Time.unscaledDeltaTime); frames++;
            }

            switch (stage)
            {
                case 0:
                    GameMainUI.Show();
                    ui = GameMainUI.Instance;
                    typeof(GameMainUI).GetMethod("EnsureDesktopBuiltSync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(ui, null);
                    document = (UIDocument)typeof(GameMainUI).GetField("uiDoc", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ui);
                    var settings = UnityEngine.Object.Instantiate(document.panelSettings);
                    settings.scaleMode = PanelScaleMode.ConstantPixelSize; settings.scale = 1;
                    settings.clearColor = true; settings.colorClearValue = new Color(0.06f, 0.07f, 0.06f);
                    document.panelSettings = settings;
                    target = new RenderTexture(1920, 1080, 24); target.Create();
                    document.panelSettings.targetTexture = target;
                    typeof(GameMainUI).GetMethod("Unlock", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(ui, null);
                    GameData.InitializeIfNeeded();
                    startFrame = Time.frameCount; stage++;
                    break;
                case 1:
                    if (Time.frameCount - startFrame < 20) return;
                    ExploreQuests.ResetForTests();
                    GameMainUI.OpenTabletApp("RDA");
                    startFrame = Time.frameCount; stage++;
                    break;
                case 2:
                    if (Time.frameCount - startFrame < 60) return;
                    view = TabletExploreAppUI.ActiveView;
                    if (view == null) throw new InvalidOperationException("explore view not created");
                    startFrame = Time.frameCount; Begin(); measuring = true; stage++;
                    break;
                case 3: // 静止站台 300 帧
                    if (Time.frameCount - startFrame < 300) return;
                    End("outdoor-idle", 300); measuring = false;
                    view.TeleportToSpot("platform");
                    startFrame = Time.frameCount; Begin(); measuring = true; stage++;
                    break;
                case 4: // 走动 300 帧（沿站台来回）
                    view.Step(new Vector2(((Time.frameCount / 60) & 1) == 0 ? 1f : -1f, 0f), 1f / 60f);
                    if (Time.frameCount - startFrame < 300) return;
                    End("outdoor-walking", 300); measuring = false;
                    view.TeleportToSpot("dispatch_desk");
                    startFrame = Time.frameCount; Begin(); measuring = true; stage++;
                    break;
                case 5: // 室内 200 帧
                    if (Time.frameCount - startFrame < 200) return;
                    End("indoor-dispatch", 200); measuring = false;
                    Directory.CreateDirectory("tools/compile");
                    File.WriteAllText("tools/compile/explore_perf.txt", report);
                    Debug.Log("EXPLORE_PERF_DONE");
                    SessionState.SetBool(PendingKey, false);
                    EditorApplication.isPlaying = false;
                    EditorApplication.Exit(0);
                    break;
            }
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            SessionState.SetBool(PendingKey, false);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(1);
        }
    }

    private static Texture2D probe;
    private static bool measuring;
    private static int lastFrame;
}
