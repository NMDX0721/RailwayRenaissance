"""Verify diagnostic replay artifacts and derive stage timing plus figures."""
import csv
import hashlib
import json
from pathlib import Path
import zipfile
import matplotlib.pyplot as plt
import numpy as np

ROOT=Path(__file__).resolve().parents[2]
RUN=ROOT/'research/ato-evidence/runs/terminal-diagnostics-20261101'
BASE=ROOT/'research/ato-evidence/runs/taper-ablation-20261101'
DOC=ROOT/'docs/research/competition_revision_20261101'
p=json.loads((RUN/'protocol.json').read_text())
with zipfile.ZipFile(RUN/'frozen_sources.zip') as z:
    for n,h in p['hashes'].items():assert hashlib.sha256(z.read(n)).hexdigest().upper()==h,n
rows=[]
for variant in p['variants']:
    old={r['id']:r for r in json.loads((BASE/f'{variant}-results.json').read_text())}
    for r in json.loads((RUN/f'{variant}-results.json').read_text()):
        ident=r['id'];assert r==old[ident]
        digest=hashlib.sha256((RUN/f'{ident}-final.json').read_bytes()+(RUN/f'{ident}-commands.csv').read_bytes()).hexdigest().upper()
        assert digest==r['fingerprint']
        rows.append(r)
assert len(rows)==9
def fine(ident):
    with (RUN/f'{ident}-fine.csv').open() as f:return [{k:float(v) for k,v in r.items()} for r in csv.DictReader(f)]
def stages(r):
    points=fine(r['id'])
    assert all(b['tick']-a['tick']==1 for a,b in zip(points,points[1:]))
    times=[0]+[next(x['tick']*.02 for x in points if x['position']>=d) for d in (250,650,850,895)]+[r['arrival']]
    return [b-a for a,b in zip(times,times[1:])]
byid={r['id']:r for r in rows}
nominal=byid['64001-nominal-Punctual-baseline-r0']
slick=byid['64001-low_grip-Punctual-baseline-r0']
durations={'nominal':stages(nominal),'low_grip':stages(slick)}
delta=[b-a for a,b in zip(durations['nominal'],durations['low_grip'])]
assert abs(sum(delta)-(slick['arrival']-nominal['arrival']))<1e-8
derived={'classification':'post-hoc mechanism exploration, 9 viewed cases, no new performance samples',
         'allPreviousResultsAndFingerprintsIdentical':True,'stageNames':['0-250m','250-650m','650-850m','850-895m','895m-arrival'],
         'durationsSeconds':durations,'lowGripMinusNominalSeconds':delta,
         'crossingResolutionSeconds':.02,
         'timingCaveat':'crossing is first sampled state at/above boundary, <=20ms quantization each; differences between two durations may accumulate up to 80ms'}
(RUN/'stage_analysis.json').write_text(json.dumps(derived,indent=2))
plt.rcParams['font.sans-serif']=['Microsoft YaHei','SimHei','DejaVu Sans'];plt.rcParams['axes.unicode_minus']=False
fig,axes=plt.subplots(2,1,figsize=(9,6.7),dpi=140,sharex=True)
for variant,label,color in [('baseline','原V3','#336b98'),('untapered','无衰减反馈','#bf7042'),('tapered','有衰减反馈','#49826e')]:
    records=fine(f'64001-nominal-Punctual-{variant}-r0')
    times=[r['tick']*.02 for r in records]
    axes[0].plot(times,[r['position'] for r in records],label=label,color=color)
    axes[1].plot(times,[r['speed'] for r in records],color=color)
axes[0].axhspan(895,905,alpha=.08,color='green');axes[0].axhline(900,color='gray',lw=.7,ls='--')
axes[0].set_ylim(891,906);axes[0].set_ylabel('相对位置 / m');axes[0].legend(frameon=False)
axes[1].set_xlim(118,154);axes[1].set_ylim(-.03,1.7);axes[1].set_ylabel('速度 / (m/s)');axes[1].set_xlabel('发车后时间 / s')
axes[0].set_title('名义准点案例：末端低速拖延（种子64001）')
for ax in axes:ax.grid(alpha=.2);ax.spines[['top','right']].set_visible(False)
fig.text(.1,.015,'20ms物理状态记录；9例回归观测均与原结果/命令指纹一致。事后机制分析，不是新增测试集。',fontsize=9)
fig.tight_layout(rect=(0,.045,1,1));fig.savefig(DOC/'terminal_creep.png');plt.close(fig)
fig,ax=plt.subplots(figsize=(9,4),dpi=140)
bars=ax.bar(np.arange(5),delta,color=['#bf7042']+['#49826e']*4)
ax.bar_label(bars,labels=[f'{v:+.2f}s' for v in delta],padding=5)
ax.set_xticks(range(5),['0-250m','250-650m','650-850m','850-895m','895m-到达'])
ax.set_ylabel('低黏着减名义的分段耗时 / s');ax.set_ylim(-.25,2.55);ax.axhline(0,color='gray',lw=.6)
ax.set_title('原V3准点：低黏着晚到差异主要在前250m累积')
ax.spines[['top','right']].set_visible(False)
fig.text(.08,.02,'同一种子64001配对；总到达差2.20s；阈值穿越按20ms离散采样，不能证明全部工况同因。',fontsize=9)
fig.tight_layout(rect=(0,.055,1,1));fig.savefig(DOC/'low_grip_stage_delay.png');plt.close(fig)
print('TERMINAL_DIAGNOSTICS_VERIFIED 9; stage differences',delta)
