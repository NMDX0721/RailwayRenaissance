import json

path = "Assets/Resources/Scripts/prologue_10_transition.json"
with open(path, "r", encoding="utf-8") as f:
    data = json.load(f)

# 1. New Scene 1: D-05 + E-01 + C-06 + E-03 Live-action scene during week 1
new_scene_1 = {
    "bg": "train_inside",
    "bgm": "train_ambient",
    "transition": "fade",
    "chars": [],
    "d": [
        {"s": "NAR", "text": "首发后第四天 · 清晨 · 矿区方向早班临客 · 8km"},
        {"s": "NAR", "text": "车轮撞击钢轨轨缝的节拍沉稳而清脆。"},
        {"s": "NAR", "text": "车厢里弥漫着新焙毛茶的清香与温热的玉米饼焦甜味。"},
        {"s": "NAR", "text": "清晨七点，松桥与沿线村落的十几个学童背着碎花布书包挤在车窗前。"},
        {"s": "NAR", "text": "以前翻山走两个多钟头泥路，如今二十分钟稳稳停在镇上学校门口。"},
        {"s": "学童", "e": "smile", "text": "火车跑得真快！窗外的树都往后飞呢！"},
        {"s": "NAR", "text": "车厢里满是孩子们的欢笑声与清脆的读书声，久违的生机充盈着整节车厢。"},
        {"s": "NAR", "text": "列车缓缓减速，停靠在松桥矿区简易站台。"},
        {"s": "NAR", "text": "矿工老刘和几位满面煤灰的老师傅提着大号铝水壶快步迎上车门，脸膛在晨光下泛着通红。"},
        {"s": "矿工老刘", "e": "smile", "text": "小站长！有你们这早晚两趟车，矿上下夜班的工人再也不用挤沙能黑面的了，下班半个钟头就能回家抱娃喝热汤！"},
        {"s": "矿工老刘", "e": "serious", "text": "对了，上回说的四十吨优质无烟煤，采掘面今早已经彻底刨出来了！我瞧见你们二号敞车昨晚在站里调出来了，下周二能准点发运吧？"},
        {"s": "林彪悍", "e": "smile", "text": "刘师傅放心！二号敞车底盘和走行部张工昨天刚全套检修完，下周二早上准点挂运！"},
        {"s": "矿工老刘", "e": "excited", "text": "好！有这句话我们就踏实了！煤矿的弟兄们保准按时装满车！"},
        {"s": "NAR", "text": "这时，镇上供销杂货铺的王老板和几家茶庄收购点的负责人快步赶到车窗前。"},
        {"s": "NAR", "text": "王老板双手捧着一个用厚牛皮纸扎得四平八稳的包裹。"},
        {"s": "王老板", "e": "smile", "text": "林站长！这几天看着你们风雨无阻天天开行，我们镇上十几家商户商量好了，成立了民间护路协会！"},
        {"s": "王老板", "e": "serious", "text": "这是大伙凑的五千一百三十六块四毛维护金！不用还，也不抵运费，专门给你们买道钉、换闸瓦！只要火车一直跑，我们镇上的小本买卖就能活！"},
        {"s": "NAR", "text": "我伸出双手，郑重接过那包沉甸甸的纸包。"},
        {"s": "林彪悍", "e": "serious", "text": "谢谢王叔，谢谢镇上的各位长辈。这笔钱是商户定向维护金，每一分钱的用途，月底车站都会在候车室公布明细。"},
        {"s": "岁月", "e": "calm", "text": "民间护路协会定向维护资金五千一百三十六沙币四十铜分已登记！该笔款项已单列为路产专项储备金。"},
        {"s": "NAR", "text": "车轮继续前行，汽笛回荡在青葱的山谷间。"},
        {"s": "NAR", "text": "生活正在两条发亮的钢轨上，重新扎下扎实的根脉。"}
    ]
}

# Insert new scene 1 at the beginning
data["scenes"].insert(0, new_scene_1)
print("New live-action Scene 1 added.")

# 2. Scene 2 (old Scene 1, now index 1): B-14 monologue update
s1 = data["scenes"][1]["d"]
for d in s1:
    if d.get("s") == "林彪悍" and "七天平稳试跑，证明了这套基层协作体系" in d.get("text", ""):
        d["text"] = "[七天十四趟车，铁轮在二十三公里钢轨上轧出了光亮的轮轨印。三块石头压住的淘空面没塌，更换喷油嘴的六缸柴油机没撂挑子。但这只是站稳脚跟的第一步，往后日复一日的营生，才是真正的硬仗。]"
        print("Scene 2 B-14 monologue updated.")
        break

# 3. Scene 4 (old Scene 3, now index 3):
s3 = data["scenes"][3]["d"]

# B-03: Replace line 1-3
for i, d in enumerate(s3):
    if d.get("s") == "老陈" and "有这股横劲" in d.get("text", ""):
        d["text"] = "好！踏实！干铁道的，嘴上跑火车最要不得。多踩一颗碎石子，多拧紧半圈道钉，比喊破嗓子都管用！"
        del s3[i+1:i+3]
        print("Scene 4 B-03 '横劲' removed (kept '踏实').")
        break

# E-05: Old Chen clockmaker shop callback
for i, d in enumerate(s3):
    if "他背着双手，踏着月台的石阶" in d.get("text", ""):
        e05_lines = [
            {"s": "NAR", "text": "老陈从贴胸口袋里摸出那块镀镍的老怀表，就着昏黄的站台灯光看了看走针。"},
            {"s": "NAR", "text": "值班室里的老座钟滴答作响，怀表的秒针匀速跳动，两处清脆的机械声在夜色中静静重合。"},
            {"s": "老陈", "e": "smile", "text": "时间刚刚好。下班顺道去趟镇上的钟表铺，把前些日子替老站长调座钟欠的那盒春茶，给人家老倔头送过去。"}
        ]
        s3[i:i] = e05_lines
        print("Scene 4 E-05 clockmaker shop callback added.")
        break

# E-06: Xu Jiaying message
# E-01: Suiyue holographic timetable ending beat
idx_suiyue = None
for i, d in enumerate(s3):
    if d.get("s") == "岁月" and "全线数据基线已锁定" in d.get("text", ""):
        idx_suiyue = i
        break

assert idx_suiyue is not None, "Could not find Suiyue end lines in s3"

tail_lines = [
    {"s": "NAR", "text": "掌心里的移动终端突然轻轻震颤了一下。"},
    {"s": "NAR", "text": "屏幕亮起一条来自市专班高保密线路的简短文字信息。"},
    {"s": "NAR", "text": "发件人：嘉颖徐。"},
    {"s": "嘉颖徐", "e": "calm", "text": "评审组的人下午在干线平交道口看见你们喷出来的烟了。车跑得不错。继续跑。"},
    {"s": "NAR", "text": "屏幕微光缓缓暗去。"},
    {"s": "NAR", "text": "身旁的岁月轻轻眨了眨明亮的眼眸，双手背在身后，微微扬起精致的下巴。"},
    {"s": "岁月", "e": "proud", "text": "站长！可不许再拿生锈的铁钉把手写的破纸片敲在木柱上啦！看我的——"},
    {"s": "NAR", "text": "岁月抬手轻点指尖，掌心微型投影仪射出一道幽蓝温润的矩阵光斑。"},
    {"s": "NAR", "text": "光斑精准投射在站台正中央的厚木立柱上，化作一张泛着微光、字迹纤毫毕现的全息运行时刻表！"},
    {"s": "岁月", "e": "excited", "text": "雾峰支线全息运行时刻表已永久锚定！全长二十三公里，早晚两趟对开，准点率由本推演机誓死捍卫！"},
    {"t": "thought", "s": "林彪悍", "e": "calm", "text": "[明天清晨六点整……这趟车，正式交给我了。]"},
    {"s": "NAR", "text": "《铁路复兴：沙能冲击》。"},
    {"s": "NAR", "text": "第一章·启程。"},
    {"s": "NAR", "text": "点击任意位置开始经营。"},
    {"s": "NAR", "text": "TRANSITION_TO_GAMEPLAY"}
]

s3[idx_suiyue:] = tail_lines
print("Scene 4 E-06 and E-01 ending overhauled.")

with open(path, "w", encoding="utf-8") as f:
    json.dump(data, f, ensure_ascii=False, indent=2)

print("Saved prologue_10_transition.json successfully.")
