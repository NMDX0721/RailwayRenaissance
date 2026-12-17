using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public class CharacterSpriteManager : MonoBehaviour
{
    // 显示名 → 贴图 ID（男大学生=林彪悍）；未映射名不得落到已有角色
    private static readonly System.Collections.Generic.Dictionary<string, string> SpeakerAlias =
        new System.Collections.Generic.Dictionary<string, string>
        {
            { "男大学生", "lin_biaohan" },
            { "林彪悍", "lin_biaohan" },
            { "老陈", "laochen" },
            { "岁月", "suiyue" },
            { "嘉颖徐", "jiaying_xu" },
            { "张工", "zhanggong" },
            { "张钧", "zhanggong" },
            { "李阿姨", "liaiyi" },
            { "李秀兰", "liaiyi" },
            { "秀兰", "liaiyi" },
            { "宋晚铃", "songwanling" },
            { "晚铃", "songwanling" },
            { "苏星柠", "xingning" },
            { "星柠", "xingning" },
            { "阿柠", "xingning" },
            { "柠子", "xingning" },
            { "赵师傅", "zhaoshifu" },
            { "赵铁山", "zhaoshifu" },
            { "陈鹤年", "chenhenian" },
            { "周鼎铭", "zhoudingming" },
            { "访客", "irondragon_envoy" },
            { "赵屹", "zhaoshifu" },
            { "闹吃", "zhaoshifu" },
            { "周宁远", "zhouningyuan" },
            { "宁远", "zhouningyuan" },
            { "周叔", "zhouningyuan" },
            { "浅川灯里", "akari" },
            { "灯里", "akari" },
            { "紫苏", "zisu" },
            { "站务员紫苏", "zisu" },
            { "Zisu", "zisu" },
            { "团子", "tuanzi" },
            { "阿团", "tuanzi" },
            { "Tuanzi", "tuanzi" },
            { "豆包", "doubao" },
            { "Doubao", "doubao" },
            { "小穗", "xiaosui" },
            { "Xiaosui", "xiaosui" },
            { "石头", "shitou" },
            { "石叔", "shitou" },
            { "Shitou", "shitou" },
            { "茶嫂", "chasao" },
            { "许清芸", "chasao" },
            { "阿芸", "chasao" },
            { "导师", "daoshi" },
            { "教授", "daoshi" },
            { "佯教授", "daoshi" },
            { "佯明远", "daoshi" },
        };

    private static string ToSpriteId(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        return SpeakerAlias.TryGetValue(name, out var id) ? id : name;
    }

    // 缺贴图时的占位：用名字生成色块，绝不回退到他人立绘
    private static readonly Dictionary<string, Color> PlaceholderTint = new Dictionary<string, Color>
    {
        { "daoshi", new Color(0.45f, 0.55f, 0.75f, 0.35f) },
        { "zhanggong", new Color(0.55f, 0.45f, 0.35f, 0.35f) },
        { "liaiyi", new Color(0.75f, 0.55f, 0.55f, 0.35f) },
        { "xingning", new Color(0.45f, 0.65f, 0.55f, 0.35f) },
        { "zhaoshifu", new Color(0.55f, 0.55f, 0.45f, 0.35f) },
        { "zhouningyuan", new Color(0.56f, 0.23f, 0.18f, 0.35f) },
        { "akari", new Color(0.65f, 0.55f, 0.70f, 0.35f) },
        { "zisu", new Color(0.55f, 0.38f, 0.68f, 0.35f) },
        { "tuanzi", new Color(0.75f, 0.28f, 0.25f, 0.35f) },
        { "doubao", new Color(0.85f, 0.42f, 0.15f, 0.35f) },
        { "xiaosui", new Color(0.18f, 0.55f, 0.34f, 0.35f) },
        { "shitou", new Color(0.36f, 0.46f, 0.56f, 0.35f) },
        { "chasao", new Color(0.28f, 0.45f, 0.34f, 0.35f) },
        { "songwanling", new Color(0.61f, 0.56f, 0.77f, 0.35f) },
    };

    private VisualElement container;
    private VisualElement slotLeft;
    private VisualElement slotCenter;
    private VisualElement slotRight;
    private readonly Dictionary<string, Texture2D> spriteCache = new Dictionary<string, Texture2D>();
    private readonly HashSet<string> missingWarnings = new HashSet<string>();
    public int ResourceLookupCount { get; private set; }
    public bool SuiyueHasTablet { get; set; } = true;
    public bool SuiyueJourneyActive { get; set; }
    public VNVoicePlayer LineVoice { private get; set; }
    private VNSuiyuePortrait suiyuePortrait;
    private bool suiyueLoadFailed;
    private VNDengliPortrait dengliPortrait;
    private bool dengliLoadFailed;
    private RailwayRenaissance.VN.Mavatar.VNMavatarPortrait akariMavatar;
    private bool akariMavatarFailed;

    public void ClearSpriteCache()
    {
        spriteCache.Clear();
        missingWarnings.Clear();
        ResourceLookupCount = 0;
    }
    private readonly List<(VisualElement slot, float width, float height)> activeSlots =
        new List<(VisualElement, float, float)>();
    // 复用每句立绘解析缓冲，消除每句堆分配
    private readonly List<CharacterEntry> filteredEntries = new List<CharacterEntry>(4);
    private readonly Dictionary<string, string> reactionMap = new Dictionary<string, string>(4);
    private const int MaxSpriteCacheEntries = 48;

    /// <summary>切话时若立绘缓存超过上限则释放并允许引擎回收，控制移动端显存。</summary>
    public void TrimCacheIfNeeded()
    {
        if (spriteCache.Count <= MaxSpriteCacheEntries) return;
        ClearSpriteCache();
    }

    // 每个角色的默认slot尺寸（像素）——基于实际精灵的有效内容区域（1.25x 放大，贴底显示）
    private readonly Dictionary<string, (int w, int h)> charSlotSize = new Dictionary<string, (int, int)>
    {
        { "lin_biaohan", (450, 675) },   // 2:3 ratio
        { "suiyue",      (450, 675) },   // 2:3 ratio
        { "jiaying_xu",  (660, 727) },   // 半身构图；提高头部位置以接近其他成人的视线高度
        { "laochen",     (500, 750) },   // 新版全身主画，2:3；等比放大体现高大体格
        { "akari",       (436, 654) },   // 浅川灯里 2:3 全身主画，按 161cm 比例略矮于 193cm 老陈
        { "xingning",    (404, 606) },   // 苏星柠 2:3 全身主画，16岁 150cm 娇小体格
        { "zhanggong",   (455, 682) },   // 张工（张钧）2:3 全身主画，35岁 168cm
        { "liaiyi",      (433, 650) },   // 李阿姨（李秀兰）2:3 全身主画，29岁 160cm
        { "songwanling", (399, 598) },   // 宋晚铃 2:3 全身主画，13岁 148cm
        { "zhaoshifu",   (441, 662) },   // 赵师傅（赵屹，闹吃）2:3 全身主画，19岁 163cm
        { "zhouningyuan", (466, 699) },  // 周宁远 2:3 全身主画，66岁 172cm
        { "chasao",      (444, 666) },   // 茶嫂（许清芸）2:3 全身主画，19岁（12-13 由28岁改） 164cm 略高于161cm灯里
        { "zisu",        (300, 319) },   // 紫苏（铁路大黄鼠站务员），1024:1088 等比微缩槽位
        { "tuanzi",      (380, 285) },   // 团子（铁路大黄鼠乘务组列车长），1024:768 等比微缩槽位
        { "doubao",      (300, 319) },   // 豆包（铁路大黄鼠后勤食仓管家），1024:1088 等比微缩槽位
        { "xiaosui",     (286, 304) },   // 小穗（铁路大黄鼠振动信号员 · 18cm纤细体格+听诊信号杖），1024:1088 等比微缩槽位
        { "shitou",      (316, 336) },   // 石头（铁路大黄鼠线路总向导 · 22cm宽肩壮年最大体格），1024:1088 等比微缩槽位
    };
    private const int DefaultSlotW = 450;
    private const int DefaultSlotH = 675;

    public void Init(UIDocument document)
    {
        var root = document.rootVisualElement;

        container = new VisualElement { name = "character-container" };
        container.style.position = Position.Absolute;
        container.style.top = 0;
        container.style.left = 0;
        container.style.right = 0;
        container.style.bottom = 0; // 贴屏幕底端，脚不悬浮
        container.style.flexDirection = FlexDirection.Row;
        container.style.alignItems = Align.FlexEnd;
        container.style.justifyContent = Justify.Center;
        container.pickingMode = PickingMode.Ignore;
        root.Add(container);
        container.RegisterCallback<GeometryChangedEvent>(_ => ReflowSlots());

        slotLeft = CreateCharSlot("char-left");
        slotCenter = CreateCharSlot("char-center");
        slotRight = CreateCharSlot("char-right");

        container.Add(slotLeft);
        container.Add(slotCenter);
        container.Add(slotRight);
    }

    private VisualElement CreateCharSlot(string slotName)
    {
        var slot = new VisualElement { name = slotName };
        slot.style.position = Position.Absolute;
        slot.style.bottom = 0;
        slot.style.width = 360;
        slot.style.height = 540;
        slot.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
        slot.style.unityBackgroundImageTintColor = new Color(1, 1, 1, 0);
        slot.style.alignSelf = Align.FlexEnd;
        return slot;
    }

    public void UpdateDisplay(CharacterEntry[] chars, string emotion, string speaker = null, string[] reactions = null)
    {
        ClearSlots();
        if (chars == null || chars.Length == 0)
        {
            ReleaseSuiyue();
            ReleaseDengli();
            return;
        }

        // VN camera belongs to the player; keep legacy assets and script slots for migration.
        filteredEntries.Clear();
        for (int i = 0; i < chars.Length; i++)
        {
            var entry = chars[i];
            if (entry != null && !string.IsNullOrEmpty(entry.name) && ToSpriteId(entry.name) != "lin_biaohan")
                filteredEntries.Add(entry);
        }
        if (filteredEntries.Count == 0)
        {
            ReleaseSuiyue();
            ReleaseDengli();
            return;
        }
        filteredEntries.Sort((a, b) => PositionRank(a.pos).CompareTo(PositionRank(b.pos)));

        // 解析旁观者表情映射
        reactionMap.Clear();
        if (reactions != null)
        {
            foreach (var r in reactions)
            {
                var parts = r.Split(':');
                if (parts.Length == 2)
                    reactionMap[parts[0].Trim()] = parts[1].Trim();
            }
        }

        bool showsDynamicSuiyue = false;
        bool showsDynamicDengli = false;
        for (int i = 0; i < filteredEntries.Count; i++)
        {
            var entry = filteredEntries[i];

            // speaker 显示名（男大学生/林彪悍/老陈…）与贴图 ID 对齐
            string spriteId = ToSpriteId(entry.name);
            string speakerId = ToSpriteId(speaker);
            bool isSpeaker = string.IsNullOrEmpty(speaker) ||
                             entry.name == speaker ||
                             spriteId == speakerId;
            string emotionKey;

            if (isSpeaker && !string.IsNullOrEmpty(emotion))
            {
                emotionKey = emotion;
            }
            else if (reactionMap.TryGetValue(entry.name, out var reaction) ||
                     reactionMap.TryGetValue(spriteId, out reaction))
            {
                emotionKey = reaction;
            }
            else
            {
                emotionKey = "normal";
            }
            Texture2D tex = ResolveSpriteTexture(spriteId, emotionKey);

            var slot = GetSlotForPosition(entry.pos);
            if (slot == null) continue;

            if (charSlotSize.TryGetValue(spriteId, out var size))
            {
                slot.style.width = size.w;
                slot.style.height = size.h;
            }
            else
            {
                slot.style.width = DefaultSlotW;
                slot.style.height = DefaultSlotH;
            }

            if (spriteId == "suiyue" && SuiyueJourneyActive && SuiyueHasTablet &&
                VNSuiyuePortrait.Enabled && !suiyueLoadFailed)
            {
                if (suiyuePortrait == null)
                    suiyuePortrait = VNSuiyuePortrait.TryCreate(transform, LineVoice);
                suiyueLoadFailed = suiyuePortrait == null;
                if (suiyuePortrait != null)
                {
                    suiyuePortrait.SetExpression(emotionKey);
                    ApplyPortrait(slot, Background.FromRenderTexture(suiyuePortrait.Target));
                    showsDynamicSuiyue = true;
                    continue;
                }
            }

            if (spriteId == "akari" && RailwayRenaissance.VN.Mavatar.VNMavatarPortrait.Enabled && !akariMavatarFailed)
            {
                if (akariMavatar == null)
                    akariMavatar = RailwayRenaissance.VN.Mavatar.VNMavatarPortrait.TryCreate(transform, LineVoice);
                akariMavatarFailed = akariMavatar == null;
                if (akariMavatar != null)
                {
                    akariMavatar.SetExpression(emotionKey);
                    slot.Clear();
                    slot.style.backgroundImage = StyleKeyword.Null;
                    slot.style.display = DisplayStyle.Flex;
                    slot.style.opacity = 1f;
                    slot.Add(akariMavatar.RootView);
                    PositionSlot(slot);
                    showsDynamicDengli = true;
                    continue;
                }
            }

            if (spriteId == "akari" && VNDengliPortrait.Enabled && !dengliLoadFailed)
            {
                if (dengliPortrait == null)
                    dengliPortrait = VNDengliPortrait.TryCreate(transform, LineVoice);
                dengliLoadFailed = dengliPortrait == null;
                if (dengliPortrait != null)
                {
                    dengliPortrait.SetExpression(emotionKey);
                    ApplyPortrait(slot, Background.FromRenderTexture(dengliPortrait.Target));
                    showsDynamicDengli = true;
                    continue;
                }
            }

            if (tex == null)
            {
                // 缺立绘：占位色块 + 名字，不把 emotion 写到别人身上
                if (missingWarnings.Add(spriteId + "/" + emotionKey))
                    Debug.LogWarning("[VN Characters] Sprite not found (placeholder): " + entry.name + " / " + emotionKey);
                slot.style.backgroundImage = StyleKeyword.Null;
                var tint = PlaceholderTint.TryGetValue(spriteId, out var c) ? c : new Color(0.5f, 0.5f, 0.5f, 0.3f);
                slot.style.backgroundColor = tint;
                slot.style.borderTopWidth = 2; slot.style.borderBottomWidth = 2;
                slot.style.borderLeftWidth = 2; slot.style.borderRightWidth = 2;
                slot.style.borderTopColor = new Color(1f, 1f, 1f, 0.25f);
                slot.style.borderBottomColor = new Color(1f, 1f, 1f, 0.25f);
                slot.style.borderLeftColor = new Color(1f, 1f, 1f, 0.25f);
                slot.style.borderRightColor = new Color(1f, 1f, 1f, 0.25f);
                slot.Clear();
                var ph = new Label(entry.name + "\n立绘待绘制");
                ph.style.unityTextAlign = TextAnchor.MiddleCenter;
                ph.style.fontSize = 18;
                ph.style.color = new Color(1f, 1f, 1f, 0.7f);
                ph.style.whiteSpace = WhiteSpace.Normal;
                ph.pickingMode = PickingMode.Ignore;
                slot.Add(ph);
                PositionSlot(slot);
                continue;
            }

            ApplyPortrait(slot, Background.FromTexture2D(tex));
        }
        if (!showsDynamicSuiyue) ReleaseSuiyue();
        if (!showsDynamicDengli) ReleaseDengli();
    }

    private Texture2D ProbeSpritePath(string path)
    {
        if (spriteCache.TryGetValue(path, out var tex)) return tex;
        ResourceLookupCount++;
        tex = Resources.Load<Texture2D>(path);
        spriteCache[path] = tex;
        return tex;
    }

    private Texture2D ResolveSpriteTexture(string spriteId, string emotionKey)
    {
        if (spriteId == "laochen")
            return ProbeSpritePath("characters/laochen_redesign");

        if (spriteId == "suiyue" && !SuiyueHasTablet)
            return ProbeSpritePath("characters/suiyue/" + emotionKey + "_no_pad")
                ?? ProbeSpritePath("characters/suiyue/normal_no_pad");

        var tex = ProbeSpritePath("characters/" + spriteId + "_" + emotionKey)
               ?? ProbeSpritePath("characters/" + spriteId + "/" + emotionKey);
        if (tex != null || emotionKey == "normal") return tex;

        return ProbeSpritePath("characters/" + spriteId + "_normal")
            ?? ProbeSpritePath("characters/" + spriteId + "/normal");
    }

    private void ApplyPortrait(VisualElement slot, Background image)
    {
        slot.style.backgroundColor = Color.clear;
        slot.style.borderTopWidth = 0; slot.style.borderBottomWidth = 0;
        slot.style.borderLeftWidth = 0; slot.style.borderRightWidth = 0;
        slot.Clear();
        slot.style.backgroundImage = new StyleBackground(image);
        slot.style.unityBackgroundImageTintColor = Color.white;
        PositionSlot(slot);
    }

    private void PositionSlot(VisualElement slot)
    {
        slot.style.display = DisplayStyle.Flex;
        activeSlots.Add((slot, slot.style.width.value.value, slot.style.height.value.value));
        ReflowSlots();
    }

    private static int PositionRank(string pos) => pos == "left" ? 0 : pos == "right" ? 2 : 1;

    private void ReflowSlots()
    {
        int count = activeSlots.Count;
        if (count == 0) return;
        float availableWidth = container?.contentRect.width ?? 0;
        if (availableWidth <= 0) availableWidth = 1200;
        float widest = 1;
        foreach (var item in activeSlots) widest = Mathf.Max(widest, item.width * FramingScale(item.slot));
        float scale = Mathf.Min(1, Mathf.Max(1, availableWidth / count - 40) / widest);
        for (int index = 0; index < count; index++)
        {
            var item = activeSlots[index];
            var slot = item.slot;
            float framing = FramingScale(slot);
            slot.style.width = item.width * scale * framing;
            slot.style.height = item.height * scale * framing;
            slot.style.right = Length.Auto();
            if (count == 1)
            {
                slot.style.left = Length.Auto();
                slot.style.marginLeft = 0;
                slot.style.alignSelf = Align.Center;
            }
            else
            {
                slot.style.left = Length.Percent((index + 0.5f) * 100 / count);
                slot.style.marginLeft = -item.width * scale * framing * 0.5f;
                slot.style.alignSelf = Align.FlexEnd;
            }
        }
        float FramingScale(VisualElement slot)
        {
            var texture = slot.style.backgroundImage.value.texture;
            return count > 1 && texture != null && texture.name.StartsWith("jiaying_xu") ? 0.8f : 1f;
        }
    }

    private VisualElement GetSlotForPosition(string pos)
    {
        switch (pos)
        {
            case "left": return slotLeft;
            case "center": return slotCenter;
            case "right": return slotRight;
            default: return slotCenter;
        }
    }

    public void ClearAll()
    {
        ClearSlots();
        ReleaseSuiyue();
        suiyueLoadFailed = false;
        ReleaseDengli();
        dengliLoadFailed = false;
    }

    private void OnDisable() => ClearAll();

    private void ReleaseSuiyue()
    {
        if (suiyuePortrait == null) return;
        suiyuePortrait.Release();
        suiyuePortrait = null;
    }

    private void ReleaseDengli()
    {
        if (akariMavatar != null)
        {
            akariMavatar.Dispose();
            akariMavatar = null;
        }
        if (dengliPortrait == null) return;
        dengliPortrait.Release();
        dengliPortrait = null;
    }

    private void ClearSlots()
    {
        activeSlots.Clear();
        if (slotLeft != null) ClearSlot(slotLeft);
        if (slotCenter != null) ClearSlot(slotCenter);
        if (slotRight != null) ClearSlot(slotRight);
    }

    private void ClearSlot(VisualElement slot)
    {
        if (slot == null) return;
        slot.style.display = DisplayStyle.None;
        slot.style.backgroundImage = StyleKeyword.Null;
        slot.style.unityBackgroundImageTintColor = new Color(1, 1, 1, 0);
        slot.style.alignSelf = Align.FlexEnd;
    }
}
