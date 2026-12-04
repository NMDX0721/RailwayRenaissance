using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    // The ATC display on the desk, drawn live: speed with the limit on its dial, the target speed, the distance to the next stop
    // and the brake cylinder. One picture is drawn into a texture and shown by the displays at both ends of the train.
    public sealed class CabAtcDisplay : MonoBehaviour
    {
        public Vector4 faceRect = new Vector4(0f, 0f, 1f, 1f);      // where this screen's printed face sits in the atlas
        public int materialIndex = 1;

        public const int Width = 960, Height = 560;
        const float Top = 120f;
        static RenderTexture picture; static GameObject host; static Painting painting;
        static float next;

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            if (host == null || painting == null || !painting.Alive) Build();
            var renderer = GetComponent<Renderer>(); if (renderer == null) return;
            var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block, materialIndex);
            block.SetTexture("_LiveMap", picture); block.SetFloat("_Live", 1f); block.SetVector("_Rect", faceRect);
            renderer.SetPropertyBlock(block, materialIndex);
        }

        static void Build()
        {
            if (picture == null) { picture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "ATC_Display", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8 }; picture.Create(); }
            var source = Resources.Load<PanelSettings>("UI/TitleScreenPanelSettings");
            var settings = source != null ? Instantiate(source) : ScriptableObject.CreateInstance<PanelSettings>();
            settings.scaleMode = PanelScaleMode.ConstantPixelSize; settings.scale = 1f; settings.targetTexture = picture; settings.clearColor = true; settings.colorClearValue = new Color(.008f, .020f, .035f); settings.sortingOrder = 0;
            host = new GameObject("ATC_Display_Panel"); host.SetActive(false);
            var document = host.AddComponent<UIDocument>(); document.panelSettings = settings; host.SetActive(true);
            painting = new Painting(document.rootVisualElement);
        }

        void LateUpdate()
        {
            if (painting == null || Time.unscaledTime < next) return;
            next = Time.unscaledTime + .1f;
            var state = FindState();
            float speed = state != null ? Mathf.Abs(state.CurrentSpeedKmh) : 0f;
            float limit = AtoHud.Instance != null ? AtoHud.Instance.speedLimitKmh : 0f;
            float distance = state != null ? state.DistanceToNextStation : 0f;
            float brake = state != null ? Mathf.Clamp01(state.BrakeCylinderKpa / 400f) : 0f;
            painting.Show(speed, limit, distance, brake);
        }

        static CabEngineState cached;
        static CabEngineState FindState() => cached != null ? cached : cached = FindAnyObjectByType<CabEngineState>();

        sealed class Painting
        {
            readonly VisualElement root, dial; readonly Label value, status, target, distance;
            float speed, limit, brake;
            public bool Alive => root.panel != null;

            static Label Text(VisualElement parent, string text, float x, float y, float w, float h, int size, Color colour, TextAnchor anchor = TextAnchor.MiddleCenter)
            {
                var l = T.Label(text, size, colour, true); l.style.position = Position.Absolute; l.style.left = x; l.style.top = y; l.style.width = w; l.style.height = h;
                l.style.unityTextAlign = anchor; l.style.unityTextOutlineWidth = 0f; l.style.textShadow = new TextShadow(); parent.Add(l); return l;
            }

            public Painting(VisualElement owner)
            {
                root = T.Fill(); owner.Add(root);
                var face = T.Face(false); if (face != null) root.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromSDFFont(face));
                dial = T.Fill(); root.Add(dial); dial.generateVisualContent += Paint;
                var cyan = new Color(.42f, .88f, .96f); var soft = new Color(.62f, .78f, .86f);
                value = Text(root, "0", 130f, 340f, 280f, 112f, 108, Color.white);
                Text(root, "km/h", 170f, 446f, 200f, 40f, 34, soft);
                Text(root, "ATC", 548f, 34f, 120f, 62f, 50, cyan, TextAnchor.MiddleLeft);
                status = Text(root, "停车", 690f, 40f, 224f, 52f, 36, T.Good);
                Text(root, "目标", 566f, 134f, 120f, 106f, 36, soft, TextAnchor.MiddleLeft);
                target = Text(root, "--", 660f, 134f, 232f, 106f, 82, new Color(1f, .78f, .22f), TextAnchor.MiddleRight);
                Text(root, "距离", 566f, 266f, 120f, 106f, 36, soft, TextAnchor.MiddleLeft);
                distance = Text(root, "0000", 660f, 266f, 232f, 106f, 82, Color.white, TextAnchor.MiddleRight);
                Text(root, "制动缸", 548f, 398f, 200f, 44f, 30, soft, TextAnchor.MiddleLeft);
            }

            public void Show(float kmh, float cap, float metres, float cylinder)
            {
                speed = kmh; limit = cap; brake = cylinder;
                value.text = Mathf.RoundToInt(kmh).ToString();
                bool over = cap > 0f && kmh > cap + 1f;
                value.style.color = over ? T.Missed : Color.white;
                status.text = over ? "超速" : kmh > .5f ? "运行中" : "停车"; status.style.color = over ? T.Missed : kmh > .5f ? T.Good : T.Urgent;
                target.text = cap > 0f ? Mathf.RoundToInt(cap).ToString("000") : "---";
                distance.text = Mathf.Clamp(Mathf.RoundToInt(metres), 0, 9999).ToString("0000");
                dial.MarkDirtyRepaint();
            }

            void Paint(MeshGenerationContext ctx)
            {
                var p = ctx.painter2D; var c = new Vector2(270f, 294f); const float R = 222f;
                var line = new Color(.30f, .75f, .86f);
                Vector2 On(float v, float r) { float a = (150f + 240f * Mathf.Clamp01(v / Top)) * Mathf.Deg2Rad; return c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
                float Angle_(float v) => 150f + 240f * Mathf.Clamp01(v / Top);
                T.Disc(p, c, R - 34f, new Color(.03f, .08f, .13f));
                T.Ring(p, c, R, T.Fade(line, .9f), 5f, 150f, 390f);
                for (int v = 0; v <= (int)Top; v += 5)
                {
                    bool major = v % 20 == 0;
                    T.Poly(p, new[] { On(v, R - 4f), On(v, R - (major ? 30f : 16f)) }, T.Fade(line, major ? 1f : .55f), major ? 6f : 3f);
                }
                if (speed > .3f) T.Ring(p, c, R - 46f, limit > 0f && speed > limit + 1f ? T.Missed : new Color(.24f, .86f, .42f), 14f, 150f, Angle_(speed));
                if (limit > 0f)
                {
                    T.Ring(p, c, R + 12f, T.Missed, 8f, Angle_(limit), 390f);
                    var at = On(limit, R + 6f); T.Head(p, at, (c - at).normalized, 30f, new Color(1f, .78f, .22f));
                }
                var tip = On(speed, R - 18f);
                T.Poly(p, new[] { c, tip }, new Color(1f, .74f, .16f, .30f), 20f); T.Poly(p, new[] { c, tip }, new Color(1f, .78f, .22f), 10f);
                T.Disc(p, c, 20f, new Color(1f, .78f, .22f)); T.Disc(p, c, 8f, new Color(.03f, .08f, .13f));

                void Box(float x, float y, float w, float h, Color colour)
                {
                    p.strokeColor = colour; p.lineWidth = 3f; p.fillColor = new Color(.04f, .11f, .17f);
                    p.BeginPath(); p.MoveTo(new Vector2(x + 14f, y)); p.LineTo(new Vector2(x + w, y)); p.LineTo(new Vector2(x + w, y + h - 14f)); p.LineTo(new Vector2(x + w - 14f, y + h)); p.LineTo(new Vector2(x, y + h)); p.LineTo(new Vector2(x, y + 14f)); p.ClosePath(); p.Fill(); p.Stroke();
                }
                Box(548f, 134f, 366f, 106f, T.Fade(line, .8f)); Box(548f, 266f, 366f, 106f, T.Fade(line, .8f));
                Box(690f, 40f, 224f, 52f, T.Fade(line, .45f));
                T.Poly(p, new[] { new Vector2(540f, 108f), new Vector2(922f, 108f) }, T.Fade(line, .4f), 2f);
                for (int i = 0; i < 10; i++)
                {
                    float x = 548f + i * 37.4f; bool lit = brake > i / 10f + .02f;
                    p.fillColor = lit ? new Color(.30f, .92f, .48f) : new Color(.08f, .22f, .20f);
                    p.BeginPath(); p.MoveTo(new Vector2(x, 450f)); p.LineTo(new Vector2(x + 29f, 450f)); p.LineTo(new Vector2(x + 29f, 508f)); p.LineTo(new Vector2(x, 508f)); p.ClosePath(); p.Fill();
                }
            }
        }
    }
}
