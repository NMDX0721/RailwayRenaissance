# usage: blender -b -P t1_rigid_error.py -- runtime.blend
# Rigid-motion error of the lower teeth/gum at intermediate Mouth_* weights: the engine blends vertex deltas linearly (position = rest + w*(key-rest)), while a true jaw rotates by w*theta.
# Reports max/mean distance between the linear blend and the true rigid motion (same end pose), per key, using the key's own fitted rotation (Kabsch on the lower teeth).
import bpy, sys, numpy as np, math
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
for nm in ("Suiyue_Teeth_Lower", "Suiyue_Gum_Lower"):
    o = bpy.data.objects[nm]; me = o.data; n = len(me.vertices); M = np.array(o.matrix_world); Mw = M[:3, :3]; off = M[:3, 3]
    kb = me.shape_keys.key_blocks
    def pos(k):
        v = np.zeros(n * 3); kb[k].data.foreach_get("co", v); return v.reshape(-1, 3) @ Mw.T + off
    B = pos("Basis")
    print("RIGIDERR", nm)
    for key in ("Mouth_A", "Mouth_I", "Mouth_U", "Mouth_E", "Mouth_O"):
        P = pos(key); pc = B.mean(0); qc = P.mean(0); H = (B - pc).T @ (P - qc); U, S, Vt = np.linalg.svd(H); R = Vt.T @ U.T
        if np.linalg.det(R) < 0: Vt[-1] *= -1; R = Vt.T @ U.T
        res_end = P - ((B - pc) @ R.T + qc); ang = math.degrees(math.acos(max(-1, min(1, (np.trace(R) - 1) / 2))))
        axis = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]]); axis /= np.linalg.norm(axis) + 1e-12; th = math.radians(ang); t = qc - R @ pc
        out = []
        for w in (0.25, 0.5, 0.75):
            c, s = math.cos(w * th), math.sin(w * th); K = np.array([[0, -axis[2], axis[1]], [axis[2], 0, -axis[0]], [-axis[1], axis[0], 0]])
            Rw = np.eye(3) + s * K + (1 - c) * K @ K
            # true rigid motion about the same hinge (point fixed by the end rotation): p' = Rw (p - h) + h + w*t_h; hinge via qc - R pc = (I-R) h  -> least squares h
            A = np.eye(3) - R; h = np.linalg.lstsq(A, t, rcond=None)[0] if abs(np.linalg.det(A + 1e-9 * np.eye(3))) > 0 else pc
            true = (B - h) @ Rw.T + h; lin = B + w * (P - B)
            e = np.linalg.norm(true - lin, axis=1) * 1e3; out.append((w, e.max(), e.mean()))
        print(f"  {key}: angle {ang:.3f} deg, end-pose rigid residual max {np.linalg.norm(res_end, axis=1).max()*1e3:.5f} mm; " + "; ".join(f"w={w}: max {mx:.4f} mm mean {mn:.4f} mm" for w, mx, mn in out))
