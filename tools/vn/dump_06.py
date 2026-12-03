import json

with open("Assets/Resources/Scripts/prologue_06_team.json", "r", encoding="utf-8") as f:
    data = json.load(f)

for s_idx, scene in enumerate(data["scenes"]):
    print(f"=== Scene {s_idx + 1} (bg={scene.get('bg')}, bgm={scene.get('bgm')}) ===")
    for d_idx, d in enumerate(scene["d"]):
        speaker = d.get("s", "NAR")
        text = d.get("text", "")
        print(f"  [{d_idx}] {speaker}: {text}")
