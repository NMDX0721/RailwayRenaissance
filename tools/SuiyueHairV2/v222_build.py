import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import os
CAPY=float(os.environ.get("CAPY","0.0"))
from e221_common import *
import json,math
from mathutils.kdtree import KDTree
body,hair,v21,cap_old=open_assets()
C=Vector((0,0.017,1.60))
sk_t,sk_b=world_bvh(body); hv_t,hv_b=world_bvh(v21)
# ---- head skin verts (world)
Bw=body.matrix_world
bm=bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
for v in bm.verts: v.co=Bw@v.co
for v in bm.verts: pass
def sph(p):
    d=p-C; return math.degrees(math.atan2(d.x,-d.y)),math.degrees(math.atan2(d.z,math.hypot(d.x,d.y)))
# ---- ear vertices: protruding skin lateral to the head surface (|x|>0.088 band) -> bbox report
from earlib import get_ear
ear=get_ear(body)
print('EAR n',len(ear),[round(min(p[i] for p in ear),3) for i in range(3)],[round(max(p[i] for p in ear),3) for i in range(3)])
earkd=KDTree(len(ear))
for i,v in enumerate(ear): earkd.insert(v,i)
earkd.balance()
def ear_dist(p): return earkd.find(p)[2]
head=[v for v in bm.verts if v.co.z>1.47 and abs(v.co.x)<0.125 and -0.13<v.co.y<0.16]
# ---- exposure from side/back/top directions (front cone excluded)
dirs=[]
for az in range(0,360,20):
    for el in (-15,5,25,45,65):
        a=math.radians(az); e=math.radians(el); d=Vector((math.sin(a)*math.cos(e),-math.cos(a)*math.cos(e),math.sin(e)))
        if d.y<-0.55: continue   # front cone excluded (face keeps original design)
        dirs.append(d)
print("DIRS",len(dirs))
exposed=set()
for v in head:
    n=(v.co-C).normalized()*0.5+Vector(v.normal)*0.5; n.normalize()
    for d in dirs:
        if n.dot(d)<0.3: continue
        o=v.co+n*0.0008
        if hv_t.ray_cast(o,d,1.0)[0] is None and sk_t.ray_cast(o,d,1.0)[0] is None: exposed.add(v.index); break
print("EXPOSED",len(exposed))
# ---- region rules
def old_region(p):
    if not(abs(p.x)<0.125 and -0.13<p.y<0.16 and p.z>1.5): return False
    ph,th=sph(p)
    if th<10: return False
    if abs(ph)<62 and th<58: return False
    if abs(p.x)>0.082 and th<14 and -0.035<p.y<0.07: return False
    return True
def new_zone(p):
    return abs(p.x)>0.04 and CAPY<p.y<0.115 and 1.535<p.z<1.66 and ear_dist(p)>0.007
old=[v for v in head if old_region(v.co)]
newexp={v.index for v in head if v.index in exposed and new_zone(v.co)}
# morphological closing + majority filter inside the allowed zone (fills enclosed holes, smooths ragged borders)
idx={v.index:v for v in bm.verts}; headset={h.index for h in head}
Z={i for i in headset if new_zone(idx[i].co)}
def nbrs(i): return [e.other_vert(idx[i]).index for e in idx[i].link_edges]
def dil(S,k):
    S=set(S)
    for _ in range(k):
        S|={j for i in S for j in nbrs(i) if j in Z}
    return S
def ero(S,k):
    S=set(S)
    for _ in range(k):
        S={i for i in S if all((j in S) or (j not in Z) for j in nbrs(i))}
    return S
cur=ero(dil(newexp,12),9)&Z
for _ in range(2):
    cur={i for i in Z if sum(1 for j in nbrs(i) if j in cur)*2>=len(nbrs(i)) and (i in cur or any(j in cur for j in nbrs(i)))}
keep={v.index for v in old}|cur
print("OLD",len(old),"NEWEXP",len(newexp),"DILATED",len(cur),"UNION",len(keep))
json.dump(dict(ear_n=len(ear),dirs=len(dirs),exposed=len(exposed),old=len(old),new_exposed=len(newexp),new_dilated=len(cur)),open(OUT+"v222_build.json","w"))
def build(name,TMAX,TMIN=0.0006):
    b=bm.copy(); b.verts.ensure_lookup_table(); b.faces.ensure_lookup_table()
    for f in list(b.faces):
        if not all(v.index in keep for v in f.verts): b.faces.remove(f)
    for v in list(b.verts):
        if not v.link_faces: b.verts.remove(v)
    b.verts.ensure_lookup_table()
    # drop tiny components (<40 verts) but keep all larger independent patches
    seen=set(); comps=[]
    for v in b.verts:
        if v.index in seen: continue
        st=[v]; seen.add(v.index); L=[v]
        while st:
            a=st.pop()
            for e in a.link_edges:
                w=e.other_vert(a)
                if w.index not in seen: seen.add(w.index); st.append(w); L.append(w)
        comps.append(L)
    for L in comps:
        if len(L)<40: bmesh.ops.delete(b,geom=L,context='VERTS')
    b.verts.ensure_lookup_table()
    bd={v.index:0 for v in b.verts if v.is_boundary}; fr=[v for v in b.verts if v.is_boundary]
    while fr:
        nx=[]
        for v in fr:
            for e in v.link_edges:
                w=e.other_vert(v)
                if w.index not in bd: bd[w.index]=bd[v.index]+1; nx.append(w)
        fr=nx
    # adaptive per-vertex offset: taper at boundary, limited so the cap stays below the first outer-hair surface above the skin
    base={v.index:v.co.copy() for v in b.verts}; nrm={}; tl={}
    for v in b.verts:
        n=(v.co-C).normalized()*0.5+v.normal*0.5; n.normalize(); nrm[v.index]=n
        t=TMIN+(TMAX-TMIN)*min(1,bd.get(v.index,9)/8.0)
        h=hv_t.ray_cast(v.co+n*0.0002,n,t+0.002)
        if h[0] is not None: t=min(t,max(0.0005,h[3]-0.0004))
        tl[v.index]=t
    for it in range(3):
        nt={}
        for v in b.verts:
            if v.is_boundary: nt[v.index]=tl[v.index]; continue
            nb=[tl[e.other_vert(v).index] for e in v.link_edges]; nt[v.index]=min(tl[v.index],0.5*tl[v.index]+0.5*sum(nb)/len(nb))
        tl=nt
    for v in b.verts: v.co=base[v.index]+nrm[v.index]*tl[v.index]
    # enforce >=0.5mm above skin
    for v in b.verts:
        loc,nn,ii,dd=sk_t.find_nearest(v.co,0.02)
        if loc:
            sgn=(v.co-loc).dot(nn)
            if sgn<0.0005: v.co=v.co+nn*(0.0006-sgn)
    bmesh.ops.recalc_face_normals(b,faces=b.faces)
    o=bpy.data.objects.new(name,bpy.data.meshes.new(name)); b.to_mesh(o.data); bpy.context.scene.collection.objects.link(o); b.free()
    uvl=hair.data.uv_layers.active; kd=KDTree(len(hair.data.vertices))
    for v in hair.data.vertices: kd.insert(hair.matrix_world@v.co,v.index)
    kd.balance(); vu={}
    for lp in hair.data.loops: vu.setdefault(lp.vertex_index,uvl.data[lp.index].uv.copy())
    cu=o.data.uv_layers.new(name=uvl.name)
    for lp in o.data.loops:
        i=kd.find(o.data.vertices[lp.vertex_index].co)[1]; cu.data[lp.index].uv=vu.get(i,(0.5,0.5))
    o.data.materials.append(hair.data.materials[0])
    vg=o.vertex_groups.new(name="mixamorig:Head"); vg.add(list(range(len(o.data.vertices))),1.0,'REPLACE')
    return o
for nm,t in (("HairCap_V222_t28",0.0028),("HairCap_V222_t60",0.0060)):
    o=build(nm,t); print("BUILT",nm,len(o.data.vertices),sum(len(p.vertices)-2 for p in o.data.polygons))
bpy.ops.wm.save_as_mainfile(filepath=OUT+"HairV2_V222.blend")
