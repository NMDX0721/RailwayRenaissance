using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using RailwayRenaissance.Cab;
using UnityEngine.Rendering.Universal;
using RailwayRenaissance.UI.Interact;
using RailwayRenaissance.UI.Tablet;
using RailwayRenaissance.UI.Tablet.SystemShell;

// 3D 世界里按 Tab 呼出的平板叠层（2026-12-05）。
// 平板不卸载 3D 场景、不动 3D 相机，直接叠在画面上：
//   窗口模式（默认）：整块平板按比例缩小、带深色边框，放在屏幕中间偏下，四周照常看得到、照常运行的 3D 世界；
//   全屏模式（可选）：和原来一样铺满屏幕。F 键或平板右下角的按钮切换，记住上次用的模式。
// 平板的逻辑分辨率不变，只对根元素做缩放和平移，所以各个应用的布局不用改，点击位置随变换走。
// 打开期间 InteractPanel.ModalShown 为真：3D 里读这个开关的移动、视角、交互全部停下；世界时间不暂停。
// 准星模式下呼出平板自动切成鼠标（光标解锁、显示指针、准星隐藏），收起时切回准星，窗口/全屏切换期间保持鼠标；鼠标模式不受影响。
// 呼出/收起有一个通用动作：从下方升起并淡入，收起时反向。
// 阶段 1b（手持平板）：窗口模式下平板界面可以画到一张 RenderTexture 上（SetOverlaySurface），由 3D 平板模型的玻璃显示，
// 点击由调用方把屏幕坐标换算成玻璃 UV；这样手指能挡在屏幕前、平板能随身体晃。全屏模式仍按原样铺在屏幕上。
public partial class GameMainUI
{
    const string OverlayModePref = "Tablet.Overlay.Windowed.v1";
    internal const float OverlayWindowHeight = .66f;
    internal const float OverlayBottomMargin = .06f;
    const float OverlayRise = 56f;               // 呼出动作的升起距离（平板逻辑像素）
    const float OverlayEnterScale = .94f;        // 呼出动作的起始缩放（相对最终大小）
    const int OverlayMotionMs = 240;
    const float OverlayControlsHeight = 58f;
    static readonly Color OverlayBezel = new Color(.055f, .057f, .064f, 1f);

    bool overlayActive, overlayAnimating, overlaySortingRaised;
    bool? overlayWindowed;
    int overlayToken;
    float overlaySortingSaved;
    Rect? overlayTargetRect;
    Vector2 overlayScreenSize;
    VisualElement overlayChrome;
    VisualElement overlayFooter;
    Button overlayModeButton;
    VisualElement hardwareChrome;
    Button[] hardwareKeys;
    Label hardwareVolumeReadout;
    int hardwareVolumeToken;

    // 画到 3D 平板玻璃上（阶段 1b）
    RenderTexture overlaySurface;
    System.Func<Vector2, Vector2?> overlaySurfaceUv;
    System.Func<Vector2, Vector2?> overlaySurfaceScreen;   // the way back: glass UV → screen (bottom-left origin), for the IME candidate window
    bool overlaySurfaceAttached, overlaySurfaceClearSaved;
    Color overlaySurfaceClearColorSaved;
    Camera coveredWorldCamera;
    int savedWorldMask;
    CameraClearFlags savedWorldClear;
    Color savedWorldBackground;
    UniversalAdditionalCameraData coveredCameraData;
    bool savedWorldPost, savedWorldShadows;

    internal static bool OverlayWorldCovered => Instance != null && Instance.coveredWorldCamera != null;

    void SyncOverlayWorldBudget()
    {
        bool covered = AtoLineLauncher.Running && overlayActive && !overlayAnimating && !Windowed &&
            root != null && root.style.display != DisplayStyle.None;
        var camera = covered ? Camera.main : null;
        if (coveredWorldCamera != camera) RestoreOverlayWorldCamera();
        if (camera == null || coveredWorldCamera != null) return;

        // Keep the camera active for the world systems that use Camera.main. Only the opaque screen can hide its drawing.
        coveredWorldCamera = camera;
        savedWorldMask = camera.cullingMask;
        savedWorldClear = camera.clearFlags;
        savedWorldBackground = camera.backgroundColor;
        camera.cullingMask = 0;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        if (camera.TryGetComponent(out coveredCameraData))
        {
            savedWorldPost = coveredCameraData.renderPostProcessing;
            savedWorldShadows = coveredCameraData.renderShadows;
            coveredCameraData.renderPostProcessing = false;
            coveredCameraData.renderShadows = false;
        }
    }

    void RestoreOverlayWorldCamera()
    {
        if (coveredWorldCamera != null)
        {
            coveredWorldCamera.cullingMask = savedWorldMask;
            coveredWorldCamera.clearFlags = savedWorldClear;
            coveredWorldCamera.backgroundColor = savedWorldBackground;
        }
        if (coveredCameraData != null)
        {
            coveredCameraData.renderPostProcessing = savedWorldPost;
            coveredCameraData.renderShadows = savedWorldShadows;
        }
        coveredWorldCamera = null;
        coveredCameraData = null;
    }

    /// <summary>呼出时界面在平板“开机”前先等这么久（毫秒），给手持平板的掏出动作留时间；0 表示马上升起。</summary>
    public static int OverlayShowDelayMs;

    /// <summary>平板界面此刻画在 3D 平板的玻璃上（不是屏幕叠层）。</summary>
    public static bool OverlayOnSurface => Instance != null && Instance.overlaySurfaceAttached;

    /// <summary>平板正以叠层方式盖在 3D 世界上（收起动作开始时即为假，世界马上恢复响应）。</summary>
    public static bool OverlayActive => Instance != null && Instance.overlayActive;

    /// <summary>叠层当前是窗口模式（否则全屏）。</summary>
    public static bool OverlayWindowed => Instance != null && Instance.Windowed;

    bool Windowed
    {
        get => overlayWindowed ??= PlayerPrefs.GetInt(OverlayModePref, Application.isMobilePlatform ? 0 : 1) == 1;
        set { overlayWindowed = value; PlayerPrefs.SetInt(OverlayModePref, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// <summary>焦点在输入框里：Tab / F 这些快捷键留给输入框。</summary>
    public static bool OverlayTyping
    {
        get
        {
            if (Instance == null || Instance.root == null || Instance.root.panel == null) return false;
            if (TouchScreenKeyboard.visible) return true;
            var element = Instance.root.panel.focusController?.focusedElement as VisualElement;
            for (; element != null; element = element.parent)
                if (element is TextField || element.GetType().Name.IndexOf("TextInput", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }

    /// <summary>在 3D 世界上呼出平板。返回 false 表示平板没能建起来。</summary>
    public static bool ShowOverlay() => ShowOverlayCore(wakeScreen: Application.isMobilePlatform);

    static bool ShowOverlayCore(bool wakeScreen)
    {
        if (VNManager.WorldReadingActive) return false;
        if (Instance != null && Instance.overlayActive) return true;
        Show();
        if (Instance == null || Instance.root == null) return false;
        Instance.BeginOverlay(wakeScreen);
        return true;
    }

    internal static System.Action CaptureBookmarkReturn()
    {
        var task = Instance?.activeTabletTask;
        return () =>
        {
            HeldTablet.Raise();
            if (Instance != null && task != null && task != Instance.activeTabletTask && Instance.tabletTasks.Contains(task))
                Instance.ActivateTabletTask(task);
        };
    }

    /// <summary>在 3D 世界上呼出平板并直达 RDA 指定一级/二级页面（站房办公桌/策略板/公告板/车库统一入口）。</summary>
    public static bool ShowOverlayRda(int l1 = 0, int l2 = 0, bool restricted = false, string toast = null)
    {
        RailwayRenaissance.UI.Tablet.Apps.TabletRDAAppUI.OpenPage(l1, l2, restricted);
        if (!ShowOverlay()) return false;
        if (Instance != null)
        {
            var existing = Instance.FindTabletTask("RDA");
            if (existing != null) existing.Root = null;
            Instance.LaunchApp("RDA");
        }
        if (!string.IsNullOrEmpty(toast))
            RailwayRenaissance.UI.Tablet.SystemShell.TabletNotify.Toast(toast);
        return true;
    }

    /// <summary>收起叠层平板（带收起动作）。</summary>
    public static void HideOverlay()
    {
        if (Instance != null && (Instance.overlayActive || Instance.overlayAnimating)) Instance.EndOverlay(animate: true);
    }

    /// <summary>立即收起叠层并清掉窗口样式（离开 3D 场景时用，之后平板按原来的全屏方式显示）。</summary>
    public static void HideOverlayImmediate()
    {
        if (Instance != null && (Instance.overlayActive || Instance.overlayAnimating)) Instance.EndOverlay(animate: false);
    }

    public static void ToggleOverlay()
    {
        if (OverlayActive) HideOverlay(); else ShowOverlay();
    }

    public static void ToggleOverlayFromTouch()
    {
        if (OverlayActive) HideOverlay(); else ShowOverlayCore(wakeScreen: true);
    }

    /// <summary>窗口模式 ↔ 全屏模式。</summary>
    public static void ToggleOverlayMode()
    {
        if (Instance == null || !Instance.overlayActive) return;
        Instance.Windowed = !Instance.Windowed;
        Instance.ApplyOverlayFrame(0f, 1f, 1f);
        Instance.RefreshNavigationMode();
        Instance.SyncOverlayWorldBudget();
        Instance.RefreshOverlayChrome();
    }

    /// <summary>
    /// 指定窗口模式下平板在屏幕上的位置（屏幕像素，左上为原点），传 null 回到默认位置。
    /// 给平板实体模型用：把窗口贴到模型玻璃的投影上。窗口保持屏幕宽高比，按矩形高度缩放、水平居中。
    /// </summary>
    public static void SetOverlayTargetRect(Rect? screenRect)
    {
        if (Instance == null) return;
        Instance.overlayTargetRect = screenRect;
        if (Instance.overlayActive && !Instance.overlayAnimating) Instance.ApplyOverlayFrame(0f, 1f, 1f);
    }

    /// <summary>
    /// 窗口模式下把平板界面画到 rt 上（3D 平板模型玻璃的贴图）。screenToUv 把屏幕坐标（左下原点，与 Input 一致）
    /// 换算成玻璃 UV（0..1，左下原点），没指到玻璃返回 null。uvToScreen 反过来把玻璃 UV 换成屏幕坐标（左下原点），
    /// 给输入法候选窗定位用，可不传。传 null 取消，回到屏幕叠层。
    /// </summary>
    public static void SetOverlaySurface(RenderTexture rt, System.Func<Vector2, Vector2?> screenToUv, System.Func<Vector2, Vector2?> uvToScreen = null)
    {
        if (Instance == null) return;
        Instance.overlaySurface = rt;
        Instance.overlaySurfaceUv = rt != null ? screenToUv : null;
        Instance.overlaySurfaceScreen = rt != null ? uvToScreen : null;
        if (Instance.overlayActive || Instance.overlayAnimating)
            Instance.ApplyOverlayFrame(0f, 1f, Instance.overlayActive ? 1f : 0f);
        else
            Instance.DetachOverlaySurface();
    }

    void AttachOverlaySurface()
    {
        var ps = uiDoc != null ? uiDoc.panelSettings : null;
        if (ps == null || overlaySurface == null) return;
        if (overlaySurfaceAttached && ps.targetTexture == overlaySurface) return;
        if (!overlaySurfaceAttached)
        {
            overlaySurfaceClearSaved = ps.clearColor;
            overlaySurfaceClearColorSaved = ps.colorClearValue;
            overlaySurfaceAttached = true;
        }
        if (ps.targetTexture != overlaySurface) ps.targetTexture = overlaySurface;
        ps.clearColor = true;
        ps.colorClearValue = Color.black;
        // UI Toolkit 传进来的是左上原点的屏幕坐标；返回贴图像素（左上原点），NaN 表示没点到平板
        ps.SetScreenToPanelSpaceFunction(p =>
        {
            Vector2? uv = overlaySurfaceUv?.Invoke(new Vector2(p.x, Screen.height - p.y));
            if (!uv.HasValue || overlaySurface == null) return new Vector2(float.NaN, float.NaN);
            return new Vector2(uv.Value.x * overlaySurface.width, (1f - uv.Value.y) * overlaySurface.height);
        });
    }

    /// <summary>
    /// 平板画在 3D 玻璃上时，把面板坐标（左上原点；panelSize 是整个面板的大小，即 visualTree 的 layout）换成屏幕坐标（左下原点）。
    /// 没画在玻璃上、或那一点不在屏幕前方时返回 false，调用方按原来的屏幕叠层换算。
    /// </summary>
    public static bool TryPanelToScreenOnSurface(Vector2 panelPoint, Vector2 panelSize, out Vector2 screen)
    {
        screen = default;
        var gm = Instance;
        if (gm == null || !gm.overlaySurfaceAttached || gm.overlaySurface == null || gm.overlaySurfaceScreen == null) return false;
        if (!(panelSize.x > 0f && panelSize.y > 0f)) return false;
        var hit = gm.overlaySurfaceScreen(new Vector2(panelPoint.x / panelSize.x, 1f - panelPoint.y / panelSize.y));
        if (!hit.HasValue || float.IsNaN(hit.Value.x) || float.IsNaN(hit.Value.y)) return false;
        screen = hit.Value;
        return true;
    }

    void DetachOverlaySurface()
    {
        if (!overlaySurfaceAttached) return;
        overlaySurfaceAttached = false;
        var ps = uiDoc != null ? uiDoc.panelSettings : null;
        if (ps == null) return;
        // Unity wraps the callback even when null; restore unprojected screen coordinates.
        ps.SetScreenToPanelSpaceFunction(point => point);
        ps.targetTexture = null;
        ps.clearColor = overlaySurfaceClearSaved;
        ps.colorClearValue = overlaySurfaceClearColorSaved;
    }

    bool HasProjectedPowerKey => Windowed && overlaySurface != null && HeldTablet.HasPowerKey;

    void BeginOverlay(bool wakeScreen)
    {
        InteractPanel.ExternalModal = () => OverlayActive;
        overlayToken++;
        overlayActive = true;
        overlayAnimating = true;
        InteractPanel.SetTabletRailHidden(true);

        EnsureDesktopBuiltSync();
        root.style.display = DisplayStyle.Flex;
        if (!hardwareOpened)
        {
            hardwareOpened = true;
            screenOff = HasProjectedPowerKey && !wakeScreen;
        }
        else if (wakeScreen) screenOff = false;
        if (screenOff || !unlocked)
        {
            ShowLockScreen();
            if (!screenOff) StartTabletFaceScan();
        }
        else FinishTabletUnlock(false);
        ResetSystemGesture();
        RefreshNavigationMode();

        // 盖在 3D 面板（InteractLayer 58）之上
        if (uiDoc != null && uiDoc.panelSettings != null && !overlaySortingRaised)
        {
            overlaySortingSaved = uiDoc.panelSettings.sortingOrder;
            uiDoc.panelSettings.sortingOrder = Mathf.Max(overlaySortingSaved, 120f);
            overlaySortingRaised = true;
        }

        EnsureOverlayChrome();
        RefreshOverlayChrome();

        // 起始姿态：偏下、略小、透明；下一帧打开过渡，升到最终位置
        SetOverlayTransition(false);
        ApplyOverlayFrame(OverlayRise, OverlayEnterScale, 0f);
        int token = overlayToken;
        bool reduce = PresentationPreferences != null && PresentationPreferences.ReduceMotion;
        int delay = Mathf.Max(0, OverlayShowDelayMs);
        root.schedule.Execute(() =>
        {
            if (token != overlayToken || !overlayActive) return;
            SetOverlayTransition(!reduce);
            ApplyOverlayFrame(0f, 1f, 1f);
        }).ExecuteLater(16 + delay);
        root.schedule.Execute(() =>
        {
            if (token != overlayToken) return;
            overlayAnimating = false;
            SyncOverlayWorldBudget();
        }).ExecuteLater(delay + (reduce ? 20 : OverlayMotionMs + 30));
    }

    void EndOverlay(bool animate)
    {
        RailwayRenaissance.UI.Tablet.Account.TabletXiaomiSignIn.Dismiss();
        overlayToken++;
        overlayActive = false;
        RestoreOverlayWorldCamera();
        // 准星模式的玩家：收起平板马上回到准星（光标锁定、准星显示）；鼠标模式的玩家保持鼠标。呼出时 AimInput.Suspended 已经临时交还鼠标，不改存档里的选择。
        RailwayRenaissance.Cab.AimInput.Retake();
        bool reduce = PresentationPreferences != null && PresentationPreferences.ReduceMotion;
        if (!animate || reduce || root == null)
        {
            FinishOverlayHide();
            return;
        }
        overlayAnimating = true;
        SetOverlayTransition(true);
        ApplyOverlayFrame(OverlayRise, OverlayEnterScale, 0f);
        int token = overlayToken;
        root.schedule.Execute(() => { if (token == overlayToken) FinishOverlayHide(); }).ExecuteLater(OverlayMotionMs + 20);
    }

    void FinishOverlayHide()
    {
        InteractPanel.SetTabletRailHidden(false);
        overlayAnimating = false;
        Hide();
        RefreshNavigationMode();
        DetachOverlaySurface();
        ClearOverlayStyles();
        overlayChrome?.RemoveFromHierarchy();
        overlayFooter?.RemoveFromHierarchy();
        hardwareChrome?.RemoveFromHierarchy();
        if (uiDoc != null && uiDoc.panelSettings != null && overlaySortingRaised) uiDoc.panelSettings.sortingOrder = overlaySortingSaved;
        overlaySortingRaised = false;
    }

    /// <summary>
    /// 叠层开着时平板被别的路径藏起来（根元素 display 被直接设为 None，例如从平板里进了 VN）：
    /// 不再算叠层，世界恢复响应、准星回来、样式和排序还原。由 Update 在根元素隐藏时调用。
    /// </summary>
    void AbortOverlayIfHidden()
    {
        if (!(overlayActive || overlayAnimating) || root == null || root.style.display != DisplayStyle.None) return;
        overlayToken++;
        overlayActive = false;
        overlayAnimating = false;
        RestoreOverlayWorldCamera();
        ResetSystemGesture();
        RefreshNavigationMode();
        InteractPanel.SetTabletRailHidden(false);
        RailwayRenaissance.Cab.AimInput.Retake();
        DetachOverlaySurface();
        ClearOverlayStyles();
        overlayChrome?.RemoveFromHierarchy();
        overlayFooter?.RemoveFromHierarchy();
        hardwareChrome?.RemoveFromHierarchy();
        if (uiDoc != null && uiDoc.panelSettings != null && overlaySortingRaised) uiDoc.panelSettings.sortingOrder = overlaySortingSaved;
        overlaySortingRaised = false;
    }

    /// <summary>每帧由 Update 调用：F 切换模式；窗口大小变化时重新摆放。</summary>
    void TickOverlay()
    {
        if (!overlayActive || root == null) return;
        if (!Windowed) SyncOverlayWorldBudget();
        if (!overlayAnimating && LegacyInputAdapter.GetKeyDown(KeyCode.F) && !OverlayTyping) ToggleOverlayMode();
        var size = new Vector2(Screen.width, Screen.height);
        if (size != overlayScreenSize && !overlayAnimating) ApplyOverlayFrame(0f, 1f, 1f);
    }

    // 摆放平板根元素。rise / scaleMul / opacity 是动作的偏移量（最终姿态为 0 / 1 / 1）。
    void ApplyOverlayFrame(float rise, float scaleMul, float opacity)
    {
        if (root == null) return;
        overlayScreenSize = new Vector2(Screen.width, Screen.height);
        Vector2 panelSize = root.panel != null ? root.panel.visualTree.layout.size : Vector2.zero;
        if (panelSize.x < 1f || panelSize.y < 1f) panelSize = new Vector2(1245f, 700f);
        var tabletSize = panelSize;
        if (!Windowed) tabletSize.y = Mathf.Max(1f, panelSize.y - OverlayControlsHeight - OverlayBottomSafeInset(panelSize));
        root.style.height = Windowed ? StyleKeyword.Null : new StyleLength(tabletSize.y);

        // 画在 3D 平板玻璃上：界面铺满贴图，不缩放不平移，没有外框；动作交给 3D 模型，这里只做“亮屏”淡入淡出
        if (Windowed && overlaySurface != null)
        {
            AttachOverlaySurface();
            root.style.scale = StyleKeyword.Null;
            root.style.translate = StyleKeyword.Null;
            root.style.borderTopWidth = root.style.borderBottomWidth = root.style.borderLeftWidth = root.style.borderRightWidth = StyleKeyword.Null;
            root.style.borderTopLeftRadius = root.style.borderTopRightRadius = root.style.borderBottomLeftRadius = root.style.borderBottomRightRadius = StyleKeyword.Null;
            root.style.overflow = StyleKeyword.Null;
            root.style.opacity = opacity;
            PlaceOverlayChrome(true, opacity, Vector2.zero, default);
            return;
        }
        DetachOverlaySurface();

        float s; Vector2 topLeft;
        if (Windowed)
        {
            if (overlayTargetRect.HasValue && Screen.width > 0 && Screen.height > 0)
            {
                Rect r = overlayTargetRect.Value;
                float kx = panelSize.x / Screen.width, ky = panelSize.y / Screen.height;
                s = Mathf.Clamp(r.height * ky / panelSize.y, .2f, 1f);
                topLeft = new Vector2(r.center.x * kx - panelSize.x * s * .5f, r.y * ky);
            }
            else
            {
                s = OverlayWindowHeight;
                topLeft = new Vector2((panelSize.x - panelSize.x * s) * .5f, panelSize.y * (1f - OverlayBottomMargin) - panelSize.y * s);
            }
        }
        else
        {
            s = 1f;
            topLeft = Vector2.zero;
        }

        // 以根元素中心缩放：缩放后左上角落在 中心 - s*尺寸/2，再平移到目标位置
        float sv = s * scaleMul;
        Vector2 scaledTopLeft = tabletSize * .5f * (1f - sv);
        Vector2 target = topLeft + tabletSize * s * .5f * (1f - scaleMul);
        root.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50), 0f);
        root.style.scale = new Scale(new Vector3(sv, sv, 1f));
        root.style.translate = new Translate(target.x - scaledTopLeft.x, target.y - scaledTopLeft.y + rise, 0f);
        root.style.opacity = opacity;

        bool framed = Windowed;
        float bezel = framed ? 9f / Mathf.Max(s, .2f) : 0f;
        float radius = framed ? 22f / Mathf.Max(s, .2f) : 0f;
        root.style.borderTopWidth = root.style.borderBottomWidth = root.style.borderLeftWidth = root.style.borderRightWidth = bezel;
        root.style.borderTopColor = root.style.borderBottomColor = root.style.borderLeftColor = root.style.borderRightColor = OverlayBezel;
        root.style.borderTopLeftRadius = root.style.borderTopRightRadius = root.style.borderBottomLeftRadius = root.style.borderBottomRightRadius = radius;
        root.style.overflow = Overflow.Hidden;
        PlaceOverlayChrome(false, opacity, panelSize, new Rect(target + new Vector2(0, rise), tabletSize * sv));
    }

    void SetOverlayTransition(bool on)
    {
        if (root == null) return;
        foreach (var e in new[] { root, overlayChrome })
        {
            if (e == null) continue;
            if (!on)
            {
                e.style.transitionDuration = new List<TimeValue> { new TimeValue(0f) };
                continue;
            }
            e.style.transitionProperty = e == overlayChrome && Windowed && overlaySurface != null
                ? new List<StylePropertyName> { new StylePropertyName("opacity") }
                : new List<StylePropertyName> { new StylePropertyName("opacity"), new StylePropertyName("translate"), new StylePropertyName("scale") };
            e.style.transitionDuration = new List<TimeValue> { new TimeValue(OverlayMotionMs, TimeUnit.Millisecond) };
            e.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOutCubic) };
        }
    }

    void ClearOverlayStyles()
    {
        if (root == null) return;
        root.style.transitionProperty = StyleKeyword.Null;
        root.style.transitionDuration = StyleKeyword.Null;
        root.style.transitionTimingFunction = StyleKeyword.Null;
        root.style.transformOrigin = StyleKeyword.Null;
        root.style.height = StyleKeyword.Null;
        root.style.scale = StyleKeyword.Null;
        root.style.translate = StyleKeyword.Null;
        root.style.opacity = StyleKeyword.Null;
        root.style.borderTopWidth = root.style.borderBottomWidth = root.style.borderLeftWidth = root.style.borderRightWidth = StyleKeyword.Null;
        root.style.borderTopColor = root.style.borderBottomColor = root.style.borderLeftColor = root.style.borderRightColor = StyleKeyword.Null;
        root.style.borderTopLeftRadius = root.style.borderTopRightRadius = root.style.borderBottomLeftRadius = root.style.borderBottomRightRadius = StyleKeyword.Null;
        root.style.overflow = StyleKeyword.Null;
    }

    // 游戏操作层独立于平板界面。实体玻璃上的内容交给平板自身的面板绘制。
    void EnsureOverlayChrome()
    {
        if (overlayChrome != null) return;
        overlayChrome = new VisualElement { name = "tablet-overlay-chrome", pickingMode = PickingMode.Ignore };
        overlayChrome.style.position = Position.Absolute;
        overlayChrome.style.alignItems = Align.Stretch;
        InteractTheme.Pad(overlayChrome, 4, 3);
        InteractGlass.Dress(overlayChrome, 18, .82f, blur: false);
        overlayChrome.Add(OverlayButton("back", "返回", TabletIconKind.Back,
            () => HeldTablet.PlayNavigationGesture(TabletGestureAction.Back, RequestSystemBack)));
        overlayChrome.Add(OverlayButton("home", "主页", TabletIconKind.Home,
            () => HeldTablet.PlayNavigationGesture(TabletGestureAction.Home, ReturnToTabletHome)));
        overlayChrome.Add(OverlayButton("recents", "最近应用", TabletIconKind.Square,
            () => HeldTablet.PlayNavigationGesture(TabletGestureAction.Recents, OpenRecentTasks)));
        overlayChrome.Add(OverlayButton("power", ScreenActionLabel, ScreenActionIcon, PressTabletPower));
        overlayChrome.Add(OverlayButton("volume-down", "音量 −", TabletIconKind.Speaker, () => AdjustTabletVolume(-1)));
        overlayChrome.Add(OverlayButton("volume-up", "音量 +", TabletIconKind.Speaker, () => AdjustTabletVolume(1)));
        overlayModeButton = OverlayButton("mode", "全屏", TabletIconKind.Tablet, ToggleOverlayMode);
        overlayChrome.Add(overlayModeButton);
        overlayChrome.Add(OverlayButton("close", "收起", TabletIconKind.Close, HideOverlay));
        foreach (var action in overlayChrome.Children())
        {
            action.style.marginTop = action.style.marginBottom = 2.5f;
            action.style.marginLeft = action.style.marginRight = 2f;
            action.style.backgroundColor = InteractTheme.Fade(InteractTheme.Accent2, .09f);
        }
    }

    string ScreenActionLabel => screenOff ? "亮屏" : "息屏";
    TabletIconKind ScreenActionIcon => screenOff ? TabletIconKind.Sun : TabletIconKind.Moon;

    void RefreshScreenAction(Button button)
    {
        if (button == null) return;
        button.tooltip = ScreenActionLabel;
        button.Q<Label>("action-label").text = ScreenActionLabel;
        button.Q<TabletIconElement>().Kind = ScreenActionIcon;
    }

    Button OverlayButton(string id, string label, TabletIconKind icon, System.Action action)
    {
        var button = new Button(() =>
        {
            if (overlayActive && !overlayAnimating) action();
        }) { name = "overlay-world-" + id, tooltip = label };
        button.style.flexDirection = FlexDirection.Row;
        button.style.alignItems = Align.Center;
        button.style.justifyContent = Justify.Center;
        button.style.minHeight = 36;
        InteractTheme.Pad(button, 8, 0);
        InteractTheme.Round(button, 14);
        button.style.marginLeft = button.style.marginRight = 0;
        button.style.marginTop = button.style.marginBottom = 0;
        button.style.backgroundColor = Color.clear;
        button.style.backgroundImage = StyleKeyword.None;
        button.style.borderTopWidth = button.style.borderBottomWidth =
            button.style.borderLeftWidth = button.style.borderRightWidth = 0;
        var glyph = new TabletIconElement(icon, 17, InteractTheme.TextSoft) { pickingMode = PickingMode.Ignore };
        glyph.style.marginRight = 6;
        button.Add(glyph);
        var caption = InteractTheme.Label(label, InteractTheme.Small, InteractTheme.Text);
        caption.name = "action-label";
        button.Add(caption);
        button.RegisterCallback<PointerEnterEvent>(_ => caption.style.color = InteractTheme.Accent);
        button.RegisterCallback<PointerLeaveEvent>(_ => caption.style.color = InteractTheme.Text);
        return button;
    }

    void RefreshOverlayChrome()
    {
        var label = overlayModeButton?.Q<Label>("action-label");
        if (label == null) return;
        label.text = Windowed ? "全屏" : "窗口";
        overlayModeButton.tooltip = label.text + " · F";
        overlayChrome.Q<Button>("overlay-world-close").tooltip = "收起 · Tab";
        RefreshScreenAction(overlayChrome.Q<Button>("overlay-world-power"));
        RefreshScreenAction(hardwareKeys?[0]);
        foreach (string id in new[] { "back", "home", "recents" })
            overlayChrome.Q("overlay-world-" + id).style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void PlaceOverlayChrome(bool onGlass, float opacity, Vector2 panelSize, Rect window)
    {
        if (overlayChrome == null) return;
        var host = onGlass ? InteractLayer.Sheet("tablet-world-actions", InteractLayer.Chart + 1) : root.parent;
        if (host == null) return;
        if (Windowed) overlayFooter?.RemoveFromHierarchy();
        else
        {
            if (overlayFooter == null)
            {
                overlayFooter = new VisualElement { name = "tablet-world-footer", pickingMode = PickingMode.Ignore };
                overlayFooter.style.position = Position.Absolute;
                overlayFooter.style.left = overlayFooter.style.right = overlayFooter.style.bottom = 0;
                overlayFooter.style.backgroundColor = OverlayBezel;
            }
            if (overlayFooter.parent != host) host.Add(overlayFooter);
            overlayFooter.style.height = OverlayControlsHeight + OverlayBottomSafeInset(panelSize);
            overlayFooter.style.opacity = opacity;
            overlayFooter.SendToBack();
        }
        if (overlayChrome.parent != host) host.Add(overlayChrome);
        var hardwareHost = onGlass ? host : root.parent;
        EnsureHardwareChrome(hardwareHost);
        if (!onGlass) foreach (var key in hardwareKeys) key.style.display = DisplayStyle.None;
        overlayChrome.Q("overlay-world-power").style.display =
            onGlass && HeldTablet.HasPowerKey ? DisplayStyle.None : DisplayStyle.Flex;
        var volumeDisplay = onGlass && HeldTablet.HasVolumeKey ? DisplayStyle.None : DisplayStyle.Flex;
        overlayChrome.Q("overlay-world-volume-down").style.display = volumeDisplay;
        overlayChrome.Q("overlay-world-volume-up").style.display = volumeDisplay;
        var s = overlayChrome.style;
        s.display = DisplayStyle.Flex;
        s.justifyContent = Windowed ? Justify.FlexStart : Justify.Center;
        s.opacity = opacity;
        bool compactActions = !Windowed && panelSize.x < 800f;
        foreach (var action in overlayChrome.Children())
            action.Q("action-label").style.display = compactActions ? DisplayStyle.None : DisplayStyle.Flex;
        if (onGlass) return; // HeldTablet publishes projected bounds after posing the model.
        s.visibility = Visibility.Visible;
        if (Windowed) AnchorTabletChrome(panelSize, window);
        else
        {
            s.width = StyleKeyword.Auto;
            s.flexDirection = FlexDirection.Row;
            s.left = s.top = StyleKeyword.Auto;
            s.flexWrap = Wrap.NoWrap;
            Rect safe = Screen.safeArea;
            s.right = 12 + Mathf.Max(0, Screen.width - safe.xMax) * panelSize.x / Mathf.Max(1, Screen.width);
            s.bottom = 6 + OverlayBottomSafeInset(panelSize);
            s.translate = new Translate(0, 0);
        }
    }

    static float OverlayBottomSafeInset(Vector2 panelSize) =>
        Mathf.Max(0, Screen.safeArea.yMin) * panelSize.y / Mathf.Max(1, Screen.height);

    internal static void PositionHeldTabletChrome(Camera camera, Vector3 bottomLeft, Vector3 topLeft,
        Vector3 bottomRight, Vector3 topRight)
    {
        var ui = Instance;
        if (ui == null || ui.overlayChrome?.parent == null || !ui.overlaySurfaceAttached) return;
        var size = InteractLayer.Size(ui.overlayChrome.parent);
        Vector3 a = camera.WorldToViewportPoint(bottomLeft), b = camera.WorldToViewportPoint(topLeft);
        Vector3 c = camera.WorldToViewportPoint(bottomRight), d = camera.WorldToViewportPoint(topRight);
        if (Mathf.Min(Mathf.Min(a.z, b.z), Mathf.Min(c.z, d.z)) <= camera.nearClipPlane)
        {
            ui.overlayChrome.style.visibility = Visibility.Hidden;
            return;
        }
        Rect window = Rect.MinMaxRect(
            Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c.x, d.x)) * size.x,
            (1f - Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y))) * size.y,
            Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c.x, d.x)) * size.x,
            (1f - Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y))) * size.y);
        ui.overlayChrome.style.visibility = window.Overlaps(new Rect(Vector2.zero, size)) ? Visibility.Visible : Visibility.Hidden;
        ui.AnchorTabletChrome(size, window);
    }

    void AnchorTabletChrome(Vector2 panel, Rect device)
    {
        const float margin = 10, gap = 14, width = 112;
        bool right = device.xMax + gap + width <= panel.x - margin;
        bool left = device.xMin - gap - width >= margin;
        var s = overlayChrome.style;
        s.left = s.top = 0;
        s.right = s.bottom = StyleKeyword.Auto;
        s.width = right || left ? new Length(width) : StyleKeyword.Auto;
        s.flexDirection = right || left ? FlexDirection.Column : FlexDirection.Row;
        s.flexWrap = right || left ? Wrap.NoWrap : Wrap.Wrap;
        s.maxWidth = Mathf.Max(width, panel.x - 2 * margin);
        float measuredWidth = overlayChrome.layout.width;
        float measuredHeight = overlayChrome.layout.height;
        if (float.IsNaN(measuredWidth) || measuredWidth < 1) measuredWidth = width;
        if (float.IsNaN(measuredHeight) || measuredHeight < 1) measuredHeight = 114;
        float x = right ? device.xMax + gap : left ? device.xMin - gap - width : device.center.x - measuredWidth * .5f;
        float y = right || left ? device.center.y - measuredHeight * .5f :
            device.yMin - gap >= measuredHeight + margin ? device.yMin - gap - measuredHeight : device.yMax + gap;
        s.translate = new Translate(
            Mathf.Clamp(x, margin, Mathf.Max(margin, panel.x - measuredWidth - margin)),
            Mathf.Clamp(y, margin, Mathf.Max(margin, panel.y - measuredHeight - margin)));
    }

    void EnsureHardwareChrome(VisualElement host)
    {
        if (hardwareChrome == null)
        {
            hardwareChrome = InteractTheme.Fill();
            hardwareChrome.name = "tablet-hardware-controls";
            hardwareChrome.pickingMode = PickingMode.Ignore;
            hardwareKeys = new[]
            {
                OverlayButton("hardware-power", ScreenActionLabel, ScreenActionIcon, PressTabletPower),
                OverlayButton("hardware-down", "−", TabletIconKind.Speaker, () => AdjustTabletVolume(-1)),
                OverlayButton("hardware-up", "+", TabletIconKind.Speaker, () => AdjustTabletVolume(1))
            };
            foreach (var key in hardwareKeys)
            {
                key.style.position = Position.Absolute;
                key.style.display = DisplayStyle.None;
                InteractGlass.Dress(key, 16, .88f, blur: false);
                hardwareChrome.Add(key);
            }
            hardwareVolumeReadout = InteractTheme.Label("", InteractTheme.Small);
            hardwareVolumeReadout.name = "tablet-hardware-volume";
            hardwareVolumeReadout.style.position = Position.Absolute;
            hardwareVolumeReadout.style.alignSelf = Align.Center;
            hardwareVolumeReadout.style.top = 68;
            hardwareVolumeReadout.style.paddingLeft = hardwareVolumeReadout.style.paddingRight = 14;
            hardwareVolumeReadout.style.paddingTop = hardwareVolumeReadout.style.paddingBottom = 7;
            InteractGlass.Dress(hardwareVolumeReadout, 14, .85f, blur: false);
            hardwareVolumeReadout.style.display = DisplayStyle.None;
            hardwareChrome.Add(hardwareVolumeReadout);
        }
        if (hardwareChrome.parent != host) host.Add(hardwareChrome);
    }

    internal static void PositionTabletKey(int index, Camera camera, Vector3 worldPosition, bool visible)
    {
        var ui = Instance;
        if (ui?.hardwareKeys == null) return;
        var key = ui.hardwareKeys[index];
        bool show = ui.overlaySurfaceAttached && ui.overlayActive && !ui.overlayAnimating && visible;
        key.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        if (!show) return;
        var point = InteractLayer.ToPanel(camera, ui.hardwareChrome, worldPosition);
        if (index == 0)
        {
            key.style.width = 79;
            key.style.left = point.x - 70;
            key.style.top = point.y - 20;
        }
        else
        {
            key.style.width = 43;
            key.style.left = point.x + (index == 1 ? -39 : -5);
            key.style.top = point.y - 34;
        }
    }

    internal static void PressModelKey(int index, Vector2 screenPoint)
    {
        var ui = Instance;
        if (ui == null || !ui.overlayActive || ui.overlayAnimating || !ui.overlaySurfaceAttached) return;
        if (ui.hardwareChrome?.panel is IPanel panel)
        {
            var point = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPoint.x, Screen.height - screenPoint.y));
            VisualElement target = panel.Pick(point);
            // Screen-space buttons own their normal click and must not dispatch a second key press.
            for (var node = target; node != null; node = node.parent)
                if (node is Button) return;
        }
        if (index == 0) ui.PressTabletPower();
        else ui.AdjustTabletVolume(index == 1 ? -1 : 1);
    }

    void AdjustTabletVolume(int direction)
    {
        HeldTablet.PressKey(direction < 0 ? 1 : 2);
        float volume = Mathf.Clamp01(RailwayRenaissance.UI.Tablet.Apps.MusicLibrarySession.State.volume + direction * .08f);
        RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.SetVolume(volume);
        if (hardwareVolumeReadout == null) return;
        hardwareVolumeReadout.text = $"媒体音量  {Mathf.RoundToInt(volume * 100)}%";
        hardwareVolumeReadout.style.display = DisplayStyle.Flex;
        int token = ++hardwareVolumeToken;
        hardwareVolumeReadout.schedule.Execute(() =>
        {
            if (token == hardwareVolumeToken) hardwareVolumeReadout.style.display = DisplayStyle.None;
        }).ExecuteLater(1100);
    }
}
