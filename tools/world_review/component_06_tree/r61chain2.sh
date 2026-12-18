#!/bin/bash
cd "/d/Unity Project/RailwayRenaissance"
T=tools/world_review/component_06_tree
for try in 1 2 3 4 5 6; do
  out="$T/r61_lod2_t$try"
  bash $T/r61lod.sh lod,shadow "$out" > $T/r61_lod2.log 2>&1
  if [ -f "$out/lod_sequence.csv" ]; then echo "lod2 ok $out"; break; fi
  echo retry $try; sleep 60
done
