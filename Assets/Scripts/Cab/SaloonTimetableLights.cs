using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // The saloon lights follow the timetable: they come on when the service day starts and go off when it ends (clock = the daylight environment's hour). The driver's switch (J) or the
    // holo panel can override at any time; the override holds until the next timetable edge.
    public sealed class SaloonTimetableLights : MonoBehaviour
    {
        [SerializeField, Range(0, 24)] float serviceStartHour = 5.5f, serviceEndHour = 23.5f;
        CabInteriorLighting lighting; int lastState = -1;
        public bool InService(float h) { return serviceStartHour <= serviceEndHour ? h >= serviceStartHour && h < serviceEndHour : h >= serviceStartHour || h < serviceEndHour; }
        void Update()
        {
            if (lighting == null) lighting = GetComponent<CabInteriorLighting>() ?? FindAnyObjectByType<CabInteriorLighting>();
            var env = CabDaylightEnvironment.Current; if (lighting == null || env == null) return;
            int st = InService(env.Hour) ? 1 : 0; if (st == lastState) return;
            lastState = st; lighting.SetSaloonAll(st == 1);
        }
    }
}
