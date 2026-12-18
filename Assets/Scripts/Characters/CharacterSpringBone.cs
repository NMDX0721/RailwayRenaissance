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
            [Range(0f,1f)] public float translationGain = .45f;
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

        Vector3 externalWind, environmentWind;
        bool overrideWeather;
        float windTime;
        internal void SetEnvironmentWind(Vector3 wind) => environmentWind = wind;
        public void ResumeWeatherWind()
        {
            overrideWeather = false;
            windTurbulence = 1f;
        }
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

        [SerializeField] bool shortBob;
        struct BobSegment
        {
            public Vector3 headLocal, previous, speed, offset, velocity;
            public float sweep, set;
        }
        readonly List<BobSegment[]> bobSegments = new List<BobSegment[]>();
        float previousStep;
        Quaternion priorHeadRotation;

        // Measure motion on the unbent chain, so the parent's swing is not fed
        // back as a new impact on every child. Limit only the displayed angle.
        Vector3 BobTip(int chain, int index, float t, bool crown, bool fringe, bool rear,
            Vector3 rest, Vector3 axis, Vector3 air, float dt, bool reset)
        {
            ref var seg = ref bobSegments[chain][index];
            Vector3 anchor = headColliderBone.TransformPoint(seg.headLocal);
            Vector3 speed = (anchor - seg.previous) / dt;
            // A stop is an impulse. Limit delta-v, not acceleration, so the
            // impulse is not lost as the sampling interval gets shorter.
            Vector3 acceleration = Vector3.ClampMagnitude(speed-seg.speed,1.05f)*(2f/(dt+previousStep));
            if (reset || (anchor-seg.previous).sqrMagnitude > .16f)
            {
                acceleration = speed = seg.offset = seg.velocity = Vector3.zero;
                seg.sweep = seg.set = 0;
            }
            // Relative tangential speed only. Linear travel is already in breeze.
            if (!reset)
            {
                Vector3 radius = anchor-headColliderBone.position;
                Vector3 priorRadius = priorHeadRotation*(Quaternion.Inverse(headColliderBone.rotation)*radius);
                Vector3 tangential = Vector3.ClampMagnitude((radius-priorRadius)/dt,.23f);
                air -= tangential*(fringe ? 1.6f : crown ? 2.4f : 5.2f);
            }
            seg.previous = anchor;
            seg.speed = speed;
            // Upper sections drive a broad sway. Successive links receive the
            // gust later, so neither a rigid helmet nor isolated tips result.
            bool layered = !crown && !fringe;
            string guide = chains[chain].name;
            bool outer = guide.StartsWith("Hair_Back_Outer_",StringComparison.Ordinal);
            bool temple = guide.StartsWith("Hair_Front_Temple_",StringComparison.Ordinal);
            bool fine = outer || temple || guide == "Hair_Back_LL" || guide == "Hair_Back_RR" ||
                guide.StartsWith("Hair_Front_Fly_", StringComparison.Ordinal);
            float phase = (fine ? .21f : 0f) + windTime - .17f*t + .055f*chain;
            float strength = Mathf.Clamp01(air.magnitude/3.5f);
            float pulse = Mathf.Sin(phase*3.8f)+.47f*Mathf.Sin(phase*7.1f+.72f*chain);
            float gust = Mathf.Clamp01(windTurbulence)*strength;
            // Sliding friction leaves a small change of parting. Store only
            // tangential motion in the head frame, never an inward offset.
            Vector3 tangent = Vector3.Cross(headColliderBone.up,anchor-headColliderBone.position).normalized;
            float slide = Vector3.Dot(air,tangent);
            air *= 1f+.41f*gust*pulse;
            if (layered)
            {
                var across = Vector3.Cross(Vector3.up,air);
                air += gust*(.23f*Mathf.Sin(phase*4.7f)*across +
                    Vector3.up*air.magnitude*(.24f+.16f*pulse));
                var outward = Vector3.ProjectOnPlane(anchor-headColliderBone.position,Vector3.up).normalized;
                float pressure = Vector3.Dot(outward,air);
                if (pressure<0) air -= outward*(rear ? .56f : .74f)*pressure;
                else air -= outward*pressure*(rear ? .12f : .26f);
            }
            float omega = (fringe ? 41f : crown ? 27f : rear ? 25f : 28f) *
                Mathf.Lerp(layered ? 1.14f : 1.24f,.88f,t);
            if (fine) omega *= outer ? .74f : temple ? .91f : .82f;
            float k = omega*omega;
            float damping = 2f*omega*(fringe ? .85f : crown ? .57f : fine ? .55f : rear ? .66f : .63f);
            float inertia = (fringe ? .19f : crown ? .39f : rear ? .54f : .5f)*Mathf.Lerp(layered ? .40f : .61f,1f,t);
            Vector3 force = -acceleration*inertia
                + Physics.gravity*(chains[chain].gravitySagMeters*hairGravityScale*k*Mathf.Lerp(.3f,1f,t)/9.81f)
                + air*(fringe ? .67f : crown ? 2.6f : rear ? 2.55f : 2.85f)*(layered ? Mathf.Lerp(.76f,.63f,t) : Mathf.Lerp(.55f,1f,t));
            int steps = Mathf.Max(1,Mathf.RoundToInt(dt*240f));
            float h = dt/steps;
            for (int j=0; j<steps; ++j)
            {
                seg.velocity += (force - k*seg.offset - damping*seg.velocity)*h;
                seg.offset += seg.velocity*h;
            }
            Vector3 bend = Vector3.ProjectOnPlane(seg.offset,axis);
            float degrees = fringe ? Mathf.Lerp(1.8f,4f,t) :
                crown ? Mathf.Lerp(5.5f,12f,t) : Mathf.Lerp(rear ? 4.7f : 4.1f,rear ? 9f : 7.5f,t);
            float limit = boneLengths[chain][index]*Mathf.Tan(degrees*Mathf.Deg2Rad);
            if (layered)
            {
                float load = Mathf.Clamp01((Mathf.Abs(slide)-.65f)/2.45f);
                if (load > 0f)
                {
                    float target = Mathf.Sign(slide)*load;
                    float rate = (outer ? 2.8f : temple ? 4.3f : fine ? 3.6f : 2.3f)*load;
                    seg.sweep = Mathf.Lerp(seg.sweep,target,1f-Mathf.Exp(-rate*dt));
                    seg.set = Mathf.Lerp(seg.set,target,1f-Mathf.Exp(-rate*.68f*dt));
                }
                else
                    seg.sweep *= Mathf.Exp(-dt/(outer ? 5.2f : fine ? 3.4f : 4.2f));
                float retained = outer ? .78f : temple ? .51f : fine ? .69f : .61f;
                float bias = Mathf.Lerp(seg.sweep,seg.set,retained)*
                    Mathf.Lerp(.34f,outer ? 1.21f : temple ? .81f : fine ? 1.08f : .91f,t);
                bend += Vector3.ProjectOnPlane(tangent,axis)*(bias*limit);
            }
            return rest + bend*(limit/Mathf.Sqrt(limit*limit+bend.sqrMagnitude));
        }
        public void ConfigureShortBob()
        {
            shortBob = true;
            breezeAmplitude = .18f;
            ConfigureHairSag(.0015f, .002f, .002f, .0006f);
        }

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
            if (shortBob)
                for (int c=0; c<chains.Count; c++)
                    for (int i=0; i<chains[c].bones.Length; i++)
                        if (chains[c].bones[i]) chains[c].bones[i].localRotation = restLocalRots[c][i];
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
            overrideWeather = true;
            externalWind = wind;
            windTurbulence = Mathf.Max(0f, turbulence);
        }

        [ContextMenu("Auto Setup Hair & Ribbon Chains")]
        public void AutoSetupChains() => AutoSetupChains(shortBob);
        public void AutoSetupChains(bool includeUpperHair)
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
                var upper = includeUpperHair ? FindBone(label+"_00") : null;
                if (upper != null && upper.name.StartsWith("Hair_", StringComparison.Ordinal))
                    list.Add(upper);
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
            if (includeUpperHair)
            {
                foreach (string side in new[]{"L","R"})
                {
                    string outer = "Hair_Back_Outer_"+side;
                    string temple = "Hair_Front_Temple_"+side;
                    Add(outer,.25f,.35f,.32f,outer+"_01",outer+"_02");
                    Add(temple,.34f,.38f,.24f,temple+"_01",temple+"_02");
                }
                Add("Hair_Front_Fly_L", .34f, .38f, .24f, "Hair_Front_Fly_L_01", "Hair_Front_Fly_L_02");
                Add("Hair_Front_Fly_R", .34f, .38f, .24f, "Hair_Front_Fly_R_01", "Hair_Front_Fly_R_02");
            }
            Add("Hair_Front_L", 0.34f, 0.38f, 0.24f, "Hair_Front_L_01", "Hair_Front_L_02");
            Add("Hair_Front_R", 0.34f, 0.38f, 0.24f, "Hair_Front_R_01", "Hair_Front_R_02");
            foreach (string side in new[] { "L", "R" })
            {
                string label = "Hair_Crown_" + side;
                var crown = Add(label, 0.57f, 0.44f, 0.065f, label + "_01", label + "_02");
                if (crown != null) crown.radius = 0.009f;
                label = FindBone("Hair_Fringe_XN_" + side + "_01") != null ? "Hair_Fringe_XN_" + side : "Hair_Fringe_" + side;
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
            previousStep = simulatedTravelSpeed = 0;
            bobSegments.Clear();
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
            }
            if (shortBob || backHairRenderer != null)
            {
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
                if (shortBob) bobSegments.Add(new BobSegment[n]);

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
                    if (shortBob && i == n-1 && i > 0)
                    {
                        // The final marker is not exported by Blender. Estimate from
                        // the preceding link instead of the long-hair fallback.
                        len = l[i-1] * (c.name.StartsWith("Hair_Crown_",StringComparison.Ordinal) ? .79f : 1.06f);
                    }
                    d[i] = localDir.normalized;
                    l[i] = len;
                    Vector3 tip = b.position + b.TransformDirection(d[i]) * len;
                    p[i] = tip;
                    q[i] = tip;
                    if (shortBob)
                        bobSegments[^1][i].headLocal = headColliderBone.InverseTransformPoint(tip);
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

        void LateUpdate() => Simulate(Time.deltaTime);
#if UNITY_EDITOR
        public void ReviewStep(float dt) => Simulate(dt);
#endif
        void Simulate(float elapsed)
        {
            if (!initialized) InitState();
            float dt = Mathf.Min(elapsed, shortBob ? .06667f : .033f);
            if (dt <= 1e-5f) return;

            float dtSq = dt * dt;
            bool reset = shortBob && (previousStep <= 0 || elapsed > .1f || (transform.position-prevActorPos).sqrMagnitude > .25f);
            Vector3 actorVel = Vector3.ClampMagnitude((transform.position - prevActorPos) / dt, 8f);
            prevActorPos = transform.position;

            if (reset) { actorVel = Vector3.zero; simulatedTravelSpeed = 0; }
            windTime += dt;
            Vector3 weather = shortBob && !overrideWeather ? environmentWind : externalWind;
            Vector3 breeze = new Vector3(
                Mathf.Sin(Time.time * breezeFrequency) * breezeAmplitude,
                0f,
                Mathf.Cos(Time.time * breezeFrequency * 0.73f) * breezeAmplitude * 0.5f) * windTurbulence
                + weather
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
                    Vector3 next;
                    if (shortBob)
                        next = BobTip(ci,i,segT,isCrown,isFringe,isBackHair,restTip,aimDir,breeze,dt,reset);
                    else
                    {
                        Vector3 prev = prevTips[ci][i];
                        Vector3 vel = (curr - prev) * (1f - c.drag);
                        float springRate = segStiff * 60f;
                        var gravityForce = c.gravitySagMeters > 0f
                            ? Physics.gravity * (c.gravitySagMeters * Mathf.Lerp(.36f, 1f, segT) * springRate / 9.81f)
                            : Vector3.down * (c.gravity * 2.5f);
                        Vector3 force = (restTip - curr) * springRate + gravityForce * hairGravityScale + breeze * 2.5f;

                        next = curr + vel + force * dtSq;
                    }
                    bool clearingArm = false;

                    // Analytical sphere & capsule collision with head, torso & arm capsules
                    if (!isFringe && headColliderBone != null)
                        PushOutSphere(ref next, headCenter, shortBob ? Mathf.Min(.115f+c.radius,Vector3.Distance(restTip,headCenter)) : .115f+c.radius);
                    if (isBackHair && !shortBob)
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
                        PushOutSphere(ref next, chestPos, shortBob ? Mathf.Min(.14f+c.radius,Vector3.Distance(restTip,chestPos)) : .14f+c.radius);
                    }

                    Vector3 dir = next - b.position;
                    if (dir.sqrMagnitude > 1e-8f)
                    {
                        dir.Normalize();
                        float maxDeg = c.name.StartsWith("Ribbon_")
                            ? 9f
                            : (isBackHair ? Mathf.Lerp(8f, 16f, segT) : Mathf.Lerp(10f, 16f, segT));
                        if (isCrown) maxDeg = shortBob ? Mathf.Lerp(5.5f,12f,segT) : Mathf.Lerp(4.5f, 8f, segT);
                        if (isFringe) maxDeg = Mathf.Lerp(4f, 8f, segT);
                        if (shortBob && isFringe) maxDeg = Mathf.Lerp(1.8f, 4f, segT);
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

            UpdateBreasts(dt,reset);
            if (shortBob) priorHeadRotation = headColliderBone.rotation;
            previousStep = dt;
        }

        static bool IsTravelSpeed(AnimatorControllerParameter parameter)
            => parameter.type == AnimatorControllerParameterType.Float && parameter.name == "Speed";

        Vector3 GetTravelHairAirflow(Vector3 actorVelocity, float dt)
        {
            float requested = Mathf.Clamp(travelAnimator.GetFloat("Speed"), 0f, 5f);
            simulatedTravelSpeed = Mathf.Lerp(simulatedTravelSpeed, requested, 1f - Mathf.Exp(-7f * dt));
            float actualForward = Mathf.Max(0f, Vector3.Dot(actorVelocity, transform.forward));
            float inPlaceSpeed = Mathf.Max(0f, simulatedTravelSpeed - actualForward);
            if (shortBob) return -transform.forward * (airDrag*inPlaceSpeed);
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

        void UpdateBreasts(float dt, bool reset)
        {
            // Snapshot both sides before stepping so the bridge is symmetric.
            bool linked = shortBob && !reset && breasts.Count >= 2 &&
                !breasts[0].facesBackward && !breasts[1].facesBackward;
            Vector3 middle = linked ? .5f*(breasts[0].dispWS+breasts[1].dispWS) : Vector3.zero;
            Vector3 speed = linked ? .5f*(breasts[0].velWS+breasts[1].velWS) : Vector3.zero;
            for (int i = 0; i < breasts.Count; i++)
            {
                var bs = breasts[i];
                var b = bs.bone;
                if (b == null || b.parent == null) continue;

                Vector3 rootPos = b.parent.TransformPoint(bs.restLocalPos);
                Vector3 rootVel = (rootPos - bs.prevRootPos) / dt;
                Vector3 rootAccel = Vector3.ClampMagnitude((rootVel - bs.prevRootVel) / dt, 40f);
                if (shortBob)
                {
                    rootAccel = Vector3.ClampMagnitude(rootVel-bs.prevRootVel,1.2f)*(2f/(dt+previousStep));
                    // Resolve acceleration along the torso. Suppress sideways shear
                    // while preserving vertical loading and fore/aft follow-through.
                    Vector3 local = transform.InverseTransformDirection(rootAccel);
                    local.x *= bs.facesBackward ? .83f : .68f;
                    local.z *= bs.facesBackward ? .87f : .82f;
                    rootAccel = transform.TransformDirection(local);
                    if (reset || (rootPos-bs.prevRootPos).sqrMagnitude > .16f)
                    {
                        rootVel = rootAccel = bs.filteredAccel = bs.velWS = Vector3.zero;
                        bs.dispWS = Vector3.down*bs.gravitySag;
                    }
                }
                bs.prevRootPos = rootPos;
                bs.prevRootVel = rootVel;

                if (!shortBob && bs.accelerationResponse > 0f)
                {
                    bs.filteredAccel = Vector3.Lerp(bs.filteredAccel, rootAccel, 1f - Mathf.Exp(-bs.accelerationResponse * dt));
                    rootAccel = bs.filteredAccel;
                }
                Vector3 forcing = -rootAccel * bs.inertiaScale + Vector3.down * (bs.gravitySag * bs.stiffness);
                int steps = shortBob ? Mathf.Max(1,Mathf.RoundToInt(dt*240f)) : customBodySprings ? Mathf.CeilToInt(dt * 120f) : 1;
                float step = dt / steps;
                const float MaxDisplacement = .014f;
                for (int tick = 0; tick < steps; tick++)
                {
                    if (shortBob && bs.accelerationResponse > 0f)
                    {
                        bs.filteredAccel = Vector3.Lerp(bs.filteredAccel,rootAccel,1f-Mathf.Exp(-bs.accelerationResponse*step));
                        forcing = -bs.filteredAccel*bs.inertiaScale + Vector3.down*(bs.gravitySag*bs.stiffness);
                    }
                    float stiffness = bs.stiffness;
                    if (shortBob)
                    {
                        float stretch = Mathf.InverseLerp(.007f,MaxDisplacement,bs.dispWS.magnitude);
                        stiffness *= 1f + .55f*stretch*stretch;
                    }
                    Vector3 support = linked && i<2 ?
                        76f*(middle-bs.dispWS)+4f*(speed-bs.velWS) : Vector3.zero;
                    bs.velWS += (forcing + support - stiffness * bs.dispWS - bs.damping * bs.velWS) * step;
                    Vector3 next = bs.dispWS + bs.velWS * step;
                    bs.dispWS = Vector3.ClampMagnitude(next, MaxDisplacement);
                    if (customBodySprings && next.sqrMagnitude > MaxDisplacement * MaxDisplacement)
                    {
                        Vector3 normal = bs.dispWS / MaxDisplacement;
                        bs.velWS -= normal * Mathf.Max(0, Vector3.Dot(bs.velWS, normal));
                    }
                }

                Vector3 displacement = bs.dispWS * bs.translationGain;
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
