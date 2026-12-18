import sys,json; sys.path.insert(0,'.')
from common import *; from diag import diagnose
import numpy as np
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
OUT="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
bpy.ops.wm.open_mainfile(filepath=OUT+"HairV2_V21.blend")
body=bpy.data.objects["Suiyue_Body"]; hair=bpy.data.objects["Suiyue_Hair"]; v21=bpy.data.objects["Hair_V21"]
Bw=body.matrix_world; C=Vector((0,0.017,1.60))
bm=bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
for v in bm.verts: v.co=Bw@v.co
def sph(p):
    d=p-C; ph=math.degrees(math.atan2(d.x,-d.y)); th=math.degrees(math.atan2(d.z,math.hypot(d.x,d.y))); return ph,th
def inreg(p):
    if not(abs(p.x)<0.125 and -0.13<p.y<0.16 and p.z>1.5): return False
    ph,th=sph(p)
    if th<10: return False
    if abs(ph)<62 and th<58: return False      # face / forehead zone keeps the original hairline
    if abs(p.x)>0.082 and th<14 and -0.035<p.y<0.07: return False   # ear + margin
    return True
keepv={v.index for v in bm.verts if inreg(v.co)}
for f in list(bm.faces):
    if not all(v.index in keepv for v in f.verts): bm.faces.remove(f)
for v in list(bm.verts):
    if not v.link_faces: bm.verts.remove(v)
bm.verts.ensure_lookup_table()
# largest connected component only
seen=set(); comps=[]
for v in bm.verts:
    if v.index in seen: continue
    st=[v]; seen.add(v.index); L=[v]
    while st:
        a=st.pop()
        for e in a.link_edges:
            b=e.other_vert(a)
            if b.index not in seen: seen.add(b.index); st.append(b); L.append(b)
    comps.append(L)
comps.sort(key=len,reverse=True)
for L in comps[1:]: bmesh.ops.delete(bm,geom=L,context='VERTS')
bm.verts.ensure_lookup_table()
# distance-from-boundary (hops)
bd={v.index:0 for v in bm.verts if v.is_boundary}; fr=[v for v in bm.verts if v.is_boundary]
while fr:
    nx=[]
    for v in fr:
        for e in v.link_edges:
            w=e.other_vert(v)
            if w.index not in bd: bd[w.index]=bd[v.index]+1; nx.append(w)
    fr=nx
T_MAX=0.0028; T_MIN=0.0006
for v in bm.verts:
    t=T_MIN+(T_MAX-T_MIN)*min(1,bd.get(v.index,9)/8.0)
    n=(v.co-C).normalized()*0.5+v.normal*0.5; n.normalize(); v.co=v.co+n*t
for it in range(3):
    new={}
    for v in bm.verts:
        if v.is_boundary: continue
        new[v]=v.co.lerp(sum((e.other_vert(v).co for e in v.link_edges),Vector())/len(v.link_edges),0.3)
    for v,p in new.items(): v.co=p
bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
cap=bpy.data.objects.new("HairCap_V22",bpy.data.meshes.new("HairCap_V22")); bm.to_mesh(cap.data); bpy.context.scene.collection.objects.link(cap)
# UV: take nearest hair vertex UV (matches hair colour); materials same as hair
uvl=hair.data.uv_layers.active; kd=KDTree(len(hair.data.vertices))
for v in hair.data.vertices: kd.insert(hair.matrix_world@v.co,v.index)
kd.balance(); vu={}
for lp in hair.data.loops: vu.setdefault(lp.vertex_index,uvl.data[lp.index].uv.copy())
cu=cap.data.uv_layers.new(name=uvl.name)
for lp in cap.data.loops:
    i=kd.find(cap.data.vertices[lp.vertex_index].co)[1]; cu.data[lp.index].uv=vu.get(i,(0.5,0.5))
cap.data.materials.append(hair.data.materials[0])
# skin weights: head bone only
vg=cap.vertex_groups.new(name="mixamorig:Head"); vg.add(list(range(len(cap.data.vertices))),1.0,'REPLACE')
# diagnostics
from diag import skin_bvh
sk=skin_bvh(body); pen=0; gap=[]
for v in cap.data.vertices:
    loc,n,i,d=sk.find_nearest(cap.matrix_world@v.co,0.02)
    if loc:
        s=((cap.matrix_world@v.co)-loc).dot(n); gap.append(s)
        if s<-0.0001: pen+=1
gap=np.array(gap)
R=dict(verts=len(cap.data.vertices),tris=sum(len(p.vertices)-2 for p in cap.data.polygons),skin_penetrating=pen,gap_min_mm=float(gap.min()*1000),gap_max_mm=float(gap.max()*1000))
Rc,_=diagnose(cap,body,"cap"); R["diag"]=Rc
json.dump(R,open(OUT+"v22_report.json","w"),indent=1); print("V22",json.dumps({k:v for k,v in R.items() if k!="diag"}))
bpy.ops.wm.save_as_mainfile(filepath=OUT+"HairV2_V22.blend")
