using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// The clockwork behind the Interlock lyrics: a whole movement drawn as a sheet from an engineering handbook, and driven like a real one.
    ///  - A large wheel (Z = 48, module 4 mm) turns with the swing of the lines, inside a fixed protractor with a pointer and a live reading.
    ///    Three satellites (Z = 19, 14, 10) mesh with its rim and turn against it at the ratio of the tooth counts, teeth in the rim's gaps.
    ///    Inside it: an internal ring gear, a hub gear, six spokes, lightening windows and a cam slot.
    ///  - An escapement: a 15-tooth escape wheel advances one tooth per beat while the pallet fork rocks from side to side (2 beats a second).
    ///  - A balance wheel with its hairspring, breathing in and out as it oscillates (1.25 Hz, so two crossings per beat pair).
    ///  - A cam turning under a spring-loaded follower, a pinion rolling along a rack, and a seconds pendulum with its arc scale.
    ///  - A title block with the real figures (tooth counts, module, pitch diameter, ratios) and the live angle, velocity and beat count.
    /// Everything is derived from the element's height and width. Independent drawing; no artwork of Folia is reproduced.
    /// </summary>
    public sealed class MusicStageInterlockGear : VisualElement
    {
        readonly GearPairPhysics phys = new GearPairPhysics();
        const bool Busy = true;         // the small mechanisms (escapement, balance, cam, rack, pendulum) are drawn only when true; off keeps the sheet calm
        const bool ShowTitleBlock = false, ShowPendulum = false;      // the title block and the seconds pendulum would sit on the right-hand column, so they stay off
        const int RimTeeth = 48, EscapeTeeth = 15, PinionTeeth = 12;
        float bass = .15f, balancePhase, pendulumPhase, consoleClock, escClock;      // escClock counts the escapement's beats; the wheel steps, the balance swings and the fork rocks on it
        const float ColX = .70f, ColW = .265f;       // the right-hand column (console, sweep, stiffness, tooth figure) shares one left and one right edge
        const float Module = 4f, EscapeHz = 2f, BalanceHz = 1.25f, PendulumHz = .5f;
        static readonly int[] SatTeeth = { 19, 14 };
        static readonly float[] SatAt = { -.16f, .175f };         // where each satellite sits around the rim (turns)
        // The satellites are not fixed: each carrier swings round the wheel (a slow sway, and a kick whenever the ring of lyrics springs to the next line), the satellite
        // rolling along the rim as it goes. The mesh phase is a function of the carrier angle, so the teeth stay engaged all the way.
        float swayPhase, kick;
        float Sat(int i) { float v = SatAt[i] + (i == 0 ? .02f : i == 1 ? -.028f : .014f) * Mathf.Sin(swayPhase * (1f + .27f * i) + 1.9f * i) + kick * (i == 1 ? -1.2f : 1f); return v; }      // the paper's pinion must stay on the sheet, so it only swings downward from its top position

        Color line = new Color(.93f, .66f, .66f, 1f);
        float strength = 1f, angle, speed, clock;                       // angle in turns
        Vector2 caretAt; float caretH; bool caretOn;                         // the console's caret: a full-height thin bar after the last row, drawn with the sheet
        float themeMix, fadeNow = 1f;                                      // 0: the paper's study (tooth stiffness, sweep, cantilever)  1: the train diagram; fadeNow scales the labels being placed
        readonly Label[] dg = new Label[16];
        readonly List<Label> scale = new List<Label>();
        readonly Label title = new Label(), row1 = new Label(), row2 = new Label(), row3 = new Label(), row4 = new Label(), row5 = new Label(), dimension = new Label();
        readonly Label[] notes = new Label[16];
        readonly Label[] calc = new Label[13]; bool consoleStalled; int calcTick = -1, logCount, lastDone; readonly List<string> log = new List<string>();

        public MusicStageInterlockGear()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            for (int i = 0; i < 12; i++) { var l = new Label(); Style(l); Add(l); scale.Add(l); }
            foreach (var l in new[] { title, row1, row2, row3, row4, row5, dimension }) { Style(l); Add(l); }
            for (int i = 0; i < notes.Length; i++) { notes[i] = new Label(); Style(notes[i]); Add(notes[i]); }
            for (int i = 0; i < calc.Length; i++) { calc[i] = new Label(); Style(calc[i]); Add(calc[i]); }
            for (int i = 0; i < dg.Length; i++) { dg[i] = new Label(); Style(dg[i]); Add(dg[i]); dg[i].style.display = DisplayStyle.None; }
            title.text = "MOVEMENT No. 1   ·   INTERLOCK";
            row1.text = "Z1 = " + RimTeeth + "    m = " + Module.ToString("0.00") + " mm    d1 = " + (Module * RimTeeth).ToString("0.0") + " mm";
            row2.text = "i = " + (RimTeeth / (float)SatTeeth[0]).ToString("0.00") + " / " + (RimTeeth / (float)SatTeeth[1]).ToString("0.00") + "     α = 20°";
            row5.text = "ESC " + EscapeHz.ToString("0.0") + " Hz  (Z = " + EscapeTeeth + ")    BAL " + BalanceHz.ToString("0.00") + " Hz";
            dimension.text = "d1 = " + (Module * RimTeeth).ToString("0.0");
            notes[0].text = "fm / fn"; notes[1].text = "DLF"; notes[2].text = "0.5"; notes[3].text = "1.0"; notes[4].text = "TVMS and single pair, pinion angle 0-31.2°  (cf. Fig. 9)"; notes[5].text = "SPEED SWEEP";
            notes[6].text = "A"; notes[7].text = "B"; notes[8].text = "P"; notes[9].text = "line of action   α = 20°";
            notes[10].text = "TOOTH AS A CANTILEVER   (Yang et al. 2018, Fig. 5)"; notes[11].text = "F"; notes[12].text = "d"; notes[13].text = "2h"; notes[14].text = "";
            formulaSweep = FormulaImage("UI/Formulas/f_sweep"); formulaBeam = FormulaImage("UI/Formulas/f_cantilever");
        }

        static void Style(Label l)
        {
            l.pickingMode = PickingMode.Ignore; l.enableRichText = false; l.style.position = Position.Absolute; l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden; l.style.textOverflow = TextOverflow.Ellipsis;
            l.style.unityTextAlign = TextAnchor.MiddleLeft; l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0; l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            var font = RailwayRenaissance.UI.Tablet.TabletFonts.Ui(); if (font != null) l.style.unityFontDefinition = new FontDefinition { font = font };
        }

        /// <summary>Colour (the cover's accent), strength 0..1, the big wheel's angle in degrees, its speed in turns per second, and the stage clock in seconds.</summary>
        public void Drive(Color accent, float amount, float degrees, float turnsPerSecond, float seconds, float bassLevel = .15f, bool still = false, bool creep = true)
        {
            // Folia's clockwork regulator: the low band, smoothed (rate .12 a frame at 60 Hz), speeds the balance up and widens its swing; paused, the phase freezes.
            float dt = Mathf.Clamp(seconds - clock, 0f, .1f);
            swayPhase += dt * Mathf.PI * 2f / 11f; kick = Mathf.Lerp(kick, Mathf.Clamp((turnsPerSecond - 1.5f / 360f) * .5f, -.05f, .05f), 1f - Mathf.Exp(-dt * 8f));
            bass += (Mathf.Clamp01(bassLevel) - bass) * Mathf.Min(.24f, 1f - Mathf.Exp(-dt * 60f * .12f));
            // The console's output speed has a curve of its own: it swells and eases off (about a 14 s period) and runs faster on bass, between 5 and 40 lines of the solver a second.
            // a cycle of about 9 s: the solver runs at a swelling pace, hangs on one job for a couple of seconds (a spinner on the last row), then dumps what it has queued in a burst
            float phase9 = Mathf.Repeat(seconds, 9f) / 9f, rate = 5f + 22f * Mathf.SmoothStep(0f, 1f, .5f + .5f * Mathf.Sin(seconds * .45f)) + 13f * bass;
            consoleStalled = phase9 >= .52f && phase9 < .78f;
            if (consoleStalled) rate = 0f; else if (phase9 >= .78f && phase9 < .84f) rate = 120f;
            if (!still) consoleClock += dt * rate;
            // one chain of cause: the escapement beats (a little faster on bass), each beat lets the wheel advance one small step, and the balance swings once per two beats, locked to them
            if (!still) { escClock += dt * EscapeHz * (.75f + bass * .7f); pendulumPhase += dt * Mathf.PI * 2f * PendulumHz * (.9f + bass * .35f); }
            balancePhase = Mathf.PI * escClock;
            { float ph = Mathf.Repeat(seconds, 96f); themeMix = Ease((ph - 52f) / 4f) - Ease((ph - 92f) / 4f); }
            line = Color.Lerp(accent, Color.white, .15f); strength = amount; float ek = Mathf.Floor(escClock); angle = degrees / 360f + (creep ? (ek + Ease((escClock - ek) / .22f)) * (.75f / 360f) : 0f); speed = turnsPerSecond; clock = seconds;
            {   // the sweep of running speed: about 2.5 speed points a second, then a pause, then again
                int per = GearPairPhysics.Points + 40; float cyc = seconds * 2.5f; int want = Mathf.Min(GearPairPhysics.Points, (int)cyc % per);
                if (want < phys.done) phys.Restart();
                int budget = 3; while (phys.done < want && budget-- > 0) phys.ComputeNext();
            }
            LayoutLabels(); MarkDirtyRepaint();
        }

        // ---- geometry shared by drawing and label placement (all from the element's size)
        struct Frame { public float W, H, R, hair; public Vector2 c, esc, bal, cam, pin; }
        bool Measure(out Frame f)
        {
            f = default; f.W = resolvedStyle.width; f.H = resolvedStyle.height;
            if (float.IsNaN(f.W) || float.IsNaN(f.H) || f.W < 120f || f.H < 120f) return false;
            f.R = f.H * .3588f; f.hair = Mathf.Max(1f, f.H * .78f / 520f);
            f.c = new Vector2(f.W * .02f, f.H * .5156f);
            f.esc = new Vector2(f.W * .60f, f.H * .17f); f.bal = new Vector2(f.W * .615f, f.H * .62f); f.cam = new Vector2(f.W * .52f, f.H * .085f); f.pin = new Vector2(f.W * .47f, f.H * .93f);
            return true;
        }


        // ---- the paper's pair on the sheet: the 19-tooth satellite (pinion) with the rim (wheel); line of action, and the pinion tooth as a cantilever (Fig. 5)
        struct Act { public bool ok; public Vector2 pinion, pitch, e, T1, T2, A, B; public float rb1, uP, uA, uB, pb, m, rs; }
        Act Action(in Frame f)
        {
            var s = default(Act); float a = Sat(0); int zs = SatTeeth[0]; s.rs = f.R * zs / RimTeeth; s.m = 2f * f.R / RimTeeth; s.pinion = Polar(f.c, f.R + s.rs, a);
            float k = s.m / (float)GearPairPhysics.Module;                              // metres to pixels
            s.pitch = Polar(f.c, f.R, a); var tangent = Rot(Polar(Vector2.zero, 1f, a), .25f);        // the way the rim's pitch point moves
            s.e = Rot(tangent, PressureAngle / (2f * Mathf.PI));                          // the line of action, from the pinion's base circle to the wheel's
            s.rb1 = (float)phys.rb1 * k; s.uP = s.rs * Mathf.Sin(PressureAngle); s.uA = (float)phys.uA * k; s.uB = (float)phys.uB * k; s.pb = (float)phys.pb * k;
            s.T1 = s.pitch - s.e * s.uP; s.T2 = s.pitch + s.e * (f.R * Mathf.Sin(PressureAngle)); s.A = s.T1 + s.e * s.uA; s.B = s.T1 + s.e * s.uB; s.ok = true;
            return s;
        }

        /// <summary>Distance along the line of action (pixels from T1) of the pair that has just come into contact; the rim's gap is on the line of centres when it passes the pitch point.</summary>
        float ContactU(in Act s)
        {
            float w = Mathf.Repeat((angle - Sat(0)) * RimTeeth, 1f) - .5f, best = float.MaxValue;
            for (int j = -2; j <= 2; j++) { float u = s.uP + (w + j) * s.pb; if (u >= s.uA - 1e-3f && u <= s.uB + 1e-3f && u < best) best = u; }
            return best == float.MaxValue ? s.uP : best;
        }

        const float ToothRb = GearPairPhysics.Z1 * .5f * .9396926f, ToothRa = GearPairPhysics.Z1 * .5f + 1f;          // in modules
        static float ToothGam(float r) => Mathf.PI / (2f * GearPairPhysics.Z1) + InvFn(PressureAngle) - InvFn(Mathf.Acos(Mathf.Min(1f, ToothRb / r)));
        /// <summary>A point of the pinion tooth's right flank at radius r (modules): x the half width, y the height above the base circle.</summary>
        static Vector2 ToothPt(float r) { float g = ToothGam(r); return new Vector2(r * Mathf.Sin(g), r * Mathf.Cos(g) - ToothRb * Mathf.Cos(ToothGam(ToothRb))); }

        struct Beam { public bool ok; public Vector2 root, contact, inward; public float ts, ri, kPair, x0, y0, w, h; }
        Beam BeamFigure(in Frame f)
        {
            var b = default(Beam); var s = Action(f); b.x0 = f.W * ColX; b.y0 = f.H * .775f; b.w = f.W * ColW; b.h = f.H * .19f;
            if (!s.ok) return b;
            b.ts = b.h * .36f / ToothPt(ToothRa).y; b.root = new Vector2(b.x0 + b.w * .24f, b.y0 + b.h * .86f);
            float k = s.m / (float)GearPairPhysics.Module, x = s.uP + ((angle - Sat(0)) * RimTeeth - .5f) * s.pb, span = s.uB - s.uA, uPx = s.uA + Mathf.Repeat(x - s.uA, span), u = uPx / k;      // u in metres along the line from T1
            b.ri = Mathf.Clamp((float)(System.Math.Sqrt(phys.rb1 * phys.rb1 + (double)u * u) / GearPairPhysics.Module), ToothRb + .02f, ToothRa);
            var pt = ToothPt(b.ri); b.contact = b.root + new Vector2(pt.x * b.ts, -pt.y * b.ts);
            var lo = ToothPt(Mathf.Max(ToothRb + .01f, b.ri - .05f)); var hi = ToothPt(Mathf.Min(ToothRa, b.ri + .05f)); var tan = (hi - lo).normalized;
            var normal = new Vector2(tan.y, -tan.x);                                   // in (x right, y up): perpendicular to the flank
            if (normal.x > 0f) normal = -normal;                                        // pointing into the tooth, from the right flank
            b.inward = new Vector2(normal.x, -normal.y).normalized;                    // to screen (y down)
            float fr = Mathf.Clamp01((uPx - s.uA) / (s.uB - s.uA)); b.kPair = (float)phys.pairK[Mathf.Clamp(Mathf.RoundToInt(fr * (phys.pairK.Length - 1)), 0, phys.pairK.Length - 1)];
            b.ok = true; return b;
        }

        // Formulas are set in LaTeX (Computer Modern, from tools/compile) and shown as pictures tinted with the sheet's line colour.
        readonly VisualElement formulaSweep, formulaBeam;
        VisualElement FormulaImage(string resource)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore }; var tex = Resources.Load<Texture2D>(resource);
            e.style.position = Position.Absolute; e.style.left = 0; e.style.top = 0; e.style.display = DisplayStyle.None;
            if (tex != null) { e.style.backgroundImage = Background.FromTexture2D(tex); e.userData = tex; }
            Add(e); return e;
        }
        void PlaceFormula(VisualElement e, Vector2 at, float height, float alpha)
        {
            if (!(e.userData is Texture2D tex)) { e.style.display = DisplayStyle.None; return; }
            e.style.display = DisplayStyle.Flex; e.style.height = height; e.style.width = height * tex.width / tex.height;
            e.style.left = at.x; e.style.top = at.y - height * .5f; e.style.unityBackgroundImageTintColor = new Color(line.r, line.g, line.b, alpha * strength * fadeNow);
        }

        // Text width per pixel of font size, measured once per text: labels shrink to fit their panel instead of running out of it.
        readonly Dictionary<Label, KeyValuePair<string, float>> textWidth = new Dictionary<Label, KeyValuePair<string, float>>();
        const float MinFit = .62f;      // never smaller than this share of the asked size; past it the end is cut off with an ellipsis

        float FitWidth(Label l, float fontSize, float width)
        {
            string text = l.text; if (string.IsNullOrEmpty(text) || width <= 1f) return fontSize;
            if (!textWidth.TryGetValue(l, out var known) || known.Key != text)
            {
                float reference = l.resolvedStyle.fontSize; if (float.IsNaN(reference) || reference < 1f) return fontSize;     // not laid out yet: next frame
                var size = l.MeasureTextSize(text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                if (float.IsNaN(size.x) || size.x <= 0f) return fontSize;
                known = new KeyValuePair<string, float>(text, size.x / reference); textWidth[l] = known;
            }
            float needed = known.Value * fontSize;
            return needed <= width ? fontSize : fontSize * Mathf.Max(MinFit, width / needed);
        }

        void Place(Label l, Vector2 at, float fontSize, float alpha, float width, TextAnchor align = TextAnchor.MiddleLeft)
        {
            fontSize = FitWidth(l, fontSize, width);
            l.style.display = DisplayStyle.Flex; l.style.unityTextAlign = align;
            l.style.fontSize = fontSize; l.style.width = width; l.style.height = fontSize * 1.4f;
            l.style.left = align == TextAnchor.MiddleCenter ? at.x - width * .5f : at.x; l.style.top = at.y - fontSize * .7f;
            l.style.color = new Color(line.r, line.g, line.b, alpha * strength * fadeNow);
        }

        /// <summary>Places the figures and the title block. Done here, not while painting, because changing a style inside a repaint would queue another repaint.</summary>
        void LayoutLabels()
        {
            if (!Measure(out var f)) return;
            float fs = Mathf.Max(11f, f.H * .0187f);
            for (int i = 0; i < 12; i++) Place(scale[i], Polar(f.c, f.R * 1.30f, i / 12f), fs * .85f, .75f, 40f, TextAnchor.MiddleCenter);
            // Title block, lower left: a drawn frame with rows of figures.
            float bw = Mathf.Min(f.W * .30f, fs * 27f), bx = f.W * .985f - bw, by = f.H * .76f, pad = fs * .6f;
            if (!Busy || !ShowTitleBlock) { foreach (var l in new[] { title, row1, row2, row3, row4, row5 }) l.style.display = DisplayStyle.None; } else {
            Place(title, new Vector2(bx + pad, by + fs * .95f), fs * 1.1f, .95f, bw);
            Place(row1, new Vector2(bx + pad, by + fs * 2.6f), fs, .8f, bw);
            Place(row2, new Vector2(bx + pad, by + fs * 3.9f), fs, .8f, bw);
            float turn = (angle % 1f + 1f) % 1f;
            var r3 = "θ = " + (turn * 360f).ToString("000.0") + "°     ω = " + (speed * 2f * Mathf.PI).ToString("0.000") + " rad/s"; if (row3.text != r3) row3.text = r3;
            Place(row3, new Vector2(bx + pad, by + fs * 5.2f), fs, .95f, bw);
            var r4 = "BEAT " + Mathf.FloorToInt(clock * EscapeHz).ToString("00000") + "    t = " + clock.ToString("0.00") + " s"; if (row4.text != r4) row4.text = r4;
            Place(row4, new Vector2(bx + pad, by + fs * 6.5f), fs, .95f, bw);
            Place(row5, new Vector2(bx + pad, by + fs * 7.8f), fs, .8f, bw);
            }
            // The solver console, top right: a command line that keeps running (a new line about five times a second).
            ConsoleMetrics(f, out float cs, out float py); float rowH = cs * 1.3f, px = f.W * ColX;
            int tick = Mathf.FloorToInt(consoleClock);
            if (calcTick < 0 || tick < calcTick) calcTick = tick - 1;
            for (int n = 0; calcTick < tick && n < 8; n++) { calcTick++; RefreshCalc(calcTick); }
            if (calcTick < tick) calcTick = tick;
            ShowLog();
            for (int i = 0; i < calc.Length; i++) Place(calc[i], new Vector2(px + cs * .8f, py + cs * 1.0f + i * rowH), cs, i == 0 ? .95f : .3f + .65f * i / (calc.Length - 1f), f.W * ColW - cs * 1.6f);
            {   // the caret follows the end of the last row's text, as in a code editor: as tall as the row, one pixel or two wide
                var last = calc[calc.Length - 1]; var size = last.MeasureTextSize(last.text ?? "", 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                float lx = px + cs * .8f + (float.IsNaN(size.x) ? 0f : size.x) + cs * .12f, ly = py + cs * 1.0f + (calc.Length - 1) * rowH;
                caretAt = new Vector2(lx, ly); caretH = cs * 1.15f;
            }
            // The two panels, bottom right: dynamic load factor against mesh speed (the sweep), and the mesh stiffness over one mesh period.
            float ns = fs * .85f, qx = f.W * ColX, qw = f.W * ColW, qy = f.H * .415f, qh = f.H * .165f;
            fadeNow = 1f - themeMix;
            Place(notes[5], new Vector2(qx, qy - fs * 1.1f), ns, .7f, qw);
            PlaceFormula(formulaSweep, new Vector2(qx + ns * 7.6f, qy - fs * 1.1f), ns * 2.1f, .85f);
            Place(notes[0], new Vector2(qx + qw, qy + qh + fs * .75f), ns, .6f, qw, TextAnchor.MiddleRight);
            Place(notes[1], new Vector2(qx, qy + qh + fs * .75f), ns, .6f, 60f);
            Place(notes[2], new Vector2(qx + qw * (.5f - .15f) / 1.2f, qy + qh + fs * .75f), ns, .5f, 60f, TextAnchor.MiddleCenter);
            Place(notes[3], new Vector2(qx + qw * (1f - .15f) / 1.2f, qy + qh + fs * .75f), ns, .5f, 60f, TextAnchor.MiddleCenter);
            Place(notes[4], new Vector2(qx, qy + qh + f.H * .04f + f.H * .085f + fs * .6f), ns, .6f, qw);
            fadeNow = 1f; Place(dimension, new Vector2(f.c.x + f.R * .12f, f.c.y + f.R * 1.30f - fs * 1.0f), ns, .7f, 110f, TextAnchor.MiddleCenter);
            fadeNow = 1f - themeMix;
            {   // the line of action on the sheet, and the cantilever figure
                foreach (int k in new[] { 6, 7, 8, 9 }) notes[k].style.display = DisplayStyle.None;
                var bm = BeamFigure(f); foreach (int k in new[] { 10, 11, 12, 13, 14, 15 }) notes[k].style.display = bm.ok ? DisplayStyle.Flex : DisplayStyle.None;
                if (!bm.ok) formulaBeam.style.display = DisplayStyle.None;
                if (bm.ok)
                {
                    Place(notes[10], new Vector2(bm.x0, bm.y0 - ns * .2f), ns, .7f, bm.w);
                    Place(notes[11], bm.contact - bm.inward * bm.ts * 2.3f, ns, .9f, 20f, TextAnchor.MiddleCenter);
                    Place(notes[12], new Vector2(bm.root.x + ToothPt(ToothRa).x * bm.ts + bm.ts * 2.6f, (bm.root.y + bm.contact.y) * .5f), ns, .8f, 20f, TextAnchor.MiddleCenter);
                    Place(notes[13], new Vector2(bm.root.x - ToothPt(bm.ri).x * bm.ts - bm.ts * .9f, bm.contact.y - ns * .9f), ns, .8f, 40f, TextAnchor.MiddleCenter);
                    formulaBeam.style.display = DisplayStyle.None;
                    {   // a line of thought in place of the formula: one every 12 s, fading in and out
                        int qi = Mathf.FloorToInt((float)(clock / 12.0)); float qf = Mathf.Repeat((float)(clock / 12.0), 1f);
                        string qt = Thought(qi * 3 + 1); if (notes[14].text != qt) notes[14].text = qt;
                        Place(notes[14], new Vector2(bm.x0 + bm.w * .02f, bm.y0 + bm.h * .22f), ns * .95f, .8f * Mathf.Min(Mathf.SmoothStep(0, 1, qf * 8f), Mathf.SmoothStep(0, 1, (1f - qf) * 8f)), bm.w * .5f);
                    }
                    var live = "k=" + (bm.kPair * 1e-9f).ToString("0.00") + "GN/m  ri=" + (bm.ri * (float)(GearPairPhysics.Module * 1000.0)).ToString("0.0") + "mm";
                    if (notes[15].text != live) notes[15].text = live;
                    Place(notes[15], new Vector2(bm.x0 + bm.w * .60f, bm.y0 + bm.h * .90f), ns * .95f, .95f, bm.w * .40f);
                }
            }
            fadeNow = 1f; LayoutDiagram(f, fs, ns);
        }

                void Log(string line) { log.Add("[" + clock.ToString("000.0") + "] " + line); if (log.Count > 24) log.RemoveAt(0); }

        /// <summary>One more line of the solver's output; every number is read from GearPairPhysics (the potential-energy mesh stiffness and the speed sweep).</summary>
        void RefreshCalc(int tick)
        {
            if (phys.done < lastDone) { lastDone = 0; Log("$ sweep restart"); }
            if (phys.done != lastDone && themeMix <= .5f)
            {
                lastDone = phys.done; int i = phys.done - 1;
                if (i >= 0)
                {
                    Log("$ sweep  n1=" + phys.SpeedRpm(phys.omega[i]).ToString("00000") + " rpm  fm=" + (phys.MeshHz(phys.omega[i]) / 1000.0).ToString("0.000") + " kHz  W=" + phys.omega[i].ToString("0.000"));
                    Log("> DLF=" + phys.dlf[i].ToString("0.000") + "  xpp=" + phys.ppUm[i].ToString("0.00") + " um  lost=" + phys.lostPct[i].ToString("0.0") + " %");
                    if (phys.lostPct[i] > .5) Log("! contact loss, " + phys.impactsLast + " flank changes");
                }
                return;
            }
            lastDone = phys.done;
            if (tick % 3 != 0) return;
            if (jobQueue.Count == 0) BuildJob(jobNo++);
            Log(jobQueue.Dequeue());
        }

        // ---- the console's script: a run is a job, and every job is a short story of its own (a command, the set-up, a progress bar, results taken from the model, now and then a line
        // of thought), so a three-minute song does not hear the same ten lines again. Jobs vary with their number; nothing here is random, so a re-export gives the same console.
        readonly Queue<string> jobQueue = new Queue<string>(); int jobNo;
        static readonly string[] Thoughts =
        {
            "No man steps in the same river twice.", "Time is a river of passing events.", "The clock does not make time, it keeps count.", "Each tooth carries a little of the whole.",
            "The hour is made of small turns.", "A train is late only to those who wait.", "Every journey is a sum of small steps.", "Rust is only time made visible.",
            "Order is the shape time takes.", "Slow is smooth, smooth is fast.", "We are what we repeatedly do.", "What turns together, arrives together.",
            "逝者如斯夫，不舍昼夜。", "The rails remember every train.", "一寸光阴一寸金。", "Time held in the hand is a gear."
        };
        static string Thought(int j) => Thoughts[j % Thoughts.Length];
        void BuildJob(int j)
        {
            if (themeMix > .5f) { BuildDispatch(j); return; }
            string[] flags = { "--damping=0.05", "--torque=100Nm", "--backlash=40um", "--speed=22k-29k", "--fillet=on", "--E=206.8GPa" };
            var q = jobQueue; double peak = 0; int at = 0; for (int i = 0; i < phys.done; i++) if (phys.dlf[i] > peak) { peak = phys.dlf[i]; at = i; }
            q.Enqueue("$ ./gearsolve --Z1=" + GearPairPhysics.Z1 + " --Z2=" + GearPairPhysics.Z2 + " " + flags[j % flags.Length]);
            q.Enqueue("  load  nu=0.30  b=16mm  m=4.0mm");
            for (int k = 1; k <= 3; k++) { int pct = k * 33 + (k == 3 ? 1 : 0); int fill = pct * 12 / 100; q.Enqueue("  " + (j % 2 == 0 ? "mesh" : "fillet") + " [" + new string('#', fill) + new string('-', 12 - fill) + "] " + pct.ToString("00") + "%"); }
            q.Enqueue("OK  table " + GearPairPhysics.Points + " pts  eps=" + phys.contactRatio.ToString("0.00"));
            switch (j % 4)
            {
                case 0: q.Enqueue("> TVMS mean=" + (phys.kMean / 1e9).ToString("0.000") + " [" + (phys.kMin / 1e9).ToString("0.000") + "," + (phys.kMax / 1e9).ToString("0.000") + "] GN/m"); break;
                case 1: q.Enqueue("> fn=" + phys.fn.ToString("0") + " Hz  me=" + phys.me.ToString("0.000") + " kg"); break;
                case 2: q.Enqueue("> pb=" + (phys.pb * 1000).ToString("0.00") + " mm  span=" + ((phys.uB - phys.uA) / phys.rb1 * 180.0 / System.Math.PI).ToString("0.0") + " deg"); break;
                default: q.Enqueue("> static dm=" + (phys.deltaM * 1e6).ToString("0.00") + " um"); break;
            }
            if (phys.done > 0) q.Enqueue("> peak DLF=" + peak.ToString("0.00") + " at fm/fn=" + (phys.omega[at] * .5).ToString("0.00"));
            if (j % 2 == 1) q.Enqueue("# " + Thought(j / 2));
            q.Enqueue("  wheel th=" + (((angle % 1f) + 1f) % 1f * 360f).ToString("000.0") + " deg  t=" + clock.ToString("000.0") + " s");
            q.Enqueue(j % 3 == 2 ? "! contact loss near resonance, flank change" : "  idle");
        }

        void ShowLog()
        {
            calc[0].text = themeMix > .5f ? "dispatch 2.1  line RR-01  5 stations  4 blocks" : "gearsolve 3.0  Z1=" + GearPairPhysics.Z1 + " Z2=" + GearPairPhysics.Z2 + " m=4.0 b=16";
            bool cursor = Mathf.Repeat(clock / 1.06f, 1f) < .55f; caretOn = false;      // a code editor's caret: thin, blinking about every half second
            for (int i = 1; i < calc.Length; i++)
            {
                int at = log.Count - (calc.Length - i); string text = at >= 0 && at < log.Count ? log[at] : "";
                if (i == calc.Length - 1)
                {
                    if (consoleStalled) text = (themeMix > .5f ? "$ rebuilding timetable  " : "$ solving mesh stiffness table  ") + "|/-\\"[(int)(clock * 8f) % 4] + "  " + Mathf.FloorToInt(Mathf.Repeat((float)clock, 9f) * 10f % 100f).ToString("00") + " %";
                    else caretOn = cursor;
                }
                if (calc[i].text != text) calc[i].text = text;
            }
        }

        // ---- primitives
        static void Circle(Painter2D p, Vector2 c, float r, Color col, float width)
        {
            p.strokeColor = col; p.lineWidth = width;
            p.BeginPath(); p.Arc(c, r, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
        }

        static void Disc(Painter2D p, Vector2 c, float r, Color col)
        {
            p.fillColor = col; p.BeginPath(); p.Arc(c, r, Angle.Degrees(0), Angle.Degrees(360)); p.ClosePath(); p.Fill();
        }

        static void Star(Painter2D p, Vector2 c, float r, float phase, Color col, float width)
        {
            var pts = new List<Vector2>(); for (int i = 0; i < 10; i++) pts.Add(Polar(c, i % 2 == 0 ? r : r * .42f, phase + i / 10f));
            Poly(p, pts, true, col, width);
        }

        static void ArcLine(Painter2D p, Vector2 c, float r, float fromTurns, float toTurns, Color col, float width)
        {
            p.strokeColor = col; p.lineWidth = width;
            p.BeginPath(); p.Arc(c, r, Angle.Degrees(fromTurns * 360f), Angle.Degrees(toTurns * 360f)); p.Stroke();
        }

        /// <summary>A dash-dot construction circle: long dash, gap, dot, gap.</summary>
        static void DashDot(Painter2D p, Vector2 c, float r, Color col, float width, int cycles)
        {
            float step = 360f / cycles; p.strokeColor = col; p.lineWidth = width;
            for (int i = 0; i < cycles; i++)
            {
                float a = i * step;
                float dl = .55f; p.BeginPath(); p.Arc(c, r, Angle.Degrees(a), Angle.Degrees(a + step * dl)); p.Stroke();
                p.BeginPath(); p.Arc(c, r, Angle.Degrees(a + step * .7f), Angle.Degrees(a + step * .76f)); p.Stroke();
            }
        }

        static void Segment(Painter2D p, Vector2 a, Vector2 b, Color col, float width)
        {
            p.strokeColor = col; p.lineWidth = width;
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
        }

        static void Poly(Painter2D p, IList<Vector2> pts, bool closed, Color col, float width)
        {
            if (pts.Count < 2) return;
            p.strokeColor = col; p.lineWidth = width;
            p.BeginPath(); p.MoveTo(pts[0]); for (int i = 1; i < pts.Count; i++) p.LineTo(pts[i]); if (closed) p.ClosePath(); p.Stroke();
        }

        static Vector2 Polar(Vector2 c, float r, float turns) { float a = turns * Mathf.PI * 2f; return c + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); }
        static Vector2 Rot(Vector2 v, float turns) { float a = turns * Mathf.PI * 2f, cs = Mathf.Cos(a), sn = Mathf.Sin(a); return new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs); }

        static void Arrow(Painter2D p, Vector2 tip, Vector2 direction, float size, Color col)
        {
            var d = direction.normalized; var n = new Vector2(-d.y, d.x);
            p.fillColor = col;
            p.BeginPath(); p.MoveTo(tip); p.LineTo(tip - d * size + n * size * .28f); p.LineTo(tip - d * size - n * size * .28f); p.ClosePath(); p.Fill();
        }

        static void Mark(Painter2D p, Vector2 at, float arm, Color col, float width)
        {
            Segment(p, at + new Vector2(-arm, 0), at + new Vector2(arm, 0), col, width);
            Segment(p, at + new Vector2(0, -arm), at + new Vector2(0, arm), col, width);
            Circle(p, at, arm * .28f, col, width);
        }

        /// <summary>
        /// Gear outline with involute-like flanks (three points a side), a flat tip and a root. The tooth CENTRE is at phase + (i + .5) / teeth,
        /// which the meshing maths relies on. inward = internal ring gear (teeth point to the centre).
        /// </summary>
        static void Gear(Painter2D p, Vector2 c, float root, float tip, int teeth, float phase, Color col, float width, bool inward = false, float wild = 0f, float jitter = 0f)
        {
            p.strokeColor = col; p.lineWidth = width;
            p.BeginPath();
            float step = 1f / teeth, rb = inward ? tip : root, rtBase = inward ? root : tip;
            for (int i = 0; i < teeth; i++)
            {
                float mid = phase + (i + .5f) * step + (Hash(i * 5.9f + root * 1.3f) - .5f) * jitter * step;
                float hh = 1f + wild * (Hash(i * 1.37f + root) - .5f) * .9f, ww = 1f + wild * (Hash(i * 2.11f + root * .7f) - .5f) * .55f;      // teeth are not all alike
                float rt = rtBase; if (true) rt = rb + (rtBase - rb) * hh;
                var a = Polar(c, rb, mid - .5f * step); var a2 = Polar(c, Mathf.Lerp(rb, rt, .18f), mid - .40f * ww * step); var a3 = Polar(c, Mathf.Lerp(rb, rt, .6f), mid - .27f * ww * step); var b = Polar(c, rt, mid - .16f * ww * step);
                var d = Polar(c, rt, mid + .16f * ww * step); var e3 = Polar(c, Mathf.Lerp(rb, rt, .6f), mid + .27f * ww * step); var e2 = Polar(c, Mathf.Lerp(rb, rt, .18f), mid + .40f * ww * step); var f = Polar(c, rb, mid + .5f * step);
                if (i == 0) p.MoveTo(a); else p.LineTo(a);
                p.LineTo(a2); p.LineTo(a3); p.LineTo(b); p.LineTo(d); p.LineTo(e3); p.LineTo(e2); p.LineTo(f);
            }
            p.ClosePath(); p.Stroke();
        }

        // ---- involute gears. Tooth i is centred at (phase + i / Z) turns; half tooth angle at radius r is pi/(2Z) + inv(alpha) - inv(alpha_r), a little thinner for backlash.
        // Meshing: a gear B at direction a from gear A turns so that A's tooth at the contact point meets a gap of B: see MeshPhase. Checked numerically: no overlap of
        // the two outlines at any rotation (tools/compile/gear_mesh_check.py).
        const float PressureAngle = 20f * Mathf.Deg2Rad;
        static float InvFn(float a) => Mathf.Tan(a) - a;

        static float MeshPhase(float phaseA, int zA, float a, int zB) => a + .5f - (.5f - (a - phaseA) * zA) / zB;

        static void Involute(Painter2D p, Vector2 c, int z, float mod, float phase, Color col, float width)
        {
            float rp = z * mod * .5f, rb = rp * Mathf.Cos(PressureAngle), ra = rp + mod, rf = rp - 1.25f * mod, rs = Mathf.Max(rb, rf);
            float half0 = Mathf.PI / (2f * z) - .04f * mod / (2f * rp);
            float Gam(float r) => Mathf.Max(.004f, half0 + InvFn(PressureAngle) - InvFn(Mathf.Acos(Mathf.Min(1f, rb / r))));
            int n = z > 60 ? 3 : 6; float tau = 1f / z, gRoot = Gam(rs);
            p.strokeColor = col; p.lineWidth = width; p.BeginPath(); bool first = true;
            void Pt(float r, float turns) { var q = Polar(c, r, turns); if (first) { p.MoveTo(q); first = false; } else p.LineTo(q); }
            for (int i = 0; i < z; i++)
            {
                float centre = phase + i * tau, k2 = 1f / (2f * Mathf.PI);
                Pt(rf, centre - gRoot * k2); if (rf < rb) Pt(rs, centre - gRoot * k2);
                for (int k = 1; k <= n; k++) { float r = Mathf.Lerp(rs, ra, k / (float)n); Pt(r, centre - Gam(r) * k2); }
                Pt(ra, centre);
                for (int k = n; k >= 1; k--) { float r = Mathf.Lerp(rs, ra, k / (float)n); Pt(r, centre + Gam(r) * k2); }
                if (rf < rb) Pt(rs, centre + gRoot * k2);
                Pt(rf, centre + gRoot * k2); Pt(rf, centre + tau * .5f);
            }
            p.ClosePath(); p.Stroke();
        }

        // ======== the second theme of the right-hand column: a train diagram (a Marey chart). Time runs across (one second of the song is one minute on the clock), stations down; a train is a line,
        // a stop is a level stretch, an express is a steep one; the vertical line is now. Nothing is random: trains come from the clock alone.
        static readonly string[] StationNames = { "雾峰", "站台", "桥口", "山口", "海线" };
        const float DiagWindow = 48f, DiagNow = .70f, DiagGutter = .13f;
        static bool TrainExpress(int k, bool down) => Hash(k * 2 + (down ? 0 : 1) + .37f) > .55f;
        static List<Vector2> TrainPath(int k, bool down)
        {
            float t0 = k * 8f + (down ? 0f : 4f); var pts = new List<Vector2>();
            if (TrainExpress(k, down)) { pts.Add(new Vector2(t0, 0)); pts.Add(new Vector2(t0 + 16f, 4)); }
            else for (int i = 0; i <= 4; i++) { float ta = t0 + i * 7f; pts.Add(new Vector2(ta, i)); if (i > 0 && i < 4) pts.Add(new Vector2(ta + 2f, i)); }
            if (!down) for (int i = 0; i < pts.Count; i++) pts[i] = new Vector2(pts[i].x, 4f - pts[i].y);
            return pts;
        }
        static bool ClipX(ref Vector2 a, ref Vector2 b, float x0, float x1)
        {
            if ((a.x < x0 && b.x < x0) || (a.x > x1 && b.x > x1)) return false;
            float dx = b.x - a.x; if (Mathf.Abs(dx) < 1e-4f) return true;
            var d = b - a; float ta = a.x < x0 ? (x0 - a.x) / dx : a.x > x1 ? (x1 - a.x) / dx : 0f, tb = b.x < x0 ? (x0 - a.x) / dx : b.x > x1 ? (x1 - a.x) / dx : 1f;
            var na = a + d * ta; b = a + d * tb; a = na; return true;
        }
        static string ClockText(float s) { int m = 360 + Mathf.FloorToInt(Mathf.Max(0f, s)); return (m / 60 % 24).ToString("00") + ":" + (m % 60).ToString("00"); }
        static int TrainNo(int k, bool down) => 2100 + ((k * 2 + (down ? 0 : 1)) % 900 + 900) % 900;

        /// <summary>
        /// The console's type size and top. The type has a floor of 11 px for legibility, but on a short stage (the tablet as a window in the 3D world) 13 rows at
        /// 11 px ran past the top of the panels below; the console now takes what room there is above them, and its rows get smaller instead.
        /// </summary>
        void ConsoleMetrics(in Frame f, out float cs, out float py)
        {
            float fs = Mathf.Max(11f, f.H * .0187f); py = f.H * .07f;
            float roomBottom = f.H * .415f - fs * 2.2f;                      // above the sweep panel's caption
            float rows = calc.Length * 1.3f + .9f;                          // the console's height in units of its type size
            cs = Mathf.Min(fs * .88f, Mathf.Max(6f, (roomBottom - py) / rows));
        }

        void DiagBox(in Frame f, out float bx, out float bw, out float by, out float bh) { bx = f.W * ColX; bw = f.W * ColW; by = f.H * .415f; bh = f.H * .285f; }

        void DrawDiagram(Painter2D p, in Frame F)
        {
            float hair = F.hair, thick = hair * 1.5f; DiagBox(F, out float bx, out float bw, out float by, out float bh);
            Color Oc(float a) => new Color(line.r, line.g, line.b, Mathf.Clamp01(a * strength * themeMix));
            Poly(p, new List<Vector2> { new Vector2(bx, by), new Vector2(bx + bw, by), new Vector2(bx + bw, by + bh), new Vector2(bx, by + bh) }, true, Oc(.18f), hair);
            float top = by + bh * .10f, bottom = by + bh * .90f; float SY(float st) => Mathf.Lerp(top, bottom, st / 4f);
            for (int i = 0; i < 5; i++) Segment(p, new Vector2(bx, SY(i)), new Vector2(bx + bw, SY(i)), Oc(.18f), hair);
            float cx0 = bx + bw * DiagGutter, cw = bw - bw * DiagGutter;
            float tl = clock - DiagWindow * DiagNow; float TX(float t) => cx0 + cw * (t - tl) / DiagWindow;
            Segment(p, new Vector2(cx0, by), new Vector2(cx0, by + bh), Oc(.3f), hair);
            for (float tt = Mathf.Ceil(tl / 4f) * 4f; tt < tl + DiagWindow; tt += 4f)
            {
                float x = TX(tt); bool major = Mathf.Repeat(tt, 16f) < .01f || Mathf.Repeat(tt, 16f) > 15.99f;
                if (major) Segment(p, new Vector2(x, by), new Vector2(x, by + bh), Oc(.07f), hair);
                Segment(p, new Vector2(x, by + bh), new Vector2(x, by + bh - bh * (major ? .05f : .025f)), Oc(major ? .45f : .25f), hair);
            }
            int k0 = Mathf.FloorToInt((tl - 30f) / 8f), k1 = Mathf.CeilToInt((tl + DiagWindow) / 8f);
            for (int k = k0; k <= k1; k++)
                for (int d = 0; d < 2; d++)
                {
                    bool down = d == 0, ex = TrainExpress(k, down); var path = TrainPath(k, down);
                    for (int i = 0; i + 1 < path.Count; i++)
                    {
                        var a = new Vector2(TX(path[i].x), SY(path[i].y)); var b = new Vector2(TX(path[i + 1].x), SY(path[i + 1].y));
                        if (ClipX(ref a, ref b, cx0, bx + bw)) Segment(p, a, b, Oc(ex ? .9f : .5f), ex ? thick : hair * 1.3f);
                    }
                    if (clock >= path[0].x && clock <= path[path.Count - 1].x)
                        for (int i = 0; i + 1 < path.Count; i++)
                            if (clock >= path[i].x && clock <= path[i + 1].x)
                            {
                                float u = Mathf.InverseLerp(path[i].x, path[i + 1].x, clock); float st = Mathf.Lerp(path[i].y, path[i + 1].y, u);
                                Disc(p, new Vector2(TX(clock), SY(st)), hair * 3.2f, Oc(.95f)); Circle(p, new Vector2(TX(clock), SY(st)), hair * 6f, Oc(.3f), hair); break;
                            }
                }
            float nx = TX(clock); Segment(p, new Vector2(nx, by), new Vector2(nx, by + bh), Oc(.6f), hair * 1.4f);
            Poly(p, new List<Vector2> { new Vector2(nx - hair * 4f, by), new Vector2(nx + hair * 4f, by), new Vector2(nx, by + hair * 7f) }, true, Oc(.8f), hair);
            // the departure board
            float dy = F.H * .765f, dh = F.H * .20f;
            Poly(p, new List<Vector2> { new Vector2(bx, dy), new Vector2(bx + bw, dy), new Vector2(bx + bw, dy + dh), new Vector2(bx, dy + dh) }, true, Oc(.18f), hair);
            Segment(p, new Vector2(bx, dy + dh * .17f), new Vector2(bx + bw, dy + dh * .17f), Oc(.3f), hair);
            Segment(p, new Vector2(bx, dy + dh * .80f), new Vector2(bx + bw, dy + dh * .80f), Oc(.14f), hair);
        }

        void LayoutDiagram(in Frame f, float fs, float ns)
        {
            if (themeMix < .004f) { foreach (var l in dg) l.style.display = DisplayStyle.None; return; }
            fadeNow = themeMix; DiagBox(f, out float bx, out float bw, out float by, out float bh);
            float top = by + bh * .10f, bottom = by + bh * .90f, tl = clock - DiagWindow * DiagNow;
            Place(dg[0], new Vector2(bx, by - ns * 1.1f), ns, .7f, bw); dg[0].text = "TRAIN DIAGRAM   RR-01   运行图";
            for (int i = 0; i < 5; i++) { dg[1 + i].text = StationNames[i]; Place(dg[1 + i], new Vector2(bx + ns * .4f, Mathf.Lerp(top, bottom, i / 4f)), ns * .9f, .7f, bw * DiagGutter); }
            Place(dg[6], new Vector2(bx + bw * DiagGutter, by + bh + ns * .9f), ns, .6f, 80f); dg[6].text = ClockText(tl);
            Place(dg[7], new Vector2(bx + bw * DiagGutter + (bw - bw * DiagGutter) * DiagNow, by + bh + ns * .9f), ns, .9f, 80f, TextAnchor.MiddleCenter); dg[7].text = ClockText(clock);
            Place(dg[8], new Vector2(bx + bw, by + bh + ns * .9f), ns, .6f, 80f, TextAnchor.MiddleRight); dg[8].text = ClockText(tl + DiagWindow);
            float dy = f.H * .765f, dh = f.H * .20f;
            Place(dg[9], new Vector2(bx + ns * .6f, dy + dh * .085f), ns * .95f, .8f, bw); dg[9].text = "DEPARTURES   发车";
            for (int i = 0; i < 4; i++)
            {
                int slot = Mathf.CeilToInt(clock / 4f) + i; bool down = slot % 2 == 0; int k = Mathf.FloorToInt(slot / 2f); bool ex = TrainExpress(k, down); float t = slot * 4f;
                string text = TrainNo(k, down) + "   " + (down ? "雾峰 → 海线" : "海线 → 雾峰") + "   " + (ex ? "EXP" : "LOC") + "   " + ClockText(t);
                if (dg[10 + i].text != text) dg[10 + i].text = text;
                Place(dg[10 + i], new Vector2(bx + ns * .6f, dy + dh * (.28f + .135f * i)), ns, i == 0 ? .95f : .82f - .1f * i, bw - ns);
            }
            int qi = Mathf.FloorToInt(clock / 12f); float qf = Mathf.Repeat(clock / 12f, 1f);
            string qt = Thought(qi * 3 + 2); if (dg[14].text != qt) dg[14].text = qt;
            Place(dg[14], new Vector2(bx + ns * .6f, dy + dh * .905f), ns * .95f, .8f * Mathf.Min(Mathf.SmoothStep(0, 1, qf * 8f), Mathf.SmoothStep(0, 1, (1f - qf) * 8f)), bw - ns);
            fadeNow = 1f;
        }

        void BuildDispatch(int j)
        {
            var q = jobQueue; string[] flags = { "--headway=8min", "--dwell=2min", "--speed=120km/h", "--signal=block", "--express=on", "--slack=30s" };
            int trains = 6 + j % 5;
            q.Enqueue("$ ./dispatch --line=RR-01 " + flags[j % flags.Length]);
            q.Enqueue("  load  stations=5  trains=" + trains + "  blocks=4");
            for (int k = 1; k <= 3; k++) { int pct = k * 33 + (k == 3 ? 1 : 0); int fill = pct * 12 / 100; q.Enqueue("  " + (j % 2 == 0 ? "route" : "slot") + " [" + new string('#', fill) + new string('-', 12 - fill) + "] " + pct.ToString("00") + "%"); }
            q.Enqueue("OK  timetable " + trains * 5 + " slots  conflicts=0");
            switch (j % 4)
            {
                case 0: q.Enqueue("> headway mean=8.0 min  var=0.0"); break;
                case 1: q.Enqueue("> dwell 2.0 min  turn 4.0 min"); break;
                case 2: q.Enqueue("> express passes local at st." + (1 + j % 3)); break;
                default: q.Enqueue("> slack " + (20 + j * 7 % 40) + " s per block"); break;
            }
            q.Enqueue("> next dep " + ClockText(clock + 4f) + "  train " + (2100 + (j * 13) % 90));
            if (j % 2 == 1) q.Enqueue("# " + Thought(j / 2 + 5));
            q.Enqueue("  clock " + ClockText(clock) + "  t=" + clock.ToString("000.0") + " s");
            q.Enqueue(j % 3 == 2 ? "! signal hold, block 04 occupied" : "  idle");
        }

        static float Hash(float k) { float x = Mathf.Sin(k * 12.9898f) * 43758.5453f; return x - Mathf.Floor(x); }

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void Draw(MeshGenerationContext ctx)
        {
            if (!Measure(out var F)) return;
            var p = ctx.painter2D; float R = F.R, hair = F.hair, thick = hair * 1.5f, bold = hair * 2.2f;
            float quiet = 1f;
            Color Of(float alpha) => new Color(line.r, line.g, line.b, Mathf.Clamp01(alpha * strength * quiet));
            var c = F.c; float theta = angle;

            // ======== the big wheel inside its protractor (on a dark disc so it stands out from the backdrop)
            {   // the two panels of the model, drawn from GearPairPhysics
                quiet = 1f - themeMix;
                float px0 = F.W * ColX, pw0 = F.W * ColW, py0 = F.H * .415f, ph0 = F.H * .165f;
                float XOf(double w) => px0 + pw0 * (float)((w - GearPairPhysics.OmegaFrom) / (GearPairPhysics.OmegaTo - GearPairPhysics.OmegaFrom));
                float YOf(double d) => py0 + ph0 * (1f - Mathf.Clamp01((float)((d - 1.0) / 2.4)));
                Poly(p, new List<Vector2> { new Vector2(px0, py0), new Vector2(px0 + pw0, py0), new Vector2(px0 + pw0, py0 + ph0), new Vector2(px0, py0 + ph0) }, true, Of(.18f), hair);
                for (int g = 1; g <= 3; g++) Segment(p, new Vector2(px0, YOf(1 + g * .6)), new Vector2(px0 + pw0, YOf(1 + g * .6)), Of(.08f), hair);
                foreach (double wr in new[] { .5, 1.0 }) Segment(p, new Vector2(XOf(wr), py0), new Vector2(XOf(wr), py0 + ph0), Of(.14f), hair);       // parametric resonances: fm = fn / 2 and fm = fn
                var pts = new List<Vector2>(); for (int i = 0; i < phys.done; i++) pts.Add(new Vector2(XOf(phys.omega[i]), YOf(phys.dlf[i])));
                if (pts.Count > 1) Poly(p, pts, false, Of(.8f), thick);
                for (int i = 0; i < phys.done; i++) if (phys.lostPct[i] > .5) Circle(p, pts[i], hair * 3f, Of(.8f), hair);
                if (phys.done > 0) { var cur = pts[pts.Count - 1]; Disc(p, cur, hair * 3.5f, Of(.9f)); Segment(p, new Vector2(cur.x, py0 + ph0), cur, Of(.3f), hair); }
                // Fig. 9 of the paper: the single pair stiffness and the overall mesh stiffness (TVMS) against the pinion's angle through the contact, with the moving tooth
                float ty0 = py0 + ph0 + F.H * .04f, th0 = F.H * .085f, spanDeg = (float)((phys.uB - phys.uA) / phys.rb1 * 180.0 / System.Math.PI);
                float TX(float deg) => px0 + pw0 * deg / spanDeg;
                float KY(double k) => ty0 + th0 * (1f - Mathf.Clamp01((float)(k / 4.5e8)));
                Poly(p, new List<Vector2> { new Vector2(px0, ty0), new Vector2(px0 + pw0, ty0), new Vector2(px0 + pw0, ty0 + th0), new Vector2(px0, ty0 + th0) }, true, Of(.14f), hair);
                for (int g = 1; g <= 4; g++) Segment(p, new Vector2(px0, KY(g * 1e8)), new Vector2(px0 + pw0, KY(g * 1e8)), Of(.08f), hair);
                var tv = new List<Vector2>(); const int NT = 160;
                for (int i = 0; i <= NT; i++) { float deg = spanDeg * i / NT; double sPer = deg * System.Math.PI / 180.0 * phys.rb1 / phys.pb; tv.Add(new Vector2(TX(deg), KY(phys.Kappa(sPer) * phys.kMean))); }
                Poly(p, tv, false, Of(.8f), thick);
                var sp = new List<Vector2>(); for (int i = 0; i < phys.pairU.Length; i++) sp.Add(new Vector2(TX((float)((phys.pairU[i] - phys.uA) / phys.rb1 * 180.0 / System.Math.PI)), KY(phys.pairK[i])));
                Poly(p, sp, false, Of(.45f), hair * 1.3f);
                var act = Action(F);
                if (act.ok)
                {
                    float x = act.uP + ((theta - Sat(0)) * RimTeeth - .5f) * act.pb, uT = act.uA + Mathf.Repeat(x - act.uA, act.uB - act.uA), deg = (uT - act.uA) / act.rb1 * 180f / Mathf.PI;
                    double sNow = deg * System.Math.PI / 180.0 * phys.rb1 / phys.pb; float fr = Mathf.Clamp01(deg / spanDeg);
                    Segment(p, new Vector2(TX(deg), ty0), new Vector2(TX(deg), ty0 + th0), Of(.35f), hair);
                    Disc(p, new Vector2(TX(deg), KY(phys.Kappa(sNow) * phys.kMean)), hair * 3.5f, Of(.95f));
                    Disc(p, new Vector2(TX(deg), KY(phys.pairK[Mathf.Clamp(Mathf.RoundToInt(fr * (phys.pairK.Length - 1)), 0, phys.pairK.Length - 1)])), hair * 2.5f, Of(.7f));
                }
            }
            quiet = 1f; if (themeMix > .004f) DrawDiagram(p, F);
            Disc(p, c, R * 1.03f, new Color(.04f, .03f, .04f, .46f * strength)); Disc(p, c, R * .715f, new Color(0f, 0f, 0f, .16f * strength));
            Circle(p, c, R * 1.16f, Of(.34f), hair); Circle(p, c, R * 1.24f, Of(.20f), hair);
            for (int d = 0; d < 360; d++)
            {
                float t = d / 360f; int kind = d % 15 == 0 ? 2 : d % 5 == 0 ? 1 : 0;
                Segment(p, Polar(c, R * 1.16f, t), Polar(c, R * (kind == 2 ? 1.235f : kind == 1 ? 1.205f : 1.185f), t), Of(kind == 2 ? .55f : kind == 1 ? .38f : .2f), hair);
            }
            Segment(p, Polar(c, R * .55f, 0f), Polar(c, R * 1.14f, 0f), Of(.8f), bold); Arrow(p, Polar(c, R * 1.145f, 0f), Vector2.right, R * .06f, Of(.9f));
            DashDot(p, c, R, Of(.55f), hair, 180); DashDot(p, c, R * .94f, Of(.28f), hair, 150);
            Circle(p, c, R * 1.035f, Of(.18f), hair); Circle(p, c, R * .955f, Of(.18f), hair);
            Involute(p, c, RimTeeth, 2f * R / RimTeeth, theta, Of(.74f), hair * 1.25f);
            Circle(p, c, R * .90f, Of(.36f), hair); Circle(p, c, R * .86f, Of(.22f), hair);
            Circle(p, c, R * .76f, Of(.4f), hair * 1.3f); Circle(p, c, R * .735f, Of(.26f), hair);
            {   // inside the wheel: an unequal train of single gears of one module (pitch radius Z * module / 2). Every pair is placed at the sum of its pitch radii and
                // phased so that a tooth meets a gap (MeshPhase); non-neighbours clear each other. Sizes: 36, 16, 26, 10, 24, 14, 20 teeth.
                float mod = R * .0125f;
                float Rd(int z) => z * mod * .5f;
                void Show(Vector2 at, int z, float ph, bool star = false)
                {
                    float r = Rd(z);
                    Involute(p, at, z, mod, ph, Of(.85f), thick); Circle(p, at, r, Of(.28f), hair); Circle(p, at, r * .5f, Of(.3f), hair);
                    if (star) Star(p, at, r * .4f, ph, Of(.8f), hair * 1.2f); else for (int k = 0; k < 4; k++) Segment(p, Polar(at, r * .14f, ph + k / 4f), Polar(at, r * .5f, ph + k / 4f), Of(.4f), hair);
                    Mark(p, at, r * .2f, Of(.8f), hair);
                }
                int zA = 36, zB = 16, zC = 26, zD = 10, zF = 24, zG = 14, zH = 20;
                float aAB = .03f, aBC = .27f, aCD = .05f, aAF = -.13f, aFG = -.24f, aCH = .40f;
                float pA = -theta * 3f;
                var posB = c + Polar(Vector2.zero, Rd(zA) + Rd(zB), aAB); float pB = MeshPhase(pA, zA, aAB, zB);
                var posC = posB + Polar(Vector2.zero, Rd(zB) + Rd(zC), aBC); float pC = MeshPhase(pB, zB, aBC, zC);
                var posD = posC + Polar(Vector2.zero, Rd(zC) + Rd(zD), aCD); float pD = MeshPhase(pC, zC, aCD, zD);
                var posF = c + Polar(Vector2.zero, Rd(zA) + Rd(zF), aAF); float pF = MeshPhase(pA, zA, aAF, zF);
                var posG = posF + Polar(Vector2.zero, Rd(zF) + Rd(zG), aFG); float pG = MeshPhase(pF, zF, aFG, zG);
                var posH = posC + Polar(Vector2.zero, Rd(zC) + Rd(zH), aCH); float pH = MeshPhase(pC, zC, aCH, zH);
                Show(c, zA, pA); Show(posB, zB, pB); Show(posC, zC, pC); Show(posD, zD, pD, true); Show(posF, zF, pF);
            }
            Segment(p, new Vector2(0, c.y), new Vector2(F.W, c.y), Of(.10f), hair); Segment(p, new Vector2(c.x, 0), new Vector2(c.x, F.H), Of(.10f), hair);

            quiet = .6f;
            for (int i = 0; i < SatTeeth.Length; i++)
            {
                int zs = SatTeeth[i]; float a = Sat(i);
                float rs = R * zs / RimTeeth;
                float m = 2f * R / RimTeeth;      // the module, common to the whole train: addendum 1 m, dedendum 1.25 m
                {   // a satellite never leaves the sheet and is never dropped: when a swing would carry it off, it slides along the rim only as far as the sheet allows (so it glides down and back instead of vanishing)
                    bool Fits(float ang) { var q = Polar(c, R + rs, ang); return q.y - rs - m * 2f >= 0f && q.y + rs + m * 2f <= F.H; }
                    if (!Fits(a)) { float lo = 0f, hi = 1f, a0 = SatAt[i]; for (int it = 0; it < 14; it++) { float mid = (lo + hi) * .5f; if (Fits(a0 + (a - a0) * mid)) lo = mid; else hi = mid; } a = a0 + (a - a0) * lo; }
                }
                var at = Polar(c, R + rs, a);
                float phi = MeshPhase(theta, RimTeeth, a, zs);
                Involute(p, at, zs, m, phi, Of(.85f), hair * 1.25f); DashDot(p, at, rs, Of(.5f), hair, Mathf.Max(8, zs));
                Circle(p, at, rs * .62f, Of(.3f), hair); Circle(p, at, rs * .28f, Of(.28f), hair);
                for (int k = 0; k < 5; k++) Segment(p, Polar(at, rs * .30f, phi + k / 5f), Polar(at, rs * .60f, phi + k / 5f), Of(.32f), hair);
                Mark(p, at, rs * .36f, Of(.6f), hair);
                Segment(p, Polar(at, rs * 1.4f, a), Polar(at, rs * 2.6f, a), Of(.14f), hair);
                Circle(p, Polar(c, R, a), Mathf.Max(2f, hair * 2f), Of(.75f), hair);
            }
            quiet = 1f;
            {   // the pair of the model on the sheet: base circles, the line of action with its active part A-B, the pitch point and the live contact(s)
                var s = Action(F);
                if (s.ok)
                {
                    Circle(p, s.pinion, s.rb1, Of(.34f), hair);
                    Segment(p, s.T1, s.T2, Of(.22f), hair);
                    float w = Mathf.Repeat((theta - Sat(0)) * RimTeeth, 1f) - .5f;
                    for (int j = -2; j <= 2; j++) { float u = s.uP + (w + j) * s.pb; if (u >= s.uA && u <= s.uB) { var q = s.T1 + s.e * u; Circle(p, q, hair * 2.4f, Of(.9f), hair); } }
                }
                quiet = 1f - themeMix; var bm = BeamFigure(F);
                if (bm.ok)
                {
                    Poly(p, new List<Vector2> { new Vector2(bm.x0, bm.y0), new Vector2(bm.x0 + bm.w, bm.y0), new Vector2(bm.x0 + bm.w, bm.y0 + bm.h), new Vector2(bm.x0, bm.y0 + bm.h) }, true, Of(.18f), hair);
                    Vector2 Px(Vector2 q) => bm.root + new Vector2(q.x * bm.ts, -q.y * bm.ts);
                    var left = new List<Vector2>(); var right = new List<Vector2>(); int n = 14;
                    for (int i = 0; i <= n; i++) { float r = Mathf.Lerp(ToothRb, ToothRa, i / (float)n); var q = ToothPt(r); right.Add(Px(q)); left.Add(Px(new Vector2(-q.x, q.y))); }
                    var outline = new List<Vector2>(); outline.Add(left[0] + new Vector2(-bm.ts * 1.1f, 0)); outline.AddRange(left); for (int i = right.Count - 1; i >= 0; i--) outline.Add(right[i]); outline.Add(right[0] + new Vector2(bm.ts * 1.1f, 0));
                    Poly(p, outline, false, Of(.9f), thick);
                    float hatchY = bm.root.y; Segment(p, new Vector2(left[0].x - bm.ts * 1.1f, hatchY), new Vector2(right[0].x + bm.ts * 1.1f, hatchY), Of(.8f), bold);
                    for (int i = 0; i < 9; i++) { float x = Mathf.Lerp(left[0].x - bm.ts * 1.1f, right[0].x + bm.ts * 1.1f, i / 8f); Segment(p, new Vector2(x, hatchY), new Vector2(x - bm.ts * .6f, hatchY + bm.ts * .7f), Of(.35f), hair); }
                    Segment(p, new Vector2(bm.root.x, hatchY), new Vector2(bm.root.x, hatchY - ToothPt(ToothRa).y * bm.ts * 1.08f), Of(.2f), hair);       // the tooth's axis
                    // section at the load: 2h, and the height d above the fixed section
                    float hx = ToothPt(bm.ri).x * bm.ts; Segment(p, new Vector2(bm.root.x - hx, bm.contact.y), bm.contact, Of(.6f), hair);
                    float dx = bm.root.x + ToothPt(ToothRa).x * bm.ts + bm.ts * 1.7f;
                    Segment(p, new Vector2(dx, hatchY), new Vector2(dx, bm.contact.y), Of(.6f), hair); Arrow(p, new Vector2(dx, hatchY), Vector2.down, bm.ts * .35f, Of(.6f)); Arrow(p, new Vector2(dx, bm.contact.y), Vector2.up, bm.ts * .35f, Of(.6f));
                    Segment(p, bm.contact, new Vector2(dx + bm.ts * .3f, bm.contact.y), Of(.18f), hair);
                    // the load, normal to the flank at the moving contact
                    var from = bm.contact - bm.inward * bm.ts * 1.9f; Segment(p, from, bm.contact, Of(.95f), bold); Arrow(p, bm.contact, bm.inward, bm.ts * .5f, Of(.95f)); Disc(p, bm.contact, hair * 3.2f, Of(.95f));
                }
            }
            quiet = 1f;
            // Diameter dimension under the wheel.
            float dy = c.y + R * 1.30f;
            Segment(p, new Vector2(c.x - R, dy), new Vector2(c.x + R, dy), Of(.45f), hair);
            Arrow(p, new Vector2(c.x - R, dy), Vector2.left, R * .05f, Of(.55f)); Arrow(p, new Vector2(c.x + R, dy), Vector2.right, R * .05f, Of(.55f));
            Segment(p, new Vector2(c.x - R, c.y + R * 1.04f), new Vector2(c.x - R, dy + R * .03f), Of(.25f), hair); Segment(p, new Vector2(c.x + R, c.y + R * 1.04f), new Vector2(c.x + R, dy + R * .03f), Of(.25f), hair);

            quiet = .62f;      // the smaller mechanisms sit back behind the wheel
            // ======== escapement: escape wheel (ratchet teeth) and the pallet fork, one tooth per beat
            if (Busy)
            {
                float r = F.H * .062f; var e = F.esc;
                float tick = escClock; int k = Mathf.FloorToInt(tick); float e1 = Ease((tick - k) / .22f);
                float wheelTurns = (k + e1) / EscapeTeeth, sign = (k % 2 == 0) ? 1f : -1f, rock = Mathf.Lerp(-sign, sign, e1) * .022f;
                // ratchet teeth: a short radial face, a long back
                var pts = new List<Vector2>(); float step = 1f / EscapeTeeth;
                for (int i = 0; i < EscapeTeeth; i++) { float a = wheelTurns + i * step; pts.Add(Polar(e, r * .8f, a)); pts.Add(Polar(e, r, a + step * .05f)); pts.Add(Polar(e, r * .8f, a + step * .8f)); }
                Poly(p, pts, true, Of(.9f), thick);
                Circle(p, e, r * .62f, Of(.32f), hair); Circle(p, e, r * .22f, Of(.4f), hair); DashDot(p, e, r * .9f, Of(.3f), hair, 30);
                for (int i = 0; i < 5; i++) Segment(p, Polar(e, r * .24f, wheelTurns + i / 5f), Polar(e, r * .6f, wheelTurns + i / 5f), Of(.32f), hair);
                Mark(p, e, r * .14f, Of(.6f), hair);
                // pallet fork: pivots above the wheel, two arms ending in pallets that take turns on the teeth
                var pivot = e + new Vector2(0, -r * 1.55f);
                Vector2 Fork(Vector2 local) => pivot + Rot(local, rock);
                var armL = Fork(new Vector2(-r * .62f, r * .62f)); var armR = Fork(new Vector2(r * .62f, r * .62f));
                var tipL = Fork(new Vector2(-r * .64f, r * .86f)); var tipR = Fork(new Vector2(r * .64f, r * .86f));
                Poly(p, new List<Vector2> { armL, pivot, armR }, false, Of(.8f), thick);
                Poly(p, new List<Vector2> { armL, tipL }, false, Of(.8f), thick); Poly(p, new List<Vector2> { armR, tipR }, false, Of(.8f), thick);
                Poly(p, new List<Vector2> { Fork(new Vector2(-r * .78f, r * .8f)), tipL, Fork(new Vector2(-r * .5f, r * .9f)) }, false, Of(.7f), hair);
                Poly(p, new List<Vector2> { Fork(new Vector2(r * .78f, r * .8f)), tipR, Fork(new Vector2(r * .5f, r * .9f)) }, false, Of(.7f), hair);
                Segment(p, pivot, Fork(new Vector2(0, -r * .7f)), Of(.6f), thick); Circle(p, Fork(new Vector2(0, -r * .7f)), r * .07f, Of(.6f), hair);
                Mark(p, pivot, r * .12f, Of(.7f), hair); Circle(p, pivot, r * .26f, Of(.3f), hair);
            }

            // ======== balance wheel with hairspring
            if (Busy)
            {
                float r = F.H * .082f; var b = F.bal;
                float osc = Mathf.Sin(balancePhase), swing = osc * .115f * (.3f + .7f * (.15f + .7f * bass) / .85f);     // ±41°
                Circle(p, b, r, Of(.85f), thick); Circle(p, b, r * .93f, Of(.4f), hair); Circle(p, b, r * 1.03f, Of(.25f), hair);
                for (int i = 0; i < 3; i++)
                {
                    float a = swing + i / 3f + .08f;
                    Segment(p, Polar(b, r * .06f, a), Polar(b, r * .93f, a), Of(.6f), thick);
                    Segment(p, Polar(b, r * .06f, a + .5f), Polar(b, r * .3f, a + .5f), Of(.4f), hair);
                    Circle(p, Polar(b, r * .97f, a + 1f / 6f), r * .055f, Of(.6f), hair);       // timing screws
                }
                // hairspring: an Archimedean spiral that winds in and out with the swing
                var sp = new List<Vector2>(); int turns = 7;
                for (int i = 0; i <= 220; i++) { float s = i / 220f; float rr = Mathf.Lerp(r * .07f, r * .55f, s) * (1f + .1f * osc * (1f - s)); sp.Add(Polar(b, rr, s * turns + swing * 1.3f)); }
                Poly(p, sp, false, Of(.6f), hair * 1.2f);
                Circle(p, b, r * .06f, Of(.8f), hair); Mark(p, b, r * .12f, Of(.6f), hair);
                ArcLine(p, b, r * 1.12f, -.125f, .125f, Of(.25f), hair);                                // amplitude arc
                Segment(p, Polar(b, r * 1.05f, swing), Polar(b, r * 1.2f, swing), Of(.7f), thick);
            }

            // ======== cam under a spring-loaded follower
            if (Busy)
            {
                var cm = F.cam; float r0 = F.H * .032f, lift = F.H * .022f, psi = -theta * 3f;
                float Prof(float turnsFromLobe) { float x = Mathf.Cos(turnsFromLobe * Mathf.PI * 2f); return r0 + lift * Mathf.Pow(Mathf.Max(0f, x), 1.6f); }
                var cp = new List<Vector2>(); for (int i = 0; i < 120; i++) { float a = i / 120f; cp.Add(Polar(cm, Prof(a), a + psi)); }
                Poly(p, cp, true, Of(.9f), thick);
                Circle(p, cm, r0 * .3f, Of(.5f), hair); Mark(p, cm, r0 * .45f, Of(.7f), hair); DashDot(p, cm, r0, Of(.3f), hair, 24);
                // follower rests on the top of the cam: the cam's radius in the upward direction (angle -.25 turns)
                float up = Prof(-.25f - psi), footY = cm.y - up;
                float rollerR = F.H * .008f, top = cm.y - r0 - lift - F.H * .04f;
                Circle(p, new Vector2(cm.x, footY - rollerR), rollerR, Of(.8f), hair);
                Segment(p, new Vector2(cm.x - rollerR * .5f, footY - rollerR * 2f), new Vector2(cm.x - rollerR * .5f, top), Of(.7f), hair);
                Segment(p, new Vector2(cm.x + rollerR * .5f, footY - rollerR * 2f), new Vector2(cm.x + rollerR * .5f, top), Of(.7f), hair);
                // return spring: a zig-zag between a fixed bracket and the follower
                var zz = new List<Vector2>(); float zTop = top - F.H * .014f, zBot = footY - rollerR * 2.6f; for (int i = 0; i <= 12; i++) zz.Add(new Vector2(cm.x + (i % 2 == 0 ? -1 : 1) * rollerR * 1.6f * (i == 0 || i == 12 ? 0f : 1f) + rollerR * 4f, Mathf.Lerp(zTop, zBot, i / 12f)));
                Poly(p, zz, false, Of(.5f), hair); Segment(p, new Vector2(cm.x + rollerR * 2.4f, zTop), new Vector2(cm.x + rollerR * 5.6f, zTop), Of(.6f), thick);
            }

            // ======== rack and pinion along the bottom edge
            if (Busy)
            {
                float rp = F.H * .04f, pitch = 2f * Mathf.PI * rp / PinionTeeth;
                float ang = theta * 8f; var pc = F.pin; pc.y = F.H * .955f - rp; float baseY = F.H * .955f;
                Gear(p, pc, rp * .84f, rp * 1.12f, PinionTeeth, ang, Of(.9f), thick); Circle(p, pc, rp * .45f, Of(.4f), hair); Mark(p, pc, rp * .3f, Of(.7f), hair); DashDot(p, pc, rp, Of(.45f), hair, 16);
                // rack: teeth point up, the rack slides by the arc length the pinion has rolled
                float shift = -ang * rp * Mathf.PI * 2f, x0 = F.W * .485f, x1 = F.W * .685f, depth = rp * .28f, toothW = pitch * .5f;
                var rk = new List<Vector2>(); float startX = x0 - Mathf.Repeat(shift, pitch) - pitch;
                rk.Add(new Vector2(x0, baseY));
                for (float x = startX; x < x1; x += pitch)
                {
                    float a = Mathf.Clamp(x, x0, x1), b2 = Mathf.Clamp(x + toothW * .3f, x0, x1), c2 = Mathf.Clamp(x + toothW * .7f, x0, x1), d2 = Mathf.Clamp(x + toothW, x0, x1);
                    float y = baseY - rp * .16f;
                    rk.Add(new Vector2(a, y)); rk.Add(new Vector2(b2, y - depth)); rk.Add(new Vector2(c2, y - depth)); rk.Add(new Vector2(d2, y));
                }
                rk.Add(new Vector2(x1, baseY)); Poly(p, rk, false, Of(.8f), thick);
                Segment(p, new Vector2(x0, baseY), new Vector2(x1, baseY), Of(.5f), hair);
                Segment(p, new Vector2(x0, baseY - rp * .3f), new Vector2(x1, baseY - rp * .3f), Of(.2f), hair);
                Circle(p, new Vector2(pc.x, baseY - rp * .16f - 0f), Mathf.Max(2f, hair * 2f), Of(.75f), hair);
            }

            // ======== seconds pendulum at the right edge, with an arc scale
            if (Busy && ShowPendulum)
            {
                var pivot = new Vector2(F.W * .93f, F.H * .02f); float len = F.H * .58f, bob = F.H * .034f;
                float a = Mathf.Sin(pendulumPhase) * (.022f + .01f * bass);      // ±10.8°
                Vector2 Dir(float t) => new Vector2(Mathf.Sin(t * Mathf.PI * 2f), Mathf.Cos(t * Mathf.PI * 2f));
                var bobAt = pivot + Dir(a) * len;
                Segment(p, pivot, bobAt - Dir(a) * bob, Of(.8f), thick); Segment(p, pivot + new Vector2(2f, 0), bobAt - Dir(a) * bob + new Vector2(2f, 0), Of(.3f), hair);
                Circle(p, bobAt, bob, Of(.9f), thick); Circle(p, bobAt, bob * .62f, Of(.4f), hair); Mark(p, bobAt, bob * .5f, Of(.6f), hair);
                Mark(p, pivot, F.H * .015f, Of(.8f), hair);
                ArcLine(p, pivot, len * 1.02f, .25f + .0f - .06f + .0f, .25f + .06f, Of(.4f), hair);            // the arc the bob follows (±21.6° about vertical)
                for (int i = -12; i <= 12; i++) { float t = .25f + i * .005f; Segment(p, Polar(pivot, len * 1.02f, t), Polar(pivot, len * (i % 4 == 0 ? 1.07f : 1.045f), t), Of(i == 0 ? .8f : .4f), hair); }
                Segment(p, bobAt + Dir(a) * bob, bobAt + Dir(a) * bob * 1.8f, Of(.5f), hair);
                DashDot(p, pivot, len * .5f, Of(.18f), hair, 6);
            }

            quiet = 1f;
            {
                ConsoleMetrics(F, out float cs0, out float py); float px = F.W * ColX, rowH = cs0 * 1.3f, pw = F.W * ColW, ph = rowH * calc.Length + cs0 * .9f;
                pw = Mathf.Min(pw, F.W * .985f - px);
                p.fillColor = new Color(0f, 0f, 0f, .26f * strength); p.BeginPath(); p.MoveTo(new Vector2(px, py)); p.LineTo(new Vector2(px + pw, py)); p.LineTo(new Vector2(px + pw, py + ph)); p.LineTo(new Vector2(px, py + ph)); p.ClosePath(); p.Fill();
                Poly(p, new List<Vector2> { new Vector2(px, py), new Vector2(px + pw, py), new Vector2(px + pw, py + ph), new Vector2(px, py + ph) }, true, Of(.5f), hair * 1.2f);
                Segment(p, new Vector2(px, py + cs0 * 1.7f), new Vector2(px + pw, py + cs0 * 1.7f), Of(.4f), hair);
                float scan = Mathf.Repeat(clock * .5f, 1f);     // a scan line sweeping down the console
                Segment(p, new Vector2(px, py + ph * scan), new Vector2(px + pw, py + ph * scan), Of(.22f), hair * 2f);
                if (caretOn) { float cw = cs0 * .34f; Segment(p, new Vector2(caretAt.x + cw * .5f, caretAt.y - caretH * .5f), new Vector2(caretAt.x + cw * .5f, caretAt.y + caretH * .5f), Of(.95f), cw); }
                for (int k = 0; k < 4; k++) { float cx0 = k % 2 == 0 ? px : px + pw, cy0 = k < 2 ? py : py + ph, sg = k % 2 == 0 ? 1f : -1f, sv = k < 2 ? 1f : -1f; Segment(p, new Vector2(cx0, cy0), new Vector2(cx0 + sg * cs0 * .9f, cy0), Of(.9f), thick); Segment(p, new Vector2(cx0, cy0), new Vector2(cx0, cy0 + sv * cs0 * .9f), Of(.9f), thick); }
            }
            // ======== drive lines between the mechanisms (centre lines) and the title block frame
        }
    }
}
