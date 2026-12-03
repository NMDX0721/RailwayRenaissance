using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class VNBacklog : MonoBehaviour
{
    private UIDocument uiDoc;
    private Font gameFont => VNFonts.Game;   // 随「剧情字体」设置实时变化

    private VisualElement backlogPanel;
    private VisualElement backlogHeader;
    private ScrollView backlogScroll;
    private bool isOpen;

    private const int MaxEntries = 500;
    private readonly List<BacklogEntry> entries = new List<BacklogEntry>();

    private struct BacklogEntry
    {
        public string speaker;
        public string text;
        public int sceneIndex;
        public int dialogueIndex;
    }

    public Action<int, int> OnEntryClicked;
    public Action<int, int> OnEntryBookmark, OnEntryVoice;
    public Func<int, int, bool> IsBookmarked;   // 该句是否已收藏（决定书签图标实心/空心）
    public Func<int, int, bool> HasVoice;   // 该句是否有已审配音（决定是否显示重放图标）

    public void Init(UIDocument document)
    {
        uiDoc = document;
        BuildUI();
    }

    private FontDefinition GetFontDef()
    {
        return new FontDefinition { font = gameFont };
    }

    private void BuildUI()
    {
        var root = uiDoc.rootVisualElement;
        var fontDef = GetFontDef();

        backlogPanel = new VisualElement { name = "backlog-panel" };
        backlogPanel.style.position = Position.Absolute;
        backlogPanel.style.top = 0;
        backlogPanel.style.left = 0;
        backlogPanel.style.right = 0;
        backlogPanel.style.bottom = 0;
        // 有色的较透明层：暖沙琥珀半透明基底（0.65透光），配合细腻和纸/金箔暗纹，完美透出底层场景与立绘，契合《铁路复兴》沙金工业美学
        backlogPanel.style.backgroundColor = new Color(0.12f, 0.08f, 0.05f, 0.65f);
        backlogPanel.style.backgroundImage = new StyleBackground(MakeBacklogWashiTex());
        backlogPanel.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
        backlogPanel.style.backgroundSize = new BackgroundSize(Length.Pixels(128), Length.Pixels(128));
        backlogPanel.style.overflow = Overflow.Hidden;
        // 磨砂：半透明底 + USS backdrop-filter（引擎不支持该属性时静默忽略）
        var frosted = Resources.Load<StyleSheet>("UI/frosted");
        if (frosted != null)
        {
            backlogPanel.styleSheets.Add(frosted);
            backlogPanel.AddToClassList("frosted");
        }
        backlogPanel.style.display = DisplayStyle.None;
        backlogPanel.pickingMode = PickingMode.Position;
        // 面板内任意点击都不冒泡到 VN root（避免关历史/点条目时推进对话）
        VNUIHelpers.BlockAdvanceOnPointerAndClick(backlogPanel, () => VNManager.Instance?.SuppressNextAdvance());
        root.Add(backlogPanel);

        backlogHeader = new VisualElement { name = "backlog-header" };
        backlogHeader.style.flexDirection = FlexDirection.Row;
        backlogHeader.style.justifyContent = Justify.SpaceBetween;
        backlogHeader.style.alignItems = Align.Center;
        backlogHeader.style.paddingLeft = 40;
        backlogHeader.style.paddingRight = 40;
        backlogHeader.style.paddingTop = 20;
        backlogHeader.style.paddingBottom = 20;
        backlogHeader.style.backgroundColor = new Color(0.10f, 0.06f, 0.03f, 0.55f);
        backlogHeader.style.borderBottomWidth = 2;
        backlogHeader.style.borderBottomColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.45f);
        backlogPanel.Add(backlogHeader);

        var titleLabel = new Label("对话回顾");
        titleLabel.style.fontSize = 32;
        titleLabel.style.color = new Color(1f, 200f / 255f, 100f / 255f, 1f);
        titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
        titleLabel.style.unityFontDefinition = fontDef;
        backlogHeader.Add(titleLabel);

        var closeBtn = new UnityEngine.UIElements.Button(() => ToggleBacklog()) { text = "✕" };
        closeBtn.focusable = false;
        UiCursor.Bind(closeBtn);
        // 阻止冒泡到 VN root：否则关闭瞬间会被当成「推进下一句」
        // 并通知 VNManager 吞掉同一次点击（IsOpen 已 false 后仍可能 Bubble 到 OnRootClick）
        VNUIHelpers.BlockAdvanceOnPointerAndClick(closeBtn, () => VNManager.Instance?.SuppressNextAdvance());
        closeBtn.RegisterCallback<PointerUpEvent>(evt => evt.StopImmediatePropagation());
        // 40×40 金边圆角关闭按钮（深色底 + 金色 ✕）
        var closeBg = new Color(0.14f, 0.09f, 0.05f, 0.9f);
        var closeBorder = new Color(0.82f, 0.62f, 0.35f, 0.7f);
        closeBtn.style.width = 40;
        closeBtn.style.height = 40;
        VNUIHelpers.SetRadius(closeBtn, 8);
        closeBtn.style.backgroundColor = closeBg;
        VNUIHelpers.SetBorder(closeBtn, 1, closeBorder);
        closeBtn.style.fontSize = 20;
        closeBtn.style.color = new Color(1f, 0.86f, 0.59f, 1f);
        closeBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
        closeBtn.style.unityFontDefinition = fontDef;
        // hover：提亮背景与金边，移出恢复
        closeBtn.RegisterCallback<PointerEnterEvent>(evt =>
        {
            closeBtn.style.backgroundColor = new Color(0.3f, 0.18f, 0.09f, 0.95f);
            VNUIHelpers.SetBorderColor(closeBtn, new Color(1f, 0.85f, 0.5f, 1f));
        });
        closeBtn.RegisterCallback<PointerLeaveEvent>(evt =>
        {
            closeBtn.style.backgroundColor = closeBg;
            VNUIHelpers.SetBorderColor(closeBtn, closeBorder);
        });
        backlogHeader.Add(closeBtn);

        backlogScroll = new ScrollView(ScrollViewMode.Vertical);
        backlogScroll.name = "backlog-scroll";
        backlogScroll.style.flexGrow = 1;
        backlogScroll.style.paddingLeft = 40;
        backlogScroll.style.paddingRight = 40;
        backlogScroll.style.paddingTop = 0;             // 视口顶缘紧贴金线，消除间隙硬切
        backlogScroll.contentContainer.style.paddingTop = 20; // 内部内容初始与金线保持 20px 呼吸间距
        backlogScroll.style.paddingBottom = 20;
        backlogPanel.Add(backlogScroll);

        // 滚轮自由滚动 + 柔和惯性阻尼滑行：
        // 1. 本次基础步长 12px 响应手感，新滚轮打断前次惯性并适度叠加速度
        // 鼠标滚轮自由滚动 + 平滑惯性滑行：
        // 1. TrickleDown + StopImmediatePropagation 拦截 UI Toolkit 原生大步长刻度跳跃
        // 2. 动量注入：微步连续推力，按 0.88f 阻尼指数平滑衰减
        backlogScroll.RegisterCallback<WheelEvent>(e =>
        {
            e.StopImmediatePropagation();
            float dy = e.delta.y;
            if (Mathf.Abs(dy) > 10f) dy /= 120f;

            // 动量注入：连续微步，彻底消除生硬刻度跳跃感
            float deltaV = Mathf.Clamp(dy * 4.5f, -18f, 18f);
            if (Mathf.Sign(deltaV) == Mathf.Sign(_wheelVelocity))
                _wheelVelocity = Mathf.Clamp(_wheelVelocity + deltaV, -30f, 30f);
            else
                _wheelVelocity = deltaV;

            // 启动/续订惯性阻尼滑行
            _inertiaSched?.Pause();
            _inertiaSched = backlogPanel.schedule.Execute(() =>
            {
                if (Mathf.Abs(_wheelVelocity) < 0.2f)
                {
                    _wheelVelocity = 0f;
                    _inertiaSched?.Pause();
                    return;
                }

                _wheelVelocity *= 0.88f; // 平滑阻尼指数衰减
                float nowY = backlogScroll.scrollOffset.y;
                float limit = SbMaxScroll();
                float stepY = Mathf.Clamp(nowY + _wheelVelocity, 0f, limit);

                backlogScroll.scrollOffset = new Vector2(0, stepY);
                UpdateCustomScrollbar();

                // 触碰顶底边界切断动量
                if (stepY <= 0f || stepY >= limit)
                {
                    _wheelVelocity = 0f;
                    _inertiaSched?.Pause();
                }
            }).Every(16);
        }, TrickleDown.TrickleDown);

        // 顶部截断渐隐过渡条：自绘 64 阶平滑渐隐遮罩条，对齐金线下缘，消弭文字硬切
        sbBlurStrip = new VisualElement { name = "sb-blur-strip" };
        sbBlurStrip.style.position = Position.Absolute;
        sbBlurStrip.style.left = 0;
        sbBlurStrip.style.right = 0;
        sbBlurStrip.style.top = 80;                          // 紧贴金线（header 高 20+40+20 = 80px，borderBottomWidth=2 在内部）
        sbBlurStrip.style.height = 80;                       // 覆盖金线向下 80px 渐隐过渡区
        sbBlurStrip.pickingMode = PickingMode.Ignore;   // 点击穿透：不挡跳转按钮
        sbBlurStrip.AddToClassList("sb-blur-strip");
        sbBlurStrip.style.backgroundImage = new StyleBackground(MakeBacklogFadeMaskTex());
        sbBlurStrip.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
        backlogPanel.Add(sbBlurStrip);

        BuildCustomScrollbar(); // 自绘滚动条（隐藏原生）
    }



    public void AddEntry(string speaker, string text, int sceneIndex, int dialogueIndex)
    {
        var entry = new BacklogEntry { speaker = speaker, text = text, sceneIndex = sceneIndex, dialogueIndex = dialogueIndex };
        entries.Add(entry);
        if (entries.Count > MaxEntries)
        {
            entries.RemoveAt(0);
            // 新来旧去：数据与行同步丢最旧一条（有限窗口）
            if (backlogScroll != null && backlogScroll.contentContainer.childCount > 0)
                backlogScroll.RemoveAt(0);
        }
        // 增量追加单行：不再全量 Clear+重建，滚动位置/视口稳定
        if (backlogScroll == null) return;
        backlogScroll.Add(BuildEntryRow(entry));
    }

    /// <summary>标点钉住：在行首危险标点前插 WORD JOINER（U+2060），禁止其被换到行首（CJK 避头尾）。</summary>
    private static string PinPunctuation(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        // zpix 的 ——（U+2014）字形是两段短横 → 换 U+2500 框线横双连（2em 整段长横）
        s = s.Replace("——", "──");
        var sb = new System.Text.StringBuilder(s.Length + 16);
        foreach (char c in s)
        {
            switch (c)
            {
                // 行首禁则：这些标点不能出现在行首 → 钉在前字符后
                case '。': case '，': case '、': case '；': case '：':
                case '！': case '？': case '…': case '～': case '·':
                case '」': case '』': case '）': case '】': case '》':
                case '”': case '’':
                    sb.Append('⁠'); // U+2060 WORD JOINER
                    break;
                // 行尾禁则：这些开符号不能留在行尾 → 钉在后字符前
                case '「': case '『': case '（': case '【': case '《': case '“': case '‘':
                    sb.Append(c);
                    sb.Append('⁠');
                    continue;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>构建单条回顾行：AddEntry 增量追加用——不再每条全量重建整表，滚动位置与视口稳定。</summary>
    private VisualElement BuildEntryRow(BacklogEntry entry)
    {
        var fontDef = GetFontDef();
        var entryRow = new VisualElement();
        entryRow.style.flexDirection = FlexDirection.Row;
        entryRow.style.alignItems = Align.Stretch;
        entryRow.style.marginBottom = 20;
        entryRow.style.paddingBottom = 16;
        entryRow.style.borderBottomWidth = 1;
        entryRow.style.borderBottomColor = new Color(200f / 255f, 160f / 255f, 100f / 255f, 0.22f); // 优雅纤细的暖金分割线
        entryRow.style.paddingTop = 10;
        entryRow.style.paddingLeft = 8;
        entryRow.style.paddingRight = 8;
        entryRow.style.borderTopLeftRadius = 4;
        entryRow.style.borderTopRightRadius = 4;
        entryRow.style.borderBottomLeftRadius = 4;
        entryRow.style.borderBottomRightRadius = 4;

        // 文本内容容器（占满剩余宽度）
        var contentBox = new VisualElement();
        contentBox.style.flexGrow = 1;
        contentBox.style.paddingRight = 12;

        bool isNarration = string.IsNullOrEmpty(entry.speaker) || entry.speaker == "n";

        if (!isNarration)
        {
            var speakerLabel = new Label(entry.speaker);
            speakerLabel.style.fontSize = 24;
            speakerLabel.style.letterSpacing = 2;
            speakerLabel.style.color = new Color(1f, 0.94f, 0.82f, 1f); // 暖象牙金
            speakerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            speakerLabel.style.marginBottom = 8;
            speakerLabel.style.unityFontDefinition = fontDef;
            // 暖木纹/琥珀沙金姓名横向缎带（参考图）
            speakerLabel.style.alignSelf = Align.FlexStart;
            speakerLabel.style.backgroundColor = new Color(0.40f, 0.24f, 0.12f, 0.72f);
            speakerLabel.style.paddingLeft = 10;
            speakerLabel.style.paddingRight = 14;
            speakerLabel.style.paddingTop = 4;
            speakerLabel.style.paddingBottom = 4;
            speakerLabel.style.borderTopLeftRadius = 2;
            speakerLabel.style.borderTopRightRadius = 5;
            speakerLabel.style.borderBottomLeftRadius = 2;
            speakerLabel.style.borderBottomRightRadius = 5;
            speakerLabel.style.borderLeftWidth = 3;
            speakerLabel.style.borderLeftColor = new Color(1f, 0.82f, 0.45f, 0.90f); // 亮金前缀线
            contentBox.Add(speakerLabel);
        }

        string entryText = entry.text;
        var textLabel = new Label(PinPunctuation(TermHighlightSystem.HighlightTerms(entryText, true)));   // 术语金黄高亮，与对话框一致；带 link 可点
        textLabel.pickingMode = PickingMode.Position;
        // 悬停：该术语加下划线 + 手形光标；移开还原；点击：在术语旁弹小卡
        textLabel.RegisterCallback<UnityEngine.UIElements.Experimental.PointerOverLinkTagEvent>(ev =>
        {
            textLabel.text = PinPunctuation(TermHighlightSystem.HighlightTerms(entryText, true, ev.linkID));
            UiCursor.ShowHand();
        });
        textLabel.RegisterCallback<UnityEngine.UIElements.Experimental.PointerOutLinkTagEvent>(ev =>
        {
            textLabel.text = PinPunctuation(TermHighlightSystem.HighlightTerms(entryText, true));
            UiCursor.ShowArrow();
        });
        Vector2 lastPointer = Vector2.zero;   // 链接事件不一定带坐标，自己跟踪指针位置
        textLabel.RegisterCallback<PointerMoveEvent>(e => lastPointer = new Vector2(e.position.x, e.position.y));
        textLabel.RegisterCallback<PointerDownEvent>(e => lastPointer = new Vector2(e.position.x, e.position.y));
        textLabel.RegisterCallback<UnityEngine.UIElements.Experimental.PointerUpLinkTagEvent>(ev =>
            ShowTermCard(ev.linkID, backlogPanel.WorldToLocal(lastPointer)));
        textLabel.RegisterCallback<PointerLeaveEvent>(_ => UiCursor.ShowArrow());
        textLabel.style.fontSize = 26;
        textLabel.style.letterSpacing = 2;
        textLabel.style.color = isNarration
            ? new Color(0.92f, 0.90f, 0.85f, 0.90f)   // 旁白柔和色
            : new Color(1f, 0.98f, 0.95f, 0.95f);      // 台词高对比亮白色
        if (isNarration) textLabel.style.paddingLeft = 12;
        textLabel.style.whiteSpace = WhiteSpace.Normal;
        textLabel.style.marginBottom = 8;
        textLabel.style.unityFontDefinition = fontDef;
        contentBox.Add(textLabel);
        entryRow.Add(contentBox);

        // 右侧图标按钮组：配音重放（有配音才显示）/ 书签 / 跳转
        var actions = new VisualElement();
        actions.style.flexDirection = FlexDirection.Row;
        actions.style.alignSelf = Align.Center;
        actions.style.flexShrink = 0;
        actions.style.marginLeft = 8;
        int si = entry.sceneIndex, di = entry.dialogueIndex;
        if (HasVoice != null && HasVoice(si, di))
            actions.Add(MakeIconButton(VNArtIcon.Replay, "重播本句配音", () => OnEntryVoice?.Invoke(si, di)));
        UnityEngine.UIElements.Button bookmarkBtn = null;
        void RefreshBookmark()
        {
            bool marked = IsBookmarked != null && IsBookmarked(si, di);
            bookmarkBtn.Q<VNInkIcon>().Filled = marked;
            bookmarkBtn.tooltip = marked ? "取消收藏" : "收藏这句台词";
        }
        bookmarkBtn = MakeIconButton(VNArtIcon.Bookmark, "收藏这句台词", () => { OnEntryBookmark?.Invoke(si, di); RefreshBookmark(); });
        RefreshBookmark();
        actions.Add(bookmarkBtn);
        actions.Add(MakeIconButton(VNArtIcon.Jump, "跳转到这句", () => JumpToEntry(si, di)));
        entryRow.Add(actions);
        return entryRow;
    }

    /// <summary>回顾行右侧的黑底金边圆角图标按钮（图标为 VNInkIcon 矢量，不依赖字体）。</summary>
    private static UnityEngine.UIElements.Button MakeIconButton(VNArtIcon kind, string hint, Action clicked)
    {
        var normalBg = new Color(0.14f, 0.09f, 0.05f, 0.85f);
        var hoverBg = new Color(0.32f, 0.18f, 0.10f, 0.95f);
        var btn = new UnityEngine.UIElements.Button(() => clicked()) { tooltip = hint, focusable = false };
        btn.style.width = 44;
        btn.style.height = 44;
        btn.style.marginLeft = 8;
        btn.style.paddingLeft = btn.style.paddingRight = 8;
        btn.style.paddingTop = btn.style.paddingBottom = 8;
        btn.style.backgroundColor = normalBg;
        btn.style.borderTopWidth = btn.style.borderBottomWidth = btn.style.borderLeftWidth = btn.style.borderRightWidth = 1;
        var edge = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.5f);
        btn.style.borderTopColor = btn.style.borderBottomColor = btn.style.borderLeftColor = btn.style.borderRightColor = edge;
        btn.style.borderTopLeftRadius = btn.style.borderTopRightRadius = btn.style.borderBottomLeftRadius = btn.style.borderBottomRightRadius = 6;
        var icon = new VNInkIcon(kind);
        icon.style.flexGrow = 1;
        btn.Add(icon);
        btn.RegisterCallback<PointerEnterEvent>(e => { btn.style.backgroundColor = hoverBg; UiCursor.ShowHand(); });
        btn.RegisterCallback<PointerLeaveEvent>(e => { btn.style.backgroundColor = normalBg; UiCursor.ShowArrow(); });
        return btn;
    }

    private VisualElement termCardLayer;

    /// <summary>回顾里点金色术语：弹出与对话框同款的小卡（标题 + 释义 + 百科按钮），点卡外收起。</summary>
    private void ShowTermCard(string termId, Vector2 anchor)
    {
        var entry = TermHighlightSystem.GetEntry(termId);
        if (entry == null || backlogPanel == null) return;
        CloseTermCard();
        var fontDef = GetFontDef();
        var gold = new Color(1f, 0.85f, 0.25f, 1f);
        var goldEdge = new Color(0.82f, 0.62f, 0.35f, 0.9f);

        termCardLayer = new VisualElement { name = "backlog-term-card-layer" };
        termCardLayer.style.position = Position.Absolute;
        termCardLayer.style.left = 0; termCardLayer.style.right = 0;
        termCardLayer.style.top = 0; termCardLayer.style.bottom = 0;
        termCardLayer.pickingMode = PickingMode.Position;
        termCardLayer.RegisterCallback<PointerDownEvent>(ev => { ev.StopImmediatePropagation(); CloseTermCard(); });

        var card = new VisualElement();
        card.style.position = Position.Absolute;
        float panelW = backlogPanel.layout.width > 0f ? backlogPanel.layout.width : 1920f;
        float panelH = backlogPanel.layout.height > 0f ? backlogPanel.layout.height : 1080f;
        float cardW = Mathf.Min(620f, panelW - 40f);
        card.style.width = cardW;
        // 贴着被点的术语：水平夹在屏内；量出卡片实际高度后，按上下剩余空间选位置（哪边放得下放哪边，都放得下则优先下方——不盖住上文，
        // 都放不下取空间大的一边并夹在屏内）。布局前先隐藏，避免闪现在错位处。
        card.style.left = Mathf.Clamp(anchor.x - 60f, 20f, Mathf.Max(20f, panelW - cardW - 20f));
        card.style.top = 0;
        card.style.opacity = 0f;
        const float lineHalf = 26f, gap = 8f, edge = 12f;
        EventCallback<GeometryChangedEvent> onGeo = null;
        onGeo = _ =>
        {
            if (card.layout.height <= 0f) return;
            card.UnregisterCallback(onGeo);
            PlaceCard();
        };
        card.RegisterCallback(onGeo);
        void PlaceCard()
        {
            float h = card.layout.height;
            float below = panelH - (anchor.y + lineHalf + gap) - edge;   // 术语行下沿到屏底的可用高度
            float above = (anchor.y - lineHalf - gap) - edge;            // 屏顶到术语行上沿的可用高度
            bool putBelow = below >= h || (above < h && below >= above);
            float top = putBelow ? anchor.y + lineHalf + gap : anchor.y - lineHalf - gap - h;
            card.style.top = Mathf.Clamp(top, edge, Mathf.Max(edge, panelH - h - edge));
            card.style.opacity = 1f;
        }
        card.style.backgroundColor = new Color(0.08f, 0.05f, 0.04f, 0.96f);
        card.style.borderTopWidth = card.style.borderBottomWidth = card.style.borderLeftWidth = card.style.borderRightWidth = 2;
        card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = goldEdge;
        card.style.borderTopLeftRadius = card.style.borderTopRightRadius = card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 10;
        card.style.paddingLeft = card.style.paddingRight = 18;
        card.style.paddingTop = 12; card.style.paddingBottom = 14;
        card.pickingMode = PickingMode.Position;
        card.RegisterCallback<PointerDownEvent>(ev => ev.StopImmediatePropagation());

        var titleRow = new VisualElement();
        titleRow.style.flexDirection = FlexDirection.Row;
        titleRow.style.justifyContent = Justify.SpaceBetween;
        titleRow.style.alignItems = Align.Center;
        titleRow.style.marginBottom = 8;
        var title = new Label(entry.name);
        title.style.fontSize = 26; title.style.color = gold;
        title.style.unityFontStyleAndWeight = FontStyle.Bold;
        title.style.unityFontDefinition = fontDef;
        titleRow.Add(title);
        var tipsBtn = new UnityEngine.UIElements.Button(() =>
        {
            CloseTermCard();
            ToggleBacklog();                       // 先收回顾，百科退出后直接是 VN
            GameMainUI.OpenTipsPage(termId);
        }) { text = "百科 ›", focusable = false };
        tipsBtn.style.fontSize = 18; tipsBtn.style.color = gold;
        tipsBtn.style.unityFontDefinition = fontDef;
        tipsBtn.style.backgroundColor = new Color(0.20f, 0.14f, 0.09f, 0.95f);
        tipsBtn.style.borderTopWidth = tipsBtn.style.borderBottomWidth = tipsBtn.style.borderLeftWidth = tipsBtn.style.borderRightWidth = 1;
        tipsBtn.style.borderTopColor = tipsBtn.style.borderBottomColor = tipsBtn.style.borderLeftColor = tipsBtn.style.borderRightColor = goldEdge;
        tipsBtn.style.paddingLeft = tipsBtn.style.paddingRight = 12;
        tipsBtn.RegisterCallback<PointerEnterEvent>(_ => UiCursor.ShowHand());
        tipsBtn.RegisterCallback<PointerLeaveEvent>(_ => UiCursor.ShowArrow());
        titleRow.Add(tipsBtn);
        card.Add(titleRow);

        string explain = entry.explanations != null && entry.explanations.Count > 0 ? entry.explanations[0].text : "";
        var body = new Label(explain);
        body.style.fontSize = 20;
        body.style.color = new Color(0.96f, 0.94f, 0.90f, 0.95f);
        body.style.whiteSpace = WhiteSpace.Normal;
        body.style.unityFontDefinition = fontDef;
        card.Add(body);

        termCardLayer.Add(card);
        backlogPanel.Add(termCardLayer);
    }

    private void CloseTermCard()
    {
        termCardLayer?.RemoveFromHierarchy();
        termCardLayer = null;
    }

    private void JumpToEntry(int sceneIndex, int dialogueIndex)
    {
        OnEntryClicked?.Invoke(sceneIndex, dialogueIndex);
        ToggleBacklog();
    }

    public void ToggleBacklog()
    {
        isOpen = !isOpen;
        CloseTermCard();
        backlogPanel.style.display = isOpen ? DisplayStyle.Flex : DisplayStyle.None;

        if (isOpen)
        {
            // 强杀原生滚动条（子元素在面板显示后才生成，必须打开时执行——重叠根因）
            backlogScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            backlogScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            HideNativeScrollbars();
            // 自绘滚动条：布局后刷一次 + 打开期间持续同步（拖拽/滚动/内容变化）
            sbLogged = false;
            // 驻留景分镜：每次打开完整重播（用户要求；溢出态下这些标记不参与）
            // A1：同步套预备姿态（全部常量、不依赖布局）→ 根治「先闪终态再播动画」
            ApplyIdleStartPose();
            UpdateCustomScrollbar();
            if (sbSync != null) sbSync.Pause();
            sbSync = backlogPanel.schedule.Execute(UpdateCustomScrollbar).StartingIn(60).Every(80);
            // 延迟一帧滚到最底部（最新对话），布局完成后同步 thumb；再杀一次原生条（溢出后动态生成的）
            backlogScroll.schedule.Execute(() =>
            {
                HideNativeScrollbars();
                backlogScroll.scrollOffset = new Vector2(0, backlogScroll.contentContainer.layout.height);
                UpdateCustomScrollbar();
                StartDepart();   // 滚到底就位后：列车自机库身后驶出
            }).StartingIn(50);
        }
        else
        {
            sbSync?.Pause();
            sbDeparting = false;          // 关闭即中断出库动画
            sbDepartSched?.Pause();
            _inertiaSched?.Pause();       // 关闭即停止惯性滑行
            _wheelVelocity = 0f;
            // 关闭即恢复箭头：跳转/关闭瞬间鼠标可能仍停在按钮上，Leave 不会触发
            UiCursor.ShowArrow();
        }
    }

    public bool IsOpen => isOpen;

    public void Clear()
    {
        entries.Clear();
        backlogScroll.Clear();
    }
}
