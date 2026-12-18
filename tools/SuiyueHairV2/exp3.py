import sys,json; sys.path.insert(0,'.')
from common import *
import numpy as np
from mathutils.bvhtree import BVHTree
TILTSIGN=float(sys.argv[-1]) if sys.argv[-1] in("1","-1") else 1.0
OUT="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
body,hair=load()
for o in bpy.data.objects:
    if o.type=="MESH" and o is not body and o is not hair: o.hide_render=True
M=hair.matrix_world; me=hair.data
vs=np.array([(M@v.co)[:] for v in me.vertices])
REG={"bang":((0.0,0.10),(-0.2,-0.06),(1.50,1.75),9),"slock":((-0.14,-0.05),(-0.2,-0.02),(1.40,1.68),7)}
def region_mesh(name,box):
    (x0,x1),(y0,y1),(z0,z1)=box[:3]
    m=(vs[:,0]>x0)&(vs[:,0]<x1)&(vs[:,1]>y0)&(vs[:,1]<y1)&(vs[:,2]>z0)&(vs[:,2]<z1)
    bm=bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    for f in list(bm.faces):
        if sum(m[v.index] for v in f.verts)<3: bm.faces.remove(f)
    for v in list(bm.verts):
        if not v.link_faces: bm.verts.remove(v)
    for v in bm.verts: v.co=M@v.co
    o=bpy.data.objects.new(name,bpy.data.meshes.new(name)); bm.to_mesh(o.data); bm.free(); bpy.context.scene.collection.objects.link(o); return o
def comps(bm):
    seen=set();n=0
    for v in bm.verts:
        if v.index in seen: continue
        n+=1; st=[v]; seen.add(v.index)
        while st:
            a=st.pop()
            for e in a.link_edges:
                b=e.other_vert(a)
                if b.index not in seen: seen.add(b.index); st.append(b)
    return n
# ---------- Method A: local repair
def method_A(src,name):
    o=src.copy(); o.data=src.data.copy(); o.name=name; bpy.context.scene.collection.objects.link(o)
    bm=bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=0.0002)
    # drop tiny islands (<150 verts)
    seen=set(); drop=[]
    for v in bm.verts:
        if v.index in seen: continue
        isl=[v]; seen.add(v.index); st=[v]
        while st:
            a=st.pop()
            for e in a.link_edges:
                b=e.other_vert(a)
                if b.index not in seen: seen.add(b.index); st.append(b); isl.append(b)
        if len(isl)<150: drop+=isl
    bmesh.ops.delete(bm,geom=drop,context='VERTS')
    # fill small holes
    bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=6)
    # noise cleanup: laplacian smooth (interior only) keeping volume
    bm.verts.ensure_lookup_table()
    for it in range(6):
        new={}
        for v in bm.verts:
            if v.is_boundary or not v.link_edges: continue
            c=sum((e.other_vert(v).co for e in v.link_edges),Vector())/len(v.link_edges); new[v]=v.co.lerp(c,0.35)
        for v,p in new.items(): v.co=p
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    bm.to_mesh(o.data); bm.free(); return o
# ---------- strands extraction (shared by B and C)
def extract_strands(src,K,ns=14):
    P=np.array([v.co[:] for v in src.data.vertices]); c=P.mean(0)
    u,s,vt=np.linalg.svd(P-c,full_matrices=False); a1,a2,a3=vt
    if a1[2]>0: a1=-a1
    a2=np.cross(a3,a1); a2/=np.linalg.norm(a2)
    q=(P-c)@np.stack([a1,a2,a3]).T
    t0,t1=np.percentile(q[:,0],[1,99]); b0,b1=np.percentile(q[:,1],[1,99]); bw=(b1-b0)/K
    strands=[]
    for k in range(K):
        mid=b0+bw*(k+0.5); sel=(abs(q[:,1]-mid)<bw*0.8)
        if sel.sum()<60: continue
        cen=[];wd=[]
        for i in range(ns):
            ta=t0+(t1-t0)*i/ns; tb=t0+(t1-t0)*(i+1)/ns; m=sel&(q[:,0]>=ta)&(q[:,0]<tb)
            if m.sum()<8: continue
            cen.append(np.median(P[m],axis=0)); wd.append(bw*1.5)
        if len(cen)<5: continue
        cen=np.array(cen)
        for _ in range(3): cen[1:-1]=0.25*cen[:-2]+0.5*cen[1:-1]+0.25*cen[2:]
        strands.append([(cen[i],wd[i],bw*0.25) for i in range(len(cen))])
    return strands,(a1,a2,a3)
# ---------- Method B: guide surface + Bezier curves with custom profile
def lens_profile(name,ratio):
    cu=bpy.data.curves.new(name,'CURVE'); cu.dimensions='2D'; sp=cu.splines.new('BEZIER'); sp.use_cyclic_u=True
    sp.bezier_points.add(3)
    for p,(x,y) in zip(sp.bezier_points,[(1,0),(0,ratio),(-1,0),(0,-ratio)]):
        p.co=(x,y,0); p.handle_left_type=p.handle_right_type='AUTO'
    o=bpy.data.objects.new(name,cu); bpy.context.scene.collection.objects.link(o); o.hide_render=True; o.hide_viewport=True; return o
def guide_surface(src,name,axes):
    # smooth envelope of the region: coarse grid (u along flow, v across) taking the outer (most -y) offset of vertices, then smoothed
    P=np.array([v.co[:] for v in src.data.vertices]); c=P.mean(0); a1,a2,a3=axes
    q=(P-c)@np.stack(axes).T; nu,nv=10,10
    u0,u1=np.percentile(q[:,0],[1,99]); v0,v1=np.percentile(q[:,1],[1,99])
    H=np.full((nu,nv),np.nan)
    for i in range(nu):
        for j in range(nv):
            m=(q[:,0]>=u0+(u1-u0)*i/nu)&(q[:,0]<u0+(u1-u0)*(i+1)/nu)&(q[:,1]>=v0+(v1-v0)*j/nv)&(q[:,1]<v0+(v1-v0)*(j+1)/nv)
            if m.sum()>3: H[i,j]=np.median(q[m,2])
    H=np.where(np.isnan(H),np.nanmean(H),H)
    for _ in range(3): H=(H+np.roll(H,1,0)+np.roll(H,-1,0)+np.roll(H,1,1)+np.roll(H,-1,1))/5
    bm=bmesh.new(); vv={}
    for i in range(nu+1):
        for j in range(nv+1):
            ii=min(i,nu-1); jj=min(j,nv-1)
            vv[i,j]=bm.verts.new(c+a1*(u0+(u1-u0)*i/nu)+a2*(v0+(v1-v0)*j/nv)+a3*H[ii,jj])
    for i in range(nu):
        for j in range(nv): bm.faces.new([vv[i,j],vv[i+1,j],vv[i+1,j+1],vv[i,j+1]])
    o=bpy.data.objects.new(name,bpy.data.meshes.new(name)); bm.to_mesh(o.data); bm.free(); bpy.context.scene.collection.objects.link(o); o.hide_render=True; return o
LASTT=[0.0]
def method_B(strands,axes,guide,name):
    a1,a2,a3=axes; coll=bpy.data.collections.new(name+"_curves"); bpy.context.scene.collection.children.link(coll)
    ws=np.mean([p[1] for s in strands for p in s])
    prof=lens_profile(name+"_profile",0.16); prof.scale=(ws/2,ws/2,ws/2)
    gb=BVHTree.FromObject(guide,bpy.context.evaluated_depsgraph_get()); objs=[]
    Z=Vector((0,0,1))
    for si,s in enumerate(strands):
        cu=bpy.data.curves.new(f"{name}_s{si:02d}",'CURVE'); cu.dimensions='3D'; cu.twist_mode='Z_UP'
        sp=cu.splines.new('BEZIER'); sp.bezier_points.add(len(s)-1)
        cu.bevel_mode='OBJECT'; cu.bevel_object=prof; cu.use_fill_caps=True; cu.resolution_u=5
        n=len(s)
        for k,(p,(cen,w,th)) in enumerate(zip(sp.bezier_points,s)):
            p.co=Vector(cen); loc,nor,idx,d=gb.find_nearest(p.co)
            if loc: p.co=p.co.lerp(loc,0.5)
            p.handle_left_type=p.handle_right_type='AUTO'
            f=k/(n-1); taper=1.0 if f<0.6 else max(0.12,1-((f-0.6)/0.4)**1.6*0.88); root=0.55+0.45*min(1,f/0.2)
            p.radius=float(w/ws*taper*root)
        for k,p in enumerate(sp.bezier_points):
            k0=max(0,k-1); k1=min(n-1,k+1); t=(Vector(sp.bezier_points[k1].co)-Vector(sp.bezier_points[k0].co)).normalized()
            loc,nor,idx,d=gb.find_nearest(p.co); nor=nor if loc else a3
            if nor.dot(Vector(a3))<0: nor=-nor
            wdir=t.cross(nor).normalized(); ref=t.cross(Z).normalized() if abs(t.dot(Z))<0.98 else Vector((1,0,0))
            ang=math.atan2(ref.cross(wdir).dot(t),ref.dot(wdir)); prev=getattr(sp,'_pt',None)
            ang=ang%math.pi
            if k>0:
                while ang-LASTT[0]>math.pi/2: ang-=math.pi
                while ang-LASTT[0]<-math.pi/2: ang+=math.pi
            LASTT[0]=ang; p.tilt=TILTSIGN*ang
        o=bpy.data.objects.new(cu.name,cu); coll.objects.link(o); objs.append(o); o.hide_render=True
    return objs,prof
def to_mesh_join(objs,name):
    dg=bpy.context.evaluated_depsgraph_get(); bm=bmesh.new()
    for o in objs:
        eo=o.evaluated_get(dg); m=bpy.data.meshes.new_from_object(eo); m.transform(o.matrix_world); bm.from_mesh(m); bpy.data.meshes.remove(m)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); mm=bpy.data.meshes.new(name); bm.to_mesh(mm); bm.free(); ob=bpy.data.objects.new(name,mm); bpy.context.scene.collection.objects.link(ob); return ob
# ---------- Method C: curve->mesh then retopo (quadriflow) + shrinkwrap-free smoothing
def method_C(meshobj,name):
    o=meshobj.copy(); o.data=meshobj.data.copy(); o.name=name; bpy.context.scene.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=o; o.select_set(True)
    bpy.ops.object.mode_set(mode='OBJECT')
    # voxel remesh to unify strands, then quad remesh for clean flow
    o.data.remesh_voxel_size=0.0016; bpy.ops.object.voxel_remesh()
    try: bpy.ops.object.quadriflow_remesh(target_faces=9000,use_preserve_sharp=False,smooth_normals=True)
    except Exception as e: print("QF fail",e)
    bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(o.data); bm.free()
    bpy.ops.object.shade_smooth()
    return o
# ---------- metrics
def paint(o,col):
    m=bpy.data.materials.new("m_"+o.name); m.diffuse_color=col; o.data.materials.clear(); o.data.materials.append(m)
def metrics(o,skin):
    dg=bpy.context.evaluated_depsgraph_get(); bm=bmesh.new(); bm.from_mesh(o.data)
    nm=sum(1 for e in bm.edges if not e.is_manifold); bnd=sum(1 for e in bm.edges if e.is_boundary)
    bmesh.ops.triangulate(bm,faces=bm.faces[:]); tris=len(bm.faces)
    bm.faces.ensure_lookup_table(); tree=BVHTree.FromBMesh(bm); ov=tree.overlap(tree); selfi=len([1 for a,b in ov if a!=b and not set(p.index for p in bm.faces[a].verts)&set(p.index for p in bm.faces[b].verts)])
    sk=BVHTree.FromObject(skin,dg); pen=0
    for v in bm.verts:
        loc,n,i,d=sk.find_nearest(v.co)
        if loc and (v.co-loc).dot(n)<-0.0005: pen+=1
    ar=[f.calc_area() for f in bm.faces]; 
    res=dict(verts=len(bm.verts),tris=tris,non_manifold_edges=nm,boundary_edges=bnd,self_intersect_pairs=selfi,skin_penetrate_verts=pen,degenerate_tris=sum(1 for a in ar if a<1e-9))
    bm.free(); return res
def tri_edge_len(o):
    bm=bmesh.new(); bm.from_mesh(o.data); l=[e.calc_length() for e in bm.edges]; bm.free(); return float(np.mean(l)),float(np.percentile(l,95))
# ---------- run
RES={}; which=sys.argv[sys.argv.index("--")+1]
box=REG[which]; K={"bang":6,"slock":5}[which]
src=region_mesh("orig_"+which,box); src.hide_render=False
A=method_A(src,"A_"+which)
strands,axes=extract_strands(src,K)
guide=guide_surface(src,"guide_"+which,axes)
objs,prof=method_B(strands,axes,guide,"B_"+which); Bm=to_mesh_join(objs,"Bmesh_"+which)
Cm=method_C(Bm,"C_"+which)
for n,o in dict(orig=src,A=A,B=Bm,C=Cm).items():
    RES[n]=metrics(o,body); RES[n]["edge_mean"],RES[n]["edge_p95"]=tri_edge_len(o)
print("METRICS",json.dumps(RES))
json.dump(RES,open(OUT+f"metrics_{which}.json","w"),indent=1)
# materials/colors and renders
body.color=(.9,.72,.65,1); hair.hide_render=True
for n,o in dict(orig=src,A=A,B=Bm,C=Cm).items(): o.hide_render=True
for n,col in dict(orig=(.25,.18,.3,1),A=(.25,.18,.3,1),B=(.25,.18,.3,1),C=(.25,.18,.3,1)).items(): pass
cam=setup_render(900,700); T=Vector((0.03,0.0,1.58)) if which=="bang" else Vector((-0.08,0.0,1.52))
views={"fc":(0,0),"l45":(-45,10),"r45":(45,10)}
for n,o in dict(orig=src,A=A,B=Bm,C=Cm).items():
    o.hide_render=False; paint(o,(.30,.21,.36,1))
    if n!="orig": pass
    for vn,(y,p) in views.items(): shoot(cam,T,0.26,y,p,OUT+f"E3_{which}_{n}_{vn}.png")
    o.hide_render=True
bpy.ops.wm.save_as_mainfile(filepath=OUT+f"HairV2_Exp3_{which}.blend")
