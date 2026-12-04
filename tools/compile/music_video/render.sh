#!/bin/bash
# Renders the music stage review export, robust against the two things that made it flaky on this machine:
#  1. a second Unity (the user's editor) holding the project -> wait until no Unity.exe;
#  2. low free RAM (Mono JIT / Media Foundation fail with out-of-memory, the editor then crashes) -> wait until >= 3 GB is free.
# Usage: render.sh <style> <startSeconds> <seconds> <outPngPrefix> <frameSeconds...>
style=$1; start=$2; secs=$3; prefix=$4; shift 4
cd "D:/Unity Project/RailwayRenaissance" || exit 1
for try in 1 2 3 4 5; do
  until [ "$(tasklist | grep -ci Unity.exe)" = "0" ]; do sleep 5; done
  until [ "$(powershell -NoProfile -c '[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024)')" -ge 3000 ]; do sleep 10; done
  MUSIC_REVIEW_SIZE=2560x1440 MUSIC_VIDEO_SOURCE=netease MUSIC_VIDEO_STYLES=$style MUSIC_VIDEO_START=$start MUSIC_VIDEO_SECONDS=$secs \
    timeout 500 "D:/Unity Hub/Editor/Unity.exe" -batchmode -projectPath "D:/Unity Project/RailwayRenaissance" -executeMethod MusicVideoExportReview.Batch -logFile tools/compile/music_video/ne.log >/dev/null 2>&1
  grep -q "MUSIC_VIDEO_OK" tools/compile/music_video/ne.log && break
  sleep 20
done
grep -q "MUSIC_VIDEO_OK" tools/compile/music_video/ne.log || { echo "render failed"; exit 2; }
for t in "$@"; do ffmpeg -y -v error -ss $t -i tools/compile/music_video/export-netease-$style.mp4 -frames:v 1 "tools/compile/folia_compare/${prefix}_t$t.png"; done
