using System;
using System.IO;
using System.Linq;
using System.Reflection;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using static RailwayRenaissance.World.EditorTools.Crossing185.CrossingPass;
using static RailwayRenaissance.World.EditorTools.Crossing185.CrossingSequence;

namespace RailwayRenaissance.World.EditorTools.Crossing185
{
    // The executable batch check is separate from the opt-in pass. Only this isolated
    // review reposes the displayed train; its backend state is never written.
    [InitializeOnLoad]
    public static class WufengCrossingReview
    {
        const string Key = "Wufeng.Crossing185.Batch.v1";
        static string Folder => Environment.GetEnvironmentVariable("WF185_REVIEW_OUT");
        static bool CabinetCameras => Environment.GetEnvironmentVariable("WF185_REVIEW_CABINET")=="1";
        static bool LightingCameras => Environment.GetEnvironmentVariable("WF185_REVIEW_LIGHTING")=="1";
        static bool LightOrCabinet => CabinetCameras || LightingCameras;
        static int ready = -1, stage;
        static bool valid, previousGate, previousSignal;
        static double parked;
        static LevelCrossingGate gate;
        static SemaphoreSignal signal;
        static CabRailMotion motion;
        static BoxCollider[] boxes;
        static Vector3[] centers, sizes;
        static Renderer[] originals;
        static bool[] hidden;
        static Light[] lights;
        static float[] intensity;
        static int hazards;
        static CrossingPass P => WufengCrossing.Current;

        // Optional: this sibling editor experiment need not exist to run crossing QA.
        static Type Rail => typeof(WufengCrossingReview).Assembly.GetType("RailwayRenaissance.World.EditorTools.WufengRailDetail");
        static void RailEnabled(bool on) => Rail?.GetProperty("EnabledForSession")?.SetValue(null,on);
        static void RailFocus(double s)
        {
            if (Rail != null && true.Equals(Rail.GetProperty("Installed")?.GetValue(null)))
            {
                Rail.GetMethod("FocusForReview")?.Invoke(null,new object[]{s});
                Debug.Log($"[WF185] sibling rail pass active at {s}");
            }
        }

        static WufengCrossingReview()
        {
            if (Application.isBatchMode && SessionState.GetBool(Key,false)) EditorApplication.update += Tick;
        }

        [MenuItem(WufengCrossing.Menu+"检查状态切换（不移动列车）")]
        public static void CheckState()
        {
            Zone Read3(double s,double v=12,double trailing=43.38) => Read(s,trailing,v,185,2.7,10.5);
            Need(Read3(0)==Zone.Clear && Read3(130)==Zone.Approaching && Read3(173)==Zone.Occupied,"forward boundary");
            Need(Read3(230)==Zone.Occupied && Read3(230,12,0)==Zone.Clear,"last car still on crossing");
            Need(Read3(242)==Zone.Approaching && Read3(247)==Zone.Clear,"tail release");
            Need(Read3(280,-12)==Zone.Approaching && Read3(209,-12)==Zone.Occupied &&
                 Read3(153,-12)==Zone.Clear && Read3(126,0)==Zone.Approaching,"reverse or stopped");
            Need(Read3(double.NaN)==Zone.Unknown && Read3(10,double.PositiveInfinity)==Zone.Unknown &&
                 Read3(0,0,-1)==Zone.Unknown,"invalid input");
            var state=new CrossingSequence();
            void Tick(Zone z,double sec,bool hold=false) => state.Step(z,hold,sec);
            Tick(Zone.Clear,0);
            Need(state.Degrees==82 && !state.Flashing,"clear start");
            Tick(Zone.Approaching,.1);
            Need(state.Road==Phase.Warning && state.LeftFlash && !state.RightFlash,"warning before descent");
            Tick(Zone.Approaching,.49);
            Need(state.RightFlash && !state.LeftFlash && state.Degrees==82,"warning alternation");
            Tick(Zone.Approaching,1.53);
            Need(state.Road==Phase.Lowering && state.Degrees>0 && state.Degrees<82,"in motion");
            Tick(Zone.Approaching,2);
            Need(state.Degrees==0 && state.Flashing,"fully closed");
            Tick(Zone.Occupied,1);
            Tick(Zone.Clear,.9);
            Need(state.Degrees==0 && state.Road==Phase.Waiting,"short clear ignored");
            Tick(Zone.Clear,2);
            Need(state.Road==Phase.Raising && state.Degrees>0,"release");
            Tick(Zone.Approaching,.03);
            Need(state.Road==Phase.Lowering && state.Flashing,"reverse during release");
            Tick(Zone.Unknown,0);
            Need(state.Degrees==0 && state.Flashing,"signal loss");
            Tick(Zone.Clear,20,true);
            Need(state.Degrees==0 && state.Held,"operator hold");
            Tick(Zone.Clear,6);
            Need(!state.Held && state.Road==Phase.Open && !state.Flashing,"automatic release");
            Tick(Zone.Clear,.01,true);
            Need(state.Road==Phase.Warning && state.Held,"manual warning");
            Tick(Zone.Clear,5,true);
            Tick(Zone.Occupied,6);
            Need(state.Degrees==0 && !state.Held,"cannot override occupation");
            Tick(Zone.Clear,double.NaN);
            Need(state.Degrees==0 && state.Track==Zone.Unknown,"bad time");
            TraceTest();
            TimerSweep();
            Debug.Log("[WF185] STATE_OK approach, stopped, reverse, tail, flash, hold, missing data, recovery");
        }

        static void TraceTest()
        {
            var t=new CrossingTrace();
            Zone Observe(double s,double v=0,double dt=.1) => t.Observe(s,43.38,v,185,2.7,10.5,dt);
            void Sweep(double from,double to,double v)
            {
                int n=(int)Math.Ceiling(Math.Abs(to-from)/.50);
                for(int i=1;i<=n;i++)
                    Need(Observe(from+(to-from)*i/n,v)!=Zone.Unknown,"normal samples dropped");
            }
            Need(Observe(0)==Zone.Clear,"fresh parked trace");
            Sweep(0,132,6);
            Need(t.Zone==Zone.Approaching && t.FromStation,"increasing motion approach");
            Sweep(132,184.4,6);
            Need(Observe(184.4)==Zone.Occupied && t.Stopped,"stopped while occupying crossing");
            Sweep(184.4,230,6);
            Need(t.Zone==Zone.Occupied && t.NearEnd<185,"leading vehicle left but tail still present");
            Sweep(230,247,6);
            Need(t.Zone==Zone.Clear && Observe(247,-.045)==Zone.Clear &&
                Observe(247)==Zone.Clear,"stop after leaving; no bounce at rest");
            Need(Observe(246.60,-.08)==Zone.Approaching,"slow rollback must cancel the released state");
            Sweep(246.60,222,-6);
            Need(t.Zone==Zone.Occupied && !t.FromStation,"decreasing motion arrives from other side");
            Sweep(222,165,-6);
            Need(t.Zone==Zone.Clear && Observe(165)==Zone.Clear,"reverse departure followed by stop");
            Need(Observe(165.5,4)==Zone.Approaching,"positive motion re-entry");
            Need(Observe(850,0,.03)==Zone.Unknown && t.Error==CrossingTrace.Fault.Jump,"jump accepted");
            Need(Observe(850)==Zone.Unknown && t.Error==CrossingTrace.Fault.Recovering,"first sample cannot reopen");
            for(int i=0;i<3;i++) Need(Observe(850,.02,.1)==Zone.Unknown,"reopened before stable input");
            Need(Observe(850)==Zone.Clear,"settled trace never recovered");
            Need(Observe(double.NaN)==Zone.Unknown && t.Error==CrossingTrace.Fault.BadSample,"invalid pose accepted");
            var k=new CrossingDeskInput();
            Need(!k.Poll(true,true,false,1)&& !k.Poll(true,false,true,1.1),"P held from outside the cabinet");
            Need(!k.Poll(true,true,true,1.2),"held P caused repeat on focus");
            k.Poll(false,false,true,1.3);
            Need(k.Poll(true,true,true,1.4),"fresh P not accepted");
            Need(!k.Poll(true,false,true,1.5),"hold autorepeat");
            k.Poll(false,false,true,1.55);
            Need(!k.Poll(true,true,true,1.6)&&!k.Request(1.61),"command bounce");
            k.Poll(false,false,true,1.75);
            Need(k.Poll(true,true,true,1.8)&&k.Request(2.2),"shared cooldown cannot be reused");
            Debug.Log("[WF185] TRACE_OK forward/reverse, stop over crossing, tail out, stopped departure, creeping rollback, jump, invalid sample, reacquire; P focus/release/debounce policy");
        }

        static void TimerSweep()
        {
            var exact=new CrossingSequence();
            exact.Step(Zone.Unknown,false,0);
            exact.Step(Zone.Clear,false,.7327308026760494);
            exact.Step(Zone.Clear,false,9);
            Need(exact.CanCrossRoad,"timer discarded residual step at round-off boundary");
            var rng=new System.Random(185);
            for(int k=0;k<200;k++)
            {
                var s=new CrossingSequence();
                bool held=false;
                var zone=Zone.Clear;
                for(int i=0;i<600;i++)
                {
                    if(rng.NextDouble()<.08)zone=(Zone)rng.Next(0,4);
                    if(rng.NextDouble()<.03)held=!held;
                    double dt=rng.NextDouble()<.013?double.NaN:rng.NextDouble()*.16;
                    s.Step(zone,held,dt);
                    Need(s.Degrees>=0 && s.Degrees<=Raised && Finite(s.RemainingSeconds) &&
                        s.RemainingSeconds>=-.00001,"invalid angle or timer");
                    if(s.CanCrossRoad)Need(zone==Zone.Clear && !held && !s.Flashing && s.Degrees==Raised,
                        "road reported open during demand");
                    if(s.Track==Zone.Unknown || s.Track==Zone.Occupied)
                        Need(s.Road==Phase.Down && s.Degrees==0 && s.Flashing,"unknown/occupied not closed");
                    if(s.Flashing)Need(s.LeftFlash!=s.RightFlash,"warning phases identical");
                }
                s.Step(Zone.Clear,false,9);
                Need(s.CanCrossRoad,"does not converge to open on a valid clear zone");
            }
            Debug.Log("[WF185] TIMER_OK exact remaining-duration boundary, 120000 steps over 200 seeded sessions");
        }

        public static void Batch()
        {
            Need(Application.isBatchMode && !Application.isPlaying && !string.IsNullOrEmpty(Folder) &&
                Directory.Exists(Folder),"set WF185_REVIEW_OUT to an existing directory; run via -batchmode");
            CheckState();
            EditorSceneManager.OpenScene("Assets/Scenes/"+WufengCrossing.SceneName+".unity");
            SessionState.SetBool(Key,true);
            SessionState.SetString(Key+"Start",DateTime.UtcNow.Ticks.ToString());
            WufengCrossing.EnabledForSession = false;
            RailEnabled(true);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        static void Park(double at,bool intentionalCameraCut=true)
        {
            motion.Apply(at,0,0,0,.02,motion.TrackSeed,true);
            if(intentionalCameraCut) P?.RebasePoseForBatch();
            foreach (var f in Object.FindObjectsByType<CabConsistFollower>()) f.SendMessage("LateUpdate");
            Physics.SyncTransforms();
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(Key,false);
            try
            {
                if (valid)
                {
                    Park(parked);
                    gate.ApplyImmediate(previousGate);
                    signal.ApplyImmediate(previousSignal);
                }
                WufengCrossing.EnabledForSession = false;
                RailEnabled(false);
                Need(gate && boxes.Select((b,i)=>b.center==centers[i] && b.size==sizes[i]).All(b=>b) &&
                    originals.Select((r,i)=>r.forceRenderingOff==hidden[i]).All(b=>b) &&
                    lights.Select((l,i)=>l.intensity==intensity[i]).All(b=>b) &&
                    !GameObject.Find("WF185_Review") && WorldHazardCollider.All.Count == hazards,
                    "did not restore prior visibility, geometry or registration");
                Debug.Log("[WF185] RESTORE_OK");
            }
            catch(Exception ex){Debug.LogException(ex);code=1;}
            if(code==0)Debug.Log("[WF185] PLAY_OK");
            EditorApplication.Exit(code);
        }

        static void Tick()
        {
            try
            {
                Need(DateTime.UtcNow-new DateTime(long.Parse(SessionState.GetString(Key+"Start","0"))) < TimeSpan.FromSeconds(200),"Play timeout");
                if(!EditorApplication.isPlaying || Time.frameCount<24 || WufengSite.Building || Time.frameCount<ready)return;
                if(stage==0)
                {
                    gate=Object.FindAnyObjectByType<LevelCrossingGate>();
                    signal=GameObject.Find("Semaphore_Wufeng_Out").GetComponent<SemaphoreSignal>();
                    motion=Object.FindAnyObjectByType<CabRailMotion>();
                    Need(gate && signal && motion && motion.Track.IsCustom,"native route missing");
                    parked=motion.Station;previousGate=gate.IsClosed;previousSignal=signal.IsProceed;
                    boxes=gate.GetComponentsInChildren<BoxCollider>(true);
                    centers=boxes.Select(b=>b.center).ToArray();sizes=boxes.Select(b=>b.size).ToArray();
                    var originalLens=signal.transform.Find("Signal_Lens").GetComponent<Renderer>();
                    originals=gate.GetComponentsInChildren<Renderer>(true).Append(originalLens).ToArray();
                    hidden=originals.Select(r=>r.forceRenderingOff).ToArray();
                    lights=gate.GetComponentsInChildren<Light>(true)
                        .Append(signal.transform.Find("Signal_Light").GetComponent<Light>()).ToArray();
                    intensity=lights.Select(r=>r.intensity).ToArray();
                    hazards=WorldHazardCollider.All.Count;
                    valid=true;
                    CorridorAtmosphereController.Current?.SetHour(14f);
                    WufengCrossing.EnabledForSession=true;
                    stage=1;ready=Time.frameCount+21;
                    return;
                }
                Need(P != null && P.Ready,"pass not installed");
                if(stage==1)
                {
                    RailFocus(185);
                    Day();
                    CorridorAtmosphereController.Current?.SetHour(17.8f);
                    stage=2;ready=Time.frameCount+20;
                    return;
                }
                if(stage==2)
                {
                    RailFocus(185);
                    Park(192);
                    P.Advance(.1);
                    Shot("07_Dusk",new Vector3(12.19f,1.53f,1.09f),new Vector3(.5f,1.85f,-.95f),50);
                    RoadGlass("12_Optics_Dusk");
                    P.ToggleDeskForBatch();
                    Need(P.OperatorHold,"review hold not set before reload");
                    if(LightOrCabinet) CabinetEye("16_Desk_Eye_Dusk");
                    if(LightingCameras)
                    {
                        VerifyBothArms(0);
                        RoadStop("27_Stop_Approach_Dusk",1);
                    }
                    if(LightOrCabinet)
                    {
                        CorridorAtmosphereController.Current?.SetHour(20.35f);
                        stage=3;ready=Time.frameCount+20;
                        return;
                    }
                    ResetReview();
                    return;
                }
                if(stage==3)
                {
                    RailFocus(185);
                    Park(0);
                    signal.ApplyImmediate(false);
                    P.Advance(5);
                    Need(P.OperatorHold && !P.State.CanCrossRoad,"night hold lost");
                    if(LightOrCabinet) CheckLampStage(true);
                    CabinetEye("15_Desk_Eye_Night");
                    if(LightingCameras)
                    {
                        VerifyBothArms(0);
                        CheckStopMesh();
                        RoadStop("22_Stop_Approach_Night",1);
                        RoadStop("24_Stop_Opposite_Night",0);
                        RoadStop("28_Stop_Player_Far_Night",1,14);
                        AcrossRoad("25_Both_Booms_Night");
                    }
                    ResetReview();
                    return;
                }
                Need(!P.OperatorHold && P.LastCommand=="","old manual hold survived preview reset");
                Debug.Log("[WF185] RESET_OK request and command note do not survive disable and re-enable");
                Finish(0);
            }
            catch(Exception ex){Debug.LogException(ex); Finish(1);}
        }


        static void ResetReview()
        {
            WufengCrossing.EnabledForSession=false;
            Need(WufengCrossing.Current==null,"old pass not disposed");
            WufengCrossing.EnabledForSession=true;
            stage=4;ready=Time.frameCount+6;
        }

        static void CabinetEye(string name)
        {
            var at=P.Board.localPosition;
            // An ordinary standing view, not a floating close-up of the lamp glass.
            Shot(name,at+new Vector3(.62f,1.61f,2.29f),at+new Vector3(0,1.194f,.285f),47);
        }

        static void RoadGlass(string name)
        {
            // Same optics-check framing before and after. Show both lenses, lower gasket and metal hood.
            Shot(name,new Vector3(6.956f,2.554f,-2.83f),new Vector3(5.212f,2.720f,-3.16f),49);
        }

        static void ExpectRecovery()
        {
            // Five separate consecutive matching game samples; no one frame can finish recovery.
            for(int i=0;i<4;i++)
            {
                P.Advance(.10);
                Need(P.Trace.Error==CrossingTrace.Fault.Recovering && !P.State.CanCrossRoad,
                    "preview opened before validating live pose");
            }
            P.Advance(.1);
            Need(P.State.Track==Zone.Clear && P.State.Road==Phase.Waiting &&
                P.State.RemainingSeconds>1.6,"recovery skipped road release delay");
            P.Advance(7);
            Need(P.State.Road==Phase.Open,"valid pose did not recover");
        }

        static void Day()
        {
            if(LightOrCabinet) CheckLampStage(false);
            Need(Object.FindObjectsByType<LevelCrossingGate>().Length==1 && Object.FindObjectsByType<SemaphoreSignal>().Length==2 &&
                gate==P.Gate && signal==P.Signal && Math.Abs(P.Trail-43.38)<.02,"native objects or consist offset changed");
            Park(0);
            gate.ApplyImmediate(false);signal.ApplyImmediate(false);
            P.Advance(10);Physics.SyncTransforms();
            Need(P.State.Road==Phase.Open && !P.State.Held,"expected open road");
            CheckPassages();
            Shot("01_Road",new Vector3(11.6f,1.60f,.35f),new Vector3(0,1.50f,0),55);
            RoadGlass("08_Optics_Unlit");
            Shot("01b_BothGates",new Vector3(15.75f,1.69f,2.71f),new Vector3(0,3.179f,-.2f),60);
            Shot("02_Deck",new Vector3(2.72f,2.35f,3.83f),new Vector3(-.18f,.09f,0),54);
            Shot("03_Overview",new Vector3(10.9f,9.15f,7.35f),new Vector3(.4f,.88f,0),52);
            var s=signal.transform.position-P.Origin.position;
            Shot("04_Signal",s+new Vector3(-2.58f,1.86f,6.2f),s+new Vector3(0,2.86f,0),51);
            var readout=P.Board.GetComponent<MeshRenderer>().sharedMaterial;
            Need(readout.GetVector("_Rail").x==1,"stop aspect missing on cabinet");
            var lens=signal.transform.Find("Signal_Lens").GetComponent<Renderer>();
            var originalMat=lens.sharedMaterial;
            var approachLight=signal.transform.Find("Signal_Light").GetComponent<Light>();
            Need(lens.forceRenderingOff && originalMat,"original sphere should not occlude the inset");
            Need(approachLight.intensity>0 && approachLight.intensity<intensity[^1]*.10f &&
                approachLight.color.r>approachLight.color.g,"native ambient spill gain or red colour wrong");
            signal.ApplyImmediate(true);P.Advance(0);
            Need(readout.GetVector("_Rail").y==1 && readout.GetVector("_Road")==Vector4.zero &&
                 P.State.Road==Phase.Open && Mathf.Abs(Mathf.DeltaAngle(signal.CurrentArmAngle,-45))<.01f &&
                 lens.sharedMaterial!=originalMat && approachLight.color.g>approachLight.color.r,
                 "native signal/road states are not separate");
            Shot("10_Optics_Semaphore_Green",s+new Vector3(-.19f,4.431f,2.18f),s+new Vector3(.035f,4.583f,.20f),44);
            Shot("04b_Proceed",s+new Vector3(-2.58f,1.86f,6.2f),s+new Vector3(0,2.86f,0),51);
            // Disconnect the pose reader for a single synchronous sample; never touch the driver.
            bool enabled=motion.enabled;
            try
            {
                motion.enabled=false;
                P.Advance(.02);
                Need(P.State.Track==Zone.Unknown && P.State.Degrees==0 &&
                    readout.GetVector("_Road").w==1 && readout.GetVector("_Rail").y==1,
                    "position loss failed closed or mutated native proceed aspect");
            }
            finally { motion.enabled=enabled; }
            ExpectRecovery();
            MotionDropout(readout);
            var feet=P.Board.TransformPoint(new Vector3(0,-.02f,2.88f));
            Need(!P.ByDesk(feet),"desk out of reach");
            feet+=CorridorBodyClearance.Move(feet,P.Board.forward*-1.63f,false,false,out _);
            Need(P.ByDesk(feet) && CorridorBodyClearance.CanStand(feet) &&
                !P.ByDesk(P.Board.position-P.Board.forward),"operator standing space inaccessible");
            signal.ApplyImmediate(false);P.Advance(0);
            Need(lens.sharedMaterial==originalMat && lens.forceRenderingOff &&
                readout.GetVector("_Rail").x==1,"native material state not preserved");
            Debug.Log("[WF185] OPTIC_OK hidden native lens and softened native light still switch red / green");
            Shot("11_Optics_Semaphore_Red",s+new Vector3(-.19f,4.431f,2.18f),s+new Vector3(.035f,4.583f,.20f),44);
            gate.ApplyImmediate(true);P.Advance(4);
            Need(P.State.Held && P.State.Degrees==0,"native request not displayed");
            P.ToggleDeskForBatch();
            Need(P.OperatorHold && P.NativeHold && P.SourceName=="值班保持、手柄保持","combined reasons hidden");
            P.ToggleDeskForBatch();
            Need(!P.OperatorHold && gate.IsClosed && !P.State.CanCrossRoad &&
                P.LastCommand==CrossingPass.CancelledStillClosed,"desk release overrode native request");
            P.ToggleDeskForBatch();
            gate.ApplyImmediate(false);P.Advance(8);
            Need(P.State.Held && P.State.Degrees==0 && !gate.IsClosed,"manual hold changed quest state");
            VerifyBothArms(0);
            CheckStopMesh();
            if(CabinetCameras || LightingCameras) AcrossRoad("19_Cabinet_Hold_Both_Booms");
            if(LightingCameras)
            {
                RoadStop("21_Stop_Approach_Day",1);
                RoadStop("23_Stop_Opposite_Day",0);
            }
            Need(readout.GetVector("_Road").z==1 && readout.GetVector("_Road").w==0,"manual hold indicator");
            Shot("04c_Manual",new Vector3(5.817f,1.502f,-1.542f),new Vector3(6.65f,1.0f,-3.33f),56);
            CabinetEye("14_Desk_Eye_Day");
            if(CabinetCameras)
            {
                var at=P.Board.localPosition;
                Shot("17_Desk_Engraving",at+new Vector3(.845f,1.573f,1.21f),
                    at+new Vector3(.02f,1.366f,.281f),45);
                Shot("18_Desk_Hardware",at+new Vector3(-.629f,1.189f,1.108f),
                    at+new Vector3(-.259f,.69f,.354f),46);
            }
            Debug.Log("[WF185] PANEL_OK stop/proceed, desk access, signal loss, recovery, original handle + hold");
            P.ToggleDeskForBatch();P.Advance(6);
            Need(!P.State.Held && P.State.Road==Phase.Open,"manual hold release");
            VerifyBothArms(-82);
            if(LightOrCabinet) AcrossRoad("20_Cabinet_Release_Both_Booms");
            Debug.Log("[WF185] BOOMS_OK actual paired red-white arm transforms 0° hold and 82° lift, original semaphore unchanged");
            Park(130);P.Advance(.2);
            Need(P.State.Road==Phase.Warning && P.State.Track==Zone.Approaching,"no warning");
            P.Advance(1.93);
            Need(P.State.Road==Phase.Lowering,"lowering");
            Shot("05_Warning",new Vector3(13.213f,1.63f,2.08f),new Vector3(1.38f,2.56f,-.676f),55);
            P.Advance(2);
            Need(P.State.Degrees==0 && P.State.Flashing && !gate.IsClosed && !signal.IsProceed,
                "road not secured or signal changed");
            Physics.SyncTransforms();
            foreach(int side in new[]{-1,1})
            foreach(float z in new[]{-2.264f,0,2.264f})
            {
                var pos=P.Origin.TransformPoint(new Vector3(side*4.928f,1.091f,z));
                Need(Physics.Raycast(pos,Vector3.left*side,out var hit,1.721f,~0,QueryTriggerInteraction.Ignore)
                    && hit.collider.name=="Boom","closed arm missing across road");
                var feetAtArm=P.Origin.TransformPoint(new Vector3(side*4.928f,-.02f,z));
                var result=CorridorBodyClearance.Move(feetAtArm,Vector3.left*(side*1.85f),false,false,out _);
                Need(result.magnitude<1.05f && result.magnitude>.34f,"human not stopped by boom");
            }
            Park(184.4);P.Advance(.12);
            Need(P.State.Track==Zone.Occupied && P.State.Degrees==0,"missing train");
            P.ToggleDeskForBatch();P.ToggleDeskForBatch();P.Advance(6);
            Need(!P.OperatorHold && !P.State.CanCrossRoad &&
                P.LastCommand==CrossingPass.CancelledStillClosed,"desk release ignored occupancy");
            RoadGlass("09_Optics_Lit");
            Shot("06_Train",new Vector3(11.19f,1.42f,1.66f),new Vector3(.88f,1.91f,-.647f),49);
            Shot("06a_Full",new Vector3(12.55f,1.32f,2.31f),new Vector3(1.83f,1.85f,-.855f),54);
            Shot("06b_AlongTrack",new Vector3(6.1f,2.24f,13.3f),new Vector3(.63f,1.63f,-.4f),38);
            Shot("06c_Desk",new Vector3(6.02f,1.33f,-1.684f),new Vector3(6.62f,1.093f,-3.27f),58);
            Park(230);P.Advance(9);
            Need(P.State.Track==Zone.Occupied && P.State.Degrees==0,"tail still occupying deck");
            Park(312);P.Advance(.75);
            Need(P.State.Road==Phase.Waiting && P.State.RemainingSeconds>1 && !P.State.CanCrossRoad,
                "clearance delay skipped or misleading countdown");
            P.Advance(1.10);
            Need(P.State.Road==Phase.Raising && !P.State.CanCrossRoad && P.State.Flashing,
                "reported passage before the arm was fully up");
            P.Advance(7);
            Need(P.State.Road==Phase.Open && !P.State.Flashing,"no release");
            Debug.Log($"[WF185] LIVE_OK lead=0/130/184.4/230/312 trail={P.Trail:F2}, bidirectional road, 6 arm rays and 6 human stops, shared route intact");
            Park(parked);
        }

        static void MotionDropout(Material readout)
        {
            var body=motion.Vehicle;
            var original=body.position;
            try
            {
                body.position=original-Vector3.up*9; // the location stream is still present, but no longer matches the actual car
                P.Advance(.02);
                P.ToggleDeskForBatch();P.ToggleDeskForBatch();
                Need(P.Trace.Error==CrossingTrace.Fault.Pose && P.State.Degrees==0 && readout.GetVector("_Road").w==1 &&
                    P.LastCommand==CrossingPass.CancelledStillClosed,"off-track pose allowed release");
                Shot("13_Desk_Fault",new Vector3(6.02f,1.33f,-1.684f),new Vector3(6.62f,1.093f,-3.27f),58);
            }
            finally {body.position=original;}
            ExpectRecovery();
            var tail=GameObject.Find("Car3_Tail").GetComponent<CabConsistFollower>();
            bool was=tail.enabled;
            try
            {
                tail.enabled=false;P.Advance(.02);
                Need(P.Trace.Error==CrossingTrace.Fault.Cars && P.State.Degrees==0,"last follower lost");
            }
            finally {tail.enabled=was;}
            ExpectRecovery();
            Park(360,false);P.Advance(.02);
            Need(P.Trace.Error==CrossingTrace.Fault.Jump && P.State.Degrees==0,"unexpected far pose opened road");
            Park(0,false);
            ExpectRecovery();
            Debug.Log("[WF185] FEED_OK source loss, lower off-route pose, missing last follower, unexpected jump, stable recovery");
        }

        static void CheckLampStage(bool night)
        {
            float sky=Shader.GetGlobalFloat("_WufengSkyDay");
            float service=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.56f,sky));
            Need(night ? service>.65f : service<.015f,"service light not gated by real appearance time");
            Debug.Log($"[WF185] DESK_LAMP_OK {(night?"night":"day")} sky={sky:F3}, service aperture={service:F3}");
            float glow=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.69f,sky));
            Need(night ? glow>.995f : glow<.001f,"boom pigment remains lit in daylight or did not come on after dark");
            Debug.Log($"[WF185] PHOSPHOR_OK {(night?"night":"day")} pigment factor={glow:F3}; road warning state unchanged");
        }

        static void VerifyBothArms(float expected)
        {
            var pair=P.Origin.GetComponentsInChildren<Transform>().Where(t=>t.name=="Boom").ToArray();
            Need(pair.Length==2 && pair.All(t=>Mathf.Abs(Mathf.DeltaAngle(expected,t.localEulerAngles.z))<.04f &&
                                              t.TryGetComponent<MeshRenderer>(out var r) && !r.forceRenderingOff),
                "cabinet request not represented on the actual paired booms");
            var auras=pair.Select(arm=>arm.Find("BoomAura")).ToArray();
            Need(auras.All(a=>a && a.localPosition==Vector3.zero && a.localRotation==Quaternion.identity &&
                 a.GetComponent<MeshFilter>().sharedMesh.vertexCount==60 &&
                 a.GetComponent<MeshRenderer>().sharedMaterial.shader.name.EndsWith("/BoomAura185") &&
                 !a.GetComponent<Collider>() && !a.GetComponent<Light>()),
                 "soft glow must follow each physical boom without collision or extra lights");
        }

        static Transform[] PhysicalArms() =>
            P.Origin.GetComponentsInChildren<Transform>().Where(t=>t.name=="Boom").ToArray();

        static void CheckStopMesh()
        {
            var pair=PhysicalArms();
            Need(pair.Length==2 && Vector3.Dot(pair[0].parent.forward,pair[1].parent.forward)<-.9999f,
                "road faces should face their own approaches");
            foreach(var arm in pair)
            {
                var mesh=arm.GetComponent<MeshFilter>().sharedMesh;
                // Editor snapshot works without changing the FBX importer Read/Write budget.
                using var data=MeshUtility.AcquireReadOnlyMeshData(mesh);
                var snapshot=data[0];
                using var uv=new Unity.Collections.NativeArray<Vector2>(snapshot.vertexCount,Unity.Collections.Allocator.Temp);
                using var v=new Unity.Collections.NativeArray<Vector3>(snapshot.vertexCount,Unity.Collections.Allocator.Temp);
                snapshot.GetUVs(0,uv);
                snapshot.GetVertices(v);
                bool band=false,tape=false;
                for(int i=0;i<uv.Length && !(band && tape);i++)
                {
                    band|=Mathf.Abs(uv[i].x-26)<.001f;
                    tape|=Mathf.Abs(uv[i].x-27)<.001f;
                }
                Need(band && tape,"pale coat and reflector must be on the actual moving arms");
                var center=new Vector3(-3.126f,.006f,.068f);
                var ring=Enumerable.Range(0,uv.Length).Where(i=>uv[i].x>=.015f &&
                    uv[i].x<.217f && uv[i].y>.015f && uv[i].y<.221f).Select(i=>v[i]).Distinct().ToArray();
                Need(ring.Length==48 && ring.All(p=>Mathf.Abs(p.z-center.z)<.0011f &&
                           Mathf.Abs(Vector2.Distance(p,center)-.212f)<.0011f),
                    $"stop paint not bound to the circular steel face ({ring.Length} unique points, " +
                    $"{(ring.Length>0?ring[0].ToString("F4"):"no ring")}, {mesh.bounds})");
                Need((arm.TransformPoint(center)-arm.TransformPoint(new Vector3(-3.126f,.006f,0))).magnitude<.07f,
                    "round stop face displaced from the arm it should travel with");
            }
            Debug.Log("[WF185] CIRCLE_OK two opposing 424 mm circular faces, 48 edge vertices each, attached to the actual moving arm");
        }

        static void RoadStop(string name,int side,float dist=0)
        {
            var arm=PhysicalArms()[side];
            Vector3 front=arm.parent.forward;
            Vector3 lateral=arm.parent.right;
            var center=arm.TransformPoint(new Vector3(-3.126f,.006f,.068f));
            var at=center+Vector3.up*(side==1?.22f:.39f);
            var eye=center+front*(dist>0?dist:(side==1?3.65f:5.25f))+
                lateral*(dist>0?1.3f:(side==1?.49f:-.53f))+Vector3.up*.553f;
            Shot(name,P.Origin.InverseTransformPoint(eye),P.Origin.InverseTransformPoint(at),side==1?44:47);
        }

        static void AcrossRoad(string name) =>
            Shot(name,new Vector3(10.6f,6.27f,6.10f),new Vector3(.24f,2.08f,-.28f),55);

        static void CheckPassages()
        {
            int n=0;
            foreach(float z in new[]{-1.96f,0,1.96f})
            foreach(int dir in new[]{-1,1})
            foreach(bool small in new[]{false,true})
            {
                float scale=small ? CorridorMouseAvatar.TraversalScale : 1f;
                var p=P.Origin.TransformPoint(new Vector3(-dir*9,-.02f,z));
                for(int i=0;i<360;i++)
                {
                    var step=Vector3.right*(dir*.05f);
                    var actual=small ? CorridorBodyClearance.MoveSmall(p,step,scale) :
                        CorridorBodyClearance.Move(p,step,false,false,out _);
                    Need((actual-step).sqrMagnitude<.000001f,$"passage blocked at {p} small={small}");
                    p+=actual;
                    Need(Physics.Raycast(p+Vector3.up*.16f,Vector3.down,out var hit,1,~0,QueryTriggerInteraction.Ignore)
                        && Mathf.Abs(hit.point.y-p.y)<=.13f*scale+.0005f,$"road step at {p} / {hit.collider} / {hit.point.y-p.y:F4} / small={small}");
                    p.y=hit.point.y;
                    Need(CorridorBodyClearance.CanStand(p,scale),$"overlap at {p} small={small}");
                    n++;
                }
            }
            Debug.Log($"[WF185] WALK_OK {n} probes, 12 sweeps across existing roadway");
        }

        static void Shot(string name, Vector3 eye, Vector3 target,float fov)
        {
            if(Environment.GetEnvironmentVariable("WF185_REVIEW_NOCAPTURE")=="1")return;
            if(LightingCameras && name!="15_Desk_Eye_Night" && name!="16_Desk_Eye_Dusk" &&
               name!="14_Desk_Eye_Day" && name!="19_Cabinet_Hold_Both_Booms" &&
               name!="20_Cabinet_Release_Both_Booms" &&
               !name.Contains("_Stop_") && name!="25_Both_Booms_Night") return;
            if(!LightingCameras && CabinetCameras && name!="04c_Manual" && name!="14_Desk_Eye_Day" &&
                 name!="15_Desk_Eye_Night" && name!="13_Desk_Fault" && name!="16_Desk_Eye_Dusk" &&
                 name!="17_Desk_Engraving" && name!="18_Desk_Hardware" &&
                 name!="19_Cabinet_Hold_Both_Booms" && name!="20_Cabinet_Release_Both_Booms") return;
            var g=new GameObject("WF185 review camera");
            var cam=g.AddComponent<Camera>();
            cam.enabled=false;cam.fieldOfView=fov;cam.nearClipPlane=.033f;cam.farClipPlane=900;
            cam.transform.position=P.Origin.TransformPoint(eye);
            cam.transform.LookAt(P.Origin.TransformPoint(target));
            var rt=RenderTexture.GetTemporary(1920,1080,24);
            var prev=RenderTexture.active;
            var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            try
            {
                cam.targetTexture=rt;
                cam.Render();
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,1920,1080),0,0);
                File.WriteAllBytes(Path.Combine(Folder,name+".png"),tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture=null;
                RenderTexture.active=prev;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(g);
            }
        }
    }
}

