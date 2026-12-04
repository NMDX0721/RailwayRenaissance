using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Interact
{
    // The single screen layer all interaction UI is drawn in. Consumers ask for their own full-screen sheet; `order` fixes what covers what.
    [DisallowMultipleComponent]
    public sealed class InteractLayer : MonoBehaviour
    {
        public const int Markers = 10, Prompts = 20, Hud = 30, Hover = 40, Choices = 50, Chart = 60;
        static InteractLayer instance;
        UIDocument document;

        public static InteractLayer Instance
        {
            get
            {
                if (instance == null) instance = FindAnyObjectByType<InteractLayer>();
                if (instance == null) instance = new GameObject("Interact_Layer").AddComponent<InteractLayer>();
                instance.Build(); return instance;
            }
        }
        public UIDocument Document { get { Build(); return document; } }
        public VisualElement Root => Document.rootVisualElement;

        void Build()
        {
            if (document != null) return;
            document = GetComponent<UIDocument>();
            if (document == null)
            {
                var source = Resources.Load<PanelSettings>("UI/TitleScreenPanelSettings");
                var settings = source != null ? Instantiate(source) : ScriptableObject.CreateInstance<PanelSettings>();
                settings.scaleMode = PanelScaleMode.ScaleWithScreenSize; settings.referenceResolution = new Vector2Int(1920, 1080);
                settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; settings.match = .5f; settings.sortingOrder = 58; settings.targetTexture = null;
                gameObject.SetActive(false);
                document = gameObject.AddComponent<UIDocument>(); document.panelSettings = settings;
                gameObject.SetActive(true);
            }
            var root = document.rootVisualElement; root.pickingMode = PickingMode.Ignore;
            var face = InteractTheme.Face(false);
            if (face != null) root.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromSDFFont(face));
        }

        public static VisualElement Sheet(string name, int order)
        {
            var root = Instance.Root;
            var existing = root.Q<VisualElement>(name);
            if (existing != null) return existing;
            var sheet = InteractTheme.Fill(); sheet.name = name; sheet.userData = order;
            int at = root.Children().Count(c => c.userData is int o && o <= order) + root.Children().Count(c => !(c.userData is int));
            root.Insert(Mathf.Min(at, root.childCount), sheet);
            return sheet;
        }

        public static Vector2 Size(VisualElement sheet) { var s = sheet.layout.size; return float.IsNaN(s.x) || s.x < 1f ? new Vector2(1920, 1080) : s; }

        public static Vector2 ToPanel(Camera cam, VisualElement sheet, Vector3 world)
        {
            var v = cam.WorldToViewportPoint(world); var s = Size(sheet); return new Vector2(v.x * s.x, (1f - v.y) * s.y);
        }

        // pointer position (screen pixels, origin bottom left) in sheet units
        public static Vector2 FromScreen(VisualElement sheet, Vector2 screen)
        {
            var s = Size(sheet); return new Vector2(screen.x / Mathf.Max(1, Screen.width) * s.x, (1f - screen.y / Mathf.Max(1, Screen.height)) * s.y);
        }
    }
}
