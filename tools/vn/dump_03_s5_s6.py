import json

with open("Assets/Resources/Scripts/prologue_03_journey.json", "r", encoding="utf-8") as f:
    d = json.load(f)

for s_idx in [4, 5]:
    print(f"=== Scene {s_idx + 1} ===")
    for i in range(max(0, 20), len(d["scenes"][s_idx]["d"])):
        print(f"[{i}] {d['scenes'][s_idx]['d'][i].get('s')}: {d['scenes'][s_idx]['d'][i].get('text')}")
