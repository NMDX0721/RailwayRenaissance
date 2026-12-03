using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Fore/aft adjustment of a cab seat on its rails. The seat model slides along the world -z axis (the direction the driver faces) between the two stops.
    public sealed class CabSeatSlide : MonoBehaviour
    {
        public Transform seat;                       // the moving model (child of the pivot)
        public Transform[] runners;                  // optional moving rail parts
        public float travel = .16f;                  // total slide, metres
        [Range(0, 1)] public float position = .5f;   // 0 = full aft, 1 = full forward
        public float step = .25f;
        public Vector3 baseLocal;                    // local position at position = 0.5
        bool have, running; Vector3 axisLocal; float shown, speed;

        void Awake() { Init(); shown = position; Apply(); }
        void Init()
        {
            if (have || seat == null) return; have = true;
            axisLocal = seat.parent != null ? seat.parent.InverseTransformDirection(Vector3.back * -1f).normalized : Vector3.back * -1f;   // world -z = forward for the driver
            if (baseLocal == Vector3.zero) baseLocal = seat.localPosition;
        }
        public void Forward() { Set(position + step); }
        public void Backward() { Set(position - step); }
        public void Set(float p)
        {
            Init(); float to = Mathf.Clamp01(p);
            if (!Application.isPlaying) { position = shown = to; Apply(); return; }
            if (Mathf.Approximately(to, position)) { if (!running) CabFeel.Sound(CabNoise.Thud, transform.position, .35f); return; }    // against the end stop
            position = to; running = true; CabFeel.Sound(CabNoise.Slide, transform.position, .8f);
        }
        void Update()
        {
            if (!running) return;
            shown = Mathf.SmoothDamp(shown, position, ref speed, .13f, 10f, Time.unscaledDeltaTime);
            if (Mathf.Abs(shown - position) < .006f) { shown = position; speed = 0f; running = false; CabFeel.Hit(CabNoise.Click, transform.position, .55f); }
            Apply();
        }
        void Apply()
        {
            if (seat == null) return; Init();
            seat.localPosition = baseLocal + axisLocal * ((shown - .5f) * travel);
        }
    }
}
