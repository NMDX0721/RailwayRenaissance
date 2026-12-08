#!/bin/bash
# usage: r6run.sh <mode:shots,seq> <outdir> <camsfile>   环境变量 R6_RUN（默认 0,2,3）、R6_RATIOS=1
cd "/d/Unity Project/RailwayRenaissance"
until [ "$(tasklist | grep -ci '^unity.exe')" = "0" ]; do sleep 10; done
export R51_MODE="$1" R51_OUT="$2"
[ -n "$3" ] && export R51_CAMS="$3"
"/d/Unity Hub/Editor/Unity.exe" -batchmode -projectPath "D:\Unity Project\RailwayRenaissance" -executeMethod RailwayRenaissance.World.EditorTools.WufengTreeR6Corridor.Run -logFile Library/unity_r6.log >/dev/null
echo "exit=$?"
grep -E "error CS|WUFENG_TREE_R51|shader error|Shader error|FAILED|Exception|R6_DIAG" Library/unity_r6.log | sort -u | head -20
