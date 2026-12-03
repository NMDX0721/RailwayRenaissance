using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Interior partition door: deliberately separate from the four exterior side doors.
    [DisallowMultipleComponent]
    public sealed class CabPassageDoor : MonoBehaviour, IHandDriven
    {
        bool handHeld;
        // part way towards the other end while it is being pushed; the handle alone only takes up the slack
        public void Hand(float amount, bool lastStep) { handHeld = true; Apply(Mathf.Lerp(target, 1f - target, amount * (lastStep ? .7f : .025f))); }
        public void Free(bool done) => handHeld = false;
        [SerializeField, Range(0, 1)] float openFraction;
        const float Seconds = .7f;
        float target;
        public float OpenFraction => openFraction;
        public bool WantsOpen => target > .5f;
        public string Hint => "客舱隔门 · " + (WantsOpen ? "已打开" : "已关闭");
        void Awake() => SetOpen(openFraction);
        void OnValidate() => SetOpen(openFraction);
        public void SetOpen(float fraction)
        {
            target = Mathf.Clamp01(fraction); Apply(target);
        }
        void Apply(float fraction)
        {
            openFraction = fraction;
            transform.localRotation = Quaternion.Euler(0, 90 * Mathf.SmoothStep(0f, 1f, openFraction), 0);
            CabPhysicsQueries.MarkDirty();
        }
        void Update()
        {
            if (handHeld || openFraction == target) return;
            Apply(Mathf.MoveTowards(openFraction, target, Time.deltaTime / Seconds));
            if (openFraction == target) CabFeel.Hit(target > .5f ? CabNoise.Click : CabNoise.Thud, transform.position + Vector3.up, target > .5f ? .3f : .6f);
        }
        public bool Toggle()
        {
            float to = WantsOpen ? 0f : 1f;
            if (Application.isPlaying) target = to; else SetOpen(to);
            return true;
        }
    }
}
