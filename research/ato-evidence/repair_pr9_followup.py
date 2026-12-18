"""Build a reviewable PR9 candidate outside the active dirty checkout."""
from pathlib import Path
import subprocess,json,difflib,hashlib,zipfile

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'scratch/pr9-strict-followup-20261102'
OUT.mkdir(exist_ok=False)
REPORT=ROOT/'docs/research/pr9_strict_followup_20261102'
REPORT.mkdir(exist_ok=True)
COMMIT='31f5e84de52ee00c9f7d657105a548fe9b4f4d12'
paths=['Assets/Scripts/Cab/CabSimulation.cs','Assets/Scripts/Cab/CabSimulationCodec.cs']
paths+=['Assets/Scripts/Cab/Research/'+n+'.cs' for n in ('AtoRouteTask','AtoTrajectoryPlanner','CabAtoController','CabAtoControllerV2','CabAtoControllerV3','CabAtoCheckpoint','CabAtoResearchDriver')]
original={p:subprocess.check_output(['git','show',COMMIT+':'+p],cwd=ROOT).decode('utf-8-sig') for p in paths}
changed=dict(original)
driver='Assets/Scripts/Cab/Research/CabAtoResearchDriver.cs'
s=changed[driver]
s=s.replace('(adapter.Active||!string.IsNullOrEmpty(pack.v3)||!string.IsNullOrEmpty(pack.route))','(adapter.Active||!string.IsNullOrEmpty(pack.v3))')
start=s.index('            routeController=(UseRouteController||UseV3)?')
end=s.index('            lastControl=-1;hadCommand=false;',start)
s=s[:start]+'''            CabAtoControllerV2 routeCandidate;
            CabAtoControllerV3 v3Candidate;
            CabAtoController legacyCandidate;
            try
            {
                routeCandidate=(UseRouteController||UseV3)?new CabAtoControllerV2(AtoRouteTask.Standard(s.PositionM),s.Tick,Objective,AdaptiveV2):null;
                v3Candidate=UseV3?new CabAtoControllerV3(AtoRouteTask.Standard(s.PositionM),s.Tick,Objective,s.SpeedMps):null;
                legacyCandidate=new CabAtoController(Method,s.PositionM+RelativeTargetMeters,TargetSpeedMps,180,SwitchPenalty,MinimumBrakeTicks);
            }
            catch(ArgumentException e){Status="无法建立轨迹："+e.Message;return false;}
            catch(InvalidOperationException e){Status="无法建立轨迹："+e.Message;return false;}
            routeController=routeCandidate;v3Controller=v3Candidate;controller=legacyCandidate;
'''+s[end:]
changed[driver]=s
core='Assets/Scripts/Cab/Research/CabAtoControllerV3.cs'
s=changed[core]
s=s.replace('public int Version=1,Mode','public int Version=2,Mode')
s=s.replace('LastThrottleSwitch=-1000;','LastThrottleSwitch=-1000,LastBrakeSwitch=-1000;')
s=s.replace('InitialSpeed=initialSpeed};','InitialSpeed=initialSpeed,LastBrakeSwitch=tick-25};')
old='{Validate(saved,tick);var result=new CabAtoControllerV3(task,saved.StartTick,(AtoObjective)saved.Mode,saved.InitialSpeed);result.state=SimulationCodec.Decode<AtoV3State>(SimulationCodec.Encode(saved));return result;}'
new='''{if(saved==null)throw new ArgumentException("Missing V3 checkpoint");var migrated=SimulationCodec.Decode<AtoV3State>(SimulationCodec.Encode(saved));
            if(migrated.Version==1){migrated.Version=2;migrated.LastBrakeSwitch=tick;}
            Validate(migrated,tick);var result=new CabAtoControllerV3(task,migrated.StartTick,(AtoObjective)migrated.Mode,migrated.InitialSpeed);result.state=migrated;return result;}'''
assert old in s;s=s.replace(old,new)
s=s.replace('s.Version!=1','s.Version!=2')
s=s.replace('s.LastThrottleSwitch< -1000||','s.LastBrakeSwitch< -1000||s.LastBrakeSwitch>tick||s.LastThrottleSwitch< -1000||')
s=s.replace('            state.LastBrake=acceptedBrake;','            if(acceptedBrake!=state.LastBrake)state.LastBrakeSwitch=o.Tick;state.LastBrake=acceptedBrake;')
anchor='                if(throttle>state.LastThrottle&&o.Tick-state.LastThrottleSwitch<25)continue;'
s=s.replace(anchor,anchor+'\n                if(brake!=state.LastBrake&&o.Tick-state.LastBrakeSwitch<25)continue;')
s=s.replace('预测无可行候选：退出自动运行','驻留及预测约束下无可行候选：退出自动运行')
s=s.replace('            return new AtoCommand(chosenT,chosenB,','            if(chosenB!=state.LastBrake)state.LastBrakeSwitch=o.Tick;state.LastBrake=chosenB;\n            return new AtoCommand(chosenT,chosenB,')
changed[core]=s
patch=''.join(''.join(difflib.unified_diff(original[p].splitlines(True),changed[p].splitlines(True),fromfile='a/'+p,tofile='b/'+p)) for p in (driver,core))
(REPORT/'candidate.patch').write_text(patch,encoding='utf-8')
with zipfile.ZipFile(REPORT/'candidate_sources.zip','x',zipfile.ZIP_DEFLATED) as z:
    for p,s in changed.items():z.writestr(p,s)
    z.writestr('repair_pr9_followup.py',Path(__file__).read_bytes())
for p,s in changed.items():(OUT/Path(p).name).write_text(s,encoding='utf-8')
# Only pure controllers are compiled in this test; adapter test uses a separate explicit shim harness.
(OUT/'Study.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net6.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup>'+''.join('<Compile Include="'+Path(p).name+'"/>' for p in paths if p!=driver)+'<Compile Include="Program.cs"/></ItemGroup></Project>')
(OUT/'Program.cs').write_text(r'''
using System;using System.Collections.Generic;using System.IO;using System.Text.Json;using RailwayRenaissance.Cab.Simulation;using RailwayRenaissance.Cab.Research;
var results=new List<object>();
foreach(AtoObjective mode in Enum.GetValues(typeof(AtoObjective))){
 var m=new CabSimulation(1100);var u=new SimulationInput{Master=true,FuelPump=true,EngineRun=true,Brake=1};for(int k=0;k<15000;k++)m.Step(u);u.ParkingBrake=false;u.Direction=1;
 var c=new CabAtoControllerV3(AtoRouteTask.Standard(m.State.PositionM),m.State.Tick,mode);long lastSwitch=-1000;int previous=1,normalViolations=0,exceptionSwitches=0,switches=0;
 for(int i=0;i<18000;i++){
  if(i%5==0){var z=m.State;var o=new AtoObservation{Tick=z.Tick,Position=z.PositionM,Speed=z.SpeedMps,Acceleration=z.Acceleration,PipeKpa=z.PipeKpa,ControlKpa=z.ControlKpa,CylinderKpa=z.TrainCylinderKpa};
   if(i==700){var saved=c.Snapshot;var restored=CabAtoControllerV3.Restore(AtoRouteTask.Standard(0),saved,z.Tick);var a=c.Decide(o,u.Throttle,u.Brake);var b=restored.Decide(o,u.Throttle,u.Brake);if(a.Throttle!=b.Throttle||a.Brake!=b.Brake||SimulationCodec.Encode(c.Snapshot)!=SimulationCodec.Encode(restored.Snapshot))throw new Exception("resume mismatch");c=restored;u.Throttle=b.Throttle;u.Brake=b.Brake;}
   else{var cmd=c.Decide(o,u.Throttle,u.Brake);u.Throttle=cmd.Throttle;u.Brake=cmd.Brake;}
   if(u.Brake!=previous){switches++;if(z.Tick-lastSwitch<25){if(c.Snapshot.Intervention||c.Snapshot.Arrival>=0)exceptionSwitches++;else normalViolations++;}lastSwitch=z.Tick;previous=u.Brake;}
   if(z.TrainCylinderKpa>=20||z.PipeKpa<470||u.Brake>=2)u.Throttle=0;
  }
  m.Step(u);if((c.Snapshot.Intervention||c.Snapshot.Arrival>=0)&&m.State.SpeedMps<.01)break;
 }
 if(normalViolations!=0)throw new Exception("brake dwell violated");
 var state=c.Snapshot;var bad=c.Snapshot;bad.LastBrakeSwitch=m.State.Tick+1;bool rejected=false;try{CabAtoControllerV3.Restore(AtoRouteTask.Standard(0),bad,m.State.Tick);}catch(ArgumentException){rejected=true;}if(!rejected)throw new Exception("future switch accepted");
 var legacy=c.Snapshot;legacy.Version=1;var migration=CabAtoControllerV3.Restore(AtoRouteTask.Standard(0),legacy,m.State.Tick).Snapshot;if(migration.Version!=2||migration.LastBrakeSwitch!=m.State.Tick)throw new Exception("legacy migration");
 results.Add(new{mode=mode.ToString(),normalViolations,exceptionSwitches,switches,intervention=state.Intervention,arrival=state.Arrival,error=m.State.PositionM-900});
}
File.WriteAllText("results.json",JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("STRICT_DWELL_PROBE_OK "+JsonSerializer.Serialize(results));
''',encoding='utf-8')
r=subprocess.run(['dotnet','run','-c','Release','--project',str(OUT/'Study.csproj')],cwd=OUT,capture_output=True,text=True)
(REPORT/'strict_probe.log').write_text(r.stdout+r.stderr,encoding='utf-8')
assert r.returncode==0,(r.stdout+r.stderr)
(REPORT/'strict_probe.json').write_bytes((OUT/'results.json').read_bytes())
print(r.stdout)
print('CANDIDATE_PATCH',REPORT/'candidate.patch')
