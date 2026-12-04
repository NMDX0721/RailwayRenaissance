import json

with open("Assets/Resources/Scripts/prologue_03_journey.json", "r", encoding="utf-8") as f:
    d = json.load(f)

for s_idx, s in enumerate(d["scenes"]):
    for d_idx, entry in enumerate(s["d"]):
        text = entry.get("text", "")
        if "补给站" in text or "沙子" in text:
            print(f"Scene {s_idx + 1} [{d_idx}] {entry.get('s')}: {text}")
