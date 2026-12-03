using RailwayRenaissance.UI.Interact;
using RailwayRenaissance.UI.Tablet.Account;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    // The corner a crew member looks at on duty: the time, and where the train is in the timetable. One pane of glass whose rounded
    // end wraps the medallion (the portrait, with satiety and vitality as the two halves of the ring round it); beside it the clock and
    // whether we are to time, and under that the line itself: the stop behind, the train, the next stop and the one after, each with
    // its booked time. Under the medallion a string of beads leads down to the current task (which the HUD draws). Money, trust and the
    // rest of the management figures live on the tablet.
    public sealed class CrewBadge
    {
        public const float Left = 32f, Top = 26f, Medal = 132f, Face = 42f, Ring = 54f, Inset = 9f, Height = Medal + Inset * 2f;
        public const float Centre = Left + Inset + Medal * .5f, TaskTop = Top + Height + 26f, End = 32f;
        const float LineWidth = 420f, From = 34f, Mid = 220f, To = 386f, Rail = 13f;
        VisualElement root, medal, art, beads, sky, chip, route; CrewPortrait portrait; Label clock, day, state, satiety, vitality, vitalNames;
        readonly Label[] stops = new Label[3], times = new Label[3];
        float shownSatiety = -1f, shownVitality = -1f, pulse, hour = 8f, along, legMetres, lastNow = -1f; int next = -1, booked, late; bool peek; InteractPanel editor; CrewPortrait editorFace;
        public VisualElement Pane { get; private set; }
        public bool Editing => editor != null && editor.Alive;
        public static System.Func<float?> ExternalHourProvider;
        static readonly Color Warm = new Color(1f, .78f, .36f, 1f);

        public void Build(VisualElement sheet)
        {
            root = T.Absolute(); root.style.right = StyleKeyword.Auto; root.style.bottom = StyleKeyword.Auto; root.style.width = 0; root.style.height = 0; sheet.Add(root); next = -1;

            // the pane: its left end runs round the medallion, the right end is only gently rounded
            var pane = Pane = InteractGlass.Dress(T.Absolute(), Height * .5f, 2f, true, 10f, End);
            pane.style.left = Left; pane.style.top = Top; pane.style.right = StyleKeyword.Auto; pane.style.bottom = StyleKeyword.Auto; pane.style.height = Height;
            pane.style.paddingLeft = Inset + Medal + 12f; pane.style.paddingRight = 18f; pane.style.paddingTop = 8f; root.Add(pane);

            // the clock large, the sky it belongs to, the day, and whether the train is to time
            var head = T.Row(); head.style.alignItems = Align.Center; head.style.width = LineWidth; head.style.height = 56f; head.style.paddingLeft = 12f; pane.Add(head);
            clock = Strong(T.Label("", T.Title + 20, T.Text, true)); head.Add(clock);
            sky = Picture(head, 62f, 40f, PaintSky); sky.style.marginLeft = 14f;
            day = Strong(T.Label("", T.Small, T.TextSoft, true)); day.style.marginLeft = 8f; head.Add(day);
            var gap = T.Box(); gap.style.flexGrow = 1f; head.Add(gap);
            chip = T.Box(); T.Round(chip, 15f); T.Pad(chip, 14f, 3f); head.Add(chip);
            state = T.Label("", T.Small, T.Edge, true); state.style.unityTextOutlineWidth = 0f; state.style.textShadow = new TextShadow(); chip.Add(state);

            // the line
            route = Picture(pane, LineWidth, 76f, PaintRoute);
            for (int i = 0; i < 3; i++)
            {
                float x = i == 0 ? From : i == 1 ? Mid : To;
                Label Under(int size, Color colour, float top)
                {
                    var l = Strong(T.Label("", size, colour, true)); l.style.position = Position.Absolute; l.style.left = x - 55f; l.style.width = 110f; l.style.top = top; l.style.unityTextAlign = TextAnchor.UpperCenter; route.Add(l); return l;
                }
                stops[i] = Under(i == 1 ? T.Body + 2 : T.Small, i == 1 ? T.Text : T.TextSoft, 25f);
                times[i] = Under(i == 1 ? T.Small + 1 : T.Small - 2, i == 1 ? T.Accent : T.TextSoft, 49f);
            }

            medal = T.Absolute(); Place(medal, Left + Inset, Top + Inset, Medal, Medal); T.Round(medal, Medal * .5f); medal.pickingMode = PickingMode.Position; root.Add(medal);
            art = T.Absolute(); medal.Add(art); art.generateVisualContent += Paint;
            portrait = new CrewPortrait(Face); portrait.style.left = Medal * .5f - Face; portrait.style.top = Medal * .5f - Face; medal.Add(portrait);
            medal.RegisterCallback<PointerEnterEvent>(_ => medal.style.scale = new Scale(Vector2.one * 1.05f));
            medal.RegisterCallback<PointerLeaveEvent>(_ => medal.style.scale = new Scale(Vector2.one));
            medal.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); OpenEditor(); });
            InteractPanel.Pressable(medal);
            // Under the pointer the two rings reveal their labels and values.
            Label Figure(float degrees)
            {
                var at = Mark(degrees); var l = T.Label("", T.Small, T.Edge, true); l.style.unityTextOutlineWidth = 0f; l.style.textShadow = new TextShadow();
                l.style.position = Position.Absolute; l.style.left = at.x - 16f; l.style.top = at.y - 11f; l.style.width = 32f; l.style.unityTextAlign = TextAnchor.MiddleCenter; medal.Add(l); return l;
            }
            satiety = Figure(138f); vitality = Figure(42f);
            vitalNames = T.Label("饱食度 · 活力值", T.Small - 2, T.Text, true);
            vitalNames.style.position = Position.Absolute;
            Place(vitalNames, 0f, Medal - 21f, Medal, 18f);
            vitalNames.style.unityTextAlign = TextAnchor.MiddleCenter;
            vitalNames.style.display = DisplayStyle.None;
            vitalNames.pickingMode = PickingMode.Ignore;
            medal.Add(vitalNames);
            medal.RegisterCallback<PointerEnterEvent>(_ => peek = true);
            medal.RegisterCallback<PointerLeaveEvent>(_ => peek = false);

            beads = T.Absolute(); beads.style.right = StyleKeyword.Auto; beads.style.bottom = StyleKeyword.Auto; beads.style.width = 0; beads.style.height = 0; root.Add(beads); beads.generateVisualContent += Beads;
        }

        static void Place(VisualElement e, float left, float top, float width, float height)
        {
            e.style.left = left; e.style.top = top; e.style.right = StyleKeyword.Auto; e.style.bottom = StyleKeyword.Auto; e.style.width = width; e.style.height = height;
        }
        static Label Strong(Label l) { l.style.textShadow = new TextShadow { offset = new Vector2(0f, 1.5f), blurRadius = 4f, color = T.Fade(T.Shade, .85f) }; return l; }
        static Vector2 Mark(float degrees) { float a = degrees * Mathf.Deg2Rad; return Vector2.one * Medal * .5f + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Ring + 8f); }

        static VisualElement Picture(VisualElement parent, float width, float height, System.Action<MeshGenerationContext> paint)
        {
            var e = T.Box(); e.style.width = width; e.style.height = height; e.style.flexShrink = 0; e.generateVisualContent += paint; parent.Add(e); return e;
        }

        // the sun crosses a half circle by day, the moon by night
        void PaintSky(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var c = new Vector2(31f, 32f); const float R = 24f;
            bool night = hour < 6f || hour >= 18f; float t = Mathf.Repeat(hour - 6f, 12f) / 12f;
            Vector2 On(float k) { float a = Mathf.PI * (1f + k); return c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R; }
            T.Poly(p, new[] { new Vector2(2f, 33f), new Vector2(60f, 33f) }, T.Fade(T.Text, .45f), 1.4f);
            for (int i = 0; i <= 10; i++) T.Disc(p, On(i / 10f), 1.5f, T.Fade(T.Text, i / 10f <= t ? .95f : .4f));
            var at = On(t); var colour = night ? T.Accent2 : Warm;
            T.Glow(p, at, 6.5f, colour, .9f); T.Disc(p, at, 6f, colour);
            if (night) T.Disc(p, at + new Vector2(2.8f, -2.2f), 4.6f, new Color(.16f, .22f, .42f, 1f));
        }

        // the line: run so far in light, the rest in dots; the stop behind, the next one ringed and calling, the one after; the train on it
        void PaintRoute(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; float at = Mathf.Lerp(From, Mid, along); var delay = late > 0 ? (late >= 5 ? T.Missed : T.Urgent) : T.Accent;
            T.Poly(p, new[] { new Vector2(From, Rail), new Vector2(at, Rail) }, delay, 5f);
            for (float x = at + 10f; x < Mid - 12f; x += 10f) T.Disc(p, new Vector2(x, Rail), 2.2f, T.Fade(T.Text, .7f));
            for (float x = Mid + 16f; x < To - 8f; x += 10f) T.Disc(p, new Vector2(x, Rail), 1.7f, T.Fade(T.Text, .4f));
            T.Disc(p, new Vector2(From, Rail), 6f, delay);
            float call = Mathf.Repeat(pulse * .8f, 1f); var nextAt = new Vector2(Mid, Rail);
            T.Ring(p, nextAt, 9f + 9f * call, T.Fade(delay, 1f - call), 2f);
            T.Disc(p, nextAt, 9.5f, T.Text); T.Disc(p, nextAt, 5f, delay);
            T.Disc(p, new Vector2(To, Rail), 6f, T.Fade(T.Text, .35f)); T.Ring(p, new Vector2(To, Rail), 6f, T.Fade(T.Text, .8f), 1.6f);
            // the train rides a little above the rail, never hiding a stop's mark
            var car = new Vector2(Mathf.Clamp(at, From + 4f, Mid - 22f), Rail);
            T.Glow(p, car, 10f, delay, .7f); T.Disc(p, car, 12f, T.Text); InteractIcon.Draw(p, car, 8.5f, Icon.Cab, T.Edge, 1.9f);
        }

        public void Show(bool wanted, float dt, CabEngineState engine = null)
        {
            if (root == null) return;
            root.style.display = wanted ? DisplayStyle.Flex : DisplayStyle.None;
            if (editor != null) { if (!editor.Alive) editor = null; else { editor.Refresh(); editorFace?.Sync(); } }
            if (!wanted) return;
            float s = CrewVitals.Satiety, m = CrewVitals.Vitality; pulse += dt;
            shownSatiety = shownSatiety < 0f || dt <= 0f ? s : Mathf.MoveTowards(shownSatiety, s, dt * .5f);
            shownVitality = shownVitality < 0f || dt <= 0f ? m : Mathf.MoveTowards(shownVitality, m, dt * .5f);
            satiety.text = peek ? Mathf.RoundToInt(s * 100f).ToString() : ""; vitality.text = peek ? Mathf.RoundToInt(m * 100f).ToString() : "";
            vitalNames.style.display = peek ? DisplayStyle.Flex : DisplayStyle.None;

            var weather = CabDaylightEnvironment.Current; hour = ExternalHourProvider?.Invoke() ?? (weather != null ? weather.Hour : 8f); float now = hour * 60f;
            clock.text = CrewTimetable.Clock(now); day.text = "第 " + GameData.Day + " 天";

            // which stop we are running to; its booked time is fixed when the leg starts, or when someone moves the clock
            int to = CrewTimetable.Index(engine != null ? engine.NextStationName : null); float metres = engine != null ? engine.DistanceToNextStation : 0f;
            bool newLeg = to != next;
            if (newLeg || lastNow >= 0f && Mathf.Abs(now - lastNow) > 3f) { next = to; booked = CrewTimetable.Booked(to, now); if (newLeg) legMetres = 0f; }
            lastNow = now; legMetres = Mathf.Max(legMetres, metres, 1200f);
            along = Mathf.Clamp01(1f - metres / legMetres);
            late = metres > 15f && now > booked + 1f ? Mathf.FloorToInt(now - booked) : 0;
            state.text = late > 0 ? "晚 " + late + " 分" : "准点";
            chip.style.backgroundColor = late >= 5 ? T.Missed : late > 0 ? T.Urgent : T.Good;
            for (int i = 0; i < 3; i++) stops[i].text = CrewTimetable.Name(to + i - 1);
            times[0].text = CrewTimetable.Clock(booked - CrewTimetable.Leg(to)); times[1].text = CrewTimetable.Clock(booked) + " 到"; times[2].text = CrewTimetable.Clock(booked + CrewTimetable.Leg(to + 1));
            portrait.Sync(); art.MarkDirtyRepaint(); beads.MarkDirtyRepaint(); sky.MarkDirtyRepaint(); route.MarkDirtyRepaint();
        }

        // Satiety climbs the left of the ring from the foot, vitality the right.
        void Paint(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var c = Vector2.one * Medal * .5f;
            T.Disc(p, c, Medal * .5f - 1f, T.Fade(T.Shade, .22f)); T.Ring(p, c, Medal * .5f - 1f, T.Fade(T.Text, .40f), 1.2f);
            Vector2 On(float degrees, float r) { float a = degrees * Mathf.Deg2Rad; return c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
            void Half(float from, float to, float amount, Color colour)
            {
                void Arc(float a, float b, float width, Color col)
                {
                    p.lineCap = LineCap.Round; p.strokeColor = col; p.lineWidth = width; p.BeginPath();
                    for (int i = 0; i <= 24; i++) { var at = On(Mathf.Lerp(a, b, i / 24f), Ring); if (i == 0) p.MoveTo(at); else p.LineTo(at); }
                    p.Stroke();
                }
                Arc(from, to, 8f, T.Fade(T.Text, .18f));
                if (amount < .005f) return;
                float end = Mathf.Lerp(from, to, amount); bool low = amount < CrewVitals.Low;
                var main = low ? T.Missed : colour; float glow = low ? .25f + .2f * Mathf.Sin(pulse * 6f) : .18f;
                Arc(from, end, 14f, T.Fade(main, glow)); Arc(from, end, 7f, main);
                T.Disc(p, On(end, Ring), 6.5f, T.Text); T.Disc(p, On(end, Ring), 3f, main);
            }
            Half(104f, 256f, shownSatiety, Warm);
            Half(76f, -76f, shownVitality, T.Accent);
            T.Ring(p, c, Face + 3f, T.Fade(T.Text, .75f), 2f);
            // A bowl for satiety and a spark for vitality, each at the foot of its arc.
            void Badge(float degrees, float amount, Color colour, bool bowl)
            {
                bool low = amount < CrewVitals.Low; var at = Mark(degrees); float r = 13f + (low ? 2f * Mathf.Max(0f, Mathf.Sin(pulse * 6f)) : 0f);
                var main = low ? T.Missed : colour; T.Disc(p, at, r + 2f, T.Fade(T.Shade, .55f)); T.Disc(p, at, r, main);
                if (peek) return;                                                    // the figure is written here instead
                if (bowl)
                {
                    Vector2 f = at + new Vector2(-4f, 0f), s = at + new Vector2(4.5f, 0f);
                    for (int i = -1; i <= 1; i++) T.Poly(p, new[] { f + new Vector2(i * 2.6f, -8f), f + new Vector2(i * 2.6f, -3f) }, T.Edge, 1.4f);
                    T.Poly(p, new[] { f + new Vector2(-2.6f, -3f), f + new Vector2(2.6f, -3f) }, T.Edge, 1.8f); T.Poly(p, new[] { f + new Vector2(0f, -3f), f + new Vector2(0f, 8f) }, T.Edge, 2.2f);
                    T.Disc(p, s + new Vector2(0f, -4.5f), 3.6f, T.Edge); T.Poly(p, new[] { s + new Vector2(0f, -2f), s + new Vector2(0f, 8f) }, T.Edge, 2.2f);
                }
                else { p.fillColor = T.Edge; p.BeginPath(); p.MoveTo(at + new Vector2(2f, -9f)); p.LineTo(at + new Vector2(-6f, 2f)); p.LineTo(at + new Vector2(-.5f, 2f)); p.LineTo(at + new Vector2(-2f, 9f)); p.LineTo(at + new Vector2(6f, -2f)); p.LineTo(at + new Vector2(.5f, -2f)); p.ClosePath(); p.Fill(); }
            }
            Badge(138f, shownSatiety, Warm, true); Badge(42f, shownVitality, T.Accent, false);
            // the pencil that says the face can be changed
            var pen = On(90f, Ring); T.Disc(p, pen, 10f, T.Text);
            T.Poly(p, new[] { pen + new Vector2(-4f, 4f), pen + new Vector2(3.5f, -3.5f) }, T.Edge, 3f);
        }

        // a short string of beads from the medallion down to the task
        void Beads(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; float x = Centre, from = Top + Height + 5f, to = TaskTop - 5f;
            for (int i = 0; i < 3; i++)
            {
                float y = Mathf.Lerp(from, to, i / 2f), lit = Mathf.Pow(.5f + .5f * Mathf.Sin(pulse * 4f - i * 1.4f), 3f);
                T.Disc(p, new Vector2(x, y), 2.6f + 1.2f * lit, Color.Lerp(T.Fade(T.Accent, .7f), T.Text, lit));
            }
        }

        // ---- changing the face: a small window that drops out under the badge ----
        public void OpenEditor()
        {
            if (editor != null && editor.Alive) return;
            var panel = editor = new InteractPanel(PanelDock.TopLeft, 540f, "我的工牌").Offset(Left, TaskTop - 6f);
            void Shut() { panel.Remove(); if (editor == panel) { editor = null; editorFace = null; } }
            panel.Window(Shut);
            var config = GameConfig.Load();
            var post = config.difficulty == "easy" ? "司炉" : config.difficulty == "hard" ? "司机" : config.difficulty == "custom" ? "指导司机" : "副司机";
            panel.Text(() => config.PlayerDisplayName + " · " + post, InteractTheme.Body + 2, InteractTheme.Text, true).style.unityTextAlign = TextAnchor.MiddleCenter;
            var stage = T.Box(); stage.style.width = 220f; stage.style.height = 220f; stage.style.alignSelf = Align.Center; stage.style.marginBottom = 12f; stage.style.flexShrink = 0; panel.Body.Add(stage);
            var face = editorFace = new CrewPortrait(110f); stage.Add(face);
            var pad = T.Fill(); stage.Add(pad); pad.pickingMode = PickingMode.Position;
            bool drawing = false;
            Vector2 Unit(Vector2 local) { var u = local / 110f - Vector2.one; return u.magnitude > .96f ? u.normalized * .96f : u; }
            pad.RegisterCallback<PointerDownEvent>(e =>
            {
                e.StopPropagation(); if (CrewAvatar.Kind != CrewAvatar.Drawn) return;
                drawing = true; pad.CapturePointer(e.pointerId); CrewAvatar.Strokes.Add(new System.Collections.Generic.List<Vector2> { Unit(e.localPosition) }); face.MarkDirtyRepaint();
            });
            pad.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!drawing) return;
                var line = CrewAvatar.Strokes[CrewAvatar.Strokes.Count - 1]; var at = Unit(e.localPosition);
                if ((at - line[line.Count - 1]).sqrMagnitude > .0006f) { line.Add(at); face.MarkDirtyRepaint(); }
            });
            pad.RegisterCallback<PointerUpEvent>(e => { if (!drawing) return; drawing = false; pad.ReleasePointer(e.pointerId); CrewAvatar.SaveStrokes(); });

            InteractPanel.Chip Pick(string label, int kind) => new InteractPanel.Chip(label, () => { CrewAvatar.Kind = kind; face.Sync(); }, () => CrewAvatar.Kind == kind);
            var account = Pick("账号头像", CrewAvatar.Account); account.visible = () => AccountService.IsRegistered;
            panel.Chips(account, Pick("乘务员", CrewAvatar.Conductor), Pick("眼镜", CrewAvatar.Spectacles), Pick("小老鼠", CrewAvatar.Mouse), Pick("自己画", CrewAvatar.Drawn)).style.justifyContent = Justify.Center;
            bool Hand() => CrewAvatar.Kind == CrewAvatar.Drawn;
            panel.Text(() => "在圆框里按住鼠标画。", visible: Hand).style.unityTextAlign = TextAnchor.MiddleCenter;
            panel.Chips(
                new InteractPanel.Chip("撤销一笔", () => { var s = CrewAvatar.Strokes; if (s.Count > 0) s.RemoveAt(s.Count - 1); CrewAvatar.SaveStrokes(); face.Sync(); }, shown: Hand),
                new InteractPanel.Chip("清空", () => { CrewAvatar.Strokes.Clear(); CrewAvatar.SaveStrokes(); face.Sync(); }, shown: Hand)).style.justifyContent = Justify.Center;
            var note = panel.Text(() => !AccountService.IsRegistered ? "在平板上登录账号后，工牌会用账号头像。" : CrewAvatar.Kind == CrewAvatar.Account ? "正在用平板账号的头像，换头像请到平板的设置里。" : "", InteractTheme.Small);
            note.style.unityTextAlign = TextAnchor.MiddleCenter;
            panel.Refresh();
        }

        public void Remove() { editor?.Remove(); editor = null; root?.RemoveFromHierarchy(); root = null; }
    }
}
