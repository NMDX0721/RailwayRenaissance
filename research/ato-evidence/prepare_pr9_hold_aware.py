"""Experimental version 3 dwell-aware prefix; leaves V1 replay/V2 strict policy explicit."""
from pathlib import Path
import difflib
import zipfile
ROOT=Path(__file__).resolve().parents[2]
BASE=ROOT/'scratch/pr9-fix-20261102'
SOURCE=BASE/'source'
OUT=ROOT/'docs/research/pr9_audit_20261102'
p='Assets/Scripts/Cab/Research/CabAtoControllerV3.cs'
code=(SOURCE/p).read_text(encoding='utf-8')
(OUT/'V3-strict-v2.cs.txt').write_text(code,encoding='utf-8')
code=code.replace('public int Version=2,Mode','public int Version=3,Mode')
code=code.replace('(s.Version!=1&&s.Version!=2)','(s.Version!=1&&s.Version!=2&&s.Version!=3)')
code=code.replace('s.Version==2&&','s.Version>=2&&').replace('state.Version==2&&','state.Version>=2&&')
code=code.replace('if(state.Version>=2&&brake!=state.LastBrake&&o.Tick-state.LastBrakeSwitch<25)continue;','if(state.Version==2&&brake!=state.LastBrake&&o.Tick-state.LastBrakeSwitch<25)continue;')
anchor='                bool valid=true;double nominalSpeed=0,nominalJerk=0,nominalAir=0;'
assert code.count(anchor)==1
code=code.replace(anchor,'''                // V3 policy forecasts a legal held-brake prefix instead of discarding every future switch.
                long holdTicks=state.Version==3?Math.Max(0,25-(o.Tick-state.LastBrakeSwitch)):0;
                int firstBrake=holdTicks>0?state.LastBrake:brake;
                int firstThrottle=firstBrake>1?0:throttle;
'''+anchor)
anchor='                        double old=p;p+=Clamp((brake==3?350:brake==2?430:500)-p,-7,14);'
assert code.count(anchor)==1
code=code.replace(anchor,'''                        int predictedBrake=k*10<holdTicks?state.LastBrake:brake;
                        double old=p;p+=Clamp((predictedBrake==3?350:predictedBrake==2?430:500)-p,-7,14);''')
code=code.replace('throttle>0&&c<20&&p>=470?', 'throttle>0&&(state.Version!=3||predictedBrake<=1)&&c<20&&p>=470?')
code=code.replace('if(score<best){best=score;chosenT=throttle;chosenB=brake;}','if(score<best){best=score;chosenT=firstThrottle;chosenB=firstBrake;}')
(SOURCE/p).write_text(code,encoding='utf-8')
with zipfile.ZipFile(BASE/'base.zip') as z:
    patch=''
    for path in [p,'Assets/Scripts/Cab/Research/CabAtoResearchDriver.cs']:
        original=z.read(path).decode('utf-8-sig')
        patch+=''.join(difflib.unified_diff(original.splitlines(True),(SOURCE/path).read_text(encoding='utf-8').splitlines(True),fromfile='a/'+path,tofile='b/'+path))
    checkpoint='Assets/Scripts/Cab/Research/CabAtoResearchDriver.cs'
    (OUT/'PR9-checkpoint-only.patch').write_text(''.join(difflib.unified_diff(z.read(checkpoint).decode('utf-8-sig').splitlines(True),(SOURCE/checkpoint).read_text(encoding='utf-8').splitlines(True),fromfile='a/'+checkpoint,tofile='b/'+checkpoint)),encoding='utf-8')
    doc='docs/for-ai/ATO_V3_CONTROL.md'
    originalDoc=z.read(doc).decode('utf-8-sig')
    revisedDoc=originalDoc+'''

## PR9 后续修复：驻留前缀预测与检查点（2026-11-02）

以上缺口描述适用于冻结的状态版本1，旧归档及旧运行数据保持原样，不因修复改写。新构造的控制器使用状态版本3，保存LastBrakeSwitch；普通制动切换必须间隔至少25物理Tick。预测候选先执行尚未满足的当前制动驻留前缀，再预测候选动作；驻留期实际输出仍保持当前制动，不能用第二轮软过滤偷偷放宽约束。干预全制动与已到达保持仍独立处理，统计必须区分。

状态版本1恢复后仍按原策略重放，仅服务历史兼容，不能把它标为符合新驻留约束；实验过的状态版本2保留硬过滤语义。旧协议请从原冻结压缩包复跑，不对修改后的活动源码套用旧哈希。版本3需要单独冻结新源码和协议。

Engage先在局部变量中完整创建三个候选控制器，全部成功后再更新活动字段，失败时不留下半创建状态。Restore允许非活动、无V3而有旧V2路线的历史检查点；活动或存在V3数据时仍要求完整V3路线与状态，拒绝发生在物理状态恢复之前。

隔离副本的头部测试覆盖首次未启用、首次移动建轨迹失败、旧半创建存档、损坏活动存档及重启失败不覆盖现有控制器。已查看协议v2初态回归54次，三模式各9/9成功，普通短驻留、干预和越速均为0，27对重复一致；这是回归，不是新未知测试或Unity验收。交付证据见docs/research/pr9_audit_20261102/README.md。采用前仍须Unity Play检查、帧率及真实3D场景验收。
'''
    (SOURCE/doc).write_text(revisedDoc,encoding='utf-8')
    patch+=''.join(difflib.unified_diff(originalDoc.splitlines(True),revisedDoc.splitlines(True),fromfile='a/'+doc,tofile='b/'+doc))
(OUT/'PR9-hold-aware-candidate.patch').write_text(patch,encoding='utf-8')
print('Prepared hold-aware candidate; not applied to checkout')
