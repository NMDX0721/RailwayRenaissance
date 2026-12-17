using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Interact
{
    // Liquid glass: what lies behind goes soft and a little cooler, and a rim of light runs round the shape, bright where the light
    // falls (top left), catching again opposite, with a second faint line inside that reads as thickness. It exists to keep type
    // readable over a busy cab or a bright sky; it is never a flat dark plate.
    public static class InteractGlass
    {
        public const float Blur = .8f;
        public const float Frost = 7f;          // Gaussian sigma in the middle of a pane, panel units; it fades out towards the clear rim
        // the light the glass catches comes from the upper left and drifts slowly, so the rims and sheen are never quite still
        const float LightRest = -2.2f;
        static readonly Color Body = new Color(.12f, .19f, .40f, .38f);
        static FilterFunctionDefinition optics, frosting; static bool looked;
        // F9, to find out where black patches on screen come from: 0 the full glass, 1 without its own shaders, 2 without any filter
        public static int Look { get; private set; }
        static readonly string[] Looks = { "完整液态玻璃", "只用内置模糊", "不做任何滤镜" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Listen()
        {
            var host = new GameObject("InteractGlass_Switch") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(host); host.AddComponent<InteractGlassSwitch>();
        }

        public static void NextLook()
        {
            Look = (Look + 1) % Looks.Length;
            Debug.Log("INTERACT_GLASS_LOOK " + Look);
            var sheet = InteractLayer.Sheet("glass-look", InteractLayer.Hover + 5); if (sheet == null) return;
            sheet.Clear();
            var word = InteractTheme.Label("F9 · 界面玻璃：" + Looks[Look], InteractTheme.Body + 2, InteractTheme.Text, true);
            word.pickingMode = PickingMode.Ignore; word.style.position = Position.Absolute; word.style.left = 0; word.style.right = 0; word.style.top = 24; word.style.unityTextAlign = TextAnchor.UpperCenter;
            sheet.Add(word); word.schedule.Execute(() => word.RemoveFromHierarchy()).StartingIn(2500);
        }

        // the soft middle of the pane: a Gaussian in two passes, across then down
        static FilterFunctionDefinition Frosting()
        {
            if (frosting != null) return frosting;
            var shader = Resources.Load<Shader>("Shaders/LiquidGlassFrost");
            if (shader == null || !shader.isSupported) return null;
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            frosting = Define("liquid-glass-frost", material, 2, "_GlassRadius", "_GlassWidth", "_FrostSigma");
            return frosting;
        }

        static FilterFunctionDefinition Define(string name, Material material, int passes, params string[] names)
        {
            var made = ScriptableObject.CreateInstance<FilterFunctionDefinition>(); made.hideFlags = HideFlags.HideAndDontSave; made.filterName = name;
            var declared = new FilterParameterDeclaration[names.Length]; var bound = new ParameterBinding[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                declared[i] = new FilterParameterDeclaration { name = names[i], interpolationDefaultValue = new FilterParameter(0f) };
                bound[i] = new ParameterBinding { index = i, name = names[i] };
            }
            made.parameters = declared;
            var run = new PostProcessingPass[passes];
            for (int i = 0; i < passes; i++) run[i] = new PostProcessingPass { material = material, passIndex = i, parameterBindings = bound };
            made.passes = run;
            return made;
        }

        // the refraction pass; null when the shader cannot be used, in which case the painted version stands in
        static FilterFunctionDefinition Optics()
        {
            if (optics != null) return optics;
            if (looked && optics == null) return null;
            looked = true;
            var shader = Resources.Load<Shader>("Shaders/LiquidGlassFilter");
            if (shader == null || !shader.isSupported) return null;
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            optics = Define("liquid-glass", material, 1, "_GlassRadius", "_GlassWidth", "_GlassLight", "_GlassStrength");
            return optics;
        }

        public static T Dress<T>(T e, float radius = 20f, float strength = 1f, bool blur = true, float frost = Frost, float right = 0f) where T : VisualElement
        {
            InteractTheme.Round(e, radius);
            if (right > 0f) { e.style.borderTopRightRadius = right; e.style.borderBottomRightRadius = right; }
            // the shaders read both ends out of one number: left + 1000 x right (right 0 = the same all round)
            float corners = radius + 1000f * Mathf.Round(right);
            // Android Vulkan/GLES3 tile backbuffers corrupt when UI Toolkit runs custom backdropFilter shaders (half-screen freeze / ghosting).
            if (Application.isMobilePlatform)
            {
                e.style.backgroundColor = InteractTheme.Fade(new Color(.09f, .15f, .33f, .64f), strength);
                e.generateVisualContent += ctx => Rim(ctx.painter2D, new Rect(0f, 0f, e.layout.width, e.layout.height), radius, strength, right);
                return e;
            }
            var lens = blur ? Optics() : null;
            if (lens != null)
            {
                var middle = frost > 0f ? Frosting() : null;
                e.style.backgroundColor = Color.clear;
                float width = -1f, light = float.NaN; int look = 0;
                void Apply(float angle)
                {
                    float w = e.layout.width; if (!(w > 2f)) w = 200f;
                    if (look == Look && Mathf.Approximately(w, width) && (look != 0 || Mathf.Abs(angle - light) < .02f)) return;
                    width = w; light = angle; look = Look;
                    e.style.backgroundColor = look == 0 ? Color.clear : InteractTheme.Fade(Body, strength);
                    var soft = new FilterFunction(FilterFunctionType.Blur); soft.AddParameter(new FilterParameter(Blur));
                    var bend = new FilterFunction(lens);
                    bend.AddParameter(new FilterParameter(corners)); bend.AddParameter(new FilterParameter(w)); bend.AddParameter(new FilterParameter(angle)); bend.AddParameter(new FilterParameter(strength));
                    var chain = new List<FilterFunction> { soft };
                    if (middle != null) { var f = new FilterFunction(middle); f.AddParameter(new FilterParameter(corners)); f.AddParameter(new FilterParameter(w)); f.AddParameter(new FilterParameter(frost)); chain.Add(f); }
                    chain.Add(bend);
                    if (look == 1) chain = new List<FilterFunction> { soft }; else if (look == 2) chain = new List<FilterFunction>();
                    e.style.backdropFilter = chain;
                }
                Apply(LightRest);
                e.RegisterCallback<GeometryChangedEvent>(_ => Apply(float.IsNaN(light) ? LightRest : light));
                float phase = (e.GetHashCode() & 255) * .0246f;
                e.schedule.Execute(() => { if (!InteractEase.Instant && e.resolvedStyle.display != DisplayStyle.None) Apply(LightRest + .85f * Mathf.Sin(Time.unscaledTime * 1.15f + phase)); }).Every(33);
                return e;
            }
            e.style.backgroundColor = InteractTheme.Fade(Body, strength);
            if (blur)
            {
                var f = new FilterFunction(FilterFunctionType.Blur); f.AddParameter(new FilterParameter(Blur));
                e.style.backdropFilter = new List<FilterFunction> { f };
            }
            e.generateVisualContent += ctx => Rim(ctx.painter2D, new Rect(0f, 0f, e.layout.width, e.layout.height), radius, strength, right);
            return e;
        }

        // the outline of a rounded rectangle, clockwise, with the outward direction at every point
        static void Outline(Rect box, float radius, float right, List<Vector2> points, List<Vector2> normals)
        {
            float most = Mathf.Min(box.width, box.height) * .5f; radius = Mathf.Min(radius, most); right = Mathf.Min(right, most);
            var centres = new[] { new Vector2(box.xMax - right, box.yMin + right), new Vector2(box.xMax - right, box.yMax - right), new Vector2(box.xMin + radius, box.yMax - radius), new Vector2(box.xMin + radius, box.yMin + radius) };
            for (int corner = 0; corner < 4; corner++)
                for (int i = 0; i <= 8; i++)
                {
                    float a = (-90f + corner * 90f + i * 11.25f) * Mathf.Deg2Rad; var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    points.Add(centres[corner] + n * (corner < 2 ? right : radius)); normals.Add(n);
                }
            // the long edges are split too, so the light can fade along them
            for (int i = points.Count - 1; i >= 0; i--)
            {
                int j = (i + 1) % points.Count; var a = points[i]; var b = points[j]; int cut = Mathf.FloorToInt((b - a).magnitude / 26f);
                for (int k = cut; k >= 1; k--) { points.Insert(i + 1, Vector2.Lerp(a, b, k / (cut + 1f))); normals.Insert(i + 1, normals[i]); }
            }
        }

        public static void Rim(Painter2D p, Rect box, float radius, float strength = 1f, float right = 0f)
        {
            if (right <= 0f) right = radius;
            if (!(box.width > 6f) || !(box.height > 6f) || strength <= .01f) return;
            var light = new Vector2(-.55f, -.83f);
            Edge(p, new Rect(box.x + .75f, box.y + .75f, box.width - 1.5f, box.height - 1.5f), radius - .75f, right - .75f, 1.5f, light, .16f, .80f, .50f, strength, box);
            Edge(p, new Rect(box.x + 3.5f, box.y + 3.5f, box.width - 7f, box.height - 7f), radius - 3.5f, right - 3.5f, 2.5f, light, .02f, .16f, .11f, strength, box);
        }

        static void Edge(Painter2D p, Rect inner, float radius, float right, float width, Vector2 light, float rest, float key, float back, float strength, Rect box)
        {
            var points = new List<Vector2>(); var normals = new List<Vector2>(); Outline(inner, Mathf.Max(1f, radius), Mathf.Max(1f, right), points, normals);
            p.lineCap = LineCap.Butt; p.lineWidth = width;
            for (int i = 0; i < points.Count; i++)
            {
                int j = (i + 1) % points.Count; var a = points[i]; var b = points[j]; var mid = (a + b) * .5f;
                // how much the edge faces the light, fading with distance from the lit corner on the long straight sides
                var n = (normals[i] + normals[j]).normalized; float d = Vector2.Dot(n, light);
                float x = Mathf.InverseLerp(box.xMin, box.xMax, mid.x), y = Mathf.InverseLerp(box.yMin, box.yMax, mid.y);
                float near = Mathf.Pow(Mathf.Max(0f, d), 2f) * Mathf.Lerp(1f, .25f, (x + y) * .5f);
                float far = Mathf.Pow(Mathf.Max(0f, -d), 2f) * Mathf.Lerp(.25f, 1f, (x + y) * .5f);
                var tint = Color.Lerp(InteractTheme.Accent, InteractTheme.Accent2, x);
                var c = Color.Lerp(tint, Color.white, near); c.a = Mathf.Clamp01(rest + near * key + far * back) * strength;
                p.strokeColor = c; p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
            }
        }
    }

    sealed class InteractGlassSwitch : MonoBehaviour
    {
        void Update()
        {
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys != null && keys.f9Key.wasPressedThisFrame) InteractGlass.NextLook();
        }
    }
}
