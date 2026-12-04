using System.Collections.Generic;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.Cab
{
    // A morsel on the floor by a nest: nibble it where it lies, or take it in the mouth and carry it home.
    public sealed class MouseCrumb : MouseToy
    {
        public MouseLife owner; public Transform morsel; public Transform home; public Vector3 strawLocal;
        // the nest's straw, wherever the train has carried it
        public Vector3 straw => home.TransformPoint(strawLocal);
        public GameObject eat, carry;
        int bites; Vector3 lay; Quaternion lain; float shake, borne;
        public bool Carried { get; private set; }
        public bool Gone { get; private set; }

        public override void Click(int part)
        {
            if (Gone || Carried) return;
            if (part == 0)
            {
                MousePaws.Nibble(morsel.position);
                bites++; shake = .35f; CabFeel.Sound(CabNoise.Rustle, morsel.position, .6f); CabFeel.Sound(CabNoise.Tick, morsel.position, .5f); CabFeel.Knock(morsel.position, 1.6f);
                morsel.localScale = Vector3.one * (1f - .28f * bites);
                if (bites >= 3) { Finish(); InteractRecord.Add("mouse.ate"); owner.Say("吃掉了，味道不错"); }
            }
            else Take();
        }

        public void Take()
        {
            var cam = Camera.main; if (cam == null || owner.Carrying != null) return;
            Carried = true; borne = 0f; owner.Carrying = this; lay = morsel.localPosition; lain = morsel.localRotation;
            morsel.SetParent(cam.transform, true); CabFeel.Sound(CabNoise.Click, morsel.position, .4f); owner.Say("叼起来了，带回窝里藏好");
        }

        public void Drop()
        {
            if (!Carried) return; Carried = false; owner.Carrying = null;
            morsel.SetParent(transform, true); morsel.localPosition = lay; morsel.localRotation = lain;
        }

        void Finish() { Gone = true; if (morsel != null) morsel.gameObject.SetActive(false); }

        public override void Step(float dt)
        {
            if (Gone) { if (eat.activeSelf) { eat.SetActive(false); carry.SetActive(false); CabPhysicsQueries.MarkDirty(); } return; }
            bool offer = AtoCameraViews.AsMouse && !Carried && owner.Carrying == null;
            if (eat.activeSelf != offer) { eat.SetActive(offer); carry.SetActive(offer); CabPhysicsQueries.MarkDirty(); }
            if (shake > 0f) { shake -= dt; morsel.localRotation = Quaternion.Euler(0f, Mathf.Sin(shake * 60f) * 14f, 0f); }
            if (!Carried) return;
            var cam = Camera.main; if (cam == null || !AtoCameraViews.AsMouse) { Drop(); return; }
            var mouth = new Vector3(0f, -.04f, .11f) + Vector3.up * (Mathf.Sin(Time.unscaledTime * 9f) * .002f);
            morsel.localPosition = Vector3.MoveTowards(morsel.localPosition, mouth, dt * 1.5f);
            borne += dt;
            MousePaws.Carry(morsel.position);
            if (borne > .6f && (cam.transform.position - straw).sqrMagnitude < .0256f)      // at the nest, not merely beside it
            {
                Carried = false; owner.Carrying = null; owner.Hidden++;
                morsel.SetParent(home, true); morsel.position = straw + new Vector3(((owner.Hidden % 3) - 1) * .025f, .006f, 0f); Gone = true;
                CabFeel.Sound(CabNoise.Rustle, straw, .7f); InteractRecord.Add("mouse.stored"); owner.Say($"藏进窝里了 · 存粮 {owner.Hidden}");
            }
        }
    }

    // The small things a mouse does for itself: food by each nest, and screwing up its eyes when a lamp comes on.
    public sealed class MouseLife : MonoBehaviour
    {
        public readonly List<MouseCrumb> Crumbs = new List<MouseCrumb>();
        public MouseCrumb Carrying; public int Hidden;
        public int Flinches { get; private set; }
        public float Lamplight => light;      // what the lamps about the mouse add up to
        InteractPanel note; string line = ""; float noteFor;
        Light[] lamps; float next, light = -1f, flinch = 1f; Vector3 lookedFrom; VisualElement top, bottom;

        void Start()
        {
            foreach (var nest in FindObjectsByType<MouseWiggleToy>(FindObjectsSortMode.None))
            {
                if (nest.title != "鼠窝" && nest.name.IndexOf("Nest", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                var grip = System.Array.Find(nest.GetComponentsInChildren<MouseGrip>(true), g => g.toy == nest && g.GetComponent<BoxCollider>() != null);
                var look = nest.GetComponentInChildren<Renderer>(); if (grip == null || look == null) continue;
                var straw = grip.Anchor;
                var aisle = transform.root; var motion = FindAnyObjectByType<CabRailMotion>(); if (motion == null) continue;
                var frame = motion.Vehicle; var local = frame.InverseTransformPoint(straw);
                for (int i = 0; i < 2; i++)
                {
                    var at = frame.TransformPoint(new Vector3(local.x - Mathf.Sign(local.x) * (.17f + .05f * i), local.y + .12f, local.z + (i == 0 ? -.09f : .1f)));
                    float floor = Physics.Raycast(at, -frame.up, out var hit, .5f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : .15f;
                    Crumbs.Add(Make(nest, look, grip.gameObject.layer, at - frame.up * (floor - .012f), straw, frame));
                }
            }
            if (Crumbs.Count > 0) CabPhysicsQueries.MarkDirty();
        }

        MouseCrumb Make(MouseWiggleToy nest, Renderer look, int layer, Vector3 at, Vector3 straw, Transform frame)
        {
            var root = new GameObject("Mouse_Crumb") { layer = layer }; root.transform.SetPositionAndRotation(at, frame.rotation); root.transform.SetParent(nest.transform.parent, true);
            var morsel = new GameObject("Morsel") { layer = layer }.transform; morsel.SetPositionAndRotation(at, frame.rotation); morsel.SetParent(root.transform, true);
            var like = look.sharedMaterial;
            CabCrewService.Solid(PrimitiveType.Cube, "Biscuit", morsel, at, frame.rotation * Quaternion.Euler(0f, 24f, 4f), new Vector3(.032f, .014f, .026f), like, new Color(.86f, .62f, .25f), .1f);
            CabCrewService.Solid(PrimitiveType.Sphere, "Seed", morsel, at + frame.TransformDirection(new Vector3(.014f, .004f, .012f)), frame.rotation, new Vector3(.016f, .011f, .012f), like, new Color(.45f, .28f, .13f), .2f);
            var toy = root.AddComponent<MouseCrumb>(); toy.title = "碎饼干"; toy.owner = this; toy.morsel = morsel; toy.home = nest.transform; toy.strawLocal = nest.transform.InverseTransformPoint(straw);
            GameObject Hold(string word, int part, Vector3 centre, Vector3 size)
            {
                var g = new GameObject("Grip_Crumb_" + part) { layer = layer }; g.SetActive(false); g.transform.SetPositionAndRotation(at, frame.rotation); g.transform.SetParent(root.transform, true);
                var box = g.AddComponent<BoxCollider>(); box.center = centre; box.size = size;
                var grip = g.AddComponent<MouseGrip>(); grip.toy = toy; grip.part = part; grip.gesture = MouseGesture.Hold; grip.word = word; return g;
            }
            toy.eat = Hold("啃一口", 0, Vector3.zero, new Vector3(.055f, .03f, .05f));
            toy.carry = Hold("叼走藏起来", 1, Vector3.up * .042f, new Vector3(.045f, .03f, .04f));
            return toy;
        }

        public void Say(string text)
        {
            line = text; noteFor = 2.6f;
            if (note == null) { note = new InteractPanel(PanelDock.TopCenter, 400f, margin: 14f).Offset(0f, 118f); note.Text(() => line, InteractTheme.Body, InteractTheme.Text); }
            note.Refresh();
        }

        void Update()
        {
            if (note != null) { noteFor -= Time.unscaledDeltaTime; note.Refresh(); if (noteFor <= 0f) { note.Remove(); note = null; } }
            var cam = Camera.main; if (cam == null) return;
            if (!AtoCameraViews.AsMouse) { light = -1f; flinch = 1f; Squint(0f); return; }
            if (Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + .15f;
                lamps ??= FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                float now = 0f; var eye = cam.transform.position;
                foreach (var l in lamps) if (l != null && l.isActiveAndEnabled && l.type != LightType.Directional && (l.transform.position - eye).sqrMagnitude < 16f) now += l.intensity;
                // only a lamp coming on where the mouse is: moving about or changing views does not count
                if (light >= 0f && (eye - lookedFrom).sqrMagnitude < .01f && now > light + Mathf.Max(.12f, light * .12f)) Flinch();      // by day the skylights already add a good deal
                light = now; lookedFrom = eye;
            }
            if (flinch < 1f) { flinch = Mathf.Min(1f, flinch + Time.unscaledDeltaTime / 1.5f); Squint(flinch < .12f ? flinch / .12f : 1f - Mathf.SmoothStep(0f, 1f, (flinch - .3f) / .7f)); }
        }

        public void Flinch()
        {
            if (flinch < 1f) return; flinch = 0f; Flinches++;
            var cam = Camera.main; if (cam != null) { CabFeel.Knock(cam.transform.position, 3.2f); CabFeel.Sound(CabNoise.Tick, cam.transform.position, .5f); }
        }

        // eyelids closing from above and below
        void Squint(float shut)
        {
            if (shut <= 0f && top == null) return;
            if (top == null || top.panel == null)
            {
                var sheet = InteractLayer.Sheet("squint", InteractLayer.Hover + 1); if (sheet == null) return;
                VisualElement Lid(bool upper)
                {
                    var e = new VisualElement { pickingMode = PickingMode.Ignore }; e.style.position = Position.Absolute; e.style.left = 0f; e.style.right = 0f;
                    if (upper) e.style.top = 0f; else e.style.bottom = 0f;
                    e.style.backgroundColor = new Color(.03f, .015f, .01f, .96f); sheet.Add(e); return e;
                }
                top = Lid(true); bottom = Lid(false);
            }
            top.style.height = Length.Percent(34f * shut); bottom.style.height = Length.Percent(24f * shut);
        }

        void OnDisable() { Carrying?.Drop(); note?.Remove(); note = null; Squint(0f); }
    }
}
