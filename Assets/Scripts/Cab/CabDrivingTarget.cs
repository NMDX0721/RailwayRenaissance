using UnityEngine;

namespace RailwayRenaissance.Cab
{
    public enum CabDrivingAction { Throttle, AutomaticBrake, IndependentBrake, Reverser, ParkingBrake }

    public sealed class CabDrivingTarget : MonoBehaviour
    {
        [SerializeField] CabEngineState state;
        [SerializeField] int cabEnd = 1;   // 1 = head car cab, 3 = tail car cab (controls of the tail cab only work while its key is in)
        [SerializeField] CabDrivingAction action;
        [SerializeField] Quaternion restRotation;
        [SerializeField] Vector3 axis = Vector3.forward;
        [SerializeField] float travelDegrees;
        public CabDrivingAction Action => action;
        public int CabEnd => cabEnd;
        public string Hint => action switch
        {
            CabDrivingAction.Throttle => $"牵引手轮 · {state.ThrottleNotch}/8",
            CabDrivingAction.AutomaticBrake => $"自动制动 · {state.GetBrakeNotchString()}",
            CabDrivingAction.IndependentBrake => $"独立制动 · {state.IndependentBrakeNotch:P0}",
            CabDrivingAction.ParkingBrake => "停放制动 · " + (state.GetComponent<CabSimulationDriver>()?.ParkingBrake == true ? "已施加" : "已缓解"),
            _ => $"换向 · {state.GetReverserString()}"
        };
        public void Configure(CabEngineState owner, CabDrivingAction kind, Vector3 localAxis, float travel)
        {
            state = owner; action = kind; axis = localAxis.normalized;
            travelDegrees = travel; restRotation = transform.localRotation;
        }
        public void SetCabEnd(int end) { cabEnd = end; }
        public float? Preview { get; set; }       // the parking brake lever where a hand is holding it (0 released .. 1 applied)
        Spring lever; bool swung;
        public bool Activate(bool secondary = false)
        {
            if (state == null) return false;
            if (!CabChangeover.Allows(cabEnd)) { state.NotifyWarning(cabEnd == 3 ? "尾端驾驶室未启用：插入钥匙并启动后才能操作" : "头端驾驶室未启用：插入钥匙并启动后才能操作"); return false; }
            Research.CabManualControlIntent.Notify(state);
            int step = secondary ? -1 : 1;
            switch (action)
            {
                case CabDrivingAction.Throttle: return state.SetThrottle(state.ThrottleNotch + step);
                case CabDrivingAction.AutomaticBrake:
                    state.SetBrakeNotch((BrakeNotch)Mathf.Clamp((int)state.BrakePos + step, 0, 4)); break;
                case CabDrivingAction.IndependentBrake:
                    state.SetIndependentBrake(state.IndependentBrakeNotch + step * .25f); break;
                case CabDrivingAction.Reverser:
                    return state.SetReverser((ReverserPosition)Mathf.Clamp((int)state.Reverser + (cabEnd == 3 ? -step : step), -1, 1));
                case CabDrivingAction.ParkingBrake:
                    var driver = state.GetComponent<CabSimulationDriver>();
                    if (driver == null || Mathf.Abs(state.CurrentSpeedKmh) > .1f || state.ThrottleNotch != 0) return false;
                    driver.ParkingBrake = !secondary; break;
            }
            ApplyVisual(); return true;
        }
        void LateUpdate() { ApplyVisual(); }
        public void ApplyVisual()
        {
            if (state == null) return;
            float fraction = action switch
            {
                CabDrivingAction.Throttle => state.ThrottleNotch / 8f,
                CabDrivingAction.AutomaticBrake => ((int)state.BrakePos - 1) / 4f,
                CabDrivingAction.IndependentBrake => state.IndependentBrakeNotch,
                CabDrivingAction.ParkingBrake => state.GetComponent<CabSimulationDriver>()?.ParkingBrake == true ? 1 : 0,
                _ => cabEnd == 3 ? -(int)state.Reverser : (int)state.Reverser
            };
            if (action == CabDrivingAction.ParkingBrake && Application.isPlaying)
            {
                float goal = Preview ?? fraction;
                if (!swung) { swung = true; lever = new Spring(goal); }
                float struck = lever.Step(goal, Preview.HasValue ? 900f : 220f, Preview.HasValue ? 60f : 20f, Time.unscaledDeltaTime, 0f, 1f, .2f);
                if (!Preview.HasValue && struck > .6f) CabFeel.Hit(CabNoise.Thud, transform.position, .6f);
                fraction = lever.value;
            }
            var rotation=restRotation * Quaternion.AngleAxis(fraction * travelDegrees, axis);
            if(transform.localRotation!=rotation){transform.localRotation=rotation;CabPhysicsQueries.MarkDirty();}
        }
    }
}
