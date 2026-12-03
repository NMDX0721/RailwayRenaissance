using System.Collections;
using System.Linq;
using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Turns the scene's click-and-done fittings into movements of the hand, once the line has finished setting the train up:
    // washroom rod, soap, flush, tap and door; the folding seat and the lamp lever; partition and entry doors (handle, then leaf);
    // the starter key and button. The scene's own listeners are kept, so what an action does is unchanged.
    public sealed class CabHandFittings : MonoBehaviour
    {
        public bool Fitted { get; private set; }

        IEnumerator Start()
        {
            yield return null; yield return null;
            foreach (var a in FindObjectsByType<HoloAction>(FindObjectsSortMode.None)) Refit(a);
            PassageDoors(); EntryDoors(); Starter(); Washing();
            gameObject.AddComponent<CabDriveHands>().Fit();
            Fitted = true;
        }

        static T Target<T>(HoloAction a) where T : Object
        {
            for (int i = 0; i < a.onSuccess.GetPersistentEventCount(); i++) if (a.onSuccess.GetPersistentTarget(i) is T t) return t;
            return null;
        }

        static void Refit(HoloAction a)
        {
            switch (a.word)
            {
                case "提拉杆":
                    var basin = Target<ToiletBasinWater>(a); if (basin == null) return;
                    a.follower = basin; a.aim = h => h.Say("提拉杆", basin.plugged ? HoloDirection.Down : HoloDirection.Up); a.aim(a); break;
                case "洗手液":
                    var soap = Target<ToiletSoap>(a); if (soap == null) return;
                    a.follower = soap; a.form = PromptForm.Slide; a.Say("洗手液", HoloDirection.Down); break;
                case "顶灯":
                    bool turnedOn = false;      // a wall rocker: pushed up, then pushed down again
                    a.form = PromptForm.Slide; a.aim = h => h.Say("顶灯", turnedOn ? HoloDirection.Down : HoloDirection.Up); a.aim(a);
                    a.onSuccess.AddListener(() => { turnedOn = !turnedOn; a.aim(a); }); break;
                case "捡起垃圾":
                    a.form = PromptForm.Slide; a.Say("捡起垃圾", HoloDirection.Up); break;
                case "丢垃圾":
                    a.form = PromptForm.Slide; a.Say("丢垃圾", HoloDirection.Down); break;
                case "倒垃圾":
                case "呼叫保洁":
                    if (a.holdSeconds <= 0f) a.holdSeconds = .6f; break;
                case "座椅前移":
                    a.form = PromptForm.Slide; a.shy = true; a.Say("座椅前移", HoloDirection.Up); break;     // shy: aiming at the seat to sit must not land on its adjusters
                case "座椅后移":
                    a.form = PromptForm.Slide; a.shy = true; a.Say("座椅后移", HoloDirection.Down); break;
                case "冲水":
                    a.holdSeconds = .6f; a.fireOnRelease = true; break;
                case "水龙头":
                    var tap = Target<ToiletTap>(a); if (tap == null) return;
                    a.dial = tap; a.form = PromptForm.Slide; break;
                case "洗手间门":
                    var slide = Target<ToiletSlidingDoor>(a); if (slide == null) return;
                    a.dial = slide; a.form = PromptForm.Slide; var node = a.transform;
                    a.aim = h => slide.grip = node; break;
                case "折叠座椅":
                    var flap = Target<CabFoldSeat>(a); if (flap == null) return;
                    a.follower = flap; a.form = PromptForm.Slide; a.aim = h => h.Say("折叠座椅", flap.WantsOpen ? HoloDirection.Up : HoloDirection.Down); a.aim(a); break;
                case "室内灯":
                    var lever = Target<CabRearSwitch>(a); if (lever == null) return;
                    a.follower = lever; a.form = PromptForm.Lever; a.aim = h => h.Say("室内灯", lever.IsOn ? HoloDirection.Down : HoloDirection.Up); a.aim(a); break;
            }
        }

        static HoloAction Node(string name, Transform parent, float range)
        {
            var o = new GameObject(name) { layer = parent != null ? parent.gameObject.layer : 0 }; o.transform.SetParent(parent, false);
            var a = o.AddComponent<HoloAction>(); a.range = range; return a;
        }

        // which way on screen the handle goes when the leaf moves on from where it is
        static HoloDirection Way(Camera cam, Vector3 from, Vector3 to)
        {
            Vector3 a = cam.WorldToScreenPoint(from), b = cam.WorldToScreenPoint(to); float dx = b.x - a.x, dy = b.y - a.y, k = Screen.height / 1080f;
            if (Mathf.Abs(dx) > 30f * k && Mathf.Abs(dx) > Mathf.Abs(dy) * .8f) return dx > 0f ? HoloDirection.Right : HoloDirection.Left;
            return b.z > a.z ? HoloDirection.Up : HoloDirection.Down;
        }

        // each washroom's soap goes with the tap nearest to it
        void Washing()
        {
            var all = FindObjectsByType<HoloAction>(FindObjectsSortMode.None);
            foreach (var press in all)
            {
                var soap = Target<ToiletSoap>(press); if (soap == null || soap.GetComponent<ToiletHandwash>() != null) continue;
                // the models' pivots lie elsewhere, so the two points where the hand goes say which belongs to which
                var turn = all.Where(t => Target<ToiletTap>(t) != null).OrderBy(t => (t.transform.position - press.transform.position).sqrMagnitude).FirstOrDefault();
                if (turn == null || (turn.transform.position - press.transform.position).sqrMagnitude > 1f) continue;
                var wash = soap.gameObject.AddComponent<ToiletHandwash>(); wash.soap = soap; wash.tap = Target<ToiletTap>(turn); wash.tapAt = turn.transform; wash.soapAt = press.transform;
            }
        }

        void PassageDoors()
        {
            var actions = FindObjectsByType<HoloAction>(FindObjectsSortMode.None);
            foreach (var door in FindObjectsByType<CabPassageDoor>(FindObjectsSortMode.None))
            {
                var parts = door.GetComponentsInChildren<Renderer>(); if (parts.Length == 0) continue;
                var levers = parts.Where(r => r.name == "Continuous_Lever").Select(r => door.transform.InverseTransformPoint(r.bounds.center)).ToArray();
                var mine = actions.Where(a => a.door == door).ToArray();
                for (int i = 1; i < mine.Length; i++) mine[i].enabled = false;
                var action = mine.Length > 0 ? mine[0] : Node("Holo_Action_Passage_Hand", door.transform.parent, 1.6f);
                action.enabled = true;      // the tidy-up may have switched off the very one kept here
                action.door = door; action.follower = door; action.range = 1.6f;
                action.Rework(new HoloStep("压下门把手", HoloDirection.Down, 0f, PromptForm.Lever), new HoloStep("推开门", HoloDirection.Up, 0f, PromptForm.Slide));
                var leaf = door;
                action.aim = h =>
                {
                    var cam = Camera.main; if (cam == null) return;
                    // the handle on the side the eye is on, a little proud of it
                    float side = Mathf.Sign(leaf.transform.InverseTransformPoint(cam.transform.position).z);
                    var local = new Vector3(.62f, .965f, side * .09f);
                    foreach (var l in levers) if (Mathf.Sign(l.z) == side) local = l + Vector3.forward * (side * .045f);
                    h.transform.position = leaf.transform.TransformPoint(local);
                    h.touch = () => leaf.transform.TransformPoint(local);      // the hand stays on the handle as the door swings
                    if (h.Step == 0) return;
                    float now = leaf.OpenFraction, other = leaf.WantsOpen ? 0f : 1f;
                    Vector3 At(float f) => leaf.transform.parent.TransformPoint(leaf.transform.localPosition + Quaternion.Euler(0, 90f * Mathf.SmoothStep(0f, 1f, f), 0) * Vector3.Scale(leaf.transform.localScale, local));
                    var way = Way(cam, At(now), At(Mathf.Lerp(now, other, .4f)));
                    string verb = leaf.WantsOpen ? "关上门" : way == HoloDirection.Down ? "拉开门" : "推开门";
                    h.Say(verb, way);
                };
                if (door.GetComponent<CabWorkedByHand>() == null) door.gameObject.AddComponent<CabWorkedByHand>();
                action.aim(action);
            }
        }

        void EntryDoors()
        {
            foreach (var door in FindObjectsByType<CabSideDoor>(FindObjectsSortMode.None))
            {
                var handle = door.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name.EndsWith("_Inner_Handle")); if (handle == null) continue;
                var leaf = door; var local = door.transform.InverseTransformPoint(handle.bounds.center);
                var action = Node("Holo_Action_Entry_Hand", door.transform.parent, 1.5f);
                action.follower = door;
                action.steps = new System.Collections.Generic.List<HoloStep> { new HoloStep("压下门把手", HoloDirection.Down, 0f, PromptForm.Lever), new HoloStep("推开车门", HoloDirection.Up, 0f, PromptForm.Slide) };
                action.word = "压下门把手"; action.direction = HoloDirection.Down;
                action.onSuccess.AddListener(() => leaf.Toggle());
                action.available = () => leaf.WantsOpen || !CabDoorInterlock.SpeedLocked; action.lockReason = "车门行车中锁闭";
                action.aim = h =>
                {
                    var cam = Camera.main; if (cam == null) return;
                    var at = leaf.PointAt(local, leaf.OpenFraction);
                    h.transform.position = at + (cam.transform.position - at).normalized * .07f;
                    h.touch = () => leaf.PointAt(local, leaf.OpenFraction);
                    if (h.Step == 0) return;
                    float now = leaf.OpenFraction, other = leaf.WantsOpen ? 0f : 1f;
                    var way = Way(cam, at, leaf.PointAt(local, Mathf.Lerp(now, other, .4f)));
                    h.Say(leaf.WantsOpen ? "关上车门" : way == HoloDirection.Down ? "拉开车门" : "推开车门", way);
                };
                if (door.GetComponent<CabWorkedByHand>() == null) door.gameObject.AddComponent<CabWorkedByHand>();
                action.aim(action);
            }
        }

        // a button or key that goes with the hand
        sealed class Twist : IHandDriven
        {
            public CabStartupControls owner;
            public void Hand(float amount, bool lastStep) { if (owner.KeyInserted) owner.PreviewTurn(Mathf.Lerp(owner.MasterEnabled ? -90f : 0f, owner.MasterEnabled ? 0f : -90f, amount)); }
            public void Free(bool done) => owner.PreviewTurn(null);
        }
        internal sealed class Push : MonoBehaviour, IHandDriven
        {
            Vector3 rest; bool held; float depth;
            void Awake() => rest = transform.localPosition;
            public void Hand(float amount, bool lastStep) { held = true; depth = Mathf.Clamp01(amount * 6f); }
            public void Free(bool done) => held = false;
            void LateUpdate()
            {
                if (!held) depth = Mathf.MoveTowards(depth, 0f, Time.unscaledDeltaTime * 8f);
                transform.localPosition = rest + (transform.parent != null ? transform.parent.InverseTransformVector(Vector3.down * (.005f * depth)) : Vector3.down * (.005f * depth));
            }
        }

        readonly System.Collections.Generic.List<System.Action> watch = new System.Collections.Generic.List<System.Action>();
        void Update() { foreach (var w in watch) w(); }

        void Starter()
        {
            foreach (var part in FindObjectsByType<CabStartupClickTarget>(FindObjectsSortMode.None))
            {
                var c = part.Controls; var target = part; if (c == null) continue;
                var parts = part.GetComponentsInChildren<Renderer>(); var middle = parts.Length > 0 ? parts[0].bounds.center : part.transform.position;
                if (part.Action == CabStartupAction.Key)
                {
                    var key = Node("Holo_Action_Key", part.transform, 1.4f); key.transform.position = middle + Vector3.up * .06f;
                    key.follower = new Twist { owner = c }; key.form = PromptForm.Knob;
                    System.Func<Vector3> keyhole = () => parts.Length > 0 ? parts[0].bounds.center : target.transform.position;
                    key.touch = keyhole; key.gesture = RailwayRenaissance.Characters.HandGesture.Pinch;
                    key.onSuccess.AddListener(() => { if (!target.Activate()) key.lockReason = c.LastWarning; });
                    key.aim = h => h.Say(!c.KeyInserted ? "插入钥匙" : c.MasterEnabled ? "关闭主控" : "开启主控", !c.KeyInserted ? HoloDirection.Down : c.MasterEnabled ? HoloDirection.RotateBack : HoloDirection.Rotate);
                    key.available = () => { if (c.KeyInserted || CabChangeover.KeyFreeFor(c)) return true; key.lockReason = "钥匙在另一端驾驶室"; return false; };
                    key.aim(key);
                    var pull = Node("Holo_Action_Key_Pull", part.transform, 1.4f); pull.transform.position = middle + Vector3.up * .06f + part.transform.root.right * .17f;     // far enough from the turn prompt that aiming at either picks it cleanly (two close prompts fight and the loser is only a dot)
                    pull.touch = keyhole; pull.gesture = RailwayRenaissance.Characters.HandGesture.Pinch;
                    pull.word = "拔出钥匙"; pull.direction = HoloDirection.Up; pull.onSuccess.AddListener(() => target.Activate(true));
                    watch.Add(() => { bool can = c.KeyInserted && !c.MasterEnabled; if (pull.enabled != can) pull.enabled = can; });
                }
                else if (part.Action == CabStartupAction.Start)
                {
                    var go = Node("Holo_Action_Start", part.transform, 1.4f); go.transform.position = middle + Vector3.up * .045f;
                    go.touch = () => parts.Length > 0 ? parts[0].bounds.center : target.transform.position; go.gesture = RailwayRenaissance.Characters.HandGesture.Press;
                    go.word = "启动柴油机"; go.holdSeconds = 1.2f; go.shy = true; go.follower = part.gameObject.AddComponent<Push>();
                    go.onSuccess.AddListener(() => target.Activate());
                }
                else continue;
                if (part.GetComponent<CabWorkedByHand>() == null) part.gameObject.AddComponent<CabWorkedByHand>();
            }
        }
    }
}
