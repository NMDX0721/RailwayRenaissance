using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // The parking brake selector worked through its action prompt: circle clockwise to apply (the way the lever itself swings, seen from
    // above), counter-clockwise to release. Locked while the train moves or traction is on. While this is present the older click and
    // key handling leaves the lever alone.
    public sealed class CabHandbrakePrompt : MonoBehaviour, IHandDriven
    {
        public void Hand(float amount, bool lastStep) { if (target != null) target.Preview = Mathf.Lerp(Applied ? 1f : 0f, offeredApplied ? 0f : 1f, amount * .85f); }
        public void Free(bool done) { if (target != null) target.Preview = null; }

        public HoloAction action;
        public CabDrivingTarget target;
        public CabEngineState state;
        public int cabEnd = 1;
        CabSimulationDriver driver;
        float changedAt = -10f; bool offeredApplied;

        public bool Applied => driver != null && driver.ParkingBrake;

        void OnEnable()
        {
            if (action == null || target == null || state == null) return;
            driver = state.GetComponent<CabSimulationDriver>();
            action.follower = this; action.available = Usable; action.Succeeded += Work; Offer();
        }
        void OnDisable() { Free(false); if (action != null) { action.Succeeded -= Work; action.available = null; } }

        bool Usable()
        {
            if (driver == null) { action.lockReason = "当前场景未启用模拟后端"; return false; }
            if (!CabChangeover.Allows(cabEnd)) { action.lockReason = "本端驾驶室未启用"; return false; }
            if (Mathf.Abs(state.CurrentSpeedKmh) > .1f || state.ThrottleNotch != 0) { action.lockReason = "先停车并将牵引归零"; return false; }
            return true;
        }

        void Work()
        {
            target.Activate(offeredApplied);            // secondary = release
            changedAt = Time.unscaledTime;
        }

        void Offer()
        {
            offeredApplied = Applied;
            action.word = offeredApplied ? "缓解手刹" : "施加手刹";
            action.direction = offeredApplied ? HoloDirection.RotateBack : HoloDirection.Rotate;
            action.recordId = offeredApplied ? "cab.parkingbrake.release" : "cab.parkingbrake.apply";
        }

        void Update()
        {
            if (action == null || driver == null) return;
            if (changedAt >= 0f) { if (Time.unscaledTime - changedAt > .75f) { changedAt = -10f; Offer(); } }
            else if (offeredApplied != Applied) Offer();          // changed by other means (test panel, procedures)
        }
    }
}
