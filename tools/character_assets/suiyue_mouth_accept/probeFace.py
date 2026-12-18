import sys, bpy
src=sys.argv[sys.argv.index("--")+1]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
b=bpy.data.objects["Suiyue_Body"]; Mw=b.matrix_world; R=Mw.to_3x3(); me=b.data
uv=me.uv_layers.active.data
me.calc_normals_split() if hasattr(me,"calc_normals_split") else None
for p in me.polygons:
    c=Mw@p.center
    if abs(c.x-0.0119)<.0006 and abs(c.z-1.4973)<.0006 and c.y<-.07:
        print("FACE",p.index,p.vertices[:], [tuple(round(x,5) for x in Mw@me.vertices[v].co) for v in p.vertices])
        print("UV",[tuple(round(x,4) for x in uv[l].uv) for l in p.loop_indices])
        print("LN",[tuple(round(x,2) for x in (R@me.corner_normals[l].vector)) if hasattr(me,"corner_normals") else None for l in p.loop_indices])
        print("PN",tuple(round(x,2) for x in R@p.normal), "smooth",p.use_smooth, "mat",p.material_index)
