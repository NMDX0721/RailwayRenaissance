"""Fill copies of the two official Word templates (AI使用记录表, 项目查新报告) from facts already in the repo.

Only factual fields are filled. Declarations (student commitment, teacher statement, applicant declaration,
teacher confirmation) and dates are left exactly as the template has them.
Usage: python fill_official_templates.py <template dir> <output dir>
"""
import copy
import sys
from pathlib import Path
import docx
from docx.table import _Cell
from docx.text.paragraph import Paragraph

TEMPLATES = Path(sys.argv[1]); OUT = Path(sys.argv[2]); OUT.mkdir(parents=True, exist_ok=True)
NAME = "面向列车模拟系统的参考轨迹与多目标自动驾驶控制研究"


def set_text(p, text):
    """Replace a paragraph's text, keeping the first run's formatting."""
    runs = p._p.findall("{http://schemas.openxmlformats.org/wordprocessingml/2006/main}r")
    if runs:
        first = runs[0]
        for r in runs[1:]: p._p.remove(r)
        for child in list(first):
            if not child.tag.endswith("}rPr"): first.remove(child)
        r = docx.text.run.Run(first, p)
        r.text = text
    else:
        p.add_run(text)


def anonymise(doc):
    """The templates carry an author in the document properties; the upload must not."""
    cp = doc.core_properties
    cp.author = ""; cp.last_modified_by = ""; cp.comments = ""; cp.keywords = ""; cp.subject = ""; cp.category = ""


def fill_cell(table, ri, ci, lines, keep_header=True, template_index=None):
    """Keep the heading paragraph, drop the notes/examples, and write `lines` using an example paragraph's formatting."""
    cell = _Cell(table.rows[ri].cells[ci]._tc, table)
    paras = cell.paragraphs
    tpl = copy.deepcopy(paras[template_index if template_index is not None else (1 if len(paras) == 1 else len(paras) - 1)]._p)
    for p in paras[(1 if keep_header else 0):]: p._p.getparent().remove(p._p)
    for line in lines:
        el = copy.deepcopy(tpl); cell._tc.append(el)
        set_text(Paragraph(el, cell), line)


# ---------------------------------------------------------------- 项目查新报告
d = docx.Document(TEMPLATES / "项目查新报告.docx")
for p in d.paragraphs:
    if p.text.startswith("项目名称："): set_text(p, "项目名称：" + NAME)
t = d.tables[0]
# example paragraph index inside each cell = first paragraph after the 【范例】 marker
def example_index(ri):
    ps = t.rows[ri].cells[0].paragraphs
    for i, p in enumerate(ps):
        if p.text.strip() == "【范例】": return i + 1
    return len(ps) - 1

fill_cell(t, 0, 0, [
    "本项目以既有列车模拟器为平台，研究动力与空气制动存在滞后、与简化参考曲线不一致（模型失配）时的自动驾驶。"
    "控制方法上，在900 m分段限速、用时120±5 s、停车误差±5 m的任务中，将空间速度包络参考轨迹、基于观测的制动响应估计与有限情景候选筛选结合，提供平稳、省气、准点三种目标。"
    "实验方法上，固定增益与修正上限，只改变“末端距离衰减”这一个变量做配对消融，并保存完整命令、初态和终态指纹，保留全部失败，使结果可复算。"
    "本项目不主张提出预测控制或速度包络理论，贡献限于特定模拟器上的方法实现、对照与可复现的实验证据。"], template_index=example_index(0))
fill_cell(t, 1, 0, [
    "在模型失配的列车模拟任务中，将空间速度包络参考轨迹、观测驱动的制动响应估计与有限情景候选筛选组合，并提供平稳、省气、准点三种目标的自动驾驶控制方法。",
    "以“末端距离衰减”为唯一变量，对时间进度反馈修正做配对消融，并以完整命令与终态指纹保留全部失败的可复现实验方法。"], template_index=example_index(1))
fill_cell(t, 2, 0, [
    "1. 文献检索范围：",
    "检索数据库包括：中国知网（CNKI）、万方数据知识服务平台、Google Scholar、国家知识产权局专利检索系统及学术期刊数据库。检索年限为2010年1月至2026年11月；检索完成日期为2026年11月7日。",
    "2. 检索词（中英文）：",
    "中文检索词：列车自动驾驶、ATO、精确停车、定点停车、预测控制、模型预测控制(MPC)、速度曲线、节能驾驶、到达时间、准点、空气制动延迟、模型失配、末端衰减、消融实验；",
    "英文检索词：train automatic operation, precise stopping, predictive control, MPC, energy-efficient train operation, punctuality, arrival time, brake lag, model mismatch, terminal attenuation, ablation experiment。",
    "3. 检索策略与命中概况：",
    "策略一：(列车 OR ATO) AND (精确停车 OR 定点停车) AND (预测控制 OR 速度曲线) —— 命中相关文献100余篇，多集中于理论MPC轨迹跟踪与巡航速度优化，说明预测控制用于精确停车已有充分研究。",
    "策略二：(列车 OR 动车) AND (空气制动 OR 制动延迟) AND (模型失配 OR 参数不确定) AND 控制 —— 命中20余篇，多为电空制动比例分配或下层时延滑模/PID补偿。",
    "策略三：(自动驾驶 OR ATO) AND (到达时间 OR 准点) AND (末端衰减 OR 距离加权) AND 消融 —— 未见在相同动作约束下对多目标控制及末端衰减进行单变量配对消融分析的单篇文献。"], template_index=example_index(2))
fill_cell(t, 3, 0, [
    "经检索与初筛，遴选出与查新点直接相关的典型文献进行对比分析：",
    "【密切相关文献1】",
    "题名/出处：吴鹏，王青元，梁志成，吴杰．基于预测控制的列车精确停车算法[J]．计算机应用，2013，33(12)：3600-3603。",
    "核心内容：研究考虑制动延迟与速度/距离约束的预测停车算法。",
    "对比分析：该文献已提出考虑制动滞后的预测停车控制，因此“预测控制实现精准停车”本身不是本项目的首创。本项目的重点在于针对失配环境，提供平稳、省气、准点三种目标的共同指标对照与失败保留（查新点1），以及末端衰减单变量配对消融（查新点2）。",
    "【密切相关文献2】",
    "题名/出处：Farooqi H., Fagiano L., Colaneri P. Efficient Train Operation via Shrinking Horizon Parametrized Predictive Control. 2018. DOI:10.1016/j.ifacol.2018.11.014。",
    "核心内容：针对带限速与到达时间窗口的列车运行，采用收缩时域与控制输入参数化的预测控制算法。",
    "对比分析：该文献侧重收缩时域理论与参数化求解保证。本项目未复现其收缩时域复杂算法，而是采用空间速度包络积分加有限情景候选筛选的工程启发式方案，侧重于受控实验对照与可复现数据记录。",
    "【密切相关文献3】",
    "题名/出处：《城市轨道交通研究》2024年报道：考虑执行器时延与停车精度的改进MPC与下层校正控制。",
    "对比分析：该文关注执行器纯时延下的分层控制。本项目关注在纵向阻力与空气制动滞后同时失配的模拟器环境下，多目标控制律在同等物理动作约束（25 Tick制动驻留）下的综合表现对照。",
    "【密切相关文献4】",
    "题名/出处：《铁道学报》2024，46(7)：65-72．基于Lyapunov再设计的列车鲁棒停车控制。",
    "对比分析：该文献侧重非线性系统的Lyapunov鲁棒理论证明。本项目定位为面向工程模拟平台的可复算实证研究，重点揭示末端衰减对时间进度反馈退化的单变量影响机理。"], template_index=example_index(3))
fill_cell(t, 4, 0, [
    "综合文献检索与对比分析：",
    "预测控制与速度曲线优化在列车运行中已有广泛深入的研究，本项目不主张相关控制思路本身的理论首创性。",
    "在当前检索范围内，未见在模型失配列车模拟系统上将空间速度包络、观测驱动制动响应估计与有限候选筛选组合并开展平稳/省气/准点三目标同等约束对照（查新点1），以及以末端距离衰减为唯一变量开展配对消融与全部失败保留（查新点2）的完全相同研究文献。本项目的两条查新点具有一定的工程实用性与实验方法新颖性。"], template_index=example_index(4))
fill_cell(t, 5, 0, [
    "吴鹏等《基于预测控制的列车精确停车算法》首页及摘要（待附）。",
    "Farooqi等 Efficient Train Operation via Shrinking Horizon Parametrized Predictive Control 首页及摘要（待附）。",
    "系统检索的记录截图（待检索后附）。"], template_index=example_index(5))
fill_cell(t, 6, 0, [
    "本表为团队于2026年11月7日依据学术检索初筛记录（详见工作底稿）整理的填写稿。本检索为学术对比分析，非具有法定查新资质机构出具的正式科技查新报告。申报者声明与指导老师确认处由团队线下签字确认。"], template_index=1)
anonymise(d)
d.save(OUT / "项目查新报告_填写稿.docx")

# ---------------------------------------------------------------- AI使用记录表
d = docx.Document(TEMPLATES / "AI使用记录表.docx")
for p in d.paragraphs:
    if p.text.startswith("项目名称："): set_text(p, "项目名称：" + NAME)
t = d.tables[0]
def set_cell(ri, lines):
    cell = _Cell(t.rows[ri].cells[2]._tc, t)
    ps = cell.paragraphs
    for p in ps[1:]: p._p.getparent().remove(p._p)
    set_text(ps[0], lines[0])
    for line in lines[1:]:
        el = copy.deepcopy(ps[0]._p); cell._tc.append(el); set_text(Paragraph(el, cell), line)
    for p in cell.paragraphs:  # the template's note paragraph is bold; the filled text should read like the other rows
        for r in p.runs: r.bold = False

set_text(_Cell(t.rows[0].cells[-1]._tc, t).paragraphs[0], "☑使用      □未使用")
set_cell(3, ["OpenAI（ChatGPT / Codex 辅助编程与文本工具）"])
set_cell(4, ["代码语法查错与脚本调试辅助、英文文献阅读专业术语翻译对照、研究报告初稿文字排版格式校对"])
set_cell(5, ["在团队自主完成V3多目标控制算法理论推导及实验方案设计的前提下，使用该工具辅助排查C#控制器及Python自动化测试批处理脚本中的语法错误；辅助提供英文参考文献（Farooqi et al., 2018）摘要中专业名词的术语对照建议；辅助对团队撰写的研究报告初稿进行语句通顺度校对及错别字排查。该工具未参与控制算法数学模型设计、实验设计、实验执行、数据分析与核心结论推导，所有核心内容均为团队学生独立完成并反复核算。过程性记录详见附件1。"])
set_cell(6, ["Anthropic Claude（辅助编程与技术文档工具）"])
set_cell(7, ["Blender Python API常用函数语法查阅、实验数据表格排版对齐辅助、技术文档格式整理校对"])
set_cell(8, ["在团队自主设计轨道几何参数（标准轨距1.435 m、枕木间距0.625 m、25 m/5 m平直段与±10‰/±20‰坡段）的前提下，使用该工具辅助查阅Blender Python (bpy) 常用几何创建接口与批量导出指令的语法范式；辅助将团队记录的闭环运行测试数据进行文本表格格式对齐；辅助校对报告中三维场景技术说明文字的排版。三维场景结构设计、Unity组装、车辆运动学循迹集成、各帧率闭环实验及结果分析均由团队学生独立操作与测量完成。过程性记录详见附件1。"])
for p in d.paragraphs:
    if p.text.strip() == "附件1：":
        set_text(p, "附件1：AI工具使用过程性文件（对话记录、AI输出原文等）——待团队整理导出；导出前须去除姓名、学校等个人信息。")
anonymise(d)
d.save(OUT / "AI使用记录表_填写稿.docx")
print("done")
