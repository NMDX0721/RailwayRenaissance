using System;
using System.Collections.Generic;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    // What CabContextInteraction shows, in the shared look: the part's name and its actions floating beside it, short answers under the top
    // edge. No boxes. (The driving guide draws itself: DriveGuideView.)
    public sealed class CabContextCard
    {
        public struct Item { public string label; public bool hold; public string reason; }

        VisualElement sheet, card, rows, feedback; Label title, footer, feedbackText;
        string key = ""; Action<int> pick; float progress;
        readonly string layer;
        public CabContextCard(string layer = "context") => this.layer = layer;

        void Build()
        {
            if (sheet != null && sheet.panel != null) return;
            sheet = InteractLayer.Sheet(layer, InteractLayer.Prompts); sheet.Clear(); key = "";
            card = InteractGlass.Dress(T.Absolute(), 24f); card.style.width = 380f; T.Pad(card, 16f, 12f); sheet.Add(card); title = T.Label("", T.Title, T.Text, true); card.Add(title);
            var line = T.Streak(220f); line.style.marginTop = 4f; line.style.marginBottom = 6f; card.Add(line);
            rows = T.Box(); card.Add(rows);
            footer = T.Label("", 16, T.TextSoft); footer.style.marginTop = 6f; card.Add(footer);
            feedback = T.Absolute(); feedback.style.left = Length.Percent(25f); feedback.style.width = Length.Percent(50f); feedback.style.top = 66f; feedback.style.alignItems = Align.Center; sheet.Add(feedback);
            var f = InteractGlass.Dress(T.Box(), 20f); T.Pad(f, 20f, 10f); f.style.alignItems = Align.Center; feedback.Add(f); feedbackText = T.Label("", T.Body + 1, T.Text, true); feedbackText.style.whiteSpace = WhiteSpace.Normal; feedbackText.style.unityTextAlign = TextAnchor.MiddleCenter; f.Add(feedbackText);
            Hide(); feedback.style.display = DisplayStyle.None;
        }

        public void Clear() { sheet?.Clear(); sheet = null; }
        public void Hide() { if (card != null) card.style.display = DisplayStyle.None; }
        public void Feedback(string text) { Build(); feedback.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex; feedbackText.text = text ?? ""; }

        // returns the card's area in IMGUI screen pixels so the caller can tell when the pointer is on it
        public Rect Show(Camera view, Vector3 anchor, string name, List<Item> items, int selected, float held, string keyLabel, Action<int> onPick)
        {
            Build(); pick = onPick; progress = held; title.text = name; footer.text = "[" + keyLabel + "] 执行 · ↑↓ / 滚轮 / 点击选择";
            var sb = new System.Text.StringBuilder().Append(selected);
            foreach (var i in items) sb.Append('|').Append(i.label).Append(i.reason);
            if (sb.ToString() != key)
            {
                key = sb.ToString(); rows.Clear();
                for (int n = 0; n < items.Count; n++)
                {
                    var item = items[n]; bool now = n == selected, locked = item.reason != null; int index = n;
                    var row = T.Row(); T.Pad(row, 14f, 5f); row.pickingMode = PickingMode.Position; rows.Add(row);
                    if (now) row.generateVisualContent += ctx =>
                    {
                        var p = ctx.painter2D; float h = row.layout.height;
                        T.Beam(p, new Vector2(2f, 4f), new Vector2(2f, h - 4f), 5f, 3f, T.Accent, T.Accent2);
                        if (progress > 0f) T.Beam(p, new Vector2(14f, h - 1f), new Vector2(14f + 220f * progress, h - 1f), 4f, 4f, T.Accent2, T.Accent);
                    };
                    var w = T.Box(); row.Add(w);
                    w.Add(T.Label(item.label + (item.hold ? "（长按）" : ""), T.Body + (now ? 4 : 1), locked ? T.TextMute : now ? T.Text : T.TextSoft, now));
                    if (locked && now) w.Add(T.Label(item.reason, 16, T.Urgent));
                    row.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); pick?.Invoke(index); });
                }
            }
            foreach (var row in rows.Children()) row.MarkDirtyRepaint();
            card.style.display = DisplayStyle.Flex;
            var size = InteractLayer.Size(sheet);
            var at = InteractLayer.ToPanel(view, sheet, anchor);
            float h2 = card.layout.height; if (float.IsNaN(h2) || h2 < 1f) h2 = 90f + items.Count * 44f;
            float x = Mathf.Clamp(at.x + 60f, 24f, size.x - 404f), y = Mathf.Clamp(at.y - h2 * .5f, 70f, size.y - h2 - 120f);
            card.style.left = x; card.style.top = y;
            float sx = Screen.width / size.x, sy = Screen.height / size.y;
            return new Rect(x * sx, y * sy, 380f * sx, h2 * sy);
        }
    }
}
