"""Run the PR's actual adapter in a .NET harness with explicit Unity boundary stubs."""
from pathlib import Path
import subprocess,difflib,json,sys
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'scratch'/(sys.argv[1] if len(sys.argv)>1 else 'pr9-checkpoint-20261102')
OUT.mkdir(exist_ok=False)
paths=['Assets/Scripts/Cab/CabSimulation.cs','Assets/Scripts/Cab/CabSimulationCodec.cs']
paths+=['Assets/Scripts/Cab/Research/'+n+'.cs' for n in ('AtoRouteTask','AtoTrajectoryPlanner','CabAtoController','CabAtoControllerV2','CabAtoControllerV3','CabAtoCheckpoint','CabAtoResearchDriver')]
for p in paths:
    b=subprocess.check_output(['git','show','31f5e84:'+p],cwd=ROOT)
    (OUT/Path(p).name).write_bytes(b)
adapter=OUT/'CabAtoResearchDriver.cs'
original=adapter.read_text(encoding='utf-8-sig')
# Exclude presentation only; all checkpoint and Engage methods remain the PR source.
logic=original[:original.index('        void OnGUI()')]+'    }\n}\n'
adapter.write_text(logic,encoding='utf-8')
(OUT/'Harness.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net6.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup></Project>')
(OUT/'Shim.cs').write_text(r'''
using System;using System.Collections.Generic;using System.Text.Json;
using RailwayRenaissance.Cab.Simulation;
namespace UnityEngine {
public class MonoBehaviour {public Dictionary<Type,object> Components=new();public T GetComponent<T>()=>(T)Components[typeof(T)];}
public class RequireComponent:Attribute {public RequireComponent(params Type[] t){}}
public class DisallowMultipleComponent:Attribute {}
public class Font {} public struct Vector2 {} public struct Rect {public Rect(float a,float b,float c,float d){}public bool Contains(Vector2 p)=>false;}
public static class Application {public static string persistentDataPath=".";}
public static class JsonUtility {static JsonSerializerOptions o=new(){IncludeFields=true};public static string ToJson(object x)=>JsonSerializer.Serialize(x,x.GetType(),o);public static T FromJson<T>(string x)=>JsonSerializer.Deserialize<T>(x,o);}
}
namespace RailwayRenaissance.Cab {
public enum ReverserPosition {Reverse=-1,Neutral=0,Forward=1} public enum BrakeNotch {Release=0,Run=1,Common=2,Full=3,Emergency=4}
public class CabEngineState {public bool IsEngineRunning=true; public ReverserPosition Reverser=ReverserPosition.Forward;public int ThrottleNotch;public BrakeNotch BrakePos=BrakeNotch.Run;public float IndependentBrakeNotch; public bool SetThrottle(int t){ThrottleNotch=t;return true;}public void SetBrakeNotch(BrakeNotch b){BrakePos=b;}}
public static class CabManualControlIntent {public static event Action<CabEngineState> Requested;}
public class CabSimulationDriver {
public CabSimulation Model=new(1100);public bool SimulationPaused,ParkingBrake;public int Restores;
public event Action<long> BeforeSimulationStep;public event Action CheckpointRestoring;
public void EnsureInitialized(){} public class Checkpoint {public string exactState;}
public string CaptureCheckpoint()=>UnityEngine.JsonUtility.ToJson(new Checkpoint{exactState=SimulationCodec.Encode(Model.State)});
public static void ValidateCheckpoint(string s){SimulationCodec.Decode<SimulationState>(UnityEngine.JsonUtility.FromJson<Checkpoint>(s).exactState);}
public void RestoreCheckpoint(string s){Restores++;CheckpointRestoring?.Invoke();}
}
}
''',encoding='utf-8')
(OUT/'Program.cs').write_text(r'''
using System;using System.Reflection;using UnityEngine;using RailwayRenaissance.Cab;using RailwayRenaissance.Cab.Research;
static (CabAtoResearchDriver,CabSimulationDriver) Make(){var d=new CabSimulationDriver();d.Model.State.Running=true;d.Model.State.PipeKpa=500;d.Model.State.MainKpa=800;var a=new CabAtoResearchDriver{UseV3=true};a.Components[typeof(CabSimulationDriver)]=d;a.Components[typeof(CabEngineState)]=new CabEngineState();typeof(CabAtoResearchDriver).GetMethod("OnEnable",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(a,null);return(a,d);}
int failed=0;
void Case(string name,Action action){try{action();Console.WriteLine("PASS "+name);}catch(Exception e){failed++;Console.WriteLine("FAIL "+name+" "+e.GetType().Name+": "+e.Message);}}
Case("never_engaged_roundtrip",()=>{var(a,d)=Make();a.SetPaused(true);a.RestoreResearchCheckpoint(a.CaptureResearchCheckpoint());if(a.Active)throw new Exception("active");});
Case("failed_planning_roundtrip",()=>{var(a,d)=Make();d.Model.State.SpeedMps=13;if(a.Engage())throw new Exception("unexpected engagement");a.SetPaused(true);a.RestoreResearchCheckpoint(a.CaptureResearchCheckpoint());if(a.Active)throw new Exception("active");});
Case("active_missing_v3_rejected_before_physics_restore",()=>{var(a,d)=Make();if(!a.Engage())throw new Exception("engage");a.SetPaused(true);var p=JsonUtility.FromJson<CabAtoResearchDriver.ResearchCheckpoint>(a.CaptureResearchCheckpoint());p.v3=null;try{a.RestoreResearchCheckpoint(JsonUtility.ToJson(p));throw new Exception("accepted");}catch(ArgumentException){}if(d.Restores!=0)throw new Exception("physics mutated");});
Case("old_inactive_route_only_roundtrip",()=>{var(a,d)=Make();if(!a.Engage())throw new Exception("engage");a.TakeOver();a.SetPaused(true);var p=JsonUtility.FromJson<CabAtoResearchDriver.ResearchCheckpoint>(a.CaptureResearchCheckpoint());p.v3=null;a.RestoreResearchCheckpoint(JsonUtility.ToJson(p));if(a.Active)throw new Exception("active");});
Case("present_v3_missing_route_rejected",()=>{var(a,d)=Make();a.Engage();a.TakeOver();a.SetPaused(true);var p=JsonUtility.FromJson<CabAtoResearchDriver.ResearchCheckpoint>(a.CaptureResearchCheckpoint());p.route=null;try{a.RestoreResearchCheckpoint(JsonUtility.ToJson(p));throw new Exception("accepted");}catch(ArgumentException){}if(d.Restores!=0)throw new Exception("physics mutated");});
Console.WriteLine("FAILED="+failed);Environment.ExitCode=failed==0?0:1;
''',encoding='utf-8')
def run(name):
    r=subprocess.run(['dotnet','run','-c','Release','--project',str(OUT/'Harness.csproj')],cwd=ROOT,capture_output=True,text=True,encoding='utf-8',errors='replace')
    (OUT/(name+'.log')).write_text(r.stdout+'\n'+r.stderr,encoding='utf-8');print(name,r.returncode,r.stdout,flush=True);return r.returncode
before=run('before')
new=original.replace('(adapter.Active||!string.IsNullOrEmpty(pack.v3)||!string.IsNullOrEmpty(pack.route))','(adapter.Active||!string.IsNullOrEmpty(pack.v3))')
new=new.replace('            routeController=(UseRouteController||UseV3)?','            var newRoute=(UseRouteController||UseV3)?')
new=new.replace('            try{v3Controller=UseV3?', '            CabAtoControllerV3 newV3;\n            try{newV3=UseV3?')
new=new.replace('            controller=new CabAtoController(Method,','            var newLegacy=new CabAtoController(Method,')
new=new.replace('            lastControl=-1;hadCommand=false;', '            routeController=newRoute;v3Controller=newV3;controller=newLegacy;\n            lastControl=-1;hadCommand=false;')
assert new!=original
adapter.write_text(new[:new.index('        void OnGUI()')]+'    }\n}\n',encoding='utf-8')
after=run('after')
report=ROOT/'docs/research/pr9_audit_20261102'
report.mkdir(exist_ok=True)
(report/'checkpoint_repair.patch').write_text(''.join(difflib.unified_diff(original.splitlines(True),new.splitlines(True),fromfile='a/Assets/Scripts/Cab/Research/CabAtoResearchDriver.cs',tofile='b/Assets/Scripts/Cab/Research/CabAtoResearchDriver.cs')),encoding='utf-8')
(report/'checkpoint_harness.json').write_text(json.dumps({'commit':'31f5e84de52ee00c9f7d657105a548fe9b4f4d12','beforeExit':before,'afterExit':after,'scope':'actual adapter checkpoint/Engage code compiled with real pure controllers and kernel; Unity API, facade and driver IO stubbed; no Unity Play validation','patchAppliedToGame':False},indent=2))
assert before==1 and after==0
