#!/bin/bash
# R6.1 串行链：lod/shadow → iso+clear → shots+seq（每步被别的 Unity 抢占就重试）
cd "/d/Unity Project/RailwayRenaissance"
T=tools/world_review/component_06_tree
step() { # name outdir cmd...
  name=$1; base=$2; shift 2
  for try in 1 2 3 4 5 6; do
    out="${base}_t$try"
    "$@" "$out" > "$T/$name.log" 2>&1
    if [ -f "$out/run_log.md" ] || [ -f "$out/lod_sequence.csv" ] || [ -f "$out/shots_meta.csv" ]; then echo "$name ok try=$try"; return 0; fi
    echo "$name retry $try"; sleep 60
  done
  echo "$name FAILED"
}
export R51_CAMS=tools/world_review/component_06_tree/r6_cams.txt
step r61_lod $T/r61_lod bash $T/r61lod.sh lod,shadow
R6_SHOTS=04_cab,06_forest_walk,09_canopy_shade,01_ped_rail_near step r61_iso $T/r61_iso bash $T/r6run.sh iso,clear
R6_RUN=0,2,3 R6_RATIOS=0 step r61_final $T/r61_final bash $T/r6run.sh shots,seq
echo CHAIN_DONE
