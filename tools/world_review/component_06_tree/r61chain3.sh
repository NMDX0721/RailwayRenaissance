#!/bin/bash
cd "/d/Unity Project/RailwayRenaissance"
T=tools/world_review/component_06_tree
export R51_CAMS=$T/r6_cams.txt
step() { name=$1; base=$2; shift 2
  for try in 1 2 3 4 5 6; do out="${base}_t$try"; "$@" "$out" > "$T/$name.log" 2>&1
    if [ -f "$out/run_log.md" ] || [ -f "$out/lod_sequence.csv" ]; then echo "$name ok $out"; return 0; fi
    echo "$name retry $try"; sleep 60; done; echo "$name FAILED"; }
step r61_lod5 $T/r61_lod5 bash $T/r61lod.sh lod,shadow
echo CHAIN3_DONE
