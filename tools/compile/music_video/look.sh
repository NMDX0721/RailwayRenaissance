#!/bin/bash
# Still frames from the resident render server (see MusicVideoExportReview.Serve): no Unity start-up, no encoding.
# Usage: look.sh <style> <startSeconds> <outPngPrefix> <sec...>      -> tools/compile/folia_compare/<prefix>_t<sec>.png (the times count from startSeconds)
# Start the server once (it keeps the project open, so the editor cannot open it meanwhile):  bash tools/compile/music_video/serve.sh start   (stop: serve.sh stop)
style=$1; start=$2; prefix=$3; shift 3
dir="D:/Unity Project/RailwayRenaissance/tools/compile/music_video/server"
for i in $(seq 1 90); do [ -f "$dir/state.txt" ] && break; sleep 2; done
until grep -qE "^(ready|done|fail)$" "$dir/state.txt" 2>/dev/null; do sleep 2; done
stills=$(IFS=,; echo "$*")
rm -f "$dir/state.txt"
printf 'MUSIC_VIDEO_SOURCE=netease\nMUSIC_VIDEO_STYLES=%s\nMUSIC_VIDEO_START=%s\nMUSIC_VIDEO_SECONDS=%s\nMUSIC_VIDEO_STILLS=%s\nMUSIC_VIDEO_PREFIX=%s\nMUSIC_VIDEO_WIDTH=%s\n' "$style" "$start" "$(( ${@: -1} + 2 ))" "$stills" "$prefix" "${LOOK_WIDTH:-1280}" > "$dir/job.txt.tmp"
mv "$dir/job.txt.tmp" "$dir/job.txt"
for i in $(seq 1 400); do
  st=$(cat "$dir/state.txt" 2>/dev/null)
  case "$st" in done) echo "ok"; exit 0;; fail) echo "render failed (see server/server.log)"; exit 2;; esac
  sleep 2
done
echo "timeout"; exit 3
