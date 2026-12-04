using UnityEngine;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    // Cab changeover of the push-pull consist (head car cab = end 1, tail car cab = end 3). One physical key: only the cab that holds it is live; to change ends the driver stops,
    // puts the reverser in neutral, shuts the cab down (master off, engine stopped), pulls the key, walks to the other cab, inserts the key and starts up.
    // Lights follow: the end that is left shows red tail lights, the end that starts up goes to its normal running mode (dim) once the engine runs.
    public sealed class CabChangeover : MonoBehaviour
    {
        public static CabChangeover Instance { get; private set; }
        [SerializeField] CabEngineState state;
        [SerializeField] CabExteriorLighting front, rear;      // front = head car nose, rear = tail car nose
        CabStartupControls cab1, cab3;
        int lastEnd = 1; bool wasRunning; ExteriorLightMode runMode = ExteriorLightMode.Dim;

        public static int ActiveEnd { get { var i = Instance; if (i == null) return 0; return i.cab1 != null && i.cab1.KeyInserted ? 1 : i.cab3 != null && i.cab3.KeyInserted ? 3 : 0; } }
        // the controls of the cab that holds the key; null with no key or no changeover component
        public static CabStartupControls Keyed { get { var i = Instance; if (i == null) return null; int e = i.ActiveEnd_(); return e == 1 ? i.cab1 : e == 3 ? i.cab3 : null; } }
        // no changeover component (review scenes) = everything allowed, as before
        public static bool Allows(int end) => Instance == null || Instance.ActiveEnd_() == end;
        public static bool KeyFreeFor(CabStartupControls who)
        {
            var i = Instance; if (i == null) return true;
            var other = who == i.cab1 ? i.cab3 : who == i.cab3 ? i.cab1 : null;
            return other == null || !other.KeyInserted;
        }
        int ActiveEnd_() => cab1 != null && cab1.KeyInserted ? 1 : cab3 != null && cab3.KeyInserted ? 3 : 0;
        public ExteriorLightMode RunMode => runMode;

        public void Bind(CabEngineState s, CabExteriorLighting frontLights, CabExteriorLighting rearLights) { state = s; front = frontLights; rear = rearLights; }
        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }
        void Start()
        {
            foreach (var c in FindObjectsByType<CabStartupControls>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { var rn = c.transform.root.name; if (rn == "Car3_Tail") cab3 = c; else if (!rn.StartsWith("Car2")) cab1 = c; }
            if (state == null) state = FindAnyObjectByType<CabEngineState>();
        }
        public int EndOf(CabExteriorLighting l) { return l == front ? 1 : l == rear ? 3 : 0; }
        // the nose that is being driven (its headlight / marker switches are live)
        public bool Drives(CabExteriorLighting l) { int e = ActiveEnd_(); return e != 0 && EndOf(l) == e; }
        int prevEnd = -1;
        void LateUpdate()
        {
            int e = ActiveEnd_(); if (e != 0) lastEnd = e;
            if (state != null && e != 0) state.DrivingEnd = e;
            bool running = state != null && state.IsEngineRunning;
            var lead = e == 3 ? rear : e == 1 ? front : null; var trail = e == 3 ? front : e == 1 ? rear : null;
            if (e != prevEnd)
            {   // the driven end changed (key inserted / pulled): the lights follow once, after that every switch is the driver's
                if (trail != null) trail.SetMode(ExteriorLightMode.Tail);
                if (lead != null) lead.SetMode(runMode);
                if (e == 0) { var left = lastEnd == 3 ? rear : front; if (left != null) left.SetMode(ExteriorLightMode.Tail); }
                prevEnd = e;
            }
            if (lead != null && (lead.Mode == ExteriorLightMode.Dim || lead.Mode == ExteriorLightMode.Bright)) runMode = lead.Mode;
            if (lead != null && running && !wasRunning && lead.Mode == ExteriorLightMode.Off && !lead.TailLeft && !lead.TailRight) lead.SetMode(runMode);
            wasRunning = running;
        }
    }
}
