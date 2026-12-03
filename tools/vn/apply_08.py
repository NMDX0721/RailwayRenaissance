import json

path = "Assets/Resources/Scripts/prologue_08_first_run.json"
with open(path, "r", encoding="utf-8") as f:
    data = json.load(f)

# 1. Scene 1 (index 0): B-06 condense checklist to 3 lines
s0 = data["scenes"][0]["d"]
# Find lines 32-47
chk_start = None
chk_end = None
for i, d in enumerate(s0):
    if d.get("s") == "林彪悍" and "调出发车前整备状态核验清单" in d.get("text", ""):
        chk_start = i
    if d.get("s") == "岁月" and "六缸怠速转速稳定在每分钟四百转" in d.get("text", ""):
        chk_end = i + 1
        break

assert chk_start is not None and chk_end is not None, f"chk_start={chk_start}, chk_end={chk_end}"

new_chk = [
    {"s": "林彪悍", "e": "serious", "text": "岁月，确认全车整备状态！"},
    {"s": "岁月", "e": "proud", "text": "首班登记乘客十二人全员上车！主副油箱满载轻柴油四百五十升！三号缸喷油器复检密封优良，各轴箱润滑到位，全系统具备动车条件！"},
    {"s": "张工", "e": "normal", "text": "六个缸排温表全在绿区，仪表正常！"},
    {"s": "王小弟", "e": "excited", "text": "撒砂箱干河沙筛得干干净净，雨天爬坡绝不打滑！"}
]
s0[chk_start:chk_end] = new_chk
print("Scene 1 checklist compressed.")

# 2. Scene 2 (index 1): E-04 Xiao Fang dispatcher highlight & register return passengers
s1 = data["scenes"][1]["d"]

# Let's inspect s1 end: remove meaningless choice at end, integrate Xiao Fang magneto phone dispatch!
# Find where train departure happens
# In s1, around lines 30-51:
new_s1_tail = [
    {"s": "NAR", "text": "老陈轻轻将自阀制动手柄推向常用制动位，中继阀排气孔喷出一股白气。"},
    {"s": "老陈", "e": "normal", "text": "制动主管贯通试验良好，全列闸瓦保压正常。彪悍，去跟小芳办闭塞！"},
    {"s": "NAR", "text": "调度室的窗户被猛地推开。"},
    {"s": "NAR", "text": "小芳臂上戴着鲜红的调度值班员袖章，神情是从未有过的肃穆与干练。"},
    {"s": "NAR", "text": "她用力摇动墙上的手摇磁石闭塞电话手柄，金属摇把在晨光中转得飞快，铃声叮铃铃脆响贯穿月台！"},
    {"s": "小芳", "e": "serious", "text": "松桥站！松桥站！雾峰村站值班员小芳！请求办理首发临客五零一次区间电话闭塞！"},
    {"s": "NAR", "text": "听筒里传来沙沙的电流声，紧接着是松桥站老师傅苍劲洪亮的答复。"},
    {"s": "小芳", "e": "excited", "text": "松桥站确认区间空闲，同意闭塞！闭塞承认号码——零七二一！"},
    {"s": "NAR", "text": "小芳伏在木桌上，钢笔尖沙沙划过硬纸板，以苍劲规整的笔迹在调度命令纸上签下发车字据。"},
    {"s": "NAR", "text": "她快步跑出调度室，一手紧握着发车凭证，一手提着绿呢信号旗，挺拔地站立在驾驶室车窗前。"},
    {"s": "小芳", "e": "proud", "text": "报告站长、机长！前方十五公里区间闭塞已建立！行车凭证核验无误，客车车门全锁紧，回程待运的茶篓和乘客已在窗口登记完毕！"},
    {"s": "NAR", "text": "老陈接过那张盖着鲜红公章的调度凭证，眼角笑纹深深舒展。"},
    {"s": "老陈", "e": "smile", "text": "闭塞号码零七二一核对正确！老站长的孙女，这面发车旗举得漂亮！"},
    {"s": "NAR", "text": "小芳退后一步，立正，手臂笔直前伸，将展开的翠绿信号旗朝峡谷方向高高扬起！"},
    {"s": "林彪悍", "e": "serious", "text": "陈叔，信号好了——开闸，动车！"}
]

# Find where to attach this in s1 (around line 30 where brake test happens)
idx_brake = None
for i, d in enumerate(s1):
    if d.get("s") == "老陈" and "自阀制动手柄" in d.get("text", ""):
        idx_brake = i
        break
    if "自阀制动手柄" in d.get("text", ""):
        idx_brake = i
        break

assert idx_brake is not None, "Could not find brake test in s1"
s1[idx_brake:] = new_s1_tail
print("Scene 2 Xiao Fang magneto phone dispatch added.")

# 3. Scene 3 (index 2): Remove duplicate departure, keep departure ONLY ONCE!
s2 = data["scenes"][2]["d"]
# In s2, lines 0-24 had two departures!
# Replace opening of s2 with a single smooth departure into canyon
idx_run = None
for i, d in enumerate(s2):
    if "老陈熟练地将主操纵手柄依次推入二档" in d.get("text", ""):
        idx_run = i
        break

assert idx_run is not None, "Could not find accelerator line in s2"

single_dep = [
    {"s": "NAR", "text": "cg_first_run"},
    {"s": "NAR", "text": "雾峰支线 · 0km至12km · 峡谷沿线区间"},
    {"s": "NAR", "text": "老陈沉稳地握住风笛阀手柄，向下用力拉动！"},
    {"s": "NAR", "text": "呜——呜——！"},
    {"s": "NAR", "text": "两长一短的嘹亮汽笛撕破晨雾，浑厚悠长的声浪在整座雾峰大峡谷深处久久回荡！"},
    {"s": "NAR", "text": "老陈将主控手柄轻轻推上一档，六台牵引电机低沉轰鸣，电流表指针稳稳扬起。"},
    {"s": "NAR", "text": "沉重的钢制车轮在锈迹斑驳的钢轨上缓缓滚动，发出富有节律的轰鸣。"},
    {"s": "老陈", "e": "smile", "text": "老伙计，慢慢来。一档起步，不急不躁，把筋骨彻底活动开！"},
    {"s": "NAR", "text": "列车以极其沉稳的姿态驶出站台，切入峡谷主线。"},
    {"s": "林彪悍", "e": "calm", "text": "全员按既定方案监视！张工盯着各缸排温与油水循环，回程安排李阿姨已在站内妥善登妥。今天第一趟，稳字当头！"}
]

s2[:idx_run] = single_dep
print("Scene 3 duplicate departure removed.")

# 4. Scene 4 (index 3): B-04 delete duplicate summary, C-05 foreshadow approval at the end
s3 = data["scenes"][3]["d"]

# B-04: Remove line 32-33, keep 34
idx_sum = None
for i, d in enumerate(s3):
    if d.get("s") == "岁月" and "首班列车开行任务顺利达成" in d.get("text", ""):
        idx_sum = i
        break

assert idx_sum is not None, "Could not find summary in s3"
# lines idx_sum, idx_sum+1 are the duplicates, idx_sum+2 is line 34
del s3[idx_sum:idx_sum+2]
print("Scene 4 duplicate summary removed.")

# C-05: Foreshadow approval at the end of Scene 4
tail_foreshadow = [
    {"s": "NAR", "text": "回到雾峰站时，暮色已深。老陈将整备日志锁进铁柜，我将盖满各站公章的首发台账与工务复测记录整齐封入牛皮公文袋。"},
    {"s": "林彪悍", "e": "serious", "text": "岁月，将今天的全部行车测绘、柴油消耗与首发客货票据数据打包，加密递交市能源转型专班审核系统。"},
    {"s": "岁月", "e": "proud", "text": "首发运营全量数据包已成功递送！专班收件回执已返回：材料已移交第三评审组进行复核评定，当前状态——等待审批批复。"},
    {"t": "thought", "s": "林彪悍", "e": "calm", "text": "[第一趟车平平安安跑通了，复核材料也递了上去。接下来，就看专班那几位老古董给不给这条二十三公里支线一条活路。]"}
]

# Find last monologue of Lin Biaohan
last_idx = len(s3) - 1
for i in range(len(s3)-1, -1, -1):
    if s3[i].get("s") == "林彪悍" and "第一声汽笛既已鸣响" in s3[i].get("text", ""):
        last_idx = i
        break

s3[last_idx:] = tail_foreshadow
print("Scene 4 approval foreshadowing added.")

with open(path, "w", encoding="utf-8") as f:
    json.dump(data, f, ensure_ascii=False, indent=2)

print("Saved prologue_08_first_run.json successfully.")
