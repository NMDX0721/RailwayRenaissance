import json

with open("Assets/Resources/Scripts/prologue_07_first_repair.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s3 = data["scenes"][2]["d"]
for i in range(50):
    print(f"[{i}] {s3[i].get('s')}: {s3[i].get('text')}")
