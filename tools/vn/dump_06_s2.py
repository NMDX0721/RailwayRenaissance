import json

with open("Assets/Resources/Scripts/prologue_06_team.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s1 = data["scenes"][1]["d"]
for i, x in enumerate(s1[:35]):
    print(f"[{i}] {x.get('s')}: {x.get('text')}")
