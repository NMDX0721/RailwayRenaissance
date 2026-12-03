using System;
using System.IO;
using UnityEngine;
using RailwayRenaissance.UI.Interact;
using RailwayRenaissance.Cab.Simulation;

namespace RailwayRenaissance.Cab.Research
{
    [RequireComponent(typeof(CabSimulationDriver),typeof(CabEngineState))]
    [DisallowMultipleComponent]
    public sealed class CabAtoResearchDriver : MonoBehaviour
    {
        public AtoMethod Method=AtoMethod.AdaptivePredictive;
        public float RelativeTargetMeters=900,TargetSpeedMps=16;
        public double SwitchPenalty=.15;
        public int MinimumBrakeTicks=25;
        public bool ShowPanel=true;
        public bool UseRouteController=true,AdaptiveV2=true;
        public bool UseV3=false;
        CabAtoControllerV3 v3Controller;
        CorridorAtoPilot corridorPilot;      // drives instead of the research controllers on a line of its own
        public AtoObjective Objective=AtoObjective.Smooth;
        CabAtoControllerV2 routeController;
        // the route being driven right now (null when nothing drives to a route)
        public AtoRouteTask ActiveTask=>Active&&UsesRoute?routeController.Task:null;
        public AtoV2State RouteState=>routeController?.Snapshot;
        public AtoV3State RouteV3State=>v3Controller?.Snapshot;
        string CheckpointPath=>Path.Combine(Application.persistentDataPath,"AtoResearch","checkpoint-v2.json");
        public void SaveResearchFile(string path){string json=CaptureResearchCheckpoint();Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));string temporary=path+".tmp";File.WriteAllText(temporary,json);if(File.Exists(path))File.Replace(temporary,path,path+".bak");else File.Move(temporary,path);}
        public void LoadResearchFile(string path){RestoreResearchCheckpoint(File.ReadAllText(path));}
        // the panel's buttons: a full disk or an old or damaged checkpoint is said in the status line, not thrown
        void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Status = what + "失败：" + e.Message; Debug.LogWarning("[ATO] " + what + " failed: " + e); }
        }
        public void SelectMode(AtoObjective mode){Objective=mode;routeController?.RequestMode(mode);v3Controller?.RequestMode(mode);}
        public bool Active {get;private set;}
        public string Status {get;private set;}="研究自动驾驶未接管";
        bool UsesRoute => (UseV3 || UseRouteController) && routeController != null;
        public double SignedErrorMeters=>driver?.Model==null?0:driver.Model.State.PositionM-(corridorPilot!=null?corridorPilot.Target:UsesRoute?routeController.Task.Target:controller?.Target??driver.Model.State.PositionM);
        CabSimulationDriver driver;CabEngineState facade;CabAtoController controller;
        int lastThrottle,lastBrake;long lastControl=-1;int heldTicks;
        bool hadCommand;
        InteractPanel panel; CabDrivingModeDirector director; bool research;
        public CabDrivingModeDirector Director=>director;

        public bool BlocksPointer(Vector2 guiPoint)=>ShowPanel&&panel!=null&&panel.ContainsGui(guiPoint);
        void OnEnable()
        {
            driver=GetComponent<CabSimulationDriver>();facade=GetComponent<CabEngineState>();
            driver.BeforeSimulationStep+=OnStep;
            driver.CheckpointRestoring+=Relinquish;
            CabManualControlIntent.Requested+=ManualRequested;
            if(Application.isPlaying){director=GetComponent<CabDrivingModeDirector>();if(director==null)director=gameObject.AddComponent<CabDrivingModeDirector>();}
        }
        void OnDisable(){CabManualControlIntent.Requested-=ManualRequested;if(driver!=null){driver.BeforeSimulationStep-=OnStep;driver.CheckpointRestoring-=Relinquish;}TakeOver();panel?.Remove();panel=null;}
        void LateUpdate()=>ReviewPanel();
        void ManualRequested(CabEngineState owner){if(owner==facade)Relinquish();}
        [Serializable] public sealed class ResearchCheckpoint
        {
            public int version;
            public string physics,controller,adapter,route,v2,v3;
            public bool useV3;
            public bool useRoute,adaptive;public int objective;
        }
        public void SetPaused(bool paused){driver.SimulationPaused=paused;}
        public string CaptureResearchCheckpoint()
        {
            if(!driver.SimulationPaused)throw new InvalidOperationException("Pause before saving research state");
            if(Active&&corridorPilot!=null)throw new InvalidOperationException("走廊自动运行不支持研究检查点");
            var state=new AtoAdapterState{Active=Active,HadCommand=hadCommand,LastControl=lastControl,LastThrottle=lastThrottle,LastBrake=lastBrake,HeldTicks=heldTicks,Method=(int)Method,RelativeTarget=RelativeTargetMeters,TargetSpeed=TargetSpeedMps,Penalty=SwitchPenalty,MinimumBrakeTicks=MinimumBrakeTicks};
            return JsonUtility.ToJson(new ResearchCheckpoint{version=3,useV3=UseV3,v3=v3Controller==null?null:SimulationCodec.Encode(v3Controller.Snapshot),useRoute=UseRouteController,adaptive=AdaptiveV2,objective=(int)Objective,route=routeController?.Task.Encode(),v2=routeController==null?null:SimulationCodec.Encode(routeController.Snapshot),physics=driver.CaptureCheckpoint(),controller=controller==null?null:SimulationCodec.Encode(CabAtoCheckpoint.Capture(controller)),adapter=SimulationCodec.Encode(state)});
        }
        public void RestoreResearchCheckpoint(string json)
        {
            if(!driver.SimulationPaused)throw new InvalidOperationException("Pause before restoring research state");
            var pack=JsonUtility.FromJson<ResearchCheckpoint>(json);
            if(pack==null||(pack.version!=1&&pack.version!=2&&pack.version!=3))throw new ArgumentException("Unsupported research checkpoint");
            CabSimulationDriver.ValidateCheckpoint(pack.physics);
            var physics=JsonUtility.FromJson<CabSimulationDriver.Checkpoint>(pack.physics);
            var physicalState=SimulationCodec.Decode<SimulationState>(physics.exactState);
            var adapter=SimulationCodec.Decode<AtoAdapterState>(pack.adapter);CabAtoCheckpoint.ValidateAdapter(adapter,physicalState.Tick);
            var candidate=string.IsNullOrEmpty(pack.controller)?null:CabAtoCheckpoint.Restore(SimulationCodec.Decode<AtoLegacyState>(pack.controller));
            CabAtoControllerV2 routeCandidate=null;
            if(pack.version>=2){if(pack.objective<0||pack.objective>2)throw new ArgumentException("Invalid objective");if(!string.IsNullOrEmpty(pack.v2))routeCandidate=CabAtoControllerV2.Restore(AtoRouteTask.Decode(pack.route),SimulationCodec.Decode<AtoV2State>(pack.v2),physicalState.Tick);}
            CabAtoControllerV3 v3Candidate=null;
            // An inactive checkpoint may carry no V3 controller yet (V3 selected before the first engagement, or an engagement that did not start); an active one must.
            if(pack.version==3&&pack.useV3&&(adapter.Active||!string.IsNullOrEmpty(pack.v3))){if(string.IsNullOrEmpty(pack.v3)||string.IsNullOrEmpty(pack.route))throw new ArgumentException("Missing V3 state");v3Candidate=CabAtoControllerV3.Restore(AtoRouteTask.Decode(pack.route),CabAtoControllerV3.DecodeCheckpoint(pack.v3),physicalState.Tick);if(adapter.Active&&v3Candidate.Snapshot.LastTick!=adapter.LastControl)throw new ArgumentException("Inconsistent V3 schedule");}
            if(adapter.Active&&(pack.version==3&&pack.useV3?v3Candidate==null:pack.version>=2&&pack.useRoute?routeCandidate==null:candidate==null))throw new ArgumentException("Active checkpoint lacks controller");
            if(routeCandidate!=null&&adapter.Active&&!(pack.version==3&&pack.useV3)&&routeCandidate.Snapshot.LastTick!=adapter.LastControl)throw new ArgumentException("Inconsistent V2 schedule");
            if(candidate!=null&&CabAtoCheckpoint.Capture(candidate).LastTick>physicalState.Tick)throw new ArgumentException("Controller ahead of physics");
            driver.RestoreCheckpoint(pack.physics);
            corridorPilot=null;
            controller=candidate;routeController=routeCandidate;v3Controller=v3Candidate;UseV3=pack.version==3&&pack.useV3;UseRouteController=pack.version>=2&&pack.useRoute;AdaptiveV2=pack.adaptive;Objective=(AtoObjective)pack.objective;Active=adapter.Active;hadCommand=adapter.HadCommand;lastControl=adapter.LastControl;
            lastThrottle=adapter.LastThrottle;lastBrake=adapter.LastBrake;heldTicks=adapter.HeldTicks;Status="研究状态已恢复（暂停）";
            Method=(AtoMethod)adapter.Method;RelativeTargetMeters=(float)adapter.RelativeTarget;TargetSpeedMps=(float)adapter.TargetSpeed;SwitchPenalty=adapter.Penalty;MinimumBrakeTicks=adapter.MinimumBrakeTicks;
        }
        public bool Engage()
        {
            driver.EnsureInitialized();var s=driver.Model.State;
            if(!s.Running||s.PipeKpa<470||s.MainKpa<600||driver.ParkingBrake||facade.Reverser!=ReverserPosition.Forward)
            {Status="请先启机、充风、前进换向并缓解停放制动";return false;}
            if(facade.OnOwnRoute)return EngageCorridor(s);
            CabAtoControllerV2 nextRoute;
            CabAtoControllerV3 nextV3;
            CabAtoController nextLegacy;
            try
            {
                nextRoute=(UseRouteController||UseV3)?new CabAtoControllerV2(AtoRouteTask.Standard(s.PositionM),s.Tick,Objective,AdaptiveV2):null;
                nextV3=UseV3?new CabAtoControllerV3(AtoRouteTask.Standard(s.PositionM),s.Tick,Objective,s.SpeedMps):null;
                nextLegacy=new CabAtoController(Method,s.PositionM+RelativeTargetMeters,TargetSpeedMps,180,SwitchPenalty,MinimumBrakeTicks);
            }
            catch(ArgumentException e){Status="无法建立轨迹："+e.Message;return false;}
            catch(InvalidOperationException e){Status="无法建立轨迹："+e.Message;return false;}
            corridorPilot=null;routeController=nextRoute;v3Controller=nextV3;controller=nextLegacy;
            lastControl=-1;hadCommand=false;heldTicks=0;Active=true;Status="自动运行已接管";return true;
        }
        // the corridor: to the next station ahead, by its posted limits and grades
        bool EngageCorridor(SimulationState s)
        {
            var line=FindAnyObjectByType<World.RailwayCorridorAlignment>();
            if(line==null){Status="该线路不支持自动运行";return false;}
            line.EnsureBuilt();
            double target=double.MaxValue;string name=null;
            foreach(var station in line.Stations)if(station.stopS>s.PositionM+20&&station.stopS<target){target=station.stopS;name=station.displayName;}
            if(name==null){Status="前方没有车站（回程请换端后手动驾驶）";return false;}
            var parts=line.Segments;var starts=new double[parts.Count];var limits=new double[parts.Count];double at=line.RangeStart;
            for(int i=0;i<parts.Count;i++){starts[i]=at;at+=parts[i].length;limits[i]=(parts[i].postedSpeedLimitKph>0f?parts[i].postedSpeedLimitKph:50f)/3.6;}
            try{corridorPilot=new CorridorAtoPilot(target,starts,limits,driver.RouteGradePermille,s.Seed,driver.Model.Config);}
            catch(ArgumentException e){Status="无法建立走廊任务："+e.Message;return false;}
            routeController=null;v3Controller=null;controller=null;
            lastControl=-1;hadCommand=false;heldTicks=0;Active=true;Status="自动运行已接管，前往"+name;return true;
        }
        public void TakeOver(){if(Active&&facade!=null)facade.SetThrottle(0);Relinquish();}
        void Relinquish(){Active=false;hadCommand=false;Status="人工接管，自动命令停止";}
        void OnStep(long tick)
        {
            if(!Active)return;
            // Physical/manual command changes always relinquish ownership before the next step.
            if(hadCommand&&(facade.ThrottleNotch!=lastThrottle||(int)facade.BrakePos!=lastBrake)||
                !facade.IsEngineRunning||driver.ParkingBrake||facade.Reverser!=ReverserPosition.Forward||facade.IndependentBrakeNotch>0)
            {Relinquish();return;}
            var s=driver.Model.State;
            heldTicks=(corridorPilot!=null?corridorPilot.Arrived:UseV3?v3Controller.Snapshot.Arrival>=0:UseRouteController?routeController.Arrived:controller.BrakingPhase)&&Math.Abs(s.SpeedMps)<.01?heldTicks+1:0;
            if(heldTicks>=100){facade.SetThrottle(0);facade.SetBrakeNotch(BrakeNotch.Full);Active=false;Status=$"停车结束，误差 {SignedErrorMeters:F2} m";return;}
            if(lastControl>=0&&tick-lastControl<5)return;
            lastControl=tick;
            try
            {
                var observation=new AtoObservation{Tick=tick,Position=s.PositionM,Speed=s.SpeedMps,Acceleration=s.Acceleration,PipeKpa=s.PipeKpa,ControlKpa=s.ControlKpa,CylinderKpa=s.TrainCylinderKpa};
                var command=corridorPilot!=null?corridorPilot.Decide(s,driver.Input):UseV3?v3Controller.Decide(observation,facade.ThrottleNotch,(int)facade.BrakePos):UseRouteController?routeController.Decide(observation):controller.Decide(observation);
                if(command.Throttle==0)facade.SetThrottle(0);
                facade.SetBrakeNotch((BrakeNotch)command.Brake);
                bool accepted=facade.SetThrottle(command.Throttle);
                lastThrottle=facade.ThrottleNotch;lastBrake=(int)facade.BrakePos;hadCommand=true;
                if(corridorPilot!=null?corridorPilot.Intervention:UseV3?v3Controller.Snapshot.Intervention:UseRouteController&&routeController.Intervention)Active=false;
                Status=accepted?command.Reason.Replace("Smooth","平稳").Replace("AirSaving","省气").Replace("Punctual","准点"):"联锁拒绝牵引，等待缓解";
            }
            catch(Exception e){facade.SetThrottle(0);facade.SetBrakeNotch(BrakeNotch.Full);Active=false;Status="自动控制退出："+e.Message;}
        }
        public void ReviewPanel()
        {
            if(!Application.isPlaying)return;
            if(!ShowPanel){panel?.Remove();panel=null;return;}
            if(panel==null||!panel.Alive)BuildPanel();
            panel.Refresh();
        }
        void BuildPanel()
        {
            panel?.Remove();
            var p=panel=new InteractPanel(PanelDock.TopRight,520f,folded:"驾驶模式",icon:Icon.Wheel);
            var choose=new InteractPanel.Chip[CabDrivingModeDirector.Names.Length];
            for(int i=0;i<choose.Length;i++){var mode=(DriveMode)i;choose[i]=new InteractPanel.Chip(CabDrivingModeDirector.Names[i],()=>director.Mode=mode,()=>director!=null&&director.Mode==mode);}
            p.Chips(choose);
            p.Text(()=>director==null?"":CabDrivingModeDirector.About[(int)director.Mode]);
            p.Text(()=>director.LearnedList(),InteractTheme.Small,visible:()=>director!=null&&director.Mode==DriveMode.Learn);
            p.Chips(new InteractPanel.Chip("忘掉我的习惯",()=>director.Forget(),null,()=>director!=null&&director.Mode==DriveMode.Learn),
                new InteractPanel.Chip("交还托管",()=>director.Resume(),null,()=>director!=null&&director.Mode==DriveMode.Auto&&director.Suspended),
                new InteractPanel.Chip("人工接管",TakeOver,null,()=>Active));
            p.Toggle(()=>"研究选项",()=>research,v=>research=v);
            p.Text(()=>"自动运行为简化模型原型",InteractTheme.Small,InteractTheme.TextMute,visible:()=>research);
            p.Text(()=>Status,visible:()=>research||Active);
            p.Toggle(()=>"使用 V3 实验控制器（V2 保持默认）",()=>UseV3,v=>UseV3=v,()=>research&&!Active&&!driver.SimulationPaused);
            p.Chips(new InteractPanel.Chip("准备完成后启用自动运行",()=>Engage(),null,()=>research&&!Active));
            var modes=new System.Collections.Generic.List<InteractPanel.Chip>();
            foreach(AtoObjective each in Enum.GetValues(typeof(AtoObjective))){var mode=each;modes.Add(new InteractPanel.Chip(mode==AtoObjective.Smooth?"平稳":mode==AtoObjective.AirSaving?"省气":"准点",()=>SelectMode(mode),()=>Objective==mode,()=>research));}
            p.Chips(modes.ToArray());
            p.Text(()=>{double eta=UseV3&&v3Controller!=null?v3Controller.Snapshot.PredictedArrival:routeController.Snapshot.PredictedArrival;return $"限速 {routeController.Task.LimitAt(driver.Model.State.PositionM):F1}m/s · 剩余 {-SignedErrorMeters:F1}m · 预计偏差 {eta-routeController.Task.TargetSeconds:F1}s";},InteractTheme.Small,visible:()=>research&&UsesRoute&&driver.Model!=null);
            p.Text(()=>$"V3 估计制动响应 {v3Controller.Snapshot.BrakeGain:F2} · 到达 {v3Controller.Snapshot.Arrival:F1}s",InteractTheme.Small,visible:()=>research&&UseV3&&v3Controller!=null);
            p.Text(()=>$"目标误差 {SignedErrorMeters:F2}m · 估计减速度 {(UseRouteController&&routeController!=null?routeController.Snapshot.Gain:controller.EstimatedDeceleration):F2}m/s²",InteractTheme.Small,visible:()=>research&&controller!=null);
            p.Chips(new InteractPanel.Chip(()=>driver.SimulationPaused?"继续":"暂停",()=>SetPaused(!driver.SimulationPaused),null,()=>research),
                new InteractPanel.Chip("保存研究检查点",()=>Try("保存检查点",()=>SaveResearchFile(CheckpointPath)),null,()=>research&&driver.SimulationPaused),
                new InteractPanel.Chip("恢复",()=>Try("恢复检查点",()=>LoadResearchFile(CheckpointPath)),null,()=>research&&driver.SimulationPaused&&File.Exists(CheckpointPath)));
        }
    }
}
