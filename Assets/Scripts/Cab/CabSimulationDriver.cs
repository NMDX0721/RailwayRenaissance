using System;
using UnityEngine;
using RailwayRenaissance.UI.Interact;
using RailwayRenaissance.Cab.Simulation;

namespace RailwayRenaissance.Cab
{
    [RequireComponent(typeof(CabEngineState))]
    public sealed class CabSimulationDriver : MonoBehaviour
    {
        [SerializeField] SimulationConfig configuration=new SimulationConfig();
        [SerializeField] int noWorldSeedReviewFallback=20261021;
        [SerializeField] bool parkingBrake=true, coolingFailure, compressorFailure, wetRail;
        [SerializeField,Range(-40,40)] float gradePermille;
        CabEngineState facade;
        CabStartupControls startup;
        // the master switch that counts: the keyed cab's, else this car's own
        CabStartupControls Live { get { var keyed = CabChangeover.Keyed; return keyed != null ? keyed : startup; } }
        CabInteriorLighting interiorLights;
        CabExteriorLighting exteriorLights;
        SimulationClock clock=new SimulationClock();
        InteractPanel panel;
        double? restoredGrip,restoredGrade;
        [SerializeField] bool showReviewPanel=true;
        public bool ReviewPanelVisible {get=>showReviewPanel;set=>showReviewPanel=value;}
        public bool BlocksPointer(Vector2 screenPoint)
        {
            var point=new Vector2(screenPoint.x,Screen.height-screenPoint.y);
            var ato=GetComponent<Research.CabAtoResearchDriver>();
            return showReviewPanel&&panel!=null&&panel.ContainsGui(point)||ato!=null&&ato.isActiveAndEnabled&&ato.BlocksPointer(point);
        }
        void Update()
        {
            if(UnityEngine.InputSystem.Keyboard.current?.f2Key.wasPressedThisFrame==true)showReviewPanel=!showReviewPanel;
        }
        public CabSimulation Model {get;private set;}
        public double CoolingFanTargetRpm => Model?.CoolingFanTargetRpm(Input) ?? 0d;
        public SimulationInput Input {get;private set;}=new SimulationInput();
        public event Action<long> BeforeSimulationStep;
        public event Action CheckpointRestoring;
        public bool SimulationPaused {get;set;}
        // Optional route profile: grade (permille, positive uphill toward increasing PositionM) read from the vehicle position each tick.
        public Func<double,double> RouteGradePermille {get;set;}
        public Func<double> WeatherRailGrip {get;set;}
        public Func<double> WeatherAmbientC {get;set;}
        public bool ParkingBrake {get=>parkingBrake;set=>parkingBrake=value;}
        public void ConfigureReviewSeed(int seed) {noWorldSeedReviewFallback=seed;}
        void OnEnable()
        {
            facade=GetComponent<CabEngineState>();
            if(facade.DetailedSimulation!=null&&facade.DetailedSimulation!=this)throw new InvalidOperationException("Multiple simulation writers");
            facade.DetailedSimulation=this;
        }
        void OnDisable() {if(facade!=null&&facade.DetailedSimulation==this)facade.DetailedSimulation=null;panel?.Remove();panel=null;}
        void LateUpdate()=>ReviewPanel();
        public void EnsureInitialized()
        {
            if(Model!=null)return;
            facade=GetComponent<CabEngineState>();startup=GetComponentInChildren<CabStartupControls>(true);
            interiorLights=GetComponentInParent<CabInteriorLighting>();exteriorLights=GetComponentInParent<CabExteriorLighting>();
            string seed=GameData.CurrentSeed?.seedCode??GameData.CurrentSeed?.seedId;
            int value=noWorldSeedReviewFallback;
            if(!string.IsNullOrEmpty(seed)){unchecked{uint hash=2166136261;foreach(char c in seed){hash^=c;hash*=16777619;}value=(int)hash;}}
            Model=new CabSimulation(value,configuration);
            facade.ApplySimulation(Model.State);
        }
        public void Advance(double seconds)
        {
            if(SimulationPaused)return;
            EnsureInitialized();facade.UseDebugSpeedOverride=false;
            ReadCommands();
            clock.Advance(seconds,()=>
            {
                if(BeforeSimulationStep!=null)
                {
                    facade.ApplySimulation(Model.State);
                    BeforeSimulationStep.Invoke(Model.State.Tick);
                    ReadCommands();
                }
                Model.Step(Input);
            });
            facade.ApplySimulation(Model.State);
            ApplyPower();
        }
        void ReadCommands()
        {
            var cab=Live;Input.Master=cab!=null&&cab.MasterEnabled;
            Input.FuelPump=facade.FuelPumpOn;Input.EngineRun=facade.IsEngineStarted;
            Input.Direction=(int)facade.Reverser;Input.Throttle=facade.ThrottleNotch;Input.Brake=(int)facade.BrakePos;
            Input.IndependentBrake=facade.IndependentBrakeNotch;Input.Sand=facade.SandOn;
            Input.ParkingBrake=parkingBrake;Input.GradePermille=RouteGradePermille!=null&&Model!=null?RouteGradePermille(Model.State.PositionM):restoredGrade??gradePermille;
            Input.RailGrip=restoredGrip??(WeatherRailGrip!=null?WeatherRailGrip():(wetRail?.55:1));
            if(WeatherAmbientC!=null)Input.AmbientC=WeatherAmbientC();
            Input.CoolingFailure=coolingFailure;Input.CompressorFailure=compressorFailure;
        }
        void ApplyPower()
        {
            bool generated=Model.State.Running&&Model.State.Rpm>=configuration.IdleRpm*.9;
            bool normal=Input.Master&&generated,backup=Input.Master&&Model.State.Battery>.2;
            if(interiorLights!=null&&(interiorLights.MainPower!=normal||interiorLights.BatteryPower!=backup))interiorLights.SetSupply(normal,backup);
            if(exteriorLights!=null&&exteriorLights.PowerAvailable!=(normal||backup))exteriorLights.SetPowerAvailable(normal||backup);
        }
        [Serializable] public sealed class Checkpoint
        {
            public int version=2; public string exactConfig,exactState,exactInput,remainder;
        }
        public string CaptureCheckpoint()
        {EnsureInitialized();if(SimulationPaused)ReadCommands();return JsonUtility.ToJson(new Checkpoint{exactConfig=SimulationCodec.Encode(configuration),exactState=SimulationCodec.Encode(Model.State),exactInput=SimulationCodec.Encode(Input),remainder=clock.Remainder.ToString("R",System.Globalization.CultureInfo.InvariantCulture)},true);}
        // Restore via a cold/paused scene; global game slot integration is intentionally separate.
        public static void ValidateCheckpoint(string json)
        {
            var saved=JsonUtility.FromJson<Checkpoint>(json);
            if(saved==null||saved.version!=2||!double.TryParse(saved.remainder,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double rest)||double.IsNaN(rest)||double.IsInfinity(rest)||rest<0||rest>=CabSimulation.StepSeconds)
                throw new ArgumentException("Invalid simulation checkpoint");
            var config=SimulationCodec.Decode<SimulationConfig>(saved.exactConfig);
            var input=SimulationCodec.Decode<SimulationInput>(saved.exactInput);input.Validate();
            var state=SimulationCodec.Decode<SimulationState>(saved.exactState);new CabSimulation(state.Seed,config).Restore(state);
        }
        public void RestoreCheckpoint(string json)
        {
            ValidateCheckpoint(json);
            var saved=JsonUtility.FromJson<Checkpoint>(json);
            if(saved==null||saved.version!=2||!double.TryParse(saved.remainder,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double remainder)||double.IsNaN(remainder)||double.IsInfinity(remainder)||remainder<0||remainder>=CabSimulation.StepSeconds)
                throw new ArgumentException("Invalid simulation checkpoint");
            var config=SimulationCodec.Decode<SimulationConfig>(saved.exactConfig);var input=SimulationCodec.Decode<SimulationInput>(saved.exactInput);var state=SimulationCodec.Decode<SimulationState>(saved.exactState);
            input.Validate();var candidate=new CabSimulation(state.Seed,config);candidate.Restore(state);
            EnsureInitialized();
            var cab=Live;if(cab!=null&&cab.MasterEnabled!=input.Master)throw new InvalidOperationException("Restore requires matching key/master state in the paused cockpit");
            CheckpointRestoring?.Invoke();
            configuration=config;Model=candidate;Input=input;clock.Remainder=remainder;
            parkingBrake=Input.ParkingBrake;coolingFailure=Input.CoolingFailure;compressorFailure=Input.CompressorFailure;
            gradePermille=(float)Input.GradePermille;wetRail=Input.RailGrip<1;restoredGrip=Input.RailGrip;restoredGrade=Input.GradePermille;
            GetComponent<CabEngineState>().RestoreSimulationCommands(Input);
            GetComponent<CabEngineState>().ApplySimulation(Model.State);
            ApplyPower();
        }
        public void ReviewPanel()
        {
            if(!Application.isPlaying)return;
            if(!showReviewPanel){panel?.Remove();panel=null;return;}
            EnsureInitialized();
            if(panel==null||!panel.Alive)BuildPanel();
            panel.Refresh();
        }
        void BuildPanel()
        {
            panel?.Remove();
            var p=panel=new InteractPanel(PanelDock.BottomLeft,520f,"模拟测试 · F2 收起").Offset(24f,90f);
            InteractPanel.Chip C(string label,Action act,Func<bool> lit=null)=>new InteractPanel.Chip(label,act,lit);
            p.Text(()=>{var s=Model.State;return $"{(s.Cranking?"启动中":s.Running?"运转":"停机")}  {s.SpeedMps*3.6:F1} km/h  {s.Rpm:F0} r/min  水温 {s.CoolantC:F1}℃  风扇 {CoolingFanTargetRpm:F0} rpm";},InteractTheme.Small);
            p.Text(()=>$"总风 {Model.State.MainKpa:F0}  管压 {Model.State.PipeKpa:F0}  制动缸 {Model.State.LocoCylinderKpa:F0} kPa",InteractTheme.Small);
            p.Chips(C("插钥匙",()=>startup?.InsertKey()),C("开主控",()=>startup?.SetMaster(true)),C("开油泵",()=>startup?.SetFuelPump(true)),C("启动",()=>startup?.TryStartEngine()),C("停机",()=>startup?.StopEngine()));
            p.Chips(C("后退",()=>Manual(()=>facade.SetReverser(ReverserPosition.Reverse)),()=>facade.Reverser==ReverserPosition.Reverse),
                C("中立",()=>Manual(()=>facade.SetReverser(ReverserPosition.Neutral)),()=>facade.Reverser==ReverserPosition.Neutral),
                C("前进",()=>Manual(()=>facade.SetReverser(ReverserPosition.Forward)),()=>facade.Reverser==ReverserPosition.Forward));
            p.Chips(C("牵引 −",()=>Manual(facade.ThrottleDown)),new InteractPanel.Chip(()=>"牵引 + （现 "+facade.ThrottleNotch+" 档）",()=>Manual(facade.ThrottleUp)));
            string[] notches={"缓解","运转","初制","全制","紧急"};
            var chips=new InteractPanel.Chip[notches.Length];
            for(int i=0;i<notches.Length;i++){int index=i;chips[i]=C(notches[i],()=>Manual(()=>facade.SetBrakeNotch((BrakeNotch)index)),()=>(int)facade.BrakePos==index);}
            p.Chips(chips);
            p.Slider(()=>"独立制动",0f,1f,()=>facade.IndependentBrakeNotch,v=>{if(v!=facade.IndependentBrakeNotch)Manual(()=>facade.SetIndependentBrake(v));});
            p.Toggle(()=>"停放制动（冷车默认施加）",()=>parkingBrake,v=>Manual(()=>parkingBrake=v));
            p.Toggle(()=>"低黏着",()=>wetRail,v=>{wetRail=v;restoredGrip=null;});
            p.Toggle(()=>"冷却故障",()=>coolingFailure,v=>coolingFailure=v);
            p.Toggle(()=>"空压机故障",()=>compressorFailure,v=>compressorFailure=v);
            p.Slider(()=>$"坡度 {gradePermille:F0}‰  牵引 {Model.State.TractionN/1000:F1} kN  制动 {Model.State.BrakeN/1000:F1} kN",-40f,40f,()=>gradePermille,v=>{if(v!=gradePermille){gradePermille=v;restoredGrade=null;}});
            p.Text(()=>Model.State.ThermalTrip?"过热保护：停机冷却后复位":facade.LastProcedureWarning,InteractTheme.Small,InteractTheme.Urgent);
            p.Chips(new InteractPanel.Chip("复位热保护",()=>Model.ResetThermalTrip(),null,()=>Model.State.ThermalTrip));
        }
        void Manual(Action command){Research.CabManualControlIntent.Notify(facade);command();}
    }
}
