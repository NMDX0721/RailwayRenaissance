# usage: blender -b -P t1_section.py -- runtime.blend outprefix
# True geometric cross-sections of the dentition: planes are bisected in bmesh (outer half removed), the cut is capped (holes_fill) and the caps get a flat "section" colour.
# Renders: sagittal (x=0, midline) + sagittal through the right first molar region (x=-? ) + coronal through the molars (y plane) at A=0.
import bpy, bmesh, sys, math
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0]); pre = a[1]
sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 24; sc.render.resolution_x = 900; sc.render.resolution_y = 600
for o in list(bpy.data.objects):
    if o.type == "MESH" and not o.name.startswith(("Suiyue_Teeth", "Suiyue_Gum", "Tooth_", "Gum_")): bpy.data.objects.remove(o)
cap = bpy.data.materials.new("cap"); cap.diffuse_color = (.9, .35, .1, 1); cap.use_nodes = True; cap.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (.95, .45, .12, 1)
def section(name, plane_co, plane_no, cam_loc, tgt, lens=85, size=0.08):
    bpy.ops.wm.open_mainfile(filepath=a[0])
    for o in list(bpy.data.objects):
        if o.type == "MESH" and not o.name.startswith(("Suiyue_Teeth", "Suiyue_Gum", "Tooth_", "Gum_")): bpy.data.objects.remove(o)
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 24; sc.render.resolution_x = 900; sc.render.resolution_y = 600
    cm = bpy.data.materials.new("cap2"); cm.use_nodes = True; cm.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (.95, .42, .1, 1); cm.node_tree.nodes["Principled BSDF"].inputs[2].default_value = .8
    # evaluate (armature/shape keys) -> world space -> bisect (camera-side half removed) -> cap the cut loops (holes_fill) with a flat "cap" colour
    bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get()
    for o in [o for o in bpy.data.objects if o.type == "MESH"]:
        nm = o.data.copy()
        nm.materials.append(cm); ci = len(nm.materials) - 1
        bm = bmesh.new(); bm.from_mesh(nm); bm.transform(o.matrix_world)
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-7, plane_co=plane_co, plane_no=plane_no, clear_outer=True, clear_inner=False)
        edges = [e for e in bm.edges if e.is_boundary]
        nfill = 0
        if edges:
            # split the boundary edges into connected loops and cap every loop separately with its own face
            seen = set(); comps = []
            adj = {}
            for e in edges:
                for v in e.verts: adj.setdefault(v.index, []).append(e)
            for e in edges:
                if e.index in seen: continue
                stack = [e]; comp = []
                while stack:
                    c = stack.pop()
                    if c.index in seen: continue
                    seen.add(c.index); comp.append(c)
                    for v in c.verts:
                        for n2 in adj[v.index]:
                            if n2.index not in seen: stack.append(n2)
                comps.append(comp)
            for comp in comps:
                made = []
                try: made = bmesh.ops.holes_fill(bm, edges=comp, sides=0)["faces"]
                except Exception: made = []
                if not made:
                    try: made = bmesh.ops.triangle_fill(bm, edges=comp, use_beauty=True)["geom"]; made = [g for g in made if isinstance(g, bmesh.types.BMFace)]
                    except Exception: made = []
                for f in made: f.material_index = ci; nfill += 1
        bm.normal_update(); bm.to_mesh(nm); bm.free()
        o.modifiers.clear()
        if o.data.shape_keys: o.shape_key_clear()
        o.parent = None; o.matrix_world = __import__("mathutils").Matrix.Identity(4); o.data = nm
        import numpy as _np; _v = _np.array([v.co[:] for v in nm.vertices]); print("CUT", o.name, "boundary edges", len(edges), "cap faces", nfill, "verts", len(_v), "bbox", _v.min(0).round(3) if len(_v) else None, _v.max(0).round(3) if len(_v) else None)
    w = bpy.data.worlds.new("w"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.8, .82, .85, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.6; sc.world = w
    sc.view_settings.view_transform = "Standard"; sc.view_settings.exposure = -2.2
    for o in [o for o in bpy.data.objects if o.type == "MESH"]:
        for m in o.data.materials:
            if m and m.use_nodes and not m.name.startswith("cap"):
                for nd in m.node_tree.nodes:
                    if nd.type == "BSDF_PRINCIPLED":
                        nd.inputs[0].default_value = (0.86, 0.80, 0.66, 1) if ("Teeth" in o.name or o.name.startswith("Tooth_")) else (0.85, 0.35, 0.36, 1)
                        for l in list(m.node_tree.links):
                            if l.to_node == nd and l.to_socket.name in ("Base Color",): m.node_tree.links.remove(l)
    C = Vector(tgt)
    for n, loc, e in (("k", Vector(cam_loc) + Vector((0, 0, .03)), 1.1), ("f", Vector(cam_loc) + Vector((0, 0.05, -.03)), 0.4)):
        l = bpy.data.lights.new(n, "AREA"); l.energy = e; l.size = .15; lo = bpy.data.objects.new(n, l); sc.collection.objects.link(lo); lo.location = loc; lo.rotation_euler = (C - loc).to_track_quat("-Z", "Y").to_euler()
    cam = bpy.data.cameras.new("c"); cam.lens = lens; co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); co.location = cam_loc; co.rotation_euler = (C - Vector(cam_loc)).to_track_quat("-Z", "Y").to_euler(); sc.camera = co
    sc.render.filepath = f"{pre}_{name}.png"; bpy.ops.render.render(write_still=True); print("SECTION", name)
# world frame: face looks -Y; teeth centre (0,-0.0725,1.484)
section("axial_upper_crown", Vector((0, 0, 1.4885)), Vector((0, 0, 1)), (0, -0.0625, 1.60), (0, -0.0625, 1.4885), 85)
section("axial_lower_crown", Vector((0, 0, 1.4795)), Vector((0, 0, 1)), (0, -0.0625, 1.59), (0, -0.0625, 1.4795), 85)
section("sagittal_molar", Vector((0.0165, 0, 0)), Vector((-1, 0, 0)), (-0.18, -0.052, 1.488), (0.0165, -0.052, 1.488), 120)
section("sagittal_incisor", Vector((0.0027, 0, 0)), Vector((-1, 0, 0)), (-0.20, -0.0725, 1.484), (0.0027, -0.0725, 1.484), 120)
