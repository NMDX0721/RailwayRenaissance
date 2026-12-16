"""H1: load the Unity export (posed by Unity's own skinning) and rasterize it with per-pixel triangle ownership (two nearest layers)."""
import struct, math
import numpy as np

LAB = "Library/E12H1"
EC = np.array([-0.0481, 1.5451, 0.0595])
# submeshes of the F2 lab mesh; the official mesh only has 0 and 1 (1 = both eye discs)
SUB = {0: "skin", 1: "eye_rest", 2: "eyeball", 3: "lash", 4: "backing", 5: "crease"}
TWO_SIDED = {"lash", "crease"}          # lab materials use _Cull 0; confirmed against materials.txt

def load(name):
    f = open(f"{LAB}/geo_{name}.bin", "rb")
    i32 = lambda: struct.unpack("<i", f.read(4))[0]
    n = i32(); a = np.frombuffer(f.read(12 * n), dtype=[("id", "<i4"), ("u", "<f4"), ("v", "<f4")])
    ids = a["id"].copy(); uv = np.stack([a["u"], a["v"]], 1).astype(float)
    nt = i32(); t = np.frombuffer(f.read(20 * nt), dtype="<i4").reshape(nt, 5).copy()
    states = {}
    for _ in range(i32()):
        L = f.read(1)[0]; key = f.read(L).decode()
        states[key] = np.frombuffer(f.read(12 * n), dtype="<f4").reshape(n, 3).astype(float)
    sub = t[:, 3].copy()
    if name == "O":                      # official mesh: submesh 1 holds both eyes; split the left one out
        left = states["W0_B0"][t[:, 0], 0] < 0
        sub = np.where(sub == 1, np.where(left, 2, 1), sub)
    return dict(name=name, ids=ids, uv=uv, tri=t[:, :3], sub=sub, src=t[:, 4], states=states)

def camera(yaw, target=(-0.050, 1.546, 0.085), fov=8.0, size=700):
    t = np.array(target); y = math.radians(yaw)
    d = np.array([-math.sin(y), 0.0, math.cos(y)])
    pos = t + 0.5 * d; fwd = -d
    right = np.cross([0.0, 1.0, 0.0], fwd); right /= np.linalg.norm(right); up = np.cross(fwd, right)
    return dict(pos=pos, r=right, u=up, f=fwd, k=(size / 2) / math.tan(math.radians(fov) / 2), size=size)

def project(P, cam):
    q = P - cam["pos"]; x = q @ cam["r"]; y = q @ cam["u"]; z = q @ cam["f"]
    s = cam["size"]; k = cam["k"]
    return np.stack([s / 2 + k * x / z, s / 2 - k * y / z], 1), z

def raster(m, state, cam, hide=()):
    """returns tri id / depth / barycentric of the nearest two visible surfaces per pixel (-1 = background)"""
    P = m["states"][state]; S, Z = project(P, cam); s = cam["size"]
    T = [np.full((s, s), -1, np.int64), np.full((s, s), -1, np.int64)]
    D = [np.full((s, s), np.inf), np.full((s, s), np.inf)]
    B = [np.zeros((s, s, 3)), np.zeros((s, s, 3))]
    tri = m["tri"]; A = S[tri[:, 0]]; Bv = S[tri[:, 1]]; C = S[tri[:, 2]]
    area = (Bv[:, 0] - A[:, 0]) * (C[:, 1] - A[:, 1]) - (Bv[:, 1] - A[:, 1]) * (C[:, 0] - A[:, 0])
    lo = np.floor(np.minimum(np.minimum(A, Bv), C) - 0.5).astype(int); hi = np.ceil(np.maximum(np.maximum(A, Bv), C) - 0.5).astype(int)
    two = np.array([SUB[x] in TWO_SIDED for x in m["sub"]]); shown = np.array([SUB[x] not in hide for x in m["sub"]])
    # Unity front faces are clockwise on screen; with y pointing down that is a positive signed area
    keep = shown & (two | (area > 0)) & (np.abs(area) > 1e-9) & (hi[:, 0] >= 0) & (hi[:, 1] >= 0) & (lo[:, 0] < s) & (lo[:, 1] < s)
    for i in np.nonzero(keep)[0]:
        x0, y0 = max(lo[i, 0], 0), max(lo[i, 1], 0); x1, y1 = min(hi[i, 0], s - 1), min(hi[i, 1], s - 1)
        if x1 < x0 or y1 < y0: continue
        xs = np.arange(x0, x1 + 1) + 0.5; ys = np.arange(y0, y1 + 1) + 0.5; X, Y = np.meshgrid(xs, ys)
        a, b, c = A[i], Bv[i], C[i]; ar = area[i]
        w0 = ((c[0] - b[0]) * (Y - b[1]) - (c[1] - b[1]) * (X - b[0])) / ar
        w1 = ((a[0] - c[0]) * (Y - c[1]) - (a[1] - c[1]) * (X - c[0])) / ar
        w2 = 1 - w0 - w1
        inside = (w0 >= -1e-9) & (w1 >= -1e-9) & (w2 >= -1e-9)
        if not inside.any(): continue
        za, zb, zc = Z[tri[i]]
        iz = w0 / za + w1 / zb + w2 / zc; z = 1 / iz
        bar = np.stack([w0 / za * z, w1 / zb * z, w2 / zc * z], 2)
        sl = (slice(y0, y1 + 1), slice(x0, x1 + 1))
        first = inside & (z < D[0][sl])
        # demote the old nearest to second
        D[1][sl][first] = D[0][sl][first]; T[1][sl][first] = T[0][sl][first]; B[1][sl][first] = B[0][sl][first]
        D[0][sl][first] = z[first]; T[0][sl][first] = i; B[0][sl][first] = bar[first]
        second = inside & ~first & (z < D[1][sl])
        D[1][sl][second] = z[second]; T[1][sl][second] = i; B[1][sl][second] = bar[second]
    return T, D, B

def uv_at(m, tid, bar):
    return (m["uv"][m["tri"][tid]] * bar[..., None]).sum(-2)
