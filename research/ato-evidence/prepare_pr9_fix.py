"""Prepare a reviewable patch against PR9 commit 31f5e84, without changing checkout."""
import difflib
from pathlib import Path
import zipfile
ROOT=Path(__file__).resolve().parents[2]
BASE=ROOT/'scratch/pr9-fix-20261102'
SOURCE=BASE/'source'
OUT=ROOT/'docs/research/pr9_audit_20261102'
OUT.mkdir(exist_ok=True)
paths=['Assets/Scripts/Cab/Research/CabAtoControllerV3.cs','Assets/Scripts/Cab/Research/CabAtoResearchDriver.cs']
with zipfile.ZipFile(BASE/'base.zip') as z:original={p:z.read(p).decode('utf-8-sig') for p in paths}
p=paths[0];code=original[p]
code=code.replace('public int Version=1,Mode','public int Version=2,Mode')
code=code.replace('LastThrottleSwitch=-1000;','LastThrottleSwitch=-1000,LastBrakeSwitch=-1000;')
code=code.replace('s.Version!=1||','(s.Version!=1&&s.Version!=2)||')
code=code.replace('s.LastThrottleSwitch< -1000||','s.LastThrottleSwitch< -1000||(s.Version==2&&(s.LastBrakeSwitch< -1000||(s.LastTick>=0&&s.LastBrakeSwitch>s.LastTick)))||')
anchor='        AtoCommand Exit(long tick,string reason)'
helper='''        // Version 1 checkpoints retain their historical replay policy. New runs use strict brake dwell.
        AtoCommand Command(int throttle,int brake,long tick,string reason)
        {
            if(state.Version==2&&brake!=state.LastBrake){state.LastBrakeSwitch=tick;state.LastBrake=brake;}
            return new AtoCommand(throttle,brake,reason);
        }
'''
code=code.replace(anchor,helper+anchor)
code=code.replace('state.LastThrottle=0;state.LastBrake=3;return new AtoCommand(0,3,tick>=0?reason:"invalid tick");','state.LastThrottle=0;if(state.Version==1)state.LastBrake=3;return Command(0,3,tick,tick>=0?reason:"invalid tick");')
code=code.replace('            state.LastBrake=acceptedBrake;','            if(state.Version==2&&state.LastBrake!=acceptedBrake)state.LastBrakeSwitch=o.Tick;\n            state.LastBrake=acceptedBrake;')
code=code.replace('state.LastThrottle=0;state.LastBrake=3;return new AtoCommand(0,3,"停车窗内停稳");','state.LastThrottle=0;if(state.Version==1)state.LastBrake=3;return Command(0,3,o.Tick,"停车窗内停稳");')
anchor='                if(throttle>state.LastThrottle&&o.Tick-state.LastThrottleSwitch<25)continue;'
assert code.count(anchor)==1
code=code.replace(anchor,anchor+'\n                if(state.Version==2&&brake!=state.LastBrake&&o.Tick-state.LastBrakeSwitch<25)continue;')
code=code.replace('return new AtoCommand(chosenT,chosenB,"轨迹跟踪：','return Command(chosenT,chosenB,o.Tick,"轨迹跟踪：')
(SOURCE/p).write_text(code,encoding='utf-8')
p=paths[1];code=original[p]
code=code.replace('(adapter.Active||!string.IsNullOrEmpty(pack.v3)||!string.IsNullOrEmpty(pack.route))','(adapter.Active||!string.IsNullOrEmpty(pack.v3))')
start=code.index('            routeController=(UseRouteController||UseV3)?')
end=code.index('            lastControl=-1;hadCommand=false;',start)
code=code[:start]+'''            CabAtoControllerV2 nextRoute;
            CabAtoControllerV3 nextV3;
            CabAtoController nextLegacy;
            try
            {
                nextRoute=(UseRouteController||UseV3)?new CabAtoControllerV2(AtoRouteTask.Standard(s.PositionM),s.Tick,Objective,AdaptiveV2):null;
                nextV3=UseV3?new CabAtoControllerV3(AtoRouteTask.Standard(s.PositionM),s.Tick,Objective,s.SpeedMps):null;
                nextLegacy=new CabAtoController(Method,s.PositionM+RelativeTargetMeters,TargetSpeedMps,180,SwitchPenalty,MinimumBrakeTicks);
            }
            catch(ArgumentException e){Status="无法建立轨迹："+e.Message;return false;}
            catch(InvalidOperationException e){Status="无法建立轨迹："+e.Message;return false;}
            routeController=nextRoute;v3Controller=nextV3;controller=nextLegacy;
'''+code[end:]
(SOURCE/p).write_text(code,encoding='utf-8')
patch=''
for p in paths:
    patch+=''.join(difflib.unified_diff(original[p].splitlines(True),(SOURCE/p).read_text(encoding='utf-8').splitlines(True),fromfile='a/'+p,tofile='b/'+p))
(OUT/'PR9-strict-dwell-and-checkpoint.patch').write_text(patch,encoding='utf-8')
print('Prepared patch against 31f5e84; no checkout files changed')
