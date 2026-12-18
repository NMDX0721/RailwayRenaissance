#!/bin/bash
cd "/d/Unity Project/RailwayRenaissance"
T=tools/world_review/component_06_tree
export R51_CAMS=$T/r6_cams.txt
step() { name=$1; base=$2; shift 2
  for try in 1 2 3 4 5 6; do out="${base}_t$try"; "$@" "$out" > "$T/$name.log" 2>&1
    if [ -f "$out/run_log.md" ] || [ -f "$out/lod_sequence.csv" ]; then echo "$name ok $out"; return 0; fi
    echo "$name retry $try"; sleep 60; done; echo "$name FAILED"; }
"C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" --background --python-exit-code 1 --python tools/world_assets/build_wufeng_camphor_r6.py > Library/blender_r61.log 2>&1; echo blender=$?
step r61_lod7 $T/r61_lod7 bash $T/r61lod.sh lod,shadow
R6_SHOTS=04_cab,06_forest_walk,09_canopy_shade,01_ped_rail_near step r61_iso4 $T/r61_iso4 bash $T/r6run.sh iso,clear
R6_RUN=0,2,3 R6_RATIOS=0 step r61_final3 $T/r61_final3 bash $T/r6run.sh shots,seq
echo CHAIN6_DONE
