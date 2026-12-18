"""Replay an archived followup study with independently rehashable command evidence.

Usage: python replay_followup.py ORIGINAL_RUN NEW_OUTPUT
This is a regression replay, never a new holdout or a controller improvement.
"""
import hashlib
import json
from pathlib import Path
import sys
import zipfile

original, output = map(lambda x: Path(x).resolve(), sys.argv[1:])
output.mkdir(parents=True, exist_ok=False)
protocol = json.loads((original / 'protocol.json').read_text(encoding='utf-8'))
archive_bytes = (original / 'frozen_sources.zip').read_bytes()
(output / 'frozen_sources.zip').write_bytes(archive_bytes)
(output / 'protocol.json').write_bytes((original / 'protocol.json').read_bytes())
with zipfile.ZipFile(original / 'frozen_sources.zip') as archive:
    for name, expected in protocol['hashes'].items():
        assert hashlib.sha256(archive.read(name)).hexdigest().upper() == expected, name
    archive.extractall(output / 'source')
source = output / 'source'
script = source / 'research/ato-v3/followup/study_schedule_taper_holdout.py'
# Execute only the archived script's definitions. Its run() supplies the exact
# archived variant transformation and build inputs; ROOT/BASE are redirected.
scope = {'__file__': str(script), '__name__': 'archived_replay'}
exec(compile(script.read_text(encoding='utf-8'), str(script), 'exec'), scope)
runner = source / 'research/ato-v3/followup/RunnerTaperHoldout.cs'
code = runner.read_text(encoding='utf-8')
anchor = 'File.WriteAllText(Path.Combine(output,id+"-trace.csv"),trace.ToString());'
assert code.count(anchor) == 1
code = code.replace(anchor, anchor + '\n File.WriteAllText(Path.Combine(output,id+"-commands.csv"),commands.ToString());\n File.WriteAllText(Path.Combine(output,id+"-final.json"),final);')
runner.write_text(code, encoding='utf-8')
scope['ROOT'] = source
scope['BASE'] = output
(output / 'protocol-schedule-taper-holdout.json').write_bytes((original / 'protocol.json').read_bytes())
# run() extracts the archive afresh; supply an instrumented archive and matching
# hashes while retaining the original immutable archive alongside it.
instrumented = dict(protocol)
instrumented['hashes'] = dict(protocol['hashes'])
instrumented['hashes'][str(runner.relative_to(source)).replace('\\', '/')] = hashlib.sha256(runner.read_bytes()).hexdigest().upper()
(output / 'protocol-schedule-taper-holdout.json').write_text(json.dumps(instrumented, indent=2), encoding='utf-8')
with zipfile.ZipFile(output / 'frozen_schedule_taper_holdout.zip', 'x', zipfile.ZIP_DEFLATED) as archive:
    for name in protocol['hashes']:
        archive.write(source / name, name)
scope['run']()
runs = list((output / 'runs').iterdir())
assert len(runs) == 1
run = runs[0]
count = 0
for variant in protocol['variants']:
    old = {r['id']: r for r in json.loads((original / (variant + '-results.json')).read_text())}
    rows = json.loads((run / (variant + '-results.json')).read_text())
    assert {r['id'] for r in rows} == set(old)
    for row in rows:
        ident = row['id']
        final = (run / (ident + '-final.json')).read_bytes()
        commands = (run / (ident + '-commands.csv')).read_bytes()
        digest = hashlib.sha256(final + commands).hexdigest().upper()
        assert digest == row['fingerprint'] == old[ident]['fingerprint'], ident
        assert row == old[ident], ident
        count += 1
receipt = {'records': count, 'allMetricsAndFingerprintsIdentical': True,
           'originalRun': str(original), 'newRun': str(run),
           'classification': 'frozen regression replay with command/terminal-state persistence only; not new samples'}
(output / 'receipt.json').write_text(json.dumps(receipt, indent=2), encoding='utf-8')
print('FULL_COMMAND_REPLAY_OK', count, run)
