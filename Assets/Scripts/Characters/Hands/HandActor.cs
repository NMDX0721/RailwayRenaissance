using UnityEngine;

namespace RailwayRenaissance.Characters
{
    // Plays the shared gestures on a rig. Two kinds of request: Play, one movement there and back (a button pressed), and Hold,
    // called every frame while something is being worked (a lever dragged, a wheel wound). Points are kept in `space` (the car, say),
    // so they stay on their object while it travels.
    public sealed class HandActor
    {
        struct Cue { public HandGesture gesture; public Vector3 point, move, fingers, back; public float twist, effort; public bool aligned; }

        sealed class State
        {
            public Cue held, shot; public int heldFrame = -10; public float shotAt = -10f;
            public Vector3 wrist, fingers, back, velocity; public readonly float[] curl = { .25f, .2f, .3f, .35f, .4f };
            public float weight; public bool placed; public HandShape shape;
        }

        public readonly HandRig Rig;
        readonly State left = new State(), right = new State();
        readonly HandGestureLibrary library;
        public Transform space;

        public HandActor(HandRig rig, HandGestureLibrary gestures = null) { Rig = rig; library = gestures != null ? gestures : HandGestureLibrary.Shared; }

        State Of(int side) => side > 0 ? right : left;
        Vector3 In(Vector3 world) => space != null ? space.InverseTransformPoint(world) : world;
        Vector3 InWay(Vector3 world) => space != null ? space.InverseTransformVector(world) : world;
        Vector3 Out(Vector3 local) => space != null ? space.TransformPoint(local) : local;
        Vector3 OutWay(Vector3 local) => space != null ? space.TransformVector(local) : local;

        public bool Busy(int side) => Time.frameCount - Of(side).heldFrame <= 1 || Time.unscaledTime - Of(side).shotAt < library.Get(Of(side).shot.gesture).seconds;
        public float Weight(int side) => Of(side).weight;

        public void Play(int side, HandGesture gesture, Vector3 world, Vector3 move = default)
        {
            var s = Of(side); s.shot = new Cue { gesture = gesture, point = In(world), move = InWay(move), effort = 1f }; s.shotAt = Time.unscaledTime;
        }

        public void Hold(int side, HandGesture gesture, Vector3 world, float twist = 0f, float effort = 0f)
        {
            var s = Of(side); s.held = new Cue { gesture = gesture, point = In(world), twist = twist, effort = effort }; s.heldFrame = Time.frameCount;
        }

        // Like Hold, but the hand's direction is given instead of worked out from the shoulder: `fingers` is where the fingers point and
        // `back` where the back of the hand faces (world directions). For things held in a particular way, such as a tablet.
        public void HoldAligned(int side, HandGesture gesture, Vector3 world, Vector3 fingers, Vector3 back, float effort = 0f)
        {
            var s = Of(side);
            s.held = new Cue { gesture = gesture, point = In(world), fingers = InWay(fingers).normalized, back = InWay(back).normalized, effort = effort, aligned = true };
            s.heldFrame = Time.frameCount;
        }

        // Pose one hand for this frame. `view` gives the player's (or figure's) up and facing; `rest` is where the wrist waits.
        // With ownsRest the hand is always posed; without, it is left to the figure's own animation whenever it has nothing to do.
        public void Tick(int side, Transform view, Vector3 rest, float dt, bool ownsRest = true)
        {
            var s = Of(side); var arm = Rig.Side(side);
            bool holding = Time.frameCount - s.heldFrame <= 1;
            var shotShape = library.Get(s.shot.gesture);
            float t = (Time.unscaledTime - s.shotAt) / Mathf.Max(.1f, shotShape.seconds);
            bool playing = !holding && t >= 0f && t < 1f;
            Cue cue = holding ? s.held : s.shot;
            var shape = holding || playing ? library.Get(cue.gesture) : library.Get(HandGesture.Relaxed);

            float reach = 0f, push = 0f, effort = 0f;
            if (holding) { reach = 1f; effort = cue.effort; }
            else if (playing)
            {
                // out to the thing, on into it, a moment there, and back
                reach = t < .38f ? Mathf.SmoothStep(0f, 1f, t / .38f) : t > .68f ? Mathf.SmoothStep(1f, 0f, (t - .68f) / .32f) : 1f;
                push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.38f, .55f, t));
                effort = push;
            }
            s.weight = Mathf.MoveTowards(s.weight, reach > 0f ? 1f : 0f, dt * 6f);
            if (!ownsRest && s.weight <= 0f) { s.placed = false; return; }

            for (int i = 0; i < 5; i++)
            {
                float open = shape.curl[i], shut = shape.closed != null && shape.closed.Length == 5 ? shape.closed[i] : open;
                s.curl[i] = Mathf.Lerp(s.curl[i], Mathf.Lerp(open, shut, effort), 1f - Mathf.Exp(-18f * dt));
            }

            var idle = library.Get(HandGesture.Relaxed);
            Vector3 Mirrored(Vector3 v) => new Vector3(v.x * side, v.y, v.z);
            var restFingers = view.rotation * Mirrored(idle.fingers).normalized;
            var restBack = view.rotation * Mirrored(idle.back).normalized;
            var elbow = view.TransformDirection(new Vector3(side * .35f, -1f, -.15f));
            var restWrist = view.TransformPoint(rest);

            Vector3 wrist = restWrist, fingers = restFingers, back = restBack;
            if (reach > 0f)
            {
                var point = Out(cue.point);
                var towards = point - arm.upper.position; if (towards.sqrMagnitude < 1e-4f) towards = view.forward;
                var frame = Quaternion.LookRotation(towards.normalized, view.up);
                var twist = Quaternion.AngleAxis(-cue.twist, towards.normalized);
                var actFingers = twist * (frame * Mirrored(shape.fingers).normalized);
                var actBack = twist * (frame * Mirrored(shape.back).normalized);
                if (holding && cue.aligned) { actFingers = OutWay(cue.fingers).normalized; actBack = OutWay(cue.back).normalized; }
                var move = playing ? OutWay(cue.move) : Vector3.zero;
                if (playing && move.sqrMagnitude < 1e-6f) move = towards.normalized * shape.stroke;
                var goal = point + move * push - move.normalized * (playing ? shape.stroke * .6f : 0f);
                if (cue.gesture == HandGesture.Rub)
                {
                    float wave = Mathf.Sin(Time.unscaledTime * 9f) * .028f;
                    goal += view.right * side * .022f + view.forward * wave * side + view.up * Mathf.Abs(wave) * .3f * side;
                }
                // which part of the hand arrives depends on how it is shaped: pose once, see where that part is, and correct
                var guess = goal - actFingers * .09f;
                Rig.Pose(arm, guess, actFingers, actBack, s.curl, elbow);
                guess += goal - Rig.Contact(arm, shape.contact);
                wrist = Vector3.Lerp(restWrist, guess, reach);
                fingers = Vector3.Slerp(restFingers, actFingers, reach);
                back = Vector3.Slerp(restBack, actBack, reach);
            }

            // eased in the viewer's own frame, so turning the head does not drag the hands behind
            Vector3 w = view.InverseTransformPoint(wrist), f = view.InverseTransformDirection(fingers), b = view.InverseTransformDirection(back);
            if (!s.placed) { s.wrist = w; s.fingers = f; s.back = b; s.velocity = Vector3.zero; s.placed = true; }
            s.wrist = Vector3.SmoothDamp(s.wrist, w, ref s.velocity, holding ? .055f : .075f, Mathf.Infinity, dt);
            float turn = 1f - Mathf.Exp(-16f * dt);
            s.fingers = Vector3.Slerp(s.fingers, f, turn); s.back = Vector3.Slerp(s.back, b, turn);
            Rig.Pose(arm, view.TransformPoint(s.wrist), view.TransformDirection(s.fingers), view.TransformDirection(s.back), s.curl, elbow);
        }
    }
}
