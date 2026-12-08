"""Tint/define Suiyue's lips in the body albedo by 3D position (uses measure_suiyue_mouth_maps.py output).
Run: python paint_suiyue_lips.py <albedo.png> <mouthmap.npy> <out.png> [strength]"""
import sys
import numpy as np
from PIL import Image
src, mp, out = sys.argv[1:4]
S = float(sys.argv[4]) if len(sys.argv) > 4 else 1.0
im0 = Image.open(src).convert("RGB")
a = np.array(im0).astype(np.float32)
m = np.load(mp)
ok = np.isfinite(m[..., 0])
# extend the position map a few texels past every island edge (nearest mapped texel) so the pale edge-bleed texels get painted too
from scipy import ndimage as ndi
dist, (iy, ix) = ndi.distance_transform_edt(~ok, return_indices=True)
ext = (~ok) & (dist <= 4)
m = np.where(ext[..., None], m[iy, ix], m)
ok = np.isfinite(m[..., 0])
# 1) remove pale squiggles/streaks left in the old lip paint: median-filter the lip neighbourhood
from PIL import ImageFilter
_x = np.nan_to_num(m[..., 0]); _z = np.nan_to_num(m[..., 2]); _y = np.nan_to_num(m[..., 1])
zone = ok & (np.abs(_x) < .030) & (_z > 1.472) & (_z < 1.502) & (_y < -0.05)
sm = np.array(im0.filter(ImageFilter.MedianFilter(11)).filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32)
zf = np.array(Image.fromarray((zone * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2))).astype(np.float32)[..., None] / 255
# (median zone disabled: it left a faint arc line under the lower lip and did not remove the squiggle)
# a = a * (1 - zf) + sm * zf
x = np.nan_to_num(m[..., 0]); z = np.nan_to_num(m[..., 2]); y = np.nan_to_num(m[..., 1])
ZM = 1.4887            # mouth line height
W = 0.0200             # half width
u = np.clip(np.abs(x) / W, 0, 1.5)
# lip thickness profile: upper thinner with cupid's bow, lower fuller, both taper to corners
taper = np.clip(1 - u ** 2.6, 0, 1)
bow = 0.0008 * np.exp(-(x / 0.0045) ** 2) - 0.0005 * np.exp(-((np.abs(x) - 0.0045) / 0.003) ** 2)
up_h = 0.0028 * taper ** .7 + bow
lo_h = 0.0058 * taper ** .6
dz = z - ZM
upper = (dz >= 0) & (dz <= up_h)
lower = (dz < 0) & (-dz <= lo_h)
edge = 0.0007
def soft(d, h): return np.clip((h - d) / edge, 0, 1)
mask = np.where(dz >= 0, soft(dz, up_h), soft(-dz, lo_h)) * ok * (y < -0.05) * (np.abs(x) < W * 1.05)
mask = np.clip(mask, 0, 1)
# lip colour: coral-rose; lower slightly lighter/fuller with a soft highlight band
lipc0 = np.array([214, 128, 132], np.float32)
# inner (near mouth line) deeper, outer edge lighter -> volume; slight horizontal falloff toward corners
inner = np.clip(1 - np.abs(dz) / np.maximum(np.where(dz >= 0, up_h, lo_h), 1e-5), 0, 1)
# one continuous colour field: upper lip a touch deeper (it faces down, in shade), lower lip lighter, blended smoothly across the line
k = (1 / (1 + np.exp(-dz / 0.0016)))[..., None]                       # 0 below the line .. 1 above
lipc = (np.array([220, 112, 118], np.float32) * (1 - k) + np.array([202, 94, 104], np.float32) * k) * (1 - .06 * inner[..., None])
hi = np.exp(-(((-dz - lo_h * .45) / (lo_h * .22)) ** 2)) * (dz < 0) * np.exp(-(x / 0.009) ** 2)
base = np.where(mask[..., None] > 0, a, a)
tint = a * (1 - .95 * S * mask[..., None]) + lipc * (.95 * S * mask[..., None])
outer = (y < -0.0788).astype(np.float32)   # highlights only on the front-facing lip skin (the underside of the upper lip also has z below the mouth line)
# --- volume cues painted into the albedo (the toon shader keeps these, plain flat colour reads as a sticker) ---
hh = np.where(dz >= 0, up_h, lo_h)
t_in = np.clip(np.abs(dz) / np.maximum(hh, 1e-5), 0, 1)                    # 0 at the mouth line .. 1 at the outer edge
# 1) lower lip: soft broad sheen on the fullest part + a small bright core
sheen = np.exp(-(((-dz - lo_h * .52) / (lo_h * .30)) ** 2)) * (dz < 0) * np.exp(-(x / 0.0085) ** 2)
core = np.exp(-(((-dz - lo_h * .50) / (lo_h * .12)) ** 2)) * (dz < 0) * np.exp(-(x / 0.0040) ** 2)
tint = tint + (sheen * mask * outer * 62 * S)[..., None] * np.array([1, .78, .78], np.float32) + (core * mask * outer * 80 * S)[..., None] * np.array([1, .9, .9], np.float32)
# 1b) anime-style crisp highlight on the lower lip + cast shadow just under the mouth line (upper lip overhangs the lower)
hl = np.clip(1.6 - (((-dz - lo_h * .55) / (lo_h * .20)) ** 2 + (x / 0.0058) ** 2), 0, 1) ** .8 * (dz < 0)
tint = tint * (1 - (hl * mask * outer * S)[..., None]) + np.array([252, 206, 204], np.float32) * (hl * mask * outer * .85 * S)[..., None]
shade = np.exp(-((-dz - .0004) / .0012) ** 2) * (dz < 0) * np.clip(1 - u ** 3, 0, 1)
tint = tint * (1 - (0.30 * shade * mask * outer * S)[..., None])
# 2) upper lip: darker toward the mouth line (it turns under), faint light on the crest of the cupid's bow
tint = tint * (1 - (0.30 * (dz >= 0) * (1 - t_in) * mask * S)[..., None])
crest = np.exp(-(((dz - up_h * .72) / (up_h * .22 + 1e-5)) ** 2)) * (dz >= 0) * np.exp(-(x / 0.0075) ** 2)
tint = tint + (crest * mask * 30 * S)[..., None] * np.array([1, .8, .8], np.float32)
# 3) deeper, more saturated outer contour so the lip reads as a separate form from the skin
rimw = np.clip((t_in - .70) / .30, 0, 1) * mask
tint = tint * (1 - (0.24 * rimw * S)[..., None]) + np.array([178, 70, 84], np.float32) * (0.24 * rimw * S)[..., None]
# 4) soft contact shadow under the lower lip and just under the nose side of the upper lip (skin darkens)
under = np.exp(-(((-dz - lo_h * 1.35) / (lo_h * .55)) ** 2)) * (dz < 0) * np.exp(-(x / 0.0125) ** 2) * ok * (y < -0.05) * (1 - mask)
tint = tint * (1 - (0.32 * under * S)[..., None]) + np.array([150, 96, 96], np.float32) * (0.32 * under * S)[..., None]
# mouth line height
W = 0.0200             # half width
u = np.clip(np.abs(x) / W, 0, 1.5)
# lip thickness profile: upper thinner with cupid's bow, lower fuller, both taper to corners
taper = np.clip(1 - u ** 2.6, 0, 1)
bow = 0.0008 * np.exp(-(x / 0.0045) ** 2) - 0.0005 * np.exp(-((np.abs(x) - 0.0045) / 0.003) ** 2)
up_h = 0.0028 * taper ** .7 + bow
lo_h = 0.0058 * taper ** .6
dz = z - ZM
upper = (dz >= 0) & (dz <= up_h)
lower = (dz < 0) & (-dz <= lo_h)
edge = 0.0007
def soft(d, h): return np.clip((h - d) / edge, 0, 1)
mask = np.where(dz >= 0, soft(dz, up_h), soft(-dz, lo_h)) * ok * (y < -0.05) * (np.abs(x) < W * 1.05)
mask = np.clip(mask, 0, 1)
# lip colour: coral-rose; lower slightly lighter/fuller with a soft highlight band
lipc0 = np.array([214, 128, 132], np.float32)
# inner (near mouth line) deeper, outer edge lighter -> volume; slight horizontal falloff toward corners
inner = np.clip(1 - np.abs(dz) / np.maximum(np.where(dz >= 0, up_h, lo_h), 1e-5), 0, 1)
# one continuous colour field: upper lip a touch deeper (it faces down, in shade), lower lip lighter, blended smoothly across the line
k = (1 / (1 + np.exp(-dz / 0.0016)))[..., None]                       # 0 below the line .. 1 above
lipc = (np.array([220, 112, 118], np.float32) * (1 - k) + np.array([202, 94, 104], np.float32) * k) * (1 - .06 * inner[..., None])
hi = np.exp(-(((-dz - lo_h * .45) / (lo_h * .22)) ** 2)) * (dz < 0) * np.exp(-(x / 0.009) ** 2)
base = np.where(mask[..., None] > 0, a, a)
tint = a * (1 - .95 * S * mask[..., None]) + lipc * (.95 * S * mask[..., None])
tint = tint + (hi * mask * 18 * S)[..., None] * np.array([1, .8, .8], np.float32)
# mouth line: thin darker rose line along dz~0
ln = np.exp(-(dz / 0.00032) ** 2) * ok * np.clip(1 - u ** 3, 0, 1) * (y < -0.05)
tint = tint * (1 - .58 * S * ln[..., None]) + np.array([132, 62, 70], np.float32) * (.58 * S * ln[..., None])
res = np.clip(tint, 0, 255).astype(np.uint8)
# last pass: pale hair-thin streaks (edge bleed of neighbouring islands) near the mouth -> replace only those pixels by the local median
rim = Image.fromarray(res); med = np.array(rim.filter(ImageFilter.MedianFilter(9))).astype(np.float32)
dd = res.astype(np.float32).sum(2) - med.sum(2)
flag = (dd > 7) & zone
flag = ndi.binary_dilation(flag, iterations=2)
res = np.where(flag[..., None], med.astype(np.uint8), res)
Image.fromarray(res).save(out)
print("painted", int((mask > .5).sum()), "lip texels")
