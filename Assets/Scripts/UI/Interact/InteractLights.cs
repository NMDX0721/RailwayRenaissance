using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Interact
{
    // Real light for the vector drawing: smooth falloffs and a shaded bead, which stacked flat discs cannot give.
    // The textures are made once in code and tinted where they are used.
    public static class InteractLights
    {
        static Texture2D soft, orb, gloss, streak;

        // a gaussian pool of light
        public static Texture2D Soft => soft ? soft : soft = Make(96, 96, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return new Color(1f, 1f, 1f, Mathf.Clamp01((Mathf.Exp(-r * r * 4.2f) - .015f) / .985f));
        });

        // a lit sphere in greys (tinted by its owner): bright where the light falls, deep towards the far side, a catch of light at the far rim
        public static Texture2D Orb => orb ? orb : orb = Make(128, 128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y), cover = Mathf.Clamp01((.97f - r) * 64f * .5f);
            if (cover <= 0f) return new Color(1f, 1f, 1f, 0f);
            float z = Mathf.Sqrt(Mathf.Max(0f, 1f - r * r));
            var normal = new Vector3(x, y, z); float lambert = Mathf.Clamp01(Vector3.Dot(normal, new Vector3(-.45f, -.60f, .66f).normalized));
            float rim = Mathf.Pow(1f - z, 2.2f) * Mathf.Clamp01(x * .55f + y * .75f + .25f);
            float v = Mathf.Clamp01(.50f + .50f * Mathf.Pow(lambert, .8f) + .55f * rim);
            return new Color(v, v, v, cover);
        });

        // the white reflections that sit on the bead and are never tinted
        public static Texture2D Gloss => gloss ? gloss : gloss = Make(128, 128, (x, y) =>
        {
            float u = (x + .34f) * .8f + (y + .40f) * .6f, v = -(x + .34f) * .6f + (y + .40f) * .8f;
            float spot = Mathf.Exp(-(u * u * 26f + v * v * 70f));
            float core = Mathf.Exp(-(x * x + y * y) * 9f) * .55f;
            float edge = Mathf.Exp(-Mathf.Pow((Mathf.Sqrt(x * x + y * y) - .88f) * 22f, 2f)) * Mathf.Pow(Mathf.Clamp01(-x * .6f - y * .8f), 2f) * .8f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(spot + core + edge));
        });

        // a trail: nothing at the left end, full at the right, soft across
        public static Texture2D Streak => streak ? streak : streak = Make(128, 32, (x, y) =>
        {
            float t = (x + 1f) * .5f;
            return new Color(1f, 1f, 1f, Mathf.Pow(t, 1.8f) * Mathf.Clamp01((1f - t) * 14f) * Mathf.Exp(-y * y * 4.5f));
        });

        // x and y run from -1 to 1, y downwards as on screen
        static Texture2D Make(int w, int h, Func<float, float, Color> pixel)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var colours = new Color32[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                    colours[(h - 1 - j) * w + i] = pixel((i + .5f) / w * 2f - 1f, (j + .5f) / h * 2f - 1f);
            t.SetPixels32(colours); t.Apply(false, true);
            return t;
        }

        // a picture of light, positioned by its centre with Put
        public static VisualElement Spot(VisualElement parent, Texture2D picture)
        {
            var e = InteractTheme.Absolute(); e.style.right = StyleKeyword.Auto; e.style.bottom = StyleKeyword.Auto;
            e.style.backgroundImage = new StyleBackground(picture); parent.Add(e); return e;
        }

        public static void Put(VisualElement e, Vector2 centre, float width, float height, Color tint, float degrees = 0f)
        {
            bool on = tint.a > .004f && width > .5f && height > .5f;
            e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; if (!on) return;
            e.style.left = centre.x - width * .5f; e.style.top = centre.y - height * .5f; e.style.width = width; e.style.height = height;
            e.style.unityBackgroundImageTintColor = tint; e.style.rotate = new Rotate(degrees);
        }
    }
}
