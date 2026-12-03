using UnityEngine;

namespace RailwayRenaissance.Cab
{
    [DisallowMultipleComponent]
    public sealed class CabSideDoor : MonoBehaviour, IHandDriven
    {
        bool handHeld;
        public void Hand(float amount, bool lastStep)
        {
            if (CabDoorInterlock.SpeedLocked && !WantsOpen) return;
            handHeld = true; Apply(Mathf.Lerp(target, 1f - target, amount * (lastStep ? .5f : .012f)));     // the handle alone draws the bolt
        }
        public void Free(bool done) => handHeld = false;
        // where a point fixed on the leaf (in the leaf's own frame) will be at a given opening
        public Vector3 PointAt(Vector3 leaf, float fraction)
        {
            var turn = Quaternion.Euler(0, -openAngle * Mathf.SmoothStep(0f, 1f, fraction), 0); var hinge = Vector3.right * (Mathf.Sign(openAngle) * HingeOut);
            var local = (placed ? closedPosition : transform.localPosition) + hinge - turn * hinge + turn * Vector3.Scale(transform.localScale, leaf);
            return transform.parent != null ? transform.parent.TransformPoint(local) : local;
        }
        [SerializeField] float openAngle;
        [SerializeField, Range(0,1)] float openFraction;
        [SerializeField] Transform latch;
        [SerializeField] Vector3 latchClosedPosition;
        [SerializeField] bool placed;
        [SerializeField] Vector3 closedPosition;
        // The leaf swings out round the outer face of the door frame: swinging in, it ran through the fittings on the cab's rear wall.
        const float Seconds = .9f, HingeOut = .06f;
        float target;
        public float OpenFraction => openFraction;
        public bool WantsOpen => target > .5f;          // where the leaf is going, also while it is still on the way
        void Awake() { SetOpen(openFraction); }
        void OnEnable() => CabDoorInterlock.Register(this);
        void OnDisable() => CabDoorInterlock.Unregister(this);
        void Update()
        {
            if (target > 0f && CabDoorInterlock.SpeedLocked) target = 0f;   // the train closes (and locks) its doors when it moves off
            if (handHeld || openFraction == target) return;
            Apply(Mathf.MoveTowards(openFraction, target, Time.deltaTime / Seconds));
            if (openFraction == target) CabFeel.Hit(target > .5f ? CabNoise.Click : CabNoise.Thud, PointAt(Vector3.zero, openFraction) + Vector3.up, target > .5f ? .35f : .75f);
        }
        public string Hint => "车门 · " + (CabDoorInterlock.SpeedLocked ? "行车中锁闭" : WantsOpen ? "已打开" : "已关闭");
        public bool Toggle() { if (!WantsOpen && CabDoorInterlock.SpeedLocked) return false; MoveTo(WantsOpen ? 0f : 1f); return true; }
        // swings there in play; outside play there are no frames to swing in, so the leaf is simply placed
        public void MoveTo(float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            if (!Application.isPlaying) { SetOpen(fraction); return; }
            if (fraction > openFraction && CabDoorInterlock.SpeedLocked) return;
            target = fraction;
        }
        void OnValidate() => SetOpen(openFraction);
        public void Configure(float angle,Transform lockBolt=null)
        {
            openAngle=angle;latch=lockBolt;
            if(latch!=null)latchClosedPosition=latch.localPosition;
            SetOpen(0);
        }
        public void SetOpen(float fraction)
        {
            fraction=Mathf.Clamp01(fraction);
            if(fraction>openFraction&&CabDoorInterlock.SpeedLocked)return;   // speed lock: no opening while the train runs
            target=fraction;Apply(fraction);
        }
        void Apply(float fraction)
        {
            if(!placed){closedPosition=transform.localPosition;placed=true;}
            openFraction=fraction;
            if(latch!=null)latch.localPosition=latchClosedPosition+Vector3.forward*(.035f*Mathf.Clamp01(openFraction*8f));     // the bolt draws back first
            var turn=Quaternion.Euler(0,-openAngle*Mathf.SmoothStep(0f,1f,openFraction),0);
            var hinge=Vector3.right*(Mathf.Sign(openAngle)*HingeOut);
            transform.localRotation=turn;transform.localPosition=closedPosition+hinge-turn*hinge;
            CabPhysicsQueries.MarkDirty();
        }
        [ContextMenu("Open door")] public void Open() => SetOpen(1);
        [ContextMenu("Close door")] public void Close() => SetOpen(0);
    }
}
