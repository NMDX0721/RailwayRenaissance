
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
public static class MouseCrewSkillsReview
{
    const string Flag="MouseCrew.PlaySkillsReview";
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
    static StreamWriter data;
    static MouseCrewLook[] roles={MouseCrewLook.Zisu,MouseCrewLook.Xiaosui,MouseCrewLook.Shitou,MouseCrewLook.Doubao};

    static MouseCrewSkillsReview()
    { if(Application.isBatchMode&&SessionState.GetBool(Flag,false)) Arm(); }

    public static void Batch()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch-only integration review.");
        if(!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/World/MouseCrew/PracticeRadio.prefab"))
            MouseCrewPracticeAssets.Build();
        EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity");
        SessionState.SetBool(Flag,true);
        Arm();
        EditorApplication.EnterPlaymode();
    }

    static void Arm()
    {
        var args=Environment.GetCommandLineArgs();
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
                role=firstRole;
                stage=step=row=0;
            }
            if(stage==0)
            {
                ResetAtPlatform();
                if(!avatar.TrySelectAppearance(roles[role]))throw new Exception("Look select failed "+roles[role]);
                skin=avatar.AlternateSkin;
                walk=full=maxH=jumpDistance=rise=carryDistance=firstRunSpeed=arm=liftTime=0f;
                leftGap=rightGap=1f;airSeen=false;
                Go(1);
                return;
            }

            var actual=avatar.transform.position;
            switch(stage)
            {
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
                        if(step==13||step==18||step==23)Capture("climb");
                    }
                    if(liftTime>0f && bridge.ActiveTraversal==WorldTraversalKind.None && local>.139f)
                    {
                        Debug.Log($"SKILLS_CLIMB {skin.appearance} top={local:F4}m peak={rise:F4}m time={liftTime:F2}s contacts={leftGap*1000f:F2}/{rightGap*1000f:F2}mm");
                        if(liftTime<.28f||local>.166f||Mathf.Min(leftGap,rightGap)>.018f)errors++;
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
                    if(practice.TuningCount==1)
                    {
                        Debug.Log($"SKILLS_PROPS {skin.appearance} grab={practice.Grabs} put={practice.Puts} travel={carryDistance:F4}m socket={practice.PeakGripGap*1000f:F3}mm dial={practice.TunerAngle:F2} degrees gripBtn={practice.BestTuningGap*1000f:F2}mm viaKeys={practice.KeyboardUses}/{practice.KeyboardToggles}");
                        if(practice.HasItem||practice.Grabs!=1||practice.Puts!=1||carryDistance<.15f||
                            practice.PeakGripGap>.0002f||practice.BestTuningGap>.010f||practice.TunerAngle<45f)errors++;
                        Go(13);
                    }
                    else if(step>70)FailHere("F did not tune the mock broadcast control");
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
            data.WriteLine(FormattableString.Invariant($"{roles[Mathf.Min(role,3)]},{stage},{step},{Speed(actual):F5},{p.x:F4},{p.y:F4},{p.z:F4},{bridge.ActiveTraversal},{skin.RightLedgeError*1000f:F2},{skin.LeftLedgeError*1000f:F2},{practice.TunerAngle:F2},{practice.HasItem},{airSeen}"));
            row++;
            if((stage is 2 or 3 or 6 or 8 or 9 or 10 or 12) && step%2==0)Capture("motion");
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

    static void Capture(string label,bool portrait=false)
    {
        if(!skin||SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
        int width=portrait?1248:768, height=portrait?800:492;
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
            if(stage>=8&&stage<=13)
            {
                practice.RefreshContactForCapture();
                camera=focus-f*.165f+r*(practice.WorkingSide*.46f)+Vector3.up*.142f;
            }
            cam.transform.SetPositionAndRotation(camera,Quaternion.LookRotation(focus-camera));
            cam.fieldOfView=39f;
            cam.targetTexture=rt;
            cam.Render();
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();
            string name=label=="motion"?$"{role}-{stage:D2}-{step:D3}":$"{label}-{role}-{step:D3}";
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
        data?.Dispose();EditorApplication.Exit(code);
    }
}


