using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Interact
{
    public enum Icon
    {
        None, Sun, SunBright, SunSoft, Book, Alert, ZoneFront, ZoneRear, Moon, Cloud, Sunset, LowSun, Headlight, Off, Marker, Ditch, Flash,
        TailLeft, TailRight, Power, Gear, Lamp, Cab, Car, Outside, Wheel, Walk, Run, Sprint, Wrench, Clock, Desk, Door, Gauge, Mouse, Pixels, Edges, Layers, Shade, Level1, Level2, Level3, Speaker, Note, Expand
    }

    // Line icons defined once as strokes in a square from -1 to 1 (y downwards); drawn by UI Toolkit's painter for screen panels and
    // rasterised into sprites for the panels that float in the world.
    public static class InteractIcon
    {
        public struct Stroke { public Vector2[] points; public float dot; }      // dot > 0: a filled circle at points[0]

        static readonly Dictionary<Icon, List<Stroke>> made = new Dictionary<Icon, List<Stroke>>();

        public static List<Stroke> Strokes(Icon icon)
        {
            if (made.TryGetValue(icon, out var list)) return list;
            list = made[icon] = new List<Stroke>(); var s = list;
            void L(params float[] v) { var p = new Vector2[v.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new Vector2(v[i * 2], v[i * 2 + 1]); s.Add(new Stroke { points = p }); }
            void Arc(float x, float y, float r, float from, float to)
            {
                int n = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(to - from) / 15f)); var p = new Vector2[n + 1];
                for (int i = 0; i <= n; i++) { float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad; p[i] = new Vector2(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r); }
                s.Add(new Stroke { points = p });
            }
            void O(float x, float y, float r) => Arc(x, y, r, 0f, 360f);
            void D(float x, float y, float r) => s.Add(new Stroke { points = new[] { new Vector2(x, y) }, dot = r });
            void Rays(float x, float y, float from, float to, int n, float start = 0f) { for (int i = 0; i < n; i++) { float a = (start + i * 360f / n) * Mathf.Deg2Rad; float c = Mathf.Cos(a), w = Mathf.Sin(a); L(x + c * from, y + w * from, x + c * to, y + w * to); } }
            void Beams(float x, float y, float tilt) { for (int i = -1; i <= 1; i++) L(x, y + i * .34f, x + .5f, y + i * .34f + tilt); }
            void Person(float lean) { D(.12f + lean * .3f, -.68f, .17f); L(.08f + lean * .2f, -.38f, -.08f, .16f); L(-.08f, .16f, .24f + lean * .2f, .46f, .2f + lean * .2f, .84f); L(-.08f, .16f, -.28f - lean * .25f, .5f, -.56f - lean * .3f, .66f); L(.06f + lean * .2f, -.3f, .38f + lean * .1f, -.06f, .6f + lean * .1f, -.12f); L(.06f + lean * .2f, -.3f, -.3f, -.18f, -.42f, .08f); }

            switch (icon)
            {
                case Icon.Sun: O(0, 0, .36f); Rays(0, 0, .58f, .82f, 8); break;
                case Icon.SunBright: D(0, 0, .38f); Rays(0, 0, .56f, .92f, 8); Rays(0, 0, .60f, .74f, 8, 22.5f); break;
                case Icon.SunSoft: O(0, 0, .34f); for (int i = 0; i < 8; i++) { float a = i * 45f * Mathf.Deg2Rad; D(Mathf.Cos(a) * .72f, Mathf.Sin(a) * .72f, .07f); } break;
                case Icon.Book: L(0, -.5f, 0, .68f); L(0, -.5f, -.3f, -.68f, -.82f, -.64f, -.82f, .5f, -.3f, .48f, 0, .68f); L(0, -.5f, .3f, -.68f, .82f, -.64f, .82f, .5f, .3f, .48f, 0, .68f); L(-.58f, -.3f, -.26f, -.26f); L(.26f, -.26f, .58f, -.3f); L(-.58f, .08f, -.26f, .12f); L(.26f, .12f, .58f, .08f); break;
                case Icon.Alert: L(0, -.78f, .84f, .66f, -.84f, .66f, 0, -.78f); L(0, -.26f, 0, .18f); D(0, .43f, .1f); break;
                case Icon.ZoneFront: case Icon.ZoneRear:
                {
                    L(-.9f, -.42f, .9f, -.42f, .9f, .34f, -.9f, .34f, -.9f, -.42f); L(0, -.42f, 0, .34f); O(-.52f, .6f, .13f); O(.52f, .6f, .13f);
                    float x = icon == Icon.ZoneFront ? -.45f : .45f; for (int i = 0; i < 3; i++) L(x - .27f, -.22f + i * .2f, x + .27f, -.22f + i * .2f);
                    break;
                }
                case Icon.Moon: Arc(0, 0, .66f, 40f, 290f); Arc(.34f, -.22f, .52f, 69f, 262f); D(.55f, -.58f, .07f); break;
                case Icon.Cloud: Arc(-.42f, .18f, .34f, 90f, 270f); Arc(-.02f, -.10f, .44f, 188f, 340f); Arc(.46f, .16f, .36f, 262f, 450f); L(-.42f, .52f, .46f, .52f); break;
                case Icon.Sunset: Arc(0, .26f, .44f, 180f, 360f); L(-.86f, .26f, .86f, .26f); L(-.56f, .54f, .56f, .54f); L(-.28f, .8f, .28f, .8f); L(0, -.76f, 0, -.42f); L(-.6f, -.34f, -.4f, -.14f); L(.6f, -.34f, .4f, -.14f); break;
                case Icon.LowSun: Arc(-.18f, .5f, .38f, 180f, 360f); L(-.86f, .5f, .86f, .5f); L(.28f, .02f, .66f, -.36f); L(.40f, .30f, .80f, .12f); L(.02f, -.14f, .18f, -.58f); break;
                case Icon.Headlight: Arc(-.2f, 0, .6f, 90f, 270f); L(-.2f, -.6f, -.2f, .6f); Beams(.16f, 0, 0); break;
                case Icon.Off: O(0, 0, .66f); L(-.46f, .46f, .46f, -.46f); break;
                case Icon.Marker: L(-.3f, -.5f, .3f, -.5f); O(0, .08f, .38f); D(0, .08f, .13f); L(0, -.5f, 0, -.8f); L(-.3f, .66f, .3f, .66f); L(-.82f, .08f, -.6f, .08f); L(.6f, .08f, .82f, .08f); break;
                case Icon.Ditch: O(-.5f, -.12f, .28f); O(.5f, -.12f, .28f); L(-.56f, .32f, -.76f, .72f); L(-.4f, .34f, -.36f, .74f); L(.56f, .32f, .76f, .72f); L(.4f, .34f, .36f, .74f); break;
                case Icon.Flash: L(.16f, -.86f, -.42f, .1f, .02f, .1f, -.14f, .86f, .44f, -.14f, 0, -.14f, .16f, -.86f); break;
                case Icon.TailLeft: D(.28f, 0, .26f); O(.28f, 0, .52f); L(-.42f, -.34f, -.76f, 0, -.42f, .34f); break;
                case Icon.TailRight: D(-.28f, 0, .26f); O(-.28f, 0, .52f); L(.42f, -.34f, .76f, 0, .42f, .34f); break;
                case Icon.Power: Arc(0, .06f, .64f, -58f, 238f); L(0, -.84f, 0, -.04f); break;
                case Icon.Gear: O(0, 0, .26f); O(0, 0, .56f); Rays(0, 0, .58f, .84f, 8, 22.5f); break;
                case Icon.Lamp: Arc(0, -.2f, .5f, 135f, 405f); L(-.35f, .15f, -.24f, .46f, .24f, .46f, .35f, .15f); L(-.22f, .64f, .22f, .64f); L(-.12f, .82f, .12f, .82f); L(-.14f, -.22f, 0, -.02f, .14f, -.22f); break;
                case Icon.Cab: L(-.56f, .46f, -.56f, -.48f, -.32f, -.76f, .32f, -.76f, .56f, -.48f, .56f, .46f, -.56f, .46f); L(-.36f, -.42f, .36f, -.42f, .36f, -.04f, -.36f, -.04f, -.36f, -.42f); D(-.3f, .22f, .09f); D(.3f, .22f, .09f); L(-.36f, .62f, -.56f, .84f); L(.36f, .62f, .56f, .84f); break;
                case Icon.Car: L(-.9f, -.46f, .9f, -.46f, .9f, .34f, -.9f, .34f, -.9f, -.46f); for (int i = -1; i <= 1; i++) L(i * .52f - .15f, -.24f, i * .52f + .15f, -.24f, i * .52f + .15f, .02f, i * .52f - .15f, .02f, i * .52f - .15f, -.24f); O(-.52f, .58f, .13f); O(.52f, .58f, .13f); break;
                case Icon.Outside: L(-.86f, .6f, -.34f, -.2f, -.04f, .24f, .3f, -.4f, .86f, .6f, -.86f, .6f); O(-.42f, -.56f, .2f); break;
                case Icon.Wheel: O(0, 0, .7f); O(0, 0, .2f); Rays(0, 0, .2f, .7f, 3, 90f); break;
                case Icon.Walk: Person(0f); break;
                case Icon.Run: Person(.8f); L(-.9f, -.34f, -.58f, -.34f); L(-.86f, -.02f, -.62f, -.02f); break;
                case Icon.Sprint: Person(1f); L(-.96f, -.5f, -.44f, -.5f); L(-.9f, -.18f, -.5f, -.18f); L(-.96f, .14f, -.62f, .14f); break;
                case Icon.Wrench: Arc(.34f, -.34f, .38f, -5f, 275f); L(.08f, -.06f, -.7f, .72f); break;
                case Icon.Clock: O(0, 0, .72f); L(0, -.44f, 0, 0, .34f, .18f); break;
                case Icon.Desk: L(-.84f, .12f, .84f, .12f); L(-.64f, .12f, -.64f, .76f); L(.64f, .12f, .64f, .76f); L(-.3f, .12f, -.06f, -.5f, .36f, -.64f); Arc(.4f, -.42f, .24f, 190f, 370f); break;
                case Icon.Door: L(-.52f, .8f, -.52f, -.8f, .52f, -.8f, .52f, .8f); L(-.78f, .8f, .78f, .8f); D(.24f, .04f, .09f); break;
                case Icon.Level1: case Icon.Level2: case Icon.Level3:
                {
                    int level = icon - Icon.Level1 + 1;
                    for (int i = 0; i < 3; i++) { float x = -.52f + i * .52f, top = .3f - i * .42f; if (i < level) { L(x - .08f, .62f, x - .08f, top); L(x, .62f, x, top); L(x + .08f, .62f, x + .08f, top); } else D(x, .56f, .09f); }
                    break;
                }
                case Icon.Speaker: L(-.8f, -.26f, -.44f, -.26f, -.02f, -.66f, -.02f, .66f, -.44f, .26f, -.8f, .26f, -.8f, -.26f); Arc(0, 0, .38f, -45f, 45f); Arc(0, 0, .72f, -48f, 48f); break;
                case Icon.Note: O(-.4f, .48f, .24f); O(.46f, .32f, .24f); L(-.16f, .48f, -.16f, -.52f, .7f, -.72f, .7f, .32f); break;
                case Icon.Expand: L(-.78f, -.3f, -.78f, -.7f, -.3f, -.7f); L(.3f, -.7f, .78f, -.7f, .78f, -.3f); L(.78f, .3f, .78f, .7f, .3f, .7f); L(-.3f, .7f, -.78f, .7f, -.78f, .3f); break;
                case Icon.Gauge: Arc(0, .16f, .72f, 160f, 380f); L(0, .16f, .36f, -.24f); D(0, .16f, .12f); break;
                case Icon.Mouse: Arc(0, -.28f, .46f, 180f, 360f); L(.46f, -.28f, .46f, .3f); Arc(0, .3f, .46f, 0f, 180f); L(-.46f, .3f, -.46f, -.28f); L(0, -.74f, 0, -.14f); D(-.2f, -.36f, .12f); break;
                case Icon.Pixels: for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) D(i * .5f, j * .5f, (i + j & 1) == 0 ? .18f : .1f); break;
                case Icon.Edges: L(-.8f, .7f, -.8f, .3f, -.4f, .3f, -.4f, -.1f, 0, -.1f, 0, -.5f, .4f, -.5f, .4f, -.8f); L(-.5f, .78f, .8f, -.52f); break;
                case Icon.Layers: L(0, -.78f, .84f, -.34f, 0, .1f, -.84f, -.34f, 0, -.78f); L(-.84f, .06f, 0, .5f, .84f, .06f); L(-.84f, .44f, 0, .88f, .84f, .44f); break;
                case Icon.Shade: O(-.18f, -.18f, .48f); Arc(.16f, .16f, .52f, -45f, 135f); L(.2f, .66f, .66f, .2f); break;
            }
            return list;
        }

        public static void Draw(Painter2D p, Vector2 c, float r, Icon icon, Color ink, float width = 0f)
        {
            if (!(r > 1f) || icon == Icon.None) return;
            if (width <= 0f) width = Mathf.Max(1.5f, r * .13f);
            foreach (var s in Strokes(icon))
            {
                if (s.dot > 0f) { InteractTheme.Disc(p, c + s.points[0] * r, s.dot * r, ink); continue; }
                var pts = new Vector2[s.points.Length]; for (int i = 0; i < pts.Length; i++) pts[i] = c + s.points[i] * r;
                InteractTheme.Poly(p, pts, ink, width);
            }
        }

        public static VisualElement Make(Icon icon, float size, Color ink)
        {
            var e = InteractTheme.Box(); e.style.width = size; e.style.height = size; e.style.flexShrink = 0;
            e.generateVisualContent += ctx => Draw(ctx.painter2D, new Vector2(size * .5f, size * .5f), size * .46f, icon, ink);
            return e;
        }

        static readonly Dictionary<Icon, Sprite> sprites = new Dictionary<Icon, Sprite>();

        // a white sprite of the icon, anti-aliased by distance to the strokes
        public static Sprite Sprite(Icon icon, int size = 128)
        {
            if (sprites.TryGetValue(icon, out var made_) && made_ != null) return made_;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var strokes = Strokes(icon); var pixels = new Color32[size * size]; float scale = size * .46f, half = Mathf.Max(1.5f, scale * .13f) * .5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var q = new Vector2(x + .5f - size * .5f, size * .5f - y - .5f); float alpha = 0f;
                    foreach (var s in strokes)
                    {
                        if (s.dot > 0f) { alpha = Mathf.Max(alpha, Mathf.Clamp01(s.dot * scale - Vector2.Distance(q, s.points[0] * scale) + .5f)); continue; }
                        for (int i = 1; i < s.points.Length; i++)
                        {
                            var a = s.points[i - 1] * scale; var ab = s.points[i] * scale - a;
                            float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
                            alpha = Mathf.Max(alpha, Mathf.Clamp01(half - Vector2.Distance(q, a + ab * t) + .5f));
                        }
                    }
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            tex.SetPixels32(pixels); tex.Apply();
            var sprite = UnityEngine.Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f); sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprites[icon] = sprite;
        }
    }
}
