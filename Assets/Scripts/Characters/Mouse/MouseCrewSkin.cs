
using System;
using RailwayRenaissance.World;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    public enum MouseCrewLook { Tuanzi, Zisu, Xiaosui, Shitou, Doubao }

    /// <summary>
    /// A visual gait for the four opt-in looks. The corridor motor still owns position, collisions and traversal.
    /// Work in world metres; stand height means planted sole to the crown, never a hat or ear tip.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class MouseCrewSkin : MonoBehaviour
    {
        public MouseCrewLook appearance;
        [SerializeField] float crownHeight;
        [SerializeField] Vector3 leftSole, rightSole;
        [Tooltip("Nominal world metres traversed by the hips while one sole is planted.")]
        [Range(.03f, .12f)] public float supportTravel = .065f;
        [Range(.004f, .022f)] public float toeClearance = .011f;
        [Range(.25f, 1.5f)] public float swagger = 1f;
        [Range(.25f, 1.5f)] public float tailSwing = 1f;

        const float Tau = Mathf.PI * 2f;
        struct Joint
        {
            public Transform node;
            public Vector3 rest;
            public Quaternion bind;
            public Joint(Transform root, Transform joint)
            {
                node = joint;
                rest = root.InverseTransformPoint(joint.position);
                bind = Quaternion.Inverse(root.rotation) * joint.rotation;
            }
            public void At(Transform root, Vector3 offset, Quaternion delta)
            {
                node.SetPositionAndRotation(root.TransformPoint(rest + offset), root.rotation * delta * bind);
            }
            public void Turn(Transform root, Quaternion delta) => node.rotation = root.rotation * delta * bind;
        }

        struct Paw
        {
            public Joint knee, ankle;
            public Vector3 restSole, sole, swingOrigin, stopOrigin;
            public Quaternion orientation, swingRotation, stopRotation;
            public bool planted, swing;
        }

        Joint hips, spine, head, leftArm, rightArm, leftFore, rightFore, tailRoot, tailTip;
        float relaxLeftSign, relaxRightSign;
        Paw left, right;
        float time, phase, move, running, air, landing, yaw, yawVelocity, headTurn, bank, tailLead, tailLag, tailPitch;
        float elapsedStop, incline, shoulderWeight, startupLoad, catchWeight;
        Vector3 previousMotor, smoothVelocity, lastDrive, bodyMomentum;
        bool bound, known, walkingLast, wasGrounded, leftFirst;
        public float CrownHeight => crownHeight;
        public float VisualFloorOffset => transform.localPosition.y;
        public bool LeftPlanted => left.planted;
        public bool RightPlanted => right.planted;
        public float Phase => phase;

        // Populated once from the baked rest-pose geometry; no runtime baking or mesh copies.
        public void Configure(float crown, Vector3 l, Vector3 r)
        {
            crownHeight = crown;
            leftSole = l;
            rightSole = r;
        }

        public void Bind()
        {
            if (bound) return;
            var nodes = GetComponentsInChildren<Transform>(true);
            Joint Bone(string label)
            {
                foreach (var joint in nodes)
                    if (joint.name == label) return new Joint(transform, joint);
                throw new InvalidOperationException($"{appearance}: missing {label}");
            }
            hips = Bone("Hips");
            spine = Bone("Spine02");
            head = Bone("Head");
            leftArm = Bone("LeftArm");
            rightArm = Bone("RightArm");
            leftFore = Bone("LeftForeArm");
            rightFore = Bone("RightForeArm");
            relaxLeftSign = -Mathf.Sign(Bone("LeftHand").rest.x-leftFore.rest.x);
            relaxRightSign = -Mathf.Sign(Bone("RightHand").rest.x-rightFore.rest.x);
            left = new Paw { knee = Bone("LeftLeg"), ankle = Bone("LeftFoot"), restSole = leftSole };
            right = new Paw { knee = Bone("RightLeg"), ankle = Bone("RightFoot"), restSole = rightSole };
            // Safe in an editor before regenerating a pre-calibration prefab.
            if (crownHeight <= .01f)
            {
                crownHeight = .20f;
                left.restSole = new Vector3(left.ankle.rest.x,0f,left.ankle.rest.z);
                right.restSole = new Vector3(right.ankle.rest.x,0f,right.ankle.rest.z);
            }
            BindHands(Bone("LeftHand"),Bone("RightHand"));
            tailRoot = Bone("TailRoot");
            tailTip = Bone("TailTip");
            BindExpression();
            bound = true;
            ResetMotion();
        }

        // Wufeng pavers, tactile strip and coping are decorative subdivisions of one deck box.
        // Include the known render-plane offsets for this child only; never change world physics.
        static bool TrySurface(Vector3 p, float datum, out float floor, out Vector3 normal)
            => TrySurface(p,datum,out floor,out normal,out _);

        static bool TrySurface(Vector3 p, float datum, out float floor, out Vector3 normal, out float collisionY)
        {
            floor = collisionY = datum;
            normal = Vector3.up;
            Vector3 origin = new(p.x, datum + .059f, p.z);
            if (!Physics.Raycast(origin, Vector3.down, out var hit, .123f, ~0, QueryTriggerInteraction.Ignore)
                || hit.normal.y < .78f) return false;
            floor = collisionY = hit.point.y;
            normal = hit.normal;
            if (hit.collider is BoxCollider box && box.TryGetComponent<PlatformClearanceVolume>(out var platform) &&
                platform.spec.stationId == "wufeng" && Mathf.Abs(platform.spec.platformHeightAboveRail - .55f) < .001f)
            {
                float lateral = platform.transform.InverseTransformPoint(hit.point).x - box.center.x;
                float depth = .5f * box.size.x + lateral * platform.spec.lateralSign;
                float deck = Mathf.SmoothStep(.570f, .564f, Mathf.InverseLerp(.34f, .41f, depth));
                deck = Mathf.SmoothStep(deck, .546f, Mathf.InverseLerp(.741f, .821f, depth));
                floor += deck - platform.spec.platformHeightAboveRail;
            }
            return true;
        }

        public void AlignVisualFloor(Vector3 feet)
        {
            float lift = 0f;
            if (TrySurface(feet,feet.y,out var y,out _,out var collisionY))
                lift = (y-collisionY)*(1f-Mathf.InverseLerp(.012f,.135f,feet.y-collisionY));
            transform.localPosition = Vector3.up * lift;
        }

        public void ResetMotion()
        {
            if (bound)
            {
                // First-person switching or placement must not store an animated frame as bind.
                transform.localRotation = Quaternion.identity;
                hips.At(transform,Vector3.zero,Quaternion.identity);
                spine.Turn(transform,Quaternion.identity);
                head.Turn(transform,Quaternion.identity);
                leftArm.Turn(transform,Quaternion.identity);
                rightArm.Turn(transform,Quaternion.identity);
                leftFore.Turn(transform,Quaternion.identity);
                rightFore.Turn(transform,Quaternion.identity);
                leftHand.wrist.Turn(transform,Quaternion.identity);
                rightHand.wrist.Turn(transform,Quaternion.identity);
                tailRoot.Turn(transform,Quaternion.identity);
                tailTip.Turn(transform,Quaternion.identity);
                left.knee.At(transform,Vector3.zero,Quaternion.identity);
                right.knee.At(transform,Vector3.zero,Quaternion.identity);
                left.ankle.At(transform,Vector3.zero,Quaternion.identity);
                right.ankle.At(transform,Vector3.zero,Quaternion.identity);
            }
            left.planted = right.planted = left.swing = right.swing = false;
            phase = move = running = air = landing = bank = time = yawVelocity = headTurn = 0f;
            tailLead = tailLag = tailPitch = shoulderWeight = incline = startupLoad = catchWeight = 0f;
            elapsedStop = 1f;
            smoothVelocity = lastDrive = bodyMomentum = Vector3.zero;
            yaw = transform.eulerAngles.y;
            known = walkingLast = false;
            wasGrounded = true;
            ResetExpression();
        }

        static float Ease(float x) { x=Mathf.Clamp01(x); return x*x*(3f-2f*x); }
        static float Gain(float hz, float step) => 1f-Mathf.Exp(-hz*step);
        static Vector3 Flat(Vector3 v) { v.y=0f; return v; }

        public void Present(float speed, bool grounded, float vertical, float dt, WorldTraversal action, float progress)
        {
            Bind();
            var motor = transform.parent ? transform.parent.position : transform.position;
            float motorYaw = transform.parent ? transform.parent.eulerAngles.y : transform.eulerAngles.y;
            if (dt <= 0f && known && (motor-previousMotor).sqrMagnitude < .000002f) return;
            var driveDelta = Flat(motor-previousMotor);
            if (!known || dt<=0f || driveDelta.sqrMagnitude > .027f)
            {
                ResetMotion();
                yaw=motorYaw;
                previousMotor=motor;
                transform.rotation=Quaternion.Euler(0f,yaw,0f);
                Seed(ref left);
                Seed(ref right);
                known=true;
                driveDelta=Vector3.zero;
            }
            previousMotor=motor;
            dt=Mathf.Clamp(dt,0f,.08f);
            var velocity = dt>0f ? driveDelta/dt : Vector3.zero;
            var surface = transform.position;
            bool crossing = action.Kind != WorldTraversalKind.None;
            bool free = grounded && !crossing;
            bool walking = free && speed > .012f && velocity.sqrMagnitude > .00012f;
            bool heavy = appearance == MouseCrewLook.Shitou;
            bool wary = appearance == MouseCrewLook.Xiaosui;
            bool brisk = appearance == MouseCrewLook.Zisu;
            float heightScale = crownHeight / .20f;
            float airT = free || crossing ? 0f : 1f;
            time += dt;
            smoothVelocity=Vector3.Lerp(smoothVelocity,walking ? velocity : Vector3.zero,Gain(heavy ? 12f : 18f,dt));
            if (walking) lastDrive=velocity.normalized;
            float desiredYaw = walking ? Mathf.Atan2(velocity.x,velocity.z)*Mathf.Rad2Deg : motorYaw;
            float oldYaw = yaw;
            // Character facing eases behind the eye line; bound the peak body yaw separately
            // instead of matching the motor's immediate direction change or spinning on the sole.
            float yawCap = heavy ? 440f : wary ? 535f : brisk ? 570f : 505f;
            float aim = Mathf.SmoothDampAngle(yaw,desiredYaw,ref yawVelocity,heavy?.133f:.104f,yawCap*1.2f,dt);
            yaw = Mathf.MoveTowardsAngle(oldYaw,aim,yawCap*dt);
            if (dt > 0f && Mathf.Abs(Mathf.DeltaAngle(aim,yaw))>.0001f)
                yawVelocity=Mathf.DeltaAngle(oldYaw,yaw)/dt;
            transform.rotation = Quaternion.Euler(0f,yaw,0f);
            float headGoal = Mathf.Clamp(Mathf.DeltaAngle(yaw,desiredYaw),-27f,27f);
            headTurn=Mathf.Lerp(headTurn,headGoal*(wary?1f:.82f),Gain(27f,dt));
            float rate = dt>0f ? Mathf.DeltaAngle(oldYaw,yaw)/dt : 0f;
            bank = Mathf.Lerp(bank,Mathf.Clamp(rate/540f,-1f,1f)*Mathf.Clamp01(speed/.36f),Gain(12f,dt));
            if (free)
            {
                TrySurface(surface,motor.y,out _,out var n);
                var grade = -Vector3.Dot(n,transform.forward)/Mathf.Max(.78f,n.y);
                incline=Mathf.Lerp(incline,Mathf.Clamp(grade,-.30f,.30f),Gain(15f,dt));
            }
            else incline *= 1f-Gain(10f,dt);
            GroundEffort(velocity,free,dt,heavy,wary);
            var motion=Drive;
            float targetRun=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(motion.walk-.03f,motion.sprint,speed));
            running=Mathf.Lerp(running,walking?targetRun:0f,Gain(heavy?9f:13f,dt));
            move=Mathf.Lerp(move,walking ? Mathf.Lerp(.52f,1f,Mathf.InverseLerp(.13f,.48f,speed)) : 0f,
                Gain(walking ? (heavy?12f:17f) : 12f,dt));
            air=Mathf.Lerp(air,airT,Gain(19f,dt));
            landing=!wasGrounded && grounded ? 1f : landing*Mathf.Exp(-13f*dt);
            wasGrounded=grounded;

            float pace=Mathf.InverseLerp(.13f,motion.sprint,speed);
            // At a crawl take shorter steps, not a full-length loop played in slow motion.
            float stance=Mathf.Lerp(heavy?.61f:.578f,.426f,running);
            float travel=supportTravel*Mathf.Lerp(.72f,1.10f,pace);
            float stride=travel/stance;
            float delta=walking ? driveDelta.magnitude/stride : 0f;
            if (walking && !walkingLast)
            {
                // First weight transfer onto the opposite paw; shoulders and wrists follow through separately.
                bool leadLeft=brisk || wary;
                phase=Mathf.Repeat(stance-.005f+(leadLeft?0f:.5f),1f);
                left.swing=right.swing=false;
                elapsedStop=1f;
                startupLoad=1f;
            }
            if(!walking && walkingLast)
            {
                StartStop(ref left); StartStop(ref right);
                Vector3 dir=lastDrive.sqrMagnitude>.1f?lastDrive:transform.forward;
                leftFirst=left.swing!=right.swing ? left.swing : Vector3.Dot(left.sole-right.sole,dir)<0f;
                left.swing=right.swing=false;
                elapsedStop=0f;
            }
            walkingLast=walking;
            if (walking) phase=Mathf.Repeat(phase+delta,1f);
            else if (free) elapsedStop+=dt;
            else { elapsedStop=1f;left.swing=right.swing=false; }

            float step = Mathf.Sin(Tau*phase);
            float bop = step*step;
            float idle = (1f-move)*(1f-air);
            float breathing = Mathf.Sin(time*(heavy?3.1f:3.85f))*idle;
            float tuck = crossing ? Mathf.Sin(Mathf.PI*Mathf.Clamp01(progress)) : air;
            float lean = Mathf.Clamp(vertical,-1f,1f)*air;
            if(walking)
            {
                shoulderWeight=Mathf.Lerp(shoulderWeight,(left.planted == right.planted ? 0f : left.planted ? 1f : -1f),
                    Gain(13f,dt));
            }
            else shoulderWeight *= 1f-Gain(11f,dt);
            Vector3 muscular = Vector3.ClampMagnitude((smoothVelocity-(walking?velocity:Vector3.zero))*(heavy?.031f:.024f),.009f);
            bodyMomentum=Vector3.Lerp(bodyMomentum,transform.InverseTransformDirection(muscular),Gain(17f,dt));
            // Transfer weight over the waiting foot before raising the other. At contact,
            // soak up a small amount of impact through the hips rather than bounce the mesh.
            float preload = startupLoad * (brisk || wary ? -1f : 1f);
            startupLoad*=Mathf.Exp(-(heavy?14f:19f)*dt);
            catchWeight*=Mathf.Exp(-19f*dt);
            float crouch=(heavy?.0029f:.0022f)*landing + startupLoad*.0015f +
                catchWeight*move*(heavy?.00115f:.00085f);
            float side = Mathf.Sign(left.restSole.x)*(shoulderWeight*move + preload*.58f);
            float bodyY=(move*(.0010f + bop*(heavy?.0008f:.0013f)) + breathing*.00055f - crouch)*heightScale;
            float effort=free ? gaitPitch : 0f;
            float lateral=free ? gaitRoll : 0f;
            // Shift from pelvis to chest without moving the collision body, shoe locks or target handles.
            Vector3 body = bodyMomentum*.76f + new Vector3(side*.0029f*swagger+lateral*.00038f,
                bodyY-Mathf.Abs(effort)*.000083f*heightScale,.0009f*running+effort*.00030f*heightScale);
            if(crossing) body += Vector3.forward * (Blend(progress,.018f,.20f,.39f,.69f) * crownHeight*.165f);
            hips.At(transform,body,Quaternion.Euler(effort*.25f,0f,-lateral*.26f));
            float pitch = running*(heavy?2.8f:3.4f) + tuck*6.9f+landing*3.8f+incline*7.3f
                -bodyMomentum.z*118f + .74f*bop*move + effort + (crossing?8.5f*tuck:0f);
            float twist = -side*2.9f*swagger + headTurn*.24f;
            var torso=Quaternion.Euler(pitch,twist,-bank*4.6f-side*1.4f-lateral);
            spine.Turn(transform,torso);
            float quiet=idle*(1f-focus)*(1f-tuck);
            float look=Listen(time)*quiet;
            float idleGlance=look*(wary?8.2f:heavy?4.5f:6.3f)+breathing*.38f*(1f-focus);
            float sniff=ScentAt(time)*quiet;
            head.Turn(transform,Quaternion.Euler(pitch*.49f-effort*.32f-lean*3f+breathing*.68f
                -sniff*1.55f-Mathf.Abs(look)*1.45f,
                headTurn+idleGlance+side*.74f,-bank*2.8f-side*.8f-lateral*.20f-look*2.2f));
            float counter=Mathf.Cos(phase*Tau)*move*swagger;
            PoseNeutralArms(torso,side,counter,idle,tuck,bank,dt);
            TickExpression(dt,idle,tuck,crossing);

            float tailSignal=(-bank*(heavy?4.7f:5.6f)+Mathf.Sin(Tau*phase-.65f)*move*2.65f)*tailSwing;
            tailLead=Mathf.Lerp(tailLead,tailSignal,Gain(heavy?10f:15f,dt));
            tailLag=Mathf.Lerp(tailLag,tailLead,Gain(heavy?7f:10f,dt));
            tailPitch=Mathf.Lerp(tailPitch,free?Mathf.Clamp(-incline*52f,0f,14f):0f,Gain(15f,dt));
            float idleTail=Mathf.Sin(time*3.05f+(int)appearance*.3f)*.55f;
            tailRoot.Turn(transform,Quaternion.Euler(tailPitch,tailLead+idleTail,0f));
            tailTip.Turn(transform,Quaternion.Euler(tailPitch,tailLag*1.39f+idleTail*.63f,0f));

            ApplyPaw(ref left,phase,true);
            ApplyPaw(ref right,Mathf.Repeat(phase+.5f,1f),false);
            if(crossing) TraversalContact(action,progress,body);

            void Seed(ref Paw p)
            {
                p.sole=transform.TransformPoint(p.restSole);
                p.orientation=transform.rotation;
                p.stopOrigin=p.sole;
                p.stopRotation=p.orientation;
                p.planted=false;
            }
            void StartStop(ref Paw p) { p.stopOrigin=p.sole; p.stopRotation=p.orientation; }

            Quaternion GroundRotation(float heading, Vector3 normal)
            {
                Vector3 forward = Quaternion.Euler(0f,heading,0f)*Vector3.forward;
                return Quaternion.LookRotation(Vector3.ProjectOnPlane(forward,normal),normal);
            }

            Vector3 Strike(Paw p, float remaining)
            {
                float strikeYaw = yaw + Mathf.Clamp(Mathf.DeltaAngle(yaw,desiredYaw),-34f,34f)*.48f;
                var q=Quaternion.Euler(0f,strikeYaw,0f);
                Vector3 neutral=q*p.restSole;
                Vector3 widen=q*new Vector3(Mathf.Sign(p.restSole.x)*Mathf.Abs(bank)*.0033f,0f,0f);
                Vector3 forecast=velocity*remaining;
                return surface+neutral+widen+forecast+lastDrive*(travel*.48f);
            }

            void ApplyPaw(ref Paw paw,float u,bool isLeft)
            {
                Vector3 neutral=transform.TransformPoint(paw.restSole);
                Vector3 p=paw.sole;
                Quaternion foot=paw.orientation;
                float lift=0f, toe=0f, bend=0f;
                bool planted=false;
                if (walking)
                {
                    if (u < stance)
                    {
                        if(paw.swing)
                        {
                            // Begin the new contact at the phase boundary, even when a frame crosses it.
                            float overshoot=dt*Mathf.Clamp01(u/Mathf.Max(delta,.0001f));
                            catchWeight=Mathf.Lerp(.48f,1f,running);
                            var strike=Strike(paw,-overshoot);
                            p.x=strike.x;p.z=strike.z;
                            foot=Quaternion.Euler(0f,yaw+Mathf.Clamp(Mathf.DeltaAngle(yaw,desiredYaw),-25f,25f)*.55f,0f);
                        }
                        paw.swing=false;
                        planted=true;
                    }
                    else
                    {
                        if(!paw.swing)
                        {
                            paw.swingOrigin=p;
                            paw.swingRotation=foot;
                        }
                        paw.swing=true;
                        float t=Mathf.InverseLerp(stance,1f,u);
                        float timeLeft=(1f-u)*stride/Mathf.Max(.125f,speed);
                        Vector3 to=Strike(paw,timeLeft);
                        p=Vector3.Lerp(paw.swingOrigin,to,Ease(t));
                        var turnTo=Quaternion.Euler(0f,yaw+Mathf.Clamp(Mathf.DeltaAngle(yaw,desiredYaw),-25f,25f)*.55f,0f);
                        foot=Quaternion.Slerp(paw.swingRotation,turnTo,Ease(t));
                        float arc=Mathf.Sin(Mathf.PI*t);
                        bend=arc*arc;
                        lift=bend*toeClearance*(.79f+.52f*running);
                        toe=bend*(.48f-t)*13f;
                    }
                }
                else if (free)
                {
                    // Finish the in-flight step, let the loaded paw stay while weight transfers,
                    // then place the other paw quietly. No backward skid to a rigid idle pose.
                    float T=heavy?.169f:.135f;
                    bool first=isLeft==leftFirst;
                    float wait=first?0f:T*.88f;
                    float t=Mathf.Clamp01((elapsedStop-wait)/(first?T:T*.81f));
                    if(t<1f)
                    {
                        Vector3 dst=neutral+lastDrive*(first?.0037f:-.0020f)*heightScale;
                        p=Vector3.Lerp(paw.stopOrigin,dst,Ease(t));
                        foot=Quaternion.Slerp(paw.stopRotation,transform.rotation,Ease(t));
                        float travelTo=Flat(dst-paw.stopOrigin).magnitude;
                        float a=Mathf.Sin(Mathf.PI*t);
                        bend=a*a;
                        lift=bend*Mathf.Min(travelTo*.20f,first?.0051f:.0029f);
                        planted=t<=.001f && Mathf.Abs(paw.stopOrigin.y-surface.y)<.003f;
                    }
                    else
                    {
                        // The frame crossing touch-down still resolves to its prescribed landing position once.
                        if (elapsedStop < wait+(first?T:T*.81f)+dt)
                        {
                            p=neutral+lastDrive*(first?.0037f:-.0020f)*heightScale;
                            foot=transform.rotation;
                        }
                        planted = true;
                    }
                }
                else
                {
                    var pose=neutral+transform.forward*((isLeft?1f:-1f)*.010f*lean)+transform.right*
                        (Mathf.Sign(paw.restSole.x)*.002f*tuck);
                    p=pose;
                    foot=transform.rotation;
                    lift=toeClearance*tuck;
                    toe=tuck*7.0f;
                    bend=tuck;
                }
                if (free)
                {
                    bool hit=TrySurface(p,motor.y,out var ground,out var norm);
                    p.y=(hit?ground:surface.y)+lift;
                    foot=GroundRotation(foot.eulerAngles.y,norm);
                }
                else p.y=surface.y + lift;
                paw.sole=p;
                paw.orientation=foot;
                paw.planted=planted;
                foot*=Quaternion.Euler(toe,0f,0f);
                // Pivot a slope-adjusted foot at the planted sole, not its higher ankle.
                Vector3 ankleWorld=p-foot*(paw.restSole-paw.ankle.rest);
                Vector3 offset=transform.InverseTransformPoint(ankleWorld)-paw.ankle.rest;
                Vector3 knee=Vector3.Lerp(body,offset,.53f) + Vector3.forward*(.0042f*bend*heightScale);
                paw.knee.At(transform,knee,Quaternion.identity);
                paw.ankle.At(transform,offset,Quaternion.Inverse(transform.rotation)*foot);
            }
        }
    }
}



