#!/bin/bash
cd "D:/Unity Project/RailwayRenaissance"
m="$1"; l="$2"; shift 2
for i in $(seq 1 60); do if ! tasklist 2>/dev/null | grep -qi "^Unity.exe"; then break; fi; sleep 10; done
("D:/Unity Hub/Editor/Unity.exe" -batchmode -projectPath "D:/Unity Project/RailwayRenaissance" -executeMethod "$m" -logFile "Library/$l" "$@" > /dev/null 2>&1 &)
sleep 30
for i in $(seq 1 55); do if ! tasklist 2>/dev/null | grep -qi "^Unity.exe"; then break; fi; sleep 10; done
