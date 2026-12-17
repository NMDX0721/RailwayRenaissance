using System;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    /// <summary>Optional Akari inspection actor. No bootstrap, input, PlayerPrefs or NPC replacement.</summary>
    [DefaultExecutionOrder(145), DisallowMultipleComponent]
    public sealed class AkariDispatcherMotion : MonoBehaviour
    {
        [Serializable] public struct Contact
        {
            public Transform a,b,c,d;
            public Vector3 pa,pb,pc,pd;
            public Vector4 weights;
            public float Height()
            {
                float y = a.TransformPoint(pa).y * weights.x;
                if (b) y += b.TransformPoint(pb).y * weights.y;
                if (c) y += c.TransformPoint(pc).y * weights.z;
                if (d) y += d.TransformPoint(pd).y * weights.w;
                return y;
            }
        }

        [SerializeField] Animator actor;
        [SerializeField,HideInInspector] Contact[] soles;
        [Serializable] struct RestBone
        {
            public Transform joint;
            public Quaternion world, local;
            public RestBone(Transform t) { joint=t; world=t.rotation; local=t.localRotation; }
            public Quaternion Delta => joint.rotation*Quaternion.Inverse(world);
        }

        [SerializeField,HideInInspector] RestBone head,upperChest,leftArm,rightArm;
        [SerializeField,HideInInspector] RestBone[] tail;
        [SerializeField,HideInInspector] Transform leftElbow,rightElbow,leftHand,rightHand;
        [SerializeField] bool followGround;
        [SerializeField] float turnDegreesPerSecond = 138f;
        static readonly int Speed = Animator.StringToHash("Speed");
        static readonly int Sitting = Animator.StringToHash("IsSitting");
        static readonly int Talk = Animator.StringToHash("IsTalking");
        static readonly int Jump = Animator.StringToHash("Jump");
        static readonly int Run = Animator.StringToHash("Run");
        static readonly int Sit = Animator.StringToHash("Sit_Idle");
        static readonly int Wave = Animator.StringToHash("Wave");
        Vector3 destination;
        Quaternion facing;
        float pace;
        bool moving, turning;
        public Animator Actor => actor;
        public bool Moving => moving;
        public float LastCorrection { get; private set; }

#if UNITY_EDITOR
        public void Configure(Animator animator, Contact[] points)
        {
            actor = animator;
            soles = points;
            var joints = animator.GetComponentsInChildren<Transform>(true);
            Transform Part(string id) => Array.Find(joints,t=>t.name==id)
                ?? throw new ArgumentException($"Akari: missing joint {id}");
            head=new RestBone(Part("mixamorig:Head")); upperChest=new RestBone(Part("mixamorig:Spine2"));
            leftArm=new RestBone(Part("mixamorig:LeftArm")); rightArm=new RestBone(Part("mixamorig:RightArm"));
            leftElbow=Part("mixamorig:LeftForeArm"); rightElbow=Part("mixamorig:RightForeArm");
            leftHand=Part("mixamorig:LeftHand"); rightHand=Part("mixamorig:RightHand");
            tail=new RestBone[3];
            for(int i=0;i<tail.Length;i++)tail[i]=new RestBone(Part($"Hair_Back_C_0{i+1}"));
        }
#endif
        void Start()
        {
            if (actor) actor.SetBool("IsGrounded",true);
        }

        public void Face(Vector3 worldTarget)
        {
            var f = Vector3.ProjectOnPlane(worldTarget - transform.position,Vector3.up);
            if (f.sqrMagnitude<.0001f) return;
            facing = Quaternion.LookRotation(f);
            turning = true;
        }
        public void MoveTo(Vector3 worldTarget, bool run = false)
        {
            actor.SetBool(Sitting,false);
            destination = worldTarget;
            pace = run ? 3.35f : 1.28f;
            moving = true;
            Face(destination);
        }
        public void Stop()
        {
            moving = turning = false;
            actor.SetFloat(Speed,0f);
        }
        public void Seated(bool value) { Stop(); actor.SetBool(Sitting,value); }
        public void Speaking(bool value) => actor.SetBool(Talk,value);
        public void Greet() => actor.SetTrigger(Wave);

        void Update()
        {
            if (!actor || !actor.isActiveAndEnabled) return;
            if (turning)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation,facing,turnDegreesPerSecond*Time.deltaTime);
                turning = Quaternion.Angle(transform.rotation,facing)>.25f;
            }
            if (!moving || (turning && Quaternion.Angle(transform.rotation,facing)>18f)) return;
            Vector3 to = Vector3.ProjectOnPlane(destination-transform.position,Vector3.up);
            float dist = to.magnitude;
            if (dist < .005f) { Stop(); return; }
            Vector3 step = to * (Mathf.Min(pace*Time.deltaTime,dist)/dist);
            Vector3 next = transform.position + step;
            if (followGround)
            {
                if (Physics.CapsuleCast(transform.position+Vector3.up*.26f,transform.position+Vector3.up*1.42f,
                        .18f,step.normalized,step.magnitude,~0,QueryTriggerInteraction.Ignore)
                    || !Physics.Raycast(next+Vector3.up*.22f, Vector3.down,out var floor,.47f, ~0, QueryTriggerInteraction.Ignore)
                    || floor.normal.y < .88f || Physics.CheckCapsule(floor.point+Vector3.up*.26f,
                       floor.point+Vector3.up*1.42f,.18f,~0,QueryTriggerInteraction.Ignore))
                { Stop(); return; }
                next.y = floor.point.y;
            }
            actor.SetFloat(Speed,pace>2f ? 5f : 2f,.10f,Time.deltaTime);
            transform.position = next;
        }
        public void FollowGround(bool value) => followGround = value;
        // Wufeng's box collider is a single boarding plane, not its rendered coping or paving.
        public float DeckLift()
        {
            if(!followGround || !Physics.Raycast(transform.position+Vector3.up*.035f,Vector3.down,out var hit,.19f,~0,QueryTriggerInteraction.Ignore)
               || !(hit.collider is BoxCollider box) || !box.TryGetComponent<World.PlatformClearanceVolume>(out var platform)
               || platform.spec.stationId!="wufeng" || Mathf.Abs(platform.spec.platformHeightAboveRail-.55f)>.001f) return 0;
            float width=platform.transform.InverseTransformPoint(hit.point).x-box.center.x;
            float depth=.5f*box.size.x+width*platform.spec.lateralSign;
            float deck=Mathf.SmoothStep(.570f,.564f,Mathf.InverseLerp(.34f,.41f,depth));
            return Mathf.SmoothStep(deck,.546f,Mathf.InverseLerp(.741f,.821f,depth))-.55f;
        }
        public void ResolveSupport()
        {
            if (!actor || !actor.isInitialized || soles == null || soles.Length == 0) return;
            int state = actor.GetCurrentAnimatorStateInfo(0).shortNameHash;
            Vector3 at = actor.transform.localPosition;
            float feetY=float.PositiveInfinity;
            foreach (var p in soles) feetY=Mathf.Min(feetY,p.Height());
            // Respect airborne phases in running/jumping and the seat contact in seated animation.
            float desired = at.y+(transform.position.y-feetY)/Mathf.Max(.001f,transform.lossyScale.y);
            if (state==Jump || state==Sit) desired=Mathf.Max(0f,desired);
            if (state==Run) desired=Mathf.Max(-.0039f,desired);
            at.y=LastCorrection=Mathf.Clamp(desired,-.065f,.075f)+DeckLift();
            actor.transform.localPosition=at;
        }
        // The shared clips were authored for a different shoulder breadth and open hands.
        // Retarget only on this avatar, after animation. Retain the elbow bend, clear the closed fist.
        static void KeepOutside(Transform joint, Transform next,Vector3 side,float threshold)
        {
            var from=(next.position-joint.position).normalized;
            if (Vector3.Dot(from,side)>=threshold) return;
            var plane=Vector3.ProjectOnPlane(from,side);
            if (plane.sqrMagnitude<1e-6f) plane=Vector3.down;
            var goal=plane.normalized*Mathf.Sqrt(1f-threshold*threshold)+side*threshold;
            joint.rotation=Quaternion.FromToRotation(from,goal)*joint.rotation;
        }
        static float Component(Quaternion q,Vector3 axis)
        {
            q.ToAngleAxis(out float angle,out var n);
            return Vector3.Dot(n,axis)*(angle>180f ? angle-360f:angle);
        }
        static void ClearArm(RestBone arm, Transform elbow, Transform hand,Vector3 side,Quaternion chest,int sign)
        {
            KeepOutside(arm.joint,elbow,side,.215f);
            Vector3 length=elbow.position-arm.joint.position;
            // Ease twist control out of raised gestures; preserve waving.
            float t=Mathf.InverseLerp(-.025f,-.060f,length.y);
            if (t>0)
            {
                Quaternion r=Quaternion.Inverse(chest)*arm.Delta;
                Quaternion swing=Quaternion.FromToRotation(Vector3.right,r*Vector3.right);
                float twist=Component(Quaternion.Inverse(swing)*r,Vector3.right);
                float change=(Mathf.Clamp(twist,-28f,21f)-twist)*sign*t;
                arm.joint.rotation=Quaternion.AngleAxis(change,length.normalized)*arm.joint.rotation;
            }
            KeepOutside(elbow,hand,side,-.12f);
        }
        public void ResolvePose()
        {
            if (!actor || !actor.isActiveAndEnabled || !actor.isInitialized || !upperChest.joint) return;
            var chest=upperChest.Delta;
            var side=(rightArm.joint.position-leftArm.joint.position).normalized;
            ClearArm(leftArm,leftElbow,leftHand,-side,chest,-1);
            ClearArm(rightArm,rightElbow,rightHand,side,chest,1);
            float pitch=Component(Quaternion.Inverse(chest)*head.Delta,Vector3.right);
            if (pitch< -6f) head.joint.rotation=Quaternion.AngleAxis(-6f-pitch,chest*Vector3.right)*head.joint.rotation;
            if(tail==null || tail.Length!=3) return;
            // Bound spring excursion about the tie, letting the tip lag independently.
            for(int i=0;i<tail.Length;i++)
                tail[i].joint.localRotation=Quaternion.RotateTowards(tail[i].local,tail[i].joint.localRotation,i==0 ? .7f : i==1 ? 1.5f : 2.4f);
            float clearance=Mathf.Max(0f,-Mathf.Max(pitch,-6f)-3.5f);
            tail[0].joint.rotation=Quaternion.AngleAxis(clearance,chest*Vector3.right)*tail[0].joint.rotation;
        }
        void LateUpdate() { ResolveSupport(); ResolvePose(); }
    }
}

