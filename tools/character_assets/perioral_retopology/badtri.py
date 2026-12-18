import bpy,bmesh,sys,math
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1])
o=bpy.data.objects["Suiyue_Body"]; me=o.data; Mw=o.matrix_world
bm=bmesh.new(); bm.from_mesh(me); il=bm.verts.layers.int['isnew']
out=[]
for f in bm.faces:
    if len(f.verts)!=3 or not any(v[il] for v in f.verts): continue
    if f.calc_area()<=0: continue
    P=[Mw@v.co for v in f.verts]; a=[]
    for i in range(3):
        u=P[(i+1)%3]-P[i]; w=P[(i+2)%3]-P[i]; a.append(math.degrees(u.angle(w)))
    if min(a)<10:
        c=sum(P,Vector())/3; out.append((round(min(a),1),round(c.x*1e3,1),round((c.z-1.4887)*1e3,1),[int(v[il]) for v in f.verts],[round(x*1e3,2) for x in [min((P[i]-P[(i+1)%3]).length for i in range(3)),max((P[i]-P[(i+1)%3]).length for i in range(3))]]))
out.sort(key=lambda t:t[1])
for t in out: print("BADT",t)
