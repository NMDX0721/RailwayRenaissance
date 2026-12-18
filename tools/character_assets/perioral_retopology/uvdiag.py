import bpy,bmesh,sys,numpy as np,json
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1])
o=bpy.data.objects["Suiyue_Body"]; me=o.data
bm=bmesh.new(); bm.from_mesh(me); il=bm.verts.layers.int['isnew']; uvl=bm.loops.layers.uv.active; Mw=o.matrix_world
ZC=1.4887; out={"new":[],"old":[]}
for f in bm.faces:
    c=Mw@f.calc_center_median()
    if abs(c.x)>.045 or abs(c.z-ZC)>.03 or c.y>-.03: continue
    uv=[[l[uvl].uv.x*4096,(1-l[uvl].uv.y)*4096] for l in f.loops]
    out["new" if any(v[il] for v in f.verts) else "old"].append(uv)
json.dump(out,open("uvdiag.json","w"))
print("UVD",len(out["new"]),len(out["old"]))
