import json

with open("Assets/Resources/Scripts/prologue_06_team.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s2 = data["scenes"][2]["d"]
for i, x in enumerate(s2):
    if any(k in x.get('text', '') for k in ['备件', '偶件', '喷油', '张工', '车棚', '翻新']):
        print(f"[{i}] {x.get('s')}: {x.get('text')}")
