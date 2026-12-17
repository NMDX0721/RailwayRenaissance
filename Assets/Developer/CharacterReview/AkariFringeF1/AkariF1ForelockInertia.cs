#if UNITY_EDITOR
using System;
using UnityEngine;

namespace RailwayRenaissance.AkariHairReview
{
    // F1 isolated early prototype: a true head-relative rotational spring on three
    // bones. No BlendShape or changes to the inherited H1 rear-chain solver.
    [DefaultExecutionOrder(3100)]
    public sealed class AkariF1ForelockInertia : MonoBehaviour
    {
        const float Step=1f/180f;
        static readonly float[] Rate={9.4f,10.2f,9.7f};
        static readonly float[] Gain={.85f,1f,.80f};
        readonly Vector2[] state=new Vector2[3],speed=new Vector2[3];
        readonly Quaternion[] rest=new Quaternion[3];
        Transform[] bones;
        Transform head,frame;
        Vector3 previousPosition, previousVelocity;
        Quaternion previousDirection;
        float constraint,accumulator,filteredForward;
        bool bound;
        int pause;
        public Vector3 Magnitudes=>new Vector3(state[0].magnitude,state[1].magnitude,state[2].magnitude);
        public void Bind(Transform[] targets,Transform actualHead,Transform actorFrame,float maxDeg)
        {
            if(bound||targets.Length!=3||!actualHead||!actorFrame||maxDeg<.64f||maxDeg>.65f)throw new ArgumentException("Unverified F1 input");
            head=actualHead;frame=actorFrame;bones=targets;constraint=maxDeg;
            for(int j=0;j<bones.Length;j++){if(!bones[j]||bones[j].parent!=head)throw new ArgumentException("F1 joint is not Head child");rest[j]=bones[j].localRotation;}
            previousPosition=frame.position;previousDirection=head.rotation;bound=true;
        }
        public void Hold(bool neutral){if(!bound)throw new InvalidOperationException();pause=neutral?2:1;}
        public void Resume(){pause=0;previousDirection=head.rotation;previousPosition=frame.position;previousVelocity=Vector3.zero;filteredForward=0;}
        void Apply()
        {
            for(int i=0;i<3;i++)
            {
                var s=pause==2?Vector2.zero:state[i];
                // Axis-angle ensures yaw+pitch combined never exceeds the audited cone.
                var axis=new Vector3(s.y,s.x,0);float angle=axis.magnitude;
                bones[i].localRotation=rest[i]*(angle>1e-7f?Quaternion.AngleAxis(angle,axis/angle):Quaternion.identity);
            }
        }
        void LateUpdate()
        {
            if(!bound)return;
            if(pause!=0){Apply();return;}
            float dt=Time.deltaTime;if(dt<=1e-5f)return;
            Vector3 displacement=frame.position-previousPosition;
            if(dt>.10f||displacement.sqrMagnitude>.16f)
            {
                Array.Clear(state,0,3);Array.Clear(speed,0,3);accumulator=0;Resume();Apply();return;
            }
            // Local angular change of the original head, and separate physical acceleration.
            Quaternion diff=Quaternion.Inverse(previousDirection)*head.rotation;
            var e=diff.eulerAngles;
            float yaw=Mathf.Clamp(Mathf.DeltaAngle(0,e.y)/dt,-180,180);
            float pitch=Mathf.Clamp(Mathf.DeltaAngle(0,e.x)/dt,-100,100);
            Vector3 v=displacement/dt;
            float acc=Mathf.Clamp(Vector3.Dot((v-previousVelocity)/dt,frame.forward),-12,12);
            filteredForward=Mathf.Lerp(filteredForward,acc,1-Mathf.Exp(-19f*dt));
            float brake=filteredForward<0?filteredForward*.40f:filteredForward;
            var cue=new Vector2(-yaw*.0065f,-pitch*.0038f+brake*.040f);
            cue=Vector2.ClampMagnitude(cue,constraint);
            accumulator=Mathf.Min(accumulator+dt,8*Step);
            while(accumulator>=Step)
            {
                accumulator-=Step;
                for(int i=0;i<3;i++)
                {
                    float k=Rate[i], ex=Mathf.Exp(-k*Step);
                    Vector2 delta=state[i]-cue*Gain[i], c=speed[i]+k*delta;
                    Vector2 val=cue*Gain[i]+(delta+c*Step)*ex;
                    speed[i]=(speed[i]-c*k*Step)*ex;
                    if(val.sqrMagnitude>constraint*constraint)
                    {
                        val=Vector2.ClampMagnitude(val,constraint);
                        float radial=Vector2.Dot(speed[i],val.normalized);
                        if(radial>0)speed[i]-=radial*val.normalized;
                    }
                    state[i]=val;
                }
            }
            previousDirection=head.rotation;previousPosition=frame.position;previousVelocity=v;Apply();
        }
        void OnDisable(){if(bound)for(int j=0;j<3;j++)if(bones[j])bones[j].localRotation=rest[j];}
    }
}

#endif

