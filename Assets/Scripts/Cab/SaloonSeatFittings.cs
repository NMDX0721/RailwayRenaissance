using System;
using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // A leaf, arm or back that turns about a hinge and goes where the hand takes it. Snapping ones fall to one end when let go.
    public sealed class SeatHinge : MonoBehaviour, IHandDial
    {
        public Transform pivot; public float degrees; public Vector3 handle; public bool snaps; public Vector2 pull;
        public Func<float> lean;                 // extra angle taken off in proportion to the opening (keeps a tray level on a tipped back)
        public Transform load;                   // something standing on it, which keeps it where it is
        float goal, shown, speed; bool held; Spring spring;
        public float Level => goal;
        public float Shown => shown;
        public float Angle => degrees * shown;

        public void Turn(float level) { goal = Mathf.Clamp01(level); held = true; }
        public void Settle() { held = false; if (snaps) goal = goal > .5f ? 1f : 0f; spring = new Spring(shown); spring.velocity = speed; }
        public void Set(float level) { goal = Mathf.Clamp01(level); held = false; spring = new Spring(shown); }

        float Lean => lean != null ? lean() : 0f;
        // where the grip would be at an opening of f
        public Vector3 At(float f) => pivot.parent.TransformPoint(pivot.localPosition + Quaternion.Euler((degrees - Lean) * f, 0f, 0f) * handle);

        public Vector2 Travel(Camera cam)
        {
            if (pull != Vector2.zero) return pull;
            Vector3 a = cam.WorldToScreenPoint(At(0f)), b = cam.WorldToScreenPoint(At(1f));
            if (a.z <= 0f || b.z <= 0f) return Vector2.zero;
            return (Vector2)(b - a) / Mathf.Max(.5f, Screen.height / 1080f);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f), before = shown;
            if (held) shown = Mathf.MoveTowards(shown, goal, dt * 6f);
            else if (shown != goal || !spring.Resting(goal))
            {
                float struck = spring.Step(goal, 110f, 14f, dt, 0f, 1f, .25f); shown = spring.value;
                if (struck > .7f) CabFeel.Sound(snaps && goal < .5f ? CabNoise.Click : CabNoise.Thud, pivot.position, Mathf.Clamp(struck * .2f, .2f, .7f));
            }
            speed = dt > 0f ? (shown - before) / dt : 0f;
            pivot.localRotation = Quaternion.Euler((degrees - Lean) * shown, 0f, 0f);
        }
    }

    // A window blind drawn down as far as the hand leaves it.
    public sealed class SaloonBlind : MonoBehaviour, IHandDial
    {
        public Transform cloth, bar; public float top, bottom;      // local heights
        float goal, shown;
        public float Level => goal;
        public float Shown => shown;
        public Vector3 Grip => bar.position;
        public void Turn(float level) { goal = Mathf.Clamp01(level); }
        public void Settle() { if (goal < .08f) goal = 0f; else if (goal > .92f) goal = 1f; CabFeel.Sound(CabNoise.Click, bar.position, .35f); }
        public void Set(float level) { goal = Mathf.Clamp01(level); }
        Vector3 Local(float f) { var p = bar.localPosition; p.y = Mathf.Lerp(top, bottom, f); return p; }
        public Vector2 Travel(Camera cam)
        {
            var holder = bar.parent;
            Vector3 a = cam.WorldToScreenPoint(holder.TransformPoint(Local(0f))), b = cam.WorldToScreenPoint(holder.TransformPoint(Local(1f)));
            if (a.z <= 0f || b.z <= 0f) return Vector2.zero;
            return (Vector2)(b - a) / Mathf.Max(.5f, Screen.height / 1080f);
        }
        void Update()
        {
            float before = shown; shown = Mathf.MoveTowards(shown, goal, Time.unscaledDeltaTime * 3.5f);
            if (before != shown && Mathf.Floor(before * 9f) != Mathf.Floor(shown * 9f)) CabFeel.Sound(CabNoise.Tick, bar.position, .18f);
            Place();
        }
        public void Place()
        {
            bar.localPosition = Local(shown);
            float drop = top - bar.localPosition.y; cloth.gameObject.SetActive(drop > .004f);
            var p = cloth.localPosition; p.y = top - drop * .5f; cloth.localPosition = p;
            var s = cloth.localScale; s.y = Mathf.Max(.001f, drop); cloth.localScale = s;
        }
    }

    // Gives the saloon seats their moving parts when the line starts: the tray in each seat back, the lifting armrests, the reclining
    // back and the window blinds, each worked by dragging.
    public sealed class SaloonSeatFittings : MonoBehaviour
    {
        public const float TrayOpen = 82f, ArmUp = 76f, ReclineMost = 14f;
        static readonly Vector3 BackHinge = new Vector3(0f, .50f, .17f), TrayHinge = new Vector3(0f, .675f, .268f);

        public sealed class Seat
        {
            public RotatingSeat swivel; public SeatHinge tray, back; public readonly List<SeatHinge> arms = new List<SeatHinge>();
            public Transform leaf; public Renderer cushion;
        }
        public readonly List<Seat> Seats = new List<Seat>();
        public readonly List<SaloonBlind> Blinds = new List<SaloonBlind>();
        public bool Fitted { get; private set; }

        readonly List<Action> watch = new List<Action>();
        AtoCameraViews views; Seat sat, leftSeat; float leaned, leftLean; Vector3 leftAt;

        void Start()
        {
            views = GetComponent<AtoCameraViews>();
            var library = Resources.Load<SeatPartsLibrary>("Cab/SeatParts");
            if (library != null) foreach (var swivel in FindObjectsByType<RotatingSeat>(FindObjectsSortMode.None)) Fit(swivel, library);
            else Debug.LogWarning("SaloonSeatFittings: Resources/Cab/SeatParts is missing; the seats stay fixed");
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.name == "Window_Blind") Blind(r);
            Fitted = true;
        }

        static Transform Child(string name, Transform parent, Vector3 local)
        {
            var o = new GameObject(name) { layer = parent.gameObject.layer }; o.transform.SetParent(parent, false); o.transform.localPosition = local; return o.transform;
        }

        // a copy of a part that carries the half of its mesh that moves
        static void Half(MeshRenderer like, Mesh mesh, Transform under)
        {
            var o = new GameObject(like.name + "_Moving") { layer = like.gameObject.layer }; var t = o.transform;
            t.SetParent(like.transform.parent, false); t.localPosition = like.transform.localPosition; t.localRotation = like.transform.localRotation; t.localScale = like.transform.localScale;
            t.SetParent(under, true);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.AddComponent<MeshRenderer>(); r.sharedMaterials = like.sharedMaterials; r.shadowCastingMode = like.shadowCastingMode; r.receiveShadows = like.receiveShadows;
            r.renderingLayerMask = like.renderingLayerMask; r.lightProbeUsage = like.lightProbeUsage; r.reflectionProbeUsage = like.reflectionProbeUsage;
        }

        // the prompt of a part: a child of the pair's blocking box, so that box does not hide it
        HoloAction Prompt(string name, Transform under, SeatHinge hinge, Func<bool> reach, Func<string> word)
        {
            var node = Child(name, under, Vector3.zero); var a = node.gameObject.AddComponent<HoloAction>();
            a.range = 1.35f; a.shy = true; a.dial = hinge; a.form = PromptForm.Slide; a.word = word();
            a.aim = h => { h.transform.position = hinge.At(hinge.Level); h.word = word(); };
            a.aim(a);
            watch.Add(() => { bool on = a.Holding || reach(); if (a.enabled != on) a.enabled = on; });
            return a;
        }

        static SeatHinge Hinge(Transform at, float degrees, Vector3 handle, bool snaps)
        {
            var h = at.gameObject.AddComponent<SeatHinge>(); h.pivot = at; h.degrees = degrees; h.handle = handle; h.snaps = snaps; return h;
        }

        void Fit(RotatingSeat swivel, SeatPartsLibrary library)
        {
            var root = swivel.transform; var pair = root.parent; if (pair == null) return;
            var under = pair.Find("Seat_Occluder"); if (under == null) return;
            var parts = root.GetComponentsInChildren<MeshRenderer>();
            var seat = new Seat { swivel = swivel };
            Vector3 Eye() { var c = Camera.main; return c != null ? root.InverseTransformPoint(c.transform.position) : Vector3.one * 100f; }

            var back = Child("Seat_Recline", root, BackHinge);
            seat.back = Hinge(back, ReclineMost, new Vector3(0f, .66f, .05f), false); seat.back.pull = Vector2.down * 220f;

            Material steel = null; var tips = new List<Vector3>();
            foreach (var r in parts)
            {
                var filter = r.GetComponent<MeshFilter>(); var mesh = filter != null ? filter.sharedMesh : null;
                if (r.name == "Passenger_Seat_Cushion") seat.cushion = r;
                if (r.name == "Passenger_Armrest") tips.Add(root.InverseTransformPoint(r.bounds.center));
                if (r.name == "Passenger_Back_Cushion" || r.name == "Passenger_Headrest" || r.name == "Passenger_Headrest_Print") { r.transform.SetParent(back, true); continue; }
                if (mesh == null || !library.Find(mesh, out var split)) continue;
                if (split.kind == SeatPart.Shell || split.kind == SeatPart.Frame) { filter.sharedMesh = split.still; Half(r, split.moving, back); }
                else if (split.kind == SeatPart.Tray)
                {
                    seat.leaf = Child("Seat_Tray", back, TrayHinge - BackHinge);
                    filter.sharedMesh = split.still; Half(r, split.moving, seat.leaf); r.transform.SetParent(back, true);
                    steel = r.sharedMaterials.FirstOrDefault(m => m != null && m.name.Contains("Steel"));
                }
                else if (split.kind == SeatPart.Armrest)
                {
                    var middle = root.InverseTransformPoint(r.bounds.center);
                    if (Mathf.Abs(pair.InverseTransformPoint(r.bounds.center).x) > 1.2f) continue;      // the one on the wall stays put
                    var arm = Child("Seat_Arm", root, new Vector3(middle.x, .70f, .17f));
                    filter.sharedMesh = split.still; Half(r, split.moving, arm);
                    seat.arms.Add(Hinge(arm, ArmUp, new Vector3(0f, .03f, -.20f), true));
                }
            }
            if (seat.leaf != null)
            {
                var tray = seat.tray = Hinge(seat.leaf, TrayOpen, new Vector3(0f, .24f, .05f), true);
                tray.lean = () => seat.back.Angle;
                // the tray is worked from behind the seat
                Prompt("Holo_Action_Tray", under, tray, () => { var e = Eye(); return tray.load == null && e.z > .32f && e.sqrMagnitude < 9f; }, () => tray.Level > .5f ? "收起小桌板" : "放下小桌板");
                Stays(back, seat.leaf, tray, steel);
            }
            // arms and the back are worked from the seat or from in front of it
            bool Before() { var e = Eye(); return e.z < .14f && e.sqrMagnitude < 9f; }
            foreach (var arm in seat.arms) { var h = arm; Prompt("Holo_Action_Armrest", under, h, Before, () => h.Level > .5f ? "放下扶手" : "抬起扶手"); }
            // the recline button sits on the tip of the seat's outer armrest (the one nearest the aisle, or the wall one by the window)
            if (tips.Count > 0)
            {
                var tip = tips.OrderBy(p => Mathf.Abs(pair.InverseTransformPoint(root.TransformPoint(p)).x)).First();
                var button = new Vector3(tip.x, .735f, -.13f);
                Func<string> word = () => seat.back.Level > .5f ? "调直靠背" : "放倒靠背";
                var a = Prompt("Holo_Action_Recline", under, seat.back, Before, word);
                a.aim = h => { h.transform.position = root.TransformPoint(button); h.word = word(); };
                a.aim(a);
            }
            Seats.Add(seat);
        }

        // the two stays that carry a lowered tray
        void Stays(Transform back, Transform leaf, SeatHinge hinge, Material steel)
        {
            if (steel == null) return;
            foreach (float x in new[] { -.145f, .145f })
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Cylinder); o.name = "Tray_Stay"; o.layer = back.gameObject.layer; Destroy(o.GetComponent<Collider>());
                var t = o.transform; t.SetParent(back, false); o.GetComponent<Renderer>().sharedMaterial = steel; o.SetActive(false);
                var from = new Vector3(x, .80f, .282f) - BackHinge; var on = new Vector3(x, .13f, .032f);
                watch.Add(() =>
                {
                    bool show = hinge.Shown > .08f; if (o.activeSelf != show) o.SetActive(show); if (!show) return;
                    var d = back.InverseTransformPoint(leaf.TransformPoint(on)) - from;
                    t.localPosition = from + d * .5f; t.localRotation = Quaternion.FromToRotation(Vector3.up, d); t.localScale = new Vector3(.009f, d.magnitude * .5f, .009f);
                });
            }
        }

        void Blind(MeshRenderer roll)
        {
            var holder = roll.transform.parent; var motion = FindAnyObjectByType<CabRailMotion>(); if (holder == null || motion == null) return;
            var frame = motion.Vehicle; var middle = frame.InverseTransformPoint(roll.bounds.center); float side = Mathf.Sign(middle.x);
            float x = side * 1.312f, top = middle.y - .015f, low = 1.16f;
            var blind = holder.gameObject.AddComponent<SaloonBlind>();
            Transform Slab(string name, float inward, Vector3 size, Material look)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = name; o.layer = roll.gameObject.layer; Destroy(o.GetComponent<Collider>());
                var t = o.transform; t.position = frame.TransformPoint(new Vector3(x - side * inward, top, middle.z)); t.rotation = frame.rotation; t.localScale = size; t.SetParent(holder, true);
                var r = o.GetComponent<Renderer>(); r.sharedMaterial = look; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return t;
            }
            var looks = roll.sharedMaterials;
            blind.cloth = Slab("Blind_Cloth", 0f, new Vector3(.003f, .001f, .86f), looks[0]);
            blind.bar = Slab("Blind_Bar", .002f, new Vector3(.012f, .022f, .89f), looks[looks.Length - 1]);
            blind.top = holder.InverseTransformPoint(frame.TransformPoint(new Vector3(x, top, middle.z))).y;
            blind.bottom = holder.InverseTransformPoint(frame.TransformPoint(new Vector3(x, low, middle.z))).y;
            blind.Place();
            var node = Child("Holo_Action_Blind", holder, Vector3.zero); var a = node.gameObject.AddComponent<HoloAction>();
            a.range = 1.55f; a.shy = true; a.dial = blind; a.form = PromptForm.Slide;
            a.aim = h => { h.transform.position = blind.Grip + frame.TransformDirection(Vector3.left * (side * .035f)); h.word = blind.Level > .5f ? "拉起窗帘" : "拉下窗帘"; };
            a.aim(a); Blinds.Add(blind);
        }

        void Update() { foreach (var w in watch) w(); }

        // someone sitting in a seat goes back and forth with its back
        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null || views == null) return;
            if (!views.Walking || !views.Seated || views.Settling)
            {
                if (sat != null) { leftSeat = sat; leftLean = leaned; sat = null; }
                return;
            }
            var eye = cam.transform.position;
            if (sat == null)
            {
                float best = .45f * .45f;
                foreach (var s in Seats) { var d = s.swivel.transform.InverseTransformPoint(eye); float m = d.x * d.x + (d.z - .05f) * (d.z - .05f); if (m < best) { best = m; sat = s; } }
                if (sat == null) return;
                leaned = sat == leftSeat && (cam.transform.localPosition - leftAt).sqrMagnitude < 1e-4f ? leftLean : 0f;
            }
            float next = Mathf.MoveTowards(leaned, sat.back.Angle, Time.unscaledDeltaTime * 40f);
            if (next != leaned)
            {
                var root = sat.swivel.transform; var local = root.InverseTransformPoint(eye);
                cam.transform.position = root.TransformPoint(BackHinge + Quaternion.Euler(next - leaned, 0f, 0f) * (local - BackHinge));
                leaned = next;
            }
            leftAt = cam.transform.localPosition;
        }
    }
}
