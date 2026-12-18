#!/bin/bash
# usage: r7run.sh <modes> <outdir> [camsfile]   env: R7_PLACE=<overrides.csv>（应用位置调整）, R6_RUN, R6_SHOTS
cd "/d/Unity Project/RailwayRenaissance"
until [ "$(tasklist | grep -ci '^unity.exe')" = "0" ]; do sleep 10; done
export R51_MODE="$1" R51_OUT="$2"
[ -n "$3" ] && export R51_CAMS="$3"
"/d/Unity Hub/Editor/Unity.exe" -batchmode -projectPath "D:\Unity Project\RailwayRenaissance" -executeMethod RailwayRenaissance.World.EditorTools.WufengTreePlacement.Run -logFile Library/unity_r7.log >/dev/null
echo "exit=$?"
grep -E "error CS|WUFENG_TREE_R51|R7_PLACE|R7_VERIFY|R7_RT|R7_GATHER|R6_CLEAR|Exception|FAILED" Library/unity_r7.log | sort -u | head -20
