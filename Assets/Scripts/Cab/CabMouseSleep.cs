using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace RailwayRenaissance.Cab
{
    // Something only a mouse can do: curl up in the nest and doze. The nest gets a second hold, "钻进去睡一觉", which answers only in the
    // mouse views; the view settles into the straw, the light goes down, and a click or a movement key wakes up again.
    [DefaultExecutionOrder(-140)]
    public sealed class CabMouseSleep : MonoBehaviour
    {
        const string NestTitle = "鼠窝";
        const float Settle = 1.2f;
        public static bool Asleep { get; private set; }

        sealed class Bed { public MouseWiggleToy nest; public MouseGrip straw; public GameObject grip; public System.Action<int> chosen; }
        readonly System.Collections.Generic.List<Bed> beds = new System.Collections.Generic.List<Bed>();
        Camera cam;
        Vector3 wokePosition, bedPosition; Quaternion wokeRotation, bedRotation;
        float since; VisualElement sheet, shade; Label words;

        void Start()
        {
            foreach (var toy in FindObjectsByType<MouseWiggleToy>(FindObjectsSortMode.None))
            {
                if (toy.title != NestTitle && toy.name.IndexOf("Nest", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                var shake = System.Array.Find(toy.GetComponentsInChildren<MouseGrip>(true), g => g.toy == toy && g.GetComponent<BoxCollider>() != null);
                if (shake == null) continue;
                var from = shake.GetComponent<BoxCollider>();
                var grip = new GameObject("Grip_Sleep"); grip.SetActive(false);
                grip.layer = shake.gameObject.layer;
                grip.transform.SetParent(shake.transform, false);
                // just above the straw, apart from the hold that only rustles it
                var box = grip.AddComponent<BoxCollider>(); box.isTrigger = from.isTrigger; box.center = from.center + Vector3.up * from.size.y * 1.1f; box.size = Vector3.Scale(from.size, new Vector3(.7f, .6f, .7f));
                var hold = grip.AddComponent<MouseGrip>(); hold.toy = toy; hold.part = 1; hold.gesture = MouseGesture.Hold; hold.word = "钻进去睡一觉";
                var bed = new Bed { nest = toy, straw = shake, grip = grip };
                bed.chosen = part => { if (part == 1) LieDown(bed); };
                toy.Clicked += bed.chosen; beds.Add(bed);
            }
            if (beds.Count > 0) CabPhysicsQueries.MarkDirty();
        }

        public int Beds => beds.Count;

        void LieDown(Bed bed)
        {
            if (Asleep || cam == null || cam.transform.parent == null || !AtoCameraViews.AsMouse) return;
            var t = cam.transform; var frame = t.parent;
            wokePosition = t.localPosition; wokeRotation = t.localRotation;
            var straw = frame.InverseTransformPoint(bed.straw.Anchor);
            var towards = wokePosition - straw; towards.y = 0f; towards = towards.sqrMagnitude > .0001f ? towards.normalized : Vector3.back;
            bedPosition = straw + towards * .05f + Vector3.up * .05f;
            bedRotation = Quaternion.LookRotation(-towards + Vector3.up * .15f, Vector3.up) * Quaternion.Euler(0f, 0f, 14f);     // head on one side
            Asleep = true; since = 0f;

            sheet = InteractLayer.Sheet("sleep", InteractLayer.Hover + 2); if (sheet == null) return;
            sheet.Clear();
            shade = InteractTheme.Fill(); shade.pickingMode = PickingMode.Ignore; shade.style.alignItems = Align.Center; shade.style.justifyContent = Justify.FlexEnd;
            words = InteractTheme.Label("Z…　点击或按移动键醒来", InteractTheme.Body + 4, InteractTheme.Text, true); words.style.marginBottom = 90f;
            shade.Add(words); sheet.Add(shade);
        }

        void Update()
        {
            if (cam == null) cam = Camera.main;
            bool offer = AtoCameraViews.AsMouse && !Asleep;
            foreach (var bed in beds)
                if (bed.grip != null && bed.grip.activeSelf != offer) { bed.grip.SetActive(offer); CabPhysicsQueries.MarkDirty(); }
            if (!Asleep || cam == null) return;
            if (!AtoCameraViews.AsMouse) { Wake(false); return; }          // another view was chosen: that view owns the camera now
            if (InteractPanel.ModalShown) return;
            since += Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (since < Settle) return;
            var keys = Keyboard.current; var mouse = Mouse.current;
            bool woke = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (keys != null)
                woke |= keys.wKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame
                     || keys.qKey.wasPressedThisFrame || keys.eKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame;
            if (woke) Wake(true);
        }

        void LateUpdate()
        {
            if (!Asleep || cam == null) return;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / Settle));
            float breath = Mathf.Sin(since * 1.6f) * .004f * e;
            cam.transform.localPosition = Vector3.Lerp(wokePosition, bedPosition, e) + Vector3.up * breath;
            cam.transform.localRotation = Quaternion.Slerp(wokeRotation, bedRotation, e);
            if (shade != null) shade.style.backgroundColor = new Color(.01f, .015f, .04f, .72f * e);
        }

        void Wake(bool back)
        {
            Asleep = false;
            if (back && cam != null) { cam.transform.localPosition = wokePosition; cam.transform.localRotation = wokeRotation; }
            shade?.RemoveFromHierarchy(); shade = null;
        }

        void OnDisable() { if (Asleep) Wake(true); }
        void OnDestroy() { foreach (var bed in beds) if (bed.nest != null) bed.nest.Clicked -= bed.chosen; }
    }
}
