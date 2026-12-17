using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using UnityEngine.EventSystems;

public partial class VNManager
{
    private BookmarkManager.Bookmark pendingResumeBookmark;

    /// <summary>强制退出恢复提示："检测到未完成的剧情，是否继续观看？"</summary>
    private void ShowResumePrompt(BookmarkManager.Bookmark bm)
    {
        if (resumeDialog == null)
        {
            var root = uiDoc.rootVisualElement;
            resumeDialog = DialogStyle.CreateOverlay(new FontDefinition { font = gameFont });
            resumeDialog.name = "resume-dialog";
            resumeDialog.style.backgroundColor = new Color(0, 0, 0, 0.7f);
            root.Add(resumeDialog);
        }
        resumeDialog.Clear();
        resumeDialog.style.display = DisplayStyle.Flex;

        var fontDef = new FontDefinition { font = gameFont };
        var panel = DialogStyle.CreateBox(480);
        resumeDialog.Add(panel);

        panel.Add(DialogStyle.CreateTitle("未完成的剧情", fontDef));
        panel.Add(DialogStyle.CreateUnderline());

        var info = new Label(bm.name);
        info.style.fontSize = 18;
        info.style.color = new Color(1f, 1f, 1f, 0.9f);
        info.style.unityFontDefinition = fontDef;
        info.style.unityTextAlign = TextAnchor.MiddleCenter;
        info.style.marginBottom = 6;
        panel.Add(info);

        var preview = new Label(bm.previewText ?? "");
        preview.style.fontSize = 14;
        preview.style.color = new Color(0.7f, 0.7f, 0.7f, 0.7f);
        preview.style.unityFontDefinition = fontDef;
        preview.style.whiteSpace = WhiteSpace.Normal;
        preview.style.unityTextAlign = TextAnchor.MiddleCenter;
        preview.style.marginBottom = 20;
        panel.Add(preview);

        DialogStyle.AddButtonRow(panel, fontDef, "从头开始", "继续观看",
            () =>
            {
                resumeDialog.style.display = DisplayStyle.None;
                pendingResumeBookmark = null;
                BookmarkManager.ClearAutoBookmark(bm.scriptName);
                StartScript("prologue_01_news");
            },
            () =>
            {
                resumeDialog.style.display = DisplayStyle.None;
                pendingResumeBookmark = null;
                if (BookmarkManager.JumpToBookmark(bm, resumeLiveRun: true))
                    UnityEngine.SceneManagement.SceneManager.LoadScene("VN_Test");
            });
    }

    private VisualElement resumeDialog;


    private void SetupGameCursor()
    {
        if (LoginManager.cursorTexture == null)
            LoginManager.cursorTexture = LoginManager.LoadCursorTexture("Cursors/cursor_arrow", 3);
        UnityEngine.Cursor.SetCursor(LoginManager.cursorTexture, Vector2.zero, UnityEngine.CursorMode.ForceSoftware);
    }


    private void AddCursorHover(VisualElement element)
    {
        UiCursor.Bind(element);
    }

    private void SetupCanvas()
    {
        var canvasObj = new GameObject("VN_Canvas");
        canvasObj.transform.SetParent(transform);

        var canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        canvasObj.AddComponent<CanvasScaler>();
        canvasObj.AddComponent<GraphicRaycaster>();

        var panelSettings = Resources.Load<PanelSettings>("UI/TitleScreenPanelSettings");

        uiDoc = canvasObj.AddComponent<UIDocument>();
        VNFonts.Register(uiDoc.rootVisualElement);   // 剧情字体设置切换时据此重设已创建的文字
        uiDoc.panelSettings = panelSettings;
        uiDoc.visualTreeAsset = null;

        // 鼠标推进 = root ClickEvent（按下+释放后触发，避免 PointerDown 双击竞态）
        uiDoc.rootVisualElement.RegisterCallback<ClickEvent>(OnRootClick);

        // 背景必须先初始化（在最底层）
        backgroundManager = gameObject.AddComponent<BackgroundManager>();
        backgroundManager.Init(uiDoc);

        // 立绘先于对话框初始化：人物 bottom=0 贴屏底，必须处于对话框下层避免遮字
        characterSpriteManager = gameObject.AddComponent<CharacterSpriteManager>();
        characterSpriteManager.Init(uiDoc);

        dialogueBox = gameObject.AddComponent<DialogueBox>();
        dialogueBox.Init(uiDoc);
        dialogueBox.OnTypewriterComplete += OnDialogueTypewriterComplete;
        dialogueBox.OnOpenTips = GameMainUI.OpenTipsPage;

        vnBacklog = gameObject.AddComponent<VNBacklog>();
        vnBacklog.Init(uiDoc);
        vnBacklog.OnEntryClicked += OnBacklogEntryClicked;
        vnBacklog.OnEntryBookmark = ToggleBookmarkAt;
        vnBacklog.IsBookmarked = IsBookmarkedAt;
        vnBacklog.OnEntryVoice = PlayBacklogVoice;
        vnBacklog.HasVoice = BacklogEntryHasVoice;
        dialogueBox.OnProgressSeek = HandleProgressSeek; // 底部进度条点击/拖动跳转
        dialogueBox.OnProgressDragChanged = dragging =>
        {
            if (dragging && !progressSeeking) dragOrigin = CaptureJumpOrigin();
            progressSeeking = dragging;
            if (!dragging)
            {
                RefreshAfterSeek(); // 松手：若停在日期地点句，补显示日历卡
                if (dragOrigin.valid) CommitJumpUndo(dragOrigin);
                dragOrigin = default;
            }
        };

        prologueQuiz = gameObject.AddComponent<VNPrologueQuiz>();
        prologueQuiz.Init(uiDoc);

        saveSystem = new VNSaveSystem();
        saveLoadUI = gameObject.AddComponent<VNSaveLoadUI>();
        saveLoadUI.Init(uiDoc, saveSystem);

        fullScreenNews = gameObject.AddComponent<FullScreenNews>();
        fullScreenNews.Init(uiDoc);
        fullScreenNews.OnClosed += OnFullScreenNewsClosed;

        SetupMenuButtons(uiDoc);
        SetupReadingPresentation();

        SetupOptionsUI();
        var viewport = gameObject.AddComponent<VNViewportLayout>();
        viewport.ReadingBox = dialogueBox;
        viewport.Init(uiDoc);
    }

    private void SetupOptionsUI()
    {
        optionsOverlay = new VisualElement();
        optionsOverlay.name = "options-overlay";
        optionsOverlay.style.position = Position.Absolute;
        optionsOverlay.style.top = 0;
        optionsOverlay.style.left = 0;
        optionsOverlay.style.right = 0;
        optionsOverlay.style.bottom = 0;
        optionsOverlay.style.backgroundColor = new Color(0, 0, 0, 0.5f);
        optionsOverlay.style.display = DisplayStyle.None;
        optionsOverlay.RegisterCallback<PointerDownEvent>(evt => { clickedButtonThisFrame = true; });
        uiDoc.rootVisualElement.Add(optionsOverlay);

        optionsContainer = new VisualElement();
        optionsContainer.name = "options-container";
        optionsContainer.RegisterCallback<PointerDownEvent>(evt => { clickedButtonThisFrame = true; });
        optionsContainer.style.position = Position.Absolute;
        optionsContainer.style.top = 0;
        optionsContainer.style.bottom = 0;
        optionsContainer.style.left = new Length(0, LengthUnit.Pixel);
        optionsContainer.style.right = new Length(0, LengthUnit.Pixel);
        optionsContainer.style.flexDirection = FlexDirection.Column;
        optionsContainer.style.alignItems = Align.Center;
        optionsContainer.style.justifyContent = Justify.Center;   // 选项（含上方提示句）整体居中偏上，不再贴着屏幕下沿
        optionsContainer.style.paddingBottom = 96;
        optionsContainer.style.display = DisplayStyle.None;

        var vnUss = Resources.Load<StyleSheet>("UI/VN/DialogueBox");
        if (vnUss != null) optionsContainer.styleSheets.Add(vnUss);

        uiDoc.rootVisualElement.Add(optionsContainer);
    }

    private void SetupEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        var esObj = new GameObject("EventSystem");
        esObj.transform.SetParent(transform);
        esObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        esObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        esObj.AddComponent<StandaloneInputModule>();
#endif
    }

    private void SetupMenuButtons(UIDocument uiDoc)
    {
        var root = uiDoc.rootVisualElement;
        var fontDef = new FontDefinition { font = gameFont };

        // 主菜单栏：始终显示 Auto + Menu
        menuBar = new VisualElement { name = "menu-bar" };
        menuBar.pickingMode = PickingMode.Position;
        menuBar.style.position = Position.Absolute;
        menuBar.style.top = 10;
        menuBar.style.right = 10;
        menuBar.style.flexDirection = FlexDirection.Row;
        menuBar.style.alignItems = Align.Center;
        root.Add(menuBar);

        // Auto 按钮
        autoBtn = new UnityEngine.UIElements.Button(() => ToggleAutoPlay()) { text = "Auto", name = "vn-auto-btn" };
        autoBtn.focusable = false; // 防止 Space 激活聚焦按钮导致误开 Auto
        autoBtn.RegisterCallback<PointerDownEvent>(evt => { clickedButtonThisFrame = true; evt.StopImmediatePropagation(); });
        autoBtn.RegisterCallback<ClickEvent>(evt => { clickedButtonThisFrame = true; evt.StopImmediatePropagation(); });
        autoBtn.RegisterCallback<PointerUpEvent>(evt => evt.StopImmediatePropagation());
        autoBtn.style.width = 88;
        autoBtn.style.height = 40;
        autoBtn.style.flexShrink = 0;
        autoBtn.style.fontSize = 20;
        autoBtn.style.color = new Color(1f, 1f, 1f, 0.8f);
        autoBtn.style.backgroundColor = new Color(0.12f, 0.08f, 0.05f, 0.85f);
        autoBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
        autoBtn.style.marginRight = 6;
        autoBtn.style.unityFontDefinition = fontDef;
        // 激活态像素图标（Label 子元素，避免 Unicode ▶ 渲染问题）
        autoIcon = new Label();
        autoIcon.style.width = 16;
        autoIcon.style.height = 16;
        autoIcon.style.flexShrink = 0;
        autoIcon.style.marginRight = 6;
        autoIcon.style.display = DisplayStyle.None;
        autoIcon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        autoIcon.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        autoIcon.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
        autoIcon.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
        autoIcon.pickingMode = PickingMode.Ignore;
        autoBtn.Add(autoIcon);
        // 像素风格边框（2px 粗框）
        autoBtn.style.borderTopWidth = 2; autoBtn.style.borderBottomWidth = 2;
        autoBtn.style.borderLeftWidth = 2; autoBtn.style.borderRightWidth = 2;
        autoBtn.style.borderTopColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.25f);
        autoBtn.style.borderBottomColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.25f);
        autoBtn.style.borderLeftColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.25f);
        autoBtn.style.borderRightColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.25f);
        autoBtn.style.borderTopLeftRadius = 4; autoBtn.style.borderTopRightRadius = 4;
        autoBtn.style.borderBottomLeftRadius = 4; autoBtn.style.borderBottomRightRadius = 4;
        AddCursorHover(autoBtn);
        menuBar.Add(autoBtn);

        // Menu 按钮（点击展开/收起子菜单）
        var menuBtn = new UnityEngine.UIElements.Button(() => ToggleMenuExpanded()) { text = "Menu" };
        menuBtn.focusable = false;
        menuBtn.RegisterCallback<PointerDownEvent>(evt => { clickedButtonThisFrame = true; evt.StopImmediatePropagation(); });
        menuBtn.RegisterCallback<ClickEvent>(evt => { clickedButtonThisFrame = true; evt.StopImmediatePropagation(); });
        menuBtn.RegisterCallback<PointerUpEvent>(evt => evt.StopImmediatePropagation());
        menuBtn.style.width = 88;
        menuBtn.style.height = 40;
        menuBtn.style.flexShrink = 0;
        menuBtn.style.fontSize = 20;
        menuBtn.style.color = new Color(1f, 1f, 1f, 0.8f);
        menuBtn.style.backgroundColor = new Color(0.12f, 0.08f, 0.05f, 0.85f);
        menuBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
        menuBtn.style.unityFontDefinition = fontDef;
        // 展开态像素图标（网格点）
        menuIcon = new Label();
        menuIcon.style.width = 16;
        menuIcon.style.height = 16;
        menuIcon.style.flexShrink = 0;
        menuIcon.style.marginRight = 6;
        menuIcon.style.display = DisplayStyle.None;
        menuIcon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        menuIcon.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        menuIcon.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
        menuIcon.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
        menuIcon.pickingMode = PickingMode.Ignore;
        menuBtn.Add(menuIcon);
        menuBtn.style.borderTopWidth = 2; menuBtn.style.borderBottomWidth = 2;
        menuBtn.style.borderLeftWidth = 2; menuBtn.style.borderRightWidth = 2;
        menuBtn.style.borderTopColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.25f);
        menuBtn.style.borderBottomColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.25f);
        menuBtn.style.borderLeftColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.25f);
        menuBtn.style.borderRightColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.25f);
        menuBtn.style.borderTopLeftRadius = 4; menuBtn.style.borderTopRightRadius = 4;
        menuBtn.style.borderBottomLeftRadius = 4; menuBtn.style.borderBottomRightRadius = 4;
        menuBtn.name = "vn-menu-btn";
        AddCursorHover(menuBtn);
        menuBar.Add(menuBtn);
        this.menuBtn = menuBtn;

        // 子菜单（BA 风格展开底板：深棕半透明面板 + 金边 + 内衬，按钮依附于板）
        menuExpandedContainer = new VisualElement { name = "menu-expanded" };
        menuExpandedContainer.style.position = Position.Absolute;
        menuExpandedContainer.style.top = 64;   // Auto/Menu 行下方留一档间距
        menuExpandedContainer.style.right = 10; // 右缘与 Menu 按钮对齐
        menuExpandedContainer.style.flexDirection = FlexDirection.Row;
        menuExpandedContainer.style.alignItems = Align.Center;
        menuExpandedContainer.style.display = DisplayStyle.None;
        // 底板：深棕半透明 + 金色双层描边 + 圆角 + 内边距
        menuExpandedContainer.style.backgroundColor = new Color(0.08f, 0.05f, 0.03f, 0.96f);
        menuExpandedContainer.style.borderTopWidth = 2; menuExpandedContainer.style.borderBottomWidth = 2;
        menuExpandedContainer.style.borderLeftWidth = 2; menuExpandedContainer.style.borderRightWidth = 2;
        menuExpandedContainer.style.borderTopColor = new Color(0.82f, 0.62f, 0.35f, 0.85f);
        menuExpandedContainer.style.borderBottomColor = new Color(0.82f, 0.62f, 0.35f, 0.85f);
        menuExpandedContainer.style.borderLeftColor = new Color(0.82f, 0.62f, 0.35f, 0.85f);
        menuExpandedContainer.style.borderRightColor = new Color(0.82f, 0.62f, 0.35f, 0.85f);
        menuExpandedContainer.style.borderTopRightRadius = 6; menuExpandedContainer.style.borderBottomRightRadius = 6;
        menuExpandedContainer.style.borderTopLeftRadius = 6; menuExpandedContainer.style.borderBottomLeftRadius = 6;
        // 紧凑内边距（框不要太大）
        menuExpandedContainer.style.paddingLeft = 6; menuExpandedContainer.style.paddingRight = 6;
        menuExpandedContainer.style.paddingTop = 6; menuExpandedContainer.style.paddingBottom = 6;
        menuExpandedContainer.pickingMode = PickingMode.Position;
        root.Add(menuExpandedContainer);

        // 书签在姓名旁；信号显示开关仅在设置。Menu 只保留三个操作图标。
        var menuItemDefs = new (string key, string label, Texture2D icon, System.Action action)[]
        {
            ("backlog", "回顾", PixelIconHelper.MenuHamburgerIcon(), () => ToggleBacklog()),
            ("skip", "跳过", PixelIconHelper.SkipFastIcon(), () => RequestSkip()),
            ("exit", "退出", PixelIconHelper.ExitDoorIcon(), () => ShowExitDialog()),
        };

        foreach (var (key, label, icon, itemAction) in menuItemDefs)
        {
            var btn = new UnityEngine.UIElements.Button(() => itemAction()) { name = "vn-" + key + "-btn", tooltip = label };
            // 图标用 Label 背景渲染（避免 Unicode 字形在不同系统字体下的不一致）
            var iconLabel = new Label();
            iconLabel.style.width = 24;
            iconLabel.style.height = 24;
            iconLabel.style.flexShrink = 0;
            iconLabel.pickingMode = PickingMode.Ignore;
            iconLabel.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            iconLabel.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            iconLabel.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            iconLabel.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            iconLabel.style.backgroundImage = new StyleBackground(icon);
            iconLabel.style.unityBackgroundImageTintColor = new Color(1f, 0.86f, 0.59f, 0.95f);
            btn.Add(iconLabel);
            btn.style.flexDirection = FlexDirection.Column;
            // Click 必须停冒泡：否则松开时 Bubble 到 root 会推进下一句（书签/跳过误推进的根因）
            btn.RegisterCallback<PointerDownEvent>(evt =>
            {
                clickedButtonThisFrame = true;
                SuppressNextAdvance();
                evt.StopImmediatePropagation();
            });
            btn.RegisterCallback<ClickEvent>(evt =>
            {
                clickedButtonThisFrame = true;
                SuppressNextAdvance();
                evt.StopImmediatePropagation();
            });
            // 居中图标：去掉 Button 默认 padding，显式 flex 居中（框小、图标大）
            btn.style.width = 40;
            btn.style.height = 40;
            btn.style.paddingLeft = 0; btn.style.paddingRight = 0;
            btn.style.paddingTop = 0; btn.style.paddingBottom = 0;
            btn.style.justifyContent = Justify.Center;
            btn.style.alignItems = Align.Center;
            btn.style.backgroundColor = new Color(0.14f, 0.09f, 0.05f, 0.8f);
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.color = new Color(1f, 0.86f, 0.59f, 0.95f);
            // 每项独立淡金边框（常显）
            btn.style.borderTopWidth = 1; btn.style.borderBottomWidth = 1;
            btn.style.borderLeftWidth = 1; btn.style.borderRightWidth = 1;
            btn.style.borderTopColor = new Color(0.82f, 0.62f, 0.35f, 0.5f);
            btn.style.borderBottomColor = new Color(0.82f, 0.62f, 0.35f, 0.5f);
            btn.style.borderLeftColor = new Color(0.82f, 0.62f, 0.35f, 0.5f);
            btn.style.borderRightColor = new Color(0.82f, 0.62f, 0.35f, 0.5f);
            btn.style.borderTopLeftRadius = 6; btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6; btn.style.borderBottomRightRadius = 6;
            btn.style.marginLeft = 3; btn.style.marginRight = 3;
            btn.RegisterCallback<PointerEnterEvent>(evt =>
            {
                btn.style.backgroundColor = new Color(0.28f, 0.18f, 0.09f, 0.95f);
                btn.style.borderTopColor = new Color(1f, 0.85f, 0.5f, 1f);
                btn.style.borderBottomColor = new Color(1f, 0.85f, 0.5f, 1f);
                btn.style.borderLeftColor = new Color(1f, 0.85f, 0.5f, 1f);
                btn.style.borderRightColor = new Color(1f, 0.85f, 0.5f, 1f);
            });
            btn.RegisterCallback<PointerLeaveEvent>(evt =>
            {
                btn.style.backgroundColor = new Color(0.14f, 0.09f, 0.05f, 0.8f);
                btn.style.borderTopColor = new Color(0.82f, 0.62f, 0.35f, 0.5f);
                btn.style.borderBottomColor = new Color(0.82f, 0.62f, 0.35f, 0.5f);
                btn.style.borderLeftColor = new Color(0.82f, 0.62f, 0.35f, 0.5f);
                btn.style.borderRightColor = new Color(0.82f, 0.62f, 0.35f, 0.5f);
            });
            menuExpandedContainer.Add(btn);
            AddCursorHover(btn);
        }

        UpdateAutoPlayButtonVisual();
        CreateFastForwardBadge(root);
        SetupConfirmDialog(uiDoc);
        SetupExitDialog(uiDoc);
    }

    /// <summary>Shift 倍速指示：右上角小徽标，按住 Shift 时显示。</summary>
    private void CreateFastForwardBadge(VisualElement root)
    {
        fastFwdBadge = new VisualElement { name = "fastfwd-badge" };
        fastFwdBadge.style.position = Position.Absolute;
        fastFwdBadge.style.top = 112;
        fastFwdBadge.style.right = 10;
        fastFwdBadge.style.flexDirection = FlexDirection.Row;
        fastFwdBadge.style.alignItems = Align.Center;
        fastFwdBadge.style.paddingLeft = 8; fastFwdBadge.style.paddingRight = 10;
        fastFwdBadge.style.paddingTop = 4; fastFwdBadge.style.paddingBottom = 4;
        fastFwdBadge.style.backgroundColor = new Color(0.08f, 0.05f, 0.03f, 0.9f);
        fastFwdBadge.style.borderTopWidth = 1; fastFwdBadge.style.borderBottomWidth = 1;
        fastFwdBadge.style.borderLeftWidth = 1; fastFwdBadge.style.borderRightWidth = 1;
        var gold = new Color(1f, 0.78f, 0.4f, 0.9f);
        fastFwdBadge.style.borderTopColor = gold; fastFwdBadge.style.borderBottomColor = gold;
        fastFwdBadge.style.borderLeftColor = gold; fastFwdBadge.style.borderRightColor = gold;
        fastFwdBadge.style.borderTopLeftRadius = 6; fastFwdBadge.style.borderTopRightRadius = 6;
        fastFwdBadge.style.borderBottomLeftRadius = 6; fastFwdBadge.style.borderBottomRightRadius = 6;
        fastFwdBadge.pickingMode = PickingMode.Ignore;
        fastFwdBadge.style.display = DisplayStyle.None;

        var icon = new VNInkIcon(VNArtIcon.Speed);
        icon.style.width = 28;icon.style.height = 28;
        fastFwdBadge.Add(icon);

        var txt = new Label(" ×2");
        txt.style.fontSize = 16;
        txt.style.color = new Color(1f, 0.86f, 0.59f, 1f);
        txt.style.unityFontDefinition = new FontDefinition { font = gameFont };
        txt.pickingMode = PickingMode.Ignore;
        fastFwdBadge.Add(txt);

        root.Add(fastFwdBadge);
    }


    /// <summary>时间/地点标注的居中卡片。</summary>
    private void ShowLocationCard(string text)
    {
        if (locCard == null)
        {
            locCard = new VisualElement { name = "location-card" };
            locCard.style.position = Position.Absolute;
            locCard.style.top = 0; locCard.style.left = 0; locCard.style.right = 0; locCard.style.bottom = 0;
            locCard.style.alignItems = Align.Center;
            locCard.style.justifyContent = Justify.Center;
            locCard.pickingMode = PickingMode.Ignore;
            locCard.style.paddingBottom = 120;   // 整体略高于正中，不压住画面主体

            // 卡体：宽度随内容、上日期下地点两行；整体靠 opacity + 位移过渡出入（不再瞬时显隐）
            locCardBox = new VisualElement();
            locCardBox.style.alignItems = Align.Center;
            locCardBox.style.backgroundColor = new Color(0.06f, 0.04f, 0.02f, 0.82f);
            var gold = new Color(0.8f, 0.62f, 0.35f, 0.85f);
            locCardBox.style.borderTopWidth = locCardBox.style.borderBottomWidth = 1;
            locCardBox.style.borderLeftWidth = locCardBox.style.borderRightWidth = 0;
            locCardBox.style.borderTopColor = locCardBox.style.borderBottomColor = gold;
            locCardBox.style.paddingLeft = 72; locCardBox.style.paddingRight = 72;
            locCardBox.style.paddingTop = 20; locCardBox.style.paddingBottom = 22;
            locCardBox.style.maxWidth = Length.Percent(86);
            locCardBox.style.opacity = 0f;
            locCardBox.style.translate = new Translate(0, 14);
            locCardBox.style.transitionProperty = new StyleList<StylePropertyName>(new System.Collections.Generic.List<StylePropertyName> { new StylePropertyName("opacity"), new StylePropertyName("translate") });
            locCardBox.style.transitionDuration = new StyleList<TimeValue>(new System.Collections.Generic.List<TimeValue> { new TimeValue(0.4f, TimeUnit.Second), new TimeValue(0.4f, TimeUnit.Second) });

            locCardSub = new Label();
            locCardSub.style.fontSize = 22;
            locCardSub.style.color = new Color(0.86f, 0.70f, 0.42f, 0.95f);
            locCardSub.style.letterSpacing = 3;
            locCardSub.style.unityFontDefinition = new FontDefinition { font = gameFont };
            locCardSub.style.unityTextAlign = TextAnchor.MiddleCenter;
            locCardBox.Add(locCardSub);

            var rule = new VisualElement();
            rule.style.height = 1; rule.style.width = 120;
            rule.style.marginTop = 8; rule.style.marginBottom = 10;
            rule.style.backgroundColor = new Color(0.8f, 0.62f, 0.35f, 0.6f);
            rule.name = "loc-rule";
            locCardBox.Add(rule);

            locCardText = new Label();
            locCardText.style.fontSize = 32;
            locCardText.style.color = new Color(1f, 0.92f, 0.74f, 1f);
            locCardText.style.unityFontDefinition = new FontDefinition { font = gameFont };
            locCardText.style.unityTextAlign = TextAnchor.MiddleCenter;
            locCardText.style.whiteSpace = WhiteSpace.Normal;
            locCardBox.Add(locCardText);

            locCard.Add(locCardBox);
            uiDoc.rootVisualElement.Add(locCard);
        }
        // “日期/时段 · 地点 · …”拆成两行：首段作小标题，其余合为主行；只有一段则不画副行与分隔线
        string main = text ?? "", sub = null;
        if (main.Contains(" · "))
        {
            int cut = main.IndexOf(" · ");
            sub = main.Substring(0, cut);
            main = main.Substring(cut + 3);
        }
        locCardSub.text = sub ?? "";
        locCardSub.style.display = sub != null ? DisplayStyle.Flex : DisplayStyle.None;
        locCardBox.Q("loc-rule").style.display = sub != null ? DisplayStyle.Flex : DisplayStyle.None;
        locCardText.text = main;
        locCardShowToken++;
        locCard.style.display = DisplayStyle.Flex;
        // 先让文字走完首次排版/字形生成，再下一帧起淡入——卡顿被藏在过渡起点之下
        locCardBox.style.opacity = 0f;
        locCardBox.style.translate = new Translate(0, 14);
        int showToken = locCardShowToken;
        locCardBox.schedule.Execute(() =>
        {
            if (showToken != locCardShowToken) return;
            locCardBox.style.opacity = 1f;
            locCardBox.style.translate = new Translate(0, 0);
        }).StartingIn(60);
        // 自动隐退：2.2s 后淡出隐藏，并自动推进到下一句（loc 句不占对话框，藏了必须接上）
        locCardAutoAdvance = true;
        if (locCardHideCo != null) StopCoroutine(locCardHideCo);
        locCardHideCo = StartCoroutine(HideLocationCardAfter(2.2f));
    }

    private void HideLocationCard()
    {
        if (locCard == null || locCard.style.display == DisplayStyle.None) return;
        // 淡出后再收起；期间若又被 Show，则 token 不符、保持显示
        int token = ++locCardShowToken;
        locCardBox.style.opacity = 0f;
        locCardBox.style.translate = new Translate(0, -10);
        locCard.schedule.Execute(() =>
        {
            if (token == locCardShowToken) locCard.style.display = DisplayStyle.None;
        }).StartingIn(420);
    }

    /// <summary>日期地点卡自动隐退 + 自动推进（无需点击）。</summary>
    private IEnumerator HideLocationCardAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        HideLocationCard();
        locCardHideCo = null;
        // 若玩家已手动推进则不动；仍停在 loc 句则自动接下一句
        if (locCardAutoAdvance && isScriptRunning && currentScript?.scenes != null &&
            currentSceneIndex >= 0 && currentSceneIndex < currentScript.scenes.Length)
        {
            var scene = currentScript.scenes[currentSceneIndex];
            if (scene.d != null && currentDialogueIndex >= 0 &&
                currentDialogueIndex < scene.d.Length && scene.d[currentDialogueIndex].t == "loc")
            {
                locCardAutoAdvance = false;
                NextDialogue();
            }
        }
        locCardAutoAdvance = false;
    }

    private bool menuExpanded;
    private VisualElement menuExpandedContainer;
    private UnityEngine.UIElements.Button menuBtn;
    private Label autoIcon;
    private Label menuIcon;

    private void ToggleMenuExpanded()
    {
        // 打开菜单：暂停自动协程但不关掉 Auto 模式；关闭时若仍开着则重启
        if (!menuExpanded)
        {
            StopAutoPlay(false);
            menuExpanded = true;
            menuExpandedContainer.style.display = DisplayStyle.Flex;
            UpdateMenuButtonVisual();
        }
        else
        {
            menuExpanded = false;
            menuExpandedContainer.style.display = DisplayStyle.None;
            UpdateMenuButtonVisual();
            if (isAutoPlay && isScriptRunning)
                StartAutoPlayTimer();
        }
    }

    private void UpdateMenuButtonVisual()
    {
        if (menuBtn == null) return;
        if (menuExpanded)
        {
            // 展开：棋盘格暖金底 + 双层金边（不再显示小图标——曾在 M 字处投出杂影）
            menuBtn.style.backgroundImage = new StyleBackground(PixelIconHelper.ActivePattern());
            menuBtn.style.unityBackgroundImageTintColor = Color.white;
            menuBtn.style.backgroundColor = new Color(0.45f, 0.28f, 0.12f, 0.95f);
            menuBtn.style.color = new Color(1f, 0.9f, 0.55f, 1f);
            menuIcon.style.display = DisplayStyle.None;
            SetGoldBorder(menuBtn, 2, new Color(1f, 0.8f, 0.4f, 0.9f), new Color(1f, 0.9f, 0.6f, 0.45f));
        }
        else
        {
            menuBtn.style.backgroundImage = null;
            menuBtn.style.backgroundColor = new Color(0.12f, 0.08f, 0.05f, 0.85f);
            menuBtn.style.color = new Color(1f, 1f, 1f, 0.8f);
            menuIcon.style.display = DisplayStyle.None;
            SetGoldBorder(menuBtn, 2, new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.25f), new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.1f));
        }
    }

    private void CloseMenuExpanded()
    {
        if (menuExpanded)
        {
            menuExpanded = false;
            menuExpandedContainer.style.display = DisplayStyle.None;
            UpdateMenuButtonVisual();
        }
    }


    /// <summary>
    /// 跳过入口（菜单双箭头）：
    /// Day0 前（序章01 或未拿 0721）→ 10 题答题（≥7 才可跳到 prologue_02）；
    /// 之后 → Summary 确认弹窗（与退出同壳）。
    /// </summary>
    private void RequestSkip()
    {
        if (ReadingInWorld) return;
        CloseMenuExpanded();
        if (dialogueBox != null && dialogueBox.IsTyping())
            dialogueBox.SkipTyping();

        if (NeedsQuizForSkip())
        {
            if (prologueQuiz == null)
            {
                Debug.LogError("[VN] prologueQuiz is null — cannot open quiz");
                return;
            }
            if (!prologueQuiz.IsOpen)
            {
                prologueQuiz.Show(passed =>
                {
                    if (passed)
                    {
                        PlayerPrefs.SetInt("VN_Got0721", 1);
                        PlayerPrefs.Save();
                        JumpToDay0();
                    }
                });
            }
            return;
        }

        // Day0 后：Summary 跳过确认
        ShowConfirmDialog();
    }

    /// <summary>序章01 永远算 Day0 前（必答题）；其余看 VN_Got0721。</summary>
    private bool NeedsQuizForSkip()
    {
        if (!string.IsNullOrEmpty(currentScriptName) && currentScriptName.StartsWith("prologue_01"))
            return true;
        return PlayerPrefs.GetInt("VN_Got0721", 0) != 1;
    }

    public static bool HasPassedDay0Gate()
    {
        return !NeedsQuizForSkipStatic();
    }

    public static bool NeedsQuizForSkipStatic()
    {
        // static 路径用于跨 UI 检查答题闸门状态
        return PlayerPrefs.GetInt("VN_Got0721", 0) != 1;
    }

    /// <summary>答题通过：停当前脚本，跳到 Day0（prologue_02）起点。</summary>
    private void JumpToDay0()
    {
        StopAutoPlay();
        HideOptions();
        if (confirmDialog != null)
            confirmDialog.style.display = DisplayStyle.None;
        vnBacklog?.Clear();
        StartScript("prologue_02_day0");
    }


    private void ShowBookmarkToast()
    {
        if (bookmarkToast == null)
        {
            bookmarkToast = new Label("已添加书签");
            bookmarkToast.style.position = Position.Absolute;
            bookmarkToast.style.top = 60;
            bookmarkToast.style.left = 0; bookmarkToast.style.right = 0;
            bookmarkToast.style.fontSize = 20;
            bookmarkToast.style.color = new Color(1f, 0.85f, 0.5f, 1f);
            bookmarkToast.style.unityTextAlign = TextAnchor.MiddleCenter;
            bookmarkToast.style.unityFontDefinition = new FontDefinition { font = gameFont };
            bookmarkToast.pickingMode = PickingMode.Ignore;
            uiDoc.rootVisualElement.Add(bookmarkToast);
        }
        bookmarkToast.style.display = DisplayStyle.Flex;
        if (bookmarkToastCoroutine != null) StopCoroutine(bookmarkToastCoroutine);
        bookmarkToastCoroutine = StartCoroutine(HideBookmarkToastDelayed());
    }

    private System.Collections.IEnumerator HideBookmarkToastDelayed()
    {
        yield return new UnityEngine.WaitForSeconds(1.5f);
        if (bookmarkToast != null) bookmarkToast.style.display = DisplayStyle.None;
    }

    // ———— 音乐 Toast（左上角显示歌曲名，悬停后消失） ————
    private void ShowMusicToast(string songName)
    {
        if (musicToast == null)
        {
            musicToast = new Label("");
            musicToast.style.position = Position.Absolute;
            musicToast.style.top = 50;
            musicToast.style.left = 82;
            musicToast.style.maxWidth = 300;
            musicToast.style.fontSize = 16;
            musicToast.style.color = new Color(1f, 0.92f, 0.78f, 0.9f);
            musicToast.style.unityTextAlign = TextAnchor.MiddleLeft;
            musicToast.style.unityFontDefinition = new FontDefinition { font = gameFont };
            musicToast.pickingMode = PickingMode.Ignore;
            musicToast.style.display = DisplayStyle.None;
            uiDoc.rootVisualElement.Add(musicToast);
        }
        // 显示歌曲名（从 BGM 名映射到可读名称）
        string displayName = MapBGMDisplayName(songName);
        musicToast.text = "♪ " + displayName;
        musicToast.style.display = DisplayStyle.Flex;
        if (musicToastCoroutine != null) StopCoroutine(musicToastCoroutine);
        musicToastCoroutine = StartCoroutine(HideMusicToastDelayed());
    }

    private System.Collections.IEnumerator HideMusicToastDelayed()
    {
        yield return new UnityEngine.WaitForSeconds(3f);
        if (musicToast != null) musicToast.style.display = DisplayStyle.None;
    }


    private void SetupConfirmDialog(UIDocument uiDoc)
    {
        var root = uiDoc.rootVisualElement;
        var fontDef = new FontDefinition { font = gameFont };

        confirmDialog = DialogStyle.CreateOverlay(fontDef);
        confirmDialog.name = "confirm-dialog";
        root.Add(confirmDialog);

        // 版式对齐参考图（BA Summary 弹窗）：大盒 + 大标题金线 + 右上✕ + 话名副标题 + 浅色内容框 + 问题行 + 两大按钮
        var dialogBox = DialogStyle.CreateBox(640);
        dialogBox.style.paddingTop = 40;
        dialogBox.style.paddingBottom = 36;
        dialogBox.style.position = Position.Relative;
        confirmDialog.Add(dialogBox);

        var title = DialogStyle.CreateTitle("跳过剧情？", fontDef);
        title.style.fontSize = 34;
        title.style.marginBottom = 2;
        dialogBox.Add(title);
        dialogBox.Add(DialogStyle.CreateUnderline());

        // 右上角 ✕（=取消）
        var closeX = new Label("✕");
        closeX.pickingMode = PickingMode.Position;
        closeX.style.position = Position.Absolute;
        closeX.style.top = 14; closeX.style.right = 18;
        closeX.style.fontSize = 24;
        closeX.style.color = new Color(1f, 1f, 1f, 0.7f);
        closeX.style.unityFontDefinition = fontDef;
        closeX.RegisterCallback<PointerDownEvent>(e =>
        {
            clickedButtonThisFrame = true;
            SuppressNextAdvance();
            e.StopImmediatePropagation();
            confirmDialog.style.display = DisplayStyle.None;
        });
        dialogBox.Add(closeX);

        // 话名副标题（动态填充）
        var epHead = new Label();
        epHead.name = "confirm-eptitle";
        epHead.style.fontSize = 22;
        epHead.style.color = new Color(1f, 1f, 1f, 0.95f);
        epHead.style.unityFontStyleAndWeight = FontStyle.Bold;
        epHead.style.unityFontDefinition = fontDef;
        epHead.style.unityTextAlign = TextAnchor.MiddleCenter;
        epHead.style.marginBottom = 14;
        dialogBox.Add(epHead);

        // 进度总结内容框（跳过专用；退出无此框）
        var summary = new Label();
        summary.name = "confirm-summary";
        summary.style.fontSize = 17;
        summary.style.color = new Color(1f, 1f, 1f, 0.7f);
        summary.style.unityFontDefinition = fontDef;
        summary.style.whiteSpace = WhiteSpace.Normal;
        summary.style.unityTextAlign = TextAnchor.UpperLeft;
        summary.style.paddingLeft = 20; summary.style.paddingRight = 20;
        summary.style.paddingTop = 16; summary.style.paddingBottom = 16;
        summary.style.backgroundColor = new Color(1f, 1f, 1f, 0.07f);
        summary.style.borderTopWidth = 1; summary.style.borderBottomWidth = 1;
        summary.style.borderLeftWidth = 1; summary.style.borderRightWidth = 1;
        var sumB = new Color(0.8f, 0.62f, 0.35f, 0.35f);
        summary.style.borderTopColor = sumB; summary.style.borderBottomColor = sumB;
        summary.style.borderLeftColor = sumB; summary.style.borderRightColor = sumB;
        summary.style.borderTopLeftRadius = 10; summary.style.borderTopRightRadius = 10;
        summary.style.borderBottomLeftRadius = 10; summary.style.borderBottomRightRadius = 10;
        summary.style.minHeight = 110;
        summary.style.alignSelf = Align.Stretch;
        summary.style.marginBottom = 20;
        dialogBox.Add(summary);

        var desc = DialogStyle.CreateBody("跳过后将返回桌面，可从书签继续。\n确认跳过？", fontDef);
        desc.style.fontSize = 18;
        desc.style.marginBottom = 28;
        dialogBox.Add(desc);

        var (cancelBtn, primaryBtn) = DialogStyle.AddButtonRow(dialogBox, fontDef, "取消", "确认跳过",
            () => { clickedButtonThisFrame = true; confirmDialog.style.display = DisplayStyle.None; },
            () => { clickedButtonThisFrame = true; confirmDialog.style.display = DisplayStyle.None; ReturnToTitle(); });
        foreach (var b in new[] { cancelBtn, primaryBtn })
        {
            b.style.width = 190;
            b.style.height = 58;
            b.style.fontSize = 20;
        }
    }

    /// <summary>
    /// 退出确认：取消 / 退出剧情（自动存书签回桌面）/ 退出游戏。
    /// 与跳过确认共用 DialogStyle 壳；退出无总结框。
    /// </summary>
    private void SetupExitDialog(UIDocument uiDoc)
    {
        var root = uiDoc.rootVisualElement;
        var fontDef = new FontDefinition { font = gameFont };

        exitDialog = DialogStyle.CreateOverlay(fontDef);
        exitDialog.name = "exit-dialog";
        exitDialog.RegisterCallback<PointerDownEvent>(e => { e.StopImmediatePropagation(); SuppressNextAdvance(); });
        exitDialog.RegisterCallback<ClickEvent>(e => { e.StopImmediatePropagation(); SuppressNextAdvance(); });
        root.Add(exitDialog);

        var box = DialogStyle.CreateBox(480);
        exitDialog.Add(box);

        box.Add(DialogStyle.CreateTitle("退出", fontDef));
        box.Add(DialogStyle.CreateUnderline());

        var ask = DialogStyle.CreateBody("退出剧情将自动保存当前进度书签。", fontDef);
        ask.name = "vn-exit-body";
        ask.style.marginBottom = 24;
        box.Add(ask);

        // 三键一行，同高同边框（取消 / 退出剧情 / 退出游戏）
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.justifyContent = Justify.Center;
        row.style.alignItems = Align.Center;
        box.Add(row);

        void ExitBtn(string text, Color bg, Color fg, System.Action act, float mr)
        {
            var b = DialogStyle.MakeButton(text, bg, fg, fontDef, act);
            b.style.width = 120;
            b.style.height = 44;
            b.style.fontSize = 15;
            // 强制金边，避免 Unity 默认白边
            b.style.borderTopColor = DialogStyle.GoldBorder;
            b.style.borderBottomColor = DialogStyle.GoldBorder;
            b.style.borderLeftColor = DialogStyle.GoldBorder;
            b.style.borderRightColor = DialogStyle.GoldBorder;
            if (mr > 0) b.style.marginRight = mr;
            row.Add(b);
        }

        ExitBtn("取消", DialogStyle.CancelBg, DialogStyle.CancelFg,
            () => { clickedButtonThisFrame = true; exitDialog.style.display = DisplayStyle.None; }, 12);
        ExitBtn("退出剧情", DialogStyle.PrimaryBg, DialogStyle.PrimaryFg,
            () => { clickedButtonThisFrame = true; exitDialog.style.display = DisplayStyle.None; StartCoroutine(ExitStoryNextFrame()); }, 12);
        ExitBtn("退出游戏", new Color(0.35f, 0.16f, 0.12f, 0.95f), new Color(1f, 0.75f, 0.6f, 0.95f),
            () => { clickedButtonThisFrame = true; ExitGame(); }, 0);
    }

    private void ShowExitDialog()
    {
        CloseMenuExpanded();
        if (exitDialog != null)
        {
            var ask = exitDialog.Q<Label>("vn-exit-body");
            if (ask != null) ask.text = operationsEpisode != null
                ? "返回运营后，可以重新阅读这条来讯。"
                : worldBookmark != null ? "结束回看，回到原来的平板页面。" : "退出剧情将自动保存当前进度书签。";
            exitDialog.style.display = DisplayStyle.Flex;
        }
    }

    /// <summary>退出剧情：先写自动书签，再走 ReturnToTitle（回平板桌面）。</summary>
    private void ExitStoryWithBookmark()
    {
        AutoBookmarkTrack(); // 覆盖当前进度书签
        ReturnToTitle();
    }

    /// <summary>退出剧情挪出点击事件栈再执行——清理与建平板拆到不同帧，避开同帧 panel 竞态（native 崩根因）。</summary>
    private IEnumerator ExitStoryNextFrame()
    {
        if (ReadingInWorld)
        {
            yield return null;
            FinishOperationsEpisode(false);
            yield break;
        }
        try { AutoBookmarkTrack(); }
        catch (System.Exception ex) { TraceLog.L("[VN] ExitStory bookmark failed: " + ex); }
        yield return null;
        yield return null;
        TraceLog.L("[VN] ExitStory: cleanup phase");
        try { CleanupForTablet(); }
        catch (System.Exception ex) { TraceLog.L("[VN] CleanupForTablet failed: " + ex); }
        yield return null;
        yield return null; // 关键：让 VN 的 UIDocument 隐藏完全 settle，再创建平板 panel
        TraceLog.L("[VN] ExitStory: show-tablet phase");
        try { ShowTablet(); }
        catch (System.Exception ex) { TraceLog.L("[VN] ShowTablet failed: " + ex); }
        TraceLog.L("[VN] ExitStory: all done");
    }

    /// <summary>回平板第一步：清 VN 运行态并隐藏 VN UI（不动 GameMainUI）。</summary>
    private void CleanupForTablet(bool letVocalBgmFinish = false)
    {
        Debug.Log("[VN] ReturnToTitle step: cleanup-start");
        ClearJumpUndo();
        StopAutoPlay();
        isScriptRunning = false;
        currentScript = null;
        currentScriptName = null;
        variables.Clear();
        HideOptions();
        vnBacklog?.Clear();
        saveLoadUI?.ClosePanel();
        dialogueBox?.Hide();
        HideCgScreen();
        HideBootScreen();
        characterSpriteManager?.ClearAll();
        if (letVocalBgmFinish && VNAudioManager.Instance != null && VNAudioManager.Instance.IsCurrentVocalBgm)
            VNAudioManager.Instance.LetCurrentBgmFinishNaturally();
        else
            VNAudioManager.Instance?.StopBGM();
        if (confirmDialog != null) confirmDialog.style.display = DisplayStyle.None;
        if (exitDialog != null) exitDialog.style.display = DisplayStyle.None;
        BookmarkManager.FlushPendingSaves();
        PlayerPrefs.SetInt("VN_AutoLoad", 0);
        if (PlayerPrefs.GetInt("VN_FromGameMain", 0) == 1)
            PlayerPrefs.SetInt("VN_FromGameMain", 0);
        PlayerPrefs.Save();
        Debug.Log("[VN] ReturnToTitle step: hide-vn-ui");
        // 旧图鉴界面（TitleArchiveUI）已删除，这里不再有需要隐藏的图鉴；保留日志步骤名以便对照旧日志
        Debug.Log("[VN] ReturnToTitle step: archive-ok");
        Debug.Log("[VN] ReturnToTitle step: mainstory-ok");
        try
        {
            if (uiDoc != null)
                uiDoc.rootVisualElement.style.display = DisplayStyle.None;
        }
        catch (System.Exception ex) { Debug.LogError("[VN] vn root hide failed: " + ex); }
        Debug.Log("[VN] ReturnToTitle step: cleanup-done");
    }

    /// <summary>回平板第二步：显示平板桌面（GameMainUI 首次会同步 Init，native 崩点已布日志）。</summary>
    private void ShowTablet()
    {
        TraceLog.L("[VN] ReturnToTitle step: show-game-main");
        GameMainUI.Show();
        TraceLog.L("[VN] ReturnToTitle step: done");
    }

    private void ReturnToTitle()
    {
        if (ReadingInWorld)
        {
            FinishOperationsEpisode(false);
            return;
        }
        CleanupForTablet();
        ShowTablet();
    }

    private void ExitGame()
    {
        BookmarkManager.FlushPendingSaves();
        StopAutoPlay();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>隐藏全部 VN UI（保留背景与立绘），截图式纯净画面。</summary>
    private void HideVNUI()
    {
        if (uiHidden || uiDoc == null) return;
        uiHidden = true;
        hiddenUiSnapshots.Clear();

        foreach (var child in new List<VisualElement>(uiDoc.rootVisualElement.Children()))
        {
            // 背景容器保留（纯背景版立绘仍显示）
            if (child.name == "vn-background-container") continue;
            // 人物立绘容器保留（右键只藏 UI，不动立绘）
            if (child.name == "character-container") continue;
            // 菜单展开容器也隐藏
            hiddenUiSnapshots[child] = child.style.display;
            child.style.display = DisplayStyle.None;
        }
        // 关闭展开的子菜单
        menuExpanded = false;
        if (menuExpandedContainer != null)
            menuExpandedContainer.style.display = DisplayStyle.None;
    }

    /// <summary>恢复被隐藏的 VN UI。</summary>
    private void RestoreVNUI()
    {
        if (!uiHidden || uiDoc == null) return;
        uiHidden = false;

        foreach (var kv in hiddenUiSnapshots)
        {
            if (kv.Key == null) continue;
            kv.Key.style.display = kv.Value;
        }
        hiddenUiSnapshots.Clear();
    }

    private void ShowConfirmDialog()
    {
        CloseMenuExpanded();
        // Day0 前不弹标准确认——先答题
        if (NeedsQuizForSkip())
        {
            if (prologueQuiz == null || !prologueQuiz.IsOpen)
                RequestSkip();
            return;
        }
        FillDialogSummary(confirmDialog, "confirm-summary");
        if (confirmDialog != null)
            confirmDialog.style.display = DisplayStyle.Flex;
    }

    /// <summary>写入副标题（第N话 · 标题）与内容框（当前台词预览），跳过确认专用。</summary>
    private void FillDialogSummary(VisualElement dialog, string summaryName)
    {
        if (dialog == null) return;
        var epHead = dialog.Q<Label>("confirm-eptitle");
        var sum = dialog.Q<Label>(summaryName);
        if (sum == null) return;
        if (currentScript != null && !string.IsNullOrEmpty(currentScriptName))
        {
            int ep = GetEpisodeNumber(currentScriptName);
            string title = GetEpisodeTitle(currentScriptName);
            if (epHead != null) epHead.text = "第" + ep + "话 · " + title;
            string preview = "";
            if (currentSceneIndex >= 0 && currentSceneIndex < currentScript.scenes.Length)
            {
                var scene = currentScript.scenes[currentSceneIndex];
                if (currentDialogueIndex >= 0 && currentDialogueIndex < scene.d.Length)
                    preview = scene.d[currentDialogueIndex].text ?? "";
            }
            if (string.IsNullOrEmpty(preview)) preview = "（本幕暂无台词）";
            if (preview.Length > 80) preview = preview.Substring(0, 80) + "…";
            sum.text = preview;
        }
        else
        {
            if (epHead != null) epHead.text = "";
            sum.text = "未在剧情中。";
        }
    }

    private void ToggleBacklog()
    {
        if (vnBacklog.IsOpen)
        {
            vnBacklog.ToggleBacklog();
            menuBar.style.display = DisplayStyle.Flex;
        }
        else
        {
            CloseAllPanels();
            menuBar.style.display = DisplayStyle.None;
            vnBacklog.ToggleBacklog();
        }
    }

    private void CloseAllPanels()
    {
        if (vnBacklog != null && vnBacklog.IsOpen)
            vnBacklog.ToggleBacklog();
        if (saveLoadUI != null && saveLoadUI.IsOpen)
            saveLoadUI.ClosePanel();
        CloseMenuExpanded();
        menuBar.style.display = DisplayStyle.Flex;
    }


    private bool uiHidden;
    private readonly Dictionary<VisualElement, StyleEnum<DisplayStyle>> hiddenUiSnapshots = new Dictionary<VisualElement, StyleEnum<DisplayStyle>>();

    /// <summary>进 VN 1 秒后预热平板（隐藏态）：把 GameMainUI 重型构建挪出退出关键路径（退出卡死根治）。</summary>
    private System.Collections.IEnumerator PreloadTabletSoon()
    {
        yield return new WaitForSecondsRealtime(1f);
        GameMainUI.Preload();
    }


    private bool openingLogoShown;
    private bool openingLogoActive; // 分镜进行中：强制播放，挡住一切输入

    /// <summary>
    /// 正式进入序章前：全屏分镜（Logo 图 → 金标题+金线 → 制作信息），逐条淡入淡出。
    /// 暖深棕底，非 BA 冷蓝；任意点击跳过整段。
    /// </summary>
    private void ShowOpeningLogo(System.Action onDone)
    {
        if (uiDoc == null) { onDone?.Invoke(); return; }
        openingLogoActive = true;
        var root = uiDoc.rootVisualElement;
        var overlay = new VisualElement { name = "opening-logo" };
        overlay.style.position = Position.Absolute;
        overlay.style.top = 0; overlay.style.left = 0;
        overlay.style.right = 0; overlay.style.bottom = 0;
        // 暖深棕近黑（本作）
        overlay.style.backgroundColor = new Color(0.039f, 0.027f, 0.02f, 1f);
        overlay.style.alignItems = Align.Center;
        overlay.style.justifyContent = Justify.Center;
        overlay.pickingMode = PickingMode.Position;
        root.Add(overlay);
        overlay.style.opacity = 0f; // 显式初始化：开场黑幕从无到有淡入（也保证 opacity.value 恒可读）

        var fontDef = new FontDefinition { font = gameFont };
        bool finished = false;
        Coroutine running = null;

        void FinishAll()
        {
            if (finished) return;
            finished = true;
            // openingLogoActive 保持 true 直到淡出结束——淡出期间同样屏蔽一切输入
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(FadeOutAndFinish(overlay, onDone));
        }
        // 强制播放：不注册点击/按键跳过，全程播完自动进入

        // 分镜舞台：始终居中同一槽位，内容逐条换
        var stage = new VisualElement();
        stage.style.alignItems = Align.Center;
        stage.style.justifyContent = Justify.Center;
        stage.style.opacity = 0f;
        stage.pickingMode = PickingMode.Ignore;
        overlay.Add(stage);

        running = StartCoroutine(OpeningLogoSequence(overlay, stage, fontDef, FinishAll));
    }

    private IEnumerator OpeningLogoSequence(VisualElement overlay, VisualElement stage, FontDefinition fontDef, System.Action done)
    {
        // —— 分镜 0：黑幕整体淡入（从上一画面平滑切入，不再硬切）——
        yield return FadeElement(overlay, 0f, 1f, 0.45f);

        // —— 分镜 1：Logo 图（有图则跳过文字标题镜）——
        stage.Clear();
        // 资源按 Sprite 导入（textureType=8），与 LoginManager 一致先 Load<Sprite>
        var logoSprite = Resources.Load<Sprite>("UI/Login/title_logo");
        Texture2D logoTex = logoSprite != null ? logoSprite.texture : Resources.Load<Texture2D>("UI/Login/title_logo");
        if (logoTex != null)
        {
            var logo = new VisualElement();
            logo.style.backgroundImage = new StyleBackground(Background.FromTexture2D(logoTex));
            // 源图 1280x720，居中偏上、留呼吸空间
            logo.style.width = 640;
            logo.style.height = 360;
            logo.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            logo.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            logo.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            logo.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            logo.pickingMode = PickingMode.Ignore;
            stage.Add(logo);

            yield return FadeStage(stage, 0f, 1f, 0.7f);
            yield return new WaitForSecondsRealtime(1.4f);
            yield return FadeStage(stage, 1f, 0f, 0.55f);
            // 有 logo：不再播「金标题」文字镜
        }
        else
        {
            // 无图：直接进金标题 + 金线
            yield return FadeStage(stage, 0f, 1f, 0.4f);
            yield return FadeStage(stage, 1f, 0f, 0.3f);

            stage.Clear();
            var title = new Label("铁路复兴：沙能冲击");
            title.style.fontSize = 52;
            title.style.color = new Color(1f, 0.88f, 0.62f, 1f);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.unityFontDefinition = fontDef;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.pickingMode = PickingMode.Ignore;
            stage.Add(title);

            var gold = new VisualElement();
            gold.style.width = 220;
            gold.style.height = 3;
            gold.style.backgroundColor = new Color(1f, 0.78f, 0.4f, 0.95f);
            gold.style.marginTop = 16;
            gold.pickingMode = PickingMode.Ignore;
            stage.Add(gold);

            yield return FadeStage(stage, 0f, 1f, 0.65f);
            yield return new WaitForSecondsRealtime(1.3f);
            yield return FadeStage(stage, 1f, 0f, 0.55f);
        }

        // —— 制作信息（强制播完，自动进入剧情）——
        stage.Clear();
        var credit = new Label("由 NMDX0721 开发\nRailway Renaissance: Sand Energy Impact");
        credit.style.fontSize = 30;
        credit.style.color = new Color(1f, 1f, 1f, 0.6f);
        credit.style.unityFontDefinition = fontDef;
        credit.style.unityTextAlign = TextAnchor.MiddleCenter;
        credit.style.whiteSpace = WhiteSpace.Normal;
        credit.pickingMode = PickingMode.Ignore;
        stage.Add(credit);

        yield return FadeStage(stage, 0f, 1f, 0.65f);
        yield return new WaitForSecondsRealtime(1.6f);

        done?.Invoke();
    }

    private IEnumerator FadeStage(VisualElement stage, float from, float to, float dur)
    {
        yield return FadeElement(stage, from, to, dur);
    }

    /// <summary>开场 overlay 整体淡出后移除（分镜/credit 退场统一走这里）。</summary>
    private IEnumerator FadeOutAndFinish(VisualElement overlay, System.Action onDone)
    {
        // overlay 已在创建时显式初始化 opacity（=0），此后一直由 FadeElement 维护，.value 恒为当前值
        yield return FadeElement(overlay, overlay.style.opacity.value, 0f, 0.45f);
        overlay.RemoveFromHierarchy();
        openingLogoActive = false;
        // 吞掉跨越开场按住的空格等：置为「已按住」，用户松开后重新按下才推进对话
        spaceHeld = true;
        spaceSpeedActive = false;
        onDone?.Invoke();
    }

    private IEnumerator FadeElement(VisualElement el, float from, float to, float dur)
    {
        if (el == null) yield break;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float a = Mathf.Lerp(from, to, Mathf.Clamp01(t / dur));
            el.style.opacity = a;
            yield return null;
        }
        el.style.opacity = to;
    }


    /// <summary>话标题卡：黑底 + 话数 + 标题，2秒后淡出。</summary>
    private void ShowEpisodeTitleCard(string scriptName, System.Action onDone)
    {
        if (uiDoc == null) { onDone?.Invoke(); return; }
        var root = uiDoc.rootVisualElement;
        var overlay = new VisualElement { name = "episode-title-card" };
        overlay.style.position = Position.Absolute;
        overlay.style.top = 0; overlay.style.left = 0;
        overlay.style.right = 0; overlay.style.bottom = 0;
        overlay.style.backgroundColor = new Color(0, 0, 0, 0.92f);
        overlay.style.alignItems = Align.Center;
        overlay.style.justifyContent = Justify.Center;
        overlay.pickingMode = PickingMode.Position;
        root.Add(overlay);

        // BA风格标题条：半透明浅色带
        var band = new VisualElement();
        band.style.width = new Length(80, LengthUnit.Percent);
        band.style.paddingTop = 30; band.style.paddingBottom = 30;
        band.style.alignItems = Align.Center;
        band.style.backgroundColor = new Color(1f, 1f, 1f, 0.08f);
        overlay.Add(band);

        int epNum = GetEpisodeNumber(scriptName);
        string epTitle = GetEpisodeTitle(scriptName);

        var numLabel = new Label(operationsEpisode == null ? "第" + epNum + "话" : $"运营第 {operationsEpisode.Day} 天");
        numLabel.style.fontSize = 18;
        numLabel.style.color = new Color(1f, 0.78f, 0.4f, 0.8f);
        numLabel.style.unityFontDefinition = new FontDefinition { font = gameFont };
        numLabel.style.marginBottom = 8;
        band.Add(numLabel);

        var titleLabel = new Label(epTitle);
        titleLabel.style.fontSize = 32;
        titleLabel.style.color = new Color(1f, 0.95f, 0.88f, 1f);
        titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
        titleLabel.style.unityFontDefinition = new FontDefinition { font = gameFont };
        band.Add(titleLabel);

        // 强制播放：不注册点击跳过（同开场策略），期间 episodeCardActive 屏蔽一切输入
        episodeCardActive = true;

        // 2秒后自动消失
        StartCoroutine(FadeOutTitleCard(overlay, 2f, () =>
        {
            overlay.RemoveFromHierarchy();
            episodeCardActive = false;
            // 吞掉跨卡按住的空格：置为已按住，松开重按才推进
            spaceHeld = true;
            spaceSpeedActive = false;
            onDone?.Invoke();
        }));
    }

    private IEnumerator FadeOutTitleCard(VisualElement el, float delay, System.Action onDone)
    {
        yield return new WaitForSeconds(delay);
        // 简单淡出：0.5秒
        float t = 0;
        while (t < 0.5f)
        {
            t += Time.deltaTime;
            float a = 1f - (t / 0.5f);
            el.style.backgroundColor = new Color(0, 0, 0, 0.92f * a);
            yield return null;
        }
        onDone?.Invoke();
    }


    private void ShowOptions(OptionData[] options, string prompt = null)
    {
        if (optionsContainer == null || options == null) return;
        optionsContainer.Clear();
        if (optionsOverlay != null) optionsOverlay.style.display = DisplayStyle.Flex;
        optionsContainer.style.display = DisplayStyle.Flex;
        dialogueBox?.Hide();
        StopAutoPlay();

        if (!string.IsNullOrWhiteSpace(prompt))
        {
            var caption = new Label(prompt) { name = "choice-prompt" };
            caption.style.width = Length.Percent(92);
            caption.style.maxWidth = 700;
            caption.style.fontSize = 24;
            caption.style.color = new Color(1f, 0.95f, 0.85f, 1f);
            caption.style.whiteSpace = WhiteSpace.Normal;
            caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            caption.style.marginBottom = 20;
            caption.pickingMode = PickingMode.Ignore;
            if (gameFont != null) caption.style.unityFontDefinition = new FontDefinition { font = gameFont };
            optionsContainer.Add(caption);
        }

        foreach (var opt in options)
        {
            if (!EvaluateCondition(opt.condition)) continue;

            var optCopy = opt;
            var btn = new UnityEngine.UIElements.Button(() =>
            {
                SelectOption(optCopy);
            })
            { text = VNLocalization.Resolve(currentScript.id,
                VNLocalization.Key(currentScript.id, currentSceneIndex, currentDialogueIndex, currentScript.scenes[currentSceneIndex].d[currentDialogueIndex])
                + "/option-" + System.Array.IndexOf(options, opt), opt.text).PrimaryText };
            if (!OperationsStory.CanSelect(operationsEpisode, opt))
            {
                btn.SetEnabled(false);
                btn.tooltip = "当前资金不足，无法安排宣传。";
            }
            // 纯代码绘制：不用图片素材/不用 USS 类（用户要求）
            btn.pickingMode = PickingMode.Position;
            AddCursorHover(btn);
            btn.style.width = Length.Percent(92);
            btn.style.maxWidth = 700;
            btn.style.height = new Length(76, LengthUnit.Pixel);
            btn.style.marginBottom = new Length(16, LengthUnit.Pixel);
            btn.style.fontSize = 32;
            btn.style.color = new Color(1f, 0.95f, 0.85f, 1f);
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.unityTextOutlineWidth = 0;
            btn.style.unityTextOutlineColor = new Color(0.15f, 0.08f, 0.05f, 0.9f);
            // 深棕底 + 金色边框（像素风单选卡）
            btn.style.backgroundColor = new Color(0.14f, 0.09f, 0.05f, 0.94f);
            btn.style.borderTopWidth = 2; btn.style.borderBottomWidth = 2;
            btn.style.borderLeftWidth = 2; btn.style.borderRightWidth = 2;
            btn.style.borderTopColor = new Color(0.82f, 0.62f, 0.35f, 0.7f);
            btn.style.borderBottomColor = new Color(0.82f, 0.62f, 0.35f, 0.7f);
            btn.style.borderLeftColor = new Color(0.82f, 0.62f, 0.35f, 0.7f);
            btn.style.borderRightColor = new Color(0.82f, 0.62f, 0.35f, 0.7f);
            btn.style.borderTopLeftRadius = 6; btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6; btn.style.borderBottomRightRadius = 6;
            // hover 反馈
            btn.RegisterCallback<PointerEnterEvent>(evt =>
            {
                btn.style.backgroundColor = new Color(0.26f, 0.17f, 0.09f, 0.98f);
                btn.style.borderTopColor = new Color(1f, 0.85f, 0.5f, 1f);
                btn.style.borderBottomColor = new Color(1f, 0.85f, 0.5f, 1f);
                btn.style.borderLeftColor = new Color(1f, 0.85f, 0.5f, 1f);
                btn.style.borderRightColor = new Color(1f, 0.85f, 0.5f, 1f);
            });
            btn.RegisterCallback<PointerLeaveEvent>(evt =>
            {
                btn.style.backgroundColor = new Color(0.14f, 0.09f, 0.05f, 0.94f);
                btn.style.borderTopColor = new Color(0.82f, 0.62f, 0.35f, 0.7f);
                btn.style.borderBottomColor = new Color(0.82f, 0.62f, 0.35f, 0.7f);
                btn.style.borderLeftColor = new Color(0.82f, 0.62f, 0.35f, 0.7f);
                btn.style.borderRightColor = new Color(0.82f, 0.62f, 0.35f, 0.7f);
            });
            if (gameFont != null)
                btn.style.unityFontDefinition = new FontDefinition { font = gameFont };
            optionsContainer.Add(btn);
        }
        GetComponent<VNViewportLayout>()?.Refresh();
    }

    private void HideOptions()
    {
        if (optionsOverlay != null) optionsOverlay.style.display = DisplayStyle.None;
        if (optionsContainer != null) optionsContainer.style.display = DisplayStyle.None;
    }


    private void ShowBootScreen(string text, string speaker)
    {
        if (bootScreen == null)
        {
            var root = uiDoc.rootVisualElement;
            bootScreen = new VisualElement { name = "boot-screen" };
            bootScreen.style.position = Position.Absolute;
            bootScreen.style.top = 0; bootScreen.style.left = 0;
            bootScreen.style.right = 0; bootScreen.style.bottom = 0;
            bootScreen.style.alignItems = Align.Center;
            bootScreen.style.justifyContent = Justify.Center;
            bootScreen.style.backgroundColor = new Color(0, 0, 0, 0.85f);
            bootScreen.pickingMode = PickingMode.Position;
            bootScreen.RegisterCallback<ClickEvent>(e =>
            {
                HideBootScreen();
                NextDialogue();
            });
            root.Add(bootScreen);
        }
        bootScreen.Clear();

        var container = new VisualElement();
        container.style.alignItems = Align.Center;
        container.style.justifyContent = Justify.Center;
        bootScreen.Add(container);

        if (!string.IsNullOrEmpty(speaker))
        {
            var nameLabel = new Label(speaker);
            nameLabel.style.fontSize = 28;
            nameLabel.style.color = new Color(0.3f, 0.8f, 1f, 0.9f);
            nameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLabel.style.marginBottom = 16;
            nameLabel.style.unityFontDefinition = new FontDefinition { font = gameFont };
            container.Add(nameLabel);
        }

        var textLabel = new Label(text);
        textLabel.style.fontSize = 24;
        textLabel.style.color = new Color(0.6f, 0.9f, 1f, 1f);
        textLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        textLabel.style.whiteSpace = WhiteSpace.Normal;
        textLabel.style.unityFontDefinition = new FontDefinition { font = gameFont };
        container.Add(textLabel);

        var continueHint = new Label("点击继续");
        continueHint.style.fontSize = 16;
        continueHint.style.color = new Color(0.3f, 0.8f, 1f, 0.3f);
        continueHint.style.marginTop = 30;
        continueHint.style.unityFontDefinition = new FontDefinition { font = gameFont };
        container.Add(continueHint);

        bootScreen.style.display = DisplayStyle.Flex;
    }

    private void HideBootScreen()
    {
        if (bootScreen != null)
            bootScreen.style.display = DisplayStyle.None;
    }

    /// <summary>CG 插画展示：isSmall=false 全屏黑底 / isSmall=true 居中小插画半透明底。</summary>
    private void ShowCgScreen(string cgName, bool isSmall = false)
    {
        var root = uiDoc.rootVisualElement;

        if (cgScreen == null)
        {
            cgScreen = new VisualElement { name = "cg-screen" };
            cgScreen.style.position = Position.Absolute;
            cgScreen.style.top = 0; cgScreen.style.left = 0;
            cgScreen.style.right = 0; cgScreen.style.bottom = 0;
            cgScreen.style.alignItems = Align.Center;
            cgScreen.style.justifyContent = Justify.Center;
            cgScreen.RegisterCallback<GeometryChangedEvent>(_ => LayoutCgImage());
            cgScreen.pickingMode = PickingMode.Position;
            cgScreen.RegisterCallback<ClickEvent>(e =>
            {
                // 任意子元素（含「CG 待生成」Label）点击都关闭
                e.StopImmediatePropagation();
                NextDialogue();
            });
            root.Add(cgScreen);
        }

        cgScreen.Clear();
        cgScreen.style.display = DisplayStyle.Flex;

        // 全屏 vs 小插画：背景色不同
        cgScreen.style.backgroundColor = isSmall
            ? new Color(0, 0, 0, 0.6f)
            : new Color(0, 0, 0, 1f);

        if (!string.IsNullOrEmpty(cgName))
        {
            var tex = Resources.Load<Texture2D>("cg/" + cgName);
            if (tex != null)
            {
                var img = new VisualElement();
                img.name = "cg-image";
                img.userData = tex;
                img.style.flexShrink = 0;
                img.style.backgroundImage = new StyleBackground(Background.FromTexture2D(tex));

                if (isSmall)
                {
                    // 小插画：居中，最大60%宽，保持比例，圆角，阴影
                    img.style.maxWidth = new Length(60, LengthUnit.Percent);
                    img.style.maxHeight = new Length(60, LengthUnit.Percent);
                    img.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                    img.style.borderTopLeftRadius = 12;
                    img.style.borderTopRightRadius = 12;
                    img.style.borderBottomLeftRadius = 12;
                    img.style.borderBottomRightRadius = 12;
                    img.style.borderTopWidth = 2; img.style.borderTopColor = new Color(1, 1, 1, 0.15f);
                    img.style.borderBottomWidth = 2; img.style.borderBottomColor = new Color(1, 1, 1, 0.15f);
                    img.style.borderLeftWidth = 2; img.style.borderLeftColor = new Color(1, 1, 1, 0.15f);
                    img.style.borderRightWidth = 2; img.style.borderRightColor = new Color(1, 1, 1, 0.15f);
                }
                else
                {
                    // 全屏：contain缩放
                    img.style.maxWidth = new Length(100, LengthUnit.Percent);
                    img.style.maxHeight = new Length(100, LengthUnit.Percent);
                    img.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                }
                cgScreen.Add(img);
                LayoutCgImage();   // 先按当前根节点尺寸定好大小再显示，避免首帧大小不对（先跳一下再变）
                img.style.opacity = 0f;
                img.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity") };
                img.style.transitionDuration = new List<TimeValue> { new TimeValue(0.35f, TimeUnit.Second) };
                img.schedule.Execute(() => img.style.opacity = 1f).StartingIn(30);
            }
            else
            {
                Debug.LogWarning("[VN] CG image not found: cg/" + cgName);
                var placeholder = new Label("CG 待生成：『" + cgName + "』");
                placeholder.style.fontSize = 28;
                placeholder.style.color = new Color(1f, 0.8f, 0.4f, 0.9f);
                placeholder.style.unityFontDefinition = new FontDefinition { font = gameFont };
                cgScreen.Add(placeholder);
            }
        }

        var hint = new Label("点击继续");
        hint.style.position = Position.Absolute;
        hint.style.bottom = 24;
        hint.style.right = 36;
        hint.style.fontSize = 16;
        hint.style.color = new Color(1f, 1f, 1f, 0.35f);
        hint.style.unityFontDefinition = new FontDefinition { font = gameFont };
        cgScreen.Add(hint);
    }

    private void LayoutCgImage()
    {
        var img = cgScreen?.Q<VisualElement>("cg-image");
        if (img == null || !(img.userData is Texture2D tex)) return;
        // Background images do not give an empty VisualElement intrinsic dimensions.
        float width = cgScreen.contentRect.width;
        float height = cgScreen.contentRect.height;
        if (width <= 0 || height <= 0)
        {
            // 刚创建时 cgScreen 还没布局：退回根节点尺寸，仍没有就等 GeometryChanged 再排
            var rootRect = uiDoc.rootVisualElement.contentRect;
            width = rootRect.width; height = rootRect.height;
        }
        if (width <= 0 || height <= 0) return;
        float fraction = img.style.maxWidth.value.value < 100 ? 0.6f : 1f;
        float scale = Mathf.Min(width * fraction / tex.width, height * fraction / tex.height);
        img.style.width = tex.width * scale;
        img.style.height = tex.height * scale;
    }

    private void HideCgScreen()
    {
        if (cgScreen == null) return;
        var img = cgScreen.Q<VisualElement>("cg-image");
        if (img != null)
        {
            img.userData = null;
            img.style.backgroundImage = StyleKeyword.Null;
        }
        cgScreen.Clear();
        cgScreen.style.display = DisplayStyle.None;
    }


    /// <summary>奖励弹窗：解锁完成（REWARD ACQUIRED 铁路版）。深棕底 + 金色斜体 + 沙能青发光线。</summary>
    private void ShowRewardPopup(string[] unlocks, System.Action onClose)
    {
        var overlay = new VisualElement { name = "reward-popup" };
        overlay.style.position = Position.Absolute;
        overlay.style.top = 0; overlay.style.left = 0;
        overlay.style.right = 0; overlay.style.bottom = 0;
        overlay.style.backgroundColor = new Color(0, 0, 0, 0.78f); // 深棕黑遮罩
        overlay.style.alignItems = Align.Center;
        overlay.style.justifyContent = Justify.Center;
        overlay.pickingMode = PickingMode.Position;
        overlay.RegisterCallback<ClickEvent>(e =>
        {
            if (e.target == overlay)
            {
                overlay.RemoveFromHierarchy();
                onClose?.Invoke();
            }
        });
        uiDoc.rootVisualElement.Add(overlay);

        // —— 中央光晕（径向暗→亮） ——
        var glow = new VisualElement();
        glow.style.position = Position.Absolute;
        glow.style.width = 520; glow.style.height = 420;
        glow.style.alignSelf = Align.Center;
        glow.style.backgroundColor = new Color(1f, 0.85f, 0.5f, 0.04f);
        glow.pickingMode = PickingMode.Ignore;
        overlay.Add(glow);

        // —— 主面板：深棕底 + 金色双层边框 ——
        var panel = new VisualElement();
        panel.style.backgroundColor = new Color(0.10f, 0.06f, 0.03f, 0.98f);
        panel.style.minWidth = 520;
        panel.style.paddingLeft = 56; panel.style.paddingRight = 56;
        panel.style.paddingTop = 40; panel.style.paddingBottom = 40;
        panel.style.flexDirection = FlexDirection.Column;
        panel.style.alignItems = Align.Center;
        panel.style.borderTopWidth = 2; panel.style.borderBottomWidth = 2;
        panel.style.borderLeftWidth = 2; panel.style.borderRightWidth = 2;
        panel.style.borderTopColor = new Color(0.82f, 0.66f, 0.4f, 0.9f);
        panel.style.borderBottomColor = new Color(0.82f, 0.66f, 0.4f, 0.9f);
        panel.style.borderLeftColor = new Color(0.82f, 0.66f, 0.4f, 0.9f);
        panel.style.borderRightColor = new Color(0.82f, 0.66f, 0.4f, 0.9f);
        overlay.Add(panel);

        // —— "解锁完成！" 金色斜体大字 ——
        var title = new Label("解锁完成！");
        title.style.fontSize = 36;
        title.style.color = new Color(1f, 0.82f, 0.4f, 1f);
        title.style.unityFontStyleAndWeight = FontStyle.Bold;
        title.style.unityFontDefinition = new FontDefinition { font = gameFont };
        title.style.marginBottom = 6;
        // 金色描边模拟（text-shadow 在 UI Toolkit 支持有限，用双层 Label 覆盖）
        panel.Add(title);

        // 装饰 ✦ 星光行
        var sparkle = new Label("✦ ✦ ✦");
        sparkle.style.fontSize = 20;
        sparkle.style.color = new Color(1f, 0.85f, 0.5f, 0.5f);
        sparkle.style.unityFontDefinition = new FontDefinition { font = gameFont };
        sparkle.style.marginBottom = 10;
        panel.Add(sparkle);

        // —— 新增解锁清单 ——
        var listLabel = new Label(string.Join("\n", unlocks));
        listLabel.style.fontSize = 22;
        listLabel.style.color = new Color(0.95f, 0.9f, 0.8f, 0.95f);
        listLabel.style.whiteSpace = WhiteSpace.Normal;
        listLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        listLabel.style.unityFontDefinition = new FontDefinition { font = gameFont };
        listLabel.style.marginBottom = 18;
        panel.Add(listLabel);

        // —— 沙能青色发光线（上下各一条） ——
        AddGlowLine(panel);
        panel.Add(new Label(""));
        AddGlowLine(panel);

        // —— 点击继续 ——
        var hint = new Label("点击继续");
        hint.style.fontSize = 16;
        hint.style.color = new Color(0.6f, 0.9f, 1f, 0.7f); // 沙能青
        hint.style.unityFontDefinition = new FontDefinition { font = gameFont };
        hint.style.marginTop = 14;
        panel.Add(hint);
    }

    /// <summary>沙能青色发光横线。</summary>
    private void AddGlowLine(VisualElement parent)
    {
        var line = new VisualElement();
        line.style.width = 300;
        line.style.height = 2;
        line.style.backgroundColor = new Color(0.35f, 0.75f, 1f, 0.7f);
        parent.Add(line);
    }

    /// <summary>
    /// 话末：BA 风两段——①压暗背景 + 右下 To Be Continued… → ②浅色横条 Next Episode + 话标题。
    /// 点击任意处跳过到下一话；否则约 4.5s 自动进入。
    /// </summary>
    private void ShowEpisodeClear(string completedScript, string nextScript)
    {
        if (episodeClearOverlay == null)
        {
            var root = uiDoc.rootVisualElement;
            episodeClearOverlay = new VisualElement { name = "episode-clear" };
            episodeClearOverlay.style.position = Position.Absolute;
            episodeClearOverlay.style.top = 0; episodeClearOverlay.style.left = 0;
            episodeClearOverlay.style.right = 0; episodeClearOverlay.style.bottom = 0;
            // 近黑暖棕半透明，保留底层场景轮廓
            episodeClearOverlay.style.backgroundColor = new Color(0.05f, 0.03f, 0.02f, 0.88f);
            episodeClearOverlay.pickingMode = PickingMode.Position;
            episodeClearOverlay.RegisterCallback<ClickEvent>(OnEpisodeClearClick);
            root.Add(episodeClearOverlay);
        }
        pendingEpisodeScript = nextScript;
        episodeClearOverlay.Clear();
        episodeClearOverlay.style.backgroundColor = new Color(0.05f, 0.03f, 0.02f, 0.88f);

        if (autoAdvanceCoroutine != null)
        {
            StopCoroutine(autoAdvanceCoroutine);
            autoAdvanceCoroutine = null;
        }

        var fontDef = new FontDefinition { font = gameFont };
        string nextTitle = GetEpisodeTitle(nextScript);
        int epNum = GetEpisodeNumber(nextScript);

        // —— 阶段1：To Be Continued…（右下，白字，无衬线感）——
        var tbc = new Label("To Be Continued...");
        tbc.style.position = Position.Absolute;
        tbc.style.right = 48;
        tbc.style.bottom = 56;
        tbc.style.fontSize = 34;
        tbc.style.color = new Color(1f, 1f, 1f, 0.92f);
        tbc.style.unityFontStyleAndWeight = FontStyle.Bold;
        tbc.style.unityFontDefinition = fontDef;
        tbc.style.unityTextAlign = TextAnchor.MiddleRight;
        tbc.pickingMode = PickingMode.Ignore;
        episodeClearOverlay.Add(tbc);

        // 点击：取消倒计时，直接进下一话
        episodeClearOverlay.style.display = DisplayStyle.Flex;
        // 阶段1停留 → 阶段2横条 → 自动进
        autoAdvanceCoroutine = StartCoroutine(EpisodeClearSequence(nextScript, epNum, nextTitle, fontDef));
    }

    private IEnumerator EpisodeClearSequence(string nextScript, int epNum, string nextTitle, FontDefinition fontDef)
    {
        // 阶段1：To Be Continued 约 1.8s
        yield return new WaitForSeconds(1.8f);
        if (episodeClearOverlay == null || episodeClearOverlay.style.display != DisplayStyle.Flex)
            yield break;

        // 阶段2：清空 → 暖金横条 Next Episode（BA 结构 + 本作配色）
        episodeClearOverlay.Clear();
        episodeClearOverlay.style.backgroundColor = new Color(0.05f, 0.03f, 0.02f, 0.94f);
        // Clear removes children, while the overlay's single click handler remains registered.

        var bandRow = new VisualElement();
        bandRow.style.position = Position.Absolute;
        bandRow.style.top = 0; bandRow.style.left = 0;
        bandRow.style.right = 0; bandRow.style.bottom = 0;
        bandRow.style.alignItems = Align.Center;
        bandRow.style.justifyContent = Justify.Center;
        bandRow.pickingMode = PickingMode.Ignore;
        episodeClearOverlay.Add(bandRow);

        // 横贯全宽横条：深棕底 + 金边（不是 BA 冷蓝白）
        var band = new VisualElement();
        band.style.width = Length.Percent(100);
        band.style.minHeight = 160;
        band.style.alignItems = Align.Center;
        band.style.justifyContent = Justify.Center;
        band.style.backgroundColor = new Color(0.14f, 0.09f, 0.05f, 0.97f);
        band.style.borderTopWidth = 2;
        band.style.borderBottomWidth = 2;
        band.style.borderTopColor = new Color(0.82f, 0.62f, 0.35f, 0.75f);
        band.style.borderBottomColor = new Color(0.82f, 0.62f, 0.35f, 0.75f);
        bandRow.Add(band);

        var stack = new VisualElement();
        stack.style.alignItems = Align.Center;
        stack.style.paddingTop = 28;
        stack.style.paddingBottom = 28;
        band.Add(stack);

        var nextEp = new Label("Next Episode");
        nextEp.style.fontSize = 26;
        nextEp.style.color = new Color(1f, 0.78f, 0.4f, 1f);
        nextEp.style.unityFontStyleAndWeight = FontStyle.Bold;
        nextEp.style.unityFontDefinition = fontDef;
        nextEp.style.marginBottom = 6;
        stack.Add(nextEp);

        // 暖金短下划线（BA 结构，本作金）
        var goldLine = new VisualElement();
        goldLine.style.width = 120;
        goldLine.style.height = 4;
        goldLine.style.backgroundColor = new Color(1f, 0.8f, 0.45f, 1f);
        goldLine.style.borderTopLeftRadius = 2;
        goldLine.style.borderTopRightRadius = 2;
        goldLine.style.borderBottomLeftRadius = 2;
        goldLine.style.borderBottomRightRadius = 2;
        goldLine.style.marginBottom = 18;
        stack.Add(goldLine);

        var title = new Label("第" + epNum + "话　" + nextTitle);
        title.style.fontSize = 40;
        title.style.color = new Color(1f, 0.95f, 0.85f, 1f);
        title.style.unityFontStyleAndWeight = FontStyle.Bold;
        title.style.unityFontDefinition = fontDef;
        stack.Add(title);

        var hint = new Label("点击继续");
        hint.style.fontSize = 15;
        hint.style.color = new Color(1f, 1f, 1f, 0.45f);
        hint.style.marginTop = 16;
        hint.style.unityFontDefinition = fontDef;
        stack.Add(hint);

        // 阶段2 约 2.7s 后自动进
        float elapsed = 0f;
        const float seconds = 2.7f;
        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        if (episodeClearOverlay != null && episodeClearOverlay.style.display == DisplayStyle.Flex)
        {
            ContinueAfterEpisode();
        }
        autoAdvanceCoroutine = null;
    }

    private void OnEpisodeClearClick(ClickEvent evt)
    {
        evt.StopImmediatePropagation();
        if (autoAdvanceCoroutine != null)
        {
            StopCoroutine(autoAdvanceCoroutine);
            autoAdvanceCoroutine = null;
        }
        ContinueAfterEpisode();
    }

    private void ContinueAfterEpisode()
    {
        string next = pendingEpisodeScript;
        if (string.IsNullOrEmpty(next)) return;
        pendingEpisodeScript = null;
        episodeClearOverlay.style.display = DisplayStyle.None;
        StartScriptInternal(next, true);
    }

    private IEnumerator AutoAdvanceCountdown(float seconds, VisualElement fill, System.Action onDone)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.deltaTime;
            float pct = Mathf.Clamp01(elapsed / seconds);
            fill.style.width = new Length(200f * (1f - pct), LengthUnit.Pixel);
            yield return null;
        }
        autoAdvanceCoroutine = null;
        onDone?.Invoke();
    }

    /// <summary>横幅四角信号角标（细线 2px 符号，指向内）。</summary>
    private void AddCornerMark(VisualElement parent, string symbol, string vPos, string hPos)
    {
        var mark = new Label(symbol);
        mark.style.fontSize = 16;
        mark.style.color = new Color(1f, 0.8f, 0.4f, 0.55f);
        mark.style.unityTextAlign = TextAnchor.MiddleCenter;
        mark.style.unityFontDefinition = new FontDefinition { font = gameFont };
        mark.style.position = Position.Absolute;
        mark.style.width = 22; mark.style.height = 22;
        if (vPos == "top") mark.style.top = 2; else mark.style.bottom = 2;
        if (hPos == "left") mark.style.left = 4; else mark.style.right = 4;
        mark.pickingMode = PickingMode.Ignore;
        parent.Add(mark);
    }


    private bool tabletSetupOpen;

    /// <summary>
    /// 剧情里拆封平板后的“开机激活 + 注册小米账号”：覆盖层向导，完成后继续下一句。
    /// 已注册过（重玩 Day0、读档）时直接跳过。剧情内不允许“暂不登录”。
    /// </summary>
    private void ShowTabletSetup()
    {
        if (RailwayRenaissance.UI.Tablet.Account.AccountService.IsRegistered || uiDoc == null)
        {
            NextDialogue();
            return;
        }
        StopAutoPlay(false);
        dialogueBox?.Hide();
        HideOptions();
        if (menuBar != null) menuBar.style.display = DisplayStyle.None;
        tabletSetupOpen = true;
        RailwayRenaissance.UI.Tablet.Account.TabletSetupWizard.Show(
            uiDoc.rootVisualElement,
            RailwayRenaissance.UI.Tablet.Account.TabletSetupWizard.Flow.Activation,
            false,
            registered =>
            {
                tabletSetupOpen = false;
                NextDialogue();
            },
            (title, body) => { RailwayRenaissance.UI.Tablet.SystemShell.TabletNotify.PostNotice(title, body); });
    }


    private bool isFromTitleScreenMode;

    private void StopGlobalTitleBGM()
    {
        // 查找所有名为"BGM"的对象并销毁（包括重复创建的情况）
        var bgmObjs = GameObject.FindGameObjectsWithTag("Untagged");
        foreach (var obj in bgmObjs)
        {
            if (obj.name == "BGM")
            {
                var src = obj.GetComponent<AudioSource>();
                if (src != null) { src.Stop(); src.clip = null; }
                GameObject.Destroy(obj);
            }
        }
        // StopGlobalTitleBGM：上面已遍历 Untagged 全局对象完成 BGM 清理
    }

    private void HideVnForLoadUI()
    {
        // 从标题界面继续：立即清空画面等待读档界面（隐藏全部 VN UI，无残留）
        uiHidden = true; // 复用隐藏态：阻止 Update 的任何恢复逻辑
        hiddenUiSnapshots.Clear();
        if (menuBar != null) menuBar.style.display = DisplayStyle.None;
        if (menuExpandedContainer != null) menuExpandedContainer.style.display = DisplayStyle.None;
        if (dialogueBox != null) dialogueBox.Hide();
        if (optionsContainer != null) optionsContainer.style.display = DisplayStyle.None;
        if (optionsOverlay != null) optionsOverlay.style.display = DisplayStyle.None;
        if (bootScreen != null) bootScreen.style.display = DisplayStyle.None;
        if (cgScreen != null) cgScreen.style.display = DisplayStyle.None;
        if (episodeClearOverlay != null) episodeClearOverlay.style.display = DisplayStyle.None;
        if (resumeDialog != null) resumeDialog.style.display = DisplayStyle.None;
        if (bookmarkToast != null) bookmarkToast.style.display = DisplayStyle.None;
        characterSpriteManager?.ClearAll();
        if (backgroundManager != null) backgroundManager.SetBackgroundImmediate("black");
    }

    private IEnumerator ShowLoadUIDelayed()
    {
        // 无延迟：同步开面板（避免中间帧 Update 恢复 menuBar 造成残留）
        if (saveLoadUI != null)
            saveLoadUI.OpenLoadPanelFromTitle((slotIndex) =>
            {
                // 保存槽位到PlayerPrefs，重载场景后自动加载
                PlayerPrefs.SetInt("VN_LoadSaveSlot", slotIndex);
                PlayerPrefs.Save();
                isFromTitleScreenMode = false;
                saveLoadUI.ClosePanel();
                saveLoadUI.SetIsFromTitleScreenFromTitle(false);
                UnityEngine.SceneManagement.SceneManager.LoadScene("VN_Test");
            });
        yield break;
    }

}
