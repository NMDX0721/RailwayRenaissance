using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    // What the weight and speed of the train do to someone riding in it: the body goes on when it brakes and sinks back when it pulls
    // (with a last jolt as it stops), sways and trembles more the faster it runs, and bumps over each rail joint. Only the eye is
    // moved, and only while the camera renders, so nothing that reads or sets the view sees it. Position and field of view only:
    // CabFeel owns the camera's rotation in the same way.
    public sealed class CabInertia : MonoBehaviour
    {
        const float RailLength = 25f;

        static CabInertia instance;
        public static float Rough = 1f;           // the overspeed monitor turns this up as the ride goes wild

        public static void Ensure(AtoCameraViews views)
        {
            if (instance != null || !Application.isPlaying) return;
            instance = views.gameObject.AddComponent<CabInertia>(); instance.views = views;
        }

        AtoCameraViews views; CabRailMotion motion; CabSimulationDriver driver; Camera shown;
        float lean, leanSpeed, bump, bumpAge = 9f, speed;
        Vector3 offset, held; float widen, heldFov; Camera moved; int joint; bool second; float secondAt;

        void OnEnable() { RenderPipelineManager.beginCameraRendering += Before; RenderPipelineManager.endCameraRendering += After; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Before; RenderPipelineManager.endCameraRendering -= After; }

        void LateUpdate()
        {
            if (motion == null) motion = FindAnyObjectByType<CabRailMotion>();
            if (driver == null) driver = FindAnyObjectByType<CabSimulationDriver>();
            offset = Vector3.zero; widen = 0f;
            if (motion == null || motion.Vehicle == null || driver == null || driver.Model == null || driver.SimulationPaused || CabDerailment.Active) { lean = leanSpeed = 0f; return; }
            var s = driver.Model.State;
            float dt = Mathf.Max(1e-4f, Mathf.Min(Time.deltaTime, .05f));
            speed = Mathf.Abs((float)s.SpeedMps);

            // a lightly damped spring: braking throws the eye towards the way of travel, and it swings back when the push ends
            float target = Mathf.Clamp(-(float)s.Acceleration * .06f, -.09f, .09f);
            leanSpeed += ((target - lean) * 55f - leanSpeed * 6.5f) * dt; lean += leanSpeed * dt;

            int now = Mathf.FloorToInt((float)motion.Station / RailLength);
            if (now != joint) { joint = now; if (speed > 2f && Mathf.Abs((float)s.SpeedMps) < 80f) { Knock(); second = true; secondAt = Time.time + Mathf.Min(.45f, 2.4f / speed); } }
            if (second && Time.time >= secondAt) { second = false; Knock(); }
            bumpAge += dt;

            float fast = Mathf.Clamp01(speed / 28f); float a = fast * fast * Rough, t = Time.time;
            float sway = (Mathf.Sin(t * 8.1f) * .6f + (Mathf.PerlinNoise(t * 2.3f, .3f) - .5f) * 1.6f) * .011f * a;
            float tremble = (Mathf.PerlinNoise(t * 19f, 1.7f) - .5f) * .012f * a + (Mathf.PerlinNoise(t * 41f, 4.1f) - .5f) * .004f * Mathf.Max(0f, Rough - 1f) * fast;
            float hop = bumpAge < .4f ? Mathf.Exp(-bumpAge * 14f) * Mathf.Sin(bumpAge * 46f) * bump : 0f;
            // in the vehicle's frame: -Z is the nose, so travelling forward, +lean is towards -Z
            offset = new Vector3(sway, tremble + hop, -lean);
            widen = 7f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 30f, speed));
        }

        void Knock()
        {
            bump = Mathf.Lerp(.002f, .008f, Mathf.Clamp01(speed / 25f)) * Mathf.Min(Rough, 2f); bumpAge = 0f;
            var cam = Camera.main;
            if (cam != null) CabFeel.Sound(CabNoise.Thud, cam.transform.position + Vector3.down * 1.6f, Mathf.Lerp(.08f, .4f, Mathf.Clamp01(speed / 25f)));
        }

        void Before(ScriptableRenderContext context, Camera cam)
        {
            if (moved != null || offset == Vector3.zero && widen == 0f || cam != Camera.main || views == null || views.Outside) return;
            var t = cam.transform; if (motion == null || t.parent != motion.Vehicle) return;
            moved = cam; held = t.localPosition; heldFov = cam.fieldOfView;
            // a mouse is a small thing on the floor: the car's trembling reaches it, the sway of a standing body does not
            t.localPosition = held + (AtoCameraViews.AsMouse ? offset * .15f : offset);
            cam.fieldOfView = heldFov + widen;
        }

        void After(ScriptableRenderContext context, Camera cam)
        {
            if (moved != cam) return;
            cam.transform.localPosition = held; cam.fieldOfView = heldFov; moved = null;
        }
    }
}
