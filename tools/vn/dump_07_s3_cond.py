import json

with open("Assets/Resources/Scripts/prologue_07_first_repair.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s3 = data["scenes"][2]["d"]
for i in range(len(s3)):
    d = s3[i]
    if "cond" in d or "nextDialogue" in d:
        print(f"[{i}] cond={d.get('cond')}, next={d.get('nextDialogue')}: {d.get('s')}: {d.get('text')}")
