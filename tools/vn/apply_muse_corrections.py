import json

# 1. prologue_05_inspection.json
path_05 = "Assets/Resources/Scripts/prologue_05_inspection.json"
with open(path_05, "r", encoding="utf-8") as f:
    d05 = json.load(f)

# Scene 1 (index 0)
s0 = d05["scenes"][0]["d"]
for d in s0:
    t = d.get("text", "")
    if "线二十六天没人管" in t:
        d["text"] = t.replace("线二十六天没人管", "线二十七天没人管")
        print("05: S0.008 27 days fixed")
    elif "二十六天前，喷油嘴坏了" in t:
        d["text"] = t.replace("二十六天前，喷油嘴坏了", "二十七天前，喷油嘴坏了")
        print("05: S0.038 27 days fixed")
    elif "今年秋茶边上炒的" in t:
        d["text"] = t.replace("今年秋茶边上炒的", "今年谷雨茶边上炒的")
        print("05: 谷雨茶 fixed")
    elif "霜降前这批茶得下山" in t:
        d["text"] = t.replace("霜降前这批茶得下山", "立夏前这批茶得下山")
        print("05: 立夏前 fixed")
    elif "等不起的秋茶" in t:
        d["text"] = t.replace("等不起的秋茶", "等不起的春茶")
        print("05: 等不起的春茶 fixed")
    elif "等天黑，这片草里会有萤火虫。" in t:
        d["text"] = "等天黑，这片草里会有萤火虫，谷雨一过就有早萤了。你爷爷管它们叫巡道灯，说哪年这儿不亮了，就是路基在渗水。"
        print("05: 谷雨早萤 fixed")

# Scene 2 (index 1)
s1 = d05["scenes"][1]["d"]
# 风口段 4 行
for i, d in enumerate(s1):
    if d.get("text") == "老陈在底下看着，半天才开口。":
        wind_lines = [
            {"s": "NAR", "text": "峡谷深处的阴风打着旋儿卷过来，吹得两颊生疼。"},
            {"s": "NAR", "text": "老陈站在风口处，近两米的高大身形像堵铁壁，将倒灌的刺骨山风挡得严严实实。"},
            {"s": "NAR", "text": "他解下腰间的铝军壶，手背在壶壁上贴了贴试过温度，才反手递到我手里。"},
            {"s": "老陈", "e": "normal", "text": "先堵源头，再填坑。……对。喝两口热的，暖暖手。"}
        ]
        s1[i:i+2] = wind_lines
        print("05: 风口段 4 行 restored")
        break

for d in s1:
    t = d.get("text", "")
    if "后来他就病了。坑填上了，人没回来。" in t:
        d["text"] = "后来他坐上飞艇出了趟远门。坑填上了，人没回来。"
        print("05: 爷爷飞艇出远门口径 fixed")
    elif "最后一页停在二十六天前" in t:
        d["text"] = t.replace("最后一页停在二十六天前", "最后一页停在二十七天前")
        print("05: S1.072 27 days fixed")

# Scene 4 (index 3)
s3 = d05["scenes"][3]["d"]
for d in s3:
    t = d.get("text", "")
    if "这二十六天它不响" in t:
        d["text"] = t.replace("这二十六天它不响", "这二十七天它不响")
        print("05: S3.012 27 days fixed")

# Scene 5 (index 4)
s4 = d05["scenes"][4]["d"]
for d in s4:
    t = d.get("text", "")
    if "日期停在二十六天前" in t:
        d["text"] = t.replace("日期停在二十六天前", "日期停在二十七天前")
        print("05: S4.045 27 days fixed")

with open(path_05, "w", encoding="utf-8") as f:
    json.dump(d05, f, ensure_ascii=False, indent=2)
print("Saved prologue_05_inspection.json")

# 2. prologue_10_transition.json: Delete duplicate 老陈「好！踏实！」
path_10 = "Assets/Resources/Scripts/prologue_10_transition.json"
with open(path_10, "r", encoding="utf-8") as f:
    d10 = json.load(f)

s3_10 = d10["scenes"][3]["d"]
if s3_10[1]["text"] == s3_10[2]["text"]:
    del s3_10[2]
    print("10: duplicate '好！踏实！' deleted from s4")

with open(path_10, "w", encoding="utf-8") as f:
    json.dump(d10, f, ensure_ascii=False, indent=2)
print("Saved prologue_10_transition.json")

# 3. prologue_03_journey.json: Delete duplicate refueling in s6
path_03 = "Assets/Resources/Scripts/prologue_03_journey.json"
with open(path_03, "r", encoding="utf-8") as f:
    d03 = json.load(f)

s5_03 = d03["scenes"][5]["d"]
idx_sand = None
for i, d in enumerate(s5_03):
    if d.get("s") == "岁月" and "快到补给站啦！建议补点沙子！" in d.get("text", ""):
        idx_sand = i
        break

assert idx_sand is not None, "Could not find s6 refueling in prologue_03"
# delete the 5 lines:
# 岁月: 快到补给站啦！建议补点沙子！
# 车辆降落，补给。
# 员工: 1500公斤，150沙币。
# 林彪悍: 好。
# 补给完成，车辆继续起飞。
del s5_03[idx_sand:idx_sand+5]
print("03: duplicate refueling in s6 deleted")

with open(path_03, "w", encoding="utf-8") as f:
    json.dump(d03, f, ensure_ascii=False, indent=2)
print("Saved prologue_03_journey.json")
