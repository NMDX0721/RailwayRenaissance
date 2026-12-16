"""H1: layer isolation board, vertical sections through the outer and inner corner, colour step of the painted-skin ring, lash-to-skin distance."""
import json, sys, numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
import lib
from lib import *
from layers import classify, colour, COL
from attribute import categories, CATS

B = "tools/SuiyueHairV2/e12h1/boards/"
F = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
M = {n: classify(load(n)) for n in ("O", "F2")}
m = M["F2"]
res = {}

# ---- 1. layer isolation (flat colours, same camera as the renders)
layers = ["face", "lid_up", "lid_low", "island", "eyeball", "backing", "lash", "crease"]
for tag, st, yaw in (("open_front", "W0_B0", 0), ("wide_outer45", "W85_B0", 45), ("half_front", "W0_B75", 0)):
    cam = camera(yaw, (-0.052, 1.547, 0.085), 5.6, 600)
    cv = Image.new("RGB", (600 * 6, 2 * 622), "white"); d = ImageDraw.Draw(cv)
    cells = [("all layers", ())] + [(f"only {n}", tuple(x for x in layers + ["eye_rest"] if x != n)) for n in layers] + [("without eyeball", ("eyeball",)), ("without lash + crease", ("lash", "crease")), ("without backing", ("backing",))]
    for i, (label, hide) in enumerate(cells):
        shown = np.array([l not in hide for l in m["layer"]])
        sub = dict(m, tri=m["tri"][shown], sub=m["sub"][shown]); T, D, Bb = raster(sub, st, cam)
        img = colour(dict(sub, layer=m["layer"][shown]), T[0]); x, y = (i % 6) * 600, (i // 6) * 622
        cv.paste(Image.fromarray(img), (x, y + 22)); d.text((x + 6, y + 4), f"{label}  [{st}, yaw {yaw}]", fill="black", font=F(15))
    cv.resize((1800, 622)).save(B + f"layers_{tag}.png")

# ---- 2. vertical sections (plane x = const through a corner): z to the right (towards the camera), y up; mm from the eye centre
def cut(mm, st, x0):
    P = (mm["states"][st] - EC) * 1000; out = []
    for t, l in zip(mm["tri"], mm["layer"]):
        p = P[t]; s = p[:, 0] - x0
        if (s > 0).all() or (s < 0).all(): continue
        q = [p[i] + (p[j] - p[i]) * (s[i] / (s[i] - s[j])) for i, j in ((0, 1), (1, 2), (2, 0)) if (s[i] > 0) != (s[j] > 0)]
        if len(q) == 2: out.append((q[0][[2, 1]], q[1][[2, 1]], l))
    return out
P0 = (m["states"]["W0_B0"] - EC) * 1000
ball = P0[np.unique(m["tri"][m["layer"] == "eyeball"])]
xo, xi = float(ball[:, 0].min()), float(ball[:, 0].max())      # world -x is the outer side
xs = [("outer +1.5 mm", xo + 1.5), ("outer +3 mm", xo + 3.0), ("middle", (xo + xi) / 2), ("inner -2 mm", xi - 2.0)]
states = [("W0_B0", "open"), ("W85_B0", "Eye_Wide 85"), ("W0_B75", "Blink 75")]
S = 14.0; W, H = 360, 470
cv = Image.new("RGB", (W * len(xs), H * len(states) + 30), "white"); d = ImageDraw.Draw(cv)
d.text((6, 6), "F2 vertical sections (x = const). right = towards the viewer, up = up; grid 5 mm. eyeball disc green, upper lid blue, lower lid yellow, lash orange, backing pink, face grey", fill="black", font=F(14))
for r, (st, sl) in enumerate(states):
    for c, (xl, x0) in enumerate(xs):
        ox, oy = c * W, 30 + r * H
        T = lambda p: (ox + 40 + (p[0] + 6) * S, oy + H / 2 - p[1] * S)
        for g in range(-15, 20, 5):
            d.line([T((g - 0.0, -16)), T((g, 16))], fill=(232, 232, 232)) if -8 <= g <= 16 else None
            d.line([T((-8, g)), T((16, g))], fill=(232, 232, 232))
        for a, b, l in cut(m, st, x0):
            if max(abs(a[1]), abs(b[1])) < 15.5 and -9 < a[0] < 17: d.line([T(a), T(b)], fill=COL[l], width=3 if l in ("lash", "eyeball") else 2)
        d.text((ox + 6, oy + 4), f"{sl} | {xl} (x={x0:.1f})", fill=(150, 30, 120), font=F(13))
        d.rectangle([ox, oy, ox + W - 1, oy + H - 1], outline=(200, 200, 200))
cv.save(B + "sections.png")
res["eyeball_disc_x_mm"] = [round(xo, 1), round(xi, 1)]
res["eyeball_disc_depth_mm"] = [round(float(ball[:, 2].min()), 2), round(float(ball[:, 2].max()), 2)]

# ---- 3. colour step across the edge of the painted-skin ring (real render)
for name, st, yaw in (("O", "W0_B0", 0), ("F2", "W0_B0", 0), ("F2", "W0_B0", 45), ("F2", "W0_B50", 0)):
    cat = categories(M[name], st, yaw)[0]
    u = np.array(Image.open(f"{LAB}/shots/{name}_{st}_y{yaw}.png").convert("RGB"), float)
    ring = cat == CATS.index("ball_skin"); skin = np.isin(cat, [CATS.index(n) for n in ("face", "lid_up", "lid_low")])
    a = ring & ndimage.binary_dilation(skin, iterations=3) & ~ndimage.binary_dilation(skin, iterations=1) if False else ring & ndimage.binary_dilation(skin, iterations=4)
    b = skin & ndimage.binary_dilation(ring, iterations=4)
    ca, cb = u[a].mean(0), u[b].mean(0)
    res[f"ring_step|{name}|{st}|{yaw}"] = dict(ring_rgb=[round(float(v)) for v in ca], skin_rgb=[round(float(v)) for v in cb], delta=[round(float(v), 1) for v in ca - cb], boundary_px=int(a.sum()))

# ---- 4. lash ribbon to upper-lid skin: distance from each ribbon vertex to the nearest lid-skin vertex, by position along the lid
def pts(mm, st, l): return (mm["states"][st][np.unique(mm["tri"][mm["layer"] == l])] - EC) * 1000
for st in ("W0_B0", "W85_B0", "W0_B50", "W85_B50", "W0_B100"):
    la = pts(m, st, "lash")
    lid = np.concatenate([pts(m, st, "lid_up"), pts(m, st, "face")])
    dist = np.sqrt(((la[:, None] - lid[None]) ** 2).sum(2)).min(1)
    q = np.quantile(la[:, 0], [0, 0.2, 0.8, 1.0])
    res[f"lash_to_skin_mm|{st}"] = {n: [round(float(np.median(dist[(la[:, 0] >= a) & (la[:, 0] <= b)])), 2), round(float(dist[(la[:, 0] >= a) & (la[:, 0] <= b)].max()), 2)] for n, a, b in (("outer", q[0], q[1]), ("middle", q[1], q[2]), ("inner", q[2], q[3]))}

# ---- 5. G2c-combination check: Wide with G2c vs no Wide at the same Blink
d_ = json.load(open("tools/SuiyueHairV2/e12h1/attribute.json"))
res["g2c_delta_max_mm2"] = {f"B{b}": round(max(abs(d_[f"F2|W85_B{b}|{y}"][k] - d_[f"F2|W0_B{b}|{y}"][k]) for y in (0, 30, 45, 60, 75, 85, -30, -45, -60, -75) for k in ("ball_skin", "ball_oldlash_white", "backing", "above_lash", "island")), 1) for b in (0, 25, 50, 75, 85, 90, 95, 100)}
json.dump(res, open("tools/SuiyueHairV2/e12h1/measures.json", "w"), indent=1)
print(json.dumps(res, indent=0))
