#!/bin/bash
# R8-C1.1 / 03-A.1 one-click rerun (Blender only; no Unity). usage: bash tools/character_assets/oral_c1/run_c11.sh
set -e
BL="C:/Program Files/Blender Foundation/Blender 5.2/blender.exe"
D=tools/character_assets/oral_c1
O=docs/for-ai/r8_c1_1
SEG="${TMPDIR:-/tmp}/c11seg"
mkdir -p $O/data $O/figures $O/proxies
"$BL" -b --factory-startup -P $D/c11_ring.py -- $O/data
"$BL" -b --factory-startup -P $D/c11_a3zone.py -- $O/data
"$BL" -b --factory-startup -P $D/c11_run.py -- $O/data
"$BL" -b --factory-startup -P $D/c11_zones.py -- $O/data
"$BL" -b --factory-startup -P $D/c11_rear.py -- $O/data
"$BL" -b --factory-startup -P $D/c11_figs_export.py -- "$SEG" $O/proxies
python $D/c11_figs_plot.py "$SEG" $O/figures $O/data
