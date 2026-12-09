import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
from earlib import get_ear
import json,math,random
from mathutils.kdtree import KDTree
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
bpy.ops.wm.open_mainfile(filepath=OUT_+"wide/HairV2_V222.blend")
g=bpy.data.objects; body,hair,v21,capold=g["Suiyue_Body"],g["Suiyue_Hair"],g["Hair_V21"],g["HairCap_V22"]
capw=g["HairCap_V222_t28"]; capw.name="CapWide"; g["HairCap_V222_t60"].hide_render=True
with bpy.data.libraries.load(OUT_+"narrow/HairV2_V222.blend") as (src,dst): dst.objects=["HairCap_V222_t28"]
capn=dst.objects[0]; capn.name="CapNarrow"; bpy.context.scene.collection.objects.link(capn)
C=Vector((0,0.017,1.60))
sk_t,_=world_bvh(body); hv_t,_=world_bvh(v21)
Bw=body.matrix_world; bm=bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table()
for v in bm.verts: v.co=Bw@v.co
head=[v for v in bm.verts if v.co.z>1.49 and abs(v.co.x)<0.125 and -0.13<v.co.y<0.16]
hidx={v.index for v in head}
ear=get_ear(body); ekd=KDTree(len(ear)); [ekd.insert(p,i) for i,p in enumerate(ear)]; ekd.balance()
# 1 visibility from outside (as before)
dirs=[]
for az in range(0,360,10):
    for el in range(-20,80,10):
        a=math.radians(az); e=math.radians(el); d=Vector((math.sin(a)*math.cos(e),-math.cos(a)*math.cos(e),math.sin(e)))
        if d.y<-0.55: continue
        dirs.append(d)
exposed=set()
for v in head:
    n=(v.co-C).normalized()*0.5+Vector(v.normal)*0.5; n.normalize()
    for d in dirs:
        if n.dot(d)<0.15: continue
        o=v.co+n*0.0008
        if hv_t.ray_cast(o,d,1.0)[0] is None and sk_t.ray_cast(o,d,1.0)[0] is None: exposed.add(v.index); break
# 2 hair enclosure field: cosine-weighted hemisphere rays vs hair only, length 45 mm
random.seed(7); NR=48; LEN=0.11
def hemi(n,k):
    t=n.cross(Vector((0,0,1)) if abs(n.z)<0.9 else Vector((1,0,0))).normalized(); b=n.cross(t)
    out=[]
    for i in range(k):
        u1=(i+0.5)/k; u2=(i*0.618034)%1.0; r=math.sqrt(u1); ph=2*math.pi*u2
        out.append(t*(r*math.cos(ph))+b*(r*math.sin(ph))+n*math.sqrt(1-u1))
    return out
F={}
for v in head:
    n=(v.co-C).normalized()*0.5+Vector(v.normal)*0.5; n.normalize(); o=v.co+n*0.0008; hit=0
    for d in hemi(n,NR):
        if hv_t.ray_cast(o,d,LEN)[0] is not None: hit+=1
    F[v.index]=hit/NR
# 3 smooth the field over the surface (head graph)
Fs=dict(F)
for it in range(8):
    new={}
    for i in Fs:
        nb=[e.other_vert(bm.verts[i]).index for e in bm.verts[i].link_edges if e.other_vert(bm.verts[i]).index in Fs]
        new[i]=0.5*Fs[i]+0.5*(sum(Fs[j] for j in nb)/len(nb)) if nb else Fs[i]
    Fs=new
earm={i for i in hidx if ekd.find(bm.verts[i].co)[2]<0.007}
# max candidate = wide cap footprint
ckd=KDTree(len(capw.data.vertices)); [ckd.insert(capw.matrix_world@v.co,i) for i,v in enumerate(capw.data.vertices)]; ckd.balance()
wide={i for i in hidx if ckd.find(bm.verts[i].co)[2]<0.007}
json.dump(dict(F=F,Fs=Fs,exposed=sorted(exposed),earm=sorted(earm),wide=sorted(wide)),open(OUT_+"v223_field.json","w"))
import numpy as np
vals=np.array([Fs[i] for i in Fs if i in exposed]); print("FIELD exposed verts",len(vals),"pcts",np.percentile(vals,[10,25,50,75,90]).round(2))
