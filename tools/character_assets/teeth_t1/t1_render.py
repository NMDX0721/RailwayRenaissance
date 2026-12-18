# usage: blender -b -P t1_render.py -- file.blend outprefix [views comma list] [mode clay|color]
# Cycles CPU renders of the actual Blender assets. Views: name:camX,camY,camZ,tgtX,tgtY,tgtZ,lensmm  (metres) or preset names.
import bpy, sys, math, os
from mathutils import Vector, Matrix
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
if os.environ.get("DIAG"):
    mt = mat("tm", (0.9, 0.1, 0.1, 1), 0.6); mg = mat("gm", (0.1, 0.5, 0.9, 1), 0.6); mc = mt
else: mt = None
if mt is None: mt = mat("tm", (0.95, 0.92, 0.84, 1), 0.28); mg = mat("gm", (0.86, 0.40, 0.42, 1), 0.45); mc = mat("cl", (.7, .68, .66, 1), .5)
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
DM = os.environ.get("DMODE", "")
if DM:
    import bmesh
    from mathutils.bvhtree import BVHTree
    def emis(name, col):
        m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
        for n in list(nt.nodes): nt.nodes.remove(n)
        e = nt.nodes.new("ShaderNodeEmission"); e.inputs[0].default_value = col; o = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(e.outputs[0], o.inputs[0]); return m
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and not o.hide_render and ("Teeth" in o.name or "Gum" in o.name)]
    if DM == "wire":
        for o in meshes:
            w = o.modifiers.new("w", "WIREFRAME"); w.thickness = 0.00004; w.use_replace = False; w.material_offset = 1
            o.data.materials.append(emis("wl", (0.02, 0.02, 0.02, 1)))
    elif DM == "inter":
        up = {j: [o for o in meshes if j in o.name and "Teeth" in o.name] for j in ("Upper", "Lower")}
        pts = []
        for j in ("Upper", "Lower"):
            T = next(o for o in meshes if j in o.name and "Teeth" in o.name); G = next(o for o in meshes if j in o.name and "Gum" in o.name)
            gb = BVHTree.FromPolygons([G.matrix_world @ v.co for v in G.data.vertices], [tuple(p.vertices) for p in G.data.polygons])
            tv = [T.matrix_world @ v.co for v in T.data.vertices]
            for e in T.data.edges:
                a, b = tv[e.vertices[0]], tv[e.vertices[1]]; d = b - a; L = d.length
                if L < 1e-9: continue
                h = gb.ray_cast(a, d.normalized(), L)
                if h[0] is not None: pts.append(h[0].copy())
        print("INTER points", len(pts))
        bm = bmesh.new()
        for p in pts: bmesh.ops.create_cube(bm, size=0.00018, matrix=Matrix.Translation(p))
        me = bpy.data.meshes.new("ip"); bm.to_mesh(me); ob = bpy.data.objects.new("ip", me); sc.collection.objects.link(ob); me.materials.append(emis("ig", (0.1, 1.0, 0.1, 1)))
    elif DM == "section":
        px = float(os.environ.get("SECX", "0.0019"))
        def secmat(col):
            m = bpy.data.materials.new("sec"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
            pr = nt.nodes.new("ShaderNodeBsdfPrincipled"); pr.inputs["Base Color"].default_value = col; pr.inputs["Roughness"].default_value = 0.4
            em = nt.nodes.new("ShaderNodeEmission"); em.inputs[0].default_value = (0.95, 0.45, 0.15, 1); em.inputs[1].default_value = 1.0
            g = nt.nodes.new("ShaderNodeNewGeometry"); mx = nt.nodes.new("ShaderNodeMixShader"); out = nt.nodes.new("ShaderNodeOutputMaterial")
            nt.links.new(g.outputs["Backfacing"], mx.inputs[0]); nt.links.new(pr.outputs[0], mx.inputs[1]); nt.links.new(em.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], out.inputs[0]); return m
        for o in meshes:
            bm = bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world)
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(px, 0, 0), plane_no=(1, 0, 0), clear_outer=True)
            me = bpy.data.meshes.new(o.name + "_s"); bm.to_mesh(me); bm.free()
            for p in me.polygons: p.use_smooth = True
            me.materials.append(secmat((0.86, 0.40, 0.42, 1) if "Gum" in o.name else (0.95, 0.92, 0.84, 1)))
            ob = bpy.data.objects.new(o.name + "_s", me); sc.collection.objects.link(ob); o.hide_render = True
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
