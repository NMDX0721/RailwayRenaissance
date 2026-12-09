import sys,json; sys.path.insert(0,'.')
from common import *
import numpy as np
from mathutils.bvhtree import BVHTree
body,hair=load()
dg=bpy.context.evaluated_depsgraph_get()
Bw=body.matrix_world; Hw=hair.matrix_world
bm=bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table()
for v in bm.verts: v.co=Bw@v.co
# head verts: z>1.50, near head box
head=[v for v in bm.verts if v.co.z>1.49 and abs(v.co.x)<0.12 and -0.12<v.co.y<0.15]
print("HEADVERTS",len(head))
hb=bmesh.new(); hb.from_mesh(hair.data); hb.verts.ensure_lookup_table(); hb.faces.ensure_lookup_table()
for v in hb.verts: v.co=Hw@v.co
bmesh.ops.triangulate(hb,faces=hb.faces[:]); ht=BVHTree.FromBMesh(hb)
sk=BVHTree.FromBMesh(bm) if False else BVHTree.FromObject(body,dg)
C=Vector((0,0.017,1.60)); out=[]
for v in head:
    # outward normal ~ radial from C blended with vertex normal
    n=(v.co-C).normalized()*0.5+Vector(v.normal)*0.5; n.normalize()
    o=v.co+n*0.0015
    # covered if a ray from outside (far) toward the vertex hits hair before skin
    far=v.co+n*0.06
    d=-n
    hh=ht.ray_cast(far,d,0.06)
    covered=hh[0] is not None and (far-hh[0]).length<0.06-0.0008
    # extra: distance to nearest hair
    nn=ht.find_nearest(v.co,0.03); dist=nn[3] if nn[0] is not None else 0.03
    out.append((v.co.x,v.co.y,v.co.z,int(covered),dist))
A=np.array(out); np.save("scalp.npy",A); json.dump([list(map(float,r)) for r in out],open("scalp.json","w"));print("COVERED",A[:,3].mean())
# zone summary of exposed
ex=A[A[:,3]==0]
def zn(p):
    ph=np.degrees(np.arctan2(p[0],-(p[1]-0.017))); th=np.degrees(np.arctan2(p[2]-1.60,np.hypot(p[0],p[1]-0.017)))
    return ph,th
z={}
for p in ex:
    ph,th=zn(p); k=f"phi{int(abs(ph)//30*30)}-{'L' if p[0]>0 else 'R'}_th{int(th//20*20)}"; z[k]=z.get(k,0)+1
print("EXPZONES",json.dumps(dict(sorted(z.items(),key=lambda x:-x[1])[:20])))
expv=set(); idx={v.index:i for i,v in enumerate(head)}
for v in head:
    i=idx[v.index]; p=A[i]; th=np.degrees(np.arctan2(p[2]-1.60,np.hypot(p[0],p[1]-0.017)))
    if p[3]==0 and th>-12: expv.add(v.index)
mats=[]
for nm,c in (("skin",(.8,.65,.58,1)),("exp",(.95,.1,.1,1)),("cov",(.2,.75,.3,1))):
    m=bpy.data.materials.new(nm); m.diffuse_color=c; mats.append(m)
body.data.materials.clear(); [body.data.materials.append(m) for m in mats]
cov={v.index for v in head}-expv
for pl in body.data.polygons:
    vs_=pl.vertices
    if any(i in expv for i in vs_): pl.material_index=1
    elif all(i in cov for i in vs_): pl.material_index=2
    else: pl.material_index=0
hair.hide_render=True
for o in bpy.data.objects:
    if o.type=="MESH" and o is not body: o.hide_render=True
sc=bpy.context.scene; cam=setup_render(800,800); sc.display.shading.color_type="MATERIAL"
T=Vector((0,0.017,1.60))
for n,(y,p) in {"fc":(0,10),"back":(180,10),"l":(90,10),"r":(-90,10),"top":(0,85),"l45":(-45,25),"r45":(45,25),"b45":(135,25)}.items(): shoot(cam,T,0.3,y,p,f"D:/Unity Project/RailwayRenaissance/Library/HairV2/scalp_{n}.png")
