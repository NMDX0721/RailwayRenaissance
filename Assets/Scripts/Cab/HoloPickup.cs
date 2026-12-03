using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RailwayRenaissance.Cab
{
    // A prop the player can take off its mount and hold in front of the camera (what you see is what you can pick up).
    // Toggle() (wired to a HoloAction) picks it up or puts it back. Holding a prop with pages shows a readable overlay; click or Space turns the page, Esc puts it back.
    public sealed class HoloPickup : MonoBehaviour
    {
        public Transform item;
        public Vector3 heldOffset = new Vector3(.16f, -.12f, .5f); public Vector3 heldEuler = new Vector3(-15, 180, 0);
        [TextArea] public string[] pages;
        public string title = "";
        Vector3 homePos; Quaternion homeRot; Transform homeParent; bool held; Camera cam;
        Canvas canvas; Text body, foot; int page;

        public bool IsHeld => held;
        static HoloPickup reading;
        public static bool Reading => reading != null && reading.held && reading.isActiveAndEnabled;

        void Awake() { if (item == null) item = transform; homePos = item.position; homeRot = item.rotation; homeParent = item.parent; }

        public void Toggle()
        {
            if (cam == null) cam = Camera.main; if (cam == null) return;
            held = !held; if (pages != null && pages.Length > 0) reading = held ? this : null;
            if (held) { item.SetParent(cam.transform, false); item.localPosition = heldOffset; item.localRotation = Quaternion.Euler(heldEuler); page = 0; }
            else { item.SetParent(homeParent, true); item.position = homePos; item.rotation = homeRot; }
            if (pages != null && pages.Length > 0) { Ensure(); canvas.gameObject.SetActive(held); Refresh(); }
        }

        void Ensure()
        {
            if (canvas != null) return;
            var font = Resources.Load<Font>("Fonts/MiSans-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Readable_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)); go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 70;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = .5f;
            // reading is its own state: the right side of the picture falls into the same dusk the dialogs use, edge to edge
            var bg = new GameObject("Sheet", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)); bg.transform.SetParent(go.transform, false);
            var im = bg.GetComponent<Image>(); im.sprite = Dusk(); im.raycastTarget = false;
            var r = im.rectTransform; r.anchorMin = new Vector2(.30f, 0f); r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            Text T(string n, int size, Color c, TextAnchor a, Vector2 pos, Vector2 box)
            {
                var o = new GameObject(n, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)); o.transform.SetParent(go.transform, false);
                o.AddComponent<Shadow>().effectColor = new Color(0f, .02f, .08f, .8f);
                var t = o.GetComponent<Text>(); t.font = font; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false; t.supportRichText = true;
                var rt = t.rectTransform; rt.anchoredPosition = pos + new Vector2(300, 0); rt.sizeDelta = box; return t;
            }
            T("Title", 38, RailwayRenaissance.UI.Interact.InteractTheme.Accent, TextAnchor.MiddleCenter, new Vector2(0, 320), new Vector2(560, 60)).text = title;
            body = T("Body", 26, new Color(.96f, .98f, 1f), TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(560, 560));
            foot = T("Foot", 20, new Color(.80f, .88f, .96f, .85f), TextAnchor.MiddleCenter, new Vector2(0, -340), new Vector2(560, 36));
        }

        static Sprite dusk;
        static Sprite Dusk()
        {
            if (dusk != null) return dusk;
            var tex = new Texture2D(128, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int x = 0; x < 128; x++)
            {
                float u = x / 127f; var c = Color.Lerp(new Color(.06f, .22f, .32f), new Color(.13f, .13f, .31f), u); c.a = .93f * Mathf.SmoothStep(0f, 1f, u / .5f);
                tex.SetPixel(x, 0, c); tex.SetPixel(x, 1, c);
            }
            tex.Apply(); return dusk = Sprite.Create(tex, new Rect(0, 0, 128, 2), new Vector2(.5f, .5f));
        }

        void Refresh() { if (body == null || pages == null || pages.Length == 0) return; body.text = pages[page]; foot.text = (page + 1) + " / " + pages.Length + "    点击翻页  ·  Esc 放回"; }

        void Update()
        {
            if (!held || pages == null || pages.Length == 0) return;
            var eye = Camera.main;
            if (eye != null)      // a hand at each side of what is being read
                for (int side = -1; side <= 1; side += 2)
                    CabHands.Hold(RailwayRenaissance.Characters.HandGesture.Hold, eye.transform.TransformPoint(new Vector3(side * .17f, -.16f, .44f)), 0f, 1f, side);
            var m = Mouse.current; var k = Keyboard.current;
            if (k != null && k.escapeKey.wasPressedThisFrame) { Toggle(); return; }
            if ((m != null && m.leftButton.wasPressedThisFrame) || (k != null && k.spaceKey.wasPressedThisFrame)) { page = (page + 1) % pages.Length; Refresh(); }
        }
    }
}
