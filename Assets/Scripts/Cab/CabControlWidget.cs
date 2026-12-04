using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    // The driving controls worked the way they move. The brake and reversing handles are levers with a notch for every position, dragged
    // forwards and back; the traction hand wheel is a wheel, circled. Each notch passed is one step of the real control.
    public sealed class CabControlWidget
    {
        public const float LeverStep = 46f, WheelStep = 32f;          // panel units, degrees
        VisualElement sheet, root, art, card; Label title, now, hint, high, low;
        CabDrivingTarget target; int index, count; bool wheel, held, moved; float travel, lastAngle, angled, shownAt, kick, clock; Vector2 start, last;
        public bool Holding => held;
        public bool Moved => moved;
        public static bool Handles(CabDrivingTarget d) => d != null && d.Action != CabDrivingAction.ParkingBrake;

        void Build()
        {
            if (sheet != null && sheet.panel != null) return;
            sheet = InteractLayer.Sheet("control", InteractLayer.Prompts); sheet.Clear();
            root = T.Absolute(); root.style.right = StyleKeyword.Auto; root.style.bottom = StyleKeyword.Auto; root.style.width = 0; root.style.height = 0; sheet.Add(root);
            art = T.Absolute(); art.style.right = StyleKeyword.Auto; art.style.bottom = StyleKeyword.Auto; art.style.width = 0; art.style.height = 0; root.Add(art); art.generateVisualContent += Paint;
            high = Tag(); low = Tag();
            card = InteractGlass.Dress(T.Absolute(), 22f); card.style.right = StyleKeyword.Auto; card.style.bottom = StyleKeyword.Auto; T.Pad(card, 18f, 10f); card.style.left = 96f; card.style.top = -52f; root.Add(card);
            title = T.Label("", T.Title, T.Text, true); card.Add(title); now = T.Label("", T.Body + 4, T.Accent, true); card.Add(now);
            hint = T.Label("", T.Small, T.TextSoft); hint.style.marginTop = 4f; card.Add(hint);
        }
        Label Tag()
        {
            var l = T.Label("", T.Small, T.Text, true); l.style.position = Position.Absolute; l.style.left = -60f; l.style.width = 120f; l.style.unityTextAlign = TextAnchor.MiddleCenter; root.Add(l); return l;
        }

        public void Hide() { held = false; target = null; if (root != null) root.style.display = DisplayStyle.None; }
        public void Clear() { sheet?.Clear(); sheet = null; held = false; target = null; }

        // position of the control among its notches, counted the way "increase" goes
        static void Read(CabDrivingTarget d, CabEngineState s, out int at, out int of)
        {
            switch (d.Action)
            {
                case CabDrivingAction.Throttle: at = s.ThrottleNotch; of = 9; break;
                case CabDrivingAction.AutomaticBrake: at = (int)s.BrakePos; of = 5; break;
                case CabDrivingAction.IndependentBrake: at = Mathf.RoundToInt(s.IndependentBrakeNotch * 4f); of = 5; break;
                default: at = (d.CabEnd == 3 ? -(int)s.Reverser : (int)s.Reverser) + 1; of = 3; break;
            }
        }

        // brakes are applied by pulling the handle back (down); the reverser is pushed up to go forwards
        bool PullsToIncrease => target.Action == CabDrivingAction.AutomaticBrake || target.Action == CabDrivingAction.IndependentBrake;

        public void Show(Camera view, CabDrivingTarget d, CabEngineState state, Vector3 anchor, string reason, string click, float dt)
        {
            Build(); if (target != d) { target = d; held = false; shownAt = float.NaN; }
            wheel = d.Action == CabDrivingAction.Throttle; Read(d, state, out index, out count);
            if (float.IsNaN(shownAt) || dt <= 0f) shownAt = index; else shownAt = Mathf.Lerp(shownAt, index, 1f - Mathf.Exp(-16f * dt));
            kick = Mathf.MoveTowards(kick, 0f, dt * 4f); clock += dt;
            var at = InteractLayer.ToPanel(view, sheet, anchor); var size = InteractLayer.Size(sheet);
            // a lever stands beside the real handle (which stays in view) with its words further out; a wheel is circled round its own hub
            bool round = d.Action == CabDrivingAction.Throttle;
            if (!round) at.x -= 170f;
            card.style.left = round ? 112f : StyleKeyword.Auto; card.style.right = round ? StyleKeyword.Auto : (StyleLength)62f;
            at.x = Mathf.Clamp(at.x, round ? 110f : 440f, size.x - (round ? 420f : 80f)); at.y = Mathf.Clamp(at.y, 170f, size.y - 190f);
            root.style.left = at.x; root.style.top = at.y; root.style.display = DisplayStyle.Flex;
            title.text = d.Action == CabDrivingAction.Throttle ? "牵引手轮" : d.Action == CabDrivingAction.AutomaticBrake ? "自动制动" : d.Action == CabDrivingAction.IndependentBrake ? "独立制动" : "换向手柄";
            var text = d.Hint; int dot = text.IndexOf('·'); now.text = dot >= 0 ? text.Substring(dot + 1).Trim() : text;
            hint.text = !string.IsNullOrEmpty(reason) ? reason : (wheel ? "按住鼠标画圈：顺时针加档，逆时针减档" : "按住鼠标上下拖动手柄") + "\n" + click;
            hint.style.color = !string.IsNullOrEmpty(reason) ? T.Urgent : T.TextSoft;
            string up = wheel ? "" : PullsToIncrease ? "▲ 缓解" : "▲ 向前", down = wheel ? "" : PullsToIncrease ? "▼ 施加" : "▼ 向后";
            high.text = up; low.text = down; float reach = Half + 34f; high.style.top = -reach - 10f; low.style.top = reach - 10f;
            art.MarkDirtyRepaint();
        }

        const float Half = 78f;
        public void Press(Vector2 pointer, Vector2 centre)
        {
            held = true; moved = false; travel = 0f; start = last = pointer;
            lastAngle = Mathf.Atan2(pointer.y - centre.y, pointer.x - centre.x) * Mathf.Rad2Deg; angled = 0f;
        }
        public void Release() => held = false;

        // pointer and centre in screen pixels; returns +1 / -1 when a notch is passed (increase / decrease)
        public int Drag(Vector2 pointer, Vector2 centre, bool emergencyNext)
        {
            if (!held) return 0;
            float k = Mathf.Max(.5f, Screen.height / 1080f);
            if ((pointer - start).magnitude > 10f * k) moved = true;
            if (wheel)
            {
                var arm = pointer - centre; if (arm.magnitude < 14f * k) return 0;
                float a = Mathf.Atan2(arm.y, arm.x) * Mathf.Rad2Deg; angled += -Mathf.Clamp(Mathf.DeltaAngle(lastAngle, a), -60f, 60f); lastAngle = a;
                travel = angled / WheelStep;
            }
            else { travel += (pointer.y - last.y) / (LeverStep * k) * (PullsToIncrease ? -1f : 1f); last = pointer; }
            // the emergency position takes a deliberate, longer pull
            float need = emergencyNext && travel > 0f ? 2.2f : 1f;
            if (Mathf.Abs(travel) < need) return 0;
            int step = travel > 0f ? 1 : -1;
            if (wheel) angled -= step * need * WheelStep; travel -= step * need; kick = 1f;
            return step;
        }

        void Paint(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; if (target == null || count < 2) return;
            float t = Mathf.Clamp01(shownAt / (count - 1));
            void Line(Vector2 a, Vector2 b, float width, Color colour) { p.lineCap = LineCap.Round; p.strokeColor = colour; p.lineWidth = width; p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke(); }
            Vector2 On(float degrees, float r) { float a = degrees * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
            if (wheel)
            {
                const float R = 56f, From = 135f, Sweep = 270f;
                T.Ring(p, Vector2.zero, R + 18f, T.Fade(T.Edge, .30f), 14f, From, From + Sweep);
                if (t > .01f) T.Ring(p, Vector2.zero, R + 18f, T.Accent, 6f, From, From + Sweep * t);
                for (int i = 0; i < count; i++) { float a = From + Sweep * i / (count - 1f); Line(On(a, R + 28f), On(a, R + (i == index ? 40f : 34f)), i == index ? 3.4f : 1.6f, i <= index ? T.Accent : T.Fade(T.Text, .7f)); }
                float turn = From + Sweep * t;
                T.Ring(p, Vector2.zero, R, T.Fade(T.Edge, .8f), 13f); T.Ring(p, Vector2.zero, R, T.Text, 8f);
                for (int i = 0; i < 6; i++) { var u = On(turn + i * 60f, 1f); Line(Vector2.zero, u * (R - 4f), 10f, T.Fade(T.Edge, .8f)); Line(Vector2.zero, u * (R - 4f), 5.5f, i == 0 ? T.Accent : T.Text); }
                T.Disc(p, Vector2.zero, 13f, T.Text); T.Disc(p, Vector2.zero, 6f, T.Accent); T.Disc(p, On(turn, R), 9f + 3f * kick, T.Accent); T.Disc(p, On(turn, R), 4f, T.Text);
                if (held) T.Orbit(p, Vector2.zero, R + 48f, T.Accent2, clock * 60f, .7f);
                return;
            }
            // slot with a notch per position; "increase" is at the bottom for brakes, at the top for the reverser
            float Y(float notch) { float u = notch / (count - 1f); return PullsToIncrease ? Mathf.Lerp(-Half, Half, u) : Mathf.Lerp(Half, -Half, u); }
            Line(new Vector2(0f, -Half), new Vector2(0f, Half), 34f, T.Fade(T.Edge, .34f));
            Line(new Vector2(0f, -Half), new Vector2(0f, Half), 26f, T.Fade(Color.Lerp(T.Accent2, T.Text, .5f), .22f));
            for (int i = 0; i < count; i++)
            {
                float y = Y(i); bool here = i == index; var colour = here ? T.Accent : T.Fade(T.Text, .7f);
                if (target.Action == CabDrivingAction.AutomaticBrake && i == count - 1) colour = T.Missed;
                Line(new Vector2(-30f, y), new Vector2(here ? -19f : -23f, y), here ? 3.4f : 1.8f, colour);
                Line(new Vector2(here ? 19f : 23f, y), new Vector2(30f, y), here ? 3.4f : 1.8f, colour);
            }
            var grip = new Vector2(0f, Y(shownAt));
            Line(new Vector2(0f, Y(0)), grip, 7f, T.Fade(T.Accent, .85f));
            float wide = held ? 31f : 27f;
            Line(grip + Vector2.left * wide, grip + Vector2.right * wide, 25f + 3f * kick, T.Fade(T.Edge, .85f));
            Line(grip + Vector2.left * wide, grip + Vector2.right * wide, 20f + 3f * kick, T.Text);
            for (int s = -1; s <= 1; s++) Line(grip + new Vector2(s * 9f, -5f), grip + new Vector2(s * 9f, 5f), 2.4f, T.Accent);
            if (held) T.Ring(p, grip, wide + 22f, T.Fade(T.Text, .35f), 1.2f);
        }
    }
}
