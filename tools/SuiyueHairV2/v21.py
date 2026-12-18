import sys,json; sys.path.insert(0,'.')
from common import *; from diag import diagnose
import numpy as np
from mathutils.bvhtree import BVHTree
OUT="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
body,hair=load()
for o in bpy.data.objects:
    if o.type=="MESH" and o not in (body,hair): o.hide_render=True
src=hair; M=src.matrix_world
v21=src.copy(); v21.data=src.data.copy(); v21.name="Hair_V21"; bpy.context.scene.collection.objects.link(v21)
LOG={}
bm=bmesh.new(); bm.from_mesh(v21.data)
# --- 1 duplicates
n0=len(bm.verts); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=0.00005); LOG["dedupe_removed"]=n0-len(bm.verts)
# --- 2 islands
bm.verts.ensure_lookup_table(); seen=set(); isl=[]
for v in bm.verts:
    if v.index in seen: continue
    st=[v]; seen.add(v.index); L=[v]
    while st:
        a=st.pop()
        for e in a.link_edges:
            b=e.other_vert(a)
            if b.index not in seen: seen.add(b.index); st.append(b); L.append(b)
    isl.append(L)
isl.sort(key=len,reverse=True); info=[]
for L in isl[1:]:
    c=sum((M@v.co for v in L),Vector())/len(L); info.append(dict(verts=len(L),at=[round(x,3) for x in c],bbox_mm=[round(x*1000,1) for x in (max(v.co.x for v in L)-min(v.co.x for v in L),max(v.co.y for v in L)-min(v.co.y for v in L),max(v.co.z for v in L)-min(v.co.z for v in L))]))
LOG["small_islands"]=info
# --- 3 holes: fill all boundary loops except the big root rim
bm.edges.ensure_lookup_table(); be=[e for e in bm.edges if e.is_boundary]
vmap={}
for e in be:
    for v in e.verts: vmap.setdefault(v.index,[]).append(e)
vis=set(); groups=[]
for e in be:
    if e.index in vis: continue
    st=[e]; vis.add(e.index); g=[e]
    while st:
        a=st.pop()
        for v in a.verts:
            for b in vmap[v.index]:
                if b.index not in vis: vis.add(b.index); st.append(b); g.append(b)
    groups.append(g)
groups.sort(key=len,reverse=True); filled=[]; keep=[]
for g in groups:
    if len(g)>100: keep.append(len(g)); continue
    c=sum((M@(e.verts[0].co+e.verts[1].co)/2 for e in g),Vector())/len(g)
    r=bmesh.ops.holes_fill(bm,edges=g,sides=len(g)+2)
    newf=r["faces"]; nv={v for f in newf for v in f.verts}; bv={v for e in g for v in e.verts}
    # relax only new interior verts (none for fan fill) -> subdivide patch then relax
    if newf:
        sub=bmesh.ops.subdivide_edges(bm,edges=list({e for f in newf for e in f.edges if not e.is_boundary}),cuts=1,use_grid_fill=True)
        pv={v for f in sub["geom_inner"] if isinstance(f,bmesh.types.BMVert) for v in [f]}
        for it in range(8):
            for v in pv:
                if v.link_edges: v.co=v.co.lerp(sum((e.other_vert(v).co for e in v.link_edges),Vector())/len(v.link_edges),0.5)
    filled.append(dict(edges=len(g),at=[round(x,3) for x in c]))
LOG["holes_filled"]=filled; LOG["self_intersection_policy"]="reported only; layered clumps are design overlap, no push-apart applied"; LOG["boundary_loops_kept"]=keep
bmesh.ops.dissolve_degenerate(bm,dist=0.00002,edges=bm.edges[:])
bm.faces.ensure_lookup_table()
bad=[f for f in bm.faces if f.calc_area()<1e-9]; bmesh.ops.delete(bm,geom=bad,context='FACES_ONLY') if bad else None
bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
bm.to_mesh(v21.data); bm.free()
# --- 4 local self-intersection separation outside the layered tail (z>1.50 only)
def selfint(o):
    b=bmesh.new(); b.from_mesh(o.data); b.verts.ensure_lookup_table(); b.faces.ensure_lookup_table()
    bmesh.ops.triangulate(b,faces=b.faces[:]); b.faces.ensure_lookup_table(); t=BVHTree.FromBMesh(b); ov=t.overlap(t); fv=[set(v.index for v in f.verts) for f in b.faces]
    P=[(a,c) for a,c in ov if a<c and not (fv[a]&fv[c])]; return b,P
for it in range(0):
    b,P=selfint(v21); mv={}
    for a,c in P:
        ca=(M@b.faces[a].calc_center_median()); 
        if ca.z<1.50: continue
        for f,sgn in ((a,1),(c,-1)):
            for v in b.faces[f].verts: mv.setdefault(v.index,Vector()); mv[v.index]+=v.normal*0.0004
    for i,d in mv.items(): b.verts[i].co+=d
    LOG[f"sep_iter{it}_pairs_upper"]=len(mv)
    b.to_mesh(v21.data); b.free()
    if not mv: break
# --- reports
body_=body
R0,_=diagnose(hair,body,"original"); R1,_=diagnose(v21,body,"V2.1 repaired")
json.dump(dict(log=LOG,before=R0,after=R1),open(OUT+"v21_report.json","w"),indent=1)
print("V21LOG",json.dumps(LOG)[:1500])
for k in ("verts","tris","boundary_edges","boundary_loops","small_hole_loops(<=24 edges)","self_intersecting_pairs","degenerate_faces","winding_inconsistent_edges","islands","skin_penetrating_verts"): print("CMPK",k,R0.get(k),"->",R1.get(k))
bpy.ops.wm.save_as_mainfile(filepath=OUT+"HairV2_V21.blend")
