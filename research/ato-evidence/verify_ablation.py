"""Read-only verification of persisted ablation evidence; no simulation execution."""
import hashlib
import json
from pathlib import Path
import sys
import zipfile

root=Path(sys.argv[1])
p=json.loads((root/'protocol.json').read_text())
with zipfile.ZipFile(root/'frozen_sources.zip') as archive:
    for name,h in p['hashes'].items():
        assert hashlib.sha256(archive.read(name)).hexdigest().upper()==h,name
rows=[]
for variant in p['variants']:
    rows.extend(json.loads((root/f'{variant}-results.json').read_text()))
expected=len(p['seeds'])*len(p['scenarios'])*len(p['modes'])*len(p['variants'])*p['repeats']
assert len(rows)==expected
index={r['id']:r for r in rows}
assert len(index)==expected
initials={}
for seed in p['seeds']:
    for scenario in p['scenarios']:
        for mode in p['modes']:
            for variant in p['variants']:
                fingerprints=[]
                for repeat in range(p['repeats']):
                    ident=f'{seed}-{scenario}-{mode}-{variant}-r{repeat}'
                    r=index[ident]
                    assert (r['seed'],r['scenario'],r['mode'],r['variant'],r['repeat'])==(seed,scenario,mode,variant,repeat)
                    commands=(root/f'{ident}-commands.csv').read_bytes()
                    final=(root/f'{ident}-final.json').read_bytes()
                    assert hashlib.sha256(final+commands).hexdigest().upper()==r['fingerprint'],ident
                    entries=[list(map(int,line.split(','))) for line in commands.decode().splitlines()]
                    assert entries and all(len(e)==5 for e in entries)
                    assert all(b[0]-a[0]==5 for a,b in zip(entries,entries[1:]))
                    initial=json.loads((root/f'{ident}-initial.json').read_text())
                    assert all(initial.get(k) for k in ('config','state','input','task'))
                    key=(seed,scenario)
                    if key in initials: assert initial==initials[key],ident
                    initials[key]=initial
                    success=not r['intervention'] and not r['timeout'] and r['violationTicks']==0 and abs(r['error'])<=5 and 115<=r['arrival']<=125
                    assert success==r['success'],ident
                    fingerprints.append(r['fingerprint'])
                assert len(set(fingerprints))==1,(seed,scenario,mode,variant)
print('ABLATION_FILES_VERIFIED',expected,'records;',len(initials),'paired initial conditions')
