using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// The clockwork behind the Pendolo lyrics, drawn like a sheet from an engineering handbook and driven like a real mechanism.
    /// One large toothed wheel (Z = 132) turns with the stage; three satellite gears (Z = 20, 28, 14) mesh with its rim and turn the
    /// opposite way at exactly the ratio of their tooth counts, their teeth fitting the rim's gaps (rolling without slipping). Inside the wheel:
    /// an internal ring gear, a hub gear, spokes, lightening windows and a cam slot. Around it: pitch, base, addendum and root circles as
    /// dash-dot construction lines, an angular scale with degree figures and a fixed pointer that reads the wheel's angle, a diameter dimension
    /// with arrowheads, centre marks with axis lines, and a few callouts (tooth count, module, ratio, angular velocity).
    /// The element is a square centred on the wheel; everything is derived from one radius. Independent drawing; Folia's artwork is not reproduced.
    /// </summary>
    public sealed class MusicStagePendoloGear : VisualElement
    {
        const int RimTeeth = 132;
        static readonly int[] SatTeeth = { 20, 28, 14 };
        static readonly float[] SatAt = { .155f, .335f, .69f };         // where each satellite sits around the rim (turns)

        Color line = new Color(.93f, .66f, .66f, 1f);
        float strength = 1f, angle, speed;                              // angle in turns
        readonly List<Label> scale = new List<Label>();
        readonly Label readout = new Label(), callout1 = new Label(), callout2 = new Label(), callout3 = new Label(), dimension = new Label();

        public MusicStagePendoloGear()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            for (int i = 0; i < 12; i++) scale.Add(Note(i * 30 + "°"));
            foreach (var l in new[] { readout, callout1, callout2, callout3, dimension }) { Style(l); Add(l); }
            callout1.text = "Z = 132    m = 5.00 mm"; callout2.text = "i1 = 6.60 : 1    i2 = 4.71 : 1    i3 = 9.43 : 1"; callout3.text = "pitch dia. 660.0    pressure angle 20°"; dimension.text = "Ø 2R";
        }

        Label Note(string text) { var l = new Label(text); Style(l); Add(l); return l; }

        static void Style(Label l)
        {
            l.pickingMode = PickingMode.Ignore; l.enableRichText = false; l.style.position = Position.Absolute; l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0; l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            var font = RailwayRenaissance.UI.Tablet.TabletFonts.Ui(); if (font != null) l.style.unityFontDefinition = new FontDefinition { font = font };
        }

        /// <summary>Colour (the cover's accent), strength 0..1, the wheel's angle in degrees and its angular speed in turns per second.</summary>
        public void Drive(Color accent, float amount, float degrees, float turnsPerSecond)
        {
            line = Color.Lerp(accent, Color.white, .15f); strength = amount; angle = degrees / 360f; speed = turnsPerSecond;
            LayoutLabels(); MarkDirtyRepaint();
        }


        /// <summary>Places the figures and callouts. Done here, not while painting, because changing a style inside a repaint would queue another repaint.</summary>
        void LayoutLabels()
        {
            float size = Mathf.Min(resolvedStyle.width, resolvedStyle.height);
            if (float.IsNaN(size) || size < 40f) return;
            var c = new Vector2(resolvedStyle.width * .5f, resolvedStyle.height * .5f);
            float R = size * .5f / 1.34f, fs = Mathf.Max(9f, R * .03f), dy = c.y + R * 1.31f;
            for (int i = 0; i < 12; i++) Place(scale[i], Polar(c, R * 1.30f, i / 12f), fs, .6f, 36f);
            if (dy < resolvedStyle.height - 4f) Place(dimension, new Vector2(c.x, dy - R * .03f), fs, .55f, 80f); else dimension.style.display = DisplayStyle.None;
            // Callouts stack at the lower left of the wheel, left-aligned, clear of the pointer and the lyrics.
            float lx = c.x - R * .05f, ly = c.y + R * .74f, lw = R * 1.5f;
            Place(callout1, new Vector2(lx + lw * .5f, ly), fs * 1.1f, .7f, lw);
            Place(callout2, new Vector2(lx + lw * .5f, ly + fs * 1.6f), fs, .55f, lw);
            Place(callout3, new Vector2(lx + lw * .5f, ly + fs * 3.0f), fs, .55f, lw);
            foreach (var l in new[] { callout1, callout2, callout3, readout }) l.style.unityTextAlign = TextAnchor.MiddleLeft;
            string reading = "θ = " + ((angle % 1f + 1f) % 1f * 360f).ToString("0.0") + "°     ω = " + (speed * 2f * Mathf.PI).ToString("0.000") + " rad/s";
            if (readout.text != reading) readout.text = reading;
            Place(readout, new Vector2(c.x + R * 1.20f + R * .7f, c.y + R * .035f), fs * 1.1f, .85f, R * 1.4f);
        }

        static void Circle(Painter2D p, Vector2 c, float r, Color col, float width)
        {
            p.strokeColor = col; p.lineWidth = width;
            p.BeginPath(); p.Arc(c, r, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
        }

        /// <summary>A dash-dot construction circle: long dash, gap, dot, gap.</summary>
        static void DashDot(Painter2D p, Vector2 c, float r, Color col, float width, int cycles)
        {
            p.strokeColor = col; p.lineWidth = width;
            float step = 360f / cycles;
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

        static Vector2 Polar(Vector2 c, float r, float turns) { float a = turns * Mathf.PI * 2f; return c + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); }

        static void Arrow(Painter2D p, Vector2 tip, Vector2 direction, float size, Color col)
        {
            var d = direction.normalized; var n = new Vector2(-d.y, d.x);
            p.fillColor = col;
            p.BeginPath(); p.MoveTo(tip); p.LineTo(tip - d * size + n * size * .28f); p.LineTo(tip - d * size - n * size * .28f); p.ClosePath(); p.Fill();
        }

        /// <summary>
        /// Gear outline. Each tooth has involute-like flanks (three points a side), a flat tip and a root; the tooth CENTRE is at
        /// phase + (i + .5) / teeth, which the meshing maths below relies on. inward = internal ring gear (teeth point to the centre).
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

        static void Mark(Painter2D p, Vector2 at, float arm, Color col, float width)
        {
            Segment(p, at + new Vector2(-arm, 0), at + new Vector2(arm, 0), col, width);
            Segment(p, at + new Vector2(0, -arm), at + new Vector2(0, arm), col, width);
            Circle(p, at, arm * .28f, col, width);
        }

        void Place(Label l, Vector2 at, float fontSize, float alpha, float width)
        {
            l.style.display = DisplayStyle.Flex;
            l.style.fontSize = fontSize; l.style.width = width; l.style.height = fontSize * 1.4f;
            l.style.left = at.x - width * .5f; l.style.top = at.y - fontSize * .7f;
            l.style.color = new Color(line.r, line.g, line.b, alpha * strength);
        }

        void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float size = Mathf.Min(resolvedStyle.width, resolvedStyle.height);
            if (float.IsNaN(size) || size < 40f) return;
            var c = new Vector2(resolvedStyle.width * .5f, resolvedStyle.height * .5f);
            float R = size * .5f / 1.34f;         // pitch radius of the big wheel; the scale ring and callouts run out to about 1.3 R
            Color Of(float alpha) => new Color(line.r, line.g, line.b, Mathf.Clamp01(alpha * strength));
            float hair = Mathf.Max(1f, R / 560f), thick = hair * 1.5f, bold = hair * 2.2f;
            float theta = angle;                  // the big wheel, in turns

            // ---- Angular scale: fixed protractor outside the rim, every 1°, 5° and 15°, figures every 30°, and the pointer.
            Circle(p, c, R * 1.16f, Of(.30f), hair);
            Circle(p, c, R * 1.24f, Of(.18f), hair);
            for (int d = 0; d < 360; d++)
            {
                float t = d / 360f; int kind = d % 15 == 0 ? 2 : d % 5 == 0 ? 1 : 0;
                Segment(p, Polar(c, R * 1.16f, t), Polar(c, R * (kind == 2 ? 1.235f : kind == 1 ? 1.205f : 1.185f), t), Of(kind == 2 ? .5f : kind == 1 ? .34f : .18f), hair);
            }
            Segment(p, Polar(c, R * .55f, 0f), Polar(c, R * 1.14f, 0f), Of(.75f), bold);
            Arrow(p, Polar(c, R * 1.145f, 0f), Vector2.right, R * .06f, Of(.85f));

            // ---- Construction circles of the big wheel: pitch, base, addendum, root.
            DashDot(p, c, R, Of(.50f), hair, 180);
            DashDot(p, c, R * .94f, Of(.26f), hair, 150);
            Circle(p, c, R * 1.035f, Of(.16f), hair);
            Circle(p, c, R * .955f, Of(.16f), hair);

            // ---- The big wheel: external teeth on the rim, an internal ring gear, spokes, windows, a cam slot and the hub.
            Gear(p, c, R * .97f, R * 1.03f, RimTeeth, theta, Of(.85f), thick);
            Circle(p, c, R * .90f, Of(.34f), hair);
            Circle(p, c, R * .86f, Of(.20f), hair);
            Gear(p, c, R * .74f, R * .79f, 76, -theta * 1.74f, Of(.46f), hair * 1.3f, true);
            Circle(p, c, R * .715f, Of(.24f), hair);
            for (int i = 0; i < 6; i++)
            {
                float t = theta + i / 6f;
                Segment(p, Polar(c, R * .15f, t), Polar(c, R * .715f, t), Of(.40f), thick);
                Segment(p, Polar(c, R * .15f, t + .012f), Polar(c, R * .715f, t + .012f), Of(.16f), hair);
                float a0 = (t + .035f) * 360f, a1 = (t + 1f / 6f - .035f) * 360f;
                foreach (float rr in new[] { .46f, .60f })
                { p.strokeColor = Of(.34f); p.lineWidth = hair * 1.2f; p.BeginPath(); p.Arc(c, R * rr, Angle.Degrees(a0), Angle.Degrees(a1)); p.Stroke(); }
                Circle(p, Polar(c, R * .53f, t + 1f / 12f), R * .035f, Of(.34f), hair);
            }
            p.strokeColor = Of(.40f); p.lineWidth = bold * 1.6f; p.BeginPath(); p.Arc(c, R * .33f, Angle.Degrees((theta + .02f) * 360f), Angle.Degrees((theta + .30f) * 360f)); p.Stroke();
            DashDot(p, c, R * .33f, Of(.26f), hair, 40);
            Gear(p, c, R * .105f, R * .14f, 18, -theta * 3.0f, Of(.75f), thick);
            Circle(p, c, R * .075f, Of(.45f), hair);
            Circle(p, c, R * .04f, Of(.5f), hair);
            Segment(p, Polar(c, R * .04f, -theta * 3.0f), Polar(c, R * .075f, -theta * 3.0f), Of(.6f), hair);
            DashDot(p, c, R * .12f, Of(.40f), hair, 24);
            Mark(p, c, R * .05f, Of(.7f), hair);
            Segment(p, new Vector2(c.x - size * .5f, c.y), new Vector2(c.x + size * .5f, c.y), Of(.10f), hair);
            Segment(p, new Vector2(c.x, c.y - size * .5f), new Vector2(c.x, c.y + size * .5f), Of(.10f), hair);

            // ---- Satellites: each turns against the big wheel, phased so its teeth sit in the rim's gaps (rolling without slipping).
            for (int i = 0; i < SatTeeth.Length; i++)
            {
                int zs = SatTeeth[i]; float a = SatAt[i];
                float rs = R * zs / RimTeeth;                                  // pitch radius at equal module
                var at = Polar(c, R + rs, a);
                float u = (a - theta) * RimTeeth;
                float phi = a + .5f - (1.1f - u) / zs;                         // satellite phase, in turns
                float depth = Mathf.Max(R * .012f, rs * .17f);
                Gear(p, at, rs - depth * .55f, rs + depth * .45f, zs, phi, Of(.85f), thick);
                DashDot(p, at, rs, Of(.45f), hair, Mathf.Max(8, zs));
                Circle(p, at, rs * .62f, Of(.28f), hair);
                Circle(p, at, rs * .28f, Of(.26f), hair);
                for (int k = 0; k < 5; k++) Segment(p, Polar(at, rs * .30f, phi + k / 5f), Polar(at, rs * .60f, phi + k / 5f), Of(.30f), hair);
                Mark(p, at, rs * .36f, Of(.6f), hair);
                Segment(p, Polar(at, rs * 1.4f, a), Polar(at, rs * 2.6f, a), Of(.12f), hair);
                Circle(p, Polar(c, R, a), Mathf.Max(2f, hair * 2f), Of(.7f), hair);          // contact point on the pitch circle
            }

            // ---- Diameter dimension below the wheel, with arrowheads and extension lines (skipped when it falls outside the element).
            float dy = c.y + R * 1.31f;
            if (dy < resolvedStyle.height - 4f)
            {
                Segment(p, new Vector2(c.x - R, dy), new Vector2(c.x + R, dy), Of(.4f), hair);
                Arrow(p, new Vector2(c.x - R, dy), Vector2.left, R * .05f, Of(.5f));
                Arrow(p, new Vector2(c.x + R, dy), Vector2.right, R * .05f, Of(.5f));
                Segment(p, new Vector2(c.x - R, c.y + R * 1.06f), new Vector2(c.x - R, dy + R * .03f), Of(.22f), hair);
                Segment(p, new Vector2(c.x + R, c.y + R * 1.06f), new Vector2(c.x + R, dy + R * .03f), Of(.22f), hair);
            }

        }
    }
}
