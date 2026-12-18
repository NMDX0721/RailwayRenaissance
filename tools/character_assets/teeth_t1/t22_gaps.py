# usage: blender -b --factory-startup -P t22_gaps.py -- runtime.blend [out_prefix]
# Ray-cast "ID images" of the dentition (teeth + gum only, orthographic) and measure
#  (1) see-through holes: empty pixels enclosed by teeth/gum on all four sides (dark triangles), per view and per interdental position
#  (2) specks: tiny tooth-coloured islands completely surrounded by gum (the needle-point white dots)
import bpy, sys, math, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
PX = 0.00004          # 0.04 mm per pixel
def mesh(n):
    o = bpy.data.objects[n]; mw = o.matrix_world
    return [mw @ v.co for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons]
def combined(names):
    V = []; F = []; kind = []
    for n in names:
        v, f = mesh(n); b = len(V); V += v; F += [tuple(i + b for i in p) for p in f]; kind += [1 if "Teeth" in n else 2] * len(f)
    return V, BVHTree.FromPolygons(V, F), np.array(kind)
def image(V, tree, kind, yaw, pitch):
    y, p = math.radians(yaw), math.radians(pitch)
    fwd = Vector((-math.sin(y) * math.cos(p), math.cos(y) * math.cos(p), -math.sin(p)))     # view direction; yaw 0 = straight from the front (+Y)
    right = fwd.cross(Vector((0, 0, 1))).normalized(); up = right.cross(fwd).normalized()
    c = sum(V, Vector()) / len(V)
    us = [(v - c).dot(right) for v in V]; ws = [(v - c).dot(up) for v in V]
    xs = np.arange(min(us), max(us), PX); zs = np.arange(max(ws), min(ws), -PX)
    img = np.zeros((len(zs), len(xs)), np.uint8)
    for r, z in enumerate(zs):
        for k, x in enumerate(xs):
            h = tree.ray_cast(c + right * float(x) + up * float(z) - fwd * 0.2, fwd, 0.4)
            if h[0] is not None: img[r, k] = kind[h[2]]
    return img, xs, zs, c, right, up
def label(mask):
    lab = np.zeros(mask.shape, int); comps = []
    for r, k in zip(*np.nonzero(mask)):
        if lab[r, k]: continue
        n = len(comps) + 1; st = [(r, k)]; lab[r, k] = n; pts = []
        while st:
            i, j = st.pop(); pts.append((i, j))
            for u, v in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
                if 0 <= u < mask.shape[0] and 0 <= v < mask.shape[1] and mask[u, v] and not lab[u, v]: lab[u, v] = n; st.append((u, v))
        comps.append(pts)
    return comps
VIEWS = [(0, 0), (25, 0), (-25, 0), (50, 0), (-50, 0), (0, 20), (0, -20)]
def loose_x(n):
    """x-centres / x-extents of the 14 teeth (connected components of the merged tooth mesh)"""
    V, F = mesh(n); par = list(range(len(V)))
    def f(x):
        while par[x] != x: par[x] = par[par[x]]; x = par[x]
        return x
    for p in F:
        for i in p[1:]: par[f(i)] = f(p[0])
    comp = {}
    for i in range(len(V)): comp.setdefault(f(i), []).append(V[i])
    return sorted((float(np.mean([v.x for v in c])), c) for c in comp.values())
def triangles(jaw, img, xs, zs, c):
    """front view: see-through area of the interdental triangle of every anterior contact: empty runs bounded on both sides, from the papilla down to the narrowest row (contact)"""
    teeth = loose_x(f"Suiyue_Teeth_{jaw}")
    cx = [t[0] for t in teeth]; out = []
    for i in range(3, 10):                      # contacts 13/12 ... 22/23 (index 3..9 of 14 sorted by x), plus canine-premolar
        L, R = teeth[i][1], teeth[i + 1][1]
        x0 = (max(v.x for v in L) + min(v.x for v in R)) / 2
        if jaw == "Lower": pass
        cols = np.nonzero(np.abs(xs + c.x - x0) <= 0.0012)[0]
        rows = range(img.shape[0]) if jaw == "Upper" else range(img.shape[0] - 1, -1, -1)    # root side -> incisal
        widths = []; started = False
        for r in rows:
            line = img[r, cols]; best = 0; k = 0
            while k < len(line):
                if line[k] == 0:
                    j = k
                    while j < len(line) and line[j] == 0: j += 1
                    if k > 0 and j < len(line): best = max(best, j - k)
                    k = j
                else: k += 1
            if np.any(line != 0): started = True
            if started: widths.append(best)
            if len(widths) > int(0.012 / PX): break
        # skip the root-side region until the gum begins, cut at the contact (first row after an opening where the run closes to <=2 px)
        area = 0; opened = False; h = 0; wmax = 0
        for w in widths:
            if w > 2: opened = True; area += w; h += 1; wmax = max(wmax, w)
            elif opened: break
        out.append((x0 * 1000, area * (PX * 1000) ** 2, h * PX * 1000, wmax * PX * 1000))
    return out
for jaw in ("Upper", "Lower"):
    V, tree, kind = combined([f"Suiyue_Teeth_{jaw}", f"Suiyue_Gum_{jaw}"])
    for yaw, pitch in VIEWS:
        img, xs, zs, c, right, up = image(V, tree, kind, yaw, pitch)
        H, W = img.shape
        # holes: empty components that do not reach the image border and are not the open incisal embrasure
        holes = []
        for pts in label(img == 0):
            if any(i in (0, H - 1) or j in (0, W - 1) for i, j in pts): continue
            u = c + right * float(np.mean([xs[j] for i, j in pts])) + up * float(np.mean([zs[i] for i, j in pts]))
            holes.append((len(pts) * (PX * 1000) ** 2, u.x * 1000, u.z * 1000))
        holes.sort(reverse=True)
        specks = []
        for pts in label(img == 1):
            if len(pts) > 150: continue                     # <= 0.24 mm^2
            S = set(pts); nb = []
            for i, j in pts:
                for u, v in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
                    if (u, v) not in S and 0 <= u < H and 0 <= v < W: nb.append(img[u, v])
            if nb and np.mean([n == 2 for n in nb]) > 0.9:
                u = c + right * float(np.mean([xs[j] for i, j in pts])) + up * float(np.mean([zs[i] for i, j in pts]))
                specks.append((len(pts) * (PX * 1000) ** 2, u.x * 1000, u.z * 1000))
        print(f"GAP {jaw} yaw {yaw:4d} pitch {pitch:4d}: holes {len(holes)} total {sum(h[0] for h in holes):6.2f} mm2; largest " +
              ", ".join(f"{h[0]:.2f}@x{h[1]:+.1f}" for h in holes[:6]) + f" | specks {len(specks)} " + ", ".join(f"{s[0]:.3f}@({s[1]:+.1f},{s[2]:.1f})" for s in sorted(specks, reverse=True)[:6]))
        if yaw == 0 and pitch == 0:
            for x0, ar, h, w in triangles(jaw, img, xs, zs, c): print(f"TRI {jaw} contact x{x0:+6.2f}: see-through {ar:5.2f} mm2, height {h:4.2f} mm, max width {w:4.2f} mm")
        if len(a) > 1 and yaw == 0 and pitch == 0:
            col = np.array([[40, 10, 12], [240, 235, 225], [214, 130, 125]], np.uint8)[img]
            np.save(f"{a[1]}_{jaw}.npy", col)

import os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import t2_conform
for jaw in ("Upper", "Lower"):
    Vt, Ft = mesh(f"Suiyue_Teeth_{jaw}"); Vg, Fg = mesh(f"Suiyue_Gum_{jaw}")
    per = [len(t2_conform._speck_faces(Vt, Ft, Vg, Fg, yaw, pitch, side=side)) for side, yaw, pitch in t2_conform.LINGUAL]
    print(f"GAP-LINGUAL {jaw}: {len(per)} tongue-side views, speck islands total {sum(per)}")
