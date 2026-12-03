import json

with open("Assets/Resources/Scripts/prologue_06_team.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s2 = data["scenes"][2]["d"]
for i in range(8, 20):
    print(f"[{i}] {s2[i].get('s')}: {s2[i].get('text')}")
