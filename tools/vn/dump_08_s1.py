import json

with open("Assets/Resources/Scripts/prologue_08_first_run.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s0 = data["scenes"][0]["d"]
for i in range(25, 55):
    print(f"[{i}] {s0[i].get('s')}: {s0[i].get('text')}")
