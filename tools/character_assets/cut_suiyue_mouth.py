"""Slit Suiyue's painted lips and drive the five vowel blend shapes with real openings.

The closed mouth looks exactly as before. Behind the slit sit a mouth cavity,
upper teeth and a tongue, all static and hidden until the lips part. Their flat
colours are three small swatches painted into unused space of the body albedo.

Run Blender 5.2 in background:
  --python <this file> -- <input.fbx> <body-albedo.png> <output.fbx> <output-albedo.png>
The system Python (with Pillow) paints the swatches.
"""

import subprocess
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
from cut_suiyue_eyes import cut, smooth

MARKER = "suiyue_mouth_opening"
# Painted lip line traced on a 1400 px view, 0.04 mm per pixel, centred on z 1.4885.
LIP = [(180, 683), (250, 698), (300, 712), (400, 733), (500, 745), (600, 750), (700, 751),
       (800, 749), (900, 743), (1000, 729), (1100, 707), (1150, 695), (1210, 684)]
LIP_X = np.array([(u - 700) * .00004 for u, _ in LIP])
LIP_Z = np.array([1.4885 - (v - 700) * .00004 for _, v in LIP])
HALF = float(min(-LIP_X[0], LIP_X[-1]))
# name: width factor, upper lip rise, lower lip drop (metres),
#       share of the resting smile curve removed, roundness of the opening
VOWELS = {
    "Mouth_A": (.92, .0014, .0090, .35, .75),
    "Mouth_I": (1.07, .0009, .0030, .00, .80),
    "Mouth_U": (.40, .0022, .0044, 1.0, .64),
    "Mouth_E": (1.02, .0010, .0056, .12, .80),
    "Mouth_O": (.52, .0030, .0086, 1.0, .64),
}
SWATCHES = {"cavity": (96, 40, 46), "tongue": (184, 98, 104), "teeth": (232, 224, 222)}


def lip_z(x):
    return float(np.interp(x, LIP_X, LIP_Z))


def region(p):
    return p.y < -.019 and abs(p.x) < .045 and 1.458 < p.z < 1.515


def free_swatches(mesh, albedo, output):
    """Paint swatches where no UV triangle reaches and return their UV centres."""
    cells = 256
    uv = np.empty(len(mesh.loops) * 2, dtype=np.float32)
    mesh.uv_layers.active.uv.foreach_get("vector", uv)
    uv = uv.reshape(-1, 2) % 1
    mesh.calc_loop_triangles()
    loops = np.empty(len(mesh.loop_triangles) * 3, dtype=np.int32)
    mesh.loop_triangles.foreach_get("loops", loops)
    corners = uv[loops.reshape(-1, 3)]
    low = np.clip((corners.min(axis=1) * cells).astype(int) - 1, 0, cells - 1)
    high = np.clip((corners.max(axis=1) * cells).astype(int) + 1, 0, cells - 1)
    used = np.zeros((cells, cells), dtype=bool)
    for (ax, ay), (bx, by) in zip(low, high):
        used[ay:by + 1, ax:bx + 1] = True
    found = []
    for y in range(0, cells - 3, 3):
        for x in range(0, cells - 3, 3):
            if len(found) < len(SWATCHES) and not used[y:y + 3, x:x + 3].any():
                found.append((x, y))
    if len(found) < len(SWATCHES):
        raise ValueError("No unused space in the albedo")
    code = ["from PIL import Image, ImageDraw", f"im = Image.open({str(albedo)!r}).convert('RGB')",
            "d = ImageDraw.Draw(im)", "w, h = im.size"]
    result = {}
    for (name, colour), (x, y) in zip(SWATCHES.items(), found):
        left, bottom, right, top = (v / cells for v in (x, y, x + 3, y + 3))
        code.append(f"d.rectangle([int({left}*w), int((1-{top})*h), int({right}*w)-1, int((1-{bottom})*h)-1], fill={colour})")
        result[name] = ((left + right) / 2, (bottom + top) / 2)
    code.append(f"im.save({str(output)!r})")
    subprocess.run(["python", "-I", "-c", "\n".join(code)], check=True)
    return result


def add_grid(bm, inverse, rows, uv, head_group):
    deform = bm.verts.layers.deform.verify()
    uv_layer = bm.loops.layers.uv.active
    grid = []
    for row in rows:
        line = []
        for point in row:
            vertex = bm.verts.new(inverse @ point)
            vertex[deform][head_group] = 1.
            for layer in bm.verts.layers.shape.values():
                vertex[layer] = vertex.co
            line.append(vertex)
        grid.append(line)
    for r in range(len(grid) - 1):
        for c in range(len(grid[0]) - 1):
            a, b, d, e = grid[r][c], grid[r][c + 1], grid[r + 1][c], grid[r + 1][c + 1]
            for corners in ((a, d, e), (a, e, b)):
                face = bm.faces.new(corners)
                face.smooth = True
                for loop in face.loops:
                    loop[uv_layer].uv = uv
                    for layer in bm.loops.layers.float_color.values():
                        loop[layer] = (0, 0, 0, 1)
    return [v for line in grid for v in line]


def open_mouth(body, albedo, output_albedo):
    """Slit the lips, add the inside of the mouth and rebuild the vowel shapes."""
    if body.get(MARKER):
        raise ValueError("Mouth opening already present")
    matrix, inverse = body.matrix_world.copy(), body.matrix_world.inverted()
    mesh = body.data
    uvs = free_swatches(mesh, albedo, output_albedo)
    mesh.calc_loop_triangles()
    surface = BVHTree.FromPolygons([matrix @ v.co for v in mesh.vertices],
                                   [tuple(t.vertices) for t in mesh.loop_triangles])

    def skin_y(x, z):
        location = surface.ray_cast(Vector((x, -1., z)), Vector((0, 1, 0)))[0]
        return None if location is None else location.y

    head_group = next(g.index for g in body.vertex_groups if g.name.endswith("Head"))
    bm = bmesh.new()
    bm.from_mesh(mesh)
    lip = bm.verts.layers.int.new("lip")

    xs = np.linspace(-HALF, HALF, 61)
    polygon = np.array([(x, lip_z(x)) for x in xs] + [(HALF, 1.468), (-HALF, 1.468)])
    cut(bm, matrix, polygon, region)

    def on_lip(vertex):
        p = matrix @ vertex.co
        return region(p) and abs(p.x) <= HALF + 2e-5 and abs(p.z - lip_z(p.x)) < 3e-5

    seam = [e for e in bm.edges if on_lip(e.verts[0]) and on_lip(e.verts[1])]
    if len(seam) < 20:
        raise ValueError("Lip seam not found")
    bmesh.ops.split_edges(bm, edges=seam)
    upper = lower = 0
    for vertex in bm.verts:
        if not on_lip(vertex) or not vertex.link_faces:
            continue
        height = np.mean([(matrix @ f.calc_center_median()).z - lip_z((matrix @ f.calc_center_median()).x)
                          for f in vertex.link_faces])
        sides = [(matrix @ f.calc_center_median()).z > lip_z((matrix @ f.calc_center_median()).x)
                 for f in vertex.link_faces]
        if all(sides) or not any(sides):          # corner vertices stay joined
            vertex[lip] = 1 if height > 0 else 2
            upper += height > 0
            lower += height <= 0

    # Inside of the mouth, at fixed depths behind the closed lips.
    inside = []

    def sheet(uv, x_half, z_top, z_bottom, depth, rows=9, columns=33):
        layout = []
        for r in range(rows):
            line = []
            for c in range(columns):
                u = -1 + 2 * c / (columns - 1)
                x = u * x_half
                top, bottom = z_top(x, u), z_bottom(x, u)
                z = top + (bottom - top) * r / (rows - 1)
                line.append(Vector((x, skin_y(x, z) + depth, z)))
            layout.append(line)
        inside.extend(add_grid(bm, inverse, layout, uv, head_group))

    # Wide enough that a side view cannot look past the end of the cavity.
    sheet(uvs["cavity"], HALF + .0095, lambda x, u: lip_z(x) + .0045,
          lambda x, u: lip_z(x) - .0055 - .0110 * (1 - u * u), .0048, rows=14, columns=45)
    sheet(uvs["teeth"], .0118, lambda x, u: lip_z(x) + .0016,
          lambda x, u: lip_z(x) - .0019 * (1 - u ** 4), .0024, rows=5)
    teeth = len(inside)
    sheet(uvs["tongue"], .0105, lambda x, u: lip_z(x) - .0046 - .0040 * u * u,
          lambda x, u: lip_z(x) - .0125 + .0030 * u * u, .0034)
    for vertex in inside:
        vertex[lip] = 3
    for vertex in inside[teeth - 5 * 33:teeth]:
        vertex[lip] = 4
    bm.normal_update()
    for face in bm.faces:
        if face.verts[0][lip] >= 3 and face.normal.y > 0:
            face.normal_flip()
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()

    keys = mesh.shape_keys.key_blocks
    basis = keys[0].data
    marks = np.empty(len(mesh.vertices), dtype=np.int32)
    mesh.attributes["lip"].data.foreach_get("value", marks)
    for name in VOWELS:
        for index, item in enumerate(keys[name].data):
            item.co = basis[index].co

    for index, item in enumerate(basis):
        if marks[index] == 4:
            # Rounded vowels keep the upper teeth out of sight behind the lip.
            p = matrix @ item.co
            for name, raise_by in (("Mouth_U", .0060), ("Mouth_O", .0060)):
                keys[name].data[index].co = inverse @ Vector((p.x * VOWELS[name][0], p.y, p.z + raise_by))
        if marks[index] >= 3:
            continue
        p = matrix @ item.co
        if not region(p):
            continue
        line = lip_z(min(max(p.x, -HALF), HALF))
        is_upper = marks[index] == 1 or (marks[index] != 2 and p.z > line)
        u = p.x / HALF
        arch = max(1 - u * u, 0.)
        sag = lip_z(min(max(p.x, -HALF), HALF)) - lip_z(0.)
        distance = abs(p.z - line)
        reach = 1 - smooth(distance / .0075) if is_upper else 1 - smooth((distance - .0035) / .0215)
        # Lips and cheeks around the corners follow the change in width.
        around = (1 - smooth((abs(p.x) - HALF) / .024)) * (1 - smooth((distance - .002) / .013))
        old = skin_y(p.x, p.z)
        if old is None:
            continue
        for name, (width, rise, drop, flat, power) in VOWELS.items():
            opening = arch ** power
            z = p.z + (rise * opening if is_upper else -drop * opening) * reach - flat * sag * around
            x = p.x + (width - 1) * max(min(p.x, HALF), -HALF) * around
            if abs(z - p.z) + abs(x - p.x) < 2e-5:
                continue
            new = skin_y(x, z)
            y = p.y if new is None else new + (p.y - old)
            keys[name].data[index].co = inverse @ Vector((x, y, z))

    body[MARKER] = True
    print(f"MOUTH verts={len(mesh.vertices)} upper={upper} lower={lower} inside={int((marks >= 3).sum())}")
    mesh.attributes.remove(mesh.attributes["lip"])


def main(source, albedo, output, output_albedo):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=source, use_anim=False)
    objects = list(bpy.context.scene.objects)
    body = next(o for o in objects if o.name == "Suiyue_Body")
    for obj in objects:
        if obj.type == "MESH" and obj.data.shape_keys:
            for key in obj.data.shape_keys.key_blocks[1:]:
                key.value = 0
    open_mouth(body, albedo, output_albedo)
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
