import json

with open("Assets/Resources/Scripts/prologue_10_transition.json", "r", encoding="utf-8") as f:
    d = json.load(f)

s3 = d['scenes'][3]['d']
for i, x in enumerate(s3[:15]):
    print(f"[{i}] {x.get('s')}: {x.get('text')}")
