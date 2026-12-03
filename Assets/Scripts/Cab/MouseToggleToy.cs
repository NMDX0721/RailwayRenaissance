using System;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Two-state fitting (door, curtain, fridge door, lamp, tap). Doors and curtains are swung by hand: the pose follows the drag along the
    // way the grabbed edge really moves on screen, and on release it springs to whichever end it is heading for. Lamp and tap flip on Click.
    public sealed class MouseToggleToy : MouseToy
    {
        [Serializable]
        public struct Motion
        {
            public Transform target;
            public Vector3 positionOff, positionOn, scaleOff, scaleOn;
            public Quaternion rotationOff, rotationOn;
        }

        public Motion[] motions = new Motion[0];
        public Vector3 handle;                      // point on motions[0].target (its own space) that the hand takes hold of
        public GameObject[] onlyWhenOn = new GameObject[0];
        public Renderer[] swapRenderers = new Renderer[0];
        public Material materialOff, materialOn;
        public bool on;
        [Range(0, 1)] public float value;          // current pose: 0 = off, 1 = on (the mouse door starts ajar in between)
        public float autoOffSeconds;               // > 0: switches itself off again (the tap)
        public float stiffness = 90f, damping = 13f;
        float velocity, timer, flick;
        bool held;
        bool settled = true;                       // holds the saved pose until first used

        public override void Click(int part) => Set(!on);

        public void Set(bool state)
        {
            on = state; settled = false; timer = autoOffSeconds;
            Show(on);
            if (materialOn != null && materialOff != null) foreach (var r in swapRenderers) if (r != null) r.sharedMaterial = on ? materialOn : materialOff;
        }

        void Show(bool visible) { foreach (var g in onlyWhenOn) if (g != null) g.SetActive(visible); }

        public override void Press(int part, Ray ray) { held = true; velocity = 0f; flick = 0f; settled = true; }

        public override void Drag(int part, Ray ray, Vector2 d)
        {
            if (!held || motions.Length == 0) return;
            var cam = Camera.main; if (cam == null) return;
            Swipe(d, Tangent(part, cam), Time.unscaledDeltaTime);
        }

        // advance the pose by a pointer movement; `tangent` is the screen movement of the handle over the whole travel
        public void Swipe(Vector2 d, Vector2 tangent, float dt)
        {
            if (tangent.sqrMagnitude < 1f) tangent = Vector2.right * 220f;
            float length = Mathf.Clamp(tangent.magnitude, 110f, 420f);          // short or very long travels stay comfortable
            float change = Vector2.Dot(d, tangent.normalized) / length;
            value = Mathf.Clamp01(value + change);
            if (dt > 0f) flick = Mathf.Lerp(flick, change / dt, .35f);
            Show(value > .06f);
            Apply();
        }

        public override void Release(int part, bool tapped)
        {
            if (!held) return;
            held = false;
            if (tapped) { velocity = value > .5f ? -.9f : .9f; settled = false; on = value > .5f; if (value > .02f && value < .98f) on = true; return; }   // a tap only nudges it
            float heading = value + flick * .12f;
            Set(heading > .5f);
            velocity = Mathf.Clamp(flick, -5f, 5f);
        }

        public override float Progress(int part) => value;

        public Vector3 HandleAt(float v)
        {
            var m = motions[0];
            var local = Vector3.LerpUnclamped(m.positionOff, m.positionOn, v)
                      + Quaternion.SlerpUnclamped(m.rotationOff, m.rotationOn, v) * Vector3.Scale(Vector3.LerpUnclamped(m.scaleOff, m.scaleOn, v), handle);
            return m.target.parent != null ? m.target.parent.TransformPoint(local) : local;
        }

        public override Vector2 Tangent(int part, Camera cam)
        {
            if (motions.Length == 0 || motions[0].target == null || cam == null) return Vector2.zero;
            float a = Mathf.Clamp(value, 0f, .9f);
            var p = cam.WorldToScreenPoint(HandleAt(a)); var q = cam.WorldToScreenPoint(HandleAt(a + .1f));
            return (Vector2)(q - p) * 10f;
        }

        public override void Step(float dt)
        {
            if (held) return;
            if (on && autoOffSeconds > 0f) { timer -= dt; if (timer <= 0f) Set(false); }
            if (settled) return;
            float goal = on ? 1f : 0f;
            for (float left = dt; left > 0f; left -= .016f)
            {
                float h = Mathf.Min(left, .016f);
                velocity += ((goal - value) * stiffness - velocity * damping) * h; value += velocity * h;
            }
            if (Mathf.Abs(goal - value) < .001f && Mathf.Abs(velocity) < .005f) { value = goal; velocity = 0f; settled = true; }
            Apply();
        }

        public void Apply()
        {
            foreach (var m in motions)
            {
                if (m.target == null) continue;
                m.target.localPosition = Vector3.LerpUnclamped(m.positionOff, m.positionOn, value);
                m.target.localRotation = Quaternion.SlerpUnclamped(m.rotationOff, m.rotationOn, value);
                m.target.localScale = Vector3.LerpUnclamped(m.scaleOff, m.scaleOn, value);
            }
            CabPhysicsQueries.MarkDirty();
        }
    }
}
