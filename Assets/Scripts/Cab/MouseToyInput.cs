using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    // One per scene: finds the fitting under (or beside) the pointer, reads the gesture it asks for and feeds the toy and the prompt UI.
    [RequireComponent(typeof(MouseToyUI))]
    public sealed class MouseToyInput : MonoBehaviour
    {
        // not serialized: the saved scene holds older, wider values
        const float GrabDistance = 2f;
        const float TouchRadius = 24f;             // screen pixels around a prompt node that also count as touching it
        MouseToyUI ui;
        MouseGrip held, pinned; Vector2 pinnedAt; Vector3 pinnedLook;
        Vector2 start, last;
        float travelled, since;
        readonly GestureReader reader = new GestureReader();

        void Awake() => ui = GetComponent<MouseToyUI>();

        public static MouseGrip Pick(Ray ray, float distance)
        {
            CabPhysicsQueries.Prepare();
            return Physics.Raycast(ray, out var hit, distance, ~0, QueryTriggerInteraction.Ignore) ? hit.collider.GetComponent<MouseGrip>() : null;
        }

        void Update()
        {
            var mouse = Mouse.current; var cam = Camera.main;
            if (mouse == null || cam == null) return;
            if (RailwayRenaissance.UI.Interact.ChoiceCard.Open || RailwayRenaissance.UI.Interact.FlowChartView.Open || RailwayRenaissance.UI.Interact.InteractPanel.ModalShown) return;   // a dialog is in front
            if (CabGaugeZoom.Active || CabMouseSleep.Asleep) return;
            var pointer = AimInput.Position; var ray = cam.ScreenPointToRay(pointer);
            if (held != null)
            {
                var d = pointer - last; last = pointer; travelled += d.magnitude; since += Time.unscaledDeltaTime;
                HoloCrosshair.Hot = true;
                if (mouse.leftButton.isPressed && held.isActiveAndEnabled)
                {
                    AimInput.Hold(); PromptFocus.Grip(this);
                    reader.Feed(held.gesture, ui.NodeScreen(held, cam), pointer, d, Time.unscaledDeltaTime);
                    if (held.Discrete) { if (reader.Completed) { held.toy.Click(held.part); ui.Flash(held); reader.Restart(); if (held.gesture != MouseGesture.Shake) { held = null; MousePaws.EndWork(); return; } } }
                    else held.toy.Drag(held.part, ray, held.gesture == MouseGesture.Crank ? new Vector2(reader.TurnThisFrame, 0) : d);
                    PresentGrip(held, held.Discrete ? reader.Progress : held.toy.Progress(held.part), reader.TurnThisFrame);
                    ui.Focus(held, true, held.Discrete ? reader.Progress : held.toy.Progress(held.part), pointer);
                    return;
                }
                bool tapped = travelled < 8f && since < .5f;
                held.toy.Release(held.part, tapped);
                MousePaws.EndWork();
                if (tapped) { ui.Nudge(held); if (AtoCameraViews.AsMouse) MousePaws.Tap(held.GripPoint); }
                held = null;
                return;
            }
            if (mouse.rightButton.isPressed || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) { ui.Focus(null, false, -1f, pointer); return; }
            var grip = Pick(ray, GrabDistance);
            if (grip == null && !CabGaugeZoom.Aimed) grip = ui.Nearest(pointer, TouchRadius);
            // up / down pick another action of the same fitting; it stays picked until the pointer settles on something else
            var keys = Keyboard.current;
            int step = keys == null ? 0 : keys.downArrowKey.wasPressedThisFrame ? 1 : keys.upArrowKey.wasPressedThisFrame ? -1 : 0;
            if (step != 0) { var next = ui.Step(step); if (next != null) { pinned = next; pinnedAt = pointer; pinnedLook = cam.transform.forward; } }
            if (pinned != null)
            {
                bool movedOn = (pointer - pinnedAt).magnitude > 24f || Vector3.Angle(pinnedLook, cam.transform.forward) > 3f;
                if (!pinned.isActiveAndEnabled || !ui.Reaches(pinned) || movedOn && grip != null && grip != pinned) pinned = null;
                else grip = pinned;
            }
            ui.Focus(grip, false, -1f, pointer);
            if (grip == null || grip.toy == null || ui.Quiet || PromptFocus.Taken(ui)) return;
            HoloCrosshair.Hot = true;
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > .01f) { grip.toy.Scroll(grip.part, Mathf.Sign(scroll)); if (AtoCameraViews.AsMouse) MousePaws.Tap(grip.GripPoint); }
            if (mouse.leftButton.wasPressedThisFrame)
            {
                AimInput.Hold(); PromptFocus.Grip(this); held = grip; start = last = pointer; travelled = 0f; since = 0f; reader.Restart();
                if (!grip.Discrete) grip.toy.Press(grip.part, ray);
                PresentGrip(grip, 0f, 0f);
            }
        }

        public static void PresentGrip(MouseGrip grip, float progress, float turn)
        {
            if (!AtoCameraViews.AsMouse) return;
            var camera = Camera.main;
            Vector3 point = camera != null ? grip.GripPointFrom(camera.transform.position) : grip.GripPoint;
            MousePaws.Work(point, grip.gesture, progress, turn, grip.PinchGrip);
        }

        void OnDisable() { if (held != null && held.toy != null) held.toy.Release(held.part, false); held = null; MousePaws.EndWork(); }
    }

    // Recognises circling, shaking and holding from the pointer path.
    public sealed class GestureReader
    {
        const float TwistDegrees = 270f, ShakeSwing = 22f, HoldSeconds = .7f;
        const int ShakeReversals = 3;
        float turned, held, lastAngle, extreme; int direction, reversals; bool started;
        public float TurnThisFrame { get; private set; }
        public float Progress { get; private set; }
        public bool Completed => Progress >= 1f;

        public void Restart() { turned = held = extreme = 0f; direction = reversals = 0; started = false; Progress = 0f; TurnThisFrame = 0f; }

        public void Feed(MouseGesture gesture, Vector2 centre, Vector2 pointer, Vector2 delta, float dt)
        {
            TurnThisFrame = 0f;
            var arm = pointer - centre;
            if (gesture == MouseGesture.Twist || gesture == MouseGesture.Crank)
            {
                if (arm.magnitude < 12f) { started = false; return; }
                float a = Mathf.Atan2(arm.y, arm.x) * Mathf.Rad2Deg;
                if (started) TurnThisFrame = Mathf.Clamp(Mathf.DeltaAngle(lastAngle, a), -60f, 60f);
                lastAngle = a; started = true; turned += TurnThisFrame;
                if (gesture == MouseGesture.Twist) Progress = Mathf.Clamp01(Mathf.Abs(turned) / TwistDegrees);
            }
            else if (gesture == MouseGesture.Shake)
            {
                if (!started) { extreme = pointer.x - delta.x; started = true; }
                if (direction >= 0 && pointer.x > extreme) { if (direction == 0 && pointer.x - extreme > ShakeSwing) direction = 1; if (direction == 1) extreme = pointer.x; }
                if (direction <= 0 && pointer.x < extreme) { if (direction == 0 && extreme - pointer.x > ShakeSwing) direction = -1; if (direction == -1) extreme = pointer.x; }
                if (direction == 1 && extreme - pointer.x > ShakeSwing) { direction = -1; extreme = pointer.x; reversals++; }
                else if (direction == -1 && pointer.x - extreme > ShakeSwing) { direction = 1; extreme = pointer.x; reversals++; }
                Progress = Mathf.Clamp01((reversals + (direction != 0 ? .5f : 0f)) / (ShakeReversals + .5f));
                if (reversals >= ShakeReversals) Progress = 1f;
            }
            else if (gesture == MouseGesture.Hold) { held += dt; Progress = Mathf.Clamp01(held / HoldSeconds); }
        }
    }
}
