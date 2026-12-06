using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    /// <summary>
    /// Lightweight damped Verlet spring solver for secondary hair & ribbon bone chains
    /// (Hair_Back_L/C/R, Hair_Front_L/R, Ribbon_Back_L/R) with head/chest sphere collision.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterSpringBone : MonoBehaviour
    {
        [Serializable]
        public sealed class SpringChain
        {
            public string name;
            public Transform[] bones;
            [Range(0.05f, 1.0f)] public float stiffness = 0.28f;
            [Range(0.01f, 0.99f)] public float drag = 0.35f;
            public float gravity = 0.35f;
            public float gravitySagMeters;
            public float radius = 0.045f;
        }

        [Serializable]
        public sealed class BreastSpring
        {
            public string name;
            public Transform bone;
            public float stiffness = 185f;
            public float damping = 13.5f;
            public float inertiaScale = 1.15f;
            public float gravitySag = 0.0035f;
            public float maxAngleDeg = 13f;
            public float maxLocalOffset = 0.009f;
            public float maxWorldOffset;
            public float accelerationResponse;
            public bool facesBackward;

            [NonSerialized] public Vector3 restLocalPos;
            [NonSerialized] public Quaternion restLocalRot;
            [NonSerialized] public Vector3 restLocalAim;
            [NonSerialized] public Vector3 prevRootPos;
            [NonSerialized] public Vector3 prevRootVel;
            [NonSerialized] public Vector3 filteredAccel;
            [NonSerialized] public Vector3 dispWS;
            [NonSerialized] public Vector3 velWS;
        }

        [SerializeField] List<SpringChain> chains = new List<SpringChain>();
        [SerializeField] List<BreastSpring> breasts = new List<BreastSpring>();
        [SerializeField] Transform headColliderBone;
        [SerializeField] Transform chestColliderBone;
        [SerializeField] Transform hipsColliderBone;
        [SerializeField] Transform spineColliderBone;
        [SerializeField] Transform leftArmColliderBone;
        [SerializeField] Transform leftForeArmColliderBone;
        [SerializeField] Transform leftHandColliderBone;
        [SerializeField] Transform rightArmColliderBone;
        [SerializeField] Transform rightForeArmColliderBone;
        [SerializeField] Transform rightHandColliderBone;
        [SerializeField] float breezeAmplitude = 0.06f;
        [SerializeField] float breezeFrequency = 1.4f;
        [SerializeField] float airDrag = 0.45f;
        [SerializeField] float backHairArmClearance;
        [SerializeField] SkinnedMeshRenderer backHairRenderer;
        [SerializeField] bool customBodySprings;

        Vector3 externalWind;
        float windTurbulence = 1f;
        float hairGravityScale = 1f;
        Vector3 prevActorPos;

        readonly List<Vector3[]> prevTips = new List<Vector3[]>();
        readonly List<Vector3[]> currTips = new List<Vector3[]>();
        readonly List<Quaternion[]> restLocalRots = new List<Quaternion[]>();
        readonly List<Vector3[]> restLocalDirs = new List<Vector3[]>();
        readonly List<float[]> boneLengths = new List<float[]>();
        bool initialized;
        int leftHairSweep = -1;
        int rightHairSweep = -1;
        Animator travelAnimator;
        float simulatedTravelSpeed;

        public int ChainCount => chains.Count;
        public int BreastCount => breasts.Count;

        public bool TryGetBodySpringOffset(string springName, out float offset)
        {
            offset = 0f;
            if (!initialized) return false;
            foreach (var spring in breasts)
            {
                if (spring.name != springName || spring.bone == null || spring.bone.parent == null) continue;
                offset = spring.bone.parent.TransformVector(spring.bone.localPosition - spring.restLocalPos).magnitude;
                return true;
            }
            return false;
        }

        public void ConfigureBackHairArmClearance(float clearance)
            => backHairArmClearance = Mathf.Max(0f, clearance);

        public void ConfigureBackHairSweep(SkinnedMeshRenderer renderer) => backHairRenderer = renderer;

        public void ConfigureHairSag(float crown, float front, float back, float fringe = 0f)
        {
            foreach (var chain in chains)
            {
                if (chain.name.StartsWith("Hair_Crown_", StringComparison.Ordinal))
                    chain.gravitySagMeters = crown;
                else if (chain.name.StartsWith("Hair_Fringe_", StringComparison.Ordinal))
                    chain.gravitySagMeters = fringe;
                else if (chain.name.StartsWith("Hair_Front_", StringComparison.Ordinal))
                    chain.gravitySagMeters = front;
                else if (chain.name.StartsWith("Hair_Back_", StringComparison.Ordinal))
                    chain.gravitySagMeters = back;
            }
        }

        public void SetHairGravityScale(float scale) => hairGravityScale = Mathf.Max(0f, scale);

        public bool TryGetHairChainTip(string name, out Vector3 tip)
        {
            tip = default;
            if (!initialized) return false;
            for (int i = 0; i < chains.Count; i++)
            {
                if (chains[i].name != name || currTips[i].Length == 0) continue;
                tip = currTips[i][^1];
                return true;
            }
            return false;
        }

        public void ConfigureBodySprings(params BreastSpring[] springs)
        {
            breasts.Clear();
            breasts.AddRange(springs);
            customBodySprings = true;
            initialized = false;
        }

        void OnDisable()
        {
            if (!customBodySprings || !initialized) return;
            foreach (var spring in breasts)
            {
                if (spring.bone == null) continue;
                spring.bone.localPosition = spring.restLocalPos;
                spring.bone.localRotation = spring.restLocalRot;
            }
            initialized = false;
        }

        public void SetWind(Vector3 wind, float turbulence = 1f)
        {
            externalWind = wind;
            windTurbulence = Mathf.Max(0f, turbulence);
        }

        [ContextMenu("Auto Setup Hair & Ribbon Chains")]
        public void AutoSetupChains()
        {
            chains.Clear();
            var all = GetComponentsInChildren<Transform>(true);
            Transform FindBone(string n)
            {
                for (int i = 0; i < all.Length; i++)
                    if (all[i].name == n) return all[i];
                return null;
            }

            headColliderBone = FindBone("mixamorig:Head");
            chestColliderBone = FindBone("mixamorig:Spine2");
            hipsColliderBone = FindBone("mixamorig:Hips");
            spineColliderBone = FindBone("mixamorig:Spine1");
            leftArmColliderBone = FindBone("mixamorig:LeftArm");
            leftForeArmColliderBone = FindBone("mixamorig:LeftForeArm");
            leftHandColliderBone = FindBone("mixamorig:LeftHand");
            rightArmColliderBone = FindBone("mixamorig:RightArm");
            rightForeArmColliderBone = FindBone("mixamorig:RightForeArm");
            rightHandColliderBone = FindBone("mixamorig:RightHand");

            SpringChain Add(string label, float stiff, float dragVal, float grav, params string[] names)
            {
                var list = new List<Transform>();
                foreach (var n in names)
                {
                    var t = FindBone(n);
                    if (t != null) list.Add(t);
                }
                if (list.Count == 0) return null;
                var chain = new SpringChain
                {
                    name = label,
                    bones = list.ToArray(),
                    stiffness = stiff,
                    drag = dragVal,
                    gravity = grav,
                    radius = 0.045f,
                };
                chains.Add(chain);
                return chain;
            }

            Add("Hair_Back_LL", 0.25f, 0.35f, 0.32f, "Hair_Back_LL_01", "Hair_Back_LL_02", "Hair_Back_LL_03");
            Add("Hair_Back_L", 0.26f, 0.35f, 0.32f, "Hair_Back_L_01", "Hair_Back_L_02", "Hair_Back_L_03");
            Add("Hair_Back_C", 0.26f, 0.35f, 0.32f, "Hair_Back_C_01", "Hair_Back_C_02", "Hair_Back_C_03");
            Add("Hair_Back_R", 0.26f, 0.35f, 0.32f, "Hair_Back_R_01", "Hair_Back_R_02", "Hair_Back_R_03");
            Add("Hair_Back_RR", 0.25f, 0.35f, 0.32f, "Hair_Back_RR_01", "Hair_Back_RR_02", "Hair_Back_RR_03");
            Add("Hair_Front_L", 0.34f, 0.38f, 0.24f, "Hair_Front_L_01", "Hair_Front_L_02");
            Add("Hair_Front_R", 0.34f, 0.38f, 0.24f, "Hair_Front_R_01", "Hair_Front_R_02");
            foreach (string side in new[] { "L", "R" })
            {
                string label = "Hair_Crown_" + side;
                var crown = Add(label, 0.57f, 0.44f, 0.065f, label + "_01", label + "_02");
                if (crown != null) crown.radius = 0.009f;
                label = "Hair_Fringe_" + side;
                Add(label, 0.48f, 0.43f, 0.075f, label + "_01", label + "_02");
            }
            Add("Ribbon_Back_L", 0.55f, 0.45f, 0.10f, "Ribbon_Back_L");
            Add("Ribbon_Back_R", 0.55f, 0.45f, 0.10f, "Ribbon_Back_R");

            breasts.Clear();
            void AddBreast(string label, string boneName)
            {
                var bt = FindBone(boneName);
                if (bt != null)
                    breasts.Add(new BreastSpring { name = label, bone = bt });
            }
            AddBreast("Breast_L", "Breast_L");
            AddBreast("Breast_R", "Breast_R");
        }

        Vector3 headLocalForward;

        void Start() => InitState();

        void InitState()
        {
            prevTips.Clear();
            currTips.Clear();
            restLocalRots.Clear();
            restLocalDirs.Clear();
            boneLengths.Clear();

            if (chains.Count == 0 && !customBodySprings) AutoSetupChains();
            if (headColliderBone != null)
                headLocalForward = headColliderBone.InverseTransformDirection(transform.forward);
            if (backHairRenderer != null && backHairRenderer.sharedMesh != null)
            {
                var mesh = backHairRenderer.sharedMesh;
                leftHairSweep = mesh.GetBlendShapeIndex("Hair_ArmSweep_Left");
                rightHairSweep = mesh.GetBlendShapeIndex("Hair_ArmSweep_Right");
                var animator = GetComponent<Animator>();
                if (animator != null && animator.parameters.Any(IsTravelSpeed))
                    travelAnimator = animator;
            }

            foreach (var c in chains)
            {
                int n = c.bones != null ? c.bones.Length : 0;
                var p = new Vector3[n];
                var q = new Vector3[n];
                var r = new Quaternion[n];
                var d = new Vector3[n];
                var l = new float[n];

                for (int i = 0; i < n; i++)
                {
                    var b = c.bones[i];
                    r[i] = b.localRotation;
                    Vector3 localDir = Vector3.down;
                    float len = 0.14f;
                    if (i + 1 < n)
                    {
                        Vector3 diff = c.bones[i + 1].position - b.position;
                        if (diff.sqrMagnitude > 1e-6f)
                        {
                            len = diff.magnitude;
                            localDir = b.InverseTransformDirection(diff.normalized);
                        }
                    }
                    else if (b.parent != null)
                    {
                        Vector3 diff = b.position - b.parent.position;
                        if (diff.sqrMagnitude > 1e-6f)
                        {
                            localDir = b.InverseTransformDirection(diff.normalized);
                        }
                    }
                    d[i] = localDir.normalized;
                    l[i] = len;
                    Vector3 tip = b.position + b.TransformDirection(d[i]) * len;
                    p[i] = tip;
                    q[i] = tip;
                }

                prevTips.Add(p);
                currTips.Add(q);
                restLocalRots.Add(r);
                restLocalDirs.Add(d);
                boneLengths.Add(l);
            }

            foreach (var bs in breasts)
            {
                if (bs.bone == null) continue;
                bs.restLocalPos = bs.bone.localPosition;
                bs.restLocalRot = bs.bone.localRotation;
                // Bone's local forward/aim in parent space (toward bust apex)
                Vector3 aim = bs.facesBackward ? -transform.forward : transform.forward;
                bs.restLocalAim = bs.bone.parent != null
                    ? bs.bone.parent.InverseTransformDirection(aim).normalized
                    : aim;
                bs.prevRootPos = bs.bone.position;
                bs.prevRootVel = Vector3.zero;
                bs.filteredAccel = Vector3.zero;
                bs.dispWS = Vector3.down * bs.gravitySag;
                bs.velWS = Vector3.zero;
            }
            prevActorPos = transform.position;
            initialized = true;
        }

        void LateUpdate()
        {
            if (!initialized) InitState();
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if (dt <= 1e-5f) return;

            float dtSq = dt * dt;
            Vector3 actorVel = Vector3.ClampMagnitude((transform.position - prevActorPos) / dt, 8f);
            prevActorPos = transform.position;

            Vector3 breeze = new Vector3(
                Mathf.Sin(Time.time * breezeFrequency) * breezeAmplitude,
                0f,
                Mathf.Cos(Time.time * breezeFrequency * 0.73f) * breezeAmplitude * 0.5f) * windTurbulence
                + externalWind
                - actorVel * airDrag;
            if (travelAnimator != null)
                breeze += GetTravelHairAirflow(actorVel, dt);

            Vector3 headCenter = headColliderBone != null ? headColliderBone.position + Vector3.up * 0.08f : Vector3.zero;
            Vector3 faceForward = headColliderBone != null ? headColliderBone.TransformDirection(headLocalForward) : transform.forward;
            Vector3 chestPos = chestColliderBone != null ? chestColliderBone.position + chestColliderBone.forward * 0.01f : Vector3.zero;
            Vector3 hipsPos = hipsColliderBone != null ? hipsColliderBone.position : (spineColliderBone != null ? spineColliderBone.position : Vector3.zero);
            bool hasLeftUpper = leftArmColliderBone != null && leftForeArmColliderBone != null;
            bool hasLeftFore = leftForeArmColliderBone != null && leftHandColliderBone != null;
            bool hasRightUpper = rightArmColliderBone != null && rightForeArmColliderBone != null;
            bool hasRightFore = rightForeArmColliderBone != null && rightHandColliderBone != null;

            if (backHairRenderer != null)
            {
                UpdateHairSweep(leftHairSweep, leftArmColliderBone, leftForeArmColliderBone, dt);
                UpdateHairSweep(rightHairSweep, rightArmColliderBone, rightForeArmColliderBone, dt);
            }

            for (int ci = 0; ci < chains.Count; ci++)
            {
                var c = chains[ci];
                if (c.bones == null) continue;
                int n = c.bones.Length;
                bool isBackHair = c.name.StartsWith("Hair_Back_", StringComparison.Ordinal);
                bool isCrown = c.name.StartsWith("Hair_Crown_", StringComparison.Ordinal);
                bool isFringe = c.name.StartsWith("Hair_Fringe_", StringComparison.Ordinal);

                for (int i = 0; i < n; i++)
                {
                    var b = c.bones[i];
                    if (b == null) continue;

                    float segT = n > 1 ? (float)i / (n - 1) : 1f;
                    float segStiff = c.stiffness * Mathf.Lerp(1.25f, 0.78f, segT);

                    b.localRotation = restLocalRots[ci][i];
                    Vector3 aimDir = b.TransformDirection(restLocalDirs[ci][i]);
                    Vector3 restTip = b.position + aimDir * boneLengths[ci][i];

                    Vector3 curr = currTips[ci][i];
                    Vector3 prev = prevTips[ci][i];
                    Vector3 vel = (curr - prev) * (1f - c.drag);
                    float springRate = segStiff * 60f;
                    var gravityForce = c.gravitySagMeters > 0f
                        ? Physics.gravity * (c.gravitySagMeters * Mathf.Lerp(.36f, 1f, segT) * springRate / 9.81f)
                        : Vector3.down * (c.gravity * 2.5f);
                    Vector3 force = (restTip - curr) * springRate + gravityForce * hairGravityScale + breeze * 2.5f;

                    Vector3 next = curr + vel + force * dtSq;
                    bool clearingArm = false;

                    // Analytical sphere & capsule collision with head, torso & arm capsules
                    if (!isFringe && headColliderBone != null)
                        PushOutSphere(ref next, headCenter, 0.115f + c.radius);
                    if (isBackHair)
                    {
                        if (chestColliderBone != null && (hipsColliderBone != null || spineColliderBone != null))
                            PushOutCapsule(ref next, hipsPos, chestPos, 0.138f + c.radius);
                        if (hasLeftUpper)
                            clearingArm |= ResolveHairArm(ref next, leftArmColliderBone.position, leftForeArmColliderBone.position, 0.085f + c.radius);
                        if (hasLeftFore)
                            clearingArm |= ResolveHairArm(ref next, leftForeArmColliderBone.position, leftHandColliderBone.position, 0.070f + c.radius);
                        if (hasRightUpper)
                            clearingArm |= ResolveHairArm(ref next, rightArmColliderBone.position, rightForeArmColliderBone.position, 0.085f + c.radius);
                        if (hasRightFore)
                            clearingArm |= ResolveHairArm(ref next, rightForeArmColliderBone.position, rightHandColliderBone.position, 0.070f + c.radius);
                    }
                    else if (!isCrown && !isFringe && chestColliderBone != null)
                    {
                        PushOutSphere(ref next, chestPos, 0.140f + c.radius);
                    }

                    Vector3 dir = next - b.position;
                    if (dir.sqrMagnitude > 1e-8f)
                    {
                        dir.Normalize();
                        float maxDeg = c.name.StartsWith("Ribbon_")
                            ? 9f
                            : (isBackHair ? Mathf.Lerp(8f, 16f, segT) : Mathf.Lerp(10f, 16f, segT));
                        if (isCrown) maxDeg = Mathf.Lerp(4.5f, 8f, segT);
                        if (isFringe) maxDeg = Mathf.Lerp(4f, 8f, segT);
                        if (clearingArm) maxDeg = Mathf.Lerp(22f, 34f, segT);
                        float maxRad = maxDeg * Mathf.Deg2Rad;
                        float ang = Vector3.Angle(aimDir, dir) * Mathf.Deg2Rad;
                        if (ang > maxRad)
                        {
                            dir = Vector3.RotateTowards(aimDir, dir, maxRad, 0f);
                        }
                        if (isFringe)
                        {
                            // Preserve the fitted fringe's forehead clearance as the head turns.
                            float minForward = Mathf.Clamp(Vector3.Dot(aimDir, faceForward) - .001f / boneLengths[ci][i], -.99f, .99f);
                            if (Vector3.Dot(dir, faceForward) < minForward)
                                dir = Vector3.ProjectOnPlane(dir, faceForward).normalized * Mathf.Sqrt(1f - minForward * minForward)
                                      + faceForward * minForward;
                        }
                        next = b.position + dir * boneLengths[ci][i];
                        b.rotation = Quaternion.FromToRotation(aimDir, dir) * b.rotation;
                    }

                    prevTips[ci][i] = curr;
                    currTips[ci][i] = next;
                }
            }

            UpdateBreasts(dt);
        }

        static bool IsTravelSpeed(AnimatorControllerParameter parameter)
            => parameter.type == AnimatorControllerParameterType.Float && parameter.name == "Speed";

        Vector3 GetTravelHairAirflow(Vector3 actorVelocity, float dt)
        {
            float requested = Mathf.Clamp(travelAnimator.GetFloat("Speed"), 0f, 5f);
            simulatedTravelSpeed = Mathf.Lerp(simulatedTravelSpeed, requested, 1f - Mathf.Exp(-7f * dt));
            float actualForward = Mathf.Max(0f, Vector3.Dot(actorVelocity, transform.forward));
            float inPlaceSpeed = Mathf.Max(0f, simulatedTravelSpeed - actualForward);
            float run = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 4.4f, simulatedTravelSpeed));
            float stride = travelAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime * (2f * Mathf.PI);
            return -transform.forward * (airDrag * inPlaceSpeed)
                + run * (transform.right * (0.42f * Mathf.Sin(stride))
                    + transform.up * (0.30f * Mathf.Cos(2f * stride)));
        }

        void UpdateHairSweep(int shape, Transform upperArm, Transform elbow, float dt)
        {
            if (shape < 0 || upperArm == null || elbow == null) return;
            float backswing = Vector3.Dot(elbow.position - upperArm.position, -transform.forward);
            float amount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.025f, 0.125f, backswing));
            float current = backHairRenderer.GetBlendShapeWeight(shape);
            backHairRenderer.SetBlendShapeWeight(shape, Mathf.Lerp(current, 100f * amount, 1f - Mathf.Exp(-50f * dt)));
        }

        void UpdateBreasts(float dt)
        {
            for (int i = 0; i < breasts.Count; i++)
            {
                var bs = breasts[i];
                var b = bs.bone;
                if (b == null || b.parent == null) continue;

                Vector3 rootPos = b.parent.TransformPoint(bs.restLocalPos);
                Vector3 rootVel = (rootPos - bs.prevRootPos) / dt;
                Vector3 rootAccel = Vector3.ClampMagnitude((rootVel - bs.prevRootVel) / dt, 40f);
                bs.prevRootPos = rootPos;
                bs.prevRootVel = rootVel;

                if (bs.accelerationResponse > 0f)
                {
                    bs.filteredAccel = Vector3.Lerp(bs.filteredAccel, rootAccel, 1f - Mathf.Exp(-bs.accelerationResponse * dt));
                    rootAccel = bs.filteredAccel;
                }
                Vector3 forcing = -rootAccel * bs.inertiaScale + Vector3.down * (bs.gravitySag * bs.stiffness);
                int steps = customBodySprings ? Mathf.CeilToInt(dt * 120f) : 1;
                float step = dt / steps;
                const float MaxDisplacement = .014f;
                for (int tick = 0; tick < steps; tick++)
                {
                    bs.velWS += (forcing - bs.stiffness * bs.dispWS - bs.damping * bs.velWS) * step;
                    Vector3 next = bs.dispWS + bs.velWS * step;
                    bs.dispWS = Vector3.ClampMagnitude(next, MaxDisplacement);
                    if (customBodySprings && next.sqrMagnitude > MaxDisplacement * MaxDisplacement)
                    {
                        Vector3 normal = bs.dispWS / MaxDisplacement;
                        bs.velWS -= normal * Mathf.Max(0, Vector3.Dot(bs.velWS, normal));
                    }
                }

                Vector3 displacement = bs.dispWS * .45f;
                Vector3 offset = bs.maxWorldOffset > 0f
                    ? b.parent.InverseTransformVector(Vector3.ClampMagnitude(displacement, bs.maxWorldOffset))
                    : Vector3.ClampMagnitude(b.parent.InverseTransformVector(displacement), bs.maxLocalOffset);
                b.localPosition = bs.restLocalPos + offset;

                Vector3 restAimWS = b.parent.TransformDirection(bs.restLocalAim).normalized;
                Vector3 targetAimWS = (restAimWS * 0.075f + bs.dispWS).normalized;
                float maxRad = bs.maxAngleDeg * Mathf.Deg2Rad;
                float ang = Vector3.Angle(restAimWS, targetAimWS) * Mathf.Deg2Rad;
                if (ang > maxRad)
                    targetAimWS = Vector3.RotateTowards(restAimWS, targetAimWS, maxRad, 0f);

                b.localRotation = bs.restLocalRot;
                b.rotation = Quaternion.FromToRotation(restAimWS, targetAimWS) * b.rotation;
            }
        }

        static void PushOutSphere(ref Vector3 p, Vector3 center, float minRadius)
        {
            Vector3 d = p - center;
            float sq = d.sqrMagnitude;
            if (sq < minRadius * minRadius && sq > 1e-8f)
            {
                p = center + d.normalized * minRadius;
            }
        }

        bool ResolveHairArm(ref Vector3 point, Vector3 start, Vector3 end, float radius)
        {
            var back = -transform.forward;
            if (backHairArmClearance <= 0f)
            {
                PushOutCapsule(ref point, start, end, radius, back * 0.025f);
                return false;
            }

            // Project the capsule sideways before measuring the clearance.
            // Rear locks stay on the back of the arm when it swings through.
            var axis = Vector3.ProjectOnPlane(end - start, back);
            float axisSq = axis.sqrMagnitude;
            float along = axisSq > 1e-8f ? Mathf.Clamp01(Vector3.Dot(point - start, axis) / axisSq) : 0.5f;
            Vector3 offset = point - Vector3.Lerp(start, end, along);
            float depth = Vector3.Dot(offset, back);
            float sideSq = (offset - depth * back).sqrMagnitude;
            float safeRadius = radius + backHairArmClearance;
            if (sideSq >= safeRadius * safeRadius || depth < -safeRadius) return false;
            float displacement = Mathf.Sqrt(safeRadius * safeRadius - sideSq) - depth;
            if (displacement <= 0f) return false;
            point += displacement * back;
            return true;
        }

        static void PushOutCapsule(ref Vector3 p, Vector3 a, Vector3 b, float minRadius, Vector3 bias = default)
        {
            Vector3 ab = b - a;
            float abSq = ab.sqrMagnitude;
            float t = abSq > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / abSq) : 0f;
            Vector3 closest = a + ab * t;
            Vector3 d = p - closest;
            float sq = d.sqrMagnitude;
            if (sq < minRadius * minRadius && sq > 1e-8f)
            {
                Vector3 dir = (d.normalized + bias).normalized;
                p = closest + dir * minRadius;
            }
        }
    }
}
