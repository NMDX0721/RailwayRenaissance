# usage: blender -b --factory-startup -P t22_mesh.py -- runtime.blend
# integrity of the four runtime meshes at Mouth_A 0 / .25 / .5 / .75 / 1: open / non-manifold edges, degenerate and flipped faces, signed volume, shells
import bpy, sys, numpy as np, bmesh
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
for n in ("Suiyue_Teeth_Upper", "Suiyue_Teeth_Lower", "Suiyue_Gum_Upper", "Suiyue_Gum_Lower"):
    o = bpy.data.objects[n]
    bm = bmesh.new(); bm.from_mesh(o.data); bm.normal_update()
    boundary = sum(1 for e in bm.edges if e.is_boundary); nonman = sum(1 for e in bm.edges if not e.is_manifold and not e.is_boundary)
    incons = sum(1 for e in bm.edges if len(e.link_faces) == 2 and not e.is_contiguous)
    degen = sum(1 for f in bm.faces if f.calc_area() < 1e-11); loose = sum(1 for v in bm.verts if not v.link_faces)
    sharp = sum(1 for e in bm.edges if len(e.link_faces) == 2 and e.link_faces[0].normal.angle(e.link_faces[1].normal, 0) > 2.6)
    vol = bm.calc_volume(signed=True) * 1e9; bm.free()
    line = f"MESH {n}: tris {len(o.data.polygons)} verts {len(o.data.vertices)} boundary {boundary} nonmanifold {nonman} inconsistent-winding {incons} degenerate {degen} loose {loose} folded-edges(>150deg) {sharp} volume {vol:.1f} mm3"
    keys = o.data.shape_keys
    if keys:
        co0 = np.array([k.co[:] for k in keys.reference_key.data]); k = keys.key_blocks["Mouth_A"]; co1 = np.array([p.co[:] for p in k.data])
        tri = np.array([(p.vertices[0], p.vertices[i], p.vertices[i + 1]) for p in o.data.polygons for i in range(1, len(p.vertices) - 1)])
        def nrm(c): x = np.cross(c[tri[:, 1]] - c[tri[:, 0]], c[tri[:, 2]] - c[tri[:, 0]]); return x / np.maximum(np.linalg.norm(x, axis=1, keepdims=True), 1e-30)
        n0 = nrm(co0)
        line += " | flipped vs rest at A=.25/.5/.75/1: " + "/".join(str(int((np.sum(nrm(co0 + w * (co1 - co0)) * n0, axis=1) < 0).sum())) for w in (.25, .5, .75, 1.0))
    print(line)
