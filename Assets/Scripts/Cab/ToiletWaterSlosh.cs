using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Physical slosh for the bowl and basin water: the car's acceleration (braking, traction, curves, rail joints) drives a damped spring whose displacement tilts the
    // water surface, and speed adds fine ripple. It reads the car's own motion, so it works with CabRailMotion or any other mover. Feeds RR/ToiletWater through a property block.
    [ExecuteAlways]
    public sealed class ToiletWaterSlosh : MonoBehaviour
    {
        public string materialName = "Toilet_Water";
        public float stiffness = 38f, damping = 3.2f, gain = .06f, maxTilt = .35f;
        public Vector2 manualKick;        // review hook: an extra acceleration (m/s^2, car-local x lateral, y along z) applied this frame
        Renderer[] water; MaterialPropertyBlock block; Vector3 lastPos, lastVel; bool have; Vector2 disp, vel; float agitation;
        static readonly int Slosh = Shader.PropertyToID("_Slosh"), Agit = Shader.PropertyToID("_Agitation");

        void OnEnable() { water = null; have = false; }

        void Find()
        {
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true)) { var m = r.sharedMaterial; if (m != null && m.name == materialName) list.Add(r); }
            water = list.ToArray();
        }

        // Shared gate for every washroom water script: simulate only when the camera is near the washroom or one of its water surfaces is actually on screen.
        public const float WakeDistance = 7f;
        public static bool ShouldSimulate(Transform anchor, Renderer[] rs)
        {
            if (!Application.isPlaying) return true;
            var cam = Camera.main; if (cam != null && anchor != null && (cam.transform.position - anchor.position).sqrMagnitude < WakeDistance * WakeDistance) return true;
            if (rs != null) foreach (var r in rs) if (r != null && r.isVisible) return true;
            return false;
        }
        public bool Simulating { get; private set; }

        void LateUpdate()
        {
            if (water == null) Find();
            Simulating = ShouldSimulate(transform, water);
            if (!Simulating) { have = false; return; }   // asleep: no spring, no property-block writes
            float dt = Application.isPlaying ? Time.deltaTime : .02f; if (dt <= 0f) return;
            var car = transform.parent != null ? transform.parent : transform;
            Vector3 p = car.position, v = have ? (p - lastPos) / dt : Vector3.zero, a = have ? (v - lastVel) / dt : Vector3.zero;
            lastPos = p; lastVel = v; have = true;
            Vector3 la = car.InverseTransformDirection(a); if (la.magnitude > 30f) la = la.normalized * 30f;
            Vector2 acc = new Vector2(la.x, la.z) + manualKick; manualKick = Vector2.zero;
            // surface tilt follows the pseudo-force: braking (decel along +z) tips the water toward +z
            float h = Mathf.Min(dt, .02f);
            vel += (-stiffness * disp - damping * vel + acc * gain * stiffness * .5f) * h; disp += vel * h;
            disp = Vector2.ClampMagnitude(disp, maxTilt);
            float speed = v.magnitude; agitation = Mathf.Lerp(agitation, Mathf.Clamp01(speed / 40f) * 1.2f + vel.magnitude * 2f, 1f - Mathf.Exp(-4f * dt));
            Vector3 tiltWs = car.TransformDirection(new Vector3(disp.x, 0f, disp.y));
            if (block == null) block = new MaterialPropertyBlock();
            foreach (var r in water) { if (r == null) continue; r.GetPropertyBlock(block); block.SetVector(Slosh, new Vector4(tiltWs.x, 0f, tiltWs.z, 0f)); block.SetFloat(Agit, agitation); r.SetPropertyBlock(block); }
        }
    }
}
