"""Check actual candidate adapter with Unity boundary stubs and strict held-brake replay."""
from pathlib import Path
import subprocess,json,sys

ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'scratch/pr9-strict-followup-20261102'
PREVIOUS=ROOT/'scratch/pr9-checkpoint-20261102'
OUT=ROOT/'scratch'/(sys.argv[1] if len(sys.argv)>1 else 'pr9-strict-adapter-20261102')
OUT.mkdir(exist_ok=False)
REPORT=ROOT/'docs/research/pr9_strict_followup_20261102'
for path in SOURCE.glob('*.cs'):
    if path.name=='Program.cs':continue
    text=path.read_text(encoding='utf-8-sig')
    if path.name=='CabAtoResearchDriver.cs':text=text[:text.index('        void OnGUI()')]+'    }\n}\n'
    (OUT/path.name).write_text(text,encoding='utf-8')
for name in ('Shim.cs','Program.cs'):(OUT/name).write_bytes((PREVIOUS/name).read_bytes())
program=(OUT/'Program.cs').read_text()
anchor='Console.WriteLine("FAILED="+failed);'
assert anchor in program
extra=r'''
Case("V2_history_then_select_V3_roundtrip",()=>{var(a,d)=Make();a.UseV3=false;if(!a.Engage())throw new Exception("V2");a.TakeOver();a.UseV3=true;a.SetPaused(true);a.RestoreResearchCheckpoint(a.CaptureResearchCheckpoint());if(a.Active)throw new Exception("unexpected active");});
Case("strict_dwell_mid_hold_checkpoint",()=>{var task=AtoRouteTask.Standard(0);var seed=new CabAtoControllerV3(task,0,AtoObjective.Smooth).Snapshot;seed.LastTick=1000;seed.LastBrake=2;seed.LastBrakeSwitch=995;var a=CabAtoControllerV3.Restore(task,seed,1000);var b=CabAtoControllerV3.Restore(task,seed,1000);foreach(long tick in new long[]{1005,1010,1015}){var o=new AtoObservation{Tick=tick,Position=100,Speed=3,PipeKpa=430,ControlKpa=500,CylinderKpa=100};var x=a.Decide(o,0,2);var y=b.Decide(o,0,2);if(x.Brake!=2||a.Snapshot.Intervention||x.Brake!=y.Brake||RailwayRenaissance.Cab.Simulation.SimulationCodec.Encode(a.Snapshot)!=RailwayRenaissance.Cab.Simulation.SimulationCodec.Encode(b.Snapshot))throw new Exception("held brake or replay changed");}});
'''
(OUT/'Program.cs').write_text(program.replace(anchor,extra+anchor),encoding='utf-8')
(OUT/'Harness.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net6.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup></Project>')
r=subprocess.run(['dotnet','run','-c','Release','--project',str(OUT/'Harness.csproj')],cwd=OUT,capture_output=True,text=True,encoding='utf-8',errors='replace')
(REPORT/'adapter_probe.log').write_text(r.stdout+r.stderr,encoding='utf-8')
(REPORT/'adapter_probe.json').write_text(json.dumps({'exitCode':r.returncode,'scope':'candidate actual adapter excluding OnGUI, real pure controllers and kernel, Unity/facade/driver IO explicit stubs; not Unity Play','passes':[line for line in r.stdout.splitlines() if line.startswith('PASS ')],'gameModified':False},indent=2))
print(r.stdout+r.stderr)
assert r.returncode==0
