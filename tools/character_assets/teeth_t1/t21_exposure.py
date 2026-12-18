# usage: blender -b -P t21_exposure.py -- runtime.blend   : what the camera sees through the mouth (front view along +Y) per column x and per Mouth_A weight
import bpy, sys, numpy as np
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
sc = bpy.context.scene
for o in bpy.data.objects:
    if o.name.startswith("Suiyue_Hair"): o.hide_viewport = True
cols = [("incisor 11", 2.7), ("lateral 12", 7.4), ("canine 13", 11.2), ("premolar 14", 13.2), ("premolar 15", 14.6), ("molar 16", 16.0)]
print("EXPO columns = visible height (mm) in front view; tooth/gum of the UPPER arch, tooth of the LOWER arch")
for w in (0, 0.25, 0.5, 0.75, 1.0):
    for o in bpy.data.objects:
        if o.type == "MESH" and o.data.shape_keys:
            for k in o.data.shape_keys.key_blocks[1:]: k.value = w if k.name == "Mouth_A" else 0.0
    bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get()
    out = []
    for nm, x in cols:
        cnt = {"Suiyue_Teeth_Upper": 0, "Suiyue_Gum_Upper": 0, "Suiyue_Teeth_Lower": 0, "Suiyue_Gum_Lower": 0, "Suiyue_Body": 0}
        for z in np.arange(1470.0, 1500.0, 0.05):
            ok, loc, n, i, ob, mw = sc.ray_cast(dg, Vector((x * 1e-3, -0.4, z * 1e-3)), Vector((0, 1, 0)))
            if ok and ob.name in cnt: cnt[ob.name] += 0.05
        out.append(f"{nm}: T{cnt['Suiyue_Teeth_Upper']:.1f} G{cnt['Suiyue_Gum_Upper']:.1f} | lowT {cnt['Suiyue_Teeth_Lower']:.1f}")
    print(f"EXPO A={w:.2f}  " + " ; ".join(out))
