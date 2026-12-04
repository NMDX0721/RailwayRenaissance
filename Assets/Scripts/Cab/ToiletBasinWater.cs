using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Basin water volume. Level is 0 (empty, at the drain) to 1 (brim). The tap pours in at a fixed rate; the open drain empties roughly with the square root of the head,
    // so with the tap running the pool first builds up, then settles where inflow equals outflow, and after the tap closes it drains slowly (the tail is slow, like a real basin).
    // With the stopper pushed in nothing leaves: the level climbs to the brim and keeps coming, so water spills over the front edge, runs to the floor and spreads as a puddle.
    // Everything sleeps when the washroom is neither near nor on screen; on waking the elapsed time is replayed in coarse steps so the state is still right.
    public sealed class ToiletBasinWater : MonoBehaviour, IHandDriven
    {
        float? pulled; Spring rodSpring; bool rodSet;
        public void Hand(float amount, bool lastStep) => pulled = Mathf.Lerp(plugged ? 1f : 0f, plugged ? 0f : 1f, amount * .85f);
        public void Free(bool done) => pulled = null;
        // the rod and the stopper it works, on a spring so a half pull drops back
        void Rod()
        {
            float goal = pulled ?? (plugged ? 1f : 0f);
            if (!rodSet || !Application.isPlaying) { rodSet = true; rodSpring = new Spring(goal); }
            else rodSpring.Step(goal, pulled.HasValue ? 900f : 320f, pulled.HasValue ? 60f : 22f, Time.unscaledDeltaTime, -.05f, 1.05f, .25f);
            float k = rodSpring.value;
            if (plug != null) { var p = plug.localPosition; p.y = Mathf.LerpUnclamped(drainY + .018f, drainY + .0035f, k); plug.localPosition = p; }
            if (rod != null) { var q = rod.localPosition; q.y = Mathf.LerpUnclamped(rodDownY, rodUpY, k); rod.localPosition = q; }
        }
        public ToiletTap tap;
        public Transform surface;              // flat disc, pivot at the basin centre, unit superellipse in xz
        public Renderer surfaceRenderer;
        public Transform plug;                 // pop-up stopper, flush in the drain when closed, lifted a little when open
        public Transform rod; public float rodDownY = .93f, rodUpY = .975f;   // lift rod behind the tap: pulled up = stopper closed
        public Transform overflow;             // crossed-strip stream from the brim, unit length down -Y
        public Transform puddle; public Renderer puddleRenderer;
        public Vector3 centre = new Vector3(.89f, .745f, 17.747f);
        public float floorY = .012f, rimY = .866f, drainY = .745f, brimZ = .152f;
        public float inflow = .13f, drainK = .16f, minDrain = .012f, overflowRate = .10f;   // level/s; level/s at full head
        public Vector3 spillPoint = new Vector3(.89f, .0125f, 17.93f), drainPoint = new Vector3(.89f, .0125f, 18.20f); public float floorDrainRate = .045f;
        public bool plugged;
        [Range(0, 1)] public float level; public float puddleSize;
        float lastReal; bool have; float fx;

        public void TogglePlug() { plugged = !plugged; if (Application.isPlaying) CabFeel.Sound(CabNoise.Click, rod != null ? rod.position : transform.position, .7f); Refresh(); }
        public void SetPlugged(bool p) { plugged = p; Refresh(); }
        public void SetState(float lv, bool pl, float pud) { level = lv; plugged = pl; puddleSize = pud; fx = (lv >= 1f && tap != null && tap.IsOn) ? 1f : 0f; Refresh(); }

        void OnEnable() { have = false; Refresh(); }

        void Update()
        {
            if (pulled.HasValue || rodSet && !rodSpring.Resting(plugged ? 1f : 0f)) Rod();
            float now = Time.realtimeSinceStartup; float dt = have ? now - lastReal : 0f; lastReal = now; have = true;
            if (dt <= 0f) return;
            bool awake = ToiletWaterSlosh.ShouldSimulate(transform, new[] { surfaceRenderer, puddleRenderer });
            bool active = tap != null && tap.IsOn || level > 0f || puddleSize > 0f;
            if (!active) return;
            // asleep: still advance the state, in coarse steps and only when needed; awake: this frame's step
            float step = awake ? Mathf.Min(dt, .05f) : Mathf.Min(dt, 120f);
            float stride = awake ? step : .5f; float left = step;
            while (left > 0f) { float h = Mathf.Min(stride, left); Integrate(h); left -= h; }
            if (awake) Refresh();
        }

        void Integrate(float h)
        {
            bool on = tap != null && tap.IsOn;
            float flow = on ? inflow * tap.Opening : 0f;
            float drain = plugged ? 0f : (level > 0f ? Mathf.Max(minDrain, drainK * Mathf.Sqrt(level)) : 0f);
            level += (flow - drain) * h;
            if (level >= 1f)
            {   // brim: the surplus spills over the front edge (the tap keeps pouring only when it is on)
                float spill = Mathf.Max(0f, flow - drain);
                level = 1f; fx = Mathf.Lerp(fx, spill > 0f ? 1f : 0f, 1f - Mathf.Exp(-6f * h));
                if (spill > 0f) puddleSize = Mathf.Min(1f, puddleSize + spill * overflowRate * h * 6f);
            }
            else fx = Mathf.Lerp(fx, 0f, 1f - Mathf.Exp(-8f * h));
            if (level < 0f) level = 0f; if (level < .004f && !on && !plugged) level = 0f;
            if (puddleSize > 0f)
            {   // the water on the floor settles toward the floor drain; once its edge reaches the grate it runs away down it (slower than the spill while the tap is on, so a standing puddle can build)
                float reach = Mathf.Clamp01(puddleSize / .5f);
                if (reach > .9f) puddleSize = Mathf.Max(0f, puddleSize - h * floorDrainRate);
                else if (!(level >= 1f && on)) puddleSize = Mathf.Max(0f, puddleSize - h * .006f);
            }
        }

        public void Refresh()
        {
            float y = Mathf.Lerp(drainY + .002f, rimY - .004f, level);
            if (surface != null)
            {
                bool vis = level > .004f; if (surface.gameObject.activeSelf != vis) surface.gameObject.SetActive(vis);
                float k = Mathf.Clamp01(level);
                surface.localPosition = new Vector3(centre.x, y, centre.z);
                surface.localScale = new Vector3(Mathf.Lerp(.062f, .206f, k) * .975f, 1f, Mathf.Lerp(.060f, .152f, k) * .975f);
            }
            if (tap != null)
            {   // the stream and the ripple land on the current surface
                tap.streamLength = Mathf.Max(.02f, .905f - (level > .004f ? y : drainY));
                if (tap.ripple != null) { var p = tap.ripple.localPosition; p.y = (level > .004f ? y : drainY) + .004f; tap.ripple.localPosition = p; }
            }
            Rod();
            if (overflow != null)
            {
                bool show = fx > .05f; if (overflow.gameObject.activeSelf != show) overflow.gameObject.SetActive(show);
                if (show) { float w = (1f + .08f * Mathf.Sin(Time.realtimeSinceStartup * 30f)) * (3f + 3f * fx); overflow.localScale = new Vector3(w, (rimY - floorY) * Mathf.Clamp01(fx * 1.5f), w); }
            }
            if (puddle != null)
            {
                bool show = puddleSize > .01f; if (puddle.gameObject.activeSelf != show) puddle.gameObject.SetActive(show);
                if (show) { float reach = Mathf.Clamp01(puddleSize / .5f); puddle.localPosition = Vector3.Lerp(spillPoint, drainPoint, reach * reach); }
                if (show) puddle.localScale = new Vector3(Mathf.Lerp(.06f, .42f, Mathf.Sqrt(puddleSize)), 1f, Mathf.Lerp(.05f, .34f, Mathf.Sqrt(puddleSize)));
            }
        }
    }
}
