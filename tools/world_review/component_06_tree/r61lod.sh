#!/bin/bash
# usage: r61lod.sh <modes: lod,shadow> <outdir>
cd "/d/Unity Project/RailwayRenaissance"
until [ "$(tasklist | grep -ci '^unity.exe')" = "0" ]; do sleep 10; done
export R61_MODE="$1" R61_OUT="$2"
"/d/Unity Hub/Editor/Unity.exe" -batchmode -projectPath "D:\Unity Project\RailwayRenaissance" -executeMethod RailwayRenaissance.World.EditorTools.WufengTreeR61Lod.Run -logFile Library/unity_r61.log >/dev/null
echo "exit=$?"
grep -E "error CS|WUFENG_TREE_R61|FAILED|Exception" Library/unity_r61.log | sort -u | head -20
