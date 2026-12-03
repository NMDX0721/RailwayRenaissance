using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    public enum Gait { Walk, Run, Sprint }

    // How fast the player walks. Shift speeds up (held, or tapped to switch, as set); two quick taps give the flat-out sprint.
    // Running drains stamina slowly, sprinting quickly; it comes back after a short rest. Run dry, and only walking is possible until a
    // quarter has returned.
    public sealed class Stride
    {
        public const string TogglePref = "Cab.Move.ShiftToggle.v1";
        public const float WalkSpeed = 1.4f, RunSpeed = 3.2f, SprintSpeed = 5.6f;
        public const float DoubleTap = .32f, RunSeconds = 24f, SprintSeconds = 6f, RecoverSeconds = 9f, RecoverDelay = .8f, Ready = .25f;

        public static bool ToggleMode
        {
            get => PlayerPrefs.GetInt(TogglePref, 0) == 1;
            set { PlayerPrefs.SetInt(TogglePref, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public float Stamina { get; private set; } = 1f;
        public bool Exhausted { get; private set; }
        public bool Moving { get; private set; }
        public Gait Gait { get; private set; }
        public float Speed => Gait == Gait.Sprint ? SprintSpeed : Gait == Gait.Run ? RunSpeed : WalkSpeed;
        float lastTap = -10f, rest; Gait chosen;

        public void Step(bool pressed, bool held, bool moving, float now, float dt, bool toggle,
            bool overexerting = false, bool allowSprint = true)
        {
            Moving = moving;
            if (pressed)
            {
                bool twice = now - lastTap <= DoubleTap; lastTap = twice ? -10f : now;
                chosen = twice ? Gait.Sprint : !toggle ? Gait.Run : chosen == Gait.Walk ? Gait.Run : Gait.Walk;
            }
            if (!toggle && !held) chosen = Gait.Walk;
            if (Exhausted && Stamina >= Ready) Exhausted = false;
            if (Exhausted && toggle) chosen = Gait.Walk;
            Gait = Exhausted ? Gait.Walk : chosen == Gait.Sprint && !allowSprint ? Gait.Run : chosen;
            float cost = !moving ? 0f : Gait == Gait.Sprint ? 1f / SprintSeconds : Gait == Gait.Run ? 1f / RunSeconds : 0f;
            if (cost > 0f)
            {
                Stamina -= cost * dt; rest = 0f;
                if (Stamina <= 0f) { Stamina = 0f; Exhausted = true; Gait = Gait.Walk; if (toggle) chosen = Gait.Walk; }
            }
            else if (overexerting) rest = 0f;
            else { rest += dt; if (rest >= RecoverDelay) Stamina = Mathf.Min(1f, Stamina + dt / RecoverSeconds); }
        }
    }

    // The walker's stamina: a crescent of light just left of the middle of the screen, where the eye already is. It shows only while
    // hurrying or short of breath and fades once the bar is full again. The figure sits at its upper tip, the way of walking at its foot.
    public sealed class StaminaView
    {
        const float Box = 440f, Radius = 168f, From = 158f, Sweep = 44f, Linger = .35f, Spent = .9f, Aside = 84f;     // Aside: how far left of centre it sits
        public const float Half = .5f;
        VisualElement sheet, art;  float shown, lag = 1f, clock, since = 10f, idle = 10f, stamina = 1f; Gait gait, seen; bool spent, wasSpent; float breath;

        static Vector2 On(float degrees, float radius) { float a = degrees * Mathf.Deg2Rad; return Vector2.one * Box * .5f + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius; }

        void Build()
        {
            if (sheet != null && sheet.panel != null) return;
            sheet = InteractLayer.Sheet("stamina", InteractLayer.Hud - 1); sheet.Clear();
            art = T.Absolute(); art.style.left = Length.Percent(50f); art.style.top = Length.Percent(50f); art.style.right = StyleKeyword.Auto; art.style.bottom = StyleKeyword.Auto;
            art.style.width = Box; art.style.height = Box; art.style.marginLeft = -Box * .5f - Aside; art.style.marginTop = -Box * .5f; sheet.Add(art); art.generateVisualContent += Paint;
        }

        Color Main => spent || stamina < Stride.Ready ? T.Missed : stamina < Half ? T.Urgent : T.Accent;

        static void Arc(Painter2D p, float from, float to, float radius, Color colour, float width)
        {
            p.lineCap = LineCap.Round; p.strokeColor = colour; p.lineWidth = width; p.BeginPath(); p.Arc(Vector2.one * Box * .5f, radius, Angle.Degrees(from), Angle.Degrees(to)); p.Stroke();
        }

        void Paint(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var main = Main; float full = From + Sweep * stamina;
            bool low = spent || stamina < Stride.Ready; float alarm = low ? Mathf.Pow(.5f + .5f * Mathf.Sin(clock * 9f), 2f) : 0f;
            Arc(p, From, From + Sweep, Radius + 1f, T.Fade(T.Shade, .45f), 9f);                      // holds against a bright window
            Arc(p, From, From + Sweep, Radius, T.Fade(T.Text, .24f), 5f);
            if (lag > stamina + .004f) Arc(p, full, From + Sweep * lag, Radius, T.Fade(T.Text, .70f), 5f);
            if (stamina > .004f)
            {
                Arc(p, From, full, Radius, T.Fade(main, .20f + .25f * alarm), 12f + 4f * alarm); Arc(p, From, full, Radius, main, 5f);
                T.Glow(p, On(full, Radius), 5.5f, main, .9f); T.Disc(p, On(full, Radius), 4.5f, T.Text); T.Disc(p, On(full, Radius), 2.2f, main);
            }
            // one node only: the red line, below which the legs are giving out
            float line = From + Sweep * Stride.Ready;
            T.Poly(p, new[] { On(line, Radius - 9f), On(line, Radius + 9f) }, T.Fade(T.Shade, .6f), 5.4f);
            T.Poly(p, new[] { On(line, Radius - 9f), On(line, Radius + 9f) }, Color.Lerp(T.Missed, T.Text, alarm * .6f), 3f);
            float pop = Mathf.Max(0f, 1f - since / .45f);
            var badge = On(From - 5.5f, Radius);
            if (pop > 0f) T.Ring(p, badge, 12f + 13f * (1f - pop), T.Fade(main, pop), 2f * pop + .4f);
            T.Disc(p, badge, 11f + 2f * pop, T.Fade(main, .95f));
            InteractIcon.Draw(p, badge, 7.5f, spent ? Icon.Alert : gait == Gait.Sprint ? Icon.Sprint : Icon.Run, T.Edge, 1.9f);
        }

        public void Show(Stride stride, bool wanted, float dt)
        {
            // only while running; running dry holds it a moment longer, so the empty arc says why the pace dropped
            bool running = stride.Gait != Gait.Walk && stride.Moving;
            if (stride.Exhausted && !wasSpent) breath = Spent; wasSpent = stride.Exhausted; breath = Mathf.Max(0f, breath - dt);
            idle = running ? 0f : idle + dt;
            shown = Mathf.MoveTowards(shown, wanted && (idle < Linger || breath > 0f) ? 1f : 0f, dt * 6f);
            if (shown <= 0f && sheet == null) return;
            Build();
            clock += dt; gait = stride.Gait; if (gait != seen) { seen = gait; since = 0f; } since += dt;
            stamina = stride.Stamina; spent = stride.Exhausted; lag = Mathf.Max(stamina, Mathf.MoveTowards(lag, stamina, dt * .18f));
            sheet.style.opacity = shown; sheet.style.translate = new Translate((1f - shown) * -30f, 0f);
            sheet.style.display = shown > .001f ? DisplayStyle.Flex : DisplayStyle.None;
            art.MarkDirtyRepaint();
        }

        public void Remove() { sheet?.Clear(); sheet = null; shown = 0f; idle = 10f; }

        // review captures
        public void Preview(Stride stride) { shown = 1f; Show(stride, true, 0f); }
    }
}
