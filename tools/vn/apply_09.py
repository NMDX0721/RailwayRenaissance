import json

path = "Assets/Resources/Scripts/prologue_09_funding.json"
with open(path, "r", encoding="utf-8") as f:
    data = json.load(f)

# 1. Scene 1 (index 0): S-05 non-financial breathing point
s0 = data["scenes"][0]["d"]
# Add a breathing moment in s0
# Let's inspect where to add: around line 35-45
for i, d in enumerate(s0):
    if d.get("s") == "老陈" and "慢慢来" in d.get("text", ""):
        break

breathing_lines = [
    {"s": "NAR", "text": "穿堂的晨风吹拂着窗棂，窗外老泡桐树的紫花在晨曦中轻轻摇曳。"},
    {"s": "NAR", "text": "李阿姨停下拨动算盘的手，端起粗瓷大茶缸吹了吹滚烫的麦茶热汽，递到我面前。"},
    {"s": "李阿姨", "e": "smile", "text": "大清早先喝口热茶润润喉。昨晚算账算到后半夜，手背上的皮还火辣辣地疼吧？回头我拿自家榨的茶籽油给你抹抹，比城里的药膏顶用。"},
    {"s": "老陈", "e": "smile", "text": "秀兰心细。铁道上的事急不得，身子骨是本钱，人缓过劲来，脑子才清楚。"},
    {"s": "林彪悍", "e": "smile", "text": "谢谢李阿姨，手背好多了，不耽误握笔。"}
]

# Insert after line 30 in s0
s0[30:30] = breathing_lines
print("Scene 1 S-05 breathing point added.")

# 2. Scene 2 (index 1): Tea farmers' loan 8046.30, remove ID VF-001
s1 = data["scenes"][1]["d"]
for d in s1:
    if d.get("s") == "岁月" and "VF-001" in d.get("text", ""):
        d["text"] = "收到茶农周转借款共计八千零四十六沙币三十铜分。该笔借款已建立三联明细账册，按免息借贷单列管理。"
        print("Scene 2 VF-001 removed.")
        break

# 3. Scene 3 (index 2): Approval arrives (echoing 08), 7500 first tranche + 7500 tied to month 1 evaluation
s2 = data["scenes"][2]["d"]
for d in s2:
    if d.get("s") == "赵师傅" and "批复终于落下来了" in d.get("text", ""):
        d["text"] = "站长！昨天下午报上去的首班车复核材料，市交通局和铁路振兴专班正式批复了！"
    elif d.get("s") == "赵师傅" and "一万五千沙币扶持款" in d.get("text", ""):
        d["text"] = "专班核准了咱们的复核材料！总计一万五千沙币扶持款，首笔七千五百沙币已先行划拨到账！剩余七千五百沙币绑定首月运营考核，只要咱们安全达标、货运平稳，月底第二笔如数兑现！"
    elif d.get("s") == "岁月" and "CG-0426" in d.get("text", ""):
        d["text"] = "专班首笔扶持资金七千五百沙币到账确认！剩余七千五百沙币已关联首月考核节点，专账核算程序已启动。"

print("Scene 3 approval & 7500 first tranche updated.")

# 4. Remove old Scene 4 (merchants donation 5136.40, which moves to Chapter 10)!
# And update old Scene 5 (now Scene 4) to summarize the 2 funds
old_s4 = data["scenes"][3] # merchants donation
del data["scenes"][3]
print("Old Scene 4 (merchants donation) deleted from Chapter 9 (moved to Chapter 10).")

# Now data["scenes"][3] is the summary scene (old Scene 5)
s3 = data["scenes"][3]["d"]
# Update lines 2-8 in s3
new_summary_lines = [
    {"s": "NAR", "text": "厚重的实木办公桌上。"},
    {"s": "NAR", "text": "两笔启动资金的明细凭证整齐排开。"},
    {"s": "NAR", "text": "茶农免息周转借款八千零四十六块三毛。"},
    {"s": "NAR", "text": "市专班首笔先行拨付扶持金七千五百沙币整。"},
    {"s": "岁月", "e": "calm", "text": "本轮筹措实收一万五千五百四十六沙币三十铜分。茶农借款与专班考核款已单列台账，首月柴油定金与防洪耗材预算已划拨锁定。"},
    {"s": "岁月", "e": "gentle", "text": "账面流动资金已能够完全覆盖首月运行基础支出，全站财务脱离绝境红线。"}
]

# Find where funds are listed in s3
fund_start = None
fund_end = None
for i, d in enumerate(s3):
    if "厚重的实木办公桌上" in d.get("text", ""):
        fund_start = i
    if d.get("s") == "岁月" and "继续分别记账" in d.get("text", ""):
        fund_end = i + 1
        break

if fund_start is not None and fund_end is not None:
    s3[fund_start:fund_end] = new_summary_lines

# In s3, fix B-14 monologue at end
for d in s3:
    if "第一笔启动的火种已经攒齐" in d.get("text", ""):
        d["text"] = "[八千块是六十户茶农凑出来的口粮钱，七千五百块是专班悬在头顶的硬考核。没有退路，只能靠脚下一寸一寸咬出来的钢轨，把车开出名堂来。]"
        print("Scene 4 B-14 monologue updated.")
        break

# In s3, remove reference to 3rd merchant fund in NAR if any
for d in s3:
    if "一张是商户签名的维护捐款明细" in d.get("text", ""):
        d["text"] = "抽屉深处，两张盖满红印的字据平整压着，字迹清清楚楚。"
    elif "平平整整压着三张签满名字的借据与公函" in d.get("text", ""):
        d["text"] = "平平整整压着两张签满名字的借据与公函。"

with open(path, "w", encoding="utf-8") as f:
    json.dump(data, f, ensure_ascii=False, indent=2)

print("Saved prologue_09_funding.json successfully.")
