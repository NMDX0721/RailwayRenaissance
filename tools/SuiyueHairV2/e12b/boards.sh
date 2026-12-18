#!/usr/bin/env bash
# boards and GIFs from Library/E12B/shots (run from the project root). A = no eye movement, B = 1 deg, C = 2 deg.
B=tools/SuiyueHairV2/e11/board.py; O=tools/SuiyueHairV2/e12b/boards; S=Library/E12B/shots; mkdir -p $O
for v in F L45 R45; do
  for pre in w:closing o:opening; do p=${pre%:*}; n=${pre#*:}; args=""
    for k in A B C; do for w in 50 75 85 90 95; do args="$args ${k}_$w=$S/${p}_${k}_${v}_$w.png"; done; done
    python -I $B $O/${v}_${n}.jpg 5 420 $args; done
done
args=""; for k in A B C; do args="$args ${k}_100=$S/w_${k}_F_100.png"; done; for k in A B C; do args="$args ${k}_100_L45=$S/w_${k}_L45_100.png"; done; python -I $B $O/closed_100.jpg 3 420 $args
python -I - <<'PY'
from PIL import Image, ImageDraw
S="Library/E12B/shots/"; O="tools/SuiyueHairV2/e12b/boards/"
def sheet(kinds, pat, i, size):
    f=Image.new("RGB",(size[0]*len(kinds),size[1]))
    for j,k in enumerate(kinds):
        f.paste(Image.open(S+pat.format(k=k,i=i)).convert("RGB").resize(size,Image.LANCZOS),(j*size[0],0)); d=ImageDraw.Draw(f); d.rectangle((j*size[0],0,j*size[0]+60,14),fill=(0,0,0)); d.text((j*size[0]+4,2),{"A":"A 0deg","B":"B 1deg","C":"C 2deg"}[k],fill=(255,255,0))
    return f
def gif(name, pat, n, size, ms):
    frames=[sheet("ABC",pat,i,size) for i in range(n)]; dur=[ms]*n; dur[0]=700
    frames[0].save(O+name, save_all=True, append_images=frames[1:], duration=dur, loop=0, optimize=True)
for v,sz in (("F",(360,360)),("L45",(360,360)),("Face",(480,480)),("Talk",(640,360))): gif(f"blink_normal_{v}.gif","an_{k}_"+v+"_{i:02d}.png",9,sz,20)
for v,sz in (("F",(360,360)),("L45",(360,360)),("Face",(480,480))): gif(f"blink_slow_{v}.gif","as_{k}_"+v+"_{i:02d}.png",34,sz,100)
PY
