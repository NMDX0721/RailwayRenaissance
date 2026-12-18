"""Wufeng Corridor V2 Modular 3D Asset Kit built in Blender 5.2.2 LTS.

Authoring convention (identical to tools/passenger/build_rear_corner.py & tools/ato_track/build_track_module.py):
  All geometry helpers take Unity-frame coordinates (x = +Right, y = +Up, z = -TrackForward s),
  converted to Blender coordinates via u2b(x, y, z) = (x, -z, y) before bmesh emission.
  FBX export uses axis_forward='-Z', axis_up='Y', bake_space_transform=True so every vertex
  lands in Unity 1:1 unchanged without mirroring.

Run:
  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" --background --python tools/world_assets/build_wufeng_world_kit.py
"""
import math
import random
import sys
from pathlib import Path
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / "Assets" / "Models" / "World"
BLEND_DIR = ROOT / "tools" / "world_assets" / "blend"
OUT_DIR.mkdir(parents=True, exist_ok=True)
BLEND_DIR.mkdir(parents=True, exist_ok=True)

MAT_DEFS = [
    ("Mat_Granite", (0.48, 0.47, 0.44)),
    ("Mat_Plaster", (0.86, 0.81, 0.72)),
    ("Mat_Tile", (0.24, 0.26, 0.30)),
    ("Mat_Timber", (0.42, 0.26, 0.16)),
    ("Mat_Steel", (0.22, 0.25, 0.29)),
    ("Mat_Concrete", (0.58, 0.57, 0.54)),
    ("Mat_Tactile", (0.95, 0.80, 0.16)),
    ("Mat_EnamelBlue", (0.08, 0.23, 0.44)),
    ("Mat_WhitePaint", (0.92, 0.91, 0.87)),
    ("Mat_RedSignal", (0.78, 0.11, 0.09)),
    ("Mat_GreenSignal", (0.10, 0.62, 0.28)),
    ("Mat_AmberSignal", (0.90, 0.56, 0.10)),
    ("Mat_LampWarm", (1.00, 0.88, 0.66)),
    ("Mat_WindowLit", (0.96, 0.74, 0.42)),
    ("Mat_Bark", (0.34, 0.24, 0.18)),
    ("Mat_SakuraLight", (0.98, 0.78, 0.84)),
    ("Mat_SakuraDeep", (0.92, 0.62, 0.72)),
    ("Mat_Pine", (0.12, 0.26, 0.14)),
    ("Mat_Broadleaf", (0.23, 0.39, 0.15)),
    ("Mat_BroadleafDark", (0.16, 0.29, 0.12)),
    ("Mat_Tea", (0.22, 0.43, 0.16)),
    ("Mat_TeaDark", (0.14, 0.30, 0.11)),
    ("Mat_Bamboo", (0.76, 0.60, 0.36)),
    ("Mat_TunnelVoid", (0.02, 0.02, 0.025)),
    ("Mat_SignWufeng", (0.09, 0.24, 0.42)),
    ("Mat_SignChashan", (0.09, 0.24, 0.42)),
    ("Mat_SignWufengWall", (0.08, 0.21, 0.36)),
    ("Mat_ClockFace", (0.94, 0.90, 0.82)),
    ("Mat_RockGorge", (0.34, 0.33, 0.31)),
    ("Mat_Brick", (0.50, 0.28, 0.22)),
    ("Mat_Terracotta", (0.66, 0.32, 0.19)),
    ("Mat_StoneBlock", (0.56, 0.53, 0.48)),
    ("Mat_Timetable", (0.86, 0.82, 0.72)),
    ("Mat_SignWhistle", (0.94, 0.93, 0.88)),
    ("Mat_SignSpeed45", (0.94, 0.93, 0.88)),
    ("Mat_SignSpeedEnd", (0.94, 0.93, 0.88)),
    ("Mat_SignGradeUp12", (0.94, 0.93, 0.88)),
    ("Mat_SignGradeUp7", (0.94, 0.93, 0.88)),
    ("Mat_SignCurveK2100", (0.94, 0.93, 0.88)),
]


# station area (building exterior, platform section, bench, lamp) lives in its own module
sys.path.insert(0, str(Path(__file__).resolve().parent))
import station_area  # noqa: E402

EXTRA_MATS = [
    ("Mat_TimberDark", (0.27, 0.16, 0.10)),
    ("Mat_FieldStoneA", (0.60, 0.55, 0.47)),
    ("Mat_FieldStoneB", (0.49, 0.45, 0.40)),
    ("Mat_FieldStoneC", (0.69, 0.62, 0.52)),
    ("Mat_RoofTileA", (0.68, 0.30, 0.18)),
    ("Mat_RoofTileB", (0.54, 0.22, 0.14)),
    ("Mat_RoofTileC", (0.76, 0.39, 0.22)),
    ("Mat_TinPatch", (0.60, 0.63, 0.64)),
    ("Mat_MossPatch", (0.45, 0.46, 0.22)),
    ("Mat_PaintBlue", (0.27, 0.41, 0.56)),
    ("Mat_PaintBlueDark", (0.18, 0.28, 0.41)),
    ("Mat_LampGreen", (0.14, 0.28, 0.23)),
    ("Mat_Mortar", (0.40, 0.36, 0.32)),
    ("Mat_PaverA", (0.66, 0.59, 0.55)),
    ("Mat_PaverB", (0.58, 0.51, 0.49)),
    ("Mat_PaverC", (0.72, 0.65, 0.57)),
    ("Mat_ExtPlaster", (0.93, 0.80, 0.62)),
    ("Mat_StoneTrim", (0.70, 0.60, 0.48)),
    ("Mat_ExtGlass", (0.62, 0.42, 0.22)),
]
MAT_DEFS = MAT_DEFS + EXTRA_MATS


def u2b(x: float, y: float, z: float) -> Vector:
    """Convert Unity local coordinates (x=Right, y=Up, z=-s) into Blender XYZ.
    Note: Blender FBX (axis_forward='-Z', axis_up='Y') maps RH->LH by negating FBX X in Unity,
    so authoring Blender X = -x restores exact 1:1 (x, y, z) in Unity!
    """
    return Vector((-x, -z, y))


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = {}
    for name, rgb in MAT_DEFS:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf is not None:
            bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
        mats[name] = m
    return mats


def ensure_mat_slot(bm: bmesh.types.BMesh, obj_mats: list, mat) -> int:
    for idx, m in enumerate(obj_mats):
        if m == mat:
            return idx
    obj_mats.append(mat)
    return len(obj_mats) - 1


def add_box(bm: bmesh.types.BMesh, center_u, size_u, mat_idx: int, rot_euler_u=(0.0, 0.0, 0.0)):
    cx, cy, cz = center_u
    sx, sy, sz = size_u
    hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
    corners_u = [
        (-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
        (-hx, -hy,  hz), (hx, -hy,  hz), (hx, hy,  hz), (-hx, hy,  hz),
    ]
    rx, ry, rz = rot_euler_u
    rot_m = Euler((rx, ry, rz), "XYZ").to_matrix() if (rx or ry or rz) else None
    verts = []
    for px, py, pz in corners_u:
        p = rot_m @ Vector((px, py, pz)) if rot_m is not None else Vector((px, py, pz))
        verts.append(bm.verts.new(u2b(p.x, p.y, p.z) + u2b(cx, cy, cz)))
    face_ids = [
        (0, 3, 2, 1),
        (4, 5, 6, 7),
        (0, 1, 5, 4),
        (2, 3, 7, 6),
        (1, 2, 6, 5),
        (3, 0, 4, 7),
    ]
    faces = []
    for ids in face_ids:
        f = bm.faces.new([verts[i] for i in ids])
        f.material_index = mat_idx
        faces.append(f)
    return faces


def add_quad_u(bm: bmesh.types.BMesh, pts_u, mat_idx: int, uvs=None):
    verts = [bm.verts.new(u2b(*p)) for p in pts_u]
    f = bm.faces.new(verts)
    f.material_index = mat_idx
    if uvs is not None:
        uv_layer = bm.loops.layers.uv.verify()
        for loop, uv in zip(f.loops, uvs):
            loop[uv_layer].uv = uv
    return f


def add_prism_extrude(bm: bmesh.types.BMesh, profile_xy_or_yz, axis: str, c0: float, c1: float, mat_idx: int):
    """Extrude closed 2D polygon along Unity axis ('x', 'y', or 'z')."""
    n = len(profile_xy_or_yz)
    ring0, ring1 = [], []
    for a, b in profile_xy_or_yz:
        if axis == "z":
            p0, p1 = (a, b, c0), (a, b, c1)
        elif axis == "x":
            p0, p1 = (c0, b, a), (c1, b, a)
        else:  # y
            p0, p1 = (a, c0, b), (a, c1, b)
        ring0.append(bm.verts.new(u2b(*p0)))
        ring1.append(bm.verts.new(u2b(*p1)))
    bm.faces.new(list(reversed(ring0))).material_index = mat_idx
    bm.faces.new(ring1).material_index = mat_idx
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new([ring0[i], ring0[j], ring1[j], ring1[i]]).material_index = mat_idx


def add_tapered_cylinder_u(bm: bmesh.types.BMesh, base_u, top_u, r0: float, r1: float, sides: int, mat_idx: int, cap=True):
    b_p = u2b(*base_u)
    t_p = u2b(*top_u)
    axis = t_p - b_p
    length = axis.length
    if length < 1e-5:
        return
    z_dir = axis / length
    up_ref = Vector((1, 0, 0)) if abs(z_dir.z) > 0.9 else Vector((0, 0, 1))
    x_dir = up_ref.cross(z_dir).normalized()
    y_dir = z_dir.cross(x_dir).normalized()
    ring0, ring1 = [], []
    for i in range(sides):
        ang = 2.0 * math.pi * i / sides
        c, s = math.cos(ang), math.sin(ang)
        d = x_dir * c + y_dir * s
        ring0.append(bm.verts.new(b_p + d * r0))
        ring1.append(bm.verts.new(t_p + d * r1))
    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new([ring0[i], ring0[j], ring1[j], ring1[i]]).material_index = mat_idx
    if cap:
        if r0 > 1e-4:
            bm.faces.new(list(reversed(ring0))).material_index = mat_idx
        if r1 > 1e-4:
            bm.faces.new(ring1).material_index = mat_idx


def add_organic_cluster(bm: bmesh.types.BMesh, center_u, radii_u, seed: int, subdiv: int, mat_idx: int, jitter: float = 0.22):
    """Create an organic displaced faceted foliage/blossom cluster (never a bare sphere)."""
    tmp = bmesh.new()
    bmesh.ops.create_icosphere(tmp, subdivisions=subdiv, radius=1.0)
    rng = random.Random(seed)
    cx, cy, cz = center_u
    rx, ry, rz = radii_u
    vert_map = {}
    for v in tmp.verts:
        # Coherent low-frequency + fine wobble so clusters feel leafy, not spherical
        w = (
            1.0
            + jitter * 0.65 * math.sin(v.co.x * 2.7 + seed) * math.cos(v.co.y * 2.3)
            + jitter * 0.45 * (rng.random() * 2.0 - 1.0)
        )
        pu = (cx + v.co.x * rx * w, cy + v.co.y * ry * w, cz + v.co.z * rz * w)
        vert_map[v] = bm.verts.new(u2b(*pu))
    for f in tmp.faces:
        nf = bm.faces.new([vert_map[v] for v in f.verts])
        nf.material_index = mat_idx
    tmp.free()


def apply_box_uv(bm: bmesh.types.BMesh, scale: float = 1.0, skip_faces=None):
    uv_layer = bm.loops.layers.uv.verify()
    skip = skip_faces or set()
    for f in bm.faces:
        if f in skip:
            continue
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for lp in f.loops:
            c = lp.vert.co
            a, b = {0: (c.y, c.z), 1: (c.x, c.z), 2: (c.x, c.y)}[ax]
            lp[uv_layer].uv = (a / scale, b / scale)


def finish_mesh_object(name: str, bm: bmesh.types.BMesh, obj_mats: list, parent=None, loc_u=(0.0, 0.0, 0.0), box_uv_scale: float = 1.0, skip_uv_faces=None, flat_faces=False, split_sharp=True, canopy_center_u=None, canopy_exclude_mats=None):
    skip_set = set(skip_uv_faces) if skip_uv_faces else set()
    solid_faces = [f for f in bm.faces if f not in skip_set]
    if solid_faces:
        bmesh.ops.recalc_face_normals(bm, faces=solid_faces)
    bm.normal_update()
    apply_box_uv(bm, scale=box_uv_scale, skip_faces=skip_set)
    # Split sharp architectural/box corners (> 35 deg) before smooth shading so right angles never blur/bleed
    if split_sharp:
        sharp_edges = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0.0) > 0.61]
        if sharp_edges:
            bmesh.ops.split_edges(bm, edges=sharp_edges)
    for f in bm.faces:
        f.smooth = not flat_faces
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    for m in obj_mats:
        mesh.materials.append(m)
    if canopy_center_u is not None:
        center_b = Vector(u2b(*canopy_center_u))
        excl = set(canopy_exclude_mats) if canopy_exclude_mats else set()
        mesh.calc_normals_split() if hasattr(mesh, "calc_normals_split") else None
        loop_normals = []
        for poly in mesh.polygons:
            is_excl = poly.material_index in excl
            for li in poly.loop_indices:
                v_co = mesh.vertices[mesh.loops[li].vertex_index].co
                if is_excl:
                    loop_normals.append(poly.normal)
                else:
                    d = v_co - center_b
                    n = d.normalized() if d.length > 1e-4 else Vector((0.0, 0.0, 1.0))
                    # Blend 75% spherical canopy normal + 25% face normal for soft anime cel-shading
                    blended = (n * 0.75 + poly.normal * 0.25).normalized()
                    loop_normals.append(blended)
        if loop_normals:
            mesh.normals_split_custom_set(loop_normals)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    obj.location = u2b(*loc_u)
    return obj


def export_fbx_and_blend(stem: str):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.data.objects:
        if obj.type in {"MESH", "EMPTY"}:
            obj.select_set(True)
    fbx_path = OUT_DIR / f"{stem}.fbx"
    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=True,
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        object_types={"EMPTY", "MESH"},
        mesh_smooth_type="FACE",
        path_mode="COPY",
        embed_textures=False,
    )
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND_DIR / f"{stem}.blend"))


def add_bevel_roof(bm: bmesh.types.BMesh, base_y: float, w: float, d: float, h: float, overhang_x: float, overhang_z: float, ridge_len: float, mat_tile: int, mat_timber: int, eave_drop: float = 0.22):
    """Pitched hipped/gabled Jiangnan tile roof with curved lower eaves, wooden fascia & rafters."""
    hw = (w + overhang_x) * 0.5
    hd = (d + overhang_z) * 0.5
    rl = ridge_len * 0.5
    mid_x = hw * 0.58
    mid_y = base_y + h * 0.42
    eave_y = base_y - eave_drop

    # Build continuous sloped faceted hip roof skin (solid thickness 0.14m)
    # 4 corner eave points, 4 mid-slope points, 2 ridge points
    e0, e1, e2, e3 = (-hw, eave_y, -hd), (hw, eave_y, -hd), (hw, eave_y, hd), (-hw, eave_y, hd)
    m0, m1, m2, m3 = (-mid_x, mid_y, -hd * 0.62), (mid_x, mid_y, -hd * 0.62), (mid_x, mid_y, hd * 0.62), (-mid_x, mid_y, hd * 0.62)
    r0, r1 = (0.0, base_y + h, -rl), (0.0, base_y + h, rl)

    # Outer tile top quads + thickness under-soffit
    verts_top = [bm.verts.new(u2b(*p)) for p in (e0, e1, e2, e3, m0, m1, m2, m3, r0, r1)]
    verts_bot = [bm.verts.new(u2b(p[0], p[1] - 0.14, p[2])) for p in (e0, e1, e2, e3, m0, m1, m2, m3, r0, r1)]

    quads = [
        (0, 1, 5, 4), (4, 5, 8, 8),  # south hip
        (1, 2, 6, 5), (5, 6, 9, 8),  # east slope
        (2, 3, 7, 6), (6, 7, 9, 9),  # north hip
        (3, 0, 4, 7), (7, 4, 8, 9),  # west slope
    ]
    for q in quads:
        pts = []
        for idx in q:
            if verts_top[idx] not in pts:
                pts.append(verts_top[idx])
        if len(pts) >= 3:
            bm.faces.new(pts).material_index = mat_tile
        pts_b = []
        for idx in q:
            if verts_bot[idx] not in pts_b:
                pts_b.append(verts_bot[idx])
        if len(pts_b) >= 3:
            bm.faces.new(list(reversed(pts_b))).material_index = mat_timber

    # Close perimeter eaves fascia
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new([verts_bot[i], verts_bot[j], verts_top[j], verts_top[i]]).material_index = mat_timber

    # Ridge beam & upturned end finials
    add_box(bm, (0.0, base_y + h + 0.06, 0.0), (0.22, 0.18, ridge_len + 0.25), mat_timber)
    for sz in (-1, 1):
        add_box(bm, (0.0, base_y + h + 0.18, sz * (rl + 0.12)), (0.26, 0.26, 0.26), mat_tile)


# ===================================================================== Builders
def build_wufeng_station(mats):
    """Wufeng Village Station (W1, K0+000) per wufeng_station_arch_ref_v1.jpg:
    weathered stone-block walls, stepped granite plinth & steps, terracotta red clay tile gable roof
    with brick chimney, cantilevered canopy with steel brackets, timetable board, wall plaque, & wall clock.
    """
    bm = bmesh.new()
    om = []
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    m_stblk = ensure_mat_slot(bm, om, mats["Mat_StoneBlock"])
    m_tera = ensure_mat_slot(bm, om, mats["Mat_Terracotta"])
    m_brik = ensure_mat_slot(bm, om, mats["Mat_Brick"])
    m_timb = ensure_mat_slot(bm, om, mats["Mat_Timber"])
    m_stee = ensure_mat_slot(bm, om, mats["Mat_Steel"])
    m_win = ensure_mat_slot(bm, om, mats["Mat_WindowLit"])
    m_lamp = ensure_mat_slot(bm, om, mats["Mat_LampWarm"])
    m_blue = ensure_mat_slot(bm, om, mats["Mat_EnamelBlue"])
    m_signw = ensure_mat_slot(bm, om, mats["Mat_SignWufengWall"])
    m_tmtbl = ensure_mat_slot(bm, om, mats["Mat_Timetable"])
    m_clk = ensure_mat_slot(bm, om, mats["Mat_ClockFace"])
    m_plas = ensure_mat_slot(bm, om, mats["Mat_Plaster"])
    m_wht = ensure_mat_slot(bm, om, mats["Mat_WhitePaint"])
    m_red = ensure_mat_slot(bm, om, mats["Mat_RedSignal"])
    m_grn = ensure_mat_slot(bm, om, mats["Mat_GreenSignal"])
    m_amb = ensure_mat_slot(bm, om, mats["Mat_AmberSignal"])

    w, l, wall_h = 5.4, 14.6, 3.35
    wt = 0.26
    floor_y = 0.16
    tx = -w * 0.5
    exterior, clock_at = station_area.build_station_exterior(sys.modules[__name__], mats)
    skip_uv = set()
    # raised planked floor, partition with its archway, ceiling tie beams
    add_box(bm, (0.0, 0.145, 0.0), (w - wt * 1.6, 0.04, l - wt * 1.6), m_timb)
    add_box(bm, (-1.62, floor_y + (wall_h - floor_y) * 0.5, 0.0), (1.64, wall_h - floor_y, 0.16), m_stblk)
    add_box(bm, (1.62, floor_y + (wall_h - floor_y) * 0.5, 0.0), (1.64, wall_h - floor_y, 0.16), m_stblk)
    add_box(bm, (0.0, 2.80, 0.0), (1.60, 1.10, 0.16), m_stblk)
    add_box(bm, (-0.80, 1.21, 0.0), (0.08, 2.10, 0.20), m_timb)
    add_box(bm, (0.80, 1.21, 0.0), (0.08, 2.10, 0.20), m_timb)
    add_box(bm, (0.0, 2.24, 0.0), (1.68, 0.10, 0.20), m_timb)
    for bz in (-4.8, -2.4, 2.4, 4.8):
        add_box(bm, (0.0, 3.06, bz), (w - 2 * wt, 0.16, 0.18), m_timb)

    # ---- Walkable 3D Interior Shell & Refined Props (Component-by-Component Upgrade) ----
    # 0) Interior warm plaster lining + timber wainscoting & baseboard + ceiling slats
    in_x = w * 0.5 - wt - 0.012
    in_z = l * 0.5 - wt - 0.012
    add_box(bm, (in_x, 2.24, 0.0), (0.024, 2.16, l - 2 * wt - 0.04), m_plas)
    add_box(bm, (in_x - 0.008, 0.66, 0.0), (0.028, 1.00, l - 2 * wt - 0.04), m_timb)
    add_box(bm, (in_x - 0.016, 1.16, 0.0), (0.036, 0.05, l - 2 * wt - 0.04), m_timb)
    for sz in (-1, 1):
        add_box(bm, (0.0, 2.24, sz * in_z), (w - 2 * wt - 0.04, 2.16, 0.024), m_plas)
        add_box(bm, (0.0, 0.66, sz * (in_z - 0.008)), (w - 2 * wt - 0.04, 1.00, 0.028), m_timb)
        add_box(bm, (0.0, 1.16, sz * (in_z - 0.016)), (w - 2 * wt - 0.04, 0.05, 0.036), m_timb)
    add_box(bm, (-in_x, 2.24, -3.98), (0.024, 2.16, 6.08), m_plas)
    add_box(bm, (-in_x + 0.008, 0.66, -3.98), (0.028, 1.00, 6.08), m_timb)
    add_box(bm, (-in_x, 2.24, 4.34), (0.024, 2.16, 5.36), m_plas)
    add_box(bm, (-in_x + 0.008, 0.66, 4.34), (0.028, 1.00, 5.36), m_timb)
    # Cream plaster ceiling (y=3.16, cleanly hiding exterior stringcourse) + perimeter crown molding
    add_box(bm, (0.0, 3.16, 0.0), (w - 2 * wt, 0.06, l - 2 * wt), m_plas)
    add_box(bm, (in_x - 0.02, 3.11, 0.0), (0.06, 0.08, l - 2 * wt), m_timb)
    add_box(bm, (-in_x + 0.02, 3.11, 0.0), (0.06, 0.08, l - 2 * wt), m_timb)
    for sz in (-1, 1):
        add_box(bm, (0.0, 3.11, sz * (in_z - 0.02)), (w - 2 * wt, 0.08, 0.06), m_timb)
    # Interior framed windows & soft curtains on West wall (matching exterior positions) + North wall window
    for dz in (-4.8, -2.5, 2.5, 4.8):
        add_box(bm, (-in_x + 0.028, 1.74, dz), (0.04, 1.26, 1.44), m_timb)
        add_box(bm, (-in_x + 0.036, 1.74, dz), (0.03, 1.12, 1.28), m_win)
        add_box(bm, (-in_x + 0.055, 1.08, dz), (0.10, 0.06, 1.54), m_timb)
        add_box(bm, (-in_x + 0.065, 2.42, dz), (0.04, 0.05, 1.66), m_stee)
        add_box(bm, (-in_x + 0.055, 1.74, dz - 0.58), (0.05, 1.24, 0.24), m_wht)
        add_box(bm, (-in_x + 0.055, 1.74, dz + 0.58), (0.05, 1.24, 0.24), m_wht)
    # North wall window above dispatch area (x=-0.35, z=+in_z)
    add_box(bm, (-0.35, 1.82, in_z - 0.028), (1.36, 1.18, 0.04), m_timb)
    add_box(bm, (-0.35, 1.82, in_z - 0.036), (1.20, 1.04, 0.03), m_win)
    add_box(bm, (-0.35, 1.21, in_z - 0.055), (1.46, 0.06, 0.10), m_timb)
    add_box(bm, (-0.35, 2.46, in_z - 0.065), (1.56, 0.05, 0.04), m_stee)
    add_box(bm, (-0.90, 1.82, in_z - 0.055), (0.24, 1.16, 0.05), m_wht)
    add_box(bm, (0.20, 1.82, in_z - 0.055), (0.24, 1.16, 0.05), m_wht)

    # 1) Dispatch Desk (x=0.60, z=3.20): twin pedestals, drawers + metal pulls, beveled top, rotary phone, green-shade lamp, timetable & armchair
    dx, dz = 0.60, 3.20
    add_box(bm, (dx, floor_y + 0.63, dz), (1.24, 0.05, 2.10), m_timb)
    add_box(bm, (dx, floor_y + 0.30, dz - 0.72), (1.06, 0.60, 0.56), m_timb)
    add_box(bm, (dx, floor_y + 0.30, dz + 0.72), (1.06, 0.60, 0.56), m_timb)
    add_box(bm, (dx + 0.42, floor_y + 0.30, dz), (0.10, 0.56, 0.90), m_timb)
    for pz in (dz - 0.72, dz + 0.72):
        for dy in (0.16, 0.36, 0.52):
            add_box(bm, (dx - 0.54, floor_y + dy, pz), (0.03, 0.12, 0.46), m_timb)
            add_box(bm, (dx - 0.565, floor_y + dy, pz), (0.02, 0.025, 0.12), m_stee)
    add_box(bm, (dx - 0.10, floor_y + 0.662, dz + 0.12), (0.48, 0.012, 0.64), m_wht)
    add_box(bm, (dx - 0.24, floor_y + 0.72, dz - 0.48), (0.10, 0.12, 0.10), m_blue)
    add_box(bm, (dx + 0.18, floor_y + 0.71, dz - 0.62), (0.20, 0.10, 0.22), m_stee)
    add_box(bm, (dx + 0.18, floor_y + 0.78, dz - 0.62), (0.08, 0.05, 0.24), m_stee)
    add_box(bm, (dx + 0.28, floor_y + 0.68, dz + 0.55), (0.22, 0.05, 0.22), m_stee)
    add_box(bm, (dx + 0.32, floor_y + 0.85, dz + 0.55), (0.04, 0.34, 0.04), m_stee)
    add_box(bm, (dx + 0.24, floor_y + 1.00, dz + 0.55), (0.28, 0.10, 0.28), m_grn)
    add_box(bm, (dx + 0.24, floor_y + 0.94, dz + 0.55), (0.12, 0.06, 0.12), m_lamp)
    cx, cz = 1.48, 3.20
    add_box(bm, (cx, floor_y + 0.44, cz), (0.48, 0.05, 0.48), m_timb)
    for lx in (-0.20, 0.20):
        for lz in (-0.20, 0.20):
            add_box(bm, (cx + lx, floor_y + 0.22, cz + lz), (0.05, 0.44, 0.05), m_timb)
    add_box(bm, (cx + 0.21, floor_y + 0.72, cz), (0.05, 0.52, 0.48), m_timb)
    add_box(bm, (cx, floor_y + 0.62, cz - 0.22), (0.44, 0.04, 0.05), m_timb)
    add_box(bm, (cx, floor_y + 0.62, cz + 0.22), (0.44, 0.04, 0.05), m_timb)

    # Mouse Desk Ramp (slatted timber ramp with cleats + stepped railway manuals)
    add_box(bm, (-0.38, floor_y + 0.33, 3.88), (0.98, 0.04, 0.28), m_timb, rot_euler_u=(0.0, 0.0, 0.64))
    for ci in range(5):
        t_c = -0.36 + ci * 0.18
        add_box(bm, (-0.38 + t_c * 0.80, floor_y + 0.35 + t_c * 0.60, 3.88), (0.025, 0.022, 0.26), m_stee, rot_euler_u=(0.0, 0.0, 0.64))
    add_box(bm, (-0.08, floor_y + 0.07, 3.88), (0.36, 0.14, 0.28), m_red)
    add_box(bm, (-0.06, floor_y + 0.20, 3.88), (0.32, 0.12, 0.26), m_blue)

    # 2) Strategy Board (East wall, z=4.60): molded wood frame, chalk ledge, grid lines, colored status cards
    bx = in_x - 0.04
    add_box(bm, (bx, 1.68, 4.60), (0.06, 1.18, 1.88), m_timb)
    add_box(bm, (bx - 0.03, 1.68, 4.60), (0.03, 0.98, 1.68), m_blue)
    add_box(bm, (bx - 0.06, 1.10, 4.60), (0.08, 0.05, 1.88), m_timb)
    for gz in (4.05, 4.60, 5.15):
        add_box(bm, (bx - 0.048, 1.68, gz), (0.01, 0.94, 0.02), m_wht)
    add_box(bm, (bx - 0.05, 1.88, 3.92), (0.015, 0.22, 0.30), m_amb)
    add_box(bm, (bx - 0.05, 1.86, 4.35), (0.015, 0.22, 0.30), m_grn)
    add_box(bm, (bx - 0.05, 1.54, 4.88), (0.015, 0.20, 0.28), m_red)
    add_box(bm, (bx - 0.05, 1.86, 5.26), (0.015, 0.22, 0.26), m_wht)

    # 3) Shortwave Radio & 4-Legged Side Table (x=1.70, z=1.40)
    rx, rz = 1.70, 1.40
    add_box(bm, (rx, floor_y + 0.68, rz), (0.74, 0.05, 0.86), m_timb)
    add_box(bm, (rx, floor_y + 0.24, rz), (0.66, 0.03, 0.78), m_timb)
    for lx in (-0.30, 0.30):
        for lz in (-0.36, 0.36):
            add_box(bm, (rx + lx, floor_y + 0.34, rz + lz), (0.05, 0.68, 0.05), m_timb)
    add_box(bm, (rx, floor_y + 0.86, rz), (0.36, 0.30, 0.52), m_stee)
    add_box(bm, (rx - 0.19, floor_y + 0.90, rz - 0.06), (0.02, 0.12, 0.28), m_lamp)
    add_box(bm, (rx - 0.19, floor_y + 0.78, rz + 0.14), (0.03, 0.06, 0.06), m_wht)
    add_box(bm, (rx - 0.19, floor_y + 0.78, rz - 0.16), (0.03, 0.06, 0.06), m_wht)
    add_box(bm, (rx + 0.10, floor_y + 1.24, rz + 0.18), (0.02, 0.52, 0.02), m_stee, rot_euler_u=(0.15, 0.0, -0.10))

    # 4) Duty Sofa & Low Tea Table (x=1.45, z=5.75 & x=0.45, z=5.75)
    sx, sz = 1.45, 5.75
    add_box(bm, (sx, floor_y + 0.18, sz), (0.92, 0.24, 1.94), m_timb)
    for cz_i in (-0.60, 0.0, 0.60):
        add_box(bm, (sx - 0.04, floor_y + 0.36, sz + cz_i), (0.76, 0.14, 0.58), m_tera)
        add_box(bm, (sx + 0.32, floor_y + 0.60, sz + cz_i), (0.18, 0.42, 0.56), m_tera)
    add_box(bm, (sx, floor_y + 0.38, sz - 0.92), (0.88, 0.44, 0.12), m_timb)
    add_box(bm, (sx, floor_y + 0.38, sz + 0.92), (0.88, 0.44, 0.12), m_timb)
    add_box(bm, (sx + 0.14, floor_y + 0.50, sz - 0.62), (0.16, 0.24, 0.26), m_amb)
    add_box(bm, (0.45, floor_y + 0.34, sz), (0.58, 0.04, 0.96), m_timb)
    for lx in (-0.22, 0.22):
        for lz in (-0.40, 0.40):
            add_box(bm, (0.45 + lx, floor_y + 0.17, sz + lz), (0.04, 0.34, 0.04), m_timb)
    add_box(bm, (0.45, floor_y + 0.42, sz), (0.16, 0.14, 0.16), m_wht)
    add_box(bm, (0.42, floor_y + 0.40, sz - 0.24), (0.07, 0.07, 0.07), m_wht)
    add_box(bm, (0.48, floor_y + 0.40, sz + 0.24), (0.07, 0.07, 0.07), m_wht)

    # 5) Mouse Warm Nest & Mouse Spin Wheel Stand (x=-1.85, z=5.85 & z=4.55)
    add_box(bm, (-1.85, floor_y + 0.04, 5.85), (0.62, 0.06, 0.62), m_timb)
    add_box(bm, (-1.85, floor_y + 0.12, 5.56), (0.62, 0.14, 0.05), m_timb)
    add_box(bm, (-1.85, floor_y + 0.12, 6.14), (0.62, 0.14, 0.05), m_timb)
    add_box(bm, (-2.14, floor_y + 0.12, 5.85), (0.05, 0.14, 0.54), m_timb)
    add_box(bm, (-1.85, floor_y + 0.11, 5.85), (0.48, 0.08, 0.48), m_tera)
    add_box(bm, (-1.70, floor_y + 0.18, 5.76), (0.14, 0.08, 0.12), m_amb)
    add_box(bm, (-1.94, floor_y + 0.16, 5.96), (0.12, 0.03, 0.12), m_wht)
    add_box(bm, (-1.85, floor_y + 0.04, 4.55), (0.42, 0.05, 0.44), m_timb)
    add_box(bm, (-2.01, floor_y + 0.24, 4.44), (0.05, 0.40, 0.05), m_stee, rot_euler_u=(-0.22, 0.0, 0.0))
    add_box(bm, (-2.01, floor_y + 0.24, 4.66), (0.05, 0.40, 0.05), m_stee, rot_euler_u=(0.22, 0.0, 0.0))

    # 6) Station Hall (South, z < 0): Order Commission Board (East wall, z=-2.20) with pinned slips
    add_box(bm, (bx, 1.68, -2.20), (0.06, 1.16, 1.78), m_timb)
    add_box(bm, (bx - 0.03, 1.68, -2.20), (0.03, 0.96, 1.58), m_tera)
    for oy, oz, om_idx in [(1.88, -2.68, m_wht), (1.84, -2.26, m_amb), (1.90, -1.80, m_wht), (1.48, -2.45, m_wht), (1.50, -1.96, m_grn)]:
        add_box(bm, (bx - 0.05, oy, oz), (0.015, 0.26, 0.22), om_idx)

    # 7) Ticket Window & Finance Counter (x=0.75, z=-4.20)
    tx_c, tz_c = 0.75, -4.20
    add_box(bm, (tx_c, floor_y + 0.46, tz_c), (0.96, 0.92, 2.34), m_timb)
    add_box(bm, (tx_c - 0.46, floor_y + 0.94, tz_c), (0.28, 0.05, 2.40), m_gran)
    add_box(bm, (tx_c - 0.40, floor_y + 1.38, tz_c - 0.92), (0.10, 0.86, 0.36), m_timb)
    add_box(bm, (tx_c - 0.40, floor_y + 1.38, tz_c + 0.92), (0.10, 0.86, 0.36), m_timb)
    add_box(bm, (tx_c - 0.40, floor_y + 1.78, tz_c), (0.10, 0.12, 2.20), m_timb)
    for bar_z in (-0.64, -0.42, -0.20, 0.20, 0.42, 0.64):
        add_box(bm, (tx_c - 0.40, floor_y + 1.36, tz_c + bar_z), (0.025, 0.76, 0.025), m_stee)
    add_box(bm, (tx_c + 0.06, floor_y + 0.96, tz_c - 0.42), (0.30, 0.06, 0.36), m_blue)
    add_box(bm, (tx_c + 0.08, floor_y + 1.02, tz_c - 0.40), (0.28, 0.05, 0.34), m_red)
    add_box(bm, (tx_c - 0.04, floor_y + 0.95, tz_c + 0.38), (0.22, 0.04, 0.34), m_timb)
    add_box(bm, (tx_c + 0.82, floor_y + 0.44, tz_c), (0.36, 0.05, 0.36), m_timb)
    for lx in (-0.13, 0.13):
        for lz in (-0.13, 0.13):
            add_box(bm, (tx_c + 0.82 + lx, floor_y + 0.22, tz_c + lz), (0.04, 0.44, 0.04), m_timb)

    # 8) Waiting Hall Bench (x=-1.45, z=-5.40)
    bx_h, bz_h = -1.45, -5.40
    for sl_x in (-0.20, -0.06, 0.08, 0.22):
        add_box(bm, (bx_h + sl_x, floor_y + 0.42, bz_h), (0.10, 0.04, 2.12), m_timb)
    add_box(bm, (bx_h - 0.24, floor_y + 0.72, bz_h), (0.06, 0.34, 2.12), m_timb)
    for bz_leg in (bz_h - 0.85, bz_h, bz_h + 0.85):
        add_box(bm, (bx_h, floor_y + 0.20, bz_leg), (0.48, 0.40, 0.06), m_stee)

    # 9) Smooth Conical Vintage Railway Enamel Hanging Lamps (Dispatch Room z=3.20 & Station Hall z=-3.40)
    for lz in (3.20, -3.40):
        add_tapered_cylinder_u(bm, (0.0, 3.16, lz), (0.0, 3.10, lz), 0.11, 0.08, 20, m_stee)  # ceiling canopy
        add_tapered_cylinder_u(bm, (0.0, 3.10, lz), (0.0, 2.66, lz), 0.018, 0.018, 12, m_stee)  # drop rod
        add_tapered_cylinder_u(bm, (0.0, 2.70, lz), (0.0, 2.62, lz), 0.045, 0.065, 20, m_stee)  # socket neck
        add_tapered_cylinder_u(bm, (0.0, 2.64, lz), (0.0, 2.48, lz), 0.07, 0.34, 28, m_blue)    # conical enamel shade
        add_tapered_cylinder_u(bm, (0.0, 2.62, lz), (0.0, 2.47, lz), 0.06, 0.32, 28, m_wht)     # white inner reflector
        res = bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=0.075, matrix=Matrix.Translation(u2b(0.0, 2.49, lz)))
        for v_b in res["verts"]:
            for f_b in v_b.link_faces:
                f_b.material_index = m_lamp

    root = bpy.data.objects.new("WF_Station_Wufeng_Root", None)
    bpy.context.collection.objects.link(root)
    exterior.finish("Exterior", parent=root)
    finish_mesh_object("Interior", bm, om, parent=root, box_uv_scale=1.2, skip_uv_faces=skip_uv)

    clk_empty = bpy.data.objects.new("Clock_Center", None)
    bpy.context.collection.objects.link(clk_empty)
    clk_empty.parent = root
    clk_empty.location = u2b(*clock_at)
    export_fbx_and_blend("WF_Station_Wufeng")


def build_canopy_bay(mats):
    """6.0m riveted steel & timber platform canopy bay. Origin at column footing (x=0, y=0, z=0), overhangs toward -X (track)."""
    bm = bmesh.new()
    om = []
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    m_stee = ensure_mat_slot(bm, om, mats["Mat_Steel"])
    m_timb = ensure_mat_slot(bm, om, mats["Mat_Timber"])
    m_tile = ensure_mat_slot(bm, om, mats["Mat_Tile"])
    m_blue = ensure_mat_slot(bm, om, mats["Mat_EnamelBlue"])
    m_lamp = ensure_mat_slot(bm, om, mats["Mat_LampWarm"])

    # Stone pedestal base + flanged steel column at x = 0
    add_box(bm, (0.0, 0.16, 0.0), (0.34, 0.32, 0.34), m_gran)
    add_box(bm, (0.0, 1.72, 0.0), (0.18, 3.00, 0.18), m_stee)
    # Tapered cantilever beam extending -3.15 m toward track (+0.45 m back tail)
    poly = [(-3.15, 3.04), (0.45, 3.24), (0.45, 3.42), (-3.15, 3.16)]
    add_prism_extrude(bm, poly, "z", -0.07, 0.07, m_stee)
    # Diagonal knee brace
    add_box(bm, (-0.52, 2.74, 0.0), (1.15, 0.10, 0.10), m_stee, rot_euler_u=(0.0, 0.0, -0.68))
    # Longitudinal purlins & canopy roof slab
    for px in (-2.85, -1.95, -1.05, -0.15):
        add_box(bm, (px, 3.22 + (px + 1.5) * 0.055, 0.0), (0.09, 0.10, 6.0), m_timb)
    add_box(bm, (-1.35, 3.36, 0.0), (4.05, 0.12, 6.04), m_tile, rot_euler_u=(0.0, 0.0, -0.08))
    add_box(bm, (-3.32, 3.20, 0.0), (0.08, 0.22, 6.06), m_timb)
    # Enamel gooseneck pendant lamp under beam
    add_tapered_cylinder_u(bm, (-2.15, 3.10, 0.0), (-2.15, 2.86, 0.0), 0.02, 0.02, 8, m_stee)
    add_tapered_cylinder_u(bm, (-2.15, 2.88, 0.0), (-2.15, 2.78, 0.0), 0.05, 0.22, 14, m_blue)
    add_tapered_cylinder_u(bm, (-2.15, 2.80, 0.0), (-2.15, 2.70, 0.0), 0.10, 0.08, 12, m_lamp)

    finish_mesh_object("WF_Canopy_Bay", bm, om, box_uv_scale=1.0)
    export_fbx_and_blend("WF_Canopy_Bay")


def build_platform_modules(mats):
    # 10m section, origin on the trackside edge at rail-top height (see station_area)
    station_area.build_platform_section(sys.modules[__name__], mats)
    export_fbx_and_blend("WF_Platform_Section_10m")

    # Ramp module: slopes from y=+0.55 down to y=-0.50 over z=0..4.6m
    mats = reset_scene()
    bm = bmesh.new()
    om = []
    m_conc = ensure_mat_slot(bm, om, mats["Mat_Concrete"])
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    ramp_poly = [(0.0, -0.65), (0.0, 0.55), (4.6, -0.46), (4.6, -0.65)]
    add_prism_extrude(bm, ramp_poly, "x", 0.08, 4.92, m_conc)
    add_box(bm, (0.14, 0.06, 2.3), (0.18, 0.18, 4.6), m_gran, rot_euler_u=(0.216, 0.0, 0.0))
    finish_mesh_object("WF_Platform_Ramp", bm, om, box_uv_scale=1.0)
    export_fbx_and_blend("WF_Platform_Ramp")


def build_songqiao_viaduct(mats):
    # Span: 26.0m along z (-13..+13), rail datum y=0, deck top y=-0.50, arch spring y=-7.6, crown intrados y=-1.30
    bm = bmesh.new()
    om = []
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])

    span = 26.0
    half_s = span * 0.5
    deck_top = -0.50
    spring_y = -7.80
    arch_rx = 11.40
    arch_ry = 6.30
    segs = 28
    half_w = 2.02
    parapet_w = 0.30

    # Extrude arch spandrel & curved soffit cleanly by slicing z columns across the arch!
    # For each angular step i=0..segs, create the true vertical spandrel slice between arch extrados & deck soffit
    deck_bot = deck_top - 0.52
    add_box(bm, (0.0, deck_top - 0.26, 0.0), (4.36, 0.52, span), m_gran)
    # Stringcourse cornice band
    add_box(bm, (0.0, deck_bot - 0.08, 0.0), (4.58, 0.18, span), m_gran)
    # Parapets with chamfered top coping & recessed mid-span refuge bays
    for sx in (-1, 1):
        add_box(bm, (sx * (half_w - parapet_w * 0.5), deck_top + 0.52, 0.0), (parapet_w, 1.04, span), m_gran)
        add_box(bm, (sx * (half_w - parapet_w * 0.5), deck_top + 1.08, 0.0), (parapet_w + 0.10, 0.12, span), m_gran)

    # Continuous curved stone arch barrel + outer protruding voussoir arch rings + clean spandrel fill
    for i in range(segs):
        t0 = math.pi * i / segs
        t1 = math.pi * (i + 1) / segs
        # z goes from -arch_rx (i=0) to +arch_rx (i=segs)
        z0, y0 = -math.cos(t0) * arch_rx, spring_y + math.sin(t0) * arch_ry
        z1, y1 = -math.cos(t1) * arch_rx, spring_y + math.sin(t1) * arch_ry
        # Outer arch extrados (+0.65 radial)
        r0_x, r0_y = -math.cos(t0) * (arch_rx + 0.68), spring_y + math.sin(t0) * (arch_ry + 0.68)
        r1_x, r1_y = -math.cos(t1) * (arch_rx + 0.68), spring_y + math.sin(t1) * (arch_ry + 0.68)

        # Arch barrel quad prism across -half_w..+half_w
        barrel_poly = [(z0, y0), (z1, y1), (r1_x, r1_y), (r0_x, r0_y)]
        add_prism_extrude(bm, barrel_poly, "x", -1.96, 1.96, m_gran)

        # Protruding beveled voussoir stones on both faces (alternating depth for stone craft!)
        v_out = 2.08 if (i % 2 == 0) else 2.04
        v_poly = [(z0, y0 - 0.03), (z1, y1 - 0.03), (r1_x, r1_y + 0.06), (r0_x, r0_y + 0.06)]
        add_prism_extrude(bm, v_poly, "x", -v_out, -1.94, m_gran)
        add_prism_extrude(bm, v_poly, "x", 1.94, v_out, m_gran)

        # Spandrel masonry quad from extrados up to deck_bot
        if min(r0_y, r1_y) < deck_bot:
            sp_poly = [(r0_x, r0_y), (r1_x, r1_y), (r1_x, deck_bot), (r0_x, deck_bot)]
            add_prism_extrude(bm, sp_poly, "x", -1.92, 1.92, m_gran)

    # Keystone crest on both faces
    add_box(bm, (0.0, spring_y + arch_ry + 0.38, 0.0), (4.24, 0.88, 0.92), m_gran)
    # Corner spandrel fill over pier haunches (-half_s..-arch_rx and +arch_rx..+half_s)
    haunch_w = half_s - arch_rx
    for sz in (-1, 1):
        add_box(bm, (0.0, (spring_y + deck_bot) * 0.5, sz * (arch_rx + haunch_w * 0.5)), (3.86, deck_bot - spring_y, haunch_w + 0.1), m_gran)

    finish_mesh_object("WF_Songqiao_Viaduct_Span", bm, om, box_uv_scale=1.4)
    export_fbx_and_blend("WF_Songqiao_Viaduct_Span")

    # Viaduct Pier: tapered masonry pier + triangular cutwaters + plinth footing + capital
    mats = reset_scene()
    bm = bmesh.new()
    om = []
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    pier_top = -0.98
    pier_bot = -15.5
    pier_h = pier_top - pier_bot
    # Tapered shaft via frustum polygon around z & x
    # Pointed cutwater footprint in Unity XZ: x = +-2.85 nose, shaft x = +-2.05, z = +-1.65
    foot_pts = [(-2.95, 0.0), (-2.05, 1.75), (2.05, 1.75), (2.95, 0.0), (2.05, -1.75), (-2.05, -1.75)]
    cap_pts = [(-2.60, 0.0), (-1.92, 1.45), (1.92, 1.45), (2.60, 0.0), (1.92, -1.45), (-1.92, -1.45)]
    r0 = [bm.verts.new(u2b(px, pier_bot + 1.2, pz)) for px, pz in foot_pts]
    r1 = [bm.verts.new(u2b(px, pier_top - 0.3, pz)) for px, pz in cap_pts]
    n = len(foot_pts)
    bm.faces.new(list(reversed(r0))).material_index = m_gran
    bm.faces.new(r1).material_index = m_gran
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new([r0[i], r0[j], r1[j], r1[i]]).material_index = m_gran
    # Lower footing plinth + cornice capital
    add_box(bm, (0.0, pier_bot + 0.65, 0.0), (6.1, 1.3, 4.1), m_gran)
    add_box(bm, (0.0, pier_top - 0.15, 0.0), (4.65, 0.34, 3.35), m_gran)
    finish_mesh_object("WF_Songqiao_Viaduct_Pier", bm, om, box_uv_scale=1.4)
    export_fbx_and_blend("WF_Songqiao_Viaduct_Pier")


def build_tunnel_portal(mats):
    """Laoyaxia curved granite stone-arch tunnel portal + flared wing walls + 44m arched bore."""
    bm = bmesh.new()
    om = []
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    m_void = ensure_mat_slot(bm, om, mats["Mat_TunnelVoid"])

    # Portal centered at z=0, facing +Z (toward approaching train); bore extends along -Z (z=0..-44)
    w_half = 2.65
    spring_y = 3.20
    arch_r = 2.65
    segs = 20
    hw_out = 4.9

    # Side piers + outer headwall around curved opening
    add_box(bm, (-3.78, 2.2, 0.0), (2.25, 4.8, 2.0), m_gran)
    add_box(bm, (3.78, 2.2, 0.0), (2.25, 4.8, 2.0), m_gran)

    # Arch ring & headwall spandrels extruded 2.0m deep along Z
    for i in range(segs):
        t0 = math.pi * i / segs
        t1 = math.pi * (i + 1) / segs
        x0, y0 = -math.cos(t0) * arch_r, spring_y + math.sin(t0) * arch_r
        x1, y1 = -math.cos(t1) * arch_r, spring_y + math.sin(t1) * arch_r
        xo0, yo0 = -math.cos(t0) * (arch_r + 0.65), spring_y + math.sin(t0) * (arch_r + 0.65)
        xo1, yo1 = -math.cos(t1) * (arch_r + 0.65), spring_y + math.sin(t1) * (arch_r + 0.65)
        ring_poly = [(x0, y0), (x1, y1), (xo1, yo1), (xo0, yo0)]
        add_prism_extrude(bm, ring_poly, "z", -1.0, 1.18, m_gran)
        top_y = 7.35
        sp_poly = [(xo0, yo0), (xo1, yo1), (xo1, top_y), (xo0, top_y)]
        add_prism_extrude(bm, sp_poly, "z", -1.0, 1.0, m_gran)

    # Headwall outer side fills + stepped parapet coping
    add_box(bm, (-3.95, 5.4, 0.0), (1.9, 4.0, 2.0), m_gran)
    add_box(bm, (3.95, 5.4, 0.0), (1.9, 4.0, 2.0), m_gran)
    add_box(bm, (0.0, 7.58, 0.08), (10.3, 0.45, 2.35), m_gran)
    # Flared granite wing walls extending toward +Z (retaining gorge slope!)
    for sx in (-1, 1):
        add_box(bm, (sx * 5.65, 2.8, 2.2), (1.5, 6.2, 4.8), m_gran, rot_euler_u=(0.0, sx * 0.28, 0.0))

    # Deep dark arched tunnel bore lining (z = -0.4 .. -44)
    bore_len = 44.0
    bore_pts = [(-w_half, -0.4), (-w_half, spring_y)]
    for i in range(1, segs):
        t = math.pi * i / segs
        bore_pts.append((-math.cos(t) * w_half, spring_y + math.sin(t) * arch_r))
    bore_pts.extend([(w_half, spring_y), (w_half, -0.4)])
    r_front = [bm.verts.new(u2b(px, py, -0.3)) for px, py in bore_pts]
    r_back = [bm.verts.new(u2b(px, py, -bore_len)) for px, py in bore_pts]
    bm.faces.new(r_back).material_index = m_void
    for i in range(len(bore_pts) - 1):
        # Inner lining normals point inward
        bm.faces.new([r_front[i], r_back[i], r_back[i + 1], r_front[i + 1]]).material_index = m_void

    finish_mesh_object("WF_Laoyaxia_Tunnel_Portal", bm, om, box_uv_scale=1.4)
    export_fbx_and_blend("WF_Laoyaxia_Tunnel_Portal")


def build_chashan_pavilion(mats):
    bm = bmesh.new()
    om = []
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    m_timb = ensure_mat_slot(bm, om, mats["Mat_Timber"])
    m_tile = ensure_mat_slot(bm, om, mats["Mat_Tile"])
    m_blue = ensure_mat_slot(bm, om, mats["Mat_EnamelBlue"])
    m_lamp = ensure_mat_slot(bm, om, mats["Mat_LampWarm"])

    for sx in (-1.15, 1.15):
        for sz in (-3.1, 0.0, 3.1):
            add_box(bm, (sx, 0.14, sz), (0.30, 0.28, 0.30), m_gran)
            add_box(bm, (sx, 1.52, sz), (0.16, 2.55, 0.16), m_timb)
            # Knee braces
            add_box(bm, (sx, 2.48, sz - (0.35 if sz >= 0 else -0.35)), (0.10, 0.10, 0.72), m_timb, rot_euler_u=((0.65 if sz >= 0 else -0.65), 0.0, 0.0))
    # Longitudinal top beams + cross ties
    for sx in (-1.15, 1.15):
        add_box(bm, (sx, 2.82, 0.0), (0.16, 0.18, 6.8), m_timb)
    for sz in (-3.1, 0.0, 3.1):
        add_box(bm, (0.0, 2.82, sz), (2.45, 0.16, 0.14), m_timb)
        add_box(bm, (0.0, 3.22, sz), (0.14, 0.78, 0.12), m_timb)  # king post
    add_bevel_roof(bm, 2.92, 2.6, 6.8, 1.05, overhang_x=1.0, overhang_z=1.1, ridge_len=5.8, mat_tile=m_tile, mat_timber=m_timb, eave_drop=0.14)
    # Built-in wooden waiting bench on back inner line
    add_box(bm, (0.85, 0.44, 0.0), (0.48, 0.07, 5.2), m_timb)
    add_box(bm, (1.06, 0.80, 0.0), (0.06, 0.40, 5.2), m_timb)
    for sz in (-2.0, 0.0, 2.0):
        add_box(bm, (0.85, 0.22, sz), (0.42, 0.44, 0.08), m_timb)
    # Hanging lamp under ridge
    add_tapered_cylinder_u(bm, (0.0, 3.35, 0.0), (0.0, 2.92, 0.0), 0.02, 0.02, 8, m_timb)
    add_tapered_cylinder_u(bm, (0.0, 2.94, 0.0), (0.0, 2.84, 0.0), 0.05, 0.22, 12, m_blue)
    add_tapered_cylinder_u(bm, (0.0, 2.85, 0.0), (0.0, 2.75, 0.0), 0.10, 0.08, 12, m_lamp)

    finish_mesh_object("WF_Chashan_Pavilion", bm, om, box_uv_scale=1.0)
    export_fbx_and_blend("WF_Chashan_Pavilion")


def build_chashan_station(mats):
    """Two-story Chashan Brick Station (W2, K8+000) per chashan_station_arch_ref_v1.jpg:
    ground floor waiting door + iron-barred ticket window + timetable + lower tile awning,
    second floor casement windows + clay-tile gable roof, AND stone-flagged courtyard with old stone well & bamboo chair!
    """
    bm = bmesh.new()
    om = []
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    m_brik = ensure_mat_slot(bm, om, mats["Mat_Brick"])
    m_tile = ensure_mat_slot(bm, om, mats["Mat_Tile"])
    m_timb = ensure_mat_slot(bm, om, mats["Mat_Timber"])
    m_stee = ensure_mat_slot(bm, om, mats["Mat_Steel"])
    m_win = ensure_mat_slot(bm, om, mats["Mat_WindowLit"])
    m_bamb = ensure_mat_slot(bm, om, mats["Mat_Bamboo"])
    m_conc = ensure_mat_slot(bm, om, mats["Mat_Concrete"])
    m_tmtbl = ensure_mat_slot(bm, om, mats["Mat_Timetable"])

    w, l, wall_h = 5.2, 8.8, 5.55
    tx = -w * 0.5
    # Mossy granite plinth & two-story brick body
    add_box(bm, (0.0, 0.24, 0.0), (w + 0.24, 0.48, l + 0.24), m_gran)
    add_box(bm, (0.0, 0.30 + (wall_h - 0.30) * 0.5, 0.0), (w, wall_h - 0.30, l), m_brik)
    # Gable triangles + pitched dark tile roof
    ridge_h = 1.65
    for sz in (-1, 1):
        z_g = sz * (l * 0.5 - 0.14)
        add_prism_extrude(bm, [(-w * 0.5, wall_h), (w * 0.5, wall_h), (0.0, wall_h + ridge_h)], "z", z_g - 0.14, z_g + 0.14, m_brik)
    add_box(bm, (-w * 0.29, wall_h + ridge_h * 0.48, 0.0), (3.45, 0.16, l + 1.15), m_tile, rot_euler_u=(0.0, 0.0, 0.56))
    add_box(bm, (w * 0.29, wall_h + ridge_h * 0.48, 0.0), (3.45, 0.16, l + 1.15), m_tile, rot_euler_u=(0.0, 0.0, -0.56))
    add_box(bm, (0.0, wall_h + ridge_h + 0.08, 0.0), (0.24, 0.20, l + 1.25), m_tile)

    # First-floor trackside (-X): waiting door (z=+2.0), barred ticket window (z=-0.6), lower eave hood (y=2.82)
    add_box(bm, (tx - 0.05, 1.15, 2.0), (0.12, 2.30, 1.25), m_timb)
    add_box(bm, (tx - 0.05, 1.48, -0.55), (0.10, 1.10, 1.15), m_timb)
    add_box(bm, (tx - 0.095, 1.48, -0.55), (0.04, 0.94, 0.98), m_win)
    for bar_z in (-0.85, -0.65, -0.45, -0.25):
        add_box(bm, (tx - 0.125, 1.48, bar_z), (0.03, 0.96, 0.03), m_stee)
    # Inter-story clay-tile pent roof awning
    add_box(bm, (tx - 0.62, 2.74, 0.4), (1.28, 0.12, 6.2), m_tile, rot_euler_u=(0.0, 0.0, 0.18))
    for bz in (-2.2, 0.4, 3.0):
        add_box(bm, (tx - 0.42, 2.48, bz), (0.80, 0.10, 0.09), m_timb, rot_euler_u=(0.0, 0.0, 0.48))

    # Second-floor twin timber casement windows (y=4.15, z=-1.8 & +1.8)
    for dz in (-1.85, 1.85):
        add_box(bm, (tx - 0.04, 4.15, dz), (0.10, 1.22, 1.42), m_timb)
        add_box(bm, (tx - 0.085, 4.15, dz), (0.04, 1.04, 1.22), m_win)
        add_box(bm, (tx - 0.110, 4.15, dz), (0.04, 1.08, 0.06), m_timb)
        add_box(bm, (tx - 0.110, 4.15, dz), (0.04, 0.06, 1.26), m_timb)

    skip_uv = set()
    # Timetable frame on ground-floor right wall (z=-2.45)
    add_box(bm, (tx - 0.05, 1.50, -2.45), (0.07, 0.96, 0.86), m_timb)
    f_tt = add_quad_u(
        bm,
        [(tx - 0.10, 1.08, -2.08), (tx - 0.10, 1.08, -2.82), (tx - 0.10, 1.92, -2.82), (tx - 0.10, 1.92, -2.08)],
        m_tmtbl,
        [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)],
    )
    skip_uv.add(f_tt)

    # Side Courtyard (z = -4.4 .. -9.2, enclosed by stone low wall + stone-flagged floor)
    cy_z = -6.8
    add_box(bm, (0.0, 0.06, cy_z), (w + 0.4, 0.12, 4.8), m_conc)
    add_box(bm, (0.0, 0.62, -9.15), (w + 0.4, 1.12, 0.28), m_gran)
    add_box(bm, (w * 0.5 + 0.06, 0.62, cy_z), (0.28, 1.12, 4.8), m_gran)
    # Stone Well ("古井" at x=-0.1, z=-7.2) with wooden windlass A-frame roof & hanging bucket!
    wx_p, wz_p = -0.15, -7.25
    add_tapered_cylinder_u(bm, (wx_p, 0.10, wz_p), (wx_p, 0.88, wz_p), 0.78, 0.76, 16, m_gran)
    add_tapered_cylinder_u(bm, (wx_p, 0.88, wz_p), (wx_p, 0.96, wz_p), 0.84, 0.84, 16, m_gran)
    for sz_p in (-0.82, 0.82):
        add_box(bm, (wx_p, 1.52, wz_p + sz_p), (0.14, 1.38, 0.14), m_timb)
    add_tapered_cylinder_u(bm, (wx_p, 1.58, wz_p - 0.86), (wx_p, 1.58, wz_p + 0.86), 0.09, 0.09, 10, m_timb)  # windlass drum
    add_tapered_cylinder_u(bm, (wx_p, 1.08, wz_p), (wx_p, 1.38, wz_p), 0.14, 0.18, 10, m_timb)  # wooden bucket
    add_box(bm, (wx_p - 0.42, 2.28, wz_p), (1.05, 0.09, 2.05), m_tile, rot_euler_u=(0.0, 0.0, 0.48))
    add_box(bm, (wx_p + 0.42, 2.28, wz_p), (1.05, 0.09, 2.05), m_tile, rot_euler_u=(0.0, 0.0, -0.48))

    # Woven Bamboo Armchair ("井台竹椅" next to stone well at x=-1.1, z=-5.5)
    bx, bz = -1.10, -5.55
    for lx in (-0.24, 0.24):
        for lz in (-0.22, 0.22):
            add_tapered_cylinder_u(bm, (bx + lx, 0.10, bz + lz), (bx + lx, 0.44, bz + lz), 0.032, 0.028, 8, m_bamb)
    add_box(bm, (bx, 0.45, bz), (0.56, 0.06, 0.52), m_bamb)  # seat
    add_box(bm, (bx + 0.25, 0.74, bz), (0.06, 0.56, 0.50), m_bamb, rot_euler_u=(0.0, 0.0, -0.15))  # backrest
    for lz in (-0.24, 0.24):
        add_box(bm, (bx, 0.64, bz + lz), (0.48, 0.04, 0.05), m_bamb)  # armrests

    finish_mesh_object("WF_Station_Chashan", bm, om, box_uv_scale=1.1, skip_uv_faces=skip_uv)
    export_fbx_and_blend("WF_Station_Chashan")


def build_depot_shed(mats):
    """Laochen Loco Depot Shed matching depot_morning.png: red-grey brick side walls with gridded windows,
    steel trusses, raised clerestory skylight, sunken inspection pit between rails, workbench & oil drums.
    """
    bm = bmesh.new()
    om = []
    m_conc = ensure_mat_slot(bm, om, mats["Mat_Concrete"])
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    m_brik = ensure_mat_slot(bm, om, mats["Mat_Brick"])
    m_timb = ensure_mat_slot(bm, om, mats["Mat_Timber"])
    m_tile = ensure_mat_slot(bm, om, mats["Mat_Tile"])
    m_stee = ensure_mat_slot(bm, om, mats["Mat_Steel"])
    m_win = ensure_mat_slot(bm, om, mats["Mat_WindowLit"])
    m_red = ensure_mat_slot(bm, om, mats["Mat_RedSignal"])
    m_blue = ensure_mat_slot(bm, om, mats["Mat_EnamelBlue"])
    m_lamp = ensure_mat_slot(bm, om, mats["Mat_LampWarm"])

    w, l, h = 6.6, 18.0, 4.9
    # Concrete floor divided left/right of central 1.25m inspection pit (-0.62..+0.62)
    add_box(bm, (-2.0, 0.08, 0.0), (2.6, 0.28, l), m_conc)
    add_box(bm, (2.0, 0.08, 0.0), (2.6, 0.28, l), m_conc)
    # Sunken concrete pit walls & recessed floor
    add_box(bm, (0.0, -0.95, 0.0), (1.5, 0.20, l - 1.5), m_conc)
    add_box(bm, (-0.70, -0.45, 0.0), (0.18, 1.15, l - 1.5), m_conc)
    add_box(bm, (0.70, -0.45, 0.0), (0.18, 1.15, l - 1.5), m_conc)

    # Outer (-X) brick wall + gridded windows + steel stanchions (+X open-bay facing siding / gantry columns)
    add_box(bm, (-w * 0.5, 0.35, 0.0), (0.36, 0.55, l), m_gran)
    add_box(bm, (-w * 0.5, h * 0.5 + 0.25, 0.0), (0.28, h - 0.35, l), m_brik)
    for wz in (-5.4, 0.0, 5.4):
        add_box(bm, (-w * 0.5 + 0.14, 2.75, wz), (0.10, 1.85, 2.45), m_stee)
        add_box(bm, (-w * 0.5 + 0.15, 2.75, wz), (0.06, 1.65, 2.25), m_win)
    for sz in (-8.2, -2.75, 2.75, 8.2):
        add_box(bm, (w * 0.5 - 0.18, 0.28, sz), (0.42, 0.52, 0.42), m_gran)
        add_box(bm, (w * 0.5 - 0.18, h * 0.5 + 0.1, sz), (0.26, h - 0.2, 0.26), m_stee)
        add_box(bm, (0.0, h, sz), (w, 0.20, 0.18), m_stee)
        add_box(bm, (-1.4, h + 0.55, sz), (3.4, 0.14, 0.12), m_stee, rot_euler_u=(0.0, 0.0, 0.42))
        add_box(bm, (1.4, h + 0.55, sz), (3.4, 0.14, 0.12), m_stee, rot_euler_u=(0.0, 0.0, -0.42))
    add_bevel_roof(bm, h, w, l, 1.65, overhang_x=1.1, overhang_z=1.1, ridge_len=l - 1.5, mat_tile=m_tile, mat_timber=m_stee)
    # Raised clerestory skylight monitor
    add_box(bm, (0.0, h + 1.62, 0.0), (1.5, 0.52, 8.8), m_stee)
    add_box(bm, (0.0, h + 1.62, 0.0), (1.56, 0.34, 8.4), m_win)
    add_box(bm, (0.0, h + 1.94, 0.0), (1.9, 0.12, 9.2), m_tile)
    # Workbench + vise + oil drums
    add_box(bm, (-2.55, 0.90, -2.4), (0.85, 0.08, 3.4), m_timb)
    add_box(bm, (-2.55, 0.48, -2.4), (0.76, 0.85, 3.1), m_stee)
    for k, dz in enumerate((3.4, 4.2, 3.8)):
        dx = -2.55 if k < 2 else -1.85
        add_tapered_cylinder_u(bm, (dx, 0.22, dz), (dx, 1.12, dz), 0.29, 0.29, 14, m_red if k == 0 else m_stee)
    for sz in (-4.5, 4.5):
        add_tapered_cylinder_u(bm, (0.0, h + 0.2, sz), (0.0, h - 0.55, sz), 0.20, 0.08, 12, m_blue)
        add_tapered_cylinder_u(bm, (0.0, h - 0.52, sz), (0.0, h - 0.62, sz), 0.10, 0.08, 12, m_lamp)

    finish_mesh_object("WF_Laochen_Depot_Shed", bm, om, box_uv_scale=1.2)
    export_fbx_and_blend("WF_Laochen_Depot_Shed")


def build_village_cottage(mats):
    bm = bmesh.new()
    om = []
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    m_plas = ensure_mat_slot(bm, om, mats["Mat_Plaster"])
    m_tile = ensure_mat_slot(bm, om, mats["Mat_Tile"])
    m_timb = ensure_mat_slot(bm, om, mats["Mat_Timber"])
    m_win = ensure_mat_slot(bm, om, mats["Mat_WindowLit"])

    w, l, h = 5.4, 7.2, 3.1
    add_box(bm, (0.0, 0.20, 0.0), (w + 0.18, 0.40, l + 0.18), m_gran)
    add_box(bm, (0.0, h * 0.5 + 0.25, 0.0), (w, h, l), m_plas)
    add_bevel_roof(bm, h + 0.25, w, l, 1.45, overhang_x=1.0, overhang_z=0.9, ridge_len=l - 0.4, mat_tile=m_tile, mat_timber=m_timb)
    # Stepped Zhe-Dong Matouqiang gable walls at North/South ends
    for sz in (-1, 1):
        z_g = sz * (l * 0.5 + 0.08)
        add_box(bm, (0.0, h + 0.55, z_g), (w + 0.30, 0.72, 0.22), m_plas)
        add_box(bm, (0.0, h + 0.94, z_g), (w + 0.42, 0.10, 0.34), m_tile)
        add_box(bm, (0.0, h + 1.15, z_g), (w * 0.55, 0.52, 0.22), m_plas)
        add_box(bm, (0.0, h + 1.44, z_g), (w * 0.55 + 0.2, 0.10, 0.34), m_tile)
    # Door & mullioned glowing window on -X side
    add_box(bm, (-w * 0.5 - 0.04, 1.12, -1.2), (0.12, 2.02, 1.12), m_timb)
    add_box(bm, (-w * 0.5 - 0.03, 1.65, 1.4), (0.10, 1.06, 1.18), m_timb)
    add_box(bm, (-w * 0.5 - 0.05, 1.65, 1.4), (0.04, 0.90, 1.02), m_win)

    finish_mesh_object("WF_Village_Cottage", bm, om, box_uv_scale=1.2)
    export_fbx_and_blend("WF_Village_Cottage")


def build_station_sign(mats, stem: str, sign_mat_key: str):
    """Double-sided steel-framed enamel station board with opaque core and isolated front/back planar UV plates."""
    bm = bmesh.new()
    om = []
    m_stee = ensure_mat_slot(bm, om, mats["Mat_Steel"])
    m_blue = ensure_mat_slot(bm, om, mats["Mat_EnamelBlue"])
    m_sign = ensure_mat_slot(bm, om, mats[sign_mat_key])

    # Flanged steel pipe posts at z = +-1.08 + arched steel crest matches reference sheet
    for sz in (-1.08, 1.08):
        add_tapered_cylinder_u(bm, (0.0, 0.0, sz), (0.0, 0.12, sz), 0.10, 0.10, 10, m_stee)
        add_tapered_cylinder_u(bm, (0.0, 0.10, sz), (0.0, 2.52, sz), 0.048, 0.048, 12, m_stee)
    # Opaque enamel backing core (0.08m thick)
    bw, bh, bd = 0.08, 0.90, 2.40
    cy = 2.02
    add_box(bm, (0.0, cy, 0.0), (bw, bh, bd), m_stee)
    add_box(bm, (0.0, cy + bh * 0.5 + 0.03, 0.0), (0.12, 0.06, bd + 0.06), m_stee)
    add_box(bm, (0.0, cy + bh * 0.5 + 0.10, 0.0), (0.10, 0.10, 1.10), m_stee)  # arched crest cap
    add_box(bm, (0.0, cy - bh * 0.5 - 0.02, 0.0), (0.12, 0.04, bd + 0.06), m_stee)

    # Isolated front (-X) and back (+X) faces so zero text can ever bleed through!
    skip_uv = set()
    hw, hh, hd = bw * 0.5 + 0.006, 0.42, 1.16
    # -X face (trackside): left-to-right is +z -> -z
    f_front = add_quad_u(
        bm,
        [(-hw, cy - hh, hd), (-hw, cy - hh, -hd), (-hw, cy + hh, -hd), (-hw, cy + hh, hd)],
        m_sign,
        [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)],
    )
    skip_uv.add(f_front)
    # +X face (platform outer side): left-to-right is -z -> +z
    f_back = add_quad_u(
        bm,
        [(hw, cy - hh, -hd), (hw, cy - hh, hd), (hw, cy + hh, hd), (hw, cy + hh, -hd)],
        m_sign,
        [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)],
    )
    skip_uv.add(f_back)

    finish_mesh_object(stem, bm, om, box_uv_scale=1.0, skip_uv_faces=skip_uv)
    export_fbx_and_blend(stem)


def build_station_furniture(mats):
    station_area.build_bench(sys.modules[__name__], mats)
    export_fbx_and_blend("WF_Prop_Bench")
    mats = reset_scene()
    station_area.build_standing_lamp(sys.modules[__name__], mats)
    export_fbx_and_blend("WF_Prop_StandingLamp")


def build_props(mats):
    build_station_furniture(mats)

    # Telegraph Pole (concrete collar, wooden pole, climbing pegs, crossarm, braces, 4 double-skirted ceramic insulators)
    mats = reset_scene()
    bm = bmesh.new()
    om = []
    m_timb = ensure_mat_slot(bm, om, mats["Mat_Timber"])
    m_stee = ensure_mat_slot(bm, om, mats["Mat_Steel"])
    m_whit = ensure_mat_slot(bm, om, mats["Mat_WhitePaint"])
    m_conc = ensure_mat_slot(bm, om, mats["Mat_Concrete"])
    add_tapered_cylinder_u(bm, (0.0, -0.6, 0.0), (0.0, 0.35, 0.0), 0.175, 0.155, 10, m_conc)
    add_tapered_cylinder_u(bm, (0.0, -0.6, 0.0), (0.0, 6.2, 0.0), 0.13, 0.08, 10, m_timb)
    for step_i, cy in enumerate([2.2, 2.7, 3.2, 3.7, 4.2, 4.7]):
        px = 0.14 if step_i % 2 == 0 else -0.14
        add_box(bm, (px, cy, 0.0), (0.15, 0.025, 0.025), m_stee)
    add_box(bm, (0.0, 5.82, 0.0), (1.42, 0.10, 0.10), m_timb)
    add_box(bm, (-0.28, 5.56, 0.0), (0.56, 0.04, 0.04), m_stee, rot_euler_u=(0.0, 0.0, 0.65))
    add_box(bm, (0.28, 5.56, 0.0), (0.56, 0.04, 0.04), m_stee, rot_euler_u=(0.0, 0.0, -0.65))
    for ix in (-0.56, -0.24, 0.24, 0.56):
        add_tapered_cylinder_u(bm, (ix, 5.86, 0.0), (ix, 5.93, 0.0), 0.016, 0.014, 8, m_stee)
        add_tapered_cylinder_u(bm, (ix, 5.92, 0.0), (ix, 5.98, 0.0), 0.050, 0.036, 10, m_whit)
        add_tapered_cylinder_u(bm, (ix, 5.98, 0.0), (ix, 6.04, 0.0), 0.040, 0.022, 10, m_whit)
    finish_mesh_object("WF_Prop_TelegraphPole", bm, om, box_uv_scale=1.0)
    export_fbx_and_blend("WF_Prop_TelegraphPole")

    # Tea Baskets Pallet
    mats = reset_scene()
    bm = bmesh.new()
    om = []
    m_timb = ensure_mat_slot(bm, om, mats["Mat_Timber"])
    m_bamb = ensure_mat_slot(bm, om, mats["Mat_Bamboo"])
    m_tea = ensure_mat_slot(bm, om, mats["Mat_Tea"])
    for dx in (-0.7, 0.0, 0.7):
        add_box(bm, (dx, 0.05, 0.0), (0.14, 0.10, 3.2), m_timb)
    for k in range(7):
        add_box(bm, (0.0, 0.13, -1.4 + k * 0.46), (1.76, 0.05, 0.24), m_timb)
    for bx, bz, seed in [(-0.42, -0.95, 1), (0.42, -0.80, 2), (-0.40, 0.05, 3), (0.44, 0.18, 4), (0.0, 1.02, 5)]:
        add_tapered_cylinder_u(bm, (bx, 0.16, bz), (bx, 0.72, bz), 0.24, 0.34, 14, m_bamb)
        add_tapered_cylinder_u(bm, (bx, 0.69, bz), (bx, 0.75, bz), 0.355, 0.355, 14, m_timb)
        add_organic_cluster(bm, (bx, 0.70, bz), (0.28, 0.13, 0.28), seed, 1, m_tea, jitter=0.14)
    finish_mesh_object("WF_Prop_TeaBaskets", bm, om, box_uv_scale=0.6)
    export_fbx_and_blend("WF_Prop_TeaBaskets")


def build_semaphore_and_crossing(mats):
    # Semaphore kit: parent empty with Mast child and Arm pivot child
    bm_m = bmesh.new()
    om_m = []
    m_stee = ensure_mat_slot(bm_m, om_m, mats["Mat_Steel"])
    m_gran = ensure_mat_slot(bm_m, om_m, mats["Mat_Granite"])
    add_box(bm_m, (0.0, 0.20, 0.0), (0.48, 0.40, 0.48), m_gran)
    add_tapered_cylinder_u(bm_m, (0.0, 0.38, 0.0), (0.0, 5.45, 0.0), 0.10, 0.065, 12, m_stee)
    # Ladder rails & rungs along +X
    add_box(bm_m, (0.24, 2.55, 0.0), (0.04, 4.7, 0.04), m_stee)
    add_box(bm_m, (0.24, 2.55, -0.18), (0.04, 4.7, 0.04), m_stee)
    for ry in [0.6 + i * 0.40 for i in range(11)]:
        add_box(bm_m, (0.24, ry, -0.09), (0.03, 0.03, 0.18), m_stee)
    add_box(bm_m, (0.0, 4.30, 0.14), (0.26, 0.30, 0.24), m_stee)  # signal lamp box

    bm_a = bmesh.new()
    om_a = []
    m_ar = ensure_mat_slot(bm_a, om_a, mats["Mat_RedSignal"])
    m_aw = ensure_mat_slot(bm_a, om_a, mats["Mat_WhitePaint"])
    m_as = ensure_mat_slot(bm_a, om_a, mats["Mat_Steel"])
    # Pivot at (0, 4.72, 0.11): arm extends -1.28 m along -X
    add_tapered_cylinder_u(bm_a, (0.0, 0.0, -0.06), (0.0, 0.0, 0.06), 0.10, 0.10, 12, m_as)
    add_box(bm_a, (-0.64, 0.0, 0.0), (1.28, 0.22, 0.04), m_ar)
    add_box(bm_a, (-0.98, 0.0, 0.0), (0.18, 0.23, 0.05), m_aw)
    add_box(bm_a, (0.22, 0.0, 0.0), (0.34, 0.26, 0.06), m_as)  # counterweight spectacle

    root = bpy.data.objects.new("WF_Semaphore_Kit", None)
    bpy.context.collection.objects.link(root)
    finish_mesh_object("Semaphore_Mast", bm_m, om_m, parent=root, box_uv_scale=1.0)
    finish_mesh_object("Semaphore_Arm", bm_a, om_a, parent=root, loc_u=(0.0, 4.72, 0.11), box_uv_scale=0.5)
    export_fbx_and_blend("WF_Semaphore_Kit")

    # Crossing Gate Kit: pedestal + St. Andrew's cross + separate arm extending along +X (scaled by side in Unity)
    mats = reset_scene()
    bm_p = bmesh.new()
    om_p = []
    m_ps = ensure_mat_slot(bm_p, om_p, mats["Mat_Steel"])
    m_pw = ensure_mat_slot(bm_p, om_p, mats["Mat_WhitePaint"])
    m_pr = ensure_mat_slot(bm_p, om_p, mats["Mat_RedSignal"])
    add_box(bm_p, (0.0, 0.56, 0.0), (0.36, 1.12, 0.36), m_ps)
    add_tapered_cylinder_u(bm_p, (0.0, 1.10, 0.0), (0.0, 3.25, 0.0), 0.075, 0.055, 12, m_ps)
    # Crossbuck warning sign
    add_box(bm_p, (0.0, 2.35, 0.10), (0.92, 0.14, 0.04), m_pw, rot_euler_u=(0.0, 0.0, 0.65))
    add_box(bm_p, (0.0, 2.35, 0.10), (0.92, 0.14, 0.04), m_pw, rot_euler_u=(0.0, 0.0, -0.65))
    # Twin hooded lamp visor brackets
    for lx in (-0.22, 0.22):
        add_box(bm_p, (lx, 2.90, 0.04), (0.24, 0.24, 0.20), m_ps)

    bm_g = bmesh.new()
    om_g = []
    m_gr = ensure_mat_slot(bm_g, om_g, mats["Mat_RedSignal"])
    m_gw = ensure_mat_slot(bm_g, om_g, mats["Mat_WhitePaint"])
    m_gs = ensure_mat_slot(bm_g, om_g, mats["Mat_Steel"])
    add_box(bm_g, (-0.36, 0.0, 0.0), (0.55, 0.24, 0.14), m_gs)  # counterweight
    for seg in range(7):
        add_box(bm_g, (0.30 + seg * 0.50, 0.0, 0.0), (0.50, 0.09 - seg * 0.005, 0.06), m_gr if seg % 2 == 0 else m_gw)

    croot = bpy.data.objects.new("WF_Crossing_Gate_Kit", None)
    bpy.context.collection.objects.link(croot)
    finish_mesh_object("Crossing_Pedestal", bm_p, om_p, parent=croot, box_uv_scale=0.8)
    finish_mesh_object("Crossing_Arm", bm_g, om_g, parent=croot, loc_u=(0.0, 1.05, 0.0), box_uv_scale=0.5)
    export_fbx_and_blend("WF_Crossing_Gate_Kit")


def build_trees_and_tea(mats):
    def add_curved_branch(bm, pts, r_start, r_end, sides, mat_idx):
        n = len(pts) - 1
        for i in range(n):
            t0, t1 = i / n, (i + 1) / n
            add_tapered_cylinder_u(bm, pts[i], pts[i + 1], r_start + (r_end - r_start) * t0, r_start + (r_end - r_start) * t1, sides, mat_idx)

    def add_sculpted_foliage_puff(bm, center_u, radii_u, seed: int, subdiv: int, mat_idx: int, wave_amp: float = 0.18):
        """Closed plush 3D volumetric foliage puff displaced by smooth 3D trig harmonics (zero thin paper blades)."""
        tmp = bmesh.new()
        bmesh.ops.create_icosphere(tmp, subdivisions=subdiv, radius=1.0)
        p1, p2, p3 = seed * 0.73, seed * 1.37, seed * 2.11
        rx, ry, rz = radii_u
        cx, cy, cz = center_u
        for v in tmp.verts:
            nx, ny, nz = v.co.x, v.co.y, v.co.z
            lobe = (
                math.sin(nx * 2.9 + p1) * math.cos(ny * 2.7 + p2)
                + 0.55 * math.sin(nz * 3.4 + p3)
                + 0.35 * math.cos((nx - nz) * 4.1 + p1)
            )
            scale = 1.0 + wave_amp * lobe
            vx, vy, vz = cx + nx * rx * scale, cy + ny * ry * scale, cz + nz * rz * scale
            v.co = u2b(vx, vy, vz)
        vmap = {}
        for v in tmp.verts:
            vmap[v.index] = bm.verts.new(v.co)
        for f in tmp.faces:
            nf = bm.faces.new([vmap[v.index] for v in f.verts])
            nf.material_index = mat_idx
        tmp.free()

    def emit_sakura():
        bm = bmesh.new(); om = []
        m_bark = ensure_mat_slot(bm, om, mats["Mat_Bark"])
        m_sl = ensure_mat_slot(bm, om, mats["Mat_SakuraLight"])
        m_sd = ensure_mat_slot(bm, om, mats["Mat_SakuraDeep"])

        # Root flare buttresses + curved organic trunk
        for r_i in range(4):
            ra = r_i * 1.57 + 0.35
            add_curved_branch(bm, [(math.cos(ra) * 0.42, -0.18, math.sin(ra) * 0.42), (math.cos(ra) * 0.15, 0.18, math.sin(ra) * 0.15), (0.0, 0.55, 0.0)], 0.09, 0.05, 5, m_bark)
        add_curved_branch(bm, [(0.0, -0.12, 0.0), (0.14, 0.65, -0.08), (0.08, 1.38, 0.03), (0.02, 1.82, 0.01)], 0.22, 0.11, 8, m_bark)

        limbs = [
            ((0.08, 1.32, -0.04), (-0.65, 2.05, -0.40), (-1.40, 2.52, -0.78), 0.095, 0.030, 11),
            ((0.08, 1.40, 0.02), (0.72, 2.15, 0.35), (1.45, 2.72, 0.64), 0.095, 0.030, 23),
            ((0.06, 1.48, 0.03), (0.25, 2.30, -0.62), (0.45, 3.00, -1.18), 0.085, 0.028, 37),
            ((0.05, 1.52, 0.03), (-0.28, 2.38, 0.65), (-0.48, 3.10, 1.15), 0.085, 0.028, 51),
            ((0.04, 1.65, 0.02), (0.48, 2.65, -0.15), (0.90, 3.38, -0.28), 0.072, 0.024, 67),
            ((0.03, 1.72, 0.01), (-0.42, 2.72, 0.20), (-0.78, 3.48, 0.35), 0.072, 0.024, 83),
        ]
        rng = random.Random(2026)
        for p0, p1, p2, r0, r1, seed in limbs:
            add_curved_branch(bm, [p0, p1, p2], r0, r1, 6, m_bark)
            # Inner deep-pink shadow blossom core + outer plush billowy light-pink puffs
            add_sculpted_foliage_puff(bm, p2, (0.58, 0.36, 0.56), seed * 3, 2, m_sd, wave_amp=0.18)
            for k in range(7):
                ang = k * 2.39996 + seed * 0.2
                dist = 0.28 + 0.55 * (k / 6.0)
                cp = (
                    p2[0] + math.cos(ang) * dist * 0.85,
                    p2[1] + (rng.random() - 0.32) * 0.42,
                    p2[2] + math.sin(ang) * dist * 0.85,
                )
                rx = 0.28 + rng.random() * 0.20
                ry = 0.20 + rng.random() * 0.14
                add_sculpted_foliage_puff(bm, cp, (rx, ry, rx * 0.95), seed * 19 + k, 2, m_sl if k % 3 != 0 else m_sd, wave_amp=0.20)
        for k in range(5):
            ka = k * 1.25
            cp = (math.cos(ka) * 0.36, 3.62 + (k % 2) * 0.18, math.sin(ka) * 0.36)
            add_sculpted_foliage_puff(bm, cp, (0.42, 0.28, 0.40), 900 + k, 2, m_sl, wave_amp=0.18)

        finish_mesh_object("WF_Tree_Sakura", bm, om, box_uv_scale=1.0, flat_faces=False, split_sharp=False, canopy_center_u=(0.0, 2.75, 0.0), canopy_exclude_mats={m_bark})
        export_fbx_and_blend("WF_Tree_Sakura")

    def emit_mountain_pine(stem: str, seed_base: int, height: float, lean_x: float, twin: bool):
        mats_l = reset_scene()
        bm = bmesh.new(); om = []
        m_bark = ensure_mat_slot(bm, om, mats_l["Mat_Bark"])
        m_pine = ensure_mat_slot(bm, om, mats_l["Mat_Pine"])
        m_pinedark = ensure_mat_slot(bm, om, mats_l["Mat_BroadleafDark"])
        rng = random.Random(seed_base)

        def add_pine_stem(x0, z0, x_top, z_top, h, r_base, bough_count, s_off):
            for r_i in range(3):
                ra = r_i * 2.09 + s_off
                add_curved_branch(bm, [(x0 + math.cos(ra) * 0.36, -0.18, z0 + math.sin(ra) * 0.36), (x0, 0.35, z0)], 0.08, 0.04, 5, m_bark)
            segs = 5
            pts = []
            for s_i in range(segs + 1):
                t = s_i / segs
                wob_x = math.sin(t * math.pi * 1.3 + s_off) * 0.20 * t
                wob_z = math.cos(t * math.pi * 1.1 + s_off) * 0.16 * t
                pts.append((x0 + (x_top - x0) * t + wob_x, -0.18 + (h + 0.18) * t, z0 + (z_top - z0) * t + wob_z))
            add_curved_branch(bm, pts, r_base, r_base * 0.20, 7, m_bark)

            for p_i in range(bough_count):
                t = 0.34 + 0.64 * (p_i / max(1, bough_count - 1))
                idx = min(segs - 1, int(t * segs))
                bx = pts[idx][0]; by = pts[idx][1] + (t * segs - idx) * (pts[idx + 1][1] - pts[idx][1]); bz = pts[idx][2]
                ang = p_i * 2.39996 + s_off
                reach = (0.58 + (1.0 - t) * 1.32) * (0.75 + rng.random() * 0.45)
                if p_i >= bough_count - 2:
                    reach *= 0.35
                px = bx + math.cos(ang) * reach
                pz = bz + math.sin(ang) * reach
                py = by + 0.12 + rng.random() * 0.22
                add_curved_branch(bm, [(bx, by, bz), ((bx + px) * 0.5, by + 0.04, (bz + pz) * 0.5), (px, py, pz)], 0.065, 0.020, 5, m_bark)

                # Thick billowy 2-layer flattened mountain pine needle cloud pads
                pr = (0.56 + (1.0 - t) * 0.52) * (0.82 + rng.random() * 0.34)
                ph = pr * (0.36 + rng.random() * 0.12)
                add_sculpted_foliage_puff(bm, (px, py - ph * 0.18, pz), (pr * 0.96, ph * 0.85, pr * 0.92), seed_base + p_i * 19, 1, m_pinedark, wave_amp=0.18)
                add_sculpted_foliage_puff(bm, (px, py + ph * 0.22, pz), (pr * 0.88, ph * 0.82, pr * 0.86), seed_base + p_i * 29 + 7, 1, m_pine if t > 0.45 else m_pinedark, wave_amp=0.20)

        if twin:
            add_pine_stem(-0.12, 0.0, -0.78, -0.35, height * 0.92, 0.19, 11, 0.4)
            add_pine_stem(0.12, 0.0, 0.68, 0.42, height, 0.21, 13, 2.1)
        else:
            add_pine_stem(0.0, 0.0, lean_x, (rng.random() - 0.5) * 0.6, height, 0.24, 16, 0.9)

        finish_mesh_object(stem, bm, om, box_uv_scale=1.0, flat_faces=False, split_sharp=False, canopy_center_u=(lean_x * 0.5, height * 0.62, 0.0), canopy_exclude_mats={m_bark})
        export_fbx_and_blend(stem)

    def emit_broadleaf(stem: str, seed_base: int, height: float, spread: float, multi_stem: bool):
        mats_l = reset_scene()
        bm = bmesh.new(); om = []
        m_bark = ensure_mat_slot(bm, om, mats_l["Mat_Bark"])
        m_bl1 = ensure_mat_slot(bm, om, mats_l["Mat_Broadleaf"])
        m_bl2 = ensure_mat_slot(bm, om, mats_l["Mat_BroadleafDark"])
        rng = random.Random(seed_base)

        stems = 3 if multi_stem else 1
        for st_i in range(stems):
            ang_s = st_i * 2.1 + 0.3
            base_p = (math.cos(ang_s) * 0.14, -0.18, math.sin(ang_s) * 0.14) if multi_stem else (0.0, -0.18, 0.0)
            mid_p = (base_p[0] * 1.5, height * 0.22, base_p[2] * 1.5)
            fork_p = (math.cos(ang_s) * 0.48, height * 0.44, math.sin(ang_s) * 0.48) if multi_stem else ((rng.random() - 0.5) * 0.24, height * 0.44, (rng.random() - 0.5) * 0.24)
            add_curved_branch(bm, [base_p, mid_p, fork_p], 0.22 if not multi_stem else 0.13, 0.12 if not multi_stem else 0.07, 7, m_bark)

            bough_n = 3 if multi_stem else 6
            for b_i in range(bough_n):
                ba = b_i * 2.39996 + st_i * 1.7 + seed_base * 0.1
                br = spread * (0.48 + 0.52 * rng.random())
                bh = height * (0.64 + 0.32 * (b_i / max(1, bough_n - 1)))
                bp = (fork_p[0] + math.cos(ba) * br, bh, fork_p[2] + math.sin(ba) * br)
                b_mid = ((fork_p[0] + bp[0]) * 0.5, (fork_p[1] + bp[1]) * 0.5 + 0.12, (fork_p[2] + bp[2]) * 0.5)
                add_curved_branch(bm, [fork_p, b_mid, bp], 0.085, 0.028, 6, m_bark)

                # Inner shadow core + 4 overlapping plush outer leaf lobes
                core_r = 0.62 * (spread / 1.45)
                add_sculpted_foliage_puff(bm, bp, (core_r, core_r * 0.72, core_r), seed_base + st_i * 100 + b_i * 11, 1, m_bl2, wave_amp=0.18)
                for sub_k in range(4):
                    sa = ba + (sub_k - 1.5) * 0.68
                    sd = 0.32 + sub_k * 0.16
                    cp = (bp[0] + math.cos(sa) * sd, bp[1] + (rng.random() - 0.25) * 0.42, bp[2] + math.sin(sa) * sd)
                    cr = (0.42 + rng.random() * 0.26) * (spread / 1.45)
                    add_sculpted_foliage_puff(bm, cp, (cr, cr * 0.76, cr * 0.94), seed_base + st_i * 100 + b_i * 19 + sub_k, 1,
                        m_bl1 if (b_i + sub_k) % 3 != 0 else m_bl2, wave_amp=0.20)

        finish_mesh_object(stem, bm, om, box_uv_scale=1.0, flat_faces=False, split_sharp=False, canopy_center_u=(0.0, height * 0.68, 0.0), canopy_exclude_mats={m_bark})
        export_fbx_and_blend(stem)

    def emit_shrub(stem: str, seed_base: int, width: float, height: float, use_tea_tone: bool):
        mats_l = reset_scene()
        bm = bmesh.new(); om = []
        m_bl1 = ensure_mat_slot(bm, om, mats_l["Mat_Broadleaf"])
        m_bl2 = ensure_mat_slot(bm, om, mats_l["Mat_BroadleafDark"])
        m_tea = ensure_mat_slot(bm, om, mats_l["Mat_Tea"])
        rng = random.Random(seed_base)
        for k in range(8):
            ang = k * 2.39996 + seed_base * 0.2
            dist = width * (0.06 + 0.32 * (k / 7.0))
            cx = math.cos(ang) * dist
            cz = math.sin(ang) * dist
            cy = height * (0.34 + 0.22 * (1.0 - k / 8.0))
            rx = width * (0.26 + rng.random() * 0.14)
            ry = height * (0.32 + rng.random() * 0.16)
            mat_k = m_tea if (use_tea_tone and k % 2 == 0) else (m_bl1 if k % 2 == 0 else m_bl2)
            add_sculpted_foliage_puff(bm, (cx, cy, cz), (rx, ry, rx), seed_base + k * 29, 2, mat_k, wave_amp=0.20)
        finish_mesh_object(stem, bm, om, box_uv_scale=0.8, flat_faces=False, split_sharp=False, canopy_center_u=(0.0, height * 0.35, 0.0))
        export_fbx_and_blend(stem)

    emit_sakura()
    emit_mountain_pine("WF_Tree_Pine", 101, 5.8, 0.35, False)
    emit_mountain_pine("WF_Tree_Pine_A", 101, 6.2, 0.42, False)
    emit_mountain_pine("WF_Tree_Pine_B", 202, 4.7, 1.05, False)
    emit_mountain_pine("WF_Tree_Pine_C", 303, 5.1, 0.15, True)

    emit_broadleaf("WF_Tree_Broadleaf", 401, 5.6, 1.55, False)
    emit_broadleaf("WF_Tree_Broadleaf_A", 401, 5.8, 1.65, False)
    emit_broadleaf("WF_Tree_Broadleaf_B", 502, 6.7, 1.25, False)
    emit_broadleaf("WF_Tree_Broadleaf_C", 603, 3.8, 1.35, True)

    emit_shrub("WF_Shrub_A", 701, 1.35, 0.68, False)
    emit_shrub("WF_Shrub_B", 802, 1.15, 0.85, True)

    # 4. Contoured Tea Plantation Row (varied asymmetric Zhejiang tea bushes + stone terrace curb)
    mats_l = reset_scene()
    bm = bmesh.new(); om = []
    m_gran = ensure_mat_slot(bm, om, mats_l["Mat_Granite"])
    m_tea1 = ensure_mat_slot(bm, om, mats_l["Mat_Tea"])
    m_tea2 = ensure_mat_slot(bm, om, mats_l["Mat_TeaDark"])
    add_box(bm, (-0.64, -0.10, 0.0), (0.30, 0.85, 8.2), m_gran)
    rng_t = random.Random(8842)
    for k in range(13):
        z_c = -3.72 + k * 0.62 + (rng_t.random() - 0.5) * 0.14
        x_c = 0.05 + (rng_t.random() - 0.5) * 0.16
        rx = 0.56 + rng_t.random() * 0.22
        ry = 0.44 + rng_t.random() * 0.22
        rz = 0.58 + rng_t.random() * 0.22
        add_sculpted_foliage_puff(bm, (x_c, 0.36 + rng_t.random() * 0.08, z_c), (rx, ry, rz), 700 + k, 1, m_tea1 if k % 2 == 0 else m_tea2, wave_amp=0.16)
    finish_mesh_object("WF_Tea_Row_8m", bm, om, box_uv_scale=0.8, flat_faces=False, split_sharp=False, canopy_center_u=(0.05, 0.25, 0.0), canopy_exclude_mats={m_gran})
    export_fbx_and_blend("WF_Tea_Row_8m")


def build_civil_earthworks(mats):
    # 1. WF_Retaining_Wall_10m: battered hillside stone retaining wall with coping & weep holes
    # Placed at track edge x = 0 (+Right side uphill cut), z = -5..+5, base y = 0..+4.4
    bm = bmesh.new()
    om = []
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    m_stee = ensure_mat_slot(bm, om, mats["Mat_Steel"])
    # Battered trapezoid cross-section in XY extruded along Z (-5..+5):
    # trackside face batters backward from x=0 at y=-0.4 to x=+0.45 at y=4.2
    # Wall face height 3.0m (-0.5..2.9) matching 32-deg hillside cut without sticking above slope
    wall_poly = [(0.0, -0.5), (1.35, -0.5), (1.15, 2.9), (0.35, 2.9)]
    add_prism_extrude(bm, wall_poly, "z", -5.0, 5.0, m_gran)
    # Stone coping cap + stepped buttress pilasters every 5 m
    add_box(bm, (0.75, 3.00, 0.0), (0.94, 0.22, 10.0), m_gran)
    for pz in (-4.75, 0.0, 4.75):
        add_box(bm, (0.18, 1.35, pz), (0.40, 3.1, 0.42), m_gran)
    # Recessed drainage weep pipes along lower course
    for wz in (-3.2, 0.0, 3.2):
        add_tapered_cylinder_u(bm, (0.04, 0.55, wz), (-0.06, 0.55, wz), 0.07, 0.07, 8, m_stee)
    finish_mesh_object("WF_Retaining_Wall_10m", bm, om, box_uv_scale=1.2)
    export_fbx_and_blend("WF_Retaining_Wall_10m")

    # 2. WF_Tunnel_Ridge_Overburden: faceted granite mountain mass burying Laoyaxia portal (-z = 0..-48)
    # Leaves track bore clear (|x| <= 4.2 m, y <= 7.0 m), arches cleanly up to 27 m ridge above portal
    mats = reset_scene()
    bm = bmesh.new()
    om = []
    m_rock = ensure_mat_slot(bm, om, mats["Mat_RockGorge"])
    rng = random.Random(1800)

    # Profile slices along Z (from z = +1.5 portal collar back to z = -48 inside mountain)
    z_slices = [1.5, -2.0, -8.0, -16.0, -26.0, -37.0, -48.0]
    x_cols = [-28.0, -19.0, -11.5, -6.0, -3.5, 0.0, 3.5, 6.0, 11.5, 19.0, 28.0]
    grid = []
    for iz, zv in enumerate(z_slices):
        row = []
        z_arch_t = min(1.0, max(0.0, (-zv) / 20.0))
        ridge_boost = math.sin(min(1.0, max(0.0, (-zv) / 48.0)) * math.pi * 0.82) * 11.0
        for ix, xv in enumerate(x_cols):
            ax = abs(xv)
            if ax <= 4.2:
                # Over the tunnel portal crown: minimum y = 7.35 at collar rising toward ridge
                base_y = 7.35 + (4.2 - ax) * 0.45 + z_arch_t * 9.5 + ridge_boost
            elif ax <= 12.0:
                t = (ax - 4.2) / 7.8
                base_y = (1.0 - t) * (7.35 + z_arch_t * 9.5) + t * (13.0 + ridge_boost * 0.8)
            else:
                # Slopes down smoothly outward into valley/gorge walls
                t = (ax - 12.0) / 16.0
                base_y = (13.0 + ridge_boost * 0.8) * (1.0 - 0.85 * t) - 2.5 * t
            if iz == 0 and ax > 4.2:
                base_y = min(base_y, 7.6 - (ax - 4.2) * 0.35)
            jitter = (rng.random() - 0.5) * (1.8 if ax > 5.0 else 0.7)
            row.append(bm.verts.new(u2b(xv, base_y + jitter, zv)))
        grid.append(row)

    for iz in range(len(z_slices) - 1):
        for ix in range(len(x_cols) - 1):
            a = grid[iz][ix]
            b = grid[iz][ix + 1]
            c = grid[iz + 1][ix + 1]
            d = grid[iz + 1][ix]
            bm.faces.new([a, b, c, d]).material_index = m_rock

    # Front rock collar skirt left/right of portal walls (|x| >= 4.9 down to -2.0) so no gap at ground seam
    for sx in (-1, 1):
        skirt_poly = [(sx * 4.7, -2.0), (sx * 19.0, -2.0), (sx * 12.0, 5.2), (sx * 4.7, 7.2)]
        add_prism_extrude(bm, skirt_poly, "z", -3.0, 2.2, m_rock)

    finish_mesh_object("WF_Tunnel_Ridge_Overburden", bm, om, box_uv_scale=2.5, flat_faces=True)
    export_fbx_and_blend("WF_Tunnel_Ridge_Overburden")

    # 3 & 4. Sculpted Faceted Granite Rock Outcrops for K2+100 & K3+500 cut-slope toes
    outcrop_specs = [
        ("WF_Rock_Outcrop_A", 9101, [(0.0, 0.55, 0.0, 2.4, 1.45, 2.1), (-1.2, 0.35, 1.3, 1.5, 1.0, 1.4), (1.3, 0.40, -1.1, 1.4, 1.15, 1.5)]),
        ("WF_Rock_Outcrop_B", 9207, [(0.0, 0.70, 0.0, 2.8, 1.80, 2.6), (1.4, 0.45, 1.4, 1.6, 1.25, 1.7), (-1.3, 0.50, -1.4, 1.5, 1.10, 1.6)]),
    ]
    for stem, seed_base, lobes in outcrop_specs:
        mats = reset_scene()
        bm = bmesh.new()
        om = []
        m_rock = ensure_mat_slot(bm, om, mats["Mat_RockGorge"])
        for idx, (lx, ly, lz, rx, ry, rz) in enumerate(lobes):
            add_organic_cluster(bm, (lx, ly, lz), (rx, ry, rz), seed_base + idx * 17, 2, m_rock, jitter=0.34)
        finish_mesh_object(stem, bm, om, box_uv_scale=1.6, flat_faces=True)
        export_fbx_and_blend(stem)


def build_wayside_canon_kit(mats):
    """Build canon K0-K8 civil & wayside structures: culvert, gang hut, rail rack, unguarded crossing, switch, fouling post, lattice slope, km post, wayside signs."""
    # 1. WF_Cement_Culvert (K5+200: creek flows along X -6..+6 under rail Z)
    bm = bmesh.new(); om = []
    m_conc = ensure_mat_slot(bm, om, mats["Mat_Concrete"])
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    # Bottom invert slab, two side barrel walls (z=+-2.15), top deck slab supporting ballast (y=-0.72..-0.45)
    add_box(bm, (0.0, -3.72, 0.0), (13.0, 0.36, 5.2), m_conc)
    add_box(bm, (0.0, -2.15, -2.15), (12.0, 2.95, 0.50), m_conc)
    add_box(bm, (0.0, -2.15, 2.15), (12.0, 2.95, 0.50), m_conc)
    add_box(bm, (0.0, -0.60, 0.0), (12.2, 0.34, 5.0), m_conc)
    # Track-side deck ballast curbs + flared stone wing walls at x=+-5.8
    for sz in (-2.32, 2.32):
        add_box(bm, (0.0, -0.35, sz), (12.2, 0.24, 0.34), m_gran)
    for sx in (-1, 1):
        add_box(bm, (sx * 5.9, 0.05, 0.0), (0.55, 0.65, 5.6), m_conc)  # headwall parapet
        for sz in (-1, 1):
            add_box(bm, (sx * 7.4, -2.05, sz * 3.15), (0.45, 3.3, 3.2), m_gran, rot_euler_u=(0.0, sx * sz * 0.48, 0.0))
    finish_mesh_object("WF_Cement_Culvert", bm, om, box_uv_scale=1.2)
    export_fbx_and_blend("WF_Cement_Culvert")

    # 2. WF_Track_Gang_Hut (K5+200 lineside brick/plaster tool house)
    mats = reset_scene()
    bm = bmesh.new(); om = []
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    m_plas = ensure_mat_slot(bm, om, mats["Mat_Plaster"])
    m_tera = ensure_mat_slot(bm, om, mats["Mat_Terracotta"])
    m_timb = ensure_mat_slot(bm, om, mats["Mat_Timber"])
    m_win = ensure_mat_slot(bm, om, mats["Mat_WindowLit"])
    add_box(bm, (0.0, 0.16, 0.0), (3.8, 0.32, 4.6), m_gran)
    add_box(bm, (0.0, 1.52, 0.0), (3.6, 2.45, 4.4), m_plas)
    add_bevel_roof(bm, 2.75, 3.6, 4.4, 1.15, 0.85, 0.85, 3.6, m_tera, m_timb)
    add_box(bm, (-1.82, 1.15, -0.7), (0.10, 1.95, 0.95), m_timb)
    add_box(bm, (-1.82, 1.55, 0.95), (0.10, 0.92, 0.95), m_timb)
    add_box(bm, (-1.84, 1.55, 0.95), (0.04, 0.78, 0.80), m_win)
    finish_mesh_object("WF_Track_Gang_Hut", bm, om, box_uv_scale=1.1)
    export_fbx_and_blend("WF_Track_Gang_Hut")

    # 3. WF_Rail_Storage_Rack (sleeper stack + spare rail rack)
    mats = reset_scene()
    bm = bmesh.new(); om = []
    m_conc = ensure_mat_slot(bm, om, mats["Mat_Concrete"])
    m_stee = ensure_mat_slot(bm, om, mats["Mat_Steel"])
    for sz in (-2.2, 0.0, 2.2):
        add_box(bm, (0.0, 0.36, sz), (0.12, 0.72, 0.12), m_stee)
        add_box(bm, (0.0, 0.72, sz), (1.05, 0.10, 0.10), m_stee)
    for rx in (-0.32, 0.0, 0.32):
        add_box(bm, (rx, 0.86, 0.0), (0.07, 0.17, 6.4), m_stee)
    for layer in range(3):
        for k in range(3):
            add_box(bm, (1.45, 0.10 + layer * 0.20, -0.45 + k * 0.45), (2.5, 0.17, 0.25), m_conc)
    finish_mesh_object("WF_Rail_Storage_Rack", bm, om, box_uv_scale=0.8)
    export_fbx_and_blend("WF_Rail_Storage_Rack")

    # 4. WF_Crossing_Unguarded (multi-plank timber deck, beveled approach ramps, steel guard rails, banded guard posts & Chinese X crossbuck)
    mats = reset_scene()
    bm = bmesh.new(); om = []
    m_timb = ensure_mat_slot(bm, om, mats["Mat_Timber"])
    m_whit = ensure_mat_slot(bm, om, mats["Mat_WhitePaint"])
    m_red = ensure_mat_slot(bm, om, mats["Mat_RedSignal"])
    m_stee = ensure_mat_slot(bm, om, mats["Mat_Steel"])
    m_conc = ensure_mat_slot(bm, om, mats["Mat_Concrete"])

    # 4 gauge planks with crisp seams + 2 outer approach planks
    for gx in (-0.45, -0.15, 0.15, 0.45):
        add_box(bm, (gx, -0.062, 0.0), (0.27, 0.12, 4.4), m_timb)
    for ox in (-1.06, 1.06):
        add_box(bm, (ox, -0.068, 0.0), (0.46, 0.12, 4.4), m_timb)

    # Beveled concrete/timber approach ramps seating smoothly into ballast & dirt road
    add_prism_extrude(bm, [(-2.55, -0.34), (-1.29, -0.02), (-1.29, -0.34)], "z", -2.25, 2.25, m_conc)
    add_prism_extrude(bm, [(1.29, -0.02), (2.55, -0.34), (1.29, -0.34)], "z", -2.25, 2.25, m_conc)

    # Paired steel check/guard rails inside gauge with flared wing ends
    for gx in (-0.64, 0.64):
        add_box(bm, (gx, -0.075, 0.0), (0.055, 0.13, 4.6), m_stee)
        sgn_x = -1.0 if gx < 0 else 1.0
        add_box(bm, (gx - sgn_x * 0.05, -0.075, 2.45), (0.05, 0.12, 0.42), m_stee, rot_euler_u=(0.0, sgn_x * 0.22, 0.0))
        add_box(bm, (gx - sgn_x * 0.05, -0.075, -2.45), (0.05, 0.12, 0.42), m_stee, rot_euler_u=(0.0, -sgn_x * 0.22, 0.0))

    # 4 banded red/white guard posts with concrete collars
    for sx in (-2.85, 2.85):
        for sz in (-2.35, 2.35):
            add_tapered_cylinder_u(bm, (sx, -0.42, sz), (sx, 0.08, sz), 0.13, 0.125, 8, m_conc)
            add_tapered_cylinder_u(bm, (sx, 0.08, sz), (sx, 0.32, sz), 0.092, 0.090, 8, m_whit)
            add_tapered_cylinder_u(bm, (sx, 0.32, sz), (sx, 0.52, sz), 0.090, 0.088, 8, m_red)
            add_tapered_cylinder_u(bm, (sx, 0.52, sz), (sx, 0.72, sz), 0.088, 0.086, 8, m_whit)
            add_tapered_cylinder_u(bm, (sx, 0.72, sz), (sx, 0.92, sz), 0.086, 0.072, 8, m_red)

    # Chinese St. Andrew's cross sign with concrete plinth, striped black/white post & red warning blade tips
    cx_p, cz_p = -3.15, -2.45
    add_tapered_cylinder_u(bm, (cx_p, -0.42, cz_p), (cx_p, 0.12, cz_p), 0.14, 0.12, 8, m_conc)
    for b_idx in range(6):
        y0 = 0.12 + b_idx * 0.47
        y1 = y0 + 0.47
        add_tapered_cylinder_u(bm, (cx_p, y0, cz_p), (cx_p, y1, cz_p), 0.072 - b_idx * 0.002, 0.070 - b_idx * 0.002, 8, m_stee if b_idx % 2 == 0 else m_whit)
    for ang in (0.62, -0.62):
        add_box(bm, (cx_p, 2.42, cz_p + 0.09), (0.98, 0.15, 0.04), m_whit, rot_euler_u=(0.0, 0.0, ang))
        dx_t = 0.41 * math.cos(ang)
        dy_t = 0.41 * math.sin(ang)
        add_box(bm, (cx_p + dx_t, 2.42 + dy_t, cz_p + 0.092), (0.18, 0.154, 0.042), m_red, rot_euler_u=(0.0, 0.0, ang))
        add_box(bm, (cx_p - dx_t, 2.42 - dy_t, cz_p + 0.092), (0.18, 0.154, 0.042), m_red, rot_euler_u=(0.0, 0.0, ang))
    add_box(bm, (cx_p, 2.42, cz_p + 0.115), (0.14, 0.14, 0.03), m_stee)
    finish_mesh_object("WF_Crossing_Unguarded", bm, om, box_uv_scale=0.8)
    export_fbx_and_blend("WF_Crossing_Unguarded")

    # 5. WF_Switch_Stand_Weighted & WF_Fouling_Marker
    mats = reset_scene()
    bm = bmesh.new(); om = []
    m_stee = ensure_mat_slot(bm, om, mats["Mat_Steel"])
    m_red = ensure_mat_slot(bm, om, mats["Mat_RedSignal"])
    m_whit = ensure_mat_slot(bm, om, mats["Mat_WhitePaint"])
    add_box(bm, (0.0, -0.10, 0.0), (0.65, 0.24, 0.45), m_stee)
    add_tapered_cylinder_u(bm, (0.0, 0.02, 0.0), (0.0, 1.35, 0.0), 0.04, 0.035, 10, m_stee)
    add_box(bm, (0.0, 1.35, 0.0), (0.28, 0.28, 0.16), m_whit)
    add_box(bm, (-0.34, 0.35, 0.0), (0.65, 0.05, 0.05), m_stee, rot_euler_u=(0.0, 0.0, 0.55))
    add_tapered_cylinder_u(bm, (-0.58, 0.52, -0.06), (-0.58, 0.52, 0.06), 0.14, 0.14, 12, m_red)
    finish_mesh_object("WF_Switch_Stand_Weighted", bm, om, box_uv_scale=0.5)
    export_fbx_and_blend("WF_Switch_Stand_Weighted")

    mats = reset_scene()
    bm = bmesh.new(); om = []
    m_whit = ensure_mat_slot(bm, om, mats["Mat_WhitePaint"])
    m_red = ensure_mat_slot(bm, om, mats["Mat_RedSignal"])
    add_tapered_cylinder_u(bm, (0.0, -0.25, 0.0), (0.0, 0.22, 0.0), 0.08, 0.075, 12, m_whit)
    add_tapered_cylinder_u(bm, (0.0, 0.22, 0.0), (0.0, 0.36, 0.0), 0.075, 0.068, 12, m_red)
    finish_mesh_object("WF_Fouling_Marker", bm, om, box_uv_scale=0.5)
    export_fbx_and_blend("WF_Fouling_Marker")

    # 6. WF_Lattice_Slope_10m (10m angled 29-deg concrete diamond lattice slope protection hugging +X hillside)
    mats = reset_scene()
    bm = bmesh.new(); om = []
    m_conc = ensure_mat_slot(bm, om, mats["Mat_Concrete"])
    # Origin at toe x=0, y=0; climbs +4.5m along +X (+2.5m up = 29 deg batter)
    add_box(bm, (0.0, 0.20, 0.0), (0.32, 0.45, 10.0), m_conc)
    add_box(bm, (4.5, 2.50, 0.0), (0.32, 0.36, 10.0), m_conc)
    for k in range(-4, 5):
        zc = k * 1.15
        add_box(bm, (2.25, 1.32, zc), (0.18, 5.15, 0.22), m_conc, rot_euler_u=(0.58, 0.0, -1.06))
        add_box(bm, (2.25, 1.32, zc), (0.18, 5.15, 0.22), m_conc, rot_euler_u=(-0.58, 0.0, -1.06))
    finish_mesh_object("WF_Lattice_Slope_10m", bm, om, box_uv_scale=1.0)
    export_fbx_and_blend("WF_Lattice_Slope_10m")

    # 7. WF_Km_Post
    mats = reset_scene()
    bm = bmesh.new(); om = []
    m_whit = ensure_mat_slot(bm, om, mats["Mat_WhitePaint"])
    m_gran = ensure_mat_slot(bm, om, mats["Mat_Granite"])
    add_box(bm, (0.0, 0.55, 0.0), (0.20, 1.20, 0.14), m_whit)
    add_box(bm, (0.0, 1.18, 0.0), (0.22, 0.10, 0.16), m_gran)
    finish_mesh_object("WF_Km_Post", bm, om, box_uv_scale=0.5)
    export_fbx_and_blend("WF_Km_Post")

    # 8. Wayside Railway Signs (post + opaque core + un-mirrored front +Z & back -Z planar UV plates)
    sign_specs = [
        ("WF_Wayside_Sign_Whistle", "Mat_SignWhistle", 0.54, 0.54),
        ("WF_Wayside_Sign_Speed45", "Mat_SignSpeed45", 0.58, 0.58),
        ("WF_Wayside_Sign_SpeedEnd", "Mat_SignSpeedEnd", 0.58, 0.58),
        ("WF_Wayside_Sign_GradeUp12", "Mat_SignGradeUp12", 0.86, 0.44),
        ("WF_Wayside_Sign_GradeUp7", "Mat_SignGradeUp7", 0.86, 0.44),
        ("WF_Wayside_Sign_CurveK2100", "Mat_SignCurveK2100", 0.96, 0.48),
    ]
    for stem, mkey, sw, sh in sign_specs:
        mats = reset_scene()
        bm = bmesh.new(); om = []
        m_stee = ensure_mat_slot(bm, om, mats["Mat_Steel"])
        m_sign = ensure_mat_slot(bm, om, mats[mkey])
        add_tapered_cylinder_u(bm, (0.0, -0.2, 0.0), (0.0, 2.35, 0.0), 0.055, 0.045, 10, m_stee)
        cy = 2.15
        add_box(bm, (0.0, cy, 0.0), (sw + 0.04, sh + 0.04, 0.05), m_stee)
        skip = set()
        hw, hh, hz = sw * 0.5, sh * 0.5, 0.030
        # +Z face (facing oncoming train moving -Z): screen-left is +X, screen-right is -X
        skip.add(add_quad_u(bm, [(hw, cy - hh, hz), (-hw, cy - hh, hz), (-hw, cy + hh, hz), (hw, cy + hh, hz)], m_sign, [(0, 0), (1, 0), (1, 1), (0, 1)]))
        # -Z face (reverse view): screen-left is -X, screen-right is +X
        skip.add(add_quad_u(bm, [(-hw, cy - hh, -hz), (hw, cy - hh, -hz), (hw, cy + hh, -hz), (-hw, cy + hh, -hz)], m_sign, [(0, 0), (1, 0), (1, 1), (0, 1)]))
        finish_mesh_object(stem, bm, om, box_uv_scale=0.8, skip_uv_faces=skip)
        export_fbx_and_blend(stem)


def build_solid_3d_grass(mats):
    """Export solid 3D V-folded grass cluster meshes (no alpha cards) for GPU-instanced URP terrain grass."""
    specs = [
        ("WF_Grass_Cluster_3D", 24, 0.36, 0.036, 0.42, 3101),
        ("WF_Grass_Cluster_Tall_3D", 20, 0.58, 0.042, 0.55, 3209),
    ]
    for stem, blade_count, base_h, base_w, rad, seed in specs:
        bm = bmesh.new()
        om = []
        m_lit = ensure_mat_slot(bm, om, mats["Mat_Broadleaf"])
        m_dark = ensure_mat_slot(bm, om, mats["Mat_BroadleafDark"])
        rng = random.Random(seed)
        for i in range(blade_count):
            ang = 2.0 * math.pi * i / blade_count + rng.uniform(-0.28, 0.28)
            dist = rng.uniform(0.02, rad)
            bx = math.cos(ang) * dist
            bz = math.sin(ang) * dist
            h = base_h * rng.uniform(0.72, 1.25)
            w_b = base_w * rng.uniform(0.82, 1.18)
            arch = h * rng.uniform(0.28, 0.55)
            dx = math.cos(ang)
            dz = math.sin(ang)
            sx = -dz
            sz = dx
            mat_idx = m_lit if (i % 3 != 0) else m_dark

            v_l = bm.verts.new(u2b(bx - sx * w_b, -0.02, bz - sz * w_b))
            v_r = bm.verts.new(u2b(bx + sx * w_b, -0.02, bz + sz * w_b))
            v_ml = bm.verts.new(u2b(bx + dx * arch * 0.42 - sx * w_b * 0.55, h * 0.54, bz + dz * arch * 0.42 - sz * w_b * 0.55))
            v_mr = bm.verts.new(u2b(bx + dx * arch * 0.42 + sx * w_b * 0.55, h * 0.54, bz + dz * arch * 0.42 + sz * w_b * 0.55))
            v_tip = bm.verts.new(u2b(bx + dx * arch, h, bz + dz * arch))
            for tri in [(v_l, v_r, v_mr), (v_l, v_mr, v_ml), (v_ml, v_mr, v_tip)]:
                f = bm.faces.new(tri)
                f.material_index = mat_idx
        finish_mesh_object(stem, bm, om, box_uv_scale=0.5)
        export_fbx_and_blend(stem)


def main():
    if "--only-stage-b" in sys.argv:
        mats = reset_scene()
        build_wufeng_station(mats)
        mats = reset_scene()
        build_solid_3d_grass(mats)
        print("WUFENG_BLENDER_STAGE_B_OK")
        return

    if "--only-station-area" in sys.argv:
        mats = reset_scene()
        build_wufeng_station(mats)
        mats = reset_scene()
        build_platform_modules(mats)
        mats = reset_scene()
        build_station_furniture(mats)
        print("WUFENG_BLENDER_STATION_AREA_OK")
        return

    if "--only-wufeng-station" in sys.argv:
        mats = reset_scene()
        build_wufeng_station(mats)
        print("WUFENG_BLENDER_STATION_OK")
        return

    if "--only-trees" in sys.argv:
        mats = reset_scene()
        build_trees_and_tea(mats)
        print("WUFENG_BLENDER_TREES_OK")
        return

    mats = reset_scene()
    build_wufeng_station(mats)

    mats = reset_scene()
    build_chashan_station(mats)

    mats = reset_scene()
    build_canopy_bay(mats)

    mats = reset_scene()
    build_platform_modules(mats)

    mats = reset_scene()
    build_songqiao_viaduct(mats)

    mats = reset_scene()
    build_tunnel_portal(mats)

    mats = reset_scene()
    build_chashan_pavilion(mats)

    mats = reset_scene()
    build_depot_shed(mats)

    mats = reset_scene()
    build_village_cottage(mats)

    mats = reset_scene()
    build_station_sign(mats, "WF_Station_Sign_Wufeng", "Mat_SignWufeng")

    mats = reset_scene()
    build_station_sign(mats, "WF_Station_Sign_Chashan", "Mat_SignChashan")

    mats = reset_scene()
    build_props(mats)

    mats = reset_scene()
    build_semaphore_and_crossing(mats)

    mats = reset_scene()
    build_trees_and_tea(mats)

    mats = reset_scene()
    build_civil_earthworks(mats)

    mats = reset_scene()
    build_wayside_canon_kit(mats)

    fbxs = sorted(OUT_DIR.glob("WF_*.fbx"))
    print(f"WUFENG_BLENDER_KIT_OK count={len(fbxs)}")


if __name__ == "__main__":
    main()
