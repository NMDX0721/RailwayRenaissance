using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    // Marks an object that shows a floating name tag (with a small hand cursor) when the pointer is over it (Train Sim World style).
    public sealed class HoloLabelTarget : MonoBehaviour
    {
        public string label = "";
        public string hint = "";   // optional second line, e.g. the action
    }

    // The crosshair of crosshair mode (Ctrl): a centre dot with four short ticks that part and turn aqua inside a broken ring when
    // something in reach answers (set by HoloAction / label hits each frame). While dragging it also shows the hand dot. Mouse mode shows none.
    public sealed class HoloCrosshair : MonoBehaviour
    {
        public static bool Hot;
        VisualElement dot; float k; Spring ready; bool preview;

        void Build()
        {
            if (dot != null && dot.panel != null) return;
            dot = T.Fill(); InteractLayer.Sheet("crosshair", InteractLayer.Hud + 2).Add(dot);
            dot.generateVisualContent += ctx =>
            {
                var size = new Vector2(dot.layout.width, dot.layout.height); var c = size * .5f; var p = ctx.painter2D; float on = Mathf.Clamp01(k);
                var ink = Color.Lerp(Color.white, T.Accent, on);
                T.Disc(p, c, 3.8f, T.Fade(T.Shade, .75f)); T.Disc(p, c, 2.2f, ink);
                float gap = Mathf.Lerp(7f, 12f, k), length = Mathf.Lerp(7f, 6f, on);
                for (int i = 0; i < 4; i++)
                {
                    var u = i == 0 ? Vector2.up : i == 1 ? Vector2.right : i == 2 ? Vector2.down : Vector2.left;
                    T.Poly(p, new[] { c + u * gap, c + u * (gap + length) }, T.Fade(T.Shade, .7f), 4f);
                    T.Poly(p, new[] { c + u * gap, c + u * (gap + length) }, T.Fade(ink, .95f), 1.8f);
                }
                if (on > .01f) { T.Ring(p, c, Mathf.Lerp(12f, 25f, k), T.Fade(T.Accent, on * .9f), 1.6f, 20f, 70f); T.Ring(p, c, Mathf.Lerp(12f, 25f, k), T.Fade(T.Accent, on * .9f), 1.6f, 110f, 160f); T.Ring(p, c, Mathf.Lerp(12f, 25f, k), T.Fade(T.Accent, on * .9f), 1.6f, 200f, 250f); T.Ring(p, c, Mathf.Lerp(12f, 25f, k), T.Fade(T.Accent, on * .9f), 1.6f, 290f, 340f); }
                if (AimInput.Holding)
                {
                    var at = AimInput.Position; var hand = new Vector2(at.x / Mathf.Max(1, Screen.width) * size.x, (1f - at.y / Mathf.Max(1, Screen.height)) * size.y);
                    if ((hand - c).magnitude > 4f) { T.Poly(p, new[] { c, hand }, T.Fade(T.Text, .4f), 1.2f); T.Glow(p, hand, 8f, T.Accent, .9f); T.Disc(p, hand, 6.5f, T.Fade(T.Shade, .8f)); T.Disc(p, hand, 4.5f, T.Text); }
                }
            };
        }

        void LateUpdate()
        {
            if (preview) return;
            Build();
            k = Mathf.Max(0f, ready.Step(Hot ? 1 : 0, Time.unscaledDeltaTime, 4.5f, .45f)); Hot = false;
            bool on = AimInput.Locked;
            dot.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on) dot.MarkDirtyRepaint();
        }

        // review captures
        public void Preview(bool hot) { preview = true; Build(); k = hot ? 1f : 0f; dot.style.display = DisplayStyle.Flex; dot.MarkDirtyRepaint(); }
        public void ClearPreview() { preview = false; dot?.RemoveFromHierarchy(); dot = null; }

        void OnDisable() { dot?.RemoveFromHierarchy(); dot = null; }
    }

    // Name tag and hand cursor on the control under the pointer; one instance in the scene. Needs a collider on the target.
    public sealed class HoloLabelCursor : MonoBehaviour
    {
        public float maxDistance = 3.5f;
        Camera cam; VisualElement root, labelTag, mark, art; Label title, sub; float alpha, drawn = 1f; bool leftward;
        HoloLabelTarget current; Vector3 anchor;

        void Start()
        {
            if (GetComponent<HoloCrosshair>() == null) gameObject.AddComponent<HoloCrosshair>();
            cam = Camera.main;
        }

        void Build()
        {
            if (root != null && root.panel != null) return;
            root = T.Fill(); InteractLayer.Sheet("hover", InteractLayer.Hover).Add(root); root.style.opacity = 0f;
            // an open ring on the control, a leader line out of it, and the name floating over its own line of light
            mark = T.Absolute(); mark.style.width = 0; mark.style.height = 0; root.Add(mark);
            labelTag = InteractGlass.Dress(T.Absolute(), 18f); T.Pad(labelTag, 16f, 7f); labelTag.style.top = -92; mark.Add(labelTag); title = T.Label("", T.Title + 2, T.Text, true); labelTag.Add(title); sub = T.Label("", T.Small, T.TextSoft); labelTag.Add(sub);
            art = T.Absolute(); mark.Add(art);
            art.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; float side = leftward ? -1f : 1f;
                T.Glow(p, Vector2.zero, 18f, T.Accent, .6f);
                T.Ring(p, Vector2.zero, 25f, T.Edge, 6f); T.Ring(p, Vector2.zero, 25f, T.Accent, 2.5f, 20f, 160f); T.Ring(p, Vector2.zero, 25f, T.Accent, 2.5f, 200f, 340f);
                T.Orbit(p, Vector2.zero, 34f + (1f - drawn) * 22f, T.Accent2, Time.unscaledTime * 38f + (1f - drawn) * 160f, .85f * drawn);
                var elbow = Vector2.Lerp(new Vector2(18f * side, -18f), new Vector2(46f * side, -46f), Mathf.Clamp01(drawn * 2f));   // the leader draws itself out
                T.Poly(p, new[] { new Vector2(18f * side, -18f), elbow }, T.Edge, 5f); T.Poly(p, new[] { new Vector2(18f * side, -18f), elbow }, T.Text, 2f);
                T.Beam(p, elbow, elbow + new Vector2(190f * side * Mathf.Clamp01(drawn * 2f - 1f), 0f), 3.5f, 1f, T.Accent, T.Fade(T.Accent2, 0f)); T.Node(p, elbow, 3.2f, T.Accent);
                var h = new Vector2(30f * side, 32f); InteractGlyph.Draw(p, h, 17f, InteractGesture.Hand, T.Edge); InteractGlyph.Draw(p, h, 15f, InteractGesture.Hand, T.Text);
            };
        }

        void Update()
        {
            if (cam == null) { cam = Camera.main; if (cam == null) return; }
            var mouse = Mouse.current; var aim = AimInput.Position; HoloLabelTarget hit = null; Collider under = null;
            if (mouse != null && !ChoiceCard.Open && !FlowChartView.Open && !InteractPanel.ModalShown && !HoloAction.Focusing && !PromptFocus.Busy && !InteractPanel.PointerOver(new Vector2(aim.x, Screen.height - aim.y)) && Physics.Raycast(cam.ScreenPointToRay(aim), out var h, maxDistance, ~0, QueryTriggerInteraction.Ignore))
            { hit = h.collider.GetComponentInParent<HoloLabelTarget>(); under = h.collider; }
            if (hit != null && PromptFocus.Crowded(cam.WorldToScreenPoint(under.bounds.center))) { hit = null; alpha = 0f; }     // a tag gives way to anything that can be done
            if (hit != null) { HoloCrosshair.Hot = true; current = hit; anchor = under.bounds.center; }
            alpha = Mathf.MoveTowards(alpha, hit != null ? 1 : 0, Time.unscaledDeltaTime * 4.5f);
            if (current == null || alpha <= 0) { if (root != null) root.style.opacity = 0f; return; }
            Show(cam, current, anchor, alpha);
        }

        void Show(Camera c, HoloLabelTarget target, Vector3 at, float visible)
        {
            Build();
            title.text = target.label; sub.text = target.hint ?? ""; sub.style.display = string.IsNullOrEmpty(target.hint) ? DisplayStyle.None : DisplayStyle.Flex;
            if (c.WorldToViewportPoint(at).z < 0) { root.style.opacity = 0f; return; }
            var p = InteractLayer.ToPanel(c, root.parent, at);
            mark.style.left = p.x; mark.style.top = p.y + (1f - visible) * 10f; root.style.opacity = visible;
            leftward = p.x > InteractLayer.Size(root.parent).x * .74f;                   // near the right edge the name opens leftwards
            labelTag.style.left = leftward ? StyleKeyword.Auto : (StyleLength)46f; labelTag.style.right = leftward ? (StyleLength)46f : StyleKeyword.Auto;
            labelTag.style.alignItems = leftward ? Align.FlexEnd : Align.FlexStart; labelTag.style.top = string.IsNullOrEmpty(target.hint) ? -108f : -134f;
            drawn = visible; labelTag.style.translate = new Translate((1f - InteractEase.Back(Mathf.Clamp01(visible))) * (leftward ? 36f : -36f), 0f);
            art.MarkDirtyRepaint();
        }

        // review captures
        public void Preview(Camera c, HoloLabelTarget target)
        {
            var col = target.GetComponentInChildren<Collider>();
            Show(c, target, col != null ? col.bounds.center : target.transform.position, 1f);
        }

        public void ClearPreview() { root?.RemoveFromHierarchy(); root = null; }
        void OnDisable() => ClearPreview();
    }
}
