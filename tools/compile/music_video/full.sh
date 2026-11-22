#!/bin/bash
# A whole song as one mp4 from the resident render server (see serve.sh). The Unity batch starts, renders, and is stopped at the end.
# Usage: full.sh <style> [width=1920] [seconds=277]  ->  tools/compile/music_video/export-netease-<style>.mp4  (the file the server reports in server.log as MUSIC_VIDEO_OK)
style=$1; width=${2:-1920}; secs=${3:-277}
dir="D:/Unity Project/RailwayRenaissance/tools/compile/music_video/server"
bash "D:/Unity Project/RailwayRenaissance/tools/compile/music_video/serve.sh" start
for i in $(seq 1 90); do [ -f "$dir/state.txt" ] && break; sleep 2; done
until grep -qE "^(ready|done|fail)$" "$dir/state.txt" 2>/dev/null; do sleep 2; done
rm -f "$dir/state.txt"
printf 'MUSIC_VIDEO_SOURCE=netease\nMUSIC_VIDEO_STYLES=%s\nMUSIC_VIDEO_START=0\nMUSIC_VIDEO_SECONDS=%s\nMUSIC_VIDEO_WIDTH=%s\n' "$style" "$secs" "$width" > "$dir/job.txt.tmp"
mv "$dir/job.txt.tmp" "$dir/job.txt"
for i in $(seq 1 1500); do
  st=$(cat "$dir/state.txt" 2>/dev/null)
  case "$st" in done) echo "ok"; break;; fail) echo "render failed (see server/server.log)"; break;; esac
  sleep 2
done
grep -a "MUSIC_VIDEO_OK" "$dir/server.log" | tail -1
bash "D:/Unity Project/RailwayRenaissance/tools/compile/music_video/serve.sh" stop
