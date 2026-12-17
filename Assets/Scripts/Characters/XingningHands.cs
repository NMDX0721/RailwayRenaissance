using RailwayRenaissance.World;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    [DefaultExecutionOrder(-70), RequireComponent(typeof(Animator))]
    public sealed class XingningHands : MonoBehaviour
    {
        sealed class Hand
        {
            public Transform wrist, arm, elbow;
            public readonly Transform[,] joint = new Transform[5,4];
            public readonly Quaternion[,] bind = new Quaternion[5,3];
            public readonly Vector3[,] axis = new Vector3[5,3];
            public readonly Vector3?[] custom = new Vector3?[5];
            public readonly float[] spread = new float[5];
            public Vector3 forward, across, palm;
            public float remaining, lift;
            Quaternion orientation = Quaternion.identity;
            public SharedHandPose pose;

            Quaternion upperFrame, lowerFrame, twistBase, twistEnd;
            Transform halfRoll, fullRoll, elbowCap;
            Quaternion restElbow, restCap, restWrist;
            Vector3 capOffset, sculptTip;
            public void Bind(Animator actor,bool left,SkinnedMeshRenderer skin)
            {
                wrist = actor.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                arm = actor.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                elbow = actor.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                // Use the mesh bind frame, independent of the current idle clip.
                var matrices = skin.sharedMesh.bindposes;
                var bones = skin.bones;
                Matrix4x4 Rest(Transform t) => matrices[System.Array.IndexOf(bones,t)].inverse;
                var upper = Rest(arm);
                var lower = Rest(elbow);
                Vector3 u = lower.GetColumn(3)-upper.GetColumn(3);
                Vector3 v = Rest(wrist).GetColumn(3)-lower.GetColumn(3);
                // FBX mesh-local arm lengths are about 0.002. Normalize before
                // crossing or LookRotation treats the hinge as a zero up vector.
                u.Normalize();
                v.Normalize();
                Vector3 hinge = Vector3.Cross(u,v).normalized;
                if (!left)
                {
                    // Right arm hangs almost straight in the sculpt. Use its
                    // thumb side as the flexor side instead of the slight bow.
                    var thumb = wrist.Find("XN_Right_Thumb_0");
                    Vector3 radial = Rest(thumb).GetColumn(3)-Rest(wrist).GetColumn(3);
                    hinge = Vector3.Cross(v,radial.normalized).normalized;
                }
                upperFrame = Quaternion.Inverse(Quaternion.LookRotation(u,hinge))*upper.rotation;
                lowerFrame = Quaternion.Inverse(Quaternion.LookRotation(v,hinge))*lower.rotation;
                string side = left ? "Left" : "Right";
                elbowCap = arm.Find("XN_Elbow_"+side);
                restCap = elbowCap.localRotation;
                capOffset = elbowCap.localPosition;
                sculptTip = Quaternion.Inverse(lower.rotation)*(u-v).normalized;
                restWrist = Quaternion.Inverse(lower.rotation)*Rest(wrist).rotation;
                restElbow = Quaternion.Inverse(upper.rotation)*lower.rotation;
                halfRoll = elbow.Find($"XN_Twist_{side}_1");
                fullRoll = elbow.Find($"XN_Twist_{side}_2");
                twistBase = halfRoll.localRotation;
                twistEnd = fullRoll.localRotation;
                for (int d=0;d<5;d++)
                {
                    Transform parent = wrist;
                    for (int j=0;j<4;j++)
                    {
                        parent = joint[d,j] = parent.Find($"XN_{side}_{(HandDigit)d}_{j}");
                        if (!parent) throw new System.InvalidOperationException($"Missing {side} digit {d}/{j}");
                    }
                    for (int j=0;j<3;j++)
                    {
                        bind[d,j] = Quaternion.Inverse(wrist.rotation)*joint[d,j].rotation;
                        axis[d,j] = wrist.InverseTransformDirection(joint[d,j+1].position-joint[d,j].position).normalized;
                    }
                }
                Vector3 Root(int d) => wrist.InverseTransformPoint(joint[d,0].position);
                across = (Root(4)-Root(1)).normalized;
                forward = Vector3.ProjectOnPlane(Root(2),across).normalized;
                palm = Vector3.Cross(forward,across);
                if (Vector3.Dot(palm,Root(0))<0) palm = -palm;
                forward = (forward+.28f*palm).normalized;
                palm = Vector3.ProjectOnPlane(palm,forward).normalized;
            }

            // Absolute segment corrections in degrees, fitted to the centres of
            // the straightened skin cross sections, not just the joint axes.
            static Vector3 ExtensionOffset(bool left, int d, bool lateral)
            {
                if (d==4)
                {
                    if (left) return lateral ? new Vector3(-7,3,12) : new Vector3(-1,-9,4);
                    return lateral ? new Vector3(3,9,8) : new Vector3(-6,-5,8);
                }
                if (d==3)
                {
                    if (left) return lateral ? new Vector3(4,-3,3) : new Vector3(0,-2,-5);
                    return lateral ? new Vector3(-8,5,8) : new Vector3(-6,-8,5);
                }
                if (d==2)
                {
                    if (left) return lateral ? new Vector3(0,-5,-8.5f) : new Vector3(-1,-3,10);
                    return lateral ? new Vector3(-7.5f,8,6.5f) : new Vector3(-5,-11,6);
                }
                if (left) return lateral ? new Vector3(-1,-2,-5) : new Vector3(0,3,5);
                return lateral ? new Vector3(-3.5f,4,2) : new Vector3(-4,-8,4);
            }

            public void Apply(Transform body,bool left,float dt,SharedHandPose automatic)
            {
                remaining = Mathf.Max(0,remaining-dt);
                var shape = remaining>0 ? pose : automatic;
                lift = Mathf.MoveTowards(lift,remaining>0 ? 1 : 0,dt*3.4f);
                halfRoll.localRotation = twistBase;
                fullRoll.localRotation = twistEnd;
                if (lift>0)
                {
                    float w = Mathf.SmoothStep(0,1,lift);
                    float sign = left ? -1 : 1;
                    bool peace = pose==SharedHandPose.Victory;
                    Vector3 upper = body.TransformDirection(sign*(peace ? .33f : .4f),-.88f,.39f);
                    Vector3 lower = body.TransformDirection(-sign*(peace ? .23f : .12f),.84f,.54f);
                    Vector3 hinge = Vector3.Cross(upper,lower);
                    var armTarget = Quaternion.LookRotation(upper,hinge)*upperFrame;
                    var elbowTarget = Quaternion.LookRotation(lower,hinge)*lowerFrame;
                    arm.rotation = Quaternion.Slerp(arm.rotation,armTarget,w);
                    elbow.localRotation = Quaternion.Slerp(elbow.localRotation,Quaternion.Inverse(armTarget)*elbowTarget,w);
                    // The scanned right palm is more cupped. Turn it slightly
                    // outward so the two folded fingers read as a pair.
                    Vector3 facing = peace ? (body.forward+(left ? .2f : .13f)*body.right).normalized :
                        pose==SharedHandPose.OpenPalm ? body.forward :
                        pose==SharedHandPose.ThumbsUp || pose==SharedHandPose.Point ? -sign*body.right : -body.forward;
                    var target = Quaternion.LookRotation(facing,body.up)*Quaternion.Inverse(Quaternion.LookRotation(palm,forward));
                    if (peace) target = Quaternion.AngleAxis(10,body.right)*Quaternion.AngleAxis(-sign*8, facing)*target;
                    if (pose==SharedHandPose.ThumbsUp)
                        target = Quaternion.LookRotation((body.forward+body.up*.32f).normalized,body.up)*
                            Quaternion.Inverse(Quaternion.LookRotation(forward,-across));
                    if (lift<=dt*3.4f && remaining>0) orientation = Quaternion.Inverse(body.rotation)*target;
                    orientation = Quaternion.Slerp(orientation,Quaternion.Inverse(body.rotation)*target,1-Mathf.Exp(-14*dt));
                    target = body.rotation*orientation;
                    facing = target*palm;
                    var forearm = (wrist.position-elbow.position).normalized;
                    // Roll is relative to the bind wrist, independent of the
                    // wrist keyframes in the underlying motion clip.
                    var source = elbow.rotation*restWrist;
                    var aligned = Quaternion.FromToRotation(source*forward,target*forward)*source;
                    float twist = Vector3.SignedAngle(aligned*palm,facing,target*forward);
                    float roll = w*Mathf.Clamp(twist,-154f,154f);
                    Vector3 axisLocal = elbow.InverseTransformDirection(forearm);
                    halfRoll.localRotation = Quaternion.AngleAxis(.5f*roll,axisLocal)*twistBase;
                    fullRoll.localRotation = Quaternion.AngleAxis(roll,axisLocal)*twistEnd;
                    wrist.rotation = Quaternion.Slerp(wrist.rotation,target,w);
                }
                var deltaElbow = elbow.localRotation*Quaternion.Inverse(restElbow);
                elbowCap.localRotation = Quaternion.Slerp(Quaternion.identity,deltaElbow,.5f)*restCap;
                if (left)
                {
                    // Offset the raised sculpt's projecting tip back towards
                    // the forearm centreline as the joint straightens.
                    float extension = Mathf.InverseLerp(90,155,Vector3.Angle(arm.position-elbow.position,wrist.position-elbow.position));
                    Vector3 axis = (wrist.position-arm.position).normalized;
                    var protrusion = Vector3.ProjectOnPlane(elbowCap.rotation*sculptTip,axis);
                    elbowCap.localPosition = capOffset-arm.InverseTransformVector(protrusion*(.015f*extension));
                }
                float blend = 1-Mathf.Exp(-18*dt);
                for (int d=0;d<5;d++)
                {
                    var digit = (HandDigit)d;
                    var angles = custom[d] ?? WorldCharacterMotionLibrary.SampleHandCurl(shape,digit);
                    bool closed = shape==SharedHandPose.Fist || shape==SharedHandPose.MiddleFinger ||
                                  shape==SharedHandPose.Point || shape==SharedHandPose.Victory || shape==SharedHandPose.ThumbsUp;
                    if (!custom[d].HasValue && closed && d>0 && angles.x>30)
                        angles = new Vector3(65+(d-1)*3,79,43);
                    bool extended = !custom[d].HasValue &&
                        ((shape==SharedHandPose.OpenPalm && d>0) ||
                        (shape==SharedHandPose.MiddleFinger && d==2) ||
                        (shape==SharedHandPose.Victory && (d==1 || d==2)));
                    if (extended) angles = new Vector3(0,1,1);
                    if (shape==SharedHandPose.Victory && !custom[d].HasValue)
                    {
                        if (d==0) angles = left ? new Vector3(12,40,28) : new Vector3(43,25,22);
                        if (d==3) angles = left ? new Vector3(69,80,49) : new Vector3(54,94,68);
                        if (d==4) angles = left ? new Vector3(67,78,50) : new Vector3(59,86,76);
                    }
                    if (shape==SharedHandPose.Pinch && d==1 && !custom[d].HasValue)
                        angles = new Vector3(40,73,49);
                    float fan = custom[d].HasValue ? spread[d] :
                        shape==SharedHandPose.Victory && (d==1 || d==2) ? (d==1 ? -18 : 15) :
                        (d-2.4f)*(shape==SharedHandPose.OpenPalm ? 5 : closed ? 0 : 2);

                    var line = Quaternion.AngleAxis(fan,Vector3.Cross(forward,across))*forward;
                    var bend = palm;
                    if (shape==SharedHandPose.Victory && !custom[d].HasValue && d>=3)
                    {
                        // Fold towards the thenar pad. Rotating the spread alone
                        // sends the last segment outwards once curl exceeds 90°.
                        line = forward;
                        bend = (palm-across*(d==4 ? (left ? .15f : .055f) : .12f)).normalized;
                    }
                    if (d==0)
                    {
                        float opposition = WorldCharacterMotionLibrary.ThumbOpposition(shape)*Mathf.Deg2Rad;
                        line = (forward-.52f*across+(0.32f+Mathf.Sin(opposition))*palm).normalized;
                        if (shape==SharedHandPose.Pinch) line = (forward+.67f*palm-.41f*across).normalized;
                        if (closed && shape!=SharedHandPose.ThumbsUp) line = (forward*.72f+1.12f*palm-.28f*across).normalized;
                        if (shape==SharedHandPose.Victory) line = (forward+(left ? 1.46f : 1.06f)*palm).normalized;
                        bend = Vector3.ProjectOnPlane(across,line).normalized;
                        if (shape==SharedHandPose.ThumbsUp) line = (forward*.32f-across).normalized;
                        if (custom[d].HasValue)
                        {
                            line = Quaternion.AngleAxis(fan,Vector3.Cross(forward,across))*line;
                            bend = Vector3.ProjectOnPlane(across,line).normalized;
                        }
                    }
                    float curl = 0;
                    for (int j=0;j<3;j++)
                    {
                        curl += angles[j]*Mathf.Deg2Rad;
                        float pitch = curl;
                        if (extended)
                        {
                            float yaw = fan+ExtensionOffset(left,d,true)[j];
                            line = Quaternion.AngleAxis(yaw,Vector3.Cross(forward,across))*forward;
                            pitch += ExtensionOffset(left,d,false)[j]*Mathf.Deg2Rad;
                        }
                        var direction = line*Mathf.Cos(pitch)+bend*Mathf.Sin(pitch);
                        // Bring the thumb pad back towards the folded digits
                        // without swinging its base through the thenar pad.
                        if (shape==SharedHandPose.Victory && d==0 && j==2 && !custom[d].HasValue)
                            direction = (direction-palm*(left ? .31f : .95f)+.22f*forward).normalized;
                        if (shape==SharedHandPose.Victory && d==4 && !custom[d].HasValue)
                            direction = (direction-across*(left ? .045f : .035f)).normalized;
                        var hinge = Vector3.Cross(line,bend);
                        var restHinge = d==0 ? hinge : Vector3.Cross(forward,palm);
                        var rotation = Quaternion.LookRotation(direction,hinge)*
                            Quaternion.Inverse(Quaternion.LookRotation(axis[d,j],restHinge))*bind[d,j];
                        var bone = joint[d,j];
                        var local = Quaternion.Inverse(bone.parent.rotation)*wrist.rotation*rotation;
                        bone.localRotation = Quaternion.Slerp(bone.localRotation,local,blend);
                    }
                }
            }
        }

        readonly Hand right = new Hand(), left = new Hand();
        Animator actor;
        void Start()
        {
            actor = GetComponent<Animator>();
            var skin = System.Array.Find(GetComponentsInChildren<SkinnedMeshRenderer>(),s=>s.name=="BodyBase");
            left.Bind(actor,true,skin);
            right.Bind(actor,false,skin);
        }

        public bool Play(SharedHandPose pose,bool leftHand=false,float seconds=2.4f)
        {
            if (!isActiveAndEnabled || !actor || !actor.isInitialized) return false;
            var hand = leftHand ? left : right;
            System.Array.Clear(hand.custom,0,5);
            hand.pose = pose;
            hand.remaining = pose==SharedHandPose.Relaxed ? 0 : seconds;
            return true;
        }

        public void SetDigit(bool leftHand,HandDigit digit,Vector3? degrees,float spread=0)
        {
            var hand = leftHand ? left : right;
            hand.custom[(int)digit] = degrees;
            hand.spread[(int)digit] = Mathf.Clamp(spread,-22,22);
        }

        void LateUpdate()
        {
            if (!actor.isActiveAndEnabled || !actor.isInitialized) return;
            var state = actor.GetCurrentAnimatorStateInfo(0);
            var automatic = state.IsName("Run") ? SharedHandPose.PowerGrip :
                state.IsName("Wave") ? SharedHandPose.OpenPalm : SharedHandPose.Relaxed;
            right.Apply(transform,false,Time.deltaTime,automatic);
            left.Apply(transform,true,Time.deltaTime,SharedHandPose.Relaxed);
        }
    }
}
