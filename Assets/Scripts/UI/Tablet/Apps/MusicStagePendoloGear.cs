using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// The clockwork behind the Pendolo lyrics: one large wheel drawn in thin lines, as in an engineer's drawing. The element is a square centred
    /// on the wheel's centre and is turned by the stage with the swing and the clock.
    /// Layers, outer to inner: faint orbit rings with tick marks, the toothed rim, two inner rings, five spokes, five round windows between
    /// the spokes, a small toothed hub gear and three satellite gears meshing with the rim. Everything is derived from one radius.
    /// Independent drawing; no part of Folia's artwork is reproduced.
    /// </summary>
    public sealed class MusicStagePendoloGear : VisualElement
    {
        Color line = new Color(.93f, .66f, .66f, 1f);
        float strength = 1f;

        public MusicStagePendoloGear()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Outline colour (the cover's accent) and overall strength (0..1).</summary>
        public void Set(Color accent, float amount)
        {
            var tone = Color.Lerp(accent, Color.white, .15f);
            if ((tone - line).maxColorComponent > .02f || Mathf.Abs(amount - strength) > .02f) { line = tone; strength = amount; MarkDirtyRepaint(); }
        }

        static void Circle(Painter2D p, Vector2 c, float r, Color col, float width)
        {
            p.strokeColor = col; p.lineWidth = width;
            p.BeginPath(); p.Arc(c, r, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
        }

        static void Segment(Painter2D p, Vector2 a, Vector2 b, Color col, float width)
        {
            p.strokeColor = col; p.lineWidth = width;
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
        }

        static Vector2 Polar(Vector2 c, float r, float turns) { float a = turns * Mathf.PI * 2f; return c + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); }

        /// <summary>A gear outline: trapezoid teeth between a root radius and a tip radius, starting at phase (in turns).</summary>
        static void Gear(Painter2D p, Vector2 c, float root, float tip, int teeth, float phase, Color col, float width)
        {
            p.strokeColor = col; p.lineWidth = width;
            p.BeginPath();
            float step = 1f / teeth;
            for (int i = 0; i < teeth; i++)
            {
                float t = phase + i * step;
                var a = Polar(c, root, t); var b = Polar(c, tip, t + step * .16f); var d = Polar(c, tip, t + step * .44f); var e = Polar(c, root, t + step * .6f);
                if (i == 0) p.MoveTo(a); else p.LineTo(a);
                p.LineTo(b); p.LineTo(d); p.LineTo(e);
            }
            p.ClosePath(); p.Stroke();
        }

        void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float size = Mathf.Min(resolvedStyle.width, resolvedStyle.height);
            if (float.IsNaN(size) || size < 40f) return;
            var c = new Vector2(resolvedStyle.width * .5f, resolvedStyle.height * .5f);
            float R = size * .5f / 1.3f;          // the rim sits at R; faint orbits run out to 1.3 R
            Color Of(float alpha) => new Color(line.r, line.g, line.b, alpha * strength);
            float hair = Mathf.Max(1f, R / 520f), thick = hair * 1.4f;

            // Orbit rings and tick marks outside the rim.
            Circle(p, c, R * 1.10f, Of(.16f), hair);
            Circle(p, c, R * 1.18f, Of(.10f), hair);
            Circle(p, c, R * 1.26f, Of(.06f), hair);
            for (int i = 0; i < 120; i++)
            {
                float t = i / 120f; bool major = i % 10 == 0;
                Segment(p, Polar(c, R * 1.10f, t), Polar(c, R * (major ? 1.16f : 1.13f), t), Of(major ? .22f : .12f), hair);
            }

            // The toothed rim, with a thin ring just inside it.
            Gear(p, c, R * .975f, R * 1.025f, 132, 0f, Of(.7f), thick);
            Circle(p, c, R * .93f, Of(.28f), hair);
            Circle(p, c, R * .90f, Of(.14f), hair);
            Circle(p, c, R * .62f, Of(.20f), hair);
            Circle(p, c, R * .60f, Of(.10f), hair);
            Circle(p, c, R * .33f, Of(.22f), hair);

            // Five spokes from the hub to the inner ring, and a round window between each pair of spokes.
            for (int i = 0; i < 5; i++)
            {
                float t = i / 5f + .05f;
                Segment(p, Polar(c, R * .14f, t), Polar(c, R * .93f, t), Of(.30f), hair);
                float mid = t + .1f;
                Circle(p, Polar(c, R * .66f, mid), R * .15f, Of(.26f), hair);
                Circle(p, Polar(c, R * .66f, mid), R * .12f, Of(.12f), hair);
                Circle(p, Polar(c, R * .30f, mid), R * .05f, Of(.18f), hair);
            }

            // The hub: a small toothed gear with a bearing and a centre dot.
            Gear(p, c, R * .10f, R * .135f, 18, .02f, Of(.5f), thick);
            Circle(p, c, R * .06f, Of(.3f), hair);
            Circle(p, c, R * .012f, Of(.5f), hair);

            // Satellite gears turning against the rim (they sit just outside it, at the lower right, lower left and top).
            Satellite(p, Polar(c, R * 1.06f, .17f), R * .085f, 14, Of);
            Satellite(p, Polar(c, R * 1.06f, .36f), R * .12f, 20, Of);
            Satellite(p, Polar(c, R * 1.05f, .69f), R * .07f, 12, Of);
        }

        static void Satellite(Painter2D p, Vector2 at, float radius, int teeth, System.Func<float, Color> of)
        {
            float hair = Mathf.Max(1f, radius / 70f);
            Gear(p, at, radius * .84f, radius, teeth, .01f, of(.5f), hair * 1.3f);
            Circle(p, at, radius * .62f, of(.25f), hair);
            Circle(p, at, radius * .36f, of(.22f), hair);
            Circle(p, at, radius * .08f, of(.4f), hair);
            for (int i = 0; i < 4; i++) Segment(p, Polar(at, radius * .12f, i / 4f), Polar(at, radius * .6f, i / 4f), of(.18f), hair);
        }
    }
}
