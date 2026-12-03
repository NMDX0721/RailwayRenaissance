using System.Linq;
using UnityEngine;

namespace RailwayRenaissance.World
{
    public sealed class CorridorMouseAvatar : MonoBehaviour
    {
        public const float WalkSpeed = .45f, RunSpeed = .90f;
        public const float TraversalScale = .17f;
        public Animation rig;
        public string walking, running;

        struct Limb
        {
            public Transform upper, lower, end;
            public void Aim(Vector3 target, Vector3 pole, float weight) =>
                CorridorProtagonist.SolveLimb(upper, lower, end, Vector3.Lerp(end.position, target, weight), pole);
        }

        Transform[] joints;
        Quaternion[] animatedRotations;
        Transform hips, spine;
        Limb leftArm, rightArm, leftLeg, rightLeg;
        bool posed, grounded = true, runGait;
        float phase, landingCompression, vertical, speed, progress;
        string activeClip;
        WorldTraversal traversal;

        void Awake()
        {
            var bones = rig.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("mixamorig:"))
                .ToDictionary(t => t.name.Substring("mixamorig:".Length));
            hips = bones["Hips"];
            spine = bones["Spine"];
            Limb Chain(string side, string upper, string lower, string end) => new()
            {
                upper = bones[side + upper], lower = bones[side + lower], end = bones[side + end]
            };
            leftArm = Chain("Left", "Arm", "ForeArm", "Hand");
            rightArm = Chain("Right", "Arm", "ForeArm", "Hand");
            leftLeg = Chain("Left", "UpLeg", "Leg", "Foot");
            rightLeg = Chain("Right", "UpLeg", "Leg", "Foot");
            joints = new[] { hips, spine, leftArm.upper, leftArm.lower, rightArm.upper, rightArm.lower,
                leftLeg.upper, leftLeg.lower, rightLeg.upper, rightLeg.lower };
            animatedRotations = new Quaternion[joints.Length];
        }

        void Update() => RestorePose();

        void OnDisable()
        {
            RestorePose();
            grounded = true;
            landingCompression = 0f;
            traversal = default;
            transform.localScale = Vector3.one;
        }

        public void RestorePose()
        {
            if (!posed) return;
            for (int i = 0; i < joints.Length; i++) joints[i].localRotation = animatedRotations[i];
            posed = false;
        }

        public void Present(float speed, bool onGround, float verticalSpeed, float dt, WorldTraversal action, float progress)
        {
            this.speed = speed;
            vertical = verticalSpeed;
            traversal = action;
            this.progress = progress;
            runGait = speed > (runGait ? .56f : .64f);
            string clip = runGait ? running : walking;
            if (activeClip != clip || !rig.isPlaying)
            {
                float cycle = activeClip != null ? Mathf.Repeat(rig[activeClip].normalizedTime, 1f) : 0f;
                rig.CrossFade(clip, .12f);
                rig[clip].normalizedTime = cycle;
                activeClip = clip;
            }

            var state = rig[clip];
            bool freeGround = onGround && action.Kind == WorldTraversalKind.None;
            state.speed = freeGround ? Mathf.Clamp(speed / (runGait ? RunSpeed : WalkSpeed), 0f, 1.5f) : 0f;
            if (action.Kind != WorldTraversalKind.None || !onGround || speed < .04f) state.normalizedTime = 0f;

            phase += dt * 2.4f;
            float lift = freeGround && speed < .04f ? Mathf.Sin(phase) * .008f : 0f;
            if (dt > 0f)
            {
                landingCompression = Mathf.MoveTowards(landingCompression, 0f, dt * .45f);
                if (onGround && !grounded) landingCompression = .065f;
                grounded = onGround;
            }
            float height = 1f + lift + (freeGround ? -landingCompression : action.Kind == WorldTraversalKind.None ? .025f : 0f);
            float width = 1f / Mathf.Sqrt(height);
            transform.localScale = new Vector3(width, height, width);
        }

        void LateUpdate() => ApplyPose();

        // Also called after explicit Animation.Sample by the editor frame review.
        public void ApplyPose()
        {
            RestorePose();
            for (int i = 0; i < joints.Length; i++) animatedRotations[i] = joints[i].localRotation;
            posed = true;
            Vector3 forward = transform.forward, side = transform.right;
            if (traversal.Kind != WorldTraversalKind.None)
            {
                var pose = WorldCharacterMotionLibrary.Shared.SampleTraversal(traversal.Kind, progress);
                bool climb = traversal.Kind == WorldTraversalKind.Climb;
                Pitch(hips, pose.HipPitch * .48f);
                Pitch(spine, pose.SpinePitch * .52f);
                Vector3 ledge = traversal.Edge - forward * .006f;
                float support = climb
                    ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.06f, .29f, progress)) *
                      (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.52f, .73f, progress)))
                    : 0f;
                leftArm.Aim(ledge - side * .042f, -side - transform.up, Mathf.Max(pose.LeftHand, support));
                rightArm.Aim(ledge + side * .042f, side - transform.up, Mathf.Max(pose.RightHand, support));
                Vector3 foothold = climb ? traversal.End : transform.position + forward * .04f;
                float footLift = climb ? .017f : .047f;
                leftLeg.Aim(foothold - side * .028f + transform.up * footLift, forward, pose.LeadLeg);
                rightLeg.Aim(foothold + side * .028f + transform.up * footLift, forward, pose.TrailLeg);
            }
            else if (!grounded)
            {
                float fall = Mathf.InverseLerp(.25f, -1.5f, vertical);
                float tuck = Mathf.Lerp(.9f, .38f, fall);
                Pitch(spine, Mathf.Lerp(12f, -5f, fall));
                leftArm.Aim(leftArm.end.position + forward * .04f + transform.up * .045f, -side, .85f);
                rightArm.Aim(rightArm.end.position + forward * .031f + transform.up * .035f, side, .85f);
                leftLeg.Aim(leftLeg.end.position + forward * .035f + transform.up * .045f, forward, tuck);
                rightLeg.Aim(rightLeg.end.position - forward * .02f + transform.up * .038f, forward, tuck);
            }
            else
            {
                Pitch(spine, Mathf.InverseLerp(WalkSpeed, RunSpeed, speed) * 12f + landingCompression * 70f);
            }
        }

        void Pitch(Transform bone, float degrees) =>
            bone.rotation = Quaternion.AngleAxis(degrees, transform.right) * bone.rotation;
    }
}
