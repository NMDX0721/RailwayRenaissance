import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
import json
exec(open("D:/Unity Project/RailwayRenaissance/Library/HairV2/v223_polys.py").read())
bpy.ops.wm.open_mainfile(filepath=OUT+"HairV2_V224.blend")
g=bpy.data.objects; T=Vector((0,0.03,1.575)); d,right,up=basis(-90)
res={}
for tag,px in (("a",560),("b",650),("c",740)):
    o=T+d*0.6+right*((px/800-.5)*0.14); y0=o.y; lines={}
    for name,ob in (("skin",g["Suiyue_Body"]),("outer hair",g["Hair_V21"]),("patch",g["Patch224"])):
        bm=bmesh.new(); bm.from_mesh(ob.data); bm.transform(ob.matrix_world)
        r=bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=(0,y0,0),plane_no=(0,1,0),clear_inner=False,clear_outer=False)
        L=[]
        for e in r["geom_cut"]:
            if isinstance(e,bmesh.types.BMEdge):
                a,b=e.verts
                if abs(a.co.x)<0.15 and 1.50<a.co.z<1.66: L.append((a.co.x,a.co.z,b.co.x,b.co.z))
        lines[name]=L; bm.free()
    res[tag]=dict(y=y0,lines=lines)
json.dump(res,open(OUT+"v224_sec.json","w"))
