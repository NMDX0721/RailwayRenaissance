import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from v223_common import *
import numpy as np
body,hair,v21,capold,capw,capn=load()
SC=0.24; N=1000; T=Vector((0,0.03,1.575)); YAW={"L":-90,"R":90}
POLY={"L":[(398,500),(470,492),(560,494),(650,498),(730,504),(772,520),(772,572),(735,584),(690,588),(630,592),(600,597),(540,600),(490,603),(445,590),(415,560),(398,530)],
      "R":[(242,436),(300,446),(380,466),(460,486),(540,502),(595,515),(596,560),(585,590),(540,596),(500,602),(440,604),(380,598),(320,592),(262,584),(244,540)]}
def chaikin(P,k=3):
    P=[np.array(p,float) for p in P]
    for _ in range(k):
        Q=[]
        for i in range(len(P)):
            a,b=P[i],P[(i+1)%len(P)]; Q+=[0.75*a+0.25*b,0.25*a+0.75*b]
        P=Q
    return P
def pip(pt,poly):
    x,y=pt; c=False; n=len(poly)
    for i in range(n):
        x1,y1=poly[i]; x2,y2=poly[(i+1)%n]
        if (y1>y)!=(y2>y) and x<(x2-x1)*(y-y1)/(y2-y1+1e-12)+x1: c=not c
    return c
def basis(yaw):
    r=math.radians(yaw); p_=math.radians(5); d=Vector((math.sin(r)*math.cos(p_),-math.cos(r)*math.cos(p_),math.sin(p_)))
    q=(-d).to_track_quat('-Z','Y'); return d,q@Vector((1,0,0)),q@Vector((0,1,0))
polys={s:chaikin(POLY[s]) for s in "LR"}; B={s:basis(YAW[s]) for s in "LR"}
def proj(s,p):
    d,r,u=B[s]; rel=p-T; return ((rel.dot(r)/SC+0.5)*N,(0.5-rel.dot(u)/SC)*N)
cm=capw.matrix_world; me=capw.data
bm=bmesh.new(); bm.from_mesh(me); 
keepv=set()
inside={}
for v in bm.verts:
    p=cm@v.co; s="L" if p.x<0 else "R"; inside[v.index]=pip(proj(s,p),polys[s])
# keep faces with >=2 of 3 verts inside polygon (clip hidden-edge), drop others
kill=[f for f in bm.faces if sum(inside[v.index] for v in f.verts)<2]
bmesh.ops.delete(bm,geom=kill,context='FACES')
bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
# smooth boundary: Laplacian on boundary verts tangentially (few passes)
for _ in range(4):
    for v in [v for v in bm.verts if v.is_boundary]:
        nb=[e.other_vert(v) for e in v.link_edges if e.is_boundary]
        if len(nb)==2: v.co=0.5*v.co+0.25*(nb[0].co+nb[1].co)
# retain only components with >40 faces
bm.faces.ensure_lookup_table()
seen=set(); comps=[]
for f in bm.faces:
    if f.index in seen: continue
    st=[f]; seen.add(f.index); c=[f]
    while st:
        x=st.pop()
        for e in x.edges:
            for g in e.link_faces:
                if g.index not in seen: seen.add(g.index); st.append(g); c.append(g)
    comps.append(c)
drop=[f for c in comps if len(c)<40 for f in c]
if drop: bmesh.ops.delete(bm,geom=drop,context='FACES'); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
me2=bpy.data.meshes.new("CapV223"); bm.to_mesh(me2)
ob=bpy.data.objects.new("CapV223",me2); ob.matrix_world=capw.matrix_world.copy()
for s in capw.material_slots: me2.materials.append(s.material)
bpy.context.scene.collection.objects.link(ob)
print("CAP faces",len(me2.polygons),"comps",len([c for c in comps if len(c)>=40]),"was",len(me.polygons))
# keep a vertex group copy not needed; save blend with all caps + hairline
bpy.ops.wm.save_as_mainfile(filepath=OUT_+"HairV2_V223.blend")
