import json

path = "Assets/Resources/Scripts/prologue_07_first_repair.json"
with open(path, "r", encoding="utf-8") as f:
    data = json.load(f)

# Scene 1: Insert Zhao Shifu returning from 3.5km, checking the nozzle, and joining the team!
s0 = data["scenes"][0]["d"]
# Find line 73: 老陈: 这是当年的好钢材...
idx_73 = None
for i, d in enumerate(s0):
    if d.get("s") == "老陈" and "这是当年的好钢材" in d.get("text", ""):
        idx_73 = i
        break

assert idx_73 is not None, "Could not find line 73 in s0"

# Insert Zhao Shifu scene before 73
zhao_join_lines = [
    {"s": "NAR", "text": "车棚门口传来粗重的喘息声和急促沉重的脚步声。"},
    {"s": "NAR", "text": "赵师傅肩上扛着一把长柄洋镐，裤脚沾满干涸的黄泥，大步跨进车棚。"},
    {"s": "NAR", "text": "他一眼看见长凳上拔出的喷油嘴总成，浑浊发黄的眼珠猛地一震。"},
    {"s": "赵师傅", "e": "shocked", "text": "真拔出来了？没上大锤砸？螺纹和座孔一点都没豁开？"},
    {"s": "老陈", "e": "proud", "text": "瞧瞧！彪悍想的法子，内冷外热温差收缩，连颗火星都没冒就拔上来了！老赵，你去三点五公里看的结果怎么样？"},
    {"s": "赵师傅", "e": "serious", "text": "哼……老鸦峡我亲眼看了。那三块石头压得结实，淘空面被卡住了，红布条还系在枕木头上迎风晃荡。你小子不是只会纸上谈兵的生瓜蛋子。"},
    {"s": "赵师傅", "e": "serious", "text": "不过回填道砟时我发现了新毛病——排洪沟口底下被树根钻裂了缝，光压三块石头不够，我刚才顺手钉了四根红漆工务标桩，把危险区正式锁死。回头等车修好，得推两平板车大块石彻底把淘空面筑死！"},
    {"s": "NAR", "text": "赵师傅把长柄洋镐往地上一顿，粗糙的大手在工装上用力擦了擦。"},
    {"s": "赵师傅", "e": "smile", "text": "说话算话！既然车棚里的骨头你们啃下来了，工务段这摊子事，我赵大山今天就归队领着干！起道机和道钉锤，我带小王去拾掇！"},
    {"s": "林彪悍", "e": "smile", "text": "谢谢赵师傅！工务有您掌舵，我们心里就有底了。"}
]

for j, line in enumerate(zhao_join_lines):
    s0.insert(idx_73 + j, line)

print("Scene 1 Zhao Shifu return & D-07 track inspection added.")

# Scene 2: B-15 toolbox grandfather lying under chassis for 3 months
s1 = data["scenes"][1]["d"]
for i, d in enumerate(s1):
    if d.get("s") == "老陈" and "这是你爷爷当年在机务段用的工具箱" in d.get("text", ""):
        d["text"] = "这是你爷爷当年在机务段用的老工具箱。当年为了调顺耕牛这套底盘和走行部，他在车底下一趴就是整整三个月，浑身工装浸透了柴油，硬得能立在地上。这四年我隔些日子就擦一回，量具也按册子保养着。今天拿出来，你跟张工一起用。"
        # Insert Lin's reaction
        lin_reply = {
            "s": "林彪悍",
            "e": "serious",
            "text": "爷爷趴了三个月才摸顺的底盘……今天这副喷油嘴，我也绝不给老站长丢脸。"
        }
        s1.insert(i+1, lin_reply)
        print("Scene 2 B-15 grandfather chassis memory added.")
        break

# Scene 3: Overhaul to reflect D-04, B-07, C-04
s2 = data["scenes"][2]["d"]

# Let's rebuild the repair sequence in s2:
# 1. C-04: Zhang Gong takes out spare parts from Chapter 6 foreshadowing, tests them, declares them qualified, but keeps as reserve.
# 2. D-04: Lin inspects old part under magnifying glass, finds seat scratch (拉伤), laps it with grandfather's chromium oxide paste.
# 3. Time passes till sunset (傍晚).
# 4. Replace damaged copper gaskets using 46.50 sand coins from 500 reserve fund.
# 5. Test lapped old part on test pump, Zhang Gong announces qualified (B-07).
# 6. Assemble and start engine in the evening dusk.

new_s2 = [
    {"s": "NAR", "text": "雾峰村车站 · 零件洗涤工位 · 0km"},
    {"s": "NAR", "text": "决定既下，机车棚内的空气骤然紧绷。"},
    {"s": "NAR", "text": "煤油盆在方桌正中冒着淡淡的油烟。"},
    {"s": "NAR", "text": "三只白瓷托盘里整齐码放着清洗工具。"},
    {"s": "NAR", "text": "张工戴上厚皮手套，眼神沉稳如铁。"},
    {"s": "张工", "e": "serious", "text": "小王，把昨晚计划会上说的、库房老箱底封存的那副备用偶件取出来。防锈油封了四年，先用热煤油洗净，上试验台验验！"},
    {"s": "NAR", "text": "王小弟从木柜深处取出牛皮油纸包，小心揭开硬化的油封层。"},
    {"s": "NAR", "text": "温热的煤油洗去硬结的防锈黄油，露出一副未启用的金属原件。"},
    {"s": "NAR", "text": "张工将备用偶件卡上手动试验泵，加压测试密封与回油。"},
    {"s": "张工", "e": "proud", "text": "压力保得住，雾化伞面周正！这副备用偶件成色完好，合格！"},
    {"s": "岁月", "e": "calm", "text": "备用偶件性能数据已录入台账，暂归库备用。"},
    {"s": "张工", "e": "serious", "text": "不过这是咱们唯一的保底家底，能不拆封尽量留作正线备件。小林，来看这副刚拔下来的旧件！"},
    {"s": "NAR", "text": "我解开袖口扣子，挽起深蓝工装袖管。"},
    {"s": "NAR", "text": "用竹木签轻轻顶出被热煤油煮软的旧针阀。"},
    {"s": "NAR", "text": "张工挪过工作台灯，把高倍放大镜压低到距离零件三公分处。"},
    {"s": "NAR", "text": "我缓缓转动针阀体，灯光掠过锥形密封座面。"},
    {"s": "张工", "e": "serious", "text": "停！转回来半毫米……看这里！"},
    {"s": "NAR", "text": "放大镜强光下，针阀锥形密封座面上，赫然横着两道发丝粗细的暗灰划痕。"},
    {"s": "张工", "e": "serious", "text": "座面拉伤了！停运前这缸就在吃劣质重柴油，沥青和碳渣在座面上挤出了沟槽。不研磨修平，一上高压就会滴油，上坡绝对熄火烧顶！"},
    {"s": "林彪悍", "e": "serious", "text": "座面擦伤深度还在公差修复极限内。张工，我来研磨座面。按规程走八字研磨，每两百圈清洗一次复查接触带。"},
    {"s": "张工", "e": "serious", "text": "手腕端平，绝不能使横劲，全靠磨料自身的切削力！小王，把爷爷留下的半罐氧化铬抛光膏和羊毛毡拿来！"},
    {"s": "NAR", "text": "我从老木工具箱里取出暗绿色的研磨膏，挑起米粒大的一点抹在研磨棒尖端。"},
    {"s": "NAR", "text": "研磨棒在掌心间匀速旋转，八字形的细微轨迹在极精密的座面上细细切削。"},
    {"s": "NAR", "text": "一道、两道……煤油洗净、显微镜复查接触环带、涂膏再次细磨。"},
    {"s": "NAR", "text": "手腕酸麻僵硬，指尖被冰凉的煤油浸泡得泛白脱皮。"},
    {"s": "NAR", "text": "时间在单调、枯燥而极致专注的金属摩擦声中飞速流逝。"},
    {"s": "NAR", "text": "窗外的天色从正午的白亮，逐渐转为斜阳的暖黄，直至暮色沉沉笼罩整座机车棚。"},
    {"s": "NAR", "text": "在组装回油高压管路时，两只原装的紫铜密封垫圈由于多次拆装已彻底失圆，高压接口密封圈也硬化开裂。"},
    {"s": "李阿姨", "e": "serious", "text": "换！这两百个大气压的油锤，密封绝不能凑合！五金店刚好有同规格的耐油密封圈和紫铜垫，四十六块五沙币，我从五百备用款里实账报销！"},
    {"s": "岁月", "e": "calm", "text": "五金密封耗材支出四十六点五零沙币已记入出纳明细，五百备用款当前结余四百五十三点五零沙币。"},
    {"s": "NAR", "text": "换上崭新的紫铜垫，研磨完毕的旧喷油器被重新锁紧在试验台夹具上。"},
    {"s": "NAR", "text": "张工双手握住加压手柄，浑身重量沉沉下压！"},
    {"s": "NAR", "text": "一百八十个大气压骤然建立！"},
    {"s": "NAR", "text": "空气中爆发出清脆的高频蜂鸣声！"},
    {"s": "NAR", "text": "六道极度均匀的银白雾花对称喷散，在试验纸上留下完美的六芒星油印！"},
    {"s": "张工", "e": "excited", "text": "断油干脆如刀切，座面滴油为零！旧偶件研磨合格！备用件重新油封保存！"},
    {"s": "老陈", "e": "excited", "text": "修好了！真的给磨回来了！小王、彪悍，抬扳手，装车复位！"},
    {"s": "NAR", "text": "六个人合力将检修合格的喷油总成吊装回三号气缸盖。"},
    {"s": "NAR", "text": "扭力扳手喀哒一声跳齿，四百牛米标准扭矩锁定！"},
    {"s": "NAR", "text": "暮色四合，车棚外已是一片墨黑。老煤炉的火星映照着每个人满是油污的笑脸。"},
    {"s": "林彪悍", "e": "serious", "text": "陈叔，供油管路排气完毕，机油压力正常。申请点火！"},
    {"s": "老陈", "e": "proud", "text": "准许点火！让这头睡了四年的老牲口，亮一亮嗓子！"},
    {"s": "NAR", "text": "我跃入驾驶室，一把合上启动电门！"},
    {"s": "NAR", "text": "起动机齿轮猛烈咬合飞轮！"},
    {"s": "NAR", "text": "轰隆隆——轰——！"},
    {"s": "NAR", "text": "一阵沉闷的压缩震颤后，直列六缸直喷柴油机骤然爆发出一声滚雷般的轰鸣！"},
    {"s": "NAR", "text": "滚烫厚重的黑烟自排气管喷薄而出，整座机车棚的水泥地面随之剧烈共颤！"},
    {"s": "岁月", "e": "excited", "text": "全机转速稳定在六百转！机油压力零点四兆帕！冷却水循环建立！NF-5 内燃机车一次点火成功！"},
    {"s": "NAR", "text": "欢呼声淹没在柴油机澎湃沉稳的机械心跳声中。"},
    {"t": "thought", "s": "林彪悍", "e": "calm", "text": "[声带接上了。明天清晨，就是这头耕牛重回二十三公里铁轨的时刻。]"}
]

data["scenes"][2]["d"] = new_s2
print("Scene 3 overhauled successfully.")

with open(path, "w", encoding="utf-8") as f:
    json.dump(data, f, ensure_ascii=False, indent=2)

print("Saved prologue_07_first_repair.json successfully.")
