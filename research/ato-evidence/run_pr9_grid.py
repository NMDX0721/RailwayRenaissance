"""Freeze and run the PR9 candidate on already-viewed protocol-v2 initial conditions."""
import datetime
import hashlib
import json
from pathlib import Path
import subprocess
import zipfile

ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'scratch/pr9-fix-20261102/source'
DOC=ROOT/'docs/research/pr9_audit_20261102'
BASE=ROOT/'research/ato-evidence/archives/primary-protocol-v2'
OUT=DOC/'hold-aware-grid'
OUT.mkdir(exist_ok=False)
names=['CabSimulation.cs','CabSimulationCodec.cs','Research/AtoRouteTask.cs','Research/AtoTrajectoryPlanner.cs','Research/CabAtoController.cs','Research/CabAtoControllerV2.cs','Research/CabAtoControllerV3.cs','Research/CabAtoCheckpoint.cs','Research/CabAtoResearchDriver.cs']
files={'Assets/Scripts/Cab/'+n:(SOURCE/'Assets/Scripts/Cab'/n).read_bytes() for n in names}
for n in ('HeadlessStubs.cs','Pr9Checks.cs','Pr9Grid.cs'):files['tests/'+n]=(DOC/n).read_bytes()
includes=''.join('<Compile Include="'+n+'" />' for n in files)
files['Checks.csproj']=('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net6.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup>'+includes+'</ItemGroup></Project>').encode()
files['run_pr9_grid.py']=Path(__file__).read_bytes()
protocol={'frozenUtc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'baseCommit':'31f5e84de52ee00c9f7d657105a548fe9b4f4d12','classification':'regression on viewed protocol-v2 initial conditions, not holdout','controllerPolicyVersion':3,'ordinaryBrakeMinimumTicks':25,'physicalStepSeconds':.02,'repeats':2,'expectedRecords':54,'exceptionPolicy':'immediate intervention full-service fallback and arrived holding are recorded separately; no silent soft relaxation','sources':{n:hashlib.sha256(b).hexdigest().upper() for n,b in files.items()},'baselineProtocolSha256':hashlib.sha256((BASE/'protocol.json').read_bytes()).hexdigest()}
(OUT/'protocol.json').write_text(json.dumps(protocol,indent=2))
with zipfile.ZipFile(OUT/'frozen_sources.zip','x',zipfile.ZIP_DEFLATED) as z:
    for n,b in files.items():z.writestr(n,b)
    z.extractall(OUT/'source')
with (OUT/'run.log').open('w',encoding='utf-8') as log:
    subprocess.run(['dotnet','run','-c','Release','--project',str(OUT/'source/Checks.csproj'),'--',str(BASE),str(OUT/'results')],stdout=log,stderr=subprocess.STDOUT,check=True)
rows=json.loads((OUT/'results/results.json').read_text())
assert len(rows)==54
for r in rows:
    ident=r['id'];digest=hashlib.sha256((OUT/f'results/{ident}-final.json').read_bytes()+(OUT/f'results/{ident}-commands.csv').read_bytes()).hexdigest().upper()
    assert digest==r['fingerprint'],ident
    assert r['ordinaryShort']==0,ident
summary={}
for mode in ('Smooth','AirSaving','Punctual'):
    group=[r for r in rows if r['mode']==mode and r['repeat']==0]
    summary[mode]={'cases':len(group),'success':sum(r['success'] for r in group),'interventionCases':sum(r['intervention'] for r in group),'overspeedCases':sum(r['violations']>0 for r in group),'ordinaryShortGapChanges':sum(r['ordinaryShort'] for r in group),'exceptionShortGapChanges':sum(r['exceptionShort'] for r in group),'failures':[r['id'] for r in group if not r['success']]}
(OUT/'analysis.json').write_text(json.dumps(summary,indent=2))
print('PR9_GRID_EVIDENCE_REHASHED 54')
print(json.dumps(summary,indent=2))
