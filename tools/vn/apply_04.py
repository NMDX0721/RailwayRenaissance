import json

path = "Assets/Resources/Scripts/prologue_04_arrival.json"
with open(path, "r", encoding="utf-8") as f:
    data = json.load(f)

# 1. Scene 1 (index 0): Remove guilt history lines 21-26
s0 = data["scenes"][0]["d"]
# Lines 21-26 are:
# 21: 四年多前爷爷搭的沙能飞艇...
# 22: 我从平壤赶回来办完丧事...
# 23: 研究所的水磨石地板...
# 24: 无菌实验室里听不到...
# 25: 我曾以为自己能把这山里的...
# 26: 可教授转述的那通求助电话...
assert "四年多前爷爷搭的沙能飞艇" in s0[21]["text"], f"Unexpected text at s0[21]: {s0[21]}"
assert "求助电话" in s0[26]["text"], f"Unexpected text at s0[26]: {s0[26]}"
del s0[21:27]
print("Scene 1 guilt history removed successfully.")

# 2. Scene 4 (index 3): Add solo scene in front of grandfather's portrait
s3 = data["scenes"][3]["d"]
# Currently lines around 43-47:
# 43: 老陈: 你爷爷守了这线三十七年...
# 44: 老陈: 站长、检修队长、总工...
# 45: 林彪悍: 陈叔，您辛苦了...
# 46: 老陈: 我也老了，腿脚不管用了...
# 47: 老陈: 来，跟我到车棚去。看看那头老牲口。
idx_46 = None
for i, d in enumerate(s3):
    if d.get("s") == "老陈" and "我也老了" in d.get("text", ""):
        idx_46 = i
        break

assert idx_46 is not None, "Could not find line 46 in Scene 4"

# Replace 46-47 and append solo scene
solo_lines = [
    {"s": "老陈", "e": "worry", "text": "我也老了，腿脚不管用了。二十六天前，最后一台机车也趴了窝……"},
    {"s": "老陈", "e": "normal", "text": "你先在这儿给你爷爷上一炷香，跟他说两句话。我去车棚把马灯引着，拾掇拾掇工具，待会儿咱们去看车。"},
    {"s": "NAR", "text": "老陈轻轻拍了拍我的后背，提着马灯转身拉开木门，沉重的脚步声在穿堂风里渐渐远去。"},
    {"s": "NAR", "text": "值班室的木门在身后吱呀一声合上。"},
    {"s": "NAR", "text": "穿堂的冷风被挡在门外，空荡荡的屋子里只剩下老座钟清脆均匀的咔嗒声。"},
    {"s": "NAR", "text": "我独自站在漆皮斑驳的老木桌前。"},
    {"s": "NAR", "text": "爷爷在黑白相框里静静看着我，神情同四年前送我上大学时一模一样。"},
    {"s": "NAR", "text": "我把手探进上衣口袋，握住那只冰凉沉手的黄铜车票剪。"},
    {"s": "NAR", "text": "铜柄边缘早已被爷爷的大拇指摩挲得泛着一层温润的包浆。"},
    {"s": "NAR", "text": "我小心翼翼将它平放在相框旁、那本红色的行车安全规程边上。"},
    {"s": "NAR", "text": "四年多前，爷爷搭的沙能客艇在山外出了事，再也没能回到这个小站。"},
    {"s": "NAR", "text": "那年我从平壤急匆匆赶回来办完丧事，头也没回就扎进了大学实验室。"},
    {"s": "NAR", "text": "水磨石地板擦得光亮照人，双层隔音玻璃外听不见半点钢轨撞击的震响。"},
    {"s": "NAR", "text": "我曾以为拼命把算法模型做到顶尖，就能把山坳里这身机油味彻底抛在身后。"},
    {"s": "NAR", "text": "甚至连每年清明，我都找着推演课交期的借口，一次都没敢踏上返乡的客艇。"},
    {"s": "NAR", "text": "我怕看到这条烂掉的线，更怕面对爷爷留下的这副空荡荡的值班室。"},
    {"s": "NAR", "text": "可当教授把陈叔的那通求助电话递到我手里时……那些自欺欺人的遮羞布全被撕得粉碎。"},
    {"s": "NAR", "text": "桌角抽屉里摸出一盒老磷火柴，哧的一声擦燃。"},
    {"s": "NAR", "text": "微弱的橘红火苗引燃了粗瓷碗里的干香，一缕笔直的白烟在微光中静静升腾。"},
    {"s": "林彪悍", "e": "serious", "text": "爷爷，我回来了。"},
    {"s": "林彪悍", "e": "calm", "text": "车票剪我给您放回桌上了。等车再响起来的那天，我再拿它去剪第一张票。"},
    {"s": "NAR", "text": "窗外传来两声轻缓的木板叩击声，老陈厚重的嗓门穿透门缝。"},
    {"s": "老陈", "e": "normal", "text": "彪悍，车棚那边灯点上了。来看看这头老牲口吧。"},
    {"s": "林彪悍", "e": "normal", "text": "来了，陈叔。"}
]

s3[idx_46:] = solo_lines
print("Scene 4 solo scene added successfully.")

# 3. Scene 5 (index 4): Old Chen does not declare walking the line
s4 = data["scenes"][4]["d"]
# Last line: 老陈: 走，先回屋。车跑不了，人得吃饭。明天带你沿线走一趟——铁轨的事，得用脚量。
for d in s4:
    if d.get("s") == "老陈" and "明天带你沿线走一趟" in d.get("text", ""):
        d["text"] = "走，先回屋。车跑不了，人得吃饭。生铁上了锈急不得，今晚先踏实歇下。"
        print("Scene 5 Old Chen walking line line adjusted.")
        break

# 4. Scene 6 (index 5): Xu Jiaying new info + Old Chen unique declaration
s5 = data["scenes"][5]["d"]
new_s5 = [
    {"s": "NAR", "text": "暮色彻底沉降，料峭的夜风吹得站台上的草屑狂舞。"},
    {"s": "NAR", "text": "口袋里的移动通信平板突然急促震鸣起来。"},
    {"s": "NAR", "text": "屏幕亮起市能源转型专班的高保密通话界面。"},
    {"s": "NAR", "text": "是嘉颖徐打来的。"},
    {"s": "嘉颖徐", "e": "serious", "text": "林彪悍？你顺利落地雾峰村了吧？"},
    {"s": "林彪悍", "e": "normal", "text": "到了。刚在站舍安顿下来。"},
    {"s": "嘉颖徐", "e": "serious", "text": "现场实际情况到底怎么样？那台内燃机车还能点火吗？"},
    {"s": "林彪悍", "e": "serious", "text": "比预想的还要糟。站台荒了，铁轨锈死，机车喷油嘴积碳卡死。我刚才上手拆，手背磕破了都没拧动一颗螺栓。"},
    {"s": "嘉颖徐", "e": "serious", "text": "刚才市专班把雾峰支线的初审卷宗转到了第三评审组——带头的是干线技术局退下来的几个老古董，眼睛毒得很。"},
    {"s": "嘉颖徐", "e": "serious", "text": "他们不看那些虚的，五天后第一轮复核，只认全线工务台账和第一组机车台架数据。"},
    {"s": "嘉颖徐", "e": "serious", "text": "还有，沙能重工的拆轨工程队已经在邻县待命了。专班的公章虽然暂时压着，但只要初评通不过，工程机械两小时就能开进你们站区。"},
    {"s": "林彪悍", "e": "angry", "text": "让他们歇着吧。只要我还在，谁也别想撬走一根道钉。"},
    {"s": "嘉颖徐", "e": "calm", "text": "嘴硬没用。真有硬气，五天后拿实打实的台账砸他们脸上。手头缺什么随时联系我。"},
    {"s": "NAR", "text": "全息通信的光斑微微一闪，断开连接。"},
    {"s": "NAR", "text": "月台背风处的石柱后亮起一团橘红色的炭火。"},
    {"s": "NAR", "text": "老陈端着一口热气蒸腾的旧铝锅小心挪步出来。"},
    {"s": "NAR", "text": "小煤炉在石柱旁呼呼燃烧，驱散了深山寒意。"},
    {"s": "老陈", "e": "smile", "text": "来，娃子，趁热吃。热面条，卧了自家腌的酸芥菜。"},
    {"s": "NAR", "text": "老陈将一只沉甸甸的粗瓷大碗递到我手里。"},
    {"s": "NAR", "text": "滚烫的碗壁贴着我破皮肿胀的右手手背。"},
    {"s": "NAR", "text": "温热的汤气与麦香慢慢抚平了骨肉间的锐痛。"},
    {"s": "NAR", "text": "老陈从怀里摸出一块浸透热水的旧棉布。"},
    {"s": "NAR", "text": "那双深棕色、布满厚茧的大手，覆在我红肿发烫的手背伤口上时，动作却轻柔得像护着一片嫩茶。"},
    {"s": "老陈", "e": "normal", "text": "娃子，趁热吃了。今晚先把伤口热敷好。"},
    {"s": "老陈", "e": "normal", "text": "车趴了窝，但路还在脚下。明天天一亮，陈叔带你顺着线走一遭——整整二十三公里，卡道尺、敲道钉、量轨距。路基有几处沉陷，枕木烂了多少根，咱们爷俩亲脚量一遍。心里有了底，才知道先啃哪块骨头。"},
    {"s": "林彪悍", "e": "serious", "text": "听您的，陈叔。明天咱们就动身。"},
    {"s": "岁月", "e": "proud", "text": "地理测绘模块已完全就绪！二十三公里的数据，一个道钉都不会漏掉！"},
    {"s": "老陈", "e": "smile", "text": "好！明天咱们爷俩去听听，这老铁道还想跟咱们说什么！"},
    {"t": "thought", "s": "林彪悍", "e": "calm", "text": "[明天天一亮，我就用脚底板去踩一踩你剩下的骨架。哪怕是烂泥和断枕，也得把路摸透。]"}
]
data["scenes"][5]["d"] = new_s5
print("Scene 6 updated successfully.")

with open(path, "w", encoding="utf-8") as f:
    json.dump(data, f, ensure_ascii=False, indent=2)

print("Saved prologue_04_arrival.json successfully.")
