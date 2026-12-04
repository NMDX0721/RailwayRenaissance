using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // A passenger seat that turns about its pedestal (Shinkansen style): at a terminus all seats swing 180 degrees to face the new direction of travel.
    // Put on the "Seat_Swivel" group; everything that rides on the seat (back, headrest cover, tray, armrests, handle) is a child of it.
    public sealed class RotatingSeat : MonoBehaviour
    {
        public float degreesPerSecond = 120f;
        float yaw, target;
        public bool Reversed => Mathf.Abs(Mathf.DeltaAngle(target, 180f)) < 1f;

        public static void FlipAll(bool reversed)
        {
            foreach (var s in FindObjectsByType<RotatingSeat>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.Set(reversed);
        }
        public void Set(bool reversed) { target = reversed ? 180f : 0f; }
        public void Snap(bool reversed) { target = yaw = reversed ? 180f : 0f; Apply(); }

        void Update()
        {
            if (Mathf.Approximately(yaw, target)) return;
            yaw = Mathf.MoveTowardsAngle(yaw, target, degreesPerSecond * Time.deltaTime);
            Apply();
        }
        void Apply() { transform.localRotation = Quaternion.Euler(0f, yaw, 0f); Turns++; }
        public static int Turns { get; private set; }      // goes up whenever any seat has moved
    }
}
