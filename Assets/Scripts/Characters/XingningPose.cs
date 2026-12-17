using UnityEngine;

namespace RailwayRenaissance.Characters
{
    // Apply after humanoid retargeting, before hair samples the head.
    [DefaultExecutionOrder(-80), RequireComponent(typeof(Animator))]
    public sealed class XingningPose : MonoBehaviour
    {
        static readonly int Idle = Animator.StringToHash("Idle");
        static readonly int Look = Animator.StringToHash("Idle_LookAround");
        static readonly int Inspect = Animator.StringToHash("Inspect");
        static readonly int Walk = Animator.StringToHash("Walk");
        static readonly int Run = Animator.StringToHash("Run");
        Animator actor;
        XingningFace face;
        public float ExpressionRoll { get; private set; }
        Quaternion filteredGaze;
        Vector3 filteredNeck;
        bool following;
        void OnDisable() => following = false;
        Transform chest, neck, head, left, right, leftElbow, rightElbow, leftHand, rightHand;
        Transform leftShoulder, rightShoulder;

        void Start()
        {
            actor = GetComponent<Animator>();
            face = GetComponent<XingningFace>();
            Transform Bone(HumanBodyBones id) => actor.GetBoneTransform(id);
            chest = Bone(HumanBodyBones.Chest);
            neck = Bone(HumanBodyBones.Neck);
            head = Bone(HumanBodyBones.Head);
            leftShoulder = Bone(HumanBodyBones.LeftShoulder);
            rightShoulder = Bone(HumanBodyBones.RightShoulder);
            left = Bone(HumanBodyBones.LeftUpperArm);
            right = Bone(HumanBodyBones.RightUpperArm);
            leftElbow = Bone(HumanBodyBones.LeftLowerArm);
            rightElbow = Bone(HumanBodyBones.RightLowerArm);
            leftHand = Bone(HumanBodyBones.LeftHand);
            rightHand = Bone(HumanBodyBones.RightHand);
        }

        static Vector3 Weights(int id)
        {
            if (id == Idle || id == Look) return Vector3.right;
            if (id == Walk) return Vector3.up;
            return id == Run ? Vector3.forward : Vector3.zero;
        }

        void LateUpdate()
        {
            if (!actor.isActiveAndEnabled || !actor.isInitialized || !neck || !head) return;
            var w = Weights(actor.GetCurrentAnimatorStateInfo(0).shortNameHash);
            if (actor.IsInTransition(0))
                w = Vector3.Lerp(w, Weights(actor.GetNextAnimatorStateInfo(0).shortNameHash),
                    actor.GetAnimatorTransitionInfo(0).normalizedTime);
            // Ease the backward arch without pitching the character's gaze.
            if (chest && (w.x + w.y > 0))
            {
                var original = head.rotation;
                chest.rotation = Quaternion.AngleAxis(3f*w.x + 2f*w.y,transform.right)*chest.rotation;
                head.rotation = original;
            }
            if (w.x > 0)
            {
                Relax(left,leftElbow,leftHand,-1,w.x);
                Relax(right,rightElbow,rightHand,1,w.x);
            }
            if (w.z > 0)
            {
                LimitBackSwing(left,leftElbow,w.z);
                LimitBackSwing(right,rightElbow,w.z);
            }
            float gait = w.y + w.z;
            float idleWeight = actor.GetCurrentAnimatorStateInfo(0).shortNameHash==Idle ? 1f : 0f;
            if (actor.IsInTransition(0))
                idleWeight = Mathf.Lerp(idleWeight,actor.GetNextAnimatorStateInfo(0).shortNameHash==Idle ? 1f : 0f,
                    actor.GetAnimatorTransitionInfo(0).normalizedTime);
            if (idleWeight>0)
            {
                var idle = Quaternion.Inverse(transform.rotation)*head.rotation;
                var upright = Quaternion.Euler(2.1f,idle.eulerAngles.y,3f);
                head.rotation = transform.rotation*Quaternion.Slerp(idle,upright,.38f*idleWeight);
            }
            if (face && chest)
            {
                var mood = face.Gesture;
                // Preserve the reach of authored actions. The collar and head
                // share a small pitch, without changing the default roll.
                // Inspect already tips the head back to sight along the part.
                // Additional rotation compresses the inside of the bob.
                float inspecting = actor.GetCurrentAnimatorStateInfo(0).shortNameHash==Inspect ? 1f : 0f;
                if (actor.IsInTransition(0))
                    inspecting = Mathf.Lerp(inspecting,actor.GetNextAnimatorStateInfo(0).shortNameHash==Inspect ? 1f : 0f,
                        actor.GetAnimatorTransitionInfo(0).normalizedTime);
                float amount = (1-.84f*gait)*(1-inspecting);
                // Roll around the character's forward axis, sharing the arc
                // with the neck. Keep authored turns and running nearly level.
                // In the front portrait, negative roll puts the crown on
                // screen left, towards the hand raised for inspection.
                float tilt = -4.6f*mood.x-7.4f*mood.y-2.7f*mood.w;
                ExpressionRoll = tilt*(idleWeight+.28f*(1-idleWeight))*amount;
                neck.rotation = Quaternion.AngleAxis(ExpressionRoll*.35f,transform.forward)*neck.rotation;
                head.rotation = Quaternion.AngleAxis(ExpressionRoll*.65f,transform.forward)*head.rotation;
                float pitch = 3.1f*mood.x+4.6f*mood.y+2.3f*mood.z+1.7f*mood.w;
                chest.rotation = Quaternion.AngleAxis(amount*pitch,transform.right)*chest.rotation;
                head.rotation = Quaternion.AngleAxis(amount*(-5.4f*mood.x-2.8f*mood.y+1.5f*mood.w),
                    transform.right)*head.rotation;
                if (idleWeight>0)
                {
                    float shrug = (2*mood.x+3*mood.w)*idleWeight;
                    if (leftShoulder && rightShoulder)
                    {
                        leftShoulder.rotation = Quaternion.AngleAxis(-shrug,transform.forward)*leftShoulder.rotation;
                        rightShoulder.rotation = Quaternion.AngleAxis(shrug,transform.forward)*rightShoulder.rotation;
                    }
                    float spread = 2*mood.x+2*mood.y-1.5f*mood.w;
                    float reach = 101*mood.x+14*mood.y+8*mood.w;
                    left.rotation = Quaternion.AngleAxis(-spread*idleWeight,transform.forward)*left.rotation;
                    right.rotation = Quaternion.AngleAxis(spread*idleWeight,transform.forward)*right.rotation;
                    leftElbow.rotation = Quaternion.AngleAxis(-reach*idleWeight,transform.right)*leftElbow.rotation;
                    // Let the bent arm lead the question. Flex towards the
                    // viewer before lifting so the wrist clears the torso.
                    float lift = 35*mood.x+86*mood.y+7*mood.w;
                    rightElbow.rotation = Quaternion.AngleAxis(-lift*idleWeight,transform.right)*rightElbow.rotation;
                    rightHand.rotation = Quaternion.AngleAxis(14*mood.y*idleWeight,transform.right)*rightHand.rotation;
                }
            }
            if (gait <= .001f) { following = false; return; }

            // Filter the retargeted pose in character space, so actual steering
            // stays immediate. Share pitch with the neck and keep full yaw.
            var gaze = Quaternion.Inverse(transform.rotation)*head.rotation;
            var axis = transform.InverseTransformDirection(head.position-neck.position).normalized;
            float run = w.z/gait;
            float dt = Time.deltaTime;
            if (!following || dt>.1f || Quaternion.Angle(filteredGaze,gaze)>40f)
            {
                filteredGaze = gaze;
                filteredNeck = axis;
                following = true;
            }
            filteredGaze = Quaternion.Slerp(filteredGaze,gaze,1-Mathf.Exp(-13f*dt));
            filteredNeck = Vector3.Slerp(filteredNeck,axis,1-Mathf.Exp(-16f*dt));
            var neutral = new Vector3(.055f,1,.215f+.086f*run).normalized;
            var target = Vector3.Slerp(filteredNeck,neutral,.54f);
            RotateTowards(neck,head,transform.TransformDirection(target),gait);
            var yaw = Vector3.ProjectOnPlane(filteredGaze*Vector3.forward,Vector3.up);
            if (yaw.sqrMagnitude < .001f) yaw = Vector3.forward;
            var level = Quaternion.LookRotation(yaw)*Quaternion.Euler(2.1f-2.6f*run,0,3f);
            var stable = Quaternion.Slerp(filteredGaze,level,Mathf.Lerp(.65f,.49f,run));
            head.rotation = transform.rotation * Quaternion.Slerp(gaze,stable,gait);
        }

        void LimitBackSwing(Transform arm, Transform elbow, float weight)
        {
            var d = transform.InverseTransformDirection(elbow.position-arm.position);
            float swing = Mathf.Atan2(-d.z,-d.y)*Mathf.Rad2Deg;
            if (swing > 40f)
                arm.rotation = Quaternion.AngleAxis((40f-swing)*.74f*weight,transform.right)*arm.rotation;
        }

        void Relax(Transform arm, Transform elbow, Transform wrist, float side, float weight)
        {
            // Stagger the elbows slightly and leave space for the hips.
            RotateTowards(arm,elbow,transform.TransformDirection(side*.19f,-1,-.09f+side*.048f),.78f*weight);
            RotateTowards(elbow,wrist,transform.TransformDirection(side*(side < 0 ? .198f : .14f),-1,.30f+side*.06f),.87f*weight);
        }

        static void RotateTowards(Transform joint, Transform child, Vector3 direction, float weight)
        {
            var delta = Quaternion.FromToRotation(child.position-joint.position,direction);
            joint.rotation = Quaternion.Slerp(Quaternion.identity,delta,weight)*joint.rotation;
        }
    }
}
