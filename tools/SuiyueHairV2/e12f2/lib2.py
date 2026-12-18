"""E1.2-F2 helpers: offline single-sided orthographic eyeball-pixel counter on lab meshes (positions in mm, eye-centre relative).
Blink poses are exactly linear between B0 and B100 (checked to 0.0002 mm), so any candidate closed target gives every weight as B0 + w*(B100'-B0)."""
exec(open("tools/SuiyueHairV2/e12f1/common.py", encoding="utf-8").read())
from scipy import ndimage
VIEWS2 = {"front": 0.0, "inner45": 45.0, "outer45": -45.0, "side": -85.0}
P_REST = S["B0"].copy(); P_D0 = S["B100"].copy()
def pose(P100, w): return P_REST + (P100 - P_REST) * (w / 100.0)
def eye_map(P, yaw):
    V = view_coords(P, yaw); dv = ortho(None, yaw)[2]
    nrm = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
    keep = np.where((cls == "lash") | (cls == "crease") | ((nrm @ dv) > 0))[0]
    Zs, Is, _, _ = raster(V, T[keep]); Is = np.where(Is >= 0, keep[np.maximum(Is, 0)], -1)
    return Zs, Is
def eye_stats(P, yaw):
    Zs, Is = eye_map(P, yaw); em = (Is >= 0) & (cls[np.maximum(Is, 0)] == "eye")
    return float(em.sum() * PX * PX), em, Zs, Is
