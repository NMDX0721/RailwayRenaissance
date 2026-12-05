using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.UI.Interact
{
    public enum PanelDock { TopLeft, TopCenter, TopRight, BottomLeft, BottomCenter, BottomRight, Center }

    // Settings dialogs, information pages and test panels in the shared look: a pane of liquid glass, round icon dials, light under what
    // is on, rings and lines for switches and sliders. The owner builds it once with value readers and calls Refresh() every frame; the
    // rows cascade in when it appears and answer the pointer on a spring. A modal one is a full screen page on a dusk
    // gradient; only a small thing like changing the badge face is a window over the live picture (see Window).
    // Folded panels share one rail of round buttons on the right edge and open one at a time as a drawer beside it.
    public sealed class InteractPanel
    {
        public const int Layer = 35, ModalLayer = 55;
        readonly VisualElement host, box, body;
        readonly List<Action<float>> binds = new List<Action<float>>();
        readonly List<VisualElement> cascade = new List<VisualElement>();
        readonly bool modal; bool blocking; float age, last = -1f;

        public bool Alive => host.panel != null;
        public VisualElement Body => body;
        // laid out and measurable
        public bool Ready => Alive && box.worldBound.width > 1f;
        // a folded panel shows its title as a word to press; the rows open under it
        public bool Open
        {
            get => open;
            set
            {
                if (value && fold != null) foreach (var other in live) if (other != this && other.fold != null && other.open) { other.open = false; other.Fold(); }
                open = value; Fold();
            }
        }
        bool open = true, passive; readonly float width; readonly string fold; ScrollView scroller;
        public const float RailRoom = 118f, RailStep = 92f;
        readonly Icon icon; VisualElement rail_;
        // a rail button that does something else than open a drawer
        public Action Instead;
        int Order => icon == Icon.Gear ? 0 : icon == Icon.Lamp ? 1 : icon == Icon.Headlight ? 2 : icon == Icon.Clock ? 3 : icon == Icon.Wheel ? 4 : 5;

        static readonly List<InteractPanel> live = new List<InteractPanel>();
        // single things outside the panels that take the pointer for themselves (the work badge's medallion)
        static readonly List<VisualElement> pressables = new List<VisualElement>();
        public static void Pressable(VisualElement e) { pressables.RemoveAll(x => x.panel == null); pressables.Add(e); }
        static bool OnPressable(Vector2 gui)
        {
            foreach (var e in pressables)
            {
                if (e.panel == null || e.parent == null || e.parent.resolvedStyle.display == DisplayStyle.None) continue;
                var size = e.panel.visualTree.layout.size; var at = new Vector2(gui.x / Mathf.Max(1, Screen.width) * size.x, gui.y / Mathf.Max(1, Screen.height) * size.y);
                if (e.worldBound.Contains(at)) return true;
            }
            return false;
        }
        // true when the point (IMGUI screen pixels) lies on any panel that can be pressed
        public static bool PointerOver(Vector2 gui) { if (ExternalShown) return true; if (UnityEngine.Cursor.lockState == CursorLockMode.Locked) return false; if (OnPressable(gui)) return true; foreach (var p in live) if (!p.passive && p.ContainsGui(gui)) return true; return false; }
        // a dialog is up: the world behind it does not answer
        // something outside these panels holds the screen (the tablet called up over the 3D world with Tab): the world behind does not answer either
        public static System.Func<bool> ExternalModal;
        public static bool ExternalShown => ExternalModal != null && ExternalModal();
        public static bool ModalShown { get { if (ExternalModal != null && ExternalModal()) return true; foreach (var p in live) if ((p.modal || p.blocking) && p.Alive) return true; return false; } }

        // review captures: every panel finishes arriving
        public static void SettleAll() { foreach (var p in live) if (p.Alive) { p.Refresh(); p.Settle(); } }

        public InteractPanel(PanelDock dock, float width, string title = null, bool isModal = false, float margin = 24f, string folded = null, Icon icon = Icon.None)
        {
            modal = isModal; this.width = width; fold = folded; this.icon = icon; live.RemoveAll(p => !p.Alive); live.Add(this);
            var sheet = InteractLayer.Sheet(isModal ? "modals" : "panels", isModal ? ModalLayer : Layer);
            host = T.Fill(); sheet.Add(host); T.Pad(host, margin, margin);
            bool left = dock == PanelDock.TopLeft || dock == PanelDock.BottomLeft, right = dock == PanelDock.TopRight || dock == PanelDock.BottomRight;
            bool top = dock == PanelDock.TopLeft || dock == PanelDock.TopCenter || dock == PanelDock.TopRight, centre = dock == PanelDock.Center;
            host.style.alignItems = left ? Align.FlexStart : right ? Align.FlexEnd : Align.Center;
            host.style.justifyContent = centre ? Justify.Center : top ? Justify.FlexStart : Justify.FlexEnd;
            if (isModal)
            {
                host.pickingMode = PickingMode.Position;
                host.generateVisualContent += Dusk;
                // the scene behind goes out of focus, like looking through a pane of light
                var blur = new FilterFunction(FilterFunctionType.Blur); blur.AddParameter(new FilterParameter(14f));
                host.style.backdropFilter = new List<FilterFunction> { blur };
                host.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            }
            box = T.Box(); box.style.width = width; box.style.maxHeight = Length.Percent(100f); box.style.flexShrink = 1; T.Pad(box, 18f, 12f); box.pickingMode = PickingMode.Position; host.Add(box);
            if (!isModal)
            {
                InteractGlass.Dress(box, 24f);
                if (dock == PanelDock.TopCenter || dock == PanelDock.BottomCenter) box.style.alignItems = Align.Stretch;
            }
            if (!string.IsNullOrEmpty(title))
            {
                var head = T.Box(); head.style.flexShrink = 0; head.style.marginBottom = 10f; box.Add(head);
                var name = Plain(T.Label(title, isModal ? T.Big - 6 : T.Body + 2, T.Text, true), true); name.style.whiteSpace = WhiteSpace.Normal; head.Add(name);
                var line = T.Streak(Mathf.Min(width - 40f, isModal ? 420f : 200f)); line.style.marginTop = 6f; head.Add(line);
                cascade.Add(head);
            }
            if (fold != null)
            {
                open = false;
                // the drawer opens beside the rail, whatever corner the owner asked for
                host.style.alignItems = Align.FlexEnd; host.style.justifyContent = Justify.Center; T.Pad(host, RailRoom, 120f); host.style.paddingLeft = 24f;
                rail_ = Dial(new Chip(fold, () => { if (Instead != null) Instead(); else Open = !open; }, () => open).With(icon), true);
                rail_.style.position = Position.Absolute; rail_.style.right = 10f; host.Add(rail_);
                var name = Plain(T.Label(fold, T.Body + 2, T.Text, true), true); name.style.marginBottom = 4f; box.Add(name); cascade.Add(name);
                var line = T.Streak(160f); line.style.marginBottom = 10f; box.Add(line); cascade.Add(line);
            }
            // no engine scroll bar: wheel or drag, and a hair of light at the side shows how far down the page is
            scroller = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
            scroller.style.flexShrink = 1; box.Add(scroller); body = scroller.contentContainer; body.style.paddingRight = 14f;
            var rail = T.Fill(); scroller.hierarchy.Add(rail); float shown = -1f;
            rail.generateVisualContent += ctx =>
            {
                float h = rail.layout.height, all = body.layout.height, x = rail.layout.width - 3f; if (!(all > h + 2f) || !(h > 20f)) return;
                float length = Mathf.Max(24f, h * h / all), top = Mathf.Clamp01(scroller.scrollOffset.y / (all - h)) * (h - length);
                T.Beam(ctx.painter2D, new Vector2(x, 0f), new Vector2(x, h), 1.2f, 1.2f, T.Fade(T.Text, .22f), T.Fade(T.Text, .22f));
                T.Beam(ctx.painter2D, new Vector2(x, top), new Vector2(x, top + length), 3f, 3f, T.Accent, T.Accent2);
                T.Node(ctx.painter2D, new Vector2(x, top), 2.6f, T.Accent);
            };
            binds.Add(_ => { float now = scroller.scrollOffset.y + body.layout.height * 3f + rail.layout.height * 7f; if (!Mathf.Approximately(now, shown)) { shown = now; rail.MarkDirtyRepaint(); } });
            Fold(); Refresh();
        }

        void Fold()
        {
            if (fold == null || scroller == null) return;
            box.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open) age = Mathf.Min(age, .05f);                                    // the rows arrive again
        }

        // extra distance from the docked edges (panel units)
        public InteractPanel Offset(float x, float y) { if (fold == null) T.Pad(host, x, y); return this; }
        // words only: never takes the pointer
        public InteractPanel Passive() { passive = true; box.pickingMode = PickingMode.Ignore; scroller.pickingMode = PickingMode.Ignore; return this; }

        public void Remove() { host.RemoveFromHierarchy(); live.Remove(this); }

        // A small window over the live picture, no dusk and no blur over the scene: a round close button in its corner and Esc both
        // shut it. The world behind does not answer while it is up. Build it as an ordinary (not modal) panel.
        public InteractPanel Window(Action close, bool escape = true)
        {
            blocking = true;
            if (!modal)
            {
                InteractLayer.Sheet("modals", ModalLayer).Add(host); T.Pad(box, 28f, 20f);
                host.pickingMode = PickingMode.Position; host.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            }
            const float Size = 38f;
            var cross = T.Absolute(); cross.name = "close"; cross.pickingMode = PickingMode.Position; cross.style.right = 16f; cross.style.top = 16f; cross.style.width = Size; cross.style.height = Size; box.Add(cross);
            bool over = false;
            cross.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; var c = Vector2.one * Size * .5f;
                T.Disc(p, c, Size * .5f - 1f, T.Fade(over ? T.Accent : T.Text, over ? .40f : .16f)); T.Ring(p, c, Size * .5f - 1f, T.Fade(T.Text, .75f), 1.4f);
                T.Poly(p, new[] { c + new Vector2(-6f, -6f), c + new Vector2(6f, 6f) }, T.Text, 2.8f); T.Poly(p, new[] { c + new Vector2(-6f, 6f), c + new Vector2(6f, -6f) }, T.Text, 2.8f);
            };
            cross.RegisterCallback<PointerEnterEvent>(_ => { over = true; cross.style.scale = new Scale(Vector2.one * 1.12f); cross.MarkDirtyRepaint(); });
            cross.RegisterCallback<PointerLeaveEvent>(_ => { over = false; cross.style.scale = new Scale(Vector2.one); cross.MarkDirtyRepaint(); });
            cross.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); close(); });
            if (escape) binds.Add(_ => { if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true) close(); });
            return this;
        }

        void Dusk(MeshGenerationContext ctx)
        {
            float w = host.layout.width, h = host.layout.height; if (!(w > 1f)) return;
            var mesh = ctx.Allocate(4, 6);
            void Add(float x, float y, Color c) => mesh.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = c });
            Add(0, 0, new Color(.22f, .20f, .46f, .74f)); Add(w, 0, new Color(.12f, .30f, .52f, .68f));
            Add(w, h, new Color(.07f, .38f, .45f, .72f)); Add(0, h, new Color(.11f, .14f, .34f, .80f));
            foreach (var i in new ushort[] { 0, 1, 2, 0, 2, 3 }) mesh.SetNextIndex(i);
            T.Pool(ctx, new Vector2(w * .82f, h * .20f), w * .40f, h * .50f, T.Fade(T.Accent2, .28f));
            T.Pool(ctx, new Vector2(w * .18f, h * .86f), w * .42f, h * .40f, T.Fade(T.Accent, .15f));
            var p = ctx.painter2D; var hub = new Vector2(w * .86f, h * .50f);
            T.Orbit(p, hub, h * .34f, T.Accent2, 140f, .45f); T.Orbit(p, hub, h * .46f, T.Accent, -20f, .25f);
        }

        // true when the point (IMGUI screen pixels, origin top left) lies on the panel
        public bool ContainsGui(Vector2 gui)
        {
            if (!Alive || host.resolvedStyle.display == DisplayStyle.None) return false;

            if (modal || blocking) return true;
            var size = InteractLayer.Size(host.parent); var at = new Vector2(gui.x / Mathf.Max(1, Screen.width) * size.x, gui.y / Mathf.Max(1, Screen.height) * size.y);
            if (rail_ != null && rail_.worldBound.Contains(at)) return true;
            if (box.resolvedStyle.display == DisplayStyle.None) return false;
            var r = box.worldBound; return !float.IsNaN(r.width) && r.Contains(at);
        }

        // the rail is centred on the right edge; its buttons keep one fixed order
        void Seat()
        {
            if (rail_ == null) return;
            int count = 0, mine = 0;
            foreach (var p in live)
            {
                if (p.fold == null || !p.Alive) continue;
                count++; if (p != this && (p.Order < Order || p.Order == Order && string.CompareOrdinal(p.fold, fold) < 0)) mine++;
            }
            rail_.style.top = Length.Percent(50f); rail_.style.marginTop = (mine - count * .5f) * RailStep;
        }

        public void Refresh()
        {
            float now = Time.realtimeSinceStartup, dt = last < 0f ? 0f : now - last; last = now; age += Mathf.Min(dt, .05f);
            Seat();
            foreach (var b in binds) b(dt);
            if (age > cascade.Count * .03f + .4f && dt > 0f) return;
            for (int i = 0; i < cascade.Count; i++)
            {
                float t = InteractEase.Stagger(age, i, .03f);
                cascade[i].style.opacity = t; cascade[i].style.translate = new Translate((1f - InteractEase.Back(t)) * -26f, 0f);
            }
        }

        // review captures: skip the entrance
        public void Settle() { age = 10f; foreach (var e in cascade) { e.style.opacity = 1f; e.style.translate = new Translate(0f, 0f); } }

        // on the dusk of a full page the type needs no rim, and is sharper without one
        Label Plain(Label l, bool bold = false) { if (modal) { var face = T.Face(bold); if (face != null) l.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromSDFFont(face)); l.style.unityTextOutlineWidth = 0f; l.style.textShadow = new TextShadow { offset = new Vector2(0f, 1.5f), blurRadius = 3f, color = T.Fade(T.Shade, .75f) }; } return l; }

        VisualElement Line(VisualElement e) { e.style.flexShrink = 0; body.Add(e); cascade.Add(e); return e; }

        public Label Text(Func<string> text, int size = T.Body, Color? colour = null, bool bold = false, Func<bool> visible = null)
        {
            var l = Plain(T.Label("", size, colour ?? T.TextSoft, bold), bold); l.style.whiteSpace = WhiteSpace.Normal; l.style.marginBottom = 5f; Line(l);
            binds.Add(_ =>
            {
                bool on = visible == null || visible(); l.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) return;
                var value = text() ?? ""; if (l.text != value) l.text = value;
            });
            return l;
        }

        public void Space(float height = 10f) { var e = T.Box(); e.style.height = height; Line(e); }

        public struct Chip
        {
            public Func<string> text; public Action click; public Func<bool> on, visible;
            public Chip(string label, Action act, Func<bool> lit = null, Func<bool> shown = null) { text = () => label; click = act; on = lit; visible = shown; icon = Icon.None; }
            public Chip(Func<string> label, Action act, Func<bool> lit = null, Func<bool> shown = null) { text = label; click = act; on = lit; visible = shown; icon = Icon.None; }
            public Icon icon;
            public Chip With(Icon picture) { var c = this; c.icon = picture; return c; }
        }

        // round glass buttons carrying an icon, the name underneath
        public VisualElement Dials(params Chip[] chips)
        {
            var row = T.Row(); row.style.flexWrap = Wrap.Wrap; row.style.alignItems = Align.FlexStart; row.style.marginBottom = 2f; Line(row);
            foreach (var chip in chips) row.Add(Dial(chip, false));
            return row;
        }

        VisualElement Dial(Chip chip, bool onRail)
        {
            const float Size = 54f;
            var e = T.Box(); e.pickingMode = PickingMode.Position; e.style.width = onRail ? 90f : 82f; e.style.alignItems = Align.Center; e.style.marginBottom = onRail ? 0f : 8f;
            var face = T.Box(); face.style.width = Size; face.style.height = Size; face.style.flexShrink = 0; if (onRail) e.style.width = 100f; if (onRail) InteractGlass.Dress(face, Size * .5f); e.Add(face);
            var label = Plain(T.Label("", T.Small - 1, T.Text, true), true); label.style.marginTop = 5f; if (onRail) { label.style.flexShrink = 0; label.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 3f, color = T.Fade(T.Shade, .85f) }; } label.style.whiteSpace = onRail ? WhiteSpace.NoWrap : WhiteSpace.Normal; label.style.unityTextAlign = TextAnchor.UpperCenter; e.Add(label);
            Spring hover = default, press = default, light = default; bool over = false, first = true; float ripple = 1f, drawn = float.NaN;
            face.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; var c = new Vector2(Size * .5f, Size * .5f); float k = Mathf.Clamp01(light.value), h = Mathf.Clamp01(hover.value), r = Size * .5f - 1.5f;
                T.Disc(p, c, r, T.Fade(Color.Lerp(T.Text, T.Accent, k), .10f + .22f * k + .08f * h));
                if (!onRail) InteractGlass.Rim(p, new Rect(0f, 0f, Size, Size), Size * .5f);
                if (k > .01f) { T.Ring(p, c, r - 1f, T.Fade(T.Accent, k), 2.2f, -90f, -90f + 360f * k); T.Glow(p, c, r * .45f, T.Accent, .5f * k); }
                if (h > .01f) T.Ring(p, c, r + 3f + h * 2f, T.Fade(T.Text, .55f * h), 1.1f, 200f, 340f);
                var ink = Color.Lerp(T.Text, Color.white, k);
                InteractIcon.Draw(p, c + new Vector2(.8f, 1.6f), 15f + 1.5f * h, chip.icon, T.Fade(T.Shade, .7f), 2.4f);
                InteractIcon.Draw(p, c, 15f + 1.5f * h, chip.icon, ink, 2.2f);
                if (ripple < 1f) T.Ring(p, c, r + ripple * 20f, T.Fade(T.Accent, 1f - ripple), 2.5f * (1f - ripple) + .4f);
            };
            e.RegisterCallback<PointerEnterEvent>(_ => over = true);
            e.RegisterCallback<PointerLeaveEvent>(_ => over = false);
            e.RegisterCallback<PointerDownEvent>(ev => { ev.StopPropagation(); press.value = 1f; ripple = 0f; chip.click?.Invoke(); });
            binds.Add(dt =>
            {
                bool shown = chip.visible == null || chip.visible(); e.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (!shown) return;
                var value = chip.text(); if (label.text != value) label.text = value;
                bool lit = chip.on != null && chip.on(); if (first) { first = false; light.Snap(lit ? 1f : 0f); }
                light.Step(lit ? 1f : 0f, dt, 4f, .8f); hover.Step(over ? 1f : 0f, dt, 5f, .65f); press.Step(0f, dt, 5f, .5f); ripple = Mathf.MoveTowards(ripple, 1f, dt * 2.4f);
                label.style.color = lit ? T.Accent : T.Text;
                face.style.scale = new Scale(Vector2.one * (1f + .07f * hover.value - .12f * press.value));
                face.style.translate = new Translate(0f, -2f * hover.value);
                float sum = light.value * 1000f + hover.value * 100f + ripple * 10f;
                if (!Mathf.Approximately(sum, drawn)) { drawn = sum; face.MarkDirtyRepaint(); }
            });
            return e;
        }

        public VisualElement Chips(params Chip[] chips)
        {
            var row = T.Row(); row.style.flexWrap = Wrap.Wrap; row.style.marginBottom = 4f; Line(row);
            foreach (var chip in chips) row.Add(Make(chip));
            return row;
        }

        // a word that can be pressed: it lifts under the pointer, sinks when pressed, and carries a bar of light while it is the one in use
        VisualElement Make(Chip chip)
        {
            var e = T.Box(); e.pickingMode = PickingMode.Position; T.Pad(e, 10f, 6f); e.style.marginRight = 8f; e.style.marginBottom = 4f; e.style.alignItems = Align.Center;
            var label = Plain(T.Label("", T.Body, T.Text, true), true); e.Add(label);
            Spring hover = default, press = default; bool over = false, lit = false; float drawn = -1f;
            e.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; float w = e.layout.width, h = e.layout.height, k = Mathf.Clamp01(Mathf.Max(lit ? 1f : 0f, hover.value));
                T.Beam(p, new Vector2(8f, h - 1f), new Vector2(w - 8f, h - 1f), 1.5f, 1.5f, T.Fade(T.Text, .22f), T.Fade(T.Text, .08f));
                if (k < .01f) return;
                float half = (w - 12f) * .5f * (lit ? 1f : Mathf.Clamp01(hover.value));
                var a = lit ? T.Accent : T.Fade(T.Text, .85f); var b = lit ? T.Accent2 : T.Fade(T.Text, .35f);
                T.Beam(p, new Vector2(w * .5f - half, h - 1f), new Vector2(w * .5f + half, h - 1f), lit ? 4f : 2.5f, lit ? 4f : 2.5f, a, b);
                if (lit) T.Pool(ctx, new Vector2(w * .5f, h - 2f), w * .56f, 14f, T.Fade(T.Accent, .22f));
            };
            e.RegisterCallback<PointerEnterEvent>(_ => over = true);
            e.RegisterCallback<PointerLeaveEvent>(_ => over = false);
            e.RegisterCallback<PointerDownEvent>(ev => { ev.StopPropagation(); press.value = 1f; chip.click?.Invoke(); });
            binds.Add(dt =>
            {
                bool shown = chip.visible == null || chip.visible(); e.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (!shown) return;
                var value = chip.text(); if (label.text != value) label.text = value;
                bool now = chip.on != null && chip.on();
                hover.Step(over ? 1f : 0f, dt, 5f, .7f); press.Step(0f, dt, 5f, .55f);
                label.style.color = now ? T.Accent : T.Text;
                e.style.translate = new Translate(0f, -2.5f * hover.value + 3f * press.value);
                float sum = hover.value * 100f + (now ? 7f : 0f);
                if (now != lit || !Mathf.Approximately(sum, drawn)) { lit = now; drawn = sum; e.MarkDirtyRepaint(); }
            });
            return e;
        }

        public void Toggle(Func<string> label, Func<bool> get, Action<bool> set, Func<bool> visible = null)
        {
            var row = T.Row(); row.pickingMode = PickingMode.Position; row.style.minHeight = 32f; T.Pad(row, 4f, 2f); Line(row);
            var knob = T.Box(); knob.style.width = 44f; knob.style.height = 24f; knob.style.flexShrink = 0; knob.style.marginRight = 10f; row.Add(knob);
            var words = Plain(T.Label("", T.Body, T.Text)); words.style.whiteSpace = WhiteSpace.Normal; words.style.flexShrink = 1; row.Add(words);
            Spring slide = default; bool first = true; float drawn = -1f;
            knob.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; float k = slide.value, c = Mathf.Clamp01(k);
                T.Beam(p, new Vector2(6f, 12f), new Vector2(38f, 12f), 3f, 3f, Color.Lerp(T.Fade(T.Text, .28f), T.Accent2, c), Color.Lerp(T.Fade(T.Text, .28f), T.Accent, c));
                var at = new Vector2(Mathf.LerpUnclamped(9f, 35f, k), 12f);
                if (c > .5f) { T.Glow(p, at, 8f, T.Accent, c); T.Disc(p, at, 7.5f, T.Text); T.Disc(p, at, 3.5f, T.Accent); }
                else { T.Disc(p, at, 7.5f, T.Edge); T.Ring(p, at, 6.5f, T.Fade(T.Text, .85f), 2f); }
            };
            row.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); set(!get()); });
            row.RegisterCallback<PointerEnterEvent>(_ => row.style.translate = new Translate(4f, 0f));
            row.RegisterCallback<PointerLeaveEvent>(_ => row.style.translate = new Translate(0f, 0f));
            binds.Add(dt =>
            {
                bool shown = visible == null || visible(); row.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (!shown) return;
                var value = label(); if (words.text != value) words.text = value;
                bool on = get(); if (first) { first = false; slide.Snap(on ? 1f : 0f); }
                slide.Step(on ? 1f : 0f, dt);
                if (!Mathf.Approximately(slide.value, drawn)) { drawn = slide.value; knob.MarkDirtyRepaint(); }
            });
        }

        public void Slider(Func<string> label, float min, float max, Func<float> get, Action<float> set)
        {
            var column = T.Box(); column.style.marginBottom = 4f; Line(column);
            var words = Plain(T.Label("", T.Small, T.TextSoft)); column.Add(words);
            var track = T.Box(); track.style.height = 26f; track.pickingMode = PickingMode.Position; column.Add(track);
            Spring grab = default; bool held = false; float drawn = float.NaN;
            float Part() => Mathf.InverseLerp(min, max, get());
            track.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; float w = track.layout.width, x = Mathf.Lerp(10f, w - 10f, Part());
                T.Beam(p, new Vector2(10f, 13f), new Vector2(w - 10f, 13f), 3f, 3f, T.Fade(T.Text, .22f), T.Fade(T.Text, .22f));
                T.Beam(p, new Vector2(10f, 13f), new Vector2(x, 13f), 4f, 4f, T.Accent2, T.Accent);
                var at = new Vector2(x, 13f); T.Glow(p, at, 7f + 3f * grab.value, T.Accent, .8f); T.Disc(p, at, 6.5f + 2.5f * grab.value, T.Text); T.Disc(p, at, 3f, T.Accent);
            };
            void To(Vector2 local) => set(Mathf.Lerp(min, max, Mathf.InverseLerp(10f, track.layout.width - 10f, local.x)));
            track.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); held = true; track.CapturePointer(e.pointerId); To(e.localPosition); });
            track.RegisterCallback<PointerMoveEvent>(e => { if (held) To(e.localPosition); });
            track.RegisterCallback<PointerUpEvent>(e => { held = false; track.ReleasePointer(e.pointerId); });
            track.RegisterCallback<PointerCaptureOutEvent>(_ => held = false);
            binds.Add(dt =>
            {
                var value = label(); if (words.text != value) words.text = value;
                grab.Step(held ? 1f : 0f, dt);
                float sum = Part() * 1000f + grab.value;
                if (!Mathf.Approximately(sum, drawn)) { drawn = sum; track.MarkDirtyRepaint(); }
            });
        }
    }
}
