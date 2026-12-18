#!/bin/bash
# R8-C1 / 03-A: regenerate everything from the frozen FBX. Writes only docs/for-ai/r8_c1, Assets/Experimental/OralC1 and Library/SuiyueWork/c1.
# usage (from the repository root): bash tools/character_assets/oral_c1/run_all.sh [unity]
set -e
B="${BLENDER:-C:/Program Files/Blender Foundation/Blender 5.2/blender.exe}"
U="${UNITY:-D:/Unity Hub/Editor/Unity.exe}"
T=tools/character_assets/oral_c1
W="$PWD/Library/SuiyueWork/c1"
D=docs/for-ai/r8_c1
mkdir -p "$W" "$D/data"
run() { "$B" -b --factory-startup -P "$@" 2>&1 | grep -E "^(SEC|MEAS|VIS|SWEEP|SUM|STRESS|EXPORT|INT|IF)|Error|Traceback|line " || true; }
run $T/c1_sections.py -- "$W/seg" Baseline Vestibule Full
python $T/c1_plot.py "$W/seg" $D/sections
cp "$W/seg/space_measurements.json" "$W/seg/planes.json" $D/data/
run $T/c1_visibility.py -- "$W/vis"
cp "$W/vis/visibility.json" $D/data/
run $T/c1_sweep.py -- "$W/sweep"
cp "$W/sweep/"*.json $D/data/
run $T/c1_interface.py -- $D/data
run $T/c1_internal.py -- $D/internal
run $T/c1_export.py -- Assets/Experimental/OralC1/Oral_C1_Proxies.fbx $D/data/proxy_expected_bounds.json
if [ "$1" = unity ]; then
  tasklist | grep -q "Unity.exe" && { echo "Unity is already running - not starting a second instance"; exit 3; }
  "$U" -batchmode -projectPath "$(pwd -W 2>/dev/null || pwd)" -executeMethod RailwayRenaissance.Characters.EditorTools.SuiyueC1Review.Run -quit -logFile Library/C1_review.log
  grep -E "^\[C1\] (import|bounds|camera)" Library/C1_review.log | sort -u > $D/data/unity_import_checks.txt
  grep -E "^\[C1\] (cost|done)" Library/C1_review.log > $D/data/unity_cost.txt
fi
python $T/c1_figures.py
