# R8-T1 asset-generation validator (also reusable for later Suiyue assets).
# usage: blender -b -P t1_validate.py -- runtime.blend [reference_object=Suiyue_Body] ; exit code 1 on failure
# Checks vertex-attribute inheritance (UV set name, colour attribute name/domain/type), forbidden default-white vertex colours,
# explicit teeth/gum mask value, manifold/winding/volume, UV range, skin weights, NaN.
import bpy, bmesh, sys, numpy as np
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
ref = bpy.data.objects[a[1] if len(a) > 1 else "Suiyue_Body"]
NEW = ["Suiyue_Teeth_Upper", "Suiyue_Teeth_Lower", "Suiyue_Gum_Upper", "Suiyue_Gum_Lower"]
MASK = (0.0, 1.0, 0.0, 1.0); fails = []
def F(msg): fails.append(msg); print("FAIL", msg)
rc = ref.data.color_attributes.active_color
print(f"reference {ref.name}: UV '{ref.data.uv_layers.active.name}', colour '{rc.name}' {rc.domain}/{rc.data_type}")
for n in NEW:
    o = bpy.data.objects.get(n)
    if o is None: F(f"{n}: missing"); continue
    m = o.data
    if m.uv_layers.active is None or m.uv_layers.active.name != ref.data.uv_layers.active.name: F(f"{n}: UV set name differs from reference")
    ca = m.color_attributes.active_color
    if ca is None: F(f"{n}: no colour attribute"); continue
    if (ca.name, ca.domain, ca.data_type) != (rc.name, rc.domain, rc.data_type): F(f"{n}: colour attribute {ca.name}/{ca.domain}/{ca.data_type} differs from reference")
    col = np.zeros(len(ca.data) * 4); ca.data.foreach_get("color", col); col = col.reshape(-1, 4)
    white = int(((col[:, 0] > .99) & (col[:, 1] > .99) & (col[:, 2] > .99)).sum())
    if white: F(f"{n}: {white} default-white (1,1,1) colour corners")
    uniq = np.unique(np.round(col, 3), axis=0)
    if len(uniq) != 1 or tuple(uniq[0]) != MASK: F(f"{n}: colour values {uniq.tolist()} != explicit mask {MASK}")
    uv = np.zeros(len(m.uv_layers.active.data) * 2); m.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
    if uv.min() < -1e-6 or uv.max() > 1 + 1e-6 or np.isnan(uv).any(): F(f"{n}: UV outside 0..1 or NaN ({uv.min():.3f}..{uv.max():.3f})")
    bm = bmesh.new(); bm.from_mesh(m)
    nm = sum(1 for e in bm.edges if not e.is_manifold); bad = 0
    for e in bm.edges:
        if len(e.link_loops) == 2 and e.link_loops[0].vert == e.link_loops[1].vert: bad += 1
    vol = sum(f.calc_area() * 0 for f in bm.faces)
    V = np.array([v.co[:] for v in bm.verts]); vol = 0.0
    for f in bm.faces:
        vs = [v.index for v in f.verts]
        for q in range(1, len(vs) - 1): vol += np.dot(V[vs[0]], np.cross(V[vs[q]], V[vs[q + 1]])) / 6
    deg = sum(1 for f in bm.faces if f.calc_area() < 1e-13)
    if nm: F(f"{n}: {nm} non-manifold edges")
    if bad: F(f"{n}: {bad} edges with inconsistent winding")
    if vol <= 0: F(f"{n}: signed volume {vol:.3e} <= 0 (inward normals)")
    if deg: F(f"{n}: {deg} degenerate faces")
    if np.isnan(V).any(): F(f"{n}: NaN vertices")
    bm.free()
    ws = [sum(g.weight for g in v.groups) for v in m.vertices]
    if min(ws) < .999 or max(ws) > 1.001: F(f"{n}: weight sum {min(ws)}..{max(ws)}")
    names = {o.vertex_groups[g.group].name for v in m.vertices for g in v.groups}
    if names != {"mixamorig:Head"}: F(f"{n}: vertex groups {names}")
    print(f"{n}: verts {len(m.vertices)} tris {sum(len(p.vertices)-2 for p in m.polygons)} non-manifold {nm} winding {bad} vol {vol*1e9:.1f} mm3 uv {uv.min():.3f}..{uv.max():.3f} keys {[k.name for k in m.shape_keys.key_blocks] if m.shape_keys else None}")
# perioral region of the Body must not carry default-white colour corners (Preview.1a root cause)
_M = np.array(ref.matrix_world); _vs = np.array([(_M @ np.append(np.array(v.co[:]), 1.0))[:3] for v in ref.data.vertices])
_bad = 0
for l in ref.data.loops:
    c = rc.data[l.index].color
    if c[0] > .99 and c[1] > .99 and c[2] > .99:
        p = _vs[l.vertex_index]
        if abs(p[0]) < 0.045 and abs(p[2] - 1.4887) < 0.045 and p[1] < -0.04: _bad += 1
if _bad: F(f"{ref.name}: {_bad} default-white colour corners in the perioral region")
# the body itself must not contain default-white corners in the mouth region it inherited (R7.2 hair/eye ones are allowed elsewhere)
bc = np.zeros(len(rc.data) * 4); rc.data.foreach_get("color", bc); bc = bc.reshape(-1, 4)
print("reference white corners remaining (whole body, informational; hair/eye areas may legitimately use white):", int(((bc[:, 0] > .99) & (bc[:, 1] > .99) & (bc[:, 2] > .99)).sum()))
print("VALIDATION", "FAILED" if fails else "PASSED", len(fails))
sys.exit(1 if fails else 0)
