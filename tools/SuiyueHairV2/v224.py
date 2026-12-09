import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
import json,math,numpy as np
exec(open("D:/Unity Project/RailwayRenaissance/Library/HairV2/v223_polys.py").read())
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
bpy.ops.wm.open_mainfile(filepath=OUT_+"HairV2_V223.blend")
g=bpy.data.objects; body,hair,v21,cap=g["Suiyue_Body"],g["Suiyue_Hair"],g["Hair_V21"],g["CapV223"]
for o in bpy.data.objects:
    if o.type in("MESH","CURVE") and o not in (body,v21,cap): o.hide_render=True
sk,_=world_bvh(body); hv,_=world_bvh(v21)
SCV=0.14; W=800; T=Vector((0,0.03,1.575)); YAW,PIT=-90,5
d,right,up=basis(YAW)
def org(px,py): return T+d*0.6+right*((px/W-0.5)*SCV)+up*((0.5-py/W)*SCV)
def probe(px,py):
    o=org(px,py); a=sk.ray_cast(o,-d,2.0); b=hv.ray_cast(o,-d,2.0)
    ts=a[3] if a[0] is not None else None; th=b[3] if b[0] is not None else None
    return o,ts,th
# 1 slit mask: exposed pixels in ROI, connected component from seed
S=2; x0,x1,y0,y1=380,820,330,440
info={}
for py in range(y0,y1,S):
    for px in range(x0,x1,S):
        o,ts,th=probe(px,py); info[(px,py)]=(ts,th)
exp={k for k,(ts,th) in info.items() if ts is not None and (th is None or th>=ts-1e-5)}
seed=min(exp,key=lambda k:(k[0]-600)**2+(k[1]-382)**2); comp={seed}; st=[seed]
while st:
    p=st.pop()
    for dx,dy in((S,0),(-S,0),(0,S),(0,-S)):
        q=(p[0]+dx,p[1]+dy)
        if q in exp and q not in comp: comp.add(q); st.append(q)
print("SLIT seed",seed,"px",len(comp)); 
xs=[p[0] for p in comp]; ys=[p[1] for p in comp]; print("SLIT bbox",min(xs),max(xs),min(ys),max(ys))
# 2 domain: dilate by R px
R=12
dom=set(comp)
for (px,py) in comp:
    for dx in range(-R,R+1,S):
        for dy in range(-R,R+1,S):
            if dx*dx+dy*dy<=R*R: dom.add((px+dx,py+dy))
for q in dom:
    if q not in info: info[q]=probe(*q)[1:]
# 3 depth field
t={}; known={}
for q in dom:
    ts,th=info[q]
    if q in comp: continue
    if th is not None and ts is not None: known[q]=min(th+0.0015,ts-0.0008)   # slightly behind outer hair surface, hidden
    elif th is not None: known[q]=th+0.0015
fld={q:known.get(q) for q in dom}
unk=[q for q in dom if fld[q] is None]
# init unknown with mean of known, then relax
mk=np.mean(list(known.values()))
for q in unk: fld[q]=mk
for it in range(400):
    for q in unk:
        vals=[fld.get((q[0]+dx,q[1]+dy)) for dx,dy in((S,0),(-S,0),(0,S),(0,-S))]; vals=[v for v in vals if v is not None]
        fld[q]=sum(vals)/len(vals)
# 4 front surface grid (step 2 px*? use every 2nd sample => 4px)
G=2*S
pts={}; verts=[]; 
for q in sorted(dom):
    if (q[0]-x0)%G or (q[1]-y0)%G: continue
    ts=info[q][0]; tt=fld[q]
    if ts is not None: tt=min(tt,ts-0.0008)
    pts[q]=len(verts); verts.append(org(*q)-d*0+(-d)*tt)
faces=[]
for q,i in pts.items():
    a=(q[0]+G,q[1]);b=(q[0]+G,q[1]+G);c=(q[0],q[1]+G)
    if a in pts and b in pts and c in pts: faces.append((i,pts[c],pts[b],pts[a]))
me=bpy.data.meshes.new("Patch224"); me.from_pydata([tuple(v) for v in verts],[],faces); me.update()
ob=bpy.data.objects.new("Patch224",me); bpy.context.scene.collection.objects.link(ob)
bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
for _ in range(3):
    for v in bm.verts:
        nb=[e.other_vert(v) for e in v.link_edges]
        if nb: v.co=0.5*v.co+0.5*sum((n.co for n in nb),Vector())/len(nb)
if (sum((f.normal for f in bm.faces),Vector())).dot(d)<0: bmesh.ops.reverse_faces(bm,faces=bm.faces)
bm.to_mesh(me)
mod=ob.modifiers.new("s","SOLIDIFY"); mod.thickness=0.0018; mod.offset=-1
bpy.context.view_layer.objects.active=ob; bpy.ops.object.modifier_apply(modifier="s")
print("PATCH verts",len(me.vertices),"faces",len(me.polygons))
# render
def paint(o,c):
    m=bpy.data.materials.new("p"); m.diffuse_color=(*c,1); o.data.materials.clear(); o.data.materials.append(m)
paint(body,(.86,.72,.64)); ob.hide_render=False
sc=bpy.context.scene; cam=setup_render(800,800); sc.display.shading.color_type="MATERIAL"
PUR=(.30,.21,.36); 
def setv(variant,diag):
    v21.hide_render=False; cap.hide_render=(variant!="B"); ob.hide_render=(variant!="C")
    paint(v21,(.30,.21,.36)); paint(cap,(.9,.5,.1) if diag else PUR); paint(ob,(.9,.15,.15) if diag else PUR)
VIEWS={"L":(-90,5),"l45":(-45,10)}
for n,(y,p) in VIEWS.items():
    for diag in (0,1):
        for v in "ABC":
            setv(v,diag); shoot(cam,T,SCV,y,p,OUT_+f"V224_{'diag' if diag else 'pur'}_{v}_{n}.png")
# alone grey + combined
v21.hide_render=True; cap.hide_render=True; ob.hide_render=False; paint(ob,(.6,.6,.62))
for n,(y,p) in {"L":(-90,5),"l45":(-45,10),"top":(-90,60)}.items(): shoot(cam,T,0.08,y,p,OUT_+f"V224_alone_{n}.png")
# 5 stats: slit mask exposure A/B/C, outside exposure unchanged
pt=world_bvh(ob)[0]; ct=world_bvh(cap)[0]
def expo(extra):
    n=0;n_out=0
    for q in comp:
        o,ts,th=probe(*q); fh=th is not None and th<ts-1e-5
        fx=False
        if extra is not None:
            h=extra.ray_cast(o,-d,2.0); fx=h[0] is not None and h[3]<ts-1e-5
        n+= not(fh or fx)
    return n
# outside slit window: whole-view exposed count excluding D
domset=dom
def expo_out(extra):
    n=0
    for py in range(250,560,4):
        for px in range(300,800,4):
            if any(abs(px-a)<=R and abs(py-b)<=R for (a,b) in ()): pass
            o,ts,th=probe(px,py)
            if ts is None: continue
            if (px//S*S,py//S*S) in domset: continue
            fh=th is not None and th<ts-1e-5; fx=False
            if extra is not None:
                h=extra.ray_cast(o,-d,2.0); fx=h[0] is not None and h[3]<ts-1e-5
            n+= not(fh or fx)
    return n
R_={"slit_px":len(comp),"slit_exposed":{"A":expo(None),"B":expo(ct),"C":expo(pt)},"outside_exposed":{"A":expo_out(None),"B":expo_out(ct),"C":expo_out(pt)}}
# geometry safety (patch verts, world)
Mw=ob.matrix_world; prot=0;pen=0;cop=0
for v in me.vertices:
    p=Mw@v.co; loc,n,i,dd=sk.find_nearest(p,0.03)
    if loc and (p-loc).dot(n)<0.0003: pen+= (p-loc).dot(n)<0; cop+=1
    # visible protrusion: patch point nearer camera than outer hair at same pixel
    o=p-(-d)*0; 
    h=hv.ray_cast(p+d*0.2,-d,1.0)  # from camera side along view
    if h[0] is not None and (h[0]-p).dot(-d)<-0.0002: prot+=1   # hair hit lies in front of patch? count patch behind hair (hidden)
R_["geom"]=dict(verts=len(me.vertices),near_or_below_skin_lt0p3mm=cop,below_skin=pen)
# intersections patch vs hair (BVH overlap)
from mathutils.bvhtree import BVHTree
ov=pt.overlap(hv); R_["geom"]["patch_hair_intersecting_pairs"]=len(ov)
ov2=pt.overlap(sk); R_["geom"]["patch_skin_intersecting_pairs"]=len(ov2)
print("RES",json.dumps(R_)); json.dump(R_,open(OUT_+"v224_stats.json","w"),indent=1)
json.dump(dict(comp=sorted(comp),dir=list(d)),open(OUT_+"v224_mask.json","w"))
bpy.ops.wm.save_as_mainfile(filepath=OUT_+"HairV2_V224.blend")
