"""Replay selected viewed cases with observation-only diagnostics; preserve fingerprints."""
import csv
import hashlib
import json
from pathlib import Path
import subprocess
import zipfile

ROOT=Path(__file__).resolve().parents[2]
BASE=ROOT/'research/ato-evidence/runs/taper-ablation-20261101'
OUT=ROOT/'research/ato-evidence/runs/terminal-diagnostics-20261101'
OUT.mkdir(exist_ok=False)
protocol=json.loads((BASE/'protocol.json').read_text())
with zipfile.ZipFile(BASE/'frozen_sources.zip') as z:
    files={n:z.read(n) for n in protocol['hashes']}
    for n,b in files.items(): assert hashlib.sha256(b).hexdigest().upper()==protocol['hashes'][n]
runner=files['Runner.cs'].decode()
runner=runner.replace('new[]{64001,64002}','new[]{64001}')
runner=runner.replace('new[]{"nominal","weak_wet","weak_brake","strong_brake","downhill","uphill","low_grip"}','new[]{"nominal","low_grip"}')
runner=runner.replace('for(int repeat=0;repeat<2;repeat++)','for(int repeat=0;repeat<1;repeat++)')
runner=runner.replace(' var cfg=new SimulationConfig();',' if(mode==AtoObjective.AirSaving || (scenario=="low_grip" && mode!=AtoObjective.Punctual))continue;\n var cfg=new SimulationConfig();')
runner=runner.replace(' var commands=new StringBuilder();',' var commands=new StringBuilder();var fine=new StringBuilder("tick,position,speed,acceleration,pipe,cylinder,throttle,brake\\n");')
runner=runner.replace('coast,brakeGain,eta\\n','coast,brakeGain,eta,target,referenceTime\\n')
runner=runner.replace('if(i%25==0)','if(i%5==0)')
runner=runner.replace('{st.PredictedArrival:R}\\n','{st.PredictedArrival:R},{c.DiagnosticTarget:R},{c.DiagnosticReferenceTime:R}\\n')
runner=runner.replace('  m.Step(u);','  fine.Append(FormattableString.Invariant($"{m.State.Tick-start},{m.State.PositionM-task.Origin:R},{m.State.SpeedMps:R},{m.State.Acceleration:R},{m.State.PipeKpa:R},{m.State.TrainCylinderKpa:R},{u.Throttle},{u.Brake}\\n"));\n  m.Step(u);')
runner=runner.replace('Console.WriteLine(id+', 'File.WriteAllText(Path.Combine(output,id+"-fine.csv"),fine.ToString());Console.WriteLine(id+')
files['Runner.cs']=runner.encode()
for variant in protocol['variants']:
    code=files[f'variants/{variant}.cs'].decode()
    code=code.replace('readonly AtoRouteTask task;', 'public double DiagnosticTarget=double.NaN,DiagnosticReferenceTime=double.NaN;\n        readonly AtoRouteTask task;')
    code=code.replace('            foreach(double x in new[]{o.Position', '            DiagnosticTarget=double.NaN;DiagnosticReferenceTime=double.NaN;\n            foreach(double x in new[]{o.Position')
    anchor='            double best=double.PositiveInfinity;'
    assert code.count(anchor)==1
    code=code.replace(anchor,'            DiagnosticTarget=target;DiagnosticReferenceTime=reference.Time[currentIndex];\n'+anchor)
    files[f'variants/{variant}.cs']=code.encode()
files['terminal_diagnostics.py']=Path(__file__).read_bytes()
frozen={'classification':'observation-only replay of 9 already viewed cases, no new test samples',
        'cases':['64001-nominal-Smooth','64001-nominal-Punctual','64001-low_grip-Punctual'],
        'variants':protocol['variants'],'stepSeconds':.02,'hashes':{n:hashlib.sha256(b).hexdigest().upper() for n,b in files.items()}}
(OUT/'protocol.json').write_text(json.dumps(frozen,indent=2))
with zipfile.ZipFile(OUT/'frozen_sources.zip','x',zipfile.ZIP_DEFLATED) as z:
    for n,b in files.items():z.writestr(n,b)
source=OUT/'source';source.mkdir()
for n,b in files.items():
    path=source/n;path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(b)
paths=[n for n in files if n.endswith('.cs') and not n.startswith('variants/')]
project=source/'Study.csproj'
project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net6.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup>'+''.join('<Compile Include="'+n+'" />' for n in paths)+'</ItemGroup></Project>')
allrows=[]
for variant in frozen['variants']:
    (source/'Assets/Scripts/Cab/Research/CabAtoControllerV3.cs').write_bytes(files[f'variants/{variant}.cs'])
    with (OUT/f'{variant}.log').open('w') as log:
        subprocess.run(['dotnet','run','-c','Release','--project',str(project),'--',variant,str(OUT)],stdout=log,stderr=subprocess.STDOUT,check=True)
    rows=json.loads((OUT/f'{variant}-results.json').read_text())
    old={r['id']:r for r in json.loads((BASE/f'{variant}-results.json').read_text())}
    assert len(rows)==3
    for r in rows:
        ident=r['id'];assert r==old[ident],ident
        digest=hashlib.sha256((OUT/f'{ident}-final.json').read_bytes()+(OUT/f'{ident}-commands.csv').read_bytes()).hexdigest().upper()
        assert digest==r['fingerprint']
    allrows.extend(rows)
    print('DIAGNOSTIC_REPLAY_IDENTICAL',variant,len(rows),flush=True)
summary=[]
for r in allrows:
    ident=r['id']
    with (OUT/f'{ident}-fine.csv').open() as f: fine=[{k:float(v) for k,v in x.items()} for x in csv.DictReader(f)]
    before=[x for x in fine if x['tick']*.02<r['arrival']]
    crossings={str(pos):next((x['tick']*.02 for x in before if x['position']>=pos),None) for pos in (250,650,750,850,870,895)}
    creep=[x for x in before if abs(900-x['position'])<=5 and .01<=abs(x['speed'])<.5]
    terminal=[x for x in before if 0<=900-x['position']<=30]
    summary.append({'id':ident,'arrival':r['arrival'],'error':r['error'],'crossingsSeconds':crossings,
                    'windowLowSpeedSeconds':len(creep)*.02,
                    'last30mSeconds':len(terminal)*.02,
                    'last30mAcceptedThrottleSeconds':sum(x['throttle']>0 for x in terminal)*.02,
                    'last30mReleaseSeconds':sum(x['brake']<=1 for x in terminal)*.02})
(OUT/'diagnosis.json').write_text(json.dumps(summary,indent=2))
(OUT/'COMPLETE.txt').write_text('9 observed replays: every saved result metric and full-command/terminal-state fingerprint matches previous cases.\n')
print(json.dumps(summary,indent=2))
