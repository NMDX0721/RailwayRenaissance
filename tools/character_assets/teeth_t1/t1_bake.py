# usage: blender -b -P t1_bake.py -- runtime.blend outdir   -> outdir/Suiyue_Teeth_T1_AO.png, Suiyue_Gum_T1_AO.png (Cycles AO bake of the real runtime meshes, both arches + gums occlude each other)
import bpy, sys, os
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0]); out = a[1]
for o in list(bpy.data.objects):
    if o.type == "MESH" and not o.name.startswith(("Suiyue_Teeth", "Suiyue_Gum")): bpy.data.objects.remove(o)
sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = int(os.environ.get("AO_SAMPLES", "48"))
sc.cycles.bake_type = "AO" if hasattr(sc.cycles, "bake_type") else "AO"
sc.cycles.ao_bounces_render = 0
def bake(names, imgname):
    im = bpy.data.images.new(imgname, 2048, 2048, alpha=False); im.generated_color = (1, 1, 1, 1)
    for n in names:
        o = bpy.data.objects[n]; m = o.data.materials[0]; m.use_nodes = True; nt = m.node_tree
        for x in list(nt.nodes):
            if x.type == "TEX_IMAGE": nt.nodes.remove(x)
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = im; nt.nodes.active = t
    bpy.ops.object.select_all(action="DESELECT")
    for n in names: bpy.data.objects[n].select_set(True)
    bpy.context.view_layer.objects.active = bpy.data.objects[names[0]]
    bpy.ops.object.bake(type="AO", margin=6, use_clear=True)
    im.filepath_raw = f"{out}/{imgname}.png"; im.file_format = "PNG"; im.save()
    print("BAKED", imgname)
# all four occluders must be in the same bake pass for mutual occlusion; per-image bake with selected objects, others still occlude
bake(["Suiyue_Teeth_Upper", "Suiyue_Teeth_Lower"], "Suiyue_Teeth_T1_AO")
bake(["Suiyue_Gum_Upper", "Suiyue_Gum_Lower"], "Suiyue_Gum_T1_AO")
