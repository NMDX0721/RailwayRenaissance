# usage: try.sh  (env vars set by caller)  -> builds t3.blend, prints per-weight self/vsrest + flips + stretch
B="C:/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="D:/Unity Project/RailwayRenaissance/Library/SuiyueWork"
"$B" -b --factory-startup -P r8_A.py -- "$W/p1md.blend" "$W/r8B2f.blend" "$W/t3.blend" 2>&1 | grep -E "Error|Trace|line"
res=""; for w in 0.5 1; do "$B" -b --factory-startup -P bake.py -- "$W/t3.blend" Mouth_A $w "$W/t3b.blend" >/dev/null 2>&1; "$B" -b --factory-startup -P p1_report.py -- "$W/t3b.blend" "$W/rb2/t3" > rb2/t3.txt 2>&1; res="$res $(python -c "
import re,json;d=json.loads(re.search(r'CHECKS (\{.*\})',open('rb2/t3.txt',errors='ignore').read()).group(1));print(d['patch_self_intersections'],d['patch_vs_rest_intersections'],end='')")"; done
echo "TRY self,vsrest .5/1:$res"
"$B" -b --factory-startup -P flipW.py -- "$W/t3.blend" 1 2>&1 | grep "FLIPW 1"
"$B" -b --factory-startup -P stretchA.py -- "$W/t3.blend" Mouth_A 2>&1 | grep -E "STR new max|STR   new" | head -4
