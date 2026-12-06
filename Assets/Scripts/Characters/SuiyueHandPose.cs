using RailwayRenaissance.World;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    // Applies shared finger shapes to Suiyue's fitted bind pose after the body animation.
    [RequireComponent(typeof(Animator))]
    public sealed class SuiyueHandPose : MonoBehaviour
    {
        static readonly int Wave = Animator.StringToHash("Wave");
        static readonly int Run = Animator.StringToHash("Run");

        sealed class Hand
        {
            public readonly Transform[] Joints = new Transform[15];
            public readonly Quaternion[] Rest = new Quaternion[15];
            public readonly Vector3[] Flexion = new Vector3[15];
            public readonly Vector3[] Angles = new Vector3[5];
            public Transform Wrist;
            public Vector3 BackInWrist;
            public Vector3 NailBackInMiddle;
            public int WebShape = -1;
            public Quaternion MiddleExtension;
            public float ExtensionWeight;
            public float ThumbContactWeight;
            public SharedHandPose Gesture;
            public float Weight;
            public float Run;
            public float Wave;
            public bool Ready;
        }

        readonly Hand left = new();
        readonly Hand right = new();
        Animator animator;
        SkinnedMeshRenderer body;

        void Awake()
        {
            animator = GetComponent<Animator>();
            if (animator.avatar == null || !animator.isHuman) return;
            Bind(left, HumanBodyBones.LeftHand, HumanBodyBones.LeftThumbProximal);
            Bind(right, HumanBodyBones.RightHand, HumanBodyBones.RightThumbProximal);
            foreach (var mesh in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (mesh.sharedMesh == null) continue;
                int leftShape = mesh.sharedMesh.GetBlendShapeIndex("Middle_Web_Left");
                if (leftShape < 0) continue;
                body = mesh;
                left.WebShape = leftShape;
                right.WebShape = mesh.sharedMesh.GetBlendShapeIndex("Middle_Web_Right");
                break;
            }
        }

        void Bind(Hand hand, HumanBodyBones wristBone, HumanBodyBones firstJoint)
        {
            var wrist = animator.GetBoneTransform(wristBone);
            if (wrist == null) return;
            for (int i = 0; i < hand.Joints.Length; i++)
            {
                hand.Joints[i] = animator.GetBoneTransform((HumanBodyBones)((int)firstJoint + i));
                if (hand.Joints[i] == null) return;
                hand.Rest[i] = hand.Joints[i].localRotation;
            }
            Vector3 inward = transform.position - wrist.position;
            inward = Vector3.ProjectOnPlane(inward, transform.up).normalized;
            var knuckles = (hand.Joints[3].position + hand.Joints[12].position) * .5f;
            var handForward = (knuckles - wrist.position).normalized;
            var across = (hand.Joints[3].position - hand.Joints[12].position).normalized;
            var back = Vector3.Cross(handForward, across).normalized;
            if (Vector3.Dot(back, inward) > 0f) back = -back;
            hand.Wrist = wrist;
            hand.BackInWrist = wrist.InverseTransformDirection(back);
            hand.NailBackInMiddle = hand.Joints[8].InverseTransformDirection(-inward);
            for (int i = 0; i < hand.Joints.Length; i++)
            {
                var joint = hand.Joints[i];
                Vector3 segment = i % 3 == 2 ? joint.position - hand.Joints[i - 1].position
                    : hand.Joints[i + 1].position - joint.position;
                Vector3 closing = i < 3 ? hand.Joints[3].position - joint.position + inward * .012f : inward;
                hand.Flexion[i] = joint.InverseTransformDirection(Vector3.Cross(segment, closing).normalized);
            }
            var middle = hand.Joints[7];
            hand.MiddleExtension = Quaternion.FromToRotation(
                middle.InverseTransformDirection(hand.Joints[8].position - middle.position),
                middle.InverseTransformDirection(middle.position - hand.Joints[6].position));
            for (int i = 0; i < hand.Angles.Length; i++)
                hand.Angles[i] = WorldCharacterMotionLibrary.SampleHandCurl(SharedHandPose.Relaxed, (HandDigit)i);
            hand.Ready = true;
        }

        public void SetHandPose(bool isLeft, SharedHandPose pose, float weight)
        {
            var hand = isLeft ? left : right;
            hand.Gesture = pose;
            hand.Weight = Mathf.Clamp01(weight);
        }

        public bool TryGetHandBack(bool isLeft, out Vector3 back)
        {
            var hand = isLeft ? left : right;
            back = hand.Ready ? hand.Wrist.TransformDirection(hand.BackInWrist) : Vector3.zero;
            return hand.Ready;
        }

        public bool TryGetMiddleNailNormal(bool isLeft, out Vector3 normal)
        {
            var hand = isLeft ? left : right;
            normal = hand.Ready ? hand.Joints[8].TransformDirection(hand.NailBackInMiddle) : Vector3.zero;
            return hand.Ready;
        }

        void LateUpdate()
        {
            if (!left.Ready && !right.Ready) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            bool inTransition = animator.IsInTransition(0);
            var next = inTransition ? animator.GetNextAnimatorStateInfo(0) : state;
            float t = inTransition ? Mathf.Clamp01(animator.GetAnimatorTransitionInfo(0).normalizedTime) : 0f;
            float run = Mathf.Lerp(state.shortNameHash == Run ? 1f : 0f, next.shortNameHash == Run ? 1f : 0f, t);
            float wave = Mathf.Lerp(state.shortNameHash == Wave ? 1f : 0f, next.shortNameHash == Wave ? 1f : 0f, t);
            Pose(left, run, 0f);
            Pose(right, run, wave);
            if (body != null)
            {
                if (left.WebShape >= 0) body.SetBlendShapeWeight(left.WebShape, left.ThumbContactWeight * 100f);
                if (right.WebShape >= 0) body.SetBlendShapeWeight(right.WebShape, right.ThumbContactWeight * 100f);
            }
        }

        static void Pose(Hand hand, float run, float wave)
        {
            if (!hand.Ready) return;
            float blend = 1f - Mathf.Exp(-16f * Time.deltaTime);
            hand.Run = Mathf.Lerp(hand.Run, run, blend);
            hand.Wave = Mathf.Lerp(hand.Wave, wave, blend);
            bool middleFinger = hand.Gesture == SharedHandPose.MiddleFinger;
            hand.ExtensionWeight = Mathf.Lerp(hand.ExtensionWeight, middleFinger
                ? WorldCharacterMotionLibrary.MiddleFingerPoseWeight(HandDigit.Middle, hand.Weight) : 0f, blend);
            hand.ThumbContactWeight = Mathf.Lerp(hand.ThumbContactWeight, middleFinger
                ? WorldCharacterMotionLibrary.MiddleFingerPoseWeight(HandDigit.Thumb, hand.Weight) : 0f, blend);
            for (int digit = 0; digit < 5; digit++)
            {
                var name = (HandDigit)digit;
                var relaxed = WorldCharacterMotionLibrary.SampleHandCurl(SharedHandPose.Relaxed, name);
                var grip = WorldCharacterMotionLibrary.SampleHandCurl(SharedHandPose.PowerGrip, name);
                var open = Vector3.Lerp(Vector3.Lerp(relaxed, grip, .56f * hand.Run), relaxed * .24f, hand.Wave);
                float weight = middleFinger
                    ? WorldCharacterMotionLibrary.MiddleFingerPoseWeight(name, hand.Weight) : hand.Weight;
                var target = WorldCharacterMotionLibrary.SampleHandCurl(hand.Gesture, name);
                if (middleFinger)
                {
                    target = name switch
                    {
                        HandDigit.Thumb => Vector3.Scale(target, new Vector3(.66f, .52f, .46f)),
                        HandDigit.Index => new Vector3(73f, 79f, 52f),
                        HandDigit.Ring => new Vector3(68f, 80f, 48f),
                        HandDigit.Pinky => new Vector3(63f, 76f, 45f),
                        _ => target
                    };
                }
                if (name == HandDigit.Thumb) target.x += .35f * WorldCharacterMotionLibrary.ThumbOpposition(hand.Gesture);
                var curl = hand.Angles[digit] = Vector3.Lerp(hand.Angles[digit], Vector3.Lerp(open, target, weight), blend);
                for (int joint = 0; joint < 3; joint++)
                {
                    int index = digit * 3 + joint;
                    var rotation = hand.Rest[index] * Quaternion.AngleAxis(curl[joint], hand.Flexion[index]);
                    if (name == HandDigit.Middle && joint == 1)
                        rotation *= Quaternion.Slerp(Quaternion.identity, hand.MiddleExtension, hand.ExtensionWeight);
                    hand.Joints[index].localRotation = rotation;
                }
            }
            KeepFoldedTipsBelowMiddle(hand);
            DrawFoldedTipsIntoPalm(hand);
            RestThumbAlongIndex(hand);
        }

        static Vector3 Tip(Hand hand, int distal)
        {
            Vector3 tip = hand.Joints[distal].position;
            return tip + (tip - hand.Joints[distal - 1].position) * .72f;
        }

        static void KeepFoldedTipsBelowMiddle(Hand hand)
        {
            if (hand.ThumbContactWeight < .001f) return;
            Vector3 middleTip = Tip(hand, 8);
            Vector3 direction = (middleTip - hand.Joints[6].position).normalized;
            for (int digit = 1; digit < 5; digit++)
            {
                if (digit == (int)HandDigit.Middle) continue;
                var root = hand.Joints[digit * 3];
                Vector3 tip = Tip(hand, digit * 3 + 2) - root.position;
                float limit = Vector3.Dot(middleTip - root.position, direction) - .020f;
                if (Vector3.Dot(tip, direction) <= limit) continue;
                Vector3 side = Vector3.ProjectOnPlane(tip, direction);
                if (side.sqrMagnitude < 1e-8f) continue;
                limit = Mathf.Max(-tip.magnitude, limit);
                Vector3 goal = direction * limit + side.normalized * Mathf.Sqrt(Mathf.Max(0f, tip.sqrMagnitude - limit * limit));
                var turn = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(tip, goal), 28f * hand.ThumbContactWeight);
                root.rotation = turn * root.rotation;
            }
        }

        static void RestThumbAlongIndex(Hand hand)
        {
            if (hand.ThumbContactWeight < .001f) return;
            var thumb = hand.Joints[0];
            Vector3 thumbTip = Tip(hand, 2);
            Vector3 indexRoot = hand.Joints[3].position;
            Vector3 indexSegment = hand.Joints[4].position - indexRoot;
            Vector3 contact = indexRoot + indexSegment * .64f;
            Vector3 outside = Vector3.ProjectOnPlane(thumbTip - contact, indexSegment).normalized;
            Vector3 safeTarget = contact + outside * .010f;
            var aim = Quaternion.FromToRotation(thumbTip - thumb.position, safeTarget - thumb.position);
            thumb.rotation = Quaternion.RotateTowards(Quaternion.identity, aim, 15f * hand.ThumbContactWeight) * thumb.rotation;
        }

        static void DrawFoldedTipsIntoPalm(Hand hand)
        {
            if (hand.ThumbContactWeight < .001f) return;
            Vector3 palm = -hand.Wrist.TransformDirection(hand.BackInWrist);
            for (int digit = 1; digit < 5; digit++)
            {
                if (digit == (int)HandDigit.Middle) continue;
                int root = digit * 3;
                Vector3 target = Vector3.Lerp(hand.Wrist.position, hand.Joints[root].position, .66f) + palm * .024f;
                for (int index = root + 2; index > root; index--)
                {
                    var joint = hand.Joints[index];
                    Vector3 axis = joint.TransformDirection(hand.Flexion[index]);
                    Vector3 tip = Vector3.ProjectOnPlane(Tip(hand, root + 2) - joint.position, axis);
                    Vector3 destination = Vector3.ProjectOnPlane(target - joint.position, axis);
                    if (tip.sqrMagnitude < 1e-8f || destination.sqrMagnitude < 1e-8f) continue;
                    float curl = Mathf.Clamp(Vector3.SignedAngle(tip, destination, axis), 0f, 13f) * hand.ThumbContactWeight;
                    joint.rotation = Quaternion.AngleAxis(curl, axis) * joint.rotation;
                }
            }
        }
    }
}
