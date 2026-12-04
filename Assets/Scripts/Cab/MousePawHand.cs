using RailwayRenaissance.Characters;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    // Viewmodel cut from Tuanzi's original FBX. The elbow and wrist retain the source limb lengths.
    internal sealed class MousePawHand
    {
        readonly Transform shoulder, elbow, wrist, elbowSurface;
        readonly SkinnedMeshRenderer skin;
        readonly PawSet.OriginalArm source;
        const float MinElbowBend = 18f, MaxElbowBend = 108f;
        const float MaxWristBend = 32f, MaxForearmRoll = 34f, MaxWristRoll = 24f;
        Vector3 lastElbowPlane;
        float forearmRoll;
        public float TipLength => source.tip;

        public MousePawHand(Transform parent, string side, PawSet.OriginalArm source, Material material)
        {
            this.source = source;
            var root = new GameObject("Paw_" + side).transform;
            root.SetParent(parent, false);
            shoulder = Joint("Shoulder");
            elbow = Joint("Elbow");
            wrist = Joint("Wrist");
            elbowSurface = Joint("Elbow surface");
            skin = root.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = source.mesh;
            skin.sharedMaterial = material;
            skin.rootBone = root;
            skin.bones = source.mesh.bindposes.Length == 4 ? new[] { shoulder, elbow, wrist, elbowSurface } : new[] { shoulder, elbow, wrist };
            skin.quality = SkinQuality.Bone4;
            skin.localBounds = new Bounds(Vector3.forward * .06f, Vector3.one * .35f);
            skin.shadowCastingMode = ShadowCastingMode.Off;

            Transform Joint(string name)
            {
                var joint = new GameObject(name).transform;
                joint.SetParent(root, false);
                return joint;
            }
        }

        public void Pose(Vector3 armOrigin, Vector3 desiredWrist, Quaternion handRotation, int side,
            float curl, float pinch, float dt)
        {
            Vector3 reach = desiredWrist - armOrigin;
            Vector3 axis = reach.sqrMagnitude > .000001f ? reach.normalized : Vector3.forward;
            float distance = Mathf.Clamp(reach.magnitude, ReachAt(MaxElbowBend), ReachAt(MinElbowBend));
            Vector3 pole = new Vector3(side * Mathf.Lerp(.20f, .38f, Mathf.Abs(axis.x)), -.94f, -.15f);
            Vector3 desiredPlane = Vector3.ProjectOnPlane(pole, axis);
            if (desiredPlane.sqrMagnitude < .004f)
                desiredPlane = Vector3.ProjectOnPlane(Vector3.right * side, axis);
            Vector3 previous = Vector3.ProjectOnPlane(lastElbowPlane, axis);
            Vector3 bend = previous.sqrMagnitude > .004f
                ? Vector3.Slerp(previous.normalized, desiredPlane.normalized, 1f - Mathf.Exp(-17f * dt))
                : desiredPlane.normalized;
            lastElbowPlane = bend;

            float depth = (source.upper * source.upper - source.forearm * source.forearm + distance * distance) / (2f * distance);
            Vector3 turn = armOrigin + axis * depth + bend * Mathf.Sqrt(Mathf.Max(0f, source.upper * source.upper - depth * depth));
            Vector3 end = armOrigin + axis * distance;
            Vector3 upperAxis = (turn - armOrigin).normalized;
            Vector3 lowerAxis = (end - turn).normalized;

            Vector3 handAxis = Vector3.RotateTowards(lowerAxis, handRotation * Vector3.forward,
                MaxWristBend * Mathf.Deg2Rad, 0f);
            Vector3 neutralUp = Vector3.ProjectOnPlane(Vector3.up, lowerAxis).normalized;
            if (neutralUp.sqrMagnitude < .01f) neutralUp = Vector3.ProjectOnPlane(bend, lowerAxis).normalized;
            Quaternion wristSwing = Quaternion.FromToRotation(lowerAxis, handAxis);
            Vector3 handUp = wristSwing * neutralUp;
            Vector3 desiredUp = Vector3.ProjectOnPlane(handRotation * Vector3.up, handAxis);
            float requestedRoll = desiredUp.sqrMagnitude > .01f ? Vector3.SignedAngle(handUp, desiredUp, handAxis) : 0f;
            float rollGoal = Mathf.Clamp(requestedRoll * .68f, -MaxForearmRoll, MaxForearmRoll);
            forearmRoll = Mathf.MoveTowards(forearmRoll, rollGoal, dt * 280f);
            float wristRoll = Mathf.Clamp(requestedRoll - forearmRoll, -MaxWristRoll, MaxWristRoll);
            Vector3 upperUp = Quaternion.FromToRotation(lowerAxis, upperAxis) * neutralUp;
            shoulder.SetLocalPositionAndRotation(armOrigin, Quaternion.LookRotation(upperAxis,
                Quaternion.AngleAxis(forearmRoll * .16f, upperAxis) * upperUp));
            elbow.SetLocalPositionAndRotation(turn, Quaternion.LookRotation(lowerAxis,
                Quaternion.AngleAxis(forearmRoll, lowerAxis) * neutralUp));
            elbowSurface.SetLocalPositionAndRotation(turn, Quaternion.Slerp(shoulder.localRotation, elbow.localRotation, .5f));
            wrist.SetLocalPositionAndRotation(end, Quaternion.LookRotation(handAxis,
                Quaternion.AngleAxis(forearmRoll + wristRoll, handAxis) * handUp));
            skin.SetBlendShapeWeight(0, curl * (1f - pinch) * 100f);
            skin.SetBlendShapeWeight(1, pinch * 100f);
        }

        float ReachAt(float elbowBend) => Mathf.Sqrt(source.upper * source.upper +
            source.forearm * source.forearm + 2f * source.upper * source.forearm * Mathf.Cos(elbowBend * Mathf.Deg2Rad));
    }
}
