using System.Collections.Generic;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    // Prompt layer for the gesture fittings. One fitting at a time is the subject (the one under the pointer, else the one nearest the
    // middle of the view): it gets corner brackets, a single card listing what the hand can do with it, and an arrow laid on the object
    // itself showing which way the part will travel. Everything else in reach is only a small dot.
    public sealed class MouseToyUI : MonoBehaviour
    {
        const float Reach = 1.8f;

        sealed class Mark { public MouseGrip grip; public Vector2 at; public float flash; }

        VisualElement sheet, canvas, card; Label cardTitle, cardKeys; VisualElement rows;
        MouseGrip focus, lead; MouseToy subject; bool holding; float progress = -1f, clock, shown, nudge, flash;
        readonly List<Mark> marks = new List<Mark>();
        readonly Dictionary<MouseToy, Renderer[]> bodies = new Dictionary<MouseToy, Renderer[]>();
        string cardKey = "";
        static readonly RaycastHit[] hits = new RaycastHit[24];
        Camera view;

        public static string Hint(MouseGesture g)
        {
            switch (g)
            {
                case MouseGesture.Swing: return "按住鼠标 顺着箭头拖";
                case MouseGesture.Turn: return "按住鼠标 左右拖";
                case MouseGesture.Lift: return "按住鼠标 上下拖";
                case MouseGesture.Pull: return "按住鼠标 拖着走";
                case MouseGesture.Crank: return "按住鼠标 画圈（正反都行）";
                case MouseGesture.PullDown: return "按住鼠标 向下拉";
                case MouseGesture.Twist: return "按住鼠标 画一圈（正反都行）";
                case MouseGesture.Shake: return "按住鼠标 左右来回晃";
                default: return "按住鼠标不放";
            }
        }

        static InteractGesture Glyph(MouseGesture g)
        {
            switch (g)
            {
                case MouseGesture.Swing: return InteractGesture.Right;          // turned to the way the part really goes on screen
                case MouseGesture.Turn: return InteractGesture.Turn;
                case MouseGesture.Lift: return InteractGesture.Lift;
                case MouseGesture.Pull: return InteractGesture.Pull;
                case MouseGesture.Crank:
                case MouseGesture.Twist: return InteractGesture.Spin;
                case MouseGesture.PullDown: return InteractGesture.Down;
                case MouseGesture.Shake: return InteractGesture.Shake;
                default: return InteractGesture.Hold;
            }
        }

        public bool Quiet { get; private set; }      // another prompt close by has the floor: nothing drawn, nothing to handle

        public void Focus(MouseGrip grip, bool held, float amount, Vector2 at) { focus = grip; holding = held; progress = amount; }
        public void Flash(MouseGrip grip) { if (grip != null) flash = 1f; }
        public void Nudge(MouseGrip grip) { if (grip != null) nudge = 1f; }
        public Vector2 NodeScreen(MouseGrip grip, Camera cam) => cam.WorldToScreenPoint(grip.Anchor);

        public MouseGrip Nearest(Vector2 screen, float radius)
        {
            var cam = Camera.main; if (cam == null) return null;
            MouseGrip best = null; float d = radius * Screen.height / 1080f;
            foreach (var m in marks)
            {
                if (m.grip == null) continue;
                float e = Vector2.Distance(screen, NodeScreen(m.grip, cam));
                if (e < d) { d = e; best = m.grip; }
            }
            return best;
        }

        public bool Reaches(MouseGrip grip) { foreach (var m in marks) if (m.grip == grip) return true; return false; }

        // the action before or after the one in front, in the order the card lists them
        public MouseGrip Step(int by)
        {
            if (subject == null || lead == null) return null;
            var list = new List<MouseGrip>(); foreach (var m in marks) if (m.grip.toy == subject) list.Add(m.grip);
            if (list.Count < 2) return null;
            list.Sort(Order); int at = Mathf.Max(0, list.IndexOf(lead));
            return list[(at + by + list.Count) % list.Count];
        }
        static int Order(MouseGrip a, MouseGrip b) => a.part != b.part ? a.part - b.part : string.CompareOrdinal(a.word, b.word);

        void Build()
        {
            if (sheet != null && sheet.panel != null) return;
            sheet = InteractLayer.Sheet("toys", InteractLayer.Prompts); sheet.Clear();
            canvas = T.Fill(); sheet.Add(canvas); canvas.generateVisualContent += Paint;
            card = InteractGlass.Dress(T.Absolute(), 24f); T.Pad(card, 16f, 12f); card.style.width = 320f; sheet.Add(card); cardTitle = T.Label("", T.Title + 2, T.Text, true); card.Add(cardTitle); var line = T.Streak(220f); line.style.marginTop = 4f; line.style.marginBottom = 8f; card.Add(line);
            rows = T.Box(); card.Add(rows);
            cardKeys = T.Label("↑ ↓ 切换动作", T.Small, T.TextSoft); cardKeys.style.marginTop = 6f; cardKeys.style.alignSelf = Align.Center; card.Add(cardKeys); cardKey = "";
        }

        void OnDisable() { sheet?.Clear(); sheet = null; }

        static float Off(Camera cam, Vector3 at) { var v = cam.WorldToViewportPoint(at); return new Vector2(v.x - .5f, (v.y - .5f) * .8f).magnitude; }

        static bool Visible(MouseGrip grip, Camera cam, float reach)
        {
            var target = grip.Anchor; var eye = cam.transform.position; var d = target - eye; float dist = d.magnitude;
            if (dist > reach || dist < .08f) return false;
            var v = cam.WorldToViewportPoint(target);
            if (v.z <= 0f || v.x < .02f || v.x > .98f || v.y < .04f || v.y > .96f) return false;
            int count = Physics.RaycastNonAlloc(eye, d / dist, hits, dist - .02f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var c = hits[i].collider; if (c == null) continue;
                var other = c.GetComponent<MouseGrip>();
                if (other != null && other.toy == grip.toy) continue;                 // parts of the same fitting do not hide each other
                if (grip.toy != null && c.transform.IsChildOf(grip.toy.transform)) continue;
                return false;
            }
            return !CabSight.Walled(eye, target, grip.toy != null ? grip.toy.transform : grip.transform);
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null) return;
            if (CabGaugeZoom.Active || CabMouseSleep.Asleep) { if (sheet != null) ClearPreview(); return; }
            Build();
            Refresh(cam, Mathf.Min(Time.unscaledDeltaTime, .05f));
        }

        // one mark per action (several colliders can stand for the same one: the most central is kept)
        void Refresh(Camera cam, float dt)
        {
            view = cam; clock += dt; flash = Mathf.MoveTowards(flash, 0f, dt * 2.2f); nudge = Mathf.MoveTowards(nudge, 0f, dt * 2.5f);
            CabPhysicsQueries.Prepare();
            var best = new Dictionary<(MouseToy, int, MouseGesture, string), MouseGrip>();
            foreach (var grip in MouseGrip.All)
            {
                if (grip == null || grip.toy == null || !grip.isActiveAndEnabled) continue;
                if (!(grip == focus && holding) && !Visible(grip, cam, Reach)) continue;
                var key = (grip.toy, grip.part, grip.gesture, grip.word);
                if (!best.TryGetValue(key, out var other) || grip == focus || other != focus && Off(cam, grip.Anchor) < Off(cam, other.Anchor)) best[key] = grip;
            }
            marks.Clear(); foreach (var g in best.Values) marks.Add(new Mark { grip = g, at = InteractLayer.ToPanel(cam, sheet, g.Anchor) });

            MouseToy next = null; MouseGrip first = null;
            if (focus != null && focus.toy != null) { next = focus.toy; first = focus; }
            else
            {
                float d = .18f;
                foreach (var m in marks) { float e = Off(cam, m.grip.Anchor); if (m.grip.toy == subject) e -= .05f; if (e < d) { d = e; next = m.grip.toy; first = m.grip; } }
            }
            if (next != subject) shown = 0f;
            subject = next; lead = first;
            Quiet = subject != null && lead != null && PromptFocus.Yields(this, cam.WorldToScreenPoint(lead.Anchor), holding);
            sheet.style.display = Quiet ? DisplayStyle.None : DisplayStyle.Flex;
            shown = Mathf.MoveTowards(shown, subject != null && !Quiet ? 1f : 0f, dt * 6f);
            Card();
            canvas.MarkDirtyRepaint();
        }

        void Card()
        {
            card.style.display = subject != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (subject == null) { cardKey = ""; return; }
            var actions = new List<MouseGrip>();
            if (!holding || focus == null)
            {
                foreach (var m in marks) if (m.grip.toy == subject) actions.Add(m.grip);
                actions.Sort(Order);
            }
            else actions.Add(focus);                                                   // while handling one thing the rest step aside
            var sb = new System.Text.StringBuilder(subject.GetEntityId().ToString()).Append(holding);
            foreach (var a in actions) sb.Append('|').Append(a.word).Append(a == lead);
            if (sb.ToString() != cardKey)
            {
                cardKey = sb.ToString(); cardTitle.text = string.IsNullOrEmpty(subject.title) ? lead.word : subject.title; rows.Clear();
                foreach (var a in actions)
                {
                    bool now = a == lead;
                    var row = T.Row(); T.Pad(row, 12f, 6f); row.style.marginTop = 2f; rows.Add(row);
                    if (now) row.generateVisualContent += ctx => T.Beam(ctx.painter2D, new Vector2(2f, 4f), new Vector2(2f, row.layout.height - 4f), 5f, 3f, T.Accent, T.Accent2);
                    var ink = now ? T.Accent : T.TextSoft;
                    var icon = InteractGlyph.Make(Glyph(a.gesture), 32f, ink); row.Add(icon);
                    if (a.gesture == MouseGesture.Swing)
                    {
                        var way = a.toy.Tangent(a.part, view);
                        if (way.sqrMagnitude > 1f) icon.style.rotate = new Rotate(-Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
                    }
                    var w = T.Box(); w.style.marginLeft = 14f; row.Add(w);
                    w.Add(T.Label(a.word, T.Body + (now ? 3 : 0), now ? T.Text : T.TextSoft, true)); w.Add(T.Label(Hint(a.gesture), 16, now ? T.Text : T.TextSoft));
                }
            }
            cardKeys.style.display = !holding && actions.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            // beside the object, on the side with more room
            var size = InteractLayer.Size(sheet);
            if (!Bounds2D(subject, out var box)) box = new Rect(InteractLayer.ToPanel(view, sheet, lead.Anchor) - Vector2.one * 40f, Vector2.one * 80f);
            float h = card.layout.height; if (float.IsNaN(h) || h < 1f) h = 60f + actions.Count * 56f;
            bool right = box.center.x < size.x * .56f;
            float x = right ? box.xMax + 44f : box.xMin - 344f;
            card.style.left = Mathf.Clamp(x, 24f, size.x - 324f) + Mathf.Sin(nudge * 30f) * 9f * nudge;
            card.style.top = Mathf.Clamp(box.center.y - h * .5f, 40f, size.y - h - 40f);
            card.style.opacity = shown;
        }

        bool Bounds2D(MouseToy toy, out Rect rect)
        {
            rect = default;
            if (!bodies.TryGetValue(toy, out var list)) bodies[toy] = list = toy.GetComponentsInChildren<Renderer>(true);
            var parts = new List<Bounds>();
            foreach (var r in list) if (r != null && r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer)) parts.Add(r.bounds);
            foreach (var m in marks) { if (m.grip.toy != toy) continue; var c = m.grip.GetComponent<Collider>(); if (c != null) parts.Add(c.bounds); }
            if (parts.Count == 0) return false;
            var whole = parts[0]; foreach (var part in parts) whole.Encapsulate(part);
            if (whole.size.magnitude > 2.5f) return false;
            Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
            foreach (var part in parts)                                  // part by part: one box round everything frames far too much air
                for (int i = 0; i < 8; i++)
                {
                    var p = part.center + Vector3.Scale(part.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    if (view.WorldToViewportPoint(p).z <= .05f) return false;
                    var q = InteractLayer.ToPanel(view, sheet, p); lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q);
                }
            var size = InteractLayer.Size(sheet);
            lo = Vector2.Max(lo, Vector2.one * 14f); hi = Vector2.Min(hi, size - Vector2.one * 14f);
            if (hi.x - lo.x < 12f || hi.y - lo.y < 12f) return false;
            rect = Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y); return true;
        }

        void Paint(MeshGenerationContext ctx)
        {
            if (view == null) return;
            var p = ctx.painter2D;
            foreach (var m in marks)
            {
                if (m.grip == null || m.grip.toy == subject) continue;
                float a = subject != null && holding ? 0f : 1f; if (a <= 0f) continue;
                T.Disc(p, m.at, 7f, T.Edge); T.Glow(p, m.at, 5f, T.Accent, .8f); T.Disc(p, m.at, 4f, T.Text);
            }
            if (subject == null || lead == null) return;
            if (!holding && card.layout.width > 1f)
            {
                // a leader from the part to its words instead of a frame round it
                var from = InteractLayer.ToPanel(view, sheet, lead.Anchor); float l = card.resolvedStyle.left, t = card.resolvedStyle.top + 24f;
                var to = new Vector2(from.x < l ? l - 4f : l + card.layout.width + 4f, t);
                var dir = (to - from).normalized;
                if (Vector2.Distance(from, to) > 50f) { T.Beam(p, from + dir * 24f, to, 4f, 4f, T.Fade(T.Edge, .6f), T.Fade(T.Edge, 0f)); T.Beam(p, from + dir * 24f, to, 2f, 1.5f, T.Fade(T.Text, shown), T.Fade(T.Accent, .5f * shown)); }
            }
            foreach (var m in marks)
            {
                if (m.grip.toy != subject || m.grip == lead || holding) continue;
                T.Ring(p, m.at, 7f, T.Edge, 5f); T.Ring(p, m.at, 7f, T.Accent, 2f);
            }
            Movement(p, lead);
        }

        // the way the part travels, drawn in the world and projected: dark under-stroke, accent stroke, arrow heads, a dot running along it
        void Movement(Painter2D p, MouseGrip g)
        {
            var anchor = g.Anchor; var camT = view.transform;
            var paths = new List<(Vector3[] pts, bool headStart, bool headEnd)>();
            Vector3[] Line(Vector3 a, Vector3 b) { var r = new Vector3[12]; for (int i = 0; i < 12; i++) r[i] = Vector3.Lerp(a, b, i / 11f); return r; }
            Vector3[] Arc(Vector3 centre, Vector3 axis, Vector3 from, float degrees) { var r = new Vector3[40]; for (int i = 0; i < 40; i++) r[i] = centre + Quaternion.AngleAxis(degrees * i / 39f, axis) * from; return r; }
            var dist = Vector3.Distance(camT.position, anchor); float u = Mathf.Clamp(dist * .09f, .035f, .16f);     // arrow length that reads at any range
            switch (g.gesture)
            {
                case MouseGesture.Lift: paths.Add((Line(anchor - Vector3.up * u, anchor + Vector3.up * u), true, true)); break;
                case MouseGesture.PullDown: paths.Add((Line(anchor, anchor - Vector3.up * u * 1.5f), false, true)); break;
                case MouseGesture.Turn:
                {
                    var c = new Vector3(g.toy.transform.position.x, anchor.y, g.toy.transform.position.z);
                    var arm = Vector3.ProjectOnPlane(camT.position - c, Vector3.up).normalized * Mathf.Max(.22f, Vector3.Distance(c, anchor) + .06f);
                    paths.Add((Arc(c, Vector3.up, Quaternion.AngleAxis(-55f, Vector3.up) * arm, 110f), true, true)); break;
                }
                case MouseGesture.Pull:
                {
                    var f = Vector3.ProjectOnPlane(g.toy.transform.right, Vector3.up).normalized; var s = Vector3.Cross(Vector3.up, f);
                    var at = new Vector3(anchor.x, g.toy.transform.position.y + .012f, anchor.z);          // on the floor under the handle
                    paths.Add((Line(at - f * .05f, at - f * .26f), false, true)); paths.Add((Line(at - s * .17f, at + s * .17f), true, true)); break;
                }
                case MouseGesture.Swing when g.toy is MouseToggleToy t && t.motions.Length > 0:
                {
                    float goal = t.value > .5f ? 0f : 1f; var r = new Vector3[24];
                    for (int i = 0; i < 24; i++) r[i] = t.HandleAt(Mathf.Lerp(t.value, goal, i / 23f));
                    var shift = anchor - t.HandleAt(t.value); if (shift.magnitude < .3f) for (int i = 0; i < 24; i++) r[i] += shift * (1f - i / 23f * .5f);
                    paths.Add((r, false, true)); break;
                }
                case MouseGesture.Crank:
                case MouseGesture.Twist:          // either way round counts, so an arrow head at both ends
                {
                    var spin = g.toy as MouseSpinToy;
                    var axis = spin != null && spin.rotor != null ? spin.rotor.TransformDirection(spin.axis).normalized : -camT.forward;
                    var c = spin != null && spin.rotor != null ? spin.rotor.position : anchor;
                    var arm = Vector3.ProjectOnPlane(camT.up, axis).normalized * (spin != null ? Mathf.Max(.07f, Vector3.ProjectOnPlane(anchor - c, axis).magnitude + .02f) : u * .8f);
                    paths.Add((Arc(c, axis, Quaternion.AngleAxis(40f, axis) * arm, 280f), true, true)); break;
                }
                case MouseGesture.Shake: paths.Add((Line(anchor - camT.right * u, anchor + camT.right * u), true, true)); break;
                case MouseGesture.Swing: paths.Add((Line(anchor - camT.right * u, anchor + camT.right * u), true, true)); break;
            }
            float run = Mathf.Repeat(clock * .75f, 1f);
            foreach (var path in paths)
            {
                var pts = new List<Vector2>(); foreach (var w in path.pts) { if (view.WorldToViewportPoint(w).z > .02f) pts.Add(InteractLayer.ToPanel(view, sheet, w)); }
                if (pts.Count < 2) continue;
                int n = pts.Count; var endDir = pts[n - 1] - pts[Mathf.Max(0, n - 3)]; var startDir = pts[0] - pts[Mathf.Min(n - 1, 2)];
                T.Poly(p, pts, T.Edge, 10f); T.Poly(p, pts, T.Accent, 4.5f);
                if (path.headEnd) { T.Head(p, pts[n - 1] + endDir.normalized * 18f, endDir, 27f, T.Edge); T.Head(p, pts[n - 1] + endDir.normalized * 15f, endDir, 21f, T.Accent); }
                if (path.headStart) { T.Head(p, pts[0] + startDir.normalized * 18f, startDir, 27f, T.Edge); T.Head(p, pts[0] + startDir.normalized * 15f, startDir, 21f, T.Accent); }
                if (!holding && !(path.headStart && path.headEnd)) T.Disc(p, pts[Mathf.Clamp(Mathf.RoundToInt(run * (n - 1)), 0, n - 1)], 5.5f, new Color(1f, 1f, 1f, Mathf.Sin(run * Mathf.PI)));
            }
            var here = InteractLayer.ToPanel(view, sheet, anchor);
            float pulse = g.gesture == MouseGesture.Hold ? 4f * Mathf.PingPong(clock * 1.6f, 1f) : 0f;
            T.Glow(p, here, 13f, T.Accent, .8f); T.Ring(p, here, 13f + pulse, T.Edge, 6f); T.Disc(p, here, 6f, T.Text); T.Ring(p, here, 13f + pulse, T.Accent, 2f);
            float fill = flash > 0f ? 1f : progress >= 0f && (holding || g.gesture == MouseGesture.Hold) ? progress : 0f;
            if (fill > 0f) T.Ring(p, here, 21f + flash * 10f, T.Text, 4f, -90f, -90f + 360f * fill);
        }

        // review captures: settle the layer for the current camera with `grip` under the pointer and `amount` filled in
        public void Preview(Camera cam, MouseGrip grip, float amount)
        {
            Build();
            focus = grip; holding = false; progress = amount;
            for (int i = 0; i < 6; i++) Refresh(cam, .1f);
            clock = .55f; Refresh(cam, 0f);
        }

        public void ClearPreview() { sheet?.Clear(); sheet = null; marks.Clear(); focus = null; subject = null; lead = null; }
    }
}
