"""Read-only independent verification of the PR9 candidate regression artifacts."""
import collections
import hashlib
import json
from pathlib import Path
import zipfile

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'docs/research/pr9_audit_20261102/hold-aware-grid'
BASE=ROOT/'research/ato-evidence/archives/primary-protocol-v2'
p=json.loads((OUT/'protocol.json').read_text())
with zipfile.ZipFile(OUT/'frozen_sources.zip') as z:
    for n,h in p['sources'].items():assert hashlib.sha256(z.read(n)).hexdigest().upper()==h,n
rows=json.loads((OUT/'results/results.json').read_text());assert len(rows)==54
assert (OUT/'results/COMPLETE.txt').exists()
seen=set();groups=collections.defaultdict(list)
for r in rows:
    ident=r['id'];assert ident not in seen;seen.add(ident)
    commands=(OUT/f'results/{ident}-commands.csv').read_bytes();final=(OUT/f'results/{ident}-final.json').read_bytes()
    assert hashlib.sha256(final+commands).hexdigest().upper()==r['fingerprint'],ident
    assert (OUT/f'results/{ident}-initial.json').read_bytes()==(BASE/(r['originalId']+'-initial.json')).read_bytes()
    records=[list(map(int,line.split(','))) for line in commands.decode().splitlines()]
    changes=[];previous=1
    for record in records:
        assert len(record)==5
        if record[4]!=previous:changes.append(record[0])
        previous=record[4]
    # These particular runs have no intervention or holding exceptions.
    assert all(b-a>=25 for a,b in zip(changes,changes[1:])),ident
    success=not r['intervention'] and not r['timeout'] and r['violations']==0 and abs(r['error'])<=5 and 115<=r['arrival']<=125
    assert r['success']==success,ident
    groups[r['originalId']].append(r)
assert len(groups)==27
for ident,g in groups.items():assert {r['repeat'] for r in g}=={0,1} and len({r['fingerprint'] for r in g})==1,ident
print('PR9_GRID_INDEPENDENT_OK 54 records; 27 exact repeat pairs; all saved brake gaps >=25 ticks; original initial bytes identical')
