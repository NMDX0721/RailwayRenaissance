"""Audit accepted brake changes in the original frozen primary records."""
import csv
import json
from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]
BASE=ROOT/'research/ato-evidence/archives/primary-protocol-v2'
OUT=ROOT/'docs/research/pr9_audit_20261102'
OUT.mkdir(exist_ok=True)
rows=json.loads((BASE/'results.json').read_text(encoding='utf-8-sig'))
records=[]
for r in rows:
    if r['repeat']!=0:continue
    with (BASE/(r['id']+'-commands.csv')).open(encoding='utf-8-sig') as f:
        commands=list(csv.DictReader(f))
    changes=[];previous=1
    for c in commands:
        brake=int(c['acceptedBrake'])
        if brake!=previous:changes.append((int(c['tick']),previous,brake))
        previous=brake
    short=[{'tick':b[0],'previousSwitchTick':a[0],'gapTicks':b[0]-a[0],'from':b[1],'to':b[2]} for a,b in zip(changes,changes[1:]) if b[0]-a[0]<25]
    records.append({'id':r['id'],'controller':r['controller'],'mode':r['mode'],'brakeChanges':len(changes),'shortGapChanges':len(short),'minimumGapTicks':min((b[0]-a[0] for a,b in zip(changes,changes[1:])),default=None),'examples':short[:5]})
summary=[]
for controller in ('V2Adaptive','V3'):
    for mode in ('Smooth','AirSaving','Punctual'):
        group=[r for r in records if r['controller']==controller and r['mode']==mode]
        summary.append({'controller':controller,'mode':mode,'cases':len(group),'casesWithShortGaps':sum(r['shortGapChanges']>0 for r in group),'shortGapChanges':sum(r['shortGapChanges'] for r in group)})
result={'definition':'accepted brake transitions less than 25 ticks apart; complete saved command stream incl arrival hold/fallback, not labelled ordinary-vs-emergency; repeat=0 only','summary':summary,'records':records}
(OUT/'brake_dwell_audit.json').write_text(json.dumps(result,indent=2))
print(json.dumps(summary,indent=2))
print(json.dumps(next(r for r in records if r['id']=='63001-nominal-AirSaving-v3-r0'),indent=2))
