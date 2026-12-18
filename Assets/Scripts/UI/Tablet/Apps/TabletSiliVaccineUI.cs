using System;
using System.Collections.Generic;
using RailwayRenaissance.UI.Tablet.SystemShell;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    internal sealed class TabletSiliVaccineUI
    {
        const string HistoryKey = "Tablet.SiliVaccine.History.v1";
        const string Rules = "本地规则 1";
        const int MaxRecords = 20;
        static readonly Color Navy = new Color32(22, 48, 73, 255);
        static readonly Color Paper = new Color32(241, 243, 244, 255);
        static readonly Color Muted = new Color32(69, 90, 110, 255);
        static readonly Color Red = new Color32(158, 43, 45, 255);
        static readonly Color Green = new Color32(34, 108, 83, 255);
        static readonly Color Pale = new Color32(226, 234, 239, 255);

        [Serializable]
        private sealed class CheckResult
        {
            public string title;
            public string detail;
            public bool warning;

            public CheckResult(string title, string detail, bool warning = false)
            {
                this.title = title;
                this.detail = detail;
                this.warning = warning;
            }
        }

        [Serializable]
        private sealed class ScanRecord
        {
            public string date;
            public string scope;
            public string rules;
            public List<CheckResult> checks = new();
            public int Warnings => checks.FindAll(result => result.warning).Count;
        }

        [Serializable]
        private sealed class ScanHistory { public List<ScanRecord> records = new(); }

        enum Page { Overview, Scan, History }
        readonly VisualElement root = new() { name = "sili-vaccine" };
        readonly ScrollView content = new();
        readonly Button[] tabs = new Button[3];
        readonly ScanHistory history;
        Page current;
        ScanRecord running;
        IVisualElementScheduledItem batch;
        int stepCount;
        bool historyReadable = true;
        bool historyWriteFailed;

        internal static void Build(VisualElement host) => _ = new TabletSiliVaccineUI(host);

        private TabletSiliVaccineUI(VisualElement host)
        {
            history = LoadHistory();
            root.style.flexGrow = 1;
            root.style.minHeight = 0;
            root.style.backgroundColor = Paper;
            host.Add(root);

            var title = MakeSection(root, Navy);
            title.style.borderBottomWidth = 3;
            title.style.borderBottomColor = Red;
            title.style.flexDirection = FlexDirection.Row;
            title.style.alignItems = Align.Center;
            var shield = new TabletIconElement(TabletIconKind.Shield, 31, Color.white);
            shield.style.marginRight = 14;
            title.Add(shield);
            var heading = new VisualElement();
            heading.Add(Text("白头疫苗", 24, Color.white, true));
            heading.Add(Text("SiliVaccine 8.2  ·  阿里郎终端检查", 12, Pale));
            title.Add(heading);

            var nav = MakeSection(root, Color.white);
            nav.style.flexDirection = FlexDirection.Row;
            AddTab(nav, Page.Overview, "总览", "overview");
            AddTab(nav, Page.Scan, "扫描", "scan");
            AddTab(nav, Page.History, "防护记录", "history");
            content.style.flexGrow = 1;
            content.style.minHeight = 0;
            content.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            content.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            content.contentContainer.style.paddingLeft = content.contentContainer.style.paddingRight = 18;
            content.contentContainer.style.paddingTop = 16;
            root.Add(content);
            root.RegisterCallback<DetachFromPanelEvent>(_ => CancelScan());
            Open(Page.Overview);
        }

        void AddTab(VisualElement nav, Page page, string label, string name)
        {
            var tab = ActionButton(label, "sili-tab-" + name, () => Open(page));
            tab.style.flexGrow = 1;
            tabs[(int)page] = tab;
            nav.Add(tab);
        }

        void Open(Page page)
        {
            current = page;
            content.scrollOffset = Vector2.zero;
            Render();
        }

        void Render()
        {
            foreach (Page page in Enum.GetValues(typeof(Page)))
            {
                var tab = tabs[(int)page];
                tab.style.backgroundColor = page == current ? Navy : Pale;
                tab.style.color = page == current ? Color.white : Navy;
            }
            content.Clear();
            switch (current)
            {
                case Page.Overview: RenderOverview(); break;
                case Page.Scan: RenderScan(); break;
                case Page.History: RenderHistory(); break;
            }
        }

        void RenderOverview()
        {
            var card = MakeSection(content, Color.white, margin: 10);
            var last = history.records.Count > 0 ? history.records[0] : null;
            card.Add(Text("终端检查", 14, Muted));
            card.Add(Text(last == null ? "尚未检查" : Summary(last), 25, last?.Warnings > 0 ? Red : Navy, true));
            card.Add(Text(last == null ? "检查阿里郎安装记录及平板数据。" : last.date + "  ·  " + last.scope, 14, Muted));
            var start = ActionButton(running == null ? "快速检查" : "查看扫描进度", "sili-quick",
                () => { if (running == null) StartScan(false); else Open(Page.Scan); }, true);
            start.style.alignSelf = Align.FlexStart;
            start.style.marginTop = 14;
            card.Add(start);

            var rules = MakeSection(content, Color.white, margin: 10);
            rules.Add(Text("检查规则", 17, Navy, true));
            rules.Add(Text(Rules + "  ·  安装记录、桌面布局和笔记存档", 14, Muted));
            AppendHistoryStatus();
        }

        void RenderScan()
        {
            var card = MakeSection(content, Color.white, margin: 10);
            card.Add(Text(running == null ? "选择扫描范围" : "正在检查 · " + running.scope, 21, Navy, true));
            if (running == null)
            {
                card.Add(Text("快速检查覆盖安装记录。完整检查还会读取桌面布局和笔记存档。", 14, Muted));
                var row = MakeActions(card);
                row.Add(ActionButton("快速检查", "sili-start-quick", () => StartScan(false)));
                row.Add(ActionButton("完整检查", "sili-start-full", () => StartScan(true), true));
                if (history.records.Count > 0)
                    card.Add(ActionButton("查看最近结果", "sili-latest-result", () => Open(Page.History)));
                if (historyWriteFailed)
                    card.Add(Text("最近结果仅保留在本次会话。", 13, Red));
                return;
            }
            var progress = TabletUIHelper.BuildProgressBar(running.checks.Count / (float)stepCount, Green, 5, Pale);
            progress.style.marginTop = 10;
            card.Add(progress);
            card.Add(Text($"{running.checks.Count} / {stepCount} 项已检查", 14, Muted));
            foreach (var check in running.checks) card.Add(Text(check.title + " · " + (check.warning ? "待核对" : "已完成"), 14, check.warning ? Red : Green));
            MakeActions(card).Add(ActionButton("取消扫描", "sili-cancel", () => { CancelScan(); Render(); }));
        }

        void RenderHistory()
        {
            var heading = MakeSection(content, Color.white, margin: 10);
            heading.Add(Text("防护记录", 21, Navy, true));
            heading.Add(Text(history.records.Count == 0 ? "完成一次检查后，结果会显示在这里。" : "展开记录查看每项检查结果。", 14, Muted));
            for (int i = 0; i < history.records.Count; i++)
            {
                var record = history.records[i];
                var card = MakeSection(content, Color.white, margin: 10);
                var details = new VisualElement { name = "sili-record-details-" + i };
                details.style.display = i == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                card.Add(ActionButton(record.scope + "  ·  " + Summary(record), "sili-record-" + i, () =>
                    details.style.display = details.style.display.value == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None));
                card.Add(details);
                details.Add(Text(record.date + "  ·  " + record.rules, 13, Muted));
                foreach (var result in record.checks)
                {
                    var line = Text(result.title + "  ·  " + result.detail, 14, result.warning ? Red : Navy);
                    line.style.marginTop = 9;
                    details.Add(line);
                }
            }
            AppendHistoryStatus();
        }

        void StartScan(bool full)
        {
            if (running != null) return;
            var steps = new List<Func<CheckResult>> { CheckReceipts };
            if (full)
            {
                steps.Add(() => TabletDesktopLayout.IsSavedLayoutReadable()
                    ? new CheckResult("桌面布局", "布局可读取")
                    : new CheckResult("桌面布局", "保存的布局无法读取", true));
                steps.Add(() => TabletNotesAppUI.TryCountSavedNotes(out int count)
                    ? new CheckResult("笔记存档", count + " 条记录可读取")
                    : new CheckResult("笔记存档", "保存的笔记无法读取", true));
            }
            stepCount = steps.Count;
            running = new ScanRecord { scope = full ? "完整检查" : "快速检查", rules = Rules };
            Open(Page.Scan);
            batch = root.schedule.Execute(() =>
            {
                if (running == null) return;
                running.checks.Add(steps[running.checks.Count]());
                if (running.checks.Count != steps.Count)
                {
                    if (current == Page.Scan) Render();
                    return;
                }
                var completed = running;
                CancelScan();
                completed.date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                history.records.Insert(0, completed);
                if (history.records.Count > MaxRecords) history.records.RemoveAt(MaxRecords);
                if (historyReadable) SaveHistory();
                if (current == Page.Scan) Open(Page.History);
                else Render();
            }).Every(200).StartingIn(200);
        }

        void CancelScan()
        {
            batch?.Pause();
            batch = null;
            running = null;
        }

        static CheckResult CheckReceipts()
        {
            int installed = 0;
            var invalid = new List<string>();
            foreach (var receipt in TabletArirangStoreUI.RecordedReceipts())
            {
                if (receipt.State == 1) installed++;
                else if (receipt.State != 0) invalid.Add(receipt.Title);
            }
            return invalid.Count == 0
                ? new CheckResult("阿里郎安装记录", $"{installed} 个已安装应用，记录格式正常")
                : new CheckResult("阿里郎安装记录", "记录格式待核对 · " + string.Join("、", invalid), true);
        }

        ScanHistory LoadHistory()
        {
            string saved = PlayerPrefs.GetString(HistoryKey, "");
            if (saved.Length == 0) return new ScanHistory();
            try
            {
                var loaded = JsonUtility.FromJson<ScanHistory>(saved);
                if (loaded?.records != null && !loaded.records.Exists(record =>
                    record?.checks == null || record.checks.Exists(check => check == null))) return loaded;
            }
            catch (ArgumentException) { }
            historyReadable = false;
            return new ScanHistory();
        }

        void SaveHistory()
        {
            try
            {
                PlayerPrefs.SetString(HistoryKey, JsonUtility.ToJson(history));
                PlayerPrefs.Save();
                historyWriteFailed = false;
            }
            catch (PlayerPrefsException) { historyWriteFailed = true; }
        }

        void AppendHistoryStatus()
        {
            if (!historyReadable || historyWriteFailed)
                content.Add(Text("历史记录暂不可写，本次结果只在当前会话显示。", 14, Red));
        }

        static string Summary(ScanRecord record) => record.Warnings == 0 ? "检查项正常" : record.Warnings + " 项待核对";

        static VisualElement MakeSection(VisualElement parent, Color color, int margin = 0)
        {
            var result = new VisualElement();
            result.style.backgroundColor = color;
            result.style.flexShrink = 0;
            result.style.paddingLeft = result.style.paddingRight = 18;
            result.style.paddingTop = result.style.paddingBottom = 14;
            result.style.marginBottom = margin;
            parent.Add(result);
            return result;
        }

        static VisualElement MakeActions(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.marginTop = 12;
            parent.Add(row);
            return row;
        }

        static Label Text(string value, int size, Color color, bool bold = false)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.fontSize = size;
            label.style.color = color;
            label.style.unityFontDefinition = bold ? TabletUIHelper.FdBold() : TabletUIHelper.Fd();
            return label;
        }

        static Button ActionButton(string label, string name, Action action, bool primary = false)
        {
            var button = new Button(action) { text = label, name = name };
            button.style.height = 40;
            button.style.marginRight = 6;
            button.style.paddingLeft = button.style.paddingRight = 14;
            button.style.backgroundColor = primary ? Navy : Pale;
            button.style.color = primary ? Color.white : Navy;
            button.style.unityFontDefinition = TabletUIHelper.FdBold();
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 0;
            button.style.borderTopLeftRadius = button.style.borderTopRightRadius =
                button.style.borderBottomLeftRadius = button.style.borderBottomRightRadius = 7;
            return button;
        }
    }
}
