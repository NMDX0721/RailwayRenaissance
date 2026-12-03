using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.UI.Interact
{
    // Draws a FlowChartData: the path taken in the accent colour, paths not taken dimmed with a red key and their name withheld,
    // endings with a thumbnail. Drag to pan, wheel to zoom. Add it to any UI Toolkit panel; Show() puts it over the interaction layer.
    public sealed class FlowChartView : VisualElement
    {
        const float ColumnW = 270f, RowH = 96f, NodeW = 210f, NodeH = 50f, EndW = 250f, EndH = 176f;
        FlowChartData data;
        readonly VisualElement canvas, wires;
        Vector2 pan = new Vector2(110f, 560f); float zoom = 1f; bool dragging; Vector2 last;
        public event Action Closed;
        static FlowChartView current;
        public static bool Open => current != null && current.panel != null;

        public FlowChartView(FlowChartData chart)
        {
            data = chart; style.position = Position.Absolute; style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            generateVisualContent += Backdrop; style.overflow = Overflow.Hidden; pickingMode = PickingMode.Position;
            canvas = T.Absolute(); Add(canvas);
            wires = T.Absolute(); canvas.Add(wires); wires.generateVisualContent += Wires;
            var cards = new List<(VisualElement e, int column)>(); foreach (var n in data.nodes) { var card = Node(n); canvas.Add(card); cards.Add((card, n.column)); }
            // the chapter unrolls from left to right
            float born = Time.realtimeSinceStartup;
            void Unroll()
            {
                float since = Time.realtimeSinceStartup - born; wires.style.opacity = InteractEase.Stagger(since, 2, .08f, .6f);
                foreach (var (e, column) in cards) { float t = InteractEase.Stagger(since, column, .08f, .4f); e.style.opacity = t; e.style.translate = new Translate((1f - InteractEase.Back(t)) * -50f, 0f); }
            }
            Unroll(); if (!InteractEase.Instant) schedule.Execute(Unroll).Every(16).Until(() => Time.realtimeSinceStartup - born > 1.6f);
            Header();
            // long chapters start zoomed out far enough to show both ends
            int last_ = 0; foreach (var n in data.nodes) last_ = Mathf.Max(last_, n.column);
            zoom = Mathf.Clamp((1920f - 220f) / (last_ * ColumnW + EndW), .6f, 1f);
            Place();
            RegisterCallback<PointerDownEvent>(e => { dragging = true; last = e.position; this.CapturePointer(e.pointerId); });
            RegisterCallback<PointerUpEvent>(e => { dragging = false; this.ReleasePointer(e.pointerId); });
            RegisterCallback<PointerMoveEvent>(e => { if (!dragging) return; pan += (Vector2)e.position - last; last = e.position; Place(); });
            RegisterCallback<WheelEvent>(e => { zoom = Mathf.Clamp(zoom - Mathf.Sign(e.delta.y) * .1f, .5f, 1.6f); Place(); });
        }

        public static FlowChartView Show(FlowChartData chart)
        {
            var sheet = InteractLayer.Sheet("chart", InteractLayer.Chart); sheet.Clear();
            var view = new FlowChartView(chart); sheet.Add(view); current = view; return view;
        }

        public void Close() { RemoveFromHierarchy(); if (current == this) current = null; Closed?.Invoke(); }

        // an extra word beside the one that closes the chart
        public void AddAction(string text, Action act)
        {
            var e = T.Box(); T.Pad(e, 14f, 8f); e.pickingMode = PickingMode.Position; e.style.position = Position.Absolute; e.style.right = 480f; e.style.bottom = 48f;
            e.Add(T.Label(text, T.Body, T.Text, true)); var line = T.Streak(160f); line.style.marginTop = 6f; e.Add(line);
            e.RegisterCallback<PointerDownEvent>(ev => { ev.StopPropagation(); act?.Invoke(); }); Add(e);
        }

        // not a black sheet: dusk running from indigo to deep teal over the scene, with two soft pools of the accent colours in it
        void Backdrop(MeshGenerationContext ctx)
        {
            float w = layout.width, h = layout.height; if (!(w > 1f)) return;
            var mesh = ctx.Allocate(4, 6);
            void Add(float x, float y, Color c) => mesh.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = c });
            Add(0, 0, new Color(.17f, .17f, .38f, .95f)); Add(w, 0, new Color(.10f, .24f, .42f, .93f));
            Add(w, h, new Color(.05f, .30f, .36f, .95f)); Add(0, h, new Color(.08f, .12f, .27f, .96f));
            foreach (var i in new ushort[] { 0, 1, 2, 0, 2, 3 }) mesh.SetNextIndex(i);
            T.Pool(ctx, new Vector2(w * .86f, h * .16f), w * .42f, h * .52f, T.Fade(T.Accent2, .30f));
            T.Pool(ctx, new Vector2(w * .22f, h * .92f), w * .46f, h * .44f, T.Fade(T.Accent, .16f));
        }

        void Place() { canvas.style.translate = new Translate(pan.x, pan.y); canvas.style.scale = new Scale(new Vector2(zoom, zoom)); canvas.style.transformOrigin = new TransformOrigin(0, 0); }

        static Vector2 Size(FlowNode n) => n.kind == FlowNodeKind.Ending || n.kind == FlowNodeKind.Start && n.thumbnail != null ? new Vector2(EndW, EndH) : new Vector2(NodeW, NodeH);
        static Vector2 At(FlowNode n) => new Vector2(n.column * ColumnW, n.row * RowH);

        void Header()
        {
            var head = T.Absolute(); head.style.left = 96f; head.style.top = 70f; Add(head);
            var done = T.Row(); head.Add(done);
            done.Add(T.Label("本章走过 " + data.Reached + " / " + data.Total, T.Body, T.Accent, true));
            if (data.Total > data.Reached) { var miss = T.Label("漏项 " + (data.Total - data.Reached), T.Body, T.Missed, true); miss.style.marginLeft = 18f; done.Add(miss); }
            var rule = T.Streak(520f); rule.style.marginTop = 8f; rule.style.marginBottom = 6f; head.Add(rule);
            head.Add(T.Label(data.chapter, T.Big + 12, T.Text));
            if (!string.IsNullOrEmpty(data.subtitle)) head.Add(T.Label(data.subtitle, T.Body, T.TextSoft));

            var legend = T.Row(); legend.style.position = Position.Absolute; legend.style.left = 96f; legend.style.bottom = 56f; Add(legend);
            foreach (var (kind, name) in new[] { (FlowNodeKind.Start, "起点"), (FlowNodeKind.Action, "行动"), (FlowNodeKind.Decision, "抉择"), (FlowNodeKind.Ending, "结局") })
            {
                var item = T.Row(); item.style.marginRight = 30f; item.Add(Mark(kind, T.Accent, 18f)); var l = T.Label(name, T.Small, T.TextSoft); l.style.marginLeft = 8f; item.Add(l); legend.Add(item);
            }
            var key = T.Row(); key.Add(Key(18f)); var kl = T.Label("未走过的路", T.Small, T.TextSoft); kl.style.marginLeft = 8f; key.Add(kl); legend.Add(key);

            // the way out: a round button in the corner of the window
            const float Size = 46f; bool over = false;
            var close = T.Absolute(); close.name = "close"; close.pickingMode = PickingMode.Position; close.style.right = 56f; close.style.top = 56f; close.style.width = Size; close.style.height = Size;
            close.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; var c = Vector2.one * Size * .5f;
                T.Disc(p, c, Size * .5f - 1f, T.Fade(over ? T.Accent : T.Text, over ? .40f : .16f)); T.Ring(p, c, Size * .5f - 1f, T.Fade(T.Text, .75f), 1.4f);
                T.Poly(p, new[] { c + new Vector2(-7f, -7f), c + new Vector2(7f, 7f) }, T.Text, 3f); T.Poly(p, new[] { c + new Vector2(-7f, 7f), c + new Vector2(7f, -7f) }, T.Text, 3f);
            };
            close.RegisterCallback<PointerEnterEvent>(_ => { over = true; close.MarkDirtyRepaint(); });
            close.RegisterCallback<PointerLeaveEvent>(_ => { over = false; close.MarkDirtyRepaint(); });
            close.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); Close(); }); Add(close);

            var back = T.Box(); T.Pad(back, 14f, 8f); back.pickingMode = PickingMode.Position; back.style.position = Position.Absolute; back.style.right = 80f; back.style.bottom = 48f;
            back.Add(T.Label("拖动查看 · 滚轮缩放 · 点此返回", T.Body, T.Text, true)); var bs = T.Streak(270f); bs.style.marginTop = 6f; back.Add(bs); back.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); Close(); }); Add(back);
        }

        // node kinds differ by shape: ring = start, square = action, diamond = decision, star = ending
        static VisualElement Mark(FlowNodeKind kind, Color colour, float size)
        {
            var e = T.Box(); e.style.width = size; e.style.height = size; e.style.flexShrink = 0;
            e.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; var c = new Vector2(size * .5f, size * .5f); float r = size * .42f;
                if (kind == FlowNodeKind.Start) { T.Ring(p, c, r, colour, 2.5f); T.Disc(p, c, r * .4f, colour); }
                else if (kind == FlowNodeKind.Action) T.Poly(p, new[] { c + new Vector2(-r, -r), c + new Vector2(r, -r), c + new Vector2(r, r), c + new Vector2(-r, r) }, colour, 2.5f, true);
                else if (kind == FlowNodeKind.Decision) T.Poly(p, new[] { c + new Vector2(0, -r * 1.2f), c + new Vector2(r * 1.2f, 0), c + new Vector2(0, r * 1.2f), c + new Vector2(-r * 1.2f, 0) }, colour, 2.5f, true);
                else InteractGlyph.Draw(p, c, size * .5f, InteractGesture.Star, colour);
            };
            return e;
        }

        static VisualElement Key(float size)
        {
            var e = T.Box(); e.style.width = size; e.style.height = size; e.style.flexShrink = 0;
            e.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; float u = size / 18f;
                T.Ring(p, new Vector2(5, 9) * u, 3.6f * u, T.Missed, 2.4f * u);
                T.Poly(p, new[] { new Vector2(8.6f, 9) * u, new Vector2(17, 9) * u, new Vector2(17, 13.5f) * u }, T.Missed, 2.4f * u); T.Poly(p, new[] { new Vector2(13, 9) * u, new Vector2(13, 12.5f) * u }, T.Missed, 2.4f * u);
            };
            return e;
        }

        VisualElement Node(FlowNode n)
        {
            var size = Size(n); var at = At(n); bool picture = size.y > NodeH;
            var node = T.Absolute(); node.style.left = at.x; node.style.top = at.y - size.y * .5f; node.style.width = size.x; node.style.height = size.y;
            if (picture)
            {
                var shot = T.Box(n.reached ? (Color?)null : T.Fade(T.Text, .06f)); shot.style.height = size.y - NodeH; shot.style.alignItems = Align.Center; shot.style.justifyContent = Justify.Center; T.Round(shot, 22f);
                if (n.reached && n.thumbnail != null) { shot.style.backgroundImage = new StyleBackground(n.thumbnail); shot.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center); shot.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center); shot.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover); }
                else shot.Add(InteractGlyph.Make(InteractGesture.Lock, 34f, T.TextMute));
                node.Add(shot);
            }
            var row = T.Row(); row.style.height = NodeH; T.Pad(row, 6f, 0f); node.Add(row);
            if (n.reached) node.generateVisualContent += ctx => T.Beam(ctx.painter2D, new Vector2(6f, size.y - 1f), new Vector2(size.x, size.y - 1f), 4f, 1f, T.Accent, T.Fade(T.Accent2, 0f));
            row.Add(n.reached ? Mark(n.kind, T.Accent, 22f) : Key(20f));
            var words = T.Box(); words.style.marginLeft = 12f; words.style.flexShrink = 1; row.Add(words);
            words.Add(T.Label(n.reached ? n.label : "？？？", T.Body + 1, n.reached ? T.Text : T.TextMute, n.reached));
            if (!n.reached && !string.IsNullOrEmpty(n.requires)) words.Add(T.Label("需要：" + n.requires, 14, T.TextMute));
            return node;
        }

        void Wires(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            // untaken first, so the taken path lies on top
            foreach (bool taken in new[] { false, true })
                foreach (var n in data.nodes)
                    foreach (var id in n.from)
                    {
                        var a = data.Find(id); if (a == null) continue;
                        bool on = a.reached && n.reached; if (on != taken) continue;
                        var s = At(a) + new Vector2(Size(a).x, 0); var e = At(n); float bend = Mathf.Max(30f, (e.x - s.x) * .5f);
                        p.lineCap = LineCap.Round; p.strokeColor = on ? T.Accent : T.Fade(T.Text, .22f); p.lineWidth = on ? 3.5f : 1.6f;
                        p.BeginPath(); p.MoveTo(s); p.BezierCurveTo(s + new Vector2(bend, 0f), e - new Vector2(bend, 0f), e); p.Stroke();
                        if (on) T.Glow(p, e, 4f, T.Accent, 1f);
                        T.Disc(p, e, on ? 4.5f : 2.5f, on ? T.Accent : T.Fade(T.Text, .35f));
                    }
        }
    }
}
