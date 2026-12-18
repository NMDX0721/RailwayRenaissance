using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.Characters;
using UnityEngine;
using UnityEngine.InputSystem;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.World
{
    // Third-person Tuanzi. The FBX only brings a walk and a run, so everything else is laid on top of them here, tuned from
    // MouseMotionLibrary: standing up out of a frozen stride, sniffing, looking about and washing its face when idle, leaning and
    // looking into turns, a crouch-and-spring hop and a paws-first scramble instead of the human vault and climb.
    // Present() advances all timing; ApplyPose() only reads it, so the editor review may call it more than once a frame.
    public sealed class CorridorMouseAvatar : MonoBehaviour
    {
        public const float WalkSpeed = .45f, RunSpeed = .90f;
        public const float TraversalScale = .17f;
        public Animation rig;
        public string walking, running;
        [SerializeField] MouseMotionLibrary motionLibrary;
        public MouseMotionLibrary Motions => motionLibrary != null ? motionLibrary : MouseMotionLibrary.Shared;

        struct Limb
        {
            public Transform upper, lower, end;
            public void Aim(Vector3 target, Vector3 pole, float weight)
            {
                if (weight <= .0001f) return;
                CorridorProtagonist.SolveLimb(upper, lower, end, Vector3.Lerp(end.position, target, Mathf.Clamp01(weight)), pole);
            }
        }

        Transform[] joints;
        Quaternion[] animatedRotations;
        Transform hips, spine, chest, neck, head;
        Limb leftArm, rightArm, leftLeg, rightLeg;
        Vector3 footRest;                       // right foot at bind, in root space; the left mirrors x
        float legLength = .1f;
        float walkNatural = WalkSpeed, runNatural = RunSpeed;   // ground speed each clip covers at playback 1
        bool posed, grounded = true, runGait;
        float landingCompression, vertical, speed, progress;
        string activeClip;
        WorldTraversal traversal;

        // timing, advanced in Present
        float clock, breath, idleWeight, airWeight, lastYaw, yawRate, lean, headYaw, headPitch;
        float nextSniff, sniffLeft, nextLook, lookYaw, lookPitch, groomLeft;
        bool yawKnown;

        void Awake()
        {
            var bones = rig.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("mixamorig:"))
                .ToDictionary(t => t.name.Substring("mixamorig:".Length));
            hips = bones["Hips"];
            spine = bones["Spine"];
            chest = bones.TryGetValue("Spine2", out var s2) ? s2 : null;
            neck = bones.TryGetValue("Neck", out var n) ? n : null;
            head = bones.TryGetValue("Head", out var h) ? h : null;
            Limb Chain(string side, string upper, string lower, string end) => new()
            {
                upper = bones[side + upper], lower = bones[side + lower], end = bones[side + end]
            };
            leftArm = Chain("Left", "Arm", "ForeArm", "Hand");
            rightArm = Chain("Right", "Arm", "ForeArm", "Hand");
            leftLeg = Chain("Left", "UpLeg", "Leg", "Foot");
            rightLeg = Chain("Right", "UpLeg", "Leg", "Foot");
            joints = new[] { hips, spine, chest, neck, head, leftArm.upper, leftArm.lower, rightArm.upper, rightArm.lower,
                leftLeg.upper, leftLeg.lower, rightLeg.upper, rightLeg.lower }.Where(t => t != null).Distinct().ToArray();
            animatedRotations = new Quaternion[joints.Length];

            // the bind pose stands straight-legged: where the feet sit and how long the legs are
            footRest = transform.InverseTransformPoint(rightLeg.end.position);
            footRest.x = Mathf.Abs(footRest.x);
            legLength = Vector3.Distance(rightLeg.upper.position, rightLeg.lower.position) +
                Vector3.Distance(rightLeg.lower.position, rightLeg.end.position);
            MeasureGaits();
            var lib = Motions;
            nextSniff = Random.Range(lib.sniffGap.x, lib.sniffGap.y);
            nextLook = Random.Range(lib.lookGap.x, lib.lookGap.y);
        }

        // How far one loop of each clip carries the body, read from the feet: a foot on the ground drifts back under the hips
        // at the walking speed, so its travel divided by the time it spends drifting back is that speed.
        void MeasureGaits()
        {
            var all = rig.GetComponentsInChildren<Transform>(true);
            var keptPos = all.Select(t => t.localPosition).ToArray();
            var keptRot = all.Select(t => t.localRotation).ToArray();
            try
            {
                walkNatural = Natural(walking, WalkSpeed);
                runNatural = Natural(running, RunSpeed);
            }
            finally
            {
                for (int i = 0; i < all.Length; i++) all[i].SetLocalPositionAndRotation(keptPos[i], keptRot[i]);
            }

            float Natural(string clipName, float fallback)
            {
                var clip = string.IsNullOrEmpty(clipName) || rig[clipName] == null ? null : rig[clipName].clip;
                if (clip == null || clip.length < .05f) return fallback;
                const int samples = 40;
                var along = new List<float>(samples);
                for (int i = 0; i < samples; i++)
                {
                    clip.SampleAnimation(rig.gameObject, clip.length * i / samples);
                    along.Add(Vector3.Dot(rightLeg.end.position - hips.position, transform.forward));
                }
                float range = along.Max() - along.Min();
                int back = 0;
                for (int i = 0; i < samples; i++) if (along[(i + 1) % samples] < along[i]) back++;
                float stance = Mathf.Clamp((float)back / samples, .3f, .75f);
                float natural = range / (stance * clip.length);
                return natural > .02f && natural < 10f ? natural : fallback;
            }
        }

        // A visual preference for this third-person instance only. No save, actor id,
        // first-person paws, dimensions or interaction rules are changed.
        MouseCrewSkin crew;
        public MouseCrewSkin AlternateSkin => crew && crew.isActiveAndEnabled ? crew : null;
        public MouseCrewLook Appearance => crew ? crew.appearance : MouseCrewLook.Tuanzi;
        public float? AlternateThirdPersonPivot => crew ? crew.CrownHeight * .92f + crew.VisualFloorOffset : (float?)null;

        public bool TrySelectAppearance(MouseCrewLook next)
        {
            if (Appearance == next) return true;
            MouseCrewSkin replacement = null;
            if (next != MouseCrewLook.Tuanzi)
            {
                var asset = Resources.Load<GameObject>("World/MouseCrew/" + next);
                var prefab = asset ? asset.GetComponent<MouseCrewSkin>() : null;
                if (!prefab || prefab.appearance != next) return false;
                replacement = Instantiate(prefab, transform, false);
                replacement.Bind();
            }
            RestorePose();
            if (crew)
            {
                crew.gameObject.SetActive(false);
                Destroy(crew.gameObject);
            }
            crew = replacement;
            transform.localScale = Vector3.one;
            if (crew) crew.AlignVisualFloor(transform.position);
            rig.gameObject.SetActive(crew == null);
            activeClip = null;
            landingCompression = 0f;
            yawKnown = false;
            return true;
        }

        void Update()
        {
            RestorePose();
            var kb = Keyboard.current;
            if (kb == null || InteractPanel.ModalShown || traversal.Kind != WorldTraversalKind.None) return;
            // This component is active only on foot outdoors, never at the cab light controls.
            int direction = kb.rightBracketKey.wasPressedThisFrame ? 1 : kb.leftBracketKey.wasPressedThisFrame ? -1 : 0;
            if (direction != 0)
            {
                const int count = (int)MouseCrewLook.Doubao + 1;
                TrySelectAppearance((MouseCrewLook)(((int)Appearance + direction + count) % count));
            }
        }

        void OnDisable()
        {
            if (crew) crew.ResetMotion();
            RestorePose();
            grounded = true;
            landingCompression = 0f;
            traversal = default;
            yawKnown = false;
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
            if (crew)
            {
                traversal = action;
                crew.AlignVisualFloor(transform.position);
                crew.Present(speed, onGround, verticalSpeed, dt, action, progress);
                return;
            }
            var lib = Motions;
            this.speed = speed;
            vertical = verticalSpeed;
            traversal = action;
            this.progress = progress;
            runGait = speed > (runGait ? .56f : .64f);
            string clip = runGait ? running : walking;
            if (activeClip != clip || !rig.isPlaying)
            {
                float cycle = activeClip != null ? Mathf.Repeat(rig[activeClip].normalizedTime, 1f) : 0f;
                rig.CrossFade(clip, lib.gaitBlendSeconds);
                rig[clip].normalizedTime = cycle;
                activeClip = clip;
            }

            // Playback follows ground speed through the clip's own stride, so the planted foot stays put. Stopping, leaving the
            // ground or starting a hop only freezes the stride where it is; the standing / air / traversal poses blend over it.
            var state = rig[clip];
            bool freeGround = onGround && action.Kind == WorldTraversalKind.None;
            bool moving = freeGround && speed >= .04f;
            float natural = (runGait ? runNatural : walkNatural) * lib.strideScale;
            state.speed = moving ? Mathf.Clamp(speed / natural, lib.minPlayback, lib.maxPlayback) : 0f;

            if (dt > 0f)
            {
                clock += dt;
                idleWeight = Mathf.MoveTowards(idleWeight, freeGround && !moving ? 1f : 0f, dt / lib.settleSeconds);
                airWeight = Mathf.MoveTowards(airWeight, !onGround && action.Kind == WorldTraversalKind.None ? 1f : 0f, dt / lib.airBlendSeconds);
                landingCompression = Mathf.MoveTowards(landingCompression, 0f, dt * lib.landingRecover);
                if (onGround && !grounded) landingCompression = lib.landingSquash;
                grounded = onGround;
                breath += dt * lib.breathRate;
                Turning(lib, dt, freeGround);
                Idling(lib, dt);
            }

            float height = 1f + Mathf.Sin(breath) * lib.breathDepth * idleWeight - (freeGround ? landingCompression : 0f) +
                .025f * airWeight;
            if (action.Kind != WorldTraversalKind.None)
                height -= .07f * lib.SampleTraversal(action.Kind == WorldTraversalKind.Climb, progress).Crouch;
            float width = 1f / Mathf.Sqrt(height);
            transform.localScale = new Vector3(width, height, width);
        }

        void Turning(MouseMotionLibrary lib, float dt, bool freeGround)
        {
            float yaw = transform.eulerAngles.y;
            float delta = yawKnown ? Mathf.DeltaAngle(lastYaw, yaw) : 0f;
            if (Mathf.Abs(delta) > 90f) delta = 0f;                 // a placement, not a turn
            lastYaw = yaw;
            yawKnown = true;
            float ease = 1f - Mathf.Exp(-10f * dt);
            yawRate = Mathf.Lerp(yawRate, delta / dt, ease);
            float pace = freeGround ? Mathf.Clamp01(speed / RunSpeed) : 0f;
            lean = Mathf.Lerp(lean, Mathf.Clamp(yawRate * lib.turnLeanPerDegree, -lib.turnLean, lib.turnLean) * pace, ease);
        }

        void Idling(MouseMotionLibrary lib, float dt)
        {
            bool idle = idleWeight > .6f;
            sniffLeft = Mathf.Max(0f, sniffLeft - dt);
            groomLeft = Mathf.Max(0f, groomLeft - dt);
            if (!idle)
            {
                sniffLeft = groomLeft = 0f;
                lookYaw = lookPitch = 0f;
                nextSniff = Mathf.Max(nextSniff, clock + lib.sniffGap.x * .5f);
                nextLook = Mathf.Max(nextLook, clock + lib.lookGap.x * .5f);
            }
            else
            {
                if (clock >= nextSniff && groomLeft <= 0f)
                {
                    sniffLeft = lib.sniffSeconds;
                    nextSniff = clock + lib.sniffSeconds + Random.Range(lib.sniffGap.x, lib.sniffGap.y);
                }
                if (clock >= nextLook)
                {
                    if (Random.value < lib.groomChance)
                    {
                        groomLeft = lib.groomSeconds;
                        sniffLeft = 0f;
                        lookYaw = 0f;
                        lookPitch = 0f;
                    }
                    else
                    {
                        lookYaw = Random.Range(-lib.lookYaw, lib.lookYaw);
                        lookPitch = Random.Range(-lib.lookPitch, lib.lookPitch * .5f);
                    }
                    nextLook = clock + Mathf.Max(groomLeft, 0f) + Random.Range(lib.lookGap.x, lib.lookGap.y);
                }
            }
            float lead = Mathf.Clamp(yawRate * lib.headLeadPerDegree, -lib.headLead, lib.headLead);
            float ease = 1f - Mathf.Exp(-6f * dt);
            headYaw = Mathf.Lerp(headYaw, lookYaw * idleWeight + lead * (1f - idleWeight), ease);
            headPitch = Mathf.Lerp(headPitch, lookPitch * idleWeight, ease);
        }

        void LateUpdate() => ApplyPose();

        // Also called after explicit Animation.Sample by the editor frame review.
        public void ApplyPose()
        {
            if (crew) return;
            RestorePose();
            for (int i = 0; i < joints.Length; i++) animatedRotations[i] = joints[i].localRotation;
            posed = true;
            var lib = Motions;
            if (traversal.Kind != WorldTraversalKind.None)
            {
                Traverse(lib);
                return;
            }

            Vector3 forward = transform.forward, side = transform.right, up = transform.up;
            float run = Mathf.InverseLerp(WalkSpeed, RunSpeed, speed) * lib.runLean;
            float fall = Mathf.InverseLerp(.25f, -1.5f, vertical);

            // body first: the limbs below are solved from where the shoulders and hips end up
            Pitch(spine, run * (1f - idleWeight) * (1f - airWeight) + landingCompression * 70f + Mathf.Lerp(12f, -5f, fall) * airWeight);
            Roll(hips, lean * .55f);
            Roll(spine, lean * .45f);
            float groom = groomLeft > 0f ? Mathf.Sin(Mathf.PI * (1f - groomLeft / lib.groomSeconds)) : 0f;
            float sniff = sniffLeft > 0f
                ? Mathf.Sin(Mathf.PI * (1f - sniffLeft / lib.sniffSeconds)) * Mathf.Sin(clock * lib.sniffRate * 2f * Mathf.PI) * lib.sniffNod
                : 0f;
            Look(headYaw, headPitch + sniff * idleWeight + groom * 14f * idleWeight);

            if (airWeight > 0f)
            {
                float tuck = Mathf.Lerp(.9f, .38f, fall) * airWeight;
                leftArm.Aim(leftArm.end.position + forward * .04f + up * .045f, -side, .85f * airWeight);
                rightArm.Aim(rightArm.end.position + forward * .031f + up * .035f, side, .85f * airWeight);
                leftLeg.Aim(leftLeg.end.position + forward * .035f + up * .045f, forward, tuck);
                rightLeg.Aim(rightLeg.end.position - forward * .02f + up * .038f, forward, tuck);
            }

            if (idleWeight > 0f)
            {
                // feet drawn together under the body, paws held up in front of the chest (or rubbing the face)
                float bob = Mathf.Sin(breath) * lib.breathDepth * .25f;
                for (int s = -1; s <= 1; s += 2)
                {
                    var leg = s < 0 ? leftLeg : rightLeg;
                    var arm = s < 0 ? leftArm : rightArm;
                    Vector3 foot = transform.TransformPoint(new Vector3(s * lib.stanceWidth, footRest.y, .004f));
                    leg.Aim(foot, forward + side * s * .2f, idleWeight);
                    Vector3 rest = new Vector3(s * lib.pawsAtChest.x, lib.pawsAtChest.y + bob, lib.pawsAtChest.z);
                    Vector3 face = new Vector3(s * lib.pawsAtFace.x, lib.pawsAtFace.y, lib.pawsAtFace.z);
                    float rub = clock * 2f * Mathf.PI * 4.5f + (s < 0 ? Mathf.PI : 0f);
                    face += new Vector3(Mathf.Cos(rub) * .004f, Mathf.Sin(rub) * .006f, 0f);
                    Vector3 paw = transform.TransformPoint(Vector3.Lerp(rest, face, groom));
                    arm.Aim(paw, -up - forward * .4f + side * s * .6f, idleWeight * .9f);
                }
            }
        }

        // The hop (vault) and the scramble (climb). The feet path still comes from WorldTraversal; this is the body over it.
        void Traverse(MouseMotionLibrary lib)
        {
            Vector3 forward = transform.forward, side = transform.right, up = transform.up;
            bool climb = traversal.Kind == WorldTraversalKind.Climb;
            var pose = lib.SampleTraversal(climb, progress);
            Pitch(hips, pose.BodyPitch * .45f);
            Pitch(spine, pose.BodyPitch * .55f);
            Look(0f, pose.HeadPitch);

            float rise = Mathf.Max(.01f, traversal.Edge.y - traversal.Start.y);
            Vector3 ledge = traversal.Edge - forward * .006f + up * .004f;
            Vector3 landing = traversal.End + forward * .035f + up * .01f;
            float stance = lib.stanceWidth;
            for (int s = -1; s <= 1; s += 2)
            {
                var arm = s < 0 ? leftArm : rightArm;
                var leg = s < 0 ? leftLeg : rightLeg;

                // forepaws: up onto the ledge, or out ahead to meet the ground on the way down
                float fore = Mathf.Max(pose.ForeReach, pose.ForeLand);
                if (fore > 0f)
                {
                    Vector3 paw = pose.ForeReach >= pose.ForeLand ? ledge + side * (s * .03f) : landing + side * (s * .025f);
                    arm.Aim(paw, side * s - up, fore);
                }

                // hind feet: kept planted through the crouch, scrabbling at the face, then drawn up (under the body in a hop,
                // onto the top in a scramble)
                Vector3 sum = Vector3.zero;
                float total = 0f, strongest = 0f;
                void Add(Vector3 at, float w)
                {
                    if (w <= 0f) return;
                    sum += at * w;
                    total += w;
                    strongest = Mathf.Max(strongest, w);
                }
                Add(transform.position + side * (s * stance) + up * footRest.y, pose.HindPlant);
                if (pose.HindPedal > 0f)
                {
                    float kick = Mathf.Sin(progress * 6f * Mathf.PI + (s < 0 ? 0f : Mathf.PI));
                    Add(traversal.Edge - forward * (.004f + .012f * Mathf.Max(0f, -kick)) - up * (rise * (.38f + .22f * kick)) +
                        side * (s * stance), pose.HindPedal);
                }
                Vector3 tucked = climb
                    ? traversal.End + side * (s * stance) + up * footRest.y
                    : hips.position - up * (legLength * .5f) + forward * .02f + side * (s * stance);
                Add(tucked, pose.HindTuck);
                if (total > 0f) leg.Aim(sum / total, forward + up * pose.HindTuck * .5f, strongest);
            }
        }

        void Look(float yaw, float pitch)
        {
            if (neck != null)
            {
                Yaw(neck, yaw * .4f);
                Pitch(neck, pitch * .35f);
            }
            if (head != null)
            {
                Yaw(head, yaw * (neck != null ? .6f : 1f));
                Pitch(head, pitch * (neck != null ? .65f : 1f));
            }
        }

        void Pitch(Transform bone, float degrees) =>
            bone.rotation = Quaternion.AngleAxis(degrees, transform.right) * bone.rotation;

        void Roll(Transform bone, float degrees) =>
            bone.rotation = Quaternion.AngleAxis(degrees, transform.forward) * bone.rotation;

        void Yaw(Transform bone, float degrees) =>
            bone.rotation = Quaternion.AngleAxis(degrees, transform.up) * bone.rotation;
    }
}
