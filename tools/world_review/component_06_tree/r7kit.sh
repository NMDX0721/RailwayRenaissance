#!/bin/bash
cd "/d/Unity Project/RailwayRenaissance"
until [ "$(tasklist | grep -ci '^unity.exe')" = "0" ]; do sleep 10; done
"/d/Unity Hub/Editor/Unity.exe" -batchmode -quit -projectPath "D:\Unity Project\RailwayRenaissance" -executeMethod RailwayRenaissance.World.EditorTools.WufengTreeR6KitBuilder.Build -logFile Library/unity_r7kit.log >/dev/null
echo "exit=$?"; grep -E "error CS|TREE_R6_KIT|Exception" Library/unity_r7kit.log | sort -u | head
