"""Debug: front view of both eyes sampled from the body mesh + albedo, saved as PNG."""
import sys
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

fbx, albedo, out = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx, use_anim=False)
body = bpy.context.scene.objects["Suiyue_Body"]
mesh = body.data
M = body.matrix_world
image = bpy.data.images.load(albedo); image.colorspace_settings.name = "Non-Color"
w, h = image.size
px = np.empty(w * h * 4, np.float32); image.pixels.foreach_get(px); px = px.reshape(h, w, 4)
mesh.calc_loop_triangles()
pos = np.array([M @ v.co for v in mesh.vertices])
tris = [(tuple(t.vertices), tuple(t.loops)) for t in mesh.loop_triangles]
uv = np.array([d.uv for d in mesh.uv_layers.active.data])
bvh = BVHTree.FromPolygons(pos.tolist(), [list(v) for v, _ in tris])
S = 20000
for side, sx in (("R", -1), ("L", 1)):
    x0, x1, z0, z1 = sx * .0275, sx * .0565, 1.5315, 1.5605
    lo, hi = min(x0, x1), max(x0, x1)
    W, H = int(round((hi - lo) * S)), int(round((z1 - z0) * S))
    img = np.zeros((H, W, 3), np.uint8)
    for r in range(H):
        z = z1 - (r + .5) / S
        for c in range(W):
            x = lo + (c + .5) / S
            loc, _, i, _ = bvh.ray_cast(Vector((x, -1., z)), Vector((0, 1, 0)))
            if loc is None:
                continue
            v, l = tris[i]
            a, b, cc = pos[list(v)]
            v0, v1, v2 = b - a, cc - a, np.array(loc) - a
            d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1
            den = d00 * d11 - d01 * d01
            if abs(den) < 1e-30:
                continue
            q = (d11 * d20 - d01 * d21) / den; t = (d00 * d21 - d01 * d20) / den
            u = (1 - q - t) * uv[l[0]] + q * uv[l[1]] + t * uv[l[2]]
            col = px[int(u[1] % 1 * h), int(u[0] % 1 * w), :3]
            img[r, c] = np.clip(col * 255 + .5, 0, 255)
    np.save(f"{out}/sample_{side}.npy", img)
print("done")
