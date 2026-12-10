# R8-T1 procedural textures (numpy + PIL). usage: python t1_tex.py outdir
# Teeth atlas 2048x2048 = 8 columns x 4 rows of 256x512 tiles (tile = u around the crown, v root->cervix->tip->cap), index: upper 0..13 then lower 14..27
# (order = FDI sorted: 11..17, 21..27 / 31.., 41..). Gum atlas 2048x2048: upper gum v 0..0.5, lower 0.5..1 (u along the arch, v around the cross-section).
import numpy as np, sys, os
from PIL import Image
out = sys.argv[1]; os.makedirs(out, exist_ok=True)
rng = np.random.default_rng(7)
def smooth(t): return t * t * (3 - 2 * t)
def vnoise(h, w, fy, fx, seed, wrap_x=True):
    r = np.random.default_rng(seed); gy, gx = int(fy) + 1, int(fx)
    g = r.random((gy + 1, gx + 1)); 
    if wrap_x: g[:, -1] = g[:, 0]
    ys = np.linspace(0, gy - 1e-6, h)[:, None]; xs = np.linspace(0, gx - 1e-6, w)[None, :]
    y0 = ys.astype(int); x0 = xs.astype(int); ty = smooth(ys - y0); tx = smooth(xs - x0)
    a = g[y0, x0]; b = g[y0, x0 + 1]; c = g[y0 + 1, x0]; d = g[y0 + 1, x0 + 1]
    return (a * (1 - tx) + b * tx) * (1 - ty) + (c * (1 - tx) + d * tx) * ty
TW, TH = 256, 512
KIND = ['I', 'I', 'C', 'P', 'P', 'M', 'M'] * 4
def tooth_tile(idx):
    k = KIND[idx]
    v = np.linspace(0, 1, TH)[:, None] * np.ones((1, TW)); u = np.ones((TH, 1)) * np.linspace(0, 1, TW, endpoint=False)[None, :]
    ivory = np.array([0.970, 0.955, 0.915]); warm = np.array([0.960, 0.925, 0.845]); root = np.array([0.940, 0.890, 0.790]); cool = np.array([0.905, 0.930, 0.950])
    col = np.zeros((TH, TW, 3))
    def mix(a, b, t): return a * (1 - t[..., None]) + b * t[..., None]
    t_root = np.clip((0.20 - v) / 0.12, 0, 1); t_cerv = np.clip((0.44 - v) / 0.20, 0, 1)
    col = mix(np.broadcast_to(ivory, (TH, TW, 3)), warm, t_cerv * 0.7)
    col = mix(col, np.broadcast_to(root, (TH, TW, 3)), t_root)
    if k in 'IC':
        t_inc = np.clip((v - 0.62) / 0.18, 0, 1) * (v < 0.99)
        stripes = 0.55 + 0.45 * np.sin(u * 2 * np.pi * 3 + 0.8) * vnoise(TH, TW, 4, 6, 100 + idx)  # mamelon-like vertical translucency
        col = mix(col, np.broadcast_to(cool, (TH, TW, 3)), t_inc * np.clip(stripes, 0, 1) * 0.8)
    else:
        col = col * (1 - 0.03 * np.clip((v - 0.8) / 0.2, 0, 1))[..., None]
    lingual = (u > 0.5).astype(float)
    col = col * (1 - 0.035 * lingual)[..., None]
    n1 = vnoise(TH, TW, 24, 12, 200 + idx) - 0.5; col = col * (1 + 0.018 * n1[..., None])   # faint enamel mottling
    col = col * (1 + (rng.random() - 0.5) * 0.02)
    return np.clip(col, 0, 1), (vnoise(TH, TW, 24, 16, 300 + idx) - 0.5) * 0.12  # height: very faint low-frequency unevenness only (no horizontal perikymata streaks)
alb = np.zeros((2048, 2048, 3)); hgt = np.zeros((2048, 2048))
for i in range(28):
    c, r = i % 8, i // 8
    col, h = tooth_tile(i)
    # image row 0 is the top; UV v=0 is the bottom -> tile row r (v from r/4) maps to image rows
    y1 = 2048 - r * TH; y0 = y1 - TH
    alb[y0:y1, c * TW:(c + 1) * TW] = col[::-1]; hgt[y0:y1, c * TW:(c + 1) * TW] = h[::-1]
alb[:, :, :] = np.where(alb.sum(2, keepdims=True) == 0, np.array([0.95, 0.93, 0.86]), alb)   # unused cells
def normal_from_height(h, strength):
    gx = np.roll(h, -1, 1) - np.roll(h, 1, 1); gy = np.roll(h, -1, 0) - np.roll(h, 1, 0)
    n = np.stack([-gx * strength, gy * strength, np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5
Image.fromarray((alb * 255).astype(np.uint8)).save(f"{out}/Suiyue_Teeth_T1_Albedo.png")
Image.fromarray((normal_from_height(hgt, 1.1) * 255).astype(np.uint8)).save(f"{out}/Suiyue_Teeth_T1_Normal.png")
# ---- gum
H = W = 2048
v = np.linspace(0, 1, H)[:, None] * np.ones((1, W)); u = np.ones((H, 1)) * np.linspace(0, 1, W)[None, :]
vl = np.where(v < 0.5, v * 2, (v - 0.5) * 2)                 # local v inside each half, 0..1 around the 12-point cross-section loop
q = vl * 12                                                   # loop point index: 0..4 labial (margin->deep), 5 base, 6..10 lingual (deep->margin), 11 top
depth = np.where(q <= 5, np.clip(q / 4.0, 0, 1), np.where(q <= 11, np.clip((11 - q) / 5.0, 0, 1), 0))
margin = np.exp(-(np.where(q <= 5, q, 11 - q) / 0.9) ** 2)
base = np.array([0.93, 0.67, 0.64]); deep = np.array([0.82, 0.52, 0.52]); mg = np.array([0.95, 0.75, 0.71])
g = base * (1 - depth[..., None]) + deep * depth[..., None]
g = g * (1 - margin[..., None] * 0.6) + mg * margin[..., None] * 0.6
nz = vnoise(H, W, 40, 160, 11, wrap_x=False) - 0.5; g = g * (1 + 0.022 * nz[..., None]); g = np.clip(g, 0, 1)
Image.fromarray((g * 255).astype(np.uint8)).save(f"{out}/Suiyue_Gum_T1_Albedo.png")
gh = vnoise(H, W, 300, 1200, 12, wrap_x=False) * 0.5 + vnoise(H, W, 120, 480, 13, wrap_x=False) * 0.5     # stippled attached gingiva
gh = gh * (1 - 0.5 * depth) 
Image.fromarray((normal_from_height(gh, 0.9) * 255).astype(np.uint8)).save(f"{out}/Suiyue_Gum_T1_Normal.png")
print("textures written to", out)
