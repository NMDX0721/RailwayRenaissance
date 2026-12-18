#!/bin/bash
# Rebuild the frozen dentition (suiyue_dentition_frozen_v1) from archived inputs only. Never writes into Assets/.
# usage: bash rebuild.sh <empty output dir outside Assets and Library>     env BLENDER overrides the Blender 5.2 path
set -e
T="$(cd "$(dirname "$0")" && pwd -W 2>/dev/null || pwd)"
B="${BLENDER:-C:/Program Files/Blender Foundation/Blender 5.2/blender.exe}"
[ -n "$1" ] || { echo "usage: rebuild.sh <outdir>"; exit 2; }
mkdir -p "$1"; W="$(cd "$1" && pwd -W 2>/dev/null || pwd)"
case "$W" in */Assets|*/Assets/*|*/Library|*/Library/*) echo "refusing to write into $W"; exit 2;; esac
run() { "$B" -b --factory-startup -P "$@" 2>&1 | grep -E "T1 tris|RUNTIME|BAKED|FAIL|VALIDATION|EXP|Error|Trace|line " || true; }
run "$T/t1_build_master.py" -- "$W/teeth_master.blend"
run "$T/t1_runtime.py" -- "$T/input/r8A3.blend" "$W/teeth_master.blend" "$W/runtime.blend"
python "$T/t1_tex.py" "$W/tex" > /dev/null
run "$T/t1_bake.py" -- "$W/runtime.blend" "$W/tex"
python "$T/t1_finalize_tex.py" "$W/tex"
run "$T/t1_validate.py" -- "$W/runtime.blend"
run "$T/t1_export.py" -- "$W/runtime.blend" "$W/Suiyue_R8_T1.fbx"
ls -l "$W/Suiyue_R8_T1.fbx"
