"""Cut real eye openings into Suiyue's face and let the eyelids close over them.

The painted eye inside the opening is kept as a surface just behind the skin,
so the open face looks unchanged. Blink then moves the surrounding skin and the
painted upper lash over it; nothing is added with a flat colour.

Run Blender 5.2 in background:
  --python <this file> -- <input.fbx> <body-albedo.png> <output.fbx>
"""

import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

MARKER = "suiyue_eye_openings"
# Openings traced on a 1400 px orthographic view, 0.05 mm per pixel,
# centred on (centre_x, 1.547).
TRACES = {
    "R": (-.048, [(385, 560), (430, 505), (500, 470), (580, 458), (700, 468), (850, 488), (950, 525),
                  (1030, 585), (1088, 655), (1070, 725), (1000, 835), (920, 922), (835, 976), (760, 988),
                  (680, 968), (580, 922), (482, 852), (422, 782), (385, 700), (370, 620)]),
    "L": (.048, [(212, 668), (300, 580), (400, 530), (520, 482), (650, 465), (750, 458), (850, 470),
                 (950, 502), (1038, 570), (1030, 700), (962, 812), (880, 902), (800, 958), (728, 986),
                 (580, 990), (452, 950), (378, 882), (300, 832), (242, 762)]),
}
DEPTH = .0016       # how far behind the skin the painted eye sits
LASH = .0058        # height of the painted upper lash above the opening
LASH_CLOSED = .055   # remaining share of that height when closed
FIXED_TOP = 1.5742  # just under the brow: skin above does not move
CORNER = .021       # how far past the corners the lid still follows
CORNER_FULL = .0105 # the painted lash wing moves as one up to here
SAG = .0046         # how far the closed line dips below the corners
# Closed line ends, by distance from the middle of the face, shared by both eyes.
INNER_END, OUTER_END = (.0245, 1.5405), (.0735, 1.5432)


def outline(side):
    centre, pixels = TRACES[side]
    inner = 1 if side == "R" else -1      # image direction towards the nose
    points = []
    for u, v in pixels:
        # Take in the painted white and lower lash, so only clean skin is left outside.
        spread = smooth((v - 540) / 120)
        u += max(min((u - 700) / 220, 1), -1) * ((150 if side == "R" else 110) if (u - 700) * inner > 0 else 0) * spread
        v += 62 * smooth((v - 620) / 180)
        points.append((centre + (u - 700) * .00005, 1.547 - (v - 700) * .00005))
    return np.array(points)


def inside(x, z, polygon):
    result = False
    for (ax, az), (bx, bz) in zip(polygon, np.roll(polygon, -1, axis=0)):
        if (az > z) != (bz > z) and x < ax + (z - az) * (bx - ax) / (bz - az):
            result = not result
    return result


def crossing(a, b, polygon):
    """Smallest parameter along segment a->b (x, z) that meets the outline."""
    best = None
    d = b - a
    for p, q in zip(polygon, np.roll(polygon, -1, axis=0)):
        e = q - p
        denom = d[0] * e[1] - d[1] * e[0]
        if abs(denom) < 1e-14:
            continue
        t = ((p - a)[0] * e[1] - (p - a)[1] * e[0]) / denom
        s = ((p - a)[0] * d[1] - (p - a)[1] * d[0]) / denom
        if 0 <= t <= 1 and 0 <= s <= 1 and (best is None or t < best):
            best = t
    return best


def smooth(t):
    t = min(max(t, 0.), 1.)
    return t * t * (3 - 2 * t)


def darkest_uv(albedo):
    """UV of the darkest evenly coloured 8 px block: the painted lash colour."""
    image = bpy.data.images.load(str(albedo))
    w, h = image.size
    pixels = np.empty(w * h * 4, dtype=np.float32)
    image.pixels.foreach_get(pixels)
    blocks = pixels.reshape(h, w, 4)[:h // 8 * 8, :w // 8 * 8, :3].reshape(h // 8, 8, w // 8, 8, 3)
    mean, spread = blocks.mean(axis=(1, 3)), blocks.std(axis=(1, 3)).sum(axis=-1)
    # Atlas padding is pure black too, so aim just above it.
    score = np.linalg.norm(mean - np.array((.03, .02, .025), dtype=np.float32), axis=-1) + spread * 3
    row, column = np.unravel_index(np.argmin(score), score.shape)
    return ((column * 8 + 4) / w, (row * 8 + 4) / h)


def closed_line(distance):
    """Height of the closed lid at a distance from the middle of the face."""
    outward = min(max((distance - INNER_END[0]) / (OUTER_END[0] - INNER_END[0]), 0.), 1.)
    flick = .0011 * smooth((distance - .0690) / .0067)
    if distance < INNER_END[0]:     # carry the curve on past the inner end, no kink
        slope = (OUTER_END[1] - INNER_END[1] - SAG * np.pi) / (OUTER_END[0] - INNER_END[0])
        flick += float(slope) * (distance - INNER_END[0])
    return INNER_END[1] + (OUTER_END[1] - INNER_END[1]) * outward - SAG * float(np.sin(np.pi * outward)) + flick


def add_lash(bm, matrix, side, uv, head_group, skin_y):
    """A smooth tapered lash that rides the lid down; hidden while the eye is open."""
    sign = 1 if side == "L" else -1
    inverse = matrix.inverted()
    polygon = outline(side)
    deform = bm.verts.layers.deform.verify()
    uv_layer = bm.loops.layers.uv.active
    columns, rows = 72, 5
    grid, targets = [], []
    # Upper edge of the opening per column, smoothed: the outline's small wiggles would
    # otherwise show as a zigzag while the lid is half closed.
    first0, last0 = INNER_END[0] - .0036, OUTER_END[0] + .0022
    edge = []
    for column in range(columns):
        c = min(max(sign * (first0 + (last0 - first0) * column / (columns - 1)), polygon[:, 0].min() + .001),
                polygon[:, 0].max() - .001)
        edge.append(max(az + (c - ax) * (bz - az) / (bx - ax)
                        for (ax, az), (bx, bz) in zip(polygon, np.roll(polygon, -1, axis=0))
                        if (ax > c) != (bx > c)))
    edge = np.convolve(np.pad(edge, 6, mode="edge"), np.hanning(13) / np.hanning(13).sum(), mode="valid")
    for row in range(rows):
        line_row, target_row = [], []
        for column in range(columns):
            first, last = INNER_END[0] - .0036, OUTER_END[0] + .0022
            distance = first + (last - first) * column / (columns - 1)
            u = max((distance - INNER_END[0] - .0012) / (last - INNER_END[0] - .0012), 0.)
            x = sign * distance
            # Thin at the nose, fullest near the outer third, then a fine point.
            thick = .00025 + .00155 * smooth(u / .75) * (1 - smooth((u - .80) / .20))
            thick *= (1 - .93 * smooth((u - .93) / .07)) * (.10 + .90 * smooth(u / .14))
            # A hair-fine lead-in covers what is left of the painted inner tip.
            thick = max(thick * min((distance - first) / .004, 1.), .00026 * min((distance - first) / (.0335 - first), 1.))
            # Out on the wing the painted lash above the line is thin: keep the ribbon's top
            # edge under it, or its corners poke out while the lid is nearly shut.
            top_share = .62 - .38 * smooth((distance - .050) / .012)
            z = closed_line(distance) + thick * (top_share - row / (rows - 1) * (top_share + .38))
            z -= .00010 * (1 - smooth((distance - INNER_END[0]) / .004))
            y = skin_y(x, z)
            target_row.append(Vector((x, y - .0007, z)))
            # Open eye: lying on the painted upper lash, in front of the skin by a hair, so it
            # never cuts through the lid while that moves.
            clamped = min(max(x, polygon[:, 0].min() + .001), polygon[:, 0].max() - .001)
            rest_z = edge[column] + .0025 + thick * (.1 - .2 * row / (rows - 1))
            vertex = bm.verts.new(inverse @ Vector((clamped, skin_y(clamped, rest_z) - .0004, rest_z)))
            vertex[deform][head_group] = 1.
            for layer in bm.verts.layers.shape.values():
                vertex[layer] = vertex.co
            line_row.append(vertex)
        grid.append(line_row)
        targets.append(target_row)
    for r in range(rows - 1):
        for c in range(columns - 1):
            a, b = grid[r][c], grid[r][c + 1]
            d, e = grid[r + 1][c], grid[r + 1][c + 1]
            for corners in ((a, d, e), (a, e, b)) if sign > 0 else ((a, e, d), (a, b, e)):
                face = bm.faces.new(corners)
                face.smooth = True
                for loop in face.loops:
                    loop[uv_layer].uv = uv
                    for layer in bm.loops.layers.float_color.values():
                        loop[layer] = (0, 0, 0, 1)
    return [v for row in grid for v in row], [t for row in targets for t in row]


def front(co):
    return co.y < -.019 and abs(co.x) < .092 and 1.505 < co.z < 1.590


def cut(bm, matrix, polygon, region=None):
    """Split triangles along the outline and return the faces inside it."""
    region = region or front

    def xz(vertex):
        p = matrix @ vertex.co
        return np.array((p.x, p.z))

    low, high = polygon.min(axis=0) - .006, polygon.max(axis=0) + .006

    def near(face):
        p = matrix @ face.calc_center_median()
        return region(p) and low[0] < p.x < high[0] and low[1] < p.z < high[1]

    faces = [f for f in bm.faces if near(f)]
    edges = {e for f in faces for e in f.edges}
    state = {v: inside(*xz(v), polygon) for e in edges for v in e.verts}
    created = set()
    for edge in list(edges):
        a, b = edge.verts
        if state[a] == state[b]:
            continue
        t = crossing(xz(a), xz(b), polygon)
        if t is None:
            continue
        _, vertex = bmesh.utils.edge_split(edge, a, min(max(t, .002), .998))
        created.add(vertex)
    for face in list({f for v in created for f in v.link_faces}):
        on_cut = [v for v in face.verts if v in created]
        if len(on_cut) == 2 and not any(e.other_vert(on_cut[0]) is on_cut[1] for e in on_cut[0].link_edges):
            bmesh.utils.face_split(face, on_cut[0], on_cut[1])

    def centre_inside(face):
        p = matrix @ face.calc_center_median()
        return region(p) and inside(p.x, p.z, polygon)

    return [f for f in bm.faces if near(f) and centre_inside(f)], faces


def open_eyes(body, albedo):
    """Cut both openings into the body mesh and rebuild its blink shapes."""
    if body.get(MARKER):
        raise ValueError("Eye openings already present")
    matrix, inverse = body.matrix_world.copy(), body.matrix_world.inverted()
    mesh = body.data
    mesh.calc_loop_triangles()
    surface = BVHTree.FromPolygons([matrix @ v.co for v in mesh.vertices],
                                   [tuple(t.vertices) for t in mesh.loop_triangles])

    def skin_y(x, z):
        location = surface.ray_cast(Vector((x, -1., z)), Vector((0, 1, 0)))[0]
        return None if location is None else location.y

    bm = bmesh.new()
    bm.from_mesh(mesh)
    back = bm.verts.layers.int.new("eye_back")
    lash_uv = darkest_uv(albedo)
    head_group = next(g.index for g in body.vertex_groups if g.name.endswith("Head"))
    lashes = {}
    for side in TRACES:
        polygon = outline(side)
        opening, _ = cut(bm, matrix, polygon)
        if len(opening) < 50:
            raise ValueError(f"Eye opening {side} not found")
        # Copy the opening plus two rings around it, so no gap shows at an angle.
        backing = set(opening)
        for _ in range(3):
            backing |= {f for face in backing for v in face.verts for f in v.link_faces}
        copy = bmesh.ops.duplicate(bm, geom=list(backing))["geom"]
        for vertex in (g for g in copy if isinstance(g, bmesh.types.BMVert)):
            p = matrix @ vertex.co
            p.y += DEPTH
            vertex.co = inverse @ p
            vertex[back] = 1
            for layer in bm.verts.layers.shape.values():
                vertex[layer] = vertex.co
        bmesh.ops.delete(bm, geom=opening, context="FACES")
    for side in TRACES:
        vertices, targets = add_lash(bm, matrix, side, lash_uv, head_group, skin_y)
        for vertex in vertices:
            vertex[back] = 2
        lashes[side] = (vertices, targets)
    bm.verts.index_update()
    lashes = {side: ([v.index for v in vertices], targets) for side, (vertices, targets) in lashes.items()}
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()

    keys = mesh.shape_keys.key_blocks
    basis = keys[0].data
    is_back = np.empty(len(mesh.vertices), dtype=np.int32)
    mesh.attributes["eye_back"].data.foreach_get("value", is_back)
    for name in ("Blink", "Blink_L", "Blink_R"):
        for index, item in enumerate(keys[name].data):
            item.co = basis[index].co

    for side in TRACES:
        polygon = outline(side)
        x_min, x_max = polygon[:, 0].min(), polygon[:, 0].max()
        columns = np.linspace(x_min, x_max, 60)
        tops, bottoms = [], []
        for x in columns:
            x_in = min(max(x, x_min + 2e-5), x_max - 2e-5)
            hits = [az + (x_in - ax) * (bz - az) / (bx - ax)
                    for (ax, az), (bx, bz) in zip(polygon, np.roll(polygon, -1, axis=0))
                    if (ax > x_in) != (bx > x_in)]
            tops.append(max(hits))
            bottoms.append(min(hits))
        for index, item in enumerate(basis):
            if is_back[index]:
                continue
            p = matrix @ item.co
            if not front(p) or (p.x > 0) != (side == "L"):
                continue
            beyond = max(x_min - p.x, p.x - x_max, 0.)
            fixed_top = FIXED_TOP - .0072 * smooth((abs(p.x) - .049) / .010)
            if beyond >= CORNER or not 1.505 < p.z < fixed_top:
                continue
            across = 1 - smooth((beyond - CORNER_FULL) / (CORNER - CORNER_FULL))
            top = float(np.interp(p.x, columns, tops))
            bottom = float(np.interp(p.x, columns, bottoms))
            # Closed lid line: one gentle arc from corner to corner.
            line = closed_line(abs(p.x))
            # Past the outer corner the whole painted wing is upper lash.
            wing = smooth((abs(p.x) - .062) / .005)
            top = top + (min(top, 1.5490) - top) * wing
            bottom = min(bottom, top)
            if p.z >= (top + bottom) / 2 - .0075 * wing:
                # The wing tip reaches well above the corner; fold all of it down.
                # The painted lash reaches higher towards the nose: take all of it
                # into the line there, or a soft smear stays above the tip.
                nose = 1 - smooth((abs(p.x) - .034) / .008)
                height = LASH + .0046 + .0075 * wing + .0042 * nose
                share = LASH_CLOSED * (1 - .35 * wing) * (1 - .85 * nose)
                lash_top = top + height
                lash_end = line + height * share
                if p.z <= lash_top:
                    z = line + (p.z - top) * share
                else:
                    z = lash_end + (fixed_top - lash_end) * (p.z - lash_top) / max(fixed_top - lash_top, 1e-4)
                    z = min(z, p.z)
                lift = .0004
            else:
                z = p.z + (line - bottom) * (1 - smooth((bottom - p.z) / .016))
                lift = .0001
                # The painted rim under the opening (and, at the outer corner,
                # the black tip hanging below it) folds into the line as well.
                tip = smooth((abs(p.x) - .0570) / .003) * (1 - smooth((abs(p.x) - .0700) / .003))
                below, span = bottom - p.z, .0013 + .0072 * tip
                if 0 <= below < .016:
                    if below <= span:
                        z = line - below * .03
                    else:
                        share = (below - span) / (.016 - span)
                        z = (line - span * .03) * (1 - share) + (bottom - .016) * share
            z = p.z + (z - p.z) * across
            if abs(z - p.z) < 2e-5:
                continue
            old_surface, new_surface = skin_y(p.x, p.z), skin_y(p.x, z)
            y = p.y
            if old_surface is not None and new_surface is not None:
                y = new_surface + (p.y - old_surface) - lift * across
            target = inverse @ Vector((p.x, y, z))
            keys["Blink"].data[index].co = target
            keys["Blink_" + side].data[index].co = target

    for side, (indices, targets) in lashes.items():
        for index, target in zip(indices, targets):
            keys["Blink"].data[index].co = inverse @ target
            keys["Blink_" + side].data[index].co = inverse @ target

    body[MARKER] = True
    print(f"EYES cut verts={len(mesh.vertices)} backing={int(is_back.sum())}")


def main(source, albedo, output):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=source, use_anim=False)
    objects = list(bpy.context.scene.objects)
    body = next(o for o in objects if o.name == "Suiyue_Body")
    for obj in objects:
        if obj.type == "MESH" and obj.data.shape_keys:
            for key in obj.data.shape_keys.key_blocks[1:]:
                key.value = 0
    open_eyes(body, albedo)
    body.data.attributes.remove(body.data.attributes["eye_back"])
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    # Same settings as prepare_suiyue_meshy.export.
    bpy.ops.export_scene.fbx(
        filepath=output, use_selection=True, object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
    )


if __name__ == "__main__":
    main(*sys.argv[sys.argv.index("--") + 1:])
