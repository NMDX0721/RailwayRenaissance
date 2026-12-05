using RailwayRenaissance.Characters;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // First-person mouse paws, including two-joint digits driven by the current fitting gesture.
    [DefaultExecutionOrder(100)]
    public sealed class MousePaws : MonoBehaviour
    {
        const float Reach = .093f, TapSeconds = .38f, NibbleSeconds = .85f;

        static MousePaws instance;

        public static void Ensure(AtoCameraViews views)
        {
            if (instance != null || !Application.isPlaying) return;
            instance = views.gameObject.AddComponent<MousePaws>(); instance.views = views;
        }

        // something being worked: call every frame it lasts. progress 0..1 where the gesture has one; turned = degrees circled this frame
        public static void Work(Vector3 world, MouseGesture gesture, float progress = 0f, float turned = 0f, bool pinch = false)
        {
            if (instance == null) return;
            if (Time.frameCount - instance.workedAt > 1 || instance.working != gesture)
            {
                var eye = instance.cam != null ? instance.cam : Camera.main;
                instance.workingSide = eye != null && eye.transform.InverseTransformPoint(world).x < -.006f ? -1 : 1;
                instance.circle = 0f;
            }
            instance.working = gesture;
            instance.pinchFitting = pinch; instance.point = world; instance.progress = Mathf.Clamp01(progress); instance.circle += turned * Mathf.Deg2Rad;
            instance.workedAt = Time.frameCount;
        }

        public static void EndWork() { if (instance != null) instance.workedAt = -10; }

        // a quick dab with one paw
        public static void Tap(Vector3 world) { if (instance != null) { instance.shotPoint = instance.In(world); instance.tapAt = Time.unscaledTime; } }

        // a bite: both paws to the food and up to the mouth with it
        public static void Nibble(Vector3 world) { if (instance != null) { instance.shotPoint = instance.In(world); instance.nibbleAt = Time.unscaledTime; } }

        // food borne in the mouth, the paws under it: call every frame
        public static void Carry(Vector3 world) { if (instance != null) { instance.mouthful = world; instance.carriedAt = Time.frameCount; } }

        sealed class Paw { public MousePawHand hand; public Vector3 at, along, speed; public float roll, curl, open, pinch; public bool placed; }

        AtoCameraViews views; Camera cam; Transform body; PawSet set; string built; bool failed;
        bool pinchFitting;
        readonly Paw left = new Paw(), right = new Paw();
        MouseGesture working; Vector3 point, shotPoint, mouthful, lastEye;
        float progress, circle, stride, moving, tapAt = -10f, nibbleAt = -10f;
        int workingSide;
        int workedAt = -10, carriedAt = -10;

        Vector3 In(Vector3 world) => cam != null && cam.transform.parent != null ? cam.transform.parent.InverseTransformPoint(world) : world;
        Vector3 Out(Vector3 kept) => cam.transform.parent != null ? cam.transform.parent.TransformPoint(kept) : kept;

        bool Build(string path)
        {
            set = Resources.Load<PawSet>(path);
            if (set == null || set.originalLeft.mesh == null || set.originalRight.mesh == null || set.material == null)
                return false;
            body = new GameObject("Mouse_Paws").transform;
            body.SetParent(cam.transform, false);
            left.hand = new MousePawHand(body, "Left", set.originalLeft, set.material);
            right.hand = new MousePawHand(body, "Right", set.originalRight, set.material);
            left.placed = right.placed = false;
            built = path;
            return true;
        }

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null || views == null) return;
            bool wanted = AtoCameraViews.AsMouse && !CabDerailment.Active;
            string path = CrewRoster.Of(views.Current).paws;
            if (body != null && wanted && path != built)
            {
                Destroy(body.gameObject);
                body = null;
                failed = false;
            }
            if (body == null)
            {
                if (!wanted || failed || string.IsNullOrEmpty(path)) return;
                if (!Build(path)) { failed = true; Debug.LogWarning("MousePaws: no paws at " + path); return; }
                lastEye = cam.transform.localPosition;
            }
            if (body.parent != cam.transform) body.SetParent(cam.transform, false);
            body.gameObject.SetActive(wanted);
            if (!wanted) return;

            float dt = Mathf.Max(1e-4f, Mathf.Min(Time.unscaledDeltaTime, .05f));
            var eye = cam.transform.localPosition; var step = eye - lastEye; lastEye = eye; step.y = 0f;
            float pace = step.magnitude / dt; if (pace > 5f) pace = 0f;                 // a change of view, not a run
            moving = Mathf.Lerp(moving, pace > .08f && !views.MouseHopping ? 1f : 0f, 1f - Mathf.Exp(-10f * dt));
            var lib = MouseMotionLibrary.Shared;
            stride += dt * Mathf.Lerp(lib.pawWalkRate, lib.pawRunRate, Mathf.Clamp01((pace - .5f) / .6f)) * moving;
            Place(left, -1, dt); Place(right, 1, dt);
        }

        // Where one paw's tip should be and which way it points, all from the eye.
        void Place(Paw p, int side, float dt)
        {
            float now = Time.unscaledTime;
            var lib = MouseMotionLibrary.Shared;
            var rest = CabMouseSleep.Asleep ? lib.sleepPaw : views.MouseHopping ? lib.hopPaw : lib.restPaw;
            var tip = rest.Tip(side); var along = rest.Along(side);
            float roll = rest.roll * side, quick = rest.settle, curl = rest.curl, open = rest.open, pinch = 0f;

            if (!CabMouseSleep.Asleep && !views.MouseHopping)
            {
                // one paw forward and lifted while the other draws back
                float wave = Mathf.Sin(stride + (side > 0 ? 0f : Mathf.PI));
                tip += new Vector3(0f, Mathf.Max(0f, Mathf.Cos(stride + (side > 0 ? 0f : Mathf.PI))) * lib.pawStrideLift - .004f, wave * lib.pawStrideReach) * moving;
                tip.y += Mathf.Sin(now * 2.6f + side * .8f) * .0009f;                   // breathing
            }

            Vector3 Near(Vector3 world)
            {
                var local = cam.transform.InverseTransformPoint(world);
                local.z = Mathf.Max(local.z, .06f);
                local = Vector3.ClampMagnitude(local, Reach);
                local.x = Mathf.Clamp(local.x, -.07f, .07f); local.y = Mathf.Clamp(local.y, -.065f, .05f);
                return local;
            }
            bool Mine(Vector3 local) => local.x < -.006f ? side < 0 : side > 0;       // which paw is nearer; straight ahead takes the right

            float nibble = (now - nibbleAt) / NibbleSeconds, tap = (now - tapAt) / TapSeconds;
            if (Time.frameCount - carriedAt <= 1)
            {
                curl = .55f;
                var food = Near(mouthful);
                tip = food + new Vector3(side * .016f, -.008f, 0f); along = new Vector3(-side * .65f, .45f, .6f); roll = -side * 60f;
            }
            else if (!CabMouseSleep.Asleep && Time.frameCount - workedAt <= 1)
            {
                var at = Near(point);
                bool both = working == MouseGesture.Lift || working == MouseGesture.Pull;
                if (both || side == workingSide)
                {
                    var shape = working == MouseGesture.Swing && pinchFitting ? lib.pinchSwing : lib.Paw(working);
                    var grip = at + new Vector3(both ? side * .012f : 0f, 0f, 0f) + shape.Offset(side);
                    var way = shape.Along(side); float turn = shape.Roll(side);
                    curl = shape.curlFrom >= 0f ? Mathf.Lerp(shape.curlFrom, shape.curl, progress) : shape.curl;
                    open = shape.open; pinch = shape.pinch;
                    switch (working)
                    {
                        // The fabric contact is at the pads, several millimetres ahead of the closed-paw reference.
                        case MouseGesture.Swing: if (pinchFitting) grip -= grip.normalized * shape.motion; break;
                        case MouseGesture.Turn: turn -= progress * shape.motion; break;
                        case MouseGesture.Crank: turn += Mathf.Sin(circle) * shape.motion; break;
                        case MouseGesture.Pull: grip.z -= shape.motion * Mathf.Abs(Mathf.Sin(now * shape.rate)); break;
                        case MouseGesture.Twist:
                        {
                            var round = Quaternion.AngleAxis(-progress * shape.motion, Vector3.forward);
                            grip = at + round * shape.Offset(side); turn -= progress * shape.motion; break;
                        }
                        case MouseGesture.Shake: grip.x += Mathf.Sin(now * shape.rate) * shape.motion; break;
                    }
                    tip = grip; along = way; roll = turn; quick = lib.pawWorkSettle;
                }
            }
            else if (!CabMouseSleep.Asleep && nibble >= 0f && nibble < 1f)
            {
                curl = .50f;
                var food = Near(Out(shotPoint)) + new Vector3(side * .012f, -.004f, 0f);
                var mouth = new Vector3(side * .012f, -.031f + Mathf.Sin(now * 38f) * .0025f, .072f);
                tip = nibble < .3f ? food : mouth; along = new Vector3(-side * .55f, .5f, .7f); roll = -side * 60f; quick = .045f;
            }
            else if (!CabMouseSleep.Asleep && tap >= 0f && tap < 1f)
            {
                var at = Near(Out(shotPoint));
                if (Mine(at))
                {
                    float out_ = Mathf.Sin(Mathf.PI * tap);
                    curl *= 1f - out_; open = .85f;
                    tip = Vector3.Lerp(tip, at, out_); along = Vector3.Lerp(along, new Vector3(0f, .1f, 1f), out_); quick = .035f;
                }
            }

            along.Normalize();
            var wrist = tip - along * (p.hand.TipLength * Mathf.Lerp(.99f, .78f, curl));
            if (!p.placed) { p.at = wrist; p.along = along; p.roll = roll; p.speed = Vector3.zero; p.placed = true; }
            p.at = Vector3.SmoothDamp(p.at, wrist, ref p.speed, quick, Mathf.Infinity, dt);
            float ease = 1f - Mathf.Exp(-18f * dt);
            p.along = Vector3.Slerp(p.along, along, ease); p.roll = Mathf.Lerp(p.roll, roll, ease);

            p.curl = Mathf.Lerp(p.curl, curl, ease);
            p.open = Mathf.Lerp(p.open, open, ease);
            p.pinch = Mathf.Lerp(p.pinch, pinch, ease);
            Vector3 shoulder = new Vector3(side * .036f, -.038f, .027f);
            Quaternion handRotation = Quaternion.LookRotation(p.along, Vector3.up) *
                Quaternion.Euler(0f, (1f - p.open) * side * 3f, p.roll);
            p.hand.Pose(shoulder, p.at, handRotation, side, p.curl, p.pinch, dt);
        }

        void OnDisable() { if (body != null) body.gameObject.SetActive(false); }
        void OnDestroy() { if (body != null) Destroy(body.gameObject); }
    }
}
