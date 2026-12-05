"""Wufeng station area: building exterior, platform section, bench and platform lamp.

Built part by part (stones, tiles, window members) after wufeng_station_nf5k_hd_art_board_v3.
All coordinates are Unity local (x right, y up, z), as in build_wufeng_world_kit; -X faces the track.
Deterministic: every random choice comes from a fixed seed.
"""
import math
import random

import bmesh
from mathutils import Vector


class Kit:
    """A bmesh plus its material slots, drawing with the world kit's helpers."""

    def __init__(self, kit, mats):
        self.k = kit
        self.mats = mats
        self.bm = bmesh.new()
        self.om = []
        self.skip_uv = set()

    def m(self, name):
        return self.k.ensure_mat_slot(self.bm, self.om, self.mats["Mat_" + name])

    def box(self, c, s, mat, rot=(0.0, 0.0, 0.0)):
        return self.k.add_box(self.bm, c, s, self.m(mat), rot_euler_u=rot)

    def cyl(self, a, b, r0, r1, sides, mat):
        self.k.add_tapered_cylinder_u(self.bm, a, b, r0, r1, sides, self.m(mat))

    def prism(self, profile, axis, c0, c1, mat):
        self.k.add_prism_extrude(self.bm, profile, axis, c0, c1, self.m(mat))

    def stone(self, c, s, mat, bevel=0.018, jitter=0.0, rng=None):
        """A box with chamfered edges; jitter nudges the corners so hand-cut stones are not all square."""
        tmp = bmesh.new()
        self.k.add_box(tmp, c, s, 0)
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces[:])
        bmesh.ops.bevel(tmp, geom=tmp.edges[:], offset=min(bevel, min(s) * 0.35), segments=1, affect="EDGES", profile=0.5)
        idx = self.m(mat)
        nudge = (lambda: Vector((rng.uniform(-jitter, jitter), rng.uniform(-jitter, jitter), rng.uniform(-jitter, jitter)))) if jitter else (lambda: Vector())
        verts = {v: self.bm.verts.new(v.co + nudge()) for v in tmp.verts}
        for f in tmp.faces:
            self.bm.faces.new([verts[v] for v in f.verts]).material_index = idx
        tmp.free()

    def tube(self, pts, r, sides, mat):
        for a, b in zip(pts, pts[1:]):
            self.cyl(a, b, r, r, sides, mat)

    def sign(self, pts, mat):
        """A textured quad whose UVs cover the whole picture."""
        face = self.k.add_quad_u(self.bm, pts, self.m(mat), [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)])
        self.skip_uv.add(face)

    def finish(self, name, parent=None, uv_scale=1.2):
        return self.k.finish_mesh_object(name, self.bm, self.om, parent=parent, box_uv_scale=uv_scale,
                                         skip_uv_faces=self.skip_uv, flat_faces=True)


# ---------------------------------------------------------------- roof tiles

def tile_slope(g, ridge0, ridge1, eave0, seed, pitch=0.19, course=0.27, patches=()):
    """Barrel tiles laid in stepped courses on the plane ridge0-ridge1 (top edge) / eave0 (below ridge0)."""
    r0, r1, e0 = Vector(ridge0), Vector(ridge1), Vector(eave0)
    along, down = r1 - r0, e0 - r0
    length, slope = along.length, down.length
    u, v = along / length, down / slope
    n = u.cross(v).normalized()
    if n.y < 0:
        n = -n
    rng = random.Random(seed)
    cols = int(length / pitch)
    pitch = length / cols
    rows = max(1, int(round(slope / course)))
    course = slope / rows
    arc = [(math.cos(math.pi - i * math.pi / 4.0), math.sin(math.pi - i * math.pi / 4.0)) for i in range(5)]
    for c in range(cols):
        centre = (c + 0.5) * pitch
        for row in range(rows):
            roll = rng.random()
            mat = "RoofTileB" if roll < 0.18 else "RoofTileC" if roll < 0.30 else "RoofTileA"
            for pc, pr, w, h, pmat in patches:
                if pc <= c < pc + w and pr <= row < pr + h:
                    mat = pmat
            top, bottom = row * course - 0.02, (row + 1) * course
            ends = []
            sway, slip = rng.uniform(-0.006, 0.006), rng.uniform(-0.010, 0.010)
            for t, lift in ((top, 0.012), (bottom, 0.034)):
                ring = []
                for cs, sn in arc:
                    p = r0 + u * (centre + sway + cs * pitch * 0.36) + v * (t + slip) + n * (lift + sn * 0.044)
                    ring.append(g.bm.verts.new(g.k.u2b(p.x, p.y, p.z)))
                ends.append(ring)
            idx = g.m(mat)
            a, b = ends
            faces = [[a[i], a[i + 1], b[i + 1], b[i]] for i in range(4)]
            faces += [list(a), list(reversed(b)), [a[4], a[0], b[0], b[4]]]
            for f in faces:
                g.bm.faces.new(f).material_index = idx


def ridge_tiles(g, a, b, r=0.105):
    p, q = Vector(a), Vector(b)
    length = (q - p).length
    d = (q - p) / length
    count = max(1, int(length / 0.40))
    step = length / count
    for i in range(count):
        s = p + d * (i * step)
        e = p + d * ((i + 1) * step + 0.04)
        g.cyl(tuple(s), tuple(e), r * 0.86, r, 10, "RoofTileB")


# ---------------------------------------------------------------- walls

STONES = ("FieldStoneA", "FieldStoneB", "FieldStoneC")


def stone_course_run(g, rng, plane, fixed, out, a0, a1, y0, y1, skips=()):
    """Rubble courses on a wall face. plane 'x': face at x=fixed, running in z. plane 'z': at z=fixed, running in x."""
    y = y0
    row = 0
    while y < y1 - 0.06:
        h = min(rng.uniform(0.12, 0.20), y1 - y)
        a = a0
        if row % 2:
            first = rng.uniform(0.09, 0.16)
        else:
            first = rng.uniform(0.20, 0.34)
        w = first
        while a < a1 - 0.05:
            w = min(w, a1 - a)
            lo, hi = a, a + w
            spans = [(lo, hi)]
            for s0, s1, top in skips:
                if y < top:
                    cut = []
                    for p, q in spans:
                        if q <= s0 or p >= s1:
                            cut.append((p, q))
                        else:
                            if p < s0:
                                cut.append((p, s0))
                            if q > s1:
                                cut.append((s1, q))
                    spans = cut
            for p, q in spans:
                if q - p < 0.07:
                    continue
                depth = rng.uniform(0.062, 0.088)
                centre = fixed + out * (depth * 0.5 - 0.03)
                mat = rng.choice(STONES)
                size = (q - p - 0.015, h - 0.015)
                if plane == "x":
                    g.stone((centre, y + h * 0.5, (p + q) * 0.5), (depth, size[1], size[0]), mat, 0.013, 0.006, rng)
                else:
                    g.stone(((p + q) * 0.5, y + h * 0.5, centre), (size[0], size[1], depth), mat, 0.013, 0.006, rng)
            a += w
            w = rng.uniform(0.18, 0.40)
        y += h
        row += 1


def peeled_stones(g, rng, plane, fixed, out, a, y):
    """A patch where the plaster has fallen away and the stones show."""
    for _ in range(rng.randint(5, 9)):
        da, dy = rng.uniform(-0.28, 0.28), rng.uniform(-0.16, 0.16)
        w, h = rng.uniform(0.10, 0.22), rng.uniform(0.07, 0.12)
        mat = rng.choice(STONES)
        if plane == "x":
            g.stone((fixed + out * 0.004, y + dy, a + da), (0.022, h, w), mat, 0.008)
        else:
            g.stone((a + da, y + dy, fixed + out * 0.004), (w, h, 0.022), mat, 0.008)


def window(g, plane, fixed, out, a, y, width, height, cols=4, rows=3):
    """Multi-pane timber window standing in a projecting surround, with stone sill and timber lintel."""
    def box(offset, da, dy, depth, h, w, mat, soft=False):
        c = fixed + out * offset
        if plane == "x":
            pos, size = (c, y + dy, a + da), (depth, h, w)
        else:
            pos, size = (a + da, y + dy, c), (w, h, depth)
        if soft:
            g.stone(pos, size, mat, 0.012)
        else:
            g.box(pos, size, mat)

    box(0.012, 0, 0, 0.012, height, width, "ExtGlass")
    for side in (-1, 1):
        box(0.052, side * (width * 0.5 + 0.032), 0, 0.104, height + 0.128, 0.064, "Timber", True)
        box(0.052, 0, side * (height * 0.5 + 0.032), 0.104, 0.064, width, "Timber", True)
        box(0.030, side * (width * 0.5 - 0.020), 0, 0.040, height, 0.040, "TimberDark")        # inner sash
        box(0.030, 0, side * (height * 0.5 - 0.020), 0.040, 0.040, width - 0.08, "TimberDark")
    for i in range(1, cols):
        box(0.030, -width * 0.5 + width * i / cols, 0, 0.028, height, 0.034 if i == cols // 2 else 0.018, "Timber")
    for j in range(1, rows):
        box(0.027, 0, -height * 0.5 + height * j / rows, 0.022, 0.018, width, "Timber")
    box(0.075, 0, -height * 0.5 - 0.098, 0.17, 0.068, width + 0.22, "StoneTrim", True)
    box(0.062, 0, height * 0.5 + 0.106, 0.14, 0.084, width + 0.26, "TimberDark", True)


def wall_lamp(g, x, y, z):
    """Gooseneck lamp bracketed off the track face."""
    g.box((x - 0.012, y, z), (0.03, 0.18, 0.12), "Steel")
    g.tube([(x - 0.02, y, z), (x - 0.12, y + 0.17, z), (x - 0.27, y + 0.20, z), (x - 0.36, y + 0.10, z)], 0.016, 8, "Steel")
    g.cyl((x - 0.36, y + 0.12, z), (x - 0.36, y - 0.01, z), 0.035, 0.155, 16, "LampGreen")
    g.cyl((x - 0.36, y + 0.01, z), (x - 0.36, y - 0.07, z), 0.055, 0.038, 12, "LampWarm")


def crate(g, x, z, size, base=0.0):
    h = size * 0.5
    g.box((x, base + h, z), (size - 0.05, size - 0.05, size - 0.05), "Bamboo")
    for sx in (-1, 1):
        for sz in (-1, 1):
            g.stone((x + sx * (h - 0.025), base + h, z + sz * (h - 0.025)), (0.05, size, 0.05), "Timber", 0.008)
    for dy in (0.03, size - 0.03):
        for s in (-1, 1):
            g.stone((x + s * (h - 0.02), base + dy, z), (0.045, 0.06, size), "Timber", 0.006)
            g.stone((x, base + dy, z + s * (h - 0.02)), (size, 0.06, 0.045), "Timber", 0.006)


# ---------------------------------------------------------------- station building exterior

def build_station_exterior(kit, mats):
    """Returns the Kit holding the whole exterior shell (walls, openings, roof, porch, fittings)."""
    g = Kit(kit, mats)
    rng = random.Random(20261204)
    w, l, wall_h, wt, floor_y = 5.4, 14.6, 3.35, 0.26, 0.16
    tx, bx, hl = -w * 0.5, w * 0.5, l * 0.5
    mid = floor_y + (wall_h - floor_y) * 0.5
    full = wall_h - floor_y

    # plinth
    g.box((0.0, 0.055, 0.0), (w + 0.20, 0.11, l + 0.20), "StoneTrim")

    # structural walls (same openings as the colliders: door z -0.92..0.92, mouse hole z 1.27..1.63)
    for z in (-hl + wt * 0.5, hl - wt * 0.5):
        g.box((0.0, mid, z), (w, full, wt), "ExtPlaster")
    g.box((bx - wt * 0.5, mid, 0.0), (wt, full, l - 2 * wt), "ExtPlaster")
    wx = tx + wt * 0.5
    g.box((wx, mid, -3.98), (wt, full, 6.12), "ExtPlaster")
    g.box((wx, 2.855, 0.0), (wt, 0.99, 1.84), "ExtPlaster")
    g.box((wx, mid, 1.095), (wt, full, 0.35), "ExtPlaster")
    g.box((wx, 1.935, 1.45), (wt, 2.83, 0.36), "ExtPlaster")
    g.box((wx, mid, 4.335), (wt, full, 5.41), "ExtPlaster")

    # rubble-stone base courses and their capping
    skips_w = ((-1.03, 1.03, 9.0), (1.23, 1.67, 0.58))
    stone_course_run(g, rng, "x", tx, -1, -hl + 0.2, hl - 0.2, 0.11, 0.98, skips_w)
    stone_course_run(g, rng, "x", bx, 1, -hl + 0.2, hl - 0.2, 0.11, 0.98)
    for s in (-1, 1):
        stone_course_run(g, rng, "z", s * hl, s, tx + 0.2, bx - 0.2, 0.11, 0.98)
        g.stone((0.0, 1.03, s * (hl + 0.03)), (w - 0.3, 0.09, 0.10), "StoneTrim")
    g.stone((bx + 0.03, 1.03, 0.0), (0.10, 0.09, l - 0.3), "StoneTrim")
    for z0, z1 in ((-hl + 0.15, -1.82), (1.68, hl - 0.15)):
        g.stone((tx - 0.03, 1.03, (z0 + z1) * 0.5), (0.10, 0.09, z1 - z0), "StoneTrim")

    # quoins
    for sx in (-1, 1):
        for sz in (-1, 1):
            y, i = 0.11, 0
            while y < wall_h - 0.2:
                h = min(0.215, wall_h - 0.14 - y)
                long_x = 0.37 if i % 2 else 0.22
                long_z = 0.22 if i % 2 else 0.37
                cx = sx * (bx + 0.045 - long_x * 0.5)
                cz = sz * (hl + 0.045 - long_z * 0.5)
                g.stone((cx, y + h * 0.5, cz), (long_x, h - 0.012, long_z), "FieldStoneC" if i % 3 else "FieldStoneA", 0.016, 0.004, rng)
                y += h
                i += 1

    # where the plaster has broken away
    for a, y in ((-6.35, 2.55), (-3.75, 1.55), (3.55, 2.75), (6.2, 1.45), (2.15, 2.30)):
        peeled_stones(g, rng, "x", tx, -1, a, y)
    for a, y in ((-4.0, 2.4), (1.6, 1.6), (5.0, 2.6)):
        peeled_stones(g, rng, "x", bx, 1, a, y)

    # timber wall plate under the eaves
    for sx in (-1, 1):
        g.stone((sx * (bx + 0.030), wall_h - 0.07, 0.0), (0.09, 0.14, l + 0.05), "TimberDark")
    for sz in (-1, 1):
        g.stone((0.0, wall_h - 0.07, sz * (hl + 0.030)), (w, 0.14, 0.09), "TimberDark")

    # windows
    for z in (-4.8, -2.5, 2.5, 4.8):
        window(g, "x", tx, -1, z, 1.74, 1.18, 1.10)
    for z in (-4.4, 0.0, 4.4):
        window(g, "x", bx, 1, z, 1.80, 1.00, 1.00, 3, 3)
    window(g, "z", -hl, -1, 0.0, 1.80, 1.10, 1.00)
    window(g, "z", hl, 1, -0.9, 1.80, 1.10, 1.00)

    # gables with timber framing and a vent
    ridge_y = 5.38
    for sz in (-1, 1):
        zg = sz * (hl - 0.15)
        g.prism([(tx, wall_h), (bx, wall_h), (0.0, wall_h + 1.95)], "z", zg - 0.15, zg + 0.15, "ExtPlaster")
        face = sz * (hl + 0.025)
        g.box((0.0, wall_h + 0.30, face), (0.11, 0.55, 0.07), "TimberDark")
        g.box((0.0, wall_h + 1.50, face), (0.11, 0.80, 0.07), "TimberDark")
        g.box((0.0, wall_h + 0.62, face), (3.30, 0.11, 0.07), "TimberDark")
        for sx in (-1, 1):
            g.box((sx * 0.92, wall_h + 0.30, face), (0.10, 0.55, 0.07), "TimberDark")
        window(g, "z", sz * hl, sz, 0.0, wall_h + 1.02, 0.40, 0.46, 2, 2)

    # main roof: deck, barrel tiles, ridge, verges, rafters, fascia, gutters
    eave_x, eave_y, over = 3.05, 3.27, 7.98
    for sx in (-1, 1):
        g.prism([(sx * eave_x, eave_y - 0.09), (0.0, ridge_y - 0.09), (0.0, ridge_y), (sx * eave_x, eave_y)],
                "z", -over, over, "RoofTileB")
        patches = ((15, 4, 5, 5, "TinPatch"), (59, 3, 4, 2, "TinPatch"), (69, 9, 5, 2, "MossPatch"), (33, 10, 4, 2, "MossPatch")) if sx < 0 else ((25, 5, 4, 4, "TinPatch"),)
        tile_slope(g, (0.0, ridge_y, -over), (0.0, ridge_y, over), (sx * (eave_x + 0.07), eave_y - 0.048, -over),
                   30 + sx, patches=patches)
        for i in range(27):
            z = -over + 0.18 + i * (2 * over - 0.36) / 26.0
            g.box((sx * 2.88, 3.24, z), (0.52, 0.09, 0.08), "TimberDark", rot=(0.0, 0.0, -sx * 0.60))
        g.stone((sx * (eave_x - 0.03), eave_y - 0.12, 0.0), (0.05, 0.13, 2 * over), "TimberDark", 0.01)
        gx = sx * (eave_x + 0.09)
        g.cyl((gx, eave_y - 0.15, -over), (gx, eave_y - 0.15, over), 0.050, 0.050, 10, "Steel")
        for sz in (-1, 1):
            z = sz * 6.85
            g.tube([(gx, eave_y - 0.17, z), (sx * (bx + 0.17), 2.86, z), (sx * (bx + 0.17), 0.16, z),
                    (sx * (bx + 0.30), 0.06, z)], 0.030, 8, "Steel")
        for sz in (-1, 1):
            a, b = (sx * (eave_x + 0.04), eave_y - 0.02, sz * over), (0.0, ridge_y - 0.02, sz * over)
            g.cyl(a, b, 0.062, 0.062, 8, "TimberDark")
            g.cyl((a[0], a[1] + 0.085, a[2] - sz * 0.06), (b[0], b[1] + 0.085, b[2] - sz * 0.06), 0.064, 0.064, 10, "RoofTileB")
    ridge_tiles(g, (0.0, ridge_y + 0.07, -over), (0.0, ridge_y + 0.07, over))

    # brick chimney, built course by course, with cap, pots and flashing
    cx, cz, y = -0.85, 2.65, 4.30
    course = 0
    while y < 6.02:
        for i in (-1, 1):
            for j in (-1, 1):
                swap = 0.012 if (course + (i > 0)) % 2 else -0.012
                g.stone((cx + i * 0.15, y + 0.06, cz + j * 0.15), (0.30 + swap, 0.112, 0.30 - swap), "Brick", 0.012)
        y += 0.12
        course += 1
    g.stone((cx, y + 0.06, cz), (0.78, 0.12, 0.78), "StoneTrim", 0.03)
    for dz in (-0.14, 0.14):
        g.cyl((cx, y + 0.12, cz + dz), (cx, y + 0.34, cz + dz), 0.085, 0.07, 12, "RoofTileB")
    g.box((cx - 0.34, 4.66, cz), (0.14, 0.05, 0.74), "Steel", rot=(0.0, 0.0, 0.61))

    # doorway: step, jambs, transom, two panelled blue leaves swung inward
    g.stone((tx - 0.55, 0.08, 0.0), (1.15, 0.16, 2.85), "StoneTrim", 0.03)
    for s in (-1, 1):
        g.stone((tx - 0.04, 1.26, s * 0.96), (0.34, 2.20, 0.10), "TimberDark")
        lz = s * 0.90
        g.box((tx + 0.58, 1.18, lz), (0.82, 2.04, 0.05), "PaintBlue")
        for face in (-0.032, 0.032):
            for k in range(5):
                g.stone((tx + 0.25 + k * 0.165, 0.70, lz + face), (0.14, 0.92, 0.014), "PaintBlue", 0.005)
            for dy in (0.20, 1.20, 2.15):
                g.stone((tx + 0.58, dy, lz + face), (0.82, 0.09, 0.022), "PaintBlueDark", 0.006)
            for k in range(3):
                g.box((tx + 0.33 + k * 0.25, 1.68, lz + face), (0.20, 0.82, 0.010), "ExtGlass")
            for dy in (0.42, 1.92):
                g.box((tx + 0.28, dy, lz + face * 1.4), (0.24, 0.035, 0.006), "Steel")
        g.cyl((tx + 0.90, 1.05, lz - 0.06), (tx + 0.90, 1.05, lz + 0.06), 0.022, 0.022, 8, "Steel")
    g.stone((tx - 0.04, 2.38, 0.0), (0.36, 0.12, 2.04), "TimberDark")

    # mouse door: frame and outside ramp with cleats
    for z in (1.26, 1.64):
        g.box((tx - 0.02, 0.34, z), (0.32, 0.38, 0.05), "Timber")
    g.box((tx - 0.02, 0.54, 1.45), (0.32, 0.06, 0.44), "Timber")
    g.box((tx - 0.46, 0.08, 1.45), (0.95, 0.06, 0.36), "Timber", rot=(0.0, 0.0, 0.16))
    for k in range(5):
        px = tx - 0.82 + k * 0.17
        g.box((px, 0.08 + (px - (tx - 0.46)) * math.tan(0.16) + 0.038, 1.45), (0.025, 0.014, 0.34), "TimberDark")

    # gabled entrance porch
    front, back, half, eave, apex = -3.95, -1.85, 1.62, 2.80, 3.92
    for s in (-1, 1):
        pz = s * 1.17
        g.stone((-3.80, 0.12, pz), (0.28, 0.24, 0.28), "StoneTrim", 0.04)
        g.stone((-3.80, 1.45, pz), (0.125, 2.44, 0.125), "Timber", 0.014)
        g.stone((-3.80, 2.62, pz), (0.20, 0.10, 0.20), "TimberDark")
        g.stone((-3.25, 2.72, pz), (1.20, 0.13, 0.11), "TimberDark")
        g.cyl((-3.80, 2.22, pz), (-3.42, 2.66, pz), 0.045, 0.045, 8, "Timber")
        g.cyl((-3.80, 2.22, pz), (-3.80, 2.68, s * 0.74), 0.045, 0.045, 8, "Timber")
        g.prism([(s * half, eave - 0.08), (0.0, apex - 0.08), (0.0, apex), (s * half, eave)], "x", front, back, "RoofTileB")
        tile_slope(g, (front, apex, 0.0), (back, apex, 0.0), (front, eave - 0.034, s * (half + 0.05)), 70 + s, course=0.25)
        a, b = (front - 0.03, eave - 0.03, s * (half + 0.02)), (front - 0.03, apex - 0.03, 0.0)
        g.cyl(a, b, 0.055, 0.055, 8, "TimberDark")
        g.cyl((front + 0.05, a[1] + 0.09, a[2]), (front + 0.05, b[1] + 0.09, 0.0), 0.058, 0.058, 10, "RoofTileB")
    ridge_tiles(g, (front, apex + 0.07, 0.0), (back, apex + 0.07, 0.0), 0.09)
    g.stone((-3.84, 2.73, 0.0), (0.14, 0.15, 2.80), "TimberDark")
    g.prism([(-1.36, eave), (1.36, eave), (0.0, apex - 0.12)], "x", -3.81, -3.75, "ExtPlaster")
    g.stone((-3.87, 3.62, 0.0), (0.07, 0.36, 0.09), "TimberDark")
    # name board
    g.stone((-3.86, 3.01, 0.0), (0.07, 0.44, 1.56), "TimberDark")
    g.sign([(-3.902, 2.83, 0.72), (-3.902, 2.83, -0.72), (-3.902, 3.19, -0.72), (-3.902, 3.19, 0.72)], "SignWufengWall")

    # clock hung in the gable
    clk_x, clk_y, r = -3.97, 3.43, 0.17
    g.cyl((-3.84, clk_y, 0.0), (clk_x, clk_y, 0.0), r + 0.035, r + 0.035, 28, "Steel")
    dial_verts, dial_uvs = [], []
    for i in range(28):
        ang = 2.0 * math.pi * i / 28
        dial_verts.append(g.bm.verts.new(g.k.u2b(clk_x - 0.006, clk_y + math.sin(ang) * r, -math.cos(ang) * r)))
        dial_uvs.append((0.5 + 0.5 * math.cos(ang), 0.5 + 0.5 * math.sin(ang)))
    dial = g.bm.faces.new(dial_verts)
    dial.material_index = g.m("ClockFace")
    uv_layer = g.bm.loops.layers.uv.verify()
    for loop, uv in zip(dial.loops, dial_uvs):
        loop[uv_layer].uv = uv
    g.skip_uv.add(dial)

    # porch lantern
    g.cyl((-2.95, 2.72, 0.0), (-2.95, 2.55, 0.0), 0.012, 0.012, 6, "Steel")
    g.cyl((-2.95, 2.58, 0.0), (-2.95, 2.46, 0.0), 0.03, 0.14, 14, "LampGreen")
    g.cyl((-2.95, 2.47, 0.0), (-2.95, 2.40, 0.0), 0.05, 0.035, 12, "LampWarm")

    # timetable case with its own little hood
    g.stone((tx - 0.05, 1.65, -1.42), (0.08, 1.04, 0.86), "TimberDark")
    g.sign([(tx - 0.097, 1.20, -1.04), (tx - 0.097, 1.20, -1.80), (tx - 0.097, 2.10, -1.80), (tx - 0.097, 2.10, -1.04)], "Timetable")
    g.stone((tx - 0.08, 2.23, -1.42), (0.22, 0.05, 1.00), "RoofTileB")
    g.stone((tx - 0.05, 1.10, -1.42), (0.12, 0.05, 0.92), "Timber")

    for z in (-3.65, 3.65):
        wall_lamp(g, tx, 2.46, z)

    # meter box and conduit
    g.stone((tx - 0.09, 1.80, -6.28), (0.18, 0.56, 0.42), "TinPatch", 0.02)
    g.box((tx - 0.185, 1.88, -6.28), (0.01, 0.16, 0.22), "ExtGlass")
    g.tube([(tx - 0.07, 2.08, -6.28), (tx - 0.07, 3.15, -6.28)], 0.022, 8, "Steel")

    # south gable name plaque
    gz = hl + 0.115
    g.stone((0.0, 2.72, hl + 0.06), (1.76, 0.56, 0.08), "TimberDark")
    g.sign([(-0.80, 2.50, gz), (0.80, 2.50, gz), (0.80, 2.94, gz), (-0.80, 2.94, gz)], "SignWufengWall")

    # crates and a barrel against the north end of the track face
    crate(g, -3.02, 6.05, 0.52)
    crate(g, -3.02, 6.60, 0.46)
    crate(g, -3.00, 6.12, 0.38, 0.52)
    g.cyl((-3.00, 0.0, 5.42), (-3.00, 0.34, 5.42), 0.20, 0.25, 16, "Timber")
    g.cyl((-3.00, 0.34, 5.42), (-3.00, 0.68, 5.42), 0.25, 0.20, 16, "Timber")
    for y in (0.07, 0.34, 0.61):
        rr = 0.216 if y != 0.34 else 0.256
        g.cyl((-3.00, y - 0.018, 5.42), (-3.00, y + 0.018, 5.42), rr, rr, 16, "Steel")

    return g, (clk_x - 0.02, clk_y, 0.0)


# ---------------------------------------------------------------- platform section

def build_platform_section(kit, mats):
    """10 m section. x=0 is the coping edge toward the track (nothing is allowed below x=-0.02), deck top y=0.54."""
    g = Kit(kit, mats)
    rng = random.Random(1204)
    g.box((0.31, -0.095, 0.0), (0.50, 1.11, 10.0), "Mortar")
    g.box((2.77, -0.05, 0.0), (4.44, 1.17, 10.0), "Mortar")
    # coursed stone face
    y = -0.64
    row = 0
    while y < 0.44:
        h = min(0.27, 0.45 - y)
        z = -5.0
        while z < 4.99:
            length = rng.uniform(0.30, 0.42) if z == -5.0 and row % 2 else rng.uniform(0.45, 0.80)
            length = min(length, 5.0 - z)
            if 5.0 - (z + length) < 0.18:
                length = 5.0 - z
            depth = rng.uniform(0.09, 0.115)
            x0 = rng.uniform(0.002, 0.02)
            g.stone((x0 + depth * 0.5, y + h * 0.5, z + length * 0.5), (depth, h - 0.016, length - 0.016), rng.choice(STONES), 0.022)
            z += length
        y += h
        row += 1
    # coping stones
    for i in range(10):
        g.stone((0.17, 0.51, -4.5 + i), (0.38, 0.12, 0.988), "StoneTrim", 0.022)
    # yellow line with raised studs
    g.box((0.58, 0.552, 0.0), (0.38, 0.024, 9.98), "Tactile")
    # pavers
    x_cols, x0, x1 = 10, 0.78, 4.98
    pw = (x1 - x0) / x_cols
    for i in range(x_cols):
        z = -5.0 + (0.21 if i % 2 else 0.0)
        if i % 2:
            g.box((x0 + (i + 0.5) * pw, 0.5405, -4.895), (pw - 0.010, 0.011, 0.200), "PaverB")
        while z < 4.99:
            length = min(0.42, 5.0 - z)
            roll = rng.random()
            mat = "PaverB" if roll < 0.28 else "PaverC" if roll < 0.36 else "PaverA"
            g.box((x0 + (i + 0.5) * pw, 0.5405, z + length * 0.5), (pw - 0.010, 0.011, length - 0.010), mat)
            z += length
    g.finish("WF_Platform_Section_10m", uv_scale=1.0)


# ---------------------------------------------------------------- bench and lamp

def build_bench(kit, mats):
    """Slatted timber bench on cast-iron ends. Faces -X, 1.72 m long."""
    g = Kit(kit, mats)
    for z in (-0.74, 0.0, 0.74):
        g.tube([(-0.23, 0.0, z), (-0.17, 0.24, z), (-0.20, 0.42, z)], 0.026, 8, "LampGreen")
        g.tube([(0.24, 0.0, z), (0.14, 0.24, z), (0.19, 0.42, z), (0.27, 0.90, z)], 0.026, 8, "LampGreen")
        g.cyl((-0.20, 0.42, z), (0.20, 0.42, z), 0.024, 0.024, 8, "LampGreen")
        g.cyl((-0.17, 0.20, z), (0.14, 0.20, z), 0.016, 0.016, 6, "LampGreen")
        if z != 0.0:
            g.tube([(-0.20, 0.42, z), (-0.21, 0.62, z), (-0.14, 0.65, z), (0.22, 0.64, z)], 0.022, 8, "LampGreen")
    for x in (-0.18, -0.07, 0.04, 0.15):
        g.stone((x, 0.455, 0.0), (0.095, 0.035, 1.74), "Bamboo", 0.010)
    for i, y in enumerate((0.60, 0.73, 0.86)):
        g.stone((0.19 + i * 0.027, y, 0.0), (0.032, 0.095, 1.74), "Bamboo", 0.010)
    g.finish("WF_Prop_Bench", uv_scale=0.8)


def build_standing_lamp(kit, mats):
    """Green cast-iron platform lamp, gooseneck toward -X; the lantern hangs at x=-0.48, y about 3.7."""
    g = Kit(kit, mats)
    g.cyl((0.0, 0.0, 0.0), (0.0, 0.08, 0.0), 0.19, 0.18, 16, "LampGreen")
    g.cyl((0.0, 0.08, 0.0), (0.0, 0.46, 0.0), 0.14, 0.085, 16, "LampGreen")
    for y, r in ((0.48, 0.11), (1.02, 0.082), (3.42, 0.064)):
        g.cyl((0.0, y - 0.025, 0.0), (0.0, y + 0.025, 0.0), r, r, 16, "LampGreen")
    g.cyl((0.0, 0.46, 0.0), (0.0, 3.72, 0.0), 0.062, 0.040, 12, "LampGreen")
    arc = [(0.0, 3.72, 0.0), (-0.03, 3.94, 0.0), (-0.14, 4.09, 0.0), (-0.30, 4.12, 0.0), (-0.43, 4.05, 0.0), (-0.48, 3.92, 0.0)]
    g.tube(arc, 0.030, 10, "LampGreen")
    g.tube([(0.0, 3.46, 0.0), (-0.16, 3.60, 0.0), (-0.22, 3.82, 0.0), (-0.28, 4.10, 0.0)], 0.014, 8, "LampGreen")
    g.cyl((-0.48, 3.94, 0.0), (-0.48, 3.88, 0.0), 0.05, 0.07, 14, "LampGreen")
    g.cyl((-0.48, 3.89, 0.0), (-0.48, 3.76, 0.0), 0.06, 0.25, 20, "LampGreen")
    g.cyl((-0.48, 3.775, 0.0), (-0.48, 3.66, 0.0), 0.095, 0.075, 14, "LampWarm")
    g.cyl((-0.48, 3.665, 0.0), (-0.48, 3.635, 0.0), 0.085, 0.03, 14, "LampGreen")
    g.finish("WF_Prop_StandingLamp", uv_scale=0.8)
