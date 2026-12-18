
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailwayRenaissance.Cab;
using RailwayRenaissance.Characters;
using RailwayRenaissance.World;
using RailwayRenaissance.UI.Interact;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class MouseCrewExpressiveReview
{
    const string Flag="MouseCrew.PlayExpressiveReview";
    const float Dt=.02f;
    static string output;
    static double deadline;
    static int role, stage, step, row, errors, firstRole, lastRole;
    static WufengCorridorTrainBridge bridge;
    static CorridorMouseAvatar avatar;
    static MouseCrewPractice practice;
    static MouseCrewSkin skin;
    static Camera cam;
    static Keyboard keyboard;
    static InputSettings inputSaved, inputTemporary;
    static bool runInBackground;
    static Vector3 placement, prior, leapFrom;
    static float walk, full, maxH, jumpDistance, rise, leftGap, rightGap, carryDistance, firstRunSpeed, arm, liftTime;
    static bool airSeen;
    static StreamWriter data, measures;
    static float peakPitch, settlePitch, brakePitch, turnRoll, first, timeTo90, peakL, peakR, shutL, shutR, maxFocus, neutralAfter;
    static Quaternion restL, restR;
    static Vector3 lastL,lastR,lastPos;
    static bool contactL,contactR, calmed;
    static List<float> slip=new();
    static int blinkFrame;
    static bool captureScreens, natural, brief;
    static int selectTick, refreshedAt = -1, simultaneous;
    static float bothGap;
    static StreamWriter surfaces;
    static Mesh scratch;
    static int[] palmR, palmL;
    static float restHeight;
    static SkinnedMeshRenderer bodyMesh;
    static MouseCrewLook[] roles={MouseCrewLook.Zisu,MouseCrewLook.Xiaosui,MouseCrewLook.Shitou,MouseCrewLook.Doubao};

    static MouseCrewExpressiveReview()
    { if(Application.isBatchMode&&SessionState.GetBool(Flag,false)) Arm(); }

    public static void Batch()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch-only integration review.");
        if(!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/World/MouseCrew/PracticeRadio.prefab"))
            MouseCrewPracticeAssets.Build();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-reuseCrewShapes")<0)
            MouseCrewImport.Build();
        EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity");
        SessionState.SetBool(Flag,true);
        Arm();
        EditorApplication.EnterPlaymode();
    }

    static void Arm()
    {
        var args=Environment.GetCommandLineArgs();
        captureScreens=Array.IndexOf(args,"-crewNoScreens")<0;
        natural=Array.IndexOf(args,"-crewNatural")>=0;
        brief=Array.IndexOf(args,"-crewBrief")>=0;
        output=args[Array.IndexOf(args,"-mouseCrewOut")+1];
        firstRole=0; lastRole=roles.Length-1;
        int range=Array.IndexOf(args,"-mouseCrewOnly");
        if(range>=0 && Enum.TryParse<MouseCrewLook>(args[range+1],out var selected))
        {
            int i=Array.IndexOf(roles,selected);
            if(i>=0)firstRole=lastRole=i;
        }
        deadline=EditorApplication.timeSinceStartup+510;
        EditorApplication.update-=Tick;
        EditorApplication.update+=Tick;
    }

    static void Tick()
    {
        try
        {
            if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("Mouse test replay");
            if(!Application.isPlaying||Time.frameCount<12) return;
            if(!bridge)
            {
                Time.captureDeltaTime=Dt;
                bridge=Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
                if(!bridge)throw new Exception("Wufeng bridge missing");
                cam=Camera.main;
                cam.transform.rotation=Quaternion.identity;
                if(!bridge.StepOffTrain())throw new Exception("X path cannot disembark");
                bridge.SetMouseScale(true);bridge.SetThirdPerson(true);
                avatar=bridge.MouseAvatarTransform.GetComponent<CorridorMouseAvatar>();
                practice=bridge.GetComponent<MouseCrewPractice>();
                if(!practice||!avatar)throw new Exception("Gameplay attachment absent");
                bridge.enabled=false;
                CabHands.Suppressed=true;
                placement=avatar.transform.position+Vector3.right*1.34f;
                inputSaved=InputSystem.settings;
                inputTemporary=Object.Instantiate(inputSaved);
                inputTemporary.hideFlags=HideFlags.HideAndDontSave;
                inputTemporary.updateMode=InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
                inputTemporary.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                inputTemporary.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings=inputTemporary;
                runInBackground=Application.runInBackground;
                Application.runInBackground=true;
                keyboard=InputSystem.AddDevice<Keyboard>("MouseCrewReview");
                keyboard.MakeCurrent();
                data=new StreamWriter(Path.Combine(output,"skills.csv"));
                data.WriteLine("look,stage,step,motor_speed,pos_x,pos_y,pos_z,climb,right_gap_mm,left_gap_mm,tuneAngle,items,land");
                measures=new StreamWriter(Path.Combine(output,"expressive.csv"));
                measures.WriteLine("look,stage,step,speed,forwardDeg,sideDeg,blinkL,blinkR,leftWristDeg,rightWristDeg,focus,leftHeelSlipMM,rightHeelSlipMM");
                if(natural)
                {
                    surfaces=new StreamWriter(Path.Combine(output,"surfaces.csv"));
                    surfaces.WriteLine("look,stage,step,frame,hand,task,socketSurfaceMM,targetSurfaceMM,targetSocketMM,soleLDepthMM,soleRDepthMM,meshYMinMM,palmSpanMM,leftPadN,rightPadN");
                    scratch=new Mesh();
                    selectTick=0;
                }
                role=firstRole;
                stage=step=row=0;
            }
            if(stage==0)
            {
                if(natural)
                {
                    if(selectTick==0)ResetAtPlatform();
                    // Exercise the actual bracket key path in CorridorMouseAvatar.Update.
                    int tap=selectTick%10;
                    if(tap==0)Keys(Key.RightBracket);
                    if(tap==5)Keys();
                    if(++selectTick<10*(role+1))return;
                    selectTick=0;
                    if(avatar.Appearance!=roles[role])
                        throw new Exception("Bracket selection: expected "+roles[role]+", saw "+avatar.Appearance);
                    Debug.Log($"NATURAL_KEYS {avatar.Appearance} bracket={role+1} native camera distance={bridge.ThirdPersonDistance:F2}");
                }
                else ResetAtPlatform();
                if(!avatar.TrySelectAppearance(roles[role]))throw new Exception("Look select failed "+roles[role]);
                skin=avatar.AlternateSkin;
                if(natural) IndexBindPose();
                walk=full=maxH=jumpDistance=rise=carryDistance=firstRunSpeed=arm=liftTime=0f;
                leftGap=rightGap=bothGap=1f;airSeen=false;simultaneous=0;
                if(!skin || !skin.HasLiveExpressions) throw new Exception("No bound expressions: "+roles[role]);
                peakPitch=settlePitch=brakePitch=turnRoll=first=timeTo90=peakL=peakR=shutL=shutR=maxFocus=neutralAfter=0f;
                slip.Clear();contactL=contactR=calmed=false;
                blinkFrame=0;
                restL=skin.WristRotationInForearm(true);restR=skin.WristRotationInForearm(false);
                lastPos=avatar.transform.position;
                Go(14);
                return;
            }

            var actual=avatar.transform.position;
            int previousStage=stage;
            switch(stage)
            {
                case 14:
                    Motor(step<3?Vector2.zero:Vector2.up,true);
                    if(step==3) first=Speed(actual);
                    if(step>=3&&timeTo90==0f&&Speed(actual)>=skin.Drive.sprint*.9f)
                        timeTo90=(step-2)*Dt;
                    peakPitch=Mathf.Max(peakPitch,skin.ForwardEffortDegrees);
                    if(step>=32)settlePitch=Mathf.Max(settlePitch,Mathf.Abs(skin.ForwardEffortDegrees));
                    if(step>=7&&step<=32&&step%2!=0)Capture("start");
                    if(step>=38)Go(15);
                    break;
                case 15:
                    Motor(step<18 ? Vector2.right : Vector2.zero,true);
                    turnRoll=Mathf.Max(turnRoll,Mathf.Abs(skin.TurnEffortDegrees));
                    if(step>18)brakePitch=Mathf.Min(brakePitch,skin.ForwardEffortDegrees);
                    if(step>=0&&step<=26&&step%2==0)Capture("turn-stop");
                    if(step>=33)Go(16);
                    break;
                case 16:
                    Motor(Vector2.zero,false);
                    shutL=Mathf.Max(shutL,skin.BlinkLeft);shutR=Mathf.Max(shutR,skin.BlinkRight);
                    if(blinkFrame>0&&blinkFrame<12)
                    {
                        Capture("eye-live",true);
                        blinkFrame++;
                    }
                    else if(blinkFrame==0 && skin.BlinkLeft+skin.BlinkRight>.03f)
                    {
                        Capture("eye-live",true);
                        blinkFrame=1;
                    }
                    if(step==0)Capture("eye-open",true);
                    if(step>=108 && blinkFrame>=12 || step>=180)
                    {
                        slip.Sort();
                        float p95=slip.Count>1?slip[(int)((slip.Count-1)*.95f)]:1000f;
                        Debug.Log($"EXPRESSIVE_MOTOR {skin.appearance} initial={first:F4}mps t90={timeTo90:F2}s pitch={peakPitch:F2}/{settlePitch:F2}/{brakePitch:F2}deg turn={turnRoll:F2} wrists={peakL:F2}/{peakR:F2}deg blink={shutL:F3}/{shutR:F3} plantP95={p95:F3}mm n={slip.Count}");
                        float firstPush=first/(skin.Drive.acceleration*1.13f*Dt);
                        if(firstPush<.49f || firstPush>.71f || timeTo90<.12f || timeTo90>.62f || peakPitch<3f || settlePitch>1.8f ||
                            brakePitch>-1.2f || turnRoll<1.0f || peakL<2f || peakR<2f || Mathf.Min(shutL,shutR)<.91f || p95>4.5f)
                            errors++;
                        ResetAtPlatform();
                        Go(1);
                    }
                    break;
                case 1:
                    Motor(Vector2.up,false);
                    walk=Mathf.Max(walk,Speed(actual));
                    if(step>=31)Go(2);
                    break;
                case 2:
                    Motor(Vector2.up,true);
                    full=Mathf.Max(full,Speed(actual));
                    if(step==1)firstRunSpeed=Speed(actual);
                    arm=Mathf.Max(arm,skin.LastPawMotionDegrees);
                    if(step>=28)
                    {
                        leapFrom=avatar.transform.position;
                        Go(3);
                    }
                    break;
                case 3:
                    Motor(Vector2.up,true,step==0);
                    var delta=avatar.transform.position-leapFrom;
                    maxH=Mathf.Max(maxH,delta.y);
                    if(delta.y>.014f)airSeen=true;
                    if(airSeen&&delta.y<.0025f || step>=46)
                    {
                        jumpDistance=Vector3.ProjectOnPlane(delta,Vector3.up).magnitude;
                        Debug.Log($"SKILLS_DRIVE {skin.appearance} walk={walk:F4}mps sprint={full:F4}mps first={firstRunSpeed:F4}mps jump={maxH:F4}m range={jumpDistance:F4}m arms={arm:F1}deg");
                        if(Mathf.Abs(walk-skin.Drive.walk)>.005f||Mathf.Abs(full-skin.Drive.sprint)>.005f||
                            maxH<.18f||maxH>.235f||jumpDistance<.34f||arm<5f) errors++;
                        ResetAtPlatform();
                        Go(4);
                    }
                    break;
                case 4:
                    if(step==0) Keys(Key.F11);
                    if(step==5) Keys();
                    if(!practice.IsOpen && step==9)
                    {
                        Debug.Log($"SKILLS_KEY_F11 presses={practice.KeyboardToggles} current={Keyboard.current?.name} enabled={keyboard.enabled} modal={InteractPanel.ModalShown} open={practice.LastOpenCheck}");
                        if(practice.KeyboardToggles==0&&!InteractPanel.ModalShown)
                            practice.ToggleTraining(); // Same production entry, if virtual key focus is not available in this batch editor.
                    }
                    if(practice.IsOpen && step>=7) { Physics.SyncTransforms(); Go(5); }
                    else if(step>18) FailHere($"F11 did not open a valid station spot ({practice.LastOpenCheck})");
                    break;
                case 5:
                    Vector3 start=practice.CrateFront-practice.CourseForward*.094f;
                    if(MoveTo(start,.33f) && step>25) Go(6);
                    else if(step>300)FailHere("Cannot reach climb approach");
                    break;
                case 6:
                    Vector2 ascent=Axes(practice.CourseForward);
                    Motor(step==0?ascent:Vector2.zero,false,step==0);
                    float local=avatar.transform.position.y-practice.CrateFront.y;
                    if(bridge.ActiveTraversal==WorldTraversalKind.Climb)
                    {
                        rise=Mathf.Max(rise,local);
                        liftTime+=Dt;
                        leftGap=Mathf.Min(leftGap,skin.LeftLedgeError);
                        rightGap=Mathf.Min(rightGap,skin.RightLedgeError);
                        float gap=Mathf.Max(skin.LeftLedgeError,skin.RightLedgeError);
                        bothGap=Mathf.Min(bothGap,gap);
                        if(gap<.005f)simultaneous++;
                        if(natural && step is 11 or 12 or 13 or 14)
                        {
                            Capture("ledge-side",true);
                            if(step==12||step==13)Capture("ledge-top",true);
                        }
                        if(step==13||step==18||step==23)Capture("climb");
                    }
                    if(liftTime>0f && bridge.ActiveTraversal==WorldTraversalKind.None && local>.139f)
                    {
                        Debug.Log($"SKILLS_CLIMB {skin.appearance} top={local:F4}m peak={rise:F4}m time={liftTime:F2}s contacts={leftGap*1000f:F2}/{rightGap*1000f:F2}mm");
                        if(liftTime<.28f||local>.166f||Mathf.Min(leftGap,rightGap)>.018f)errors++;
                        if(natural)
                        {
                            // Stricter than the legacy single-paw 18 mm threshold. The measured
                            // errors are for the actual authored support points on this box.
                            Debug.Log($"NATURAL_LEDGE {skin.appearance} simultaneous={simultaneous} bestBoth={bothGap*1000f:F3}mm");
                            if(simultaneous<1||bothGap>.005f||Mathf.Max(leftGap,rightGap)>.004f)errors++;
                        }
                        Go(7);
                    }
                    else if(step>79)FailHere($"Did not climb in native motor: currentY={local:F3}, rootDst={Flat(avatar.transform.position-practice.CrateFront).magnitude:F4}");
                    break;
                case 7:
                    if(Approach(practice.SocketPoint(0),.024f, .026f))Go(8);
                    else if(step>180)FailHere("Cannot reach the first tool tray");
                    break;
                case 8:
                    Motor(Vector2.zero,false);
                    if(step==0)Keys(Key.F);
                    if(step==5)Keys();
                    if(step==10&&practice.Current is MouseCrewPractice.Exercise.Ready or MouseCrewPractice.Exercise.Carry)
                       practice.UseTraining();
                    if(practice.Current==MouseCrewPractice.Exercise.Carry && practice.Grabs==1)
                    {
                        Capture("grab",true);
                        prior=avatar.transform.position;
                        Go(9);
                    }
                    else if(step>65)FailHere($"F did not grab ({practice.Current}, Δ=%{practice.ClosestUseGap:F4})");
                    break;
                case 9:
                    if(Approach(practice.SocketPoint(1),.024f,.032f))
                    {
                        carryDistance=Flat(avatar.transform.position-prior).magnitude;
                        Capture("carry",true);Go(10);
                    }
                    else if(step>190)FailHere("No carry route");
                    break;
                case 10:
                    Motor(Vector2.zero,false);
                    if(step==0)Keys(Key.F);
                    if(step==5)Keys();
                    if(step==10&&practice.Current is MouseCrewPractice.Exercise.Ready or MouseCrewPractice.Exercise.Carry)
                       practice.UseTraining();
                    if(practice.Current==MouseCrewPractice.Exercise.Ready && practice.Puts==1)Go(11);
                    else if(step>65)FailHere("F did not place");
                    break;
                case 11:
                    if(Approach(practice.TunerGrip,skin.appearance==MouseCrewLook.Doubao?.030f:.044f,.042f))Go(12);
                    else if(step>205)FailHere("No tuning approach");
                    break;
                case 12:
                    Motor(Vector2.zero,false);
                    if(step==0)Keys(Key.F);
                    if(step==5)Keys();
                    if(step==10&&practice.Current is MouseCrewPractice.Exercise.Ready or MouseCrewPractice.Exercise.Carry)
                       practice.UseTraining();
                    if(practice.Current==MouseCrewPractice.Exercise.Tune&&step%4==0)Capture("tune",step==32);
                    if(practice.Current==MouseCrewPractice.Exercise.Tune && skin.TaskFocus>maxFocus)
                    {
                        maxFocus=skin.TaskFocus;
                        if(maxFocus>.77f&&!calmed){Capture("eye-focus",true);calmed=true;}
                    }
                    if(practice.TuningCount==1)
                    {
                        Debug.Log($"SKILLS_PROPS {skin.appearance} grab={practice.Grabs} put={practice.Puts} travel={carryDistance:F4}m socket={practice.PeakGripGap*1000f:F3}mm dial={practice.TunerAngle:F2} degrees gripBtn={practice.BestTuningGap*1000f:F2}mm viaKeys={practice.KeyboardUses}/{practice.KeyboardToggles}");
                        if(practice.HasItem||practice.Grabs!=1||practice.Puts!=1||carryDistance<.15f||
                            practice.PeakGripGap>.0002f||practice.BestTuningGap>.010f||practice.TunerAngle<45f)errors++;
                        Go(17);
                    }
                    else if(step>70)FailHere("F did not tune the mock broadcast control");
                    break;
                case 17:
                    Motor(Vector2.zero,false);
                    if(step>=25)
                    {
                        neutralAfter=skin.TaskFocus;
                        Debug.Log($"EXPRESSIVE_FOCUS {skin.appearance} focus={maxFocus:F3} release={neutralAfter:F3}");
                        if(maxFocus<.54f||neutralAfter>.10f)errors++;
                        Go(13);
                    }
                    break;
                case 13:
                    if(step==0)Keys(Key.F11);
                    if(step==5)Keys();
                    if(step==10&&practice.IsOpen) practice.ToggleTraining();
                    if(!practice.IsOpen&&step>=7)
                    {
                        ResetAtPlatform();
                        if(!avatar.TrySelectAppearance(MouseCrewLook.Tuanzi))throw new Exception("Failed to restore Tuanzi");
                        Motor(Vector2.up,true);
                        float old=Speed(placement);
                        if(Mathf.Abs(old-.90f)>.005f)errors++;
                        Debug.Log($"SKILLS_RESET {roles[role]} boxGone={!practice.IsOpen} default=Tuanzi speed={old:F4}");
                        role++;
                        if(role>lastRole)
                        {
                            Debug.Log($"SKILLS_WUFENG_DONE roles={role-firstRole} steps={row} failures={errors}");
                            Finish(errors==0?0:1);
                            return;
                        }
                        Go(0);
                    }
                    else if(step>22)FailHere("F11 did not close");
                    break;
            }
            Vector3 p=avatar.transform.position;
            float wl=Quaternion.Angle(restL,skin.WristRotationInForearm(true));
            float wr=Quaternion.Angle(restR,skin.WristRotationInForearm(false));
            bool stable=previousStage==14||previousStage==15;
            Vector3 soleL=skin.VisibleSole(true), soleR=skin.VisibleSole(false);
            float sl=contactL&&skin.LeftPlanted&&stable ? (soleL-lastL).magnitude*1000f : -1f;
            float sr=contactR&&skin.RightPlanted&&stable ? (soleR-lastR).magnitude*1000f : -1f;
            if(stable)
            {
                peakL=Mathf.Max(peakL,wl);
                peakR=Mathf.Max(peakR,wr);
                if(sl>=0f)slip.Add(sl);if(sr>=0f)slip.Add(sr);
            }
            measures.WriteLine(FormattableString.Invariant($"{skin.appearance},{previousStage},{step},{Speed(actual):F5},{skin.ForwardEffortDegrees:F4},{skin.TurnEffortDegrees:F4},{skin.BlinkLeft:F4},{skin.BlinkRight:F4},{wl:F3},{wr:F3},{skin.TaskFocus:F4},{sl:F3},{sr:F3}"));
            lastL=soleL;lastR=soleR;
            contactL=stable&&skin.LeftPlanted;contactR=stable&&skin.RightPlanted;
            lastPos=p;
            data.WriteLine(FormattableString.Invariant($"{roles[Mathf.Min(role,3)]},{stage},{step},{Speed(actual):F5},{p.x:F4},{p.y:F4},{p.z:F4},{bridge.ActiveTraversal},{skin.RightLedgeError*1000f:F2},{skin.LeftLedgeError*1000f:F2},{practice.TunerAngle:F2},{practice.HasItem},{airSeen}"));
            row++;
            if(natural && stage==previousStage && step>=0) InspectLiveSurface();
            if(!brief && (stage is 2 or 3 or 6 or 8 or 9 or 10 or 12) && step%2==0)Capture("motion");
            step++;
        }
        catch(Exception ex){Debug.LogException(ex);Finish(1);}
    }

    static void FailHere(string what)
    {
        Capture("failed",true);
        float lr=practice.IsOpen&&skin?skin.ReachMargin(true,practice.TunerGrip):0f;
        float rr=practice.IsOpen&&skin?skin.ReachMargin(false,practice.TunerGrip):0f;
        Debug.LogError($"SKILLS_FAILURE {roles[role]} step={stage}/{step} at {avatar.transform.position:F5} yaw={avatar.transform.eulerAngles.y:F2} visual={skin.transform.eulerAngles.y:F2} tuneReach={lr:F4}/{rr:F4} use={practice.LastUseCheck}: {what}");
        errors++;
        if(stage==13) throw new InvalidOperationException("Cannot safely restore the original role.");
        Go(13);
    }

    static void ResetAtPlatform()
    {
        bridge.SetThirdPerson(false);
        cam.transform.rotation=Quaternion.identity;
        if(!bridge.StepOffTrain(placement-Vector3.right*1.15f))throw new Exception("Placement failed");
        bridge.SetMouseScale(true);bridge.SetThirdPerson(true);
        bridge.ThirdPersonDistance=.69f;
        Physics.SyncTransforms();
    }

    static void Go(int to){stage=to;step=-1;}
    static void Keys(params Key[] k)
    {
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(k));
    }
    static Vector3 Flat(Vector3 p) => new(p.x,0f,p.z);
    static Vector2 Axes(Vector3 f) => new Vector2(f.x,f.z).normalized;
    static float Speed(Vector3 from)=>Flat(avatar.transform.position-from).magnitude/Dt;
    static void Motor(Vector2 axes,bool fast,bool hop=false,float pace=0f) => bridge.WalkWorld(axes,fast,hop,Dt,pace);

    static bool MoveTo(Vector3 goal,float max)
    {
        var delta=Flat(goal-avatar.transform.position);
        float distance=delta.magnitude;
        if(distance<.0075f) {Motor(Vector2.zero,false);return true;}
        Motor(Axes(delta),false,false,Mathf.Clamp(distance*8f,.042f,max));
        return false;
    }

    static bool Approach(Vector3 point,float setback,float alignmentStep)
    {
        Vector3 f=practice.CourseForward;
        float by=Vector3.Dot(point-avatar.transform.position,f);
        Vector3 delta=Flat(point-avatar.transform.position);
        var flatPoint=point-f*setback;
        if(step<47)
            return MoveTo(flatPoint-f*alignmentStep,.235f) && false;
        if(step<56) {Motor(Axes(f),false,false,.11f);return false;}
        if(by>setback+.011f)
        {
            Motor(Axes(delta),false,false,.12f);
            return false;
        }
        Motor(Vector2.zero,false);
        return step>70;
    }

    // Optional capture-only probe. Vertex membership comes from a neutral prefab, not
    // the hand weight under test: a misplaced wrist should fail even with perfect IK.
    static void IndexBindPose()
    {
        bodyMesh=skin.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var rig=Object.Instantiate(Resources.Load<GameObject>("World/MouseCrew/"+skin.appearance));
        try
        {
            rig.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var renderer=rig.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var verts=MouseCrewImport.Vertices(renderer,scratch);
            restHeight=verts.Max(v=>v.y)-verts.Min(v=>v.y);
            var armR=renderer.bones.Single(t=>t.name=="RightArm").position;
            var armL=renderer.bones.Single(t=>t.name=="LeftArm").position;
            float sign=Mathf.Sign(armL.x-armR.x);
            (Vector3 shoulder,Vector3 handR,Vector3 handL) info=skin.appearance switch
            {
                MouseCrewLook.Zisu=>(new(-.0466f,-.0858f,.5512f),new(-.265f,-.168f,.683f),new(.242f,-.213f,.473f)),
                MouseCrewLook.Xiaosui=>(new(-.0907f,-.0552f,.5714f),new(.054f,-.203f,.429f),new(.126f,-.196f,.594f)),
                MouseCrewLook.Shitou=>(new(-.1743f,-.0182f,.6477f),new(-.145f,-.221f,.32f),new(.21f,-.30f,.56f)),
                _=>(new(-.0845f,-.1305f,.5454f),new(-.187f,-.211f,.613f),new(.239f,-.202f,.468f))
            };
            // Tolerances select only local palm surface in the four authored meshes, not
            // nearby parts of a sleeve or the tool. Check counts and compare both sides.
            int[] Find(Vector3 pt)
            {
                Vector3 relative=pt-info.shoulder;
                Vector3 center=armR+new Vector3(relative.x*sign,relative.z,-relative.y)*restHeight;
                float radius=(skin.appearance==MouseCrewLook.Shitou?.058f:.044f)*restHeight;
                return Enumerable.Range(0,verts.Length).Where(i=>(verts[i]-center).sqrMagnitude<radius*radius).ToArray();
            }
            palmL=Find(info.handL);palmR=Find(info.handR);
            if(palmL.Length<15||palmR.Length<15||verts.Length!=bodyMesh.sharedMesh.vertexCount)
                throw new Exception($"Unknown neutral mesh: {skin.appearance} pads {palmL.Length}/{palmR.Length}");
            Debug.Log($"NATURAL_PADS {skin.appearance} left={palmL.Length} right={palmR.Length} silhouette={restHeight*1000f:F2}mm");
        }
        finally { Object.DestroyImmediate(rig); }
    }

    static void ContactOnce()
    {
        if(!natural||refreshedAt!=row)practice.RefreshContactForCapture();
        refreshedAt=row;
    }

    static void InspectLiveSurface()
    {
        if(stage==14||stage==15)
        {
            if(step%2==0)Capture("walk");
            if(step==14||step==24)Capture("rear",true);
        }
        if(stage==16 && step%3==0 && step<=96 && !brief)Capture("eye-rest");
        if(stage==16 && step is 42 or 70 or 100)Capture("idle",true);
        bool mobility=(stage==14||stage==15||stage==6)&&step%4==0;
        bool touching=stage is 8 or 9 or 10 or 12 && step%4==0;
        if(!mobility&&!touching)return;
        if(touching)
        {
            ContactOnce();
            if((stage==12&&step is 16 or 24 or 32)||(stage==8&&step==24)||(stage==9&&step==16))
            {
                Capture("hand-side-"+stage,true);
                Capture("hand-top-"+stage,true);
                if(stage==9||stage==12&&step==24)Capture("prop-"+stage,true);
            }
        }
        var verts=MouseCrewImport.Vertices(bodyMesh,scratch);
        bool left=touching?skin.HandSide(true)*practice.WorkingSide>0f:stage==6;
        var ids=left?palmL:palmR;
        Vector3 socket=skin.HandSocket(left);
        Vector3 point=stage==12?practice.TunerGrip:
            stage==8&&!practice.HasItem?practice.SocketPoint(0):
            stage==10&&!practice.HasItem?practice.SocketPoint(1):socket;
        float minSocket=100f,minTarget=100f,low=float.PositiveInfinity;
        float soleL=float.PositiveInfinity,soleR=float.PositiveInfinity;
        var pad=new Bounds(verts[ids[0]],Vector3.zero);
        foreach(var i in ids)
        {
            minTarget=Mathf.Min(minTarget,(verts[i]-point).sqrMagnitude);
            minSocket=Mathf.Min(minSocket,(verts[i]-socket).sqrMagnitude);
            pad.Encapsulate(verts[i]);
        }
        var l=skin.VisibleSole(true);var r=skin.VisibleSole(false);
        foreach(var v in verts)
        {
            if(!float.IsFinite(v.x+v.y+v.z))throw new Exception("Non-finite skinned mesh");
            low=Mathf.Min(v.y,low);
            if((v-l).sqrMagnitude<.000169f)soleL=Mathf.Min(soleL,v.y-l.y);
            if((v-r).sqrMagnitude<.000169f)soleR=Mathf.Min(soleR,v.y-r.y);
        }
        surfaces.WriteLine(FormattableString.Invariant($"{skin.appearance},{stage},{step},{Time.frameCount},{(left?"L":"R")},{practice.Current},{Mathf.Sqrt(minSocket)*1000f:F3},{Mathf.Sqrt(minTarget)*1000f:F3},{(socket-point).magnitude*1000f:F3},{soleL*1000f:F3},{soleR*1000f:F3},{(low-skin.transform.position.y)*1000f:F3},{pad.size.magnitude*1000f:F3},{palmL.Length},{palmR.Length}"));
    }

    static void Capture(string label,bool portrait=false)
    {
        if(!captureScreens||!skin||SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
        if(brief && (label=="turn-stop"||label=="climb"||label=="tune"||label=="grab"||label=="carry"))return;
        int width=portrait?1248:768, height=portrait?800:492;
        if(label=="walk"){width=960;height=540;}
        Vector3 old=cam.transform.position;
        Quaternion rot=cam.transform.rotation;
        float fov=cam.fieldOfView;
        var original=cam.targetTexture;
        var active=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(width,height,24);
        var tex=new Texture2D(width,height,TextureFormat.RGB24,false);
        try
        {
            Vector3 f=practice.IsOpen?practice.CourseForward:Vector3.forward;
            Vector3 r=Vector3.Cross(Vector3.up,f);
            Vector3 focus=skin.transform.position+Vector3.up*.109f;
            if(stage>=8&&stage<=12)focus+=f*.043f;
            Vector3 camera=focus+f*.33f+r*.40f+Vector3.up*.135f;
            if((stage>=8&&stage<=13)||label=="eye-focus")
            {
                ContactOnce();
                camera=focus-f*.165f+r*(practice.WorkingSide*.46f)+Vector3.up*.142f;
            }
            if(label.StartsWith("eye-",StringComparison.Ordinal))
            {
                f=skin.transform.forward;
                r=skin.transform.right;
                focus=skin.transform.position+Vector3.up*(skin.CrownHeight*.862f)+f*.014f;
                camera=focus+f*.225f+r*.023f+Vector3.up*.014f;
                if(natural&&label=="eye-focus")
                    camera=focus+f*.129f+r*(practice.WorkingSide*.181f)+Vector3.up*.104f;
            }
            if(label=="start"||label=="turn-stop")
            {
                f=skin.transform.forward;r=skin.transform.right;
                camera=focus+r*.408f+f*.11f+Vector3.up*.095f;
            }
            if(label.StartsWith("hand-",StringComparison.Ordinal))
            {
                bool onLeft=skin.HandSide(true)*practice.WorkingSide>0f;
                focus=skin.HandSocket(onLeft);
                float az=label.StartsWith("hand-side",StringComparison.Ordinal)?-.038f:.077f;
                camera=focus+r*(practice.WorkingSide*.176f)+Vector3.up*(label.StartsWith("hand-side",StringComparison.Ordinal)?.047f:.11f)+f*az;
            }
            if(label.StartsWith("prop-",StringComparison.Ordinal))
            {
                bool onLeft=skin.HandSide(true)*practice.WorkingSide>0f;
                focus=skin.HandSocket(onLeft);
                camera=focus+skin.transform.right*(skin.HandSide(onLeft)*.154f)+skin.transform.forward*(stage==9?.179f:.021f)+Vector3.up*.073f;
            }
            if(label.StartsWith("ledge-",StringComparison.Ordinal))
            {
                focus=(skin.HandSocket(true)+skin.HandSocket(false))*.5f;
                camera=label=="ledge-side"?focus+r*(skin.HandSide(false)*.219f)+f*.049f+Vector3.up*.052f:
                    focus+r*(skin.HandSide(false)*.057f)+f*.129f+Vector3.up*.193f;
            }
            if(label=="rear")
            {
                f=skin.transform.forward;r=skin.transform.right;
                camera=focus+r*.16f-f*.335f+Vector3.up*.075f;
            }
            if(label!="walk")
            {
                cam.transform.SetPositionAndRotation(camera,Quaternion.LookRotation(focus-camera));
                cam.fieldOfView=label.StartsWith("eye-",StringComparison.Ordinal)?28.0f:
                    label.StartsWith("hand-",StringComparison.Ordinal)?29f:39.0f;
            }
            cam.targetTexture=rt;
            cam.Render();
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();
            string name=label=="walk"||label=="rear"?$"{label}-{role}-{stage:D2}-{step:D3}":label=="motion"?$"{role}-{stage:D2}-{step:D3}":$"{label}-{role}-{step:D3}";
            File.WriteAllBytes(Path.Combine(output,name+".jpg"),tex.EncodeToJPG(90));
        }
        finally
        {
            cam.transform.SetPositionAndRotation(old,rot);cam.fieldOfView=fov;cam.targetTexture=original;
            RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tex);
        }
    }

    static void Finish(int code)
    {
        SessionState.EraseBool(Flag);EditorApplication.update-=Tick;
        Time.captureDeltaTime=0f;
        if(keyboard!=null) InputSystem.RemoveDevice(keyboard);
        if(inputSaved) InputSystem.settings=inputSaved;
        if(inputTemporary) Object.DestroyImmediate(inputTemporary);
        Application.runInBackground=runInBackground;
        if(scratch)Object.DestroyImmediate(scratch);
        data?.Dispose();measures?.Dispose();surfaces?.Dispose();EditorApplication.Exit(code);
    }
}


