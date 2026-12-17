using System;
using UnityEngine;
using UnityEngine.UIElements;
using RailwayRenaissance.UI.Tablet.SystemShell;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    internal sealed class TabletArirangStoreUI
    {
        internal static readonly Color Paper = new Color32(238, 243, 248, 255);
        static readonly Color Card = new Color32(252, 253, 255, 255);
        static readonly Color Ink = new Color32(19, 54, 84, 255);
        static readonly Color Muted = new Color32(67, 89, 105, 255);
        static readonly Color Vermilion = new Color32(169, 45, 50, 255);
        static readonly Color Line = new Color32(184, 201, 216, 255);
        static readonly Color Ice = new Color32(213, 234, 250, 255);
        const string InstallPrefix = "Tablet.Arirang.Receipt.";
        static Font chosonFont;

        readonly struct Entry
        {
            public readonly string Id, Title, Version, Issuer, Summary, Content, Choson;
            public readonly TabletIconKind Icon;
            public readonly Color32 Color;

            public Entry(string id, string title, string version, string issuer, string summary,
                string content, TabletIconKind icon, Color32 color, string choson = "")
            {
                Id = id; Title = title; Version = version; Issuer = issuer;
                Summary = summary; Content = content; Icon = icon; Color = color; Choson = choson;
            }
        }

        static readonly Entry Training = new("training", "白头教育", "3.0", "白头铁路技术教研室", "铁路技术培训与站务手册",
            "站务实务 · 发车前确认\n\n先核对发车计划和车次，再确认站台作业人员已离开危险区域。与司机复诵发车指令，发现信号、车辆或线路状态有疑问时，先停止发车程序，再报告值班员。",
            TabletIconKind.Train, new Color32(137, 78, 39, 255), "백두교육");

        static readonly Entry[] Catalogue =
        {
            new(TabletChineseInputRules.PackageId, "朝鲜输入法", "1.0", "光明内网应用发行中心", "在平板上自动处理中文用词",
                "安装后，平板各应用里的中文文本输入会按词表自动替换或遮除。可在下方试输，卸载后关闭处理。",
                TabletIconKind.Keyboard, new Color32(25, 102, 153, 255), "조선글입력기"),
            new("map", "平壤交通图册", "2.0", "黎明地理与三兴技术交流社", "平壤市内地点索引",
                "按交通、文体和公共设施查询平壤地点。此为平壤离线节选。",
                TabletIconKind.Map, new Color32(47, 92, 94, 255), "길동무"),
            new("manmulsang", "万物商", "平板版", "燕丰商业信息技术中心", "家用商品目录",
                "平板样本目录收录文具、布匹和日用品。可打开分类查看货品。",
                TabletIconKind.Cube, new Color32(169, 65, 47, 255), "만물상"),
            new("manbang", "万方节目表", "平板版", "内网电视节目服务", "节目单与时段查询",
                "点选时段查看当日节目单。平板版为离线节目指南。",
                TabletIconKind.Play, new Color32(65, 97, 153, 255), "만방"),
            Training,
            new("news", "阿里郎新闻", "1.0", "阿里郎编辑部", "地方消息与运输通报",
                "雾峰地方铁路恢复试运行。站房今日开放时刻问询，旅客可在候车室查看停站安排。山区线路的临时变更，以站房张贴的通知为准。",
                TabletIconKind.Note, new Color32(143, 49, 42, 255), "아리랑소식"),
            new("wiki", "主体百科", "2.0", "科学文化资料室", "工农业知识与技术名词",
                "轨距是两股钢轨工作边之间的距离。测量时使用专用轨距尺，并在同一断面记录读数，便于日后比对。",
                TabletIconKind.Encyclopedia, new Color32(49, 84, 104, 255), "주체백과"),
            new("music", "朝鲜音乐", "1.3", "铁路工人文化馆", "工人联欢曲目与节目单",
                "雾峰站工人联欢会曲目册。开场为《阿里郎》，随后为站务组口琴合奏与机务段合唱。末页留作各站补记地方曲目。",
                TabletIconKind.MusicNote, new Color32(81, 96, 68, 255), "조선음악")
        };

        readonly VisualElement main = new() { name = "arirang-store" };
        readonly VisualElement cataloguePage = new();
        readonly VisualElement list = new();
        readonly ScrollView scroll = new(ScrollViewMode.Vertical);
        readonly TextField search = new() { name = "arirang-search" };
        readonly VisualElement hero;
        readonly VisualElement detail = new();
        readonly Button browseButton, receiptsButton;
        readonly Action<string> launchApp;
        bool receiptsOnly;
        bool compact;
        Vector2 catalogueScroll;

        public static void Build(VisualElement host, Action<string> launchApp) => _ = new TabletArirangStoreUI(host, launchApp);

        TabletArirangStoreUI(VisualElement host, Action<string> launchApp)
        {
            this.launchApp = launchApp;
            main.style.flexGrow = 1;
            main.style.backgroundColor = Paper;
            host.Add(main);

            var masthead = new VisualElement();
            masthead.style.backgroundColor = Ink;
            masthead.style.borderBottomWidth = 3;
            masthead.style.borderBottomColor = Vermilion;
            masthead.style.flexDirection = FlexDirection.Row;
            masthead.style.alignItems = Align.Center;
            Pad(masthead, 19, 6);
            var seal = Icon(TabletIconKind.Apps, 37, Color.white, Vermilion);
            seal.style.marginRight = 12;
            masthead.Add(seal);
            var title = new VisualElement();
            title.Add(Text("阿里郎应用商店", 23, Card, bold: true));
            masthead.Add(title);
            var issuing = Text("光明内网 · 核准发行", 13, Ice);
            issuing.style.marginLeft = StyleKeyword.Auto;
            masthead.Add(issuing);
            main.Add(masthead);

            var tools = new VisualElement();
            tools.style.flexDirection = FlexDirection.Row;
            tools.style.alignItems = Align.Center;
            tools.style.borderBottomWidth = 1;
            tools.style.borderBottomColor = Line;
            tools.style.flexShrink = 0;
            Pad(tools, 18, 8);
            browseButton = Control("应用", () => SelectShelf(false));
            receiptsButton = Control("已安装", () => SelectShelf(true));
            browseButton.name = "arirang-browse-tab";
            receiptsButton.name = "arirang-receipts-tab";
            tools.Add(browseButton);
            tools.Add(receiptsButton);
            var lookup = new VisualElement();
            lookup.style.flexDirection = FlexDirection.Row;
            lookup.style.alignItems = Align.Center;
            lookup.style.flexGrow = 1;
            lookup.style.maxWidth = 344;
            lookup.style.marginLeft = StyleKeyword.Auto;
            lookup.Add(new TabletIconElement(TabletIconKind.Search, 17, Muted));
            search.tooltip = "搜索应用名称、发布单位或简介";
            search.textEdition.placeholder = "搜索应用";
            search.style.flexGrow = 1;
            search.style.minWidth = 0;
            search.style.unityFontDefinition = ChosonFont();
            search.style.fontSize = 15;
            var input = search.Q("unity-text-input");
            if (input != null)
            {
                input.style.backgroundColor = Card;
                input.style.color = Ink;
                Outline(input, Line, 4);
            }
            search.RegisterValueChangedCallback(_ =>
            {
                scroll.scrollOffset = Vector2.zero;
                RenderCatalogue();
            });
            lookup.Add(search);
            tools.Add(lookup);
            cataloguePage.Add(tools);

            scroll.name = "arirang-catalogue-scroll";
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.style.flexGrow = 1;
            Pad(scroll.contentContainer, 20, 14);
            hero = Featured();
            scroll.Add(hero);
            scroll.Add(list);
            cataloguePage.style.flexGrow = 1;
            cataloguePage.Add(scroll);
            main.Add(cataloguePage);

            detail.style.flexGrow = 1;
            detail.style.display = DisplayStyle.None;
            main.Add(detail);
            main.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                bool narrow = evt.newRect.width < 660f;
                if (narrow == compact) return;
                compact = narrow;
                list.style.flexDirection = compact ? FlexDirection.Column : FlexDirection.Row;
                RenderCatalogue();
            });
            list.style.flexDirection = FlexDirection.Row;
            list.style.flexWrap = Wrap.Wrap;
            SelectShelf(false);
        }

        VisualElement Featured()
        {
            var feature = new VisualElement { name = "arirang-featured" };
            feature.style.flexDirection = FlexDirection.Row;
            feature.style.backgroundColor = Ink;
            feature.style.height = 119;
            feature.style.flexShrink = 0;
            feature.style.marginBottom = 12;
            Outline(feature, Ink, 6);
            feature.style.overflow = Overflow.Hidden;
            var copy = new VisualElement();
            copy.style.flexGrow = 1;
            copy.style.flexBasis = 0;
            copy.style.justifyContent = Justify.Center;
            Pad(copy, 16, 10);
            copy.Add(Text("推荐应用 · 白头教育", 20, Card, bold: true));
            copy.Add(Text("铁路技术培训与站务手册", 13, Ice));
            var link = Control("查看应用  ›", () => ShowDetail(Training), true);
            link.name = "arirang-featured-open";
            link.style.alignSelf = Align.FlexStart;
            link.style.marginTop = 7;
            copy.Add(link);
            feature.Add(copy);
            var poster = new Image
            {
                image = Resources.Load<Texture2D>("ArirangStore/railway_training_poster"),
                scaleMode = ScaleMode.ScaleAndCrop,
                pickingMode = PickingMode.Ignore
            };
            poster.style.width = Length.Percent(49f);
            feature.Add(poster);
            return feature;
        }

        void SelectShelf(bool receipts)
        {
            receiptsOnly = receipts;
            MarkTab(browseButton, !receipts);
            MarkTab(receiptsButton, receipts);
            scroll.scrollOffset = Vector2.zero;
            RenderCatalogue();
        }

        void RenderCatalogue()
        {
            string query = search.value?.Trim() ?? "";
            hero.style.display = !receiptsOnly && query.Length == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            list.Clear();
            foreach (Entry item in Catalogue)
            {
                if (receiptsOnly && !HasReceipt(item)) continue;
                if (query.Length > 0 && !Matches(item, query)) continue;
                list.Add(BuildCard(item));
            }
            if (list.childCount == 0)
            {
                var empty = Text(query.Length > 0 ? "未找到匹配的应用" : "还没有安装应用", 17, Muted);
                empty.name = "arirang-empty";
                Pad(empty, 14, 24);
                list.Add(empty);
            }
        }

        VisualElement BuildCard(Entry item)
        {
            var card = new VisualElement();
            card.name = "arirang-entry-" + item.Id;
            card.style.backgroundColor = Card;
            Outline(card, Line, 5);
            card.style.height = 79;
            card.style.width = Length.Percent(compact ? 100f : 49f);
            card.style.marginLeft = 0;
            card.style.marginRight = compact ? new Length(0) : Length.Percent(1);
            card.style.marginBottom = 8;
            card.style.flexDirection = FlexDirection.Row;
            card.style.alignItems = Align.Center;
            Pad(card, 10, 6);
            var summary = Control("", () => ShowDetail(item));
            summary.name = "arirang-details-" + item.Id;
            summary.tooltip = item.Title + " · 查看应用详情";
            summary.style.flexDirection = FlexDirection.Row;
            summary.style.alignItems = Align.Center;
            summary.style.flexGrow = 1;
            summary.style.flexShrink = 1;
            summary.style.height = Length.Percent(100);
            summary.style.marginLeft = 0;
            summary.style.marginRight = 7;
            Outline(summary, Card, 4);
            Pad(summary, 0, 0);
            card.Add(summary);
            var glyph = Icon(item.Icon, 43, Card, item.Color);
            glyph.style.marginRight = 10;
            summary.Add(glyph);
            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.style.flexGrow = 1;
            body.style.minWidth = 0;
            body.Add(Text(item.Title, 18, Ink, bold: true));
            body.Add(Text(item.Summary, 13, Muted));
            summary.Add(body);
            var action = Control(HasReceipt(item) ? "打开" : "安装", () =>
            {
                if (HasReceipt(item)) launchApp(item.Title);
                else { SetInstalled(item, true); RenderCatalogue(); }
            }, true);
            action.name = "arirang-install-" + item.Id;
            action.style.width = 65;
            card.Add(action);
            return card;
        }

        void ShowDetail(Entry item)
        {
            catalogueScroll = scroll.scrollOffset;
            cataloguePage.style.display = DisplayStyle.None;
            BuildDetailFrame(receiptsOnly ? "返回已安装" : "返回应用", ReturnToCatalogue, out ScrollView page);
            var dossier = new VisualElement();
            dossier.style.backgroundColor = Card;
            Outline(dossier, Line, 6);
            Pad(dossier, 19, 16);
            var glyph = Icon(item.Icon, 52, Card, item.Color);
            glyph.style.marginBottom = 8;
            dossier.Add(glyph);
            dossier.Add(Text(item.Title, 29, Ink, bold: true));
            dossier.Add(ChosonText("原名  " + item.Choson, 14, Muted));
            dossier.Add(Text(item.Summary, 17, Muted));
            var metadata = Text(item.Issuer + "  ·  版本 " + item.Version, 14, Muted);
            metadata.style.marginTop = 7;
            dossier.Add(metadata);
            var status = Text(HasReceipt(item) ? "✓ 已安装" : "通过发行审核", 15, Vermilion, bold: true);
            status.name = "arirang-receipt-status";
            status.style.marginTop = 13;
            dossier.Add(status);
            var action = Control(HasReceipt(item) ? "打开" : "安装", null, true);
            action.name = "arirang-acquire";
            action.style.marginTop = 10;
            action.style.alignSelf = Align.FlexStart;
            action.clicked += () =>
            {
                if (HasReceipt(item)) launchApp(item.Title);
                else { SetInstalled(item, true); RefreshDetail(item); }
            };
            dossier.Add(action);
            if (HasReceipt(item))
            {
                var remove = Control("卸载", () => { SetInstalled(item, false); RefreshDetail(item); });
                remove.name = "arirang-uninstall";
                remove.style.alignSelf = Align.FlexStart;
                dossier.Add(remove);
            }
            page.Add(dossier);
        }

        void RefreshDetail(Entry item)
        {
            Vector2 previousScroll = catalogueScroll;
            ShowDetail(item);
            catalogueScroll = previousScroll;
        }

        void BuildDetailFrame(string backText, Action backAction, out ScrollView page)
        {
            detail.Clear();
            detail.style.display = DisplayStyle.Flex;
            var back = Control("‹  " + backText, backAction);
            back.AddToClassList("tablet-local-back");
            back.userData = backAction;
            back.style.alignSelf = Align.FlexStart;
            back.style.marginLeft = 20;
            back.style.marginTop = 10;
            detail.Add(back);
            page = new ScrollView(ScrollViewMode.Vertical);
            page.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            page.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            page.style.flexGrow = 1;
            Pad(page.contentContainer, 20, 12);
            page.contentContainer.style.paddingBottom = 40;
            detail.Add(page);
        }

        void ReturnToCatalogue()
        {
            detail.Clear();
            detail.style.display = DisplayStyle.None;
            cataloguePage.style.display = DisplayStyle.Flex;
            RenderCatalogue();
            scroll.schedule.Execute(() => scroll.scrollOffset = catalogueScroll);
        }

        static bool HasReceipt(Entry item) => PlayerPrefs.GetInt(InstallPrefix + item.Id, 0) == 1;

        static void SetInstalled(Entry item, bool installed)
        {
            if (installed) PlayerPrefs.SetInt(InstallPrefix + item.Id, 1);
            else PlayerPrefs.DeleteKey(InstallPrefix + item.Id);
            PlayerPrefs.Save();
            GameMainUI.RefreshArirangAppIcons(installed ? null : item.Title);
        }

        internal static System.Collections.Generic.IEnumerable<(string Title, int State)> RecordedReceipts()
        {
            foreach (Entry entry in Catalogue)
            {
                string key = InstallPrefix + entry.Id;
                if (PlayerPrefs.HasKey(key)) yield return (entry.Title, PlayerPrefs.GetInt(key, -1));
            }
        }

        internal static System.Collections.Generic.IEnumerable<string> InstalledApps()
        {
            foreach (Entry item in Catalogue)
                if (HasReceipt(item)) yield return item.Title;
        }

        internal static bool IsStoreApp(string name, out bool installed)
        {
            foreach (Entry item in Catalogue)
            {
                if (item.Title != name) continue;
                installed = HasReceipt(item);
                return true;
            }
            installed = false;
            return false;
        }

        internal static bool TryGetIcon(string name, out TabletIconKind icon, out Color color)
        {
            foreach (Entry item in Catalogue)
            {
                if (item.Title != name) continue;
                icon = item.Icon;
                color = item.Color;
                return true;
            }
            icon = TabletIconKind.Apps;
            color = Ink;
            return false;
        }

        internal static bool TryBuildInstalledApp(string name, VisualElement host, Action openStore)
        {
            foreach (Entry item in Catalogue)
            {
                if (item.Title != name || !HasReceipt(item)) continue;
                var app = new ScrollView(ScrollViewMode.Vertical) { name = "arirang-installed-" + item.Id };
                app.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                app.style.flexGrow = 1;
                app.style.backgroundColor = Paper;
                Pad(app.contentContainer, 20, 18);
                app.Add(Text(item.Issuer, 14, Muted));
                app.Add(Text(item.Summary, 24, Ink, bold: true));
                var article = Text(item.Content, 17, Ink);
                article.style.marginTop = 14;
                app.Add(article);
                if (item.Id == TabletChineseInputRules.PackageId)
                {
                    var info = Text($"已全局启用 · {TabletChineseInputRules.RuleCount} 条中文规则", 15, Vermilion, bold: true);
                    info.style.marginTop = 13;
                    app.Add(info);
                    var practice = new TextField
                    {
                        name = "arirang-input-test",
                        multiline = true,
                        textEdition = { placeholder = "试着输入「欧巴」或「快递单号」" }
                    };
                    practice.style.minHeight = 74;
                    practice.style.marginTop = 8;
                    practice.style.unityFontDefinition = TabletUIHelper.Fd();
                    app.Add(practice);
                }
                else if (item.Id == "map")
                    AddLocalIndex(app,
                        ("交通", "平壤站\n凯旋站"),
                        ("文体", "金日成体育场"),
                        ("公共设施", "金策工业综合大学"));
                else if (item.Id == "manmulsang")
                    AddLocalIndex(app,
                        ("文具", "装订练习本\n钢笔墨水\n木杆铅笔"),
                        ("布匹", "靛青棉布\n斜纹工作布"),
                        ("日用品", "折叠搪瓷杯\n铝制饭盒"));
                else if (item.Id == "manbang")
                    AddLocalIndex(app,
                        ("上午", "08:00 · 地方新闻\n09:30 · 山区气象观察"),
                        ("下午", "14:00 · 青年体育\n16:30 · 工艺教学"),
                        ("晚间", "19:00 · 新闻简报\n20:10 · 纪录短片"));
                else if (item.Id == "training")
                {
                    foreach (string step in new[] { "核对发车计划和车次", "确认站台作业区已清空", "与司机复诵发车指令" })
                    {
                        var check = new Toggle(step);
                        check.style.marginTop = 10;
                        check.style.unityFontDefinition = TabletUIHelper.Fd();
                        app.Add(check);
                    }
                }
                var store = Control("返回阿里郎商店", openStore);
                store.style.alignSelf = Align.FlexStart;
                store.style.marginTop = 20;
                app.Add(store);
                host.Add(app);
                return true;
            }
            return false;
        }

        static void AddLocalIndex(VisualElement host, params (string Name, string Entries)[] sections)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 12;
            var entries = Text(sections[0].Entries, 19, Ink);
            entries.style.backgroundColor = Card;
            Pad(entries, 12, 10);
            foreach (var section in sections)
                row.Add(Control(section.Name, () => entries.text = section.Entries));
            host.Add(row);
            host.Add(entries);
        }

        static bool Matches(Entry item, string query) =>
            item.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
            item.Choson.IndexOf(query, StringComparison.Ordinal) >= 0 ||
            item.Issuer.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
            item.Summary.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

        static Label Text(string value, int size, Color color, bool bold = false)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = color;
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityFontDefinition = bold ? TabletUIHelper.FdBold() : TabletUIHelper.Fd();
            return label;
        }

        static Label ChosonText(string value, int size, Color color)
        {
            var label = Text(value, size, color);
            label.style.unityFontDefinition = ChosonFont();
            return label;
        }

        static FontDefinition ChosonFont()
        {
            if (chosonFont == null) chosonFont = Resources.Load<Font>("Fonts/SarasaMonoSC-Regular");
            return chosonFont == null ? TabletUIHelper.Fd() : new FontDefinition { font = chosonFont };
        }

        static Button Control(string text, Action action, bool filled = false)
        {
            var button = new Button(action) { text = text };
            button.style.height = 37;
            button.style.flexShrink = 0;
            button.style.fontSize = 14;
            button.style.unityFontDefinition = TabletUIHelper.FdBold();
            button.style.backgroundColor = filled ? Vermilion : Card;
            button.style.color = filled ? Card : Ink;
            Outline(button, filled ? Vermilion : Line, 4);
            Pad(button, 10, 2);
            button.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) button.style.opacity = 0.74f; });
            button.RegisterCallback<PointerUpEvent>(_ => button.style.opacity = 1f);
            button.RegisterCallback<PointerCaptureOutEvent>(_ => button.style.opacity = 1f);
            button.RegisterCallback<PointerLeaveEvent>(_ => button.style.opacity = 1f);
            return button;
        }

        static void MarkTab(Button button, bool active)
        {
            button.style.backgroundColor = active ? Ink : Card;
            button.style.color = active ? Card : Ink;
        }

        static VisualElement Icon(TabletIconKind kind, int size, Color tint, Color background)
        {
            var tile = new VisualElement { pickingMode = PickingMode.Ignore };
            tile.style.width = tile.style.height = size;
            tile.style.flexShrink = 0;
            tile.style.backgroundColor = background;
            tile.style.alignItems = Align.Center;
            tile.style.justifyContent = Justify.Center;
            Outline(tile, background, 5);
            tile.Add(new TabletIconElement(kind, size / 2, tint) { pickingMode = PickingMode.Ignore });
            return tile;
        }

        static void Pad(VisualElement element, int horizontal, int vertical)
        {
            element.style.paddingLeft = element.style.paddingRight = horizontal;
            element.style.paddingTop = element.style.paddingBottom = vertical;
        }

        static void Outline(VisualElement element, Color border, float radius)
        {
            var style = element.style;
            style.borderLeftWidth = style.borderRightWidth = style.borderTopWidth = style.borderBottomWidth = 1;
            style.borderLeftColor = style.borderRightColor = style.borderTopColor = style.borderBottomColor = border;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = radius;
        }
    }
}
