using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using RailwayRenaissance.UI.Tablet.Account;
using RailwayRenaissance.UI.Tablet.SystemShell;
using static RailwayRenaissance.UI.Tablet.TabletUIHelper;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// 随身笔记、剧情书签、成就和最近一份站房日报。
    /// </summary>
    public static class TabletNotesAppUI
    {
    private static int currentNoteCategoryIndex;
    private static int currentSelectedNoteId = -1;
    private static string queryText = "";
    private static bool sidebarOpen = true;
    private static bool galleryView = true;
    private static bool editorOpen;
    private static bool sortByTitle;
    private static bool pendingOnly;
    private const string TaskCategory = "待办事项";
    private const string AccountAppId = "notes";
    private const string BookmarkCategory = "剧情书签";
    private sealed class WorkspaceState
    {
        public DayLoopController.DayReport Report;
        public Action RefreshBookmarks;
    }
    private static readonly List<string> Categories = new()
    {
        "全部笔记", BookmarkCategory, "运营备忘", "乘务日志", "机车定检", "成就里程碑", "待办事项"
    };
    private static readonly Dictionary<int, (string title, string content)> drafts = new();
    private static TextField noteTitleField;
    private static TextField noteBodyField;
    private static Label noteMetaLabel;

    public static void ReleaseTaskView(VisualElement root)
    {
        if (root == null)
        {
            noteTitleField = null;
            noteBodyField = null;
            noteMetaLabel = null;
            return;
        }
        if (noteTitleField != null && (root == noteTitleField || root.Contains(noteTitleField))) noteTitleField = null;
        if (noteBodyField != null && (root == noteBodyField || root.Contains(noteBodyField))) noteBodyField = null;
        if (noteMetaLabel != null && (root == noteMetaLabel || root.Contains(noteMetaLabel))) noteMetaLabel = null;
    }

    [System.Serializable]
    private class TabletNoteItem
    {
        public int id;
        public string category;
        public string title;
        public string date;
        public string author;
        public string content;
        public bool isSystemGenerated;
        public bool completed;
    }

    [System.Serializable]
    private class TabletNotesContainer
    {
        public List<TabletNoteItem> notes = new();
    }

    private static List<TabletNoteItem> userTabletNotes;

    internal static bool TryCountSavedNotes(out int count)
    {
        count = 0;
        string json = PlayerPrefs.GetString("TabletNotes", "");
        if (json.Length == 0) return true;
        try
        {
            var notes = JsonUtility.FromJson<TabletNotesContainer>(json)?.notes;
            if (notes == null || notes.Exists(note => note == null)) return false;
            count = notes.Count;
            return true;
        }
        catch (ArgumentException) { return false; }
    }

    private static void LoadUserTabletNotes()
    {
        userTabletNotes = new List<TabletNoteItem>();
        string json = PlayerPrefs.GetString("TabletNotes", "");
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var container = JsonUtility.FromJson<TabletNotesContainer>(json);
                if (container != null && container.notes != null)
                {
                    userTabletNotes = container.notes;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[TabletNotes] Load failed: " + ex.Message);
            }
        }

        userTabletNotes.RemoveAll(note => note == null);
        int generatedId = -2;

        // 动态数据化联动（自动追加，不重复）：
        // 1. 自动抓取 AchievementManager 解锁列表
        var allAchs = AchievementManager.GetAll();
        if (allAchs != null)
        {
            foreach (var ach in allAchs)
            {
                if (ach.unlocked)
                {
                    string achTitle = $"★ 成就解锁：{ach.title}";
                    if (!userTabletNotes.Exists(n => n.title == achTitle))
                    {
                        userTabletNotes.Add(new TabletNoteItem
                        {
                            id = generatedId--,
                            category = "成就里程碑",
                            title = achTitle,
                            date = string.IsNullOrEmpty(ach.unlockedDate) ? RailwayRenaissance.UI.Tablet.TabletDateTime.Now.ToString("yyyy-MM-dd") : ach.unlockedDate,
                            author = "系统记录",
                            content = $"【荣誉成就已达成】\n\n成就名称：{ach.title}\n稀有度：{ach.rarity}\n达成描述：{ach.description}\n\n铁道总署特发此状，以资鼓励！",
                            isSystemGenerated = true
                        });
                    }
                }
            }
        }


    }

    private static void SaveUserTabletNotes()
    {
        if (userTabletNotes == null) return;
        var container = new TabletNotesContainer();
        foreach (var n in userTabletNotes)
        {
            if (!n.isSystemGenerated) // 仅持久化用户自建与编辑的笔记
                container.notes.Add(n);
        }
        string json = JsonUtility.ToJson(container);
        PlayerPrefs.SetString("TabletNotes", json);
        PlayerPrefs.Save();
    }

    private static Action<string> s_showToast;

    private static void ShowToast(string msg)
    {
        if (s_showToast != null) s_showToast(msg);
        else Debug.Log("[Notes] " + msg);
    }

    public static void RefreshDayReport(VisualElement win)
    {
        if (win?.Q("notes-workspace")?.userData is not WorkspaceState state) return;
        if (!state.Report.Equals(DayLoopController.LastReport)) BuildNotesApp(win);
        else state.RefreshBookmarks?.Invoke();
    }

    public static bool ReturnToOverview(VisualElement win)
    {
        if (win?.Q<Button>("notes-detail-back")?.userData is not Action back) return false;
        back();
        return true;
    }

    public static void BuildNotesApp(VisualElement win, Action<string> showToast = null)
    {
        if (showToast != null) s_showToast = showToast;
        ReleaseTaskView(win);
        win.Clear();
        if (userTabletNotes == null) LoadUserTabletNotes();

        const int reportId = int.MinValue;
        userTabletNotes.RemoveAll(note => note.id == reportId);
        if (DayLoopController.HasReport)
        {
            var report = DayLoopController.LastReport;
            userTabletNotes.Add(new TabletNoteItem
            {
                id = reportId,
                category = "运营备忘",
                title = $"第 {report.Day} 天运营日报",
                date = $"运营第 {report.Day} 天",
                author = "站房终端",
                content = $"结算后余额 {report.MoneyAfter:N0} 沙币\n净收支 {report.MoneyDelta:+#,0;-#,0;0} 沙币\n\n" +
                          string.Join("\n", new[] { report.EventTitle, report.EventDescription, report.OperationsStoryNotice }),
                isSystemGenerated = true
            });
        }

        var state = new WorkspaceState { Report = DayLoopController.LastReport };
        var workspace = new VisualElement { name = "notes-workspace", userData = state };
        BindToolMotion(workspace);
        workspace.RegisterCallback<GeometryChangedEvent>(evt =>
        {
            workspace.EnableInClassList("notes-compact", evt.newRect.width < 820);
            workspace.EnableInClassList("notes-narrow", evt.newRect.width < 620);
        });
        win.Add(workspace);

        var sidebar = new VisualElement { name = "notes-sidebar" };
        workspace.Add(sidebar);
        AddSurfaceLighting(sidebar, new Color32(125, 151, 128, 33), new Color32(10, 18, 15, 44));
        var sidebarHeader = new Label("分类") { name = "notes-sidebar-heading" };
        sidebarHeader.style.unityFontDefinition = FdBold();
        sidebar.Add(sidebarHeader);
        var folders = new ScrollView { name = "notes-folders", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
        sidebar.Add(folders);

        var main = new VisualElement { name = "notes-main" };
        workspace.Add(main);
        var toolbar = new VisualElement { name = "notes-toolbar" };
        main.Add(toolbar);

        var search = new TextField { name = "notes-search", value = queryText, textEdition = { placeholder = "搜索标题和正文" } };
        search.style.unityFontDefinition = Fd();
        var searchBox = new VisualElement { name = "notes-search-box" };
        searchBox.Add(new TabletIconElement(TabletIconKind.Search, 19, InkSecondary));
        searchBox.Add(search);

        var heading = new Label { name = "notes-view-title" };
        heading.style.unityFontDefinition = FdBold();

        var cols = new VisualElement { name = "notes-content" };
        main.Add(cols);
        var list = new ScrollView { name = "notes-list", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
        cols.Add(list);
        var items = new VisualElement { name = "notes-items" };
        list.Add(items);
        var editor = new VisualElement { name = "notes-editor" };
        cols.Add(editor);

        var footer = new VisualElement { name = "notes-footer" };
        main.Add(footer);

        Button ActionButton(string text, Action action, bool primary = false, bool danger = false)
        {
            var button = new Button(action) { text = text };
            button.style.unityFontDefinition = FdBold();
            button.AddToClassList("notes-action");
            button.EnableInClassList("notes-action-primary", primary);
            button.EnableInClassList("notes-action-danger", danger);
            return button;
        }

        string Title(TabletNoteItem note)
        {
            string title = drafts.TryGetValue(note.id, out var draft) ? draft.title : note.title;
            return string.IsNullOrWhiteSpace(title) ? "未命名笔记" : title;
        }

        var bookmarks = TabletBookmarksUI.GetAll();
        bool IsTaskPage() => Categories[currentNoteCategoryIndex] == TaskCategory;
        bool IsBookmarkPage() => Categories[currentNoteCategoryIndex] == BookmarkCategory;
        bool IsGallery() => galleryView && !editorOpen && !IsTaskPage() && !IsBookmarkPage();
        void RefreshBookmarks()
        {
            if (currentNoteCategoryIndex != 0 && !IsBookmarkPage()) return;
            var latest = TabletBookmarksUI.GetAll();
            if (latest.Count == bookmarks.Count)
            {
                bool same = true;
                for (int i = 0; i < latest.Count && same; i++)
                    same = ReferenceEquals(latest[i], bookmarks[i]);
                if (same) return;
            }
            bookmarks = latest;
            Refresh();
        }
        state.RefreshBookmarks = RefreshBookmarks;

        Button Tool(string label, string name, TabletIconKind icon, Action action)
        {
            var button = new Button(action) { name = name, tooltip = label };
            button.AddToClassList("notes-tool");
            SetButtonIcon(button, icon, 22, InkPrimary);
            return button;
        }

        void ApplyCardWidths()
        {
            if (!IsGallery()) return;
            float width = list.contentViewport.layout.width;
            if (float.IsNaN(width) || width < 1) return;
            int columnCount = Mathf.Clamp(Mathf.FloorToInt(width / 210f), 1, 5);
            foreach (var card in items.Children())
                if (card.ClassListContains("notes-card"))
                    card.style.width = Mathf.Floor((width - 12f * columnCount) / columnCount);
        }
        list.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => ApplyCardWidths());

        void RenderSidebar()
        {
            folders.Clear();
            void AddFolder(int index, TabletIconKind icon)
            {
                string name = Categories[index];
                var button = new Button(() =>
                {
                    currentNoteCategoryIndex = index;
                    currentSelectedNoteId = -1;
                    editorOpen = false;
                    list.scrollOffset = Vector2.zero;
                    Refresh();
                }) { name = "notes-folder-" + index };
                button.AddToClassList("notes-folder");
                button.EnableInClassList("notes-folder-selected", index == currentNoteCategoryIndex);
                button.Add(new TabletIconElement(icon, 20, new Color(.83f, .72f, .50f)));
                var label = new Label(name) { pickingMode = PickingMode.Ignore };
                label.style.unityFontDefinition = Fd();
                label.AddToClassList("notes-folder-label");
                button.Add(label);
                int count = name == BookmarkCategory ? bookmarks.Count :
                    index == 0 ? userTabletNotes.Count : userTabletNotes.FindAll(n => n.category == name).Count;
                var total = new Label(count.ToString()) { pickingMode = PickingMode.Ignore };
                total.AddToClassList("notes-folder-count");
                button.Add(total);
                folders.Add(button);
            }

            AddFolder(0, TabletIconKind.Note);
            AddFolder(Categories.IndexOf(TaskCategory), TabletIconKind.Check);
            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.AddToClassList("notes-folder-divider");
            folders.Add(divider);
            for (int i = 1; i < Categories.Count - 1; i++)
                AddFolder(i, Categories[i] == BookmarkCategory ? TabletIconKind.Bookmark : TabletIconKind.Folder);
        }

        void RenderList(IReadOnlyList<TabletNoteItem> notes)
        {
            bool grid = IsGallery();
            items.EnableInClassList("notes-grid", grid);
            items.Clear();
            if (IsBookmarkPage())
            {
                items.Add(TabletBookmarksUI.BuildShelf(bookmarks, queryText, ShowToast, onChanged: () =>
                {
                    bookmarks = TabletBookmarksUI.GetAll();
                    Refresh();
                }));
                if (notes.Count != 0)
                {
                    var legacy = new Label("同类笔记");
                    legacy.style.unityFontDefinition = FdBold();
                    legacy.AddToClassList("notes-empty");
                    items.Add(legacy);
                }
            }
            else if (currentNoteCategoryIndex == 0 && !editorOpen && string.IsNullOrWhiteSpace(queryText) && bookmarks.Count > 0)
            {
                var highlight = new VisualElement { name = "notes-bookmark-highlight" };
                highlight.AddToClassList("story-bookmark-highlight");
                var access = ActionButton("剧情书签　›", () =>
                {
                    currentNoteCategoryIndex = Categories.IndexOf(BookmarkCategory);
                    list.scrollOffset = Vector2.zero;
                    Refresh();
                });
                access.name = "notes-open-bookmarks";
                highlight.Add(access);
                var bookmark = bookmarks.Find(BookmarkManager.IsPlayable) ?? bookmarks[0];
                highlight.Add(TabletBookmarksUI.BuildCard(bookmark, ShowToast));
                items.Add(highlight);
            }
            if (IsBookmarkPage() && notes.Count == 0) return;
            if (notes.Count == 0)
            {
                var empty = new Label(string.IsNullOrWhiteSpace(queryText) ? "暂无记录" : "没有匹配的笔记");
                empty.AddToClassList("notes-empty");
                empty.style.unityFontDefinition = Fd();
                items.Add(empty);
                return;
            }

            foreach (var note in notes)
            {
                var row = new VisualElement();
                row.AddToClassList(grid ? "notes-card" : "notes-entry");
                row.EnableInClassList("notes-entry-selected", editorOpen && note.id == currentSelectedNoteId);
                var button = new Button(() =>
                {
                    currentSelectedNoteId = note.id;
                    editorOpen = true;
                    Refresh();
                }) { name = "notes-item-" + note.id, tooltip = Title(note) };
                button.AddToClassList("notes-entry-open");
                var title = new Label(Title(note)) { pickingMode = PickingMode.Ignore };
                title.AddToClassList("notes-list-title");
                title.style.unityFontDefinition = FdBold();
                button.Add(title);
                if (!IsTaskPage())
                {
                    string content = drafts.TryGetValue(note.id, out var draft) ? draft.content : note.content;
                    string preview = (content ?? "").Trim().Replace('\n', ' ').Replace('\r', ' ');
                    if (!string.IsNullOrWhiteSpace(preview))
                    {
                        var summary = new Label(preview.Length > 115 ? preview.Substring(0, 114) + "…" : preview)
                            { pickingMode = PickingMode.Ignore };
                        summary.AddToClassList("notes-list-preview");
                        summary.style.unityFontDefinition = Fd();
                        button.Add(summary);
                    }
                }
                var date = new Label(note.date) { pickingMode = PickingMode.Ignore };
                date.AddToClassList("notes-entry-date");
                date.style.unityFontDefinition = Fd();
                button.Add(date);
                if (IsTaskPage())
                    row.Add(Tool(note.completed ? "标为未完成" : "标为已完成", "notes-task-" + note.id,
                        note.completed ? TabletIconKind.Check : TabletIconKind.Square, () => ToggleTask(note)));
                row.Add(button);
                items.Add(row);
            }
            ApplyCardWidths();
        }

        void ToggleTask(TabletNoteItem note)
        {
            note.completed = !note.completed;
            SaveUserTabletNotes();
            if (note.id == currentSelectedNoteId) editor.userData = null;
            Refresh();
        }

        void Refresh()
        {
            string query = search.value?.Trim() ?? "";
            string category = Categories[currentNoteCategoryIndex];
            var notes = userTabletNotes.FindAll(note =>
            {
                if (currentNoteCategoryIndex != 0 && note.category != category) return false;
                if (IsTaskPage() && pendingOnly && note.completed) return false;
                string content = drafts.TryGetValue(note.id, out var draft) ? draft.content : note.content;
                return Title(note).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (content ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            });
            if (sortByTitle)
                notes.Sort((left, right) => string.Compare(Title(left), Title(right), StringComparison.CurrentCulture));
            else
                notes.Sort((left, right) => string.CompareOrdinal(right.date, left.date));

            if (editorOpen && !notes.Exists(note => note.id == currentSelectedNoteId))
                editorOpen = false;
            workspace.EnableInClassList("notes-detail", editorOpen);
            sidebar.style.display = sidebarOpen ? new StyleEnum<DisplayStyle>(StyleKeyword.Null) : DisplayStyle.None;
            editor.style.display = editorOpen ? DisplayStyle.Flex : DisplayStyle.None;
            heading.text = category;
            if (editorOpen)
            {
                var selected = notes.Find(note => note.id == currentSelectedNoteId);
                if (!Equals(editor.userData, currentSelectedNoteId))
                {
                    editor.userData = currentSelectedNoteId;
                    RenderEditor(selected);
                }
            }
            else if (editor.childCount > 0)
            {
                ReleaseTaskView(editor);
                editor.Clear();
                editor.userData = null;
            }
            RenderSidebar();
            RenderList(notes);
            var viewButton = toolbar.Q<Button>("notes-view");
            if (viewButton != null)
            {
                viewButton.SetEnabled(!IsTaskPage() && !IsBookmarkPage());
                viewButton.tooltip = galleryView ? "切换到列表" : "切换到卡片";
                viewButton.Q<TabletIconElement>().Kind = galleryView ? TabletIconKind.Apps : TabletIconKind.Note;
            }
            toolbar.Q<Button>("notes-filter").style.display = IsTaskPage() ? DisplayStyle.Flex : DisplayStyle.None;
            toolbar.Q<Button>("notes-filter").text = pendingOnly ? "未完成" : "全部状态";
            footer.style.display = IsBookmarkPage() ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void RenderEditor(TabletNoteItem note)
        {
            ReleaseTaskView(editor);
            editor.Clear();
            if (note == null)
            {
                editor.Add(new Label("新建笔记，或试试其他分类。"));
                return;
            }

            RevealToolPane(editor);
            var header = new VisualElement();
            header.AddToClassList("notes-editor-header");
            void Back()
            {
                editorOpen = false;
                Refresh();
            }
            var back = new Button(Back)
            {
                name = "notes-detail-back",
                tooltip = "回到笔记总览",
                userData = (Action)Back
            };
            back.AddToClassList("notes-detail-crumb");
            back.AddToClassList("tablet-local-back");
            back.style.unityFontDefinition = Fd();
            var arrow = new TabletIconElement(TabletIconKind.Back, 16, InkSecondary) { pickingMode = PickingMode.Ignore };
            arrow.style.marginRight = 4;
            back.Add(arrow);
            back.Add(new Label("笔记总览") { pickingMode = PickingMode.Ignore });
            header.Add(back);
            if (note.category == TaskCategory && !note.isSystemGenerated)
                header.Add(Tool(note.completed ? "标为未完成" : "标为已完成", "notes-complete",
                    note.completed ? TabletIconKind.Check : TabletIconKind.Square, () => ToggleTask(note)));
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.flexWrap = Wrap.Wrap;
            editor.Add(header);

            string Metadata() => $"{note.category} · {note.date} · {note.author}";
            var meta = new Label(Metadata());
            meta.style.fontSize = 14;
            meta.style.color = InkSecondary;
            meta.style.whiteSpace = WhiteSpace.Normal;
            meta.style.unityFontDefinition = Fd();
            meta.style.flexGrow = 1;
            meta.style.flexBasis = 140;
            noteMetaLabel = meta;
            header.Add(meta);

            var pin = ActionButton("置顶", () =>
            {
                var island = RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.Instance;
                if (island == null) return;
                island.RegisterSession(new RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandSession
                {
                    AppType = RailwayRenaissance.UI.Tablet.SystemShell.TabletSuperIsland.IslandAppType.DispatchAlert,
                    Priority = 95,
                    Title = Title(note),
                    Subtitle = note.category,
                    Metric = "置顶备忘",
                    AccentColor = AccentSystem
                });
                ShowToast("已置顶笔记");
            });
            pin.tooltip = "置顶笔记";
            pin.style.width = 44;
            SetButtonIcon(pin, TabletIconKind.Pin, 21, InkSecondary);
            header.Add(pin);

            if (!drafts.TryGetValue(note.id, out var values)) values = (note.title, note.content);
            var title = new TextField { name = "notes-title", value = values.title ?? "", isReadOnly = note.isSystemGenerated, textEdition = { placeholder = "标题" } };
            title.style.height = 50;
            title.style.fontSize = 22;
            title.style.unityFontDefinition = FdBold();
            noteTitleField = title;
            editor.Add(title);

            var body = new TextField { name = "notes-body", value = values.content ?? "", multiline = true, isReadOnly = note.isSystemGenerated, textEdition = { placeholder = "写点什么…" } };
            body.verticalScrollerVisibility = ScrollerVisibility.Auto;
            body.style.flexGrow = 1;
            body.style.minHeight = 0;
            body.style.fontSize = 17;
            body.style.unityFontDefinition = Fd();
            noteBodyField = body;
            editor.Add(body);
            if (note.isSystemGenerated) return;

            var status = new Label(drafts.ContainsKey(note.id) ? "未保存" : "") { name = "notes-save-status" };
            status.style.color = InkSecondary;
            status.style.fontSize = 14;
            status.style.unityFontDefinition = Fd();
            editor.Add(status);

            void UpdateDraft()
            {
                if (title.value == (note.title ?? "") && body.value == (note.content ?? ""))
                    drafts.Remove(note.id);
                else
                    drafts[note.id] = (title.value, body.value);
                status.text = drafts.ContainsKey(note.id) ? "未保存" : "";
            }

            void Save()
            {
                if (!drafts.ContainsKey(note.id)) return;
                note.title = string.IsNullOrWhiteSpace(title.value) ? "未命名笔记" : title.value.Trim();
                note.content = body.value;
                note.date = TabletDateTime.Now.ToString("yyyy-MM-dd HH:mm");
                title.SetValueWithoutNotify(note.title);
                drafts.Remove(note.id);
                SaveUserTabletNotes();
                meta.text = Metadata();
                Refresh();
                status.text = "已保存";
            }

            title.RegisterValueChangedCallback(_ => UpdateDraft());
            body.RegisterValueChangedCallback(_ => UpdateDraft());
            title.RegisterCallback<KeyDownEvent>(SaveShortcut, TrickleDown.TrickleDown);
            body.RegisterCallback<KeyDownEvent>(SaveShortcut, TrickleDown.TrickleDown);
            void SaveShortcut(KeyDownEvent evt)
            {
                if (evt.keyCode != KeyCode.S || !(evt.ctrlKey || evt.commandKey)) return;
                Save();
                evt.StopImmediatePropagation();
            }
            header.Add(ActionButton("保存", Save, primary: true));
            header.Add(ActionButton("删除", () =>
                RailwayRenaissance.UI.Tablet.SystemShell.TabletConfirmDialog.Show(win, "删除笔记", $"删除「{Title(note)}」？", "删除", () =>
                {
                    userTabletNotes.Remove(note);
                    drafts.Remove(note.id);
                    editorOpen = false;
                    SaveUserTabletNotes();
                    Refresh();
                }), danger: true));
        }

        toolbar.Add(Tool("展开或收起分类", "notes-toggle-sidebar", TabletIconKind.Sidebar, () => { sidebarOpen = !sidebarOpen; Refresh(); }));
        toolbar.Add(heading);
        toolbar.Add(searchBox);
        toolbar.Add(Tool("切换卡片和列表", "notes-view", TabletIconKind.Apps, () =>
        {
            galleryView = !galleryView;
            editorOpen = false;
            Refresh();
        }));
        var sort = Tool("按标题排序", "notes-sort", TabletIconKind.Clock, () =>
        {
            sortByTitle = !sortByTitle;
            var button = toolbar.Q<Button>("notes-sort");
            button.tooltip = sortByTitle ? "按更新排序" : "按标题排序";
            button.Q<TabletIconElement>().Kind = sortByTitle ? TabletIconKind.Note : TabletIconKind.Clock;
            Refresh();
        });
        toolbar.Add(sort);
        var filter = ActionButton("全部状态", () => { pendingOnly = !pendingOnly; Refresh(); });
        filter.name = "notes-filter";
        toolbar.Add(filter);

        Button account = null;
        void RefreshAccountButton()
        {
            bool signed = TabletXiaomiSignIn.IsSignedIn(AccountAppId);
            account.tooltip = signed ? "笔记署名 · " + AccountService.DisplayName : "登录以使用账号署名";
            account.Clear();
            SetButtonIcon(account, TabletIconKind.Person, 22, signed ? TabletTheme.AccentOnLight : InkPrimary);
        }
        account = Tool("登录以使用账号署名", "notes-account", TabletIconKind.Person, () =>
        {
            if (TabletXiaomiSignIn.IsSignedIn(AccountAppId))
            {
                TabletConfirmDialog.Show(account, "退出笔记账号", "新建笔记将使用默认署名，已有署名保留。", "退出", () =>
                {
                    TabletXiaomiSignIn.SignOut(AccountAppId);
                    RefreshAccountButton();
                });
                return;
            }
            TabletXiaomiSignIn.Request(account, AccountAppId, "笔记", new Color(0.38f, 0.46f, 0.28f), ok =>
            {
                if (ok) RefreshAccountButton();
            }, TabletXiaomiSignIn.Verification.PasswordThenPhone);
        });
        RefreshAccountButton();
        toolbar.Add(account);

        var achievements = ActionButton("成就记录", () =>
        {
            ReleaseTaskView(win);
            TabletHistoryUI.BuildAchievements(win, () => BuildNotesApp(win));
        });
        achievements.name = "notes-achievements";
        sidebar.Add(achievements);
        var create = ActionButton("＋ 新建", () =>
        {
            var note = new TabletNoteItem
            {
                id = NextNoteId(),
                category = currentNoteCategoryIndex == 0 ? "运营备忘" : Categories[currentNoteCategoryIndex],
                title = "",
                content = "",
                author = TabletXiaomiSignIn.IsSignedIn(AccountAppId) ? AccountService.DisplayName : "林彪悍",
                date = TabletDateTime.Now.ToString("yyyy-MM-dd HH:mm")
            };
            userTabletNotes.Insert(0, note);
            SaveUserTabletNotes();
            queryText = "";
            search.SetValueWithoutNotify("");
            currentSelectedNoteId = note.id;
            editorOpen = true;
            Refresh();
            noteTitleField?.Focus();
        }, primary: true);
        create.name = "notes-new";
        footer.Add(create);
        search.RegisterValueChangedCallback(evt => { queryText = evt.newValue; Refresh(); });
        Refresh();
    }

    private static int NextNoteId()
    {
        int id = 1;
        while (userTabletNotes.Exists(note => note.id == id)) id++;
        return id;
    }
    }
}
