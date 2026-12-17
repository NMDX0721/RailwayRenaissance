const fs = require('fs');
const path = require('path');

const notesFile = path.resolve('Assets/Scripts/UI/Tablet/Apps/TabletNotesAppUI.cs');
let code = fs.readFileSync(notesFile, 'utf8');

// Add static flag for voice recording if not present
if (!code.includes('s_isVoiceRecording')) {
    code = code.replace(
        'private static int currentSelectedNoteId = -1;',
        'private static int currentSelectedNoteId = -1;\n    private static bool s_isVoiceRecording = false;'
    );
}

// Modernize BuildNotesApp left rail and middle list
const oldNotesRegex = /\/\/ ===== 左栏：分类树[\s\S]*?\/\/ ===== 右栏：纯白编辑器卡片/;

const newNotesCode = `// ===== 左栏：分类树（200px 浅灰底 Inset 导航）=====
        var catCol = new VisualElement();
        catCol.style.width = 205;
        catCol.style.backgroundColor = SurfaceCard;
        catCol.style.borderRightWidth = 1;
        catCol.style.borderRightColor = BorderDivider;
        catCol.style.paddingLeft = 12; catCol.style.paddingRight = 12;
        catCol.style.paddingTop = 16; catCol.style.paddingBottom = 16;
        catCol.style.flexDirection = FlexDirection.Column;
        catCol.style.justifyContent = Justify.SpaceBetween;
        noteCols.Add(catCol);

        var catList = new ScrollView();
        catList.style.flexGrow = 1;
        catList.verticalScrollerVisibility = ScrollerVisibility.Hidden;
        catList.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        catCol.Add(catList);

        var catHeader = new Label("便签与笔记");
        catHeader.style.fontSize = 18; catHeader.style.color = InkPrimary;
        catHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
        catHeader.style.unityFontDefinition = Fd();
        catHeader.style.marginBottom = 12;
        catList.Add(catHeader);

        // 语音速记挂载胶囊按键（小米超级岛联动）
        var voiceBtn = new Button(() =>
        {
            s_isVoiceRecording = !s_isVoiceRecording;
            if (s_isVoiceRecording)
            {
                RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.Instance?.RegisterSession(new RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandSession
                {
                    AppType = RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandAppType.Recorder,
                    Priority = 75,
                    Title = "乘务调度口令速记",
                    Subtitle = "正在录制便签声音备忘",
                    Metric = "🔴 录音中 00:15",
                    AccentColor = new Color(0.92f, 0.25f, 0.25f, 1f),
                    OnPrimaryAction = () => { /* toggle */ }
                });
                ShowToast("🎙 语音速记已开启，已在小米超级岛置顶常驻！");
            }
            else
            {
                RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.Instance?.RemoveSession(RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandAppType.Recorder);
                ShowToast("🎙 语音速记已停止，音频文件已自动关联到当前便签！");
            }
            BuildNotesApp(win);
        }) { text = s_isVoiceRecording ? "🔴 正在录制 (点击停止)" : "🎙 语音速记 · 超级岛" };
        voiceBtn.style.height = 34;
        voiceBtn.style.fontSize = 12; voiceBtn.style.unityFontDefinition = Fd();
        voiceBtn.style.backgroundColor = s_isVoiceRecording ? new Color(0.92f, 0.25f, 0.25f, 1f) : SurfaceHover;
        voiceBtn.style.color = s_isVoiceRecording ? Color.white : InkPrimary;
        voiceBtn.style.borderTopLeftRadius = RadiusPill; voiceBtn.style.borderTopRightRadius = RadiusPill;
        voiceBtn.style.borderBottomLeftRadius = RadiusPill; voiceBtn.style.borderBottomRightRadius = RadiusPill;
        voiceBtn.style.borderTopWidth = 0; voiceBtn.style.borderBottomWidth = 0;
        voiceBtn.style.borderLeftWidth = 0; voiceBtn.style.borderRightWidth = 0;
        voiceBtn.style.marginBottom = 12;
        catList.Add(voiceBtn);

        // 分类定义与现代色彩
        string[] cats = { "全部笔记", "剧情书签", "运营备忘", "乘务日志", "机车定检", "成就里程碑", "待办事项" };
        string[] catIcons = { "📝", "🔖", "📊", "📋", "🔧", "🏆", "✅" };
        Color[] catColors = {
            new Color(0.23f, 0.51f, 0.96f, 1f), // 亮蓝
            new Color(0.92f, 0.28f, 0.60f, 1f), // 玫瑰粉
            new Color(0.96f, 0.62f, 0.10f, 1f), // 暖金
            new Color(0.12f, 0.72f, 0.50f, 1f), // 薄荷绿
            new Color(0.85f, 0.45f, 0.15f, 1f), // 琥珀
            new Color(0.55f, 0.32f, 0.95f, 1f), // 紫罗兰
            new Color(0.15f, 0.70f, 0.42f, 1f)  // 安全绿
        };

        // 顶部核心两项：全部笔记 + 剧情书签
        for (int i = 0; i <= 1; i++)
        {
            int catIdx = i;
            bool isSelected = (catIdx == currentNoteCategoryIndex);
            int count = userTabletNotes.FindAll(n => catIdx == 0 || n.category == cats[catIdx]).Count;

            var catBtn = new Button(() =>
            {
                currentNoteCategoryIndex = catIdx;
                BuildNotesApp(win);
            });
            catBtn.style.height = 40;
            catBtn.style.flexDirection = FlexDirection.Row;
            catBtn.style.alignItems = Align.Center;
            catBtn.style.justifyContent = Justify.SpaceBetween;
            catBtn.style.paddingLeft = 8; catBtn.style.paddingRight = 8;
            catBtn.style.marginBottom = 4;
            catBtn.style.backgroundColor = isSelected ? new Color(0.12f, 0.12f, 0.14f, 1f) : Color.clear;
            catBtn.style.borderTopLeftRadius = RadiusCard; catBtn.style.borderTopRightRadius = RadiusCard;
            catBtn.style.borderBottomLeftRadius = RadiusCard; catBtn.style.borderBottomRightRadius = RadiusCard;
            catBtn.style.borderTopWidth = 0; catBtn.style.borderBottomWidth = 0;
            catBtn.style.borderLeftWidth = 0; catBtn.style.borderRightWidth = 0;

            var leftItem = new VisualElement();
            leftItem.style.flexDirection = FlexDirection.Row;
            leftItem.style.alignItems = Align.Center;
            leftItem.Add(BuildSquircleBadge(catIcons[i], catColors[i], 24f));

            var nameLbl = new Label(cats[i]);
            nameLbl.style.fontSize = 13;
            nameLbl.style.color = isSelected ? Color.white : InkPrimary;
            if (isSelected) nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.unityFontDefinition = Fd();
            nameLbl.style.marginLeft = 8;
            leftItem.Add(nameLbl);
            catBtn.Add(leftItem);

            var cntTag = BuildTagPill(count.ToString(), isSelected ? new Color(1f, 1f, 1f, 0.2f) : SurfaceHover, isSelected ? Color.white : InkTertiary, 10f);
            catBtn.Add(cntTag);

            catList.Add(catBtn);
        }

        // 分割线与【笔记本分类】专区标题
        var divider = new VisualElement();
        divider.style.height = 1; divider.style.backgroundColor = BorderDivider;
        divider.style.marginTop = 10; divider.style.marginBottom = 12;
        catList.Add(divider);

        var folderHeader = new Label("笔记本分类");
        folderHeader.style.fontSize = 12; folderHeader.style.color = InkTertiary;
        folderHeader.style.unityFontDefinition = Fd();
        folderHeader.style.paddingLeft = 4;
        folderHeader.style.marginBottom = 8;
        catList.Add(folderHeader);

        // 下部文件夹分类区 (索引 2..6)
        for (int i = 2; i < cats.Length; i++)
        {
            int catIdx = i;
            bool isSelected = (catIdx == currentNoteCategoryIndex);
            int count = userTabletNotes.FindAll(n => n.category == cats[catIdx]).Count;

            var catBtn = new Button(() =>
            {
                currentNoteCategoryIndex = catIdx;
                BuildNotesApp(win);
            });
            catBtn.style.height = 38;
            catBtn.style.flexDirection = FlexDirection.Row;
            catBtn.style.alignItems = Align.Center;
            catBtn.style.justifyContent = Justify.SpaceBetween;
            catBtn.style.paddingLeft = 8; catBtn.style.paddingRight = 8;
            catBtn.style.marginBottom = 3;
            catBtn.style.backgroundColor = isSelected ? new Color(0.12f, 0.12f, 0.14f, 1f) : Color.clear;
            catBtn.style.borderTopLeftRadius = RadiusCard; catBtn.style.borderTopRightRadius = RadiusCard;
            catBtn.style.borderBottomLeftRadius = RadiusCard; catBtn.style.borderBottomRightRadius = RadiusCard;
            catBtn.style.borderTopWidth = 0; catBtn.style.borderBottomWidth = 0;
            catBtn.style.borderLeftWidth = 0; catBtn.style.borderRightWidth = 0;

            var leftItem = new VisualElement();
            leftItem.style.flexDirection = FlexDirection.Row;
            leftItem.style.alignItems = Align.Center;
            leftItem.Add(BuildSquircleBadge(catIcons[i], catColors[i], 24f));

            var nameLbl = new Label(cats[i]);
            nameLbl.style.fontSize = 13;
            nameLbl.style.color = isSelected ? Color.white : InkPrimary;
            if (isSelected) nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.unityFontDefinition = Fd();
            nameLbl.style.marginLeft = 8;
            leftItem.Add(nameLbl);
            catBtn.Add(leftItem);

            var cntTag = BuildTagPill(count.ToString(), isSelected ? new Color(1f, 1f, 1f, 0.2f) : SurfaceHover, isSelected ? Color.white : InkTertiary, 10f);
            catBtn.Add(cntTag);

            catList.Add(catBtn);
        }

        // ===== 中栏：笔记卡列表（290px 纯白卡片流 + 高对比度）=====
        var listColBox = new VisualElement();
        listColBox.style.width = 290;
        listColBox.style.backgroundColor = SurfaceApp;
        listColBox.style.paddingLeft = 14; listColBox.style.paddingRight = 14;
        listColBox.style.paddingTop = 16; listColBox.style.paddingBottom = 16;
        listColBox.style.borderRightWidth = 1;
        listColBox.style.borderRightColor = BorderDivider;
        listColBox.style.flexDirection = FlexDirection.Column;
        noteCols.Add(listColBox);

        // 过滤当前分类的笔记
        string selectedCat = cats[currentNoteCategoryIndex];
        var filteredNotes = userTabletNotes.FindAll(n => currentNoteCategoryIndex == 0 || n.category == selectedCat);

        var listHeaderRow = new VisualElement();
        listHeaderRow.style.flexDirection = FlexDirection.Row;
        listHeaderRow.style.justifyContent = Justify.SpaceBetween;
        listHeaderRow.style.alignItems = Align.Center;
        listHeaderRow.style.marginBottom = 12;
        listColBox.Add(listHeaderRow);

        var listTitleLbl = new Label(selectedCat);
        listTitleLbl.style.fontSize = 17; listTitleLbl.style.color = InkPrimary;
        listTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
        listTitleLbl.style.unityFontDefinition = Fd();
        listHeaderRow.Add(listTitleLbl);

        var countLbl = new Label($"共 {filteredNotes.Count} 篇");
        countLbl.style.fontSize = 12; countLbl.style.color = InkTertiary;
        countLbl.style.unityFontDefinition = Fd();
        listHeaderRow.Add(countLbl);

        var listCol = new ScrollView();
        listCol.style.flexGrow = 1;
        listCol.verticalScrollerVisibility = ScrollerVisibility.Hidden;
        listCol.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        listColBox.Add(listCol);

        // 若当前未选或选中笔记不在列表中，默认选中第一篇
        if (filteredNotes.Count > 0 && !filteredNotes.Exists(n => n.id == currentSelectedNoteId))
        {
            currentSelectedNoteId = filteredNotes[0].id;
        }

        foreach (var n in filteredNotes)
        {
            bool isSelected = (n.id == currentSelectedNoteId);
            var nCard = new VisualElement();
            nCard.style.backgroundColor = isSelected ? new Color(1f, 0.98f, 0.94f, 1f) : SurfaceCard;
            nCard.style.borderTopLeftRadius = RadiusCard; nCard.style.borderTopRightRadius = RadiusCard;
            nCard.style.borderBottomLeftRadius = RadiusCard; nCard.style.borderBottomRightRadius = RadiusCard;
            nCard.style.borderTopWidth = 1; nCard.style.borderBottomWidth = 1;
            nCard.style.borderLeftWidth = isSelected ? 3 : 1; nCard.style.borderRightWidth = 1;
            nCard.style.borderTopColor = isSelected ? AccentSystem : BorderDivider;
            nCard.style.borderBottomColor = isSelected ? AccentSystem : BorderDivider;
            nCard.style.borderLeftColor = isSelected ? AccentSystem : BorderDivider;
            nCard.style.borderRightColor = isSelected ? AccentSystem : BorderDivider;
            nCard.style.paddingLeft = 14; nCard.style.paddingRight = 14;
            nCard.style.paddingTop = 12; nCard.style.paddingBottom = 12;
            nCard.style.marginBottom = 10;
            nCard.pickingMode = PickingMode.Position;
            listCol.Add(nCard);

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.alignItems = Align.Center;
            topRow.style.justifyContent = Justify.SpaceBetween;
            nCard.Add(topRow);

            var nt = new Label(n.title);
            nt.style.fontSize = 14; nt.style.color = InkPrimary;
            nt.style.unityFontStyleAndWeight = FontStyle.Bold;
            nt.style.unityFontDefinition = Fd();
            nt.style.flexGrow = 1;
            topRow.Add(nt);

            var catTag = BuildTagPill(n.category, new Color(0.72f, 0.52f, 0.23f, 0.12f), AccentSystem, 10f);
            catTag.style.marginLeft = 6;
            topRow.Add(catTag);

            var nd = new Label(n.date + " · " + n.author);
            nd.style.fontSize = 11; nd.style.color = InkTertiary; nd.style.unityFontDefinition = Fd();
            nd.style.marginTop = 3;
            nCard.Add(nd);

            var snippet = n.content.Length > 36 ? n.content.Substring(0, 36) + "..." : n.content;
            var ns = new Label(snippet);
            ns.style.fontSize = 12; ns.style.color = InkSecondary; ns.style.unityFontDefinition = Fd();
            ns.style.whiteSpace = WhiteSpace.Normal;
            ns.style.marginTop = 5;
            nCard.Add(ns);

            int noteId = n.id;
            nCard.RegisterCallback<ClickEvent>(_ =>
            {
                currentSelectedNoteId = noteId;
                BuildNotesApp(win);
            });
        }

        // 中栏底端：新建笔记按钮（现代胶囊药丸风格）
        var newNoteBtn = new Button(() =>
        {
            string catToAssign = currentNoteCategoryIndex == 0 ? "运营备忘" : (currentNoteCategoryIndex == 1 ? "剧情书签" : cats[currentNoteCategoryIndex]);
            var newNote = new TabletNoteItem
            {
                id = (int)(System.DateTime.UtcNow.Ticks % 1000000),
                category = catToAssign,
                title = "新备忘录 " + System.DateTime.Now.ToString("MM-dd HH:mm"),
                date = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                author = "林彪悍",
                content = "在此输入新的笔记与运营日志内容...",
                isSystemGenerated = false
            };
            userTabletNotes.Insert(0, newNote);
            currentSelectedNoteId = newNote.id;
            SaveUserTabletNotes();
            BuildNotesApp(win);
            ShowToast("已新建一条备忘录。");
        }) { text = "＋ 新建笔记" };
        newNoteBtn.style.height = 38;
        newNoteBtn.style.fontSize = 13; newNoteBtn.style.unityFontDefinition = Fd();
        newNoteBtn.style.backgroundColor = AccentSystem;
        newNoteBtn.style.color = Color.white;
        newNoteBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
        newNoteBtn.style.borderTopLeftRadius = RadiusPill; newNoteBtn.style.borderTopRightRadius = RadiusPill;
        newNoteBtn.style.borderBottomLeftRadius = RadiusPill; newNoteBtn.style.borderBottomRightRadius = RadiusPill;
        newNoteBtn.style.borderTopWidth = 0; newNoteBtn.style.borderBottomWidth = 0;
        newNoteBtn.style.borderLeftWidth = 0; newNoteBtn.style.borderRightWidth = 0;
        newNoteBtn.style.marginTop = 10;
        listColBox.Add(newNoteBtn);

        // ===== 右栏：纯白编辑器卡片`;

code = code.replace(oldNotesRegex, newNotesCode);

// Add Pin to Island button in right pane
if (!code.includes('pinIslandBtn')) {
    code = code.replace(
        'btnRow.Add(saveBtn);',
        `btnRow.Add(saveBtn);

            var pinIslandBtn = new Button(() =>
            {
                RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.Instance?.RegisterSession(new RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandSession
                {
                    AppType = RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandAppType.DispatchAlert,
                    Priority = 95,
                    Title = curNote.title,
                    Subtitle = "便签备忘置顶 · " + curNote.category,
                    Metric = "📌 置顶备忘",
                    AccentColor = AccentSystem
                });
                ShowToast("📌 笔记已置顶挂载到小米超级岛！");
            }) { text = "📌 挂载超级岛" };
            pinIslandBtn.style.height = 34;
            pinIslandBtn.style.paddingLeft = 12; pinIslandBtn.style.paddingRight = 12;
            pinIslandBtn.style.fontSize = 12; pinIslandBtn.style.unityFontDefinition = Fd();
            pinIslandBtn.style.backgroundColor = SurfaceHover;
            pinIslandBtn.style.color = InkPrimary;
            pinIslandBtn.style.borderTopLeftRadius = RadiusPill; pinIslandBtn.style.borderTopRightRadius = RadiusPill;
            pinIslandBtn.style.borderBottomLeftRadius = RadiusPill; pinIslandBtn.style.borderBottomRightRadius = RadiusPill;
            pinIslandBtn.style.borderTopWidth = 0; pinIslandBtn.style.borderBottomWidth = 0;
            pinIslandBtn.style.borderLeftWidth = 0; pinIslandBtn.style.borderRightWidth = 0;
            pinIslandBtn.style.marginLeft = 8;
            btnRow.Add(pinIslandBtn);`
    );
}

fs.writeFileSync(notesFile, code, 'utf8');
console.log('Successfully updated TabletNotesAppUI.cs with modern left rail, voice record pill, and pin to island!');
