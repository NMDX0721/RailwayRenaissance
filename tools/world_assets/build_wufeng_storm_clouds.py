"""Paint the art-directed storm/sunshower sky offline using 3D volumetric cauliflower masses,
asymmetric overhanging storm banks, and wispy clearings.

WF_StormCloudPanorama.png  (4096x640, EL_MAX = 1.25 rad)
  R/G/B = lit from screen right / left / above, A = storm cloud cover
WF_StormCloudLayers.png    (2048x320)
  R = high wispy cirrus/rain veils across clearings
  G = baked optical thickness tau (1 - exp(-opt_depth))
  B = atmospheric perspective distance aloof (0 = near bold, 1 = distant soft)
"""
import numpy as np
from PIL import Image
from scipy import ndimage

W, H, EL_MAX = 4096, 640, 1.25
PXU, PXV = W / (2.0 * np.pi), H / EL_MAX
OUT = "Assets/Resources/Sky/WF_StormCloudPanorama.png"
OUT_LAYERS = "Assets/Resources/Sky/WF_StormCloudLayers.png"

BASE_SCALE = 1.05
MID_DETAIL = 1.12
EDGE_EROSION = 1.15
DENSITY = 1.06
SCATTER = 0.30
LIGHTS = [np.array(v) / np.linalg.norm(v) for v in ((0.80, 0.45, -0.40), (-0.80, 0.45, -0.40), (0.0, 0.90, -0.44))]

lit = np.zeros((3, H, W), np.float32)
cover = np.zeros((H, W), np.float32)
thin = np.zeros((H, W), np.float32)
opt_depth = np.zeros((H, W), np.float32)
haze = np.zeros((H, W), np.float32)


def noise_volume(n, cells, seed):
    rng = np.random.default_rng(seed)
    pts = (np.stack(np.meshgrid(*[np.arange(cells)] * 3, indexing="ij"), -1) + rng.random((cells, cells, cells, 3))) / cells
    from scipy.spatial import cKDTree
    tree = cKDTree(pts.reshape(-1, 3) % 1.0, boxsize=1.0)
    g = (np.arange(n) + 0.5) / n
    q = np.stack(np.meshgrid(g, g, g, indexing="ij"), -1).reshape(-1, 3)
    d = tree.query(q, workers=-1)[0].reshape(n, n, n) * cells
    return (1.0 - np.clip(d, 0, 1)).astype(np.float32)


N = 80
VOL = noise_volume(N, 6, 101) * 0.58 + noise_volume(N, 13, 202) * 0.29 + noise_volume(N, 24, 303) * 0.13
VOL = (VOL - VOL.mean()) / VOL.std()


def erosion(x, y, z, scale, shift):
    c = np.empty((3,) + np.broadcast_shapes(x.shape, y.shape, z.shape), np.float32)
    c[0] = x * (N / scale) + shift
    c[1] = y * (N / scale) + shift * 1.7
    c[2] = z * (N / scale) + shift * 2.3
    return ndimage.map_coordinates(VOL, c, order=1, mode="grid-wrap", prefilter=False)


def lobes(rng, seeds, levels=(0.52, 0.44), counts=(8, 4)):
    out = list(seeds)
    layer = list(seeds)
    for ratio, count in zip(levels, counts):
        nxt = []
        for (cx, cy, cz, r) in layer:
            for _ in range(count):
                d = rng.normal(size=3)
                d /= np.linalg.norm(d)
                d[1] = abs(d[1]) if rng.random() < 0.72 else d[1]
                d[2] = -abs(d[2]) if rng.random() < 0.65 else d[2]
                rr = r * ratio * rng.uniform(0.65, 1.25)
                nxt.append((cx + d[0] * r * 0.92, cy + d[1] * r * 0.92, cz + d[2] * r * 0.92, rr))
        out += nxt
        layer = nxt
    return out


def render(az, base_el, spheres, wpx, hpx, foot, seed, density=1.0, rough=1.0, flat_base=False, opacity=1.0, aloof=0.0, masses=None):
    s = np.array(spheres, np.float32)
    pad = 0.14 * max(hpx, 50) + 5
    if flat_base:
        foot = max(foot, 0.14 * hpx + 4)
    x0, x1 = s[:, 0] - s[:, 3], s[:, 0] + s[:, 3]
    y0, y1 = (s[:, 1] - s[:, 3]).min(), (s[:, 1] + s[:, 3]).max()
    z0, z1 = (s[:, 2] - s[:, 3]).min(), (s[:, 2] + s[:, 3]).max()
    xmin, xmax = int(x0.min() - pad), int(x1.max() + pad)
    ymin = int(-foot) if flat_base else int(y0 - pad)
    ymax = int(y1 + pad)
    nx, ny = xmax - xmin, ymax - ymin
    step = max((z1 - z0 + 2 * pad) / 80.0, 1.0)
    nz = int((z1 - z0 + 2 * pad) / step) + 1
    xs = (np.arange(nx) + xmin).astype(np.float32)
    ys = (np.arange(ny) + ymin).astype(np.float32)
    zs = (np.arange(nz) * step + z0 - pad).astype(np.float32)

    soft = float(np.clip(hpx * 0.014, 2.2, 4.0))
    inside = np.full((nz, ny, nx), -1e4, np.float32)
    for cx, cy, cz, r in s:
        reach = r + 0.10 * hpx * rough + soft
        i0, i1 = np.searchsorted(xs, (cx - reach, cx + reach))
        j0, j1 = np.searchsorted(ys, (cy - reach, cy + reach))
        k0, k1 = np.searchsorted(zs, (cz - reach, cz + reach))
        if i1 <= i0 or j1 <= j0 or k1 <= k0:
            continue
        d = np.sqrt((xs[i0:i1][None, None, :] - cx) ** 2 + (ys[j0:j1][None, :, None] - cy) ** 2 + (zs[k0:k1][:, None, None] - cz) ** 2)
        box = inside[k0:k1, j0:j1, i0:i1]
        np.maximum(box, (r - d).astype(np.float32), out=box)

    shift = float(seed % 89)
    big = max(hpx * 1.05 * BASE_SCALE, 100.0)
    X, Y, Z = xs[None, None, :], ys[None, :, None], zs[:, None, None]
    for k in range(0, nz, 16):
        zz = Z[k:k + 16]
        slab = inside[k:k + 16]
        near = slab > -0.10 * hpx * rough - soft
        if not near.any():
            continue
        e = erosion(X, Y, zz, big, shift) * (0.030 * hpx)
        e += erosion(X, Y, zz, big * 0.32, shift + 31) * (0.0155 * hpx * MID_DETAIL)
        edge = np.clip(1.0 - np.abs(slab + e) / (0.048 * hpx + 2.0), 0, 1)
        e += erosion(X, Y, zz, max(big * 0.11, 18), shift + 57) * (0.0042 * hpx * EDGE_EROSION) * edge
        grow = 0.52 + 0.48 * np.clip(Y / (0.36 * hpx), 0, 1) if flat_base else 1.0
        if flat_base:
            below = np.clip(1.0 - Y / (0.22 * hpx), 0, 1)
            e += erosion(X * 0.40, Y * 1.20, zz, max(big * 0.12, 20), shift + 83) * (0.0085 * hpx) * edge * below
        e += erosion(X, Y, zz, 24.0, shift + 99) * min(0.0018 * hpx, 0.55) * edge
        slab += (np.clip(e * rough, -0.095 * hpx * rough, 0.065 * hpx * rough) * grow).astype(np.float32)
    dens = np.clip(inside / soft + 0.35, 0, 1).astype(np.float32)
    del inside

    if flat_base:
        noise = np.random.default_rng(seed + 9091)

        def smooth(x, y, sx, sy):
            x, y = np.broadcast_arrays(x, y)
            grid = noise.random((int(np.ptp(y) / sy) + 8, int(np.ptp(x) / sx) + 8)).astype(np.float32)
            return ndimage.map_coordinates(grid, np.array([(y - y.min()) / sy + 3, (x - x.min()) / sx + 3]), order=3, mode="reflect") - 0.5

        across, deep = xs[None, :], zs[:, None]
        base = ((smooth(across, deep, max(wpx * 0.20, 24), max(hpx * 0.45, 34)) * 0.110
                 + smooth(across, deep, max(wpx * 0.070, 12), max(hpx * 0.20, 18)) * 0.052
                 + smooth(across, deep, max(wpx * 0.028, 8), max(hpx * 0.10, 10)) * 0.036) * hpx).astype(np.float32)
        wide = np.maximum(np.clip(0.055 + smooth(across, deep, max(wpx * 0.12, 18), max(hpx * 0.30, 26)) * 0.10, 0.018, 0.12) * hpx, 3.0).astype(np.float32)
        for k in range(nz):
            crumbs = erosion(xs[None, :] * 0.35, ys[:, None], np.float32(zs[k]) + 0 * xs[None, :], max(big * 0.14, 22), shift + 43) * (0.014 * hpx)
            t = np.clip((ys[:, None] - base[k][None, :] + crumbs) / wide[k][None, :] + 0.35, 0, 1)
            holes = erosion(xs[None, :], ys[:, None], np.float32(zs[k]) + 0 * xs[None, :], max(big * 0.24, 26), shift + 71)
            low = np.clip(1.0 - (ys[:, None] - base[k][None, :]) / (0.22 * hpx), 0, 1)
            dens[k] *= (t * t * (3 - 2 * t) * (1.0 - low * np.clip(holes * 0.28, 0, 0.65))).astype(np.float32)
    dens *= density * DENSITY

    tau_col = (dens.sum(axis=0) * step / max(hpx * 0.45, 20.0)).astype(np.float32)

    k = 1.0 / max(hpx * 0.055, 5.0)
    above = np.flip(np.cumsum(np.flip(dens, 1), 1, dtype=np.float32), 1)
    skylight = np.exp(-above / max(hpx * 0.11, 7.0))
    del above
    wander = erosion(X, Y * 0, np.float32(0) * X, max(wpx * 0.45, 70), shift + 61) * (0.055 * hpx)
    belly = np.clip((Y - 0.02 * hpx + wander) / (0.44 * hpx), 0, 1)
    belly = (0.52 + 0.48 * belly * belly * (3 - 2 * belly)).astype(np.float32) if flat_base else np.float32(1)

    big_light = None
    if masses is not None and hpx > 50:
        q = 4
        gx, gy = xs[::q], ys[::q]
        qz = max(int(round(q / step)), 1)
        gz = zs[::qz]
        best = np.full((len(gz), len(gy), len(gx)), -1e4, np.float32)
        weight = np.zeros_like(best)
        lean = np.zeros((3,) + best.shape, np.float32)
        blend = max(0.028 * hpx, 3.0)
        for cx, cy, cz, r in masses:
            dx = (gx[None, None, :] - cx).astype(np.float32)
            dy = (gy[None, :, None] - cy).astype(np.float32)
            dz = (gz[:, None, None] - cz).astype(np.float32)
            d = np.maximum(np.sqrt(dx * dx + dy * dy + dz * dz), 1.0)
            s_val = (r - d).astype(np.float32)
            np.maximum(best, s_val, out=best)
            w = np.exp(np.clip(s_val / blend, -14, 14)).astype(np.float32)
            weight += w
            lean[0] += w * dx / d
            lean[1] += w * dy / d
            lean[2] += w * dz / d
        lean /= np.maximum(np.sqrt((lean ** 2).sum(0)), 1e-4)[None]
        coarse = np.clip(best / max(0.07 * hpx, 3.0) + 0.5, 0, 1).astype(np.float32)
        big_light = []
        for toward in LIGHTS:
            depth = np.zeros_like(coarse)
            stride = max(hpx * 0.05, q * 1.0)
            for n in range(1, 11):
                off = (int(round(toward[2] * n * stride / (qz * step))), int(round(toward[1] * n * stride / q)),
                       int(round(toward[0] * n * stride / q)))
                src_ = tuple(slice(max(o, 0), m + min(o, 0)) for o, m in zip(off, coarse.shape))
                dst_ = tuple(slice(max(-o, 0), m + min(-o, 0)) for o, m in zip(off, coarse.shape))
                if all(s_.stop > s_.start for s_ in src_):
                    depth[dst_] += coarse[src_] * stride
            key = np.array((toward[0], toward[1] + 0.45, toward[2] * 0.35))
            key /= np.linalg.norm(key)
            facing = np.clip(0.36 + 0.95 * (lean[0] * key[0] + lean[1] * key[1] + lean[2] * key[2]), 0, 1)
            facing = facing * facing * (3 - 2 * facing)
            shadow = np.exp(-depth / (0.30 * hpx))
            big_light.append(ndimage.gaussian_filter((facing * (0.48 + 0.52 * shadow)).astype(np.float32), 0.8))
        coords = np.meshgrid(np.arange(nz, dtype=np.float32) / qz, np.arange(ny, dtype=np.float32) / q,
                             np.arange(nx, dtype=np.float32) / q, indexing="ij")
        del best, weight, lean, coarse

    lights = []
    for li, toward in enumerate(LIGHTS):
        depth = np.zeros_like(dens)
        near_depth = None
        dist, stride = 0.0, max(hpx * 0.012, 1.5)
        for n in range(22):
            if n == 9:
                near_depth = depth.copy()
            dist += stride
            off = (int(round(toward[2] * dist / step)), int(round(toward[1] * dist)), int(round(toward[0] * dist)))
            src = tuple(slice(max(o, 0), m + min(o, 0)) for o, m in zip(off, dens.shape))
            dst = tuple(slice(max(-o, 0), m + min(-o, 0)) for o, m in zip(off, dens.shape))
            if all(a.stop > a.start for a in src):
                depth[dst] += dens[src] * stride
            stride *= 1.13
        light = (1 - SCATTER) * np.exp(-depth * k * 1.05) + SCATTER * np.exp(-depth * k * 0.18)
        del depth
        local = np.exp(-near_depth * k * 0.55)
        del near_depth
        light = light * 0.52 + local * 0.48
        shade = (light * 0.80 + 0.20 * skylight) * belly
        if big_light is not None:
            form = ndimage.map_coordinates(big_light[li], coords, order=1, mode="nearest", prefilter=False)
            shade = shade * (0.44 + 0.76 * form) + 0.06 * form + 0.05 * skylight
            del form
        lights.append(shade.astype(np.float32))
    del skylight

    trans = np.ones((ny, nx), np.float32)
    colour = np.zeros((3, ny, nx), np.float32)
    per = step / max(soft * 0.9, 2.0)
    for kz in range(nz):
        a = 1.0 - np.exp(-dens[kz] * per)
        for c in range(3):
            colour[c] += trans * a * lights[c][kz]
        trans *= 1.0 - a
    alpha = 1.0 - trans
    value = colour / np.maximum(alpha, 1e-4)[None]
    alpha = np.clip(alpha * 1.02, 0, 1) * opacity
    solid = alpha > 0.5
    if solid.sum() > 150:
        low, top = np.percentile(value[:, solid], (1, 99))
        value = np.clip((value - low) / max(top - low, 0.05), 0, 1)
        value = value + 0.12 * (value * value * (3 - 2 * value) - value)
        value = 0.08 + value * 0.88
        spread = float(np.clip(hpx * 0.0018, 0.75, 1.05))
        weight = np.maximum(ndimage.gaussian_filter(alpha, spread), 1e-4)
        for c in range(3):
            value[c] = ndimage.gaussian_filter(value[c] * alpha, spread) / weight

    cols = (int(round((az % (2 * np.pi)) * PXU)) - xs.astype(int)) % W
    base = int(round(base_el * PXV))
    rows = base + ys.astype(int)
    keep = (rows >= 0) & (rows < H)
    rr, cc = np.ix_(rows[keep], cols)
    a, v, t_col = alpha[keep], value[:, keep], tau_col[keep]
    old = cover[rr, cc]
    out = a + old * (1 - a)
    lit[:, rr, cc] = (v * a + lit[:, rr, cc] * old * (1 - a)) / np.maximum(out, 1e-4)
    cover[rr, cc] = out
    opt_depth[rr, cc] += t_col * opacity
    haze[rr, cc] = aloof * a + haze[rr, cc] * (1 - a)


def billow_mass(az, base_el, half, high, seed, shape, rough=1.10, density=1.0, opacity=0.98, aloof=0.12, flat_base=False):
    rng = np.random.default_rng(seed)
    w, h = half * PXU, high * PXV
    seeds = []
    for fx, fy, fr in shape:
        seeds.append(((fx + rng.uniform(-0.04, 0.04)) * w, (fy + rng.uniform(-0.04, 0.04)) * h, rng.uniform(-0.22, 0.22) * h, fr * h))
    render(az, base_el, lobes(rng, seeds, (0.54, 0.45), (7, 3)), w * 2, h, foot=4, seed=seed,
           rough=rough, density=density, opacity=opacity, flat_base=flat_base, aloof=aloof, masses=seeds)


def overhang_bank(az, base_el, half, high, seed, tilt_x=0.35, opacity=0.96, rough=1.16, density=0.98, aloof=0.14):
    """Organic diagonal storm bank with rounded cauliflower underside (flat_base=False)."""
    rng = np.random.default_rng(seed)
    w, h = half * PXU, high * PXV
    seeds = []
    for i in range(11):
        t = -0.85 + 1.70 * i / 10.0 + rng.uniform(-0.05, 0.05)
        cy = tilt_x * t * h + rng.uniform(-0.18, 0.22) * h
        r = h * rng.uniform(0.24, 0.44) * (1.0 - 0.28 * t * t)
        seeds.append((t * w, cy, rng.uniform(-0.25, 0.25) * h, r))
        if i % 2 == 0:
            seeds.append((t * w + rng.uniform(-0.08, 0.08) * w, cy + r * rng.uniform(0.45, 0.85), rng.uniform(-0.15, 0.15) * h, r * 0.72))
    render(az, base_el, lobes(rng, seeds, (0.54, 0.45), (6, 3)), w * 2, h, foot=4, seed=seed,
           rough=rough, density=density, opacity=opacity, flat_base=False, aloof=aloof, masses=seeds)


def cloudlet_cluster(az, el, half, seed, count=4, opacity=0.80, rough=1.35, density=0.68, aloof=0.22):
    rng = np.random.default_rng(seed)
    w, h = half * PXU, (half * 0.65) * PXV
    seeds = []
    for _ in range(count):
        fx = float(np.clip(rng.normal(0, 0.36), -0.8, 0.8))
        fy = float(np.clip(rng.normal(0, 0.28), -0.6, 0.6))
        r = h * rng.uniform(0.22, 0.44)
        seeds.append((fx * w, fy * h, rng.uniform(-0.25, 0.25) * h, r))
    render(az, el, lobes(rng, seeds, (0.55, 0.46), (5, 3)), w * 2, h, foot=4, seed=seed,
           rough=rough, density=density, opacity=opacity, flat_base=False, aloof=aloof, masses=seeds)


def wisps(az, el, half_az, half_el, slope, seed, strength):
    rng = np.random.default_rng(seed)
    nx, ny = int(half_az * 2 * PXU), int(half_el * 2 * PXV)
    gx = np.linspace(-1, 1, nx, dtype=np.float32)[None, :]
    gy = np.linspace(-1, 1, ny, dtype=np.float32)[:, None]
    bx = gx * half_az * PXU + 0 * gy
    by = gy * half_el * PXV + 0 * gx

    def noise(sx, sy, ox, oy):
        small = rng.random((int((oy.max() - oy.min()) / sy) + 8, int((ox.max() - ox.min()) / sx) + 8)).astype(np.float32)
        return ndimage.map_coordinates(small, np.array([(oy - oy.min()) / sy + 3, (ox - ox.min()) / sx + 3]), order=3, mode="reflect")

    wx = bx + (noise(180, 120, bx, by) - 0.5) * 70
    wy = by + (noise(190, 110, bx, by) - 0.5) * 32
    across = wy - wx * slope
    fibre = noise(190, 11, wx, across) * 0.45 + noise(85, 6.0, wx, across) * 0.35 + noise(38, 3.8, wx, across) * 0.20
    broad = noise(260, 48, wx, across) * 0.60 + noise(100, 24, wx, across) * 0.40
    body = np.clip((broad - 0.25) / 0.36, 0, 1)
    m = body * (0.45 + 0.55 * np.clip((fibre - 0.36) / 0.32, 0, 1))
    m *= np.clip(1 - (gx ** 2 + gy ** 2), 0, 1) ** 0.55 * strength
    cols = (int(round((az % (2 * np.pi)) * PXU)) - (np.arange(nx) - nx // 2)) % W
    rows = int(round(el * PXV)) + np.arange(ny) - ny // 2
    keep = (rows >= 0) & (rows < H)
    rr, cc = np.ix_(rows[keep], cols)
    thin[rr, cc] = 1 - (1 - thin[rr, cc]) * (1 - np.clip(m[keep], 0, 1))


print("Generating B1.3 art-directed asymmetric storm cloud composition...")

# P0-01: Asymmetric 2-3 Major Storm Cloud Banks (matching P6 look-up reference around az ~ 2.77)
# Bank 1: Upper-Left Overhanging Storm Mass (az ~ 3.15..3.95, el ~ 0.28..1.08)
overhang_bank(3.62, 0.82, 0.54, 0.36, 101, tilt_x=0.38, opacity=0.98, rough=1.15, density=1.04, aloof=0.08)
overhang_bank(3.32, 0.52, 0.44, 0.30, 102, tilt_x=0.30, opacity=0.95, rough=1.18, density=0.96, aloof=0.14)
billow_mass(3.88, 0.22, 0.46, 0.42, 103, [
    (-0.6, 0.2, 0.22), (-0.25, 0.42, 0.28), (0.12, 0.58, 0.26), (0.45, 0.34, 0.24),
    (0.75, 0.18, 0.18), (-0.1, 0.15, 0.28), (0.3, 0.16, 0.24)
], rough=1.12, density=1.02, opacity=0.97, aloof=0.16, flat_base=False)

# Bank 2: Right-Side Towering Sunlit Cumulonimbus Mountain (az ~ 1.75..2.50, el ~ 0.06..0.98)
billow_mass(2.12, 0.12, 0.46, 0.52, 201, [
    (-0.72, 0.18, 0.20), (-0.42, 0.34, 0.26), (-0.12, 0.56, 0.28), (0.18, 0.78, 0.26),
    (0.42, 0.52, 0.26), (0.68, 0.30, 0.22), (0.05, 0.22, 0.34), (0.40, 0.20, 0.25), (-0.38, 0.16, 0.23)
], rough=1.10, density=1.06, opacity=0.99, aloof=0.12, flat_base=False)
overhang_bank(1.92, 0.68, 0.44, 0.34, 202, tilt_x=-0.34, opacity=0.96, rough=1.14, density=1.00, aloof=0.16)
billow_mass(2.44, 0.26, 0.32, 0.28, 203, [
    (-0.5, 0.2, 0.22), (-0.1, 0.45, 0.28), (0.3, 0.32, 0.25), (0.65, 0.18, 0.18), (0.05, 0.15, 0.26)
], rough=1.16, density=0.92, opacity=0.92, aloof=0.22, flat_base=False)

# Irregular Diagonal Clearing around Sun (az ~ 2.50..3.15, el ~ 0.35..0.90): small backlit cloudlets + wisps
cloudlet_cluster(2.94, 0.66, 0.11, 301, count=4, opacity=0.76, density=0.62, aloof=0.20)
cloudlet_cluster(2.68, 0.84, 0.09, 302, count=3, opacity=0.70, density=0.58, aloof=0.24)
cloudlet_cluster(3.08, 0.42, 0.12, 303, count=5, opacity=0.80, density=0.66, aloof=0.24)
cloudlet_cluster(2.58, 0.50, 0.10, 304, count=4, opacity=0.74, density=0.60, aloof=0.26)

# Soft distant horizon rain-cloud layer across bottom & gaps (el 0.02..0.16, aloof=0.68..0.82)
billow_mass(2.82, 0.03, 0.52, 0.22, 351, [
    (-0.75, 0.22, 0.22), (-0.35, 0.38, 0.28), (0.05, 0.45, 0.30), (0.45, 0.35, 0.26), (0.80, 0.20, 0.20)
], rough=1.22, density=0.82, opacity=0.84, aloof=0.72, flat_base=True)

# Bank 3: Opposite / Side Asymmetric Storm Banks (az ~ -2.10..+1.35) — no uniform ring wall
billow_mass(-1.82, 0.06, 0.48, 0.46, 401, [
    (-0.72, 0.18, 0.20), (-0.40, 0.36, 0.26), (-0.10, 0.54, 0.28), (0.20, 0.72, 0.25),
    (0.46, 0.48, 0.24), (0.72, 0.24, 0.20), (0.02, 0.18, 0.32)
], rough=1.12, density=1.02, opacity=0.96, aloof=0.28, flat_base=True)
overhang_bank(-1.35, 0.56, 0.46, 0.30, 402, tilt_x=0.26, opacity=0.92, rough=1.18, density=0.90, aloof=0.38)
billow_mass(-0.35, 0.08, 0.42, 0.36, 403, [
    (-0.65, 0.20, 0.22), (-0.25, 0.42, 0.28), (0.15, 0.52, 0.26), (0.50, 0.30, 0.22), (0.0, 0.16, 0.28)
], rough=1.15, density=0.94, opacity=0.92, aloof=0.45, flat_base=True)
overhang_bank(0.65, 0.38, 0.42, 0.28, 404, tilt_x=-0.22, opacity=0.88, rough=1.20, density=0.86, aloof=0.55)
cloudlet_cluster(-0.85, 0.72, 0.14, 405, count=5, opacity=0.78, density=0.68, aloof=0.42)
cloudlet_cluster(0.20, 0.68, 0.15, 406, count=5, opacity=0.76, density=0.66, aloof=0.48)

# Distant soft horizon banks around remaining gaps
for idx, (az_h, el_h, half_h, seed_h) in enumerate([(-2.55, 0.03, 0.34, 501), (-0.95, 0.03, 0.36, 502), (0.45, 0.03, 0.38, 503), (1.30, 0.03, 0.32, 504)]):
    billow_mass(az_h, el_h, half_h, 0.18, seed_h, [
        (-0.7, 0.2, 0.22), (-0.25, 0.38, 0.28), (0.2, 0.40, 0.28), (0.65, 0.22, 0.22)
    ], rough=1.25, density=0.78, opacity=0.80, aloof=0.76, flat_base=True)

# Wisps across the diagonal clearing & high sky
for a, e, ha, he, slp, seed_w, str_w in [
    (2.82, 0.72, 0.65, 0.22, 0.32, 601, 0.85),
    (2.74, 0.56, 0.55, 0.18, 0.28, 602, 0.72),
    (-1.60, 0.70, 0.65, 0.20, -0.20, 603, 0.68),
    (0.05, 0.75, 0.70, 0.22, 0.16, 604, 0.65),
]:
    wisps(a, e, ha, he, slp, seed_w, str_w)

fade = np.clip((EL_MAX - (np.arange(H) / PXV)) / 0.12, 0, 1)[:, None]
cover *= fade
thin *= fade
tau_norm = (1.0 - np.exp(-opt_depth * 0.85)) * fade

near = ndimage.distance_transform_edt(cover < 0.02, return_distances=False, return_indices=True)
lit = lit[:, near[0], near[1]]
haze = haze[near[0], near[1]]

rgba = np.dstack([
    ndimage.gaussian_filter(lit[0], 0.6),
    ndimage.gaussian_filter(lit[1], 0.6),
    ndimage.gaussian_filter(lit[2], 0.6),
    cover,
])
Image.fromarray((np.clip(rgba[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).save(OUT)

layers = np.dstack([thin, ndimage.gaussian_filter(tau_norm, 0.8), ndimage.gaussian_filter(haze, 2.0)])
Image.fromarray((np.clip(layers[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).resize((W // 2, H // 2), Image.LANCZOS).save(OUT_LAYERS)

band = cover[int(0.05 * PXV):int(0.95 * PXV)]
print(f"WF_StormCloudPanorama saved: {OUT}, mean cover={band.mean() * 100:.1f}%")
print("STORM_CLOUDS_OK")
