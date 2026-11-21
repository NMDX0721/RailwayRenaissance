using System;
using System.IO;
using System.Reflection;
using RailwayRenaissance.UI.Tablet.Apps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>相册截图：在真实平板壳里打开相册，逐页截图到 tools/compile/gallery_shots/（2560×1440）。</summary>
[InitializeOnLoad]
public static class TabletGalleryShots
{
    const string Pending = "TabletGalleryShots.Pending";
    const string Output = "tools/compile/gallery_shots";
    static readonly BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly (string page, string album, string file)[] Plan =
    {
        ("albums", null, "01-albums"), ("photos", null, "02-photos"), ("sec:people", null, "03-people"), ("sec:places", null, "04-places"),
        ("sec:memories", null, "05-memories"), ("sec:illust", null, "06-illust"), ("sec:local", null, "07-local"), ("sec:more", null, "08-more"),
        ("album", "cgs", "09-album-cgs"), ("album", "char:laochen", "10-album-char"),
        ("albums", "~top", "11-top-albums"), ("photos", "~top", "12-top-photos"), ("photos", "~topscroll", "13-top-blur"),
    };
    static int stage, frame, shot;
    static double deadline, nextCheck;
    static GameMainUI ui; static UIDocument document; static RenderTexture target;

    static TabletGalleryShots() { Directory.CreateDirectory(Output); Trace("cctor pending=" + SessionState.GetBool(Pending, false)); if (SessionState.GetBool(Pending, false)) Start(); }

    public static void Batch()
    {
        Directory.CreateDirectory(Output);
        SessionState.SetBool(Pending, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Start();
        EditorApplication.isPlaying = true;
    }

    static void Start() { deadline = EditorApplication.timeSinceStartup + 240; EditorApplication.update -= Tick; EditorApplication.update += Tick; }

    static void Finish(int code)
    {
        SessionState.SetBool(Pending, false); EditorApplication.update -= Tick;
        EditorApplication.Exit(code);
    }

    static object Field(string n) => typeof(GameMainUI).GetField(n, Hidden).GetValue(ui);
    static object Call(string n, params object[] a) => typeof(GameMainUI).GetMethod(n, Hidden).Invoke(ui, a);

    static void Capture(string name)
    {
        var prev = RenderTexture.active; RenderTexture.active = target;
        var img = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        img.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); img.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(Path.Combine(Output, name + ".png"), img.EncodeToPNG());
        UnityEngine.Object.Destroy(img);
    }

    static void Trace(string m) { try { File.AppendAllText(Path.Combine(Output, "progress.txt"), DateTime.Now.ToString("HH:mm:ss") + " " + m + Environment.NewLine); } catch (Exception) { } }

    static void Tick()
    {
        try
        {
            Trace("tick stage=" + stage + " playing=" + EditorApplication.isPlaying + " compiling=" + EditorApplication.isCompiling);
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("gallery shots timed out");
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (stage > 0 && Time.frameCount - frame < 25) return;
            switch (stage)
            {
                case 0:
                    // 解锁几张 CG / 场景 / 人物，并造一个本机图片目录，让每一页都有内容
                    foreach (string k in new[] { "ArchiveCG_cg_tea_meet", "ArchiveCG_cg_day0_leave", "ArchiveCG_cg_first_night", "ArchiveScene_station", "ArchiveScene_platform_evening", "ArchiveScene_hangar", "ArchiveScene_lab", "ArchiveChar_laochen", "ArchiveChar_jiaying", "ArchiveChar_suiyue", "ArchiveChar_daoshi" })
                        PlayerPrefs.SetInt(k, 1);
                    GameMainUI.Show(); ui = GameMainUI.Instance;
                    Call("EnsureDesktopBuiltSync");
                    document = (UIDocument)Field("uiDoc");
                    var settings = UnityEngine.Object.Instantiate(document.panelSettings);
                    settings.scaleMode = PanelScaleMode.ConstantPixelSize; settings.scale = 1.5f;   // 2560×1440 的画面等效 1707×960 逻辑像素
                    settings.clearColor = true; settings.colorClearValue = new Color(.06f, .07f, .06f);
                    document.panelSettings = settings;
                    target = new RenderTexture(2560, 1440, 24); target.Create(); settings.targetTexture = target;
                    Call("Unlock");
                    break;
                case 1:
                    Capture("00-desktop");
                    Call("LaunchApp", "相册");
                    break;
                case 2:
                    {
                        var p = Plan[shot];
                        TabletGalleryAppUI.ReviewShow(p.page, p.album);
                        break;
                    }
                case 3:
                    Capture(Plan[shot].file);
                    shot++;
                    if (shot < Plan.Length) { stage = 2; frame = Time.frameCount; return; }   // 回到“切页”阶段
                    stage = 4; frame = Time.frameCount; return;   // 接着走「允许读取本机图片」
                case 4:
                    TabletGalleryLocal.ClearCache();   // 冷启动：缓存清空，才能看到同步进度
                    TabletGalleryAppUI.ReviewShow("sec:local");
                    Capture("14-local-before");        // 授权前的页面
                    TabletGalleryLocal.RequestAccess(_ => { });   // 桌面上直接生效：只读系统「图片」文件夹和玩家添加的文件夹
                    TabletGalleryLocal.Scan();
                    TabletGalleryAppUI.ReviewShow("photos", "~top");
                    break;
                case 5:
                    if (TabletGalleryLocal.Scanning || !TabletGalleryLocal.Syncing) return;
                    break;
                case 6:
                    Capture("15-photos-syncing");      // 同步中途：顶部进度条
                    TabletGalleryAppUI.ReviewShow("sec:local");
                    break;
                case 7:
                    Capture("16-local-syncing");
                    break;
                case 8:
                    if (TabletGalleryLocal.Syncing && EditorApplication.timeSinceStartup < deadline - 20) return;
                    TabletGalleryAppUI.ReviewShow("sec:local");
                    break;
                case 9:
                    Capture("17-local-done");
                    Debug.Log("TabletGalleryShots cache bytes: " + TabletGalleryLocal.CacheBytes() + " files " + TabletGalleryLocal.Files.Count);
                    TabletGalleryLocal.Revoke();   // 截完收回授权（同时清缓存），不改动编辑器里的设置
                    Debug.Log("TabletGalleryShots PASS (cache after revoke: " + TabletGalleryLocal.CacheBytes() + ")");
                    Finish(0);
                    return;
            }
            stage++; frame = Time.frameCount;
        }
        catch (Exception e) { Debug.LogError("TabletGalleryShots FAIL: " + e); Finish(1); }
    }
}
