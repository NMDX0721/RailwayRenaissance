using RailwayRenaissance.Cab.Research;
using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // One driving control as a thing the hand holds: it goes notch by notch with the drag and stays where it is left.
    public class CabDriveDial : MonoBehaviour, IHandDial, IHandDriven
    {
        public CabDrivingTarget target; public CabEngineState state; public CabDriveHands hands;
        int from = -1;      // the notch it was taken hold of at

        CabDrivingAction Does => target.Action;
        public int Notches => Does == CabDrivingAction.Throttle ? 8 : Does == CabDrivingAction.Reverser ? 2 : 4;
        public int Notch
        {
            get
            {
                switch (Does)
                {
                    case CabDrivingAction.Throttle: return state.ThrottleNotch;
                    case CabDrivingAction.AutomaticBrake: return (int)state.BrakePos;
                    case CabDrivingAction.IndependentBrake: return Mathf.RoundToInt(state.IndependentBrakeNotch * 4f);
                    default: return (target.CabEnd == 3 ? -(int)state.Reverser : (int)state.Reverser) + 1;
                }
            }
        }
        public float Level => Notch / (float)Notches;

        public void Turn(float level)
        {
            if (state == null) return;
            if (from < 0) from = Notch;
            int want = Mathf.Clamp(Mathf.RoundToInt(level * Notches), 0, Notches);
            if (this is CabDriveWheel)
            {
                // the next notch comes after about three quarters of a turn past the last one, then a full turn each: no flicker at the edge
                float ahead = level * Notches - Notch;
                want = Mathf.Abs(ahead) >= .75f ? Mathf.Clamp(Notch + (ahead > 0f ? 1 : -1), 0, Notches) : Notch;
            }
            // the emergency notch takes a second pull, begun at full service
            if (Does == CabDrivingAction.AutomaticBrake && want == 4 && from < 3) want = 3;
            int now = Notch; if (want == now) return;
            if (!CabChangeover.Allows(target.CabEnd)) { hands.Say(target.CabEnd == 3 ? "尾端驾驶室未启用：插入钥匙后才能操作" : "头端驾驶室未启用：插入钥匙后才能操作"); return; }
            CabManualControlIntent.Notify(state);
            int next = now + (want > now ? 1 : -1); bool went = true;
            switch (Does)
            {
                case CabDrivingAction.Throttle: went = state.SetThrottle(next); break;
                case CabDrivingAction.AutomaticBrake: state.SetBrakeNotch((BrakeNotch)next); break;
                case CabDrivingAction.IndependentBrake: state.SetIndependentBrake(next * .25f); break;
                default: went = state.SetReverser((ReverserPosition)(target.CabEnd == 3 ? 1 - next : next - 1)); break;
            }
            if (!went || Notch == now) { hands.Say(hands.Blocked(Does) ?? state.LastProcedureWarning); return; }
            target.ApplyVisual(); CabFeel.Sound(CabNoise.Click, transform.position, .55f); InteractRecord.Add("cab." + Does);
        }
        public void Settle() => from = -1;

        public Vector2 Travel(Camera cam)
        {
            // brakes are applied by pulling the handle back; the reverser is pushed forward to go forwards
            if (Does == CabDrivingAction.AutomaticBrake || Does == CabDrivingAction.IndependentBrake) return Vector2.down * 260f;
            return Vector2.up * 220f;
        }
        public void Hand(float amount, bool lastStep) { }
        public void Free(bool done) { }
    }

    // the throttle hand wheel is circled
    // one full turn is one notch (the whole wheel is eight turns, not one), so a casual swirl no longer runs through the notches
    public sealed class CabDriveWheel : CabDriveDial, IHandRotary { public float Sweep => 360f * Notches; }

    // Puts the hand on everything at the two desks: the throttle wheel, the three levers, the fuel pump switch and the stop button, and
    // says in the middle of the screen why a control will not go.
    public sealed class CabDriveHands : MonoBehaviour
    {
        public int Fitted { get; private set; }
        public string LastSaid { get; private set; } = "";
        CabEngineState state; CabSimulationDriver driver; InteractPanel note; float noteFor;

        public void Fit()
        {
            driver = FindAnyObjectByType<CabSimulationDriver>(); state = driver != null ? driver.GetComponent<CabEngineState>() : null;
            var motion = FindAnyObjectByType<CabRailMotion>(); if (state == null || motion == null) return;
            var frame = motion.Vehicle;
            foreach (var target in FindObjectsByType<CabDrivingTarget>(FindObjectsSortMode.None))
            {
                if (target.Action == CabDrivingAction.ParkingBrake || target.GetComponent<CabDriveDial>() != null) continue;
                var dial = target.Action == CabDrivingAction.Throttle ? target.gameObject.AddComponent<CabDriveWheel>() : target.gameObject.AddComponent<CabDriveDial>();
                dial.target = target; dial.state = state; dial.hands = this;
                var a = Node("Holo_Action_Drive_" + target.Action, target.transform.parent, Over(frame, target, .05f));
                a.dial = dial; a.follower = dial; a.form = target.Action == CabDrivingAction.Throttle ? PromptForm.Wheel : PromptForm.Lever;
                var mine = dial;
                var held = target; a.touch = () => Over(frame, held, 0f);
                a.aim = h => h.word = Title(mine); a.aim(a);
                a.hint = () => { a.word = Title(mine); return Blocked(mine.target.Action) ?? How(mine.target.Action); };
                if (target.GetComponent<CabWorkedByHand>() == null) target.gameObject.AddComponent<CabWorkedByHand>();
                Fitted++;
            }
            foreach (var part in FindObjectsByType<CabStartupClickTarget>(FindObjectsSortMode.None))
            {
                var c = part.Controls; var target = part; if (c == null || part.GetComponent<CabWorkedByHand>() != null) continue;
                if (part.Action != CabStartupAction.FuelPump && part.Action != CabStartupAction.Stop) continue;
                var look = part.GetComponentInChildren<Renderer>(); var middle = look != null ? look.bounds.center : part.transform.position;
                var a = Node("Holo_Action_" + part.Action, part.transform, middle + frame.up * .045f); a.shy = true;
                a.touch = () => look != null ? look.bounds.center : target.transform.position;
                a.gesture = part.Action == CabStartupAction.FuelPump ? RailwayRenaissance.Characters.HandGesture.Flick : RailwayRenaissance.Characters.HandGesture.Press;
                if (part.Action == CabStartupAction.FuelPump)
                {
                    a.form = PromptForm.Knob;
                    a.aim = h => h.Say(c.FuelPumpEnabled ? "关闭燃油泵" : "开启燃油泵", c.FuelPumpEnabled ? HoloDirection.RotateBack : HoloDirection.Rotate); a.aim(a);
                    a.available = () => { if (c.MasterEnabled && !state.IsEngineStarted) return true; a.lockReason = state.IsEngineStarted ? "先停机" : "先插钥匙、开主控"; return false; };
                }
                else
                {
                    a.word = "停止柴油机"; a.holdSeconds = 1f; a.follower = part.gameObject.AddComponent<CabHandFittings.Push>();
                }
                a.onSuccess.AddListener(() => { if (!target.Activate()) Say(c.LastWarning); });
                part.gameObject.AddComponent<CabWorkedByHand>();
                Fitted++;
            }
        }

        static HoloAction Node(string name, Transform parent, Vector3 at)
        {
            var o = new GameObject(name) { layer = parent.gameObject.layer }; o.transform.position = at; o.transform.SetParent(parent, true);
            var a = o.AddComponent<HoloAction>(); a.range = 1.4f; return a;
        }

        static Vector3 Over(Transform frame, CabDrivingTarget target, float lift)
        {
            var box = target.GetComponentInChildren<Collider>(); var at = box != null ? box.bounds.center : target.transform.position;
            return at + frame.up * ((box != null ? box.bounds.extents.y : 0f) + lift);
        }

        static string Title(CabDriveDial d)
        {
            var s = d.state;
            switch (d.target.Action)
            {
                case CabDrivingAction.Throttle: return $"牵引 {s.ThrottleNotch}/8";
                case CabDrivingAction.AutomaticBrake: return "自动制动 " + s.GetBrakeNotchString();
                case CabDrivingAction.IndependentBrake: return $"独立制动 {s.IndependentBrakeNotch:P0}";
                default: return "换向 " + s.GetReverserString();
            }
        }

        static string How(CabDrivingAction does) => does == CabDrivingAction.Throttle ? "画圈：顺时针加档" : does == CabDrivingAction.Reverser ? "上推向前 · 下拉向后" : "下拉施加 · 上推缓解";

        // what still stands between the player and moving off, for the control concerned; null when nothing does
        public string Blocked(CabDrivingAction does)
        {
            if (does == CabDrivingAction.Reverser)
            {
                if (!state.IsEngineRunning) return "先启动柴油机";
                if (state.ThrottleNotch != 0 || Mathf.Abs(state.CurrentSpeedKmh) > .36f) return "先停稳、牵引归零";
                return null;
            }
            if (does != CabDrivingAction.Throttle || state.ThrottleNotch > 0) return null;
            if (!state.IsEngineRunning) return "先启动柴油机";
            if (CabDoorInterlock.TractionBlockReason != null) return CabDoorInterlock.TractionBlockReason;
            if (state.Reverser == ReverserPosition.Neutral) return "换向手柄推到前进";
            if (state.MainReservoirKpa < 600f) return $"总风充气中 {state.MainReservoirKpa:F0}/600 kPa";
            if (driver.ParkingBrake) return "先缓解停放制动";
            if (state.IndependentBrakeNotch > 0f) return "缓解独立制动";
            if (state.BrakePipeKpa < 470f) return state.BrakePos == BrakeNotch.Run || state.BrakePos == BrakeNotch.Release ? $"列车管充风中 {state.BrakePipeKpa:F0}/470 kPa" : "自动制动推到运转位";
            if (state.BrakeCylinderKpa >= 20f) return "制动缓解中";
            return null;
        }

        public void Say(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            LastSaid = text; noteFor = 2.8f;
            if (note == null) { note = new InteractPanel(PanelDock.TopCenter, 460f, margin: 14f).Offset(0f, 118f); note.Text(() => LastSaid, InteractTheme.Body, InteractTheme.Urgent); }
            note.Refresh();
        }

        void Update()
        {
            if (note == null) return;
            noteFor -= Time.unscaledDeltaTime; note.Refresh(); if (noteFor <= 0f) { note.Remove(); note = null; }
        }
        void OnDisable() { note?.Remove(); note = null; }
    }
}
