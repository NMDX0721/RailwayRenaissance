#!/usr/bin/env bash
# rebuild all comparison boards and GIFs from Library/E11/shots (run from the project root)
B=tools/SuiyueHairV2/e11/board.py; O=tools/SuiyueHairV2/e11/boards; S=Library/E11/shots; mkdir -p $O
for v in F L45 R45 Side Top Bot; do args=""; for k in A C B1 D; do for w in 0 25 50 75 85 90 95 100; do args="$args ${k}_$w=$S/n_${k}_${v}_$w.png"; done; done; python -I $B $O/${v}.jpg 8 300 $args; done
for v in Talk Face; do args=""; for k in A C B1 D Ds; do for w in 0 50 90 100; do args="$args ${k}_$w=$S/n_${k}_${v}_$w.png"; done; done; python -I $B $O/${v}.jpg 4 420 $args; done
for v in F L45; do args=""; for k in A C B1 D; do for g in gm gp; do for w in 0 50 90 100; do args="$args ${g}_${k}_${w}=$S/${g}_${k}_${v}_$w.png"; done; done; done; python -I $B $O/gaze_${v}.jpg 8 300 $args; done
for v in F L45; do args=""; for k in A C B1 D; do for f in Wide85 Wide85_B50 Wide85_B90 Wide85_B100 Smile44_B50 Smile44_B100 MouthA80_B50 MouthA80_B100; do args="$args ${k}_$f=$S/c_${k}_${v}_$f.png"; done; done; python -I $B $O/combo_${v}.jpg 8 300 $args; done
args=""; for k in C B1 D; do for w in 0 25 50 75 85 90 95 100; do args="$args ${k}_$w=$S/p_${k}_F_$w.png"; done; done; python -I $B $O/partition_F.jpg 8 300 $args
args=""; for k in A D; do for c in CO CI; do for w in 0 25 50 90 100; do args="$args ${k}_${c}_$w=$S/x_${k}_${c}_$w.png"; done; done; done; python -I $B $O/corners.jpg 5 420 $args
args=""; for k in C D Ds; do for w in 0 50 90 100; do args="$args ${k}_$w=$S/n_${k}_F_$w.png"; done; done; python -I $B $O/summary_C_D_Ds.jpg 4 480 $args
cp Library/E11/diag_modes_F.jpg Library/E11/diag_modes_L45.jpg Library/E11/diag_layers_F.jpg Library/E11/diag_layers_L45.jpg Library/E11/diag_sections.jpg $O/ 2>/dev/null
python -I - <<'PY'
from PIL import Image, ImageDraw
S="Library/E11/shots/"; O="tools/SuiyueHairV2/e11/boards/"
def gif(name, pat, n, size, ms, kinds=("A","C","B1","D")):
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
