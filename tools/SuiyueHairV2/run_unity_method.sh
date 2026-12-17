#!/bin/bash
# usage: B3_run2.sh Class Method  (waits for Unity to be free; never kills anything)
C=$1; M=$2; cd "D:/Unity Project/RailwayRenaissance"
for t in $(seq 1 40); do
  while tasklist | grep -qi "^Unity.exe"; do sleep 8; done
  "D:/Unity Hub/Editor/Unity.exe" -batchmode -projectPath "D:/Unity Project/RailwayRenaissance" -executeMethod RailwayRenaissance.Characters.EditorTools.$C.$M -logFile Library/B3_$C.log >/dev/null 2>&1
  if grep -q "Exiting without the bug reporter" Library/B3_$C.log && ! grep -q "\[B3\]" Library/B3_$C.log; then echo "locked/failed, retry $t"; sleep 15; else echo done; break; fi
done
