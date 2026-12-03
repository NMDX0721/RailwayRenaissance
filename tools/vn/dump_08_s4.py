import json

with open("Assets/Resources/Scripts/prologue_08_first_run.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s3 = data["scenes"][3]["d"]
print("=== Scene 4 lines 25-50 ===")
for i in range(25, 50):
    print(f"[{i}] {s3[i].get('s')}: {s3[i].get('text')}")

print("=== Scene 4 lines 80-104 ===")
for i in range(80, len(s3)):
    print(f"[{i}] {s3[i].get('s')}: {s3[i].get('text')}")
