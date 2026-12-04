using System;
using System.Collections.Generic;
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
        [SerializeField] bool customBodySprings;

        Vector3 externalWind;
        float windTurbulence = 1f;
        Vector3 prevActorPos;

        readonly List<Vector3[]> prevTips = new List<Vector3[]>();
        readonly List<Vector3[]> currTips = new List<Vector3[]>();
        readonly List<Quaternion[]> restLocalRots = new List<Quaternion[]>();
        readonly List<Vector3[]> restLocalDirs = new List<Vector3[]>();
        readonly List<float[]> boneLengths = new List<float[]>();
        bool initialized;

        public int ChainCount => chains.Count;
        public int BreastCount => breasts.Count;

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

            void Add(string label, float stiff, float dragVal, float grav, params string[] names)
            {
                var list = new List<Transform>();
                foreach (var n in names)
                {
                    var t = FindBone(n);
                    if (t != null) list.Add(t);
                }
                if (list.Count > 0)
                {
                    chains.Add(new SpringChain
                    {
                        name = label,
                        bones = list.ToArray(),
                        stiffness = stiff,
                        drag = dragVal,
                        gravity = grav,
                        radius = 0.045f,
                    });
                }
            }

            Add("Hair_Back_LL", 0.25f, 0.35f, 0.32f, "Hair_Back_LL_01", "Hair_Back_LL_02", "Hair_Back_LL_03");
            Add("Hair_Back_L", 0.26f, 0.35f, 0.32f, "Hair_Back_L_01", "Hair_Back_L_02", "Hair_Back_L_03");
            Add("Hair_Back_C", 0.26f, 0.35f, 0.32f, "Hair_Back_C_01", "Hair_Back_C_02", "Hair_Back_C_03");
            Add("Hair_Back_R", 0.26f, 0.35f, 0.32f, "Hair_Back_R_01", "Hair_Back_R_02", "Hair_Back_R_03");
            Add("Hair_Back_RR", 0.25f, 0.35f, 0.32f, "Hair_Back_RR_01", "Hair_Back_RR_02", "Hair_Back_RR_03");
            Add("Hair_Front_L", 0.34f, 0.38f, 0.24f, "Hair_Front_L_01", "Hair_Front_L_02");
            Add("Hair_Front_R", 0.34f, 0.38f, 0.24f, "Hair_Front_R_01", "Hair_Front_R_02");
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

        void Start() => InitState();

        void InitState()
        {
            prevTips.Clear();
            currTips.Clear();
            restLocalRots.Clear();
            restLocalDirs.Clear();
            boneLengths.Clear();

            if (chains.Count == 0 && !customBodySprings) AutoSetupChains();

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

            Vector3 headCenter = headColliderBone != null ? headColliderBone.position + Vector3.up * 0.08f : Vector3.zero;
            Vector3 chestPos = chestColliderBone != null ? chestColliderBone.position + chestColliderBone.forward * 0.01f : Vector3.zero;
            Vector3 hipsPos = hipsColliderBone != null ? hipsColliderBone.position : (spineColliderBone != null ? spineColliderBone.position : Vector3.zero);
            bool hasLeftUpper = leftArmColliderBone != null && leftForeArmColliderBone != null;
            bool hasLeftFore = leftForeArmColliderBone != null && leftHandColliderBone != null;
            bool hasRightUpper = rightArmColliderBone != null && rightForeArmColliderBone != null;
            bool hasRightFore = rightForeArmColliderBone != null && rightHandColliderBone != null;

            for (int ci = 0; ci < chains.Count; ci++)
            {
                var c = chains[ci];
                if (c.bones == null) continue;
                int n = c.bones.Length;
                bool isBackHair = c.name.StartsWith("Hair_Back_", StringComparison.Ordinal);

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
                    Vector3 force = (restTip - curr) * (segStiff * 60f) + (Vector3.down * c.gravity + breeze) * 2.5f;

                    Vector3 next = curr + vel + force * dtSq;

                    // Analytical sphere & capsule collision with head, torso & arm capsules
                    if (headColliderBone != null)
                        PushOutSphere(ref next, headCenter, 0.115f + c.radius);
                    if (isBackHair)
                    {
                        if (chestColliderBone != null && (hipsColliderBone != null || spineColliderBone != null))
                            PushOutCapsule(ref next, hipsPos, chestPos, 0.138f + c.radius);
                        if (hasLeftUpper)
                            PushOutCapsule(ref next, leftArmColliderBone.position, leftForeArmColliderBone.position, 0.085f + c.radius, -transform.forward * 0.025f);
                        if (hasLeftFore)
                            PushOutCapsule(ref next, leftForeArmColliderBone.position, leftHandColliderBone.position, 0.070f + c.radius, -transform.forward * 0.025f);
                        if (hasRightUpper)
                            PushOutCapsule(ref next, rightArmColliderBone.position, rightForeArmColliderBone.position, 0.085f + c.radius, -transform.forward * 0.025f);
                        if (hasRightFore)
                            PushOutCapsule(ref next, rightForeArmColliderBone.position, rightHandColliderBone.position, 0.070f + c.radius, -transform.forward * 0.025f);
                    }
                    else if (chestColliderBone != null)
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
                        float maxRad = maxDeg * Mathf.Deg2Rad;
                        float ang = Vector3.Angle(aimDir, dir) * Mathf.Deg2Rad;
                        if (ang > maxRad)
                        {
                            dir = Vector3.RotateTowards(aimDir, dir, maxRad, 0f);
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
