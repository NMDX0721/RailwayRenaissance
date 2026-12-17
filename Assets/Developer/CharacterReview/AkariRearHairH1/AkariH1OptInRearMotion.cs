#if UNITY_EDITOR

using System;
using UnityEngine;

namespace RailwayRenaissance.AkariHairReview
{
    // Opt-in proof component for a duplicated Akari review actor. Not a cloth simulator:
    // three overdamped/near-critically-damped angular joints tracking inertial inputs.
    [DefaultExecutionOrder(3000)]
    public sealed class AkariH1OptInRearMotion : MonoBehaviour
    {
        const float Step = 1f / 120f;
        static readonly float[] Freq={5.2f,4.1f,3.15f}, Zeta={.90f,.82f,.77f};
        static readonly float[] Caps={.7f,1.5f,2.4f}, Lags={.20f,.60f,1f};
        readonly Vector2[] x=new Vector2[3], velocity=new Vector2[3];
        readonly Transform[] joints=new Transform[3];
        readonly Quaternion[] rest=new Quaternion[3];
        Transform frame, head, chest;
        Behaviour inheritedRearSpring;
        bool previousSpring, ready;
        int cameraHold;
        public void HoldForCamera(bool neutral)
        {
            if(!ready)throw new InvalidOperationException("Unbound H1 still comparison request");
            cameraHold=neutral?2:1;
        }
        public void ReleaseCameraHold(){cameraHold=0;}

        float fraction, lastYaw, lastPitch,speed;
        Vector3 lastPosition;
        public Vector3 Degrees => new Vector3(x[0].magnitude,x[1].magnitude,x[2].magnitude);

        public void Bind(Animator actor,Transform baseFrame,Behaviour oldRearSpring)
        {
            if(!actor || !actor.isHuman || !baseFrame || !oldRearSpring || ready)
                throw new ArgumentException("H1 requires an explicit Akari trial actor and its verified single rear chain.");
            frame=baseFrame;head=actor.GetBoneTransform(HumanBodyBones.Head);
            chest=actor.GetBoneTransform(HumanBodyBones.UpperChest)??actor.GetBoneTransform(HumanBodyBones.Chest);
            if(!head || !chest)throw new InvalidOperationException("Missing anchor");
            var children=actor.GetComponentsInChildren<Transform>(true);
            for(int i=0;i<3;i++)
            {
                joints[i]=Array.Find(children,t=>t.name=="Hair_Back_C_0"+(i+1));
                if(!joints[i])throw new InvalidOperationException("Expected the original 3-bone rear tail");
                rest[i]=joints[i].localRotation;
            }
            inheritedRearSpring=oldRearSpring;previousSpring=inheritedRearSpring.enabled;
            inheritedRearSpring.enabled=false;
            lastYaw=chest.eulerAngles.y;lastPitch=head.localEulerAngles.x;lastPosition=frame.position;
            ready=true;
        }

        static void Solve(ref Vector2 offset,ref Vector2 vel,Vector2 target,float f,float z)
        {
            float wn=2*Mathf.PI*f, a=wn*z, b=wn*Mathf.Sqrt(1-z*z);
            float ex=Mathf.Exp(-a*Step), cs=Mathf.Cos(b*Step), si=Mathf.Sin(b*Step);
            var initial=offset-target;
            offset=target+ex*(initial*cs+(vel+a*initial)*si/b);
            vel=ex*(vel*cs-(a*vel+wn*wn*initial)*si/b);
        }

        void LateUpdate()
        {
            if(!ready)return;
            if(cameraHold!=0)
            {
                for(int i=0;i<3;i++)joints[i].localRotation=rest[i]*(cameraHold==2?Quaternion.identity:Quaternion.Euler(x[i].y,x[i].x,0));
                return;
            }
            float dt=Time.deltaTime;
            if(dt<=0f)return;
            float yaw=chest.eulerAngles.y, pitch=head.localEulerAngles.x;
            Vector3 delta=Vector3.ProjectOnPlane(frame.position-lastPosition,Vector3.up);
            if(delta.sqrMagnitude>.25f || dt>.13f)
            {
                Array.Clear(x,0,3);Array.Clear(velocity,0,3);fraction=0;
                speed=0;lastYaw=yaw;lastPitch=pitch;lastPosition=frame.position;
            }
            float groundSpeed=delta.magnitude/dt;
            float rawAccel=(groundSpeed-speed)/Mathf.Max(dt,.011f);
            speed=Mathf.Lerp(speed,groundSpeed,1f-Mathf.Exp(-14f*dt));
            float impulse=Mathf.Clamp(rawAccel*.17f,-1f,1f); // measured hard-brake range only
            if(impulse<0f)impulse*=.35f; // selective braking dissipation; ordinary run and turning untouched
            float yawRate=Mathf.Clamp(Mathf.DeltaAngle(lastYaw,yaw)/dt,-180f,180f);
            float pitchRate=Mathf.Clamp(Mathf.DeltaAngle(lastPitch,pitch)/dt,-90f,90f);
            Vector2 target=new Vector2(-.0062f*yawRate,-.009f*pitchRate-.67f*impulse);
            lastYaw=yaw;lastPitch=pitch;lastPosition=frame.position;
            fraction=Mathf.Min(fraction+dt,.08333f);
            while(fraction>=Step)
            {
                for(int i=0;i<3;i++)
                {
                    Solve(ref x[i],ref velocity[i],target*Lags[i],Freq[i],Zeta[i]);
                    float q=Mathf.Min(1f,Caps[i]/Mathf.Max(.00001f,x[i].magnitude));
                    x[i]*=q;velocity[i]*=q;
                }
                fraction-=Step;
            }
            // Never read last applied rotation as input. Bind pose is always the base.
            // Remaining front/cap textures and blink state never drive these joint rotations.
            for(int i=0;i<3;i++)
                if(joints[i]) joints[i].localRotation=rest[i]*Quaternion.Euler(x[i].y,x[i].x,0);
        }

        public void WithNeutralTail(Action capture)
        {
            if(!ready||capture==null)throw new ArgumentException("Unbound H1 capture");
            var local=new Quaternion[3];
            try
            {
                for(int i=0;i<3;i++){local[i]=joints[i].localRotation;joints[i].localRotation=rest[i];}
                capture();
            }
            finally
            {
                for(int i=0;i<3;i++)joints[i].localRotation=local[i];
            }
        }

        void OnDisable()
        {
            if(!ready)return;
            for(int i=0;i<3;i++)if(joints[i])joints[i].localRotation=rest[i];
            if(inheritedRearSpring)inheritedRearSpring.enabled=previousSpring;
            ready=false;
        }
    }
}



#endif
