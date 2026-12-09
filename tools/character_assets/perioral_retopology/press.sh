# usage: press.sh file.blend
B="C:/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="D:/Unity Project/RailwayRenaissance/Library/SuiyueWork"
for av in 0 0.5 1; do for t in lift stretch tuck; do
 "$B" -b --factory-startup -P pressure.py -- "$W/$1" $av $t "$W/pt_$t$av.blend" 2>&1 | grep PRESS | tr '\n' ' '
 "$B" -b --factory-startup -P p1_report.py -- "$W/pt_$t$av.blend" "$W/rb2/pt" > rb2/pt.txt 2>&1
 python -c "
import re,json;d=json.loads(re.search(r'CHECKS (\{.*\})',open('rb2/pt.txt',errors='ignore').read()).group(1));print('self',d['patch_self_intersections'],'vsrest',d['patch_vs_rest_intersections'])"
done; done
