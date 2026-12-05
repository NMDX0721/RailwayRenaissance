using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.Cab
{
    // Floating holographic control surface in the saloon aisle. A small pulsing node is visible from afar; walking up to it
    // unfolds a thin-line panel (light modes, brightness, zones). Pointer-driven: the mouse ray is intersected with the panel plane,
    // so it works without a GraphicRaycaster/EventSystem. Replaces the old IMGUI review panel.
    // Draws world-space UI on top of scene geometry (ZTest Always) so cards never clip into seats or walls.
    public static class HoloUi
    {
        static Material onTop;
        public static void OnTop(GameObject root)
        {
            if (onTop == null)
            {
                onTop = new Material(Canvas.GetDefaultCanvasMaterial()) { name = "HoloUi_OnTop", hideFlags = HideFlags.HideAndDontSave };
                onTop.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always); onTop.renderQueue = 3900;    // after the world text of the wall displays
            }
            foreach (var g in root.GetComponentsInChildren<Graphic>(true)) if (g.material == null || g.material.shader == null || !g.material.shader.name.EndsWith("HoloGlass")) g.material = onTop;
        }
    }

    public sealed class SaloonHoloPanel : MonoBehaviour
    {
        const float W = 640, H = 400, Unit = .0008f, Lift = 96;
        public bool wallMounted; public Vector3 wallFacing = Vector3.forward;   // wallFacing: direction the screen looks (into the saloon)
        static readonly Color Ice = new Color(.90f, .98f, 1f), Dim = new Color(.90f, .98f, 1f, .38f), Aqua = RailwayRenaissance.UI.Interact.InteractTheme.Accent, Shade = RailwayRenaissance.UI.Interact.InteractTheme.Shade;
        public float nodeDistance = 7f, openDistance = 2.1f;
        Camera cam; CabInteriorLighting lighting;
        RectTransform root, content; CanvasGroup contentGroup;
        Image node, nodeRing, ripple, topLine, knob, trackFill;
        Text status;
        Font font;
        float open, nodePulse, rippleT = 1, typed;
        string statusFull = "";
        Vector2 rippleAt;
        bool dragging;
        sealed class Btn { public RectTransform rt; public Image outline, fill, dot; public Graphic label; public float hover; public System.Action click; public System.Func<bool> active; public Image ring; public float hold, held; }
        readonly System.Collections.Generic.List<Btn> buttons = new System.Collections.Generic.List<Btn>();
        internal static Sprite ringSprite, fillSprite, circleSprite, ringCircleSprite;
        const float SliderX0 = -250, SliderX1 = 250, SliderY = -92;
        Material glass; Text brightness;

        static Sprite MakeSprite(int size, System.Func<float, float, float> alpha, Vector4 border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(alpha((x + .5f) / size, (y + .5f) / size))));
            tex.Apply(); tex.hideFlags = HideFlags.HideAndDontSave;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, border);
        }
        // Rounded box in unit space: ring when thick>0 (edge band), filled when thick<=0.
        static float RoundBox(float u, float v, float r, float thick, float px)
        {
            float x = Mathf.Abs(u - .5f), y = Mathf.Abs(v - .5f), half = .5f - r;
            float dx = Mathf.Max(x - half, 0), dy = Mathf.Max(y - half, 0);
            float d = Mathf.Sqrt(dx * dx + dy * dy) - r;      // <0 inside
            float inside = Mathf.Clamp01(.5f - d / px);
            return thick <= 0 ? inside : Mathf.Min(inside, Mathf.Clamp01(.5f + (d + thick) / px));
        }
        internal static void BuildSprites()
        {
            if (ringSprite != null) return;
            ringSprite = MakeSprite(128, (u, v) => RoundBox(u, v, .18f, .014f, 1f / 128f), new Vector4(34, 34, 34, 34));
            fillSprite = MakeSprite(128, (u, v) => RoundBox(u, v, .18f, 0, 1f / 128f), new Vector4(34, 34, 34, 34));
            circleSprite = MakeSprite(64, (u, v) => RoundBox(u, v, .5f, 0, 1f / 64f), Vector4.zero);
            ringCircleSprite = MakeSprite(128, (u, v) => RoundBox(u, v, .5f, .03f, 1f / 128f), Vector4.zero);
        }

        Image Img(string n, Transform p, Sprite s, Color c, Vector2 pos, Vector2 size, bool sliced = false)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)); go.layer = gameObject.layer; go.transform.SetParent(p, false);
            var img = go.GetComponent<Image>(); img.sprite = s; img.color = c; img.raycastTarget = false; if (sliced) img.type = Image.Type.Sliced;
            var rt = img.rectTransform; rt.anchoredPosition = pos; rt.sizeDelta = size; return img;
        }
        Text Txt(string n, Transform p, string text, int size, Color c, Vector2 pos, Vector2 box, TextAnchor a)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)); go.layer = gameObject.layer; go.transform.SetParent(p, false);
            var shadow = go.AddComponent<Shadow>(); shadow.effectColor = new Color(Shade.r, Shade.g, Shade.b, .9f); shadow.effectDistance = new Vector2(1.5f, -2.5f);
            var rim = go.AddComponent<Outline>(); rim.effectColor = new Color(Shade.r, Shade.g, Shade.b, .75f); rim.effectDistance = new Vector2(1.2f, 1.2f);
            var t = go.GetComponent<Text>(); t.font = font; t.text = text; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var rt = t.rectTransform; rt.anchoredPosition = pos; rt.sizeDelta = box; return t;
        }
        // a round bead of glass carrying a line icon, its name underneath
        void AddButton(string label, Vector2 pos, Vector2 size, System.Action click, System.Func<bool> active, RailwayRenaissance.UI.Interact.Icon icon, float hold = 0)
        {
            var b = new Btn { click = click, active = active, hold = hold };
            b.fill = Img(label + "_fill", content, circleSprite, new Color(1, 1, 1, .12f), pos, size); b.rt = b.fill.rectTransform;
            b.outline = Img(label + "_rim", content, ringCircleSprite, Dim, pos, size + new Vector2(8, 8));
            b.dot = Img(label + "_lit", content, circleSprite, Aqua, pos + new Vector2(0, size.y / 2 + 14), new Vector2(8, 8));
            if (hold > 0) { b.ring = Img(label + "_ring", content, ringCircleSprite, Aqua, pos, size * 1.3f); b.ring.type = Image.Type.Filled; b.ring.fillMethod = Image.FillMethod.Radial360; b.ring.fillAmount = 0; }
            var picture = Img(label + "_icon", content, RailwayRenaissance.UI.Interact.InteractIcon.Sprite(icon), Color.white, pos, size * .62f);
            var under = picture.gameObject.AddComponent<Shadow>(); under.effectColor = new Color(Shade.r, Shade.g, Shade.b, .85f); under.effectDistance = new Vector2(1.5f, -2.5f);
            b.label = picture;
            Txt(label + "_tag", content, label, 17, Ice, pos + new Vector2(0, -size.y / 2 - 20), new Vector2(Mathf.Max(70, label.Length * 20 + 24), 22), TextAnchor.MiddleCenter);
            buttons.Add(b);
        }

        void Start() { Build(); }

        // Editor review hook: build and fully open the panel for a still render.
        public void PreviewOpen(Camera c) { Build(); cam = c; open = 1; LateUpdate(); }

        void Build()
        {
            if (root != null) return;
            cam = Camera.main; lighting = FindAnyObjectByType<CabInteriorLighting>();
            if (lighting != null) lighting.SetReviewControls(false);
            font = Resources.Load<Font>("Fonts/MiSans-Semibold"); if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildSprites();
            var cgo = new GameObject("Holo_Canvas", typeof(RectTransform), typeof(Canvas)); cgo.layer = gameObject.layer; cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = cam; canvas.sortingOrder = 30;    // above the wall displays it opens over
            root = canvas.GetComponent<RectTransform>(); root.sizeDelta = new Vector2(W, H); root.localScale = Vector3.one * Unit;
            node = Img("Node", root, circleSprite, Ice, Vector2.zero, new Vector2(16, 16));
            nodeRing = Img("NodeRing", root, ringCircleSprite, Dim, Vector2.zero, new Vector2(30, 30));
            var cont = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup)); cont.layer = gameObject.layer; cont.transform.SetParent(root, false);
            content = cont.GetComponent<RectTransform>(); content.sizeDelta = new Vector2(W, H); content.anchoredPosition = new Vector2(0, Lift); contentGroup = cont.GetComponent<CanvasGroup>();
            var shader = Resources.Load<Shader>("Shaders/HoloGlass");
            var pane = Img("Glass", content, null, Color.white, new Vector2(0, -6), new Vector2(704, 456));
            if (shader != null && shader.isSupported)
            {
                glass = new Material(shader) { name = "HoloGlass_Panel", hideFlags = HideFlags.HideAndDontSave, renderQueue = 3900 };
                glass.SetVector("_Size", new Vector4(704, 456)); glass.SetFloat("_Radius", 46); pane.material = glass;
                if (cam != null) UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).requiresColorTexture = true;   // what the glass looks through
            }
            else { pane.sprite = fillSprite; pane.type = Image.Type.Sliced; pane.color = new Color(.12f, .19f, .40f, .55f); }
            topLine = Img("TopLine", content, fillSprite, Aqua, new Vector2(0, H / 2 - 62), new Vector2(W - 60, 2f));
            Txt("Title", content, "客舱照明", 34, Ice, new Vector2(-W / 2 + 34 + 150, H / 2 - 34), new Vector2(300, 40), TextAnchor.MiddleLeft);
            Txt("Sub", content, "光环境", 15, new Color(Ice.r, Ice.g, Ice.b, .6f), new Vector2(W / 2 - 34 - 130, H / 2 - 36), new Vector2(260, 20), TextAnchor.MiddleRight);
            string[] names = { "标准", "明亮", "柔和", "阅读", "应急" }; int[] modeIds = { 0, 1, 2, 3, 5 };   // night dimming is its own switch (the 夜间 button below), not one of these
            var icons = new[] { RailwayRenaissance.UI.Interact.Icon.Sun, RailwayRenaissance.UI.Interact.Icon.SunBright, RailwayRenaissance.UI.Interact.Icon.SunSoft, RailwayRenaissance.UI.Interact.Icon.Book, RailwayRenaissance.UI.Interact.Icon.Alert };
            for (int i = 0; i < 5; i++)
            {
                int mode = modeIds[i]; string nm = names[i];
                AddButton(nm, new Vector2(-250 + i * 125, 46), new Vector2(68, 68),
                    () => { if (lighting != null) lighting.SetSaloonMode((SaloonLightMode)mode); Say(nm + (mode == 5 ? " · 已接通" : " 模式")); },
                    () => lighting != null && (int)lighting.SaloonMode == mode, icons[i], mode == 5 ? .7f : 0);
            }
            AddButton("夜间", new Vector2(-76, -158), new Vector2(58, 58),
                () => { if (lighting != null) lighting.ToggleNightDim(); Say(lighting != null && lighting.NightDim ? "夜间档 已开启" : "夜间档 已关闭"); },
                () => lighting != null && lighting.NightDim, RailwayRenaissance.UI.Interact.Icon.Moon);
            brightness = Txt("BrLabel", content, "亮度", 16, new Color(Ice.r, Ice.g, Ice.b, .7f), new Vector2(-W / 2 + 34 + 120, SliderY + 28), new Vector2(240, 20), TextAnchor.MiddleLeft);
            Img("Dimmer", content, RailwayRenaissance.UI.Interact.InteractIcon.Sprite(RailwayRenaissance.UI.Interact.Icon.SunSoft), Ice, new Vector2(SliderX0 - 36, SliderY), new Vector2(30, 30));
            Img("Brighter", content, RailwayRenaissance.UI.Interact.InteractIcon.Sprite(RailwayRenaissance.UI.Interact.Icon.SunBright), Ice, new Vector2(SliderX1 + 36, SliderY), new Vector2(34, 34));
            Img("Track", content, circleSprite, new Color(1, 1, 1, .2f), new Vector2(0, SliderY), new Vector2(SliderX1 - SliderX0, 7));
            trackFill = Img("TrackFill", content, fillSprite, Aqua, new Vector2(SliderX0, SliderY), new Vector2(10, 7)); trackFill.rectTransform.pivot = new Vector2(0, .5f);
            knob = Img("Knob", content, circleSprite, Color.white, new Vector2(0, SliderY), new Vector2(26, 26));
            var heart = Img("KnobHeart", knob.transform, circleSprite, Aqua, Vector2.zero, new Vector2(11, 11)); heart.rectTransform.anchorMin = heart.rectTransform.anchorMax = new Vector2(.5f, .5f);
            AddButton("前区", new Vector2(-250, -158), new Vector2(58, 58), () => { if (lighting != null) lighting.SetPassengerZone(0, !lighting.PassengerZoneOn(0)); Say("前区 " + (lighting != null && lighting.PassengerZoneOn(0) ? "已开启" : "已关闭")); }, () => lighting != null && lighting.PassengerZoneOn(0), RailwayRenaissance.UI.Interact.Icon.ZoneFront);
            AddButton("后区", new Vector2(-163, -158), new Vector2(58, 58), () => { if (lighting != null) lighting.SetPassengerZone(1, !lighting.PassengerZoneOn(1)); Say("后区 " + (lighting != null && lighting.PassengerZoneOn(1) ? "已开启" : "已关闭")); }, () => lighting != null && lighting.PassengerZoneOn(1), RailwayRenaissance.UI.Interact.Icon.ZoneRear);
            status = Txt("Status", content, "", 14, new Color(Ice.r, Ice.g, Ice.b, .85f), new Vector2(W / 2 - 34 - 105, -158), new Vector2(210, 24), TextAnchor.MiddleRight);
            ripple = Img("Ripple", content, ringCircleSprite, new Color(Ice.r, Ice.g, Ice.b, 0), Vector2.zero, new Vector2(20, 20));
            Say("就绪");
            HoloUi.OnTop(cgo);
        }

        void Say(string s) { statusFull = s; typed = 0; }

        static float Back(float t) { const float c = 1.9f; t -= 1; return 1 + (c + 1) * t * t * t + c * t * t; }

        Vector2? PanelPoint()
        {
            var mouse = Mouse.current; if (mouse == null || cam == null) return null;
            var ray = cam.ScreenPointToRay(AimInput.Position);
            var plane = new Plane(-root.forward, root.position);
            if (!plane.Raycast(ray, out float d)) return null;
            var local = root.InverseTransformPoint(ray.GetPoint(d));
            return new Vector2(local.x, local.y - Lift);
        }

        void LateUpdate()
        {
            if (root == null) return;
            if (cam == null) { cam = Camera.main; if (cam == null) return; }
            var toCam = cam.transform.position - transform.position;
            float dist = new Vector2(toCam.x, toCam.z).magnitude;
            var flat = new Vector3(-toCam.x, 0, -toCam.z);
            // fixed to the wall, like a real screen; the side the viewer is on is the front (the turned tail car keeps the saved direction,
            // and its screen read back to front)
            if (wallMounted) root.rotation = Quaternion.LookRotation(Vector3.Dot(toCam, wallFacing) >= 0f ? -wallFacing : wallFacing, Vector3.up);
            else if (flat.sqrMagnitude > .0001f) root.rotation = Quaternion.LookRotation(flat, Vector3.up);
            nodePulse += Time.unscaledDeltaTime;
            float pulse = (nodePulse * .8f) % 1f;
            bool blocked = HoloAction.Occluded(cam.transform.position, transform.position, transform) || CabSight.Walled(cam.transform.position, transform.position, transform);   // a seat, wall or door in the way: no node dot, no panel
            float nodeAlpha = blocked ? 0f : Mathf.Clamp01((nodeDistance - dist) / 2f) * (1 - open);
            node.color = new Color(Ice.r, Ice.g, Ice.b, nodeAlpha);
            nodeRing.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(18, 64, pulse);
            nodeRing.color = new Color(Ice.r, Ice.g, Ice.b, nodeAlpha * (1 - pulse) * .6f);
            float target = dist < openDistance && !blocked ? 1 : 0;
            open = Mathf.MoveTowards(open, target, Time.unscaledDeltaTime * (target > open ? 2.4f : 3.2f));
            float e = open <= 0 ? 0 : open >= 1 ? 1 : Back(open);
            content.gameObject.SetActive(open > .001f);
            if (open <= .001f) return;
            content.localScale = new Vector3(Mathf.Max(e, .02f), Mathf.Max(Mathf.Clamp01(open * 1.6f) * e, .004f), 1);
            contentGroup.alpha = Mathf.Clamp01(open * 1.4f);
            topLine.rectTransform.sizeDelta = new Vector2((W - 60) * Mathf.Clamp01((open - .25f) / .5f), 1.5f);

            var p = PanelPoint(); var mouse = InteractPanel.ExternalShown ? null : Mouse.current;      // the tablet is up over the world: clicks are its
            bool pressed = mouse != null && mouse.leftButton.wasPressedThisFrame, held = mouse != null && mouse.leftButton.isPressed;
            bool interactive = open > .85f && p.HasValue && !PromptFocus.Taken(this);
            foreach (var b in buttons)
            {
                bool hot = interactive && Mathf.Abs(p.Value.x - b.rt.anchoredPosition.x) < b.rt.sizeDelta.x / 2 && Mathf.Abs(p.Value.y - b.rt.anchoredPosition.y) < b.rt.sizeDelta.y / 2;
                b.hover = Mathf.MoveTowards(b.hover, hot ? 1 : 0, Time.unscaledDeltaTime * 7f);
                bool on = b.active != null && b.active();
                var sc = Vector3.one * (1 + .05f * b.hover);
                b.rt.localScale = sc; b.label.rectTransform.localScale = sc;
                b.outline.rectTransform.localScale = sc;
                b.outline.color = on ? Aqua : Color.Lerp(Dim, Ice, b.hover);
                b.fill.color = on ? new Color(Aqua.r, Aqua.g, Aqua.b, .48f) : new Color(1, 1, 1, .12f + .12f * b.hover);
                b.dot.color = new Color(Aqua.r, Aqua.g, Aqua.b, on ? 1 : 0);
                b.label.color = Color.white;
                if (b.hold > 0)
                {
                    b.held = hot && held ? Mathf.Min(1, b.held + Time.unscaledDeltaTime / b.hold) : 0;
                    b.ring.fillAmount = b.held; b.ring.color = new Color(Ice.r, Ice.g, Ice.b, b.held > 0 ? 1 : 0);
                    if (hot && held) CabHands.Hold(RailwayRenaissance.Characters.HandGesture.Press, b.rt.position);
                    if (hot && held && b.held >= 1) { b.held = 0; b.click?.Invoke(); rippleAt = p.Value; rippleT = 0; }
                }
                else if (hot && pressed) { CabHands.Tap(b.rt.position); b.click?.Invoke(); rippleAt = p.Value; rippleT = 0; }
            }
            float v = lighting != null ? lighting.SaloonBrightness : 1f;
            if (interactive && pressed && Mathf.Abs(p.Value.y - SliderY) < 22 && p.Value.x > SliderX0 - 14 && p.Value.x < SliderX1 + 14) dragging = true;
            if (!held) dragging = false;
            if (dragging) { AimInput.Hold(); PromptFocus.Grip(this); CabHands.Hold(RailwayRenaissance.Characters.HandGesture.Pinch, knob.rectTransform.position); }
            if (dragging && p.HasValue && lighting != null)
            {
                v = Mathf.Lerp(.2f, 1.3f, Mathf.InverseLerp(SliderX0, SliderX1, p.Value.x)); lighting.SetSaloonBrightness(v);
                Say("亮度 " + Mathf.RoundToInt(v * 100) + "%");
            }
            float kx = Mathf.Lerp(SliderX0, SliderX1, Mathf.InverseLerp(.2f, 1.3f, v));
            knob.rectTransform.anchoredPosition = new Vector2(kx, SliderY);
            knob.rectTransform.sizeDelta = Vector2.one * (dragging ? 32 : 26);
            trackFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(kx - SliderX0, 1), 7);
            brightness.text = "亮度 " + Mathf.RoundToInt(v * 100) + "%";
            if (rippleT < 1)
            {
                rippleT = Mathf.Min(1, rippleT + Time.unscaledDeltaTime * 2.2f);
                ripple.rectTransform.anchoredPosition = rippleAt; ripple.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(16, 110, rippleT);
                ripple.color = new Color(Ice.r, Ice.g, Ice.b, (1 - rippleT) * .7f);
            }
            else ripple.color = new Color(Ice.r, Ice.g, Ice.b, 0);
            typed = Mathf.Min(statusFull.Length, typed + Time.unscaledDeltaTime * 36f);
            status.text = statusFull.Substring(0, Mathf.FloorToInt(typed));
        }
    }
}
