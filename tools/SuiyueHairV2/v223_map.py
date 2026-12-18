import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from v223_common import *
import os
TR=float(os.environ.get("TR","0.50")); TY=float(os.environ.get("TY","0.33"))
body,hair,v21,capold,capw,capn=load()
D=json.load(open(OUT_+"v223_field.json")); Fs={int(k):v for k,v in D["Fs"].items()}; ex=set(D["exposed"]); earm=set(D["earm"]); wide=set(D["wide"])
# colour skin polygons by vertex-majority zone: skin material slots (grey/green/yellow/red/outside)
cols={"grey":(.62,.62,.64,1),"green":(.25,.75,.3,1),"yellow":(.95,.8,.1,1),"red":(.88,.15,.15,1),"skin":(.86,.72,.64,1)}
body.data.materials.clear()
mats={}
for n,c in cols.items():
    m=bpy.data.materials.new(n); m.diffuse_color=c; body.data.materials.append(m); mats[n]=len(body.data.materials)-1
def zone(i):
    if i not in Fs: return "skin"
    if i not in ex: return "grey"
    if i in earm or i not in wide: return "green"
    f=Fs[i]; return "red" if f>=TR else ("yellow" if f>=TY else "green")
for pl in body.data.polygons:
    zs=[zone(i) for i in pl.vertices]; 
    # polygon index maps to body.data vertex index == head vertex index (same ordering)
    c=max(set(zs),key=zs.count); pl.material_index=mats[c]
stats={}
for i in Fs: 
    if i in ex: stats[zone(i)]=stats.get(zone(i),0)+1
print("ZONECOUNT",stats)
json.dump(stats,open(OUT_+"v223_zonecount.json","w"))
sc=bpy.context.scene; cam=setup_render(900,900); sc.display.shading.color_type="MATERIAL"
v21.hide_render=True
T=Vector((0,0.017,1.60))
for n,(y,p) in {"L":(-90,8),"R":(90,8),"l45":(-45,15),"r45":(45,15),"back":(180,12),"top":(0,80)}.items(): shoot(cam,T,0.26,y,p,OUT_+f"V223_zone_{n}.png")
