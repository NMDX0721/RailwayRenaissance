import json

with open("Assets/Resources/Scripts/prologue_08_first_run.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s0 = data["scenes"][0]["d"]
print("=== Scene 1 End ===")
for i in range(48, len(s0)):
    print(f"[{i}] {s0[i].get('s')}: {s0[i].get('text')}")

s1 = data["scenes"][1]["d"]
print("=== Scene 2 Start ===")
for i in range(0, 30):
    print(f"[{i}] {s1[i].get('s')}: {s1[i].get('text')}")
