using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

public partial class DialogueBox : MonoBehaviour
{
    private UIDocument uiDoc;
    private VisualElement dialogueBox;
    private VisualElement nameArea;
    private Label speakerName;
    private Label dialogueText;
    private Label continueIndicator;
    private VisualElement phoneBar;
    private Label phoneLabel;
    private VisualElement progressBar;
    /// <summary>进度条 seek 回调：参数为轨道比例 0~1（点击/拖动均触发）。</summary>
    public System.Action<float> OnProgressSeek;
    /// <summary>进度条拖动状态（true=按下拖动中）——用于抑制期间的日期地点卡。</summary>
    public System.Action<bool> OnProgressDragChanged;
    private VisualElement progressThumb;
    private TypewriterEffect typewriterEffect;
    private Font gameFont => VNFonts.Game;   // 随「剧情字体」设置实时变化
    private Coroutine continueAnimCoroutine;

    public Action OnTypewriterComplete;

    // —— 术语高亮交互（Phase1：黄下划线 + 单击小卡 + 进度条随卡透明）——
    private VisualElement rootVisual;                       // 根（卡片/拦截层挂点）
    private VisualElement textAreaField;                    // 文本区（下划线命中框挂点）
    private readonly System.Collections.Generic.List<VisualElement> _termHits = new();
    private VisualElement termCard;
    private VisualElement cardCatcher;
    private string _lastWrapped = "";
    private int _lastFs = 36;
    private string lastSpeaker, lastText;
    private string lastJapaneseText;
    private VNLocalizedLine lastLocalizedLine;
    private string displayedPrimaryLanguage;
    private float primaryBlockHeight = 100;
    /// <summary>小卡「百科」跳转（参数 termId）；由 VNManager 接到平板媒姬百科后才显示按钮。</summary>
    public Action<string> OnOpenTips;

    public void Init(UIDocument document)
    {
        uiDoc = document;
        BuildUI();
        VNSubtitleSettings.Changed += OnSubtitleSettingsChanged;
        typewriterEffect = gameObject.AddComponent<TypewriterEffect>();
        typewriterEffect.Initialize(dialogueText);
        typewriterEffect.TextUpdated += SyncSentenceText;
    }

    private FontDefinition GetFontDef()
    {
        return new FontDefinition { font = gameFont };
    }

    private void BuildUI()
    {
        var root = uiDoc.rootVisualElement;
        rootVisual = root;
        var fontDef = GetFontDef();

        dialogueBox = new VisualElement { name = "dialogue-box" };
        dialogueBox.pickingMode = PickingMode.Position;
        dialogueBox.style.position = Position.Absolute;
        dialogueBox.style.left = 0;
        dialogueBox.style.right = 0;
        dialogueBox.style.bottom = 26;
        dialogueBox.style.height = 160;
        dialogueBox.style.flexDirection = FlexDirection.Row;
        dialogueBox.style.backgroundColor = new Color(25f / 255f, 17f / 255f, 12f / 255f, 0.92f);
        dialogueBox.style.borderTopWidth = 2;
        dialogueBox.style.borderRightWidth = 2;
        dialogueBox.style.borderBottomWidth = 2;
        dialogueBox.style.borderLeftWidth = 2;
        dialogueBox.style.borderTopColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.6f);
        dialogueBox.style.borderRightColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.6f);
        dialogueBox.style.borderBottomColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.6f);
        dialogueBox.style.borderLeftColor = new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.6f);
        // 四角统一圆弧
        dialogueBox.style.borderTopLeftRadius = 8;
        dialogueBox.style.borderTopRightRadius = 8;
        dialogueBox.style.borderBottomLeftRadius = 8;
        dialogueBox.style.borderBottomRightRadius = 8;
        dialogueBox.style.paddingLeft = 100;
        dialogueBox.style.display = DisplayStyle.None;
        root.Add(dialogueBox);

        nameArea = new VisualElement { name = "name-area" };
        nameArea.style.width = 100;
        nameArea.style.flexShrink = 0;
        nameArea.style.position = Position.Relative;
        dialogueBox.Add(nameArea);

        speakerName = new Label { name = "speaker-name" };
        speakerName.style.fontSize = 28;
        speakerName.style.color = new Color(1f, 200f / 255f, 100f / 255f, 1f);
        speakerName.style.unityFontStyleAndWeight = FontStyle.Bold;
        speakerName.style.whiteSpace = WhiteSpace.NoWrap;
        speakerName.style.unityTextAlign = TextAnchor.MiddleRight;
        speakerName.style.unityFontDefinition = fontDef;
        speakerName.style.position = Position.Absolute;
        speakerName.style.left = 0;
        speakerName.style.right = 16;
        speakerName.style.top = 0;
        speakerName.style.bottom = 0;
        nameArea.Add(speakerName);

        var textArea = new VisualElement { name = "text-area" };
        textAreaField = textArea;
        textArea.RegisterCallback<GeometryChangedEvent>(evt =>
        {
            if (Mathf.Abs(evt.newRect.width - evt.oldRect.width) < 0.5f || evt.newRect.width <= 0 ||
                lastText == null || dialogueBox.style.display == DisplayStyle.None) return;
            textArea.schedule.Execute(() =>
            {
                if (dialogueBox.style.display != DisplayStyle.None) ShowDialogue(lastSpeaker, lastText, lastJapaneseText, lastLocalizedLine);
            });
        });
        textArea.style.flexGrow = 1;
        textArea.style.paddingRight = 64;
        textArea.style.paddingTop = 8;
        textArea.style.paddingBottom = 8;
        // 默认顶部对齐（不竖向居中）：文字从上往下长，多出的空间留在底部
        textArea.style.overflow = Overflow.Hidden;
        textArea.style.justifyContent = Justify.FlexStart;
        dialogueBox.Add(textArea);

        dialogueText = new Label { name = "dialogue-text" };
        dialogueText.style.fontSize = 32;
        dialogueText.style.color = new Color(1f, 1f, 1f, 0.95f);
        dialogueText.style.whiteSpace = WhiteSpace.Normal;
        dialogueText.style.unityTextAlign = TextAnchor.UpperLeft;
        dialogueText.style.unityFontDefinition = fontDef;
        dialogueText.style.flexShrink = 0;
        textArea.Add(dialogueText);


        continueIndicator = new Label { name = "continue-indicator", text = "\u25BC" };
        continueIndicator.style.position = Position.Absolute;
        continueIndicator.style.bottom = 16;
        continueIndicator.style.right = 24;
        continueIndicator.style.fontSize = 20;
        continueIndicator.style.color = new Color(1f, 1f, 1f, 0.5f);
        continueIndicator.style.display = DisplayStyle.None;
        continueIndicator.style.unityFontDefinition = fontDef;
        dialogueBox.Add(continueIndicator);

        // 顶部通话条：表明当前是电话场景
        phoneBar = new VisualElement { name = "phone-bar" };
        phoneBar.style.position = Position.Absolute;
        phoneBar.style.top = 18;
        phoneBar.style.left = 0;
        phoneBar.style.right = 0;
        phoneBar.style.height = 40;
        phoneBar.style.alignItems = Align.Center;
        phoneBar.style.justifyContent = Justify.Center;
        phoneBar.style.backgroundColor = new Color(0.05f, 0.08f, 0.12f, 0.78f);
        phoneBar.style.borderTopWidth = 1;
        phoneBar.style.borderBottomWidth = 1;
        phoneBar.style.borderTopColor = new Color(0.4f, 0.85f, 1f, 0.55f);
        phoneBar.style.borderBottomColor = new Color(0.4f, 0.85f, 1f, 0.55f);
        phoneBar.style.display = DisplayStyle.None;
        phoneBar.pickingMode = PickingMode.Ignore;
        root.Add(phoneBar);

        phoneLabel = new Label { name = "phone-label" };
        phoneLabel.style.fontSize = 22;
        phoneLabel.style.color = new Color(0.55f, 0.9f, 1f, 1f);
        phoneLabel.style.unityFontDefinition = fontDef;
        phoneLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        phoneBar.Add(phoneLabel);

        BuildReadingControls();
        BuildJourneyProgress(root);
    }

    public void SetProgress(float p) => scenicRoute?.SetProgress(p);
    public void SetBookmarkMarks(System.Collections.Generic.IList<float> ratios) => scenicRoute?.SetMarks(ratios);

    /// <summary>通话条：对方名为空则显示通用「通话中」。</summary>
    public void SetPhoneCall(string peer)
    {
        if (phoneBar == null || phoneLabel == null) return;
        if (string.IsNullOrEmpty(peer))
        {
            phoneLabel.text = "☎  通话中…";
            phoneBar.style.display = DisplayStyle.Flex;
        }
        else if (peer == "__off__")
        {
            phoneBar.style.display = DisplayStyle.None;
        }
        else
        {
            phoneLabel.text = "☎  通话中 · " + peer;
            phoneBar.style.display = DisplayStyle.Flex;
        }
    }

    public VisualElement RootElement => dialogueBox;

    public void ShowDialogue(string speaker, string text, string textJa = null, VNLocalizedLine localized = null)
    {
        if (dialogueBox == null) return;
        lastSpeaker = speaker;
        lastText = text;
        lastJapaneseText = textJa;
        lastLocalizedLine = localized ?? VNLocalization.Legacy(text, textJa);
        displayedPrimaryLanguage = VNSubtitleSettings.PrimaryLanguage;
        dialogueBox.style.display = DisplayStyle.Flex;
        if (progressBar != null) progressBar.style.display = DisplayStyle.Flex;

        StopContinueAnimation();
        CloseTermCard();      // 换行即收卡
        ClearTermHits();

        bool isNarration = string.IsNullOrEmpty(speaker) || speaker == "n";
        nameArea.style.visibility = Visibility.Visible;
        speakerName.text = isNarration ? "" : speaker;
        SetVoiceState(replayButton != null && replayButton.style.display == DisplayStyle.Flex, 0);
        continueIndicator.style.display = DisplayStyle.None;
        ApplyDialogAlpha();
        if (ShowSentencePairs(lastLocalizedLine, isNarration)) return;

        // 内心活动：整句 [xxx] → 蓝色斜体富文本（独白不叠术语高亮：嵌套 color 会截断外层色）
        bool isThought = !string.IsNullOrEmpty(text) && text.Length > 2 &&
                         text.StartsWith("[") && text.EndsWith("]");
        string selectedText = lastLocalizedLine.PrimaryText;
        if (isThought && !string.IsNullOrEmpty(selectedText) && !selectedText.StartsWith("[")) selectedText = "[" + selectedText + "]";
        string displayText = ConvertInnerThought(selectedText);
        if (!isThought && (displayedPrimaryLanguage == VNSubtitleSettings.Chinese || lastLocalizedLine.Text(displayedPrimaryLanguage) == null))
            displayText = TermHighlightSystem.HighlightTerms(displayText);
        // zpix 的 ——（U+2014）字形是两段短横；换 U+2500 框线横双连＝2em 整段长横、无缝
        displayText = displayText.Replace("——", "──");

        if (!isNarration)
        {
            speakerName.text = speaker;
            displayText = "\u300C" + displayText + "\u300D";
        }

        continueIndicator.style.display = DisplayStyle.None;
        ApplyDialogAlpha();
        if (typewriterEffect != null)
        {
            // 固定高度框：动态字号（4步进）+ 手动折行；折行后 blockH 超内容区就降档重折
            float avail = AvailableTextWidth();
            string wrapped = FitAndWrap(displayText, avail, out int fs);
            if (displayedPrimaryLanguage != VNSubtitleSettings.Chinese && fs < 28)
            {
                fs = 28;
                wrapped = WrapText(displayText, fs, avail);
            }
            _lastWrapped = wrapped;
            _lastFs = fs;
            int rows = wrapped.Split('\n').Length;
            primaryBlockHeight = rows * fs + (rows - 1) * LineGap;
            dialogueText.style.fontSize = fs;
            // 折行已由 WrapText 手动完成：关掉 Label 自带折行，否则估宽与实际字宽的微小误差会让末尾字（如"边，"）被二次折到下一行
            dialogueText.style.whiteSpace = WhiteSpace.NoWrap;
            dialogueText.style.unityParagraphSpacing = LineGap;
            dialogueText.style.minHeight = primaryBlockHeight;
            ApplySingleLanguageLayout();

            typewriterEffect.StartTypewriter(wrapped, () =>
            {
                BuildTermHits();   // 打字完成 → 铺术语下划线/命中框
                StartContinueAnimation();
                OnTypewriterComplete?.Invoke();
            });
        }
        else
        {
            dialogueText.text = displayText;
            _lastWrapped = displayText;
            _lastFs = (int)dialogueText.style.fontSize.value.value;
            primaryBlockHeight = 100;
            ApplySingleLanguageLayout();
            BuildTermHits();
        }
    }

    private void OnSubtitleSettingsChanged()
    {
        if (lastText == null) return;
        if (dialogueBox.style.display != DisplayStyle.None)
        {
            bool complete = !IsTyping();
            ShowDialogue(lastSpeaker, lastText, lastJapaneseText, lastLocalizedLine);
            if (complete) SkipTyping();
        }
    }

    private void ApplySingleLanguageLayout()
    {
        speakerName.style.top = 0;speakerName.style.bottom = 0;speakerName.style.height = StyleKeyword.Auto;
        dialogueBox.style.height = Mathf.Max(160, 24 + primaryBlockHeight);
    }

    /// <summary>整句以 [ ] 包裹的旁白转为蓝色斜体，标记不显示。</summary>
    private string ConvertInnerThought(string text)
    {
        if (!string.IsNullOrEmpty(text) && text.StartsWith("[") && text.EndsWith("]") && text.Length > 2)
            return "<color=#7EC8E3><i>" + text.Substring(1, text.Length - 2) + "</i></color>";
        return text;
    }

    // ================= 术语交互 Phase1：黄下划线 + 单击小卡 + 进度条随卡透明 =================

    private void ClearTermHits()
    {
        foreach (var h in _termHits) h.RemoveFromHierarchy();
        _termHits.Clear();
    }

    /// <summary>按已折行文本铺术语命中框：框底 2px 黄线＝选中态，点击弹小卡（打字完成后调用）。</summary>
    private void BuildTermHits()
    {
        ClearTermHits();
        if (sentenceViews.Count > 0)
        {
            foreach (var view in sentenceViews) AddTermHits(view.Wrapped, view.FontSize, view.Primary, view.Group);
            return;
        }
        if (textAreaField == null || string.IsNullOrEmpty(_lastWrapped)) return;
        AddTermHits(_lastWrapped, _lastFs, dialogueText, textAreaField);
    }

    private void AddTermHits(string wrapped, float fs, Label anchor, VisualElement hitHost)
    {

        // 逐字符行走（跳过富文本标签）：记录每个 raw 下标的行号与行内 x
        int n = wrapped.Length;
        var inTag = new bool[n];
        var lineOf = new int[n];
        var xOf = new float[n];
        int line = 0;
        float x = 0f;
        for (int i = 0; i < n; i++)
        {
            char c = wrapped[i];
            if (c == '<')
            {
                int close = wrapped.IndexOf('>', i);
                if (close != -1)
                {
                    for (int k = i; k <= close; k++) inTag[k] = true;
                    i = close;
                    continue;
                }
            }
            if (c == '\n') { lineOf[i] = line; xOf[i] = 0f; line++; x = 0f; continue; }
            lineOf[i] = line;
            xOf[i] = x;
            x += CharWidthEm(c) * fs;
        }

        // 共享匹配器（与黄字高亮完全同判）：含 skipWhen 抑制，防「铁路基本」误中「路基」
        foreach (var (s, len, id) in TermHighlightSystem.FindOccurrences(wrapped))
        {
            int e = s + len;
            // 术语可能跨行：按行切成若干段，逐段落框
            int curLine = -1;
            float min = float.MaxValue, max = float.MinValue;
            for (int r = s; r < e && r < n; r++)
            {
                if (inTag[r]) continue;
                char c = wrapped[r];
                if (c == '\n') continue;
                int ln = lineOf[r];
                float x0 = xOf[r], x1 = x0 + CharWidthEm(c) * fs;
                if (ln != curLine)
                {
                    FlushTermSegment(id, curLine, min, max, fs);
                    curLine = ln; min = x0; max = x1;
                }
                else
                {
                    if (x0 < min) min = x0;
                    if (x1 > max) max = x1;
                }
            }
            FlushTermSegment(id, curLine, min, max, fs);
        }

        void FlushTermSegment(string termId, int ln, float min, float max, float fontSize)
        {
            if (ln < 0 || max <= min) return;
            var hit = new VisualElement();
            hit.style.position = Position.Absolute;
            hit.style.left = anchor.layout.x + min;
            hit.style.top = anchor.layout.y + ln * (fontSize + LineGap) + 4f;
            hit.style.width = max - min;
            hit.style.height = fontSize + 6f; // 延伸到中文字形基线下方，确保下划线贴在字底而非切入字身
            hit.style.borderBottomWidth = 0;   // 默认不交互无下划线（参考图三）
            hit.style.borderBottomColor = Color.clear;
            hit.pickingMode = PickingMode.Position;
            hit.RegisterCallback<PointerDownEvent>(ev =>
            {
                VNManager.Instance?.SuppressNextAdvance();
                ev.StopImmediatePropagation();
                OpenTermCard(termId, hit);
            });
            hit.RegisterCallback<PointerEnterEvent>(_ =>
            {
                UiCursor.ShowHand();
                hit.style.borderBottomWidth = 2; // 鼠标放上去才显示下划线
                hit.style.borderBottomColor = new Color(1f, 0.85f, 0.15f, 1f);
            });
            hit.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                UiCursor.ShowArrow();
                hit.style.borderBottomWidth = 0; // 鼠标移开下划线消失
                hit.style.borderBottomColor = Color.clear;
            });
            hitHost.Add(hit);
            _termHits.Add(hit);
        }
    }

    private static readonly System.Collections.Generic.Dictionary<string, Texture2D> TermAvatarCache =
        new System.Collections.Generic.Dictionary<string, Texture2D>();

    private static Texture2D GetTermAvatar(string speaker)
    {
        string key = speaker ?? "";
        if (TermAvatarCache.TryGetValue(key, out var cached) && cached != null)
            return cached;

        string path = "characters/laochen";
        if (speaker == "老陈") path = "characters/laochen_redesign";
        else if (speaker == "张工" || speaker == "张铁英") path = "characters/zhanggong_normal";
        else if (speaker == "李阿姨" || speaker == "李秀兰") path = "characters/liaiyi_normal";
        else if (speaker == "宋晚铃" || speaker == "晚铃") path = "characters/songwanling_normal";
        else if (speaker == "赵师傅" || speaker == "赵屹" || speaker == "闹吃") path = "characters/zhaoshifu_normal";
        else if (speaker == "周宁远" || speaker == "宁远" || speaker == "周叔") path = "characters/zhouningyuan_normal";
        else if (speaker == "林彪悍" || speaker == "林大学士") path = "characters/lin_biaohan";
        else if (speaker == "岁月") path = "characters/suiyue/normal";
        else if (speaker == "嘉颖") path = "characters/jiaying_xu";
        else if (speaker == "浅川灯里" || speaker == "灯里") path = "characters/akari_normal";
        else if (speaker == "苏星柠" || speaker == "星柠" || speaker == "阿柠" || speaker == "柠子") path = "characters/xingning_normal";
        else if (speaker == "紫苏" || speaker == "站务员紫苏" || speaker == "Zisu") path = "characters/zisu_normal";
        else if (speaker == "团子" || speaker == "阿团" || speaker == "Tuanzi") path = "characters/tuanzi_normal";
        else if (speaker == "豆包" || speaker == "Doubao") path = "characters/doubao_normal";
        else if (speaker == "小穗" || speaker == "Xiaosui") path = "characters/xiaosui_normal";
        else if (speaker == "石头" || speaker == "石叔" || speaker == "Shitou") path = "characters/shitou_normal";
        else if (speaker == "茶嫂" || speaker == "许清芸" || speaker == "阿芸") path = "characters/chasao_normal";

        var tex = Resources.Load<Texture2D>(path);
        if (tex == null) tex = Resources.Load<Texture2D>("characters/laochen");
        if (tex != null) TermAvatarCache[key] = tex;
        return tex;
    }

    /// <summary>术语小卡（参考图四：居于下方、单人解释、无说话人名称、左侧头像、右侧百科按钮）。</summary>
    private void OpenTermCard(string termId, VisualElement hit)
    {
        CloseTermCard();
        var entry = TermHighlightSystem.GetEntry(termId);
        if (entry == null || rootVisual == null) return;
        float rootW = rootVisual.layout.width > 0f ? rootVisual.layout.width : 1920f;
        var fontDef = GetFontDef();
        var gold = new Color(1f, 0.85f, 0.25f, 1f);
        var goldEdge = new Color(0.82f, 0.62f, 0.35f, 0.9f);

        // 拦截层：点卡片以外任意处收卡（并吞掉这一下，不推进对话）
        cardCatcher = new VisualElement { name = "term-card-catcher" };
        cardCatcher.style.position = Position.Absolute;
        cardCatcher.style.left = 0; cardCatcher.style.right = 0;
        cardCatcher.style.top = 0; cardCatcher.style.bottom = 0;
        cardCatcher.pickingMode = PickingMode.Position;
        cardCatcher.RegisterCallback<PointerDownEvent>(ev =>
        {
            VNManager.Instance?.SuppressNextAdvance();
            ev.StopImmediatePropagation();
            CloseTermCard();
        });
        rootVisual.Add(cardCatcher);

        // 进度条随卡透明
        if (progressBar != null) progressBar.style.opacity = 0f;

        float cardW = Mathf.Min(680f, rootW - 40f);
        termCard = new VisualElement { name = "term-card" };
        termCard.style.position = Position.Absolute;
        termCard.style.width = cardW;
        termCard.style.backgroundColor = new Color(0.08f, 0.05f, 0.04f, 0.96f);
        termCard.style.borderTopWidth = 2;
        termCard.style.borderBottomWidth = 2;
        termCard.style.borderLeftWidth = 2;
        termCard.style.borderRightWidth = 2;
        termCard.style.borderTopColor = goldEdge;
        termCard.style.borderBottomColor = goldEdge;
        termCard.style.borderLeftColor = goldEdge;
        termCard.style.borderRightColor = goldEdge;
        termCard.style.borderTopLeftRadius = 10;
        termCard.style.borderTopRightRadius = 10;
        termCard.style.borderBottomLeftRadius = 10;
        termCard.style.borderBottomRightRadius = 10;
        termCard.style.paddingLeft = 16;
        termCard.style.paddingRight = 16;
        termCard.style.paddingTop = 12;
        termCard.style.paddingBottom = 14;
        // 锚在整个对话框上沿之上：小卡永远不压住台词文字（含被点的术语本身）
        float rootH = rootVisual.layout.height > 0f ? rootVisual.layout.height : 1080f;
        float boxTop = rootH - 146f;
        if (dialogueBox != null && !float.IsNaN(dialogueBox.worldBound.y) && dialogueBox.worldBound.height > 0f)
            boxTop = dialogueBox.worldBound.y - rootVisual.worldBound.y;
        termCard.style.bottom = Mathf.Max(12f, rootH - boxTop + 10f);
        termCard.pickingMode = PickingMode.Position;
        termCard.RegisterCallback<PointerDownEvent>(ev =>
        {
            VNManager.Instance?.SuppressNextAdvance();
            ev.StopImmediatePropagation();
        });

        // 顶栏：术语标题 + ✕ 关闭按钮
        var titleRow = new VisualElement();
        titleRow.style.flexDirection = FlexDirection.Row;
        titleRow.style.justifyContent = Justify.SpaceBetween;
        titleRow.style.alignItems = Align.Center;
        titleRow.style.marginBottom = 10;

        var title = new Label(entry.name);
        title.style.fontSize = 26;
        title.style.color = gold;
        title.style.unityFontStyleAndWeight = FontStyle.Bold;
        title.style.unityFontDefinition = fontDef;
        titleRow.Add(title);

        var close = new Label("✕");
        close.style.fontSize = 20;
        close.style.color = new Color(1f, 1f, 1f, 0.7f);
        close.style.unityFontDefinition = fontDef;
        close.pickingMode = PickingMode.Position;
        close.RegisterCallback<PointerDownEvent>(ev =>
        {
            VNManager.Instance?.SuppressNextAdvance();
            ev.StopImmediatePropagation();
            CloseTermCard();
        });
        close.RegisterCallback<PointerEnterEvent>(_ => UiCursor.ShowHand());
        close.RegisterCallback<PointerLeaveEvent>(_ => UiCursor.ShowArrow());
        titleRow.Add(close);
        termCard.Add(titleRow);

        // 主体横排：左头像 + 中解释 + 右 MORE 百科按钮
        var mainRow = new VisualElement();
        mainRow.style.flexDirection = FlexDirection.Row;
        mainRow.style.alignItems = Align.Center;
        mainRow.style.width = Length.Percent(100);
        termCard.Add(mainRow);

        // 取单人解释（参考图四：非多人罗列、无说话人名称，但有头像）
        string speaker = "";
        string explainText = "";
        if (entry.explanations != null && entry.explanations.Count > 0)
        {
            var ex = entry.explanations[0];
            speaker = ex.speaker;
            explainText = ex.text;
        }

        // 左侧头像框
        var avatarBox = new VisualElement();
        avatarBox.style.width = 90;
        avatarBox.style.height = 90;
        avatarBox.style.flexShrink = 0;
        avatarBox.style.borderTopWidth = 2;
        avatarBox.style.borderBottomWidth = 2;
        avatarBox.style.borderLeftWidth = 2;
        avatarBox.style.borderRightWidth = 2;
        avatarBox.style.borderTopColor = new Color(0.82f, 0.62f, 0.35f, 0.8f);
        avatarBox.style.borderBottomColor = new Color(0.82f, 0.62f, 0.35f, 0.8f);
        avatarBox.style.borderLeftColor = new Color(0.82f, 0.62f, 0.35f, 0.8f);
        avatarBox.style.borderRightColor = new Color(0.82f, 0.62f, 0.35f, 0.8f);
        avatarBox.style.borderTopLeftRadius = 6;
        avatarBox.style.borderTopRightRadius = 6;
        avatarBox.style.borderBottomLeftRadius = 6;
        avatarBox.style.borderBottomRightRadius = 6;
        avatarBox.style.backgroundColor = new Color(0.14f, 0.10f, 0.08f, 1f);
        avatarBox.style.overflow = Overflow.Hidden;
        mainRow.Add(avatarBox);

        var avatarTex = GetTermAvatar(speaker);
        if (avatarTex != null)
        {
            var avatarImg = new Image { image = avatarTex };
            if (speaker == "老陈")
                avatarImg.uv = new Rect(0f, 0.72f, 1f, 0.28f); // 全身图取头肩区域
            avatarImg.style.width = Length.Percent(100);
            avatarImg.style.height = Length.Percent(100);
            avatarImg.scaleMode = ScaleMode.ScaleAndCrop;
            avatarBox.Add(avatarImg);
        }

        // 中间解释文本（允许缩小和弹性换行，绝对不向右挤出界）
        var body = new Label(TermHighlightSystem.HighlightTerms(explainText));
        body.style.flexGrow = 1;
        body.style.flexShrink = 1;
        body.style.minWidth = 0;
        body.style.fontSize = 20;
        body.style.color = new Color(0.96f, 0.94f, 0.90f, 0.95f);
        body.style.whiteSpace = WhiteSpace.Normal;
        body.style.marginLeft = 14;
        body.style.marginRight = 14;
        body.style.unityFontDefinition = fontDef;
        mainRow.Add(body);

        // 右侧 MORE 按钮
        var moreBtn = new Button(() =>
        {
            VNManager.Instance?.SuppressNextAdvance();
            if (OnOpenTips != null) OnOpenTips.Invoke(termId);
            CloseTermCard();
        });
        moreBtn.style.width = 68;
        moreBtn.style.height = 76;
        moreBtn.style.flexShrink = 0;
        moreBtn.style.flexDirection = FlexDirection.Column;
        moreBtn.style.alignItems = Align.Center;
        moreBtn.style.justifyContent = Justify.Center;
        moreBtn.style.backgroundColor = new Color(0.20f, 0.14f, 0.09f, 0.95f);
        moreBtn.style.borderTopWidth = 1; moreBtn.style.borderBottomWidth = 1;
        moreBtn.style.borderLeftWidth = 1; moreBtn.style.borderRightWidth = 1;
        moreBtn.style.borderTopColor = goldEdge; moreBtn.style.borderBottomColor = goldEdge;
        moreBtn.style.borderLeftColor = goldEdge; moreBtn.style.borderRightColor = goldEdge;
        moreBtn.style.borderTopLeftRadius = 6; moreBtn.style.borderTopRightRadius = 6;
        moreBtn.style.borderBottomLeftRadius = 6; moreBtn.style.borderBottomRightRadius = 6;
        moreBtn.RegisterCallback<PointerEnterEvent>(_ => UiCursor.ShowHand());
        moreBtn.RegisterCallback<PointerLeaveEvent>(_ => UiCursor.ShowArrow());

        var moreIcon = new Label("📖");
        moreIcon.style.fontSize = 20;
        moreIcon.style.unityFontDefinition = fontDef;
        moreBtn.Add(moreIcon);

        var moreText = new Label("百科");
        moreText.style.fontSize = 13;
        moreText.style.color = gold;
        moreText.style.unityFontDefinition = fontDef;
        moreText.style.marginTop = 2;
        moreBtn.Add(moreText);

        moreBtn.style.display = DisplayStyle.Flex;
        mainRow.Add(moreBtn);

        rootVisual.Add(termCard);

        // 水平位置：随 hit 对齐并夹在屏幕左右范围内
        if (hit != null)
        {
            var rb = rootVisual.worldBound;
            var hb = hit.worldBound;
            float left = (hb.x - rb.x) - 40f;
            float maxLeft = Mathf.Max(120f, rootW - cardW - 30f);
            termCard.style.left = Mathf.Clamp(left, 120f, maxLeft);
        }
        else
        {
            termCard.style.left = 130f;
        }
    }

    private void CloseTermCard()
    {
        if (termCard != null) { termCard.RemoveFromHierarchy(); termCard = null; }
        if (cardCatcher != null) { cardCatcher.RemoveFromHierarchy(); cardCatcher = null; }
        if (progressBar != null) progressBar.style.opacity = 1f;   // 进度条恢复
    }


    private const float LineGap = 12f;        // 行距（unityParagraphSpacing，配合手动折行）
    private const float BoxContentZone = 136f;

    private float AvailableTextWidth()
    {
        float contentWidth = textAreaField?.contentRect.width ?? 0;
        if (contentWidth > 0) return contentWidth;
        float rootW = uiDoc?.rootVisualElement?.contentRect.width ?? 0f;
        if (rootW <= 0f) rootW = 1280f; // 布局未就绪时兜底
        return rootW - 18f - (nameArea?.style.width.value.value ?? 262f) - 68f;
    }

    /// <summary>zpix 实测字宽（em）：CJK 1.08、字母数字 0.58、空格 0.42、其余ASCII 0.33。</summary>
    private static float CharWidthEm(char c)
    {
        if (c > 0x2000) return 1.08f;
        if (char.IsLetterOrDigit(c)) return 0.58f;
        if (c == ' ') return 0.42f;
        return 0.33f;
    }

    /// <summary>字号策略：两行装得下=36不变；装不下才降档，直到三行装进内容区（下限20）。</summary>
    private string FitAndWrap(string text, float avail, out int fs)
    {
        fs = 36;
        while (true)
        {
            string wrapped = WrapText(text, fs, avail);
            int rows = wrapped.Split('\n').Length;
            float blockH = rows * fs + (rows - 1) * LineGap;
            if (blockH <= BoxContentZone || fs <= 20)
                return wrapped;
            fs -= 4;
        }
    }

    private static bool IsNoStart(char c) => "，。、；：？！）」』】》〉…—～·‰℃”’.,!?;:)]".IndexOf(c) >= 0;
    private static bool IsNoEnd(char c) => "「『（【《〈“‘([".IndexOf(c) >= 0;

    /// <summary>按可用宽度贪心折行（标签原子不可拆），含简易避头尾。</summary>
    private static string WrapText(string text, int fs, float avail, bool reserveEndSpace = true)
    {
        float limit = avail - (reserveEndSpace ? fs : 0);
        var sb = new StringBuilder(text.Length + 16);
        string[] paras = text.Split('\n');
        for (int p = 0; p < paras.Length; p++)
        {
            if (p > 0) sb.Append('\n');
            string para = paras[p];
            if (para.Length == 0) continue; // 空段落保留为一行
            var line = new StringBuilder();
            float lw = 0f;
            for (int i = 0; i < para.Length; i++)
            {
                char c = para[i];
                if (c == '<')
                {
                    int close = para.IndexOf('>', i);
                    if (close != -1) { line.Append(para, i, close - i + 1); i = close; continue; }
                }
                float cw = CharWidthEm(c) * fs;
                if (lw + cw > limit && line.Length > 0)
                {
                    // 统一规则：左对齐，行满才换，不在标点处提前断行（仅保留避头尾）
                    if (c < 128 && char.IsLetter(c) && line[line.Length - 1] < 128 && char.IsLetter(line[line.Length - 1]))
                    {
                        int space = line.ToString().LastIndexOf(' ');
                        if (space > 0)
                        {
                            string word = line.ToString(space + 1, line.Length - space - 1);
                            sb.Append(line.ToString(0, space));sb.Append('\n');
                            line.Clear();line.Append(word);lw = 0;
                            foreach (char wc in word) lw += CharWidthEm(wc) * fs;
                            line.Append(c);lw += cw;continue;
                        }
                    }
                    if (IsNoStart(c))
                    {
                        // 行首禁则：标点硬挤进当前行尾（宁可超宽一点点），绝不允许换到新行行首
                        line.Append(c);
                        lw += cw;
                        continue;
                    }
                    char last = line[line.Length - 1];
                    if (IsNoEnd(last))
                    {
                        // 行尾禁则：把该字符挪到下一行
                        sb.Append(line.ToString(), 0, line.Length - 1);
                        sb.Append('\n');
                        line.Length = 0;
                        line.Append(last);
                        lw = CharWidthEm(last) * fs;
                    }
                    else
                    {
                        sb.Append(line);
                        sb.Append('\n');
                        line.Length = 0;
                        lw = 0f;
                    }
                }
                line.Append(c);
                lw += cw;
            }
            sb.Append(line);
        }
        return sb.ToString();
    }

    public void Hide()
    {
        dialogueBox.style.display = DisplayStyle.None;
        if (progressBar != null) progressBar.style.display = DisplayStyle.None;
    }

    public void Show()
    {
        if (lastText != null && displayedPrimaryLanguage != VNSubtitleSettings.PrimaryLanguage)
        {
            ShowDialogue(lastSpeaker, lastText, lastJapaneseText, lastLocalizedLine);
            return;
        }
        dialogueBox.style.display = DisplayStyle.Flex;
        if (progressBar != null) progressBar.style.display = DisplayStyle.Flex;
    }

    public void HideContinueIndicator()
    {
        StopContinueAnimation();
        if (continueIndicator != null)
            continueIndicator.style.display = DisplayStyle.None;
    }

    /// <summary>设置页“对话框透明度”(0–100，默认 80)；默认值对应原来的 0.92 不透明度，设下限避免文字不可读。</summary>
    private void ApplyDialogAlpha()
    {
        if (dialogueBox == null) return;
        int v = Mathf.Clamp(PlayerPrefs.GetInt("DialogAlpha", 80), 0, 100);
        float a = Mathf.Clamp(0.92f * v / 80f, 0.15f, 1f);
        dialogueBox.style.backgroundColor = new Color(25f / 255f, 17f / 255f, 12f / 255f, a);
    }

    public bool IsTyping() => typewriterEffect != null && typewriterEffect.IsTyping;

    public void SkipTyping() => typewriterEffect?.SkipTyping();

    private void StartContinueAnimation()
    {
        continueIndicator.style.display = DisplayStyle.Flex;
        if (continueAnimCoroutine != null)
            StopCoroutine(continueAnimCoroutine);
        continueAnimCoroutine = StartCoroutine(AnimateContinueIndicator());
    }

    private void StopContinueAnimation()
    {
        if (continueAnimCoroutine != null)
        {
            StopCoroutine(continueAnimCoroutine);
            continueAnimCoroutine = null;
        }
    }

    private IEnumerator AnimateContinueIndicator()
    {
        float baseBottom = 16f;
        float bounceRange = 4f;
        float speed = 2.5f;
        float time = 0f;

        continueIndicator.style.opacity = 1f;

        while (true)
        {
            time += Time.deltaTime * speed;
            float sinVal = Mathf.Sin(time);

            float alpha = Mathf.Lerp(0.3f, 1f, (sinVal + 1f) * 0.5f);
            continueIndicator.style.opacity = alpha;

            float yOffset = sinVal * bounceRange;
            continueIndicator.style.bottom = baseBottom + yOffset;

            yield return null;
        }
    }

    private void OnDestroy()
    {
        VNSubtitleSettings.Changed -= OnSubtitleSettingsChanged;
        if (typewriterEffect != null) typewriterEffect.TextUpdated -= SyncSentenceText;
        StopContinueAnimation();
        typewriterEffect?.StopTyping();
    }
}
