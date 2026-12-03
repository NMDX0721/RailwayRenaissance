using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Something that turns on an axle. The running wheel is cranked round by circling the pointer (it keeps spinning when let go); the paper
    // roll is pulled downwards. An optional hanging sheet grows while the roll turns and slowly winds back.
    public sealed class MouseSpinToy : MouseToy
    {
        public Transform rotor;
        public Vector3 axis = Vector3.right;
        public Quaternion rest = Quaternion.identity;
        public bool crank = true;                 // circle gesture (Drag receives degrees in x); otherwise a downward pull
        public float push = 320f;                 // degrees per second from one Click
        public float friction = .55f;             // share of speed lost per second
        public Transform sheet;                   // pivot at the top edge, stretches along y
        public float sheetMax = 2.1f;
        public float angle, speed;
        float pulled; bool held;

        public override void Press(int part, Ray ray) => held = true;
        public override void Release(int part, bool tapped) { held = false; if (tapped) speed += push * .25f; }
        public override void Click(int part) => speed = Mathf.Clamp(speed + push, -900f, 900f);

        public override void Drag(int part, Ray ray, Vector2 d)
        {
            float dt = Mathf.Max(Time.unscaledDeltaTime, .008f);
            if (!crank) { speed = Mathf.Clamp(speed - d.y * 7f, -900f, 900f); return; }
            // seen from the side of the axle, the wheel follows the hand's direction of circling
            var cam = Camera.main;
            float facing = cam != null && rotor != null && Vector3.Dot(rotor.TransformDirection(axis), cam.transform.forward) < 0f ? -1f : 1f;
            Turn(d.x * facing, dt);
        }

        public void Turn(float degrees, float dt)
        {
            angle = Mathf.Repeat(angle + degrees, 360f);
            speed = Mathf.Lerp(speed, Mathf.Clamp(degrees / dt, -900f, 900f), .3f);
            Pose(Mathf.Abs(degrees));
        }

        public override float Progress(int part) => Mathf.Clamp01(Mathf.Abs(speed) / 600f);

        void Pose(float travelled)
        {
            if (rotor != null) rotor.localRotation = rest * Quaternion.AngleAxis(angle, axis);
            pulled = Mathf.Clamp01(pulled + travelled / 700f);
            if (sheet != null) sheet.localScale = new Vector3(1f, Mathf.Lerp(1f, sheetMax, pulled), 1f);
        }

        public override void Step(float dt)
        {
            if (!held && Mathf.Abs(speed) > .5f)
            {
                angle = Mathf.Repeat(angle + speed * dt, 360f);
                Pose(Mathf.Abs(speed) * dt);
                speed *= Mathf.Pow(1f - friction, dt);
                return;
            }
            if (held) { speed *= Mathf.Pow(.2f, dt); return; }
            speed = 0f; if (pulled <= 0f) return;
            pulled = Mathf.MoveTowards(pulled, 0f, dt * .18f);
            if (sheet != null) sheet.localScale = new Vector3(1f, Mathf.Lerp(1f, sheetMax, pulled), 1f);
        }
    }
}
