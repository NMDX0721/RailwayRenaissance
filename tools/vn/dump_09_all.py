import json

with open("Assets/Resources/Scripts/prologue_09_funding.json", "r", encoding="utf-8") as f:
    data = json.load(f)

for s_idx in [1, 2, 3, 4]:
    s = data["scenes"][s_idx]
    print(f"=== Scene {s_idx + 1} ({len(s['d'])} lines) ===")
    for i, d in enumerate(s['d']):
        print(f"  [{i}] {d.get('s')}: {d.get('text')}")
