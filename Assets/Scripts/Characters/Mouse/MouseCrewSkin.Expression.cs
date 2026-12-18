using System;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    public sealed partial class MouseCrewSkin
    {
        SkinnedMeshRenderer expressionMesh;
        int blinkIndexL=-1, blinkIndexR=-1, focusIndex=-1, curiousIndex=-1, mouthIndex=-1, palmIndexL=-1, palmIndexR=-1, scentIndex=-1;
        float scent, muzzle, settleL, settleR, wristL, wristR;
        float blinkClock, blinkAt, eyesL, eyesR, focus, curious, pawHoldL, pawHoldR;
        float focusCue, holdCueL, holdCueR, gaitPitch, gaitRoll;
        Vector3 lastExpressiveVelocity, accelerationFilter;
        bool velocityKnown;
        public float ForwardEffortDegrees => gaitPitch;
        public float TurnEffortDegrees => gaitRoll;
        public float BlinkLeft => eyesL;
        public float BlinkRight => eyesR;
        public float TaskFocus => focus;
        public bool HasLiveExpressions => expressionMesh && blinkIndexL>=0 && blinkIndexR>=0 && focusIndex>=0 && curiousIndex>=0;
        public Quaternion WristRotationInForearm(bool leftSide) =>
            (leftSide ? leftHand : rightHand).wrist.node.localRotation;

        public Vector3 VisibleSole(bool leftSide)
        {
            Paw item=leftSide ? left : right;
            return item.ankle.node.position+item.ankle.node.rotation*Quaternion.Inverse(item.ankle.bind)*
                (item.restSole-item.ankle.rest);
        }

        void BindExpression()
        {
            expressionMesh=GetComponentInChildren<SkinnedMeshRenderer>(true);
            if(!expressionMesh || !expressionMesh.sharedMesh) return;
            var mesh=expressionMesh.sharedMesh;
            for(int i=0;i<mesh.blendShapeCount;++i)
            {
                // Unity may qualify shape names with the object or BlendShape deformer.
                string label=mesh.GetBlendShapeName(i);
                if(label.EndsWith("RR_BlinkL",StringComparison.Ordinal)) blinkIndexL=i;
                else if(label.EndsWith("RR_BlinkR",StringComparison.Ordinal)) blinkIndexR=i;
                else if(label.EndsWith("RR_Focus",StringComparison.Ordinal)) focusIndex=i;
                else if(label.EndsWith("RR_Curious",StringComparison.Ordinal)) curiousIndex=i;
                else if(label.EndsWith("RR_SoftMouth",StringComparison.Ordinal)) mouthIndex=i;
                else if(label.EndsWith("RR_Scent",StringComparison.Ordinal)) scentIndex=i;
                else if(label.EndsWith("RR_PalmReleaseL",StringComparison.Ordinal)) palmIndexL=i;
                else if(label.EndsWith("RR_PalmReleaseR",StringComparison.Ordinal)) palmIndexR=i;
            }
        }

        void ResetExpression()
        {
            blinkClock=0f;
            settleL=settleR=wristL=wristR=scent=0f;
            muzzle=appearance==MouseCrewLook.Zisu?.79f:.72f;
            blinkAt=1.26f+(int)appearance*.27f;
            eyesL=eyesR=focus=curious=pawHoldL=pawHoldR=focusCue=holdCueL=holdCueR=gaitPitch=gaitRoll=0f;
            lastExpressiveVelocity=accelerationFilter=Vector3.zero;
            velocityKnown=false;
            ApplyShape(blinkIndexL,0f); ApplyShape(blinkIndexR,0f);
            ApplyShape(focusIndex,0f); ApplyShape(curiousIndex,0f); ApplyShape(mouthIndex,muzzle);
            ApplyShape(scentIndex,0f);
            ApplyShape(palmIndexL,0f); ApplyShape(palmIndexR,0f);
        }

        void ApplyShape(int index,float weight)
        {
            if(index>=0 && expressionMesh)
            {
                float amount=Mathf.Clamp01(weight)*100f;
                if(Mathf.Abs(expressionMesh.GetBlendShapeWeight(index)-amount)>.045f)
                    expressionMesh.SetBlendShapeWeight(index,amount);
            }
        }

        void CueGrip(bool leftSide,float weight)
        {
            if(leftSide) holdCueL=Mathf.Max(holdCueL,weight);
            else holdCueR=Mathf.Max(holdCueR,weight);
        }

        // Let the ears/head arrive before the paw. Two short samples with an actual pause in between
        // read as attention shifts; uninterrupted pendulum motion does not.
        float Listen(float elapsed)
        {
            float t=Mathf.Repeat(elapsed+(int)appearance*.39f,7.30f);
            return Blend(t,.38f,.60f,1.08f,1.55f)-.70f*Blend(t,3.79f,4.12f,4.63f,5.15f);
        }
        float ScentAt(float elapsed)
        {
            float t=Mathf.Repeat(elapsed+(int)appearance*.39f,7.30f);
            return Blend(t,.73f,.812f,.863f,.964f)+.76f*Blend(t,.993f,1.075f,1.098f,1.25f)
                +.61f*Blend(t,4.28f,4.39f,4.46f,4.62f);
        }

        void TickExpression(float dt,float idle,float tucking,bool climbing)
        {
            if(dt<=0f)return;
            focus=Mathf.Lerp(focus,Mathf.Max(focusCue,climbing?(.56f+.32f*tucking):0f),Gain(15f,dt));
            pawHoldL=Mathf.Lerp(pawHoldL,holdCueL,Gain(22f,dt));
            pawHoldR=Mathf.Lerp(pawHoldR,holdCueR,Gain(22f,dt));
            focusCue=holdCueL=holdCueR=0f;
            if(!HasLiveExpressions)return;

            blinkClock+=dt;
            float elapsed=blinkClock-blinkAt;
            bool leftFirst=(int)appearance%2==0;
            // Slightly longer closure for these two painted-eye rigs. A low-rate
            // render should still catch the shut lids without extending the blink
            // or synchronizing the 12 ms left/right lead.
            float reopen=appearance is MouseCrewLook.Xiaosui or MouseCrewLook.Doubao ? .097f : .082f;
            eyesL=BlinkEnvelope(elapsed-(leftFirst?0f:.012f),reopen);
            eyesR=BlinkEnvelope(elapsed-(leftFirst?.012f:0f),reopen);
            if(elapsed>.20f)
            {
                // Different, deterministic rhythms per look; no frame-dependent random flutter.
                float drift=(Mathf.Sin(blinkAt*2.03f+(int)appearance)*.5f+.5f);
                blinkAt+=Mathf.Lerp(2.07f,4.68f,drift)+(appearance==MouseCrewLook.Shitou?.65f:0f);
            }

            float quiet=idle*(1f-tucking)*(1f-focus);
            float effort=Mathf.Clamp01(Mathf.Max(Mathf.Abs(gaitPitch)*.082f,Mathf.Max(landing*.64f,tucking*.75f)));
            float listen=Mathf.Abs(Listen(time));
            float lifted=Mathf.Clamp01(listen+.28f*ScentAt(time));
            curious=Mathf.Lerp(curious,lifted*quiet,Gain(11f,dt));
            scent=Mathf.Lerp(scent,ScentAt(time)*quiet,Gain(28f,dt));
            // Same painted face, shorter eye slits and a calm closed-in smile. Release a
            // little on exertion or a gesture; at the bench, settle before the hand grips.
            float effortBrow=Mathf.Max(.27f*running,.39f*effort);
            float attention=Mathf.Max(focus*.91f,effortBrow);
            float clear=1f-Mathf.Max(eyesL,eyesR);
            float smile=appearance==MouseCrewLook.Zisu?.79f:.72f;
            float opening=.14f*running+.18f*effort+.15f*listen*quiet;
            muzzle=Mathf.Lerp(muzzle,Mathf.Lerp(smile-opening,.97f,focus),Gain(13f,dt));
            ApplyShape(blinkIndexL,eyesL);
            ApplyShape(blinkIndexR,eyesR);
            ApplyShape(focusIndex,attention*clear);
            ApplyShape(curiousIndex,curious*clear*(1f-attention)*.72f);
            ApplyShape(mouthIndex,muzzle);
            ApplyShape(scentIndex,scent*clear);
            // Only the palms free of a seed or tray have a small distal-pad release.
            // Closing morph is not layered onto the 2-bone contact pose.
            ApplyShape(palmIndexL,(1f-pawHoldL)*Mathf.Lerp(.24f,.74f,idle)*(1f-tucking*.66f));
            ApplyShape(palmIndexR,(1f-pawHoldR)*Mathf.Lerp(.24f,.74f,idle)*(1f-tucking*.66f));
        }

        static float BlinkEnvelope(float t,float reopen)
        {
            // Fast close, short hold, slightly slower release. The two eyes stay offset.
            if(t<=0f || t>=.155f) return 0f;
            return Ease(t/.048f)*(1f-Ease((t-reopen)/(reopen==.082f?.073f:.058f)));
        }

        void GroundEffort(Vector3 velocity,bool free,float dt,bool heavy,bool wary)
        {
            if(dt<=0f) return;
            Vector3 target=free&&velocityKnown ? Vector3.ClampMagnitude((velocity-lastExpressiveVelocity)/dt,7f) : Vector3.zero;
            lastExpressiveVelocity=velocity;
            velocityKnown=free;
            accelerationFilter=Vector3.Lerp(accelerationFilter,target,Gain(target.sqrMagnitude>.1f?15f:9.5f,dt));
            float forward=Vector3.Dot(accelerationFilter,transform.forward);
            float lateral=Vector3.Dot(accelerationFilter,transform.right);
            // The posture follows measured acceleration, not Shift or a permanent sprint lean.
            // Air, ledges, item grips and aiming use their own pose/contact systems.
            float enabled=free ? 1f-Mathf.Max(pawHoldL,pawHoldR)*.84f : 0f;
            float goal=Mathf.Clamp(forward*(heavy?2.2f:wary?2.55f:2.36f),-4.4f,heavy?8.6f:10.4f)*enabled;
            gaitPitch=Mathf.Lerp(gaitPitch,goal,Gain(free?15f:29f,dt));
            gaitRoll=Mathf.Lerp(gaitRoll,Mathf.Clamp(lateral*1.30f,-3.8f,3.8f)*enabled,Gain(free?18f:29f,dt));
        }

        static float IdlePawGesture(float t,float offset)
        {
            float u=Mathf.Repeat(t+offset,7.30f);
            return Ease((u-5.81f)/.31f)*(1f-Ease((u-6.23f)/.50f));
        }
    }
}
