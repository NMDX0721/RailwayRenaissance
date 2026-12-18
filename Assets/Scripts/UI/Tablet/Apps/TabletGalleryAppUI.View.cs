using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using RailwayRenaissance.UI.Tablet.Account;
using RailwayRenaissance.UI.Tablet.SystemShell;
using static RailwayRenaissance.UI.Tablet.TabletUIHelper;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// 相册界面（HyperOS 相册的结构）：左侧可收起的侧栏 + 「照片 / 相册」两个主页 + 各分区（常用、人物、插画、旅程、回忆、本机、更多）+ 相册详情 + 全屏查看。
    /// 数据来自 TabletGalleryModel；本机图片来自 TabletGalleryLocal（玩家允许后才读）。
    /// </summary>
    public static partial class TabletGalleryAppUI
    {
        // ---- 配色（浅色，对照 HyperOS 相册）----
        private static readonly Color GBg = new Color(0.949f, 0.949f, 0.953f, 1f);
        private const string AccountAppId = "gallery";
        private static readonly Color GCard = Color.white;
        private static readonly Color GSide = new Color(0.98f, 0.98f, 0.985f, 1f);
        private static readonly Color GInk = new Color(0.08f, 0.08f, 0.09f, 1f);
        private static readonly Color GInk2 = new Color(0.45f, 0.45f, 0.48f, 1f);
        private static readonly Color GChip = new Color(0f, 0f, 0f, 0.06f);
        private static readonly Color GSel = new Color(0.90f, 0.90f, 0.92f, 1f);
        private static readonly Color GLockBg = new Color(0.86f, 0.86f, 0.88f, 1f);

        // ---- 状态（离开应用再进来时回到上次的位置）----
        private static VisualElement s_appLayer;
        private static Action<string> s_showToast;
        private static void ShowToast(string msg) { if (s_showToast != null) s_showToast(msg); else Debug.Log("[Gallery] " + msg); }
        private static VisualElement s_win;
        private static string s_page = "albums";      // photos | albums | sec:<key> | album
        private static string s_backPage = "albums";
        private static string s_albumId = "all";
        private static bool s_sidebarOpen = true;
        private static bool s_searchOpen;
        private static string s_filter = "";
        private static int s_localVersion = -1;
        private static IVisualElementScheduledItem s_localWatch;

        private static readonly (string key, string label, TabletIconKind icon)[] Sections =
        {
            ("common", "常用", TabletIconKind.Pin), ("people", "人物", TabletIconKind.Person), ("illust", "插画", TabletIconKind.Palette),
            ("places", "旅程", TabletIconKind.Map), ("memories", "回忆", TabletIconKind.Bookmark), ("local", "本机图片", TabletIconKind.Tablet),
            ("more", "更多", TabletIconKind.Dots),
        };

        public static void BuildGalleryApp(VisualElement win, VisualElement appLayer = null, Action<string> showToast = null)
        {
            if (appLayer != null) s_appLayer = appLayer;
            if (showToast != null) s_showToast = showToast;
            s_win = win;
            win.Clear();
            win.style.backgroundColor = GBg;
            win.style.flexDirection = FlexDirection.Column;
            win.RegisterCallback<DetachFromPanelEvent>(_ => { s_localWatch?.Pause(); s_localWatch = null; TabletGalleryLocal.ReleaseThumbs(); TabletGalleryModel.Release(); });
            if (TabletGalleryLocal.Enabled) TabletGalleryLocal.Scan();
            s_localVersion = TabletGalleryLocal.Version;
            // 本机图片扫描在后台完成后自动刷新
            bool wasSyncing = false;
            s_localWatch = win.schedule.Execute(() =>
            {
                TabletGalleryLocal.Tick(10f);   // 空闲时间片里逐张生成缩略图
                bool syncing = TabletGalleryLocal.Syncing;
                if (s_win != null && s_win.Q("gallery-viewer") == null)
                {
                    if (s_localVersion != TabletGalleryLocal.Version || (wasSyncing && !syncing)) { s_localVersion = TabletGalleryLocal.Version; wasSyncing = syncing; Render(); return; }
                    if (syncing) UpdateSyncBanner(s_win.Q("sync-banner"));
                }
                wasSyncing = syncing;
            }).Every(40);
            Render();
        }

        /// <summary>评审用：直接跳到某一页 / 某个相册。</summary>
        public static void ReviewShow(string page, string albumId = null)
        {
            bool top = albumId == "~top" || albumId == "~topscroll";
            s_sidebarOpen = !top; s_page = page; if (albumId != null && !albumId.StartsWith("~")) s_albumId = albumId; s_searchOpen = false; s_filter = ""; Render();
            if (albumId == "~bottom")
            {
                var sv2 = s_win.Q<ScrollView>("gallery-scroll");
                if (sv2 != null) sv2.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => sv2.scrollOffset = new Vector2(0, 100000f));
            }
            if (albumId == "~topscroll")
            {
                var sv = s_win.Q<ScrollView>("gallery-scroll");
                if (sv != null) sv.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => { if (sv.contentContainer.layout.height > 1500f) sv.scrollOffset = new Vector2(0, 700); });
            }
        }

        // ================= 小工具 =================
        private static Label L(string text, int size, Color color, bool bold = false)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size; l.style.color = color;
            l.style.unityFontDefinition = bold ? FdBold() : Fd();
            return l;
        }

        private static void Round(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = r; e.style.borderTopRightRadius = r; e.style.borderBottomLeftRadius = r; e.style.borderBottomRightRadius = r;
        }

        private static void Click(VisualElement e, Action act)
        {
            e.pickingMode = PickingMode.Position;
            e.RegisterCallback<ClickEvent>(_ => act());
        }

        private static VisualElement CircleButton(TabletIconKind icon, string tip, Action act, float size = 46f, Color? bg = null)
        {
            var b = new VisualElement { tooltip = tip };
            b.style.width = size; b.style.height = size; Round(b, size / 2f);
            b.style.backgroundColor = bg ?? GChip;
            b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
            b.style.flexShrink = 0;
            var ic = new TabletIconElement(icon, size * 0.5f, GInk) { pickingMode = PickingMode.Ignore };
            b.Add(ic);
            Click(b, act);
            return b;
        }

        private static void GoPage(string page, string albumId = null)
        {
            s_searchOpen = false; s_filter = "";
            if (page == "album") s_backPage = s_page == "album" ? s_backPage : s_page;
            s_page = page;
            if (albumId != null) s_albumId = albumId;
            Render();
        }

        private static Texture2D ItemTexture(GalleryItem it)
        {
            switch (it.Kind)
            {
                case GalleryKind.Local: return TabletGalleryLocal.GetThumb(it.FilePath);
                case GalleryKind.Scene:
                case GalleryKind.Cg: return LoadGalleryTexture(it.ResPath);
                default: return Resources.Load<Texture2D>(it.ResPath);
            }
        }

        // ================= 总体框架 =================
        private static void Render()
        {
            if (s_win == null) return;
            s_win.Clear();
            var row = new VisualElement { name = "gallery-root" };
            row.style.flexGrow = 1; row.style.flexDirection = FlexDirection.Row;
            s_win.Add(row);

            if (s_sidebarOpen) row.Add(BuildSidebar());

            var main = new VisualElement();
            main.style.flexGrow = 1; main.style.flexShrink = 1; main.style.flexDirection = FlexDirection.Column;
            row.Add(main);

            // 滚动区铺满到屏幕顶端；顶栏浮在上面，内容滚到下面时被高斯模糊（参照 HyperOS 相册）
            float inset = TopInset;
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "gallery-scroll" };
            scroll.style.flexGrow = 1;
            scroll.contentContainer.style.paddingLeft = 24; scroll.contentContainer.style.paddingRight = 24;
            scroll.contentContainer.style.paddingTop = inset + TopBarHeight;
            scroll.contentContainer.style.paddingBottom = 64;   // 给底部手势条留位
            main.Add(scroll);
            main.Add(BuildTopOverlay(inset));

            if (s_page == "photos") BuildPhotosPage(scroll.contentContainer);
            else if (s_page == "albums") BuildAlbumsPage(scroll.contentContainer);
            else if (s_page == "album") BuildAlbumPage(scroll.contentContainer);
            else if (s_page.StartsWith("sec:")) BuildSectionPage(scroll.contentContainer, s_page.Substring(4));

            SlimScroll(scroll, inset + TopBarHeight);
            // 第一个分区标题紧挨顶栏，不再留 26px 的空白
            if (scroll.contentContainer.childCount > 0 && scroll.contentContainer[0].style.marginTop.value.value >= 26f) scroll.contentContainer[0].style.marginTop = 4;
        }

        /// <summary>细滚动条：去掉 Unity 默认的上下箭头按钮和灰底轨道，只留一条圆角细滑块。</summary>
        private static void SlimScroll(ScrollView sv, float topGap)
        {
            var bar = sv.verticalScroller;
            bar.style.width = 8; bar.style.marginRight = 16; bar.style.marginTop = topGap; bar.style.marginBottom = 56;
            bar.style.backgroundColor = Color.clear; bar.style.borderLeftWidth = 0; bar.style.borderRightWidth = 0; bar.style.borderTopWidth = 0; bar.style.borderBottomWidth = 0;
            bar.lowButton.style.display = DisplayStyle.None; bar.highButton.style.display = DisplayStyle.None;
            bar.slider.style.marginTop = 0; bar.slider.style.marginBottom = 0; bar.slider.style.marginLeft = 0; bar.slider.style.marginRight = 0;
            bar.slider.style.backgroundColor = Color.clear; bar.slider.style.borderLeftWidth = 0; bar.slider.style.borderRightWidth = 0; bar.slider.style.borderTopWidth = 0; bar.slider.style.borderBottomWidth = 0;
            var tracker = bar.slider.Q(className: "unity-base-slider__tracker"); if (tracker != null) { tracker.style.backgroundColor = Color.clear; tracker.style.borderLeftWidth = 0; tracker.style.borderRightWidth = 0; tracker.style.borderTopWidth = 0; tracker.style.borderBottomWidth = 0; }
            var drag = bar.slider.Q(className: "unity-base-slider__dragger");
            if (drag != null)
            {
                drag.style.width = 6; drag.style.marginLeft = 1; drag.style.backgroundColor = new Color(0f, 0f, 0f, 0.22f); Round(drag, 3);
                drag.style.borderLeftWidth = 0; drag.style.borderRightWidth = 0; drag.style.borderTopWidth = 0; drag.style.borderBottomWidth = 0;
                var border = drag.Q(className: "unity-base-slider__dragger-border"); if (border != null) border.style.display = DisplayStyle.None;
            }
        }

        private static VisualElement BuildSidebar()
        {
            var side = new VisualElement { name = "gallery-sidebar" };
            side.style.width = 270; side.style.flexShrink = 0;
            side.style.marginLeft = 12; side.style.marginTop = TopInset + 10; side.style.marginBottom = 56;
            side.style.backgroundColor = GSide; Round(side, 32);
            side.style.paddingLeft = 14; side.style.paddingRight = 14; side.style.paddingTop = 12;
            side.style.flexDirection = FlexDirection.Column;

            var head = new VisualElement(); head.style.flexDirection = FlexDirection.Row; head.style.justifyContent = Justify.SpaceBetween;
            head.style.alignItems = Align.Center; head.style.marginBottom = 12;
            head.Add(CircleButton(TabletIconKind.Sidebar, "收起侧栏", () => { s_sidebarOpen = false; Render(); }, 44f, Color.clear));
            side.Add(head);

            void Item(string key, string label, TabletIconKind icon, bool selected)
            {
                var it = new VisualElement(); it.style.flexDirection = FlexDirection.Row; it.style.alignItems = Align.Center;
                it.style.height = 60; it.style.paddingLeft = 14; Round(it, 30); it.style.marginBottom = 4;
                it.style.backgroundColor = selected ? GSel : Color.clear;
                it.Add(new TabletIconElement(icon, 28, GInk) { pickingMode = PickingMode.Ignore });
                var t = L(label, 20, GInk, selected); t.style.marginLeft = 16; it.Add(t);
                Click(it, () => GoPage(key == "photos" || key == "albums" ? key : "sec:" + key));
                side.Add(it);
            }
            Item("photos", "照片", TabletIconKind.Image, s_page == "photos");
            Item("albums", "相册", TabletIconKind.Sparkle, s_page == "albums");
            var line = new VisualElement(); line.style.height = 1; line.style.backgroundColor = new Color(0f, 0f, 0f, 0.07f);
            line.style.marginTop = 10; line.style.marginBottom = 10; line.style.marginLeft = 8; line.style.marginRight = 8;
            side.Add(line);
            foreach (var sec in Sections) Item(sec.key, sec.label, sec.icon, s_page == "sec:" + sec.key);
            return side;
        }

        private const float TopBarHeight = 74f;
        private static float TopInset => RailwayRenaissance.UI.Tablet.TabletTheme.StatusBarHeight + RailwayRenaissance.UI.Tablet.TabletTheme.SafeInsetTop;

        /// <summary>顶部浮层：半透明底 + 高斯模糊，盖住状态栏下面和顶栏这一段。</summary>
        private static VisualElement BuildTopOverlay(float inset)
        {
            var ov = new VisualElement { name = "gallery-top-overlay" };
            ov.style.position = Position.Absolute; ov.style.left = 0; ov.style.right = 0; ov.style.top = 0;
            ov.style.height = inset + TopBarHeight; ov.style.paddingTop = inset;
            ov.style.backgroundColor = new Color(GBg.r, GBg.g, GBg.b, Application.isMobilePlatform ? 0.78f : 0.55f);
            if (!Application.isMobilePlatform)
            {
                var blur = new FilterFunction(FilterFunctionType.Blur); blur.AddParameter(new FilterParameter(22f));
                ov.style.backdropFilter = new List<FilterFunction> { blur };
            }
            ov.Add(BuildTopBar());
            return ov;
        }

        private static VisualElement BuildTopBar()
        {
            var bar = new VisualElement(); bar.style.height = TopBarHeight; bar.style.flexShrink = 0;
            bar.style.flexDirection = FlexDirection.Row; bar.style.alignItems = Align.Center;
            bar.style.paddingLeft = 24; bar.style.paddingRight = 24; bar.style.paddingTop = 6;

            bool detail = s_page == "album" || s_page.StartsWith("sec:");
            if (detail) bar.Add(CircleButton(TabletIconKind.Back, "返回", () => GoPage(s_page == "album" ? s_backPage : "albums")));

            var mid = new VisualElement(); mid.style.flexGrow = 1; mid.style.alignItems = Align.Center; mid.style.justifyContent = Justify.Center;
            bar.Add(mid);
            if (detail)
            {
                string title = s_page == "album" ? AlbumTitle(s_albumId) : SectionLabel(s_page.Substring(4));
                mid.Add(L(title, 24, GInk, true));
            }
            else if (!s_sidebarOpen)
            {
                var pill = new VisualElement(); pill.style.flexDirection = FlexDirection.Row; pill.style.backgroundColor = GCard; Round(pill, 36);
                pill.style.paddingLeft = 6; pill.style.paddingRight = 6; pill.style.height = 64; pill.style.alignItems = Align.Center;
                // 胶囊最左边是「侧栏」图标：点一下切回左侧一列的显示
                var toggle = new VisualElement(); toggle.style.height = 52; toggle.style.width = 60; Round(toggle, 26);
                toggle.style.alignItems = Align.Center; toggle.style.justifyContent = Justify.Center; toggle.tooltip = "展开侧栏";
                toggle.Add(new TabletIconElement(TabletIconKind.Sidebar, 30, GInk) { pickingMode = PickingMode.Ignore });
                Click(toggle, () => { s_sidebarOpen = true; Render(); });
                pill.Add(toggle);
                foreach (var (key, label) in new[] { ("photos", "照片"), ("albums", "相册") })
                {
                    bool sel = s_page == key;
                    var seg = new VisualElement(); seg.style.height = 52; seg.style.paddingLeft = 30; seg.style.paddingRight = 30; Round(seg, 26);
                    seg.style.justifyContent = Justify.Center; seg.style.backgroundColor = sel ? GSel : Color.clear;
                    seg.Add(L(label, 22, GInk, sel));
                    string k = key; Click(seg, () => GoPage(k));
                    pill.Add(seg);
                }
                mid.Add(pill);
            }

            if (s_searchOpen)
            {
                var field = new TextField { value = s_filter }; field.style.width = 260; field.style.marginRight = 10;
                field.style.unityFontDefinition = Fd();
                field.RegisterValueChangedCallback(e => { s_filter = e.newValue; RefreshFilteredGrid(); });
                bar.Add(field);
                field.schedule.Execute(() => field.Focus()).ExecuteLater(30);
            }
            bool searchable = s_page == "photos" || s_page == "album";
            if (searchable) bar.Add(CircleButton(s_searchOpen ? TabletIconKind.Close : TabletIconKind.Search, "搜索", () => { s_searchOpen = !s_searchOpen; if (!s_searchOpen) s_filter = ""; Render(); }));
            if (!detail) bar.Add(BuildAlbumAccount());
            return bar;
        }

        private static Button BuildAlbumAccount()
        {
            var profile = TabletXiaomiSignIn.IsSignedIn(AccountAppId) ? AccountService.Profile : null;
            var button = new Button
            {
                name = "gallery-account",
                tooltip = profile == null ? "登录以启用个人相册头像" : "个人相册 · " + profile.nickname
            };
            button.style.width = button.style.height = 44;
            button.style.flexShrink = 0;
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;
            button.style.backgroundColor = GCard;
            button.style.borderLeftWidth = button.style.borderRightWidth = button.style.borderTopWidth = button.style.borderBottomWidth = 0;
            Round(button, 22);
            VisualElement face = profile == null ? new TabletIconElement(TabletIconKind.Person, 21, GInk) : TabletAvatar.Build(profile, 32);
            face.pickingMode = PickingMode.Ignore;
            button.Add(face);
            button.clicked += () =>
            {
                if (TabletXiaomiSignIn.IsSignedIn(AccountAppId))
                {
                    TabletConfirmDialog.Show(button, "退出相册账号", "相册照片和收藏仍保留在本机。", "退出", () =>
                    {
                        TabletXiaomiSignIn.SignOut(AccountAppId);
                        Render();
                    });
                    return;
                }
                TabletXiaomiSignIn.Request(button, AccountAppId, "相册", new Color(0.78f, 0.34f, 0.43f), ok =>
                {
                    if (ok && button.panel != null) Render();
                }, TabletXiaomiSignIn.Verification.Phone);
            };
            return button;
        }

        // ================= 网格 =================
        private const int PageChunk = 160;
        private static readonly Dictionary<VisualElement, Func<List<GalleryItem>>> FilteredGrids = new Dictionary<VisualElement, Func<List<GalleryItem>>>();

        private static List<GalleryItem> ApplyFilter(List<GalleryItem> items)
        {
            if (string.IsNullOrEmpty(s_filter)) return items;
            return items.Where(i => i.Title != null && i.Title.IndexOf(s_filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }

        private static void RefreshFilteredGrid()
        {
            if (s_win == null) return;
            foreach (var kv in FilteredGrids.ToList())
            {
                if (kv.Key.panel == null) { FilteredGrids.Remove(kv.Key); continue; }
                FillGrid(kv.Key, kv.Value(), kv.Value);
            }
        }

        /// <summary>方格网格：列数随宽度变化，间距 4；锁定的图显示灰底小锁；点开进入全屏查看。</summary>
        private static VisualElement BuildGrid(List<GalleryItem> items, Func<List<GalleryItem>> source = null)
        {
            var grid = new VisualElement { name = "gallery-grid" };
            grid.style.flexDirection = FlexDirection.Row; grid.style.flexWrap = Wrap.Wrap;
            if (source != null) FilteredGrids[grid] = source;
            grid.RegisterCallback<GeometryChangedEvent>(_ => LayoutGrid(grid));
            FillGrid(grid, ApplyFilter(items), source);
            return grid;
        }

        private static void LayoutGrid(VisualElement grid)
        {
            float w = grid.resolvedStyle.width;
            if (float.IsNaN(w) || w < 100f) return;
            int cols = Mathf.Max(3, Mathf.FloorToInt((w + 4f) / 176f));
            float size = Mathf.Floor((w - 4f * (cols - 1) - 1f) / cols);
            foreach (var cell in grid.Children())
            {
                if (cell.name != "gallery-cell") continue;
                cell.style.width = size; cell.style.height = size;
            }
        }

        private static void FillGrid(VisualElement grid, List<GalleryItem> items, Func<List<GalleryItem>> source, int shown = PageChunk)
        {
            items = source != null ? ApplyFilter(items) : items;
            grid.Clear();
            var viewList = items.Where(i => i.Unlocked).ToList();
            int count = Mathf.Min(shown, items.Count);
            var pending = new List<(Image img, GalleryItem item)>();
            for (int n = 0; n < count; n++)
            {
                var it = items[n];
                var cell = new VisualElement { name = "gallery-cell" };
                cell.style.marginRight = 4; cell.style.marginBottom = 4; Round(cell, 8); cell.style.overflow = Overflow.Hidden;
                cell.style.backgroundColor = it.Unlocked ? new Color(0.88f, 0.88f, 0.9f, 1f) : GLockBg;
                if (it.Unlocked)
                {
                    var img = new Image { scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                    img.style.position = Position.Absolute; img.style.left = 0; img.style.right = 0; img.style.top = 0; img.style.bottom = 0;
                    cell.Add(img);
                    if (it.Kind == GalleryKind.Local && !TabletGalleryLocal.HasThumb(it.FilePath)) pending.Add((img, it));
                    else img.image = ItemTexture(it);
                    if (it.Favorite)
                    {
                        var heart = new TabletIconElement(TabletIconKind.Heart, 22, Color.white) { pickingMode = PickingMode.Ignore };
                        heart.style.position = Position.Absolute; heart.style.left = 8; heart.style.bottom = 8;
                        cell.Add(heart);
                    }
                    var self = it; int idx = viewList.IndexOf(it);
                    Click(cell, () => ShowViewer(viewList, idx));
                }
                else
                {
                    cell.style.alignItems = Align.Center; cell.style.justifyContent = Justify.Center;
                    cell.Add(new TabletIconElement(TabletIconKind.Lock, 30, GInk2) { pickingMode = PickingMode.Ignore });
                    var cond = L(it.Desc ?? "", 12, GInk2); cond.style.marginTop = 6; cond.style.marginLeft = 8; cond.style.marginRight = 8;
                    cond.style.whiteSpace = WhiteSpace.Normal; cond.style.unityTextAlign = TextAnchor.MiddleCenter; cond.style.maxHeight = 40; cond.style.overflow = Overflow.Hidden;
                    cell.Add(cond);
                    Click(cell, () => ShowToast("尚未解锁：" + (it.Desc ?? "推进剧情后解锁")));
                }
                grid.Add(cell);
            }
            if (count < items.Count)
            {
                var more = new VisualElement(); more.style.width = Length.Percent(100); more.style.height = 56; more.style.alignItems = Align.Center; more.style.justifyContent = Justify.Center;
                var chip = new VisualElement(); chip.style.paddingLeft = 28; chip.style.paddingRight = 28; chip.style.height = 44; Round(chip, 22); chip.style.backgroundColor = GCard;
                chip.style.justifyContent = Justify.Center; chip.Add(L("显示更多（还有 " + (items.Count - count) + " 张）", 16, GInk));
                Click(chip, () => FillGrid(grid, items, null, shown + PageChunk));
                more.Add(chip); grid.Add(more);
            }
            LayoutGrid(grid);
            // 本机缩略图分批解码：每 30 ms 最多 3 张，不卡界面
            if (pending.Count > 0)
            {
                int next = 0;
                IVisualElementScheduledItem job = null;
                job = grid.schedule.Execute(() =>
                {
                    for (int k = 0; k < 3 && next < pending.Count; k++, next++)
                        if (pending[next].img.panel != null) pending[next].img.image = TabletGalleryLocal.GetThumb(pending[next].item.FilePath);
                    if (next >= pending.Count) job.Pause();
                }).Every(30);
            }
        }

        // ================= 主页：照片 =================
        private static VisualElement SectionHeader(string title, Action onMore = null, string sub = null)
        {
            var h = new VisualElement(); h.style.flexDirection = FlexDirection.Row; h.style.alignItems = Align.Center; h.style.marginTop = 26; h.style.marginBottom = 12; h.style.marginLeft = 6;
            h.Add(L(title, 28, GInk, true));
            if (sub != null) { var s = L(sub, 16, GInk2); s.style.marginLeft = 14; h.Add(s); }
            var spacer = new VisualElement(); spacer.style.flexGrow = 1; h.Add(spacer);
            if (onMore != null) { var c = new TabletIconElement(TabletIconKind.Back, 26, GInk2) { pickingMode = PickingMode.Ignore }; c.style.rotate = new Rotate(new Angle(180f, AngleUnit.Degree)); h.Add(c); h.pickingMode = PickingMode.Position; Click(h, onMore); }
            return h;
        }

        private static void BuildPhotosPage(VisualElement body)
        {
            var all = TabletGalleryModel.AllVisible();
            int cgs = all.Count(i => i.Kind == GalleryKind.Cg);
            if (TabletGalleryLocal.Enabled && (TabletGalleryLocal.Scanning || TabletGalleryLocal.Syncing)) body.Add(SyncBanner(false));
            var title = L(all.Count + " 张图片" + (cgs > 0 ? " · " + cgs + " 个剧情 CG" : ""), 30, GInk, true);
            title.style.alignSelf = Align.Center; title.style.marginTop = 6; body.Add(title);
            string hint = TabletGalleryLocal.Scanning ? "正在读取本机图片…" : TabletGalleryModel.LockedCount() > 0 ? "还有 " + TabletGalleryModel.LockedCount() + " 张在剧情里等待解锁" : "全部收齐了";
            var sub = L(hint, 18, GInk2); sub.style.alignSelf = Align.Center; sub.style.marginTop = 6; body.Add(sub);

            void Group(string name, GalleryKind kind)
            {
                var items = all.Where(i => i.Kind == kind).ToList();
                if (items.Count == 0) return;
                body.Add(SectionHeader(name, null, items.Count + " 张"));
                body.Add(BuildGrid(items, () => TabletGalleryModel.AllVisible().Where(i => i.Kind == kind).ToList()));
            }
            Group("剧情 CG", GalleryKind.Cg); Group("场景", GalleryKind.Scene); Group("人物立绘", GalleryKind.Portrait);
            Group("壁纸", GalleryKind.Wallpaper);
            Group("插画", GalleryKind.Illustration); Group("本机图片", GalleryKind.Local);
            bool videos = AddVideos(body);
            if (all.Count == 0 && !videos) body.Add(EmptyCard("还没有图片", "推进剧情会解锁场景与 CG；也可以在「本机图片」里允许读取电脑或手机上的图片。", TabletIconKind.Image));
        }

        // exported stage videos: listed from the registry and opened in the system's player
        private static bool AddVideos(VisualElement body)
        {
            var videos = TabletMediaRegistry.All("video");
            if (videos.Count == 0) return false;
            body.Add(SectionHeader("视频", null, videos.Count + " 个"));
            foreach (var video in videos)
            {
                string path = video.path;
                var card = EmptyCard(video.title ?? System.IO.Path.GetFileNameWithoutExtension(path),
                    new DateTime(video.createdTicks).ToString("yyyy-MM-dd HH:mm") + " · " + (video.bytes / 1048576f).ToString("F1") + " MB · 点击用系统播放器打开", TabletIconKind.Image);
                card.style.marginBottom = 12;
                Click(card, () => { if (System.IO.File.Exists(path)) Application.OpenURL(path); });      // the plain path: a percent-encoded one breaks on non-Latin folder names
                body.Add(card);
            }
            return true;
        }

        // ================= 主页：相册 =================
        private static void BuildAlbumsPage(VisualElement body)
        {
            // 参照 HyperOS 相册：顶部「那年今日」横幅，常用占整行，其余分区两栏并排
            body.Add(OnThisDayBanner());
            body.Add(SectionHeader("常用", () => GoPage("sec:common")));
            body.Add(BuildSectionBody("common", false));
            body.Add(TwoColumns(("people", 3f), ("illust", 2f)));
            body.Add(TwoColumns(("places", 3f), ("memories", 2f)));
            body.Add(TwoColumns(("local", 3f), ("more", 2f)));
        }

        private static VisualElement TwoColumns((string key, float weight) left, (string key, float weight) right)
        {
            var row = new VisualElement(); row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.FlexStart;
            VisualElement Cell((string key, float weight) c, bool first)
            {
                var cell = new VisualElement(); cell.style.flexGrow = c.weight; cell.style.flexShrink = 1; cell.style.flexBasis = 0; cell.style.minWidth = 0;
                if (first) cell.style.marginRight = 24;
                string key = c.key;
                cell.Add(SectionHeader(SectionLabel(key), () => GoPage("sec:" + key)));
                var bodyEl = BuildSectionBody(key, false); bodyEl.style.overflow = Overflow.Hidden;
                cell.Add(bodyEl);
                return cell;
            }
            row.Add(Cell(left, true)); row.Add(Cell(right, false));
            return row;
        }

        /// <summary>「那年今日」：目前游戏里没有给每张图记解锁日期，所以先作为回忆的入口：右侧拼最近解锁的几张图。</summary>
        private static VisualElement OnThisDayBanner()
        {
            var covers = TabletGalleryModel.Cgs().Where(i => i.Unlocked).Concat(TabletGalleryModel.Scenes().Where(i => i.Unlocked)).Take(3).ToList();
            var c = new VisualElement(); c.style.backgroundColor = GCard; Round(c, 28); c.style.height = 168; c.style.marginTop = 6;
            c.style.flexDirection = FlexDirection.Row; c.style.alignItems = Align.Center; c.style.paddingLeft = 32; c.style.paddingRight = 24;
            var col = new VisualElement(); col.style.flexGrow = 1; col.style.flexShrink = 1;
            col.Add(L("那年今日", 30, GInk, true));
            var sub = L(covers.Count > 0 ? "翻一翻你在这条线上留下的回忆。" : "今天还没有回忆，推进剧情就会出现在这里。", 18, GInk2); sub.style.marginTop = 8; col.Add(sub);
            c.Add(col);
            for (int i = 0; i < covers.Count; i++)
            {
                var sq = CoverSquare(covers[i], 120); sq.style.marginLeft = i == 0 ? 0 : -28;
                sq.style.borderTopWidth = sq.style.borderBottomWidth = sq.style.borderLeftWidth = sq.style.borderRightWidth = 4;
                var wb = GCard; sq.style.borderTopColor = sq.style.borderBottomColor = sq.style.borderLeftColor = sq.style.borderRightColor = wb;
                c.Add(sq);
            }
            Click(c, () => GoPage("sec:memories"));
            return c;
        }

        private static void BuildSectionPage(VisualElement body, string key)
        {
            body.Add(BuildSectionBody(key, true));
        }

        private static string SectionLabel(string key) { foreach (var s in Sections) if (s.key == key) return s.label; return key; }

        private static VisualElement BuildSectionBody(string key, bool full)
        {
            switch (key)
            {
                case "common": return CommonBody();
                case "people": return PeopleBody(full);
                case "illust": return IllustBody();
                case "places": return CoverRow(PlaceAlbums(), full);
                case "memories": return CoverRow(MemoryAlbums(), full);
                case "local": return LocalBody();
                default: return MoreBody();
            }
        }

        private static VisualElement EmptyCard(string title, string text, TabletIconKind icon)
        {
            var c = new VisualElement(); c.style.backgroundColor = GCard; Round(c, 24); c.style.paddingLeft = 28; c.style.paddingRight = 28; c.style.paddingTop = 26; c.style.paddingBottom = 26;
            c.style.flexDirection = FlexDirection.Row; c.style.alignItems = Align.Center;
            c.Add(new TabletIconElement(icon, 40, GInk2) { pickingMode = PickingMode.Ignore });
            var col = new VisualElement(); col.style.marginLeft = 20; col.style.flexShrink = 1;
            col.Add(L(title, 22, GInk, true));
            var t = L(text, 17, GInk2); t.style.whiteSpace = WhiteSpace.Normal; t.style.marginTop = 6; col.Add(t);
            c.Add(col);
            return c;
        }

        // ---------- 相册定义 ----------
        private sealed class AlbumCard { public string Id, Title, Sub; public GalleryItem Cover; public int Count; public bool Locked; }

        private static List<GalleryItem> AlbumItems(string id)
        {
            switch (id)
            {
                case "all": return TabletGalleryModel.AllVisible();
                case "scenes": return TabletGalleryModel.Scenes();
                case "cgs": return TabletGalleryModel.Cgs();
                case "portraits": return TabletGalleryModel.AllPortraits();
                case "fav": return TabletGalleryModel.Favorites();
                case "illust": return TabletGalleryModel.Illustrations();
                case "wallpapers": return TabletGalleryModel.Wallpapers();
                case "local": return TabletGalleryModel.LocalItems();
            }
            if (id.StartsWith("place:")) { string p = id.Substring(6); return TabletGalleryModel.Scenes().Where(i => i.Group == p).ToList(); }
            if (id.StartsWith("char:")) return TabletGalleryModel.PortraitsOf(id.Substring(5));
            if (id.StartsWith("cgone:")) { string c = id.Substring(6); return TabletGalleryModel.Cgs().Where(i => i.ResPath == c).ToList(); }
            if (id.StartsWith("folder:")) { string f = id.Substring(7); return TabletGalleryModel.LocalItems().Where(i => string.Equals(i.Group, f, StringComparison.OrdinalIgnoreCase) || (i.Group != null && i.Group.StartsWith(f + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))).ToList(); }
            return new List<GalleryItem>();
        }

        private static string AlbumTitle(string id)
        {
            switch (id)
            {
                case "all": return "全部项目"; case "scenes": return "场景图"; case "cgs": return "剧情 CG"; case "portraits": return "人物立绘";
                case "wallpapers": return "壁纸图集";
                case "fav": return "收藏"; case "illust": return "插画"; case "local": return "本机图片";
            }
            if (id.StartsWith("place:")) return id.Substring(6);
            if (id.StartsWith("char:")) { var c = StoryArchiveCatalog.Characters.FirstOrDefault(x => x.id == id.Substring(5)); return c != null ? c.name : id; }
            if (id.StartsWith("cgone:")) { var m = TabletGalleryModel.Cgs().FirstOrDefault(i => i.ResPath == id.Substring(6)); return m != null ? m.Title : id; }
            if (id.StartsWith("folder:")) return System.IO.Path.GetFileName(id.Substring(7).TrimEnd('\\', '/'));
            return id;
        }

        private static List<AlbumCard> PlaceAlbums()
        {
            var cards = new List<AlbumCard>();
            foreach (string p in TabletGalleryModel.Places)
            {
                var items = TabletGalleryModel.Scenes().Where(i => i.Group == p).ToList();
                if (items.Count == 0) continue;
                var open = items.Where(i => i.Unlocked).ToList();
                cards.Add(new AlbumCard { Id = "place:" + p, Title = p, Sub = open.Count + " / " + items.Count, Cover = open.FirstOrDefault(), Count = open.Count, Locked = open.Count == 0 });
            }
            return cards;
        }

        private static List<AlbumCard> MemoryAlbums()
        {
            var cards = new List<AlbumCard>();
            foreach (var cg in TabletGalleryModel.Cgs())
                cards.Add(new AlbumCard { Id = "cgone:" + cg.ResPath, Title = cg.Unlocked ? cg.Title : "？？？", Sub = cg.Unlocked ? "剧情 CG" : cg.Desc, Cover = cg.Unlocked ? cg : null, Count = cg.Unlocked ? 1 : 0, Locked = !cg.Unlocked });
            return cards;
        }

        // ---------- 各分区 ----------
        private static VisualElement CommonBody()
        {
            var wrap = new VisualElement(); wrap.style.flexDirection = FlexDirection.Row; wrap.style.flexWrap = Wrap.Wrap;
            void Card(string id, string title, TabletIconKind icon)
            {
                var items = AlbumItems(id); var open = items.Where(i => i.Unlocked).ToList();
                var c = new VisualElement(); c.style.width = Length.Percent(24); c.style.minWidth = 260; c.style.flexGrow = 1; c.style.height = 112; c.style.marginRight = 14; c.style.marginBottom = 14;
                c.style.backgroundColor = GCard; Round(c, 26); c.style.flexDirection = FlexDirection.Row; c.style.alignItems = Align.Center; c.style.paddingLeft = 14;
                c.Add(CoverSquare(open.FirstOrDefault(), 84, icon));
                var col = new VisualElement(); col.style.marginLeft = 16; col.style.flexShrink = 1;
                col.Add(L(title, 22, GInk));
                var line = new VisualElement(); line.style.flexDirection = FlexDirection.Row; line.style.alignItems = Align.Center; line.style.marginTop = 6;
                line.Add(new TabletIconElement(icon, 20, GInk2) { pickingMode = PickingMode.Ignore });
                var n = L(open.Count.ToString(), 20, GInk2); n.style.marginLeft = 6; line.Add(n);
                col.Add(line); c.Add(col);
                Click(c, () => GoPage("album", id));
                wrap.Add(c);
            }
            Card("all", "全部项目", TabletIconKind.Image); Card("scenes", "场景图", TabletIconKind.Map); Card("cgs", "剧情 CG", TabletIconKind.Bookmark);
            Card("wallpapers", "壁纸图集", TabletIconKind.Image);
            Card("portraits", "人物立绘", TabletIconKind.Person); Card("fav", "收藏", TabletIconKind.Heart);
            return wrap;
        }

        private static VisualElement CoverSquare(GalleryItem cover, float size, TabletIconKind? placeholder = null)
        {
            var sq = new VisualElement(); sq.style.width = size; sq.style.height = size; Round(sq, 18); sq.style.overflow = Overflow.Hidden; sq.style.flexShrink = 0;
            sq.style.backgroundColor = new Color(0.9f, 0.9f, 0.92f, 1f); sq.pickingMode = PickingMode.Ignore;
            if (cover != null)
            {
                var img = new Image { image = ItemTexture(cover), scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                img.style.position = Position.Absolute; img.style.left = 0; img.style.right = 0; img.style.top = 0; img.style.bottom = 0;
                sq.Add(img);
            }
            else if (placeholder.HasValue)
            {
                sq.style.alignItems = Align.Center; sq.style.justifyContent = Justify.Center;
                sq.Add(new TabletIconElement(placeholder.Value, Mathf.RoundToInt(size * 0.42f), new Color(0.62f, 0.62f, 0.66f, 1f)) { pickingMode = PickingMode.Ignore });
            }
            return sq;
        }

        private static VisualElement PeopleBody(bool full)
        {
            var chars = TabletGalleryModel.PortraitCharacters();
            if (chars.Count == 0) return EmptyCard("还没有解锁人物", "推进剧情、遇到新的人以后，他们的立绘会收进这里。", TabletIconKind.Person);
            var row = new VisualElement(); row.style.flexDirection = FlexDirection.Row; row.style.flexWrap = full ? Wrap.Wrap : Wrap.NoWrap; row.style.overflow = Overflow.Hidden;
            foreach (var c in chars)
            {
                var items = TabletGalleryModel.PortraitsOf(c.id);
                var cover = items.FirstOrDefault(i => i.ResPath.EndsWith("_normal") || i.ResPath.EndsWith("/normal")) ?? items.FirstOrDefault();
                var tile = new VisualElement(); tile.style.width = 220; tile.style.marginRight = 16; tile.style.marginBottom = 16; tile.style.flexShrink = 0;
                var pic = new VisualElement(); pic.style.height = 280; Round(pic, 28); pic.style.overflow = Overflow.Hidden; pic.style.backgroundColor = new Color(0.90f, 0.91f, 0.93f, 1f);
                if (cover != null)
                {
                    var img = new Image { image = ItemTexture(cover), scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                    img.style.position = Position.Absolute; img.style.left = 0; img.style.right = 0; img.style.top = 0; img.style.bottom = 0;
                    pic.Add(img);
                }
                tile.Add(pic);
                var name = L(c.name, 22, GInk, true); name.style.marginTop = 10; name.style.marginLeft = 6; tile.Add(name);
                var sub = L(c.type + " · " + items.Count + " 张", 15, GInk2); sub.style.marginLeft = 6; tile.Add(sub);
                string id = "char:" + c.id; Click(tile, () => GoPage("album", id));
                row.Add(tile);
            }
            return row;
        }

        private static VisualElement IllustBody()
        {
            var items = TabletGalleryModel.Illustrations();
            if (items.Count == 0)
                return EmptyCard("Q 版插画与表情包风插画", "还没有收录插画。之后的 Q 版插画、剧情插画会放进这里（美术出图后放入 Resources/illustrations 就会自动出现）。", TabletIconKind.Palette);
            return BuildGrid(items);
        }

        private static VisualElement CoverRow(List<AlbumCard> cards, bool full)
        {
            if (cards.Count == 0) return EmptyCard("暂无内容", "推进剧情后会出现在这里。", TabletIconKind.Image);
            var row = new VisualElement(); row.style.flexDirection = FlexDirection.Row; row.style.flexWrap = full ? Wrap.Wrap : Wrap.NoWrap; row.style.overflow = Overflow.Hidden;
            foreach (var a in cards)
            {
                var card = new VisualElement(); card.style.width = 260; card.style.height = 340; card.style.marginRight = 16; card.style.marginBottom = 16; card.style.flexShrink = 0;
                Round(card, 28); card.style.overflow = Overflow.Hidden; card.style.backgroundColor = GLockBg;
                if (a.Cover != null)
                {
                    var img = new Image { image = ItemTexture(a.Cover), scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                    img.style.position = Position.Absolute; img.style.left = 0; img.style.right = 0; img.style.top = 0; img.style.bottom = 0;
                    card.Add(img);
                    var shade = new VisualElement { pickingMode = PickingMode.Ignore }; shade.style.position = Position.Absolute; shade.style.left = 0; shade.style.right = 0; shade.style.bottom = 0; shade.style.height = 130;
                    shade.style.backgroundImage = new StyleBackground(GradientTexture()); card.Add(shade);
                }
                else
                {
                    var lockIc = new TabletIconElement(TabletIconKind.Lock, 34, GInk2) { pickingMode = PickingMode.Ignore };
                    lockIc.style.position = Position.Absolute; lockIc.style.left = 24; lockIc.style.top = 24; card.Add(lockIc);
                }
                var text = new VisualElement { pickingMode = PickingMode.Ignore }; text.style.position = Position.Absolute; text.style.left = 20; text.style.right = 16; text.style.bottom = 18;
                var tl = L(a.Title, 24, a.Cover != null ? Color.white : GInk, true); tl.style.whiteSpace = WhiteSpace.Normal; text.Add(tl);
                var sl = L(a.Sub ?? "", 16, a.Cover != null ? new Color(1f, 1f, 1f, 0.85f) : GInk2); sl.style.whiteSpace = WhiteSpace.Normal; sl.style.marginTop = 2; text.Add(sl);
                card.Add(text);
                string id = a.Id;
                if (a.Locked) Click(card, () => ShowToast("尚未解锁：" + a.Sub)); else Click(card, () => GoPage("album", id));
                row.Add(card);
            }
            return row;
        }

        private static Texture2D s_gradient;
        private static Texture2D GradientTexture()
        {
            if (s_gradient != null) return s_gradient;
            s_gradient = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 32; y++) s_gradient.SetPixel(0, y, new Color(0f, 0f, 0f, 0.62f * (1f - y / 31f)));   // y=0 在底部
            s_gradient.Apply();
            return s_gradient;
        }

        private static VisualElement MoreBody()
        {
            var card = new VisualElement(); card.style.backgroundColor = GCard; Round(card, 28); card.style.paddingTop = 6; card.style.paddingBottom = 6;
            void Row(string id, string label, TabletIconKind icon, string count)
            {
                var r = new VisualElement(); r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center; r.style.height = 84; r.style.paddingLeft = 24; r.style.paddingRight = 24;
                r.Add(new TabletIconElement(icon, 30, GInk) { pickingMode = PickingMode.Ignore });
                var t = L(label, 22, GInk); t.style.marginLeft = 22; t.style.flexGrow = 1; r.Add(t);
                r.Add(L(count, 20, GInk2));
                var chev = new TabletIconElement(TabletIconKind.Back, 24, GInk2) { pickingMode = PickingMode.Ignore }; chev.style.rotate = new Rotate(new Angle(180f, AngleUnit.Degree)); chev.style.marginLeft = 10; r.Add(chev);
                Click(r, () => GoPage("album", id));
                card.Add(r);
            }
            Row("fav", "收藏", TabletIconKind.Heart, TabletGalleryModel.Favorites().Count.ToString());
            Row("illust", "插画", TabletIconKind.Palette, TabletGalleryModel.Illustrations().Count.ToString());
            Row("portraits", "人物立绘", TabletIconKind.Person, TabletGalleryModel.AllPortraits().Count.ToString());
            int locked = TabletGalleryModel.LockedCount();
            var hint = new VisualElement(); hint.style.height = 70; hint.style.paddingLeft = 24; hint.style.justifyContent = Justify.Center;
            hint.Add(L(locked > 0 ? "还有 " + locked + " 张场景 / CG 在剧情里等待解锁" : "场景与 CG 已全部收集", 17, GInk2));
            card.Add(hint);
            return card;
        }

        // ---------- 本机图片 ----------
        private static string FormatBytes(long b)
        {
            if (b < 1024) return b + " B";
            if (b < 1024L * 1024) return (b / 1024f).ToString("0.#") + " KB";
            if (b < 1024L * 1024 * 1024) return (b / 1048576f).ToString("0.#") + " MB";
            return (b / 1073741824f).ToString("0.##") + " GB";
        }

        private static string FormatEta(float sec)
        {
            if (sec < 0f) return "正在估算剩余时间…";
            int s = Mathf.Max(1, Mathf.CeilToInt(sec));
            return s < 60 ? "预计还需约 " + s + " 秒" : "预计还需约 " + (s / 60) + " 分 " + (s % 60) + " 秒";
        }

        /// <summary>同步进度条（照片页顶部、本机图片页都用）。名字固定，定时器直接更新文字和宽度，不重画整页。</summary>
        private static VisualElement SyncBanner(bool compact)
        {
            var card = new VisualElement { name = "sync-banner" };
            card.style.backgroundColor = compact ? Color.clear : GCard; if (!compact) Round(card, 26);
            card.style.paddingLeft = compact ? 0 : 26; card.style.paddingRight = compact ? 0 : 26; card.style.paddingTop = compact ? 14 : 18; card.style.paddingBottom = compact ? 4 : 18;
            if (!compact) { card.style.marginTop = 10; card.style.marginBottom = 4; }
            var top = new VisualElement(); top.style.flexDirection = FlexDirection.Row; top.style.alignItems = Align.Center;
            var title = L("", 21, GInk, true); title.name = "sync-title"; title.style.flexGrow = 1; top.Add(title);
            var pct = L("", 18, GInk2); pct.name = "sync-pct"; top.Add(pct);
            card.Add(top);
            var track = new VisualElement(); track.style.height = 8; Round(track, 4); track.style.marginTop = 12; track.style.backgroundColor = new Color(0f, 0f, 0f, 0.08f);
            var fill = new VisualElement { name = "sync-fill" }; fill.style.height = 8; Round(fill, 4); fill.style.backgroundColor = TabletTheme.AccentOnLight; fill.style.width = Length.Percent(0);
            track.Add(fill); card.Add(track);
            var sub = L("", 16, GInk2); sub.name = "sync-sub"; sub.style.marginTop = 10; card.Add(sub);
            UpdateSyncBanner(card);
            return card;
        }

        private static void UpdateSyncBanner(VisualElement banner)
        {
            if (banner == null) return;
            var title = banner.Q<Label>("sync-title"); var pct = banner.Q<Label>("sync-pct"); var sub = banner.Q<Label>("sync-sub"); var fill = banner.Q("sync-fill");
            if (TabletGalleryLocal.Scanning)
            {
                title.text = "正在查找本机图片…"; pct.text = ""; sub.text = "只读取文件名和修改时间，不会复制任何图片";
                fill.style.width = Length.Percent(4);
                return;
            }
            int done = TabletGalleryLocal.SyncDone, total = Mathf.Max(1, TabletGalleryLocal.SyncTotal);
            title.text = "正在从本机同步照片 " + done + " / " + TabletGalleryLocal.SyncTotal;
            pct.text = Mathf.RoundToInt(100f * done / total) + "%";
            sub.text = FormatEta(TabletGalleryLocal.SyncEtaSeconds) + " · 只生成轻量缩略图，原图不复制";
            fill.style.width = Length.Percent(100f * done / total);
        }

        private static VisualElement Switch(bool on, Action toggle)
        {
            var s = new VisualElement(); s.style.width = 84; s.style.height = 48; Round(s, 24); s.style.flexShrink = 0;
            s.style.backgroundColor = on ? TabletTheme.AccentOnLight : new Color(0.78f, 0.78f, 0.8f, 1f);
            var k = new VisualElement { pickingMode = PickingMode.Ignore }; k.style.position = Position.Absolute; k.style.width = 40; k.style.height = 40; Round(k, 20);
            k.style.top = 4; k.style.left = on ? 40 : 4; k.style.backgroundColor = Color.white;
            s.Add(k); Click(s, toggle);
            return s;
        }

        /// <summary>设置风格的说明卡：每行一个小标题 + 一段解释。</summary>
        private static VisualElement InfoCard(params (string title, string text)[] rows)
        {
            var card = new VisualElement(); card.style.backgroundColor = GCard; Round(card, 28); card.style.paddingTop = 10; card.style.paddingBottom = 10;
            foreach (var r in rows)
            {
                var row = new VisualElement(); row.style.paddingLeft = 26; row.style.paddingRight = 26; row.style.paddingTop = 12; row.style.paddingBottom = 12;
                row.Add(L(r.title, 20, GInk, true));
                var t = L(r.text, 16, GInk2); t.style.whiteSpace = WhiteSpace.Normal; t.style.marginTop = 4; row.Add(t);
                card.Add(row);
            }
            return card;
        }

        private static VisualElement ValueRow(string label, string value, string note = null)
        {
            var row = new VisualElement(); row.style.paddingLeft = 26; row.style.paddingRight = 26; row.style.paddingTop = 14; row.style.paddingBottom = 14;
            var line = new VisualElement(); line.style.flexDirection = FlexDirection.Row; line.style.alignItems = Align.Center;
            var l = L(label, 21, GInk); l.style.flexGrow = 1; line.Add(l);
            line.Add(L(value, 20, GInk, true));
            row.Add(line);
            if (note != null) { var n = L(note, 15, GInk2); n.style.whiteSpace = WhiteSpace.Normal; n.style.marginTop = 4; row.Add(n); }
            return row;
        }

        private static VisualElement LocalBody()
        {
            var col = new VisualElement();
            if (!TabletGalleryLocal.PlatformSupported)
            {
                col.Add(EmptyCard("当前平台不支持读取本机图片", "本机图片目前支持 Windows 与 Android。", TabletIconKind.Tablet));
                return col;
            }
            bool enabled = TabletGalleryLocal.Enabled;
            long cache = TabletGalleryLocal.CacheBytes();

            void StartReading()
            {
                if (TabletGalleryLocal.AllFolders().Count == 0) { ShowToast("请至少选一个位置"); return; }
                TabletGalleryLocal.RequestAccess(ok =>
                {
                    if (ok) { TabletGalleryLocal.Scan(); ShowToast("已允许读取本机图片"); } else ShowToast("没有获得读取图片的权限");
                    Render();
                });
            }

            // ---- 1. 授权开关 ----
            var status = new VisualElement(); status.style.backgroundColor = GCard; Round(status, 28); status.style.paddingLeft = 26; status.style.paddingRight = 26; status.style.paddingTop = 22; status.style.paddingBottom = 22;
            var head = new VisualElement(); head.style.flexDirection = FlexDirection.Row; head.style.alignItems = Align.Center;
            head.Add(new TabletIconElement(TabletIconKind.Tablet, 40, enabled ? TabletTheme.AccentOnLight : GInk2) { pickingMode = PickingMode.Ignore });
            var htx = new VisualElement(); htx.style.marginLeft = 20; htx.style.flexGrow = 1; htx.style.flexShrink = 1;
            htx.Add(L("允许相册读取本机图片", 24, GInk, true));
            int fileCount = TabletGalleryLocal.Files.Count;
            string state = !enabled ? "未开启 · 相册不会读取这台设备上的任何图片"
                : TabletGalleryLocal.Scanning ? "已开启 · 正在查找…"
                : "已开启 · 读取了 " + fileCount + " 张，来自 " + TabletGalleryLocal.AllFolders().Count + " 个位置";
            var stl = L(state, 17, enabled ? TabletTheme.AccentOnLight : GInk2); stl.style.marginTop = 4; stl.style.whiteSpace = WhiteSpace.Normal; htx.Add(stl);
            head.Add(htx);
            head.Add(Switch(enabled, () =>
            {
                if (enabled) { TabletGalleryLocal.Revoke(); ShowToast("已关闭，并清除了缩略图缓存"); Render(); }
                else StartReading();
            }));
            status.Add(head);
            if (enabled && (TabletGalleryLocal.Scanning || TabletGalleryLocal.Syncing)) status.Add(SyncBanner(true));
            col.Add(status);

            // ---- 2. 授权范围 ----
            col.Add(SectionHeader("授权范围"));
            col.Add(InfoCard(
                ("只读，不改动", "只读取你勾选的文件夹里的 JPG / PNG 图片；不会复制、上传、修改或删除任何文件。"),
                ("只在这台设备上", "不联网、不上传；图片只显示在相册里。"),
                ("随时可以关闭", "关掉上面的开关，相册立刻不再读取，缩略图缓存也会一并清除。")));

            // ---- 3. 读取位置 ----
            col.Add(SectionHeader("读取位置", null, enabled ? null : "先选好位置，再打开开关"));
            col.Add(FolderList(!enabled));
            var acts = new VisualElement(); acts.style.flexDirection = FlexDirection.Row; acts.style.flexWrap = Wrap.Wrap; acts.style.marginTop = 14;
            if (TabletGalleryLocal.CanPickFolder)
                acts.Add(PillButton("添加文件夹…", !enabled ? false : true, () =>
                {
                    string picked = TabletGalleryLocal.PickFolder();
                    if (string.IsNullOrEmpty(picked)) return;
                    TabletGalleryLocal.AddFolder(picked); if (enabled) TabletGalleryLocal.Scan();
                    ShowToast("已添加：" + picked); Render();
                }));
            if (enabled) acts.Add(PillButton("重新扫描", false, () => { TabletGalleryLocal.Scan(); ShowToast("正在重新读取本机图片"); Render(); }));
            else
            {
                var go = PillButton("开始读取", true, StartReading);
                go.style.opacity = TabletGalleryLocal.AllFolders().Count > 0 ? 1f : 0.45f;
                acts.Add(go);
            }
            col.Add(acts);

            // ---- 4. 存储占用 ----
            col.Add(SectionHeader("存储占用"));
            var store = new VisualElement(); store.style.backgroundColor = GCard; Round(store, 28); store.style.paddingTop = 6; store.style.paddingBottom = 6;
            store.Add(ValueRow("原图", "0 B", "不复制：相册只记录图片所在的位置，原图一直留在原处。"));
            store.Add(ValueRow("缩略图缓存", enabled || cache > 0 ? FormatBytes(cache) : "尚未生成", "224 像素的压缩小图，只为让相册打开更快；上限 " + FormatBytes(TabletGalleryLocal.CacheLimitBytes) + "，超出会自动清理最旧的。"));
            if (cache > 0)
            {
                var track = new VisualElement(); track.style.height = 8; Round(track, 4); track.style.marginLeft = 26; track.style.marginRight = 26; track.style.marginBottom = 8; track.style.backgroundColor = new Color(0f, 0f, 0f, 0.08f);
                var fill = new VisualElement(); fill.style.height = 8; Round(fill, 4); fill.style.backgroundColor = TabletTheme.AccentOnLight;
                fill.style.width = Length.Percent(Mathf.Max(1.5f, 100f * cache / TabletGalleryLocal.CacheLimitBytes)); track.Add(fill); store.Add(track);
            }
            store.Add(ValueRow("文件索引", "仅内存", "只在内存里记路径和修改时间，不写入磁盘。"));
            col.Add(store);
            if (cache > 0)
            {
                var clr = new VisualElement(); clr.style.flexDirection = FlexDirection.Row; clr.style.marginTop = 14;
                clr.Add(PillButton("清除缩略图缓存（" + FormatBytes(cache) + "）", false, () => { TabletGalleryLocal.ClearCache(); ShowToast("已清除缩略图缓存，再次浏览时会按需重新生成"); Render(); }));
                col.Add(clr);
            }

            // ---- 5. 查看（相册入口，授权后）----
            if (enabled)
            {
                col.Add(SectionHeader("查看"));
                var all = TabletGalleryModel.LocalItems();
                var wrap = new VisualElement(); wrap.style.flexDirection = FlexDirection.Row; wrap.style.flexWrap = Wrap.Wrap;
                void Card(string id, string title, string sub, GalleryItem cover)
                {
                    var c = new VisualElement(); c.style.width = Length.Percent(32); c.style.minWidth = 300; c.style.flexGrow = 1; c.style.height = 112; c.style.marginRight = 14; c.style.marginBottom = 14;
                    c.style.backgroundColor = GCard; Round(c, 26); c.style.flexDirection = FlexDirection.Row; c.style.alignItems = Align.Center; c.style.paddingLeft = 14;
                    c.Add(CoverSquare(cover, 84));
                    var tx = new VisualElement(); tx.style.marginLeft = 16; tx.style.flexShrink = 1;
                    var tl = L(title, 21, GInk); tl.style.overflow = Overflow.Hidden; tx.Add(tl);
                    var sl = L(sub, 15, GInk2); sl.style.marginTop = 4; sl.style.overflow = Overflow.Hidden; tx.Add(sl);
                    c.Add(tx); Click(c, () => GoPage("album", id)); wrap.Add(c);
                }
                Card("local", "全部本机图片", TabletGalleryLocal.Scanning ? "正在读取…" : all.Count + " 张", all.FirstOrDefault());
                foreach (string f in TabletGalleryLocal.AllFolders())
                {
                    var items = AlbumItems("folder:" + f);
                    Card("folder:" + f, System.IO.Path.GetFileName(f.TrimEnd((char)92, '/')), items.Count + " 张 · " + f, items.FirstOrDefault());
                }
                col.Add(wrap);
            }
            return col;
        }

        /// <summary>要读取的位置清单：系统默认位置可以取消勾选，玩家自己添加的文件夹可以移除。</summary>
        private static VisualElement FolderList(bool beforeGrant)
        {
            var card = new VisualElement(); card.style.backgroundColor = GCard; Round(card, 28); card.style.paddingTop = 6; card.style.paddingBottom = 6;
            void Row(string path, bool isDefault)
            {
                var r = new VisualElement(); r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center; r.style.minHeight = 76; r.style.paddingLeft = 24; r.style.paddingRight = 20;
                bool on = !isDefault || TabletGalleryLocal.IsDefaultEnabled(path);
                var box = new VisualElement(); box.style.width = 34; box.style.height = 34; Round(box, 17); box.style.alignItems = Align.Center; box.style.justifyContent = Justify.Center; box.pickingMode = PickingMode.Ignore;
                box.style.backgroundColor = on ? TabletTheme.AccentOnLight : Color.clear;
                box.style.borderTopWidth = box.style.borderBottomWidth = box.style.borderLeftWidth = box.style.borderRightWidth = on ? 0 : 3;
                box.style.borderTopColor = box.style.borderBottomColor = box.style.borderLeftColor = box.style.borderRightColor = new Color(0.72f, 0.72f, 0.75f, 1f);
                if (on) box.Add(new TabletIconElement(TabletIconKind.Check, 22, Color.white) { pickingMode = PickingMode.Ignore });
                r.Add(box);
                var tx = new VisualElement(); tx.style.marginLeft = 20; tx.style.flexGrow = 1; tx.style.flexShrink = 1; tx.pickingMode = PickingMode.Ignore;
                var name = System.IO.Path.GetFileName(path.TrimEnd((char)92, '/')); if (string.IsNullOrEmpty(name)) name = path;
                tx.Add(L(name + (isDefault ? "  · 系统默认" : "  · 你添加的"), 21, GInk));
                var sub = L(path, 15, GInk2); sub.style.marginTop = 2; sub.style.overflow = Overflow.Hidden; tx.Add(sub);
                r.Add(tx);
                if (isDefault)
                    Click(r, () => { TabletGalleryLocal.SetDefaultEnabled(path, !on); if (!beforeGrant) TabletGalleryLocal.Scan(); Render(); });
                else
                {
                    var rm = L("移除", 18, GInk2, true); rm.style.paddingLeft = 16; rm.style.paddingRight = 8;
                    Click(rm, () => { TabletGalleryLocal.RemoveFolder(path); if (!beforeGrant) TabletGalleryLocal.Scan(); Render(); });
                    r.Add(rm);
                }
                card.Add(r);
            }
            var defaults = TabletGalleryLocal.DefaultFolders();
            foreach (string d in defaults) Row(d, true);
            foreach (string f in TabletGalleryLocal.ExtraFolders()) if (!defaults.Contains(f)) Row(f, false);
            if (card.childCount == 0)
            {
                var none = L(TabletGalleryLocal.CanPickFolder ? "还没有可读取的位置，点下面的「添加文件夹…」选一个。" : "这台设备上没有找到图片目录。", 18, GInk2);
                none.style.paddingLeft = 24; none.style.paddingTop = 22; none.style.paddingBottom = 22; card.Add(none);
            }
            return card;
        }

        private static VisualElement PillButton(string text, bool primary, Action act)
        {
            var b = new VisualElement(); b.style.height = 52; b.style.paddingLeft = 28; b.style.paddingRight = 28; Round(b, 26);
            b.style.marginRight = 12; b.style.marginBottom = 10; b.style.justifyContent = Justify.Center; b.style.alignSelf = Align.FlexStart;
            b.style.backgroundColor = primary ? TabletTheme.AccentOnLight : GCard;
            b.Add(L(text, 18, primary ? Color.white : GInk, true));
            Click(b, act);
            return b;
        }

        // ================= 相册详情 =================
        private static void BuildAlbumPage(VisualElement body)
        {
            string id = s_albumId;
            var items = AlbumItems(id);
            int open = items.Count(i => i.Unlocked);
            var sub = L(open + " 张" + (items.Count > open ? " · " + (items.Count - open) + " 张未解锁" : ""), 17, GInk2);
            sub.style.alignSelf = Align.Center; sub.style.marginBottom = 14; body.Add(sub);
            if (items.Count == 0)
            {
                body.Add(EmptyCard("这里还是空的", id == "fav" ? "在查看图片时点右上角的爱心，就会收藏到这里。" : "还没有内容。", id == "fav" ? TabletIconKind.Heart : TabletIconKind.Image));
                return;
            }
            // 人物相册里，每个人物的简介放在最上面
            if (id.StartsWith("char:"))
            {
                var info = StoryArchiveCatalog.Characters.FirstOrDefault(c => c.id == id.Substring(5));
                if (info != null) { var intro = EmptyCard(info.name + " · " + info.type, info.intro, TabletIconKind.Person); intro.style.marginBottom = 16; body.Add(intro); }
            }
            body.Add(BuildGrid(items, () => AlbumItems(id)));
        }

        // ================= 全屏查看 =================
        private static void ShowViewer(List<GalleryItem> list, int index)
        {
            if (s_win == null || list.Count == 0) return;
            index = Mathf.Clamp(index, 0, list.Count - 1);
            var layer = new VisualElement { name = "gallery-viewer" };
            layer.style.position = Position.Absolute; layer.style.left = 0; layer.style.right = 0; layer.style.top = 0; layer.style.bottom = 0;
            layer.style.backgroundColor = new Color(0.04f, 0.04f, 0.05f, 0.97f);
            s_win.Add(layer);
            Texture2D owned = null;
            bool infoOpen = false;

            void Free() { if (owned != null) { UnityEngine.Object.Destroy(owned); owned = null; } }
            void Close() { Free(); layer.RemoveFromHierarchy(); if (s_page == "album" || s_page == "photos") Render(); }

            void Draw()
            {
                layer.Clear();
                if (owned != null) { UnityEngine.Object.Destroy(owned); owned = null; }
                var it = list[index];
                Texture tex;
                if (it.Kind == GalleryKind.Local) { owned = TabletGalleryLocal.LoadFull(it.FilePath, 4096); tex = owned; }
                else tex = ItemTexture(it);

                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.position = Position.Absolute; img.style.left = 0; img.style.right = 0; img.style.top = 90; img.style.bottom = infoOpen ? 190 : 20;
                layer.Add(img);

                var top = new VisualElement(); top.style.position = Position.Absolute; top.style.left = 0; top.style.right = 0; top.style.top = 0; top.style.height = 86;
                top.style.flexDirection = FlexDirection.Row; top.style.alignItems = Align.Center; top.style.paddingLeft = 20; top.style.paddingRight = 20; top.style.paddingTop = 14;
                top.Add(CircleButton(TabletIconKind.Back, "返回", Close, 46f, new Color(1f, 1f, 1f, 0.14f)));
                var title = L(it.Title ?? "", 20, Color.white, true); title.style.flexGrow = 1; title.style.unityTextAlign = TextAnchor.MiddleCenter; top.Add(title);
                var prefs = GameMainUI.Instance?.PresentationPreferences;
                if (it.Kind == GalleryKind.Wallpaper && prefs != null)
                {
                    bool isDefault = it.Group == TabletGalleryModel.DefaultWallpaperId;
                    bool applied = TabletGalleryModel.EffectiveWallpaperId(prefs.DesktopWallpaperId) == it.Group;
                    bool current = applied && isDefault;   // 默认壁纸正在用：没有可恢复的
                    var apply = new Button(() =>
                    {
                        prefs.SetDesktopWallpaper(applied || isDefault ? "" : it.Group);
                        ShowToast(prefs.LastError ?? (applied ? "已恢复默认壁纸" : "已设为桌面壁纸"));
                        Draw();
                    });
                    apply.name = "gallery-apply-wallpaper";
                    apply.text = current ? "当前壁纸" : applied ? "恢复默认壁纸" : "设为桌面壁纸";
                    apply.style.minHeight = 44;
                    apply.style.marginRight = 12;
                    apply.SetEnabled(tex != null && !prefs.IsReadOnly && !current);
                    top.Add(apply);
                }
                var heartBtn = CircleButton(TabletIconKind.Heart, it.Favorite ? "取消收藏" : "收藏", () => { TabletGalleryModel.SetFavorite(it.Id, !it.Favorite); Draw(); }, 46f, it.Favorite ? new Color(0.92f, 0.25f, 0.32f, 1f) : new Color(1f, 1f, 1f, 0.14f));
                heartBtn.Q<TabletIconElement>().IconColor = Color.white;
                heartBtn.style.marginRight = 10; top.Add(heartBtn);
                var infoBtn = CircleButton(TabletIconKind.Dots, "详情", () => { infoOpen = !infoOpen; Draw(); }, 46f, new Color(1f, 1f, 1f, 0.14f));
                infoBtn.Q<TabletIconElement>().IconColor = Color.white; top.Add(infoBtn);
                var backIc = top.Q<TabletIconElement>(); if (backIc != null) backIc.IconColor = Color.white;
                layer.Add(top);

                if (list.Count > 1)
                {
                    void Arrow(bool left)
                    {
                        var a = CircleButton(TabletIconKind.Back, left ? "上一张" : "下一张", () => { index = (index + (left ? -1 : 1) + list.Count) % list.Count; Draw(); }, 56f, new Color(1f, 1f, 1f, 0.16f));
                        a.Q<TabletIconElement>().IconColor = Color.white;
                        a.style.position = Position.Absolute; a.style.top = Length.Percent(46);
                        if (left) a.style.left = 20; else { a.style.right = 20; a.Q<TabletIconElement>().style.rotate = new Rotate(new Angle(180f, AngleUnit.Degree)); }
                        layer.Add(a);
                    }
                    Arrow(true); Arrow(false);
                }

                if (infoOpen)
                {
                    var info = new VisualElement(); info.style.position = Position.Absolute; info.style.left = 24; info.style.right = 24; info.style.bottom = 24; info.style.height = 150;
                    info.style.backgroundColor = new Color(1f, 1f, 1f, 0.10f); Round(info, 24); info.style.paddingLeft = 24; info.style.paddingRight = 24; info.style.paddingTop = 16;
                    info.Add(L(it.Title ?? "", 22, Color.white, true));
                    var d = L(string.IsNullOrEmpty(it.Desc) ? KindName(it.Kind) : it.Desc, 16, new Color(1f, 1f, 1f, 0.72f)); d.style.whiteSpace = WhiteSpace.Normal; d.style.marginTop = 6; info.Add(d);
                    string meta = KindName(it.Kind) + (it.Kind == GalleryKind.Local ? " · " + it.Time.ToString("yyyy-MM-dd HH:mm") : "") + "  ·  " + (index + 1) + " / " + list.Count;
                    var m = L(meta, 14, new Color(1f, 1f, 1f, 0.5f)); m.style.marginTop = 8; info.Add(m);
                    layer.Add(info);
                }
            }
            // the task can be closed or reclaimed without Back: let the decoded photo go, and decode it again if the view returns
            bool away = false;
            layer.RegisterCallback<DetachFromPanelEvent>(_ => { away = true; Free(); });
            layer.RegisterCallback<AttachToPanelEvent>(_ => { if (away) { away = false; Draw(); } });
            Draw();
        }

        private static string KindName(GalleryKind k)
        {
            switch (k)
            {
                case GalleryKind.Cg: return "剧情 CG"; case GalleryKind.Scene: return "场景"; case GalleryKind.Portrait: return "人物立绘";
                case GalleryKind.Wallpaper: return "壁纸";
                case GalleryKind.Illustration: return "插画"; default: return "本机图片";
            }
        }
    }
}
