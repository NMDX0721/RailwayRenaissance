using System;
using System.Collections.Generic;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    public enum HoloDirection { None, Up, Down, Left, Right, Rotate, RotateBack }   // Rotate = clockwise, RotateBack = counter-clockwise
    public enum HoloHand { Either, Left, Right }

    // one movement of a combined action, the way a hand really does it: squeeze the catch, then pull; hold it steady, then lift
    [Serializable]
    public struct HoloStep
    {
        public string word; public HoloDirection direction; public float holdSeconds; public PromptForm form;
        public bool steady;        // the left hand keeps Q held all the while, and letting go undoes the movement
        public HoloStep(string word, HoloDirection direction = HoloDirection.None, float holdSeconds = 0f, PromptForm form = PromptForm.Auto, bool steady = false)
        { this.word = word; this.direction = direction; this.holdSeconds = holdSeconds; this.form = form; this.steady = steady; }
    }

    // Anchored action prompt (Detroit-style): the movement is drawn at the object, at the size it has to be made, and the one in focus
    // names the verb. Drag and rotate are always made with the mouse (or a finger): drag along the lane, or circle the way the arc runs;
    // the other way counts for nothing and is called out. Direction plus hold time means drag to the end and stay there. A keyboard cannot
    // drag or turn, so the hand keys Q / E only press or hold (for holding one thing while the mouse works another). A time limit shows a
    // running ring; running out only changes state (the prompt greys out, Failed fires, the world carries on). Leaving the range resets it.
    public sealed partial class HoloAction : MonoBehaviour
    {
        public string word = "操作";
        public List<HoloStep> steps = new List<HoloStep>();     // empty = a single movement; otherwise done in order, success after the last
        int step; HoloStep own; bool combined;
        public int Step => step;
        public HoloDirection direction = HoloDirection.None;
        public float holdSeconds;          // 0 = plain click when direction is None; with a direction: keep pushing this long
        public PromptForm form = PromptForm.Auto;   // what the prompt is drawn as; Auto reads it from the movement and the verb
        public float timeLimit;            // 0 = unlimited
        public float range = 1.6f;         // metres, camera to anchor
        public bool singleUse;
        public HoloHand hand = HoloHand.Either;
        public string recordId = "";       // written to InteractRecord on success (flow charts read it)
        public Func<bool> available;       // lock: false = card shown locked and inert
        public string lockReason = "暂不可用";
        public CabPassageDoor door;        // optional: success toggles this door
        public UnityEngine.Events.UnityEvent onSuccess = new UnityEngine.Events.UnityEvent();
        public event Action Succeeded, Failed;
        public IHandDriven follower;       // moves with the hand while the prompt is worked
        public IHandDial dial;             // set: dragged to any position and left there, nothing "completes"
        public Func<string> hint;          // says what stands in the way, or how; replaces the usual line under the verb
        public bool fireOnRelease;         // hold until full, then let go
        public bool shy;                   // only shows when the aim is close to it
        public Action<HoloAction> aim;     // re-reads the wording, direction and place from the thing it works, while nobody holds it
        bool dialing, armed, dialFlipped; float dialFrom;
        public bool Holding => holding;
        public void Say(string verb, HoloDirection way)
        {
            word = verb; direction = way;
            if (combined) { var s = steps[step]; s.word = verb; s.direction = way; steps[step] = s; }
        }
        // replace the movements of an action
        public void Rework(params HoloStep[] movements) { steps = new List<HoloStep>(movements); step = 0; Take(0); }

        Vector2 DialTravel()
        {
            var t = dial.Travel(cam); return t.sqrMagnitude < 100f ? Vector2.up * 200f : t.normalized * Mathf.Clamp(t.magnitude, 110f, 420f);
        }
        void PointDial()
        {
            if (dial is IHandRotary) { direction = dial.Level < .99f ? HoloDirection.Rotate : HoloDirection.RotateBack; return; }
            dialFlipped = dial.Level >= .5f;     // past the middle the prompt points back the way it came, so the lever is drawn from the other end
            var t = DialTravel() * (dialFlipped ? -1f : 1f);
            direction = Mathf.Abs(t.x) > Mathf.Abs(t.y) ? (t.x > 0f ? HoloDirection.Right : HoloDirection.Left) : (t.y > 0f ? HoloDirection.Up : HoloDirection.Down);
        }
        void EndDial()
        {
            if (!dialing) return; dialing = false;
            if (dial as UnityEngine.Object != null) { dial.Settle(); InteractRecord.Add(recordId); }
        }
        bool handing;
        public static IHandDriven Followed(HoloAction a)
        {
            if (a.door != null) return a.door;
            for (int i = 0; i < a.onSuccess.GetPersistentEventCount(); i++)
                if (a.onSuccess.GetPersistentTarget(i) is IHandDriven driven) return driven;
            return null;
        }
        void Drive(float amount)
        {
            if (follower as UnityEngine.Object == null) return;
            handing = true; follower.Hand(Mathf.Clamp01(amount), !combined || step >= steps.Count - 1);
        }
        void LetGo(bool done)
        {
            if (!handing) return;
            handing = false; if (follower as UnityEngine.Object != null) follower.Free(done);
        }

        const float DragPixels = PromptView.Lane, TurnDegrees = 270f, PickPixels = 64f;
        enum State { Idle, Active, Done, Lost }
        State state;
        Camera cam;
        PromptView view;
        bool aside; float size = 1f;
        float shown, progress, timeLeft, held, turned, backwards, lastAngle, along, linger;
        bool wrong;
        bool holding, angled; Vector2 dragStart;

        static readonly List<HoloAction> live = new List<HoloAction>();
        static int pickFrame = -1; static HoloAction pointed;
        public static bool Focusing => pointed != null;     // hover name tags step aside for a prompt in focus

        void OnEnable() { if (!live.Contains(this)) live.Add(this); }
        void OnDisable() { EndDial(); armed = false; LetGo(false); live.Remove(this); view?.RemoveFromHierarchy(); view = null; if (pointed == this) pointed = null; }
        void Start() { cam = Camera.main; if (steps.Count == 0) steps = Habit(word); Take(0); follower ??= Followed(this); }

        // the everyday actions that take more than one movement
        public static List<HoloStep> Habit(string verb)
        {
            if (verb == "推门") return new List<HoloStep> { new HoloStep("压下门把手", HoloDirection.Down, 0f, PromptForm.Lever), new HoloStep("推门", HoloDirection.Right) };
            if (verb == "行李") return new List<HoloStep> { new HoloStep("解开固定扣", HoloDirection.None, .4f), new HoloStep("扶稳提起行李", HoloDirection.Up, 0f, PromptForm.Slide, true) };
            return new List<HoloStep>();
        }

        // put on the movement of one step; the action's own settings are kept for when there are no steps
        void Take(int index)
        {
            if (steps == null || steps.Count == 0) return;
            if (!combined) { own = new HoloStep(word, direction, holdSeconds, form); combined = true; }
            step = Mathf.Clamp(index, 0, steps.Count - 1); var s = steps[step];
            word = s.word; direction = s.direction; holdSeconds = s.holdSeconds; form = s.form;
        }
        bool Steady => combined && steps[step].steady;

        static readonly RaycastHit[] hitBuf = new RaycastHit[24];
        // True when a seat (trigger box named Seat_Occluder) lies on the straight line from the eye to this node.
        // Any collider on the line blocks the prompt (seat occluders, walls, doors, cabinets, bins); the node's own colliders and its parents' do not.
        internal static bool Occluded(Vector3 eye, Vector3 target, Transform self, Transform extraIgnore = null)
        {
            var d = target - eye; float dist = d.magnitude; if (dist < .05f) return false;
            int n = Physics.RaycastNonAlloc(eye, d / dist, hitBuf, dist - .05f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var c = hitBuf[i].collider; if (c == null) continue;
                if (self != null && (c.transform.IsChildOf(self) || self.IsChildOf(c.transform))) continue;
                if (extraIgnore != null && (c.transform.IsChildOf(extraIgnore) || extraIgnore.IsChildOf(c.transform))) continue;
                return true;
            }
            return false;
        }

        bool Turning => direction == HoloDirection.Rotate || direction == HoloDirection.RotateBack;
        // a key can only be pressed or held, so anything with a movement is a mouse prompt whatever hand it is given to
        bool Keyed => hand != HoloHand.Either && direction == HoloDirection.None;
        string KeyName => !Keyed ? "" : hand == HoloHand.Left ? "Q" : "E";

        InteractGesture Glyph()
        {
            switch (direction)
            {
                case HoloDirection.Up: return InteractGesture.Up;
                case HoloDirection.Down: return InteractGesture.Down;
                case HoloDirection.Left: return InteractGesture.Left;
                case HoloDirection.Right: return InteractGesture.Right;
                case HoloDirection.Rotate: return InteractGesture.Rotate;
                case HoloDirection.RotateBack: return InteractGesture.RotateBack;
                default: return holdSeconds > 0f ? InteractGesture.Hold : InteractGesture.Press;
            }
        }

        PromptForm Shape()
        {
            if (form != PromptForm.Auto) return form;
            bool Says(params string[] any) { foreach (var k in any) if (word.Contains(k)) return true; return false; }
            if (Turning) return Says("手刹", "轮", "阀") ? PromptForm.Wheel : PromptForm.Knob;
            if (direction == HoloDirection.None) return PromptForm.Button;
            return (direction == HoloDirection.Up || direction == HoloDirection.Down) && Says("杆", "手柄", "拉下", "推上", "扳", "闸") ? PromptForm.Lever : PromptForm.Slide;
        }

        string How()
        {
            if (available != null && !available()) return lockReason;
            if (state == State.Lost) return "来不及了";
            if (state == State.Done) return "完成";
            if (hint != null) { var said = hint(); if (!string.IsNullOrEmpty(said)) return said; }
            if (dial != null) return dialing ? "松手停在这里" : "按住鼠标拖动";
            if (fireOnRelease) return armed ? "松开" : "按住鼠标蓄力，再松开";
            string side = hand == HoloHand.Left ? "左手 · " : hand == HoloHand.Right ? "右手 · " : "";
            if (Steady) side = "左手按住 Q 扶稳，同时";
            if (Turning)
            {
                string turn = direction == HoloDirection.Rotate ? "顺时针" : "逆时针";
                return wrong ? "方向反了，要" + turn : side + "按住鼠标 " + turn + "画圈";
            }
            if (direction != HoloDirection.None)
            {
                string way = direction == HoloDirection.Up ? "向上" : direction == HoloDirection.Down ? "向下" : direction == HoloDirection.Left ? "向左" : "向右";
                return wrong ? "方向反了，要" + way : side + "按住鼠标 " + way + (Shape() == PromptForm.Lever ? "扳到圆环" : "拖到圆环") + (holdSeconds > 0f ? "，停住" : "");
            }
            if (Keyed) return side + (holdSeconds > 0f ? "按住 " + KeyName + " 不放" : "按一下 " + KeyName);
            return side + (holdSeconds > 0f ? "按住鼠标不放" : "点击");
        }

        void LateUpdate()
        {
            if (cam == null) { cam = Camera.main; if (cam == null) return; }
            var to = cam.transform.position - transform.position;
            // visible when in range and roughly in view (wide cone), so the prompt does not need an exact aim
            bool inRange = to.magnitude < range && Vector3.Angle(cam.transform.forward, -to) < 55f;
            linger = Mathf.Max(0f, linger - Time.unscaledDeltaTime);              // a finished prompt stays long enough to be seen finishing
            bool near = inRange && !AtoCameraViews.AsMouse && !(state == State.Done && singleUse && linger <= 0f) && !(ChoiceCard.Open || FlowChartView.Open || InteractPanel.ModalShown);
            Transform ignoreDoor = door != null ? door.transform : (follower as Component)?.transform;
            if (near && !holding && (Occluded(cam.transform.position, transform.position, transform, ignoreDoor)
                || CabSight.Walled(cam.transform.position, transform.position, transform))) { near = false; shown = 0f; }   // something solid in the way: hide instead of drawing through it
            aside = near && PromptFocus.Yields(this, Centre(), holding);               // a prompt close by has the floor: this one shrinks to a dot
            size = Mathf.MoveTowards(size, aside ? .24f : word == "阅读灯" ? .55f : 1f, Time.unscaledDeltaTime * 5f);    // a prompt is not drawn larger than a lamp head needs
            if (near && shy && !holding)
            {
                var spot = cam.WorldToScreenPoint(transform.position);
                if (spot.z < 0f || Vector2.Distance(AimInput.Position, spot) > 150f * Mathf.Max(.5f, Screen.height / 1080f)) near = false;
            }
            if (!holding && state != State.Done) aim?.Invoke(this);
            if (near) HoloCrosshair.Hot = true;
            if (!near && to.magnitude >= range * 1.15f && state != State.Idle && !(state == State.Done && singleUse)) { state = State.Idle; progress = 0f; holding = false; Take(0); }   // leaving resets
            shown = Mathf.MoveTowards(shown, near ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (shown <= .001f) { if (view != null) view.style.display = DisplayStyle(false); return; }

            var sheet = InteractLayer.Sheet("prompts", InteractLayer.Prompts);
            if (view == null || view.panel == null) { view?.RemoveFromHierarchy(); view = new PromptView(); sheet.Add(view); }
            if (dial != null && !holding) PointDial();
            var at = InteractLayer.ToPanel(cam, sheet, transform.position);
            view.style.display = DisplayStyle(true); view.style.left = at.x; view.style.top = at.y; view.style.opacity = shown;
            view.Mirror(at.x > InteractLayer.Size(sheet).x * .74f);
            view.style.scale = new UnityEngine.UIElements.Scale(Vector2.one * size);

            bool locked = available != null && !available();
            bool dead = state == State.Lost || locked;
            var mouse = Mouse.current; var keys = Keyboard.current;
            Vector2 pointer = mouse != null ? AimInput.Position : Vector2.zero;
            if (pickFrame != Time.frameCount) { pickFrame = Time.frameCount; Pick(pointer); }
            var key = !Keyed ? null : hand == HoloHand.Left ? keys?.qKey : keys?.eKey;
            bool down = key != null ? key.isPressed : mouse != null && mouse.leftButton.isPressed;
            bool began = key != null ? key.wasPressedThisFrame : mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool focused = holding || pointed == this && !aside;
            bool covered = AtoLineLauncher.IsPaused || InteractPanel.ModalShown || ChoiceCard.Open || FlowChartView.Open;
            bool usable = near && !covered && !aside && !dead && state != State.Done && mouse != null;

            if (usable && state == State.Idle && focused) { state = State.Active; timeLeft = timeLimit; progress = 0f; }
            if (state == State.Active && timeLimit > 0f && !covered)      // the clock stands still behind a menu
            {
                timeLeft -= Time.unscaledDeltaTime;
                if (timeLeft <= 0f) { state = State.Lost; holding = false; progress = 0f; Failed?.Invoke(); }
            }
            if (usable && state == State.Active)
            {
                // a hand key works on its own object even while the pointer is elsewhere; the pointer button needs the pointer on the prompt
                if (began && !PromptFocus.Taken(this) && (key != null ? PromptFocus.Leads(this) : pointed == this))
                {
                    // in crosshair mode a turn starts with the hand dot on the bead at twelve o'clock, so circling goes round the prompt itself
                    if (key == null && Turning && AimInput.Locked) { pointer = Centre() + Vector2.up * (PromptView.Radius * Mathf.Max(.5f, Screen.height / 1080f)); AimInput.Grab(pointer); }
                    holding = true; dragStart = pointer; held = 0f; turned = 0f; backwards = 0f; angled = false; armed = false;
                    if (dial != null) { dialing = true; dialFrom = along = dial.Level; }
                    if (dial == null && direction == HoloDirection.None && holdSeconds <= 0f && !fireOnRelease) HandsTap();
                }
                if (armed && !down) { armed = false; Complete(); }
                else if (!down || (Steady && !(keys != null && keys.qKey.isPressed))) { EndDial(); armed = false; holding = false; progress = 0f; held = 0f; along = 0f; wrong = false; }
                if (holding) { if (key == null) { PromptFocus.Grip(this); if (direction != HoloDirection.None) AimInput.Hold(); } Work(pointer, Centre()); }
            }
            else { EndDial(); armed = false; holding = false; }
            if (dial != null) { if (!dialing) along = dial.Level; }
            else if (holding && state == State.Active) Drive(!Turning && direction != HoloDirection.None ? along : progress); else LetGo(false);

            if (holding && (dial != null || direction != HoloDirection.None || holdSeconds > 0f || fireOnRelease)) HandsOn();       // the player's hand goes to what is being worked
            if (view == null) return;          // what succeeded may have taken the prompt away
            view.Shape(Shape()); view.Steps(step, combined ? steps.Count : 0); view.Set(Glyph(), word, How(), KeyName);
            float clock = timeLimit > 0f && state != State.Lost && state != State.Done ? (state == State.Active ? timeLeft / timeLimit : 1f) : -1f;
            bool done = state == State.Done;
            view.State(focused || done || state == State.Lost, holding, locked, state == State.Lost, done ? 1f : progress, clock, Time.unscaledDeltaTime,
                       done ? 1f : direction != HoloDirection.None && !Turning ? (dial != null && dialFlipped ? 1f - along : along) : -1f, wrong);
            if (done && !singleUse && linger <= 0f) { state = State.Idle; along = 0f; Take(0); }
        }

        static UnityEngine.UIElements.StyleEnum<UnityEngine.UIElements.DisplayStyle> DisplayStyle(bool on) =>
            on ? UnityEngine.UIElements.DisplayStyle.Flex : UnityEngine.UIElements.DisplayStyle.None;

        Vector2 Centre() => cam.WorldToScreenPoint(transform.position);

        // the prompt in focus: nearest to the pointer, within reach of its medal
        static void Pick(Vector2 pointer)
        {
            if (pointed != null && pointed.holding) return;
            pointed = null; float best = PickPixels * Mathf.Max(.5f, Screen.height / 1080f);
            foreach (var a in live)
            {
                if (a == null || a.shown < .5f || a.aside || a.cam == null) continue;
                float d = Vector2.Distance(pointer, a.Centre());
                if (d < best) { best = d; pointed = a; }
            }
        }

        void Work(Vector2 pointer, Vector2 centre)
        {
            float k = Mathf.Max(.5f, Screen.height / 1080f);
            if (dial is IHandRotary rotary)
            {
                var arm = pointer - centre;
                if (arm.magnitude > 14f * k)
                {
                    float a = Mathf.Atan2(arm.y, arm.x) * Mathf.Rad2Deg;
                    // circling clockwise adds; past a stop the hand just goes round without storing up turns
                    if (angled) turned = Mathf.Clamp(turned - Mathf.Clamp(Mathf.DeltaAngle(lastAngle, a), -60f, 60f), -dialFrom * rotary.Sweep, (1f - dialFrom) * rotary.Sweep);
                    lastAngle = a; angled = true;
                }
                along = Mathf.Clamp01(dialFrom + turned / rotary.Sweep); dial.Turn(along); wrong = false; progress = 0f; return;
            }
            if (dial != null)
            {
                var travel = DialTravel();
                along = Mathf.Clamp01(dialFrom + Vector2.Dot(pointer - dragStart, travel.normalized) / (travel.magnitude * k));
                dial.Turn(along); wrong = false; progress = 0f; return;
            }
            if (Turning)
            {
                var arm = pointer - centre;
                if (arm.magnitude > 14f * k)
                {
                    float a = Mathf.Atan2(arm.y, arm.x) * Mathf.Rad2Deg;
                    if (angled)
                    {
                        // screen angles grow counter-clockwise (y up): positive here means "the way asked for"
                        float step = Mathf.Clamp(Mathf.DeltaAngle(lastAngle, a), -60f, 60f) * (direction == HoloDirection.Rotate ? -1f : 1f);
                        turned = Mathf.Max(0f, turned + step); backwards = step < 0f ? backwards - step : Mathf.Max(0f, backwards - step * 2f);
                    }
                    lastAngle = a; angled = true;
                }
                wrong = backwards > 35f;
                progress = Mathf.Clamp01(turned / TurnDegrees);
            }
            else if (direction != HoloDirection.None)
            {
                var d = pointer - dragStart;
                if ((door != null || follower is CabSideDoor) && (direction == HoloDirection.Right || direction == HoloDirection.Left))
                {
                    float forward = Mathf.Abs(d.x), aside = Mathf.Abs(d.y);
                    wrong = aside > 65f * k && aside > forward * 1.6f;
                    along = wrong ? 0f : Mathf.Clamp01(forward / (DragPixels * k));
                }
                else
                {
                    var way = direction == HoloDirection.Up ? Vector2.up : direction == HoloDirection.Down ? Vector2.down : direction == HoloDirection.Left ? Vector2.left : Vector2.right;
                    float forward = Vector2.Dot(d, way), aside = Mathf.Abs(d.x * way.y - d.y * way.x);
                    wrong = forward < -28f * k || aside > 55f * k && aside > forward * 1.4f;
                    along = wrong ? 0f : Mathf.Clamp01(forward / (DragPixels * k));
                }
                if (holdSeconds <= 0f) progress = along;
                else
                {
                    held = along >= .85f ? held + Time.unscaledDeltaTime : Mathf.Max(0f, held - Time.unscaledDeltaTime * 2f);    // easing off lets it slip back
                    progress = Mathf.Clamp01(held / holdSeconds);
                }
            }
            else if (holdSeconds > 0f) { held += Time.unscaledDeltaTime; progress = Mathf.Clamp01(held / holdSeconds); }
            else progress = 1f;
            if (progress >= 1f) { if (!fireOnRelease) Complete(); else if (!armed) { armed = true; CabFeel.Sound(CabNoise.Tick, transform.position, .5f); } }
        }

        void Complete()
        {
            CabFeel.Sound(CabNoise.Tick, transform.position, .6f);
            if (combined && step < steps.Count - 1)      // one movement done: show it, then offer the next from the start
            {
                LetGo(false);
                progress = 0f; held = 0f; along = 0f; turned = 0f; wrong = false; view?.Flash(); Take(step + 1);
                if (Mouse.current != null && Mouse.current.leftButton.isPressed && direction != HoloDirection.None && !Keyed)
                {
                    holding = true; dragStart = AimInput.Position;
                }
                else
                {
                    holding = false;
                }
                return;
            }
            state = State.Done; holding = false; progress = 0f; wrong = false; linger = .7f; view?.Flash();
            LetGo(true); InteractRecord.Add(recordId); door?.Toggle(); onSuccess.Invoke(); Succeeded?.Invoke();
        }

        public void ClearPreview() { view?.RemoveFromHierarchy(); view = null; }

        // review captures: the prompt as it looks in focus, part way through
        public void PreviewOpen(Camera c, float amount = .6f, bool wrongWay = false, int atStep = -1)
        {
            if (atStep >= 0) { if (steps.Count == 0) steps = Habit(word); Take(atStep); }
            cam = c; wrong = wrongWay; Physics.SyncTransforms();
            var sheet = InteractLayer.Sheet("prompts", InteractLayer.Prompts);
            if (view == null || view.panel == null) { view?.RemoveFromHierarchy(); view = new PromptView(); sheet.Add(view); }
            var at = InteractLayer.ToPanel(cam, sheet, transform.position);
            view.style.left = at.x; view.style.top = at.y; view.Mirror(at.x > InteractLayer.Size(sheet).x * .74f);
            view.Shape(Shape()); view.Steps(step, combined ? steps.Count : 0); view.Set(Glyph(), word, How(), KeyName);
            view.State(true, true, available != null && !available(), false, wrongWay ? 0f : amount, timeLimit > 0f ? .7f : -1f, 0f, -1f, wrongWay);
        }
    }
}
