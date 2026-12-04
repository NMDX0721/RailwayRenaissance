import json

with open("Assets/Resources/Scripts/prologue_10_transition.json", "r", encoding="utf-8") as f:
    data = json.load(f)

for s_idx, s in enumerate(data["scenes"]):
    print(f"=== Scene {s_idx + 1} ({len(s['d'])} lines) ===")
    for i, d in enumerate(s['d']):
        if i < 15 or i > len(s['d']) - 10:
            print(f"  [{i}] {d.get('s')}: {d.get('text')}")
