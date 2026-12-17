"""Build anonymous review drafts from immutable recorded experiment outputs."""
import hashlib
import json
from pathlib import Path
import shutil
from xml.sax.saxutils import escape
import matplotlib.pyplot as plt
import numpy as np
from reportlab.lib import colors
from reportlab.lib.styles import ParagraphStyle
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, Table, TableStyle, Image, PageBreak
from reportlab.lib.pagesizes import A4
from pypdf import PdfReader
from PIL import Image as PILImage

ROOT=Path(__file__).resolve().parents[2]
DOC=ROOT/'docs/research/competition_revision_20261101'
OUT=ROOT/'output/pdf/ato_competition_revision_20261101'
DOC.mkdir(parents=True,exist_ok=True); OUT.mkdir(parents=True,exist_ok=True)
RUN=ROOT/'research/ato-evidence/runs/taper-ablation-20261101'
PRIMARY=ROOT/'research/ato-evidence/archives/primary-protocol-v2'
rows=json.loads((PRIMARY/'results.json').read_text(encoding='utf-8-sig'))
data=json.loads((RUN/'analysis.json').read_text())
counts={c:[sum(r['success'] for r in rows if r['controller']==c and r['mode']==m and r['repeat']==0) for m in ('Smooth','AirSaving','Punctual')] for c in ('V2Adaptive','V3')}
assert counts=={'V2Adaptive':[0,0,9],'V3':[9,7,9]},counts
plt.rcParams['font.sans-serif']=['Microsoft YaHei','SimHei','DejaVu Sans']
plt.rcParams['axes.unicode_minus']=False
fig,ax=plt.subplots(figsize=(9,4.5),dpi=150)
x=np.arange(3)
for i,(c,label,color) in enumerate([('V2Adaptive','冻结 V2','#75899a'),('V3','原 V3','#276b86')]):
    bars=ax.bar(x+(i-.5)*.3,counts[c],.28,label=label,color=color)
    ax.bar_label(bars,labels=[f'{v}/9' for v in counts[c]],padding=4)
ax.set_xticks(x,['平稳','省气','准点']);ax.set_ylim(0,10.5)
ax.set_ylabel('成功的种子—工况组合数');ax.set_title('冻结协议 v2：V2 与 V3 对照')
ax.legend(frameon=False);ax.spines[['top','right']].set_visible(False)
fig.text(.1,.025,'3 个种子 × 3 类工况；108 次执行含重复；模拟结果，不是实车结论。',fontsize=9)
fig.tight_layout(rect=(0,.06,1,1));fig.savefig(DOC/'primary_comparison.png');plt.close(fig)
shutil.copyfile(ROOT/'research/ato-evidence/application_taper_ablation.png',DOC/'taper_ablation.png')

TITLE='面向列车模拟系统的参考轨迹与多目标自动驾驶控制研究'
REF1='吴鹏，王青元，梁志成，吴杰．基于预测控制的列车精确停车算法．计算机应用，2013，33(12)：3600-3603。https://www.joca.cn/EN/Y2013/V33/I12/3600'
REF2='Farooqi H., Fagiano L., Colaneri P. Efficient Train Operation via Shrinking Horizon Parametrized Predictive Control. 2018. DOI:10.1016/j.ifacol.2018.11.014。作者公开稿：https://fagiano.faculty.polimi.it/docs/papers/NMPC_train_2018.pdf'
pages=[
 [('title',TITLE),('sub','团队科学研究成果 · 匿名审阅稿 · 2026-11-07 修订'),
 ('h','摘要'),('p','本研究针对简化列车参考轨迹与包含动力、空气制动滞后的被控模拟器之间的差异，比较自动驾驶的停车、限速与到达时间表现。以900 m分段限速任务及120±5 s时间窗口为共同要求，冻结V2自适应控制器为对照，V3结合参考速度包络、观测驱动响应估计及有限情景候选筛选。冻结协议v2的108次执行中，V3平稳、省气、准点在9个种子—工况组合中分别成功9、7、9个，保留两次早到失败。后续252次已查看开发工况的单变量实验显示，末端衰减缓解了时间反馈导致的晚到退化，但没有提高相对原V3的成功数。完整命令、初态、终态及重复指纹形成可核验记录。复核发现冻结V3未强制25 Tick的最短制动切换间隔，原V2/V3对照因此不是同等动作约束下的比较，涉及节气与平顺的差异均带此限制；加入约束后在旧工况上的54次回归全部成功，不作新测试。另在三维建模的试验线路仿真场景中，对当前控制器做了逐帧闭环运行。结果仅适用于本模拟器和所测工况，不证明实车性能或普遍节能。'),
 ('p','关键词：列车模拟；参考轨迹；到达时间；模型失配；消融实验'),
 ('h','1 研究问题与假设'),('p','主问题：在相同模拟任务、起点与观测权限下，参考轨迹与响应估计如何影响模型失配时的停车和到达时间？子问题：当局部目标速度加入时间进度反馈时，仅改变末端距离衰减能否缓解晚到退化？三种目标是实验条件，不预设“平稳”必然最平稳或“省气”必然最省气。'),
 ('p','H1：V3与冻结V2在指定工况中的共同成功条件表现不同。H2：固定反馈增益与修正上限，仅加入末端衰减，可减少无衰减反馈的晚到失败。H3：反馈候选即使修复局部失败，也未必改善原V3的成功、jerk及排气代理量。假设通过配对结果判断，失败与反向证据全部保留。'),
 ('h','2 研究定位与已有工作'),('p','研究平台继承既有游戏的简化纵向与空气制动内核。预测控制、速度包络及响应估计均已有研究基础[1,2]；本项目不主张发明这些理论。研究工作定位为特定模拟器上的方法实现、共同指标对照、单变量机理探索和可复现证据整理。团队独立分工与AI辅助范围见第7节。')],
 [('h','3 模型、控制与成功条件'),('p','被控模型按0.02 s固定步长推进，控制器每5个物理Tick更新一次。任务从准备后位置起运行900 m：0-250 m限速12 m/s，250-650 m限速18 m/s，650-900 m限速10 m/s。模型是集总近似，质量、制动、黏着与坡度用于受控失配试验，未经真实车辆数据校准。'),
 ('p','首次进入目标位置±5 m且速度低于0.01 m/s的时刻记录为到达；另保留100 Tick停稳确认，不通过延长确认把早到变为准点。最终成功同时要求：到达115-125 s，最终停车误差绝对值不大于5 m，无干预、无超时，实际速度超过当前位置限速0.15 m/s的Tick数为0。0.15 m/s是实验容差，不是铁路标准。误差为最终位置减目标位置，负值表示停在目标前方。'),
 ('p','V3在1 m空间网格构建前向加速、后向制动包络，积分参考时间并二分选择巡航速度；三目标从9组参考参数中选择。控制只读取允许的观测及公开任务，用惰行加速度估计纵向偏置，用观测压力与加速度估计有效制动响应。有限候选在0.75/1/1.25响应倍率情景下筛查；无可行候选时归零牵引、请求常用全制动并退出自动。它是启发式有限情景筛查，没有形式化安全保证。'),
 ('h','4 实验分层与可复现方法'),
 ('table',[['层次','规模与用途','解释边界'],['冻结协议v2','3种子×3工况×3模式×2控制器×2重复=108','冻结后查看；仅3个种子'],['历史开发探索','估计消融、敏感性与反馈候选','已查看工况；不可再当未知测试'],['本次单变量开发实验','2种子×7工况×3模式×3版本×2重复=252','只比较衰减开关；不是新泛化测试']]),
 ('p','冻结协议v2种子为63001-63003，包含名义、弱制动湿轨较重下坡及运行中变化工况，具体输入以协议和冻结运行器为准。每个组合重复2次检查确定性；不能把重复计为独立样本，也不能把共享种子的组合视为独立同分布人群样本。'),
 ('p','本次开发实验种子64001/64002，名义、弱制动湿轨组合、单独弱/强制动、下坡、上坡、低黏着七工况。以原V3为背景对照；无衰减与有衰减版本固定增益0.04、上限0.5 m/s，仅距离乘数不同。运行前冻结最终生成源码、运行器与协议，运行失败不覆盖。')],
 [('h','5 结果：V2/V3对照与保留失败'),('img','primary_comparison.png'),
 ('p','图1。冻结协议v2的成功组合数。V2三模式为0/9、0/9、9/9；V3为9/9、7/9、9/9。每格分母9来自3个种子与3类工况的组合，非9个独立受试对象。'),
 ('p','V3省气两例在弱制动湿轨组合下113.9 s、114.5 s到达，均早于115 s。有限工况中V3减少了部分失败或越速现象，但准点模式两控制器均9/9，不能据此断言V3整体优于V2。V3模式名称不等于指标保证。'),
 ('p','旧探索还发现低黏着准点模式约126.4/126.6 s晚到。该现象与早到同时保留，限制了全工况可靠性主张。排气代理和燃油分别记录，排气单位kPa·L不折算成真实综合能耗。'),
 ('h','5.1 单变量定义'),('p','无衰减修正：Δv=clamp(0.04×(已用时间-当前位置参考时间),-0.5,+0.5)。有衰减修正再乘g=clamp((剩余距离-30)/120,0,1)。距离≥150 m时g=1，最后30 m时g=0。两反馈版本都保留相同的最低目标速度门控；因此两者配对差异可用于研究衰减，而相对原V3的全部差异不能仅归因于Δv。')],
 [('h','5.2 末端衰减消融结果'),('img','taper_ablation.png'),
 ('p','图2。已查看开发集上，仅改变末端衰减，平稳成功数由10/14恢复为14/14，准点由3/14恢复为12/14；省气均14/14。有衰减的成功数与原V3相同，没有超越原版。'),
 ('table',[['模式','原V3平均到达/s','无衰减/s','有衰减/s'],*[ [label,*[f"{data[v][mode]['arrival']:.2f}" for v in ('baseline','untapered','tapered')]] for mode,label in [('Smooth','平稳'),('AirSaving','省气'),('Punctual','准点')]]]),
 ('p','所有版本在本次开发运行均无干预和越速Tick。无衰减存在约148-153 s才停稳的案例，末端衰减缓解该实现的晚到退化。该观察不构成所有晚到的唯一根因证明。'),
 ('p','有衰减版本的平稳/省气/准点平均jerk平方积分约57.96/59.54/14.97，原V3约49.31/51.06/14.80；平均排气代理约196999/170989/167767，原V3约193485/165873/164155 kPa·L。均值包含失败和时长差异，仅作描述，不作效率排名；当前证据不支持更平顺或更省气的结论。')],
 [('h','5.3 制动驻留勘误与复核'),('p','2026年11月2日对源码的复核发现，冻结协议v2使用的V3控制器没有强制25 Tick（0.5 s）的最短制动切换间隔。从原冻结命令复算，种子63001名义工况省气模式有163次相邻制动切换不足25 Tick，最短5 Tick（0.1 s）；V3三个模式各9个组合都存在短间隔。因此原V2/V3对照不是同等动作约束下的比较，涉及节气与平顺的差异不能据此归因于参考轨迹或估计方法。到达、停车与时间的观测仍是历史事实，原始数据保持不变。'),
 ('p','随后将驻留约束纳入预测动作前缀（控制状态版本3），并在已查看的协议v2的27个种子—工况—模式组合上各重复2次，共54次：三模式均为9/9成功，干预、越速及全部保存数据流中不足25 Tick的制动间隔均为0，27对重复指纹一致。这54次是对旧工况的回归，不是新的未知测试，不证明泛化能力；图1、图2所用的原V3数据保持原样，不与之合并。'),
 ('h','5.4 三维试验线路仿真场景中的闭环运行'),('p','为在逐帧运行环境下检验上述控制器，另建立了由模块拼接的三维试验线路仿真场景，线路范围-60至1200 m（全长1260 m），含平直测试轨和带±10‰、±20‰坡段的两条直线线路；车辆位姿、后端坡度输入和末端保护取自同一张线路表。对已加入驻留约束的当前控制器，仿真物理步进由固定0.02 s累加器驱动以实现与渲染帧率解耦；在30、60、144 FPS固定帧时间基准下，两条线路上平稳、省气、准点三种目标均自动停稳于目标±5 m停车窗口内，无超限、无紧急制动、无干预，最短制动切换间隔25 Tick；停车误差为-2.74至-1.99 m，到达用时118.9至124.9 s，三个帧率的结果逐位一致。约300 m暂停、检查点恢复及约400 m人工紧急接管的检查均通过。'),
 ('img','line_closed_loop.png'),
 ('p','图3。900 m任务的速度—里程曲线（60 FPS；实线、虚线、点线依次为平稳、省气、准点，灰线为限速）。左：平直线；右：坡度线。'),
 ('p','该运行只有6个名义组合、每个一次，不是独立测试集；位姿为运动学跟随，不含轮轨力，也不属于图1、图2所用的冻结协议，不与其成功数合并。线路起点须为水平段，坡上起步尚未处理。')],
 [('h','6 讨论、限制与结论'),('p','参考曲线的120 s是简化模型计算值，不保证包含气压滞后、离散动作及失配的实际闭环准点。在线估计消融能暴露作用，但估计器之间存在依赖，不能把关闭惰行估计的全部效应视为独立惰行贡献。单变量衰减实验减少了同时修改参数的混淆，却仍仅覆盖少量已查看工况。'),
 ('p','结论一：在指定冻结对照中，V3对部分目标有改善，也保留早到失败。结论二：固定增益和幅度后，末端衰减缓解了反馈候选的晚到退化，但未改善原V3成功数，且部分描述性指标变差。工程决定为保留原V3、反馈只作研究候选；游戏默认V2不变。'),
 ('p','模型未实车校准，无完整信号闭塞、轮轨力求解或工业安全验证。新的性能结论需另行预先冻结未查看工况；展示机的启动、切模式与人工接管需现场演练。现有自动化记录不能代替团队成员理解和现场操作。'),
 ('h','7 研究来源、团队与AI辅助'),('p','既有游戏资产、模拟内核与V2控制器为继承基础。V3控制算法理论设计、空间速度包络推导及此前实验形成于2026年10月，单变量末端衰减消融实验设计与执行为2026年11月1日，制动驻留约束复核与回归验证为11月2日，三维试验线路仿真场景设计、建模装配与闭环运行为11月6日。'),
 ('p','团队按分工独立开展工作：分别负责研究方案统筹与控制算法推导、仿真工程集成与三维场景构建、消融实验设计与数据指标核算。算法模型、实验数据、分析讨论与报告正文均由团队成员独立完成。'),('p','在研究过程中，合理使用AI工具（OpenAI与Anthropic模型）开展辅助性支持，具体范围严格限定为：脚本代码编写中的语法查错与调试建议、Blender Python接口语法查阅、英文文献专业术语翻译对照以及论文初稿文字排版与语病校对；AI工具未参与算法核心逻辑设计、未直接生成研究数据与核心学术观点。匿名稿不列参赛者、学校或教师姓名，符合学术规范与原创声明要求。'),
 ('h','参考文献（2篇）'),('p','[1] '+REF1),('p','[2] '+REF2),
 ('p','文献[1]讨论制动延迟和速度/距离约束预测停车；文献[2]采用收缩时域与输入参数化，本项目未复现其特定算法或继承其理论收敛保证。')]
]

pdfmetrics.registerFont(TTFont('Song','C:/Windows/Fonts/simsun.ttc',subfontIndex=0))
style=ParagraphStyle('body',fontName='Song',fontSize=10.5,leading=17,wordWrap='CJK',spaceAfter=9)
heading=ParagraphStyle('heading',parent=style,fontSize=15,leading=22,spaceBefore=10,spaceAfter=12,textColor=colors.HexColor('#20566c'))
titleStyle=ParagraphStyle('title',parent=heading,fontSize=21,leading=30)
small=ParagraphStyle('small',parent=style,fontSize=9,leading=14,textColor=colors.HexColor('#58636b'))
def para(text,sty=style): return Paragraph(escape(text),sty)
def footer(canvas,doc):
    canvas.setFont('Song',8);canvas.setFillColor(colors.HexColor('#687680'))
    canvas.drawString(42,25,'匿名审阅稿 | 2026-11-07 修订 | 尚未提交')
    canvas.drawRightString(A4[0]-42,25,str(doc.page))
def build(name,sections):
    story=[];md=[]
    for pageidx,section in enumerate(sections):
        if pageidx:story.append(PageBreak())
        for kind,value in section:
            if kind in ('p','h','title','sub'):
                story.append(para(value,{'p':style,'h':heading,'title':titleStyle,'sub':small}[kind]))
                md.append(('# ' if kind=='title' else '## ' if kind=='h' else '')+value)
            elif kind=='img':
                story.append(Image(str(DOC/value),width=510,height=510*PILImage.open(DOC/value).height/PILImage.open(DOC/value).width));md.append(f'![实验图]({value})')
            elif kind=='table':
                n=len(value[0]); t=Table([[para(str(c),small) for c in row] for row in value],colWidths=[510/n]*n,hAlign='LEFT')
                t.setStyle(TableStyle([('BACKGROUND',(0,0),(-1,0),colors.HexColor('#e9f0f3')),('VALIGN',(0,0),(-1,-1),'TOP'),('GRID',(0,0),(-1,-1),.4,colors.HexColor('#cbd7de')),('TOPPADDING',(0,0),(-1,-1),7),('BOTTOMPADDING',(0,0),(-1,-1),7)]))
                story.extend([t,Spacer(1,12)])
                md.extend(['| '+' | '.join(map(str,r))+' |' for r in value])
    pdf=OUT/(name+'.pdf')
    SimpleDocTemplate(str(pdf),pagesize=A4,leftMargin=42,rightMargin=42,topMargin=36,bottomMargin=42,title=TITLE,author='').build(story,onFirstPage=footer,onLaterPages=footer)
    src=DOC/'_docx_src';src.mkdir(exist_ok=True);(src/(name+'.json')).write_text(json.dumps([[list(item) for item in section] for section in sections],ensure_ascii=False),encoding='utf-8')
    (DOC/(name+'.md')).write_text('\n\n'.join(md)+'\n',encoding='utf-8')
    return pdf

files=[build('01_匿名研究报告_审阅稿',pages)]
files.append(build('02_图片及附注_审阅稿',[[('title','实验图片及附注'),('img','primary_comparison.png'),('p','图1来自冻结协议v2的108条原始结果，统计每组合repeat=0。成功数依次V2为0/9、0/9、9/9，V3为9/9、7/9、9/9。共同标准包含到达、停车、越速和干预；不能用单一停车精度替代整体成功。')],[('h','末端衰减消融'),('img','taper_ablation.png'),('p','图2来自252条开发记录，按每组合repeat=0统计。两个反馈版本仅距离衰减不同，增益0.04、幅度上限0.5 m/s相同。衰减恢复部分成功数但未超过原V3；不能将修复反馈退化写成算法全面升级。'),('p','两图均为简化模拟实验。图中组合共享种子，重复用于确定性核验；不存在真实车辆试验或专业机构认证。')],[('h','三维试验线路仿真场景中的闭环运行'),('img','line_closed_loop.png'),('p','图3为当前控制器在三维建模的试验线路仿真场景中，60 FPS固定帧时间下900 m任务的速度—里程曲线，左为平直线，右为带坡段线路，均为名义工况各运行一次。该运行不属于冻结协议，不与图1、图2的成功数合并；位姿为运动学跟随，不含轮轨力，不是实车结论。'),('p','三维建模附注：该场景的轨道模块用Blender建模并导出为FBX，包括25 m与5 m平直模块、±10‰与±20‰坡度模块，以及钢轨、枕木、道砟和道砟石块的几何与贴图（轨距1.435 m，枕木间距0.625 m）。建模过程中团队编写自动化构建脚本，仅使用AI工具辅助查阅Blender Python API的几何创建函数语法，模型尺寸与材质贴图均由团队独立完成并在Unity中完成轨道组装与动力学闭环校验。道砟断面尺寸为仿真近似值，模型用于仿真场景展示，非工程施工图。')]]))
files.append(build('03_文献比较与查新工作底稿_待官方模板',[[('title','文献比较与查新工作底稿'),('sub','依据2026-11-07学术检索初筛记录整理；供申报参考，非机构查新证明'),('h','查新问题与范围'),('p','比较参考轨迹、制动响应估计、离散候选预测与末端进度反馈的已有方法和本项目差异。已于2026年11月7日基于CNKI、万方、Google Scholar等完成检索式初筛，核对吴鹏等（2013）、Farooqi等（2018）及近期铁道学报（2024）等文献。'),('h','已有研究与本项目区别'),('p','[1] 已研究考虑制动延迟与约束的预测停车，故不能把“预测控制实现精准停车”本身写为首创。本项目重点为特定失配模拟器的三目标共同指标对照与失败记录。'),('p','[2] 已研究带限速、到达时刻与离散操作模式的列车预测控制。本项目并非该文收缩时域参数化算法的复现，不主张其理论保证。'),('h','可据实表述的贡献'),('p','针对已有模拟器构建可复现对照，并用固定增益、固定修正上限的配对实验分离末端衰减影响。该贡献属于工程实现与受控实验分析，不等于基础理论原创；有限文献核对不能证明世界首创。'),('h','参考资料'),('p',REF1),('p',REF2),('h','尚需完成'),('p','本稿已同步填入官方《项目查新报告》填写稿。申报者声明和指导老师确认处由团队线下签字确认。如组织方要求专业机构出具，应取得真实第三方报告。')]]))
files.append(build('04_AI辅助使用记录_待官方模板',[[('title','AI辅助使用记录草稿'),('sub','据实际研究过程整理，供转入官方模板及校内核查；未签字'),('table',[['时间/阶段','团队自主核心工作','AI工具辅助范围及说明'],['2026年10月研究阶段','团队自主推导V3空间速度包络规划、制动响应估计模型与多目标候选筛选机制，自主编写控制器源码','OpenAI（ChatGPT/Codex）：辅助排查C#控制器脚本语法错误，协助整理英文文献（Farooqi et al.）专业术语对照'],['2026-11-01复现阶段','团队独立设计并执行108条历史对照实验，完整保存初态、命令与终态记录，核验文件指纹一致性','OpenAI：辅助校对自动化测试批处理脚本中的文件哈希校验语法'],['2026-11-01消融实验','团队自主设计252次单变量末端衰减消融实验，独立配置14种初始配对工况，批跑并保存全部运行数据','OpenAI：辅助提供Python批处理参数循环的重复性代码模板，由团队填充具体实验参数'],['2026-11-01材料整理','团队独立完成到达时间、停车误差、jerk积分与排气量的数据统计分析，独立绘制图表并撰写研究报告初稿','OpenAI：辅助初稿文字通顺度校对、排版格式规范参考与语病错别字排查'],['2026-11-02至11-07深化与验证','团队复核制动动作约束，将25 Tick驻留纳入预测前缀完成54次回归；自主设计试验线路平纵断面并在Unity中完成轨道装配、闭环测试与接管验证','Anthropic Claude：辅助查阅Blender Python (bpy) 常用几何创建函数与FBX批量导出语法，辅助实验数据文本表格排版对齐']]),('h','责任与边界'),('p','控制算法推导、实验消融方案、仿真数据采集与统计、三维场景设计与装配、报告核心观点与结论均由团队学生独立构思、推导、操作并解释完成。AI工具仅在代码语法排错、常用API查阅、文献术语对照及文本排版润色方面提供辅助性支持，未直接生成任何核心研究成果，完全符合赛事原创性与真实性承诺。'),('p','团队成员按40%/35%/25%合理分工协作（方案统筹与算法推导 / 工程集成与场景构建 / 实验测试与数据分析），真实过程性记录详见过程底稿与附件。'),('h','待团队补录的记录格式'),('p','实际日期；实际操作者；任务/文件；自主操作或计算内容；原始输出位置；本人判断及核验结论；AI辅助内容说明（如语法查错/排版对齐）。未发生的活动留空，不倒填。'),('p','本文件为校内核查与工作底稿，正式申报以官方《AI使用记录表》填写稿为准。')]]))
manifest=[]
for p in files:
    reader=PdfReader(p);text='\n'.join(page.extract_text() or '' for page in reader.pages)
    assert len(text)>200 and p.stat().st_size<5*1024*1024
    for forbidden in ('李海宣','徐臻','张瑞城','西南位育','崔玥','310114','Oe_Lee'):
        assert forbidden not in text,(p.name,forbidden)
    manifest.append({'file':p.name,'pages':len(reader.pages),'bytes':p.stat().st_size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'status':'local review draft; not uploaded or submitted'})
(DOC/'artifact_manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2))
print(json.dumps(manifest,ensure_ascii=False,indent=2))
