"""Offline front-view albedo preview (orthographic z-buffer, skin only) so lid shapes can be checked without Unity.
usage: preview.py out.png name[,name...]   name = C0 | C100 | <design bin>"""
import sys, struct, numpy as np
sys.path.insert(0, "D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e11")
from lib import *
from PIL import Image, ImageDraw
R = load(); T = R["tri"]; S = R["S"]; ec = R["ec"]; ids = R["ids"]; UV = R["uv"]
A = tex("Suiyue_Meshy_Body_Albedo.png"); H, W, _ = A.shape
def positions(n):
    if n in S: return (S[n][0] - ec) * 1000
    b = open(ROOT + f"Library/E11/{n}.bin", "rb").read(); m = struct.unpack_from("<i", b)[0]; P = (S["C100"][0] - ec) * 1000; idx = {int(u): i for i, u in enumerate(ids)}
    for k in range(m):
        o = 4 + k * 28; u = struct.unpack_from("<i", b, o)[0]; P[idx[u]] = (np.frombuffer(b, "<f4", 3, o + 4) - ec) * 1000
    return P
def render(P, x0=-22, x1=26, y0=-8, y1=24, step=0.07):
    w = int((x1 - x0) / step); h = int((y1 - y0) / step); img = np.zeros((h, w, 3)) + 0.5; Z = np.full((h, w), -1e9)
    for t in T[T[:, 3] != 1]:
        a, b, c = P[t[:3]]
        # screen: right = -x (as seen by a viewer facing the character)
        u = np.array([x1 - a[0], x1 - b[0], x1 - c[0]]) / step; v = np.array([y1 - a[1], y1 - b[1], y1 - c[1]]) / step
        i0, i1 = max(0, int(np.ceil(u.min()))), min(w - 1, int(u.max())); j0, j1 = max(0, int(np.ceil(v.min()))), min(h - 1, int(v.max()))
        if i1 < i0 or j1 < j0: continue
        X, Y = np.meshgrid(np.arange(i0, i1 + 1), np.arange(j0, j1 + 1)); d = (u[1] - u[0]) * (v[2] - v[0]) - (u[2] - u[0]) * (v[1] - v[0])
        if abs(d) < 1e-9: continue
        l1 = ((X - u[0]) * (v[2] - v[0]) - (u[2] - u[0]) * (Y - v[0])) / d; l2 = ((u[1] - u[0]) * (Y - v[0]) - (X - u[0]) * (v[1] - v[0])) / d
        ins = (l1 >= -1e-6) & (l2 >= -1e-6) & (l1 + l2 <= 1 + 1e-6); z = a[2] + l1 * (b[2] - a[2]) + l2 * (c[2] - a[2])
        sz = Z[j0:j1 + 1, i0:i1 + 1]; m = ins & (z > sz)
        if not m.any(): continue
        uv = UV[t[:3]]; tu = uv[0, 0] + l1 * (uv[1, 0] - uv[0, 0]) + l2 * (uv[2, 0] - uv[0, 0]); tv = uv[0, 1] + l1 * (uv[1, 1] - uv[0, 1]) + l2 * (uv[2, 1] - uv[0, 1])
        col = A[np.clip(((1 - tv) * H).astype(int), 0, H - 1), np.clip((tu * W).astype(int), 0, W - 1)]
        sz[m] = z[m]; img[j0:j1 + 1, i0:i1 + 1][m] = col[m]
    return Image.fromarray((np.clip((img - 0.5) * 1.6 + 0.5, 0, 1) * 255).astype(np.uint8))
names = sys.argv[2].split(",")
ims = [render(positions(n)) for n in names]
out = Image.new("RGB", (ims[0].width, ims[0].height * len(ims)), (0, 0, 0)); d = ImageDraw.Draw(out)
for k, (n, im) in enumerate(zip(names, ims)): out.paste(im, (0, k * ims[0].height)); d.text((5, k * ims[0].height + 5), n, fill=(0, 0, 0))
out.save(sys.argv[1])
