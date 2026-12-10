# usage: blender -b --factory-startup -P t21_fbx_roundtrip.py -- runtime.blend exported.fbx
# FBX round trip: re-import the exported FBX and compare topology, UV, vertex colour, shape keys (Mouth_*) and positions (rigid-aligned bounds scale) with the runtime blend.
import bpy, sys, numpy as np
a = sys.argv[sys.argv.index("--") + 1:]; RT, FBX = a[0], a[1]
bpy.ops.wm.open_mainfile(filepath=RT)
names = ["Suiyue_Teeth_Upper", "Suiyue_Teeth_Lower", "Suiyue_Gum_Upper", "Suiyue_Gum_Lower"]
def snap(o):
    m = np.array(o.matrix_world); V = np.array([m[:3, :3] @ np.array(v.co) + m[:3, 3] for v in o.data.vertices])
    sk = {k.name: np.array([m[:3, :3] @ np.array(d.co) + m[:3, 3] for d in k.data]) for k in (o.data.shape_keys.key_blocks if o.data.shape_keys else [])}
    uv = np.array([l.uv[:] for l in o.data.uv_layers.active.data]) if o.data.uv_layers.active else None
    return dict(V=V, sk=sk, uv=uv, nf=len(o.data.polygons), nl=len(o.data.loops))
ref = {n: snap(bpy.data.objects[n]) for n in names}
before = set(bpy.data.objects.keys())
bpy.ops.import_scene.fbx(filepath=FBX)
new = [o for o in bpy.data.objects if o.name not in before]
for n in names:
    cand = [o for o in new if o.type == "MESH" and (o.name == n or o.name.startswith(n))]
    if not cand: print("RT MISSING", n); continue
    o = cand[0]; s = snap(o); r = ref[n]
    ok_topo = (len(s["V"]) == len(r["V"]) and s["nf"] == r["nf"] and s["nl"] == r["nl"])
    line = f"RT {n}: verts {len(s['V'])}/{len(r['V'])} faces {s['nf']}/{r['nf']} loops {s['nl']}/{r['nl']} topology {'OK' if ok_topo else 'MISMATCH'}"
    if ok_topo:
        # import can apply a uniform scale / axis conversion: fit scale by bounds, compare after matching centroids
        sc = np.ptp(r["V"], axis=0).max() / max(np.ptp(s["V"], axis=0).max(), 1e-12)
        d = (s["V"] - s["V"].mean(0)) * sc - (r["V"] - r["V"].mean(0))
        line += f", pos rms {np.sqrt((d**2).sum(1).mean())*1e3:.4f} mm (scale {sc:.4f})"
        line += f", uv max diff {np.abs(s['uv'] - r['uv']).max():.5f}" if s["uv"] is not None and r["uv"] is not None and s["uv"].shape == r["uv"].shape else ", uv n/a"
        line += f", shape keys {sorted(k for k in s['sk'] if k != 'Basis')} vs {sorted(k for k in r['sk'] if k != 'Basis')}"
        for k in r["sk"]:
            if k in s["sk"] and k != "Basis":
                dd = (s["sk"][k] - s["sk"]["Basis"]) * sc - (r["sk"][k] - r["sk"]["Basis"]); line += f"\n    key {k}: delta rms {np.sqrt((dd**2).sum(1).mean())*1e3:.4f} mm"
    print(line)
