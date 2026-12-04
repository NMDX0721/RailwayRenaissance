using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Interact
{
    // The one visual language of the 3D interaction UI (world prompts, hover tags, HUD, choices, flow chart):
    // soft science fiction, with no panels, boxes or frames. White type floats on the picture with its own indigo rim and shadow, nothing behind
    // it; lines are rounded streaks of light that start at a node and break up into fading dashes; circles are wrapped in thin broken orbits. Aqua running into periwinkle is the one accent, amber only for time
    // running out, coral only for what went wrong or was missed. Every colour lives here.
    public static class InteractTheme
    {
        public static readonly Color Shade = new Color(.07f, .08f, .27f, 1f);         // text rim, shadow and reading gradients only
        public static readonly Color Text = new Color(.98f, .99f, 1f, 1f);
        public static readonly Color TextSoft = new Color(.89f, .95f, 1f, .97f);
        public static readonly Color TextMute = new Color(.84f, .89f, 1f, .94f);
        public static readonly Color Accent = new Color(.36f, .95f, .90f, 1f);
        public static readonly Color Accent2 = new Color(.60f, .64f, 1f, 1f);
        public static readonly Color Urgent = new Color(1f, .74f, .30f, 1f);
        public static readonly Color Missed = new Color(1f, .42f, .46f, 1f);
        public static readonly Color Good = new Color(.48f, .94f, .62f, 1f);
        public static readonly Color Edge = new Color(.06f, .07f, .25f, .60f);
        public const int Small = 16, Body = 19, Title = 26, Big = 42;
        static FontAsset regular, strong;

        // Distance-field faces made at run time: only these draw a real rim and soft shadow round the glyphs.
        public static FontAsset Face(bool bold)
        {
            var have = bold ? strong : regular; if (have != null) return have;
            var font = Resources.Load<Font>(bold ? "Fonts/MiSans-Semibold" : "Fonts/MiSans-Regular"); if (font == null) return null;
            var made = FontAsset.CreateFontAsset(font, 64, 12, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (made == null) return null;
            made.name = font.name + "_Interact_SDF"; made.hideFlags = HideFlags.DontSave;
            if (bold) strong = made; else regular = made; return made;
        }

        public static Color Fade(Color c, float alpha) { c.a *= alpha; return c; }

        public static VisualElement Box(Color? back = null)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            if (back.HasValue) e.style.backgroundColor = back.Value;
            return e;
        }
        public static VisualElement Row() { var r = Box(); r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center; return r; }
        public static VisualElement Fill() { var e = Box(); e.style.position = Position.Absolute; e.style.left = 0; e.style.top = 0; e.style.right = 0; e.style.bottom = 0; return e; }
        public static VisualElement Absolute(Color? back = null) { var e = Box(back); e.style.position = Position.Absolute; return e; }
        public static void Pad(VisualElement e, float x, float y) { e.style.paddingLeft = x; e.style.paddingRight = x; e.style.paddingTop = y; e.style.paddingBottom = y; }
        public static void Round(VisualElement e, float r) { e.style.borderTopLeftRadius = r; e.style.borderTopRightRadius = r; e.style.borderBottomLeftRadius = r; e.style.borderBottomRightRadius = r; }

        // floating type: heavier cut for headlines, a tight outline plus a soft shadow so it reads on a bright sky as well as in a dark corner
        public static Label Label(string text, int size = Body, Color? colour = null, bool bold = false)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size; l.style.color = colour ?? Text; l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
            Pad(l, 0, 0); l.style.whiteSpace = WhiteSpace.NoWrap;
            // below headline size the world type takes the heavier cut: thin strokes drown against a bright sky
            var face = Face(bold || size < Title); if (face != null) l.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromSDFFont(face));
            // type carries its own contrast (no backing of any kind): a fine dark rim and a close drop shadow hold it on a bright sky or a pale desk
            l.style.unityTextOutlineColor = Fade(Edge, 1.35f); // small glyphs have thin strokes: a rim as wide as the headline one would eat them
            l.style.unityTextOutlineWidth = size >= Title ? 1.05f : size >= Body ? .8f : .65f;
            l.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 4f, color = Fade(Shade, .9f) };
            return l;
        }

        // a soft pool of colour: only for light (backdrop gradients, glows). Nothing dark is ever pooled behind type.
        public static void Pool(MeshGenerationContext ctx, Vector2 c, float rx, float ry, Color colour)
        {
            const int N = 40; if (!(rx >= 1f) || !(ry >= 1f)) return;
            var mesh = ctx.Allocate(1 + N * 2, N * 9);
            void Add(Vector2 at, float a) => mesh.SetNextVertex(new Vertex { position = new Vector3(at.x, at.y, Vertex.nearZ), tint = Fade(colour, a) });
            Add(c, 1f);
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < N; i++)
                {
                    float t = i * Mathf.PI * 2f / N, k = ring == 0 ? .58f : 1f;
                    Add(c + new Vector2(Mathf.Cos(t) * rx, Mathf.Sin(t) * ry) * k, ring == 0 ? .72f : 0f);
                }
            for (int i = 0; i < N; i++)
            {
                ushort a = (ushort)(1 + i), b = (ushort)(1 + (i + 1) % N), A = (ushort)(1 + N + i), B = (ushort)(1 + N + (i + 1) % N);
                foreach (var v in new[] { (ushort)0, a, b, a, A, B, a, B, b }) mesh.SetNextIndex(v);
            }
        }

        // a line of light: a node where it starts, a soft aura, aqua running into periwinkle, then two short dashes where it breaks up
        public static VisualElement Streak(float width, float thickness = 3f, bool fromRight = false)
        {
            var e = Box(); e.style.width = width; e.style.height = thickness; e.style.flexShrink = 0;
            e.generateVisualContent += ctx =>
            {
                float y = e.layout.height * .5f, w = e.layout.width;
                var p = ctx.painter2D; if (!(w > 8f)) return;
                Vector2 At(float t, float drop = 0f) => new Vector2(fromRight ? w * (1f - t) : w * t, y + drop);
                Beam(p, At(0f, 1.5f), At(.80f, 1.5f), thickness + 1f, thickness * .5f, Fade(Shade, .50f), Fade(Shade, 0f));
                Beam(p, At(0f), At(.72f), thickness * 3.4f, thickness, Fade(Accent, .16f), Fade(Accent2, 0f));
                Beam(p, At(0f), At(.70f), thickness, thickness * .55f, Accent, Fade(Accent2, .45f));
                Beam(p, At(.745f), At(.83f), thickness * .6f, thickness * .6f, Fade(Accent2, .70f), Fade(Accent2, .50f));
                Beam(p, At(.875f), At(.915f), thickness * .55f, thickness * .55f, Fade(Accent2, .40f), Fade(Accent2, .22f));
                Node(p, At(0f), thickness * .95f, Accent);
            };
            return e;
        }

        public static void Beam(Painter2D p, Vector2 from, Vector2 to, float widthFrom, float widthTo, Color colourFrom, Color colourTo)
        {
            const int N = 18; p.lineCap = LineCap.Butt;
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)N, u = (i + 1) / (float)N, m = (t + u) * .5f;
                p.strokeColor = Color.Lerp(colourFrom, colourTo, m); p.lineWidth = Mathf.Lerp(widthFrom, widthTo, m);
                p.BeginPath(); p.MoveTo(Vector2.Lerp(from, to, t)); p.LineTo(Vector2.Lerp(from, to, u)); p.Stroke();
            }
        }

        // a bead of light: coloured halo, white heart
        public static void Node(Painter2D p, Vector2 c, float r, Color colour, float strength = 1f)
        {
            if (r <= .1f || strength <= .01f) return;
            Glow(p, c, r * 1.5f, colour, strength); Disc(p, c, r, Fade(colour, strength)); Disc(p, c, r * .52f, Fade(Text, strength));
        }

        // thin broken arcs turning round a circle, one small satellite running along them
        public static void Orbit(Painter2D p, Vector2 c, float r, Color colour, float phase, float strength = 1f)
        {
            if (!(r > 2f) || strength <= .01f) return;
            Ring(p, c, r, Fade(colour, .75f * strength), 1.3f, phase, phase + 96f);
            Ring(p, c, r, Fade(colour, .40f * strength), 1.3f, phase + 132f, phase + 178f);
            Ring(p, c, r, Fade(colour, .55f * strength), 1.3f, phase + 214f, phase + 262f);
            for (int i = 0; i < 3; i++) Ring(p, c, r, Fade(colour, .45f * strength), 2.6f, phase + 292f + i * 17f, phase + 295f + i * 17f);
            float a = (phase + 96f) * Mathf.Deg2Rad; Node(p, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, 2.4f, colour, strength);
        }

        // soft light round a point
        public static void Glow(Painter2D p, Vector2 c, float r, Color colour, float strength = .5f)
        {
            for (int i = 4; i >= 1; i--) Disc(p, c, r * (1f + i * .28f), Fade(colour, strength * .13f));
        }

        // ---------------------------------------------------------------- vector drawing
        public static void Poly(Painter2D p, IList<Vector2> pts, Color colour, float width, bool close = false)
        {
            if (pts.Count < 2) return;
            p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round; p.strokeColor = colour; p.lineWidth = width;
            p.BeginPath(); p.MoveTo(pts[0]); for (int i = 1; i < pts.Count; i++) p.LineTo(pts[i]); if (close) p.ClosePath(); p.Stroke();
        }
        public static void Disc(Painter2D p, Vector2 c, float r, Color fill) { p.fillColor = fill; p.BeginPath(); p.Arc(c, r, Angle.Degrees(0), Angle.Degrees(360)); p.Fill(); }
        public static void Ring(Painter2D p, Vector2 c, float r, Color colour, float width, float from = 0f, float to = 360f)
        {
            p.lineCap = LineCap.Butt; p.strokeColor = colour; p.lineWidth = width; p.BeginPath(); p.Arc(c, r, Angle.Degrees(from), Angle.Degrees(to)); p.Stroke();
        }
        // filled arrow head with its point at `tip`
        public static void Head(Painter2D p, Vector2 tip, Vector2 dir, float length, Color colour)
        {
            if (dir.sqrMagnitude < 1e-6f) return;
            dir.Normalize(); var side = new Vector2(-dir.y, dir.x) * length * .55f; var back = tip - dir * length;
            p.fillColor = colour; p.BeginPath(); p.MoveTo(tip); p.LineTo(back + side); p.LineTo(back - side); p.ClosePath(); p.Fill();
        }
    }

    // What the hand has to do. Mouse and touch only: a direction arrow and a verb, never controller buttons.
    public enum InteractGesture { Press, Hold, Up, Down, Left, Right, Rotate, Swing, Lift, Pull, Turn, Shake, Hand, Lock, Star, RotateBack, Spin }

    public static class InteractGlyph
    {
        public static VisualElement Make(InteractGesture g, float size, Color ink)
        {
            var e = InteractTheme.Box(); e.style.width = size; e.style.height = size; e.style.flexShrink = 0;
            e.generateVisualContent += ctx => Draw(ctx.painter2D, new Vector2(size * .5f, size * .5f), size * .5f, g, ink);
            return e;
        }

        // y grows downwards; r = half size of the drawing
        public static void Draw(Painter2D p, Vector2 c, float r, InteractGesture g, Color ink)
        {
            float w = Mathf.Max(1.6f, r * .15f);
            Vector2 P(float x, float y) => c + new Vector2(x, y) * r;
            void Line(params Vector2[] pts) => InteractTheme.Poly(p, pts, ink, w);
            void Straight(Vector2 a, Vector2 b, bool both)
            {
                var d = (b - a).normalized;
                Line(both ? a + d * r * .3f : a, b - d * r * .3f); InteractTheme.Head(p, b, d, r * .5f, ink); if (both) InteractTheme.Head(p, a, -d, r * .5f, ink);
            }
            void Arc(Vector2 at, float radius, float from, float to, float squash = 1f)
            {
                var pts = new List<Vector2>();
                for (int i = 0; i <= 28; i++) { float a = Mathf.Lerp(from, to, i / 28f) * Mathf.Deg2Rad; pts.Add(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * squash) * radius); }
                InteractTheme.Poly(p, pts, ink, w); var dir = (pts[28] - pts[27]).normalized; InteractTheme.Head(p, pts[28] + dir * r * .28f, dir, r * .46f, ink);
            }
            switch (g)
            {
                case InteractGesture.Up: Straight(P(0, .85f), P(0, -.95f), false); break;
                case InteractGesture.Down: Straight(P(0, -.85f), P(0, .95f), false); break;
                case InteractGesture.Left: Straight(P(.85f, 0), P(-.95f, 0), false); break;
                case InteractGesture.Right: Straight(P(-.85f, 0), P(.95f, 0), false); break;
                case InteractGesture.Lift: Straight(P(0, .95f), P(0, -.95f), true); Line(P(-.5f, 0), P(.5f, 0)); break;
                case InteractGesture.Pull: Straight(P(-.98f, 0), P(.98f, 0), true); Straight(P(0, .98f), P(0, -.98f), true); break;
                case InteractGesture.Turn:                                                                                          // sideways, both ways
                {
                    var pts = new List<Vector2>(); for (int i = 0; i <= 20; i++) { float t = i / 20f * 2f - 1f; pts.Add(P(t * .8f, .45f - t * t * .5f)); }
                    InteractTheme.Poly(p, pts, ink, w);
                    InteractTheme.Head(p, P(-1.05f, -.3f), new Vector2(-.6f, -.8f), r * .5f, ink); InteractTheme.Head(p, P(1.05f, -.3f), new Vector2(.6f, -.8f), r * .5f, ink); break;
                }
                case InteractGesture.Swing: Line(P(-.75f, .8f), P(-.75f, -.7f)); Arc(P(-.75f, .8f), r * 1.35f, 280f, 342f); break;
                case InteractGesture.Rotate: InteractTheme.Disc(p, c, r * .16f, ink); Arc(c, r * .74f, -90f, 170f); break;          // clockwise
                case InteractGesture.RotateBack: InteractTheme.Disc(p, c, r * .16f, ink); Arc(c, r * .74f, -90f, -350f); break;      // counter-clockwise
                case InteractGesture.Spin:                                                                                          // either way
                {
                    Arc(c, r * .74f, -150f, -20f); Arc(c, r * .74f, 30f, 160f);
                    float a = -150f * Mathf.Deg2Rad; var q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * .74f; var back = new Vector2(-.5f, .87f);
                    InteractTheme.Head(p, q + back * r * .3f, back, r * .46f, ink); break;
                }
                case InteractGesture.Shake: Line(P(-.62f, 0), P(-.36f, -.55f), P(0, .55f), P(.36f, -.55f), P(.62f, 0)); InteractTheme.Head(p, P(-1.05f, 0), Vector2.left, r * .46f, ink); InteractTheme.Head(p, P(1.05f, 0), Vector2.right, r * .46f, ink); break;
                case InteractGesture.Hold: InteractTheme.Ring(p, c, r * .78f, ink, w); InteractTheme.Disc(p, c, r * .36f, ink); break;
                case InteractGesture.Lock:
                    InteractTheme.Ring(p, P(0, -.2f), r * .38f, ink, w, 180f, 360f); Line(P(-.38f, -.2f), P(-.38f, .1f)); Line(P(.38f, -.2f), P(.38f, .1f));
                    p.fillColor = ink; p.BeginPath(); p.MoveTo(P(-.62f, .05f)); p.LineTo(P(.62f, .05f)); p.LineTo(P(.62f, .85f)); p.LineTo(P(-.62f, .85f)); p.ClosePath(); p.Fill(); break;
                case InteractGesture.Star:
                {
                    p.fillColor = ink; p.BeginPath();
                    for (int i = 0; i < 10; i++) { float a = (-90f + i * 36f) * Mathf.Deg2Rad; var q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * (i % 2 == 0 ? .95f : .42f); if (i == 0) p.MoveTo(q); else p.LineTo(q); }
                    p.ClosePath(); p.Fill(); break;
                }
                case InteractGesture.Hand:       // pointing hand
                    InteractTheme.Poly(p, new[] { P(-.18f, .2f), P(-.18f, -.75f), P(.08f, -.75f), P(.08f, -.1f), P(.62f, .02f), P(.62f, .5f), P(.38f, .9f), P(-.22f, .9f), P(-.66f, .32f), P(-.46f, .14f) }, ink, w, true); break;
                default: InteractTheme.Disc(p, c, r * .34f, ink); InteractTheme.Ring(p, c, r * .74f, ink, w); break;
            }
        }
    }
}
