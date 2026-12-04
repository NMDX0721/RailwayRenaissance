#!/bin/bash
# The resident Unity render server for look.sh. start | stop | status
dir="D:/Unity Project/RailwayRenaissance/tools/compile/music_video/server"
cd "D:/Unity Project/RailwayRenaissance" || exit 1
case "$1" in
  start)
    until [ "$(tasklist | grep -ci Unity.exe)" = "0" ]; do echo "another Unity is open (the editor?) - close it first"; sleep 5; done
    mkdir -p "$dir"; rm -f "$dir/state.txt" "$dir/stop.txt" "$dir/job.txt"
    MUSIC_REVIEW_SIZE=2560x1440 nohup "D:/Unity Hub/Editor/Unity.exe" -batchmode -projectPath "D:/Unity Project/RailwayRenaissance" -executeMethod MusicVideoExportReview.Serve -logFile "$dir/server.log" >/dev/null 2>&1 &
    echo started ;;
  stop) touch "$dir/stop.txt"; echo "stop requested" ;;
  status) cat "$dir/state.txt" 2>/dev/null || echo "not running" ;;
esac
