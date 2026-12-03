import json

with open("Assets/Resources/Scripts/prologue_07_first_repair.json", "r", encoding="utf-8") as f:
    data = json.load(f)

s3 = data["scenes"][2]["d"]
print(f"Scene 3 has {len(s3)} lines.")
for i, d in enumerate(s3):
    speaker = d.get("s", "NAR")
    text = d.get("text", "")
    opts = d.get("opts")
    next_d = d.get("nextDialogue")
    if opts:
        print(f"[{i}] {speaker} OPTS: {opts}")
    elif next_d is not None:
        print(f"[{i}] {speaker} (next={next_d}): {text}")
    else:
        if i in [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 30, 31, 32, 33, 34, 35, 36, 40, 50, 60, 70, 80, 90]:
            print(f"[{i}] {speaker}: {text}")
