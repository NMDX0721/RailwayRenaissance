using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Overhead luggage-bin door: hinged along its top edge at the roof curve; the lower lip swings up and in toward the aisle ceiling (flip-up).
    public sealed class SaloonBinDoor : MonoBehaviour
    {
        public float openAngle = 52f;      // signed: positive swings about +Z
        public float speed = 90f;          // deg/s
        [SerializeField] bool open;
        float angle;
        public bool IsOpen => open;
        public void SnapOpen(bool o) { open = o; angle = o ? openAngle : 0; transform.localRotation = Quaternion.Euler(0, 0, angle); }
        public void Toggle() { open = !open; }
        void Update()
        {
            float target = open ? openAngle : 0;
            if (Mathf.Approximately(angle, target)) return;
            angle = Mathf.MoveTowards(angle, target, speed * Time.deltaTime);
            transform.localRotation = Quaternion.Euler(0, 0, angle);
        }
    }
}
