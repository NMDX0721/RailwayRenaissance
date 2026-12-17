using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UIElements;
using RailwayRenaissance.UI.Tablet;
using RailwayRenaissance.UI.Tablet.Account;
using RailwayRenaissance.UI.Tablet.Apps;
using RailwayRenaissance.UI.Tablet.SystemShell;
using UI.Tablet.Rendering;

/// <summary>小米平板系统桌面（模拟经营主界面）。澎湃32·朝鲜特供版 像素演绎。
/// 锁屏(扫脸)→桌面(状态栏+App网格+任务栏)→App窗口。</summary>
public partial class GameMainUI : MonoBehaviour
{
    public static GameMainUI Instance { get; private set; }
    private UIDocument uiDoc;
    private VisualElement root;
    private VisualElement lockScreen;
    private VisualElement desktop;
    private readonly TabletShellState tabletShellState = new TabletShellState();
    private TabletShellView tabletShellView;
    private TabletGaussianBlur blurService;
    private RenderTexture blurCaptureRT;
    private Coroutine blurCaptureCoroutine;
    public TabletPresentationPreferences PresentationPreferences { get; private set; }
#if UNITY_EDITOR
    internal static string PresentationReviewStorage;
    internal static string NotificationReviewStorage;
#endif
    private Font gameFont;
    private FontDefinition Fd() => new FontDefinition { font = gameFont };

    private float clockTimer;

    /// <summary>设备真实电量（0-100）；读不到返回 -1（台式机/Editor 无电池）。</summary>
    public static int GetDeviceBatteryPercent()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        // Windows 电脑：读系统真实电量。台式机没有电池（BatteryFlag=128）或读不到时返回 -1。
        // 之前这里的 SYSTEM_POWER_STATUS 少了末尾的 BatteryFullLifeTime（共 12 字节），API 写越界导致 native 崩；已补全。
        try
        {
            var sps = new SYSTEM_POWER_STATUS();
            if (GetSystemPowerStatus(ref sps) && (sps.BatteryFlag & 128) == 0 && sps.BatteryLifePercent <= 100)
                return sps.BatteryLifePercent;
            return -1;
        }
        catch (System.Exception)
        {
            return -1;
        }
#else
        // Android / 其他平台：走 Unity API（读不到为 -1）
        float lvl = SystemInfo.batteryLevel;
        if (lvl >= 0f) return Mathf.RoundToInt(lvl * 100f);
        return -1;
#endif
    }

    /// <summary>设备电量 0..1，读不到为 -1（给设置页等按 Unity 习惯用）。</summary>
    public static float GetDeviceBatteryLevel01()
    {
        int p = GetDeviceBatteryPercent();
        return p < 0 ? -1f : p / 100f;
    }

    public static BatteryStatus GetDeviceBatteryStatus()
    {
        int p = GetDeviceBatteryPercent();
        if (p < 0) return BatteryStatus.Unknown;
        if (GetDeviceCharging()) return p >= 100 ? BatteryStatus.Full : BatteryStatus.Charging;
        return BatteryStatus.Discharging;
    }

    /// <summary>是否正在充电（插着电源）。没有电池的设备返回 false，由调用方按“无电量数据”处理。</summary>
    public static bool GetDeviceCharging()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            var sps = new SYSTEM_POWER_STATUS();
            if (GetSystemPowerStatus(ref sps) && (sps.BatteryFlag & 128) == 0)
                return sps.ACLineStatus == 1 || (sps.BatteryFlag & 8) != 0;
            return false;
        }
        catch (System.Exception)
        {
            return false;
        }
#else
        var st = SystemInfo.batteryStatus;
        return st == BatteryStatus.Charging || st == BatteryStatus.Full;
#endif
    }

    /// <summary>状态栏电量徽标文字：参考 HyperOS 的圆角电量徽标，只显示百分比数字。</summary>
    private static string FormatBattBadge(int pct) => pct < 0 ? string.Empty : pct.ToString();

    // 电量徽标（对照 HyperOS 状态栏）：一块圆角实心块，里面只放电量数字；亮背景用深块白字，暗背景用白块深字。
    // 低电量（≤15% 且没在充电）整块转红；充电时数字左侧出现绿色闪电；没有电量读数时只画“外接电源”闪电。
    private static readonly Color BatteryLowColor = new Color(0.90f, 0.27f, 0.25f, 1f);
    private static readonly Color BatteryChargeColor = new Color(0.30f, 0.80f, 0.42f, 1f);
    private int statusBattPct = -1;
    private bool statusBattCharging;
    private bool statusInkDark;

    /// <summary>超级岛激活且未展开时，岛盖在日期的位置，日期淡出；展开成居中大岛或没有岛时日期可见。</summary>
    private bool statusDateWasExpanded;
    private bool? statusDateCovered;
    private void UpdateStatusDateCover()
    {
        if (statusDate == null) return;
        bool covered = SuperIsland != null
            && SuperIsland.PrimaryType != RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandAppType.None
            && !SuperIsland.IsExpanded;
        bool wasExpanded = statusDateWasExpanded;
        statusDateWasExpanded = SuperIsland != null && SuperIsland.IsExpanded;
        if (statusDateCovered == covered) return;
        statusDateCovered = covered;
        // 盖上：日期先淡出（岛稍后浮现）；揭开：岛先淡出，日期稍后回来
        // 三种过渡：岛出现（日期立刻淡出）；岛展开（卡片飞出，日期稍后回来）；卡片收回岛（日期在卡片快到位时才淡出）
        int dateDelay = covered ? (wasExpanded ? 120 : 0) : 140;
        statusDate.style.transitionDelay = new List<TimeValue> { new TimeValue(RailwayRenaissance.UI.Tablet.TabletTheme.MotionMs(dateDelay), TimeUnit.Millisecond) };
        statusDate.style.opacity = covered ? 0f : 1f;
    }

    private void RefreshBatteryColors()
    {
        if (statusBattBox == null) return;
        bool low = statusBattPct >= 0 && !statusBattCharging && statusBattPct <= 15;
        // 药丸形电池：底槽半透明，电量部分实心；数字压在实心上用反色，电量少时数字落在底槽上用字色
        Color track, fill, onFill, onTrack;
        if (statusInkDark)
        {
            track = new Color(0.10f, 0.10f, 0.12f, 0.22f); fill = new Color(0.10f, 0.10f, 0.12f, 0.90f);
            onFill = Color.white; onTrack = new Color(0.10f, 0.10f, 0.12f, 1f);
        }
        else
        {
            track = new Color(1f, 1f, 1f, 0.30f); fill = new Color(1f, 1f, 1f, 0.94f);
            onFill = new Color(0.12f, 0.12f, 0.14f, 1f); onTrack = Color.white;
        }
        if (low) { fill = BatteryLowColor; onFill = Color.white; }
        else if (statusBattCharging) { fill = BatteryChargeColor; onFill = Color.white; onTrack = Color.white; track = new Color(0.10f, 0.12f, 0.11f, 0.72f); }
        statusBattBox.style.backgroundColor = track;
        if (statusBattFill != null)
        {
            statusBattFill.style.backgroundColor = fill;
            statusBattFill.style.width = Length.Percent(Mathf.Clamp(statusBattPct, 0, 100));
        }
        if (statusBattNub != null) statusBattNub.style.backgroundColor = statusBattPct >= 99 ? fill : new Color(track.r, track.g, track.b, Mathf.Min(1f, track.a + 0.18f));
        if (statusBatt != null) statusBatt.style.color = (statusBattCharging ? onTrack : (statusBattPct >= 48 || low) ? onFill : onTrack);
    }

    // 状态栏右侧的真实状态图标：静音 / 蓝牙 / Wi-Fi / 飞行模式，跟控制中心的开关联动
    private RailwayRenaissance.UI.Tablet.TabletIconElement statusMuteIcon, statusBtIcon, statusWifiIcon, statusAirIcon;
    private VisualElement statusBattFill, statusBattNub, statusSpeedBox, statusVpnBox;
    private Label statusSpeedNum, statusSpeedUnit, statusVpnLabel;
    private Color statusGlyphInk = GlassText;

    private RailwayRenaissance.UI.Tablet.TabletIconElement MakeStatusGlyph(RailwayRenaissance.UI.Tablet.TabletIconKind kind, string name, VisualElement parent)
    {
        var g = new RailwayRenaissance.UI.Tablet.TabletIconElement(kind, 18, statusGlyphInk) { name = name, pickingMode = PickingMode.Ignore };
        g.style.marginRight = 9;
        g.style.display = DisplayStyle.None;
        parent.Add(g);
        return g;
    }

    private void RefreshStatusGlyphs()
    {
        if (statusWifiIcon == null) return;
        statusAirIcon.style.display = RailwayRenaissance.UI.Tablet.SystemShell.TabletConnectivity.Airplane ? DisplayStyle.Flex : DisplayStyle.None;
        statusMuteIcon.style.display = GameData.MasterVolume <= 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
        statusBtIcon.style.display = RailwayRenaissance.UI.Tablet.SystemShell.TabletConnectivity.BluetoothOn ? DisplayStyle.Flex : DisplayStyle.None;
        statusWifiIcon.style.display = RailwayRenaissance.UI.Tablet.SystemShell.TabletConnectivity.WifiOn ? DisplayStyle.Flex : DisplayStyle.None;
        bool online = RailwayRenaissance.UI.Tablet.SystemShell.TabletConnectivity.WifiOn || RailwayRenaissance.UI.Tablet.SystemShell.TabletConnectivity.MobileOn;
        if (statusSpeedBox != null)
        {
            statusSpeedBox.style.display = online ? DisplayStyle.Flex : DisplayStyle.None;
            float t = Time.unscaledTime;
            float kb = 6f + 180f * Mathf.Pow(Mathf.PerlinNoise(t * 0.35f, 3.1f), 2.2f) + 20f * Mathf.PerlinNoise(t * 1.7f, 9.4f);
            if (kb >= 1000f) { statusSpeedNum.text = (kb / 1024f).ToString("0.0"); statusSpeedUnit.text = "MB/s"; }
            else { statusSpeedNum.text = kb.ToString("0.0"); statusSpeedUnit.text = "KB/s"; }
            statusSpeedNum.style.color = statusSpeedUnit.style.color = statusGlyphInk;
            statusVpnBox.style.display = online ? DisplayStyle.Flex : DisplayStyle.None;
            statusVpnBox.style.backgroundColor = statusGlyphInk;
            statusVpnLabel.style.color = statusGlyphInk.r > 0.5f ? new Color(0.12f, 0.12f, 0.14f, 1f) : Color.white;
        }
        statusMuteIcon.IconColor = statusBtIcon.IconColor = statusWifiIcon.IconColor = statusAirIcon.IconColor = statusGlyphInk;
    }

    private void ApplyBatteryBadge(int pct)
    {
        statusBattPct = pct;
        statusBattCharging = pct >= 0 && GetDeviceCharging();
        if (statusBatt != null) statusBatt.text = FormatBattBadge(pct);
        if (statusBattBox != null) statusBattBox.style.display = pct < 0 ? DisplayStyle.None : DisplayStyle.Flex;
        if (statusBattNub != null) statusBattNub.style.display = pct < 0 ? DisplayStyle.None : DisplayStyle.Flex;
        if (statusBattBolt != null) statusBattBolt.style.display = (pct < 0 || statusBattCharging) ? DisplayStyle.Flex : DisplayStyle.None;
        RefreshBatteryColors();
    }

    private static string FormatBatt(int pct)
    {
        if (pct < 0) return "⚡ 电源";
        int filled = Mathf.Clamp(Mathf.RoundToInt(pct / 20f), 0, 5);
        return new string('▮', filled) + new string('▯', 5 - filled) + $" {pct}%";
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(ref SYSTEM_POWER_STATUS sps);
#endif

    public static void Show()
    {
        if (Instance == null)
        {
            var go = new GameObject("GameMainUI");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameMainUI>();
            // 首次构建很重且与 VN 退出路径相关：托管异常兜住并留日志，避免整局卡退无痕迹
            try
            {
                Instance.Init();
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[GameMainUI] Init failed: " + ex);
                Instance = null;
                Object.Destroy(go);
                return;
            }
        }
        if (Instance != null)
        {
            // 显示即同步时钟（此路径不经过 ShowLockScreen）
            var now = System.DateTime.Now.ToString("HH:mm");
            var lc = Instance.lockScreen?.Q<Label>("lock-clock");
            if (lc != null) lc.text = now;
            if (Instance.statusClock != null) Instance.statusClock.text = now;
        }
        // 每次进入从锁屏开始（首次进入体验扫脸）
        if (Instance.lockScreen != null && !Instance.unlocked &&
            Instance.root.style.display == DisplayStyle.None)
            Instance.ShowLockScreen();
        Instance.root.style.display = DisplayStyle.Flex;
        if (Instance.unlocked && Instance.activeTabletTask?.Root != null)
        {
            Instance.RefreshProgressDependentTask(Instance.activeTabletTask);
            NotifyTaskLifecycle(() => Instance.activeTabletTask.Lifecycle.OnForeground(Instance.activeTabletTask.Root));
        }
        // 锁屏已显示 → 后台错帧加载桌面（中间页先行，性能与体验）
        Instance.EnsureDesktopBuilt();
    }

    public void Hide()
    {
        TabletXiaomiSignIn.Dismiss();
        ClearVnTipsOrigin();
        if (unlocked && activeTabletTask?.Root != null)
            NotifyTaskLifecycle(() => activeTabletTask.Lifecycle.OnBackground(activeTabletTask.Root));
        ++wakeVersion;
        faceScanning = faceReady = unlockRequested = false;
        ResetSystemGesture();
        CancelTabletRebind();
        tabletShellState.ClosePanel();
        if (blurCaptureCoroutine != null) { StopCoroutine(blurCaptureCoroutine); blurCaptureCoroutine = null; }
        tabletShellView?.ClearBlurredBackground();
        if (root != null) root.style.display = DisplayStyle.None;
    }

    private void OnDisable()
    {
        if (Instance == this)
        {
            RestoreOverlayWorldCamera();
            overlayChrome?.RemoveFromHierarchy();
            hardwareChrome?.RemoveFromHierarchy();
            RailwayRenaissance.UI.Interact.InteractPanel.SetTabletRailHidden(false);
        }
        if (activeTabletTask?.Root != null)
            NotifyTaskLifecycle(() => activeTabletTask.Lifecycle.OnBackground(activeTabletTask.Root));
        ResetSystemGesture();
        CancelTabletRebind();
        if (blurCaptureCoroutine != null) { StopCoroutine(blurCaptureCoroutine); blurCaptureCoroutine = null; }
        ReleaseCaptureRT();
    }

    private void OnDestroy()
    {
        foreach (TabletTaskSession task in tabletTasks)
            NotifyTaskLifecycle(() => task.Lifecycle.OnClosed(task.Root));
        tabletTasks.Clear();
        TabletSystemToolsAppUI.SetToastHandler(null);
        if (PresentationPreferences != null) PresentationPreferences.Changed -= ApplyPresentation;
        RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationOptions.Changed -= ApplyNavigationExtras;
        tabletShellState.Changed -= OnShellStateChanged;
        Application.memoryUsageChanged -= OnTabletMemoryUsageChanged;
        if (blurCaptureCoroutine != null) { StopCoroutine(blurCaptureCoroutine); blurCaptureCoroutine = null; }
        ReleaseCaptureRT();
        if (blurService != null) { blurService.Dispose(); blurService = null; }
        tabletShellView?.Dispose();
        if (Instance == this) Instance = null;
    }

    public bool unlocked;
    public bool IsLocked() => !unlocked;

    private static readonly Color Paper = new Color(0.95f, 0.93f, 0.88f, 1f);   // 壁纸基底（江南水乡淡纸色）
    private static readonly Color Ink = new Color(0.12f, 0.12f, 0.14f, 1f);     // 墨色
    private static readonly Color Accent = new Color(0.85f, 0.45f, 0.15f, 1f);  // 澎湃橙（像素演绎）

    // 液态玻璃色彩系统
    private static readonly Color GlassBg = new Color(0.06f, 0.05f, 0.07f, 0.75f);       // 面板/窗口半透明背景
    private static readonly Color GlassBgLight = new Color(1f, 1f, 1f, 0.35f);            // 小部件半透明白
    private static readonly Color GlassBgSoft = new Color(1f, 1f, 1f, 0.08f);             // 设置项微透明
    private static readonly Color GlassBgHover = new Color(1f, 1f, 1f, 0.12f);            // 设置项hover
    private static readonly Color GlassBorder = new Color(1f, 1f, 1f, 0.2f);              // 半透明边框
    private static readonly Color GlassBorderSoft = new Color(1f, 1f, 1f, 0.12f);         // 柔和边框
    private static readonly Color GlassShadow = new Color(0f, 0f, 0f, 0.5f);              // 窗口阴影色
    private static readonly Color GlassAccent = new Color(0.7f, 0.85f, 1f, 0.9f);         // 蓝色强调
    private static readonly Color GlassText = new Color(1f, 1f, 1f, 0.9f);                // 主文字
    private static readonly Color GlassTextDim = new Color(1f, 1f, 1f, 0.5f);             // 次文字
    private static readonly Color GlassTextMuted = new Color(1f, 1f, 1f, 0.35f);           // 弱化说明文字
    private static readonly Color GlassMask = new Color(0f, 0f, 0f, 0.55f);               // 遮罩层

    // HyperOS / 安卓原生浅色设计体系 Tokens（T298 规范）
    private static readonly Color SurfaceApp = new Color(0.97f, 0.97f, 0.98f, 1f);        // #F7F7F9 应用内容区纯白/极浅底
    private static readonly Color SurfaceTopBar = new Color(1f, 1f, 1f, 1f);               // #FFFFFF 顶栏白底
    private static readonly Color SurfaceCard = new Color(1f, 1f, 1f, 1f);                 // #FFFFFF 卡片纯白底
    private static readonly Color SurfaceCardSoft = new Color(0.94f, 0.94f, 0.96f, 0.85f); // #F0F0F5 浅灰软卡片
    private static readonly Color SurfaceHover = new Color(0.93f, 0.93f, 0.95f, 1f);       // #EDEDEF 悬浮或选中浅灰
    private static readonly Color BorderCard = new Color(0.90f, 0.90f, 0.92f, 1f);         // #E5E5EB 1px 卡片边框
    private static readonly Color BorderDivider = new Color(0.92f, 0.92f, 0.94f, 1f);      // #EBEBEF 分隔线
    private static readonly Color InkPrimary = new Color(0.10f, 0.10f, 0.10f, 1f);         // #1A1A1A 主文字
    private static readonly Color InkSecondary = new Color(0.42f, 0.42f, 0.44f, 1f);       // #6B6B6B 次文字
    private static readonly Color InkTertiary = new Color(0.61f, 0.61f, 0.63f, 1f);        // #9B9B9B 弱化文字/占位
    private static readonly Color SectionHeaderColor = new Color(0.54f, 0.56f, 0.60f, 1f); // #8A8F98 分组标题浅灰蓝
    private static readonly Color AccentSystem = new Color(0.72f, 0.52f, 0.23f, 1f);       // #B8843A 本作琥珀强调色（开关/选中态）

    // 归途与传统质感调色板（借蔚蓝档案两级结构，使用本作深棕调色体系）
    private static readonly Color BrownDark = new Color(0.23f, 0.13f, 0.06f, 0.95f);    // #3A2010 深棕
    private static readonly Color BrownWarm = new Color(0.42f, 0.27f, 0.14f, 0.9f);     // #6B4423 暖棕
    private static readonly Color AmberAccent = new Color(0.72f, 0.52f, 0.23f, 1f);      // #B8843A 琥珀
    private static readonly Color RicePaperLight = new Color(0.91f, 0.85f, 0.75f, 1f);   // #E8D8C0 米白
    private static readonly Color CrimsonSeal = new Color(0.55f, 0.23f, 0.16f, 1f);     // #8B3A2A 暗红印章
    private static readonly Color GoldTrimColor = new Color(0.83f, 0.66f, 0.26f, 1f);    // #D4A843 金
    private static readonly Color DeepRail = new Color(0.10f, 0.16f, 0.23f, 0.95f);      // #1A2A3A 深蓝底衬

    // 按键重绑定缓存与支持
    private static readonly KeyCode[] AllKeyCodes = AllKeyCodesInit();
    private static KeyCode[] AllKeyCodesInit()
    {
        var values = System.Enum.GetValues(typeof(KeyCode));
        var list = new System.Collections.Generic.List<KeyCode>();
        foreach (var v in values)
        {
            var k = (KeyCode)v;
            if (k != KeyCode.None) list.Add(k);
        }
        return list.ToArray();
    }

    /// <summary>阶段一（轻量，退出关键路径）：文档+锁屏——document/lock 段经日志验证从未崩；桌面/应用层错帧后台加载。</summary>
    private void Init()
    {
        MigrateUsername();
        TraceLog.L("[GameMainUI] Init: migrate ok");
        gameFont = RailwayRenaissance.UI.Tablet.TabletFonts.Ui();
        string presentationPath = System.IO.Path.Combine(Application.persistentDataPath, "TabletSystem", "presentation-v1.json");
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(PresentationReviewStorage)) presentationPath = PresentationReviewStorage;
#endif
        PresentationPreferences = new TabletPresentationPreferences(presentationPath);
        PresentationPreferences.Changed += ApplyPresentation;
        RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationOptions.Changed += ApplyNavigationExtras;
        string notificationPath = System.IO.Path.Combine(Application.persistentDataPath, "TabletSystem", "notifications-v1.json");
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(NotificationReviewStorage)) notificationPath = NotificationReviewStorage;
#endif
        tabletShellState.InitializeStorage(notificationPath);
        TabletSystemToolsAppUI.SetToastHandler(ShowBackupToast);
        tabletShellState.Changed += OnShellStateChanged;
        Application.memoryUsageChanged += OnTabletMemoryUsageChanged;
        TraceLog.L("[GameMainUI] Init: font loaded=" + (gameFont != null));
        BuildDocument();
        TraceLog.L("[GameMainUI] Init: document ok");
        BuildLockScreen();
        TraceLog.L("[GameMainUI] Init: lock ok");
        ShowLockScreen();
        ApplyPresentation();
        TraceLog.L("[GameMainUI] Init: phase1 done (desktop pending)");
    }

    private bool desktopBuilt;
    private bool desktopBuilding;

    /// <summary>确保桌面/应用层已构建：锁屏先显示一帧，再于后台构建（用户方案：中间页先行，桌面后台加载）。</summary>
    public void EnsureDesktopBuilt()
    {
        if (desktopBuilt || desktopBuilding) return;
        desktopBuilding = true;
        StartCoroutine(BuildDesktopAsync());
    }

    private System.Collections.IEnumerator BuildDesktopAsync()
    {
        yield return null; // 先让锁屏渲染出来（用户立刻看到中间页，而非黑屏）
        if (desktopBuilt) { desktopBuilding = false; yield break; } // 百科直达（OpenTipsPage）可能已同步构建完
        TraceLog.L("[GameMainUI] DesktopAsync: start (background)");
        BuildDesktop();
        TraceLog.L("[GameMainUI] DesktopAsync: desktop ok");
        yield return null;
        if (desktopBuilt) { desktopBuilding = false; yield break; } // 同上，App层已由同步路径补齐
        BuildAppLayer();
        TraceLog.L("[GameMainUI] DesktopAsync: apps ok");
        desktopBuilt = true;
        desktopBuilding = false;
    }

    /// <summary>预热：进 VN 时提前构建平板（隐藏态），退出剧情时只 Show 不再 Init——把重型构建挪出退出关键路径。</summary>
    public static void Preload()
    {
        if (Instance != null) return;
        var go = new GameObject("GameMainUI");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<GameMainUI>();
        try
        {
            Instance.Init();
            TraceLog.L("[GameMainUI] Preload ok (root hidden)");
        }
        catch (System.Exception ex)
        {
            TraceLog.L("[GameMainUI] Preload FAILED: " + ex);
            Instance = null;
            UnityEngine.Object.Destroy(go);
        }
    }

    private void MigrateUsername()
    {
        // 迁移旧登录系统的用户名到小米账号体系
        if (!PlayerPrefs.HasKey("XiaomiAccount") && PlayerPrefs.HasKey("Username"))
        {
            PlayerPrefs.SetString("XiaomiAccount", PlayerPrefs.GetString("Username"));
            PlayerPrefs.Save();
        }
        if (!PlayerPrefs.HasKey("XiaomiAccount"))
        {
            PlayerPrefs.SetString("XiaomiAccount", "旅人");
            PlayerPrefs.Save();
        }
    }

    private void BuildDocument()
    {
        var canvasObj = new GameObject("GameMainCanvas");
        DontDestroyOnLoad(canvasObj);
        var canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
        canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        if (TraceLog.ConsoleVerbose) Debug.Log("[GameMainUI] BuildDocument: canvas ok");

        var panelSettings = Resources.Load<PanelSettings>("UI/TitleScreenPanelSettings");
        if (TraceLog.ConsoleVerbose) Debug.Log("[GameMainUI] BuildDocument: panelSettings=" + (panelSettings != null));
        uiDoc = canvasObj.AddComponent<UIDocument>();
        if (TraceLog.ConsoleVerbose) Debug.Log("[GameMainUI] BuildDocument: uidoc added");
        // 平板整体比标题界面再放大约 15%：只改自己的 PanelSettings 副本，共享资源不动。
        // 参考高度 700、按高度匹配 → 逻辑画布约 1240×700（1080p 窗口下缩放约 1.55）。
        if (panelSettings != null)
        {
            panelSettings = Object.Instantiate(panelSettings);
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1245, 700);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 1f;
        }
        uiDoc.panelSettings = panelSettings;
        uiDoc.visualTreeAsset = null;
        root = uiDoc.rootVisualElement;
        TabletChineseInputRules.Attach(root);
        var scrollStyle = Resources.Load<StyleSheet>("UI/TabletScrollbars");
        if (scrollStyle != null) root.styleSheets.Add(scrollStyle);
        if (TraceLog.ConsoleVerbose) Debug.Log("[GameMainUI] BuildDocument: root=" + (root != null));
        root.style.display = DisplayStyle.None;
    }

    private VisualElement lockArtwork, lockContent, lockFace, lockPointerIcon, lockPowerHint;
    private Label lockHint;
    private bool hardwareOpened, screenOff, faceScanning, faceReady, unlockRequested;
    private int wakeVersion;
    private float lockDownY;
    private int lockPointerId = -1;

    private void BuildLockScreen()
    {
        lockScreen = LockFill(new VisualElement { name = "tablet-lock" });
        lockScreen.pickingMode = PickingMode.Position;
        lockScreen.focusable = true;
        lockScreen.style.backgroundColor = new Color(.010f, .014f, .020f);
        root.Add(lockScreen);

        const string resource = "Wallpapers/wufeng_lock_blue_hour";
        var wallpaper = Resources.Load<Texture2D>(resource) ??
            Resources.Load<Texture2D>("Wallpapers/wufeng_first_snow");
        lockArtwork = LockFill(new Image { name = "tablet-lock-art", image = wallpaper, scaleMode = ScaleMode.ScaleAndCrop });
        lockScreen.Add(lockArtwork);
        var dim = LockFill(new VisualElement { name = "tablet-lock-wallpaper-dim" });
        lockScreen.Add(dim);

        lockContent = LockFill(new VisualElement { name = "tablet-lock-content" });
        lockContent.style.alignItems = Align.Center;
        lockContent.style.paddingTop = Length.Percent(5.1f);
        lockContent.style.paddingBottom = 32;
        lockScreen.Add(lockContent);

        var face = new VisualElement { name = "face-frame", pickingMode = PickingMode.Ignore };
        face.style.position = Position.Relative;
        face.style.width = face.style.height = 48;
        face.style.alignItems = Align.Center;
        face.style.justifyContent = Justify.Center;
        lockContent.Add(face);
        lockFace = LockFill(new VisualElement { name = "tablet-face-halo" });
        lockFace.style.borderTopLeftRadius = lockFace.style.borderTopRightRadius =
            lockFace.style.borderBottomLeftRadius = lockFace.style.borderBottomRightRadius = 24;
        lockFace.style.borderTopWidth = lockFace.style.borderBottomWidth =
            lockFace.style.borderLeftWidth = lockFace.style.borderRightWidth = 1.5f;
        lockFace.style.borderTopColor = lockFace.style.borderBottomColor =
            lockFace.style.borderLeftColor = lockFace.style.borderRightColor = new Color(.72f, .87f, 1f, .8f);
        face.Add(lockFace);
        lockPointerIcon = new VisualElement { pickingMode = PickingMode.Ignore };
        face.Add(lockPointerIcon);

        var date = LockLabel("lock-date", 18, new Color(.90f, .94f, 1f));
        date.style.marginTop = 13;
        lockContent.Add(date);
        var clock = LockLabel("lock-clock", 110, Color.white);
        clock.style.unityFontStyleAndWeight = FontStyle.Bold;
        clock.style.marginTop = -8;
        lockContent.Add(clock);

        var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
        spacer.style.flexGrow = 1;
        lockContent.Add(spacer);
        lockHint = LockLabel("lock-hint", 16, new Color(.94f, .96f, 1f));
        lockContent.Add(lockHint);
        var handle = new VisualElement { pickingMode = PickingMode.Ignore };
        handle.style.width = 84;
        handle.style.height = 3;
        handle.style.marginTop = 12;
        handle.style.backgroundColor = new Color(.92f, .95f, 1f, .75f);
        handle.style.borderTopLeftRadius = handle.style.borderTopRightRadius =
            handle.style.borderBottomLeftRadius = handle.style.borderBottomRightRadius = 2;
        lockContent.Add(handle);

        lockPowerHint = LockLabel("lock-power-hint", 15, new Color(.62f, .67f, .74f));
        lockPowerHint.style.position = Position.Absolute;
        lockPowerHint.style.left = lockPowerHint.style.right = 0;
        lockPowerHint.style.bottom = 34;
        lockScreen.Add(lockPowerHint);

        lockScreen.RegisterCallback<PointerDownEvent>(e =>
        {
            if (e.button != 0) return;
            lockPointerId = e.pointerId;
            lockDownY = e.position.y;
        });
        lockScreen.RegisterCallback<PointerUpEvent>(e =>
        {
            if (e.pointerId != lockPointerId) return;
            lockPointerId = -1;
            if (lockDownY - e.position.y > 32) Unlock();
        });
        lockScreen.RegisterCallback<PointerCancelEvent>(_ => lockPointerId = -1);
        lockScreen.RegisterCallback<ClickEvent>(_ =>
        {
            if (screenOff && !HasProjectedPowerKey) PressTabletPower();
            else Unlock();
        });
        root.RegisterCallback<KeyDownEvent>(evt =>
        {
            if (recentTasksOverlay != null && recentsOpen)
            {
                if (evt.keyCode == KeyCode.Escape) { rebindConsumedFrame = Time.frameCount; CloseRecentTasks(); evt.StopImmediatePropagation(); return; }
                if (!(evt.target is VisualElement focused) || !recentTasksOverlay.Contains(focused))
                    evt.StopImmediatePropagation();
                return;
            }
            if (evt.keyCode == KeyCode.Escape && tabletShellState.ClosePanel())
            {
                rebindConsumedFrame = Time.frameCount;
                evt.StopImmediatePropagation();
                return;
            }
            if (tabletShellState.Panel != TabletSystemPanel.None)
            {
                if (evt.target is VisualElement target && root.Q("tablet-shell-root") != null &&
                    !root.Q("tablet-shell-root").Contains(target)) evt.StopImmediatePropagation();
                return;
            }
            if (rebindConsumedFrame == Time.frameCount)
            {
                evt.StopImmediatePropagation();
                return;
            }
            if (evt.keyCode == KeyCode.Escape && TabletXiaomiSignIn.HandleBack())
            {
                rebindConsumedFrame = Time.frameCount;
                evt.StopImmediatePropagation();
                return;
            }
            if (TabletSettingsAppUI.TabletRebindAction != null && evt.keyCode != KeyCode.None)
            {
                var callback = TabletSettingsAppUI.TabletRebindAction;
                TabletSettingsAppUI.TabletRebindAction = null;
                rebindConsumedFrame = Time.frameCount;
                callback(evt.keyCode);
                evt.StopImmediatePropagation();
            }
        }, TrickleDown.TrickleDown);
        root.RegisterCallback<KeyDownEvent>(evt =>
        {
            if (evt.keyCode == KeyCode.Space && !unlocked && lockScreen.style.display == DisplayStyle.Flex)
            {
                Unlock();
                evt.StopPropagation();
            }
            else if (unlocked && evt.keyCode == KeyCode.Escape && !dispatchingSystemBack &&
                     TabletSettingsAppUI.TabletRebindAction == null)
            {
                if (recentTasksOverlay != null && recentsOpen)
                {
                    rebindConsumedFrame = Time.frameCount;
                    CloseRecentTasks();
                    evt.StopPropagation();
                }
                else if (activeTabletTask != null)
                {
                    rebindConsumedFrame = Time.frameCount;
                    if (!ReturnToPreviousTabletPage()) ReturnToTabletHome();
                    evt.StopPropagation();
                }
            }
        });
        root.RegisterCallback<PointerDownEvent>(OnSystemPointerDown, TrickleDown.TrickleDown);
        root.RegisterCallback<PointerMoveEvent>(OnSystemPointerMove, TrickleDown.TrickleDown);
        root.RegisterCallback<PointerUpEvent>(OnSystemPointerUp, TrickleDown.TrickleDown);
        root.RegisterCallback<PointerCancelEvent>(evt =>
        {
            activeTouchPointers.Remove(evt.pointerId);
            tabletEdgeGesture.Cancel(evt.pointerId);
        }, TrickleDown.TrickleDown);
        root.RegisterCallback<GeometryChangedEvent>(evt =>
        {
            if (Mathf.Abs(evt.newRect.width - evt.oldRect.width) > 1f ||
                Mathf.Abs(evt.newRect.height - evt.oldRect.height) > 1f)
            {
                ResetSystemGesture();
            }
        });
        root.RegisterCallback<ClickEvent>(evt =>
        {
            if (!suppressNextGestureClick) return;
            suppressNextGestureClick = false;
            evt.StopImmediatePropagation();
        }, TrickleDown.TrickleDown);
    }

    private static VisualElement LockFill(VisualElement element)
    {
        element.style.position = Position.Absolute;
        element.style.top = element.style.bottom = element.style.left = element.style.right = 0;
        element.pickingMode = PickingMode.Ignore;
        return element;
    }

    private Label LockLabel(string name, int size, Color color)
    {
        var label = new Label { name = name, pickingMode = PickingMode.Ignore };
        label.style.unityFontDefinition = Fd();
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        label.style.fontSize = size;
        label.style.color = color;
        label.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 4, color = new Color(0, 0, 0, .46f) };
        return label;
    }

    private void ShowLockScreen()
    {
        TabletXiaomiSignIn.Dismiss();
        ++wakeVersion;
        faceScanning = faceReady = unlockRequested = false;
        ResetSystemGesture();
        CancelTabletRebind();
        CloseRecentTasks();
        tabletShellState.ClosePanel();
        unlocked = false;
        tabletShellView?.SetVisible(false);
        if (desktop != null) desktop.style.display = DisplayStyle.None;
        if (activeTabletTask?.Root != null) activeTabletTask.Root.style.display = DisplayStyle.None;
        lockScreen.style.transitionDuration = new List<TimeValue> { new TimeValue(0) };
        lockArtwork.style.transitionDuration = new List<TimeValue> { new TimeValue(0) };
        lockArtwork.style.opacity = 1;
        lockScreen.style.opacity = 1;
        lockScreen.style.translate = new Translate(0, 0);
        lockScreen.style.display = DisplayStyle.Flex;
        lockScreen.pickingMode = PickingMode.Position;
        lockScreen.BringToFront();
        lockArtwork.style.display = lockContent.style.display = screenOff ? DisplayStyle.None : DisplayStyle.Flex;
        lockScreen.Q("tablet-lock-wallpaper-dim").style.display = screenOff ? DisplayStyle.None : DisplayStyle.Flex;
        lockPowerHint.style.display = screenOff ? DisplayStyle.Flex : DisplayStyle.None;
        ((Label)lockPowerHint).text = HasProjectedPowerKey ? "点击侧键亮屏" : "轻触亮屏";
        var now = TabletDateTime.Now;
        lockScreen.Q<Label>("lock-clock").text = System.DateTime.Now.ToString("HH:mm");
        lockScreen.Q<Label>("lock-date").text = $"{now.Month}月{now.Day}日 · {TabletDateTime.WeekdayLong(now)}";
        lockHint.text = "轻触或上滑";
        ShowLockGlyph(TabletIconKind.Lock);
        lockFace.style.opacity = 0;
        lockFace.style.scale = new Scale(Vector3.one);
        RefreshNavigationMode();
        RefreshOverlayChrome();
    }

    private void ShowLockGlyph(TabletIconKind glyph)
    {
        lockPointerIcon.Clear();
        lockPointerIcon.Add(new TabletIconElement(glyph, 24, new Color(.94f, .97f, 1f)) { pickingMode = PickingMode.Ignore });
    }

    private void PressTabletPower()
    {
        if (!overlayActive || overlayAnimating) return;
        RailwayRenaissance.Cab.HeldTablet.PressKey(0);
        if (!screenOff && unlocked && activeTabletTask?.Root != null)
            NotifyTaskLifecycle(() => activeTabletTask.Lifecycle.OnBackground(activeTabletTask.Root));
        screenOff = !screenOff;
        ShowLockScreen();
        if (!screenOff)
        {
            if (PresentationPreferences?.ReduceMotion != true)
            {
                lockArtwork.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity") };
                lockArtwork.style.transitionDuration = new List<TimeValue> { new TimeValue(200, TimeUnit.Millisecond) };
                lockArtwork.style.opacity = 0;
                int version = wakeVersion;
                lockArtwork.schedule.Execute(() => { if (version == wakeVersion) lockArtwork.style.opacity = 1; }).ExecuteLater(16);
            }
            lockScreen.Focus();
            StartTabletFaceScan();
        }
    }

    private void Unlock()
    {
        if (unlocked || screenOff) return;
        unlockRequested = true;
        if (faceReady) FinishTabletUnlock(true);
        else if (!faceScanning) StartTabletFaceScan();
    }

    private void StartTabletFaceScan()
    {
        if (screenOff || unlocked || faceScanning || faceReady) return;
        faceScanning = true;
        int version = wakeVersion;
        bool reduced = PresentationPreferences?.ReduceMotion == true;
        int duration = reduced ? 0 : 430;
        lockHint.text = "正在识别人脸";
        ShowLockGlyph(TabletIconKind.FaceId);
        lockFace.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("scale"), new StylePropertyName("opacity") };
        lockFace.style.transitionDuration = new List<TimeValue> { new TimeValue(duration, TimeUnit.Millisecond) };
        lockFace.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOutCubic) };
        lockFace.style.opacity = .89f;
        lockFace.style.scale = new Scale(Vector3.one * 1.16f);
        void Complete()
        {
            if (version != wakeVersion || screenOff || !faceScanning || root.style.display == DisplayStyle.None) return;
            faceScanning = false;
            faceReady = true;
            ShowLockGlyph(TabletIconKind.Check);
            lockFace.style.opacity = .26f;
            lockFace.style.scale = new Scale(Vector3.one);
            lockHint.text = "轻触或上滑进入";
            if (unlockRequested) FinishTabletUnlock(true);
        }
        if (duration == 0) Complete();
        else lockScreen.schedule.Execute(Complete).ExecuteLater(duration);
    }

    private void FinishTabletUnlock(bool animate)
    {
        ++wakeVersion;
        screenOff = faceScanning = faceReady = unlockRequested = false;
        unlocked = true;
        EnsureDesktopBuiltSync();
        desktop.style.display = activeTabletTask == null ? DisplayStyle.Flex : DisplayStyle.None;
        desktop.style.opacity = 1;
        if (activeTabletTask?.Root != null)
        {
            activeTabletTask.Root.style.display = DisplayStyle.Flex;
            if (animate) NotifyTaskLifecycle(() => activeTabletTask.Lifecycle.OnForeground(activeTabletTask.Root));
        }
        tabletShellView?.SetVisible(true);
        RefreshNavigationMode();
        RefreshOverlayChrome();
        int version = wakeVersion;
        if (!animate || PresentationPreferences?.ReduceMotion == true)
            lockScreen.style.display = DisplayStyle.None;
        else
        {
            lockScreen.pickingMode = PickingMode.Ignore;
            lockScreen.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity"), new StylePropertyName("translate") };
            lockScreen.style.transitionDuration = new List<TimeValue> { new TimeValue(220, TimeUnit.Millisecond) };
            lockScreen.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOutCubic) };
            lockScreen.style.opacity = 0;
            lockScreen.style.translate = new Translate(0, -18);
            lockScreen.schedule.Execute(() =>
            {
                if (version == wakeVersion) lockScreen.style.display = DisplayStyle.None;
            }).ExecuteLater(230);
        }
        if (animate) NudgeAccountSignIn();
    }

    // ============ 桌面 ============
    public RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland SuperIsland { get; private set; }
    private VisualElement statusBar;
    private VisualElement statusSpacer;
    private bool statusScrimShown = true;
    private int desktopInkLight = -1; // 桌面壁纸亮度对应的状态栏字色：-1 未定，0 浅色字，1 深色字
    private VisualElement desktopWallpaperEl;
    private Image desktopWallpaperImage;
    private VisualElement desktopWallpaperDim;
    private string appliedDesktopWallpaperId;
    private Label statusClock;
    private Label statusBatt;
    private RailwayRenaissance.UI.Tablet.TabletIconElement statusBattBolt;
    private RailwayRenaissance.UI.Tablet.TabletIconElement statusQuiet;
    private Label statusDate;
    private static readonly string[] WeekdayShort = { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
    private static string FormatStatusDate(System.DateTime t) => $"{t.Month}月{t.Day}日 {WeekdayShort[(int)t.DayOfWeek]}";
    private VisualElement statusBattBox;
    private int battTick;
    private readonly System.Collections.Generic.List<VisualElement> appIcons = new System.Collections.Generic.List<VisualElement>();
    private int currentDesktopPage = 0;
    private VisualElement desktopPage0;
    private VisualElement desktopPage1;
    private VisualElement pageDot0;
    private VisualElement pageDot1;
    private VisualElement folderOverlay;
    private static readonly string[] DockMainApps = { "米家", "岁月 · AI对话", "媒姬百科", "浏览器", "安全中心", "笔记", "相册" };   // 互联/岁月/搜索 + 浏览器/VPN/笔记/相册，没有的用现有应用平替
    private VisualElement dockRecentBox, dockRecentDivider;
    private static readonly string[] MasterAllApps = {
        "RDA", "归途", "媒姬百科", "相册", "音乐", "铁路",
        "驾驶台", "笔记", "设置", "浏览器", "安全中心", "米家",
        "米聊", "地图", "应用商店", "阿里郎商店", "未来网", "白头疫苗",
        "时钟", "日历", "天气", "计算器", "文件管理"
    };
    /// <summary>桌面全部应用名（设置里的应用列表用，只读）。</summary>
    public static IReadOnlyList<string> TabletAppNames => AvailableTabletApps();

    private static string[] AvailableTabletApps()
    {
        var apps = new List<string>(MasterAllApps);
        apps.AddRange(TabletArirangStoreUI.InstalledApps());
        return apps.ToArray();
    }

    internal static void RefreshArirangAppIcons(string removedApp)
    {
        if (Instance == null) return;
        if (removedApp != null) Instance.CloseTabletTask(removedApp);
        if (Instance.desktopPage1 == null) return;
        TabletDesktopLayout.Configure(Page0SelectedApps, AvailableTabletApps(), DockMainApps);
        TabletDesktopLayout.EnsureLoaded();
        Instance.RebuildDesktopIcons();
    }

    /// <summary>与桌面一致的应用图标方块；平板桌面尚未创建时返回 null。</summary>
    public static VisualElement BuildTabletAppIconTile(string name, float size)
        => Instance != null ? Instance.BuildIconTile(name, size, size * 0.3f, Mathf.RoundToInt(size * 0.53f)) : null;

    private static readonly string[] Page0SelectedApps = {
        "音乐", "驾驶台", "地图", "铁路", "设置", "文件管理",
        "应用商店", "时钟", "日历", "天气", "计算器", "米聊"
    };

    // ============ 岁月AI投影 ============
    private VisualElement suiyueWidget;
    private Label suiyueBubble;
    private float suiyueTimer;
    private int suiyueIdleIndex;
    private static readonly string[] SuiyueIdleLines = {
        "我可是高性能AI！",
        "数据库全都有哦！",
        "三秒就能算出来～",
        "在看什么呢？",
        "需要帮忙吗？",
        "今天天气不错呢。",
        "……别一直盯着我看啦。",
        "我的运算能力可是很强的！",
    };

    /// <summary>
    /// 打开浅色应用时，状态栏换成与应用顶栏一致的浅色底和深色文字；回到桌面恢复壁纸上的渐变与白字。
    /// </summary>
    // 沉浸式开关：应用（如音乐歌词页）要求整条状态栏不占位也不绘制。回到桌面时自动恢复，应用关闭/切走时也应主动调用 SetStatusBarHidden(false)。
    private bool statusBarForceHidden;
    public static void SetStatusBarHidden(bool hidden)
    {
        var ui = Instance;
        if (ui == null || ui.statusBarForceHidden == hidden) return;
        ui.statusBarForceHidden = hidden;
        ui.SyncStatusBarOverlay();
    }
    public static bool IsStatusBarHidden => Instance != null && Instance.statusBarForceHidden;

    private void SyncStatusBarOverlay()
    {
        if (statusBar == null || desktop == null || root == null) return;
        if (activeTabletTask == null) statusBarForceHidden = false;   // 回到桌面：无论应用有没有恢复，状态栏都回来
        bool visible = unlocked && desktop.style.display == DisplayStyle.Flex && !statusBarForceHidden;
        statusBar.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        statusBar.style.opacity = desktop.resolvedStyle.opacity;
        // 渐变暗影只用于桌面；任何全屏应用（含自建窗口的音乐）自带顶栏底色，状态栏不再分层
        if (activeTabletTask == null)
        {
            // 状态栏字色随壁纸明暗：浅壁纸用深色字且不加暗影，深壁纸用白字加很淡的暗影
            desktopWallpaperEl ??= root.Q("tablet-desktop-wallpaper");
            if (desktopWallpaperEl != null)
            {
                Color wc = desktopWallpaperEl.resolvedStyle.backgroundColor;
                int light = (0.299f * wc.r + 0.587f * wc.g + 0.114f * wc.b) > 0.55f ? 1 : 0;
                if (light != desktopInkLight)
                {
                    desktopInkLight = light;
                    ApplyStatusBarForApp(light == 1);
                }
            }
        }
        bool scrimWanted = activeTabletTask == null && desktopInkLight != 1;
        if (scrimWanted != statusScrimShown)
        {
            statusScrimShown = scrimWanted;
            statusBar.style.backgroundImage = scrimWanted ? Background.FromTexture2D(BuildStatusBarScrim()) : StyleKeyword.None;
        }
        var shellRoot = tabletShellView?.RootElement;
        if (visible && shellRoot != null && shellRoot.parent == root && statusBar.parent == root &&
            root.IndexOf(shellRoot) - root.IndexOf(statusBar) != 1)
            statusBar.PlaceBehind(shellRoot);
    }

    private void ApplyStatusBarForApp(bool lightApp)
    {
        if (statusBar == null) return;
        var ink = lightApp ? new Color(0.10f, 0.10f, 0.12f, 1f) : GlassText;
        statusBar.style.backgroundColor = Color.clear;
        if (statusClock != null) statusClock.style.color = ink;
        if (statusQuiet != null) statusQuiet.IconColor = ink;
        statusGlyphInk = ink; RefreshStatusGlyphs();
        if (statusDate != null) statusDate.style.color = ink;
        statusInkDark = lightApp;
        RefreshBatteryColors();
        tabletShellView?.SetLauncherOnLight(lightApp);
    }

    // 设备安全区（Android 挖孔/刘海、系统栏）：只在移动平台生效，Windows 上恒为 0。
    // 只处理顶部与左右：状态栏加高并加内边距，应用层与系统面板顺延下移。
    private float appliedSafeTop = -1f, appliedSafeLeft = -1f, appliedSafeRight = -1f;
    private void ApplySafeArea()
    {
        if (root?.panel == null || statusBar == null) return;
        if (Application.platform != RuntimePlatform.Android && Application.platform != RuntimePlatform.IPhonePlayer) return;
        Rect safe = Screen.safeArea;
        float panelW = root.panel.visualTree.layout.width;
        if (panelW <= 0f || Screen.width <= 0) return;
        Vector2 topLeft = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(safe.xMin, Screen.height - safe.yMax));
        Vector2 bottomRight = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(safe.xMax, Screen.height - safe.yMin));
        float top = Mathf.Max(0f, topLeft.y);
        float left = Mathf.Max(0f, topLeft.x);
        float right = Mathf.Max(0f, panelW - bottomRight.x);
        if (Mathf.Abs(top - appliedSafeTop) < 0.5f && Mathf.Abs(left - appliedSafeLeft) < 0.5f && Mathf.Abs(right - appliedSafeRight) < 0.5f) return;
        appliedSafeTop = top; appliedSafeLeft = left; appliedSafeRight = right;
        RailwayRenaissance.UI.Tablet.TabletTheme.SafeInsetTop = top;
        statusBar.style.height = RailwayRenaissance.UI.Tablet.TabletTheme.StatusBarHeight + top;
        if (statusSpacer != null) statusSpacer.style.height = RailwayRenaissance.UI.Tablet.TabletTheme.StatusBarHeight + top;
        statusBar.style.paddingTop = 5 + top;
        statusBar.style.paddingLeft = 20 + left;
        statusBar.style.paddingRight = 20 + right;
    }

    private static Texture2D s_statusScrim;
    private static Texture2D BuildStatusBarScrim()
    {
        if (s_statusScrim != null) return s_statusScrim;
        const int h = 32;
        var tex = new Texture2D(1, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < h; y++)
        {
            float t = 1f - y / (h - 1f);               // 纹理 y=0 在底部
            tex.SetPixel(0, y, new Color(0f, 0f, 0f, 0.52f * t));
        }
        tex.Apply();
        return s_statusScrim = tex;
    }

    private void BuildDesktop()
    {
        TraceLog.L("[GameMainUI] Desktop: begin");
        desktop = new VisualElement { name = "tablet-desktop" };
        desktop.focusable = true;
        desktop.style.position = Position.Absolute;
        desktop.style.top = 0; desktop.style.left = 0;
        desktop.style.right = 0; desktop.style.bottom = 0;
        desktop.style.flexDirection = FlexDirection.Column;
        desktop.style.display = DisplayStyle.None;
        root.Add(desktop);

        // 桌面壁纸与独立压暗层
        var wallpaper = new VisualElement { name = "tablet-desktop-wallpaper" };
        wallpaper.style.position = Position.Absolute;
        wallpaper.style.top = 0; wallpaper.style.left = 0; wallpaper.style.right = 0; wallpaper.style.bottom = 0;
        wallpaper.style.backgroundColor = Paper;
        desktopWallpaperImage = new Image
        {
            name = "tablet-desktop-wallpaper-image",
            scaleMode = ScaleMode.ScaleAndCrop,
            pickingMode = PickingMode.Ignore
        };
        desktopWallpaperImage.StretchToParentSize();
        wallpaper.Add(desktopWallpaperImage);
        desktopWallpaperDim = new VisualElement { pickingMode = PickingMode.Ignore };
        desktopWallpaperDim.StretchToParentSize();
        wallpaper.Add(desktopWallpaperDim);
        appliedDesktopWallpaperId = null;
        desktop.Add(wallpaper);
        TraceLog.L("[GameMainUI] Desktop: wallpaper ok");

        // ---- 顶部状态栏（液态玻璃） ----
        statusBar = new VisualElement();
        statusBar.style.flexDirection = FlexDirection.Row;
        statusBar.style.justifyContent = Justify.SpaceBetween;
        statusBar.style.paddingLeft = 20; statusBar.style.paddingRight = 20;
        statusBar.style.paddingTop = 5; statusBar.style.paddingBottom = 3;
        statusBar.style.height = RailwayRenaissance.UI.Tablet.TabletTheme.StatusBarHeight;
        statusBar.style.flexShrink = 0;
        // 状态栏直接叠在壁纸上：不再有整条灰底，只在顶部铺一层很淡的渐变保证白色文字可读
        statusBar.style.backgroundImage = Background.FromTexture2D(BuildStatusBarScrim());
        statusBar.style.position = Position.Absolute;
        statusBar.style.top = 0; statusBar.style.left = 0; statusBar.style.right = 0;
        statusBar.pickingMode = PickingMode.Ignore; // 只有左右的面板触发区响应；应用顶部的按钮不被状态栏挡住
        root.Add(statusBar);
        // 桌面自己仍要让出状态栏高度
        statusSpacer = new VisualElement { name = "tablet-status-spacer", pickingMode = PickingMode.Ignore };
        statusSpacer.style.height = RailwayRenaissance.UI.Tablet.TabletTheme.StatusBarHeight; statusSpacer.style.flexShrink = 0;
        desktop.Add(statusSpacer);
        // 状态栏跟随桌面的显隐，并保持在应用层之上、系统面板之下
        root.schedule.Execute(SyncStatusBarOverlay).Every(100);

        var leftGroup = new VisualElement();
        leftGroup.style.flexDirection = FlexDirection.Row;
        leftGroup.style.alignItems = Align.Center;
        statusBar.Add(leftGroup);

        statusClock = new Label(System.DateTime.Now.ToString("HH:mm"));
        statusClock.style.fontSize = RailwayRenaissance.UI.Tablet.TabletType.StatusText;
        statusClock.style.color = GlassText;
        statusClock.style.unityFontDefinition = Fd();
        leftGroup.Add(statusClock);

        // 日期（对照参考图“22:22  Sat, Oct 31”）：有超级岛时让位给岛，避免挤占状态栏
        statusDate = new Label(FormatStatusDate(RailwayRenaissance.UI.Tablet.TabletDateTime.Now)) { name = "tablet-status-date" };
        statusDate.style.fontSize = RailwayRenaissance.UI.Tablet.TabletType.StatusText;
        statusDate.style.color = GlassText;
        statusDate.style.unityFontDefinition = Fd();
        statusDate.style.marginLeft = 0;
        statusDate.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity") };
        statusDate.style.transitionDuration = new List<TimeValue> { new TimeValue(RailwayRenaissance.UI.Tablet.TabletTheme.MotionMs(180), TimeUnit.Millisecond) };
        // 日期槽：日期占位，超级岛激活（未展开）时盖在日期上；展开成居中大岛后日期回来，点日期（遮罩）收起岛
        var dateSlot = new VisualElement { name = "tablet-status-date-slot" };
        dateSlot.style.flexDirection = FlexDirection.Row;
        dateSlot.style.alignItems = Align.Center;
        dateSlot.style.marginLeft = 12;
        dateSlot.Add(statusDate);
        leftGroup.Add(dateSlot);

        // 点按状态栏左侧（时间）呼出通知中心，点按右侧（状态图标）呼出控制中心；拖动手势同样可用
        leftGroup.RegisterCallback<ClickEvent>(_ => tabletShellState?.TogglePanel(RailwayRenaissance.UI.Tablet.SystemShell.TabletSystemPanel.Notifications));

        // 小米澎湃OS (HyperOS Pad) 超级岛：位于状态栏左侧，紧随时间右侧
        SuperIsland = new RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland(root, appName => LaunchApp(appName), dateSlot);
        SuperIsland.VisualStateChanged += UpdateStatusDateCover;
        statusDate.RegisterCallback<GeometryChangedEvent>(evt => SuperIsland.SetPillMinWidth(evt.newRect.width));
        statusDateCovered = null;
        UpdateStatusDateCover();
        // 把手下滑 = 呼出小窗。本系统还没有浮动小窗（任务模型是单前台应用），先退回“全屏打开该应用”并如实提示
        SuperIsland.FloatRequested = session =>
        {
            string app = RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.AppNameFor(session);
            if (string.IsNullOrEmpty(app)) return false;
            LaunchApp(app);
            RailwayRenaissance.UI.Tablet.SystemShell.TabletNotify.Toast("小窗暂未开放，已全屏打开" + app);
            return true;
        };

        var rightInfo = new VisualElement { name = "tablet-status-right" };
        rightInfo.style.flexDirection = FlexDirection.Row;
        rightInfo.style.alignItems = Align.Center;
        statusBar.Add(rightInfo);
        rightInfo.RegisterCallback<ClickEvent>(_ => tabletShellState?.TogglePanel(RailwayRenaissance.UI.Tablet.SystemShell.TabletSystemPanel.Controls));
        rightInfo.style.minWidth = 96;
        rightInfo.style.justifyContent = Justify.FlexEnd;

        // 勿扰开启时显示月亮；本机不虚拟 Wi-Fi/蓝牙，状态栏只放真实状态
        statusQuiet = new RailwayRenaissance.UI.Tablet.TabletIconElement(RailwayRenaissance.UI.Tablet.TabletIconKind.Moon, 16, GlassText) { name = "tablet-status-quiet" };
        statusQuiet.style.marginRight = 10;
        statusQuiet.style.display = DisplayStyle.None;
        rightInfo.Add(statusQuiet);
        // 网速（假数据，随时间起伏）+ VPN 角标，对照 HyperOS：网速 → VPN → 蓝牙 → 静音 → Wi-Fi → 电池
        statusSpeedBox = new VisualElement { name = "tablet-status-speed", pickingMode = PickingMode.Ignore };
        statusSpeedBox.style.marginRight = 8; statusSpeedBox.style.alignItems = Align.FlexEnd;
        statusSpeedNum = new Label("0.0"); statusSpeedUnit = new Label("KB/s");
        foreach (var l in new[] { statusSpeedNum, statusSpeedUnit })
        {
            l.style.fontSize = 10; l.style.unityFontDefinition = Fd(); l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.marginTop = l.style.marginBottom = l.style.marginLeft = l.style.marginRight = 0;
            l.style.paddingTop = l.style.paddingBottom = l.style.paddingLeft = l.style.paddingRight = 0;
            l.style.unityTextAlign = TextAnchor.MiddleRight; l.style.color = GlassText; l.pickingMode = PickingMode.Ignore;
            statusSpeedBox.Add(l);
        }
        rightInfo.Add(statusSpeedBox);
        statusVpnBox = new VisualElement { name = "tablet-status-vpn", pickingMode = PickingMode.Ignore };
        statusVpnBox.style.height = 17; statusVpnBox.style.paddingLeft = 4; statusVpnBox.style.paddingRight = 4; statusVpnBox.style.marginRight = 9;
        statusVpnBox.style.justifyContent = Justify.Center; statusVpnBox.style.alignItems = Align.Center;
        statusVpnBox.style.borderTopLeftRadius = statusVpnBox.style.borderTopRightRadius = statusVpnBox.style.borderBottomLeftRadius = statusVpnBox.style.borderBottomRightRadius = 5;
        statusVpnLabel = new Label("VPN");
        statusVpnLabel.style.fontSize = 11; statusVpnLabel.style.unityFontDefinition = Fd(); statusVpnLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
        statusVpnLabel.style.marginTop = statusVpnLabel.style.marginBottom = statusVpnLabel.style.marginLeft = statusVpnLabel.style.marginRight = 0;
        statusVpnLabel.style.paddingTop = statusVpnLabel.style.paddingBottom = statusVpnLabel.style.paddingLeft = statusVpnLabel.style.paddingRight = 0;
        statusVpnLabel.pickingMode = PickingMode.Ignore;
        statusVpnBox.Add(statusVpnLabel);
        rightInfo.Add(statusVpnBox);
        statusAirIcon = MakeStatusGlyph(RailwayRenaissance.UI.Tablet.TabletIconKind.Airplane, "tablet-status-airplane", rightInfo);
        statusBtIcon = MakeStatusGlyph(RailwayRenaissance.UI.Tablet.TabletIconKind.Bluetooth, "tablet-status-bluetooth", rightInfo);
        statusMuteIcon = MakeStatusGlyph(RailwayRenaissance.UI.Tablet.TabletIconKind.SpeakerMuted, "tablet-status-mute", rightInfo);
        statusWifiIcon = MakeStatusGlyph(RailwayRenaissance.UI.Tablet.TabletIconKind.Wifi, "tablet-status-wifi", rightInfo);
        RefreshStatusGlyphs();

        int battPct = -1;
        try { battPct = GetDeviceBatteryPercent(); }
        catch (System.Exception ex) { TraceLog.L("[GameMainUI] Desktop: battery EX " + ex.Message); }
        TraceLog.L("[GameMainUI] Desktop: battery ok pct=" + battPct);
        // 电量徽标：17px 高与同排 VPN/Wi-Fi 图标视觉齐平，对称圆角 + 右侧电极凸起
        statusBattBolt = new RailwayRenaissance.UI.Tablet.TabletIconElement(RailwayRenaissance.UI.Tablet.TabletIconKind.Bolt, 14, BatteryChargeColor) { pickingMode = PickingMode.Ignore };
        statusBattBolt.style.marginLeft = 3;
        statusBattBolt.style.display = DisplayStyle.None;
        statusBattBox = new VisualElement { name = "tablet-status-battery-box" };
        statusBattBox.style.minWidth = 34; statusBattBox.style.height = 17;
        statusBattBox.style.paddingLeft = 5; statusBattBox.style.paddingRight = 5;
        statusBattBox.style.borderTopLeftRadius = statusBattBox.style.borderTopRightRadius = 5;
        statusBattBox.style.borderBottomLeftRadius = statusBattBox.style.borderBottomRightRadius = 5;
        statusBattBox.style.justifyContent = Justify.Center;
        statusBattBox.style.alignItems = Align.Center;
        statusBattBox.style.overflow = Overflow.Hidden;
        statusBattFill = new VisualElement { name = "tablet-status-battery-fill", pickingMode = PickingMode.Ignore };
        statusBattFill.style.position = Position.Absolute;
        statusBattFill.style.left = 0; statusBattFill.style.top = 0; statusBattFill.style.bottom = 0;
        statusBattBox.Add(statusBattFill);
        var batt = new Label(FormatBattBadge(battPct)) { name = "tablet-status-battery" };
        batt.style.fontSize = 11;
        batt.style.unityFontDefinition = Fd();
        batt.style.unityFontStyleAndWeight = FontStyle.Bold;
        batt.style.unityTextAlign = TextAnchor.MiddleCenter;
        batt.style.marginLeft = 0; batt.style.marginRight = 0; batt.style.marginTop = 0; batt.style.marginBottom = 0;
        batt.style.paddingLeft = 0; batt.style.paddingRight = 0; batt.style.paddingTop = 0; batt.style.paddingBottom = 0;
        batt.pickingMode = PickingMode.Ignore;
        statusBatt = batt;
        statusBattBox.Add(batt);
        rightInfo.Add(statusBattBox);
        statusBattNub = new VisualElement { name = "tablet-status-battery-nub", pickingMode = PickingMode.Ignore };
        statusBattNub.style.width = 2.5f; statusBattNub.style.height = 7; statusBattNub.style.marginLeft = 1.5f;
        statusBattNub.style.borderTopRightRadius = statusBattNub.style.borderBottomRightRadius = 1.5f;
        rightInfo.Add(statusBattNub);
        rightInfo.Add(statusBattBolt);
        ApplyBatteryBadge(battPct); // 首次构建就按真实电量与充电状态着色、显示闪电

        // ---- 底部小指示条（HyperOS 全面屏手势提示） ----
        var homeBar = new VisualElement { name = "tablet-home-indicator", pickingMode = PickingMode.Ignore };
        homeBar.style.position = Position.Absolute;
        homeBar.style.bottom = 6;
        homeBar.style.left = Length.Percent(50);
        homeBar.style.translate = new Translate(Length.Percent(-50), 0);
        homeBar.style.width = Length.Percent(27); homeBar.style.height = 6;   // 对照参考图：约四分之一屏宽的长条
        homeBar.style.borderTopLeftRadius = homeBar.style.borderTopRightRadius = 3;
        homeBar.style.borderBottomLeftRadius = homeBar.style.borderBottomRightRadius = 3;
        homeBar.style.backgroundColor = new Color(1f, 1f, 1f, 0.72f);
        desktop.Add(homeBar);

        // ---- 双页桌面容器 ----
        var pagesRoot = new VisualElement { name = "desktop-pages-root" };
        pagesRoot.style.flexGrow = 1;
        pagesRoot.style.position = Position.Relative;
        pagesRoot.style.overflow = Overflow.Hidden;
        desktop.Add(pagesRoot);

        const float swipeThreshold = 8f;
        int pagerPointer = -1;
        bool ownsSwipe = false;
        Vector2 start = default;
        float dragOrigin = 0f, velocity = 0f, lastX = 0f, lastTime = 0f;

        pagesRoot.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (evt.button != 0 || pagerPointer != -1 || desktopDrag?.Active == true) return;
            pagerPointer = evt.pointerId;
            start = pagesRoot.WorldToLocal(evt.position);
            lastX = start.x;
            lastTime = Time.unscaledTime;
            velocity = 0f;
        });

        pagesRoot.RegisterCallback<PointerMoveEvent>(evt =>
        {
            if (evt.pointerId != pagerPointer) return;
            Vector2 position = pagesRoot.WorldToLocal(evt.position);
            Vector2 delta = position - start;
            if (!ownsSwipe)
            {
                if (desktopDrag?.Active == true || Mathf.Abs(delta.y) > Mathf.Max(swipeThreshold, Mathf.Abs(delta.x)))
                {
                    pagerPointer = -1;
                    return;
                }
                if (Mathf.Abs(delta.x) < swipeThreshold) return;
                desktopPagerAnim?.Pause();
                dragOrigin = desktopPagerP;
                ownsSwipe = true;
                pagesRoot.CapturePointer(evt.pointerId);
            }

            float now = Time.unscaledTime;
            float elapsed = now - lastTime;
            if (elapsed > 0f)
            {
                float sample = (position.x - lastX) / Mathf.Max(0.008f, elapsed);
                velocity = elapsed > 0.12f ? 0f : Mathf.Lerp(velocity, sample, 0.55f);
                lastTime = now;
                lastX = position.x;
            }

            float progress = dragOrigin - delta.x / Mathf.Max(1f, pagesRoot.layout.width);
            float edge = Mathf.Clamp01(progress);
            ApplyDesktopPager(edge + (progress - edge) * 0.3f);
            evt.StopPropagation();
        });

        void FinishSwipe(int pointerId, bool commit, float releaseX)
        {
            if (pointerId != pagerPointer) return;
            pagerPointer = -1;
            if (!ownsSwipe) return;
            ownsSwipe = false;
            if (pagesRoot.HasPointerCapture(pointerId)) pagesRoot.ReleasePointer(pointerId);

            int target = currentDesktopPage;
            if (commit)
            {
                float width = Mathf.Max(1f, pagesRoot.layout.width);
                float progress = dragOrigin - (releaseX - start.x) / width;
                bool flick = Time.unscaledTime - lastTime < 0.09f && Mathf.Abs(velocity) >= 600f;
                if (flick) target = velocity < 0f ? 1 : 0;
                else
                {
                    float threshold = dragOrigin <= 0.01f ? 0.25f : dragOrigin >= 0.99f ? 0.75f : 0.5f;
                    target = progress >= threshold ? 1 : 0;
                }
            }
            SwitchDesktopPage(target);
        }

        pagesRoot.RegisterCallback<PointerUpEvent>(evt =>
        {
            if (evt.pointerId == pagerPointer && ownsSwipe) evt.StopPropagation();
            FinishSwipe(evt.pointerId, true, pagesRoot.WorldToLocal(evt.position).x);
        });
        pagesRoot.RegisterCallback<PointerCancelEvent>(evt => FinishSwipe(evt.pointerId, false, 0f));
        pagesRoot.RegisterCallback<PointerCaptureOutEvent>(evt =>
        {
            if (evt.target == pagesRoot) FinishSwipe(evt.pointerId, false, 0f);
        });
        pagesRoot.RegisterCallback<PointerLeaveEvent>(evt =>
        {
            if (!ownsSwipe && evt.target == pagesRoot) FinishSwipe(evt.pointerId, false, 0f);
        });

        // 仅在明确横向滚轮分量时辅助切页，上下纵向滚轮不再横向切页
        pagesRoot.RegisterCallback<WheelEvent>(evt =>
        {
            if (Mathf.Abs(evt.delta.x) > 12f)
            {
                if (evt.delta.x > 0) SwitchDesktopPage(1);
                else if (evt.delta.x < 0) SwitchDesktopPage(0);
            }
        });

        // Page 0: 小组件与常用应用页
        desktopPage0 = new VisualElement { name = "desktop-page-0", usageHints = UsageHints.DynamicTransform };
        desktopPage0.style.position = Position.Absolute;
        desktopPage0.style.top = 0; desktopPage0.style.left = 0; desktopPage0.style.right = 0; desktopPage0.style.bottom = 0;
        desktopPage0.style.flexDirection = FlexDirection.Column;
        // 小组件在上，图标网格紧跟其后，余下空间留在底部（原来 SpaceAround 把空白均摊成三大块）
        desktopPage0.style.justifyContent = Justify.FlexStart;
        desktopPage0.style.alignItems = Align.Center;
        desktopPage0.style.paddingTop = 0;
        pagesRoot.Add(desktopPage0);

        // Page 1: 全量应用网格页
        desktopPage1 = new VisualElement { name = "desktop-page-1", usageHints = UsageHints.DynamicTransform };
        desktopPage1.style.position = Position.Absolute;
        desktopPage1.style.top = 0; desktopPage1.style.left = 0; desktopPage1.style.right = 0; desktopPage1.style.bottom = 0;
        desktopPage1.style.flexDirection = FlexDirection.Column;
        desktopPage1.style.justifyContent = Justify.Center;
        desktopPage1.style.alignItems = Align.Center;
        desktopPage1.style.translate = new Translate(Length.Percent(100f), 0);
        pagesRoot.Add(desktopPage1);

        // 构建 Page 0
        BuildDesktopPage0();

        // 构建 Page 1
        BuildDesktopPage1();

        // ---- 双页胶囊指示器 ----
        var indicatorRow = new VisualElement();
        indicatorRow.style.flexDirection = FlexDirection.Row;
        indicatorRow.style.justifyContent = Justify.Center;
        indicatorRow.style.alignItems = Align.Center;
        indicatorRow.style.height = 18;
        desktop.Add(indicatorRow);

        pageDot0 = new VisualElement();
        pageDot0.style.width = 20; pageDot0.style.height = 6;
        pageDot0.style.backgroundColor = Color.white;
        pageDot0.style.borderTopLeftRadius = 3; pageDot0.style.borderTopRightRadius = 3;
        pageDot0.style.borderBottomLeftRadius = 3; pageDot0.style.borderBottomRightRadius = 3;
        pageDot0.style.marginLeft = 4; pageDot0.style.marginRight = 4;
        pageDot0.RegisterCallback<ClickEvent>(_ => SwitchDesktopPage(0));
        indicatorRow.Add(pageDot0);

        pageDot1 = new VisualElement();
        pageDot1.style.width = 6; pageDot1.style.height = 6;
        pageDot1.style.backgroundColor = new Color(1f, 1f, 1f, 0.4f);
        pageDot1.style.borderTopLeftRadius = 3; pageDot1.style.borderTopRightRadius = 3;
        pageDot1.style.borderBottomLeftRadius = 3; pageDot1.style.borderBottomRightRadius = 3;
        pageDot1.style.marginLeft = 4; pageDot1.style.marginRight = 4;
        pageDot1.RegisterCallback<ClickEvent>(_ => SwitchDesktopPage(1));
        indicatorRow.Add(pageDot1);

        // ---- 底部任务栏（悬浮毛玻璃胶囊Dock） ----
        var dock = new VisualElement { name = "tablet-desktop-dock" };
        dock.style.height = 82;
        dock.style.flexDirection = FlexDirection.Row;
        dock.style.justifyContent = Justify.Center;
        dock.style.alignItems = Align.Center;
        dock.style.backgroundColor = new Color(0.32f, 0.30f, 0.33f, 0.36f);   // 对照参考图：半透明灰色磨砂长条
        dock.style.borderTopLeftRadius = 32; dock.style.borderTopRightRadius = 32;
        dock.style.borderBottomLeftRadius = 32; dock.style.borderBottomRightRadius = 32;
        dock.style.borderTopWidth = 1; dock.style.borderBottomWidth = 1;
        dock.style.borderLeftWidth = 1; dock.style.borderRightWidth = 1;
        var dockBorder = new Color(1f, 1f, 1f, 0.22f);
        dock.style.borderTopColor = dockBorder; dock.style.borderBottomColor = dockBorder;
        dock.style.borderLeftColor = dockBorder; dock.style.borderRightColor = dockBorder;
        // Dock 背后只有纯色壁纸，真模糊看不出差别；原生 backdrop-filter 在 6.6 下还会让带圆角裁切的小组件/图标画成白块（2026-11-20 实机截图），所以不用，保持半透明磨砂底色。
        // 需要真模糊的是系统面板（通知/控制中心）：走截屏 + TabletGaussianBlur。
        dock.style.alignSelf = Align.Center;
        dock.style.paddingLeft = 12; dock.style.paddingRight = 12;
        dock.style.marginBottom = 14;
        desktop.Add(dock);

        // 对照参考图：一排常用应用 + 竖线分隔 + 另一组（像“最近使用”）共 9 个
        foreach (var d in DockMainApps) dock.Add(BuildDockIcon(d));
        var dockDivider = new VisualElement { pickingMode = PickingMode.Ignore, name = "tablet-dock-divider" };
        dockDivider.style.width = 2; dockDivider.style.height = 40;
        dockDivider.style.marginLeft = 8; dockDivider.style.marginRight = 8;
        dockDivider.style.backgroundColor = new Color(1f, 1f, 1f, 0.28f);
        dockDivider.style.borderTopLeftRadius = dockDivider.style.borderTopRightRadius = 1;
        dockDivider.style.borderBottomLeftRadius = dockDivider.style.borderBottomRightRadius = 1;
        dock.Add(dockDivider);
        dockRecentDivider = dockDivider;
        dockRecentBox = new VisualElement { name = "tablet-dock-recents" };
        dockRecentBox.style.flexDirection = FlexDirection.Row;
        dockRecentBox.style.alignItems = Align.Center;
        dock.Add(dockRecentBox);
        RefreshDockRecents();

        // ---- 真实「铁路」文件夹浮层 ----
        BuildFolderOverlay();

        // ---- 岁月AI投影（桌面常驻浮窗）----
        BuildSuiyueWidget();
    }

    private float desktopPagerP;
    private IVisualElementScheduledItem desktopPagerAnim;

    private void ApplyDesktopPager(float progress)
    {
        desktopPagerP = progress;
        if (desktopPage0 != null)
            desktopPage0.style.translate = new Translate(Length.Percent(-progress * 100f), 0);
        if (desktopPage1 != null)
            desktopPage1.style.translate = new Translate(Length.Percent((1f - progress) * 100f), 0);
    }

    private void SwitchDesktopPage(int pageIndex)
    {
        int target = Mathf.Clamp(pageIndex, 0, 1);
        if (target != currentDesktopPage)
        {
            currentDesktopPage = target;
            pageDot0.style.width = target == 0 ? 20 : 6;
            pageDot1.style.width = target == 1 ? 20 : 6;
            Color inactive = new Color(1f, 1f, 1f, 0.4f);
            pageDot0.style.backgroundColor = target == 0 ? Color.white : inactive;
            pageDot1.style.backgroundColor = target == 1 ? Color.white : inactive;
        }

        desktopPagerAnim?.Pause();
        float from = desktopPagerP;
        float distance = Mathf.Abs(from - target);
        int duration = TabletTheme.MotionMs(Mathf.RoundToInt(Mathf.Lerp(110f, 245f, Mathf.Clamp01(distance))));
        if (desktopPage0?.panel == null || duration == 0 || distance < 0.002f)
        {
            ApplyDesktopPager(target);
            return;
        }

        float start = Time.unscaledTime;
        desktopPagerAnim = desktopPage0.schedule.Execute(() =>
        {
            float t = Mathf.Clamp01((Time.unscaledTime - start) * 1000f / duration);
            float remaining = 1f - t;
            ApplyDesktopPager(Mathf.LerpUnclamped(from, target, 1f - remaining * remaining * remaining));
            if (t >= 1f) desktopPagerAnim.Pause();
        }).Every(0);
    }

    private void BuildDesktopPage0()
    {
        RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.Configure(Page0SelectedApps, AvailableTabletApps(), DockMainApps);
        RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.EnsureLoaded();
        page0SlotEls.Clear();
        // 严格按参考截图的栅格：6 列 × 4 行，列距 = 行距 = p。小组件占 0.8p 的方块（或 1.8p 的大块），
        // 与下面两行应用图标共用同一套列。p 由屏幕高度（约 19%）与可用宽高共同决定。
        var grid = new VisualElement { name = "desktop-page0-grid" };
        grid.style.flexShrink = 0;
        grid.style.marginTop = 4;
        desktopPage0.Add(grid);

        var widgetLayer = new VisualElement { name = "desktop-widget-row", pickingMode = PickingMode.Ignore };
        widgetLayer.style.position = Position.Absolute;
        widgetLayer.style.left = 0; widgetLayer.style.top = 0;
        grid.Add(widgetLayer);
        var iconLayer = new VisualElement { name = "desktop-icon-rows", pickingMode = PickingMode.Ignore };
        iconLayer.style.position = Position.Absolute;
        iconLayer.style.left = 0;
        grid.Add(iconLayer);

        // 小组件在设计尺寸（144 单位）下排版，再整体按栅格缩放：文字与间距保持比例
        var placed = new List<(VisualElement holder, VisualElement scaler, float lf, float tf, float wf, float hf, float dw)>();
        void Place(VisualElement w, float dw, float dh, float lf, float tf, float wf, float hf)
        {
            w.style.width = dw; w.style.height = dh;
            w.style.marginLeft = 0; w.style.marginRight = 0; w.style.marginTop = 0; w.style.marginBottom = 0;
            var holder = new VisualElement { pickingMode = PickingMode.Ignore };
            holder.style.position = Position.Absolute;
            var scaler = new VisualElement { pickingMode = PickingMode.Ignore };
            scaler.style.position = Position.Absolute;
            scaler.style.left = 0; scaler.style.top = 0;
            scaler.style.width = dw; scaler.style.height = dh;
            scaler.style.transformOrigin = new TransformOrigin(0f, 0f, 0f);
            scaler.Add(w);
            holder.Add(scaler);
            widgetLayer.Add(holder);
            placed.Add((holder, scaler, lf, tf, wf, hf, dw));
        }
        const float Cell = 0.8f, Big = 1.8f, Off = 0.1f;
        Place(BuildClockWidget(), 144f, 144f, Off, Off, Cell, Cell);
        Place(BuildWeatherWidget(), 144f, 144f, 1f + Off, Off, Cell, Cell);
        Place(BuildScheduleWidget(), 324f, 144f, Off, 1f + Off, Big, Cell);
        Place(BuildGalleryWidget(), 324f, 324f, 2f + Off, Off, Big, Big);
        Place(BuildCalendarWidget(), 324f, 324f, 4f + Off, Off, Big, Big);

        // 应用图标：6 列 × 2 行，每个图标居中放在 p×p 的格子里
        var slots = new List<VisualElement>();
        for (int r = 0; r < 2; r++)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.position = Position.Absolute;
            row.style.left = 0;
            row.name = "desktop-icon-row-" + r;
            iconLayer.Add(row);
            for (int c = 0; c < 6; c++)
            {
                int idx = r * 6 + c;
                var slot = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.style.alignItems = Align.Center; slot.style.justifyContent = Justify.Center;
                slot.style.flexShrink = 0;
                row.Add(slot);
                slots.Add(slot);
                page0SlotEls.Add(slot);
                string name = RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.Page0[idx];
                if (string.IsNullOrEmpty(name)) continue;
                var cell = MakeDesktopCell(name);
                cell.style.marginLeft = 0; cell.style.marginRight = 0; cell.style.marginTop = 0; cell.style.marginBottom = 0;
                slot.Add(cell);
                appIcons.Add(cell);
            }
        }

        void ApplyDesktopMetrics()
        {
            float pw = desktopPage0.resolvedStyle.width, ph = desktopPage0.resolvedStyle.height;
            float rootW = root != null ? root.resolvedStyle.width : pw, rootH = root != null ? root.resolvedStyle.height : ph;
            if (float.IsNaN(pw) || float.IsNaN(ph) || pw <= 0f || ph <= 0f) return;
            if (float.IsNaN(rootW) || rootW <= 0f) rootW = pw;
            if (float.IsNaN(rootH) || rootH <= 0f) rootH = ph + 160f;
            float pitch = Mathf.Min(0.192f * rootH, 0.15f * rootW, (ph - 10f) / 4f);
            pitch = Mathf.Clamp(pitch, 80f, 220f);
            grid.style.width = 6f * pitch; grid.style.height = 4f * pitch;
            widgetLayer.style.width = 6f * pitch; widgetLayer.style.height = 2f * pitch;
            iconLayer.style.width = 6f * pitch; iconLayer.style.height = 2f * pitch;
            iconLayer.style.top = 2f * pitch;
            for (int r = 0; r < 2; r++)
            {
                var row = iconLayer.Q("desktop-icon-row-" + r);
                row.style.top = r * pitch; row.style.width = 6f * pitch; row.style.height = pitch;
            }
            foreach (var slot in slots) { slot.style.width = pitch; slot.style.height = pitch; }
            foreach (var it in placed)
            {
                it.holder.style.left = it.lf * pitch; it.holder.style.top = it.tf * pitch;
                it.holder.style.width = it.wf * pitch; it.holder.style.height = it.hf * pitch;
                float k = it.wf * pitch / it.dw;
                it.scaler.style.scale = new Scale(new Vector3(k, k, 1f));
            }
        }
        desktopPage0.RegisterCallback<GeometryChangedEvent>(_ => ApplyDesktopMetrics());
        grid.RegisterCallback<AttachToPanelEvent>(_ => grid.schedule.Execute(ApplyDesktopMetrics).ExecuteLater(0));
    }

    private void BuildDesktopPage1()
    {
        var allGrid = new VisualElement { name = "desktop-page1-grid" };
        allGrid.style.flexDirection = FlexDirection.Column;
        allGrid.style.justifyContent = Justify.Center;
        allGrid.style.alignItems = Align.Center;
        desktopPage1.Add(allGrid);

        page1GridEl = allGrid;
        FillPage1Grid();
    }

    // ============ 桌面图标排布（可拖动）============
    private readonly List<VisualElement> page0SlotEls = new List<VisualElement>();
    private readonly List<VisualElement> page1CellEls = new List<VisualElement>();
    private readonly List<TabletDesktopDrag.Slot> desktopDropSlots = new List<TabletDesktopDrag.Slot>();
    private VisualElement page1GridEl, folderGridEl, folderBlockEl;
    private RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag desktopDrag;

    private void EnsureDesktopDrag()
    {
        if (desktopDrag != null || desktop == null) return;
        desktopDrag = new RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag(desktop,
            n => BuildIconTile(n, 60f, 18f, 32),
            GetDesktopDropSlots, OnDesktopIconDropped,
            dir => SwitchDesktopPage(currentDesktopPage + dir), onActive: null);
        RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.Changed -= OnDesktopLayoutChanged;
        RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.Changed += OnDesktopLayoutChanged;
    }

    private VisualElement MakeDesktopCell(string name)
    {
        EnsureDesktopDrag();
        bool isFolder = name == RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.FolderName;
        var cell = isFolder ? BuildRailwayFolderIcon() : BuildAppIcon(name);
        if (!isFolder) desktopDrag?.Attach(cell, name);
        return cell;
    }

    private void FillPage1Grid()
    {
        if (page1GridEl == null) return;
        page1GridEl.Clear();
        page1CellEls.Clear();
        var apps = RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.Page1;
        int cols = apps.Count > 20 ? 6 : 5;
        int rows = Mathf.CeilToInt((float)apps.Count / cols);
        for (int r = 0; r < rows; r++)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = (r > 0) ? 8 : 0;
            page1GridEl.Add(row);
            for (int c = 0; c < cols; c++)
            {
                int idx = r * cols + c;
                if (idx >= apps.Count) continue;
                var cell = MakeDesktopCell(apps[idx]);
                if (cols == 6)
                {
                    cell.style.marginLeft = cell.style.marginRight = 5;
                    cell.style.marginTop = cell.style.marginBottom = 5;
                }
                row.Add(cell);
                appIcons.Add(cell);
                page1CellEls.Add(cell);
            }
        }
    }

    private void FillFolderGrid()
    {
        if (folderGridEl == null) return;
        EnsureDesktopDrag();
        folderGridEl.Clear();
        foreach (var fa in RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.Folder)
        {
            string app = fa;
            var item = BuildAppIcon(app);
            item.style.width = 140; item.style.height = 110;
            item.style.marginLeft = 0; item.style.marginRight = 0;
            item.Query<Label>().ForEach(l => l.style.color = Color.white);
            item.RegisterCallback<ClickEvent>(_ => { if (!RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.JustDragged) CloseRailwayFolder(); });
            desktopDrag?.Attach(item, app, true);
            folderGridEl.Add(item);
        }
    }

    private void OnDesktopLayoutChanged()
    {
        if (desktop == null) return;
        desktop.schedule.Execute(RebuildDesktopIcons).ExecuteLater(0);
    }

    private void RebuildDesktopIcons()
    {
        appIcons.Clear();
        var layout = RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.Page0;
        for (int i = 0; i < page0SlotEls.Count; i++)
        {
            var slot = page0SlotEls[i];
            slot.Clear();
            string name = i < layout.Count ? layout[i] : string.Empty;
            if (string.IsNullOrEmpty(name)) continue;
            var cell = MakeDesktopCell(name);
            cell.style.marginLeft = 0; cell.style.marginRight = 0; cell.style.marginTop = 0; cell.style.marginBottom = 0;
            slot.Add(cell);
            appIcons.Add(cell);
        }
        FillPage1Grid();
        FillFolderGrid();
    }

    private List<RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.Slot> GetDesktopDropSlots(bool fromFolder)
    {
        var list = desktopDropSlots;
        list.Clear();
        var kinds = RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.SlotKind.Page0;
        if (fromFolder)
        {
            if (folderBlockEl != null)
                list.Add(new RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.Slot
                { rect = folderBlockEl.worldBound, kind = RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.SlotKind.FolderPanel });
            return list;
        }
        if (currentDesktopPage == 0)
        {
            var layout = RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.Page0;
            for (int i = 0; i < page0SlotEls.Count; i++)
            {
                bool isFolder = i < layout.Count && layout[i] == RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.FolderName;
                list.Add(new RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.Slot
                {
                    rect = page0SlotEls[i].worldBound,
                    kind = isFolder ? RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.SlotKind.Folder : kinds,
                    index = i
                });
            }
        }
        else
        {
            for (int i = 0; i < page1CellEls.Count; i++)
                list.Add(new RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.Slot
                { rect = page1CellEls[i].worldBound, kind = RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.SlotKind.Page1, index = i });
            if (page1GridEl != null)
                list.Add(new RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.Slot
                {
                    rect = page1GridEl.worldBound,
                    kind = RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.SlotKind.Page1,
                    index = RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.Page1.Count
                });
        }
        return list;
    }

    private void OnDesktopIconDropped(string app, RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.Slot? slot, bool fromFolder)
    {
        var L = typeof(RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout);
        var K = RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.SlotKind.Folder;
        if (fromFolder)
        {
            // 在文件夹面板里放下 = 不动；拖到面板外 = 拿出文件夹回到桌面
            if (slot.HasValue && slot.Value.kind == RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.SlotKind.FolderPanel) return;
            CloseRailwayFolder();
            RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.TakeOutOfFolder(app);
            return;
        }
        if (!slot.HasValue) return;
        var sl = slot.Value;
        if (sl.kind == K) RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.MoveToFolder(app);
        else if (sl.kind == RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.SlotKind.Page0)
            RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.MoveToPage0(app, sl.index);
        else if (sl.kind == RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.SlotKind.Page1)
            RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.MoveToPage1(app, sl.index);
    }

    private VisualElement BuildClockWidget()
    {
        var w = new VisualElement();
        w.style.width = 144; w.style.height = 144;
        w.style.flexShrink = 0;
        w.style.backgroundColor = new Color(0.97f, 0.96f, 0.95f, 0.97f);
        w.style.borderTopLeftRadius = w.style.borderTopRightRadius = 28;
        w.style.borderBottomLeftRadius = w.style.borderBottomRightRadius = 28;
        w.style.borderTopWidth = w.style.borderBottomWidth = w.style.borderLeftWidth = w.style.borderRightWidth = 1;
        w.style.borderTopColor = w.style.borderBottomColor = w.style.borderLeftColor = w.style.borderRightColor = new Color(0.85f, 0.82f, 0.78f, 0.8f);
        w.style.overflow = Overflow.Hidden;
        w.pickingMode = PickingMode.Position;
        w.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("scale") };
        w.style.transitionDuration = new List<TimeValue> { new TimeValue(140, TimeUnit.Millisecond) };

        var dial = new VisualElement { name = "clock-dial", pickingMode = PickingMode.Ignore };
        dial.style.position = Position.Absolute; dial.style.left = 0; dial.style.top = 0;
        dial.style.width = 144; dial.style.height = 144;
        // 数字 1–12：绕表盘中心摆放
        for (int h = 1; h <= 12; h++)
        {
            float ang = (h * 30f - 90f) * Mathf.Deg2Rad;
            float rr = 144f * 0.5f - 6f - 15f;
            var num = new Label(h.ToString());
            num.style.position = Position.Absolute;
            num.style.width = 20; num.style.height = 16;
            num.style.left = 72f + Mathf.Cos(ang) * rr - 10f;
            num.style.top = 72f + Mathf.Sin(ang) * rr - 8f;
            num.style.unityTextAlign = TextAnchor.MiddleCenter;
            num.style.fontSize = 11;
            num.style.color = new Color(0.20f, 0.20f, 0.24f, 0.95f);
            num.style.unityFontDefinition = Fd();
            num.pickingMode = PickingMode.Ignore;
            dial.Add(num);
        }

        // 表盘中央的小日期（星期 + 日），对照 HyperOS 时钟
        var dateLbl = new Label(RailwayRenaissance.UI.Tablet.TabletDateTime.WeekdayShort(RailwayRenaissance.UI.Tablet.TabletDateTime.Now).Substring(1) + " " + RailwayRenaissance.UI.Tablet.TabletDateTime.Now.Day);
        dateLbl.style.position = Position.Absolute;
        dateLbl.style.left = 0; dateLbl.style.right = 0; dateLbl.style.top = 46;
        dateLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
        dateLbl.style.fontSize = 10;
        dateLbl.style.color = new Color(0.45f, 0.45f, 0.50f, 0.9f);
        dateLbl.style.unityFontDefinition = Fd();
        dateLbl.pickingMode = PickingMode.Ignore;
        dial.Add(dateLbl);

        dial.Add(new TabletAnalogClock(() => unlocked && root.resolvedStyle.display == DisplayStyle.Flex &&
            desktop.resolvedStyle.display == DisplayStyle.Flex && desktopPagerP < 1f));
        w.Add(dial);

        w.RegisterCallback<PointerEnterEvent>(_ => w.style.scale = new Scale(new Vector2(1.04f, 1.04f)));
        w.RegisterCallback<PointerLeaveEvent>(_ => w.style.scale = new Scale(new Vector2(1f, 1f)));
        w.RegisterCallback<ClickEvent>(_ => LaunchApp("时钟"));
        return w;
    }

    private VisualElement BuildWeatherWidget()
    {
        var w = new VisualElement();
        w.style.width = 144; w.style.height = 144; w.style.flexShrink = 0;
        w.style.marginLeft = 0; w.style.marginRight = 0;
        w.style.backgroundColor = new Color(0.11f, 0.28f, 0.35f, 0.88f); // 深青
        w.style.borderTopLeftRadius = 24; w.style.borderTopRightRadius = 24;
        w.style.borderBottomLeftRadius = 24; w.style.borderBottomRightRadius = 24;
        w.style.borderTopWidth = 1; w.style.borderBottomWidth = 1;
        w.style.borderLeftWidth = 1; w.style.borderRightWidth = 1;
        w.style.borderTopColor = new Color(0.3f, 0.55f, 0.65f, 0.4f);
        w.style.borderBottomColor = new Color(0.3f, 0.55f, 0.65f, 0.4f);
        w.style.borderLeftColor = new Color(0.3f, 0.55f, 0.65f, 0.4f);
        w.style.borderRightColor = new Color(0.3f, 0.55f, 0.65f, 0.4f);
        w.style.paddingLeft = 14; w.style.paddingRight = 14;
        w.style.paddingTop = 12; w.style.paddingBottom = 12;
        w.style.justifyContent = Justify.SpaceBetween;
        w.style.overflow = Overflow.Hidden;
        w.pickingMode = PickingMode.Position;
        w.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("scale") };
        w.style.transitionDuration = new List<TimeValue> { new TimeValue(140, TimeUnit.Millisecond) };

        var locRow = new VisualElement();
        locRow.style.flexDirection = FlexDirection.Row;
        locRow.style.justifyContent = Justify.SpaceBetween;
        w.Add(locRow);

        var loc = new Label("雾峰站");
        loc.style.fontSize = 13;
        loc.style.color = new Color(0.85f, 0.95f, 1f, 0.9f);
        loc.style.unityFontDefinition = Fd();
        locRow.Add(loc);

        var wx = RailwayRenaissance.UI.Tablet.TabletWeather.Now;
        var icon = new RailwayRenaissance.UI.Tablet.TabletIconElement(wx.Icon, 18, new Color(1f, 0.85f, 0.4f, 1f));
        locRow.Add(icon);

        var temp = new Label(wx.Now + "°C");
        temp.style.fontSize = 32;
        temp.style.color = Color.white;
        temp.style.unityFontDefinition = Fd();
        w.Add(temp);

        var desc = new Label($"{wx.Condition}  {wx.High}° / {wx.Low}°");
        desc.style.fontSize = 12;
        desc.style.color = new Color(0.86f, 0.95f, 1f, 0.9f);
        desc.style.unityFontDefinition = Fd();
        desc.style.overflow = Overflow.Hidden;
        desc.style.textOverflow = TextOverflow.Ellipsis;
        w.Add(desc);

        foreach (var child in w.Children()) child.style.flexShrink = 0;
        w.RegisterCallback<PointerEnterEvent>(_ => w.style.scale = new Scale(new Vector2(1.04f, 1.04f)));
        w.RegisterCallback<PointerLeaveEvent>(_ => w.style.scale = new Scale(new Vector2(1f, 1f)));
        // 每分钟按系统时间重算一次（温度随钟点起伏，跨天后天气跟着换）
        w.schedule.Execute(() =>
        {
            var r = RailwayRenaissance.UI.Tablet.TabletWeather.Now;
            temp.text = r.Now + "°C";
            desc.text = $"{r.Condition}  {r.High}° / {r.Low}°";
            icon.Kind = r.Icon;
        }).Every(60000);
        w.RegisterCallback<ClickEvent>(_ => LaunchApp("天气"));
        return w;
    }

    private VisualElement BuildScheduleWidget()
    {
        var w = new VisualElement();
        w.style.width = 300; w.style.height = 144; w.style.flexShrink = 0;
        w.style.marginLeft = 0; w.style.marginRight = 0;
        w.style.backgroundColor = GlassBgLight;
        w.style.borderTopLeftRadius = 24; w.style.borderTopRightRadius = 24;
        w.style.borderBottomLeftRadius = 24; w.style.borderBottomRightRadius = 24;
        w.style.borderTopWidth = 1; w.style.borderBottomWidth = 1;
        w.style.borderLeftWidth = 1; w.style.borderRightWidth = 1;
        w.style.borderTopColor = GlassBorder; w.style.borderBottomColor = GlassBorder;
        w.style.borderLeftColor = GlassBorder; w.style.borderRightColor = GlassBorder;
        w.style.paddingLeft = 16; w.style.paddingRight = 16;
        w.style.paddingTop = 10; w.style.paddingBottom = 10;
        w.style.justifyContent = Justify.SpaceBetween;
        w.style.overflow = Overflow.Hidden;
        w.pickingMode = PickingMode.Position;
        w.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("scale") };
        w.style.transitionDuration = new List<TimeValue> { new TimeValue(140, TimeUnit.Millisecond) };

        var head = new VisualElement();
        head.style.flexDirection = FlexDirection.Row;
        head.style.justifyContent = Justify.SpaceBetween;
        head.style.alignItems = Align.Center;
        w.Add(head);

        var title = new Label("今日线路 · 雾峰村线");
        title.style.fontSize = 14; title.style.color = Ink; title.style.unityFontDefinition = Fd();
        title.style.overflow = Overflow.Hidden;
        title.style.textOverflow = TextOverflow.Ellipsis;
        head.Add(title);

        var badge = new Label("运营中");
        badge.style.fontSize = 11; badge.style.color = new Color(0.2f, 0.5f, 0.2f, 0.9f);
        badge.style.backgroundColor = new Color(0.3f, 0.8f, 0.3f, 0.2f);
        badge.style.borderTopLeftRadius = 6; badge.style.borderTopRightRadius = 6;
        badge.style.borderBottomLeftRadius = 6; badge.style.borderBottomRightRadius = 6;
        badge.style.paddingLeft = 6; badge.style.paddingRight = 6; badge.style.paddingTop = 2; badge.style.paddingBottom = 2;
        badge.style.unityFontDefinition = Fd();
        head.Add(badge);

        int planIdx = Mathf.Clamp(GameData.SelectedDispatchPlanIndex, 0, GameData.DispatchPlans.Length - 1);
        string planName = GameData.DispatchPlans[planIdx].Name;
        var planLbl = new Label($"运行方案：{planName}");
        planLbl.style.fontSize = 12; planLbl.style.color = new Color(0.3f, 0.35f, 0.4f, 0.95f);
        planLbl.style.unityFontDefinition = Fd();
        planLbl.style.overflow = Overflow.Hidden;
        planLbl.style.textOverflow = TextOverflow.Ellipsis;
        w.Add(planLbl);

        // 三个单行数据小卡：客流 / 资金 / 运营天数
        var chips = new VisualElement();
        chips.style.flexDirection = FlexDirection.Row;
        w.Add(chips);
        void Chip(string text)
        {
            var c = new Label(text);
            c.style.fontSize = 11; c.style.color = Ink; c.style.unityFontDefinition = Fd();
            c.style.backgroundColor = new Color(0f, 0f, 0f, 0.05f);
            c.style.borderTopLeftRadius = c.style.borderTopRightRadius = 8;
            c.style.borderBottomLeftRadius = c.style.borderBottomRightRadius = 8;
            c.style.paddingLeft = 8; c.style.paddingRight = 8; c.style.paddingTop = 2; c.style.paddingBottom = 2;
            c.style.marginRight = 6;
            c.style.unityTextAlign = TextAnchor.MiddleCenter;
            chips.Add(c);
        }
        Chip($"客流 {GameData.ExpectedPassengers} 人次");
        Chip($"资金 {GameData.Money:N0} 沙币");
        Chip($"第 {GameData.Day} 天");

        // 车况条：随车况着色（≥60 绿，≥35 琥珀，其余红）
        var condRow = new VisualElement();
        condRow.style.flexDirection = FlexDirection.Row;
        condRow.style.alignItems = Align.Center;
        w.Add(condRow);
        var condLbl = new Label("车况");
        condLbl.style.fontSize = 11; condLbl.style.color = new Color(0.45f, 0.45f, 0.5f, 0.9f); condLbl.style.unityFontDefinition = Fd();
        condLbl.style.marginRight = 8;
        condRow.Add(condLbl);
        var track = new VisualElement();
        track.style.flexGrow = 1; track.style.height = 6;
        track.style.backgroundColor = new Color(0f, 0f, 0f, 0.08f);
        track.style.borderTopLeftRadius = track.style.borderTopRightRadius = 3;
        track.style.borderBottomLeftRadius = track.style.borderBottomRightRadius = 3;
        track.style.overflow = Overflow.Hidden;
        condRow.Add(track);
        int cond = Mathf.Clamp(GameData.TrainCondition, 0, 100);
        var fill = new VisualElement();
        fill.style.height = Length.Percent(100);
        fill.style.width = Length.Percent(cond);
        fill.style.backgroundColor = cond >= 60 ? new Color(0.22f, 0.66f, 0.36f, 1f)
                                   : cond >= 35 ? new Color(0.92f, 0.64f, 0.16f, 1f)
                                   : new Color(0.88f, 0.26f, 0.24f, 1f);
        track.Add(fill);
        var condVal = new Label(cond + "%");
        condVal.style.fontSize = 11; condVal.style.color = Ink; condVal.style.unityFontDefinition = Fd();
        condVal.style.marginLeft = 8;
        condRow.Add(condVal);

        foreach (var child in w.Children()) child.style.flexShrink = 0;
        w.RegisterCallback<PointerEnterEvent>(_ => w.style.scale = new Scale(new Vector2(1.03f, 1.03f)));
        w.RegisterCallback<PointerLeaveEvent>(_ => w.style.scale = new Scale(new Vector2(1f, 1f)));
        w.RegisterCallback<ClickEvent>(_ => LaunchApp("RDA"));
        return w;
    }

    private VisualElement BuildGalleryWidget()
    {
        var w = new VisualElement();
        w.style.width = 300; w.style.height = 300; w.style.flexShrink = 0;
        w.style.marginLeft = 0; w.style.marginRight = 0;
        w.style.borderTopLeftRadius = 24; w.style.borderTopRightRadius = 24;
        w.style.borderBottomLeftRadius = 24; w.style.borderBottomRightRadius = 24;
        w.style.borderTopWidth = 1; w.style.borderBottomWidth = 1;
        w.style.borderLeftWidth = 1; w.style.borderRightWidth = 1;
        w.style.borderTopColor = GlassBorderSoft; w.style.borderBottomColor = GlassBorderSoft;
        w.style.borderLeftColor = GlassBorderSoft; w.style.borderRightColor = GlassBorderSoft;
        w.style.overflow = Overflow.Hidden;
        w.style.justifyContent = Justify.FlexEnd;
        w.pickingMode = PickingMode.Position;
        w.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("scale") };
        w.style.transitionDuration = new List<TimeValue> { new TimeValue(140, TimeUnit.Millisecond) };

        var bgSp = Resources.Load<Sprite>("bg/songqiao_station");
        if (bgSp != null)
        {
            var bgImg = new Image { sprite = bgSp };
            bgImg.style.position = Position.Absolute;
            bgImg.style.top = 0; bgImg.style.left = 0; bgImg.style.right = 0; bgImg.style.bottom = 0;
            bgImg.scaleMode = ScaleMode.ScaleAndCrop;
            w.Add(bgImg);
        }
        else
        {
            w.style.backgroundColor = new Color(0.2f, 0.18f, 0.22f, 0.85f);
        }

        var banner = new VisualElement();
        banner.style.height = 46;
        banner.style.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 0.75f);
        banner.style.flexDirection = FlexDirection.Column;
        banner.style.justifyContent = Justify.Center;
        banner.style.paddingLeft = 10; banner.style.paddingRight = 10;
        banner.style.overflow = Overflow.Hidden;
        w.Add(banner);

        var title = new Label("回忆 · 松桥午后");
        title.style.fontSize = 13; title.style.color = new Color(0.98f, 0.93f, 0.80f, 1f); title.style.unityFontDefinition = Fd();
        title.style.overflow = Overflow.Hidden;
        title.style.textOverflow = TextOverflow.Ellipsis;
        banner.Add(title);

        var subtitle = new Label("轻触打开相册回顾");
        subtitle.style.fontSize = 11; subtitle.style.color = new Color(1f, 1f, 1f, 0.72f); subtitle.style.unityFontDefinition = Fd();
        subtitle.style.overflow = Overflow.Hidden;
        subtitle.style.textOverflow = TextOverflow.Ellipsis;
        banner.Add(subtitle);

        w.RegisterCallback<PointerEnterEvent>(_ => w.style.scale = new Scale(new Vector2(1.04f, 1.04f)));
        w.RegisterCallback<PointerLeaveEvent>(_ => w.style.scale = new Scale(new Vector2(1f, 1f)));
        w.RegisterCallback<ClickEvent>(_ => LaunchApp("相册"));
        return w;
    }

    private VisualElement BuildCalendarWidget()
    {
        var now = RailwayRenaissance.UI.Tablet.TabletDateTime.Now;
        var w = new VisualElement();
        w.style.width = 300; w.style.height = 300;
        w.style.flexShrink = 0;
        w.style.backgroundColor = new Color(0.97f, 0.96f, 0.95f, 0.97f);
        w.style.borderTopLeftRadius = w.style.borderTopRightRadius = 28;
        w.style.borderBottomLeftRadius = w.style.borderBottomRightRadius = 28;
        w.style.borderTopWidth = w.style.borderBottomWidth = w.style.borderLeftWidth = w.style.borderRightWidth = 1;
        w.style.borderTopColor = w.style.borderBottomColor = w.style.borderLeftColor = w.style.borderRightColor = new Color(0.85f, 0.82f, 0.78f, 0.8f);
        w.style.paddingLeft = 16; w.style.paddingRight = 16; w.style.paddingTop = 14; w.style.paddingBottom = 10;
        w.style.overflow = Overflow.Hidden;
        w.pickingMode = PickingMode.Position;
        w.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("scale") };
        w.style.transitionDuration = new List<TimeValue> { new TimeValue(140, TimeUnit.Millisecond) };

        // 抬头：年/月，右侧是游戏里的运营天数
        var head = new VisualElement();
        head.style.flexDirection = FlexDirection.Row;
        head.style.justifyContent = Justify.SpaceBetween;
        head.style.alignItems = Align.Center;
        head.style.flexShrink = 0;
        w.Add(head);
        var monthLbl = new Label($"{now.Year}/{now.Month}");
        monthLbl.style.fontSize = 24; monthLbl.style.color = Ink; monthLbl.style.unityFontDefinition = Fd();
        head.Add(monthLbl);
        var opLbl = new Label($"运营第 {GameData.Day} 天");
        opLbl.style.fontSize = 11; opLbl.style.color = new Color(0.45f, 0.45f, 0.5f, 0.9f); opLbl.style.unityFontDefinition = Fd();
        head.Add(opLbl);

        // 星期行（周一起始）
        string[] wk = { "一", "二", "三", "四", "五", "六", "日" };
        var wkRow = new VisualElement();
        wkRow.style.flexDirection = FlexDirection.Row;
        wkRow.style.marginTop = 8; wkRow.style.flexShrink = 0;
        w.Add(wkRow);
        for (int k = 0; k < 7; k++)
        {
            var l = new Label(wk[k]);
            l.style.width = 0; l.style.flexGrow = 1; l.style.fontSize = 11;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = 0; l.style.flexShrink = 0;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.color = k >= 5 ? new Color(0.23f, 0.51f, 0.96f, 0.9f) : new Color(0.35f, 0.35f, 0.40f, 0.9f);
            l.style.unityFontDefinition = Fd();
            wkRow.Add(l);
        }

        // 日期格：当天用强调色圆块
        var first = new System.DateTime(now.Year, now.Month, 1);
        int offset = ((int)first.DayOfWeek + 6) % 7;
        int days = System.DateTime.DaysInMonth(now.Year, now.Month);
        var grid = new VisualElement();
        grid.style.flexGrow = 1; grid.style.justifyContent = Justify.SpaceAround;
        grid.style.marginTop = 4;
        w.Add(grid);
        for (int row = 0; row < 6; row++)
        {
            var rowEl = new VisualElement();
            rowEl.style.flexDirection = FlexDirection.Row;
            for (int col = 0; col < 7; col++)
            {
                int day = row * 7 + col - offset + 1;
                var cell = new VisualElement();
                cell.style.width = 0; cell.style.flexGrow = 1; cell.style.height = 31;
                cell.style.alignItems = Align.Center; cell.style.justifyContent = Justify.Center;
                if (day >= 1 && day <= days)
                {
                    bool today = day == now.Day;
                    var inner = new Label(day.ToString());
                    inner.style.width = 28; inner.style.height = 28;
                    inner.style.unityTextAlign = TextAnchor.MiddleCenter;
                    inner.style.fontSize = 13;
                    inner.style.unityFontDefinition = Fd();
                    if (today)
                    {
                        inner.style.backgroundColor = RailwayRenaissance.UI.Tablet.TabletTheme.AccentOnLight;
                        inner.style.color = Color.white;
                        inner.style.borderTopLeftRadius = inner.style.borderTopRightRadius = 14;
                        inner.style.borderBottomLeftRadius = inner.style.borderBottomRightRadius = 14;
                    }
                    else inner.style.color = col >= 5 ? new Color(0.23f, 0.51f, 0.96f, 1f) : Ink;
                    cell.Add(inner);
                }
                rowEl.Add(cell);
            }
            grid.Add(rowEl);
        }

        w.RegisterCallback<PointerEnterEvent>(_ => w.style.scale = new Scale(new Vector2(1.02f, 1.02f)));
        w.RegisterCallback<PointerLeaveEvent>(_ => w.style.scale = new Scale(new Vector2(1f, 1f)));
        w.RegisterCallback<ClickEvent>(_ => LaunchApp("日历"));
        return w;
    }

    /// <summary>Dock 右侧是最近使用的最多三个后台应用；从后台关掉就不再显示，没有后台应用时连分隔线一起隐藏。</summary>
    private void RefreshDockRecents()
    {
        if (dockRecentBox == null) return;
        dockRecentBox.Clear();
        var recent = new List<TabletTaskSession>(tabletTasks);
        recent.Sort((a, b) => b.LastActivated.CompareTo(a.LastActivated));
        int shown = 0;
        foreach (var task in recent)
        {
            if (shown >= 3) break;
            if (System.Array.IndexOf(DockMainApps, task.AppId) >= 0) continue;
            dockRecentBox.Add(BuildDockIcon(task.AppId));
            shown++;
        }
        if (dockRecentDivider != null) dockRecentDivider.style.display = shown > 0 ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private VisualElement BuildDockIcon(string name)
    {
        var box = new VisualElement { userData = name };
        box.style.marginLeft = 6; box.style.marginRight = 6;
        box.style.alignItems = Align.Center;
        box.style.justifyContent = Justify.Center;
        box.pickingMode = PickingMode.Position;
        box.Add(BuildIconTile(name, 58f, 18f, 30));

        box.RegisterCallback<PointerEnterEvent>(_ => box.style.scale = new Scale(new Vector2(1.12f, 1.12f)));
        box.RegisterCallback<PointerLeaveEvent>(_ => box.style.scale = new Scale(new Vector2(1f, 1f)));
        box.RegisterCallback<ClickEvent>(_ => LaunchApp(name));
        return box;
    }

    private VisualElement BuildRailwayFolderIcon()
    {
        var cell = new VisualElement();
        cell.style.width = 96; cell.style.height = 88;
        cell.style.alignItems = Align.Center;
        cell.style.justifyContent = Justify.FlexEnd;
        cell.style.marginLeft = 14; cell.style.marginRight = 14;
        cell.style.marginTop = 10; cell.style.marginBottom = 10;
        cell.style.paddingBottom = 10;
        cell.pickingMode = PickingMode.Position;

        // 文件夹外壳：浅色半透明圆角方块，内含 3 列迷你图标（对照 HyperOS 桌面文件夹）
        var folderBox = new VisualElement();
        folderBox.style.width = 60; folderBox.style.height = 60;
        folderBox.style.flexShrink = 0;
        folderBox.style.backgroundColor = new Color(1f, 1f, 1f, 0.42f);
        folderBox.style.borderTopLeftRadius = 17; folderBox.style.borderTopRightRadius = 17;
        folderBox.style.borderBottomLeftRadius = 17; folderBox.style.borderBottomRightRadius = 17;
        folderBox.style.flexDirection = FlexDirection.Row;
        folderBox.style.flexWrap = Wrap.Wrap;
        folderBox.style.alignContent = Align.FlexStart;
        folderBox.style.paddingLeft = 6; folderBox.style.paddingRight = 6;
        folderBox.style.paddingTop = 6; folderBox.style.paddingBottom = 6;
        folderBox.pickingMode = PickingMode.Ignore;
        cell.Add(folderBox);

        var folderApps = RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopLayout.Folder;
        for (int mi = 0; mi < folderApps.Count && mi < 9; mi++)
        {
            string mini = folderApps[mi];
            var slot = new VisualElement { pickingMode = PickingMode.Ignore };
            slot.style.width = 16; slot.style.height = 16; slot.style.flexShrink = 0;
            slot.style.alignItems = Align.Center; slot.style.justifyContent = Justify.Center;
            slot.Add(BuildIconTile(mini, 14f, 4f, 8));
            folderBox.Add(slot);
        }

        var label = new Label("铁路");
        label.style.fontSize = 13;
        label.style.color = new Color(0.15f, 0.15f, 0.18f, 0.85f);
        label.style.unityFontDefinition = Fd();
        label.style.marginTop = 6;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        cell.Add(label);

        cell.RegisterCallback<PointerEnterEvent>(_ => folderBox.style.scale = new Scale(new Vector2(1.08f, 1.08f)));
        cell.RegisterCallback<PointerLeaveEvent>(_ => folderBox.style.scale = new Scale(new Vector2(1f, 1f)));
        cell.RegisterCallback<ClickEvent>(_ => { if (!RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.JustDragged) OpenRailwayFolder(); });
        return cell;
    }

    private void BuildFolderOverlay()
    {
        folderOverlay = new VisualElement { name = "railway-folder-overlay" };
        folderOverlay.style.position = Position.Absolute;
        folderOverlay.style.top = 0; folderOverlay.style.left = 0;
        folderOverlay.style.right = 0; folderOverlay.style.bottom = 0;
        folderOverlay.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
        folderOverlay.style.alignItems = Align.Center;
        folderOverlay.style.justifyContent = Justify.Center;
        folderOverlay.style.display = DisplayStyle.None;
        desktop.Add(folderOverlay);

        folderOverlay.RegisterCallback<ClickEvent>(evt =>
        {
            if (evt.target == folderOverlay)
                CloseRailwayFolder();
        });

        // 展开态：不再套卡片，标题与图标直接铺在压暗的桌面上（对照参考图的 AI 文件夹）
        folderOverlay.style.backgroundColor = new Color(0.04f, 0.03f, 0.06f, 0.42f);
        var block = new VisualElement();
        block.style.width = 620;
        block.style.alignItems = Align.FlexStart;
        folderOverlay.Add(block);

        string savedFolderName = PlayerPrefs.GetString("TabletFolders", "铁路");
        var title = new Label(savedFolderName);
        title.style.fontSize = 44;
        title.style.color = Color.white;
        title.style.unityFontDefinition = Fd();
        title.style.marginLeft = 10; title.style.marginBottom = 36;
        block.Add(title);

        // 点标题重命名（Xiaomi 桌面做法），失焦或回车保存
        var renameField = new TextField { value = savedFolderName };
        renameField.style.width = 260; renameField.style.height = 52;
        renameField.style.fontSize = 30; renameField.style.unityFontDefinition = Fd();
        renameField.style.marginLeft = 10; renameField.style.marginBottom = 36;
        renameField.style.display = DisplayStyle.None;
        block.Add(renameField);
        title.RegisterCallback<ClickEvent>(_ =>
        {
            title.style.display = DisplayStyle.None;
            renameField.style.display = DisplayStyle.Flex;
            renameField.Focus();
        });
        renameField.RegisterCallback<FocusOutEvent>(_ =>
        {
            if (!string.IsNullOrEmpty(renameField.value.Trim()))
            {
                title.text = renameField.value.Trim();
                PlayerPrefs.SetString("TabletFolders", title.text);
                PlayerPrefs.Save();
            }
            renameField.style.display = DisplayStyle.None;
            title.style.display = DisplayStyle.Flex;
        });
        renameField.RegisterCallback<KeyDownEvent>(evt =>
        {
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) renameField.Blur();
        });

        var grid = new VisualElement();
        grid.style.flexDirection = FlexDirection.Row;
        grid.style.flexWrap = Wrap.Wrap;
        block.Add(grid);

        folderGridEl = grid;
        folderBlockEl = block;
        FillFolderGrid();
    }

    private readonly List<VisualElement> folderHiddenLayers = new List<VisualElement>();

    // 展开文件夹时，桌面上除壁纸、状态栏、手势条以外的内容都收起，背景只剩壁纸（对照 HyperOS：壁纸压暗，图标全部让位）
    private void OpenRailwayFolder()
    {
        if (folderOverlay == null) return;
        folderHiddenLayers.Clear();
        foreach (var child in desktop.Children())
        {
            if (child == folderOverlay || child == statusBar || child.name == "tablet-desktop-wallpaper") continue;
            if (child.resolvedStyle.position == Position.Absolute && child.resolvedStyle.height <= 8f) continue; // 底部手势条
            if (child.resolvedStyle.display == DisplayStyle.None) continue;
            child.style.display = DisplayStyle.None;
            folderHiddenLayers.Add(child);
        }
        folderOverlay.style.display = DisplayStyle.Flex;
    }

    private void CloseRailwayFolder()
    {
        if (folderOverlay != null)
            folderOverlay.style.display = DisplayStyle.None;
        foreach (var layer in folderHiddenLayers) layer.style.display = DisplayStyle.Flex;
        folderHiddenLayers.Clear();
    }

    private void AddWallpaperRidge(VisualElement parent)
    {
        // T298: 清理字符远山，避免在像素字体下渲染为底部的4条水平虚线
    }

    // ============ 岁月AI投影构建 ============
    private void BuildSuiyueWidget()
    {
        suiyueWidget = new VisualElement { name = "suiyue-widget" };
        suiyueWidget.style.position = Position.Absolute;
        suiyueWidget.style.bottom = 14; // 贴着 Dock 一侧：不压到 4:3 下铺满宽度的图标行
        suiyueWidget.style.right = 20;
        suiyueWidget.style.width = 110;
        suiyueWidget.style.alignItems = Align.Center;
        suiyueWidget.style.justifyContent = Justify.FlexEnd;
        suiyueWidget.pickingMode = PickingMode.Position;
        desktop.Add(suiyueWidget);

        // 气泡提示（Idle随机台词）
        suiyueBubble = new Label("");
        suiyueBubble.style.fontSize = 11;
        suiyueBubble.style.color = GlassText;
        suiyueBubble.style.unityFontDefinition = Fd();
        suiyueBubble.style.backgroundColor = GlassBg;
        suiyueBubble.style.borderTopLeftRadius = 8; suiyueBubble.style.borderTopRightRadius = 8;
        suiyueBubble.style.borderBottomLeftRadius = 8; suiyueBubble.style.borderBottomRightRadius = 8;
        suiyueBubble.style.paddingLeft = 6; suiyueBubble.style.paddingRight = 6;
        suiyueBubble.style.paddingTop = 4; suiyueBubble.style.paddingBottom = 4;
        suiyueBubble.style.whiteSpace = WhiteSpace.Normal;
        suiyueBubble.style.maxWidth = 100;
        suiyueBubble.style.display = DisplayStyle.None;
        suiyueBubble.pickingMode = PickingMode.Ignore;
        suiyueWidget.Add(suiyueBubble);

        // 角色小窗：圆形头像（黄铜描边的“岁”字）+ 名称 + 在线状态，不再是一张写着“少女”的深色卡片
        var card = new VisualElement();
        card.style.width = 84;
        card.style.alignItems = Align.Center;
        card.style.marginTop = 4;
        suiyueWidget.Add(card);

        var ring = new VisualElement();
        ring.style.width = 64; ring.style.height = 64;
        ring.style.borderTopLeftRadius = ring.style.borderTopRightRadius = 32;
        ring.style.borderBottomLeftRadius = ring.style.borderBottomRightRadius = 32;
        ring.style.backgroundColor = new Color(0.13f, 0.14f, 0.19f, 0.94f);
        ring.style.borderTopWidth = ring.style.borderBottomWidth = ring.style.borderLeftWidth = ring.style.borderRightWidth = 2;
        var brass = RailwayRenaissance.UI.Tablet.TabletTheme.Brass;
        ring.style.borderTopColor = ring.style.borderBottomColor = ring.style.borderLeftColor = ring.style.borderRightColor = brass;
        ring.style.alignItems = Align.Center; ring.style.justifyContent = Justify.Center;
        ring.pickingMode = PickingMode.Ignore;
        card.Add(ring);
        var glyph = new Label("岁");
        glyph.style.fontSize = 30; glyph.style.color = brass; glyph.style.unityFontDefinition = Fd();
        glyph.pickingMode = PickingMode.Ignore;
        ring.Add(glyph);

        var nameLabel = new Label("岁月");
        nameLabel.style.fontSize = 13; nameLabel.style.color = InkPrimary; nameLabel.style.unityFontDefinition = Fd();
        nameLabel.style.marginTop = 5;
        nameLabel.pickingMode = PickingMode.Ignore;
        card.Add(nameLabel);

        var status = new Label("● 在线");
        status.style.fontSize = 11; status.style.color = RailwayRenaissance.UI.Tablet.TabletTheme.SignalGreen; status.style.unityFontDefinition = Fd();
        status.pickingMode = PickingMode.Ignore;
        card.Add(status);

        // 点击展开对话
        card.RegisterCallback<ClickEvent>(_ => ShowSuiyueDialogue());

        // hover效果
        card.RegisterCallback<PointerEnterEvent>(_ => card.style.scale = new Scale(new Vector2(1.06f, 1.06f)));
        card.RegisterCallback<PointerLeaveEvent>(_ => card.style.scale = new Scale(new Vector2(1f, 1f)));
    }

    private void ShowSuiyueDialogue()
    {
        LaunchApp("岁月 · AI对话");
    }

    private sealed class SuiyueLine
    {
        public string Sender;
        public string Text;
        public Color Color;
    }

    private sealed class SuiyueDialogueState : ITabletTaskLifecycle
    {
        public readonly List<SuiyueLine> Lines = new List<SuiyueLine>();
        public void OnViewCreated(VisualElement view, bool restored) { }
        public void OnForeground(VisualElement view) { }
        public void OnBackground(VisualElement view) { }
        public void OnViewReclaimed(VisualElement view) { }
        public void OnClosed(VisualElement view) => Lines.Clear();
    }

    private sealed class NotesTabletTaskLifecycle : ITabletTaskLifecycle
    {
        public void OnViewCreated(VisualElement view, bool restored) { }
        public void OnForeground(VisualElement view) => TabletNotesAppUI.RefreshDayReport(view);
        public void OnBackground(VisualElement view) { }
        public void OnViewReclaimed(VisualElement view) => TabletNotesAppUI.ReleaseTaskView(view);
        public void OnClosed(VisualElement view) => TabletNotesAppUI.ReleaseTaskView(view);
    }

    private sealed class MusicTabletTaskLifecycle : ITabletTaskLifecycle
    {
        public void OnViewCreated(VisualElement view, bool restored) { }
        public void OnForeground(VisualElement view) => TabletMusicAppUI.SetTaskViewForeground(view, true);
        public void OnBackground(VisualElement view) => TabletMusicAppUI.SetTaskViewForeground(view, false);
        public void OnViewReclaimed(VisualElement view) => TabletMusicAppUI.ReleaseTaskView(view);
        public void OnClosed(VisualElement view) => TabletMusicAppUI.CloseTaskView(view);
    }

    private sealed class WikiTabletTaskLifecycle : ITabletTaskLifecycle
    {
        public void OnViewCreated(VisualElement view, bool restored) { }
        public void OnForeground(VisualElement view) => TabletWikiAppUI.RefreshStoryProgress();
        public void OnBackground(VisualElement view) { }
        public void OnViewReclaimed(VisualElement view) { }
        public void OnClosed(VisualElement view) { }
    }

    private sealed class ExploreTabletTaskLifecycle : ITabletTaskLifecycle
    {
        internal ExploreMapView.SessionState SavedState { get; private set; }
        public void OnViewCreated(VisualElement view, bool restored) => SavedState = null;
        public void OnForeground(VisualElement view) => view.Q<ExploreMapView>()?.SetForeground(true);
        public void OnBackground(VisualElement view) => view.Q<ExploreMapView>()?.SetForeground(false);
        public void OnViewReclaimed(VisualElement view)
        {
            SavedState = view.Q<ExploreMapView>()?.CaptureSession() ?? SavedState;
        }
        public void OnClosed(VisualElement view) => SavedState = null;
    }

    private static bool NotifyTaskLifecycle(System.Action callback)
    {
        try { callback(); return true; }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[GameMainUI] Tablet lifecycle callback failed: " + ex.Message);
            return false;
        }
    }

    private void BuildSuiyueDialogue(VisualElement win)
    {
        win.style.height = 400;
        var state = activeTabletTask?.AppState as SuiyueDialogueState;
        if (state == null)
        {
            state = new SuiyueDialogueState();
            state.Lines.Add(new SuiyueLine { Sender = "岁月", Text = "我可是高性能AI！有什么需要帮忙的吗？", Color = GlassAccent });
            if (activeTabletTask != null)
            {
                activeTabletTask.AppState = state;
                activeTabletTask.Lifecycle = state;
            }
        }

        // 对话历史区
        var chatArea = new VisualElement { name = "suiyue-chat-area" };
        chatArea.style.flexGrow = 1;
        chatArea.style.flexDirection = FlexDirection.Column;
        chatArea.style.marginTop = 8;
        win.Add(chatArea);

        foreach (SuiyueLine line in state.Lines)
            AddChatBubble(chatArea, line.Sender, line.Text, line.Color);

        // 快捷问题按钮
        string[] quickQuestions = { "今天运营怎么样？", "沙能渗透率多少？", "讲个故事吧", "你是谁？" };
        var btnRow = new VisualElement();
        btnRow.style.flexDirection = FlexDirection.Row;
        btnRow.style.flexWrap = Wrap.Wrap;
        btnRow.style.marginTop = 8;
        win.Add(btnRow);

        foreach (var q in quickQuestions)
        {
            var qb = new Button(() =>
            {
                AppendSuiyueLine(state, chatArea, "林彪悍", q, GlassText);
                // 岁月回复
                string reply = q switch
                {
                    "今天运营怎么样？" => "请查看运营面板中的当日客流和收入。",
                    "沙能渗透率多少？" => "当前线路的沙能竞争情况可以在运营面板查看。",
                    "讲个故事吧" => "从前有一条铁路，它被全世界遗忘了。但有一个人，他没有忘记它……",
                    "你是谁？" => "我叫岁月！是0721号沙子飞猪号搭载的AI原型。2053年制造，沉睡了23年呢。",
                    _ => "嗯……让我想想。",
                };
                AppendSuiyueLine(state, chatArea, "岁月", reply, GlassAccent);
            }) { text = q };
            qb.style.fontSize = 11; qb.style.height = 28;
            qb.style.unityTextAlign = TextAnchor.MiddleCenter; qb.style.unityFontDefinition = Fd();
            qb.style.backgroundColor = GlassBgSoft; qb.style.color = GlassText;
            qb.style.borderTopLeftRadius = 8; qb.style.borderTopRightRadius = 8;
            qb.style.borderBottomLeftRadius = 8; qb.style.borderBottomRightRadius = 8;
            qb.style.marginRight = 4; qb.style.marginBottom = 4;
            btnRow.Add(qb);
        }
    }

    private void AppendSuiyueLine(SuiyueDialogueState state, VisualElement chatArea, string sender, string text, Color color)
    {
        state.Lines.Add(new SuiyueLine { Sender = sender, Text = text, Color = color });
        AddChatBubble(chatArea, sender, text, color);
    }

    private void AddChatBubble(VisualElement parent, string sender, string text, Color senderColor)
    {
        var bubble = new VisualElement();
        bubble.style.marginTop = 6;
        bubble.style.backgroundColor = GlassBgSoft;
        bubble.style.borderTopLeftRadius = 8; bubble.style.borderTopRightRadius = 8;
        bubble.style.borderBottomLeftRadius = 8; bubble.style.borderBottomRightRadius = 8;
        bubble.style.paddingLeft = 10; bubble.style.paddingRight = 10;
        bubble.style.paddingTop = 6; bubble.style.paddingBottom = 6;
        // 岁月的消息在左侧带圆形头像，其他发言人保持原样
        bool suiyue = sender == "岁月";
        if (suiyue)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.FlexStart; row.style.marginTop = 6;
            var avatar = new VisualElement { name = "suiyue-avatar", pickingMode = PickingMode.Ignore };
            avatar.style.width = 36; avatar.style.height = 36; avatar.style.flexShrink = 0; avatar.style.marginRight = 8;
            avatar.style.borderTopLeftRadius = 18; avatar.style.borderTopRightRadius = 18; avatar.style.borderBottomLeftRadius = 18; avatar.style.borderBottomRightRadius = 18;
            var tex = Resources.Load<Texture2D>("UI/Avatars/suiyue_chat");
            if (tex != null) avatar.style.backgroundImage = new StyleBackground(tex);
            row.Add(avatar);
            bubble.style.marginTop = 0; bubble.style.flexGrow = 1; bubble.style.flexShrink = 1;
            row.Add(bubble);
            parent.Add(row);
        }
        else parent.Add(bubble);

        var name = new Label(sender);
        name.style.fontSize = 12; name.style.color = senderColor; name.style.unityFontDefinition = Fd();
        bubble.Add(name);

        var msg = new Label(text) { name = "suiyue-message" };
        msg.style.fontSize = 13; msg.style.color = GlassText; msg.style.unityFontDefinition = Fd();
        msg.style.whiteSpace = WhiteSpace.Normal; msg.style.marginTop = 2;
        bubble.Add(msg);
    }

    /// <summary>应用图标方块：桌面与 Dock 共用，颜色按应用类型区分。</summary>
    private VisualElement BuildIconTile(string name, float size, float radius, int glyphSize)
    {
        var tile = new VisualElement { pickingMode = PickingMode.Ignore };
        tile.style.width = size; tile.style.height = size;
        tile.style.flexShrink = 0;
        tile.style.alignItems = Align.Center;
        tile.style.justifyContent = Justify.Center;
        tile.style.borderTopLeftRadius = radius; tile.style.borderTopRightRadius = radius;
        tile.style.borderBottomLeftRadius = radius; tile.style.borderBottomRightRadius = radius;

        // 根据App类型选择背景色（HyperOS 原生实色不透明底）
        Color iconBg;
        Color iconFg;
        switch (name)
        {
            case "设置": case "时钟": case "日历": case "计算器": case "文件管理":
                iconBg = new Color(0.92f, 0.93f, 0.95f, 1f);  // 系统工具：浅灰白实底
                iconFg = new Color(0.18f, 0.18f, 0.22f, 1f);
                break;
            case "天气":
                iconBg = new Color(0.25f, 0.58f, 0.92f, 1f);  // 天气蓝
                iconFg = Color.white;
                break;
            case "笔记":
                iconBg = new Color(0.96f, 0.76f, 0.26f, 1f);  // 便签暖黄
                iconFg = new Color(0.2f, 0.15f, 0.05f, 1f);
                break;
            case "音乐":
                iconBg = new Color(0.22f, 0.75f, 0.45f, 1f);  // 音乐草绿
                iconFg = Color.white;
                break;
            case "相册":
                iconBg = new Color(0.95f, 0.42f, 0.32f, 1f);  // 相册珊瑚粉红
                iconFg = Color.white;
                break;
            case "地图":
                iconBg = new Color(0.22f, 0.68f, 0.85f, 1f);  // 地图天蓝
                iconFg = Color.white;
                break;
            case "铁路运营": case "RDA 助手": case "岁月": case "岁月 · AI对话": case "站务日志":
            case "铁路": case "驾驶台":
                iconBg = new Color(0.18f, 0.38f, 0.65f, 1f);  // 铁路功能：深工装蓝实底
                iconFg = new Color(0.92f, 0.96f, 1f, 1f);
                break;
            case "阿里郎商店": case "未来网": case "白头疫苗":
                iconBg = new Color(0.78f, 0.22f, 0.22f, 1f);  // 朝鲜App：朝鲜国旗红实底
                iconFg = Color.white;
                break;
            case "应用商店":
                iconBg = new Color(0.95f, 0.52f, 0.18f, 1f);  // 应用市场：橙色实底
                iconFg = Color.white;
                break;
            case "安全中心":
                iconBg = new Color(0.28f, 0.72f, 0.42f, 1f);  // 安全中心：绿盾实底
                iconFg = Color.white;
                break;
            case "浏览器":
                iconBg = new Color(0.20f, 0.52f, 0.92f, 1f);  // 浏览器蓝实底
                iconFg = Color.white;
                break;
            case "媒姬百科":
                iconBg = new Color(0.12f, 0.52f, 0.46f, 1f);  // 百科青绿：摊开的书 + 书签
                iconFg = Color.white;
                break;
            case "米家":
                iconBg = new Color(0.95f, 0.45f, 0.20f, 1f);  // 米家橙
                iconFg = Color.white;
                break;
            default:
                iconBg = new Color(0.88f, 0.90f, 0.93f, 1f);
                iconFg = new Color(0.2f, 0.2f, 0.25f, 1f);
                break;
        }

        tile.style.backgroundColor = iconBg;

        RailwayRenaissance.UI.Tablet.TabletIconKind? vector = name switch
        {
            "音乐" => RailwayRenaissance.UI.Tablet.TabletIconKind.MusicNote,
            "设置" => RailwayRenaissance.UI.Tablet.TabletIconKind.Gear,
            "天气" => RailwayRenaissance.UI.Tablet.TabletIconKind.Sun,
            "RDA" => RailwayRenaissance.UI.Tablet.TabletIconKind.Cube,
            "岁月 · AI对话" => RailwayRenaissance.UI.Tablet.TabletIconKind.Sparkle,
            "米聊" => RailwayRenaissance.UI.Tablet.TabletIconKind.Chat,
            "驾驶台" => RailwayRenaissance.UI.Tablet.TabletIconKind.Train,
            "归途" => RailwayRenaissance.UI.Tablet.TabletIconKind.Home,
            "媒姬百科" => RailwayRenaissance.UI.Tablet.TabletIconKind.Encyclopedia,
            "相册" => RailwayRenaissance.UI.Tablet.TabletIconKind.Image,
            "笔记" => RailwayRenaissance.UI.Tablet.TabletIconKind.Note,
            "浏览器" => RailwayRenaissance.UI.Tablet.TabletIconKind.Globe,
            "安全中心" => RailwayRenaissance.UI.Tablet.TabletIconKind.Shield,
            "米家" => RailwayRenaissance.UI.Tablet.TabletIconKind.Bolt,
            "应用商店" => RailwayRenaissance.UI.Tablet.TabletIconKind.Star,
            "阿里郎商店" => RailwayRenaissance.UI.Tablet.TabletIconKind.Apps,
            "未来网" => RailwayRenaissance.UI.Tablet.TabletIconKind.Globe,
            "白头疫苗" => RailwayRenaissance.UI.Tablet.TabletIconKind.Shield,
            "时钟" => RailwayRenaissance.UI.Tablet.TabletIconKind.Clock,
            "日历" => RailwayRenaissance.UI.Tablet.TabletIconKind.Calendar,
            "计算器" => RailwayRenaissance.UI.Tablet.TabletIconKind.Calc,
            "文件管理" => RailwayRenaissance.UI.Tablet.TabletIconKind.Folder,
            "地图" => RailwayRenaissance.UI.Tablet.TabletIconKind.Map,
            _ => null
        };
        if (name == "媒姬百科")
        {
            // 媒姬：代码绘制的双马尾小姑娘（图标自带底色，铺满整块）
            tile.style.backgroundColor = RailwayRenaissance.UI.Tablet.TabletMediaMascot.Paper;
            tile.style.overflow = Overflow.Hidden;
            tile.Add(new RailwayRenaissance.UI.Tablet.TabletMediaMascot(size, false));
        }
        else if (TabletArirangStoreUI.TryGetIcon(name, out var storeIcon, out var storeColor))
        {
            tile.style.backgroundColor = storeColor;
            tile.Add(new TabletIconElement(storeIcon, size * 0.56f, Color.white));
        }
        else if (vector.HasValue)
        {
            tile.Add(new RailwayRenaissance.UI.Tablet.TabletIconElement(vector.Value, size * 0.56f, iconFg));
        }
        else
        {
            var glyph = new Label(IconFor(name)) { pickingMode = PickingMode.Ignore };
            glyph.style.fontSize = glyphSize;
            glyph.style.color = iconFg;
            glyph.style.unityFontDefinition = Fd();
            glyph.style.unityTextAlign = TextAnchor.MiddleCenter;
            tile.Add(glyph);
        }
        return tile;
    }

    private VisualElement BuildAppIcon(string name)
    {
        var cell = new VisualElement();
        cell.style.width = 96; cell.style.height = 88;
        cell.style.alignItems = Align.Center;
        cell.style.justifyContent = Justify.FlexEnd;
        cell.style.marginLeft = 14; cell.style.marginRight = 14;
        cell.style.marginTop = 10; cell.style.marginBottom = 10;
        cell.style.paddingBottom = 10;
        cell.pickingMode = PickingMode.Position;

        // 图标主体：HyperOS 风格的实色圆角方块（正方形 + 大圆角），音乐/设置/天气使用矢量图标
        var icon = BuildIconTile(name, 60f, 18f, 32);
        cell.Add(icon);

        var label = new Label(name);
        label.style.fontSize = 13;
        label.style.color = new Color(0.15f, 0.15f, 0.18f, 0.95f);
        label.style.unityFontDefinition = Fd();
        label.style.marginTop = 6;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        cell.Add(label);

        // hover 放大
        cell.RegisterCallback<PointerEnterEvent>(_ =>
        {
            icon.style.scale = new Scale(new Vector2(1.08f, 1.08f));
        });
        cell.RegisterCallback<PointerLeaveEvent>(_ =>
        {
            icon.style.scale = new Scale(new Vector2(1f, 1f));
        });
        cell.RegisterCallback<ClickEvent>(_ => { if (!RailwayRenaissance.UI.Tablet.SystemShell.TabletDesktopDrag.JustDragged) LaunchApp(name); });
        return cell;
    }

    private string IconFor(string name)
    {
        switch (name)
        {
            // 第三方App（蓝色）
            case "RDA": return "R";
            case "驾驶台": return "🚂";
            case "归途": return "归";
            case "媒姬百科": return "百";
            // 系统App（深色）
            case "相册": return "山";
            case "音乐": return "♪";
            case "笔记": return "記";
            case "设置": return "⚙";
            case "浏览器": return "○";
            case "安全中心": return "盾";
            case "米家": return "⚡";
            case "应用商店": return "☆";
            // 朝鲜App（红色）
            case "阿里郎商店": return "购";
            case "未来网": return "網";
            case "白头疫苗": return "🛡";
            // 工具App（深色）
            case "时钟": return "時";
            case "日历": return "日";
            case "天气": return "天";
            case "计算器": return "計";
            case "文件管理": return "文";
            case "地图": return "地";
            default: return "·";
        }
    }

    // ============ App 层（窗口化） ============
    private VisualElement appLayer;
    private readonly List<TabletTaskSession> tabletTasks = new List<TabletTaskSession>();
    private TabletTaskSession activeTabletTask;
    private VisualElement systemNavigationBar;
    private VisualElement recentTasksOverlay;
    private Focusable recentPreviousFocus;
    private ScrollView recentTasksList;
    private IVisualElementScheduledItem navFadeSchedule;
    private VisualElement navHint;
    private float memoryCheckTimer;
    private long tabletActivationSequence;
    private readonly TabletEdgeGesture tabletEdgeGesture = new TabletEdgeGesture();
    private readonly HashSet<int> activeTouchPointers = new HashSet<int>();
    private bool suppressNextGestureClick;
    private bool dispatchingSystemBack;
    private int rebindConsumedFrame = -1;
    private const float SystemNavBarHeight = 44f;
    private const long MinimumMemorySoftBudgetBytes = 768L * 1024L * 1024L;

    private void BuildAppLayer()
    {
        appLayer = new VisualElement { name = "tablet-app-layer" };
        appLayer.style.position = Position.Absolute;
        appLayer.style.top = 0; appLayer.style.left = 0;
        appLayer.style.right = 0; appLayer.style.bottom = 0;
        appLayer.style.display = DisplayStyle.None;
        appLayer.focusable = true;
        appLayer.style.alignItems = Align.Center;
        appLayer.style.justifyContent = Justify.Center;
        root.Add(appLayer);
        tabletShellView?.Dispose();
        tabletShellView = new TabletShellView(root, tabletShellState, gameFont, () => LaunchApp("设置"), PresentationPreferences);
        tabletShellView.OnRequestCapture = TriggerShellBlurCapture;
        tabletNotifyBanner?.Dispose();
        tabletNotifyBanner = new RailwayRenaissance.UI.Tablet.SystemShell.TabletNotifyBanner(root, tabletShellState);
        RailwayRenaissance.UI.Tablet.SystemShell.TabletNotify.Attach(tabletShellState, LaunchApp, m => tabletNotifyBanner?.ShowToast(m));
        tabletShellView.SetVisible(unlocked);
        BuildSystemNavigation();
        ApplyPresentation();
    }

    private void BuildSystemNavigation()
    {
        systemNavigationBar = new VisualElement { name = "tablet-system-navigation" };
        systemNavigationBar.style.position = Position.Absolute;
        systemNavigationBar.style.left = 0;
        systemNavigationBar.style.right = 0;
        systemNavigationBar.style.bottom = 0;
        systemNavigationBar.style.height = SystemNavBarHeight;
        systemNavigationBar.style.flexDirection = FlexDirection.Row;
        systemNavigationBar.style.alignItems = Align.Center;
        systemNavigationBar.style.justifyContent = Justify.SpaceAround;
        systemNavigationBar.style.backgroundColor = new Color(0.055f, 0.06f, 0.075f, 0.96f);
        systemNavigationBar.style.display = DisplayStyle.None;
        systemNavigationBar.style.translate = new Translate(0, Length.Percent(100));
        systemNavigationBar.pickingMode = PickingMode.Ignore;
        systemNavigationBar.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("translate") };
        systemNavigationBar.style.transitionDuration = new List<TimeValue> { new TimeValue(RailwayRenaissance.UI.Tablet.TabletTheme.MotionMs(220), TimeUnit.Millisecond) };

        var back = CreateTabletNavButton("‹", "返回", () => { if (ConsumeNavLongPress()) return; ShowTabletNavigationBar(); RequestSystemBack(); });
        back.name = "tablet-nav-back";
        RailwayRenaissance.UI.Tablet.TabletUIHelper.SetButtonIcon(back, RailwayRenaissance.UI.Tablet.TabletIconKind.Back, 26, new Color(0.82f, 0.84f, 0.88f, 0.85f));
        var home = CreateTabletNavButton("●", "主页", () => { if (ConsumeNavLongPress()) return; ShowTabletNavigationBar(); ReturnToTabletHome(); });
        home.name = "tablet-nav-home";
        RailwayRenaissance.UI.Tablet.TabletUIHelper.SetButtonIcon(home, RailwayRenaissance.UI.Tablet.TabletIconKind.Circle, 26, new Color(0.82f, 0.84f, 0.88f, 0.85f));
        var recents = CreateTabletNavButton("▢", "最近应用", () => { if (ConsumeNavLongPress()) return; ShowTabletNavigationBar(); OpenRecentTasks(); });
        recents.name = "tablet-nav-recents";
        RailwayRenaissance.UI.Tablet.TabletUIHelper.SetButtonIcon(recents, RailwayRenaissance.UI.Tablet.TabletIconKind.Square, 26, new Color(0.82f, 0.84f, 0.88f, 0.85f));
        AttachNavLongPress(back, RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationOptions.Slot.BackLongPress);
        AttachNavLongPress(home, RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationOptions.Slot.HomeLongPress);
        AttachNavLongPress(recents, RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationOptions.Slot.MenuLongPress);
        systemNavigationBar.Add(back);
        systemNavigationBar.Add(home);
        systemNavigationBar.Add(recents);
        root.Add(systemNavigationBar);

        // 底部细条：提示“从这里上滑”，导航栏呼出时淡出
        navHint = new VisualElement { name = "tablet-nav-hint", pickingMode = PickingMode.Ignore };
        navHint.style.position = Position.Absolute;
        navHint.style.bottom = 6;
        navHint.style.left = Length.Percent(50);
        navHint.style.translate = new Translate(Length.Percent(-50), 0);
        navHint.style.width = 150; navHint.style.height = 5;
        navHint.style.borderTopLeftRadius = navHint.style.borderTopRightRadius = 3;
        navHint.style.borderBottomLeftRadius = navHint.style.borderBottomRightRadius = 3;
        navHint.style.backgroundColor = new Color(0.45f, 0.47f, 0.52f, 0.55f);
        navHint.style.display = DisplayStyle.None;
        root.Add(navHint);

        recentTasksOverlay = new VisualElement { name = "tablet-recent-tasks-overlay" };
        recentTasksOverlay.focusable = true;
        recentTasksOverlay.style.position = Position.Absolute;
        recentTasksOverlay.style.left = 0;
        recentTasksOverlay.style.right = 0;
        recentTasksOverlay.style.top = 0;
        recentTasksOverlay.style.bottom = 0;
        recentTasksOverlay.style.display = DisplayStyle.None;
        recentTasksOverlay.style.backgroundColor = new Color(0.035f, 0.045f, 0.07f, 0.94f);
        recentTasksOverlay.RegisterCallback<ClickEvent>(evt =>
        {
            if (evt.target == recentTasksOverlay) CloseRecentTasks();
        });

        var recentContent = new VisualElement { name = "tablet-recent-tasks-content" };
        recentContent.style.position = Position.Absolute;
        recentContent.style.left = 28;
        recentContent.style.right = 28;
        recentContent.style.top = 24;
        recentContent.style.bottom = 16;
        recentContent.style.flexDirection = FlexDirection.Column;
        recentTasksOverlay.Add(recentContent);

        var header = new VisualElement();
        header.style.height = 48;
        header.style.flexDirection = FlexDirection.Row;
        header.style.alignItems = Align.Center;
        header.style.justifyContent = Justify.SpaceBetween;
        var title = new Label("最近应用");
        title.style.fontSize = 22;
        title.style.color = new Color(0.95f, 0.92f, 0.86f, 1f);
        title.style.unityFontDefinition = Fd();
        header.Add(title);
        var closeAll = CreateTabletNavButton("全部关闭", "关闭全部任务", CloseAllTabletTasks);
        closeAll.name = "tablet-recent-close-all";
        closeAll.style.width = 112;
        closeAll.style.minWidth = 112;
        header.Add(closeAll);
        recentContent.Add(header);

        recentTasksList = new ScrollView(ScrollViewMode.Horizontal) { name = "tablet-recent-tasks-list" };
        recentTasksList.style.flexGrow = 1;
        recentTasksList.horizontalScrollerVisibility = ScrollerVisibility.Auto;
        recentTasksList.verticalScrollerVisibility = ScrollerVisibility.Hidden;
        recentContent.Add(recentTasksList);
        var hint = new Label("轻触卡片切回应用 · × 结束任务");
        hint.style.position = Position.Absolute;
        hint.style.left = 28;
        hint.style.bottom = 8;
        hint.style.color = new Color(0.75f, 0.76f, 0.80f, 0.82f);
        hint.style.fontSize = 11;
        hint.style.unityFontDefinition = Fd();
        recentTasksOverlay.Add(hint);
        root.Add(recentTasksOverlay);
    }

    private Button CreateTabletNavButton(string text, string tooltip, System.Action action)
    {
        var button = new Button(action) { text = text };
        button.tooltip = tooltip;
        button.style.minWidth = 72;
        button.style.width = 96;
        button.style.height = 44;
        button.style.marginLeft = 8;
        button.style.marginRight = 8;
        button.style.fontSize = 18;
        // 手势导航风格：去掉按钮外框，只留淡色符号
        button.style.color = new Color(0.82f, 0.84f, 0.88f, 0.85f);
        button.style.backgroundColor = Color.clear;
        button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 0;
        button.style.borderTopLeftRadius = 18;
        button.style.borderTopRightRadius = 18;
        button.style.borderBottomLeftRadius = 18;
        button.style.borderBottomRightRadius = 18;
        button.style.unityFontDefinition = Fd();
        return button;
    }

    private VisualElement CreateTabletTaskLayer(string appId)
    {
        if (appLayer != null && appLayer.childCount == 0 && appLayer.parent == root)
        {
            appLayer.name = "tablet-app-layer"; appLayer.viewDataKey = "tablet-app-layer-" + appId;
            return appLayer;
        }

        var layer = new VisualElement { name = "tablet-app-layer", viewDataKey = "tablet-app-layer-" + appId };
        layer.style.position = Position.Absolute;
        layer.style.top = 0;
        layer.style.left = 0;
        layer.style.right = 0;
        layer.style.bottom = 0;
        layer.style.display = DisplayStyle.None;
        layer.focusable = true;
        layer.style.alignItems = Align.Center;
        layer.style.justifyContent = Justify.Center;
        int shellIndex = root.IndexOf(tabletShellView.RootElement);
        root.Insert(Mathf.Max(0, shellIndex), layer);
        return layer;
    }

    private TabletTaskSession FindTabletTask(string appId)
    {
        for (int i = 0; i < tabletTasks.Count; i++)
            if (string.Equals(tabletTasks[i].AppId, appId, System.StringComparison.Ordinal)) return tabletTasks[i];
        return null;
    }

    private float lastReturnedHomeAt = -10f;

    private void ReturnToTabletHome()
    {
        TabletXiaomiSignIn.Dismiss();
        if (activeTabletTask != null) lastReturnedHomeAt = Time.unscaledTime;
        // 从 VN 术语小卡进入百科：退出百科直接回到 VN
        bool backToVn = tipsOpenedFromVN;
        ClearVnTipsOrigin();
        ResetSystemGesture();
        CancelTabletRebind();
        tabletShellState.ClosePanel();
        CloseRecentTasks();
        if (activeTabletTask?.Root != null)
        {
            NotifyTaskLifecycle(() => activeTabletTask.Lifecycle.OnBackground(activeTabletTask.Root));
            activeTabletTask.LastFocusedElement = root.panel?.focusController.focusedElement as Focusable;
            PlayAppLeaveAnimation(activeTabletTask);
        }
        activeTabletTask = null;
        RefreshDockRecents();
        appLayer = null;
        desktopInkLight = -1; // 回到桌面：按壁纸重新取字色
        ApplyStatusBarForApp(false);
        if (desktop != null) desktop.style.display = DisplayStyle.Flex;
        RefreshNavigationMode();
        if (backToVn) Hide();
    }

    /// <summary>回桌面：参照最新版澎湃 OS，圆角卡片向桌面对应图标收拢并淡出，桌面同步微距景深回弹。</summary>
    private void PlayAppLeaveAnimation(TabletTaskSession task)
    {
        var layer = task.Root;
        int ms = RailwayRenaissance.UI.Tablet.TabletTheme.MotionMs(280);
        bool fromDrag = leaveFromDrag; leaveFromDrag = false;
        if (ms <= 0) { ResetAppLayerTransform(layer); layer.style.display = DisplayStyle.None; return; }

        PlayDesktopReturnSpring(ms);

        layer.pickingMode = PickingMode.Ignore;
        layer.style.overflow = Overflow.Hidden;
        int fadeMs = Mathf.Max(120, ms - 70);
        int fadeDelay = Mathf.Min(55, ms / 4);
        layer.style.transitionProperty = new List<StylePropertyName>
        {
            new StylePropertyName("opacity"),
            new StylePropertyName("scale"),
            new StylePropertyName("translate"),
            new StylePropertyName("border-top-left-radius"),
            new StylePropertyName("border-top-right-radius"),
            new StylePropertyName("border-bottom-left-radius"),
            new StylePropertyName("border-bottom-right-radius")
        };
        layer.style.transitionDuration = new List<TimeValue>
        {
            new TimeValue(fadeMs, TimeUnit.Millisecond),
            new TimeValue(ms, TimeUnit.Millisecond),
            new TimeValue(ms, TimeUnit.Millisecond),
            new TimeValue(ms, TimeUnit.Millisecond),
            new TimeValue(ms, TimeUnit.Millisecond),
            new TimeValue(ms, TimeUnit.Millisecond),
            new TimeValue(ms, TimeUnit.Millisecond)
        };
        layer.style.transitionDelay = new List<TimeValue>
        {
            new TimeValue(fadeDelay, TimeUnit.Millisecond),
            new TimeValue(0, TimeUnit.Millisecond),
            new TimeValue(0, TimeUnit.Millisecond),
            new TimeValue(0, TimeUnit.Millisecond),
            new TimeValue(0, TimeUnit.Millisecond),
            new TimeValue(0, TimeUnit.Millisecond),
            new TimeValue(0, TimeUnit.Millisecond)
        };
        layer.style.transitionTimingFunction = new List<EasingFunction>
        {
            new EasingFunction(EasingMode.EaseInOut),
            new EasingFunction(EasingMode.EaseOutCubic),
            new EasingFunction(EasingMode.EaseOutCubic),
            new EasingFunction(EasingMode.EaseOutCubic),
            new EasingFunction(EasingMode.EaseOutCubic),
            new EasingFunction(EasingMode.EaseOutCubic),
            new EasingFunction(EasingMode.EaseOutCubic)
        };

        layer.style.opacity = 0f;
        layer.style.borderTopLeftRadius = layer.style.borderTopRightRadius = 42f;
        layer.style.borderBottomLeftRadius = layer.style.borderBottomRightRadius = 42f;

        if (TryFindAppIconCenter(task.AppId, out Vector2 iconOffset))
        {
            layer.style.scale = new Scale(new Vector3(0.28f, 0.28f, 1f));
            layer.style.translate = new Translate(iconOffset.x * 0.65f, iconOffset.y * 0.65f);
        }
        else if (fromDrag)
        {
            layer.style.scale = new Scale(new Vector3(0.52f, 0.52f, 1f));
            layer.style.translate = new Translate(0, -96f);
        }
        else
        {
            layer.style.scale = new Scale(new Vector3(0.78f, 0.78f, 1f));
            layer.style.translate = new Translate(0, -36f);
        }

        layer.schedule.Execute(() =>
        {
            if (activeTabletTask == task) return;   // 期间又切回了这个应用
            layer.style.display = DisplayStyle.None;
            layer.pickingMode = PickingMode.Position;
            ResetAppLayerTransform(layer);
        }).ExecuteLater(ms + 40);
    }

    private void PlayDesktopReturnSpring(int ms)
    {
        if (desktop == null) return;
        desktop.style.transitionDuration = new List<TimeValue> { new TimeValue(0, TimeUnit.Millisecond) };
        desktop.style.transitionDelay = new List<TimeValue> { new TimeValue(0, TimeUnit.Millisecond) };
        desktop.style.scale = new Scale(new Vector3(0.96f, 0.96f, 1f));
        desktop.schedule.Execute(() =>
        {
            if (desktop == null) return;
            desktop.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("scale") };
            desktop.style.transitionDuration = new List<TimeValue> { new TimeValue(ms, TimeUnit.Millisecond) };
            desktop.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOutCubic) };
            desktop.style.scale = new Scale(Vector3.one);
        }).StartingIn(16);
    }

    private bool TryFindAppIconCenter(string appId, out Vector2 centerOffsetFromRoot)
    {
        centerOffsetFromRoot = Vector2.zero;
        if (string.IsNullOrEmpty(appId) || root == null) return false;
        Vector2 rootCenter = root.worldBound.center;

        for (int i = 0; i < appIcons.Count; i++)
        {
            var icon = appIcons[i];
            if (icon == null || icon.panel == null || icon.resolvedStyle.display == DisplayStyle.None) continue;
            if (icon.worldBound.width <= 4f) continue;
            if ((icon.userData as string) == appId || icon.Q<Label>()?.text == appId)
            {
                centerOffsetFromRoot = icon.worldBound.center - rootCenter;
                return true;
            }
        }

        var dock = desktop?.Q("tablet-desktop-dock");
        if (dock != null)
        {
            foreach (var child in dock.Children())
            {
                if (child == null || child.panel == null || child.resolvedStyle.display == DisplayStyle.None) continue;
                if ((child.userData as string) == appId && child.worldBound.width > 4f)
                {
                    centerOffsetFromRoot = child.worldBound.center - rootCenter;
                    return true;
                }
            }
        }
        return false;
    }

    private static void ResetAppLayerTransform(VisualElement layer)
    {
        layer.style.transitionDuration = new List<TimeValue> { new TimeValue(0, TimeUnit.Millisecond) };
        layer.style.transitionDelay = new List<TimeValue> { new TimeValue(0, TimeUnit.Millisecond) };
        layer.style.scale = new Scale(Vector3.one);
        layer.style.translate = new Translate(0, 0);
        layer.style.opacity = 1f;
        layer.style.borderTopLeftRadius = layer.style.borderTopRightRadius = 0;
        layer.style.borderBottomLeftRadius = layer.style.borderBottomRightRadius = 0;
    }

    // 打开应用：从略小、半透明淡入到全尺寸（减少动效下直接显示）
    private void PlayAppOpenAnimation(VisualElement layer)
    {
        int ms = RailwayRenaissance.UI.Tablet.TabletTheme.MotionMs(220);
        layer.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity"), new StylePropertyName("scale") };
        layer.style.transitionDuration = new List<TimeValue> { new TimeValue(ms, TimeUnit.Millisecond) };
        layer.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOut) };
        layer.pickingMode = PickingMode.Position;
        if (ms <= 0)
        {
            layer.style.opacity = 1f;
            layer.style.scale = new Scale(Vector3.one);
            return;
        }
        layer.style.opacity = 0f;
        layer.style.scale = new Scale(new Vector3(0.94f, 0.94f, 1f));
        layer.schedule.Execute(() =>
        {
            layer.style.opacity = 1f;
            layer.style.scale = new Scale(Vector3.one);
        }).ExecuteLater(16);
    }

    private void ActivateTabletTask(TabletTaskSession task)
    {
        if (task == null) return;
        if (activeTabletTask != task) TabletXiaomiSignIn.Dismiss();
        ResetSystemGesture();
        if (activeTabletTask != task) CancelTabletRebind();
        if (activeTabletTask?.Root != null)
        {
            if (activeTabletTask != task)
                NotifyTaskLifecycle(() => activeTabletTask.Lifecycle.OnBackground(activeTabletTask.Root));
            activeTabletTask.LastFocusedElement = root.panel?.focusController.focusedElement as Focusable;
            activeTabletTask.Root.style.display = DisplayStyle.None;
        }
        tabletShellState.ClosePanel();
        CloseRecentTasks();
        activeTabletTask = task;
        if (task.Root == null)
        {
            task.Root = CreateTabletTaskLayer(task.AppId);
            appLayer = task.Root;
            TabletViewStateSnapshot snapshot = task.Snapshot;
            List<System.Action> pageBuilders = task.SuspendedPageBuilders;
            try
            {
                BuildTabletTaskContent(task.AppId);
                if (pageBuilders != null)
                {
                    foreach (System.Action rebuild in pageBuilders) rebuild();
                    if (task.Pages.Count != pageBuilders.Count)
                        throw new System.InvalidOperationException("Tablet page reconstruction was incomplete.");
                }
                if (snapshot != null) snapshot.Restore(task.Root);
                NotifyTaskLifecycle(() => task.Lifecycle.OnViewCreated(task.Root, snapshot != null));
                task.Snapshot = null;
                task.SuspendedPageBuilders = null;
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[GameMainUI] Tablet task restore failed: " + ex.Message);
                NotifyTaskLifecycle(() => task.Lifecycle.OnViewReclaimed(task.Root));
                task.Pages.Clear();
                task.Root.Clear();
                task.Root.RemoveFromHierarchy();
                task.Root = null;
                activeTabletTask = null;
                appLayer = null;
                if (desktop != null) desktop.style.display = DisplayStyle.Flex;
                ShowBackupToast("应用页面暂时无法恢复，请稍后重试");
                return;
            }
        }
        else
        {
            appLayer = task.Root;
            RefreshProgressDependentTask(task);
        }
        task.LastActivated = ++tabletActivationSequence;
        task.Root.style.display = DisplayStyle.Flex;
        PlayAppOpenAnimation(task.Root);
        ApplyStatusBarForApp(task.StatusBarOnLight); // 复用已有任务时不会重建窗口，状态栏字色要按该应用重设
        NotifyTaskLifecycle(() => task.Lifecycle.OnForeground(task.Root));
        desktop.style.display = DisplayStyle.Flex;
        RefreshNavigationMode();

        Focusable lastFocus = task.LastFocusedElement;
        if (lastFocus is VisualElement focusedElement && task.Root.Contains(focusedElement))
            task.Root.schedule.Execute(() => focusedElement.Focus()).ExecuteLater(0);
        else
            task.Root.schedule.Execute(() => task.Root.Focus()).ExecuteLater(0);
        CheckTabletMemoryBudget(false);
    }

    private void RefreshProgressDependentTask(TabletTaskSession task)
    {
        if (task?.Root == null || task.AppId != "归途" || task.Root.childCount == 0) return;
        var content = task.Root[0].Q<VisualElement>("app-content");
        if (content == null) return;
        var snapshot = TabletViewStateSnapshot.Capture(content);
        content.Clear();
        BuildReturnJourneyApp(content);
        snapshot.Restore(content);
    }

    private void OpenRecentTasks()
    {
        TabletXiaomiSignIn.Dismiss();
        if (tabletTasks.Count == 0 || recentTasksOverlay == null || recentsOpen) return;
        CancelTabletRebind();
        tabletShellState.ClosePanel();
        recentPreviousFocus = root.panel?.focusController.focusedElement as Focusable;
        RenderRecentTasks();
        recentsOpen = true;
        recentsCloseToken++;
        recentTasksOverlay.style.display = DisplayStyle.Flex;
        recentTasksOverlay.BringToFront();
        systemNavigationBar?.BringToFront();
        recentTasksOverlay.Focus();
        PlayRecentsOpenAnimation();
    }

    private bool recentsOpen;
    private int recentsCloseToken;

    /// <summary>最近任务：背景淡入，卡片从下方轻轻升起；减少动效时直接到位。</summary>
    private void PlayRecentsOpenAnimation()
    {
        int ms = RailwayRenaissance.UI.Tablet.TabletTheme.MotionMs(240);
        var ease = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOut) };
        recentTasksOverlay.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity") };
        recentTasksOverlay.style.transitionDuration = new List<TimeValue> { new TimeValue(ms, TimeUnit.Millisecond) };
        recentTasksOverlay.style.transitionTimingFunction = ease;
        if (ms <= 0)
        {
            recentTasksOverlay.style.opacity = 1f;
            recentTasksList.style.translate = new Translate(0, 0);
            return;
        }
        recentTasksOverlay.style.opacity = 0f;
        recentTasksList.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("translate") };
        recentTasksList.style.transitionDuration = new List<TimeValue> { new TimeValue(ms + 60, TimeUnit.Millisecond) };
        recentTasksList.style.transitionTimingFunction = ease;
        recentTasksList.style.translate = new Translate(0, 36);
        recentTasksOverlay.schedule.Execute(() =>
        {
            recentTasksOverlay.style.opacity = 1f;
            recentTasksList.style.translate = new Translate(0, 0);
        }).ExecuteLater(16);
    }

    private void CloseRecentTasks()
    {
        if (recentTasksOverlay == null || !recentsOpen) return;
        recentsOpen = false;
        int closeMs = RailwayRenaissance.UI.Tablet.TabletTheme.MotionMs(180);
        if (closeMs <= 0)
        {
            recentTasksOverlay.style.display = DisplayStyle.None;
        }
        else
        {
            int token = ++recentsCloseToken;
            recentTasksOverlay.style.transitionDuration = new List<TimeValue> { new TimeValue(closeMs, TimeUnit.Millisecond) };
            recentTasksOverlay.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseIn) };
            recentTasksOverlay.style.opacity = 0f;
            recentTasksList.style.translate = new Translate(0, 24);
            recentTasksOverlay.schedule.Execute(() =>
            {
                if (token != recentsCloseToken || recentsOpen) return;
                recentTasksOverlay.style.display = DisplayStyle.None;
            }).ExecuteLater(closeMs + 30);
        }
        if (recentPreviousFocus is VisualElement previous && previous.panel == root.panel)
            previous.Focus();
        else
            (desktop ?? root).Focus();
        recentPreviousFocus = null;
    }

    private void RenderRecentTasks()
    {
        if (recentTasksList == null) return;
        recentTasksList.Clear();
        tabletTasks.Sort((a, b) => b.LastActivated.CompareTo(a.LastActivated));
        for (int i = 0; i < tabletTasks.Count; i++)
        {
            TabletTaskSession task = tabletTasks[i];
            var card = new VisualElement { name = "tablet-recent-card-" + task.AppId };
            card.style.width = 280;
            card.style.height = 250;
            card.style.marginRight = 16;
            card.style.marginTop = 12;
            card.style.paddingLeft = 16;
            card.style.paddingRight = 16;
            card.style.paddingTop = 14;
            card.style.paddingBottom = 14;
            card.style.flexDirection = FlexDirection.Column;
            card.style.backgroundColor = new Color(0.13f, 0.15f, 0.19f, 1f);
            card.style.borderTopLeftRadius = 14;
            card.style.borderTopRightRadius = 14;
            card.style.borderBottomLeftRadius = 14;
            card.style.borderBottomRightRadius = 14;

            var cardHeader = new VisualElement();
            cardHeader.style.flexDirection = FlexDirection.Row;
            cardHeader.style.alignItems = Align.Center;
            cardHeader.style.justifyContent = Justify.SpaceBetween;
            var appTitle = new Label(task.Title);
            appTitle.style.flexGrow = 1;
            appTitle.style.fontSize = 17;
            appTitle.style.color = Color.white;
            appTitle.style.unityFontDefinition = Fd();
            cardHeader.Add(appTitle);
            string appId = task.AppId;
            var close = CreateTabletNavButton("×", "结束 " + task.Title, () => CloseTabletTask(appId));
            RailwayRenaissance.UI.Tablet.TabletUIHelper.SetButtonIcon(close, RailwayRenaissance.UI.Tablet.TabletIconKind.Close, 22, new Color(0.82f, 0.84f, 0.88f, 0.85f));
            close.name = "tablet-recent-close-" + appId;
            close.style.width = 38;
            close.style.minWidth = 38;
            close.style.marginLeft = 4;
            close.style.marginRight = 0;
            cardHeader.Add(close);
            card.Add(cardHeader);

            var preview = new VisualElement();
            preview.style.flexGrow = 1;
            preview.style.marginTop = 10;
            preview.style.marginBottom = 10;
            preview.style.alignItems = Align.Center;
            preview.style.justifyContent = Justify.Center;
            preview.style.backgroundColor = new Color(0.055f, 0.065f, 0.085f, 1f);
            var status = new Label(task.IsSuspended ? "已保存页面，可恢复" : "运行中 · 保留当前页面");
            status.style.color = new Color(0.78f, 0.81f, 0.86f, 1f);
            status.style.fontSize = 13;
            status.style.unityFontDefinition = Fd();
            preview.Add(status);
            card.Add(preview);

            var switchButton = CreateTabletNavButton("切回应用", "切回 " + task.Title, () => ActivateTabletTask(task));
            switchButton.style.alignSelf = Align.Stretch;
            switchButton.style.width = Length.Percent(100);
            switchButton.style.marginLeft = 0;
            switchButton.style.marginRight = 0;
            card.Add(switchButton);
            recentTasksList.Add(card);
        }
    }

    private void CloseTabletTask(string appId)
    {
        TabletTaskSession task = FindTabletTask(appId);
        if (task == null) return;
        if (task == activeTabletTask) ReturnToTabletHome();
        NotifyTaskLifecycle(() => task.Lifecycle.OnClosed(task.Root));
        if (task.Root != null)
        {
            task.Root.Clear();
            if (task.Root.parent != null) task.Root.parent.Remove(task.Root);
            task.Root = null;
        }
        task.Pages.Clear();
        task.SuspendedPageBuilders = null;
        task.Snapshot = null;
        task.AppState = null;
        task.LastFocusedElement = null;
        tabletTasks.Remove(task);
        RefreshDockRecents();
        RenderRecentTasks();
        if (tabletTasks.Count == 0) CloseRecentTasks();
    }

    private void CloseAllTabletTasks()
    {
        ReturnToTabletHome();
        for (int i = tabletTasks.Count - 1; i >= 0; i--)
        {
            var task = tabletTasks[i];
            NotifyTaskLifecycle(() => task.Lifecycle.OnClosed(task.Root));
            if (task.Root != null)
            {
                task.Root.Clear();
                if (task.Root.parent != null) task.Root.parent.Remove(task.Root);
                task.Root = null;
            }
            task.Pages.Clear();
            task.SuspendedPageBuilders = null;
            task.Snapshot = null;
            task.AppState = null;
            task.LastFocusedElement = null;
        }
        tabletTasks.Clear();
        RefreshDockRecents();
        recentTasksList?.Clear();
        if (appLayer == null && root != null)
        {
            appLayer = new VisualElement { name = "tablet-app-layer" };
            appLayer.style.position = Position.Absolute;
            appLayer.style.top = 0;
            appLayer.style.left = 0;
            appLayer.style.right = 0;
            appLayer.style.bottom = 0;
            appLayer.style.display = DisplayStyle.None;
            root.Insert(Mathf.Max(0, root.IndexOf(tabletShellView.RootElement)), appLayer);
        }
        CloseRecentTasks();
    }

    public void HandleSystemBackExternal() => RequestSystemBack();

    private void RequestSystemBack()
    {
        if (RailwayRenaissance.UI.Tablet.SystemShell.TabletConfirmDialog.HandleBack()) return;
        if (TabletXiaomiSignIn.HandleBack()) return;
        // 注册向导盖在平板上时，返回键只作用于向导（退一页或取消），不落到下面的应用
        var setupWizard = RailwayRenaissance.UI.Tablet.Account.TabletSetupWizard.Active;
        if (setupWizard != null && setupWizard.HandleBack()) return;
        if (!unlocked)
        {
            if (overlayActive) HideOverlay();
            return;
        }
        if (tabletShellState.ClosePanel()) return;
        if (CancelTabletRebind()) return;
        if (recentTasksOverlay != null && recentsOpen)
        {
            CloseRecentTasks();
            return;
        }
        if (activeTabletTask == null)
        {
            // 3D 世界里呼出的平板：在桌面上再按返回就收起平板，回到世界
            if (overlayActive) { HideOverlay(); return; }
            // 在桌面上按 Esc：先问一声是否退出游戏（刚从 App 退回桌面 0.35s 内不误触）
            if (unlocked && Time.unscaledTime - lastReturnedHomeAt > 0.35f) ConfirmQuitFromDesktop();
            return;
        }

        VisualElement target = root.panel?.focusController.focusedElement as VisualElement;
        if (target == null || activeTabletTask.Root == null || !activeTabletTask.Root.Contains(target))
            target = activeTabletTask.Root;

        bool handled = false;
        if (target != null)
        {
            dispatchingSystemBack = true;
            try
            {
                using (KeyDownEvent keyEvent = KeyDownEvent.GetPooled(Event.KeyboardEvent("escape")))
                {
                    target.SendEvent(keyEvent);
                    handled = keyEvent.isPropagationStopped;
                }
            }
            finally
            {
                dispatchingSystemBack = false;
            }
        }
        if (handled) return;
        if (activeTabletTask?.Root?.Q(className: "tablet-local-back")?.userData is System.Action localBack)
        {
            localBack();
            return;
        }
        if (!ReturnToPreviousTabletPage()) ReturnToTabletHome();
    }

    private void ConfirmQuitFromDesktop()
    {
        RailwayRenaissance.UI.Tablet.SystemShell.TabletConfirmDialog.Show(root, "退出游戏", "确定要退出游戏吗？", "退出", () =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        });
    }

    private bool CancelTabletRebind()
    {
        var callback = TabletSettingsAppUI.TabletRebindAction;
        if (callback == null) return false;
        TabletSettingsAppUI.TabletRebindAction = null;
        rebindConsumedFrame = Time.frameCount;
        callback(KeyCode.Escape);
        return true;
    }

    // Windows 鼠标：只接受左键、且从屏幕顶部 48px 起拖的下拉手势（左半屏通知、右半屏控制中心）；
    // 侧滑返回、底部上滑等触屏手势不对鼠标开放，避免与桌面拖拽、滚动条和按钮冲突。
    private const float MouseGestureTopZone = 48f;

    private bool IsMouseGestureEvent(IPointerEvent evt) => evt.pointerType == "mouse";

    // 边缘手势按平板自己的坐标算：窗口叠层把整块平板缩小平移到屏幕中间，屏幕坐标的“顶边 48 像素”已经不是平板的顶边。
    // 全屏或画在 3D 玻璃上时 root 没有变换，这两个就是原来的面板坐标和尺寸。
    private Vector2 GesturePoint(Vector3 panelPosition) => root.WorldToLocal(panelPosition);
    private Vector2 GestureSize => root.layout.size;

    private void OnSystemPointerDown(PointerDownEvent evt)
    {
        bool wizardActive = RailwayRenaissance.UI.Tablet.Account.TabletSetupWizard.Active != null;
        if (!unlocked && !wizardActive) return;
        if (IsMouseGestureEvent(evt))
        {
            if (!unlocked || (overlayActive && evt.position.y > MouseGestureTopZone)) return;
            if (evt.button <= 0 && root?.panel != null)
            {
                if (GesturePoint(evt.position).y <= MouseGestureTopZone ||
                    GesturePoint(evt.position).y >= GestureSize.y - TabletEdgeGesture.BottomEdgeZone)
                {
                    float mw = GestureSize.x;
                    float mh = GestureSize.y;
                    tabletEdgeGesture.Begin(evt.pointerId, GesturePoint(evt.position), mw, mh, TabletEdgeGesture.BottomEdgeZone,
                        IsDirectManipulationTarget(evt.target), 1);
                }
            }
            return;
        }
        if (evt.pointerType != "touch" || root?.panel == null) return;
        activeTouchPointers.Add(evt.pointerId);
        if (activeTouchPointers.Count > 1)
        {
            tabletEdgeGesture.Reset();
            HideEdgeBackVisual();
            return;
        }
        Vector2 point = GesturePoint(evt.position);
        float width = GestureSize.x;
        float height = GestureSize.y;
        tabletEdgeGesture.Begin(evt.pointerId, point, width, height, TabletEdgeGesture.BottomEdgeZone,
            IsDirectManipulationTarget(evt.target), activeTouchPointers.Count);
    }

    private void OnSystemPointerMove(PointerMoveEvent evt)
    {
        if (IsMouseGestureEvent(evt))
        {
            if (unlocked && activeTabletTask != null && root?.panel != null && !tabletEdgeGesture.HasActiveGesture &&
                GesturePoint(evt.position).y >= GestureSize.y - 4f &&
                systemNavigationBar != null && systemNavigationBar.pickingMode == PickingMode.Ignore)
                ShowTabletNavigationBar();
            if (tabletEdgeGesture.HasActiveGesture && tabletEdgeGesture.ActivePointerId == evt.pointerId)
            {
                tabletEdgeGesture.Move(evt.pointerId, GesturePoint(evt.position), Time.unscaledTime);
                UpdateHomeSwipeVisual();
            }
            return;
        }
        if (evt.pointerType != "touch") return;
        if (activeTouchPointers.Count > 1)
        {
            tabletEdgeGesture.Reset();
            HideEdgeBackVisual();
            return;
        }
        tabletEdgeGesture.Move(evt.pointerId, GesturePoint(evt.position), Time.unscaledTime);
        UpdateHomeSwipeVisual();
        UpdateEdgeBackVisual();
    }

    // 底边手势线跟手：应用随上滑距离缩小、上移、圆角渐显；松手回桌面则接着走离开动画，否则弹回
    private bool homeSwipeActive;
    private bool leaveFromDrag;

    private void UpdateHomeSwipeVisual()
    {
        if (!tabletEdgeGesture.IsBottomDrag || activeTabletTask?.Root == null) return;
        var layer = activeTabletTask.Root;
        float t = Mathf.Clamp01(-tabletEdgeGesture.Delta.y / 240f);
        if (!homeSwipeActive)
        {
            if (t <= 0.02f) return;
            homeSwipeActive = true;
            layer.style.transitionDuration = new List<TimeValue> { new TimeValue(0, TimeUnit.Millisecond) };
            layer.style.overflow = Overflow.Hidden;
        }
        float k = 1f - 0.22f * t;
        layer.style.scale = new Scale(new Vector3(k, k, 1f));
        layer.style.translate = new Translate(0, -t * 36f);
        float r = 30f * t;
        layer.style.borderTopLeftRadius = layer.style.borderTopRightRadius = r;
        layer.style.borderBottomLeftRadius = layer.style.borderBottomRightRadius = r;
    }

    private void EndHomeSwipeVisual(bool leaving)
    {
        if (!homeSwipeActive) return;
        homeSwipeActive = false;
        var layer = activeTabletTask?.Root;
        if (layer == null) return;
        if (leaving) { leaveFromDrag = true; return; }
        int ms = RailwayRenaissance.UI.Tablet.TabletTheme.MotionMs(200);
        layer.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("scale"), new StylePropertyName("translate") };
        layer.style.transitionDuration = new List<TimeValue> { new TimeValue(ms, TimeUnit.Millisecond) };
        layer.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOut) };
        layer.style.scale = new Scale(Vector3.one);
        layer.style.translate = new Translate(0, 0);
        layer.schedule.Execute(() =>
        {
            layer.style.borderTopLeftRadius = layer.style.borderTopRightRadius = 0;
            layer.style.borderBottomLeftRadius = layer.style.borderBottomRightRadius = 0;
        }).ExecuteLater(ms + 20);
    }

    private VisualElement edgeBackIndicator;
    private Label edgeBackLabel;
    private bool edgeBackHapticFired;

    private void UpdateEdgeBackVisual()
    {
        if (root == null) return;
        if (!tabletEdgeGesture.IsBackDrag)
        {
            HideEdgeBackVisual();
            return;
        }

        if (edgeBackIndicator == null)
        {
            edgeBackIndicator = new VisualElement { name = "tablet-edge-back-pill" };
            edgeBackIndicator.pickingMode = PickingMode.Ignore;
            edgeBackIndicator.style.position = Position.Absolute;
            edgeBackIndicator.style.width = 36;
            edgeBackIndicator.style.height = 56;
            edgeBackIndicator.style.justifyContent = Justify.Center;
            edgeBackIndicator.style.alignItems = Align.Center;
            edgeBackIndicator.style.borderTopLeftRadius = edgeBackIndicator.style.borderTopRightRadius = 18;
            edgeBackIndicator.style.borderBottomLeftRadius = edgeBackIndicator.style.borderBottomRightRadius = 18;
            edgeBackLabel = new Label("‹");
            edgeBackLabel.pickingMode = PickingMode.Ignore;
            edgeBackLabel.style.fontSize = 24;
            edgeBackLabel.style.color = Color.white;
            edgeBackLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            edgeBackIndicator.Add(edgeBackLabel);
            root.Add(edgeBackIndicator);
        }

        edgeBackIndicator.BringToFront();
        edgeBackIndicator.style.display = DisplayStyle.Flex;
        float p = tabletEdgeGesture.BackProgress;
        bool fromLeft = tabletEdgeGesture.BackFromLeft;
        edgeBackLabel.text = fromLeft ? "‹" : "›";
        float inset = -14f + p * 22f;
        if (fromLeft)
        {
            edgeBackIndicator.style.left = inset;
            edgeBackIndicator.style.right = StyleKeyword.Auto;
        }
        else
        {
            edgeBackIndicator.style.right = inset;
            edgeBackIndicator.style.left = StyleKeyword.Auto;
        }
        float maxH = root.worldBound.height > 1f ? root.worldBound.height : 800f;
        edgeBackIndicator.style.top = Mathf.Clamp(tabletEdgeGesture.BackAnchorY - 28f, 48f, maxH - 104f);
        edgeBackIndicator.style.backgroundColor = p >= 1f
            ? new Color(0.16f, 0.56f, 0.96f, 0.92f)
            : new Color(0.08f, 0.10f, 0.16f, 0.78f);
        if (p >= 1f && !edgeBackHapticFired)
        {
            edgeBackHapticFired = true;
            AndroidNative.HapticTick();
        }
        else if (p < 0.85f)
        {
            edgeBackHapticFired = false;
        }
    }

    private void HideEdgeBackVisual()
    {
        edgeBackHapticFired = false;
        if (edgeBackIndicator != null)
            edgeBackIndicator.style.display = DisplayStyle.None;
    }

    private void OnSystemPointerUp(PointerUpEvent evt)
    {
        if (IsMouseGestureEvent(evt) && !(tabletEdgeGesture.HasActiveGesture && tabletEdgeGesture.ActivePointerId == evt.pointerId))
            return;
        if (evt.pointerType != "touch" && !IsMouseGestureEvent(evt)) return;
        activeTouchPointers.Remove(evt.pointerId);
        TabletGestureAction action = tabletEdgeGesture.End(evt.pointerId, GesturePoint(evt.position));
        HideEdgeBackVisual();
        EndHomeSwipeVisual(action == TabletGestureAction.Home);
        switch (action)
        {
            case TabletGestureAction.Notifications: OpenSystemPanel(TabletSystemPanel.Notifications); break;
            case TabletGestureAction.Controls: OpenSystemPanel(TabletSystemPanel.Controls); break;
            case TabletGestureAction.Back: RequestSystemBack(); break;
            case TabletGestureAction.Home: ReturnToTabletHome(); break;
            case TabletGestureAction.RevealNav: if (activeTabletTask != null) ShowTabletNavigationBar(); break;
        }
        if (action == TabletGestureAction.None) return;
        suppressNextGestureClick = true;
        root.schedule.Execute(() => suppressNextGestureClick = false).ExecuteLater(80);
    }

    private static readonly System.Reflection.FieldInfo s_musicBarHandleField = typeof(TabletMusicAppUI).GetField(
        "s_playerBarHandle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

    private static bool IsMusicPlayerElement(VisualElement element)
    {
        if (element == null) return false;
        if (s_musicBarHandleField != null)
        {
            if (s_musicBarHandleField.GetValue(null) is MusicPlayerBarView.PlayerBarHandle handle)
            {
                if (handle.root != null && (element == handle.root || handle.root.Contains(element)))
                    return true;
                if (handle.progressTrack != null && (element == handle.progressTrack || handle.progressTrack.Contains(element)))
                    return true;
                if (handle.volSlider != null && (element == handle.volSlider || handle.volSlider.Contains(element)))
                    return true;
            }
        }
        return false;
    }

    private bool IsDirectManipulationTarget(IEventHandler target)
    {
        if (TouchScreenKeyboard.visible) return true;
        VisualElement element = target as VisualElement;
        while (element != null)
        {
            // 只拦真正需要边缘的控件（输入框、滑块、进度条）；按钮和滚动区不拦，否则手指下面刚好是列表时手势就“不触发”
            if (element is TextField || element is Slider || element is SliderInt) return true;
            if (element.GetType().Name.IndexOf("TextInput", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrEmpty(element.name) && (
                element.name.IndexOf("progress", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                element.name.IndexOf("slider", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                element.name.IndexOf("track", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                element.name.IndexOf("scrub", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                element.name.IndexOf("seek", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                element.name.IndexOf("dragger", System.StringComparison.OrdinalIgnoreCase) >= 0))
                return true;
            if (element.ClassListContains("unity-base-slider__dragger") ||
                element.ClassListContains("unity-base-slider__tracker") ||
                element.ClassListContains("music-progress") ||
                element.ClassListContains("track-bar"))
                return true;
            if (IsMusicPlayerElement(element)) return true;
            element = element.parent;
        }
        return false;
    }

    private void ResetSystemGesture()
    {
        activeTouchPointers.Clear();
        tabletEdgeGesture.Reset();
        HideEdgeBackVisual();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) ResetSystemGesture();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus) ResetSystemGesture();
    }

    // 全面屏手势：导航栏平时收在屏幕下方，从底边上滑（或鼠标顶到底边）才滑出，几秒后自动收回
    private void ShowTabletNavigationBar()
    {
        if (systemNavigationBar == null || systemNavigationBar.style.display == DisplayStyle.None) return;
        navFadeSchedule?.Pause();
        systemNavigationBar.style.translate = new Translate(0, 0);
        systemNavigationBar.pickingMode = PickingMode.Position;
        systemNavigationBar.BringToFront();
        if (IsThreeButtonNav) return;
        if (navHint != null) navHint.style.opacity = 0f;
        navFadeSchedule = systemNavigationBar.schedule.Execute(() =>
        {
            if (!recentsOpen) HideTabletNavigationBar();
        }).StartingIn(3000);
    }

    private void HideTabletNavigationBar()
    {
        if (systemNavigationBar == null) return;
        if (IsThreeButtonNav)
        {
            systemNavigationBar.style.translate = new Translate(0, 0);
            systemNavigationBar.pickingMode = PickingMode.Position;
            return;
        }
        navFadeSchedule?.Pause();
        systemNavigationBar.style.translate = new Translate(0, Length.Percent(100));
        systemNavigationBar.pickingMode = PickingMode.Ignore;
        if (navHint != null) navHint.style.opacity = 1f;
    }

    private void OnTabletMemoryUsageChanged(in ApplicationMemoryUsageChange change)
    {
        if (change.memoryUsage == ApplicationMemoryUsage.Critical)
            ReclaimInactiveTabletTasks(true);
        else if (change.memoryUsage == ApplicationMemoryUsage.High)
            ReclaimInactiveTabletTasks(false);
    }

    private long GetTabletMemorySoftBudget() => TabletMemorySoftBudgetBytes;

    /// <summary>平板系统开始回收后台任务的内存线：物理内存的 62%，至少 768 MB。设置页“运行内存”读同一个数字。</summary>
    public static long TabletMemorySoftBudgetBytes
    {
        get
        {
            long physicalMemory = SystemInfo.systemMemorySize * 1024L * 1024L;
            if (physicalMemory <= 0) return MinimumMemorySoftBudgetBytes;
            return System.Math.Max(MinimumMemorySoftBudgetBytes, (long)(physicalMemory * 0.62));
        }
    }

    private void CheckTabletMemoryBudget(bool force)
    {
        long allocated = Profiler.GetTotalAllocatedMemoryLong();
        if (force || allocated > GetTabletMemorySoftBudget()) ReclaimInactiveTabletTasks(false);
    }

    private void ReclaimInactiveTabletTasks(bool releaseAll)
    {
        tabletTasks.Sort((a, b) => a.LastActivated.CompareTo(b.LastActivated));
        bool released = false;
        for (int i = 0; i < tabletTasks.Count; i++)
        {
            TabletTaskSession task = tabletTasks[i];
            if (task == activeTabletTask || task.Root == null) continue;
            var pageBuilders = new List<System.Action>();
            bool canRebuildPages = true;
            foreach (TabletPageEntry page in task.Pages)
            {
                if (page.Rebuild == null) { canRebuildPages = false; break; }
                pageBuilders.Add(page.Rebuild);
            }
            if (!canRebuildPages) continue;
            task.Snapshot = TabletViewStateSnapshot.Capture(task.Root);
            if (!NotifyTaskLifecycle(() => task.Lifecycle.OnViewReclaimed(task.Root))) continue;
            task.SuspendedPageBuilders = pageBuilders.Count == 0 ? null : pageBuilders;
            task.Pages.Clear();
            task.Root.Clear();
            if (task.Root.parent != null) task.Root.parent.Remove(task.Root);
            task.Root = null;
            task.LastFocusedElement = null;
            released = true;
            if (!releaseAll) break;
        }
        if (released && isActiveAndEnabled) StartCoroutine(UnloadTabletTaskAssets());
    }

    private System.Collections.IEnumerator UnloadTabletTaskAssets()
    {
        yield return Resources.UnloadUnusedAssets();
    }

    private void ApplyPresentation()
    {
        if (root == null || PresentationPreferences == null) return;
        var p = PresentationPreferences;
        var wallpaper = root.Q("tablet-desktop-wallpaper");
        if (wallpaper != null && desktopWallpaperImage != null)
        {
            if (appliedDesktopWallpaperId != p.DesktopWallpaperId)
            {
                var path = TabletGalleryModel.WallpaperResource(p.DesktopWallpaperId);
                desktopWallpaperImage.image = path == null ? null : Resources.Load<Texture2D>(path);
                appliedDesktopWallpaperId = p.DesktopWallpaperId;
            }
            wallpaper.style.backgroundColor = Color.Lerp(Paper, Color.black, p.WallpaperDim);
            desktopWallpaperDim.style.backgroundColor = new Color(0, 0, 0,
                desktopWallpaperImage.image == null ? 0f : p.WallpaperDim);
        }
        var lockDim = root.Q("tablet-lock-wallpaper-dim");
        if (lockDim != null) lockDim.style.backgroundColor = new Color(0,0,0,p.WallpaperDim);
        RailwayRenaissance.UI.Tablet.TabletTheme.Apply(p.Accent, p.HighContrast, p.ReduceMotion);
        tabletShellView?.ApplyPresentation(RailwayRenaissance.UI.Tablet.TabletTheme.Accent, p.HighContrast);
        if (p.ReduceMotion && desktop != null) desktop.style.opacity = 1;
        ApplyNavigationExtras();
    }

    private bool navLongPressFired;

    private bool ConsumeNavLongPress()
    {
        if (!navLongPressFired) return false;
        navLongPressFired = false;
        return true;
    }

    /// <summary>三键导航按钮的长按：到时间执行用户在“系统导航”里绑定的动作，并吞掉这次的点击。</summary>
    private void AttachNavLongPress(VisualElement button, RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationOptions.Slot slot)
    {
        IVisualElementScheduledItem pending = null;
        button.RegisterCallback<PointerDownEvent>(_ =>
        {
            navLongPressFired = false;
            if (RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationOptions.GetAction(slot) == 0) return;
            pending?.Pause();
            pending = button.schedule.Execute(() =>
            {
                navLongPressFired = true;
                RunNavigationAction(RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationOptions.GetAction(slot));
            });
            pending.ExecuteLater(550);
        });
        button.RegisterCallback<PointerUpEvent>(_ => pending?.Pause());
        button.RegisterCallback<PointerLeaveEvent>(_ => pending?.Pause());
        button.RegisterCallback<PointerCancelEvent>(_ => pending?.Pause());
    }

    private void RunNavigationAction(int index)
    {
        switch (index)
        {
            case 1: LaunchApp("岁月 · AI对话"); break;
            case 2:
                try
                {
                    string dir = System.IO.Path.Combine(Application.persistentDataPath, "Screenshots");
                    System.IO.Directory.CreateDirectory(dir);
                    string file = System.IO.Path.Combine(dir, "screenshot_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                    ScreenCapture.CaptureScreenshot(file);
                    RailwayRenaissance.UI.Tablet.SystemShell.TabletNotify.Toast("截屏已保存");
                }
                catch { RailwayRenaissance.UI.Tablet.SystemShell.TabletNotify.Toast("截屏失败"); }
                break;
            case 3: RailwayRenaissance.UI.Tablet.SystemShell.TabletNotify.Toast("此设备没有手电筒"); break;
        }
    }

    private DisplayStyle NavHintDisplay(bool want)
        => want && !RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationOptions.HideIndicator ? DisplayStyle.Flex : DisplayStyle.None;

    private bool IsThreeButtonNav => !overlayActive && PresentationPreferences?.NavigationMode ==
        RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationMode.ThreeButton;

    private void RefreshNavigationMode()
    {
        if (systemNavigationBar == null) return;
        navFadeSchedule?.Pause();
        bool showButtons = unlocked && IsThreeButtonNav;
        systemNavigationBar.style.display = showButtons ? DisplayStyle.Flex : DisplayStyle.None;
        systemNavigationBar.style.translate = new Translate(0, showButtons ? new Length(0) : Length.Percent(100));
        systemNavigationBar.pickingMode = showButtons ? PickingMode.Position : PickingMode.Ignore;
        if (showButtons) systemNavigationBar.BringToFront();
        if (navHint != null)
        {
            navHint.style.opacity = 1;
            navHint.style.display = NavHintDisplay(unlocked && !overlayActive && !showButtons && activeTabletTask != null);
        }
        var dock = desktop?.Q("tablet-desktop-dock");
        if (dock != null) dock.style.marginBottom = 14 + (overlayActive && !Windowed ? SystemNavBarHeight : 0);
        ApplyNavigationInsets();
    }

    private float TabletContentBottomInset => IsThreeButtonNav || (overlayActive && !Windowed) ? SystemNavBarHeight : 0;

    private void ApplyNavigationInsets()
    {
        float bottom = TabletContentBottomInset;
        foreach (TabletTaskSession task in tabletTasks)
        {
            var appBack = task.Root?.Q(className: "tablet-shell-app-back");
            if (appBack != null) appBack.style.display = overlayActive ? DisplayStyle.None : DisplayStyle.Flex;
        }
        foreach (TabletTaskSession task in tabletTasks)
        {
            var taskWin = task.Root?.Q("app-fullscreen-window") ?? task.Root?.Q("app-fullscreen-music");
            if (taskWin != null) taskWin.style.paddingBottom = bottom;
        }
        var win = appLayer?.Q("app-fullscreen-window") ?? appLayer?.Q("app-fullscreen-music");
        if (win != null) win.style.paddingBottom = bottom;
    }

    /// <summary>导航的附加选项落地：指示条显隐、三键镜像、三键常驻时应用内容让出导航条。</summary>
    private void ApplyNavigationExtras()
    {
        if (systemNavigationBar != null)
        {
            var back = systemNavigationBar.Q("tablet-nav-back");
            var home = systemNavigationBar.Q("tablet-nav-home");
            var recents = systemNavigationBar.Q("tablet-nav-recents");
            if (back != null && home != null && recents != null)
            {
                systemNavigationBar.Clear();
                if (RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationOptions.MirrorButtons) { systemNavigationBar.Add(recents); systemNavigationBar.Add(home); systemNavigationBar.Add(back); }
                else { systemNavigationBar.Add(back); systemNavigationBar.Add(home); systemNavigationBar.Add(recents); }
            }
        }
        RefreshNavigationMode();
    }

    private void OnShellStateChanged()
    {
        if (tabletShellState.Panel != TabletSystemPanel.None)
        {
            CloseRecentTasks();
            tabletShellView?.RootElement?.BringToFront();
        }
        else if (tabletShellView?.RootElement != null && systemNavigationBar?.parent == root)
        {
            int navIndex = root.IndexOf(systemNavigationBar);
            if (navIndex >= 0) root.Insert(navIndex, tabletShellView.RootElement);
        }

        if (tabletShellState.Panel == TabletSystemPanel.None)
        {
            if (blurCaptureCoroutine != null)
            {
                StopCoroutine(blurCaptureCoroutine);
                blurCaptureCoroutine = null;
            }
        }
    }

    private void TriggerShellBlurCapture()
    {
        if (PresentationPreferences != null && PresentationPreferences.HighContrast)
        {
            tabletShellView?.ApplyBlurredBackground(null);
            return;
        }

        if (blurCaptureCoroutine != null)
        {
            StopCoroutine(blurCaptureCoroutine);
            blurCaptureCoroutine = null;
        }

        if (isActiveAndEnabled)
        {
            tabletShellView?.PrepareForCapture();
            RenderTexture target = uiDoc != null && uiDoc.panelSettings != null ? uiDoc.panelSettings.targetTexture : null;
            if (target != null && target.IsCreated())
            {
                RenderTexture blurred = CaptureAndBlurFromTexture(target);
                tabletShellView?.ApplyBlurredBackground(blurred);
            }
            else
            {
                blurCaptureCoroutine = StartCoroutine(CaptureAndBlurScreenCoroutine());
            }
        }
        else
        {
            tabletShellView?.ApplyBlurredBackground(null);
        }
    }

    private System.Collections.IEnumerator CaptureAndBlurScreenCoroutine()
    {
        yield return new WaitForEndOfFrame();
        try
        {
            if (tabletShellState.Panel != TabletSystemPanel.None)
            {
                RenderTexture target = uiDoc != null && uiDoc.panelSettings != null ? uiDoc.panelSettings.targetTexture : null;
                RenderTexture blurred = target != null && target.IsCreated() ? CaptureAndBlurFromTexture(target) : CaptureAndBlurScreen();
                tabletShellView?.ApplyBlurredBackground(blurred);
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[GameMainUI] Error during CaptureAndBlurScreenCoroutine: " + ex.Message);
            tabletShellView?.ApplyBlurredBackground(null);
        }
        finally
        {
            blurCaptureCoroutine = null;
        }
    }

    private void EnsureBlurService()
    {
        if (blurService == null)
        {
            blurService = new TabletGaussianBlur
            {
                // 对照 HyperOS：背景是很重的磨砂，细节完全化开；四分之一分辨率 + 大 sigma，既重又省
                Downsample = 8,
                Sigma = 8f
            };
        }
    }

    private bool EnsureCaptureRT(int width, int height)
    {
        if (width <= 0 || height <= 0) return false;

        if (blurCaptureRT != null && blurCaptureRT.width == width && blurCaptureRT.height == height)
        {
            return true;
        }

        ReleaseCaptureRT();

        try
        {
            blurCaptureRT = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "TabletShell_CaptureRT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            blurCaptureRT.Create();
            return blurCaptureRT.IsCreated();
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[GameMainUI] Failed to allocate blur capture RenderTexture: " + ex.Message);
            return false;
        }
    }

    private RenderTexture CaptureAndBlurFromTexture(RenderTexture sourceTexture)
    {
        if (sourceTexture == null || !sourceTexture.IsCreated()) return null;
        EnsureBlurService();
        if (blurService == null || !blurService.IsSupported) return null;

        if (!EnsureCaptureRT(sourceTexture.width, sourceTexture.height)) return null;

        RenderTexture prevActive = RenderTexture.active;
        try
        {
            Graphics.Blit(sourceTexture, blurCaptureRT);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[GameMainUI] Blit from targetTexture failed: " + ex.Message);
            return null;
        }
        finally
        {
            RenderTexture.active = prevActive;
        }

        var res = blurService.Process(blurCaptureRT);
        return res;
    }

    private RenderTexture CaptureAndBlurScreen()
    {
        EnsureBlurService();
        if (blurService == null || !blurService.IsSupported) return null;

        int w = Mathf.Max(16, Screen.width);
        int h = Mathf.Max(16, Screen.height);
        if (!EnsureCaptureRT(w, h)) return null;

        try
        {
            ScreenCapture.CaptureScreenshotIntoRenderTexture(blurCaptureRT);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[GameMainUI] ScreenCapture into RT failed: " + ex.Message);
            return null;
        }

        if (SystemInfo.graphicsUVStartsAtTop)
        {
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture flipped = RenderTexture.GetTemporary(Mathf.Max(16, w / 2), Mathf.Max(16, h / 2), 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(blurCaptureRT, flipped, new Vector2(1f, -1f), new Vector2(0f, 1f));
                return blurService.Process(flipped);
            }
            finally
            {
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(flipped);
            }
        }

        return blurService.Process(blurCaptureRT);
    }

    private void ReleaseCaptureRT()
    {
        if (blurCaptureRT != null)
        {
            blurCaptureRT.Release();
            DestroyImmediate(blurCaptureRT);
            blurCaptureRT = null;
        }
    }

    private VisualElement BuildFullScreenAppContainer(string appTitle, string subtitle = null, System.Action onBack = null, bool clearLayer = true)
    {
        if (clearLayer) appLayer.Clear();
        // 全屏视窗（Folia / 现代工业暗黑沉浸视听容器：深墨黑、去白色“狗皮膏药”）
        var win = new VisualElement { name = "app-fullscreen-window" };
        win.style.position = Position.Absolute;
        win.style.top = 0; win.style.left = 0; win.style.right = 0; win.style.bottom = 0;
        win.style.paddingTop = RailwayRenaissance.UI.Tablet.TabletTheme.StatusBarHeight + RailwayRenaissance.UI.Tablet.TabletTheme.SafeInsetTop; // 状态栏叠在窗口之上，窗口自己留出顶部
        win.style.paddingBottom = TabletContentBottomInset;   // 三键导航条常驻，内容让出一条；手势模式内容铺到底
        // 默认浅色窗口，与 HyperOS 应用一致；少数深色界面的应用保留深色窗口
        bool rdaIn3D = appTitle == "RDA" && (RailwayRenaissance.Cab.AtoLineLauncher.Running || overlayActive);
        bool darkApp = appTitle == "五线态势" || appTitle == "巡线" || (appTitle == "RDA" && !rdaIn3D) || appTitle == "岁月 · AI对话" || appTitle == "驾驶台";
        var winBg = darkApp ? new Color(0.08f, 0.09f, 0.11f, 1f) : new Color(0.97f, 0.97f, 0.98f, 1f);
        var barBg = darkApp ? new Color(0.07f, 0.08f, 0.10f, 0.96f) : new Color(0.97f, 0.97f, 0.98f, 1f);
        var barLine = darkApp ? new Color(0.24f, 0.22f, 0.18f, 0.5f) : new Color(0f, 0f, 0f, 0.07f);
        var chipBg = darkApp ? new Color(0.14f, 0.15f, 0.18f, 1f) : new Color(0f, 0f, 0f, 0.06f);
        var chipHoverBg = darkApp ? new Color(0.20f, 0.22f, 0.26f, 1f) : new Color(0f, 0f, 0f, 0.11f);
        var chipText = darkApp ? new Color(0.92f, 0.90f, 0.85f, 1f) : new Color(0.12f, 0.12f, 0.14f, 1f);
        var chipBorder = darkApp ? new Color(0.30f, 0.28f, 0.24f, 0.6f) : new Color(0f, 0f, 0f, 0f);
        var titleColor = darkApp ? new Color(0.96f, 0.94f, 0.88f, 1f) : new Color(0.10f, 0.10f, 0.12f, 1f);
        var subColor = darkApp ? new Color(0.83f, 0.66f, 0.26f, 0.85f) : new Color(0.45f, 0.45f, 0.50f, 1f);
        win.style.backgroundColor = winBg;
        win.style.flexDirection = FlexDirection.Column;
        appLayer.Add(win);

        // 3D 平板退出走游戏操作层，应用可为子页面保留自己的返回入口。
        var appBar = RailwayRenaissance.UI.Tablet.TabletAppBar.Build(new RailwayRenaissance.UI.Tablet.TabletAppBarSpec
        {
            Title = appTitle,
            Subtitle = subtitle,
            Dark = darkApp,
            OnBack = () => { if (onBack != null) onBack(); else ReturnToTabletHome(); }
        });
        bool ownHeader = appTitle == "设置" || appTitle == "媒姬百科" || appTitle == "巡线" ||
            (appTitle == "RDA" && !rdaIn3D) || appTitle == "相册" || appTitle == "阿里郎商店" || appTitle == "白头疫苗";
        if (!ownHeader)
        {
            if (onBack == null || appTitle == "笔记")
            {
                var shellBack = appBar.Q<Button>("tablet-app-back");
                shellBack.AddToClassList("tablet-shell-app-back");
                shellBack.style.display = overlayActive ? DisplayStyle.None : DisplayStyle.Flex;
            }
            win.Add(appBar);
        }
        if (appTitle == "媒姬百科") win.style.backgroundColor = new Color(0.949f, 0.957f, 0.953f, 1f);   // 与百科浅底同色，状态栏与标题区连成一片

        // 主体内容区（供具体 App 渲染）
        var content = new VisualElement { name = "app-content" };
        content.style.flexGrow = 1;
        content.style.flexShrink = 1;
        content.style.paddingLeft = 20; content.style.paddingRight = 20;
        content.style.paddingTop = 16; content.style.paddingBottom = 0;   // 内容一直铺到屏幕底，底部手势条叠在上面
        win.Add(content);
        // 给手势条留位改在各滚动区末尾：应用渲染完（下一帧）后，所有 ScrollView 的内容底部补 36 的内边距
        content.schedule.Execute(() => PadScrollEnds(content)).ExecuteLater(0);

        if (appTitle == "媒姬百科") content.style.paddingTop = 0;
        if (appTitle == "阿里郎商店")
        {
            win.style.backgroundColor = TabletArirangStoreUI.Paper;
            content.style.paddingTop = content.style.paddingLeft = content.style.paddingRight = 0;
        }
        if (appTitle == "白头疫苗")
            content.style.paddingTop = content.style.paddingLeft = content.style.paddingRight = 0;
        if (appTitle == "巡线" || (appTitle == "RDA" && !rdaIn3D))
        {
            // 探索场景全屏铺满：无顶栏、无黑边，状态栏直接叠在地图上
            win.style.paddingTop = 0;
            content.style.paddingTop = 0; content.style.paddingLeft = 0; content.style.paddingRight = 0;
        }
        if (appTitle == "相册")
        {
            // 相册自带侧栏与顶部栏（参照 HyperOS 相册）：不叠老顶栏，内容铺满，状态栏下方直接是相册自己的顶部栏
            win.style.paddingTop = 0;   // 顶部留白由相册自己处理（内容滚到状态栏下面并被模糊）
            win.style.backgroundColor = new Color(0.949f, 0.949f, 0.953f, 1f);
            content.style.paddingTop = 0; content.style.paddingLeft = 0; content.style.paddingRight = 0;
        }
        if (appTitle == "设置")
        {
            // 设置没有顶栏：状态栏下方直接是内容，去掉原来为顶栏留的空白
            win.style.paddingTop = 36 + RailwayRenaissance.UI.Tablet.TabletTheme.SafeInsetTop;
            content.style.paddingTop = 0;
        }

        appLayer.style.display = DisplayStyle.Flex;
        ApplyStatusBarForApp(!darkApp);
        if (activeTabletTask != null) activeTabletTask.StatusBarOnLight = !darkApp;
        return content;
    }

    private const float GestureBarReserve = 36f;

    /// <summary>滚动区末尾补出手势条的位置，保证滚到底时最后一项不被手势条盖住。已有更大底部内边距的不动。</summary>
    private void PadScrollEnds(VisualElement root)
    {
        if (root == null) return;
        bool threeButton = PresentationPreferences != null && PresentationPreferences.NavigationMode == RailwayRenaissance.UI.Tablet.SystemShell.TabletNavigationMode.ThreeButton;
        float reserve = threeButton ? 12f : GestureBarReserve;   // 三键时窗口已让出导航条，这里只留一点呼吸
        root.Query<ScrollView>().ForEach(sv =>
        {
            var cc = sv.contentContainer;
            if (cc.ClassListContains("pad-end")) return;
            if (cc.resolvedStyle.paddingBottom < reserve)
                cc.style.paddingBottom = reserve;
            cc.AddToClassList("pad-end");
        });
    }

    private string AppSubtitle(string name) => name switch
    {
        "五线态势" => "宏观经营五线趋势看板",
        "RDA" => "铁路行车调度助手",
        "驾驶台" => "0721型机车仿真视界",
        "归途" => "剧情回顾 · Return Journey",
        "媒姬百科" => "铁路复兴世界的百科全书",
        "相册" => "岁月回忆与场景收集",
        "设置" => "系统偏好与本地备份",
        "笔记" => "运营备忘与乘务笔记",
        "音乐" => "内网铁道广播台",
        "时钟" => "阿里郎高精度授时",
        "日历" => "主体历与公历",
        "天气" => "气象水文监视",
        "计算器" => "四则计算与最近结果",
        "米家" => "0721机车遥测网关",
        "安全中心" => "内网防火墙",
        "浏览器" => "光明内网浏览",
        "应用商店" => "阿里郎应用市场",
        "阿里郎商店" => "光明内网核准发行",
        "未来网" => "科教内网",
        "白头疫苗" => "终端防御软件",
        "文件管理" => "存储卷与日志",
        "地图" => "铁路干线走向图",
        _ => "系统应用"
    };

    private void LaunchApp(string name)
    {
        if (name == "巡线") name = "RDA";
        if (TabletArirangStoreUI.IsStoreApp(name, out bool installed) && !installed) name = "阿里郎商店";
        if (name == "驾驶台")
        {
            ReturnToTabletHome();
            OpenCabApp();
            return;
        }

        TabletTaskSession task = FindTabletTask(name);
        if (task == null)
        {
            task = new TabletTaskSession(name, name);
            if (name == "音乐") task.Lifecycle = new MusicTabletTaskLifecycle();
            if (name == "笔记") task.Lifecycle = new NotesTabletTaskLifecycle();
            if (name == "媒姬百科") task.Lifecycle = new WikiTabletTaskLifecycle();
            if (name == "RDA" && !(RailwayRenaissance.Cab.AtoLineLauncher.Running || overlayActive))
                task.Lifecycle = new ExploreTabletTaskLifecycle();
            tabletTasks.Add(task);
        }

        ActivateTabletTask(task);
    }

    private void BuildTabletTaskContent(string name)
    {
        if (appLayer == null) return;
        appLayer.Clear();
        if (name == "音乐")
        {
            var musicWin = new VisualElement { name = "app-fullscreen-music" };
            musicWin.style.position = Position.Absolute;
            musicWin.style.top = 0;
            musicWin.style.left = 0;
            musicWin.style.right = 0;
            musicWin.style.bottom = 0;
            musicWin.style.backgroundColor = new Color(0.08f, 0.08f, 0.10f, 1f);
            musicWin.style.flexDirection = FlexDirection.Column;
            appLayer.Add(musicWin);
            TabletMusicAppUI.BuildMusicApp(musicWin, ShowBackupToast, ReturnToTabletHome);
            // 音乐窗口自建（深色底），不走通用容器：自己设状态栏字色并记到任务上
            ApplyStatusBarForApp(false);
            if (activeTabletTask != null) activeTabletTask.StatusBarOnLight = false;
            return;
        }

        System.Action onBack = null;
        if (name == "笔记")
            onBack = () => { if (!TabletNotesAppUI.ReturnToOverview(activeTabletTask?.Root)) ReturnToTabletHome(); };
        var win = BuildFullScreenAppContainer(name, AppSubtitle(name), onBack);
        if (TabletArirangStoreUI.TryBuildInstalledApp(name, win, () => LaunchApp("阿里郎商店"))) return;

        switch (name)
        {
            case "五线态势": RailwayRenaissance.UI.TabletTrendDashboardUI.Build(win); break;
            case "RDA":
                if (RailwayRenaissance.Cab.AtoLineLauncher.Running || overlayActive) BuildRDAApp(win);
                else BuildExploreApp(win);
                break;
            case "归途": BuildReturnJourneyApp(win); break;
            case "媒姬百科": BuildWikiApp(win); break;
            case "岁月 · AI对话": BuildSuiyueDialogue(win); break;
            case "米聊": RailwayRenaissance.UI.Tablet.Apps.MiChat.TabletMiChatAppUI.Build(win); break;
            case "设置": BuildSettingsPage(win); break;
            case "笔记": BuildNotesApp(win); break;
            case "相册": BuildGalleryApp(win); break;
            case "时钟": BuildClockApp(win); break;
            case "日历": BuildCalendarApp(win); break;
            case "天气": BuildWeatherApp(win); break;
            case "计算器": BuildCalculatorApp(win); break;
            case "米家": BuildMijiaApp(win); break;
            case "安全中心": BuildSecurityApp(win); break;
            case "浏览器": BuildBrowserApp(win); break;
            case "应用商店": BuildAppStoreApp(win); break;
            case "阿里郎商店": BuildArirangStoreApp(win); break;
            case "未来网": BuildMiraeNetApp(win); break;
            case "白头疫苗": BuildSiliVaccineApp(win); break;
            case "文件管理": BuildFileManagerApp(win); break;
            case "地图": BuildMapApp(win); break;
            default: BuildPlaceholderApp(win, name); break;
        }

    }

    private void OpenCabApp()
    {
        // 已经在 3D 世界里（平板是按 Tab 呼出的）：驾驶台就是收起平板回到世界
        if (RailwayRenaissance.Cab.AtoLineLauncher.Running) { HideOverlay(); return; }
        tabletShellState.ClosePanel();
        if (root != null) root.style.display = DisplayStyle.None;
        // 新版 3D 铁路（ATO 试验线：驾驶室 / 客舱 / 轨道 / 昼夜）；场景不在构建里时退回旧版像素驾驶台。
        if (RailwayRenaissance.Cab.AtoLineLauncher.Open(ShowAfterWorld)) return;
        var cabUI = RailwayRenaissance.Cab.CabConsoleUI.Create();
        cabUI.OnCloseRequested = () =>
        {
            if (cabUI != null) Destroy(cabUI.gameObject);
            if (root != null) root.style.display = DisplayStyle.Flex;
        };
    }

    // 从 3D 世界回到平板：F10 时如果平板正叠在世界上，收起叠层会走 Hide() 把当前应用转到后台（RDA 停止接收移动）。
    // 回来时要把它重新转到前台，不能只把根元素显示出来。前台通知可以重复发，各应用都按开关处理。
    private void ShowAfterWorld()
    {
        if (root == null) return;
        root.style.display = DisplayStyle.Flex;
        if (activeTabletTask?.Root != null)
            NotifyTaskLifecycle(() => activeTabletTask.Lifecycle.OnForeground(activeTabletTask.Root));
    }

    private void StyleMenuBtn(Button btn)
    {
        btn.style.width = 240; btn.style.height = 52;
        btn.style.fontSize = 18; btn.style.unityTextAlign = TextAnchor.MiddleCenter;
        btn.style.unityFontDefinition = Fd();
        btn.style.backgroundColor = new Color(0.15f, 0.3f, 0.5f, 0.55f);
        btn.style.color = GlassText;
        btn.style.borderTopLeftRadius = 12; btn.style.borderTopRightRadius = 12;
        btn.style.borderBottomLeftRadius = 12; btn.style.borderBottomRightRadius = 12;
        btn.style.marginTop = 16;
        btn.style.alignSelf = Align.Center;
    }

    // ============ App: 设置（已抽离至 TabletSettingsAppUI）============
    private void BuildSettingsPage(VisualElement win) => TabletSettingsAppUI.BuildSettingsPage(win, ShowBackupToast, OpenSystemPanel);
    public TabletShellState ShellState => tabletShellState;

    /// <summary>铺满整个平板界面的覆盖层宿主（注册向导等全屏流程挂在这里）。</summary>
    public VisualElement OverlayHost => root;

    /// <summary>返回上一页；没有上一页时回桌面（等同系统返回）。</summary>
    public void NavigateBack()
    {
        if (!ReturnToPreviousTabletPage()) ReturnToTabletHome();
    }

    // 未登录小米账号时，首次进入桌面发一条登录提示（只发一次）
    private void NudgeAccountSignIn()
    {
        if (RailwayRenaissance.UI.Tablet.Account.AccountService.IsRegistered) return;
        if (PlayerPrefs.GetInt("AccountNudged_v1", 0) == 1) return;
        PlayerPrefs.SetInt("AccountNudged_v1", 1);
        PlayerPrefs.Save();
        RailwayRenaissance.UI.Tablet.SystemShell.TabletNotify.PostNotice("小米账号", "登录小米账号，使用云空间、查找设备与家庭服务。前往 设置 → 小米账号。");
    }

    public void OpenSystemPanel(TabletSystemPanel panel)
    {
        ResetSystemGesture();
        if (panel == TabletSystemPanel.None)
        {
            tabletShellState.ClosePanel();
            return;
        }

        if (tabletShellState.Panel != panel)
        {
            CloseRecentTasks();
            tabletShellState.TogglePanel(panel);
        }
    }
    private void ShowAffairsPage() => TabletSettingsAppUI.ShowAffairsPage();
    private void ShowStoryPage() => TabletSettingsAppUI.ShowStoryPage();

    public static void OpenTabletApp(string appName)
    {
        Show();
        if (Instance == null) return;
        Instance.EnsureDesktopBuiltSync();
        Instance.root.style.display = DisplayStyle.Flex;
        Instance.FinishTabletUnlock(false);
        Instance.LaunchApp(appName);
    }

    public static void OpenTipsPage(string termId)
    {
        if (Instance == null)
        {
            var go = new GameObject("GameMainUI");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameMainUI>();
            try
            {
                Instance.Init();
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[GameMainUI] OpenTipsPage Init failed: " + ex);
                Instance = null;
                Object.Destroy(go);
                return;
            }
        }
        Instance.EnsureDesktopBuiltSync();
        // 百科直达：不走锁屏，直接进桌面态
        Instance.root.style.display = DisplayStyle.Flex;
        Instance.FinishTabletUnlock(false);
        if (VNManager.WorldReadingActive && Instance.uiDoc?.panelSettings != null)
        {
            Instance.vnTipsPanelSort ??= Instance.uiDoc.panelSettings.sortingOrder;
            Instance.uiDoc.panelSettings.sortingOrder = Mathf.Max(121f, Instance.vnTipsPanelSort.Value);
        }
        Instance.tipsOpenedFromVN = true;
        TabletWikiAppUI.OpenFromVN(termId, () => { if (Instance != null) Instance.ReturnToTabletHome(); });
        Instance.LaunchApp("媒姬百科");
    }

    /// <summary>同步补建桌面/App层（后台错帧协程可能还没跑）；只补缺的部分，避免与协程重复构建。</summary>
    private void EnsureDesktopBuiltSync()
    {
        if (desktopBuilt) return;
        if (desktop == null) BuildDesktop();
        if (appLayer == null) BuildAppLayer();
        desktopBuilt = true;
        desktopBuilding = false;
    }

    private RailwayRenaissance.UI.Tablet.SystemShell.TabletNotifyBanner tabletNotifyBanner;

    /// <summary>各应用共用的轻提示回调：短暂小条，不进通知中心。需要留痕的事件请用 TabletNotify.Post。</summary>
    private void ShowBackupToast(string msg) => RailwayRenaissance.UI.Tablet.SystemShell.TabletNotify.Toast(msg);

    // ============ App: RDA（已抽离至 TabletRDAAppUI）============
    private void BuildRDAApp(VisualElement win) => TabletRDAAppUI.BuildRDAApp(win, LaunchApp, ShowStoryPage, ShowAffairsPage, ShowBackupToast);

    // ============ App: 巡线（星露谷式 2D 俯视探索层，灰盒毛坯）============
    private void BuildExploreApp(VisualElement win)
    {
        var task = activeTabletTask;
        var state = (task.Lifecycle as ExploreTabletTaskLifecycle)?.SavedState;
        TabletExploreAppUI.Build(win, OnExploreAction, OnExploreEndDay, ShowBackupToast, LaunchApp, ShowStoryPage,
            ShowAffairsPage, state, () => activeTabletTask == task && unlocked && root.style.display != DisplayStyle.None &&
                !recentsOpen && tabletShellState.Panel == TabletSystemPanel.None && task.Pages.Count == 0);
    }

    private void OnExploreAction(string id)
    {
        if (id == "back") ReturnToTabletHome();
    }

    /// <summary>回站休息：结算一天并排队日报（场景随后在 RDA 面板里展示）。</summary>
    private void OnExploreEndDay()
    {
        var report = DayLoopController.EndDay();
        TabletRDAAppUI.QueueReport(report);
    }

    // ============ App: 归途（已抽离至 TabletReturnJourneyUI）============
    private static (string scriptId, string episode, string title, string desc)[] PrologueEpisodes => TabletReturnJourneyUI.PrologueEpisodes;
    private void BuildReturnJourneyApp(VisualElement win) => TabletReturnJourneyUI.BuildReturnJourneyApp(win, ReturnToTabletHome, ShowBackupToast);

    // ============ App: 媒姬百科与便签（已抽离至 TabletNotesAppUI）============
    private void BuildWikiApp(VisualElement win) => TabletWikiAppUI.BuildWikiApp(win);
    private void BuildNotesApp(VisualElement win) => TabletNotesAppUI.BuildNotesApp(win, ShowBackupToast);

    // ============ App: 音乐（已抽离至 TabletMusicAppUI）============
    private void BuildMusicApp(VisualElement win) => TabletMusicAppUI.BuildMusicApp(win, ShowBackupToast, () =>
    {
        ReturnToTabletHome();
    });
    private void PlayNextTabletTrack() => TabletMusicAppUI.PlayNextTabletTrack();
    private void PlayPrevTabletTrack() => TabletMusicAppUI.PlayPrevTabletTrack();

    // ============ App: 相册（已抽离至 TabletGalleryAppUI）============
    private void BuildGalleryApp(VisualElement win) => TabletGalleryAppUI.BuildGalleryApp(win, appLayer, ShowBackupToast);

    // ============ 统一 App 浅色卡片骨架（T298 规范，下沉至 TabletUIHelper）============
    private VisualElement BuildAppBody(VisualElement win, string pageTitle, string pageSub = null) => TabletUIHelper.BuildAppBody(win, pageTitle, pageSub);
    private VisualElement BuildAppCard(string header = null) => TabletUIHelper.BuildAppCard(header);
    private VisualElement BuildLightRow(string title, string desc = null, System.Action onClick = null, bool hasArrow = true) => TabletUIHelper.BuildLightRow(title, desc, onClick, hasArrow);

    // ============ App: 轻量系统工具集（已抽离至 TabletSystemToolsAppUI）============
    private void BuildClockApp(VisualElement win) => TabletSystemToolsAppUI.BuildClockApp(win);
    private void BuildCalendarApp(VisualElement win) => TabletSystemToolsAppUI.BuildCalendarApp(win);
    private void BuildWeatherApp(VisualElement win) => TabletSystemToolsAppUI.BuildWeatherApp(win);
    private void BuildCalculatorApp(VisualElement win)
    {
        var engine = activeTabletTask?.AppState as TabletSystemToolsAppUI.TabletCalculatorEngine;
        if (engine == null)
        {
            engine = new TabletSystemToolsAppUI.TabletCalculatorEngine();
            if (activeTabletTask != null) activeTabletTask.AppState = engine;
        }
        TabletSystemToolsAppUI.BuildCalculatorApp(win, engine);
    }
    private void BuildMijiaApp(VisualElement win) => TabletSystemToolsAppUI.BuildMijiaApp(win);
    private void BuildSecurityApp(VisualElement win) => TabletSystemToolsAppUI.BuildSecurityApp(win);
    private void BuildBrowserApp(VisualElement win) => TabletSystemToolsAppUI.BuildBrowserApp(win);
    private void BuildAppStoreApp(VisualElement win) => TabletSystemToolsAppUI.BuildAppStoreApp(win);
    private void BuildArirangStoreApp(VisualElement win) => TabletSystemToolsAppUI.BuildArirangStoreApp(win, LaunchApp);
    private void BuildMiraeNetApp(VisualElement win) => TabletSystemToolsAppUI.BuildMiraeNetApp(win);
    private void BuildSiliVaccineApp(VisualElement win) => TabletSystemToolsAppUI.BuildSiliVaccineApp(win);
    private void BuildFileManagerApp(VisualElement win) => TabletSystemToolsAppUI.BuildFileManagerApp(win);
    private void BuildMapApp(VisualElement win) => TabletSystemToolsAppUI.BuildMapApp(win);
    private void BuildPlaceholderApp(VisualElement win, string name) => TabletSystemToolsAppUI.BuildPlaceholderApp(win, name);

    public VisualElement BuildInnerPanel(string title, System.Action rebuild = null)
    {
        if (activeTabletTask == null || appLayer == null) return null;
        List<TabletPageEntry> pages = activeTabletTask.Pages;
        System.Action back = () => { if (!ReturnToPreviousTabletPage()) ReturnToTabletHome(); };
        if (pages.Count > 0 && pages[pages.Count - 1].Title == title)
        {
            TabletPageEntry current = pages[pages.Count - 1];
            current.View?.parent?.RemoveFromHierarchy();
            current.View = BuildFullScreenAppContainer(title, null, back, false);
            current.Rebuild = rebuild;
            return current.View;
        }

        VisualElement previous = appLayer.childCount > 0 ? appLayer[appLayer.childCount - 1] : null;
        Focusable previousFocus = root.panel?.focusController.focusedElement;
        if (previous != null) previous.style.display = DisplayStyle.None;
        VisualElement view = BuildFullScreenAppContainer(title, null, back, false);
        pages.Add(new TabletPageEntry { Title = title, View = view, Rebuild = rebuild, PreviousFocus = previousFocus });
        return view;
    }

    private bool ReturnToPreviousTabletPage()
    {
        if (activeTabletTask != null && activeTabletTask.AppId == "媒姬百科" && activeTabletTask.Pages.Count == 0 && TabletWikiAppUI.TryGoBack()) return true;
        if (activeTabletTask == null || appLayer == null || activeTabletTask.Pages.Count == 0) return false;
        List<TabletPageEntry> pages = activeTabletTask.Pages;
        TabletPageEntry current = pages[pages.Count - 1];
        current.View?.parent?.RemoveFromHierarchy();
        pages.RemoveAt(pages.Count - 1);
        VisualElement previous = appLayer.childCount > 0 ? appLayer[appLayer.childCount - 1] : null;
        if (previous != null) previous.style.display = DisplayStyle.Flex;
        if (current.PreviousFocus is VisualElement focused && previous != null && previous.Contains(focused) &&
            focused.panel == root.panel) focused.Focus();
        else appLayer.Focus();
        return true;
    }

    private bool tipsOpenedFromVN;
    private float? vnTipsPanelSort;
    private int vnTipsClosedFrame = -1;

    internal static bool VnTipsBlockStory => Instance != null &&
        (Instance.vnTipsClosedFrame == Time.frameCount ||
         (Instance.tipsOpenedFromVN && Instance.isActiveAndEnabled &&
          Instance.root != null && Instance.root.style.display != DisplayStyle.None));

    private void ClearVnTipsOrigin()
    {
        if (!tipsOpenedFromVN) return;
        tipsOpenedFromVN = false;
        if (vnTipsPanelSort.HasValue && uiDoc?.panelSettings != null)
            uiDoc.panelSettings.sortingOrder = vnTipsPanelSort.Value;
        vnTipsPanelSort = null;
        vnTipsClosedFrame = Time.frameCount;
        TabletWikiAppUI.ClearVnOrigin();
    }

    /// <summary>平板界面当前是否真的显示在屏幕上（组件启用不等于可见：进 3D 世界后 root 会被藏起来）。</summary>
    public bool TabletVisible => root != null && root.style.display != DisplayStyle.None;

    private void Update()
    {
        if (tabletTasks.Count > 0)
        {
            memoryCheckTimer += Time.unscaledDeltaTime;
            if (memoryCheckTimer >= 5f)
            {
                memoryCheckTimer = 0f;
                CheckTabletMemoryBudget(false);
            }
        }
        AbortOverlayIfHidden();      // 叠层开着时平板被别的路径藏起来：解除叠层，3D 不再冻结
        if (root == null || root.style.display == DisplayStyle.None)
        {
            // 平板收起（在 3D 世界里走路/开车）时，秒表与倒计时也要继续走，倒计时结束的通知才能发出
            RailwayRenaissance.UI.Tablet.Apps.TabletSystemToolsAppUI.UpdateStopwatchTick(Time.unscaledDeltaTime);
            return;
        }
        TickOverlay();      // 3D 叠层：F 切换窗口/全屏（GameMainUI.Overlay.cs）

        if (tabletEdgeGesture.Tick(Time.unscaledTime) == TabletGestureAction.Recents)
        {
            EndHomeSwipeVisual(false);
            OpenRecentTasks();
        }

        if (rebindConsumedFrame != Time.frameCount && LegacyInputAdapter.GetKeyDown(KeyCode.Escape))
        {
            rebindConsumedFrame = Time.frameCount;
            RequestSystemBack();
        }

        // 系统面板模糊尺寸自适应
        if (tabletShellState.Panel != TabletSystemPanel.None)
        {
            int curW = uiDoc != null && uiDoc.panelSettings != null && uiDoc.panelSettings.targetTexture != null
                ? uiDoc.panelSettings.targetTexture.width
                : Screen.width;
            int curH = uiDoc != null && uiDoc.panelSettings != null && uiDoc.panelSettings.targetTexture != null
                ? uiDoc.panelSettings.targetTexture.height
                : Screen.height;
            if (blurCaptureRT != null && (blurCaptureRT.width != curW || blurCaptureRT.height != curH))
            {
                TriggerShellBlurCapture();
            }
        }

        // 触控笔与键盘：按键重绑定监听
        if (TabletSettingsAppUI.TabletRebindAction != null && tabletShellState.Panel == TabletSystemPanel.None &&
            rebindConsumedFrame != Time.frameCount)
        {
            foreach (KeyCode code in AllKeyCodes)
            {
                if (LegacyInputAdapter.GetKeyDown(code))
                {
                    var cb = TabletSettingsAppUI.TabletRebindAction;
                    TabletSettingsAppUI.TabletRebindAction = null;
                    rebindConsumedFrame = Time.frameCount;
                    cb(code);
                    return;
                }
            }
        }

        // 刷新状态栏时钟
        clockTimer += Time.unscaledDeltaTime;
        if (clockTimer > 1f)
        {
            clockTimer = 0;
            string hhmm = System.DateTime.Now.ToString("HH:mm");
            if (statusClock != null) statusClock.text = hhmm;
            var lc = lockScreen?.Q<Label>("lock-clock");
            if (lc != null) lc.text = hhmm;
            // 电量每 30 秒同步一次设备真实电量
            battTick++;
            if (battTick >= 30 && statusBatt != null)
            {
                battTick = 0;
                ApplyBatteryBadge(GetDeviceBatteryPercent());
            }
            ApplySafeArea();
            if (statusDate != null)
            {
                statusDate.text = FormatStatusDate(RailwayRenaissance.UI.Tablet.TabletDateTime.Now);
                UpdateStatusDateCover();
            }
            RefreshStatusGlyphs();
            if (statusQuiet != null && tabletShellState != null)
                statusQuiet.style.display = tabletShellState.QuietMode ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // 岁月Idle气泡（每30-60秒随机显示一句话）
        if (suiyueWidget != null && desktop.style.display == DisplayStyle.Flex)
        {
            suiyueTimer += Time.unscaledDeltaTime;
            if (suiyueTimer > 40f) // 约40秒
            {
                suiyueTimer = 0;
                ShowSuiyueIdleBubble();
            }
        }

        // 随身听音乐播放器进度同步（已下沉至 TabletMusicAppUI）
        TabletMusicAppUI.UpdateAudioProgress();

        // 秒表与系统工具心跳
        RailwayRenaissance.UI.Tablet.Apps.TabletSystemToolsAppUI.UpdateStopwatchTick(Time.unscaledDeltaTime);

        // 驱动小米超级岛 (Super Island) 心跳与多 App 状态同步
        if (SuperIsland != null)
        {
            if (Time.unscaledTime >= nextIslandSync)
            {
                nextIslandSync = Time.unscaledTime + 0.1f;
                SyncSuperIslandSessions();
            }
            SuperIsland.Tick();
        }

        // 驱动全局常驻随身听 Mini 胶囊旋转与曲名同步
        if (hudMusicCapsule != null)
        {
            hudMusicCapsule.UpdateRotation(RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.tabletIsPlaying, Time.unscaledDeltaTime);
            UpdateHudMusicCapsule();
        }
    }

    private RailwayRenaissance.UI.Tablet.Apps.MusicIconHelper.FloatingCapsuleHandle hudMusicCapsule;
    private string lastHudTrackTitle = "";
    private bool lastHudIsPlaying = false;
    private float nextIslandSync;

    private void SyncSuperIslandSessions()
    {
        if (SuperIsland == null) return;

        // 1. 车载随身听播放中状态
        bool isPlaying = RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.tabletIsPlaying;
        if (isPlaying)
        {
            string title = string.IsNullOrEmpty(RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.tabletCurrentTrackTitle)
                ? "铁道原声"
                : RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.tabletCurrentTrackTitle;
            SuperIsland.RegisterSession(new RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandSession
            {
                AppType = RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandAppType.Music,
                Priority = 20,
                Title = title,
                Subtitle = "车载随身听 · 正在播放",
                Metric = "播放中",
                AccentColor = RailwayRenaissance.UI.Tablet.TabletTheme.Accent,
                OnPrimaryAction = () =>
                {
                    RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.ToggleTabletMusicPlayPause();
                    UpdateHudMusicCapsule(force: true);
                },
                OnSecondaryAction = () =>
                {
                    RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.PlayNextTabletTrack();
                    UpdateHudMusicCapsule(force: true);
                }
            });
        }
        else
        {
            SuperIsland.RemoveSession(RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandAppType.Music);
        }

        // 2. 列控驾驶遥测 (当机车运行中)
        var cab = RailwayRenaissance.Cab.CabEngineState.ActiveInstance;
        if (cab != null && (Mathf.Abs(cab.CurrentSpeedKmh) > 0.5f || cab.ThrottleNotch != 0))
        {
            float spd = Mathf.Abs(cab.CurrentSpeedKmh);
            float distKm = cab.DistanceToNextStation * 0.001f;
            SuperIsland.RegisterSession(new RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandSession
            {
                AppType = RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandAppType.TrainCab,
                Priority = 80,
                Title = "NF-5K 机车遥测",
                AuxValue = spd,
                Metric = string.Format("{0:F0} km/h", spd),
                Subtitle = distKm > 0.05f ? string.Format("距下站 {0:F1}km", distKm) : "线路巡航中",
                Progress = Mathf.Clamp01(spd / 100f),
                AccentColor = RailwayRenaissance.UI.Tablet.TabletTheme.SpeedGold,
                OnPrimaryAction = () =>
                {
                    cab.SetThrottle(0);
                    cab.SetBrakeNotch(RailwayRenaissance.Cab.BrakeNotch.Emergency);
                }
            });
        }
        else
        {
            SuperIsland.RemoveSession(RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandAppType.TrainCab);
        }
    }

    private void BuildHudMusicCapsule(VisualElement parent)
    {
        hudMusicCapsule = RailwayRenaissance.UI.Tablet.Apps.MusicIconHelper.CreateFloatingCapsulePlayer(
            RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.tabletCurrentTrackTitle,
            RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.tabletIsPlaying,
            onTogglePlay: () =>
            {
                RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.ToggleTabletMusicPlayPause();
                UpdateHudMusicCapsule(force: true);
            },
            onNext: () =>
            {
                RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.PlayNextTabletTrack();
                UpdateHudMusicCapsule(force: true);
            },
            onOpenFull: () =>
            {
                LaunchApp("音乐");
            });

        hudMusicCapsule.root.style.marginLeft = 14;
        hudMusicCapsule.root.style.alignSelf = Align.Center;
        hudMusicCapsule.root.style.display = RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.tabletIsPlaying ? DisplayStyle.Flex : DisplayStyle.None;
        parent.Add(hudMusicCapsule.root);
    }

    private void UpdateHudMusicCapsule(bool force = false)
    {
        if (hudMusicCapsule == null) return;
        bool isPlaying = RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.tabletIsPlaying;
        hudMusicCapsule.root.style.display = isPlaying ? DisplayStyle.Flex : DisplayStyle.None;
        if (!isPlaying) return;

        string title = string.IsNullOrEmpty(RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.tabletCurrentTrackTitle) ? "铁道原声品质" : RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.tabletCurrentTrackTitle;

        if (force || isPlaying != lastHudIsPlaying || title != lastHudTrackTitle)
        {
            lastHudIsPlaying = isPlaying;
            lastHudTrackTitle = title;

            if (hudMusicCapsule.trackTitle != null) hudMusicCapsule.trackTitle.text = title;
            if (hudMusicCapsule.playBtn != null)
            {
                hudMusicCapsule.playBtn.Clear();
                hudMusicCapsule.playBtn.Add(isPlaying 
                    ? RailwayRenaissance.UI.Tablet.Apps.MusicIconHelper.CreatePauseIcon(2f, 9f, 2.5f, Color.black) 
                    : RailwayRenaissance.UI.Tablet.Apps.MusicIconHelper.CreatePlayIcon(9f, Color.black));
            }
        }
    }

    private void ShowSuiyueIdleBubble()
    {
        if (suiyueBubble == null) return;
        suiyueBubble.text = SuiyueIdleLines[suiyueIdleIndex % SuiyueIdleLines.Length];
        suiyueIdleIndex++;
        suiyueBubble.style.display = DisplayStyle.Flex;
        suiyueBubble.style.opacity = PresentationPreferences != null && PresentationPreferences.ReduceMotion ? 1 : 0;
        // 淡入
        suiyueBubble.schedule.Execute(() => { suiyueBubble.style.opacity = 1; }).ExecuteLater(100);
        // 4秒后淡出
        suiyueBubble.schedule.Execute(() =>
        {
            suiyueBubble.style.opacity = 0;
            suiyueBubble.schedule.Execute(() => { suiyueBubble.style.display = DisplayStyle.None; }).ExecuteLater(300);
        }).ExecuteLater(4000);
    }
}
