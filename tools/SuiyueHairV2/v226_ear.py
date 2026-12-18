import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np, json
from common import *
from mathutils.bvhtree import BVHTree
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
body,hair=load()
bpy.data.objects.remove(hair,do_unlink=True)
me=body.data; Bw=body.matrix_world
print("EAR info verts",len(me.vertices),"polys",len(me.polygons),"custom_normals",me.has_custom_normals,"shapekeys",len(me.shape_keys.key_blocks) if me.shape_keys else 0)
W=[Bw@v.co for v in me.vertices]
def region(side,kind):
    s=-1 if side=="L" else 1; out=[]
    for i,p in enumerate(W):
        if p.x*s<=0.0: continue
        if kind=="ear" and abs(p.x)>0.078 and 0.0<p.y<0.06 and 1.47<p.z<1.56: out.append(i)
        if kind=="above" and abs(p.x)>0.06 and -0.02<p.y<0.09 and 1.56<=p.z<1.60: out.append(i)
        if kind=="cheek" and abs(p.x)>0.06 and -0.06<p.y<-0.02 and 1.42<p.z<1.50: out.append(i)
    return out
bm=bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
# recomputed angle-weighted vertex normals
vn=[Vector((0,0,0)) for _ in bm.verts]
for f in bm.faces:
    for l in f.loops:
        v=l.vert; e1=(l.link_loop_next.vert.co-v.co); e2=(l.link_loop_prev.vert.co-v.co)
        if e1.length<1e-12 or e2.length<1e-12 or f.normal.length==0: continue
        vn[v.index]+=f.normal*e1.angle(e2)
vn=[n.normalized() if n.length>0 else n for n in vn]
# custom loop normals
me.calc_normals_split() if hasattr(me,"calc_normals_split") else None
cn=[Vector(n.vector) for n in me.corner_normals]
dev=np.zeros(len(me.vertices)); cnt=np.zeros(len(me.vertices))
for pl in me.polygons:
    for li in pl.loop_indices:
        vi=me.loops[li].vertex_index; dev[vi]+=math.degrees(cn[li].angle(vn[vi])) if cn[li].length>0 and vn[vi].length>0 else 0; cnt[vi]+=1
dev/=np.maximum(cnt,1)
# laplacian residual, dihedral
lap=np.zeros(len(bm.verts))
for v in bm.verts:
    nb=[e.other_vert(v).co for e in v.link_edges]
    if nb: lap[v.index]=((sum(nb,Vector())/len(nb))-v.co).length*1000
dih={}
for v in bm.verts:
    a=[math.degrees(e.calc_face_angle(0)) for e in v.link_edges if len(e.link_faces)==2]
    dih[v.index]=max(a) if a else 0
R={}
for side in "LR":
    for kind in ("ear","above","cheek"):
        idx=region(side,kind); 
        if not idx: continue
        L=lap[idx]; D=np.array([dih[i] for i in idx]); N=dev[idx]
        R[f"{side}_{kind}"]=dict(verts=len(idx),lap_mean_mm=round(float(L.mean()),3),lap_p99_mm=round(float(np.percentile(L,99)),3),lap_max_mm=round(float(L.max()),3),
            dihedral_gt60_pct=round(float((D>60).mean()*100),1),normal_dev_mean_deg=round(float(N.mean()),1),normal_dev_p99_deg=round(float(np.percentile(N,99)),1))
        print("EARM",side,kind,json.dumps(R[f"{side}_{kind}"]))
# shape keys effect on ear
if me.shape_keys:
    sk0=me.shape_keys.reference_key; out=[]
    for kb in me.shape_keys.key_blocks:
        if kb==sk0: continue
        mx={}
        for side in "LR":
            idx=region(side,"ear")+region(side,"above"); 
            mx[side]=round(max(((kb.data[i].co-sk0.data[i].co).length*1000 for i in idx),default=0),3)
        out.append((kb.name,mx))
    out.sort(key=lambda t:-max(t[1].values())); print("EARSK",json.dumps(out[:6])); R["shapekey_max_ear_delta_mm_top"]=out[:6]
json.dump(R,open(OUT_+"v226_ear_stats.json","w"),indent=1)
# renders (read-only: operate on copies)
def paint(o,c):
    m=bpy.data.materials.new("p"); m.diffuse_color=(*c,1); o.data.materials.clear(); o.data.materials.append(m)
sc=bpy.context.scene; cam=setup_render(700,700); sc.display.shading.color_type="MATERIAL"
body.hide_render=True
def clone(name):
    ob=body.copy(); ob.data=body.data.copy(); ob.name=name; sc.collection.objects.link(ob); return ob
cl={}
cl["fbx"]=clone("c_fbx")
cl["flat"]=clone("c_flat")
for p in cl["flat"].data.polygons: p.use_smooth=False
cl["recalc"]=clone("c_re"); bpy.context.view_layer.objects.active=cl["recalc"]
for o in bpy.context.selected_objects: o.select_set(False)
cl["recalc"].select_set(True)
try: bpy.ops.mesh.customdata_custom_splitnormals_clear()
except Exception as e: print("splitclear fail",e)
bpy.ops.object.shade_smooth_by_angle(angle=math.radians(60))
cl["wire"]=clone("c_wire"); md=cl["wire"].modifiers.new("w","WIREFRAME"); md.thickness=0.00012; md.use_replace=False
# normal-colour and deviation-colour
cn_ob=clone("c_nrm"); cm=cn_ob.data; ca=cm.color_attributes.new("n","FLOAT_COLOR","CORNER")
cm.corner_normals  # ensure
ca.data.foreach_set("color",[c for n in cm.corner_normals for c in (n.vector.x*0.5+0.5,n.vector.y*0.5+0.5,n.vector.z*0.5+0.5,1.0)])
cm.color_attributes.active_color=ca
dv_ob=clone("c_dev"); dm=dv_ob.data; da=dm.color_attributes.new("d","FLOAT_COLOR","POINT")
cols=[]
for i in range(len(dm.vertices)):
    t=min(dev[i]/25.0,1.0); cols+= [t,1-abs(2*t-1),1-t,1.0]
da.data.foreach_set("color",cols); dm.color_attributes.active_color=da
for k,o in cl.items(): 
    if k!="wire": paint(o,(.85,.85,.85))
paint(cl["wire"],(.05,.05,.05))
MODES=[("fbx",["fbx"],"MATERIAL"),("flat",["flat"],"MATERIAL"),("recalc",["recalc"],"MATERIAL"),("wire",["fbx","wire"],"MATERIAL"),("nrm",["nrm"],"VERTEX"),("dev",["dev"],"VERTEX")]
objs={"fbx":cl["fbx"],"flat":cl["flat"],"recalc":cl["recalc"],"wire":cl["wire"],"nrm":cn_ob,"dev":dv_ob}
for side,yaw,x in (("L",-90,-0.088),("R",90,0.088)):
    for tag,show,ct in MODES:
        for k,o in objs.items(): o.hide_render=(k not in show)
        sc.display.shading.color_type=ct; sc.display.shading.light="MATCAP" if False else "STUDIO"
        shoot(cam,Vector((x,0.03,1.545)),0.10,yaw,0,OUT_+f"V226_ear_{side}_{tag}.png")
        if tag=="fbx": shoot(cam,Vector((x,0.03,1.545)),0.10,yaw,35,OUT_+f"V226_ear_{side}_fbx_top.png")
