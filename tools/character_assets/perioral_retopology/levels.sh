# usage: levels.sh file.blend tag
B="C:/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="D:/Unity Project/RailwayRenaissance/Library/SuiyueWork"; f=$1; t=$2
for w in 0 0.25 0.5 0.75 1; do
 "$B" -b --factory-startup -P bake.py -- "$W/$f" Mouth_A $w "$W/lv_$t.blend" >/dev/null 2>&1
 "$B" -b --factory-startup -P p1_report.py -- "$W/lv_$t.blend" "$W/rb2/lv_$t" > "$W/rb2/lv_$t.txt" 2>&1
 python - <<PY
import re,json
from collections import Counter
d=json.loads(re.search(r"CHECKS (\{.*\})",open("$W/rb2/lv_$t.txt",errors="ignore").read()).group(1))
reg=Counter(x["region"] for x in d["details"] if x["kind"]=="patch_vs_rest")
print("LV $t w=$w self",d["patch_self_intersections"],"vs_rest",d["patch_vs_rest_intersections"],dict(reg),"nonman",d["nonmanifold_edges"],"teeth_vis_cams",d["teeth_visible_total_cams_gt0"])
PY
 "$B" -b --factory-startup -P flipW.py -- "$W/$f" $w 2>&1 | grep FLIPW
 "$B" -b --factory-startup -P stretchA.py -- "$W/$f" Mouth_A $w 2>&1 | grep "STR new max"
done
