#!/bin/bash
# usage: r51run.sh <mode> <outdir> [camsfile]   (评审启动脚本，等 Unity.exe 空后再启动)
cd "/d/Unity Project/RailwayRenaissance"
until [ "$(tasklist | grep -ci '^unity.exe')" = "0" ]; do sleep 10; done
export R51_MODE="$1" R51_OUT="$2"
[ -n "$3" ] && export R51_CAMS="$3"
"/d/Unity Hub/Editor/Unity.exe" -batchmode -projectPath "D:\Unity Project\RailwayRenaissance" -executeMethod RailwayRenaissance.World.EditorTools.WufengTreeR51Corridor.Run -logFile Library/unity_r51.log >/dev/null
echo "exit=$?"
grep -E "error CS|WUFENG_TREE_R51|shader error|Shader error|FAILED|Exception" Library/unity_r51.log | sort -u | head -20
