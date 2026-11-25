using UnityEngine;

namespace RailwayRenaissance.Cab
{
    [DisallowMultipleComponent]
    public sealed class CabSideDoor : MonoBehaviour
    {
        [SerializeField] float openAngle;
        [SerializeField, Range(0,1)] float openFraction;
        [SerializeField] Transform latch;
        [SerializeField] Vector3 latchClosedPosition;
        public float OpenFraction => openFraction;
        void Awake() => SetOpen(openFraction);
        void OnEnable() => CabDoorInterlock.Register(this);
        void OnDisable() => CabDoorInterlock.Unregister(this);
        void Update() { if (openFraction > .001f && CabDoorInterlock.SpeedLocked) SetOpen(0f); }   // the train closes (and locks) its doors when it moves off
        public string Hint => "车门 · " + (CabDoorInterlock.SpeedLocked ? "行车中锁闭" : openFraction > .5f ? "已打开" : "已关闭");
        public bool Toggle() { if (openFraction <= .5f && CabDoorInterlock.SpeedLocked) return false; SetOpen(openFraction > .5f ? 0f : 1f); return true; }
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
            openFraction=fraction;
            if(latch!=null)latch.localPosition=latchClosedPosition+(openFraction>.001f?Vector3.forward*.035f:Vector3.zero);
            transform.localRotation=Quaternion.Euler(0,openAngle*openFraction,0);
            CabPhysicsQueries.MarkDirty();
        }
        [ContextMenu("Open door inward")] public void Open() => SetOpen(1);
        [ContextMenu("Close door")] public void Close() => SetOpen(0);
    }
}
