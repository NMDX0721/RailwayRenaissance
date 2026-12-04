import json

with open("Assets/Resources/Scripts/prologue_07_first_repair.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s2 = data["scenes"][1]["d"]
for i in range(45, len(s2)):
    print(f"[{i}] {s2[i]}")
