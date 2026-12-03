using UnityEngine;
using RailwayRenaissance.Cab;

namespace RailwayRenaissance.World
{
    /// <summary>雾峰站机械挂钟：跟随 CabDaylightEnvironment.Hour 或实时推进时针与分针。</summary>
    public sealed class StationClock : MonoBehaviour
    {
        [SerializeField] Transform hourHand;
        [SerializeField] Transform minuteHand;

        public float CurrentHourAngle { get; private set; }
        public float CurrentMinuteAngle { get; private set; }

        public void Bind(Transform hour, Transform minute)
        {
            hourHand = hour;
            minuteHand = minute;
            SyncFromHour(ResolveHour(9.5f));
        }

        void Update()
        {
            float fallback = Mathf.Repeat(9.5f + Time.time / 60f, 24f);
            SyncFromHour(ResolveHour(fallback));
        }

        static float ResolveHour(float fallback)
        {
            if (CorridorAtmosphereController.Current != null)
                return CorridorAtmosphereController.Current.Hour;
            if (CabDaylightEnvironment.Current != null)
                return CabDaylightEnvironment.Current.Hour;
            return fallback;
        }

        public void SyncFromHour(float hour)
        {
            float h12 = Mathf.Repeat(hour, 12f);
            float minutes = (hour - Mathf.Floor(hour)) * 60f;
            CurrentHourAngle = -h12 * 30f;
            CurrentMinuteAngle = -minutes * 6f;
            if (hourHand != null) hourHand.localRotation = Quaternion.Euler(0f, 0f, CurrentHourAngle);
            if (minuteHand != null) minuteHand.localRotation = Quaternion.Euler(0f, 0f, CurrentMinuteAngle);
        }
    }
}
