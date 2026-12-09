import sys, bpy, numpy as np
src=sys.argv[sys.argv.index("--")+1]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
b=bpy.data.objects["Suiyue_Body"]; Mw=b.matrix_world; me=b.data
uvl=me.uv_layers.active
r=[]
for p in me.polygons:
    c=Mw@p.center
    if abs(c.x)<.07 and 1.40<c.z<1.54 and c.y<-.02:
        a=p.area
        uv=[uvl.data[l].uv for l in p.loop_indices]
        ua=abs((uv[1][0]-uv[0][0])*(uv[2][1]-uv[0][1])-(uv[2][0]-uv[0][0])*(uv[1][1]-uv[0][1]))/2
        if a<2e-10 or ua<1e-12: r.append((round(c.x,4),round(c.z,4),round(c.y,4),"A%.1e"%a,"UV%.1e"%ua))
print("DEG",len(r)); print("DEGEX",r[:25])
