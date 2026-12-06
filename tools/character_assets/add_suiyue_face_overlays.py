"""Add sliding eyelids and an open-mouth interior to Suiyue's face blend shapes.

The source face has painted eyes and a sealed mouth. Squashing them gave ragged
closed eyes and vowels that looked alike, so both are separate pieces that stay
tucked inside the head until a blend shape brings them out.

Run Blender 5.2 in background:
  --python <this file> -- <input.fbx> <albedo.png> <output.fbx>
"""

import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

MARKER = "suiyue_face_overlays"
EYE_X = (.018, .082)
EYE_Z = (1.524, 1.570)
MOUTH_Z = 1.4885
# name: width, height, tongue amount (metres)
VOWELS = {
    "Mouth_A": (.027, .0150, 1.),
    "Mouth_I": (.034, .0052, 0.),
    "Mouth_U": (.0105, .0075, 0.),
    "Mouth_E": (.030, .0095, .6),
    "Mouth_O": (.0165, .0140, .5),
}


class Face:
    def __init__(self, body, albedo):
        mesh = body.data
        mesh.calc_loop_triangles()
        self.matrix = body.matrix_world.copy()
        basis = mesh.shape_keys.key_blocks[0].data
        self.points = [self.matrix @ p.co for p in basis]
        self.triangles = [tuple(t.vertices) for t in mesh.loop_triangles]
        uv = mesh.uv_layers.active.uv
        self.uvs = [tuple(Vector(uv[i].vector) for i in t.loops) for t in mesh.loop_triangles]
        self.tree = BVHTree.FromPolygons(self.points, self.triangles)
        image = bpy.data.images.load(str(albedo))
        self.size = tuple(image.size)
        pixels = np.empty(self.size[0] * self.size[1] * 4, dtype=np.float32)
        image.pixels.foreach_get(pixels)
        self.pixels = pixels.reshape(self.size[1], self.size[0], 4)

    def hit(self, x, z):
        location, normal, index, _ = self.tree.ray_cast(Vector((x, -1., z)), Vector((0, 1, 0)))
        if location is None:
            raise ValueError(f"No face surface at x={x:.4f} z={z:.4f}")
        return location, index

    def sample(self, x, z):
        location, index = self.hit(x, z)
        a, b, c = (self.points[i] for i in self.triangles[index])
        v0, v1, v2 = b - a, c - a, location - a
        d00, d01, d11 = v0.dot(v0), v0.dot(v1), v1.dot(v1)
        d20, d21 = v2.dot(v0), v2.dot(v1)
        denom = d00 * d11 - d01 * d01 or 1e-20
        v = (d11 * d20 - d01 * d21) / denom
        w = (d00 * d21 - d01 * d20) / denom
        u0, u1, u2 = self.uvs[index]
        uv = u0 * (1 - v - w) + u1 * v + u2 * w
        px = int(uv.x % 1 * (self.size[0] - 1))
        py = int(uv.y % 1 * (self.size[1] - 1))
        return uv, self.pixels[py, px, :3]

    def flat_uv(self, colour):
        """UV of the evenly coloured 8 px block closest to an sRGB colour."""
        w, h = self.size
        blocks = self.pixels[:h // 8 * 8, :w // 8 * 8, :3].reshape(h // 8, 8, w // 8, 8, 3)
        mean, spread = blocks.mean(axis=(1, 3)), blocks.std(axis=(1, 3)).sum(axis=-1)
        score = np.linalg.norm(mean - np.array(colour, dtype=np.float32), axis=-1) + spread * 2
        row, column = np.unravel_index(np.argmin(score), score.shape)
        return Vector(((column * 8 + 4) / w, (row * 8 + 4) / h))

    def eye_outline(self, sign):
        """Per-column top and bottom of the painted eye, smoothed."""
        skin = self.sample(sign * .050, 1.5195)[1]
        xs = np.linspace(EYE_X[0], EYE_X[1], 49)
        zs = np.arange(EYE_Z[0], EYE_Z[1], .0004)
        found = []
        for x in xs:
            painted = [z for z in zs if np.abs(self.sample(sign * x, z)[1] - skin).max() > .16]
            if painted:
                found.append((x, max(painted), min(painted)))
        if len(found) < 10:
            raise ValueError("Painted eye not found")
        x, top, bottom = (np.array(v) for v in zip(*found))

        def widen(values, pick, radius=2):
            padded = np.pad(values, radius, mode="edge")
            return np.array([pick(padded[i:i + radius * 2 + 1]) for i in range(len(values))])

        def smooth(values):
            padded = np.pad(values, 2, mode="edge")
            return np.convolve(padded, np.ones(5) / 5, mode="valid")

        top, bottom = smooth(widen(top, np.max)) + .0016, smooth(widen(bottom, np.min, 6)) - .0024
        # Overlap both corners so no white of the eye shows beside the lid.
        reach = .0022
        wide = np.linspace(x[0] - reach, x[-1] + reach, len(x))
        return wide, np.interp(wide, x, top), np.interp(wide, x, bottom)


class Patch:
    """A grid of triangles with a rest layout and one target per blend shape."""

    def __init__(self):
        self.rest, self.faces, self.targets = [], [], {}

    def grid(self, rows, uv, targets):
        """rows: rest positions [row][column]; targets: name -> same layout."""
        start = len(self.rest)
        height, width = len(rows), len(rows[0])
        for r in range(height):
            for c in range(width):
                index = len(self.rest)
                self.rest.append(rows[r][c])
                for name, layout in targets.items():
                    self.targets.setdefault(name, {})[index] = layout[r][c]
        for r in range(height - 1):
            for c in range(width - 1):
                a = start + r * width + c
                b, d, e = a + 1, a + width, a + width + 1
                self.faces.append(((a, d, e), uv))
                self.faces.append(((a, e, b), uv))


def tucked(point, centre):
    # Not fully collapsed, so importers cannot weld the vertices together.
    return centre + (point - centre) * .02


def eyelids(face, patch):
    skin_uv = face.sample(.050, 1.5195)[0]
    dark = min(((face.sample(x, z)) for x in np.linspace(.030, .066, 19)
                for z in np.linspace(1.535, 1.566, 32)), key=lambda s: float(s[1].sum()))
    lash_uv = dark[0]
    for sign, side in ((1, "L"), (-1, "R")):
        xs, top, bottom = face.eye_outline(sign)
        span = (xs - xs[0]) / (xs[-1] - xs[0])
        arc = np.sin(np.pi * span)
        line = (bottom + (top - bottom) * .34) - .0016 * arc
        line = np.clip(line, bottom + .0012, top - .002)
        centre = Vector((sign * float(xs.mean()), face.hit(sign * float(xs.mean()), 1.546)[0].y + .006, 1.546))

        def on_skin(x, z, lift):
            p = face.hit(sign * x, z)[0]
            # The painted eye sits in a shallow socket, so bridge it smoothly.
            rim = (face.hit(sign * x, float(np.interp(x, xs, top)))[0].y,
                   face.hit(sign * x, float(np.interp(x, xs, bottom)))[0].y)
            t = (z - np.interp(x, xs, bottom)) / max(np.interp(x, xs, top) - np.interp(x, xs, bottom), 1e-5)
            bridged = rim[1] + (rim[0] - rim[1]) * float(np.clip(t, 0, 1))
            return Vector((p.x, min(p.y, bridged) - lift, z))

        def mirrored(rows):
            return rows if sign > 0 else [list(reversed(r)) for r in rows]

        lid = [[on_skin(x, t + (b - t) * v, .0007) for x, t, b in zip(xs, top, bottom)]
               for v in np.linspace(0, 1, 18)]
        half = .00085 * arc ** .6 + .00012
        lash = [[on_skin(x, z + h * v, .0012) for x, z, h in zip(xs, line, half)]
                for v in (1, 0, -1)]
        for layout, uv in ((mirrored(lid), skin_uv), (mirrored(lash), lash_uv)):
            rest = [[tucked(p, centre) for p in row] for row in layout]
            patch.grid(rest, uv, {"Blink": layout, "Blink_" + side: layout})


def mouth(face, patch):
    xs = np.linspace(-1, 1, 25)
    lip_uv = face.sample(0., MOUTH_Z - .0012)[0]
    cavity = face.flat_uv((.36, .13, .15))
    tongue_uv = face.flat_uv((.76, .42, .43))
    centre = Vector((0, face.hit(0, MOUTH_Z)[0].y + .006, MOUTH_Z))

    def point(x, z, lift):
        p = face.hit(x, z)[0]
        return Vector((x, p.y - lift, z))

    def shape(width, height, vertical, lift, grow=0.):
        rows = []
        for v in vertical:
            row = []
            for u in xs:
                arch = max(1 - abs(u) ** 2.2, 0.)
                upper = MOUTH_Z + .0004 + (height * .16 + grow) * arch
                lower = MOUTH_Z - .0004 - (height * .84 + grow) * arch ** .75
                row.append(point(u * (width / 2 + grow), upper + (lower - upper) * v, lift))
            rows.append(row)
        return rows

    layers = (
        (lip_uv, np.linspace(0, 1, 9), lambda w, h, t, v: shape(w, h, v, .0007, .0009)),
        (cavity, np.linspace(0, 1, 9), lambda w, h, t, v: shape(w, h, v, .0012)),
        (tongue_uv, np.linspace(0, 1, 5),
         lambda w, h, t, v: shape(w * .68, h * .86, .66 + .34 * v, .0016) if t else None),
    )
    for uv, vertical, build in layers:
        targets = {}
        for name, (width, height, tongue) in VOWELS.items():
            layout = build(width, height, tongue, vertical)
            if layout:
                targets[name] = layout
        any_layout = next(iter(targets.values()))
        rest = [[tucked(p, centre) for p in row] for row in any_layout]
        patch.grid(rest, uv, targets)


def add_face_overlays(body, albedo):
    """Join the overlays into the body mesh and retarget its blink and vowel shapes."""
    if body.get(MARKER):
        raise ValueError("Face overlays already present")
    face = Face(body, albedo)
    patch = Patch()
    eyelids(face, patch)
    mouth(face, patch)

    # The painted surface no longer squashes for these shapes.
    keys = body.data.shape_keys.key_blocks
    basis = keys[0]
    for name in ("Blink", "Blink_L", "Blink_R", *VOWELS):
        for index, item in enumerate(keys[name].data):
            item.co = basis.data[index].co

    inverse = body.matrix_world.inverted()
    old_vertices, old_polygons = len(body.data.vertices), len(body.data.polygons)
    head = next(g for g in body.vertex_groups if g.name.endswith("Head"))
    head_name = head.name

    mesh = bpy.data.meshes.new("overlay")
    mesh.from_pydata([inverse @ p for p in patch.rest], [], [f for f, _ in patch.faces])
    layer = mesh.uv_layers.new(name=body.data.uv_layers.active.name)
    for polygon, (_, uv) in zip(mesh.polygons, patch.faces):
        polygon.use_smooth = True
        for loop in polygon.loop_indices:
            layer.uv[loop].vector = uv
    for source in body.data.color_attributes:
        colors = mesh.color_attributes.new(name=source.name, type=source.data_type, domain=source.domain)
        for item in colors.data:
            item.color = (0, 0, 0, 1)
    for material in body.data.materials:
        mesh.materials.append(material)
    overlay = bpy.data.objects.new("overlay", mesh)
    bpy.context.scene.collection.objects.link(overlay)
    overlay.parent = body.parent
    overlay.matrix_world = body.matrix_world.copy()
    group = overlay.vertex_groups.new(name=head_name)
    group.add(list(range(len(mesh.vertices))), 1.0, "REPLACE")

    bpy.ops.object.select_all(action="DESELECT")
    overlay.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()

    keys = body.data.shape_keys.key_blocks
    basis = keys[0]
    if len(body.data.vertices) != old_vertices + len(patch.rest):
        raise ValueError("Unexpected vertex count after joining")
    for key in keys[1:]:
        targets = patch.targets.get(key.name, {})
        for local in range(len(patch.rest)):
            index = old_vertices + local
            target = targets.get(local)
            key.data[index].co = inverse @ target if target is not None else basis.data[index].co
        key.value = 0
    body[MARKER] = True
    print(f"OVERLAY added verts={len(patch.rest)} faces={len(body.data.polygons) - old_polygons}")


def main(source, albedo, output):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=source, use_anim=False)
    objects = list(bpy.context.scene.objects)
    body = next(o for o in objects if o.name == "Suiyue_Body")
    for obj in objects:
        if obj.type == "MESH" and obj.data.shape_keys:
            for key in obj.data.shape_keys.key_blocks[1:]:
                key.value = 0
    keys = body.data.shape_keys.key_blocks
    if any(v.co != keys[0].data[i].co for i, v in enumerate(body.data.vertices)):
        raise ValueError("Mesh and basis shape differ")
    add_face_overlays(body, albedo)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        if obj.name in bpy.context.scene.objects:
            obj.select_set(True)
    # Same settings as prepare_suiyue_meshy.export.
    bpy.ops.export_scene.fbx(
        filepath=output, use_selection=True, object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
    )


if __name__ == "__main__":
    main(*sys.argv[sys.argv.index("--") + 1:])
