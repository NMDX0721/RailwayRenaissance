import json

with open("Assets/Resources/Scripts/prologue_08_first_run.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s1 = data["scenes"][1]["d"]
print("=== Scene 2 End ===")
for i in range(30, len(s1)):
    print(f"[{i}] {s1[i].get('s')}: {s1[i].get('text')}")

s2 = data["scenes"][2]["d"]
print("=== Scene 3 Start ===")
for i in range(0, 25):
    print(f"[{i}] {s2[i].get('s')}: {s2[i].get('text')}")
