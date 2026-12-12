using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using RailwayRenaissance.UI.Interact;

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
    const float OverlayWindowHeight = .62f;      // 窗口高度占屏幕高度
    const float OverlayBottomMargin = .06f;      // 窗口下沿离屏幕底边
    const float OverlayRise = 56f;               // 呼出动作的升起距离（平板逻辑像素）
    const float OverlayEnterScale = .94f;        // 呼出动作的起始缩放（相对最终大小）
    const int OverlayMotionMs = 240;
    static readonly Color OverlayBezel = new Color(.055f, .057f, .064f, 1f);

    bool overlayActive, overlayAnimating, overlaySortingRaised;
    bool? overlayWindowed;
    int overlayToken;
    float overlaySortingSaved;
    Rect? overlayTargetRect;
    Vector2 overlayScreenSize;
    VisualElement overlayChrome;
    Label overlayModeLabel, overlayCloseLabel;

    // 画到 3D 平板玻璃上（阶段 1b）
    RenderTexture overlaySurface;
    System.Func<Vector2, Vector2?> overlaySurfaceUv;
    System.Func<Vector2, Vector2?> overlaySurfaceScreen;   // the way back: glass UV → screen (bottom-left origin), for the IME candidate window
    bool overlaySurfaceAttached, overlaySurfaceClearSaved;
    Color overlaySurfaceClearColorSaved;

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
        get => overlayWindowed ??= PlayerPrefs.GetInt(OverlayModePref, 1) == 1;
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
    public static bool ShowOverlay()
    {
        if (Instance != null && Instance.overlayActive) return true;
        Show();
        if (Instance == null || Instance.root == null) return false;
        Instance.BeginOverlay();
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

    /// <summary>窗口模式 ↔ 全屏模式。</summary>
    public static void ToggleOverlayMode()
    {
        if (Instance == null || !Instance.overlayActive) return;
        Instance.Windowed = !Instance.Windowed;
        Instance.ApplyOverlayFrame(0f, 1f, 1f);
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
        if (!overlaySurfaceAttached)
        {
            overlaySurfaceClearSaved = ps.clearColor;
            overlaySurfaceClearColorSaved = ps.colorClearValue;
            overlaySurfaceAttached = true;
        }
        if (ps.targetTexture != overlaySurface) ps.targetTexture = overlaySurface;
        ps.clearColor = true;
        ps.colorClearValue = Color.black;
        var rt = overlaySurface;
        var toUv = overlaySurfaceUv;
        // UI Toolkit 传进来的是左上原点的屏幕坐标；返回贴图像素（左上原点），NaN 表示没点到平板
        ps.SetScreenToPanelSpaceFunction(p =>
        {
            Vector2? uv = toUv?.Invoke(new Vector2(p.x, Screen.height - p.y));
            if (!uv.HasValue || rt == null) return new Vector2(float.NaN, float.NaN);
            return new Vector2(uv.Value.x * rt.width, (1f - uv.Value.y) * rt.height);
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
        ps.SetScreenToPanelSpaceFunction(null);
        ps.targetTexture = null;
        ps.clearColor = overlaySurfaceClearSaved;
        ps.colorClearValue = overlaySurfaceClearColorSaved;
    }

    void BeginOverlay()
    {
        InteractPanel.ExternalModal = () => OverlayActive;
        overlayToken++;
        overlayActive = true;
        overlayAnimating = true;

        // 不走锁屏，直接回到上次的桌面或应用（同 OpenTabletApp）
        EnsureDesktopBuiltSync();
        unlocked = true;
        if (lockScreen != null) lockScreen.style.display = DisplayStyle.None;
        if (desktop != null) desktop.style.display = DisplayStyle.Flex;
        root.style.display = DisplayStyle.Flex;
        tabletShellView?.SetVisible(true);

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
        root.schedule.Execute(() => { if (token == overlayToken) overlayAnimating = false; }).ExecuteLater(delay + (reduce ? 20 : OverlayMotionMs + 30));
    }

    void EndOverlay(bool animate)
    {
        overlayToken++;
        overlayActive = false;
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
        overlayAnimating = false;
        Hide();
        DetachOverlaySurface();
        ClearOverlayStyles();
        if (overlayChrome != null) overlayChrome.style.display = DisplayStyle.None;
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
        RailwayRenaissance.Cab.AimInput.Retake();
        DetachOverlaySurface();
        ClearOverlayStyles();
        if (overlayChrome != null) overlayChrome.style.display = DisplayStyle.None;
        if (uiDoc != null && uiDoc.panelSettings != null && overlaySortingRaised) uiDoc.panelSettings.sortingOrder = overlaySortingSaved;
        overlaySortingRaised = false;
    }

    /// <summary>每帧由 Update 调用：F 切换模式；窗口大小变化时重新摆放。</summary>
    void TickOverlay()
    {
        if (!overlayActive || root == null) return;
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
            if (overlayChrome != null) overlayChrome.style.display = DisplayStyle.None;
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
        Vector2 scaledTopLeft = panelSize * .5f * (1f - sv);
        Vector2 target = topLeft + panelSize * s * .5f * (1f - scaleMul);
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
        root.style.overflow = framed ? Overflow.Hidden : Overflow.Visible;
        PlaceOverlayChrome(panelSize, topLeft, panelSize * s, framed, rise, opacity);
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
            e.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity"), new StylePropertyName("translate"), new StylePropertyName("scale") };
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
        root.style.scale = StyleKeyword.Null;
        root.style.translate = StyleKeyword.Null;
        root.style.opacity = StyleKeyword.Null;
        root.style.borderTopWidth = root.style.borderBottomWidth = root.style.borderLeftWidth = root.style.borderRightWidth = StyleKeyword.Null;
        root.style.borderTopColor = root.style.borderBottomColor = root.style.borderLeftColor = root.style.borderRightColor = StyleKeyword.Null;
        root.style.borderTopLeftRadius = root.style.borderTopRightRadius = root.style.borderBottomLeftRadius = root.style.borderBottomRightRadius = StyleKeyword.Null;
        root.style.overflow = StyleKeyword.Null;
    }

    // 两个小按钮：切换 窗口/全屏、收起。只在叠层模式下出现。
    // 放在平板根元素外面（与它同级、不跟着缩放）：窗口模式挂在窗口右下角的外侧，全屏时在左下角——
    // 放在平板里面的右下角会压住桌面右下角的“岁月”悬浮球和各应用自己的角落按钮。
    void EnsureOverlayChrome()
    {
        if (overlayChrome == null)
        {
            overlayChrome = new VisualElement { name = "tablet-overlay-chrome" };
            overlayChrome.style.position = Position.Absolute;
            overlayChrome.style.flexDirection = FlexDirection.Row;
            overlayChrome.pickingMode = PickingMode.Ignore;
            overlayModeLabel = OverlayChip(() => ToggleOverlayMode());
            overlayCloseLabel = OverlayChip(() => HideOverlay());
            overlayChrome.Add(overlayModeLabel);
            overlayChrome.Add(overlayCloseLabel);
            foreach (var chip in new[] { overlayModeLabel, overlayCloseLabel })
            {
                chip.style.fontSize = 13f;
                chip.style.paddingLeft = chip.style.paddingRight = 12f;
                chip.style.paddingTop = chip.style.paddingBottom = 5f;
                chip.style.borderTopLeftRadius = chip.style.borderTopRightRadius = chip.style.borderBottomLeftRadius = chip.style.borderBottomRightRadius = 14f;
            }
            overlayCloseLabel.style.marginLeft = 8f;
            // 按钮不在平板根元素里：平板被别的路径藏起来时（根元素 display 变 None）按钮也跟着藏
            overlayChrome.schedule.Execute(() =>
            {
                bool show = (overlayActive || overlayAnimating) && !overlaySurfaceAttached && root != null && root.resolvedStyle.display != DisplayStyle.None;
                var want = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (overlayChrome.style.display != want) overlayChrome.style.display = want;
            }).Every(100);
        }
        var host = root.parent ?? root;
        if (overlayChrome.parent != host) host.Add(overlayChrome);
        overlayChrome.style.display = DisplayStyle.Flex;
        overlayChrome.BringToFront();
    }

    Label OverlayChip(System.Action click)
    {
        var chip = new Label { pickingMode = PickingMode.Position };
        chip.style.unityFontDefinition = Fd();
        chip.style.color = new Color(1f, 1f, 1f, .92f);
        chip.style.backgroundColor = new Color(.08f, .08f, .10f, .58f);
        chip.style.unityTextAlign = TextAnchor.MiddleCenter;
        chip.RegisterCallback<ClickEvent>(e => { click(); e.StopPropagation(); });
        chip.RegisterCallback<PointerEnterEvent>(_ => chip.style.backgroundColor = new Color(.08f, .08f, .10f, .78f));
        chip.RegisterCallback<PointerLeaveEvent>(_ => chip.style.backgroundColor = new Color(.08f, .08f, .10f, .58f));
        return chip;
    }

    void RefreshOverlayChrome()
    {
        if (overlayModeLabel == null) return;
        overlayModeLabel.text = Windowed ? "全屏 · F" : "窗口 · F";
        overlayCloseLabel.text = "收起 · Tab";
    }

    // 摆放按钮（面板逻辑像素）。window 是平板窗口的最终位置与大小；rise / opacity 跟平板的呼出动作一起走。
    // 窗口模式：窗口下方放得下就挂在右下角正下方，否则放在窗口右侧、与下沿对齐，再不行才放进窗口左下角。
    void PlaceOverlayChrome(Vector2 panel, Vector2 windowTopLeft, Vector2 windowSize, bool windowed, float rise, float opacity)
    {
        if (overlayChrome == null) return;
        const float gap = 8f, inset = 16f, chipH = 30f, chipW = 190f;
        var s = overlayChrome.style;
        s.left = s.right = s.top = s.bottom = StyleKeyword.Auto;
        float right = windowTopLeft.x + windowSize.x, bottom = windowTopLeft.y + windowSize.y;
        if (windowed && bottom + gap + chipH <= panel.y)
        {
            s.right = panel.x - right;
            s.top = bottom + gap;
        }
        else if (windowed && right + gap + chipW <= panel.x)
        {
            s.left = right + gap;
            s.bottom = panel.y - bottom;
        }
        else
        {
            s.left = windowTopLeft.x + inset;
            s.bottom = panel.y - bottom + inset;
        }
        s.translate = new Translate(0f, rise, 0f);
        s.opacity = opacity;
    }
}
