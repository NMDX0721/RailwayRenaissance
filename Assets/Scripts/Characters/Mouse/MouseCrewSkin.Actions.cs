
using RailwayRenaissance.World;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    public sealed partial class MouseCrewSkin
    {
        [SerializeField] MouseCrewDriveProfile driveOverride;
        public MouseCrewDriveProfile Drive => driveOverride.IsSet ? driveOverride : MouseCrewDriveProfile.For(appearance);

        struct HandChain
        {
            public Joint shoulder, elbow, wrist;
            public Vector3 socketFromWrist;
            public float reach;
            public Vector3 Palm => wrist.node.position + wrist.node.rotation * socketFromWrist;
        }
        HandChain leftHand, rightHand;
        public float LeftLedgeError { get; private set; }
        public float RightLedgeError { get; private set; }
        public float LastPawMotionDegrees { get; private set; }
        bool leadClimb;

        void BindHands(Joint l, Joint r)
        {
            // Visible knuckle centers relative to wrist, from each bind mesh at calibrated size.
            // Blend centers keep the sockets in actual paws instead of on the outfit/cape.
            float x= Mathf.Sign(left.ankle.rest.x);
            var offsets = appearance switch
            {
                MouseCrewLook.Zisu => (new Vector3(-.0023f,.0065f,.0074f),new Vector3(-.0015f,.0081f,.0028f)),
                MouseCrewLook.Xiaosui => (new Vector3(-.0036f,.0084f,.0036f),new Vector3(.0118f,-.0004f,.0042f)),
                MouseCrewLook.Shitou => (new Vector3(.0008f,.0032f,.0232f), new Vector3(.0118f,-.0081f,.0109f)),
                _ => (new Vector3(-.0015f,.0062f,.0052f), new Vector3(.0017f,.0110f,-.0021f))
            };
            leftHand=Chain(leftArm,leftFore,l,offsets.Item1);
            rightHand=Chain(rightArm,rightFore,r,offsets.Item2);
            HandChain Chain(Joint a,Joint b,Joint c,Vector3 offset)
            {
                offset.x*=x;
                return new HandChain{ shoulder=a,elbow=b,wrist=c,
                    socketFromWrist=Quaternion.Inverse(c.bind)*offset,
                    reach=(a.rest-b.rest).magnitude+(b.rest-c.rest).magnitude };
            }
        }

        void PoseNeutralArms(Quaternion torso,float side,float counter,float idle,float tuck,float shoulderSway,float dt)
        {
            bool sharp=appearance==MouseCrewLook.Zisu;
            bool light=appearance==MouseCrewLook.Xiaosui;
            bool heavy=appearance==MouseCrewLook.Shitou;
            bool carries=appearance==MouseCrewLook.Doubao;
            // Relaxed walks aren't reprises of the character poster. A loaded paw (Doubao's
            // sculpted seed tray) is steadier, the other side alternates freely in a run.
            float power = (2.8f+running*8.6f)*counter;
            float shortArm = light ? .71f : heavy ? .55f : 1f;
            float follow = 1f-.80f*tuck;
            float brace = shoulderSway*1.2f;
            float idleFree=idle*(1f-tuck)*(1f-focus);
            float signL=IdlePawGesture(time,(int)appearance*.59f)*idleFree*(1f-pawHoldL);
            float signR=IdlePawGesture(time,3.19f+(int)appearance*.79f)*idleFree*(1f-pawHoldR);
            // An elbow gathers in a stride, then the wrist catches up. At a stop the hand
            // keeps part of the last swing, without changing the controller velocity.
            float recover=Mathf.Clamp(gaitPitch,-4.4f,8.5f)*follow;
            float look=Listen(time-.14f)*idleFree;
            float leftGoal=(power*(carries?.18f:1f)+signL*(carries?.42f:6.4f))*follow-tuck*8f;
            float rightGoal=(-power*shortArm+signR*(heavy||light?3.2f:5.7f))*follow-tuck*7f;
            settleL=Mathf.Lerp(settleL,leftGoal,Gain(heavy?21f:30f,dt));
            settleR=Mathf.Lerp(settleR,rightGoal,Gain(heavy?23f:32f,dt));
            Quaternion lp=torso*Quaternion.Euler(settleL-recover*(carries?.44f:.21f),brace+look*.98f,side*1.8f);
            Quaternion rp=torso*Quaternion.Euler(settleR-recover*.28f,brace*.72f-look*1.15f,-side*1.45f);
            leftArm.Turn(transform,lp);
            rightArm.Turn(transform,rp);
            float loweredL=heavy?8f+3f*idle:light?10f+3f*counter:0f;
            float loweredR=sharp?53f+7f*idle-5f*counter-18f*signR:carries?19f+6f*idle-5f*counter-7f*signR:0f;
            float liftL=heavy?31f+5f*idle-7f*signL:light?10f-4f*signL:0f;
            float liftR=light?3f-6f*signR:heavy?4f-5f*signR:0f;
            float flex=running*5.6f+Mathf.Abs(counter)*2.5f;
            // Shitou's hand extends along the forearm, not through the shoulder.
            // Bend forward around the corrected elbow rather than rotating his cloak.
            var elbowL=lp*Quaternion.Euler(carries?-settleL*.62f:(liftL-flex)*follow,
                heavy?2.5f:look*1.7f,relaxLeftSign*loweredL*follow);
            var elbowR=rp*Quaternion.Euler((liftR-.58f*flex)*follow,
                sharp?-relaxRightSign*5.6f:look*-1.5f,relaxRightSign*loweredR*follow);
            leftFore.Turn(transform,elbowL);
            rightFore.Turn(transform,elbowR);
            // Wrist lag follows each forearm instead of sharing the same rigid arm pose.
            // The sculpted seed tray remains supported while the free side articulates.
            float lagL=Mathf.Sin(Tau*phase+.73f)*move;
            float lagR=Mathf.Sin(Tau*phase+3.66f)*move;
            float freeL=(1f-pawHoldL)*follow, freeR=(1f-pawHoldR)*follow;
            float breathL=Mathf.Sin(time*3.11f+.17f)*idle;
            float breathR=Mathf.Sin(time*2.83f+1.43f)*idle;
            float wristPitchL=carries ? -2.1f*lagL-Mathf.DeltaAngle(0f,torso.eulerAngles.x)*.18f+signL*.8f :
                (4.6f+running*5.2f)*lagL+breathL*.83f+signL*4.6f;
            float wristPitchR=(light||heavy ? 4.5f+running*5.2f : 5.4f+running*5.3f)*lagR
                +breathR*.76f+signR*(light||heavy?2.2f:5.3f);
            wristL=Mathf.Lerp(wristL,wristPitchL+Mathf.Clamp((leftGoal-settleL)*.36f,-3f,3f),Gain(carries?21f:31f,dt));
            wristR=Mathf.Lerp(wristR,wristPitchR+Mathf.Clamp((rightGoal-settleR)*.38f,-3.2f,3.2f),Gain(32f,dt));
            leftHand.wrist.Turn(transform,elbowL*Quaternion.Euler(wristL*freeL,signL*3f*freeL,
                (lagL*(carries?.85f:2.25f)+signL*2f)*freeL));
            rightHand.wrist.Turn(transform,elbowR*Quaternion.Euler(wristR*freeR,signR*2.3f*freeR,
                (lagR*(light||heavy?1.3f:3f)-signR*2.2f)*freeR));
            LastPawMotionDegrees = Mathf.Abs(power);
        }

        public float HandSide(bool leftSide) => Mathf.Sign((leftSide?leftHand:rightHand).shoulder.rest.x);
        public Vector3 HandSocket(bool leftSide) => (leftSide?leftHand:rightHand).Palm;
        public Quaternion HandSocketRotation(bool leftSide)
        {
            HandChain a=leftSide?leftHand:rightHand;
            return a.wrist.node.rotation*Quaternion.Inverse(a.wrist.bind);
        }

        public float ReachMargin(bool leftSide,Vector3 target)
        {
            var a=leftSide?leftHand:rightHand;
            Quaternion fit=OrientPalm(a,target,6f,false);
            return a.reach-Vector3.Distance(a.shoulder.node.position,target-fit*a.socketFromWrist);
        }

        Quaternion OrientPalm(HandChain arm,Vector3 target,float pitch,bool climbing)
        {
            Quaternion neutral=transform.rotation*Quaternion.Euler(pitch,0f,0f)*arm.wrist.bind;
            // Xiaosui tucks this short, cross-body wrist inwards in the source mesh.
            // Let the palm roll toward the lip while climbing, without moving the shoulder.
            bool hook=climbing && appearance==MouseCrewLook.Xiaosui &&
                arm.wrist.node==rightHand.wrist.node;
            if(climbing&&!hook)return neutral;
            // Turn the gripping surface toward its approach vector rather than hold the
            // sculpted poster wrist roll. Clamp to preserve the original paw silhouette.
            Vector3 onPalm=neutral*arm.socketFromWrist;
            Vector3 approach=target-arm.shoulder.node.position;
            if(onPalm.sqrMagnitude<.000001f||approach.sqrMagnitude<.00002f)return neutral;
            var turn=Quaternion.FromToRotation(onPalm,approach);
            return Quaternion.RotateTowards(Quaternion.identity,turn,hook ? 19f : 34f)*neutral;
        }

        // Two-bone solve with a small anchored wrist socket. The socket is the contact point,
        // so an item stays fixed to the paw during both locomotion and manipulation.
        public float ReachPalm(bool leftSide, Vector3 target, float weight, float pitch=8f, bool climbing=false)
        {
            if(weight<=.0001f)return Vector3.Distance(HandSocket(leftSide),target);
            CueGrip(leftSide,weight);
            var a=leftSide?leftHand:rightHand;
            Quaternion current=a.wrist.node.rotation;
            Quaternion wanted=OrientPalm(a,target,pitch,climbing);
            Quaternion rotation=Quaternion.Slerp(current,wanted,weight);
            Vector3 picked=Vector3.Lerp(a.Palm,target,weight);
            Vector3 wrist=picked-rotation*a.socketFromWrist;
            float sign=Mathf.Sign(a.shoulder.rest.x);
            Vector3 pole=transform.right*sign*.95f-transform.up*(climbing?.22f:.72f)-transform.forward*.42f;
            CorridorProtagonist.SolveLimb(a.shoulder.node,a.elbow.node,a.wrist.node,wrist,pole);
            a.wrist.node.rotation=rotation;
            return Vector3.Distance(a.Palm,target);
        }

        public Vector3 CarrySocket(bool leftSide) => transform.TransformPoint(new Vector3(
            Mathf.Sign((leftSide?leftHand:rightHand).shoulder.rest.x) * crownHeight*.205f,
            crownHeight*.44f, crownHeight*.195f));

        public void AttendTo(Vector3 target,float weight)
        {
            focusCue=Mathf.Max(focusCue,weight);
            Vector3 d=transform.InverseTransformPoint(target)-head.rest;
            float aim=Mathf.Clamp(Mathf.Atan2(d.x,Mathf.Max(.011f,d.z))*Mathf.Rad2Deg,-23f,23f);
            float down=Mathf.Clamp(-Mathf.Atan2(d.y,Mathf.Sqrt(d.z*d.z+d.x*d.x))*Mathf.Rad2Deg,-8f,24f);
            spine.node.rotation=Quaternion.Slerp(spine.node.rotation,transform.rotation*
                Quaternion.Euler(down*.23f,aim*.31f,0f)*spine.bind,weight*.57f);
            head.node.rotation=Quaternion.Slerp(head.node.rotation,transform.rotation*
                Quaternion.Euler(down,aim,0f)*head.bind,weight*.75f);
        }

        void TraversalContact(WorldTraversal route,float t,Vector3 body)
        {
            bool vault=route.Kind==WorldTraversalKind.Vault;
            var f=route.Forward;
            var side=Vector3.Cross(Vector3.up,f);
            if(t<.045f) leadClimb=appearance is MouseCrewLook.Zisu or MouseCrewLook.Doubao;
            Vector3 ledge=route.Edge+f*.020f+Vector3.up*.0041f;
            float sidePaw=crownHeight*.112f;
            Vector3 lp=ledge+side*Mathf.Sign(leftHand.shoulder.rest.x)*sidePaw;
            Vector3 rp=ledge+side*Mathf.Sign(rightHand.shoulder.rest.x)*sidePaw;
            // Each hand lands on a fixed point on the horizontal top. A short paw catches
            // the near rim rather than reaching 2 cm into it. Do not move the collision edge,
            // the body route or the hand target while the paw is bearing weight.
            bool shortReach=appearance==MouseCrewLook.Xiaosui;
            if(!vault)
            {
                if(shortReach)rp-=f*.014f; // 6 mm inside the top
                else if(appearance==MouseCrewLook.Doubao)rp-=f*.007f;
            }
            float release=vault?.50f:.62f;
            float weightL=Blend(t,.045f,.22f,release-.13f,release);
            float weightR=shortReach&&!vault
                ? Blend(t,.078f,.246f,.341f,.493f)
                : Blend(t,.090f,.28f,release-.045f,release+.055f);
            LeftLedgeError=ReachPalm(true,lp,weightL,21f,true);
            RightLedgeError=ReachPalm(false,rp,weightR,19f,true);

            // Push from the vertical face before settling the leading hind paw onto the top;
            // the body stays on the path already validated by WorldTraversal.ClearPath.
            if(!vault)
            {
                Hind(ref left,leadClimb,.006f);
                Hind(ref right,!leadClimb,-.003f);
            }
            void Hind(ref Paw paw,bool lead,float tread)
            {
                if(t<.16f) return;
                float shift = Ease(Mathf.InverseLerp(lead?.62f:.73f,lead?.865f:.96f,t));
                float push = Blend(t,lead?.24f:.31f,lead?.42f:.49f,lead?.60f:.66f,lead?.74f:.84f);
                float y = Mathf.Clamp(transform.position.y+.017f,route.Start.y+.034f,route.Edge.y-.013f);
                float feetSide = Mathf.Sign(paw.restSole.x)*crownHeight*.09f;
                Vector3 face = route.Edge - f*.029f + side*feetSide;
                face.y=y;
                Vector3 landing = route.End + f*tread + side*feetSide+Vector3.up*.001f;
                Vector3 sole=Vector3.Lerp(Vector3.Lerp(paw.sole,face,push*.80f),landing,shift);
                Quaternion turn=transform.rotation*Quaternion.Euler(-push*(1f-shift)*22f,0f,0f);
                Vector3 offset=transform.InverseTransformPoint(sole-turn*(paw.restSole-paw.ankle.rest))-paw.ankle.rest;
                paw.knee.At(transform,Vector3.Lerp(body,offset,.52f)+Vector3.forward*(.0068f*push),Quaternion.identity);
                paw.ankle.At(transform,offset,Quaternion.Inverse(transform.rotation)*turn);
                paw.sole=sole;
                paw.orientation=turn;
            }
        }
        static float Blend(float t,float start,float arrive,float hold,float end)
            => Ease(Mathf.InverseLerp(start,arrive,t))*(1f-Ease(Mathf.InverseLerp(hold,end,t)));
    }
}

