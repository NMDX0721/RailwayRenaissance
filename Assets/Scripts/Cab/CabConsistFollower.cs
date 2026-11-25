using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Keeps a trailing car (car 2 / car 3) rigidly behind the head car: the head car is the one CabRailMotion moves along the track; this car holds the pose it had relative to it at start.
    // (A rigid chain: on a curve the cars do not articulate, the gangway rigs follow their own doors.)
    public sealed class CabConsistFollower : MonoBehaviour
    {
        Transform vehicle; Vector3 localPos; Quaternion localRot;
        void Start()
        {
            var m = FindAnyObjectByType<CabRailMotion>(); if (m == null || m.Vehicle == null) { enabled = false; return; }
            vehicle = m.Vehicle; localPos = vehicle.InverseTransformPoint(transform.position); localRot = Quaternion.Inverse(vehicle.rotation) * transform.rotation;
        }
        void LateUpdate()
        {
            if (vehicle == null) return;
            transform.SetPositionAndRotation(vehicle.TransformPoint(localPos), vehicle.rotation * localRot);
        }
    }
}
