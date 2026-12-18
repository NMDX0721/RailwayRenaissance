"""R7.7 report: grey-clay / wire renders (front, 45, 90, up), section dumps and mesh checks. args: (blend|fbx) outprefix"""
import sys, math, bpy, bmesh, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index("--")+1:]; src,pre=a[:2]
if src.endswith(".blend"): bpy.ops.wm.open_mainfile(filepath=src)
else:
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src,use_anim=False)
b=bpy.data.objects["Suiyue_Body"]; me=b.data; Mw=b.matrix_world; ZC=1.4887
for o in bpy.data.objects:
    if o is not b: o.hide_render=True; o.hide_viewport=True
nv0=None
if "isnew" in me.attributes: nv0=1
bm=bmesh.new(); bm.from_mesh(me); bm.transform(Mw); uvl=bm.loops.layers.uv.active
ilr=bm.verts.layers.int.get('isnew')
def blk(f):
    u=f.loops[0][uvl].uv; px,py=u.x*4096,(1-u.y)*4096
    if 1264<=px<1284 and 160<=py<=224: return "cav"
    if 1284<=px<1304 and 160<=py<=224: return "teeth"
    if 1316<=px<1328 and 160<=py<=224: return "tongue"
    if 2176<=px<=2368 and 1760<=py<=1840: return "lip"
    return "skin"
def isnew(f): return ilr is not None and any(v[ilr]==1 for v in f.verts)
cls=[]
for f in bm.faces:
    c=f.calc_center_median()
    if abs(c.x)>.07 or c.y>-.02 or not (1.38<c.z<1.62): cls.append(-1); continue
    k={"skin":0,"lip":1,"cav":2,"teeth":3,"tongue":4}[blk(f)]
    if isnew(f): k=5
    cls.append(k)
# ---- section dump (triangulated)
tris=[]; 
for f,k in zip(bm.faces,cls):
    if k<0: continue
    vs=[v.co.copy() for v in f.verts]
    for i in range(1,len(vs)-1): tris.append((vs[0],vs[i],vs[i+1],k))
out={}
for xs in (0.0,.008,.014,.020,-.0026,-.0060):
    segs=[]
    for p0,p1,p2,k in tris:
        pts=[]
        for u,v in ((p0,p1),(p1,p2),(p2,p0)):
            du=u.x-xs; dv=v.x-xs
            if du*dv<0:
                t=du/(du-dv); q=u+(v-u)*t; pts.append((q.y,q.z))
        if len(pts)==2: segs.append((pts[0][0],pts[0][1],pts[1][0],pts[1][1],k))
    out[f"x{xs*1000:.1f}"]=np.array(segs)
np.savez(pre+"_sec.npz",**out)
# ---- polygon dump for matplotlib wire/clay views
pl=[];pc=[]
for f,k in zip(bm.faces,cls):
    if k<0: continue
    c=f.calc_center_median()
    if abs(c.x)>.045 or not (1.452<c.z<1.526): continue
    pl.append(np.array([tuple(v.co) for v in f.verts])); pc.append(k)
np.savez(pre+"_polys.npz",polys=np.array(pl,dtype=object),cls=np.array(pc))
# ---- checks
res={}
nm=sum(1 for e in bm.edges if len(e.link_faces)>2); res["nonmanifold_edges"]=nm
nmpos=[]
for e in bm.edges:
    if len(e.link_faces)>2:
        p=[(Mw@v.co) for v in e.verts]; nmpos.append([(round(q.x*1e3,1),round(q.y*1e3,1),round(q.z*1e3,1)) for q in p]+[len(e.link_faces)])
res["nonmanifold_positions_mm_abs"]=nmpos
deg=sum(1 for f in bm.faces if f.calc_area()<1e-10); res["degenerate_faces"]=deg
# self-intersection of the new patch against the rest
if nv0 is not None:
    newf=[f for f,k in zip(bm.faces,cls) if k==5]; oth=[f for f,k in zip(bm.faces,cls) if k in (0,1,2,3,4)]
    def tree(fs):
        vv={}; P=[];L=[]
        for f in fs:
            idx=[]
            for v in f.verts:
                if v.index not in vv: vv[v.index]=len(P); P.append(tuple(v.co))
                idx.append(vv[v.index])
            L.append(tuple(idx))
        return BVHTree.FromPolygons(P,L,all_triangles=False),fs
    pcA=me.attributes.get('pcol'); prA=me.attributes.get('prow')
    def tag(f):
        return (pcA.data[f.index].value,prA.data[f.index].value) if pcA else None
    def wk(f): return set((round(v.co.x/2e-6),round(v.co.y/2e-6),round(v.co.z/2e-6)) for v in f.verts)
    t1,f1=tree(newf); t2,f2=tree(oth)
    shared_fp=0; det=[]
    pr=t1.overlap(t2); cnt=0; ex=[]; cex=[]; from collections import Counter; ocl=Counter()
    cls_of={f.index:k for f,k in zip(bm.faces,cls)}
    for i,j in pr:
        if wk(f1[i])&wk(f2[j]):
            shared_fp+=1; continue
        cnt+=1; ocl[cls_of[f2[j].index]]+=1
        det.append(dict(kind='patch_vs_rest',region={0:'skin',1:'lip',2:'cavity',3:'teeth',4:'tongue'}[cls_of[f2[j].index]],newface=f1[i].index,newverts=[v.index for v in f1[i].verts],newtag=tag(f1[i]),newco=[[round(c*1e3,2) for c in (Mw@v.co)] for v in f1[i].verts],otherface=f2[j].index,otherverts=[v.index for v in f2[j].verts],otherco=[[round(c*1e3,2) for c in (Mw@v.co)] for v in f2[j].verts]))
        if cls_of[f2[j].index]==2 and len(cex)<8: cex.append((tag(f1[i]),[tuple(round(c,1) for c in ((v.co.x*1e3,v.co.y*1e3,(v.co.z-ZC)*1e3))) for v in f2[j].verts]))
        if len(ex)<5: c=f1[i].calc_center_median(); ex.append((round(c.x*1e3,1),round(c.y*1e3,1),round((c.z-ZC)*1e3,1)))
    res["patch_vs_rest_intersections"]=cnt; res["cav_examples"]=cex; res["intersects_with_class"]={str(k):v for k,v in ocl.items()}; res["intersection_examples_mm"]=ex
    # self intersections within the patch itself
    pr=t1.overlap(t1); cnt=0; sex=[]; tags=[]
    for i,j in pr:
        if i>=j: continue
        if wk(f1[i])&wk(f1[j]):
            shared_fp+=1; continue
        cnt+=1
        det.append(dict(kind='patch_self',facea=f1[i].index,verts_a=[v.index for v in f1[i].verts],tag_a=tag(f1[i]),co_a=[[round(c*1e3,2) for c in (Mw@v.co)] for v in f1[i].verts],faceb=f1[j].index,verts_b=[v.index for v in f1[j].verts],tag_b=tag(f1[j]),co_b=[[round(c*1e3,2) for c in (Mw@v.co)] for v in f1[j].verts]))
        if len(sex)<12: c=f1[i].calc_center_median(); sex.append((round(c.x*1e3,1),round(c.y*1e3,1),round((c.z-ZC)*1e3,1))); tags.append((tag(f1[i]),tag(f1[j]),sex[-1],[round(x,1) for x in ((lambda c:(c.x*1e3,c.y*1e3,(c.z-ZC)*1e3))(f1[j].calc_center_median()))]))
    res["patch_self_intersections"]=cnt; res["self_examples_mm"]=sex; res["self_tags"]=tags
    res["details"]=det; res["new_faces"]=len(newf); res["shared_boundary_false_positives"]=shared_fp
# closed-lip tooth visibility (rest pose): rays from many cameras to each tooth vertex, blocked by any non-tooth face
allf=[f for f,k in zip(bm.faces,cls) if k in (0,1,2,4,5)]
tr,_=tree(allf) if nv0 is not None else (None,None)
if tr is None:
    vv={};P=[];L=[]
    for f in allf:
        idx=[]
        for v in f.verts:
            if v.index not in vv: vv[v.index]=len(P); P.append(tuple(v.co))
            idx.append(vv[v.index])
        L.append(tuple(idx))
    tr=BVHTree.FromPolygons(P,L,all_triangles=False)
tv={v.index:v.co.copy() for f,k in zip(bm.faces,cls) if k==3 for v in f.verts}
target=Vector((0,-.075,ZC)); vis={}
for yaw in (0,20,40,-20,-40):
    for pit in (-35,-20,0,15):
        d=Vector((math.sin(math.radians(yaw))*math.cos(math.radians(pit)),-math.cos(math.radians(yaw))*math.cos(math.radians(pit)),math.sin(math.radians(pit))))
        cam=target+d*.3; n=0; ex=[]
        for p in tv.values():
            dirv=(p-cam); dist=dirv.length; dirv.normalize()
            h=tr.ray_cast(cam,dirv,dist-2e-4)
            if h[0] is None:
                n+=1
                if len(ex)<4: ex.append((round(p.x*1e3,1),round(p.y*1e3,1),round((p.z-ZC)*1e3,1)))
        vis[f"yaw{yaw}_pit{pit}"]=n
        if n and yaw==0: print("VISEX",pit,ex)
res["teeth_verts"]=len(tv); res["teeth_visible_at_rest"]=vis; res["teeth_visible_total_cams_gt0"]=sum(1 for x in vis.values() if x>0)
import json; open(pre+"_checks.json","w").write(json.dumps(res,indent=1))
print("CHECKS",json.dumps({k:v for k,v in res.items() if k!="teeth_visible_at_rest"}))
print("TEETHVIS",vis)
bm.free()
# ---- renders
sc=bpy.context.scene; sc.render.engine="BLENDER_WORKBENCH"; sc.render.resolution_x=800; sc.render.resolution_y=640
sh=sc.display.shading; sh.light="STUDIO"; sh.color_type="MATERIAL"
sc.world=bpy.data.worlds.new("w"); sc.world.color=(.93,.93,.95)
mg=bpy.data.materials.new("g"); mg.diffuse_color=(.80,.78,.76,1); mp=bpy.data.materials.new("p"); mp.diffuse_color=(.55,.75,.9,1)
mw=bpy.data.materials.new("w"); mw.diffuse_color=(.05,.05,.1,1)
me.materials.clear(); me.materials.append(mg); me.materials.append(mp)
for p in me.polygons: p.material_index=0
if nv0 is not None:
    for p in me.polygons:
        if any(me.attributes['isnew'].data[v].value==1 for v in p.vertices): p.material_index=1
# wire overlay object
wo=bpy.data.objects.new("wire",me); bpy.context.scene.collection.objects.link(wo); wo.matrix_world=Mw
md=wo.modifiers.new("w","WIREFRAME"); md.thickness=.00010; md.use_replace=True; md.offset=1.0
wo.data=me
cam=bpy.data.cameras.new("c"); cam.type="ORTHO"; cam.ortho_scale=.075; co=bpy.data.objects.new("c",cam); sc.collection.objects.link(co); sc.camera=co
T=Vector((0,-.078,ZC)); 
def aim(loc):
    co.location=loc; co.rotation_euler=(T-loc).to_track_quat('-Z','Y').to_euler()
views={"front":Vector((0,-.4,0)),"v45":Vector((-.28,-.28,0)),"side":Vector((-.4,0,0)),"up":Vector((0,-.36,-.17))}
# wire object uses a dark material via offset: second material slot
me.materials.append(mw)
md.material_offset=2-0
for wire in (False,True):
    wo.hide_render=not wire
    for vn,d in views.items():
        aim(T+d); sc.render.filepath=f"{pre}_{'wire' if wire else 'clay'}_{vn}.png"; bpy.ops.render.render(write_still=True)
print("REPORTDONE")
