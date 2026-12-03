using System;
using System.Linq;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    // The driving guide on screen: in the task's place under the work badge, where the run stands and the one thing to do now (or, while
    // there is nothing to do but wait or drive, the reading to watch with its red line); and out in the cab a ring round the very part,
    // with the movement and the key, held at the screen edge while the part is out of sight.
    public sealed class DriveGuideView
    {
        public static bool Showing { get; private set; }
        public static bool HasTarget { get; private set; }
        public static Vector3 TargetPosition { get; private set; }

        // what the scene knows that the rules do not
        public struct Info
        {
            public Component part;           // the thing to operate; null while waiting
            public float range;              // within this the part's own prompt speaks (0 = it has none)
            public InteractGesture? hand;    // the movement, where the part itself decides it (the hand brake)
            public string key, turn; public bool mice, inReach;     // turn: how to look at a part that is out of view
            public float crank, mainKpa, pipeKpa;
        }

        public Action Close;
        VisualElement sheet, pane, dots, disc, gauge, cross, markers, ring, tag, tagDisc, arrow;
        readonly VisualElement[] chapter = new VisualElement[5];
        Label chapterName, verb, why, tagVerb, tagHow, left, right;
        DriveTutor tutor; TutorSnapshot now; Info info;
        TutorStep shown = TutorStep.Done; int shownChapter = -1; bool fresh = true;
        float arrived = 10f, done = 10f, clock, roadFrom, covered;
        static readonly Color Mouse = new Color(1f, .78f, .36f, 1f);
        static readonly Icon[] ChapterIcons = { Icon.Power, Icon.Gauge, Icon.Door, Icon.Cab, Icon.Moon };

        static Label Strong(Label l) { l.style.textShadow = new TextShadow { offset = new Vector2(0f, 1.5f), blurRadius = 4f, color = T.Fade(T.Shade, .85f) }; return l; }
        static VisualElement Picture(VisualElement parent, float width, float height, Action<MeshGenerationContext> paint)
        {
            var e = T.Box(); e.style.width = width; e.style.height = height; e.style.flexShrink = 0; e.generateVisualContent += paint; parent.Add(e); return e;
        }

        void Build()
        {
            if (sheet != null && sheet.panel != null) return;
            sheet = InteractLayer.Sheet("guide", InteractLayer.Hud); sheet.Clear(); fresh = true; shownChapter = -1;
            markers = InteractLayer.Sheet("guide-marks", InteractLayer.Markers); markers.Clear();

            pane = InteractGlass.Dress(T.Absolute(), 36f, 1.5f, true, InteractGlass.Frost, 22f);
            pane.style.left = CrewBadge.Centre - 36f; pane.style.top = CrewBadge.TaskTop; pane.style.right = StyleKeyword.Auto; pane.style.bottom = StyleKeyword.Auto;
            pane.style.width = 560f; pane.style.paddingLeft = 14f; pane.style.paddingRight = 16f; pane.style.paddingTop = 10f; pane.style.paddingBottom = 12f; sheet.Add(pane);

            // the run in five stages: the one we are in opens out with its name
            var head = T.Row(); head.style.alignItems = Align.Center; head.style.height = 36f; head.style.marginLeft = 8f; pane.Add(head);
            dots = T.Row(); dots.style.alignItems = Align.Center; head.Add(dots);
            chapterName = Strong(T.Label("", T.Body, T.Accent, true)); chapterName.style.marginLeft = 6f; chapterName.style.marginRight = 4f;
            for (int i = 0; i < 5; i++)
            {
                int n = i;
                if (i > 0) Picture(dots, 20f, 30f, ctx => T.Poly(ctx.painter2D, new[] { new Vector2(4f, 15f), new Vector2(16f, 15f) }, n <= tutor.Chapter ? T.Accent : T.Fade(T.Text, .3f), 2.4f));
                chapter[i] = Picture(dots, 30f, 30f, ctx => PaintChapter(ctx, n));
            }
            var gap = T.Box(); gap.style.flexGrow = 1f; head.Add(gap);
            cross = Picture(head, 32f, 32f, ctx =>
            {
                var p = ctx.painter2D; var c = new Vector2(16f, 16f); T.Ring(p, c, 14f, T.Fade(T.Text, .55f), 1.6f);
                T.Poly(p, new[] { c + new Vector2(-5f, -5f), c + new Vector2(5f, 5f) }, T.Text, 2.2f); T.Poly(p, new[] { c + new Vector2(-5f, 5f), c + new Vector2(5f, -5f) }, T.Text, 2.2f);
            });
            cross.name = "guide-close"; cross.pickingMode = PickingMode.Position;
            cross.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); Close?.Invoke(); });

            var body = T.Row(); body.style.alignItems = Align.Center; body.style.marginTop = 8f; pane.Add(body);
            disc = Picture(body, 92f, 92f, PaintDisc);
            var words = T.Box(); words.style.marginLeft = 14f; words.style.flexGrow = 1f; body.Add(words);
            verb = Strong(T.Label("", T.Title + 8, T.Text, true)); words.Add(verb);
            why = Strong(T.Label("", T.Small, T.TextSoft)); why.style.marginTop = 1f; words.Add(why);
            gauge = Picture(words, 400f, 28f, PaintGauge); gauge.style.marginTop = 4f;
            Label Reading(float x, float width, TextAnchor at) { var l = Strong(T.Label("", T.Small - 2, T.Text, true)); l.style.position = Position.Absolute; l.style.left = x; l.style.width = width; l.style.top = 3f; l.style.unityTextAlign = at; gauge.Add(l); return l; }
            left = Reading(0f, 60f, TextAnchor.MiddleLeft); right = Reading(200f, 70f, TextAnchor.MiddleLeft);

            ring = Picture(markers, 150f, 150f, PaintRing); ring.style.position = Position.Absolute;
            arrow = Picture(markers, 150f, 150f, ctx => T.Head(ctx.painter2D, new Vector2(75f, 55f), Vector2.down, 22f, info.mice ? Mouse : T.Accent)); arrow.style.position = Position.Absolute;
            tag = InteractGlass.Dress(T.Row(), 30f, 1.5f); tag.style.position = Position.Absolute; tag.style.height = 60f; tag.style.alignItems = Align.Center; tag.style.paddingLeft = 6f; tag.style.paddingRight = 22f; markers.Add(tag);
            tagDisc = Picture(tag, 48f, 48f, ctx => { var p = ctx.painter2D; var c = new Vector2(24f, 24f); T.Disc(p, c, 22f, info.mice ? Mouse : T.Accent); Mark(p, c, 13f, T.Edge); });
            var say = T.Box(); say.style.marginLeft = 10f; tag.Add(say);
            tagVerb = Strong(T.Label("", T.Body + 2, T.Text, true)); say.Add(tagVerb); tagHow = Strong(T.Label("", T.Small - 2, T.TextSoft, true)); say.Add(tagHow);
        }

        public bool Contains(Vector2 guiPoint)
        {
            if (!Showing || cross == null || cross.panel == null) return false;
            var size = InteractLayer.Size(sheet); var at = new Vector2(guiPoint.x / Mathf.Max(1, Screen.width) * size.x, guiPoint.y / Mathf.Max(1, Screen.height) * size.y);
            return cross.worldBound.Contains(at);
        }

        public void Hide()
        {
            Showing = false; HasTarget = false;
            if (sheet != null) sheet.style.display = DisplayStyle.None;
            if (markers != null) markers.style.display = DisplayStyle.None;
        }
        public void Clear() { Showing = false; HasTarget = false; sheet?.Clear(); markers?.Clear(); sheet = markers = null; }

        public void Show(Camera cam, DriveTutor rules, in TutorSnapshot snapshot, in Info scene, float dt)
        {
            tutor = rules; now = snapshot; info = scene; Build(); Showing = true; clock += dt;
            sheet.style.display = DisplayStyle.Flex; markers.style.display = DisplayStyle.Flex;
            var badge = AtoHud.Instance != null ? AtoHud.Instance.Badge.Pane : null;
            if (badge != null && badge.layout.width > 100f) pane.style.width = badge.layout.xMax - (CrewBadge.Centre - 36f);

            if (fresh || shown != tutor.Step || shownChapter != tutor.Chapter)
            {
                if (!fresh) { arrived = 0f; if (shown != TutorStep.Done) done = 0f; }
                if (shownChapter != tutor.Chapter)
                {
                    chapterName.RemoveFromHierarchy(); dots.Insert(dots.IndexOf(chapter[tutor.Chapter]) + 1, chapterName); roadFrom = 0f;
                }
                shown = tutor.Step; shownChapter = tutor.Chapter; fresh = false;
            }
            arrived += dt; done += dt;
            chapterName.text = DriveTutor.Chapters[tutor.Chapter];
            Words(out var title, out var line);
            verb.text = title; why.text = line; tagVerb.text = info.mice ? "老鼠代劳中" : title;
            float slide = InteractEase.Instant ? 1f : Mathf.Clamp01(arrived / .45f);
            verb.style.opacity = slide; why.style.opacity = slide; verb.style.translate = new Translate((1f - InteractEase.Back(slide)) * -40f, 0f);
            Readings();
            foreach (var c in chapter) c.MarkDirtyRepaint();
            foreach (var c in dots.Children()) c.MarkDirtyRepaint();
            disc.MarkDirtyRepaint(); gauge.MarkDirtyRepaint();
            Marker(cam);
        }

        // ---------------------------------------------------------------- words
        void Words(out string title, out string line)
        {
            var w = tutor.Why; var s = now.cab;
            switch (tutor.Step)
            {
                case TutorStep.InsertKey: title = "插入主控钥匙"; line = "插上钥匙，这一端驾驶室才启用"; break;
                case TutorStep.Master: title = "开启主控"; line = "转动钥匙，给驾驶台供电"; break;
                case TutorStep.FuelPump: title = "打开燃油泵"; line = "先供上油，才能启动"; break;
                case TutorStep.NeutralForStart: title = "换向回中立"; line = "换向在中立位才能启机"; break;
                case TutorStep.StartEngine: title = "启动柴油机"; line = "按下启动按钮"; break;
                case TutorStep.Cranking: title = "柴油机启动中"; line = "等运行灯亮起"; break;
                case TutorStep.Charging: title = "等待充风"; line = "两条都过红线才能发车"; break;
                case TutorStep.CloseDoors: title = "关好车门"; line = "车门开着不能牵引"; break;
                case TutorStep.Forward: title = "换向到前进"; line = "决定行驶方向"; break;
                case TutorStep.ReleaseBrake:
                    title = "缓解大闸"; line = w == TutorWhy.StoppedShort ? "停早了，缓解后再靠近" : w == TutorWhy.BrakedEarly ? "制动早了，先缓一缓" : w == TutorWhy.OverLimit ? "速度降下来了，缓解" : "大闸管全列车的空气制动"; break;
                case TutorStep.ReleaseIndependent: title = "缓解小闸"; line = "小闸只制动机车"; break;
                case TutorStep.ReleaseParking: title = "缓解停放制动"; line = "座旁的手刹，画圈松开"; break;
                case TutorStep.CylinderRelease: title = "等缸压落下"; line = "低于红线就能牵引"; break;
                case TutorStep.Traction: title = w == TutorWhy.Creeping ? "轻推一档" : "牵引推到 1 档"; line = w == TutorWhy.Creeping ? "低速靠到停车点" : "轻轻起步"; break;
                case TutorStep.Accelerate:
                    bool rolling = Mathf.Abs(s.speedKmh) >= .36f;
                    title = s.throttle < 3 ? "手轮加到 3 档" : rolling ? "提速中" : "等它起步"; line = "速度别超过限速红线"; break;
                case TutorStep.Cruise:
                    title = w == TutorWhy.Creeping ? "低速靠近" : "保持速度"; line = w == TutorWhy.Creeping ? "慢慢滑向停车点" : "到橙色刻度处开始制动"; break;
                case TutorStep.CutPower: title = "收回牵引"; line = w == TutorWhy.OverLimit ? "超速了" : w == TutorWhy.ForStart ? "启机前牵引要归零" : w == TutorWhy.Creeping ? "快到了，惰行靠近" : "要停车了，先收牵引"; break;
                case TutorStep.TooFast: title = s.brake >= 2 ? "保持制动" : "轻施大闸"; line = s.brake >= 2 ? "降到限速以下再缓解" : "超速了，压到限速以下"; break;
                case TutorStep.Brake: title = "施加大闸"; line = w == TutorWhy.Overshot ? "越过停车点了，尽快停下" : "拉下一档：常用制动"; break;
                case TutorStep.Stopping: title = "停向停车点"; line = w == TutorWhy.Overshot ? "越过停车点了，等它停稳" : "保持制动，等它停稳"; break;
                case TutorStep.Secure: title = "施加停放制动"; line = w == TutorWhy.Overshot ? "停过了一点，先固定列车" : "停稳了，把列车固定住"; break;
                case TutorStep.Neutral: title = "换向回中立"; line = "停机前归中立"; break;
                case TutorStep.StopEngine: title = "停止柴油机"; line = "长按停机按钮确认"; break;
                case TutorStep.MasterOff: title = "关闭主控"; line = "驾驶台断电"; break;
                case TutorStep.RemoveKey:
                    title = "拔出钥匙";
                    line = Mathf.Abs(s.speedKmh) > .36f || s.reverserSet ? "先停稳，换向手柄回中立，再拔" : "钥匙孔右边的「拔出钥匙」圆标，按住鼠标向上拖"; break;
                default: title = "全程走完了"; line = "引导可在右侧「交互设置」里重开"; break;
            }
            if (info.mice) line = "老鼠来做，看着就好";
        }

        InteractGesture? Gesture()
        {
            if (info.hand.HasValue) return info.hand;
            switch (tutor.Step)
            {
                case TutorStep.InsertKey: return InteractGesture.Down;           // the key prompt is dragged down to seat the key
                case TutorStep.StartEngine: case TutorStep.CloseDoors: return InteractGesture.Press;
                case TutorStep.Master: case TutorStep.FuelPump: case TutorStep.Traction: return InteractGesture.Rotate;
                case TutorStep.Accelerate: return now.cab.throttle < 3 ? InteractGesture.Rotate : (InteractGesture?)null;
                case TutorStep.CutPower: case TutorStep.MasterOff: return InteractGesture.RotateBack;
                case TutorStep.Forward: case TutorStep.ReleaseBrake: case TutorStep.ReleaseIndependent: return InteractGesture.Up;
                case TutorStep.NeutralForStart: case TutorStep.Neutral: return now.cab.forward ? InteractGesture.Down : InteractGesture.Up;
                case TutorStep.Brake: return InteractGesture.Down;
                case TutorStep.TooFast: return now.cab.brake >= 2 ? (InteractGesture?)null : InteractGesture.Down;
                case TutorStep.StopEngine: return InteractGesture.Hold;
                case TutorStep.RemoveKey: return InteractGesture.Up;
                case TutorStep.Done: return InteractGesture.Star;
                default: return null;
            }
        }

        void Mark(Painter2D p, Vector2 c, float r, Color ink)
        {
            var g = Gesture();
            if (g.HasValue) InteractGlyph.Draw(p, c, r, g.Value, ink);
            else InteractIcon.Draw(p, c, r, tutor.Step == TutorStep.Cranking ? Icon.Power : tutor.Step == TutorStep.Cruise || tutor.Step == TutorStep.Accelerate ? Icon.Wheel : tutor.Step == TutorStep.Stopping || tutor.Step == TutorStep.TooFast ? Icon.Clock : Icon.Gauge, ink, r * .18f);
        }

        // how the hand does it on this part
        string How()
        {
            if (info.mice) return "";
            if (info.part is CabHandbrakePrompt) return "走近后画圈";
            if (info.part is CabDrivingTarget d) return d.Action == CabDrivingAction.Throttle ? "画圈  或  " + info.key : "上下拖  或  " + info.key;
            return tutor.Step == TutorStep.StopEngine ? "长按 " + info.key : "对准后按 " + info.key;
        }

        // ---------------------------------------------------------------- the pane's pictures
        void PaintChapter(MeshGenerationContext ctx, int n)
        {
            var p = ctx.painter2D; var c = new Vector2(15f, 15f); bool past = n < tutor.Chapter || tutor.Step == TutorStep.Done, here = n == tutor.Chapter && !past;
            if (here) { T.Glow(p, c, 12f, T.Accent, .7f); T.Disc(p, c, 14f, T.Accent); InteractIcon.Draw(p, c, 9f, ChapterIcons[n], T.Edge, 2f); }
            else if (past) { T.Disc(p, c, 11f, T.Fade(T.Accent, .85f)); T.Poly(p, new[] { c + new Vector2(-5f, 0f), c + new Vector2(-1.5f, 4f), c + new Vector2(5.5f, -4f) }, T.Edge, 2.4f); }
            else { T.Ring(p, c, 11f, T.Fade(T.Text, .45f), 1.5f); InteractIcon.Draw(p, c, 7f, ChapterIcons[n], T.Fade(T.Text, .6f), 1.4f); }
        }

        // the movement to make in a round mark; round it the steps of this stage, or the engine coming to life
        void PaintDisc(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var c = new Vector2(46f, 46f); var colour = info.mice ? Mouse : T.Accent;
            float flash = InteractEase.Instant ? 0f : Mathf.Max(0f, 1f - done / .6f);
            T.Disc(p, c, 31f, T.Fade(Color.Lerp(colour, T.Good, flash), .95f));
            if (tutor.Step == TutorStep.Cranking) { T.Ring(p, c, 39f, T.Fade(T.Text, .25f), 5f); T.Ring(p, c, 39f, T.Text, 5f, -90f, -90f + 360f * Mathf.Clamp01(info.crank)); }
            else
            {
                int of = DriveTutor.Slots[tutor.Chapter];
                for (int i = 0; i < of; i++)
                {
                    float span = 360f / of, from = -90f + i * span + (of > 1 ? 5f : 0f), to = -90f + (i + 1) * span - (of > 1 ? 5f : 0f);
                    bool filled = i < tutor.Slot || tutor.Step == TutorStep.Done, here = i == tutor.Slot;
                    T.Ring(p, c, 39f, filled ? T.Good : here ? T.Fade(T.Text, .55f + .45f * Mathf.Abs(Mathf.Sin(clock * 3f))) : T.Fade(T.Text, .22f), here ? 5f : 3.6f, from, to);
                }
            }
            if (flash > 0f) { T.Ring(p, c, 40f + 14f * (1f - flash), T.Fade(T.Good, flash), 3f); T.Poly(p, new[] { c + new Vector2(-14f, 1f), c + new Vector2(-4f, 11f), c + new Vector2(15f, -10f) }, T.Edge, 5.5f); }
            else Mark(p, c, 18f, T.Edge);
        }

        enum Reading { None, Air, Cylinder, Speed, Road }
        Reading Kind()
        {
            switch (tutor.Step)
            {
                case TutorStep.Charging: return Reading.Air;
                case TutorStep.CylinderRelease: return Reading.Cylinder;
                case TutorStep.Accelerate: case TutorStep.TooFast: return Reading.Speed;
                case TutorStep.CutPower: return tutor.Why == TutorWhy.OverLimit ? Reading.Speed : tutor.Chapter == 3 ? Reading.Road : Reading.None;
                case TutorStep.Cruise: case TutorStep.Brake: case TutorStep.Stopping: return tutor.Chapter == 3 ? Reading.Road : Reading.None;
                default: return Reading.None;
            }
        }

        void Readings()
        {
            var kind = Kind(); gauge.style.display = kind == Reading.None ? DisplayStyle.None : DisplayStyle.Flex;
            float distance = now.distance;
            if (tutor.Chapter == 3) { roadFrom = Mathf.Max(roadFrom, distance, 60f); covered = Mathf.Clamp01(1f - distance / roadFrom); }
            left.text = kind == Reading.Air ? "总风" : kind == Reading.Cylinder ? "制动缸" : kind == Reading.Speed ? "速度" : "";
            right.text = kind == Reading.Air ? "列车管" : "";
            left.style.top = kind == Reading.Air || kind == Reading.Cylinder || kind == Reading.Speed ? 4f : 0f;
            if (kind == Reading.Road) { right.text = Mathf.RoundToInt(distance) + " m"; right.style.left = 320f; right.style.color = T.Accent; }
            else { right.style.left = 206f; right.style.color = T.Text; }
        }

        void PaintGauge(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; const float Y = 14f;
            // a reading running along a track towards its line
            void Bar(float from, float to, float value, float line, bool above)
            {
                T.Poly(p, new[] { new Vector2(from, Y), new Vector2(to, Y) }, T.Fade(T.Text, .22f), 7f);
                float at = Mathf.Lerp(from, to, Mathf.Clamp01(value)), mark = Mathf.Lerp(from, to, Mathf.Clamp01(line));
                bool good = above ? value >= line : value <= line;
                if (at > from + 1f) T.Poly(p, new[] { new Vector2(from, Y), new Vector2(at, Y) }, good ? T.Good : T.Accent, 7f);
                T.Poly(p, new[] { new Vector2(mark, Y - 11f), new Vector2(mark, Y + 11f) }, T.Fade(T.Shade, .6f), 5f);
                T.Poly(p, new[] { new Vector2(mark, Y - 11f), new Vector2(mark, Y + 11f) }, T.Missed, 2.8f);
                T.Disc(p, new Vector2(at, Y), 5f, T.Text);
            }
            switch (Kind())
            {
                case Reading.Air: Bar(44f, 188f, info.mainKpa / 900f, 600f / 900f, true); Bar(272f, 392f, info.pipeKpa / 560f, 470f / 560f, true); break;
                case Reading.Cylinder: Bar(64f, 392f, now.cab.cylinderKpa / 400f, 20f / 400f, false); break;
                case Reading.Speed:
                {
                    float limit = now.cab.limitKmh > 0f ? now.cab.limitKmh : 80f, top = Mathf.Max(80f, limit * 1.3f);
                    Bar(52f, 392f, Mathf.Abs(now.cab.speedKmh) / top, limit / top, false); break;
                }
                case Reading.Road:
                {
                    const float From = 13f, To = 292f; float at = Mathf.Lerp(From, To, covered);
                    for (float x = at + 15f; x < To - 6f; x += 11f) T.Disc(p, new Vector2(x, Y), 2f, T.Fade(T.Text, .55f));
                    if (at > From + 4f) T.Poly(p, new[] { new Vector2(From, Y), new Vector2(at, Y) }, T.Accent, 4f);
                    // where to start braking, and the flag to stop at
                    float point = DriveTutor.BrakePoint(Mathf.Abs(now.cab.speedKmh));
                    if (tutor.Step == TutorStep.Cruise && point > 5f && point < roadFrom)
                    {
                        float mark = Mathf.Lerp(From, To, 1f - point / roadFrom);
                        T.Poly(p, new[] { new Vector2(mark, Y - 10f), new Vector2(mark, Y + 10f) }, T.Urgent, 3.4f);
                    }
                    T.Poly(p, new[] { new Vector2(To + 2f, Y + 10f), new Vector2(To + 2f, Y - 11f) }, T.Text, 2.4f);
                    p.fillColor = T.Accent; p.BeginPath(); p.MoveTo(new Vector2(To + 3f, Y - 11f)); p.LineTo(new Vector2(To + 16f, Y - 6.5f)); p.LineTo(new Vector2(To + 3f, Y - 2f)); p.ClosePath(); p.Fill();
                    T.Disc(p, new Vector2(at, Y), 12f, T.Text); InteractIcon.Draw(p, new Vector2(at, Y), 8f, Icon.Cab, T.Edge, 1.9f); break;
                }
            }
        }

        // ---------------------------------------------------------------- out in the cab
        public static Vector3 Anchor(Component part)
        {
            var c = part is CabHandbrakePrompt brake && brake.action != null ? null : part.GetComponentInChildren<Collider>();
            return c != null ? c.bounds.center : part is CabHandbrakePrompt b && b.action != null ? b.action.transform.position : part.transform.position;
        }

        void PaintRing(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var c = new Vector2(75f, 75f); var colour = info.mice ? Mouse : T.Accent;
            float call = Mathf.Repeat(clock * .8f, 1f);
            T.Ring(p, c, 44f, T.Fade(T.Shade, .35f), 6f); T.Orbit(p, c, 44f, colour, clock * 50f);
            T.Ring(p, c, 36f, T.Fade(T.Text, .75f), 1.6f); T.Ring(p, c, 44f + 24f * call, T.Fade(colour, .8f * (1f - call)), 2.6f);
        }

        void Marker(Camera cam)
        {
            var part = info.part; HasTarget = part != null && tutor.Step != TutorStep.Done;
            bool on = HasTarget && cam != null;
            if (on) TargetPosition = Anchor(part);
            // with the part in hand (its own controls showing), or its own prompt in view, the ring would only be in the way
            if (on && (info.inReach || info.range > 0f && Vector3.Distance(cam.transform.position, TargetPosition) < info.range)) on = false;
            ring.style.display = tag.style.display = arrow.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            var size = InteractLayer.Size(markers);
            var v = cam.WorldToViewportPoint(TargetPosition); var at = new Vector2(v.x * size.x, (1f - v.y) * size.y); var centre = size * .5f;
            // behind us: say which way to turn, to the side it is on
            if (v.z < 0f) at = centre + new Vector2(cam.transform.InverseTransformPoint(TargetPosition).x >= 0f ? 1f : -1f, .35f) * size.x;
            var min = new Vector2(110f, 150f); var max = new Vector2(size.x - 200f, size.y - 210f);
            bool off = v.z < 0f || at.x < min.x || at.x > max.x || at.y < min.y || at.y > max.y; var way = Vector2.right;
            if (off)
            {
                var d = at - centre; float k = 1f;
                if (d.x > 0) k = Mathf.Min(k, (max.x - centre.x) / d.x); else if (d.x < 0) k = Mathf.Min(k, (min.x - centre.x) / d.x);
                if (d.y > 0) k = Mathf.Min(k, (max.y - centre.y) / d.y); else if (d.y < 0) k = Mathf.Min(k, (min.y - centre.y) / d.y);
                at = centre + d * k;
                // the pane has the top left corner
                if (at.x < 700f && at.y < 440f) at.y = 440f;
                way = d.sqrMagnitude > 1f ? d.normalized : Vector2.down; arrow.style.rotate = new Rotate(Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg);
            }
            arrow.style.display = off ? DisplayStyle.Flex : DisplayStyle.None; ring.style.display = off ? DisplayStyle.None : DisplayStyle.Flex;
            ring.style.left = at.x - 75f; ring.style.top = at.y - 75f; arrow.style.left = at.x - 75f; arrow.style.top = at.y - 75f;
            float far = Vector3.Distance(cam.transform.position, TargetPosition);
            tagHow.text = far > 3.5f ? "去驾驶室 · " + Mathf.RoundToInt(far) + " m" : off ? info.turn : How();
            tagHow.style.display = string.IsNullOrEmpty(tagHow.text) ? DisplayStyle.None : DisplayStyle.Flex;
            // the tag stands beside the ring on whichever side has room; off screen it sits just inside its arrow, in one line with it
            float width = float.IsNaN(tag.layout.width) || tag.layout.width < 10f ? 240f : tag.layout.width;
            if (off)
            {
                var middle = at - way * (Mathf.Abs(way.x) * width * .5f + Mathf.Abs(way.y) * 30f + 8f);
                tag.style.left = middle.x - width * .5f; tag.style.top = middle.y - 30f;
            }
            else
            {
                bool toLeft = at.x + 70f + width > size.x - 130f;
                tag.style.left = toLeft ? at.x - 62f - width : at.x + 62f; tag.style.top = Mathf.Clamp(at.y - 30f, 90f, size.y - 170f);
            }
            ring.MarkDirtyRepaint(); arrow.MarkDirtyRepaint(); tagDisc.MarkDirtyRepaint();
        }

        // ---------------------------------------------------------------- finding the part
        // steps that are only watched: the hand has already done its part
        public static bool Waiting(TutorStep step, in CabSnapshot s) => step == TutorStep.Accelerate && s.throttle >= 3 || step == TutorStep.TooFast && s.brake >= 2;

        public static Component Part(TutorStep step, int end, Vector3 eye)
        {
            CabStartupClickTarget Startup(CabStartupAction a)
            {
                var all = UnityEngine.Object.FindObjectsByType<CabStartupClickTarget>(FindObjectsSortMode.None).Where(t => t.Action == a && t.Controls != null);
                return all.FirstOrDefault(t => end != 0 && t.Controls.KeyInserted) ?? all.OrderBy(t => OtherEnd(t, end)).ThenBy(t => Vector3.Distance(eye, t.transform.position)).FirstOrDefault();
            }
            Component Drive(CabDrivingAction a) => UnityEngine.Object.FindObjectsByType<CabDrivingTarget>(FindObjectsSortMode.None)
                .Where(t => t.Action == a).OrderBy(t => t.CabEnd == (end == 3 ? 3 : 1) ? 0 : 1).ThenBy(t => Vector3.Distance(eye, t.transform.position)).FirstOrDefault();
            switch (step)
            {
                case TutorStep.InsertKey: case TutorStep.Master: case TutorStep.MasterOff: case TutorStep.RemoveKey: return Startup(CabStartupAction.Key);
                case TutorStep.FuelPump: return Startup(CabStartupAction.FuelPump);
                case TutorStep.StartEngine: return Startup(CabStartupAction.Start);
                case TutorStep.StopEngine: return Startup(CabStartupAction.Stop);
                case TutorStep.NeutralForStart: case TutorStep.Forward: case TutorStep.Neutral: return Drive(CabDrivingAction.Reverser);
                case TutorStep.ReleaseBrake: case TutorStep.Brake: case TutorStep.TooFast: return Drive(CabDrivingAction.AutomaticBrake);
                case TutorStep.ReleaseIndependent: return Drive(CabDrivingAction.IndependentBrake);
                case TutorStep.Traction: case TutorStep.CutPower: case TutorStep.Accelerate: return Drive(CabDrivingAction.Throttle);
                case TutorStep.ReleaseParking: case TutorStep.Secure:
                    var brake = UnityEngine.Object.FindObjectsByType<CabHandbrakePrompt>(FindObjectsSortMode.None)
                        .OrderBy(b => b.cabEnd == (end == 3 ? 3 : 1) ? 0 : 1).ThenBy(b => Vector3.Distance(eye, b.transform.position)).FirstOrDefault();
                    return brake != null ? brake : Drive(CabDrivingAction.ParkingBrake);
                case TutorStep.CloseDoors:
                    return UnityEngine.Object.FindObjectsByType<CabSideDoor>(FindObjectsSortMode.None).Where(d => d.WantsOpen).OrderBy(d => Vector3.Distance(eye, d.transform.position)).FirstOrDefault();
                default: return null;
            }
        }
        // with no key in either cab the head cab is the one to start from
        static int OtherEnd(CabStartupClickTarget t, int end)
        {
            var root = t.Controls.transform.root.name; bool tail = root == "Car3_Tail", spare = root.StartsWith("Car2");
            return spare ? 2 : (end == 3) == tail ? 0 : 1;
        }
    }
}
