"""
Blender 5.2 procedural & modifier-based rebuild for Suiyue's modular underwear
(Suiyue_Bra, Suiyue_Panty) and clean anime hair (Suiyue_Hair).
All geometry is built in world space, transformed to local space, shrinkwrapped/solidified
via Blender modifiers, and weighted cleanly to the 77-bone Armature.
"""

import math
import bpy
import bmesh
import mathutils


def _ensure_collection_link(obj, ref_obj):
    for col in ref_obj.users_collection:
        if obj.name not in col.objects:
            col.objects.link(obj)
    if not obj.users_collection:
        bpy.context.scene.collection.objects.link(obj)


def _set_uniform_color_attr(me, rgba=(0.0, 0.0, 0.0, 1.0)):
    for ca in list(me.color_attributes):
        me.color_attributes.remove(ca)
    ca = me.color_attributes.new(name="Color", type="BYTE_COLOR", domain="CORNER")
    for loop in ca.data:
        loop.color = rgba


def _make_torso_proxy(body_obj):
    """Create temporary torso+pelvis-only copy of Suiyue_Body (arms/hands deleted) for clean SHRINKWRAP."""
    proxy = body_obj.copy()
    proxy.data = body_obj.data.copy()
    proxy.name = "_TempTorsoProxy"
    proxy.data.name = "_TempTorsoProxy"
    _ensure_collection_link(proxy, body_obj)
    if proxy.data.shape_keys is not None:
        proxy.shape_key_clear()

    mw = proxy.matrix_world
    bm = bmesh.new()
    bm.from_mesh(proxy.data)
    bm.faces.ensure_lookup_table()
    del_faces = []
    for f in bm.faces:
        fc = mw @ f.calc_center_median()
        if (abs(fc.x) > 0.142 and fc.z > 0.94) or (abs(fc.x) > 0.168 and fc.z < 0.96):
            del_faces.append(f)
    if del_faces:
        bmesh.ops.delete(bm, geom=del_faces, context="FACES")
    bm.to_mesh(proxy.data)
    bm.free()
    proxy.data.update()
    return proxy


def _apply_underwear_modifiers(obj, body_obj, arm_obj, weight_fn):
    proxy = _make_torso_proxy(body_obj)
    try:
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)

        sw1 = obj.modifiers.new("SW1", "SHRINKWRAP")
        sw1.target = proxy
        sw1.wrap_method = "NEAREST_SURFACEPOINT"
        sw1.wrap_mode = "OUTSIDE_SURFACE"
        sw1.offset = 0.0044
        bpy.ops.object.modifier_apply(modifier=sw1.name)

        sm = obj.modifiers.new("Smooth", "SMOOTH")
        sm.factor = 0.5
        sm.iterations = 2
        bpy.ops.object.modifier_apply(modifier=sm.name)

        sw2 = obj.modifiers.new("SW2", "SHRINKWRAP")
        sw2.target = proxy
        sw2.wrap_method = "NEAREST_SURFACEPOINT"
        sw2.wrap_mode = "OUTSIDE_SURFACE"
        sw2.offset = 0.0040
        bpy.ops.object.modifier_apply(modifier=sw2.name)

        sol = obj.modifiers.new("Solidify", "SOLIDIFY")
        sol.thickness = 0.0022
        sol.offset = 1.0
        sol.use_rim = True
        bpy.ops.object.modifier_apply(modifier=sol.name)
    finally:
        proxy_me = proxy.data
        bpy.data.objects.remove(proxy, do_unlink=True)
        bpy.data.meshes.remove(proxy_me, do_unlink=True)

    weight_fn(obj, arm_obj)

    for p in obj.data.polygons:
        p.use_smooth = True
    _set_uniform_color_attr(obj.data, (0.0, 0.0, 0.0, 1.0))

    obj.parent = arm_obj
    obj.matrix_parent_inverse = arm_obj.matrix_world.inverted()
    arm_mod = obj.modifiers.new("Armature", "ARMATURE")
    arm_mod.object = arm_obj
    arm_mod.use_vertex_groups = True


def _assign_bra_weights(obj, arm_obj):
    """Assign strict analytic torso-only weights (zero arm/forearm/hand bones)."""
    me = obj.data
    mw = obj.matrix_world
    b_names = [
        "mixamorig:Spine1", "mixamorig:Spine2",
        "Breast_L", "Breast_R",
        "mixamorig:LeftShoulder", "mixamorig:RightShoulder",
    ]
    vgs = {n: (obj.vertex_groups.get(n) or obj.vertex_groups.new(name=n)) for n in b_names}

    for v in me.vertices:
        wp = mw @ v.co
        x, y, z = wp.x, wp.y, wp.z
        w = {}
        # Base spine blend
        s2 = min(1.0, max(0.0, (z - 1.11) / 0.07))
        w["mixamorig:Spine1"] = 1.0 - s2
        w["mixamorig:Spine2"] = s2

        # Breast physics weight on front cups
        if y < -0.105 and 1.125 <= z <= 1.245 and 0.008 <= abs(x) <= 0.115:
            cup_w = 0.55 * min(1.0, (-0.105 - y) / 0.06)
            b_tag = "Breast_L" if x >= 0.0 else "Breast_R"
            w[b_tag] = cup_w
            w["mixamorig:Spine2"] = max(0.0, w["mixamorig:Spine2"] - cup_w)

        # Smooth shoulder strap blend only above z > 1.28
        if z > 1.28:
            sh_w = min(0.55, (z - 1.28) / 0.055 * 0.55)
            sh_tag = "mixamorig:LeftShoulder" if x >= 0.0 else "mixamorig:RightShoulder"
            w[sh_tag] = sh_w
            w["mixamorig:Spine2"] = max(0.0, w["mixamorig:Spine2"] - sh_w)

        tot = sum(w.values())
        for bn, bv in w.items():
            if bv > 1e-4:
                vgs[bn].add([v.index], bv / max(tot, 1e-8), "REPLACE")


def _assign_panty_weights(obj, arm_obj):
    """Assign strict analytic pelvis-only weights (zero arm/forearm/hand bones)."""
    me = obj.data
    mw = obj.matrix_world
    b_names = ["mixamorig:Hips", "mixamorig:LeftUpLeg", "mixamorig:RightUpLeg"]
    vgs = {n: (obj.vertex_groups.get(n) or obj.vertex_groups.new(name=n)) for n in b_names}

    for v in me.vertices:
        wp = mw @ v.co
        x, z = wp.x, wp.z
        w = {"mixamorig:Hips": 1.0}
        if z < 0.845 and abs(x) > 0.02:
            leg_w = min(0.35, ((0.845 - z) / 0.045) * 0.35) * min(1.0, (abs(x) - 0.02) / 0.04)
            leg_tag = "mixamorig:LeftUpLeg" if x >= 0.0 else "mixamorig:RightUpLeg"
            w[leg_tag] = leg_w
            w["mixamorig:Hips"] = 1.0 - leg_w
        for bn, bv in w.items():
            if bv > 1e-4:
                vgs[bn].add([v.index], bv, "REPLACE")


def _add_quad_grid(bm, uv_lay, pts_grid, inv_mw):
    """pts_grid: rows x cols of world-space Vector/tuple. Returns created faces."""
    rows = len(pts_grid)
    cols = len(pts_grid[0])
    verts = [[bm.verts.new(inv_mw @ mathutils.Vector(pts_grid[r][c])) for c in range(cols)] for r in range(rows)]
    faces = []
    for r in range(rows - 1):
        for c in range(cols - 1):
            f = bm.faces.new((verts[r][c], verts[r][c + 1], verts[r + 1][c + 1], verts[r + 1][c]))
            f.smooth = True
            u0, u1 = c / float(cols - 1), (c + 1) / float(cols - 1)
            v0, v1 = r / float(rows - 1), (r + 1) / float(rows - 1)
            uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
            for loop, uv in zip(f.loops, uvs):
                loop[uv_lay].uv = uv
            faces.append(f)
    return faces


def build_clean_bra(body_obj, arm_obj):
    """Construct clean, symmetrical quad-topology anime bra shrinkwrapped to Suiyue_Body."""
    me = bpy.data.meshes.new("Suiyue_Bra")
    obj = bpy.data.objects.new("Suiyue_Bra", me)
    obj.matrix_world = body_obj.matrix_world.copy()
    _ensure_collection_link(obj, body_obj)

    inv_mw = obj.matrix_world.inverted()
    bm = bmesh.new()
    uv_lay = bm.loops.layers.uv.new("UVMap")

    # Left & Right balconette/triangle cups (14 cols x 10 rows each)
    for sign in (1.0, -1.0):
        grid = []
        for r in range(11):
            vt = r / 10.0  # 0 bottom -> 1 top
            row = []
            for c in range(15):
                ut = c / 14.0  # 0 inner -> 1 outer
                x_inner = 0.008 + 0.004 * vt
                x_outer = 0.104 - 0.020 * (vt ** 1.4)
                x = sign * (x_inner + (x_outer - x_inner) * ut)

                # Smooth upper neckline dipping slightly at inner/outer, rising to strap apex at ut=0.62
                apex_arch = math.exp(-((ut - 0.62) / 0.28) ** 2)
                z_bot = 1.132 + 0.012 * (1.0 - math.sin(ut * math.pi))
                z_top = 1.198 + 0.038 * apex_arch + 0.010 * ut
                z = z_bot + (z_top - z_bot) * vt

                # Wrap around chest depth (apex forward -Y around ut=0.45, vt=0.35)
                cup_bulge = math.sin(ut * math.pi) * math.sin(vt * math.pi)
                y = -0.156 - 0.044 * cup_bulge + 0.088 * (ut ** 2.2)
                row.append((x, y, z))
            if sign < 0:
                row.reverse()
            grid.append(row)
        _add_quad_grid(bm, uv_lay, grid, inv_mw)

    # Center bridge connecting inner cups
    bridge = []
    for r in range(5):
        vt = r / 4.0
        row = []
        for c in range(5):
            ut = c / 4.0
            x = -0.012 + 0.024 * ut
            z = 1.142 + 0.028 * vt
            y = -0.168 + 0.006 * (1.0 - abs(2.0 * ut - 1.0))
            row.append((x, y, z))
        bridge.append(row)
    _add_quad_grid(bm, uv_lay, bridge, inv_mw)

    # Smooth wrap-around back band (28 cols x 4 rows) connecting outer cup wings around back
    band = []
    for r in range(5):
        vt = r / 4.0
        z = 1.140 + 0.028 * vt
        row = []
        for c in range(29):
            ut = c / 28.0
            # Angle from +130 deg (left side-front) around back (+Y) to -130 deg (right side-front)
            ang = math.radians(126.0 - 252.0 * ut)
            rx, ry = 0.118, 0.095
            cx, cy = 0.004, -0.072
            x = cx + rx * math.sin(ang)
            y = cy + ry * math.cos(ang)
            row.append((x, y, z))
        band.append(row)
    _add_quad_grid(bm, uv_lay, band, inv_mw)

    # Two clean shoulder straps (24 rows x 3 cols)
    for sign in (1.0, -1.0):
        p0 = mathutils.Vector((sign * 0.068, -0.155, 1.230))
        p1 = mathutils.Vector((sign * 0.074, -0.125, 1.305))
        p2 = mathutils.Vector((sign * 0.072, -0.055, 1.335))
        p3 = mathutils.Vector((sign * 0.064, 0.020, 1.162))
        strap = []
        for r in range(25):
            t = r / 24.0
            u = 1.0 - t
            c_pt = (u * u * u) * p0 + 3 * (u * u * t) * p1 + 3 * (u * t * t) * p2 + (t * t * t) * p3
            row = []
            for c in range(4):
                w = (c / 3.0 - 0.5) * 0.011
                row.append((c_pt.x + w, c_pt.y, c_pt.z))
            if sign < 0:
                row.reverse()
            strap.append(row)
        _add_quad_grid(bm, uv_lay, strap, inv_mw)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()

    _apply_underwear_modifiers(obj, body_obj, arm_obj, _assign_bra_weights)
    print(f"[CleanBra] Built {obj.name}: verts={len(obj.data.vertices)}, polys={len(obj.data.polygons)}")
    return obj


def build_clean_panty(body_obj, arm_obj):
    """Construct clean, symmetrical quad-topology anime panty shrinkwrapped to Suiyue_Body."""
    me = bpy.data.meshes.new("Suiyue_Panty")
    obj = bpy.data.objects.new("Suiyue_Panty", me)
    obj.matrix_world = body_obj.matrix_world.copy()
    _ensure_collection_link(obj, body_obj)

    inv_mw = obj.matrix_world.inverted()
    bm = bmesh.new()
    uv_lay = bm.loops.layers.uv.new("UVMap")

    # Front V-panel (14 cols x 10 rows)
    front = []
    for r in range(11):
        vt = r / 10.0  # 0 gusset -> 1 waist
        row = []
        for c in range(15):
            ut = c / 14.0  # 0 right -> 1 left
            sx = ut * 2.0 - 1.0  # -1..+1
            half_w = 0.028 + 0.118 * (vt ** 0.85)
            x = sx * half_w
            z_top = 0.892 + 0.016 * (sx * sx)
            z = 0.806 + (z_top - 0.806) * vt
            y = -0.075 - 0.095 * math.sqrt(vt) + 0.045 * (sx * sx) * vt
            row.append((x, y, z))
        front.append(row)
    _add_quad_grid(bm, uv_lay, front, inv_mw)

    # Back panel (16 cols x 10 rows)
    back = []
    for r in range(11):
        vt = r / 10.0  # 0 gusset -> 1 waist
        row = []
        for c in range(17):
            ut = c / 16.0
            sx = ut * 2.0 - 1.0
            half_w = 0.028 + 0.122 * (vt ** 0.72)
            x = sx * half_w
            z_top = 0.916 - 0.008 * (1.0 - sx * sx)
            z = 0.806 + (z_top - 0.806) * vt
            y = -0.075 + 0.122 * math.sin(vt * math.pi * 0.55) - 0.032 * (sx * sx) * vt
            row.append((x, y, z))
        back.append(row)
    _add_quad_grid(bm, uv_lay, back, inv_mw)

    # Left & Right hip bands (14 cols x 3 rows) joining front and back smoothly around hips
    for sign in (1.0, -1.0):
        hip = []
        for r in range(4):
            vt = r / 3.0
            z = 0.898 + 0.018 * vt
            row = []
            for c in range(15):
                ut = c / 14.0  # 0 front edge -> 1 back edge
                ang = math.radians(38.0 + 104.0 * ut)  # front-side -> side -> back-side
                x = sign * (0.140 + 0.022 * math.sin(ut * math.pi))
                y = -0.125 + 0.155 * ut
                row.append((x, y, z))
            if sign < 0:
                row.reverse()
            hip.append(row)
        _add_quad_grid(bm, uv_lay, hip, inv_mw)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()

    _apply_underwear_modifiers(obj, body_obj, arm_obj, _assign_panty_weights)
    print(f"[CleanPanty] Built {obj.name}: verts={len(obj.data.vertices)}, polys={len(obj.data.polygons)}")
    return obj


def _add_hair_ribbon(bm, uv_lay, col_lay, deform_lay, vg_map, pts, widths, depths, sides=6, weight_fn=None):
    """Sweep a smooth, tapered 6-sided crescent anime hair strand along control points `pts`."""
    n_ctrl = len(pts)
    vecs = [mathutils.Vector(p) for p in pts]

    # Sample smooth Catmull-Rom / quadratic-like polyline with 2x subdivisions
    samples = []
    segs = max(8, (n_ctrl - 1) * 4)
    for i in range(segs + 1):
        t_global = (i / float(segs)) * (n_ctrl - 1)
        idx = min(n_ctrl - 2, int(t_global))
        lt = t_global - idx
        p0 = vecs[max(0, idx - 1)]
        p1 = vecs[idx]
        p2 = vecs[idx + 1]
        p3 = vecs[min(n_ctrl - 1, idx + 2)]
        # Catmull-Rom spline
        t2 = lt * lt
        t3 = t2 * lt
        pos = 0.5 * (
            (2.0 * p1)
            + (-p0 + p2) * lt
            + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2
            + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3
        )
        t_norm = i / float(segs)
        w = widths[0] * (1.0 - t_norm) + widths[1] * t_norm
        d = depths[0] * (1.0 - t_norm) + depths[1] * t_norm
        # Smooth root-to-tip anime taper
        taper = math.sin(min(1.0, t_norm * 3.8 + 0.18) * math.pi * 0.5) * ((1.0 - t_norm) ** 0.55)
        samples.append((pos, t_norm, max(0.0005, w * taper), max(0.0004, d * taper)))

    # Crescent/diamond 6-vertex profile
    profile = [(1.0, 0.0), (0.48, 0.72), (-0.48, 0.72), (-1.0, 0.0), (-0.45, -0.35), (0.45, -0.35)]
    head_center = mathutils.Vector((0.005, -0.082, 1.472))

    rings = []
    for i in range(len(samples) - 1):
        pos, t_norm, rw, rd = samples[i]
        p_prev = samples[max(0, i - 1)][0]
        p_next = samples[min(len(samples) - 1, i + 1)][0]
        tan = (p_next - p_prev).normalized()

        outward = (pos - head_center)
        outward.z *= 0.35
        if outward.length < 1e-4:
            outward = mathutils.Vector((0.0, -1.0, 0.0))
        else:
            outward.normalize()

        side_dir = tan.cross(outward)
        if side_dir.length < 1e-4:
            side_dir = mathutils.Vector((1.0, 0.0, 0.0))
        else:
            side_dir.normalize()
        depth_dir = side_dir.cross(tan).normalized()

        ring = []
        w_dict = weight_fn(pos, t_norm) if weight_fn else {"mixamorig:Head": 1.0}
        for k, (px, py) in enumerate(profile):
            w_pt = pos + side_dir * (px * rw) + depth_dir * (py * rd)
            v = bm.verts.new(w_pt)
            dv = v[deform_lay]
            for bname, bw in w_dict.items():
                if bw > 1e-4 and bname in vg_map:
                    dv[vg_map[bname]] = bw
            ring.append(v)
        rings.append((ring, t_norm))

    tip_pos = samples[-1][0]
    tip_v = bm.verts.new(tip_pos)
    tip_w = weight_fn(tip_pos, 1.0) if weight_fn else {"mixamorig:Head": 1.0}
    for bname, bw in tip_w.items():
        if bw > 1e-4 and bname in vg_map:
            tip_v[deform_lay][vg_map[bname]] = bw

    faces = []
    for i in range(len(rings) - 1):
        r0, t0 = rings[i]
        r1, t1 = rings[i + 1]
        for k in range(sides):
            kn = (k + 1) % sides
            f = bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))
            f.smooth = True
            u0, u1 = k / float(sides), (k + 1) / float(sides)
            for loop, uv in zip(f.loops, [(u0, t0), (u1, t0), (u1, t1), (u0, t1)]):
                loop[uv_lay].uv = uv
                loop[col_lay] = (0.0, 1.0, 0.0, 1.0)
            faces.append(f)

    last_ring, t_last = rings[-1]
    for k in range(sides):
        kn = (k + 1) % sides
        f = bm.faces.new((last_ring[k], last_ring[kn], tip_v))
        f.smooth = True
        u0, u1 = k / float(sides), (k + 1) / float(sides)
        for loop, uv in zip(f.loops, [(u0, t_last), (u1, t_last), (0.5, 1.0)]):
            loop[uv_lay].uv = uv
            loop[col_lay] = (0.0, 1.0, 0.0, 1.0)
        faces.append(f)
    return faces


def build_clean_anime_hair(arm_obj):
    """Build a completely new, clean Blender quad-ribbon anime hair mesh for Suiyue."""
    me = bpy.data.meshes.new("Suiyue_Hair")
    obj = bpy.data.objects.new("Suiyue_Hair", me)
    obj.matrix_world = arm_obj.matrix_world.copy()
    _ensure_collection_link(obj, arm_obj)

    bone_names = [
        "mixamorig:Head",
        "Hair_Front_L_01", "Hair_Front_L_02",
        "Hair_Front_R_01", "Hair_Front_R_02",
        "Hair_Back_LL_01", "Hair_Back_LL_02", "Hair_Back_LL_03",
        "Hair_Back_L_01", "Hair_Back_L_02", "Hair_Back_L_03",
        "Hair_Back_C_01", "Hair_Back_C_02", "Hair_Back_C_03",
        "Hair_Back_R_01", "Hair_Back_R_02", "Hair_Back_R_03",
        "Hair_Back_RR_01", "Hair_Back_RR_02", "Hair_Back_RR_03",
    ]
    vg_map = {}
    for bn in bone_names:
        vg_map[bn] = obj.vertex_groups.new(name=bn).index

    inv_mw = obj.matrix_world.inverted()
    bm = bmesh.new()
    uv_lay = bm.loops.layers.uv.new("UVMap")
    col_lay = bm.loops.layers.color.new("Color")
    deform_lay = bm.verts.layers.deform.new()

    # 1. Inner Scalp Cap (fitted dome, open over face/eyes so zero poke-through)
    cap_res = bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=18, radius=1.0)
    cap_verts = cap_res["verts"]
    for v in cap_verts:
        wx = 0.005 + v.co.x * 0.098
        wy = -0.078 + v.co.y * 0.106
        wz = 1.488 + v.co.z * 0.108
        v.co = mathutils.Vector((wx, wy, wz))
        v[deform_lay][vg_map["mixamorig:Head"]] = 1.0
    del_cap = [
        f for f in bm.faces
        if (f.calc_center_median().y < -0.148 and f.calc_center_median().z < 1.522)
        or (f.calc_center_median().z < 1.385)
    ]
    if del_cap:
        bmesh.ops.delete(bm, geom=del_cap, context="FACES")
    for f in bm.faces:
        f.smooth = True
        for loop in f.loops:
            loop[uv_lay].uv = (0.5, 0.25)
            loop[col_lay] = (0.0, 1.0, 0.0, 1.0)

    def front_weight_fn(side_tag):
        def fn(pos, t):
            if t < 0.30:
                return {"mixamorig:Head": 1.0}
            elif t < 0.65:
                a = (t - 0.30) / 0.35
                return {"mixamorig:Head": 1.0 - a, f"Hair_Front_{side_tag}_01": a}
            else:
                a = (t - 0.65) / 0.35
                return {f"Hair_Front_{side_tag}_01": 1.0 - a, f"Hair_Front_{side_tag}_02": a}
        return fn

    def back_weight_fn(pos, t):
        # Azimuth angle around head back (+Y)
        dx = pos.x - 0.005
        dy = max(0.02, pos.y + 0.078)
        ang_deg = math.degrees(math.atan2(dx, dy))  # + left, - right
        # Map azimuth to 5 back chains: RR (-70..-45), R (-45..-15), C (-15..+15), L (+15..+45), LL (+45..+70)
        centers = [("RR", -58.0), ("R", -28.0), ("C", 0.0), ("L", 28.0), ("LL", 58.0)]
        raw = [(tag, max(0.0, 1.0 - abs(ang_deg - c) / 34.0)) for tag, c in centers]
        tot = sum(w for _, w in raw)
        if tot < 1e-4:
            raw = [("LL" if ang_deg > 0 else "RR", 1.0)]
            tot = 1.0
        horiz = [(tag, w / tot) for tag, w in raw if w > 1e-3]

        z = pos.z
        out = {}
        if z >= 1.42:
            out["mixamorig:Head"] = 1.0
        elif z >= 1.24:
            a = (1.42 - z) / 0.18
            out["mixamorig:Head"] = 1.0 - a
            for tag, hw in horiz:
                out[f"Hair_Back_{tag}_01"] = a * hw
        elif z >= 1.06:
            a = (1.24 - z) / 0.18
            for tag, hw in horiz:
                out[f"Hair_Back_{tag}_01"] = (1.0 - a) * hw
                out[f"Hair_Back_{tag}_02"] = a * hw
        else:
            a = min(1.0, (1.06 - z) / 0.18)
            for tag, hw in horiz:
                out[f"Hair_Back_{tag}_02"] = (1.0 - a) * hw
                out[f"Hair_Back_{tag}_03"] = a * hw
        return out

    # 2. Crown Volume Strands (14 strands arching from center part over top & sides)
    for i in range(7):
        s_frac = (i + 0.5) / 7.0
        for sign in (1.0, -1.0):
            x_off = sign * (0.015 + 0.065 * s_frac)
            y_back = -0.105 + 0.145 * s_frac
            pts = [
                (0.005 + sign * 0.006, -0.102 + 0.03 * s_frac, 1.592),
                (0.005 + x_off * 0.65, -0.102 + 0.06 * s_frac, 1.602 - 0.015 * s_frac),
                (0.005 + x_off * 1.15, y_back, 1.545 - 0.03 * s_frac),
                (0.005 + x_off * 1.22, y_back + 0.04, 1.445 - 0.02 * s_frac),
            ]
            _add_hair_ribbon(bm, uv_lay, col_lay, deform_lay, vg_map, pts, (0.022, 0.012), (0.012, 0.006), sides=6)

    # 3. Center-Parted Front Curtain Bangs (10 strands, >=10mm clear in front of eyes)
    bang_specs = [
        # (side_sign, start_x, mid_x, tip_x, tip_z, y_fwd, w_root, w_tip)
        (1.0,  0.008, 0.032, 0.056, 1.482, -0.196, 0.011, 0.003),
        (1.0,  0.014, 0.048, 0.074, 1.445, -0.198, 0.012, 0.003),
        (1.0,  0.022, 0.064, 0.086, 1.408, -0.194, 0.013, 0.003),
        (1.0,  0.030, 0.076, 0.094, 1.380, -0.186, 0.012, 0.003),
        (1.0,  0.004, 0.016, 0.022, 1.498, -0.195, 0.007, 0.002),
        (-1.0, 0.008, 0.032, 0.056, 1.482, -0.196, 0.011, 0.003),
        (-1.0, 0.014, 0.048, 0.074, 1.445, -0.198, 0.012, 0.003),
        (-1.0, 0.022, 0.064, 0.086, 1.408, -0.194, 0.013, 0.003),
        (-1.0, 0.030, 0.076, 0.094, 1.380, -0.186, 0.012, 0.003),
        (-1.0, 0.004, 0.016, 0.022, 1.498, -0.195, 0.007, 0.002),
    ]
    for sgn, sx, mx, tx, tz, yf, wr, wt in bang_specs:
        tag = "L" if sgn > 0 else "R"
        pts = [
            (0.005 + sgn * sx, -0.132, 1.578),
            (0.005 + sgn * (sx * 0.5 + mx * 0.5), yf + 0.025, 1.545),
            (0.005 + sgn * mx, yf, 1.505),
            (0.005 + sgn * tx, yf + 0.012, tz),
        ]
        _add_hair_ribbon(bm, uv_lay, col_lay, deform_lay, vg_map, pts, (wr, wt), (0.006, 0.002), sides=6, weight_fn=front_weight_fn(tag))

    # 4. Cheek-Framing Side Locks (6 strands, 3 per side cascading past collarbones)
    for sgn in (1.0, -1.0):
        tag = "L" if sgn > 0 else "R"
        for k, (xo, yo, tz) in enumerate([(0.092, -0.158, 1.245), (0.104, -0.136, 1.268), (0.086, -0.170, 1.292)]):
            pts = [
                (0.005 + sgn * (xo * 0.72), -0.118, 1.552),
                (0.005 + sgn * (xo * 1.02), yo, 1.465),
                (0.005 + sgn * (xo * 1.06), yo + 0.008, 1.375),
                (0.005 + sgn * (xo * 0.92), yo - 0.014, tz),
            ]
            _add_hair_ribbon(bm, uv_lay, col_lay, deform_lay, vg_map, pts, (0.013, 0.003), (0.008, 0.003), sides=6, weight_fn=front_weight_fn(tag))

    # 5. Voluminous Layered Wavy Back Hair (38 strands across inner, mid & outer tiers)
    tiers = [
        # (count, radius_scale, z_end_base, wave_amp, w_root)
        (14, 0.96, 0.905, 0.018, 0.024),
        (14, 1.08, 0.940, 0.026, 0.022),
        (10, 1.18, 0.985, 0.032, 0.018),
    ]
    for tier_idx, (cnt, r_sc, z_bot, w_amp, w_root) in enumerate(tiers):
        for i in range(cnt):
            frac = i / float(max(1, cnt - 1))
            ang = math.radians(-118.0 + 236.0 * frac)
            phase = tier_idx * 1.1 + i * 0.85
            r0 = 0.088 * r_sc
            r_mid = 0.128 * r_sc
            r_low = 0.145 * r_sc
            cx, cy = 0.005, -0.072

            def pt_at(rad, z, wv):
                px = cx + (rad + wv) * math.sin(ang)
                py = cy + (rad + wv) * math.cos(ang)
                return (px, py, z)

            pts = [
                pt_at(r0 * 0.75, 1.555, 0.0),
                pt_at(r0, 1.440, w_amp * 0.4 * math.sin(phase)),
                pt_at(r_mid, 1.290, w_amp * math.sin(phase + 1.4)),
                pt_at(r_low, 1.140, -w_amp * math.sin(phase + 2.8)),
                pt_at(r_low * 0.95, z_bot + 0.07 * math.sin(i * 1.7), w_amp * 0.8 * math.sin(phase + 4.2)),
            ]
            _add_hair_ribbon(bm, uv_lay, col_lay, deform_lay, vg_map, pts, (w_root, 0.004), (0.011, 0.003), sides=6, weight_fn=back_weight_fn)

    # Transform all vertices from world space into local space
    for v in bm.verts:
        v.co = inv_mw @ v.co

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()

    obj.parent = arm_obj
    obj.matrix_parent_inverse = arm_obj.matrix_world.inverted()
    arm_mod = obj.modifiers.new("Armature", "ARMATURE")
    arm_mod.object = arm_obj
    arm_mod.use_vertex_groups = True

    print(f"[CleanHair] Built {obj.name}: verts={len(obj.data.vertices)}, polys={len(obj.data.polygons)}")
    return obj
