using System;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UIElements;
using static RailwayRenaissance.UI.Tablet.TabletUIHelper;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    public static class TabletBookmarksUI
    {
        public static void Build(VisualElement win, Action back, Action onExit = null, Action<string> toast = null)
        {
            win.Clear();
            var body = BuildAppBody(win, "阅读书签", "自动保存阅读位置，也可以从剧情菜单手动收藏");
            body.name = "tablet-bookmarks";
            var backButton = new Button(back) { text = "返回剧情", name = "bookmarks-back" };
            StyleAction(backButton); backButton.style.alignSelf = Align.FlexStart; body.Add(backButton);
            body.Add(BuildShelf(GetAll(), "", toast, onExit, () => Build(win, back, onExit, toast)));
        }

        public static List<BookmarkManager.Bookmark> GetAll()
        {
            var bookmarks = BookmarkManager.GetAllManual();
            bookmarks.AddRange(BookmarkManager.GetAllAuto());
            bookmarks.Sort((left, right) => right.updatedAt.CompareTo(left.updatedAt));
            return bookmarks;
        }

        public static VisualElement BuildShelf(IEnumerable<BookmarkManager.Bookmark> bookmarks, string query,
            Action<string> toast, Action onExit = null, Action onChanged = null)
        {
            var shelf = new VisualElement { name = "story-bookmark-shelf" };
            foreach (var bookmark in bookmarks)
                if (Matches(bookmark, query)) shelf.Add(BuildCard(bookmark, toast, onExit, onChanged));
            if (shelf.childCount == 0)
            {
                var empty = new Label(string.IsNullOrWhiteSpace(query) ? "暂无剧情书签" : "没有匹配的剧情书签");
                empty.AddToClassList("notes-empty");
                empty.style.unityFontDefinition = Fd();
                shelf.Add(empty);
            }
            return shelf;
        }

        private static bool Matches(BookmarkManager.Bookmark bookmark, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            return (bookmark.name ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (bookmark.episodeTitle ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (bookmark.previewText ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static VisualElement BuildCard(BookmarkManager.Bookmark bookmark, Action<string> toast,
            Action onExit = null, Action onChanged = null)
        {
            bool playable = BookmarkManager.TryGetTarget(bookmark, out var scene, out int sceneCount);
            var card = new VisualElement { name = "bookmark-" + bookmark.id };
            card.AddToClassList("story-bookmark-card");
            var cover = new VisualElement { name = "bookmark-cover-" + bookmark.id };
            cover.AddToClassList("story-bookmark-cover");
            card.Add(cover);
            Texture2D art = playable && !string.IsNullOrEmpty(scene.bg) ? Resources.Load<Texture2D>("bg/" + scene.bg) : null;
            if (art != null)
            {
                cover.style.backgroundImage = new StyleBackground(art);
                cover.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                cover.AddToClassList("story-bookmark-has-art");
            }
            else cover.Add(new TabletIconElement(TabletIconKind.Rails, 54, new Color(.72f, .67f, .52f, .72f)));

            var content = new VisualElement();
            content.AddToClassList("story-bookmark-content");
            card.Add(content);
            var marker = new VisualElement();
            marker.AddToClassList("story-bookmark-marker");
            marker.Add(new TabletIconElement(bookmark.isAuto ? TabletIconKind.Clock : TabletIconKind.Bookmark, 17,
                new Color(.87f, .72f, .45f)));
            var type = new Label(bookmark.isAuto ? "自动记录" : "手动收藏");
            type.style.unityFontDefinition = Fd();
            marker.Add(type);
            content.Add(marker);
            string title = string.IsNullOrWhiteSpace(bookmark.episodeTitle) ? bookmark.name : bookmark.episodeTitle;
            var heading = new Label(title ?? "剧情书签");
            heading.AddToClassList("story-bookmark-title");
            heading.style.unityFontDefinition = FdBold();
            heading.tooltip = heading.text;
            content.Add(heading);
            var position = new Label(playable ? $"第 {bookmark.episodeNum} 话 · 场景 {bookmark.sceneIndex + 1}/{sceneCount}" : "原剧情位置已失效");
            position.AddToClassList("story-bookmark-position");
            position.style.unityFontDefinition = Fd();
            content.Add(position);
            if (playable)
            {
                var track = new VisualElement();
                track.AddToClassList("story-bookmark-track");
                var progress = new VisualElement();
                progress.style.width = Length.Percent(100f * ((bookmark.sceneIndex + (bookmark.dialogueIndex + 1f) / scene.d.Length) / sceneCount));
                track.Add(progress);
                content.Add(track);
            }
            if (!string.IsNullOrWhiteSpace(bookmark.previewText))
            {
                var snippet = new Label(bookmark.previewText);
                snippet.AddToClassList("story-bookmark-snippet");
                snippet.style.unityFontDefinition = Fd();
                content.Add(snippet);
            }

            var actions = new VisualElement();
            actions.AddToClassList("story-bookmark-actions");
            content.Add(actions);
            var jump = new Button(() =>
            {
                if (!StoryReplayService.StartBookmark(bookmark, onExit))
                    toast?.Invoke("暂时无法回看这个书签");
            }) { name = "bookmark-jump-" + bookmark.id };
            jump.AddToClassList("story-bookmark-replay");
            jump.style.unityFontDefinition = FdBold();
            jump.Add(new TabletIconElement(TabletIconKind.Play, 16, InkPrimary));
            var action = new Label("从这里回看") { pickingMode = PickingMode.Ignore };
            jump.Add(action);
            jump.SetEnabled(playable);
            actions.Add(jump);
            if (!bookmark.isAuto && onChanged != null)
            {
                var remove = new Button(() =>
                    RailwayRenaissance.UI.Tablet.SystemShell.TabletConfirmDialog.Show(card, "删除书签", "确定删除这条剧情书签？", "删除", () =>
                    {
                        BookmarkManager.RemoveManual(bookmark.id);
                        onChanged();
                    })) { name = "bookmark-delete-" + bookmark.id, tooltip = "删除书签" };
                remove.AddToClassList("story-bookmark-remove");
                SetButtonIcon(remove, TabletIconKind.Trash, 18, new Color(.93f, .88f, .76f));
                actions.Add(remove);
            }
            return card;
        }

        public static void StyleAction(Button button, bool primary = false, bool danger = false)
        {
            button.style.minHeight = 48; button.style.minWidth = 112; button.style.marginRight = 10;
            button.style.paddingLeft = 18; button.style.paddingRight = 18;
            button.style.borderTopLeftRadius = 14; button.style.borderTopRightRadius = 14;
            button.style.borderBottomLeftRadius = 14; button.style.borderBottomRightRadius = 14;
            button.style.borderTopWidth = 0; button.style.borderBottomWidth = 0;
            button.style.borderLeftWidth = 0; button.style.borderRightWidth = 0;
            button.style.backgroundColor = primary ? AccentSystem : danger ? new Color(0.78f,0.2f,0.16f,0.1f) : SurfaceHover;
            button.style.color = primary ? Color.white : danger ? new Color(0.7f,0.17f,0.14f) : InkPrimary;
            button.style.fontSize = 16; button.style.unityFontDefinition = Fd();
        }
    }
}
