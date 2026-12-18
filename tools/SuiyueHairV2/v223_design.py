import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from v223_common import *
import numpy as np
body,hair,v21,capold,capw,capn=load()
SC=0.24; N=1000; T=Vector((0,0.03,1.575))
POLY={"L":[(398,500),(470,492),(560,494),(650,498),(730,504),(772,520),(772,572),(735,584),(690,588),(630,592),(600,597),(540,600),(490,603),(445,590),(415,560),(398,530)],
      "R":[(242,436),(300,446),(380,466),(460,486),(540,502),(595,515),(596,560),(585,590),(540,596),(500,602),(440,604),(380,598),(320,592),(262,584),(244,540)]}
YAW={"L":-90,"R":90}
def chaikin(P,k=3):
    P=[np.array(p,float) for p in P]
    for _ in range(k):
        Q=[]
        for i in range(len(P)):
            a,b=P[i],P[(i+1)%len(P)]; Q+= [0.75*a+0.25*b,0.25*a+0.75*b]
        P=Q
    return np.array(P)
def pip(pt,poly):
    x,y=pt; c=False; n=len(poly)
    for i in range(n):
        x1,y1=poly[i]; x2,y2=poly[(i+1)%n]
        if (y1>y)!=(y2>y) and x<(x2-x1)*(y-y1)/(y2-y1+1e-12)+x1: c=not c
    return c
def basis(yaw):
    r=math.radians(yaw); p_=math.radians(5); d=Vector((math.sin(r)*math.cos(p_),-math.cos(r)*math.cos(p_),math.sin(p_)))
    q=(-d).to_track_quat('-Z','Y'); return d,q@Vector((1,0,0)),q@Vector((0,1,0))
Bw=body.matrix_world; D=json.load(open(OUT_+"v223_field.json")); ex=set(D["exposed"]); earm=set(D["earm"])
bm=bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table()
for v in bm.verts: v.co=Bw@v.co
head=[v for v in bm.verts if v.co.z>1.49 and abs(v.co.x)<0.125 and -0.13<v.co.y<0.16]
C=Vector((0,0.017,1.60))
red=set(); yellow=set(); curves={}
for s in "LR":
    d,right,up=basis(YAW[s]); poly=chaikin(POLY[s],3); cen=poly.mean(0); polyY=cen+(poly-cen)*1.18
    for v in head:
        if (v.co-C).dot(d)<0.02: continue          # near side only
        nrm=(v.co-C).normalized()*0.5+Vector(v.normal)*0.5
        if nrm.dot(d)<0.15: continue
        rel=v.co-T; px=(rel.dot(right)/SC+0.5)*N; py=(0.5-rel.dot(up)/SC)*N
        if v.index in earm: continue
        if pip((px,py),poly): red.add(v.index)
        elif pip((px,py),polyY): yellow.add(v.index)
    # hairline curve: smoothed polygon projected to skin along view dir (visible skin), top edge is hidden under locks
    sk_t,_=world_bvh(body); pts=[]
    for (px,py) in poly[::2]:
        o=T+d*0.6+right*((px/N-0.5)*SC)+up*((0.5-py/N)*SC); h=sk_t.ray_cast(o,-d,2.0)
        if h[0] is not None: pts.append(h[0]+h[1]*0.0008)
    curves[s]=[list(p) for p in pts]
json.dump(dict(red=sorted(red),yellow=sorted(yellow),curves=curves),open(OUT_+"v223_design.json","w"))
print("DESIGN red",len(red),"yellow",len(yellow))
# materials per polygon
cols={"skin":(.86,.72,.64,1),"green":(.25,.75,.3,1),"yellow":(.95,.8,.1,1),"red":(.88,.15,.15,1),"grey":(.62,.62,.64,1)}
body.data.materials.clear(); mats={}
for n,c in cols.items():
    m=bpy.data.materials.new(n); m.diffuse_color=c; body.data.materials.append(m); mats[n]=len(body.data.materials)-1
def zone(i):
    if i in red: return "red"
    if i in yellow: return "yellow"
    if i in ex: return "green"
    return "grey" if any(i==h.index for h in []) else "grey"
hidx={h.index for h in head}
def zone2(i):
    if i not in hidx: return "skin"
    return zone(i)
for pl in body.data.polygons:
    zs=[zone2(i) for i in pl.vertices]; pl.material_index=mats[max(set(zs),key=zs.count)]
# hairline curve objects (editable NURBS/poly, thin bevel)
for s,pts in curves.items():
    cu=bpy.data.curves.new(f"Hairline_{s}",'CURVE'); cu.dimensions='3D'; sp=cu.splines.new('POLY'); sp.points.add(len(pts)-1)
    for p,q in zip(sp.points,pts): p.co=(q[0],q[1],q[2],1)
    sp.use_cyclic_u=True; cu.bevel_depth=0.0007; ob=bpy.data.objects.new(f"Hairline_{s}",cu); bpy.context.scene.collection.objects.link(ob)
    m=bpy.data.materials.new("hl"); m.diffuse_color=(1,1,1,1); ob.data.materials.append(m)
sc=bpy.context.scene; cam=setup_render(900,900); sc.display.shading.color_type="MATERIAL"; v21.hide_render=True
for n,(y,p) in {"L":(-90,5),"R":(90,5),"l45":(-45,10),"r45":(45,10)}.items(): shoot(cam,T,0.24,y,p,OUT_+f"V223_design_{n}.png")
bpy.ops.wm.save_as_mainfile(filepath=OUT_+"HairV2_V223_design.blend")
