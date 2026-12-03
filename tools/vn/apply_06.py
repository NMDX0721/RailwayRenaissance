import json

path = "Assets/Resources/Scripts/prologue_06_team.json"
with open(path, "r", encoding="utf-8") as f:
    data = json.load(f)

# Scene 2 (index 1)
s1 = data["scenes"][1]["d"]

# Line 13: 六块护坡石 -> 搬了三块石头压住淘空沟口
for d in s1:
    if d.get("s") == "林彪悍" and "六块护坡石" in d.get("text", ""):
        d["text"] = "茶嫂装满茶筐的三轮车陷在旁边。我搬了三块石头压住淘空沟口，系了红布做标记——那段路，禁试车！"
        print("s1 line 13 updated.")
        break

# Line 16-17: 螺栓两颗->一颗, 1438出处纠偏
for i, d in enumerate(s1):
    if d.get("s") == "林彪悍" and "两颗穿心螺栓松动" in d.get("text", ""):
        d["text"] = "五点二公里，外侧曲线轨距接头。一颗穿心螺栓松动脱扣，道夹板缝隙夹着碎石。"
        # Next line is 17
        s1[i+1]["text"] = "出发前在零公里处我手滑摔了道尺，一度歪着卡出一四三八，后来正了尺，底子还是一四三五标准轨距。不过五点二公里松脱的那颗螺栓是看得见的硬伤，换栓复紧后，我想请张工再带标准道尺复测一遍。"
        print("s1 line 16-17 updated.")
        break

# Line 42: 赵师傅当晚不松口，只答应去看3.5公里
for d in s1:
    if d.get("s") == "赵师傅" and "五点二公里松动" in d.get("text", ""):
        d["text"] = "五点二公里松螺栓也就罢了，你说你在老鸦峡搬了三块石头堵沟？哼，山里的水比你精。明早我只去看一眼三点五公里——要是你真没吹牛，道床的事再说。机车要是点不着火，路修得再平也是白搭。"
        print("s1 Zhao Shifu line 42 updated.")
        break

# Scene 3 (index 2)
s2 = data["scenes"][2]["d"]

# C-04: 张工埋一句封存备用偶件
for i, d in enumerate(s2):
    if d.get("s") == "张工" and "库房角落还有半罐" in d.get("text", ""):
        # Insert foreshadowing line right after
        new_d = {
            "s": "张工",
            "e": "serious",
            "text": "库房老木箱底下还拿油布裹着一副当年封存备用的喷油嘴偶件，但放了四年，防锈油早结了硬壳，成色到底如何谁也说不准。明早拆了旧件先验，旧的能研磨就研磨，实在拉伤见底，再拆封那副旧存货。"
        }
        s2.insert(i+1, new_d)
        print("s2 C-04 spare parts foreshadowing added.")
        break

# D-02: 赵师傅当晚不松口
# Find Zhao Shifu's speech in s2
for i, d in enumerate(s2):
    if d.get("s") == "赵师傅" and "工务这边，三点五公里" in d.get("text", ""):
        # Replace the enthusiastic lines 24-28 with Zhao holding out
        # Lines:
        # [24] 赵师傅: 工务这边...
        # [25] 赵师傅: 车站废弃的二号装卸线...
        # [26] 赵师傅: 烂木枕的道钉孔...
        # [27] 赵师傅: 老鸦峡那段绝不能省石料...
        # [28] 赵师傅: 捣固的时候必须两人对向站立...
        # [29] 林彪悍: 明白。起道机顶升两厘米后...
        # [30] 林彪悍: 五点二公里的弯道接头螺栓...
        # Let's replace this whole chunk with Zhao holding out and Lin answering calmly!
        break

zhao_start = None
zhao_end = None
for i, d in enumerate(s2):
    if d.get("s") == "赵师傅" and "三点五公里的淘空面" in d.get("text", ""):
        zhao_start = i - 1 # include NAR before it (赵师傅把断道钉在桌角排成一排)
    if d.get("s") == "林彪悍" and "五点二公里的弯道接头螺栓" in d.get("text", ""):
        zhao_end = i + 1
        break

assert zhao_start is not None and zhao_end is not None, f"zhao_start={zhao_start}, zhao_end={zhao_end}"

new_zhao_chunk = [
    {"s": "NAR", "text": "赵师傅冷着脸，把长柄道钉锤横在双膝上，粗糙的手指一下一下扣着铁锤头。"},
    {"s": "赵师傅", "e": "serious", "text": "别看我。大伙说得热闹，但我今晚不表态。明早我先去看三点五公里的淘空面。"},
    {"s": "赵师傅", "e": "serious", "text": "要是道床没烂到底、你们在车棚里又能真把那头趴了窝的耕牛整出响动来，我赵大山再提锤子归队。整不响，趁早各回各家。"},
    {"s": "林彪悍", "e": "calm", "text": "一言为定，赵师傅。明早六点，我们在车棚拔喷油嘴；三点五公里，我们随时等您来验。"}
]
s2[zhao_start:zhao_end] = new_zhao_chunk
print("s2 Zhao Shifu hold-out chunk updated.")

# Scene 4 (index 3): 2068 snowstorm condensed to 1 sentence
s3 = data["scenes"][3]["d"]
# Lines 39-40:
# 39: 老陈: 二〇六八年那场大暴雪，停机坪结冰，沙能飞行器一架架停了。山里的物资，全等着地面运输。
# 40: 老陈: 全县唯一的救命药和救灾口粮，全靠你爷爷领着我们，开着耕牛顶着两米深的雪崩堆硬生生撞过去的。
# 41: 老陈: 机车不撒谎。你对它省一颗螺栓的功夫，它就会在大坡道上停下来瞪着你；你把它当命，它就能在绝路上替你撞开一条生路。
idx_39 = None
for i, d in enumerate(s3):
    if d.get("s") == "老陈" and "二〇六八年那场大暴雪" in d.get("text", ""):
        idx_39 = i
        break

assert idx_39 is not None, "Could not find line 39 in s3"
# Combine into one sentence, keep line 41
s3[idx_39]["text"] = "二〇六八年大暴雪那年，全县唯一的救命药和救灾口粮，也是你爷爷领着我们开着耕牛顶着两米深的雪堆硬撞进去的。"
del s3[idx_39+1] # delete line 40
print("s3 snowstorm story condensed to 1 line.")

with open(path, "w", encoding="utf-8") as f:
    json.dump(data, f, ensure_ascii=False, indent=2)

print("Saved prologue_06_team.json successfully.")
