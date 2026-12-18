#!/bin/bash
# R8-L1 / 04-A one-click rerun (Blender only, no Unity). usage: bash tools/character_assets/oral_c1/run_l1.sh
set -e
BL="C:/Program Files/Blender Foundation/Blender 5.2/blender.exe"
D=tools/character_assets/oral_c1
O=docs/for-ai/r8_l1
SEG="${TMPDIR:-/tmp}/c41seg"
mkdir -p $O/data $O/figures $O/assets $O/shots
"$BL" -b --factory-startup -P $D/c41_audit.py -- $O/data
"$BL" -b --factory-startup -P $D/c41_l1.py -- $O/data
"$BL" -b --factory-startup -P $D/c41_checks.py -- $O/data
"$BL" -b --factory-startup -P $D/c41_stress.py -- $O/data
"$BL" -b --factory-startup -P $D/c41_impact.py -- $O/data
"$BL" -b --factory-startup -P $D/c41_strip.py -- $O/data
"$BL" -b --factory-startup -P $D/c41_strip2.py -- $O/data
"$BL" -b --factory-startup -P $D/c41_render.py -- $O/data
"$BL" -b --factory-startup -P $D/c41_figs_export.py -- $O/data "$SEG" $O/assets
python $D/c41_plot.py "$SEG" $O/figures
