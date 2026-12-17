import docx
from docx.table import _Cell
from docx.text.paragraph import Paragraph
import copy

NAME = "面向列车模拟系统的参考轨迹与多目标自动驾驶控制研究"

def anonymise(doc):
    cp = doc.core_properties
    cp.author = ''; cp.last_modified_by = ''; cp.comments = ''; cp.keywords = ''; cp.subject = ''; cp.category = ''

doc = docx.Document(r"E:\统一下载地址\Edge\项目查新报告.docx")
for p in doc.paragraphs:
    if p.text.startswith("项目名称："):
        p.text = "项目名称：" + NAME

t = doc.tables[0]
def fill_cell(ri, lines):
    cell = _Cell(t.rows[ri].cells[0]._tc, t)
    paras = cell.paragraphs
    tpl = copy.deepcopy(paras[1 if len(paras) > 1 else 0]._p)
    for p in paras[1:]:
        p._p.getparent().remove(p._p)
    for line in lines:
        el = copy.deepcopy(tpl)
        cell._tc.append(el)
        Paragraph(el, cell).text = line

fill_cell(0, [
    "本项目以既有列车模拟器为平台，研究动力与空气制动存在滞后、与简化参考曲线不一致（模型失配）时的自动驾驶。",
    "控制方法上，在900 m分段限速、用时120±5 s、停车误差±5 m的任务中，将空间速度包络参考轨迹、基于观测的制动响应估计与有限情景候选筛选结合，提供平稳、省气、准点三种目标。",
    "实验方法上，固定增益与修正上限，只改变“末端距离衰减”这一个变量做配对消融，并保存完整命令、初态和终态指纹，保留全部失败，使结果可复算。",
    "本项目不主张提出预测控制或速度包络理论，贡献限于特定模拟器上的方法实现、对照与可复现的实验证据。"
])

fill_cell(1, [
    "查新点1：在模型失配的列车模拟任务中，将空间速度包络参考轨迹、观测驱动的制动响应估计与有限情景候选筛选组合，并在同等25 Tick（0.5 s）制动驻留约束下提供平稳、省气、准点三目标受控实验对照的方法。",
    "查新点2：以“末端距离衰减”为唯一变量，对时间进度反馈修正开展单变量配对消融，并以完整动作命令序列与终态SHA-256指纹保留全部失败案例的可复现实验分析方法。"
])

fill_cell(2, [
    "1. 文献检索范围：",
    "检索数据库建议包括：中国知网（CNKI）、万方数据、Google Scholar、国家知识产权局专利检索系统。检索年限为2010年1月至2026年11月；检索日期为2026年11月。",
    "2. 检索词（中英文）：",
    "中文检索词：列车自动驾驶、ATO、精确停车、定点停车、预测控制、模型预测控制(MPC)、速度曲线、到达时间、准点、空气制动延迟、模型失配、末端衰减、消融实验；",
    "英文检索词：train automatic operation, precise stopping, predictive control, MPC, energy-efficient train operation, punctuality, arrival time, brake lag, model mismatch, terminal attenuation, ablation experiment。",
    "3. 检索策略与初筛说明：",
    "策略一：(列车 OR ATO) AND (精确停车 OR 定点停车) AND (预测控制 OR 速度曲线) —— 命中多篇，多集中于理论MPC轨迹跟踪与巡航速度优化，说明预测控制用于精确停车已有充分研究。",
    "策略二：(列车 OR 动车) AND (空气制动 OR 制动延迟) AND (模型失配 OR 参数不确定) AND 控制 —— 命中多篇，多为电空制动比例分配或下层时延滑模/PID补偿。",
    "策略三：(自动驾驶 OR ATO) AND (到达时间 OR 准点) AND (末端衰减 OR 距离加权) AND 消融 —— 未见在相同动作约束下对多目标控制及末端衰减进行单变量配对消融分析的单篇文献。"
])

fill_cell(3, [
    "经检索与初筛，遴选出与查新点直接相关的典型文献进行对比分析：",
    "【密切相关文献1（申报系统填报文献1）】",
    "题名/出处：吴鹏，王青元，梁志成，吴杰．基于预测控制的列车精确停车算法[J]．计算机应用，2013，33(12)：3600-3603。",
    "核心内容：研究考虑制动延迟与速度/距离约束的预测停车算法。",
    "对比分析：该文献已提出考虑制动滞后的预测停车控制，因此“预测控制实现精准停车”本身不是本项目的首创。本项目的重点在于针对失配环境，提供平稳、省气、准点三种目标的共同指标对照与失败保留（查新点1），以及末端衰减单变量配对消融（查新点2）。",
    "【密切相关文献2（申报系统填报文献2）】",
    "题名/出处：Farooqi H., Fagiano L., Colaneri P. Efficient Train Operation via Shrinking Horizon Parametrized Predictive Control. 2018. DOI:10.1016/j.ifacol.2018.11.014。",
    "核心内容：针对带限速与到达时间窗口的列车运行，采用收缩时域与控制输入参数化的预测控制算法。",
    "对比分析：该文献侧重收缩时域理论与参数化求解保证。本项目未复现其复杂数学收缩时域算法，而是采用空间速度包络积分加有限情景候选筛选的工程启发式方案，侧重于受控实验对照与可复现数据记录。"
])

fill_cell(4, [
    "综合文献检索与对比分析：",
    "预测控制与速度曲线优化在列车运行中已有广泛深入的研究，本项目不主张相关控制思路本身的理论首创性。",
    "在当前检索范围内，未见在模型失配列车模拟系统上将空间速度包络、观测驱动制动响应估计与有限候选筛选组合并开展平稳/省气/准点三目标同等约束对照（查新点1），以及以末端距离衰减为唯一变量开展配对消融与全部失败保留（查新点2）的完全相同研究文献。本项目的两条查新点具有工程实用性与实验方法新颖性。"
])

fill_cell(5, [
    "1. 吴鹏等《基于预测控制的列车精确停车算法》期刊首页及摘要截图（附件附录）。",
    "2. Farooqi等 Efficient Train Operation via Shrinking Horizon Parametrized Predictive Control 论文首页及摘要截图（附件附录）。",
    "3. 专业数据库检索记录与初筛截图（由负责检索的团队成员在知网/万方真实检索后贴入）。"
])

fill_cell(6, [
    "本表为团队依据文献检索初筛记录整理的填写底稿。本检索为学术对比分析，非具有法定资质第三方机构出具的正式科技查新报告。申报者声明与指导老师确认处由团队在线下核对无误后据实签署。"
])

anonymise(doc)
out_path = r"output\docx\ato_competition_revision_20261101\项目查新报告_填写稿.docx"
doc.save(out_path)
print("Successfully generated:", out_path)
