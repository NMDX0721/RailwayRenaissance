using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// The clockwork behind the Pendolo lyrics: a whole movement drawn as a sheet from an engineering handbook, and driven like a real one.
    ///  - A large wheel (Z = 132, module 5 mm) turns with the swing of the lines, inside a fixed protractor with a pointer and a live reading.
    ///    Three satellites (Z = 20, 28, 14) mesh with its rim and turn against it at the ratio of the tooth counts, teeth in the rim's gaps.
    ///    Inside it: an internal ring gear, a hub gear, six spokes, lightening windows and a cam slot.
    ///  - An escapement: a 15-tooth escape wheel advances one tooth per beat while the pallet fork rocks from side to side (2 beats a second).
    ///  - A balance wheel with its hairspring, breathing in and out as it oscillates (1.25 Hz, so two crossings per beat pair).
    ///  - A cam turning under a spring-loaded follower, a pinion rolling along a rack, and a seconds pendulum with its arc scale.
    ///  - A title block with the real figures (tooth counts, module, pitch diameter, ratios) and the live angle, velocity and beat count.
    /// Everything is derived from the element's height and width. Independent drawing; no artwork of Folia is reproduced.
    /// </summary>
    public sealed class MusicStagePendoloGear : VisualElement
    {
        /// <summary>
        /// Three equal masses (G = m = 1) under Newtonian gravity, integrated live with velocity Verlet: the figure-eight choreography of Moore (1993),
        /// proved to exist by Chenciner and Montgomery (2000), started from the published initial conditions. A twin run, nudged by 1e-6, drifts away
        /// from it: the sensitivity the console reports. Periodic orbit families: Suvakov and Dmitrasinovic, Phys. Rev. Lett. 110, 114301 (2013).
        /// </summary>
        sealed class ThreeBody
        {
            public readonly double[] x = new double[6], v = new double[6], a = new double[6];
            public double t, nudge; public readonly List<Vector2> trail0 = new List<Vector2>(), trail1 = new List<Vector2>(), trail2 = new List<Vector2>();
            double nextSample;

            public void Reset()
            {
                x[0] = .97000436 + nudge; x[1] = -.24308753; x[2] = -.97000436 + nudge; x[3] = .24308753; x[4] = 0; x[5] = 0;
                v[4] = -.93240737; v[5] = -.86473146; v[0] = v[2] = -v[4] / 2; v[1] = v[3] = -v[5] / 2;
                t = 0; nextSample = 0; trail0.Clear(); trail1.Clear(); trail2.Clear(); Accel();
            }

            void Accel()
            {
                for (int i = 0; i < 3; i++)
                {
                    double ax = 0, ay = 0;
                    for (int j = 0; j < 3; j++)
                    {
                        if (j == i) continue;
                        double dx = x[2 * j] - x[2 * i], dy = x[2 * j + 1] - x[2 * i + 1], r2 = dx * dx + dy * dy, inv = 1.0 / (r2 * System.Math.Sqrt(r2));
                        ax += dx * inv; ay += dy * inv;
                    }
                    a[2 * i] = ax; a[2 * i + 1] = ay;
                }
            }

            void Step(double h)
            {
                for (int k = 0; k < 6; k++) { v[k] += .5 * h * a[k]; x[k] += h * v[k]; }
                Accel();
                for (int k = 0; k < 6; k++) v[k] += .5 * h * a[k];
                t += h;
            }

            public void Advance(double target, bool sample)
            {
                if (t == 0 || target < t - .5 || target - t > 40) Reset();
                int guard = 0;
                while (t < target && guard++ < 6000)
                {
                    Step(.002);
                    if (sample && t >= nextSample) { nextSample = t + .02; Push(trail0, 0); Push(trail1, 1); Push(trail2, 2); }
                }
            }

            void Push(List<Vector2> list, int i) { list.Add(new Vector2((float)x[2 * i], (float)x[2 * i + 1])); if (list.Count > 300) list.RemoveAt(0); }

            public double Energy()
            {
                double e = 0; for (int i = 0; i < 3; i++) e += .5 * (v[2 * i] * v[2 * i] + v[2 * i + 1] * v[2 * i + 1]);
                for (int i = 0; i < 3; i++) for (int j = i + 1; j < 3; j++) e -= 1.0 / Dist(i, j);
                return e;
            }
            public double Momentum() { double l = 0; for (int i = 0; i < 3; i++) l += x[2 * i] * v[2 * i + 1] - x[2 * i + 1] * v[2 * i]; return l; }
            public double Dist(int i, int j) { double dx = x[2 * i] - x[2 * j], dy = x[2 * i + 1] - x[2 * j + 1]; return System.Math.Sqrt(dx * dx + dy * dy); }
        }

        readonly ThreeBody orbit = new ThreeBody(), twin = new ThreeBody { nudge = 1e-6 };
        const int RimTeeth = 132, EscapeTeeth = 15, PinionTeeth = 12;
        const float Module = 5f, EscapeHz = 2f, BalanceHz = 1.25f, PendulumHz = .5f;
        static readonly int[] SatTeeth = { 20, 28, 14 };
        static readonly float[] SatAt = { .155f, .335f, .69f };         // where each satellite sits around the rim (turns)

        Color line = new Color(.93f, .66f, .66f, 1f);
        float strength = 1f, angle, speed, clock;                       // angle in turns
        readonly List<Label> scale = new List<Label>();
        readonly Label title = new Label(), row1 = new Label(), row2 = new Label(), row3 = new Label(), row4 = new Label(), row5 = new Label(), dimension = new Label();
        readonly Label[] notes = new Label[6];
        readonly Label[] calc = new Label[9]; int calcTick = -1;

        public MusicStagePendoloGear()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            for (int i = 0; i < 12; i++) { var l = new Label(); Style(l); Add(l); scale.Add(l); }
            foreach (var l in new[] { title, row1, row2, row3, row4, row5, dimension }) { Style(l); Add(l); }
            for (int i = 0; i < notes.Length; i++) { notes[i] = new Label(); Style(notes[i]); Add(notes[i]); }
            for (int i = 0; i < calc.Length; i++) { calc[i] = new Label(); Style(calc[i]); Add(calc[i]); }
            title.text = "MOVEMENT No. 1   ·   PENDOLO";
            row1.text = "Z1 = " + RimTeeth + "    m = " + Module.ToString("0.00") + " mm    d1 = " + (Module * RimTeeth).ToString("0.0") + " mm";
            row2.text = "i = " + (RimTeeth / (float)SatTeeth[0]).ToString("0.00") + " / " + (RimTeeth / (float)SatTeeth[1]).ToString("0.00") + " / " + (RimTeeth / (float)SatTeeth[2]).ToString("0.00") + "     α = 20°";
            row5.text = "ESC " + EscapeHz.ToString("0.0") + " Hz  (Z = " + EscapeTeeth + ")    BAL " + BalanceHz.ToString("0.00") + " Hz";
            dimension.text = "d1 = " + (Module * RimTeeth).ToString("0.0");
            notes[0].text = "ESCAPEMENT"; notes[1].text = "BALANCE + HAIRSPRING"; notes[2].text = "CAM + FOLLOWER"; notes[3].text = "RACK + PINION  Z = " + PinionTeeth; notes[4].text = "PENDULUM  T = " + (1f / PendulumHz).ToString("0.0") + " s"; notes[5].text = "N-BODY  G = m = 1   FIGURE-EIGHT (MOORE 1993)";
        }

        static void Style(Label l)
        {
            l.pickingMode = PickingMode.Ignore; l.enableRichText = false; l.style.position = Position.Absolute; l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.unityTextAlign = TextAnchor.MiddleLeft; l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0; l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            var font = RailwayRenaissance.UI.Tablet.TabletFonts.Ui(); if (font != null) l.style.unityFontDefinition = new FontDefinition { font = font };
        }

        /// <summary>Colour (the cover's accent), strength 0..1, the big wheel's angle in degrees, its speed in turns per second, and the stage clock in seconds.</summary>
        public void Drive(Color accent, float amount, float degrees, float turnsPerSecond, float seconds)
        {
            line = Color.Lerp(accent, Color.white, .15f); strength = amount; angle = degrees / 360f; speed = turnsPerSecond; clock = seconds;
            orbit.Advance(seconds * .4, true); twin.Advance(seconds * .4, false);
            LayoutLabels(); MarkDirtyRepaint();
        }

        // ---- geometry shared by drawing and label placement (all from the element's size)
        struct Frame { public float W, H, R, hair; public Vector2 c, esc, bal, cam, pin; }
        bool Measure(out Frame f)
        {
            f = default; f.W = resolvedStyle.width; f.H = resolvedStyle.height;
            if (float.IsNaN(f.W) || float.IsNaN(f.H) || f.W < 120f || f.H < 120f) return false;
            f.R = f.H * .46f; f.hair = Mathf.Max(1f, f.H / 520f);
            f.c = new Vector2(f.W * .02f, f.H * .52f);
            f.esc = new Vector2(f.W * .82f, f.H * .27f); f.bal = new Vector2(f.W * .64f, f.H * .62f); f.cam = new Vector2(f.W * .58f, f.H * .13f); f.pin = new Vector2(f.W * .52f, f.H * .94f);
            return true;
        }

        void Place(Label l, Vector2 at, float fontSize, float alpha, float width, TextAnchor align = TextAnchor.MiddleLeft)
        {
            l.style.display = DisplayStyle.Flex; l.style.unityTextAlign = align;
            l.style.fontSize = fontSize; l.style.width = width; l.style.height = fontSize * 1.4f;
            l.style.left = align == TextAnchor.MiddleCenter ? at.x - width * .5f : at.x; l.style.top = at.y - fontSize * .7f;
            l.style.color = new Color(line.r, line.g, line.b, alpha * strength);
        }

        /// <summary>Places the figures and the title block. Done here, not while painting, because changing a style inside a repaint would queue another repaint.</summary>
        void LayoutLabels()
        {
            if (!Measure(out var f)) return;
            float fs = Mathf.Max(11f, f.H * .024f);
            for (int i = 0; i < 12; i++) Place(scale[i], Polar(f.c, f.R * 1.30f, i / 12f), fs * .85f, .75f, 40f, TextAnchor.MiddleCenter);
            // Title block, lower left: a drawn frame with rows of figures.
            float bw = Mathf.Min(f.W * .30f, fs * 27f), bx = f.W * .985f - bw, by = f.H * .76f, pad = fs * .6f;
            Place(title, new Vector2(bx + pad, by + fs * .95f), fs * 1.1f, .95f, bw);
            Place(row1, new Vector2(bx + pad, by + fs * 2.6f), fs, .8f, bw);
            Place(row2, new Vector2(bx + pad, by + fs * 3.9f), fs, .8f, bw);
            float turn = (angle % 1f + 1f) % 1f;
            var r3 = "θ = " + (turn * 360f).ToString("000.0") + "°     ω = " + (speed * 2f * Mathf.PI).ToString("0.000") + " rad/s"; if (row3.text != r3) row3.text = r3;
            Place(row3, new Vector2(bx + pad, by + fs * 5.2f), fs, .95f, bw);
            var r4 = "BEAT " + Mathf.FloorToInt(clock * EscapeHz).ToString("00000") + "    t = " + clock.ToString("0.00") + " s"; if (row4.text != r4) row4.text = r4;
            Place(row4, new Vector2(bx + pad, by + fs * 6.5f), fs, .95f, bw);
            Place(row5, new Vector2(bx + pad, by + fs * 7.8f), fs, .8f, bw);
            // The solver console: numbers that keep being recomputed, 15 times a second.
            float cs = fs * .95f, px = f.W * .715f, py = f.H * .43f, rowH = cs * 1.3f;
            int tick = Mathf.FloorToInt(clock * 15f);
            if (tick != calcTick) { calcTick = tick; RefreshCalc(tick); }
            for (int i = 0; i < calc.Length; i++) Place(calc[i], new Vector2(px + cs * .7f, py + cs * .9f + i * rowH), i == 0 ? cs * 1.05f : cs, i == 0 ? .95f : .78f + .15f * ((tick + i) % 3 == 0 ? 1 : 0), f.W * .27f);
            // Part names next to each mechanism.
            float ns = fs * .9f;
            Place(notes[0], new Vector2(f.esc.x - f.H * .13f, f.esc.y + f.H * .16f), ns, .7f, 160f);
            Place(notes[1], new Vector2(f.bal.x - f.H * .14f, f.bal.y + f.H * .165f), ns, .7f, 200f);
            Place(notes[2], new Vector2(f.cam.x + f.H * .10f, f.cam.y + f.H * .02f), ns, .7f, 160f);
            Place(notes[3], new Vector2(f.pin.x - f.H * .22f, f.pin.y - f.H * .10f), ns, .7f, 220f);
            Place(notes[4], new Vector2(f.W * .975f - 280f, f.H * .06f), ns, .7f, 280f, TextAnchor.MiddleRight);
            Place(notes[5], new Vector2(f.W * .60f - f.H * .38f, f.H * .46f + f.H * .30f * .72f), ns, .6f, 340f);
            Place(dimension, new Vector2(f.c.x, f.c.y + f.R * 1.33f), ns, .7f, 160f, TextAnchor.MiddleCenter);
        }

        static float Noise(int tick, int k) { float x = Mathf.Sin(tick * 12.9898f + k * 78.233f) * 43758.5453f; return x - Mathf.Floor(x); }

        /// <summary>Rewrites the solver lines: a live integration step, a shrinking residual, a Newton iteration and a flickering state word.</summary>
        void RefreshCalc(int tick)
        {
            float t = tick / 15f, omega = speed * 2f * Mathf.PI, th = ((angle % 1f) + 1f) % 1f * 360f;
            int iter = 4000 + tick * 3 + (int)(Noise(tick, 1) * 3f);
            float resid = 3.2e-3f / (1f + (iter % 97) * .9f) * (.6f + Noise(tick, 2) * .8f);
            float r1 = Module * RimTeeth * .5f, v = Mathf.Abs(omega) * r1 + Noise(tick, 3) * .02f + 11.7f + Mathf.Sin(t * 1.3f) * 2.4f;
            float ft = 482.913f * (1f + .06f * Mathf.Sin(t * 2.1f) + .01f * (Noise(tick, 4) - .5f));
            float j = 1.840f + .08f * Mathf.Sin(t * .7f) + .004f * Noise(tick, 5), cond = 12.77f + 1.2f * Mathf.Sin(t * .9f) + .05f * Noise(tick, 6);
            string hex = ((int)(Noise(tick, 7) * 65535f)).ToString("X4") + " " + ((int)(Noise(tick, 8) * 65535f)).ToString("X4") + " " + ((int)(Noise(tick, 9) * 65535f)).ToString("X4");
            int bars = 3 + (tick / 4) % 6; string bar = new string('#', bars) + new string('.', 8 - bars);
            string[] rows =
            {
                "SOLVER   ■ RUNNING  step " + (tick % 10000).ToString("0000"),
                "θ(t+Δt) = θ + ω·Δt + ½α·Δt²  = " + (th + Noise(tick, 10) * .01f).ToString("000.0000") + "°",
                "ω = dθ/dt = " + (omega + (Noise(tick, 11) - .5f) * .0006f).ToString("0.00000") + " rad/s",
                "v = ω·r1 = " + v.ToString("00.0000") + " mm/s",
                "Ft = T / r1 = " + ft.ToString("000.000") + " N·mm⁻¹",
                "r12 = " + orbit.Dist(0, 1).ToString("0.00000") + "   r13 = " + orbit.Dist(0, 2).ToString("0.00000"),
                "E = " + orbit.Energy().ToString("0.000000") + "   L = " + orbit.Momentum().ToString("0.0e+0"),
                "Δ twin = " + System.Math.Sqrt(System.Math.Pow(orbit.x[0] - twin.x[0], 2) + System.Math.Pow(orbit.x[1] - twin.x[1], 2)).ToString("0.0e+0") + "   t = " + orbit.t.ToString("00.0000"),
                "[" + bar + "]  0x" + hex
            };
            for (int i = 0; i < calc.Length; i++) if (calc[i].text != rows[i]) calc[i].text = rows[i];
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
                p.BeginPath(); p.Arc(c, r, Angle.Degrees(a), Angle.Degrees(a + step * .55f)); p.Stroke();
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
        static void Gear(Painter2D p, Vector2 c, float root, float tip, int teeth, float phase, Color col, float width, bool inward = false)
        {
            p.strokeColor = col; p.lineWidth = width;
            p.BeginPath();
            float step = 1f / teeth, rb = inward ? tip : root, rt = inward ? root : tip;
            for (int i = 0; i < teeth; i++)
            {
                float mid = phase + (i + .5f) * step;
                var a = Polar(c, rb, mid - .5f * step); var a2 = Polar(c, Mathf.Lerp(rb, rt, .18f), mid - .40f * step); var a3 = Polar(c, Mathf.Lerp(rb, rt, .6f), mid - .27f * step); var b = Polar(c, rt, mid - .16f * step);
                var d = Polar(c, rt, mid + .16f * step); var e3 = Polar(c, Mathf.Lerp(rb, rt, .6f), mid + .27f * step); var e2 = Polar(c, Mathf.Lerp(rb, rt, .18f), mid + .40f * step); var f = Polar(c, rb, mid + .5f * step);
                if (i == 0) p.MoveTo(a); else p.LineTo(a);
                p.LineTo(a2); p.LineTo(a3); p.LineTo(b); p.LineTo(d); p.LineTo(e3); p.LineTo(e2); p.LineTo(f);
            }
            p.ClosePath(); p.Stroke();
        }

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void Draw(MeshGenerationContext ctx)
        {
            if (!Measure(out var F)) return;
            var p = ctx.painter2D; float R = F.R, hair = F.hair, thick = hair * 1.5f, bold = hair * 2.2f;
            float quiet = 1f;
            Color Of(float alpha) => new Color(line.r, line.g, line.b, Mathf.Clamp01(alpha * strength * quiet));
            var c = F.c; float theta = angle;

            // ======== the big wheel inside its protractor (on a dark disc so it stands out from the backdrop)
            {   // live three-body integration behind everything (figure-eight orbit and its nudged twin)
                var bc = new Vector2(F.W * .60f, F.H * .46f); float sc = F.H * .30f;
                Vector2 At(Vector2 u) => bc + new Vector2(u.x, u.y) * sc;
                foreach (var tr in new[] { orbit.trail0, orbit.trail1, orbit.trail2 })
                {
                    int n = tr.Count;
                    for (int q = 0; q < 5 && n > 5; q++)
                    {
                        int a0 = n * q / 5, a1 = Mathf.Min(n, n * (q + 1) / 5 + 1); var pts = new List<Vector2>(); for (int k = a0; k < a1; k++) pts.Add(At(tr[k]));
                        Poly(p, pts, false, Of(.05f + .09f * q), hair * 1.3f);
                    }
                    if (n > 0) { Disc(p, At(tr[n - 1]), hair * 4.5f, Of(.55f)); Circle(p, At(tr[n - 1]), hair * 9f, Of(.25f), hair); }
                }
                for (int i = 0; i < 3; i++) Circle(p, At(new Vector2((float)twin.x[2 * i], (float)twin.x[2 * i + 1])), hair * 6f, Of(.35f), hair);
                Segment(p, bc + new Vector2(-sc * 1.3f, 0), bc + new Vector2(sc * 1.3f, 0), Of(.06f), hair); Segment(p, bc + new Vector2(0, -sc * .8f), bc + new Vector2(0, sc * .8f), Of(.06f), hair);
                Circle(p, bc, sc * 1.1f, Of(.05f), hair); Circle(p, bc, sc * .55f, Of(.05f), hair);
            }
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
            Gear(p, c, R * .97f, R * 1.03f, RimTeeth, theta, Of(.9f), thick);
            Circle(p, c, R * .90f, Of(.36f), hair); Circle(p, c, R * .86f, Of(.22f), hair);
            Gear(p, c, R * .74f, R * .79f, 76, -theta * 1.74f, Of(.5f), hair * 1.3f, true); Circle(p, c, R * .715f, Of(.26f), hair);
            for (int i = 0; i < 6; i++)
            {
                float t = theta + i / 6f;
                Segment(p, Polar(c, R * .15f, t), Polar(c, R * .715f, t), Of(.45f), thick); Segment(p, Polar(c, R * .15f, t + .012f), Polar(c, R * .715f, t + .012f), Of(.18f), hair);
                var gc = Polar(c, R * .53f, t + 1f / 12f); float gr = R * .092f; float gp = -theta * 2.2f * (i % 2 == 0 ? 1f : -1f) + i * .13f;
                Gear(p, gc, gr * .82f, gr * 1.08f, 14 + (i % 3) * 2, gp, Of(.8f), thick); Circle(p, gc, gr * .5f, Of(.35f), hair); Circle(p, gc, gr * 1.3f, Of(.2f), hair);
                if (i == 0) Star(p, gc, gr * .46f, gp, Of(.8f), hair * 1.2f); else { Circle(p, gc, gr * .16f, Of(.6f), hair); for (int k = 0; k < 3; k++) Segment(p, Polar(gc, gr * .16f, gp + k / 3f), Polar(gc, gr * .5f, gp + k / 3f), Of(.4f), hair); }
            }
            ArcLine(p, c, R * .33f, theta + .02f, theta + .30f, Of(.45f), bold * 1.6f); DashDot(p, c, R * .33f, Of(.28f), hair, 40);
            Gear(p, c, R * .105f, R * .14f, 18, -theta * 3f, Of(.8f), thick); Circle(p, c, R * .075f, Of(.5f), hair); Circle(p, c, R * .04f, Of(.55f), hair);
            Segment(p, Polar(c, R * .04f, -theta * 3f), Polar(c, R * .075f, -theta * 3f), Of(.65f), hair); DashDot(p, c, R * .12f, Of(.42f), hair, 24);
            Mark(p, c, R * .05f, Of(.7f), hair);
            Segment(p, new Vector2(0, c.y), new Vector2(F.W, c.y), Of(.10f), hair); Segment(p, new Vector2(c.x, 0), new Vector2(c.x, F.H), Of(.10f), hair);

            for (int i = 0; i < SatTeeth.Length; i++)
            {
                int zs = SatTeeth[i]; float a = SatAt[i];
                float rs = R * zs / RimTeeth; var at = Polar(c, R + rs, a);
                float u = (a - theta) * RimTeeth, phi = a + .5f - (1.1f - u) / zs;
                float depth = Mathf.Max(R * .012f, rs * .17f);
                Gear(p, at, rs - depth * .55f, rs + depth * .45f, zs, phi, Of(.9f), thick); DashDot(p, at, rs, Of(.5f), hair, Mathf.Max(8, zs));
                Circle(p, at, rs * .62f, Of(.3f), hair); Circle(p, at, rs * .28f, Of(.28f), hair);
                for (int k = 0; k < 5; k++) Segment(p, Polar(at, rs * .30f, phi + k / 5f), Polar(at, rs * .60f, phi + k / 5f), Of(.32f), hair);
                Mark(p, at, rs * .36f, Of(.6f), hair);
                Segment(p, Polar(at, rs * 1.4f, a), Polar(at, rs * 2.6f, a), Of(.14f), hair);
                Circle(p, Polar(c, R, a), Mathf.Max(2f, hair * 2f), Of(.75f), hair);
            }
            // Diameter dimension under the wheel.
            float dy = c.y + R * 1.30f;
            Segment(p, new Vector2(c.x - R, dy), new Vector2(c.x + R, dy), Of(.45f), hair);
            Arrow(p, new Vector2(c.x - R, dy), Vector2.left, R * .05f, Of(.55f)); Arrow(p, new Vector2(c.x + R, dy), Vector2.right, R * .05f, Of(.55f));
            Segment(p, new Vector2(c.x - R, c.y + R * 1.04f), new Vector2(c.x - R, dy + R * .03f), Of(.25f), hair); Segment(p, new Vector2(c.x + R, c.y + R * 1.04f), new Vector2(c.x + R, dy + R * .03f), Of(.25f), hair);

            quiet = .62f;      // the smaller mechanisms sit back behind the wheel
            // ======== escapement: escape wheel (ratchet teeth) and the pallet fork, one tooth per beat
            {
                float r = F.H * .115f; var e = F.esc;
                float tick = clock * EscapeHz; int k = Mathf.FloorToInt(tick); float e1 = Ease((tick - k) / .22f);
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
            {
                float r = F.H * .125f; var b = F.bal;
                float osc = Mathf.Sin(clock * BalanceHz * Mathf.PI * 2f), swing = osc * .115f;     // ±41°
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
            {
                var cm = F.cam; float r0 = F.H * .048f, lift = F.H * .035f, psi = -theta * 3f;
                float Prof(float turnsFromLobe) { float x = Mathf.Cos(turnsFromLobe * Mathf.PI * 2f); return r0 + lift * Mathf.Pow(Mathf.Max(0f, x), 1.6f); }
                var cp = new List<Vector2>(); for (int i = 0; i < 120; i++) { float a = i / 120f; cp.Add(Polar(cm, Prof(a), a + psi)); }
                Poly(p, cp, true, Of(.9f), thick);
                Circle(p, cm, r0 * .3f, Of(.5f), hair); Mark(p, cm, r0 * .45f, Of(.7f), hair); DashDot(p, cm, r0, Of(.3f), hair, 24);
                // follower rests on the top of the cam: the cam's radius in the upward direction (angle -.25 turns)
                float up = Prof(-.25f - psi), footY = cm.y - up;
                float rollerR = F.H * .012f, top = cm.y - r0 - lift - F.H * .06f;
                Circle(p, new Vector2(cm.x, footY - rollerR), rollerR, Of(.8f), hair);
                Segment(p, new Vector2(cm.x - rollerR * .5f, footY - rollerR * 2f), new Vector2(cm.x - rollerR * .5f, top), Of(.7f), hair);
                Segment(p, new Vector2(cm.x + rollerR * .5f, footY - rollerR * 2f), new Vector2(cm.x + rollerR * .5f, top), Of(.7f), hair);
                // return spring: a zig-zag between a fixed bracket and the follower
                var zz = new List<Vector2>(); float zTop = top - F.H * .02f, zBot = footY - rollerR * 2.6f; for (int i = 0; i <= 12; i++) zz.Add(new Vector2(cm.x + (i % 2 == 0 ? -1 : 1) * rollerR * 1.6f * (i == 0 || i == 12 ? 0f : 1f) + rollerR * 4f, Mathf.Lerp(zTop, zBot, i / 12f)));
                Poly(p, zz, false, Of(.5f), hair); Segment(p, new Vector2(cm.x + rollerR * 2.4f, zTop), new Vector2(cm.x + rollerR * 5.6f, zTop), Of(.6f), thick);
            }

            // ======== rack and pinion along the bottom edge
            {
                float rp = F.H * .055f, pitch = 2f * Mathf.PI * rp / PinionTeeth;
                float ang = theta * 8f; var pc = F.pin; pc.y = F.H - rp - F.H * .012f; float baseY = F.H - F.H * .012f;
                Gear(p, pc, rp * .84f, rp * 1.12f, PinionTeeth, ang, Of(.9f), thick); Circle(p, pc, rp * .45f, Of(.4f), hair); Mark(p, pc, rp * .3f, Of(.7f), hair); DashDot(p, pc, rp, Of(.45f), hair, 16);
                // rack: teeth point up, the rack slides by the arc length the pinion has rolled
                float shift = -ang * rp * Mathf.PI * 2f, x0 = F.W * .44f, x1 = F.W * .70f, depth = rp * .28f, toothW = pitch * .5f;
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
            {
                var pivot = new Vector2(F.W * .93f, F.H * .02f); float len = F.H * .58f, bob = F.H * .034f;
                float a = Mathf.Sin(clock * PendulumHz * Mathf.PI * 2f) * .03f;      // ±10.8°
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
                float cs0 = Mathf.Max(11f, F.H * .024f) * .95f, px = F.W * .715f, py = F.H * .43f, rowH = cs0 * 1.3f, pw = F.W * .27f, ph = rowH * calc.Length + cs0 * .9f;
                pw = Mathf.Min(pw, F.W * .985f - px);
                p.fillColor = new Color(0f, 0f, 0f, .26f * strength); p.BeginPath(); p.MoveTo(new Vector2(px, py)); p.LineTo(new Vector2(px + pw, py)); p.LineTo(new Vector2(px + pw, py + ph)); p.LineTo(new Vector2(px, py + ph)); p.ClosePath(); p.Fill();
                Poly(p, new List<Vector2> { new Vector2(px, py), new Vector2(px + pw, py), new Vector2(px + pw, py + ph), new Vector2(px, py + ph) }, true, Of(.5f), hair * 1.2f);
                Segment(p, new Vector2(px, py + cs0 * 1.7f), new Vector2(px + pw, py + cs0 * 1.7f), Of(.4f), hair);
                float scan = Mathf.Repeat(clock * .5f, 1f);     // a scan line sweeping down the console
                Segment(p, new Vector2(px, py + ph * scan), new Vector2(px + pw, py + ph * scan), Of(.22f), hair * 2f);
                for (int k = 0; k < 4; k++) { float cx0 = k % 2 == 0 ? px : px + pw, cy0 = k < 2 ? py : py + ph, sg = k % 2 == 0 ? 1f : -1f, sv = k < 2 ? 1f : -1f; Segment(p, new Vector2(cx0, cy0), new Vector2(cx0 + sg * cs0 * .9f, cy0), Of(.9f), thick); Segment(p, new Vector2(cx0, cy0), new Vector2(cx0, cy0 + sv * cs0 * .9f), Of(.9f), thick); }
            }
            // ======== drive lines between the mechanisms (centre lines) and the title block frame
            Segment(p, F.esc, F.bal, Of(.10f), hair); Segment(p, F.cam, new Vector2(F.cam.x, F.H), Of(.08f), hair);
            float fs = Mathf.Max(11f, F.H * .024f), bw = Mathf.Min(F.W * .30f, fs * 27f), bx = F.W * .985f - bw, by = F.H * .76f, bh = fs * 9.4f;
            p.fillColor = new Color(0f, 0f, 0f, .30f * strength); p.BeginPath(); p.MoveTo(new Vector2(bx, by)); p.LineTo(new Vector2(bx + bw, by)); p.LineTo(new Vector2(bx + bw, by + bh)); p.LineTo(new Vector2(bx, by + bh)); p.ClosePath(); p.Fill();
            Poly(p, new List<Vector2> { new Vector2(bx, by), new Vector2(bx + bw, by), new Vector2(bx + bw, by + bh), new Vector2(bx, by + bh) }, true, Of(.7f), thick);
            Segment(p, new Vector2(bx, by + fs * 1.9f), new Vector2(bx + bw, by + fs * 1.9f), Of(.5f), hair);
            Segment(p, new Vector2(bx, by + fs * 4.5f), new Vector2(bx + bw, by + fs * 4.5f), Of(.35f), hair);
            Segment(p, new Vector2(bx, by + fs * 7.1f), new Vector2(bx + bw, by + fs * 7.1f), Of(.35f), hair);
        }
    }
}
