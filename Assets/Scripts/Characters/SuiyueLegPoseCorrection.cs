using UnityEngine;

namespace RailwayRenaissance.Characters
{
    [DisallowMultipleComponent]
    public sealed class SuiyueLegPoseCorrection : MonoBehaviour
    {
        static readonly int RunState = Animator.StringToHash("Run");

        [SerializeField] SkinnedMeshRenderer body;
        readonly RaycastHit[] groundHits = new RaycastHit[12];
        Animator animator;
        Leg left;
        Leg right;
        Transform leftShoulder;
        Transform rightShoulder;

        struct Leg
        {
            public Transform Thigh, Shin, Foot, Toes;
            public int KneeShape;
            public Vector3 HeelLocal, BallLocal;
        }

        public float MaxSampledKneeFlexion { get; private set; }
        public int RunningContactsSampled { get; private set; }
        public float MaxRunningContactGap { get; private set; }
        public float RunIkWeight { get; private set; }
        Vector3 leftGround, rightGround;
        bool sampledLeft, sampledRight;

        public void Bind(SkinnedMeshRenderer renderer) => body = renderer;

        void Awake()
        {
            animator = GetComponent<Animator>();
            if (animator == null || !animator.isHuman || body == null || body.sharedMesh == null)
            {
                enabled = false;
                return;
            }
            left = BindLeg(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg,
                HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, "Knee_Flex_Left");
            right = BindLeg(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
                HumanBodyBones.RightFoot, HumanBodyBones.RightToes, "Knee_Flex_Right");
            leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        }

        Leg BindLeg(Animator anim, HumanBodyBones thigh, HumanBodyBones shin,
            HumanBodyBones foot, HumanBodyBones toes, string shape)
        {
            var leg = new Leg
            {
                Thigh = anim.GetBoneTransform(thigh),
                Shin = anim.GetBoneTransform(shin),
                Foot = anim.GetBoneTransform(foot),
                Toes = anim.GetBoneTransform(toes),
                KneeShape = body.sharedMesh.GetBlendShapeIndex(shape),
            };
            if (leg.Foot != null && leg.Toes != null)
            {
                var heel = leg.Foot.position - transform.forward * 0.019f;
                var ball = leg.Toes.position + transform.forward * 0.014f;
                var up = transform.up;
                heel -= up * Vector3.Dot(heel - transform.position, up);
                ball -= up * Vector3.Dot(ball - transform.position, up);
                leg.HeelLocal = leg.Foot.InverseTransformPoint(heel);
                leg.BallLocal = leg.Foot.InverseTransformPoint(ball);
            }
            return leg;
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0) return;
            sampledLeft = sampledRight = false;
            var state = animator.GetCurrentAnimatorStateInfo(layerIndex);
            bool running = state.shortNameHash == RunState;
            RunIkWeight = running ? 1f : 0f;
            if (animator.IsInTransition(layerIndex))
            {
                var next = animator.GetNextAnimatorStateInfo(layerIndex);
                bool enteringRun = next.shortNameHash == RunState;
                if (running != enteringRun)
                {
                    float blend = Mathf.SmoothStep(0f, 1f, animator.GetAnimatorTransitionInfo(layerIndex).normalizedTime);
                    RunIkWeight = running ? 1f - blend : blend;
                    if (enteringRun) state = next;
                }
            }
            if (RunIkWeight <= 0f)
            {
                animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
                animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
                animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
                animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
                return;
            }
            float phase = Mathf.Repeat(state.normalizedTime, 1f);
            sampledLeft = FitRunningFoot(left, AvatarIKGoal.LeftFoot, phase, 0.80f, out leftGround);
            sampledRight = FitRunningFoot(right, AvatarIKGoal.RightFoot, phase, 0.30f, out rightGround);
            float armSwing = Mathf.Cos((phase - 0.30f) * (2f * Mathf.PI));
            FitRunningArm(leftShoulder, AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow, armSwing);
            FitRunningArm(rightShoulder, AvatarIKGoal.RightHand, AvatarIKHint.RightElbow, -armSwing);
        }

        void FitRunningArm(Transform shoulder, AvatarIKGoal hand, AvatarIKHint elbow, float swing)
        {
            if (shoulder == null) return;
            var outward = transform.right * Mathf.Sign(Vector3.Dot(shoulder.position - transform.position, transform.right));
            var armDirection = (outward * 0.20f - transform.up + transform.forward * (0.55f * swing)).normalized;
            var elbowPosition = shoulder.position + armDirection * 0.26f;
            var handPosition = elbowPosition + transform.forward * 0.21f
                + transform.up * (0.06f + 0.045f * swing) - outward * 0.026f;
            animator.SetIKHintPositionWeight(elbow, 0.82f * RunIkWeight);
            animator.SetIKHintPosition(elbow, elbowPosition);
            animator.SetIKPositionWeight(hand, 0.86f * RunIkWeight);
            animator.SetIKPosition(hand, handPosition);
        }

        bool FitRunningFoot(Leg leg, AvatarIKGoal goal, float phase, float contactCenter, out Vector3 ground)
        {
            ground = default;
            if (leg.Foot == null || leg.Toes == null) return false;
            var up = transform.up;
            var footPosition = leg.Foot.position;
            var heel = leg.Foot.TransformPoint(leg.HeelLocal);
            var ball = leg.Foot.TransformPoint(leg.BallLocal);
            var sole = (ball - heel).normalized;
            var flat = Vector3.ProjectOnPlane(sole, up).normalized;
            if (flat.sqrMagnitude < 0.001f) flat = transform.forward;
            float pitch = Mathf.Asin(Mathf.Clamp(Vector3.Dot(sole, up), -1f, 1f)) * Mathf.Rad2Deg;
            float swingPitch = Mathf.Clamp(pitch, -32f, 26f);
            var axis = Vector3.Cross(flat, up).normalized;
            var swingSole = Quaternion.AngleAxis(swingPitch, axis) * flat;
            var swingDelta = Quaternion.FromToRotation(sole, swingSole);
            var swingRotation = swingDelta * animator.GetIKRotation(goal);
            float phaseDistance = Mathf.Abs(Mathf.DeltaAngle(phase * 360f, contactCenter * 360f)) / 360f;
            float contact = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.034f, 0.113f, phaseDistance));
            if (contact <= 0f || !TryGetGround(ball, up, out var hit))
            {
                animator.SetIKPositionWeight(goal, 0f);
                animator.SetIKRotationWeight(goal, RunIkWeight);
                animator.SetIKRotation(goal, swingRotation);
                return false;
            }

            var flatOnGround = Vector3.ProjectOnPlane(flat, hit.normal).normalized;
            var roll = Quaternion.FromToRotation(swingSole, flatOnGround);
            var contactRotation = roll * swingRotation;
            var delta = roll * swingDelta;
            var ballOnContact = footPosition + delta * (ball - footPosition);
            var landing = animator.GetIKPosition(goal) + hit.normal * Vector3.Dot(hit.point - ballOnContact, hit.normal);
            float contactWeight = contact * RunIkWeight;
            animator.SetIKPositionWeight(goal, contactWeight);
            animator.SetIKPosition(goal, landing);
            animator.SetIKRotationWeight(goal, RunIkWeight);
            animator.SetIKRotation(goal, Quaternion.Slerp(swingRotation, contactRotation, contact));
            ground = hit.point;
            return contactWeight > 0.90f;
        }

        bool TryGetGround(Vector3 ball, Vector3 up, out RaycastHit best)
        {
            best = default;
            float distance = 0.56f;
            int count = Physics.RaycastNonAlloc(ball + up * 0.15f, -up, groundHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.distance >= distance || hit.collider.transform.IsChildOf(transform) ||
                    Vector3.Dot(hit.normal, up) < 0.62f) continue;
                best = hit;
                distance = hit.distance;
            }
            return best.collider != null;
        }

        void LateUpdate()
        {
            UpdateKnee(left);
            UpdateKnee(right);
            if (sampledLeft) RecordContact(left, leftGround);
            if (sampledRight) RecordContact(right, rightGround);
        }

        void UpdateKnee(Leg leg)
        {
            if (leg.Thigh == null || leg.Shin == null || leg.Foot == null) return;
            float flex = Vector3.Angle(leg.Shin.position - leg.Thigh.position, leg.Foot.position - leg.Shin.position);
            MaxSampledKneeFlexion = Mathf.Max(MaxSampledKneeFlexion, flex);
            if (leg.KneeShape >= 0)
                body.SetBlendShapeWeight(leg.KneeShape, 100f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(60f, 110f, flex)));
        }

        void RecordContact(Leg leg, Vector3 ground)
        {
            float gap = Mathf.Abs(Vector3.Dot(leg.Foot.TransformPoint(leg.BallLocal) - ground, transform.up));
            MaxRunningContactGap = Mathf.Max(MaxRunningContactGap, gap);
            RunningContactsSampled++;
        }
    }
}
