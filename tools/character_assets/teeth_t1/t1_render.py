# usage: blender -b -P t1_render.py -- file.blend outprefix [views comma list] [mode clay|color]
# Cycles CPU renders of the actual Blender assets. Views: name:camX,camY,camZ,tgtX,tgtY,tgtZ,lensmm  (metres) or preset names.
import bpy, sys, math, os
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]; f = a[0]; pre = a[1]
views = a[2] if len(a) > 2 else "front"; mode = a[3] if len(a) > 3 else "color"
hide = os.environ.get("HIDE", "").split(",")
bpy.ops.wm.open_mainfile(filepath=f); sc = bpy.context.scene
for o in list(bpy.data.objects):
    if o.type in ("LIGHT", "CAMERA"): bpy.data.objects.remove(o)
    elif o.type == "MESH" and any(h and h in o.name for h in hide): o.hide_render = True; o.hide_viewport = True
for kv in filter(None, os.environ.get("SK", "").split(",")):
    kk, vv = kv.split("=")
    for o in bpy.data.objects:
        if o.type == "MESH" and o.data.shape_keys and kk in o.data.shape_keys.key_blocks: o.data.shape_keys.key_blocks[kk].value = float(vv)
def mat(name, col, rough, spec=0.5):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = col; b.inputs["Roughness"].default_value = rough
    for k in ("Specular IOR Level", "Specular"):
        if k in b.inputs: b.inputs[k].default_value = spec
    return m
mt = mat("tm", (0.95, 0.92, 0.84, 1), 0.28); mg = mat("gm", (0.86, 0.40, 0.42, 1), 0.45); mc = mat("cl", (.7, .68, .66, 1), .5)
for o in bpy.data.objects:
    if o.type != "MESH": continue
    if o.name.startswith("Suiyue_Body") or o.name.startswith("Suiyue_Hair"):
        if o.name.startswith("Suiyue_Hair"): o.hide_render = True
        else:
            o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get("skin") or mat("skin", (0.80, 0.62, 0.55, 1), 0.6)); 
        continue
    if mode == "clay": mats = [mc]
    elif "Gum" in o.name: mats = [mg]
    else: mats = [mt]
    o.data.materials.clear(); o.data.materials.append(mats[0])
sc.render.engine = "CYCLES"; sc.cycles.samples = int(os.environ.get("SAMPLES", "32")); sc.cycles.use_denoising = False; sc.cycles.device = "CPU"
sc.render.resolution_x = int(os.environ.get("RW", "900")); sc.render.resolution_y = int(os.environ.get("RH", "700"))
w = bpy.data.worlds.new("w"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.85, .86, .88, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .6; sc.world = w
sc.view_settings.view_transform = "Standard"; sc.view_settings.exposure = float(os.environ.get("EXPO", "0"))
C = Vector((0, -0.065, 1.484))
def light(n, loc, e, size):
    l = bpy.data.lights.new(n, "AREA"); l.energy = e; l.size = size; o = bpy.data.objects.new(n, l); sc.collection.objects.link(o); o.location = loc
    o.rotation_euler = (C - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
light("key", C + Vector((-.15, -.2, .2)), 0.9, .15); light("fill", C + Vector((.2, -.15, .02)), 0.35, .2); light("top", C + Vector((0, -.02, .25)), 0.4, .15)
P = {  # name: cam xyz, target xyz, lens(mm)
 "front": (0, -0.20, 1.484, 0, -0.07, 1.484, 85), "front34": (-0.08, -0.17, 1.495, 0, -0.07, 1.484, 85),
 "upper_occ": (0, -0.06, 1.40, 0, -0.065, 1.488, 85), "lower_occ": (0, -0.06, 1.57, 0, -0.065, 1.479, 85),
 "side": (-0.20, -0.065, 1.484, 0, -0.065, 1.484, 85), "back_in": (0, -0.02, 1.486, 0, -0.075, 1.484, 40),
 "back_in_hi": (-0.012, -0.045, 1.490, 0.003, -0.075, 1.484, 35), "back_in_lo": (0.012, -0.045, 1.478, -0.003, -0.075, 1.484, 35),
 "molar_L": (-0.045, -0.030, 1.496, -0.014, -0.055, 1.485, 60), "incisor": (0, -0.12, 1.489, 0, -0.075, 1.487, 85),
 "gum_join": (0.01, -0.12, 1.493, 0.002, -0.0745, 1.489, 100),
}
for v in views.split(","):
    if ":" in v:
        n, rest = v.split(":"); p = [float(x) for x in rest.split("/")]
    else: n = v; p = P[v]
    cam = bpy.data.cameras.new(n); cam.lens = p[6]; cam.clip_start = float(os.environ.get("CLIP", "0.002")); co = bpy.data.objects.new(n, cam); sc.collection.objects.link(co)
    if os.environ.get('CAMLIGHT'):
        cl = bpy.data.lights.new('cl' + n, 'AREA'); cl.energy = float(os.environ['CAMLIGHT']); cl.size = .2; clo = bpy.data.objects.new('cl' + n, cl); sc.collection.objects.link(clo); clo.location = Vector(p[:3]) + (Vector(p[:3]) - Vector(p[3:6])).normalized() * 0.02 + Vector((0, 0, 0.03)); clo.rotation_euler = (Vector(p[3:6]) - clo.location).to_track_quat('-Z', 'Y').to_euler()
    co.location = p[:3]; co.rotation_euler = (Vector(p[3:6]) - Vector(p[:3])).to_track_quat("-Z", "Y").to_euler(); sc.camera = co
    sc.render.filepath = f"{pre}_{n}.png"; bpy.ops.render.render(write_still=True)
print("RENDERED")
