import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
import json,math,numpy as np
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
bpy.ops.wm.open_mainfile(filepath=OUT_+"HairV2_V223.blend")
g=bpy.data.objects; body,hair,v21=g["Suiyue_Body"],g["Suiyue_Hair"],g["Hair_V21"]
caps={"wide":g["CapWide"],"narrow":g["CapNarrow"],"new":g["CapV223"]}
for o in bpy.data.objects:
    if o.type in("MESH","CURVE") and o not in (body,v21,*caps.values()) and not o.name.startswith("Hairline"): o.hide_render=True
hair.hide_render=True; 
def paint(o,c):
    m=bpy.data.materials.new("p"); m.diffuse_color=(*c,1); o.data.materials.clear(); o.data.materials.append(m)
paint(body,(.86,.72,.64)); paint(v21,(.30,.21,.36)); cols={"wide":(.2,.4,.9),"narrow":(.9,.6,.1),"new":(.9,.15,.15)}
for k,o in caps.items(): paint(o,cols[k])
for o in bpy.data.objects:
    if o.name.startswith("Hairline"): o.hide_render=True
sc=bpy.context.scene; cam=setup_render(800,800); sc.display.shading.color_type="MATERIAL"
T=Vector((0,0.03,1.575))
VIEWS={"L":(-90,5),"R":(90,5),"l45":(-45,10),"r45":(45,10)}
def vis(sel,cap_on):
    v21.hide_render=False
    for k,o in caps.items(): o.hide_render=(k not in sel)
    body.hide_render=False
for n,(y,p) in VIEWS.items():
    for tag,sel in (("orig",[]),("narrow",["narrow"]),("wide",["wide"]),("new",["new"])):
        vis(sel,0); shoot(cam,T,0.14,y,p,OUT_+f"V223_cmp_{tag}_{n}.png")
    v21.hide_render=True
    for k,o in caps.items(): o.hide_render=(k!="new")
    shoot(cam,T,0.24,y,p,OUT_+f"V223_capalone_{n}.png")
# art-zone stats: red polygon pixels, ray exposure in each variant
SC=0.24;N=1000
exec(open(OUT_+"v223_polys.py").read())
sk,_=world_bvh(body); hv,_=world_bvh(v21); cts={k:world_bvh(o)[0] for k,o in caps.items()}
Rr={}
for s,yaw in (("L",-90),("R",90)):
    d,right,up=basis(yaw); poly=POLYS[s]; xs=[p[0] for p in poly]; ys=[p[1] for p in poly]; cnt={}
    tot=0
    for py in range(int(min(ys)),int(max(ys)),4):
        for px in range(int(min(xs)),int(max(xs)),4):
            if not pip((px,py),poly): continue
            o=T+d*0.6+right*((px/N-0.5)*SC)+up*((0.5-py/N)*SC); hs=sk.ray_cast(o,-d,2.0)
            if hs[0] is None: continue
            tot+=1; hh=hv.ray_cast(o,-d,2.0); fv=hh[0] is not None and hh[3]<hs[3]-1e-5
            cnt["orig"]=cnt.get("orig",0)+(not fv)
            for k,ct in cts.items():
                hc=ct.ray_cast(o,-d,2.0); fc=hc[0] is not None and hc[3]<hs[3]-1e-5
                cnt[k]=cnt.get(k,0)+(not(fv or fc))
    Rr[s]=dict(red_zone_px=tot,exposed_px=cnt,exposed_pct={k:round(100*v/max(tot,1),1) for k,v in cnt.items()})
print("ART",json.dumps(Rr)); json.dump(Rr,open(OUT_+"v223_artstats.json","w"),indent=1)
