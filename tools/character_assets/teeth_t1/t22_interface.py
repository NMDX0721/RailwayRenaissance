# usage: blender -b -P t22_interface.py -- runtime.blend out.json
# Records the interface the oral-cavity work (task 03) builds against. Read only.
import bpy, sys, json, math, numpy as np
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
R = {"space": "Blender world, Z up, metres; face looks toward -Y; occlusal plane Z0 = 1.4843", "unit_scale": bpy.context.scene.unit_settings.scale_length, "objects": {}}
def mm(v): return [round(float(x) * 1000, 3) for x in v]
for o in bpy.data.objects:
    if o.type == "ARMATURE":
        b = o.data.bones.get("Head")
        R["armature"] = {"name": o.name, "scale": list(o.scale), "location": list(o.location), "head_bone_head_mm": mm(o.matrix_world @ b.head_local) if b else None}
    if o.type != "MESH" or not ("Teeth" in o.name or "Gum" in o.name): continue
    me = o.data; V = np.array([o.matrix_world @ v.co for v in me.vertices])
    e = {"mesh": me.name, "parent": o.parent.name if o.parent else None, "matrix_world": [[round(x, 6) for x in r] for r in o.matrix_world],
         "verts": len(me.vertices), "tris": sum(len(p.vertices) - 2 for p in me.polygons), "materials": [s.material.name if s.material else None for s in o.material_slots],
         "uv_layers": [u.name for u in me.uv_layers], "color_attributes": [(c.name, c.domain, c.data_type) for c in me.color_attributes],
         "vertex_groups": [g.name for g in o.vertex_groups], "shape_keys": [k.name for k in me.shape_keys.key_blocks] if me.shape_keys else [],
         "bbox_min_mm": mm(V.min(0)), "bbox_max_mm": mm(V.max(0))}
    if "Gum" in o.name:
        # gum rows: L = 12 section loop (0..4 labial q0..q4, 5 deep ridge, 6..10 lingual q4..q0, 11 crown side) plus 2 cap verts at the end
        L = 12; rows = (len(V) - 2) // L; G = V[:rows * L].reshape(rows, L, 3)
        e["layout"] = {"loop_size": L, "rows": rows, "cap_verts": [rows * L, rows * L + 1], "remainder": len(V) - rows * L}
        pick = sorted(set(list(range(0, rows, max(1, rows // 16))) + [rows - 1]))
        for nm, q in (("outer_margin_q0", 0), ("outer_vestibule_q4", 4), ("deep_ridge", 5), ("inner_floor_q4", 6), ("inner_margin_q0", 10)):
            e.setdefault("boundaries_mm", {})[nm] = [mm(G[r, q]) for r in pick]
        e["distal_section_first_mm"] = [mm(p) for p in G[0]]; e["distal_section_last_mm"] = [mm(p) for p in G[-1]]
    if me.shape_keys and "Mouth_A" in me.shape_keys.key_blocks:
        B = np.array([o.matrix_world @ d.co for d in me.shape_keys.key_blocks["Basis"].data]); A = np.array([o.matrix_world @ d.co for d in me.shape_keys.key_blocks["Mouth_A"].data])
        pc, qc = B.mean(0), A.mean(0); U, S, Vt = np.linalg.svd((B - pc).T @ (A - qc)); d = np.sign(np.linalg.det(Vt.T @ U.T)); Rm = Vt.T @ np.diag([1, 1, d]) @ U.T
        e["mouth_A_rigid"] = {"rotation": [[round(float(x), 8) for x in r] for r in Rm], "pivot_from_mm": mm(pc), "pivot_to_mm": mm(qc),
                              "angle_deg": round(math.degrees(math.acos(max(-1, min(1, (np.trace(Rm) - 1) / 2)))), 4),
                              "residual_max_mm": round(float(np.linalg.norm((B - pc) @ Rm.T + qc - A, axis=1).max() * 1000), 5)}
    R["objects"][o.name] = e
json.dump(R, open(a[1], "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("INTERFACE written", len(R["objects"]))
for n, e in R["objects"].items():
    print("IF", n, e["verts"], e["tris"], e["bbox_min_mm"], e["bbox_max_mm"], e["materials"], e["color_attributes"], e["uv_layers"], e.get("layout"), (e.get("mouth_A_rigid") or {}).get("angle_deg"), (e.get("mouth_A_rigid") or {}).get("pivot_from_mm"), (e.get("mouth_A_rigid") or {}).get("pivot_to_mm"))
print("IF armature", R.get("armature"))
