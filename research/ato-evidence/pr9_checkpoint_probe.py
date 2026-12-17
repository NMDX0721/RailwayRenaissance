"""Run PR9's real adapter in a .NET harness with explicitly limited Unity stubs."""
from pathlib import Path
import subprocess
import json
import difflib

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'scratch/pr9-checkpoint-probe-20261102-r2'
OUT.mkdir(parents=True,exist_ok=False)
commit='31f5e84de52ee00c9f7d657105a548fe9b4f4d12'
names=['Assets/Scripts/Cab/CabSimulation.cs','Assets/Scripts/Cab/CabSimulationCodec.cs']+['Assets/Scripts/Cab/Research/'+n+'.cs' for n in ['AtoRouteTask','AtoTrajectoryPlanner','CabAtoController','CabAtoControllerV2','CabAtoControllerV3','CabAtoCheckpoint','CabAtoResearchDriver']]
for name in names:
    (OUT/Path(name).name).write_bytes(subprocess.check_output(['git','show',commit+':'+name],cwd=ROOT))
(OUT/'Probe.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net6.0</TargetFramework></PropertyGroup></Project>')
stubs=r'''
using System;
using System.Text.Json;
using RailwayRenaissance.Cab.Simulation;
namespace UnityEngine {
 public class MonoBehaviour {public T GetComponent<T>()=>default;}
 public class RequireComponent:Attribute {public RequireComponent(params Type[] x){}}
 public class DisallowMultipleComponent:Attribute{}
 public class Font{}
 public struct Vector2{}
 public struct Rect {public Rect(int a,int b,int c,int d){} public bool Contains(Vector2 p)=>false;}
 public static class Resources {public static T Load<T>(string x)=>default;}
 public class Skin {public Font font;public object box;}
 public static class GUI {public static Skin skin=new Skin();}
 public static class GUILayout {public static void BeginArea(Rect r,object x){}public static void Label(string s){}public static bool Toggle(bool b,string s)=>b;public static bool Button(string s)=>false;public static void BeginHorizontal(){}public static void EndHorizontal(){}public static void EndArea(){}}
 public static class Application {public static string persistentDataPath=>".";}
 public static class JsonUtility {static JsonSerializerOptions options=new(){IncludeFields=true};public static string ToJson(object x,bool pretty=false)=>JsonSerializer.Serialize(x,options);public static T FromJson<T>(string s)=>JsonSerializer.Deserialize<T>(s,options);}
}
namespace RailwayRenaissance.Cab {
 public enum BrakeNotch {Release,Run,Common,Full,Emergency}
 public enum ReverserPosition {Reverse=-1,Neutral=0,Forward=1}
 public class CabEngineState {public bool IsEngineRunning=true; public ReverserPosition Reverser=ReverserPosition.Forward;public int ThrottleNotch;public BrakeNotch BrakePos=BrakeNotch.Run;public float IndependentBrakeNotch;public bool SetThrottle(int x){ThrottleNotch=x;return true;}public void SetBrakeNotch(BrakeNotch x){BrakePos=x;}}
 public static class CabManualControlIntent {public static event Action<CabEngineState> Requested;}
 public class CabSimulationDriver {
  public CabSimulation Model=new(64001); public bool SimulationPaused=true,ParkingBrake;
  public event Action<long> BeforeSimulationStep;public event Action CheckpointRestoring;
  public void EnsureInitialized(){}
  public class Checkpoint {public string exactState;}
  public string CaptureCheckpoint()=>UnityEngine.JsonUtility.ToJson(new Checkpoint{exactState=SimulationCodec.Encode(Model.State)});
  public static void ValidateCheckpoint(string json){}
  public void RestoreCheckpoint(string json){Model.Restore(SimulationCodec.Decode<SimulationState>(UnityEngine.JsonUtility.FromJson<Checkpoint>(json).exactState));}
 }
}
'''
(OUT/'Stubs.cs').write_text(stubs)
program=r'''
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using RailwayRenaissance.Cab;
using RailwayRenaissance.Cab.Research;
using UnityEngine;
var results=new List<object>();
foreach(string scenario in new[]{"before_first_engagement","planner_rejected_at_13mps","selected_after_v2_history","active_missing_v3","v3_present_missing_route"}){
 var a=new CabAtoResearchDriver{UseV3=true};var d=new CabSimulationDriver();var facade=new CabEngineState();
 d.Model.State.Running=true;d.Model.State.PipeKpa=500;d.Model.State.MainKpa=700;
 typeof(CabAtoResearchDriver).GetField("driver",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(a,d);
 typeof(CabAtoResearchDriver).GetField("facade",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(a,facade);
 bool? engaged=null;
 if(scenario=="planner_rejected_at_13mps"){d.Model.State.SpeedMps=13;engaged=a.Engage();if(engaged!=false)throw new Exception("planner should reject");}
 if(scenario=="selected_after_v2_history"){a.UseV3=false;if(!a.Engage())throw new Exception("V2 engage");a.TakeOver();a.UseV3=true;}
 string json=a.CaptureResearchCheckpoint();var pack=JsonUtility.FromJson<CabAtoResearchDriver.ResearchCheckpoint>(json);
 if(scenario=="active_missing_v3"){var adapter=RailwayRenaissance.Cab.Simulation.SimulationCodec.Decode<AtoAdapterState>(pack.adapter);adapter.Active=true;pack.adapter=RailwayRenaissance.Cab.Simulation.SimulationCodec.Encode(adapter);json=JsonUtility.ToJson(pack);}
 if(scenario=="v3_present_missing_route"){if(!a.Engage())throw new Exception("V3 engage");pack=JsonUtility.FromJson<CabAtoResearchDriver.ResearchCheckpoint>(a.CaptureResearchCheckpoint());pack.route=null;pack.v2=null;json=JsonUtility.ToJson(pack);}
 bool restored=true;string error=null;
 try{a.RestoreResearchCheckpoint(json);}catch(ArgumentException e){restored=false;error=e.Message;}
 results.Add(new{scenario,engaged,hasRoute=!string.IsNullOrEmpty(pack.route),hasV3=!string.IsNullOrEmpty(pack.v3),restored,error});
}
Console.WriteLine(JsonSerializer.Serialize(results));
'''
(OUT/'Program.cs').write_text(program)
driver=OUT/'CabAtoResearchDriver.cs';original=driver.read_text(encoding='utf-8')
results={}
for label in ('pr9_original','candidate'):
    if label=='candidate':
        before='adapter.Active||!string.IsNullOrEmpty(pack.v3)||!string.IsNullOrEmpty(pack.route)'
        after='adapter.Active||!string.IsNullOrEmpty(pack.v3)'
        assert original.count(before)==1
        candidate=original.replace(before,after)
        driver.write_text(candidate,encoding='utf-8')
        patch=''.join(difflib.unified_diff(original.splitlines(True),candidate.splitlines(True),fromfile='a/Assets/Scripts/Cab/Research/CabAtoResearchDriver.cs',tofile='b/Assets/Scripts/Cab/Research/CabAtoResearchDriver.cs'))
        dest=ROOT/'docs/research/pr9_audit_20261102'
        dest.mkdir(exist_ok=True)
        (dest/'inactive_checkpoint_candidate.patch').write_text(patch,encoding='utf-8')
    process=subprocess.run(['dotnet','run','-c','Release','--project',str(OUT/'Probe.csproj')],capture_output=True,text=True,encoding='utf-8',check=True)
    (OUT/f'{label}.log').write_text(process.stdout+process.stderr)
    results[label]=json.loads(next(line for line in process.stdout.splitlines() if line.startswith('[{')))
old=[r['restored'] for r in results['pr9_original']];new=[r['restored'] for r in results['candidate']]
assert old==[True,False,False,False,False],old
assert new==[True,True,True,False,False],new
results['boundary']='Real PR9 adapter/controller/codec code; Unity API, JSON and physics adapter stubs. Not Unity Play, GUI or real checkpoint compatibility acceptance.'
(ROOT/'docs/research/pr9_audit_20261102/checkpoint_probe.json').write_text(json.dumps(results,indent=2))
print(json.dumps(results,indent=2))
