using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Keeps a trailing car (car 2 / car 3) rigidly behind the head car: the head car is the one CabRailMotion moves along the track; this car holds the pose it had relative to it at start.
    // (A rigid chain: on a curve the cars do not articulate, the gangway rigs follow their own doors.)
    public sealed class CabConsistFollower : MonoBehaviour
    {
        CabRailMotion motion; Transform vehicle; Vector3 localPos, originFromCenter; Quaternion localRot; double carStationOffset;
        void Start()
        {
            motion = FindAnyObjectByType<CabRailMotion>(); if (motion == null || motion.Vehicle == null) { enabled = false; return; }
            vehicle = motion.Vehicle; localPos = vehicle.InverseTransformPoint(transform.position); localRot = Quaternion.Inverse(vehicle.rotation) * transform.rotation;
            float centerZ = name == "Car2_Intermediate" ? 30.29f : name == "Car3_Tail" ? 51.98f : localPos.z + 8.6f;
            carStationOffset = 8.6 - centerZ;
            motion.TrailingMetres = System.Math.Max(motion.TrailingMetres, -carStationOffset);
            originFromCenter = localPos - new Vector3(0f, 0f, centerZ);
            // the tail car lost its follower when the scene was built (the build stripped it again): give it one here, at the same
            // moment as ours, so it holds the same starting pose
            if (name == "Car2_Intermediate")
            {
                var tail = GameObject.Find("Car3_Tail");
                if (tail != null && tail.GetComponent<CabConsistFollower>() == null) tail.AddComponent<CabConsistFollower>();
            }
        }
        void LateUpdate()
        {
            if (vehicle == null) return;
            if (motion == null || motion.Track == null || !motion.Track.IsCustom)
            {
                // the little free play of the couplers, along the train
                var play = new Vector3(0f, 0f, CabRailDynamics.Slack(name == "Car3_Tail" ? 2 : 1));
                transform.SetPositionAndRotation(vehicle.TransformPoint(localPos + play), vehicle.rotation * localRot);
                return;
            }
            double sCar = motion.Station + carStationOffset;
            var front = motion.Track.At(sCar + 6.1, motion.TrackSeed);
            var rear = motion.Track.At(sCar - 6.1, motion.TrackSeed);
            Vector3 chord = front.Position - rear.Position;
            Vector3 fwdFlat = new Vector3(chord.x, 0f, chord.z);
            if (fwdFlat.sqrMagnitude < 1e-6f) fwdFlat = Vector3.back; else fwdFlat.Normalize();
            Quaternion yaw = Quaternion.LookRotation(-fwdFlat, Vector3.up);
            float gradePitch = motion.Track.HasGrade ? Mathf.Atan2(chord.y, new Vector2(chord.x, chord.z).magnitude) * Mathf.Rad2Deg : 0f;
            Quaternion carFrameRot = yaw * Quaternion.Euler(gradePitch, 0f, 0f);
            Vector3 centre = (front.Position + rear.Position) * 0.5f; centre.y -= CabReviewTrack.RailDatum;
            transform.SetPositionAndRotation(centre + carFrameRot * (originFromCenter + new Vector3(0f, 0f, CabRailDynamics.Slack(name == "Car3_Tail" ? 2 : 1))), carFrameRot * localRot);
        }
    }
}
