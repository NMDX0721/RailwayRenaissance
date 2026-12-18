"""H1: per-pixel ownership of what is visible around the left eye, for 16 states x 10 views x (official O, lab F2).
Eyeball pixels are split by what the texel is: painted skin, sclera, iris/lash, or (lab only) sclera-white put where the official texture has the painted lash."""
import json, sys
import numpy as np
from PIL import Image
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
from lib import *
from layers import classify, COL

LUM = lambda a: a @ np.array([0.299, 0.587, 0.114])
TEX = {k: np.array(Image.open(f"{LAB}/tex_{k}.png").convert("RGB"), float) / 255 for k in ("O_1_BaseMap", "F2_2_BaseMap")}
o, f = TEX["O_1_BaseMap"], TEX["F2_2_BaseMap"]
warm = lambda a: (a[..., 0] - a[..., 2] > 0.06) & (LUM(a) > 0.35)
# texel classes: 0 sclera, 1 painted skin, 2 dark (painted lash / iris base), 3 white where the official texture has the painted lash, 4 soft/other
def classes(a):
    c = np.full(a.shape[:2], 4)
    c[(LUM(a) > 0.72) & ~warm(a)] = 0; c[warm(a)] = 1; c[LUM(a) < 0.25] = 2
    return c
CLS = {"O": classes(o), "F2": classes(f)}
CLS["F2"][(LUM(o) < 0.45) & (LUM(f) > 0.6)] = 3
CATS = ["bg", "face", "lid_up", "lid_low", "island", "lash", "backing", "crease", "eye_rest", "ball_sclera", "ball_skin", "ball_dark", "ball_oldlash_white", "ball_soft"]
BALL = ["ball_sclera", "ball_skin", "ball_dark", "ball_oldlash_white", "ball_soft"]
CAT_COL = dict(COL, bg=(235, 235, 235), ball_sclera=(120, 200, 140), ball_skin=(255, 0, 0), ball_dark=(30, 90, 50), ball_oldlash_white=(255, 0, 255), ball_soft=(140, 160, 120))
VIEWS = [0, 30, 45, 60, 75, 85, -30, -45, -60, -75]
STATES = [f"W{w}_B{b}" for w in (0, 85) for b in (0, 25, 50, 75, 85, 90, 95, 100)]
PXMM2 = (2 * 500 * np.tan(np.radians(4)) / 700) ** 2

def categories(m, state, yaw):
    cam = camera(yaw); T, D, B = raster(m, state, cam)
    t = T[0]; tt = np.maximum(t, 0)
    lay = m["layer"][tt]
    cat = np.zeros(t.shape, int)
    for i, n in enumerate(CATS):
        if n in ("bg",) or n.startswith("ball"): continue
        cat[(t >= 0) & (lay == n)] = i
    ball = (t >= 0) & (lay == "eyeball")
    if ball.any():
        uv = uv_at(m, t[ball], B[0][ball]); H, W = CLS[m["name"]].shape
        x = np.clip((np.mod(uv[:, 0], 1) * W).astype(int), 0, W - 1); y = np.clip(((1 - np.clip(uv[:, 1], 0, 1)) * H).astype(int), 0, H - 1)
        k = CLS[m["name"]][y, x]
        cat[ball] = np.array([CATS.index(n) for n in ("ball_sclera", "ball_skin", "ball_dark", "ball_oldlash_white", "ball_soft")])[k]
    return cat, T, D, B

def lash_gap(cat):
    """eyeball / backing pixels directly ABOVE the lash ribbon (between it and the upper lid skin)"""
    lash = cat == CATS.index("lash"); seen = np.isin(cat, [CATS.index(n) for n in BALL + ["backing"]])
    if not lash.any(): return np.zeros_like(lash)
    cols = lash.any(0); top = np.where(cols, lash.argmax(0), -1)
    yy = np.arange(cat.shape[0])[:, None]
    return seen & (yy < top[None, :])

if __name__ == "__main__":
    out = {}
    for name in ("O", "F2"):
        m = classify(load(name))
        for st in STATES:
            for yaw in VIEWS:
                cat, T, D, B = categories(m, st, yaw)
                r = {n: round(float((cat == i).sum() * PXMM2), 2) for i, n in enumerate(CATS) if n not in ("bg", "face", "lid_up", "lid_low")}
                r["above_lash"] = round(float(lash_gap(cat).sum() * PXMM2), 2)
                t0, t1 = T[0], T[1]
                skin = np.isin(m["sub"], [0, 4])
                both = (t0 >= 0) & (t1 >= 0) & skin[np.maximum(t0, 0)] & skin[np.maximum(t1, 0)]
                r["skin_near_coplanar"] = round(float((both & (np.abs(D[1] - D[0]) < 5e-5) & (m["layer"][np.maximum(t0, 0)] != m["layer"][np.maximum(t1, 0)])).sum() * PXMM2), 2)
                out[f"{name}|{st}|{yaw}"] = r
                if yaw in (0, 45, 75, -45) and st in ("W0_B0", "W0_B50", "W0_B75", "W85_B0", "W0_B95"):
                    np.save(f"{LAB}/cat_{name}_{st}_{yaw}.npy", cat)
            print(name, st, flush=True)
    json.dump(out, open("tools/SuiyueHairV2/e12h1/attribute.json", "w"), indent=0)
    print("done")
