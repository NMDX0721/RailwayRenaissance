#!/usr/bin/env bash
# comparison boards and GIFs from Library/E12/shots (run from the project root). Rows: E11 (E1.1 Ds baseline), A, B, C.
B=tools/SuiyueHairV2/e11/board.py; O=tools/SuiyueHairV2/e12/boards; S=Library/E12/shots; mkdir -p $O
for v in F L45 R45 Side Face Talk; do args=""; for k in E11 A B C; do for w in 0 50 75 90 100; do args="$args ${k}_$w=$S/n_${k}_${v}_$w.png"; done; done; python -I $B $O/${v}.jpg 5 420 $args; done
for v in F L45 Side CO; do args=""; for k in E11 A B C; do for w in 0 50 75 90 100; do args="$args ${k}_$w=$S/nh_${k}_${v}_$w.png"; done; done; python -I $B $O/nohair_${v}.jpg 5 420 $args; done
for v in F Side; do args=""; for k in E11 B; do for w in 0 50 75 90 100; do args="$args ${k}_$w=$S/nhp_${k}_${v}_$w.png"; done; done; python -I $B $O/nohair_partition_${v}.jpg 5 360 $args; done
args=""; for k in E11 A B C; do for c in Wide85_B50 Wide85_B100 Smile44_B100 MouthA80_B100; do args="$args ${k}_$c=$S/c_${k}_$c.png"; done; done; python -I $B $O/combo_F.jpg 4 360 $args
python -I - <<'PY'
from PIL import Image, ImageDraw
S="Library/E12/shots/"; O="tools/SuiyueHairV2/e12/boards/"
def gif(name, pat, n, size, ms, kinds=("E11","A","B","C")):
    frames=[]
    for i in range(n):
        f=Image.new("RGB",(size[0]*len(kinds),size[1]))
        for j,k in enumerate(kinds):
            f.paste(Image.open(S+pat.format(k=k,i=i)).convert("RGB").resize(size,Image.LANCZOS),(j*size[0],0)); d=ImageDraw.Draw(f); d.rectangle((j*size[0],0,j*size[0]+30,14),fill=(0,0,0)); d.text((j*size[0]+4,2),k,fill=(255,255,0))
        frames.append(f)
    dur=[ms]*n; dur[0]=600
    frames[0].save(O+name, save_all=True, append_images=frames[1:], duration=dur, loop=0, optimize=True)
gif("blink_normal_F.gif","an_{k}_F_{i:02d}.png",10,(360,360),17)
gif("blink_normal_Talk.gif","an_{k}_Talk_{i:02d}.png",10,(480,270),17)
gif("blink_slow_F.gif","as_{k}_F_{i:02d}.png",33,(360,360),90)
gif("blink_slow_L45.gif","as_{k}_L45_{i:02d}.png",33,(360,360),90)
PY
