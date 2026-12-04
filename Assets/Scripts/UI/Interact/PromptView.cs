using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.UI.Interact
{
    // The prompt anchored at an object. What it draws is the movement itself, at the size it has to be made:
    //   drag       a lane running from the object the way to go, a bead to take hold of, arrows streaming along it, a ring at the end
    //   rotate     an arc starting at twelve o'clock and running the way to turn, start line and bead at the start, arrow head at the end
    //   click      a ring that closes in; hold: a ring that fills
    // The wrong way turns it coral and shakes the bead. Unfocused it shrinks to a point with a small direction mark.
    // what the thing being worked looks like: a lever swinging on a pivot, or a handle sliding along; Turn and press forms follow the gesture
    public enum PromptForm { Auto, Slide, Lever, Knob, Wheel, Button }

    public sealed class PromptView : VisualElement
    {
        public const float Lane = 120f, Radius = 52f;        // panel units; the drag distance equals the lane
        readonly VisualElement canvas, tag, card, keyRing;
        readonly Label word, hint, key; readonly VisualElement mark, track; int stepAt, stepCount;
        Spring opening, follow; float openAge;
        // lighting under the vector drawing (a glass tube for drags, light pools) and over it (the bead)
        readonly VisualElement art, under, tube, above, pool, goalPool, trail, sweep, halo, orb, core, gloss, flare, burst;
        readonly VisualElement[] steps = new VisualElement[4];
        InteractGesture tubeFor = (InteractGesture)(-1); float lastAlong, speed;
        InteractGesture gesture; float progress, along, timer = -1f, clock, wrong, flash; bool open, locked, failed, active, leftSide;
        float shownOpen;

        public PromptView()
        {
            pickingMode = PickingMode.Ignore; style.position = Position.Absolute; style.width = 0; style.height = 0;
            art = T.Absolute(); art.style.right = StyleKeyword.Auto; art.style.bottom = StyleKeyword.Auto; art.style.width = 0; art.style.height = 0; Add(art);
            under = Layer(art);
            tube = Layer(under); InteractGlass.Dress(tube, TubeRadius, .8f, true, 0f);     // clear: it shows what the hand is moving over tube.style.overflow = Overflow.Hidden;
            trail = InteractLights.Spot(tube, InteractLights.Streak); pool = InteractLights.Spot(tube, InteractLights.Soft); goalPool = InteractLights.Spot(tube, InteractLights.Soft); sweep = InteractLights.Spot(tube, InteractLights.Soft);
            for (int i = 0; i < steps.Length; i++) steps[i] = InteractLights.Spot(tube, InteractLights.Soft);
            canvas = Layer(art); canvas.generateVisualContent += Paint;
            above = Layer(art);
            halo = InteractLights.Spot(above, InteractLights.Soft); orb = InteractLights.Spot(above, InteractLights.Orb); core = InteractLights.Spot(above, InteractLights.Soft); gloss = InteractLights.Spot(above, InteractLights.Gloss);
            flare = InteractLights.Spot(above, InteractLights.Soft); burst = InteractLights.Spot(above, InteractLights.Soft);
            tag = T.Absolute(); Add(tag);
            // the words sit on a pane of glass, so they read over a pale desk as well as in a dark corner
            card = InteractGlass.Dress(T.Box(), 22f); T.Pad(card, 20f, 12f); card.style.flexShrink = 0; tag.Add(card);
            var line = T.Row(); card.Add(line);
            keyRing = T.Box(); keyRing.style.width = 42f; keyRing.style.height = 42f; keyRing.style.marginRight = 12f; keyRing.style.alignItems = Align.Center; keyRing.style.justifyContent = Justify.Center; line.Add(keyRing);
            keyRing.generateVisualContent += ctx => { T.Ring(ctx.painter2D, new Vector2(21f, 21f), 16f, T.Fade(T.Accent, .9f), 2f); T.Orbit(ctx.painter2D, new Vector2(21f, 21f), 22f, T.Accent2, 200f); };
            key = T.Label("", T.Title - 4, T.Accent, true); keyRing.Add(key);
            word = T.Label("", T.Title + 6, T.Text, true); line.Add(word);
            mark = T.Streak(150f); mark.style.transformOrigin = new TransformOrigin(Length.Percent(0f), Length.Percent(50f)); mark.style.marginTop = 3f; mark.style.marginBottom = 5f; card.Add(mark);
            track = new VisualElement { pickingMode = PickingMode.Ignore }; track.style.height = 16f; track.style.marginTop = 3f; track.style.marginBottom = 5f; track.style.display = DisplayStyle.None; card.Add(track); track.generateVisualContent += PaintTrack;
            hint = T.Label("", T.Body, T.Text); card.Add(hint);
        }

        public void Set(InteractGesture g, string verb, string how, string keyName = "")
        {
            gesture = g; word.text = verb; hint.text = how; hint.style.display = string.IsNullOrEmpty(how) ? DisplayStyle.None : DisplayStyle.Flex;
            key.text = keyName; keyRing.style.display = string.IsNullOrEmpty(keyName) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        static Vector2 Way(InteractGesture g) => g == InteractGesture.Up ? new Vector2(0, -1) : g == InteractGesture.Down ? new Vector2(0, 1)
            : g == InteractGesture.Left ? new Vector2(-1, 0) : g == InteractGesture.Right ? new Vector2(1, 0) : Vector2.zero;
        static bool Turns(InteractGesture g) => g == InteractGesture.Rotate || g == InteractGesture.RotateBack;

        // amount 0..1 of the whole action; time 0..1 left on the clock (negative = no clock); position = how far along the lane the bead is
        public void State(bool isOpen, bool isActive, bool isLocked, bool isFailed, float amount, float time, float dt, float position = -1f, bool isWrong = false)
        {
            open = isOpen; active = isActive; locked = isLocked; failed = isFailed; progress = Mathf.Clamp01(amount); timer = time;
            along = position < 0f ? progress : Mathf.Clamp01(position);
            clock = dt <= 0f ? .38f : clock + dt;
            wrong = isWrong ? 1f : Mathf.MoveTowards(wrong, 0f, dt * 2.5f); flash = Mathf.MoveTowards(flash, 0f, dt * 2f);
            // opening arrives on a spring: the drawing swells past its size and settles, then the words slide in one after another
            opening.Step(open ? 1f : 0f, dt, 3.6f, .55f); shownOpen = Mathf.Clamp01(opening.value);
            openAge = !open ? 0f : dt <= 0f ? 10f : openAge + dt;
            art.style.scale = new Scale(Vector2.one * (1f + Mathf.Clamp(opening.velocity * .014f, -.12f, .16f)));
            follow.Step(along, dt, 2.6f, 1f);                                      // the tail of light that trails the bead
            Arrive(word, 0); Arrive(hint, 2); mark.style.scale = new Scale(new Vector2(InteractEase.Out(InteractEase.Stagger(openAge, 1, .06f, .34f)), 1f));
            tag.style.translate = new Translate(Mathf.Sin(clock * 48f) * 9f * wrong, 0f);
            tag.style.opacity = shownOpen; tag.style.display = shownOpen > .01f && word.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            word.style.color = locked || failed ? T.TextMute : T.Text;
            hint.style.color = wrong > .01f ? T.Missed : T.Text;
            track.style.opacity = InteractEase.Stagger(openAge, 1, .06f, .34f); track.MarkDirtyRepaint();
            Place();
            if (dt > 0f) speed = Mathf.Lerp(speed, Mathf.Abs(along - lastAlong) / dt, 1f - Mathf.Exp(-14f * dt)); else speed = 0f;
            lastAlong = along;
            Light();
            canvas.MarkDirtyRepaint();
        }

        public void Flash() => flash = 1f;

        // a combined action shows one length of light per movement in place of the title's streak: finished ones lit, the present one filling
        const float StepLong = 62f, StepGap = 14f;
        public void Steps(int at, int count)
        {
            stepAt = at; stepCount = count > 1 ? count : 0;
            track.style.display = stepCount > 0 ? DisplayStyle.Flex : DisplayStyle.None; mark.style.display = stepCount > 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (stepCount > 0) track.style.width = stepCount * StepLong + (stepCount - 1) * StepGap;
        }
        void PaintTrack(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; float breathe = .5f + .5f * Mathf.Sin(clock * 5.2f);
            void Run(float from, float to, float width, Color colour) { p.lineCap = LineCap.Round; p.strokeColor = colour; p.lineWidth = width; p.BeginPath(); p.MoveTo(new Vector2(from, 8f)); p.LineTo(new Vector2(to, 8f)); p.Stroke(); }
            for (int i = 0; i < stepCount; i++)
            {
                float a = i * (StepLong + StepGap) + 4f, b = a + StepLong - 8f;
                if (i < stepAt)
                {
                    float pop = i == stepAt - 1 ? flash : 0f;
                    if (pop > 0f) Run(a, b, 8f + 8f * pop, T.Fade(T.Accent, .45f * pop));
                    Run(a, b, 6f, T.Accent);
                }
                else if (i == stepAt)
                {
                    Run(a, b, 13f, T.Fade(T.Accent, .14f + .14f * breathe)); Run(a, b, 6f, T.Fade(T.Text, .42f));
                    float head = Mathf.Lerp(a, b, progress); if (progress > .01f) Run(a, head, 6f, T.Accent);
                    T.Disc(p, new Vector2(head, 8f), 7f, T.Fade(T.Edge, .6f)); T.Disc(p, new Vector2(head, 8f), 5.5f, T.Text); T.Disc(p, new Vector2(head, 8f), 2.5f, T.Accent);
                }
                else Run(a, b, 4f, T.Fade(T.Text, .30f));
            }
        }
        PromptForm form;
        public void Shape(PromptForm shape) => form = shape;
        bool Levered => form == PromptForm.Lever && Way(gesture) != Vector2.zero;

        // the lever's swing: its pivot lies beside the middle of the drag, and the grip passes through both ends of it
        const float PivotAway = 70f;
        Vector2 Pivot(Vector2 way) => way * (Lane * .5f) + (Mathf.Abs(way.y) > .5f ? new Vector2(leftSide ? 1f : -1f, 0f) : new Vector2(0f, 1f)) * PivotAway;
        Vector2 Swing(Vector2 way, float t)
        {
            var o = Pivot(way); var a = -o; var b = way * Lane - o;
            float from = Mathf.Atan2(a.y, a.x) * Mathf.Rad2Deg, to = from + Mathf.DeltaAngle(from, Mathf.Atan2(b.y, b.x) * Mathf.Rad2Deg);
            return o + On(Mathf.LerpUnclamped(from, to, t), a.magnitude);
        }
        void Arrive(VisualElement e, int order)
        {
            float t = InteractEase.Stagger(openAge, order, .06f, .34f), from = leftSide ? 30f : -30f;
            e.style.opacity = t; e.style.translate = new Translate((1f - InteractEase.Back(t)) * from, 0f);
        }
        public void Mirror(bool toLeft) { leftSide = toLeft; Place(); }

        // the words keep out of the way of the movement: under a sideways drag, beside everything else
        void Place()
        {
            float slide = (1f - shownOpen) * 14f;
            if (gesture == InteractGesture.Left || gesture == InteractGesture.Right)
            {
                tag.style.left = -220f; tag.style.right = StyleKeyword.Auto; tag.style.width = 440f; tag.style.alignItems = Align.Center; card.style.alignItems = Align.Center; tag.style.top = 54f + slide;
                return;
            }
            float gap = (Turns(gesture) ? Radius + 36f : gesture == InteractGesture.Up || gesture == InteractGesture.Down ? 48f : 60f) + slide;
            tag.style.width = StyleKeyword.Auto; tag.style.top = -34f;
            tag.style.left = leftSide ? StyleKeyword.Auto : (StyleLength)gap; tag.style.right = leftSide ? (StyleLength)gap : StyleKeyword.Auto;
            tag.style.alignItems = leftSide ? Align.FlexEnd : Align.FlexStart; card.style.alignItems = tag.style.alignItems;
        }

        static Vector2 On(float degrees, float r) { float a = degrees * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }

        static void Chevron(Painter2D p, Vector2 at, Vector2 way, float size, Color colour, float width)
        {
            var side = new Vector2(-way.y, way.x);
            T.Poly(p, new[] { at - way * size * .5f + side * size, at + way * size * .5f, at - way * size * .5f - side * size }, colour, width);
        }

        const float TubeRadius = 22f;
        static VisualElement Layer(VisualElement parent)
        {
            var e = T.Absolute(); e.style.right = StyleKeyword.Auto; e.style.bottom = StyleKeyword.Auto; e.style.width = 0; e.style.height = 0; parent.Add(e); return e;
        }

        // everything that glows: the tube and the light inside it, and the bead with its halo and reflections
        void Light()
        {
            bool dead = locked || failed, near_ = shownOpen >= .5f;
            var main = wrong > .01f ? Color.Lerp(T.Accent, T.Missed, wrong) : T.Accent;
            var way = Way(gesture); bool drag = way != Vector2.zero, turning = Turns(gesture);
            bool lane = drag && !dead && near_ && !Levered;
            tube.style.display = lane ? DisplayStyle.Flex : DisplayStyle.None;
            if (lane)
            {
                var end = way * Lane; float R = TubeRadius;
                var min = Vector2.Min(Vector2.zero, end) - Vector2.one * R; var size = new Vector2(Mathf.Abs(end.x), Mathf.Abs(end.y)) + Vector2.one * R * 2f;
                if (tubeFor != gesture) { tubeFor = gesture; tube.style.left = min.x; tube.style.top = min.y; tube.style.width = size.x; tube.style.height = size.y; }
                float angle = Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg, near = Mathf.InverseLerp(.55f, .98f, along);
                Vector2 In(float at) => way * at - min;                                  // a point along the lane, in the tube's own corner
                float reach = Lane * along;
                InteractLights.Put(trail, In(reach * .5f - 4f), reach + 26f, 34f, T.Fade(Color.Lerp(T.Accent2, main, .65f), Mathf.Clamp01(along * 4f)), angle);
                InteractLights.Put(pool, In(reach), 104f, 104f, T.Fade(main, active ? .78f : .55f));
                InteractLights.Put(goalPool, In(Lane), 74f + 34f * near, 74f + 34f * near, T.Fade(main, .22f + .5f * near + .08f * Mathf.Sin(clock * 5.6f)));
                float run = Mathf.Repeat(clock * .62f, 1.5f) - .25f;                    // a band of light slides down the glass towards the goal
                InteractLights.Put(sweep, In(Lane * run), 62f, 22f, T.Fade(T.Text, .30f * Mathf.Clamp01(1f - Mathf.Abs(run - .5f) * 1.5f)), angle);
                for (int i = 0; i < steps.Length; i++)
                {
                    float at = 30f + i * 17f; float lit = at < reach + 20f ? 0f : Mathf.Pow(.5f + .5f * Mathf.Sin(clock * 7f - i * 1.35f), 2.2f);
                    InteractLights.Put(steps[i], In(at), 34f, 34f, T.Fade(main, .5f * lit));
                }
            }

            bool bead = !dead && near_;
            Vector2 at_ = Vector2.zero;
            if (drag) at_ = (Levered ? Swing(way, along) : way * (Lane * along)) + new Vector2(-way.y, way.x) * (Mathf.Sin(clock * 55f) * 5f * wrong);
            else if (turning) at_ = On(-90f + (gesture == InteractGesture.Rotate ? 270f : -270f) * progress + Mathf.Sin(clock * 55f) * 7f * wrong, Radius);
            float breathe = .5f + .5f * Mathf.Sin(clock * 3.4f), r = active ? 13.5f : 12f;
            // the bead is a drop: it draws out along the way it is moving
            float stretch = Mathf.Clamp(speed * .22f, 0f, .42f), heading = turning ? Vector2.SignedAngle(Vector2.right, at_) + 90f : drag ? Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg : 0f;
            float show = !bead || !(drag || turning) ? 0f : shownOpen;
            InteractLights.Put(halo, at_, r * (5.4f + .8f * breathe), r * (5.4f + .8f * breathe), T.Fade(main, (active ? .45f : .28f + .1f * breathe) * show));
            // flat graphic bead (drawn by Bead): no shaded sphere, reflections or lens flare, only the soft halo behind it
            orb.style.display = DisplayStyle.None; core.style.display = DisplayStyle.None; gloss.style.display = DisplayStyle.None; flare.style.display = DisplayStyle.None;
            float pop = flash > 0f ? InteractEase.Out(1f - flash) : 0f;
            InteractLights.Put(burst, Vector2.zero, 60f + 190f * pop, 60f + 190f * pop, T.Fade(Color.Lerp(T.Text, T.Accent, pop), flash > 0f ? flash * .95f : 0f));
        }

        // the collar round the bead; the bead itself is lit from textures in Light()
        void Bead(Painter2D p, Vector2 at, Color colour, bool held)
        {
            float breathe = .5f + .5f * Mathf.Sin(clock * 3.4f), r = held ? 13.5f : 12f;
            T.Disc(p, at, r + 1.5f, T.Fade(T.Edge, .8f)); T.Disc(p, at, r, T.Text); T.Disc(p, at, r * .52f, colour);
            T.Ring(p, at, r + (held ? 5f : 6f + 3f * breathe), T.Fade(T.Text, held ? 1f : .8f - .3f * breathe), 1.8f);
            if (held) T.Orbit(p, at, r + 10f, colour, clock * 190f, .85f);
        }

        // a grip bar lying across the way it slides, with two ridges for the fingers
        void Handle(Painter2D p, Vector2 at, Vector2 way, Color colour, bool held)
        {
            var side = new Vector2(-way.y, way.x); float half = held ? 16f : 14f;
            Segment(p, at - side * half, at + side * half, 19f, T.Fade(T.Edge, .8f));
            Segment(p, at - side * half, at + side * half, 15f, T.Text);
            for (int s = -1; s <= 1; s += 2) Segment(p, at + way * (3f * s) - side * (half - 4f), at + way * (3f * s) + side * (half - 4f), 2.2f, colour);
            if (held) T.Ring(p, at, half + 15f, T.Fade(T.Text, .45f), 1.3f);
        }

        // a lever: the slot it travels in as an arc, notches, the shaft from its pivot and the grip across the end
        void Lever(Painter2D p, Vector2 way, Color main)
        {
            var o = Pivot(way);
            void Path(float from, float to, float width, Color colour)
            {
                if (to - from < .004f) return;
                p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round; p.strokeColor = colour; p.lineWidth = width; p.BeginPath(); p.MoveTo(Swing(way, from));
                for (int i = 1; i <= 20; i++) p.LineTo(Swing(way, Mathf.Lerp(from, to, i / 20f)));
                p.Stroke();
            }
            Vector2 Out(float t) => (Swing(way, t) - o).normalized;
            Path(0f, 1f, 28f, T.Fade(T.Edge, .30f)); Path(0f, 1f, 22f, T.Fade(Color.Lerp(T.Accent2, T.Text, .5f), .20f));
            if (along > .01f) Path(0f, along, 8f, T.Fade(main, .85f));
            for (int i = 0; i <= 4; i++) { var at = Swing(way, i / 4f); var u = Out(i / 4f); Segment(p, at + u * 17f, at + u * (i % 4 == 0 ? 27f : 23f), i % 4 == 0 ? 2.4f : 1.5f, T.Fade(i / 4f <= along ? main : T.Text, .85f)); }
            for (int i = 0; i < 3; i++)                       // arrows run along the slot towards the end, never back
            {
                float t = .34f + i * .18f; if (t < along + .16f) continue;
                float lit = Mathf.Pow(.5f + .5f * Mathf.Sin(clock * 7f - i * 1.35f), 2.2f);
                Chevron(p, Swing(way, t), (Swing(way, t + .04f) - Swing(way, t - .04f)).normalized, 5f + i * .8f, Color.Lerp(T.Fade(main, .45f), T.Text, lit), 2.4f);
            }
            var goal = Swing(way, 1f); T.Ring(p, goal, 16f, T.Edge, 4.5f); T.Ring(p, goal, 16f, main, 2.2f);
            var tip = goal + (Swing(way, 1.08f) - goal).normalized * (24f + 3f * Mathf.Max(0f, Mathf.Sin(clock * 7f - 6.4f)));
            Chevron(p, tip, (Swing(way, 1.1f) - goal).normalized, 9f, T.Edge, 7.5f); Chevron(p, tip, (Swing(way, 1.1f) - goal).normalized, 9f, main, 3.6f);
            float where = along; var grip = Swing(way, where) + new Vector2(-way.y, way.x) * (Mathf.Sin(clock * 55f) * 5f * wrong); var arm = (grip - o).normalized;
            Segment(p, o, grip, 13f, T.Fade(T.Edge, .75f)); Segment(p, o, grip, 8f, T.Text); Segment(p, o, grip, 2f, T.Fade(main, .9f));
            T.Disc(p, o, 14f, T.Fade(T.Edge, .85f)); T.Disc(p, o, 11f, T.Text); T.Disc(p, o, 4.5f, T.Edge);
            var across = new Vector2(-arm.y, arm.x); float half = active ? 16f : 14f;
            Segment(p, grip - across * half, grip + across * half, 21f, T.Fade(T.Edge, .85f)); Segment(p, grip - across * half, grip + across * half, 17f, T.Text); Segment(p, grip - across * (half - 3f), grip + across * (half - 3f), 5f, main);
            if (active) T.Ring(p, grip, half + 17f, T.Fade(T.Text, .5f), 1.3f);
        }

        // the face that turns: a knurled knob with its pointer, or a spoked hand wheel
        void Knob(Painter2D p, float angle, Color main, bool wheel)
        {
            var c = Vector2.zero;
            if (wheel)
            {
                T.Ring(p, c, 29f, T.Fade(T.Edge, .8f), 10f); T.Ring(p, c, 29f, T.Text, 6f);
                for (int i = 0; i < 5; i++) { var u = On(angle + i * 72f, 1f); Segment(p, c, u * 27f, 8f, T.Fade(T.Edge, .8f)); Segment(p, c, u * 27f, 4.5f, i == 0 ? main : T.Text); }
                T.Disc(p, c, 9f, T.Text); T.Disc(p, c, 4f, main); T.Disc(p, On(angle, 29f), 6f, main);
                return;
            }
            T.Disc(p, c, 31f, T.Fade(T.Edge, .55f));
            for (int i = 0; i < 16; i++) T.Disc(p, On(angle + i * 22.5f, 27.5f), 4.2f, T.Fade(T.Text, .92f));
            T.Disc(p, c, 27f, T.Fade(T.Text, .92f)); T.Disc(p, c, 20f, T.Fade(Color.Lerp(T.Accent2, T.Edge, .45f), .95f));
            Segment(p, On(angle, 4f), On(angle, 25f), 6.5f, T.Edge); Segment(p, On(angle, 5f), On(angle, 24f), 3.6f, main);
        }

        // a push button seen from a little above: the cap stands proud of its seat and goes down when pressed
        void Button(Painter2D p, Color main, float sunk)
        {
            float lift = 7f * (1f - Mathf.Clamp01(sunk));
            T.Disc(p, new Vector2(0f, 3f), 20f, T.Fade(T.Edge, .85f));
            Segment(p, new Vector2(0f, 1f), new Vector2(0f, 1f - lift), 34f, Color.Lerp(main, T.Edge, .45f));
            var top = new Vector2(0f, 1f - lift);
            T.Disc(p, top, 17f, T.Text); T.Disc(p, top, 11f, Color.Lerp(main, T.Text, .55f * Mathf.Clamp01(sunk))); T.Ring(p, top, 17f, T.Fade(main, .9f), 1.5f);
        }

        static void Segment(Painter2D p, Vector2 a, Vector2 b, float width, Color colour)
        {
            p.lineCap = LineCap.Round; p.strokeColor = colour; p.lineWidth = width; p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
        }

        // the edges of the glass tube: fine lines that brighten towards the goal, with a run of light travelling along both
        void Track(Painter2D p, Vector2 way, Color main)
        {
            const float R = TubeRadius; var side = new Vector2(-way.y, way.x); var end = way * Lane;
            float a = Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;
            for (int s = -1; s <= 1; s += 2) T.Beam(p, side * (R * s), end + side * (R * s), .6f, 1.6f, T.Fade(T.Text, .05f), T.Fade(main, .85f));
            T.Ring(p, end, R, T.Fade(main, .85f), 1.6f, a - 90f, a + 90f);
            float run = Mathf.Repeat(clock * .62f, 1.5f) - .25f, from = Mathf.Clamp01(run - .24f), to = Mathf.Clamp01(run);
            if (to - from > .02f)
                for (int s = -1; s <= 1; s += 2) T.Beam(p, side * (R * s) + end * from, side * (R * s) + end * to, .5f, 2.6f, T.Fade(T.Text, 0f), T.Fade(T.Text, .9f));
        }

        void Paint(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var c = Vector2.zero;
            bool dead = locked || failed;
            var main = wrong > .01f ? Color.Lerp(T.Accent, T.Missed, wrong) : T.Accent;
            var way = Way(gesture);
            if (timer >= 0f && !failed) T.Ring(p, c, 25f, T.Urgent, 3.5f, -90f, -90f + 360f * Mathf.Clamp01(timer));
            if (flash > 0f)                                       // done: two ripples, a turning orbit, sparks flying off and a tick drawn in
            {
                float out_ = InteractEase.Out(1f - flash);
                T.Ring(p, c, 20f + out_ * 74f, T.Fade(T.Accent, flash), 4f * flash + .5f);
                T.Ring(p, c, 14f + out_ * 44f, T.Fade(T.Text, flash * .8f), 2f * flash + .5f);
                T.Orbit(p, c, 26f + out_ * 88f, T.Accent2, out_ * 150f, flash);
                for (int i = 0; i < 16; i++)
                {
                    var u = On(i * 22.5f + 12f, 1f); float from = 24f + out_ * (i % 2 == 0 ? 90f : 60f), length = 20f * flash;
                    T.Beam(p, u * from, u * (from + length), 2.8f * flash, .4f, T.Fade(T.Text, flash), T.Fade(T.Accent, 0f));
                    if (i % 4 == 1) T.Disc(p, u * (from + length + 10f), 2.4f * flash, T.Fade(T.Accent2, flash));
                }
                float draw = Mathf.Clamp01((1f - flash) * 3f); Vector2 a = new Vector2(-13f, 1f), b = new Vector2(-4f, 10f), d = new Vector2(14f, -9f);
                var tick = draw < .4f ? new[] { a, Vector2.Lerp(a, b, draw / .4f) } : new[] { a, b, Vector2.Lerp(b, d, (draw - .4f) / .6f) };
                T.Disc(p, c, 22f, T.Fade(T.Edge, .6f * flash)); T.Poly(p, tick, T.Fade(T.Text, Mathf.Min(1f, flash * 2f)), 4.5f);
            }

            if (dead)
            {
                for (int i = 0; i < 10; i++) T.Ring(p, c, 21f, T.TextMute, 2.5f, i * 36f, i * 36f + 20f);
                InteractGlyph.Draw(p, c, 11f, locked ? InteractGesture.Lock : gesture, T.TextMute);
                return;
            }
            if (shownOpen < .5f)                                  // waiting: a point of light and the way it wants to go
            {
                float breathe = Mathf.Repeat(clock * .7f, 1f);
                T.Ring(p, c, 9f + 15f * breathe, T.Fade(T.Accent, .6f * (1f - breathe)), 1.5f);
                T.Glow(p, c, 7f, T.Accent, .7f); T.Disc(p, c, 6f, T.Text);
                if (Turns(gesture)) { InteractGlyph.Draw(p, c, 25f, gesture, T.Accent); return; }
                T.Ring(p, c, 13f, T.Edge, 3.5f); T.Ring(p, c, 13f, T.Accent, 1.6f);
                if (way == Vector2.zero) T.Orbit(p, c, 23f, T.Accent2, clock * 34f, .9f);
                if (way != Vector2.zero)
                    for (int i = 0; i < 2; i++)
                    {
                        var at = way * (24f + 9f * i); float lit = .45f + .55f * Mathf.Max(0f, Mathf.Sin(clock * 5.5f - i * 1.6f));
                        Chevron(p, at, way, 5.5f + i, T.Fade(T.Edge, lit), 5f); Chevron(p, at, way, 5.5f + i, T.Fade(T.Accent, lit), 2.4f);
                    }
                return;
            }

            if (way != Vector2.zero && Levered) { Lever(p, way, main); return; }
            if (way != Vector2.zero)
            {
                var end = way * Lane; var across = new Vector2(-way.y, way.x);
                Track(p, way, main);
                if (along > .01f)                                  // what has been done fills in behind the bead
                {
                    T.Beam(p, c, end * along, .8f, 3.6f, T.Fade(T.Accent2, .55f), T.Fade(T.Text, .95f));
                }
                for (int i = 0; i < 4; i++)                        // a wave of light runs through the arrows towards the goal, never back
                {
                    float at = 30f + i * 17f; if (at < Lane * along + 20f) continue;
                    float lit = Mathf.Pow(.5f + .5f * Mathf.Sin(clock * 7f - i * 1.35f), 2.2f);
                    Chevron(p, way * at, way, 5f + i * .8f, T.Fade(T.Edge, .25f + .3f * lit), 4.5f);
                    Chevron(p, way * at, way, 5f + i * .8f, Color.Lerp(T.Fade(main, .45f), T.Text, lit), 2.2f);
                }
                float near = Mathf.InverseLerp(.6f, .95f, along), call = Mathf.Repeat(clock * .9f, 1f);
                T.Ring(p, end, 15f + 14f * call, T.Fade(main, .55f * (1f - call) * (1f - near)), 1.4f);
                T.Ring(p, end, 17f, T.Edge, 4.5f); T.Ring(p, end, 17f, main, 2f + 1.5f * near);
                T.Disc(p, end, 3f + 12f * near, T.Fade(main, .35f + .35f * near));
                for (int i = 0; i < 12; i++) T.Ring(p, end, 21.5f, T.Fade(T.Text, .22f + .5f * near), 1.1f, i * 30f + clock * 24f, i * 30f + clock * 24f + 9f);
                float nudge = 3f * Mathf.Max(0f, Mathf.Sin(clock * 7f - 6.4f));
                var tip = end + way * (32f + nudge);
                Chevron(p, tip, way, 10f, T.Edge, 8f); Chevron(p, tip, way, 10f, main, 4f);
                var shake = across * (Mathf.Sin(clock * 55f) * 5f * wrong);
                if (Mathf.Abs(along - follow.value) > .015f)
                {
                    T.Beam(p, end * follow.value, end * along, 1f, 17f, T.Fade(T.Accent2, 0f), T.Fade(main, .6f));
                    for (int i = 0; i < 6; i++)                    // sparks left along the way
                    {
                        float t = (i + .5f) / 6f;
                        T.Disc(p, end * Mathf.Lerp(follow.value, along, t) + across * (Mathf.Sin(i * 2.3f + clock * 9f) * 9f * (1f - t)), 2.2f * t, T.Fade(T.Text, t));
                    }
                }
                Handle(p, end * along + shake, way, main, active);
                if (progress > 0f && progress < .999f && along >= .85f) T.Ring(p, end, 26f, T.Text, 4f, -90f, -90f + 360f * progress);   // keep pushing
                return;
            }
            if (Turns(gesture))
            {
                float turn = gesture == InteractGesture.Rotate ? 1f : -1f;            // painter angles grow clockwise
                const float Start = -90f, Sweep = 270f;
                void Arc(float from, float to, Color colour, float width, float radius = Radius)
                {
                    if (Mathf.Abs(to - from) < .5f) return;
                    p.lineCap = LineCap.Round; p.strokeColor = colour; p.lineWidth = width; p.BeginPath(); p.Arc(c, radius, Angle.Degrees(Mathf.Min(from, to)), Angle.Degrees(Mathf.Max(from, to))); p.Stroke();
                }
                float end = Start + turn * Sweep;
                Arc(Start, end, T.Fade(T.Edge, .26f), 29f); Arc(Start, end, T.Fade(Color.Lerp(T.Accent2, T.Text, .5f), .17f), 21f);
                Arc(Start, end, T.Fade(T.Text, .34f), 1.2f, Radius + 12f); Arc(Start, end, T.Fade(T.Text, .22f), 1.2f, Radius - 12f);
                for (int i = 1; i < 18; i++)                       // ticks on the outside grow longer the way to turn
                {
                    float a = Start + turn * Sweep * i / 18f;
                    T.Poly(p, new[] { On(a, Radius + 16f), On(a, Radius + 18f + i * .42f) }, T.Fade(main, .25f + .6f * i / 18f), 1.5f);
                }
                if (progress > .005f) { Arc(Start, Start + turn * Sweep * progress, T.Fade(main, .30f), 13f); Arc(Start, Start + turn * Sweep * progress, main, 5f); }
                for (int i = 0; i < 5; i++)
                {
                    float f = (i + 1) / 6f; if (f < progress + .07f) continue;
                    float a = Start + turn * Sweep * f, lit = Mathf.Pow(.5f + .5f * Mathf.Sin(clock * 6.5f - i * 1.25f), 2.2f);
                    Chevron(p, On(a, Radius), On(a + turn * 90f, 1f), 4.6f + i * .5f, Color.Lerp(T.Fade(main, .45f), T.Text, lit), 2.2f);
                }
                var tip = On(end, Radius); var dir = On(end + turn * 90f, 1f); float push = 2.5f * Mathf.Max(0f, Mathf.Sin(clock * 6.5f - 6.2f));
                T.Head(p, tip + dir * (26f + push), dir, 29f, T.Edge); T.Head(p, tip + dir * (22.5f + push), dir, 22f, main);
                T.Poly(p, new[] { On(Start, Radius - 14f), On(Start, Radius + 14f) }, T.Text, 3f);            // the start line
                float shake = Mathf.Sin(clock * 55f) * 7f * wrong;
                if (Mathf.Abs(progress - follow.value) > .015f) Arc(Start + turn * Sweep * follow.value, Start + turn * Sweep * progress, T.Fade(T.Accent2, .55f), 14f);
                Bead(p, On(Start + turn * Sweep * progress + shake, Radius), main, active);
                Knob(p, Start + turn * Sweep * progress, main, form == PromptForm.Wheel);
                return;
            }
            // click and hold
            float pull = Mathf.Repeat(clock * 1.1f, 1f);
            if (gesture == InteractGesture.Press && progress <= 0f) { T.Ring(p, c, Mathf.Lerp(46f, 25f, pull), T.Fade(T.Accent, pull), 2f); T.Ring(p, c, Mathf.Lerp(58f, 31f, pull), T.Fade(T.Accent2, pull * .5f), 1.2f); }
            T.Orbit(p, c, 39f, T.Accent2, clock * (active ? 130f : 30f), active ? 1f : .75f);
            T.Disc(p, c, 29f, T.Fade(Color.Lerp(T.Accent2, T.Text, .5f), .16f)); T.Ring(p, c, 29f, T.Fade(T.Text, .45f), 1.2f);
            T.Ring(p, c, 23f, T.Edge, 6f); T.Ring(p, c, 23f, T.Fade(main, .30f), 3f);
            if (gesture == InteractGesture.Hold)
                for (int i = 0; i < 24; i++)                       // the dial lights up tick by tick as the button is held
                {
                    bool on = progress > i / 24f; var u = On(-90f + i * 15f, 1f);
                    T.Poly(p, new[] { u * 32.5f, u * (on ? 37f : 35f) }, T.Fade(on ? T.Text : main, on ? 1f : .4f), on ? 2.2f : 1.3f);
                }
            if (progress > 0f) T.Ring(p, c, 23f, main, 5f, -90f, -90f + 360f * progress);
            if (flash < .3f) Button(p, main, gesture == InteractGesture.Hold ? (active || progress > 0f ? 1f : 0f) : Mathf.Max(progress, active ? Mathf.Clamp01(Mathf.Sin(clock * 5.2f) * 2.2f - 1.1f) : 0f));
        }
    }
}
