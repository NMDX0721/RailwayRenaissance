import json

with open("Assets/Resources/Scripts/prologue_07_first_repair.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s0 = data["scenes"][0]["d"]
print(f"Scene 1 length: {len(s0)}")
for i in range(50, len(s0)):
    print(f"[{i}] {s0[i].get('s')}: {s0[i].get('text')}")
