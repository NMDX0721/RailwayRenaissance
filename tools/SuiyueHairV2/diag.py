import bpy,bmesh,numpy as np,json
from mathutils import Vector
from mathutils.bvhtree import BVHTree
def skin_bvh(skin):
    dg=bpy.context.evaluated_depsgraph_get(); m=skin.evaluated_get(dg).to_mesh(); m.transform(skin.matrix_world)
    b=bmesh.new(); b.from_mesh(m); bmesh.ops.triangulate(b,faces=b.faces[:]); t=BVHTree.FromBMesh(b); b.free(); return t
def diagnose(obj,skin=None,label=""):
    me=obj.data; bm=bmesh.new(); bm.from_mesh(me); M=obj.matrix_world
    for v in bm.verts: v.co=M@v.co
    bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); bm.edges.ensure_lookup_table()
    R=dict(label=label,verts=len(bm.verts),tris=sum(len(f.verts)-2 for f in bm.faces),faces=len(bm.faces))
    # duplicates by position (0.05mm)
    P=np.array([v.co[:] for v in bm.verts]); key=np.round(P/0.00005).astype(np.int64)
    _,cnt=np.unique(key,axis=0,return_counts=True); R["duplicate_verts"]=int((cnt-1).sum())
    # islands
    seen=np.zeros(len(bm.verts),bool); isl=[]
    for v in bm.verts:
        if seen[v.index]: continue
        st=[v]; seen[v.index]=True; n=0
        while st:
            a=st.pop(); n+=1
            for e in a.link_edges:
                b=e.other_vert(a)
                if not seen[b.index]: seen[b.index]=True; st.append(b)
        isl.append(n)
    isl.sort(reverse=True); R["islands"]=len(isl); R["island_sizes_small"]=[i for i in isl[1:30]]
    # degenerate
    deg=[f.index for f in bm.faces if f.calc_area()<1e-9]; R["degenerate_faces"]=len(deg)
    # non-manifold
    R["boundary_edges"]=sum(1 for e in bm.edges if e.is_boundary); R["multi_face_edges"]=sum(1 for e in bm.edges if len(e.link_faces)>2); R["loose_edges"]=sum(1 for e in bm.edges if not e.link_faces)
    # winding inconsistency: for manifold edge, loops should be opposite direction
    incons=0
    for e in bm.edges:
        if len(e.link_faces)==2:
            l0,l1=e.link_loops[0],e.link_loops[1]
            if l0.vert==l1.vert: incons+=1
    R["winding_inconsistent_edges"]=incons
    # boundary loops (holes): group boundary edges by connectivity
    be=[e for e in bm.edges if e.is_boundary]; vis=set(); loops=[]
    vmap={}
    for e in be:
        for v in e.verts: vmap.setdefault(v.index,[]).append(e)
    for e in be:
        if e.index in vis: continue
        st=[e]; vis.add(e.index); L=0; pts=[]
        while st:
            a=st.pop(); L+=a.calc_length(); pts.append((a.verts[0].co+a.verts[1].co)/2)
            for v in a.verts:
                for b in vmap[v.index]:
                    if b.index not in vis: vis.add(b.index); st.append(b)
        c=sum(pts,Vector())/len(pts); loops.append((L,len(pts),c))
    loops.sort(key=lambda x:-x[0]); R["boundary_loops"]=len(loops)
    R["small_hole_loops(<=24 edges)"]=sum(1 for l in loops if l[1]<=24)
    R["boundary_loop_top"]=[dict(len_mm=round(l[0]*1000,1),edges=l[1],at=[round(x,3) for x in l[2]]) for l in loops[:12]]
    # self-intersections (skip faces sharing a vertex)
    bmesh.ops.triangulate(bm,faces=bm.faces[:]); bm.faces.ensure_lookup_table()
    tree=BVHTree.FromBMesh(bm); ov=tree.overlap(tree); locs=[]
    fv=[set(v.index for v in f.verts) for f in bm.faces]
    for a,b in ov:
        if a<b and not (fv[a]&fv[b]): locs.append(a)
    R["self_intersecting_pairs"]=len(locs)
    if locs:
        cs=np.array([bm.faces[i].calc_center_median()[:] for i in locs]); R["self_int_bbox"]=[cs.min(0).round(3).tolist(),cs.max(0).round(3).tolist()]
        R["self_int_zones"]=zones(cs)
    # skin penetration
    if skin is not None:
        sk=skin_bvh(skin); pen=[]
        for v in bm.verts:
            loc,n,i,d=sk.find_nearest(v.co,0.05)
            if loc and (v.co-loc).dot(n)<-0.0003: pen.append(v.co[:])
        R["skin_penetrating_verts"]=len(pen)
        if pen: R["skin_pen_zones"]=zones(np.array(pen))
    # exposed scalp: raycast from skin verts (head) outward and see no hair hit
    bm.free(); return R,loops
def zones(c):
    z={}
    for p in c:
        side="L" if p[0]>0.02 else ("R" if p[0]<-0.02 else "C"); fb="front" if p[1]<-0.03 else ("back" if p[1]>0.06 else "mid"); h="top" if p[2]>1.66 else ("upper" if p[2]>1.58 else "low")
        k=f"{h}-{fb}-{side}"; z[k]=z.get(k,0)+1
    return dict(sorted(z.items(),key=lambda x:-x[1])[:10])
