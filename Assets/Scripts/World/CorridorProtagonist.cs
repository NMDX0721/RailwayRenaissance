using UnityEngine;
using System.Collections.Generic;

namespace RailwayRenaissance.World
{
    [DefaultExecutionOrder(-25)]
    public sealed class CorridorProtagonist : MonoBehaviour
    {
        public const string ResourcePath = "World/Protagonist";
        public const float WalkSpeed = 1.65f;
        public const float RunSpeed = 3.8f;
        public enum MotionState
        {
            Idle, Walk, Run, Airborne, Landing, Squeeze, Start, Sprint, Brake, Pivot, CatchBreath, HardLanding,
            Vault, Climb
        }
        const float FullFlexAngle = 85f;
        static readonly float FullFlexCompression = 1f / Mathf.Cos(FullFlexAngle * Mathf.Deg2Rad * .5f) - 1f;
        static readonly int Gait = Animator.StringToHash("Gait");

        [SerializeField] WorldCharacterMotionLibrary motionLibrary;
        public WorldCharacterMotionLibrary Motions => motionLibrary != null ? motionLibrary : WorldCharacterMotionLibrary.Shared;
        [SerializeField] Animator animator;
        [SerializeField] SkinnedMeshRenderer face;
        readonly List<Finger> fingers = new List<Finger>();
        int smileShape, focusShape, squeezeShape, blinkShape;
        MotionState motion;
        enum HandGesture { None, MiddleFinger, RightPalm, LeftPalm }
        HandGesture handGesture;
        float startTime, steering, actionBlend;
        bool hardLanding;
        float smile, focus, grip, squeezeWeight, landingTime;
        float impact, squeezeSide, blinkClock = 2.4f;
        float breathingLift, breathingEffort, runLean, recoveryPose;
        float idlePhase, idleWeight;
        float gestureTime, gestureBlend, traversalProgress;
        float gestureLiftState, gestureLiftVelocity;
        WorldTraversal traversal;
        Vector3 previousVelocity, acceleration;
        Transform hips, lowerSpine, spine, neck, head, leftShoulder, rightShoulder;
        Transform rightThumbRoot, rightIndexMiddle, leftThumbRoot, leftIndexMiddle;
        bool firstPerson;
        Transform leftThenar, rightThenar;
        int leftPalmCup = -1, rightPalmCup = -1;
        int rightMiddleRootSupport = -1;
        int rightGestureWrist = -1;
        Quaternion leftThumbRest, rightThumbRest, leftThenarRest, rightThenarRest;
        Vector3 rightThumbLiftAxis;
        (SharedHandPose pose, float weight) leftInteraction, rightInteraction;
        SupportArm leftArm, rightArm;
        Leg leftLeg, rightLeg;
        bool wasGrounded = true, squeezing, outOfBreath, holdingUmbrella;
        public Transform LeftFoot => leftLeg.Foot;
        public Transform RightFoot => rightLeg.Foot;
        public Transform RightWrist => rightArm.Wrist;
        public bool IsHoldingUmbrella => holdingUmbrella;
        public void SetUmbrellaHolding(bool holding) => holdingUmbrella = holding;
        PoseChannel[] poseChannels;
        bool poseStored;

        struct PoseChannel
        {
            public Transform Bone;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        struct Finger
        {
            public Transform Joint;
            public Quaternion Rest;
            public Vector3 BendAxis;
            public Vector3 FoldAxis;
            public float FoldRestAngle;
            public float MaxBend;
            public float Spread;
            public Vector3 SpreadAxis;
            public bool RightHand;
            public HandDigit Digit;
            public int JointIndex;
            public Vector3 OpenAxis;
            public float OpenSpread, OpenExtension;
            public Quaternion OpenAlignment;
            public Quaternion GestureExtensionAlignment;
            public int FlexShape;
        }

        struct Leg
        {
            public Transform Thigh, Shin, Foot, Toe;
            public float SoleHeight;
            public Quaternion FootRest, AnkleRest;
            public Vector3 RestAnkle;
            public Vector3 ThighHinge, ShinHinge;
            public int KneeShape;
            public Vector3 Plant, PreviousLocalFoot;
            public bool Planted, Sampled;

            public void Place(Transform actor, bool moving, bool landing, Vector3? support = null,
                Quaternion? supportRotation = null)
            {
                if (Foot == null || Shin == null || Thigh == null) return;
                Vector3 ankle = Foot.position;
                Vector3 local = actor.InverseTransformPoint(ankle);
                bool inSupport = support.HasValue || landing || (local.y <= SoleHeight + .075f &&
                    (!moving || !Sampled || local.y - PreviousLocalFoot.y < .012f));
                PreviousLocalFoot = local;
                Sampled = true;
                Vector3 probe = support ?? ankle;
                if (!inSupport || !Physics.Raycast(probe + Vector3.up * .18f, Vector3.down, out var hit, landing ? .65f : .48f,
                    ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < .65f)
                {
                    Planted = false;
                    return;
                }
                var target = new Vector3(probe.x, hit.point.y + SoleHeight, probe.z);
                if (!Planted || Vector3.Distance(Plant, target) > .14f) Plant = target;
                Planted = true;
                target = Vector3.Lerp(target, Plant, moving ? .68f : .90f);
                target.y = Mathf.Clamp(hit.point.y + SoleHeight, ankle.y - (landing ? .24f : .11f), ankle.y + .14f);

                Quaternion rotation = supportRotation ?? Foot.rotation;
                Vector3 pole = support.HasValue ? actor.forward : Shin.position - Thigh.position + actor.forward * .015f;
                SolveLimb(Thigh, Shin, Foot, target, pole);
                Foot.rotation = Quaternion.Slerp(rotation, Quaternion.FromToRotation(Vector3.up, hit.normal) * rotation, .65f);
            }

            public void Tuck(Transform actor, float side, float lift, float lead, float amount)
            {
                if (Thigh == null || Shin == null || Foot == null) return;
                Vector3 raised = actor.TransformPoint(new Vector3(side * .22f, SoleHeight + lift, lead));
                PlaceForTraversal(actor, raised, amount);
            }

            public void PlaceForTraversal(Transform actor, Vector3 target, float amount)
            {
                if (Thigh == null || Shin == null || Foot == null || amount <= 0f) return;
                Quaternion footPose = Quaternion.Slerp(Foot.rotation, actor.rotation * FootRest, amount);
                SolveLimb(Thigh, Shin, Foot, Vector3.Lerp(Foot.position, target, amount), actor.forward);
                Foot.rotation = footPose;
            }

            public Vector3 ClimbLanding(Transform actor, WorldTraversal action, out Vector3 normal)
            {
                Vector3 landing = action.End + actor.TransformVector(RestAnkle);
                normal = Vector3.up;
                if (Physics.Raycast(landing + Vector3.up * .17f, Vector3.down, out var surface,
                    SoleHeight + .29f, ~0, QueryTriggerInteraction.Ignore) && surface.collider == action.Obstacle &&
                    surface.normal.y >= .70f)
                {
                    landing.y = surface.point.y + SoleHeight;
                    normal = surface.normal;
                }
                return landing;
            }

            public float PelvisDropFor(Vector3 ankle)
            {
                if (Thigh == null || Shin == null || Foot == null) return 0f;
                float reach = Vector3.Distance(Thigh.position, Shin.position) + Vector3.Distance(Shin.position, Foot.position) - .012f;
                Vector3 delta = Thigh.position - ankle;
                float planar = delta.x * delta.x + delta.z * delta.z;
                float vertical = Mathf.Sqrt(Mathf.Max(0f, reach * reach - planar));
                return Mathf.Clamp(delta.y - vertical, 0f, .19f);
            }

            public Vector3 ClimbTarget(Transform actor, WorldTraversal action, Vector3 landing, float phase,
                bool lead, out float swing)
            {
                float start = lead ? .17f : .25f;
                float crest = lead ? .55f : .64f;
                float contact = lead ? .77f : .96f;
                swing = Mathf.InverseLerp(start, contact, phase);
                Vector3 takeoff = action.Start + actor.TransformVector(RestAnkle);

                // Advance the trailing boot under the knee earlier so the thigh
                // can carry its weight without folding the lower leg back.
                float advance = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lead ? .51f : .47f,
                    contact - (lead ? .02f : .08f), phase));
                Vector3 target = Vector3.Lerp(takeoff, landing, advance);
                float arc = Mathf.Max(takeoff.y, landing.y) + (lead ? .17f : .145f);
                float descent = lead ? .625f : crest;
                target.y = Mathf.Lerp(takeoff.y, arc, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, crest, phase)));
                target.y = Mathf.Lerp(target.y, landing.y, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(descent, contact, phase)));
                return target;
            }

            public void Climb(Transform actor, Vector3 target, Vector3 normal, float swing, bool lead)
            {
                if (Thigh == null || Shin == null || Foot == null) return;
                float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.76f, .98f, swing));
                float pitch = Mathf.Sin(swing * Mathf.PI * 2f) * (lead ? 8f : 10f) * (1f - settle);
                Quaternion align = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), settle);
                Quaternion footPose = align * Quaternion.AngleAxis(pitch, actor.right) * (actor.rotation * FootRest);
                Vector3 pole = actor.forward + actor.right * (lead ? -.11f : .11f);
                SolveLimb(Thigh, Shin, Foot, target, pole);
                AlignKneeHinge(actor);

                // Fit the sole to the ledge from the shin's actual orientation.
                // The boot can only rotate through the ankle's authored range.
                Quaternion neutral = Shin.rotation * AnkleRest;
                Foot.rotation = Quaternion.RotateTowards(neutral, footPose, 50f);
            }

            void AlignKneeHinge(Transform actor)
            {
                Vector3 thighAxis = (Shin.position - Thigh.position).normalized;
                Vector3 shinAxis = (Foot.position - Shin.position).normalized;
                Vector3 hinge = Vector3.Cross(thighAxis, shinAxis).normalized;
                if (hinge.sqrMagnitude < .5f) return;
                if (Vector3.Dot(hinge, actor.right) < 0f) hinge = -hinge;
                Quaternion shinRotation = Shin.rotation;
                Thigh.rotation = RollToHinge(Thigh.rotation, ThighHinge, thighAxis, hinge);
                Shin.rotation = RollToHinge(shinRotation, ShinHinge, shinAxis, hinge);
            }

            static Quaternion RollToHinge(Quaternion rotation, Vector3 reference, Vector3 axis, Vector3 hinge)
            {
                float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(rotation * reference, axis), hinge, axis);
                return Quaternion.AngleAxis(Mathf.Clamp(roll, -22f, 22f), axis) * rotation;
            }

            public float KneeFlexWeight()
            {
                if (Thigh == null || Shin == null || Foot == null) return 0f;
                float bend = Vector3.Angle(Shin.position - Thigh.position, Foot.position - Shin.position);
                return Mathf.SmoothStep(0f, 100f, Mathf.InverseLerp(27f, 103f, bend));
            }

            public void Clear() { Planted = Sampled = false; }
        }

        struct SupportArm
        {
            public Transform Upper, Forearm, Wrist, Middle, Thumb;
            public Quaternion PalmFrame;

            public void Fit(Transform actor)
            {
                if (Wrist == null || Middle == null || Thumb == null) return;
                Vector3 fingers = (Middle.position - Wrist.position).normalized;
                Vector3 back = Vector3.Cross(fingers, Thumb.position - Wrist.position).normalized;
                if (Vector3.Dot(back, Wrist.position - actor.position) < 0f) back = -back;
                PalmFrame = Quaternion.Inverse(Wrist.rotation) * Quaternion.LookRotation(fingers, back);
            }

            public bool IsReady => Upper != null && Forearm != null && Wrist != null && Middle != null && Thumb != null;

            public void RaiseHand(Transform actor, Vector3 localWrist, float lift, float turn, bool palmOut)
            {
                float side = Mathf.Sign(Vector3.Dot(Upper.position - actor.position, actor.right));
                localWrist.x *= side;
                Vector3 target = actor.TransformPoint(localWrist);
                Vector3 approach = actor.right * (side * .070f * 4f * lift * (1f - lift));
                Vector3 elbowRest = (Forearm.position - Upper.position).normalized;
                Vector3 elbowRaised = (actor.right * (side * .39f) - actor.up - actor.forward * .10f).normalized;
                SolveLimb(Upper, Forearm, Wrist, Vector3.Lerp(Wrist.position, target, lift) + approach,
                    Vector3.Slerp(elbowRest, elbowRaised, lift));

                Vector3 forearmAxis = (Wrist.position - Forearm.position).normalized;
                Vector3 upright = (actor.up + actor.right * (side * .065f) + actor.forward * (palmOut ? -.06f : .19f)).normalized;
                Vector3 fingers = Vector3.RotateTowards(forearmAxis, upright, 44f * Mathf.Deg2Rad, 0f);
                Vector3 backDirection = palmOut ? -actor.forward + actor.right * (side * .24f) :
                    actor.forward + actor.right * (side * .42f);
                Quaternion surface = Quaternion.LookRotation(fingers, backDirection);

                // Pronation comes from the forearm. The wrist takes the remaining
                // flexion only after the elbow has brought the hand up.
                Vector3 back = Wrist.rotation * PalmFrame * Vector3.up;
                float pronation = Vector3.SignedAngle(Vector3.ProjectOnPlane(back, forearmAxis),
                    Vector3.ProjectOnPlane(surface * Vector3.up, forearmAxis), forearmAxis);
                Forearm.rotation = Quaternion.AngleAxis(Mathf.Clamp(pronation * .65f, -76f, 76f) * turn, forearmAxis) *
                    Forearm.rotation;
                Quaternion desired = surface * Quaternion.Inverse(PalmFrame);
                Wrist.rotation = Quaternion.Slerp(Wrist.rotation, desired, turn);
            }

            public void PlantHand(Transform actor, Vector3 contact, Vector3 forward, float side, float amount)
            {
                if (!IsReady || amount <= 0f) return;
                Quaternion surface = Quaternion.LookRotation(forward, Vector3.up);
                Vector3 goal = contact - surface * new Vector3(0f, -.045f, .07f);
                Vector3 restElbow = (Forearm.position - Upper.position).normalized;
                Vector3 supportElbow = (actor.right * side * .80f - forward * .36f - Vector3.up).normalized;
                SolveLimb(Upper, Forearm, Wrist, Vector3.Lerp(Wrist.position, goal, amount),
                    Vector3.Slerp(restElbow, supportElbow, amount));
                Wrist.rotation = Quaternion.Slerp(Wrist.rotation, surface * Quaternion.Inverse(PalmFrame), amount);
            }

            public void Brace(Transform actor, Leg leg, float amount)
            {
                if (Upper == null || Forearm == null || Wrist == null || Middle == null || Thumb == null ||
                    leg.Thigh == null || leg.Shin == null) return;
                float side = Mathf.Sign(Vector3.Dot(Upper.position - actor.position, actor.right));
                Vector3 downLeg = (leg.Shin.position - leg.Thigh.position).normalized;
                Vector3 outward = Vector3.ProjectOnPlane(actor.forward, downLeg).normalized;
                // Match the slope of the trouser surface near the lower thigh.
                Vector3 fingers = (downLeg - outward * .27f).normalized;
                Quaternion surfaceFrame = Quaternion.LookRotation(fingers, outward);
                Vector3 palmContact = Vector3.Lerp(leg.Thigh.position, leg.Shin.position, .66f) +
                    outward * (side > 0f ? .187f : .184f) + actor.right * (side * .042f);
                Vector3 wristTarget = palmContact - surfaceFrame * new Vector3(0f, -.017f, .055f);
                Quaternion rest = Wrist.rotation;
                float approach = 4f * amount * (1f - amount);
                Vector3 target = Vector3.Lerp(Wrist.position, wristTarget, amount) + outward * (.065f * approach);
                SolveLimb(Upper, Forearm, Wrist, target,
                    actor.right * side - actor.forward * .48f);
                Quaternion brace = surfaceFrame * Quaternion.Inverse(PalmFrame);
                Wrist.rotation = Quaternion.Slerp(rest, brace, amount);
            }
        }

        internal static void SolveLimb(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole)
        {
            Vector3 origin = upper.position, joint = lower.position;
            float a = Vector3.Distance(origin, joint), b = Vector3.Distance(joint, end.position);
            Vector3 reach = target - origin;
            if (a < .001f || b < .001f || reach.sqrMagnitude < .00000001f) return;
            float margin = Mathf.Min(.002f, Mathf.Min(a, b) * .05f);
            float distance = Mathf.Clamp(reach.magnitude, Mathf.Abs(a - b) + margin, a + b - margin);
            Vector3 axis = reach.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(pole, axis).normalized;
            if (bend.sqrMagnitude < .01f)
                bend = Vector3.ProjectOnPlane(joint - origin, axis).normalized;
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            Vector3 nextJoint = origin + axis * along + bend * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            upper.rotation = Quaternion.FromToRotation(joint - origin, nextJoint - origin) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, origin + axis * distance - lower.position) * lower.rotation;
        }

        public void Configure(Animator bodyAnimator, SkinnedMeshRenderer bodyMesh)
        {
            animator = bodyAnimator;
            face = bodyMesh;
        }

        void Awake()
        {
            if (face == null) face = GetComponentInChildren<SkinnedMeshRenderer>(true);
            smileShape = face.sharedMesh.GetBlendShapeIndex("Smile");
            focusShape = face.sharedMesh.GetBlendShapeIndex("Focus");
            squeezeShape = face.sharedMesh.GetBlendShapeIndex("Squeeze");
            blinkShape = face.sharedMesh.GetBlendShapeIndex("Blink");
            leftPalmCup = face.sharedMesh.GetBlendShapeIndex("LeftPalmCup");
            rightPalmCup = face.sharedMesh.GetBlendShapeIndex("RightPalmCup");
            rightMiddleRootSupport = face.sharedMesh.GetBlendShapeIndex("RightMiddleRootSupport");
            rightGestureWrist = face.sharedMesh.GetBlendShapeIndex("RightGestureWrist");
            SetShape(smileShape, 0f);
            SetShape(focusShape, 0f);
            SetShape(squeezeShape, 0f);
            SetShape(blinkShape, 0f);
            Transform leftMiddleRoot = null, rightMiddleRoot = null;
            Vector3 rightIndexRoot = Vector3.zero, rightPinkyRoot = Vector3.zero;
            var skinBones = face.bones;
            Vector3? middleTip = null;
            int middleTipBone = System.Array.FindIndex(skinBones, bone => bone != null && bone.name == "RightHandMiddle3");
            if (face.sharedMesh.isReadable && middleTipBone >= 0)
            {
                Transform distal = skinBones[middleTipBone];
                Vector3 direction = (distal.position - distal.parent.position).normalized;
                var vertices = face.sharedMesh.vertices;
                var weights = face.sharedMesh.boneWeights;
                Matrix4x4 bind = face.sharedMesh.bindposes[middleTipBone];
                float total = 0f;
                Vector3 weightedTip = Vector3.zero;
                for (int i = 0; i < weights.Length; i++)
                {
                    if (weights[i].boneIndex0 != middleTipBone || weights[i].weight0 < .8f) continue;
                    Vector3 point = distal.TransformPoint(bind.MultiplyPoint3x4(vertices[i]));
                    float weight = Mathf.Max(0f, Vector3.Dot(point - distal.position, direction));
                    weightedTip += point * weight;
                    total += weight;
                }
                if (total > .001f) middleTip = weightedTip / total;
            }
            foreach (var bone in skinBones)
            {
                if (bone == null) continue;
                if (bone.name == "LeftHandMiddle1") leftMiddleRoot = bone;
                if (bone.name == "RightHandMiddle1") rightMiddleRoot = bone;
                if (bone.name == "RightHandIndex1") rightIndexRoot = bone.position;
                if (bone.name == "RightHandPinky1") rightPinkyRoot = bone.position;
            }
            foreach (var bone in skinBones)
            {
                if (bone == null) continue;
                switch (bone.name)
                {
                    case "Hips": hips = bone; break;
                    case "Spine02": lowerSpine = bone; break;
                    case "Spine": spine = bone; break;
                    case "Neck": neck = bone; break;
                    case "Head": head = bone; break;
                    case "LeftArm": leftArm.Upper = bone; break;
                    case "RightArm": rightArm.Upper = bone; break;
                    case "LeftForeArm": leftArm.Forearm = bone; break;
                    case "RightForeArm": rightArm.Forearm = bone; break;
                    case "LeftHand": leftArm.Wrist = bone; break;
                    case "RightHand": rightArm.Wrist = bone; break;
                    case "LeftHandMiddle3": leftArm.Middle = bone; break;
                    case "RightHandMiddle3": rightArm.Middle = bone; break;
                    case "LeftHandThumb2": leftArm.Thumb = bone; break;
                    case "RightHandThumb2": rightArm.Thumb = bone; break;
                    case "RightHandThumb1": rightThumbRoot = bone; rightThumbRest = bone.localRotation; break;
                    case "RightHandIndex2": rightIndexMiddle = bone; break;
                    case "LeftHandThumb1": leftThumbRoot = bone; leftThumbRest = bone.localRotation; break;
                    case "LeftHandIndex2": leftIndexMiddle = bone; break;
                    case "LeftThenar": leftThenar = bone; leftThenarRest = bone.localRotation; break;
                    case "RightThenar": rightThenar = bone; rightThenarRest = bone.localRotation; break;
                    case "LeftShoulder": leftShoulder = bone; break;
                    case "RightShoulder": rightShoulder = bone; break;
                    case "LeftUpLeg": leftLeg.Thigh = bone; break;
                    case "LeftLeg": leftLeg.Shin = bone; break;
                    case "LeftFoot": leftLeg.Foot = bone; break;
                    case "LeftToeBase": leftLeg.Toe = bone; break;
                    case "RightUpLeg": rightLeg.Thigh = bone; break;
                    case "RightLeg": rightLeg.Shin = bone; break;
                    case "RightFoot": rightLeg.Foot = bone; break;
                    case "RightToeBase": rightLeg.Toe = bone; break;
                }
                if (!bone.name.Contains("Hand") || !char.IsDigit(bone.name[bone.name.Length - 1])) continue;
                int joint = bone.name[bone.name.Length - 1] - '1';
                if (joint < 0 || joint > 2) continue;
                Transform root = joint == 0 ? bone : joint == 1 ? bone.parent : bone.parent.parent;
                Transform second = root.childCount > 0 ? root.GetChild(0) : root;
                Transform distal = second.childCount > 0 ? second.GetChild(0) : second;
                Vector3 axis = distal.position - root.position;
                float side = Mathf.Sign(Vector3.Dot(root.position - transform.position, transform.right));
                Vector3 inward = -side * transform.right;
                Vector3 bend = Vector3.Cross(axis, inward).normalized;
                if (bend.sqrMagnitude < .001f) continue;
                bool thumb = bone.name.Contains("Thumb");
                bool index = bone.name.Contains("Index");
                bool middle = bone.name.Contains("Middle");
                bool ring = bone.name.Contains("Ring");
                bool right = bone.name.StartsWith("Right", System.StringComparison.Ordinal);
                Vector3 foldAxis = Vector3.ProjectOnPlane(rightIndexRoot - rightPinkyRoot, axis).normalized;
                if (Vector3.Dot(foldAxis, bend) < 0f) foldAxis = -foldAxis;
                if (!right || foldAxis.sqrMagnitude < .5f) foldAxis = bend;
                float foldRest = joint == 1 ? Vector3.SignedAngle(
                    Vector3.ProjectOnPlane(second.position - root.position, foldAxis),
                    Vector3.ProjectOnPlane(distal.position - second.position, foldAxis), foldAxis) : 0f;
                Transform center = right ? rightMiddleRoot : leftMiddleRoot;
                Vector3 openAxis = center == null ? Vector3.zero :
                    Vector3.Cross(axis, root.position - center.position).normalized;
                float openSpread = joint != 0 ? 0f : thumb ? 21f : index ? 8f : middle ? 0f : ring ? 7f : 13f;
                Quaternion extend = Quaternion.identity;
                if (middle && right && joint == 1)
                    extend = Quaternion.FromToRotation(bone.InverseTransformDirection(distal.position - second.position),
                        bone.InverseTransformDirection(second.position - root.position));
                if (middle && right && joint == 2 && middleTip is Vector3 tip && (tip - distal.position).sqrMagnitude > .00001f)
                    extend = Quaternion.FromToRotation(bone.InverseTransformDirection(tip - distal.position),
                        bone.InverseTransformDirection(distal.position - second.position));
                fingers.Add(new Finger
                {
                    Joint = bone,
                    Rest = bone.localRotation,
                    RightHand = right,
                    Digit = thumb ? HandDigit.Thumb : index ? HandDigit.Index : middle ? HandDigit.Middle :
                        ring ? HandDigit.Ring : HandDigit.Pinky,
                    JointIndex = joint,
                    OpenAxis = bone.InverseTransformDirection(openAxis),
                    OpenSpread = openSpread,
                    GestureExtensionAlignment = extend,
                    OpenExtension = joint == 1 ? 0f : thumb ? -1f : joint == 0 ? -6f : -8f,
                    OpenAlignment = joint == 1 ? Quaternion.FromToRotation(
                        bone.InverseTransformDirection(distal.position - second.position),
                        bone.InverseTransformDirection(second.position - root.position)) : Quaternion.identity,
                    FlexShape = face.sharedMesh.GetBlendShapeIndex(bone.name + "Flex"),
                    BendAxis = bone.InverseTransformDirection(bend),
                    FoldAxis = bone.InverseTransformDirection(foldAxis),
                    FoldRestAngle = foldRest,
                    MaxBend = bone.name.Contains("Thumb") ? 9f : bone.name.Contains("Pinky") ? 24f :
                        bone.name.Contains("Index") ? 17f : 21f,
                    SpreadAxis = bone.InverseTransformDirection(inward),
                    Spread = !bone.name.EndsWith("1", System.StringComparison.Ordinal) ? 0f :
                        bone.name.Contains("Index") ? -1.25f : bone.name.Contains("Ring") ? .65f :
                        bone.name.Contains("Pinky") ? 1.9f : 0f
                });
            }
            FitFoot(ref leftLeg, "LeftKneeVolume");
            FitFoot(ref rightLeg, "RightKneeVolume");
            leftArm.Fit(transform);
            rightArm.Fit(transform);
            if (rightArm.IsReady && rightThumbRoot != null && rightMiddleRoot != null)
            {
                Vector3 transverse = rightIndexRoot - rightPinkyRoot;
                Vector3 palm = Vector3.Cross(rightMiddleRoot.position - rightArm.Wrist.position, transverse).normalized;
                float side = Mathf.Sign(Vector3.Dot(rightThumbRoot.position - transform.position, transform.right));
                if (Vector3.Dot(palm, -side * transform.right) < 0f) palm = -palm;
                Vector3 thumbAxis = rightArm.Thumb.position - rightThumbRoot.position;
                rightThumbLiftAxis = rightThumbRoot.InverseTransformDirection(Vector3.Cross(thumbAxis, palm).normalized);
            }
            var controlled = new[] { hips, lowerSpine, spine, neck, head, leftShoulder, rightShoulder,
                leftArm.Upper, leftArm.Forearm, leftArm.Wrist, rightArm.Upper, rightArm.Forearm, rightArm.Wrist,
                leftLeg.Thigh, leftLeg.Shin, leftLeg.Foot, leftLeg.Toe,
                rightLeg.Thigh, rightLeg.Shin, rightLeg.Foot, rightLeg.Toe };
            var channels = new List<PoseChannel>(controlled.Length);
            foreach (var bone in controlled)
                if (bone != null) channels.Add(new PoseChannel { Bone = bone });
            poseChannels = channels.ToArray();
        }

        void FitFoot(ref Leg leg, string kneeShape)
        {
            leg.KneeShape = face.sharedMesh.GetBlendShapeIndex(kneeShape);
            if (leg.Foot == null) return;
            leg.RestAnkle = transform.InverseTransformPoint(leg.Foot.position);
            leg.SoleHeight = leg.RestAnkle.y;
            leg.FootRest = Quaternion.Inverse(transform.rotation) * leg.Foot.rotation;
            if (leg.Shin != null)
            {
                leg.AnkleRest = Quaternion.Inverse(leg.Shin.rotation) * leg.Foot.rotation;
                leg.ShinHinge = leg.Shin.InverseTransformDirection(transform.right);
            }
            if (leg.Thigh != null) leg.ThighHinge = leg.Thigh.InverseTransformDirection(transform.right);
        }

        public void Present(Vector3 feet, Vector3 direction, bool sprint, bool grounded, bool narrowPassage, float deltaTime,
            Vector3 velocity, float fallSpeed, float breathLift = 0f, float breathEffort = 0f, bool exhausted = false,
            Vector3 moveIntent = default, bool fastSprint = false)
        {
            traversal = default;
            transform.position = feet;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            bool moving = velocity.sqrMagnitude > .035f;
            bool input = moveIntent.sqrMagnitude > .01f;
            bool wasMoving = previousVelocity.sqrMagnitude > .035f;
            if (moving && !wasMoving && grounded && input) startTime = .145f;
            else startTime = Mathf.Max(0f, startTime - deltaTime);
            float requestedTurn = input ? Vector3.SignedAngle(transform.forward, moveIntent, transform.up) : 0f;
            steering = Mathf.Lerp(steering, Mathf.Clamp(requestedTurn / 95f, -1f, 1f), 1f - Mathf.Exp(-11f * deltaTime));
            breathingLift = breathLift;
            breathingEffort = breathEffort;
            outOfBreath = exhausted && !moving;
            if (narrowPassage && !squeezing && moving)
                squeezeSide = Vector3.Dot(transform.right, direction) < -.05f ? -1f : 1f;
            if (deltaTime > 0f)
                acceleration = Vector3.Lerp(acceleration, Vector3.ClampMagnitude((velocity - previousVelocity) / deltaTime, 24f),
                    1f - Mathf.Exp(-9f * deltaTime));
            previousVelocity = velocity;
            if (moving)
            {
                float sideAngle = narrowPassage ? 90f * squeezeSide : 0f;
                var facing = Quaternion.LookRotation(Quaternion.AngleAxis(sideAngle, Vector3.up) * direction);
                float turningRate = narrowPassage ? 420f : Mathf.Lerp(420f, 270f, velocity.magnitude / RunSpeed);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turningRate * deltaTime);
            }
            if (!grounded) landingTime = 0;
            else if (!wasGrounded)
            {
                hardLanding = fallSpeed >= RailwayRenaissance.Cab.CrewVitals.SafeFallSpeed;
                landingTime = hardLanding ? .34f : .24f;
                impact = Mathf.InverseLerp(.6f, 5f, fallSpeed);
            }
            else landingTime = Mathf.Max(0, landingTime - deltaTime);
            wasGrounded = grounded;
            squeezing = narrowPassage;
            float speed = velocity.magnitude;
            if (!grounded) motion = MotionState.Airborne;
            else if (landingTime > 0f) motion = hardLanding ? MotionState.HardLanding : MotionState.Landing;
            else if (squeezing) motion = MotionState.Squeeze;
            else if (outOfBreath) motion = MotionState.CatchBreath;
            else if (!moving) motion = MotionState.Idle;
            else if (!input) motion = MotionState.Brake;
            else if (speed > .65f && Mathf.Abs(requestedTurn) > 53f) motion = MotionState.Pivot;
            else if (startTime > 0f) motion = MotionState.Start;
            else if (fastSprint && speed > RunSpeed * .85f) motion = MotionState.Sprint;
            else motion = sprint && speed > 2.15f ? MotionState.Run : MotionState.Walk;
            animator.SetInteger(Gait, (int)motion);
            animator.SetFloat("Pace", motion switch
            {
                MotionState.Squeeze => moving ? Mathf.Clamp(speed / .60f, .30f, 1.30f) : 0f,
                MotionState.Run => Mathf.Clamp(speed / RunSpeed, .60f, 1.12f),
                MotionState.Sprint => Mathf.Clamp(speed / RunSpeed, .88f, 1.28f),
                MotionState.Walk or MotionState.Start or MotionState.Brake or MotionState.Pivot =>
                    Mathf.Clamp(speed / WalkSpeed, .45f, 1.25f),
                _ => 1f
            });
        }

        void Update() => RestorePose();

        void LateUpdate()
        {
            for (int i = 0; i < poseChannels.Length; i++)
            {
                var bone = poseChannels[i].Bone;
                poseChannels[i].Position = bone.localPosition;
                poseChannels[i].Rotation = bone.localRotation;
            }
            poseStored = true;
            ApplyPose(Time.deltaTime);
        }

        void RestorePose()
        {
            if (!poseStored) return;
            poseStored = false;
            foreach (var channel in poseChannels)
                channel.Bone.SetLocalPositionAndRotation(channel.Position, channel.Rotation);
        }

        public void PresentTraversal(Vector3 feet, WorldTraversal action, float progress)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            transform.SetPositionAndRotation(feet, Quaternion.LookRotation(action.Forward));
            traversal = action;
            traversalProgress = progress;
            motion = action.Kind == WorldTraversalKind.Vault ? MotionState.Vault : MotionState.Climb;
            animator.SetInteger(Gait, (int)motion);
            outOfBreath = squeezing = false;
            wasGrounded = false;
            previousVelocity = acceleration = Vector3.zero;
            leftLeg.Clear();
            rightLeg.Clear();
        }

        public bool TryShowMiddleFinger() => BeginHandGesture(HandGesture.MiddleFinger, rightArm.IsReady);

        public bool TryShowOpenPalm(bool left = false) =>
            BeginHandGesture(left ? HandGesture.LeftPalm : HandGesture.RightPalm,
                left ? leftArm.IsReady : rightArm.IsReady);

        bool BeginHandGesture(HandGesture action, bool ready)
        {
            if (!isActiveAndEnabled || !ready || !CanGesture ||
                (handGesture != action && gestureBlend > .015f)) return false;
            handGesture = action;
            gestureTime = Motions.gestureSeconds;
            return true;
        }

        bool CanGesture => motion == MotionState.Idle && wasGrounded &&
            !squeezing && !outOfBreath && recoveryPose < .05f;

        // Once the hand arrives it gives one short push towards the target, then keeps a faint
        // drift so the held pose does not read as frozen.
        Vector3 GestureHoldOffset()
        {
            float held = Motions.gestureSeconds - gestureTime;
            float settled = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, .9f, held)) * gestureBlend;
            float push = held > .42f && held < .82f ? Mathf.Sin((held - .42f) / .40f * Mathf.PI) : 0f;
            Vector3 drift = new Vector3(Mathf.Sin(held * 1.9f) * .005f, Mathf.Sin(held * 2.6f + 1.1f) * .004f,
                Mathf.Sin(held * 1.4f + .6f) * .003f);
            return drift * settled + new Vector3(0f, .012f, .028f) * (push * gestureBlend);
        }

        public const float FirstPersonEyeLead = .39f;
        public const float FirstPersonGestureEyeBack = .24f;
        public float FirstPersonLook { get; set; }
        // How far a hand gesture has risen; the first-person camera eases back by this much so
        // the raised hand can sit in front of it instead of beside the lens.
        public float GestureLift => Mathf.Clamp01(gestureLiftState);
        public void SetInteractionHandPose(bool left, SharedHandPose pose, float weight)
        {
            var layer = (pose, Mathf.Clamp01(weight));
            if (left) leftInteraction = layer;
            else rightInteraction = layer;
        }

        static void OpposeThumb(Transform root, Transform index, SupportArm arm, float limit, float towardWrist = .006f)
        {
            if (limit <= 0f || root == null || index == null || !arm.IsReady) return;
            Vector3 alongPalm = (arm.Middle.position - arm.Wrist.position).normalized;
            Quaternion turn = Quaternion.FromToRotation(arm.Thumb.position - root.position,
                index.position - root.position - alongPalm * towardWrist);
            root.rotation = Quaternion.RotateTowards(Quaternion.identity, turn, limit) * root.rotation;
        }

        static void FollowThenar(Transform muscle, Quaternion rest, Transform thumb, Quaternion thumbRest)
        {
            if (muscle == null || thumb == null) return;
            Quaternion motion = thumb.localRotation * Quaternion.Inverse(thumbRest);
            muscle.localRotation = Quaternion.RotateTowards(Quaternion.identity,
                Quaternion.Slerp(Quaternion.identity, motion, .35f), 17f) * rest;
        }

        Mesh fullBodyMesh, firstPersonMesh;

        public void SetFirstPerson(bool enabled)
        {
            firstPerson = enabled;
            if (face == null) return;
            if (fullBodyMesh == null) fullBodyMesh = face.sharedMesh;
            if (enabled && firstPersonMesh == null && fullBodyMesh.isReadable)
            {
                int headIndex = System.Array.IndexOf(face.bones, head);
                if (headIndex >= 0)
                {
                    firstPersonMesh = Instantiate(fullBodyMesh);
                    firstPersonMesh.name = fullBodyMesh.name + " (first person)";
                    var weights = fullBodyMesh.boneWeights;
                    var restVertices = fullBodyMesh.vertices;
                    float jawHeight = head.position.y - .045f;
                    var hide = new bool[restVertices.Length];
                    bool HeadVertex(int index)
                    {
                        BoneWeight w = weights[index];
                        float weight = (w.boneIndex0 == headIndex ? w.weight0 : 0f) +
                            (w.boneIndex1 == headIndex ? w.weight1 : 0f) +
                            (w.boneIndex2 == headIndex ? w.weight2 : 0f) +
                            (w.boneIndex3 == headIndex ? w.weight3 : 0f);
                        return weight >= .5f || face.transform.TransformPoint(restVertices[index]).y >= jawHeight;
                    }
                    for (int vertex = 0; vertex < hide.Length; vertex++) hide[vertex] = HeadVertex(vertex);
                    for (int slot = 0; slot < fullBodyMesh.subMeshCount; slot++)
                    {
                        int[] triangles = fullBodyMesh.GetTriangles(slot);
                        var visible = new List<int>(triangles.Length);
                        for (int i = 0; i < triangles.Length; i += 3)
                        {
                            if (hide[triangles[i]] || hide[triangles[i + 1]] || hide[triangles[i + 2]]) continue;
                            visible.Add(triangles[i]);
                            visible.Add(triangles[i + 1]);
                            visible.Add(triangles[i + 2]);
                        }
                        firstPersonMesh.SetTriangles(visible, slot, false);
                    }
                }
            }
            Mesh display = enabled && firstPersonMesh != null ? firstPersonMesh : fullBodyMesh;
            if (face.sharedMesh != display) face.sharedMesh = display;
        }

        void OnDestroy()
        {
            if (firstPersonMesh != null) Destroy(firstPersonMesh);
        }

        public void ApplyPose(float deltaTime)
        {
            float ease = 1f - Mathf.Exp(-12f * deltaTime);
            bool running = motion is MotionState.Run or MotionState.Sprint;
            bool landing = motion is MotionState.Landing or MotionState.HardLanding;
            float accent = motion switch
            {
                MotionState.Start => 1f, MotionState.Sprint => .85f, MotionState.Brake => -.85f,
                MotionState.Pivot => -.25f, _ => 0f
            };
            actionBlend = Mathf.Lerp(actionBlend, accent, 1f - Mathf.Exp(-9f * deltaTime));
            runLean = Mathf.Lerp(runLean, running ? Mathf.InverseLerp(1.7f, RunSpeed, previousVelocity.magnitude) : 0f,
                1f - Mathf.Exp(-7f * deltaTime));
            recoveryPose = Mathf.Lerp(recoveryPose, outOfBreath ? 1f : 0f, 1f - Mathf.Exp(-5f * deltaTime));
            smile = Mathf.Lerp(smile, motion == MotionState.Idle ? 42f * (1f - breathingEffort) : 0f, ease);
            float focusTarget = squeezing ? 95f : running || motion == MotionState.Airborne ? 68f : landing ? 82f : 12f;
            focus = Mathf.Lerp(focus, Mathf.Max(focusTarget, breathingEffort * 60f), ease);
            squeezeWeight = Mathf.MoveTowards(squeezeWeight, squeezing ? 100f : 0f, (squeezing ? 850f : 390f) * deltaTime);
            SetShape(smileShape, smile);
            SetShape(focusShape, focus);
            SetShape(squeezeShape, squeezeWeight);
            blinkClock -= deltaTime;
            float blink = blinkClock <= 0f ? Mathf.Sin(Mathf.Clamp01(-blinkClock / .15f) * Mathf.PI) * 100f : 0f;
            SetShape(blinkShape, blink);
            if (blinkClock < -.15f) blinkClock = running ? 2.5f : 3.6f;
            grip = Mathf.Lerp(grip, motion == MotionState.Sprint ? .72f : running ? .56f :
                motion == MotionState.Airborne ? .4f : .12f * (1f - recoveryPose), ease);
            gestureTime = CanGesture ? Mathf.Max(0f, gestureTime - deltaTime) : 0f;
            gestureBlend = Mathf.MoveTowards(gestureBlend, gestureTime > 0f ? 1f : 0f, deltaTime * (gestureTime > 0f ? 2.15f : 2.85f));
            // A damped spring gives the arm a quick start and a soft arrival, and lets it
            // fall back a little slower than it rose instead of moving at a constant rate.
            bool raising = gestureTime > 0f;
            gestureLiftState = Mathf.SmoothDamp(gestureLiftState, raising ? 1f : 0f, ref gestureLiftVelocity,
                raising ? .16f : .21f, Mathf.Infinity, deltaTime);
            if (!raising && gestureLiftState < .002f) gestureLiftState = gestureLiftVelocity = 0f;
            float gestureLift = Mathf.Clamp01(gestureLiftState);
            float gestureTurn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f, .96f, gestureBlend));
            float gesture = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.14f, .70f, gestureBlend));
            bool palmOut = handGesture == HandGesture.RightPalm || handGesture == HandGesture.LeftPalm;
            bool leftHand = handGesture == HandGesture.LeftPalm;
            foreach (var finger in fingers)
            {
                bool middleFingerPose = handGesture == HandGesture.MiddleFinger && finger.RightHand;
                float amount = middleFingerPose ? WorldCharacterMotionLibrary.MiddleFingerPoseWeight(finger.Digit, gestureBlend) :
                    palmOut && finger.RightHand != leftHand ? gesture : 0f;
                float spread = finger.Spread * recoveryPose * (1f - amount);
                float targetBend = middleFingerPose ? WorldCharacterMotionLibrary.MiddleFingerPose(finger.Digit)[finger.JointIndex] :
                    finger.OpenExtension;
                float bend = Mathf.Lerp(finger.MaxBend * grip, targetBend, amount);
                Quaternion fan = palmOut && finger.OpenSpread > 0f && finger.OpenAxis.sqrMagnitude > .5f
                    ? Quaternion.AngleAxis(finger.OpenSpread * amount, finger.OpenAxis) : Quaternion.identity;
                Quaternion alignment = palmOut ? Quaternion.Slerp(Quaternion.identity, finger.OpenAlignment, amount * .80f) : Quaternion.identity;
                if (middleFingerPose && finger.Digit == HandDigit.Middle)
                    alignment = Quaternion.Slerp(Quaternion.identity, finger.GestureExtensionAlignment, amount);
                bool gestureCurl = handGesture == HandGesture.MiddleFinger && finger.RightHand &&
                    finger.Digit is HandDigit.Index or HandDigit.Ring or HandDigit.Pinky;
                if (gestureCurl)
                {
                    bend -= finger.FoldRestAngle * amount;
                    if (finger.Digit == HandDigit.Pinky && finger.JointIndex == 0 && finger.OpenAxis.sqrMagnitude > .5f)
                    {
                        float separate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.40f, .61f, gestureBlend)) *
                            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.75f, .94f, gestureBlend)));
                        float adduction = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.86f, .99f, gestureBlend));
                        fan = Quaternion.AngleAxis(9f * separate - .8f * adduction, finger.OpenAxis);
                    }
                }
                Vector3 bendAxis = gestureCurl ? Vector3.Slerp(finger.BendAxis, finger.FoldAxis, amount) : finger.BendAxis;
                Quaternion pose = fan * alignment * Quaternion.AngleAxis(spread, finger.SpreadAxis) *
                    Quaternion.AngleAxis(bend, bendAxis);
                if (middleFingerPose && finger.Digit == HandDigit.Thumb)
                {
                    Quaternion relaxed = Quaternion.AngleAxis(finger.MaxBend * grip, finger.BendAxis);
                    pose = WorldCharacterMotionLibrary.SampleProtagonistThumb(finger.JointIndex, gestureBlend, relaxed, rightThumbLiftAxis);
                    bend = Quaternion.Angle(Quaternion.identity, pose);
                }
                var layer = finger.RightHand ? rightInteraction : leftInteraction;
                if (layer.weight > 0f)
                {
                    float interactionBend = WorldCharacterMotionLibrary.SampleHandCurl(layer.pose, finger.Digit)[finger.JointIndex];
                    float extension = layer.pose == SharedHandPose.ButtonPress && finger.Digit == HandDigit.Index ? 1f : .60f;
                    Quaternion interaction = Quaternion.Slerp(Quaternion.identity, finger.OpenAlignment, extension) *
                        Quaternion.AngleAxis(spread, finger.SpreadAxis) * Quaternion.AngleAxis(interactionBend, finger.BendAxis);
                    pose = Quaternion.Slerp(pose, interaction, layer.weight);
                    bend = Mathf.Lerp(bend, interactionBend, layer.weight);
                }
                finger.Joint.localRotation = finger.Rest * pose;
                if (finger.FlexShape >= 0)
                {
                    float flex = Mathf.Abs(bend);
                    if (gestureCurl && finger.JointIndex == 1 && finger.Joint.childCount > 0)
                    {
                        Vector3 proximal = finger.Joint.position - finger.Joint.parent.position;
                        Vector3 distal = finger.Joint.GetChild(0).position - finger.Joint.position;
                        flex = Mathf.Lerp(flex, Mathf.Max(flex, Vector3.Angle(proximal, distal)), amount);
                    }
                    float compression = 1f / Mathf.Cos(Mathf.Min(flex, FullFlexAngle) * Mathf.Deg2Rad * .5f) - 1f;
                    SetShape(finger.FlexShape, 100f * compression / FullFlexCompression);
                }
            }
            OpposeThumb(rightThumbRoot, rightIndexMiddle, rightArm,
                WorldCharacterMotionLibrary.ThumbOpposition(rightInteraction.pose) * rightInteraction.weight);
            OpposeThumb(leftThumbRoot, leftIndexMiddle, leftArm,
                WorldCharacterMotionLibrary.ThumbOpposition(leftInteraction.pose) * leftInteraction.weight);
            FollowThenar(leftThenar, leftThenarRest, leftThumbRoot, leftThumbRest);
            FollowThenar(rightThenar, rightThenarRest, rightThumbRoot, rightThumbRest);
            float cup = handGesture == HandGesture.MiddleFinger
                ? WorldCharacterMotionLibrary.MiddleFingerPoseWeight(HandDigit.Pinky, gestureBlend) : 0f;
            float leftInteractionCup = leftInteraction.pose is SharedHandPose.Fist or SharedHandPose.PowerGrip
                ? leftInteraction.weight : 0f;
            float rightInteractionCup = rightInteraction.pose is SharedHandPose.Fist or SharedHandPose.PowerGrip
                ? rightInteraction.weight : 0f;
            SetShape(leftPalmCup, 65f * leftInteractionCup);
            SetShape(rightPalmCup, 65f * (cup * (1f - rightInteraction.weight) + rightInteractionCup));
            SetShape(rightMiddleRootSupport, 85f * cup * (1f - rightInteraction.weight));
            SetShape(rightGestureWrist, handGesture == HandGesture.MiddleFinger ? 85f * gestureTurn : 0f);
            bool climbing = traversal.Kind == WorldTraversalKind.Climb;
            if (traversal.Kind != WorldTraversalKind.None) PoseTraversal();
            SetShape(leftLeg.KneeShape, climbing ? leftLeg.KneeFlexWeight() : 0f);
            SetShape(rightLeg.KneeShape, climbing ? rightLeg.KneeFlexWeight() : 0f);
            if (traversal.Kind != WorldTraversalKind.None) return;
            bool bracing = recoveryPose > .005f && wasGrounded && gestureLift <= .001f;
            bool idle = motion == MotionState.Idle && wasGrounded;
            idlePhase = Mathf.Repeat(idlePhase + deltaTime, 20f);
            idleWeight = Mathf.Lerp(idleWeight, idle ? 1f : 0f, 1f - Mathf.Exp(-4f * deltaTime));
            float sway = Mathf.Sin(idlePhase * Mathf.PI * .5f) * idleWeight * (1f - recoveryPose);
            float waist = Mathf.Sin(idlePhase * Mathf.PI * .4f + .4f) * idleWeight * (1f - recoveryPose);
            bool fixedStance = idle || motion == MotionState.CatchBreath;
            Vector3? leftSupport = fixedStance ? leftLeg.Foot?.position : null;
            Vector3? rightSupport = fixedStance ? rightLeg.Foot?.position : null;
            Quaternion? leftSupportRotation = fixedStance ? leftLeg.Foot?.rotation : null;
            Quaternion? rightSupportRotation = fixedStance ? rightLeg.Foot?.rotation : null;
            if (hips != null)
            {
                hips.position += transform.right * (sway * .027f);
                hips.rotation = Quaternion.AngleAxis(waist * 4.5f, transform.up) *
                    Quaternion.AngleAxis(sway * 2.8f, transform.forward) * hips.rotation;
            }
            if (lowerSpine != null)
                lowerSpine.rotation = Quaternion.AngleAxis(-waist * 3f, transform.up) *
                    Quaternion.AngleAxis(-sway * 2f, transform.forward) * lowerSpine.rotation;
            if (bracing)
            {
                if (hips != null) hips.position -= (transform.up * .095f + transform.forward * .10f) * recoveryPose;
                Pitch(hips, recoveryPose * 23f);
                Pitch(lowerSpine, recoveryPose * 14f);
                Pitch(neck, recoveryPose * -12f);
                Pitch(head, recoveryPose * 9f);
            }
            if (spine != null)
            {
                Vector3 load = transform.InverseTransformDirection(acceleration);
                float forward = Mathf.Clamp(load.z * .68f, -7f, 8f) + runLean * 6f + actionBlend * 4f;
                float lateral = Mathf.Clamp(load.x * -.48f, -8f, 8f);
                float settle = landingTime / (hardLanding ? .34f : .24f) * impact;
                spine.rotation = Quaternion.AngleAxis(forward + settle * 10f - breathingLift * 1.6f, transform.right) *
                    Quaternion.AngleAxis(lateral, transform.forward) * spine.rotation;
                spine.position += transform.up * (.012f * breathingLift);
                if (hips != null) hips.position -= transform.up * ((hardLanding ? .066f : .035f) * settle);
            }
            if (!bracing && !squeezing) LayerStrideJoints(running);
            LiftShoulder(leftShoulder);
            LiftShoulder(rightShoulder);
            TuckArm(leftArm.Upper);
            TuckArm(rightArm.Upper);
            if (wasGrounded)
            {
                bool moving = previousVelocity.sqrMagnitude > .035f;
                leftLeg.Place(transform, moving, landing, leftSupport, leftSupportRotation);
                rightLeg.Place(transform, moving, landing, rightSupport, rightSupportRotation);
                if (bracing)
                {
                    leftArm.Brace(transform, leftLeg, recoveryPose);
                    rightArm.Brace(transform, rightLeg, recoveryPose);
                }
                else if (gestureLift > 0f)
                {
                    Vector3 wrist = Motions.raisedWrist;
                    if (handGesture == HandGesture.MiddleFinger) wrist += new Vector3(.045f, -.025f, .025f);
                    if (palmOut) wrist += new Vector3(.025f, .075f, .055f);
                    // The first-person eye sits ahead of the body, so the third-person wrist
                    // target ends up below and behind the camera. Hold the hand in front of it,
                    // whichever way the player is looking.
                    if (firstPerson) wrist = palmOut ? Motions.firstPersonPalmWrist : Motions.firstPersonRaisedWrist;
                    wrist += GestureHoldOffset();
                    if (leftHand) leftArm.RaiseHand(transform, wrist, gestureLift, gestureTurn, palmOut);
                    else rightArm.RaiseHand(transform, wrist, gestureLift, gestureTurn, palmOut);
                }
                else if (holdingUmbrella && !squeezing)
                {
                    Vector3 wrist = firstPerson ? new Vector3(0.20f, 1.38f, 0.34f) : new Vector3(0.24f, 1.34f, 0.28f);
                    rightArm.RaiseHand(transform, wrist, 1f, 0f, false);
                }
                else if (FirstPersonLook > 0f && !squeezing)
                {
                    float weight = FirstPersonLook * (running ? .55f : .93f);
                    leftArm.PlantHand(transform, transform.TransformPoint(new Vector3(-.17f, 1.24f, .73f)), transform.forward, -1f, weight);
                    rightArm.PlantHand(transform, transform.TransformPoint(new Vector3(.17f, 1.24f, .73f)), transform.forward, 1f, weight);
                }
            }
            else
            {
                leftLeg.Clear();
                rightLeg.Clear();
            }
        }

        void PoseTraversal()
        {
            var library = Motions;
            var pose = library.SampleTraversal(traversal.Kind, traversalProgress);
            if (hips != null) hips.position += transform.TransformVector(pose.HipOffset);
            Pitch(hips, pose.HipPitch);
            Pitch(lowerSpine, pose.SpinePitch);
            Pitch(head, pose.HeadPitch);

            Vector3 edge = traversal.Edge + traversal.Forward * .075f;
            rightArm.PlantHand(transform, edge + transform.right * library.palmSpacing,
                traversal.Forward, 1f, pose.RightHand);
            leftArm.PlantHand(transform, edge - transform.right * library.palmSpacing,
                traversal.Forward, -1f, pose.LeftHand);
            if (traversal.Kind == WorldTraversalKind.Climb)
            {
                Vector3 leftLanding = leftLeg.ClimbLanding(transform, traversal, out Vector3 leftNormal);
                Vector3 rightLanding = rightLeg.ClimbLanding(transform, traversal, out Vector3 rightNormal);
                Vector3 leftTarget = leftLeg.ClimbTarget(transform, traversal, leftLanding, traversalProgress, true, out float leftSwing);
                Vector3 rightTarget = rightLeg.ClimbTarget(transform, traversal, rightLanding, traversalProgress, false, out float rightSwing);
                if (hips != null)
                {
                    float leadSupport = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.49f, .66f, traversalProgress));
                    float trailSupport = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.84f, .96f, traversalProgress));
                    float drop = Mathf.Max(leftLeg.PelvisDropFor(leftTarget) * leadSupport,
                        rightLeg.PelvisDropFor(rightTarget) * trailSupport);
                    hips.position -= transform.up * drop;
                }
                leftLeg.Climb(transform, leftTarget, leftNormal, leftSwing, true);
                rightLeg.Climb(transform, rightTarget, rightNormal, rightSwing, false);
            }
            else
            {
                leftLeg.Tuck(transform, -1f, library.kneeLift, .29f, pose.LeadLeg);
                rightLeg.Tuck(transform, 1f, library.kneeLift * .74f, -.08f, pose.TrailLeg);
            }
        }

        void LayerStrideJoints(bool running)
        {
            if (Mathf.Abs(steering) > .015f)
            {
                Yaw(hips, -steering * 4f);
                Yaw(spine, steering * 8f);
                Yaw(neck, steering * 9f);
                Yaw(head, steering * 6f);
            }
            if (!running) return;
            float swing = Mathf.Sin(animator.GetCurrentAnimatorStateInfo(0).normalizedTime * 2f * Mathf.PI);
            float effort = motion == MotionState.Sprint ? 1f : .50f;
            Yaw(leftShoulder, 4f * swing * effort);
            Yaw(rightShoulder, -4f * swing * effort);
            Pitch(leftArm.Forearm, -8f * effort * Mathf.Max(0f, swing));
            Pitch(rightArm.Forearm, -8f * effort * Mathf.Max(0f, -swing));
            Pitch(leftLeg.Toe, 6f * effort * Mathf.Max(0f, -swing));
            Pitch(rightLeg.Toe, 6f * effort * Mathf.Max(0f, swing));
        }

        void Yaw(Transform bone, float angle)
        {
            if (bone != null) bone.rotation = Quaternion.AngleAxis(angle, transform.up) * bone.rotation;
        }

        void Pitch(Transform bone, float angle)
        {
            if (bone != null) bone.rotation = Quaternion.AngleAxis(angle, transform.right) * bone.rotation;
        }

        void LiftShoulder(Transform shoulder)
        {
            if (shoulder != null)
                shoulder.position += transform.up * ((.016f - .010f * recoveryPose) * breathingLift);
        }

        void TuckArm(Transform arm)
        {
            if (arm != null)
            {
                float side = Mathf.Sign(Vector3.Dot(arm.position - transform.position, transform.right));
                arm.rotation = Quaternion.AngleAxis(-side * squeezeWeight * .1f, transform.forward) * arm.rotation;
            }
        }

        void SetShape(int index, float value)
        {
            if (index >= 0) face.SetBlendShapeWeight(index, value);
        }

        void OnDisable()
        {
            leftInteraction = rightInteraction = default;
            RestorePose();
            wasGrounded = true;
            landingTime = 0;
            previousVelocity = acceleration = Vector3.zero;
            breathingLift = breathingEffort = recoveryPose = runLean = 0f;
            idleWeight = gestureTime = gestureBlend = gestureLiftState = gestureLiftVelocity = 0f;
            handGesture = HandGesture.None;
            traversal = default;
            startTime = steering = actionBlend = 0f;
            hardLanding = false;
            outOfBreath = false;
            leftLeg.Clear();
            rightLeg.Clear();
            squeezing = false;
            squeezeWeight = 0;
            SetShape(squeezeShape, 0);
            SetShape(blinkShape, 0);
            SetShape(leftLeg.KneeShape, 0f);
            SetShape(rightLeg.KneeShape, 0f);
            foreach (var finger in fingers)
            {
                SetShape(finger.FlexShape, 0f);
                finger.Joint.localRotation = finger.Rest;
            }
        }
    }
}
