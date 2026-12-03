using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Basin tap: lifting the lever opens the water. The stream grows from the spout, a ripple shows on the basin floor.
    public sealed class ToiletTap : MonoBehaviour, IHandDial
    {
        float opening = 1f;                // how far the lever is lifted while on
        public float Opening => on ? opening : 0f;
        public float Level => Opening;
        public void Turn(float level)
        {
            bool was = on; on = level > .04f; if (on) opening = level;
            if (was != on) CabFeel.Sound(CabNoise.Tick, transform.parent != null && lever != null ? lever.position : transform.position, .8f);
        }
        public void Settle() { if (on && opening > .93f) opening = 1f; }
        public Vector2 Travel(Camera cam) => Vector2.up * 190f;
        public Transform lever;            // pivot at the lever base
        public float leverAngle = 38f;
        public Transform stream;           // origin at the spout, mesh runs down along -Y, unit length
        public float streamLength = .15f;
        public Transform ripple;
        [SerializeField] bool on;
        float flow, angle;
        public bool IsOn => on;
        public void Toggle() { on = !on; opening = 1f; }
        public void Snap(bool o) { on = o; opening = 1f; flow = o ? 1 : 0; angle = o ? leverAngle : 0; Apply(); }
        void Update()
        {
            float f = Opening, lift = leverAngle * f;
            if (Mathf.Approximately(flow, f) && Mathf.Approximately(angle, lift) && !on) return;
            flow = Mathf.MoveTowards(flow, f, Time.deltaTime * (f > flow ? 5f : 3f));
            angle = Mathf.MoveTowards(angle, lift, Time.deltaTime * 320f);
            Apply();
        }
        void Apply()
        {
            if (lever != null) lever.localRotation = Quaternion.Euler(0, 0, angle);
            bool show = flow > .02f;
            if (stream != null) { stream.gameObject.SetActive(show); float w = Mathf.Lerp(.35f, 1f, flow) * (1f + .06f * Mathf.Sin(Time.time * 40f)); stream.localScale = new Vector3(w, streamLength * Mathf.SmoothStep(0, 1, flow * 3f), w); }
            if (ripple != null) { ripple.gameObject.SetActive(show && flow > .25f); }
        }
    }
}
