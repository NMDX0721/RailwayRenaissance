import json

with open("Assets/Resources/Scripts/prologue_05_inspection.json", "r", encoding="utf-8") as f:
    d = json.load(f)

for s_i, s in enumerate(d['scenes']):
    for d_i, x in enumerate(s['d']):
        t = x.get('text', '')
        if any(k in t for k in ['三块', '螺栓', '道尺', '143']):
            print(f"{s_i}-{d_i} [{x.get('s')}]: {t}")
