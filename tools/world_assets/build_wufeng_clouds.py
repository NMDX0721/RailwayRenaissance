"""Paint the sky's clouds offline: 3D cloud bodies (a few great masses, middle-sized heads, a little fray at the
edges), lit three ways so the game can follow its own sun, flattened into panoramas.

WF_CloudPanorama.png  R/G/B = how lit with the light from the screen's right / left / above, A = cumulus cover
WF_CloudLayers.png    R = high cirrus cover, G = far cloud bank cover, B = how far off each cumulus stands (half size)
u = azimuth atan2(z, x) / 2pi, v = elevation / EL_MAX (bottom row = horizon).

Run again after changing the shape settings below (about three minutes)."""
import numpy as np
from PIL import Image
from scipy import ndimage

W, H, EL_MAX = 8192, 1024, 0.8
PXU, PXV = W / (2 * np.pi), H / EL_MAX
OUT = "Assets/Resources/Sky/WF_CloudPanorama.png"
OUT_LAYERS = "Assets/Resources/Sky/WF_CloudLayers.png"

# ---- shape settings (baked in) ----
BASE_SCALE = 1.0       # size of the great noise that bends a whole mass (bigger = calmer outline)
MID_DETAIL = 1.0       # middle-sized cauliflower relief
EDGE_EROSION = 1.08    # fine fray, only along edges
DENSITY = 1.0          # how solid the bodies are
SCATTER = 0.31         # share of light that wanders deep into the cloud (softer shading)
# x screen right, y up, z away from the eye
LIGHTS = [np.array(v) / np.linalg.norm(v) for v in ((0.80, 0.45, -0.40), (-0.80, 0.45, -0.40), (0.0, 0.90, -0.44))]

lit = np.zeros((3, H, W), np.float32)
cover = np.zeros((H, W), np.float32)
thin = np.zeros((H, W), np.float32)
far = np.zeros((H, W), np.float32)
haze = np.zeros((H, W), np.float32)     # how far off each cumulus stands: 0 near .. 1 deep in the air


def noise_volume(n, cells, seed):
    """tiling cellular noise: 1 at a cell's heart, falling to 0 between cells"""
    rng = np.random.default_rng(seed)
    pts = (np.stack(np.meshgrid(*[np.arange(cells)] * 3, indexing="ij"), -1) + rng.random((cells, cells, cells, 3))) / cells
    from scipy.spatial import cKDTree
    tree = cKDTree(pts.reshape(-1, 3) % 1.0, boxsize=1.0)
    g = (np.arange(n) + 0.5) / n
    q = np.stack(np.meshgrid(g, g, g, indexing="ij"), -1).reshape(-1, 3)
    d = tree.query(q, workers=-1)[0].reshape(n, n, n) * cells
    return (1.0 - np.clip(d, 0, 1)).astype(np.float32)


N = 96
VOL = noise_volume(N, 6, 1) * 0.60 + noise_volume(N, 13, 2) * 0.28 + noise_volume(N, 24, 3) * 0.12
VOL = (VOL - VOL.mean()) / VOL.std()


def erosion(x, y, z, scale, shift):
    """sample the tiling noise at pixel positions; scale = pixels per tile"""
    c = np.empty((3,) + np.broadcast_shapes(x.shape, y.shape, z.shape), np.float32)
    c[0] = x * (N / scale) + shift
    c[1] = y * (N / scale) + shift * 1.7
    c[2] = z * (N / scale) + shift * 2.3
    return ndimage.map_coordinates(VOL, c, order=1, mode="grid-wrap", prefilter=False)


def lobes(rng, seeds, levels=(0.52, 0.44), counts=(9, 4)):
    """grow smaller heads on the upper and near side of every sphere"""
    out = list(seeds)
    layer = list(seeds)
    for ratio, count in zip(levels, counts):
        nxt = []
        for (cx, cy, cz, r) in layer:
            for _ in range(count):
                d = rng.normal(size=3)
                d /= np.linalg.norm(d)
                d[1] = abs(d[1]) if rng.random() < 0.78 else d[1]
                d[2] = -abs(d[2]) if rng.random() < 0.65 else d[2]
                rr = r * ratio * rng.uniform(0.65, 1.25)
                nxt.append((cx + d[0] * r * 0.92, cy + d[1] * r * 0.92, cz + d[2] * r * 0.92, rr))
        out += nxt
        layer = nxt
    return out


def render(az, base_el, spheres, wpx, hpx, foot, seed, density=1.0, rough=1.0, flat_base=True, opacity=1.0, distant=False, plate=0.0, aloof=0.0, masses=None):
    """spheres are in pixels, origin at the middle of the cloud's base; wpx/hpx = body size used for noise scale"""
    s = np.array(spheres, np.float32)
    pad = 0.14 * max(hpx, 60) + 6
    if flat_base:
        foot = max(foot, 0.14 * hpx + 4)                       # room under the base for it to fade out in
    x0, x1 = s[:, 0] - s[:, 3], s[:, 0] + s[:, 3]
    y1 = (s[:, 1] + s[:, 3]).max()
    z0, z1 = (s[:, 2] - s[:, 3]).min(), (s[:, 2] + s[:, 3]).max()
    xmin, xmax = int(x0.min() - pad), int(x1.max() + pad)
    ymin, ymax = int(-foot), int(y1 + pad)
    nx, ny = xmax - xmin, ymax - ymin
    step = max((z1 - z0 + 2 * pad) / 96.0, 1.0)
    nz = int((z1 - z0 + 2 * pad) / step) + 1
    xs = (np.arange(nx) + xmin).astype(np.float32)
    ys = (np.arange(ny) + ymin).astype(np.float32)
    zs = (np.arange(nz) * step + z0 - pad).astype(np.float32)

    soft = float(np.clip(hpx * 0.012, 2.4, 4.2))               # edge softness in pixels: near the same for great and small
    inside = np.full((nz, ny, nx), -1e4, np.float32)           # positive inside, in pixels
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
    big = max(hpx * 1.05 * BASE_SCALE, 120.0)
    X, Y, Z = xs[None, None, :], ys[None, :, None], zs[:, None, None]
    for k in range(0, nz, 16):                                 # noise in slabs to keep memory down
        zz = Z[k:k + 16]
        slab = inside[k:k + 16]
        near = slab > -0.10 * hpx * rough - soft
        if not near.any():
            continue
        e = erosion(X, Y, zz, big, shift) * (0.030 * hpx)                                  # whole mass
        e += erosion(X, Y, zz, big * 0.32, shift + 31) * (0.0145 * hpx * MID_DETAIL)         # cumulus heads
        edge = np.clip(1.0 - np.abs(slab + e) / (0.045 * hpx + 2.0), 0, 1)                   # fray only the rim
        e += erosion(X, Y, zz, max(big * 0.11, 22), shift + 57) * (0.0040 * hpx * EDGE_EROSION) * edge
        grow = 0.52 + 0.48 * np.clip(Y / (0.36 * hpx), 0, 1) if flat_base else 1.0            # a little quieter below
        if flat_base:                                          # the underside is combed sideways into tatters
            below = np.clip(1.0 - Y / (0.22 * hpx), 0, 1)
            e += erosion(X * 0.40, Y * 1.20, zz, max(big * 0.12, 24), shift + 83) * (0.0085 * hpx) * edge * below
        e += erosion(X, Y, zz, 30.0, shift + 99) * min(0.0016 * hpx, 0.5) * edge             # the same fine fray at every size
        slab += (np.clip(e * rough, -0.09 * hpx * rough, 0.06 * hpx * rough) * grow).astype(np.float32)
    dens = np.clip(inside / soft + 0.35, 0, 1).astype(np.float32)
    del inside
    if flat_base:                                              # density thins out downward; the visible edge is shaped below
        # the base is a surface in the density itself, not a fade laid over the picture: gently level, its height wandering
        # in two rounded waves, crisp where the cloud there is solid and ragged where it is not
        noise = np.random.default_rng(seed + 9091)

        def smooth(x, y, sx, sy):
            x, y = np.broadcast_arrays(x, y)
            grid = noise.random((int(np.ptp(y) / sy) + 8, int(np.ptp(x) / sx) + 8)).astype(np.float32)
            return ndimage.map_coordinates(grid, np.array([(y - y.min()) / sy + 3, (x - x.min()) / sx + 3]), order=3, mode="reflect") - 0.5

        across, deep = xs[None, :], zs[:, None]
        base = ((smooth(across, deep, max(wpx * 0.20, 28), max(hpx * 0.45, 40)) * 0.090
                 + smooth(across, deep, max(wpx * 0.070, 13), max(hpx * 0.20, 20)) * 0.042
                 + smooth(across, deep, max(wpx * 0.028, 9), max(hpx * 0.10, 12)) * 0.030) * hpx).astype(np.float32)
        wide = np.maximum(np.clip(0.042 + smooth(across, deep, max(wpx * 0.12, 20), max(hpx * 0.30, 30)) * 0.09, 0.012, 0.09) * hpx,
                          3.0).astype(np.float32)
        for k in range(nz):
            crumbs = erosion(xs[None, :] * 0.35, ys[:, None], np.float32(zs[k]) + 0 * xs[None, :], max(big * 0.14, 26), shift + 43) * (0.0136 * hpx)
            t = np.clip((ys[:, None] - base[k][None, :] + crumbs) / wide[k][None, :] + 0.35, 0, 1)
            holes = erosion(xs[None, :], ys[:, None], np.float32(zs[k]) + 0 * xs[None, :], max(big * 0.24, 30), shift + 71)
            low = np.clip(1.0 - (ys[:, None] - base[k][None, :]) / (0.20 * hpx), 0, 1)
            dens[k] *= (t * t * (3 - 2 * t) * (1.0 - low * np.clip(holes * 0.24, 0, 0.6))).astype(np.float32)
    dens *= density * DENSITY

    k = 1.0 / max(hpx * 0.055, 5.0)
    above = np.flip(np.cumsum(np.flip(dens, 1), 1, dtype=np.float32), 1)
    skylight = np.exp(-above / max(hpx * 0.11, 8.0))            # soft blue hollows and undersides, not black ones
    del above
    wander = erosion(X, Y * 0, np.float32(0) * X, max(wpx * 0.45, 90), shift + 61) * (0.055 * hpx)
    belly = np.clip((Y - 0.02 * hpx + wander) / (0.44 * hpx), 0, 1)
    belly = (0.62 + 0.38 * belly * belly * (3 - 2 * belly)).astype(np.float32) if flat_base else np.float32(1)

    # the great masses, read on their own coarse field: each one's lit side and shaded underside, and the shadow one mass
    # throws on another. Detail is lit on top of this, so the big form reads before the small bumps do.
    big_light = None
    if masses is not None and hpx > 60:
        q = 4
        gx, gy = xs[::q], ys[::q]
        gz = zs[::max(int(round(q / step)), 1)]
        qz = max(int(round(q / step)), 1)
        best = np.full((len(gz), len(gy), len(gx)), -1e4, np.float32)
        weight = np.zeros_like(best)
        lean = np.zeros((3,) + best.shape, np.float32)
        blend = max(0.028 * hpx, 3.0)
        for cx, cy, cz, r in masses:
            dx = (gx[None, None, :] - cx).astype(np.float32)
            dy = (gy[None, :, None] - cy).astype(np.float32)
            dz = (gz[:, None, None] - cz).astype(np.float32)
            d = np.maximum(np.sqrt(dx * dx + dy * dy + dz * dz), 1.0)
            s = (r - d).astype(np.float32)
            np.maximum(best, s, out=best)
            w = np.exp(np.clip(s / blend, -14, 14)).astype(np.float32)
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
            # lean the key upward and flatten it toward the picture plane, as a painter would: tops light, bellies shade
            key = np.array((toward[0], toward[1] + 0.45, toward[2] * 0.35))
            key /= np.linalg.norm(key)
            facing = np.clip(0.36 + 0.95 * (lean[0] * key[0] + lean[1] * key[1] + lean[2] * key[2]), 0, 1)
            facing = facing * facing * (3 - 2 * facing)
            shadow = np.exp(-depth / (0.30 * hpx))
            big_light.append(ndimage.gaussian_filter((facing * (0.50 + 0.50 * shadow)).astype(np.float32), 0.8))
        coords = np.meshgrid(np.arange(nz, dtype=np.float32) / qz, np.arange(ny, dtype=np.float32) / q,
                             np.arange(nx, dtype=np.float32) / q, indexing="ij")
        del best, weight, lean, coarse

    lights = []
    for li, toward in enumerate(LIGHTS):
        # optical depth toward this light: march in whole-voxel shifts with growing strides
        depth = np.zeros_like(dens)
        near_depth = None
        dist, stride = 0.0, max(hpx * 0.012, 1.5)
        for n in range(22):
            if n == 9:
                near_depth = depth.copy()
            dist += stride
            off = (int(round(toward[2] * dist / step)), int(round(toward[1] * dist)), int(round(toward[0] * dist)))
            src = tuple(slice(max(o, 0), n + min(o, 0)) for o, n in zip(off, dens.shape))
            dst = tuple(slice(max(-o, 0), n + min(-o, 0)) for o, n in zip(off, dens.shape))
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
            # in the shade of a mass the small relief stays readable: light bounced about inside the cloud
            shade = shade * (0.46 + 0.74 * form) + 0.06 * form + 0.05 * skylight
            del form
        lights.append(shade.astype(np.float32))
    del skylight

    trans = np.ones((ny, nx), np.float32)
    colour = np.zeros((3, ny, nx), np.float32)
    per = step / max(soft * 0.9, 2.0)
    for kz in range(nz):                                       # nearest slice first
        a = 1.0 - np.exp(-dens[kz] * per)
        for c in range(3):
            colour[c] += trans * a * lights[c][kz]
        trans *= 1.0 - a
    alpha = 1.0 - trans
    value = colour / np.maximum(alpha, 1e-4)[None]
    alpha = np.clip(alpha * 1.03, 0, 1) * opacity
    solid = alpha > 0.5
    if solid.sum() > 200:                                      # use the whole tonal ramp, then let the light spread a little
        low, top = np.percentile(value[:, solid], (1, 99))
        value = np.clip((value - low) / max(top - low, 0.05), 0, 1)
        value = value + 0.10 * (value * value * (3 - 2 * value) - value)     # a touch more mid-tone contrast
        value = 0.13 + value * 0.83                                # nothing flattens against either end
        spread = float(np.clip(hpx * 0.0016, 0.7, 0.85))
        weight = np.maximum(ndimage.gaussian_filter(alpha, spread), 1e-4)
        for c in range(3):
            value[c] = ndimage.gaussian_filter(value[c] * alpha, spread) / weight

    if hpx < 170 and not distant:
        patch = np.random.default_rng(seed + 313).random((ny // 14 + 8, nx // 18 + 8)).astype(np.float32)
        patch = ndimage.map_coordinates(patch, np.meshgrid(np.arange(ny) / 14 + 3, np.arange(nx) / 18 + 3, indexing="ij"),
                                        order=3, mode="reflect")
        mix = np.clip((patch - 0.42) * 3.0, 0, 1).astype(np.float32)
        alpha = alpha * (1 - mix) + ndimage.gaussian_filter(alpha, 2.0) * mix

    left = int(round((az % (2 * np.pi)) * PXU)) + xmin
    # the screen's right is decreasing azimuth, so the picture goes in mirrored
    cols = (int(round((az % (2 * np.pi)) * PXU)) - xs.astype(int)) % W
    base = int(round(base_el * PXV))
    rows = base + ys.astype(int)
    keep = (rows >= 0) & (rows < H)
    rr, cc = np.ix_(rows[keep], cols)
    a, v = alpha[keep], value[:, keep]
    if distant:
        far[rr, cc] = 1 - (1 - far[rr, cc]) * (1 - a)
        return
    old = cover[rr, cc]
    out = a + old * (1 - a)
    lit[:, rr, cc] = (v * a + lit[:, rr, cc] * old * (1 - a)) / np.maximum(out, 1e-4)
    cover[rr, cc] = out
    haze[rr, cc] = aloof * a + haze[rr, cc] * (1 - a)


def tower(az, base_el, half, high, seed, shape=None):
    """one great cumulus: half width and height in radians"""
    rng = np.random.default_rng(seed)
    w, h = half * PXU, high * PXV
    if shape is None:
        shape = [(-0.72, 0.16, 0.17), (-0.46, 0.32, 0.24), (-0.20, 0.50, 0.26), (0.02, 0.74, 0.23), (0.24, 0.46, 0.25),
                 (0.46, 0.60, 0.20), (0.68, 0.24, 0.20), (-0.05, 0.22, 0.34), (0.36, 0.16, 0.24), (-0.40, 0.14, 0.22)]
    seeds = []
    for fx, fy, fr in shape:
        seeds.append(((fx + rng.uniform(-0.05, 0.05)) * w, (fy + rng.uniform(-0.03, 0.03)) * h, rng.uniform(-0.2, 0.2) * h, fr * h))
    for _ in range(2):                                          # a turret or two pushing up out of the crown
        fx, fy, fr = max(rng.permutation(shape)[:3].tolist(), key=lambda q: q[1])
        r = fr * h * rng.uniform(0.45, 0.6)
        seeds.append(((fx + rng.uniform(-0.12, 0.12)) * w, (fy + fr * 0.75) * h, rng.uniform(-0.1, 0.1) * h, r))
    # the floor is made of the same stuff as the heads above it: overlapping smaller heaps, knobbled like the rest, so the
    # whole cloud is one body with no separate layer under it
    floor = []
    count = int(np.clip(w * 2 / (h * 0.11), 10, 34))
    for i in range(count):
        fx = -0.86 + 1.72 * (i + rng.uniform(0.15, 0.85)) / count
        r = h * rng.uniform(0.095, 0.175) * (1.0 - 0.30 * fx * fx)
        floor.append((fx * w, r * rng.uniform(0.05, 0.75), rng.uniform(-0.22, 0.12) * h, r))
    render(az, base_el, lobes(rng, seeds) + lobes(rng, floor, (0.52, 0.44), (7, 3)), w * 2, h, foot=4, seed=seed,
           aloof=float(np.clip((0.34 - half) / 0.22, 0, 1)) * 0.85,
           masses=seeds + [(x, y, z, r * 1.25) for x, y, z, r in floor[1::2]])      # the low heads catch light too


def puffs(az, base_el, half, high, seed, count=6, opacity=1.0, rough=1.0, density=1.0, distant=False, aloof=0.0):
    """a small ragged cluster"""
    rng = np.random.default_rng(seed)
    w, h = half * PXU, high * PXV
    seeds = []
    for _ in range(count):
        fx = float(np.clip(rng.normal(0, 0.33), -0.75, 0.75))      # heaped toward the middle, not strung in a row
        r = h * rng.uniform(0.28, 0.56) * (1.0 - 0.55 * fx * fx)
        seeds.append((fx * w, r * rng.uniform(0.4, 1.5), rng.uniform(-0.4, 0.4) * h, r))
    render(az, base_el, lobes(rng, seeds, (0.55, 0.46), (6, 3)), w * 2, h * 1.3, foot=3, seed=seed, rough=rough, opacity=opacity,
           density=density, distant=distant, aloof=aloof, masses=None if distant else seeds)


def heap(az, base_el, half, seed, aloof=0.2):
    """a middle-sized cumulus: one leading head, lesser ones leaning off it unevenly, a shred or two trailing"""
    rng = np.random.default_rng(seed)
    w = half * PXU
    h = w * rng.uniform(0.62, 0.90)
    lean = rng.choice((-1.0, 1.0))
    seeds = [(-lean * 0.14 * w, 0.34 * h, 0.0, 0.40 * h)]
    for fx, fy, fr in ((0.20, 0.26, 0.30), (-0.48, 0.17, 0.23), (0.50, 0.13, 0.19), (-0.02, 0.60, 0.22), (0.76, 0.09, 0.12)):
        seeds.append((lean * (fx + rng.uniform(-0.10, 0.10)) * w, (fy + rng.uniform(-0.06, 0.08)) * h,
                      rng.uniform(-0.25, 0.25) * h, fr * h * rng.uniform(0.75, 1.25)))
    render(az, base_el, lobes(rng, seeds), w * 2, h, foot=4, seed=seed, rough=1.25, opacity=rng.uniform(0.86, 0.97),
           density=0.82, aloof=aloof, masses=seeds)
    for _ in range(int(rng.integers(1, 3))):
        sz = half * rng.uniform(0.18, 0.36)
        puffs(az + rng.choice((-1.0, 1.0)) * (half * rng.uniform(0.9, 1.5)), base_el + rng.uniform(-0.012, 0.030), sz,
              sz * rng.uniform(0.28, 0.42), seed + 500 + _, count=7, opacity=rng.uniform(0.40, 0.70), rough=1.8,
              density=0.55, aloof=aloof)


TOWERS = [(-1.82, 0.45, 0.46), (-1.05, 0.17, 0.26), (-1.27, 0.13, 0.20), (-2.62, 0.19, 0.30), (2.12, 0.36, 0.44), (0.58, 0.24, 0.29),
          (3.50, 0.32, 0.31), (-0.30, 0.22, 0.26), (1.22, 0.18, 0.23), (4.30, 0.26, 0.28)]          # azimuth, half width, top


def middle_clouds(seed, wanted):
    """the size between the great cumulus and the scraps overhead"""
    rng = np.random.default_rng(seed)
    gap = lambda a, b: np.arctan2(np.sin(a - b), np.cos(a - b))
    taken = []
    for _ in range(4000):
        if len(taken) >= wanted:
            break
        az, el, half = rng.uniform(0, 2 * np.pi), rng.uniform(0.17, 0.37), rng.uniform(0.055, 0.115)
        if any(abs(gap(az, a)) < wide + half * 0.7 and el < top + 0.03 for a, wide, top in TOWERS):
            continue
        if any(np.hypot(gap(az, a), (el - e) * 2.0) < 0.62 for a, e, _h in taken):
            continue
        taken.append((az, el, half))
        heap(az, el, half, seed * 100 + len(taken), aloof=float(np.clip((0.37 - el) * 1.6, 0.05, 0.35)))
    return taken


def scrap(az, el, half, seed, opacity, rough, density):
    """a small cumulus high up, with no level floor: drawn out by the wind, bunched into a tuft, or coming apart"""
    rng = np.random.default_rng(seed + 4242)
    w = half * PXU
    kind = int(rng.integers(0, 3))
    seeds = []
    if kind == 0:                                                  # drawn out, thicker at one end
        tilt = rng.uniform(-0.22, 0.22)
        for i in range(8):
            fx = -1.15 + 2.3 * (i + rng.uniform(0.0, 1.0)) / 8
            r = w * rng.uniform(0.08, 0.20) * (1.0 - 0.30 * abs(fx)) * (1.0 + 0.35 * fx)
            seeds.append((fx * w, tilt * fx * w + rng.normal(0, 0.07 * w), rng.uniform(-0.15, 0.15) * w, r))
    elif kind == 1:                                                # a bunched tuft, knobbed on every side
        for i in range(6):
            seeds.append((rng.normal(0, 0.30 * w), rng.normal(0, 0.17 * w), rng.uniform(-0.2, 0.2) * w, w * rng.uniform(0.13, 0.33)))
    else:                                                          # one remaining head and what trails off it
        side = rng.choice((-1.0, 1.0))
        seeds.append((-side * 0.45 * w, rng.normal(0, 0.06 * w), 0.0, 0.30 * w))
        for i in range(6):
            t = (i + 1) / 6.0
            seeds.append((side * (-0.35 + 1.35 * t) * w, rng.normal(0, 0.13 * w), rng.uniform(-0.15, 0.15) * w,
                          w * (0.17 - 0.11 * t) * rng.uniform(0.7, 1.4)))
        density *= 0.72
        rough *= 1.35
    reach = max(r - y for x, y, z, r in seeds)
    render(az, el, lobes(rng, seeds, (0.55, 0.46), (6, 3)), w * 2, w * 0.62, foot=int(reach + 0.14 * max(w * 0.62, 60) + 6),
           seed=seed, rough=rough, flat_base=False, opacity=opacity, density=density, masses=seeds)


def weather_scatter(seed, wanted, taken_by_middle):
    """cloudlet families where a slow, domain-warped noise says the air is rising; the rest of the sky stays clear"""
    rng = np.random.default_rng(seed)
    grid = rng.random((24, 24, 24)).astype(np.float32)

    def noise(p):
        return float(ndimage.map_coordinates(grid, np.array(p, np.float32).reshape(3, 1), order=3, mode="grid-wrap")[0])

    def weather(az, el):
        p = np.array([np.cos(az) * 2.2, np.sin(az) * 2.2, el * 5.0])
        warp = np.array([noise(p * 1.7 + 3), noise(p * 1.7 + 11), noise(p * 1.7 + 19)]) - 0.5
        return noise(p + warp * 2.4) * 0.7 + noise(p * 2.6 + 7) * 0.3

    spots = [(rng.uniform(0, 2 * np.pi), rng.uniform(0.27, 0.64)) for _ in range(900)]
    spots.sort(key=lambda q: -weather(*q) - rng.uniform(0, 0.12))
    taken = [(a, e, h * 2.6) for a, e, h in taken_by_middle]
    placed = 0
    for az, el in spots:
        if placed >= wanted:
            break
        gap = lambda a, b: np.arctan2(np.sin(a - b), np.cos(a - b))
        if any(np.hypot(gap(az, a), (el - e) * 1.8) < r for a, e, r in taken):
            continue
        if any(abs(gap(az, a)) < half and el < top + 0.05 for a, half, top in TOWERS):
            continue
        strength = weather(az, el)
        taken.append((az, el, rng.uniform(0.17, 0.46)))
        placed += 1
        main = float(np.clip(0.022 + (strength - 0.40) * 0.16, 0.022, 0.072)) * rng.uniform(0.75, 1.35)
        family = int(rng.integers(0, 4))
        for k in range(family + 1):
            sz = main if k == 0 else main * rng.uniform(0.34, 0.74)
            dx = 0.0 if k == 0 else rng.normal(0, main * 1.7)
            dy = 0.0 if k == 0 else rng.normal(0, main * 0.75)
            rng.uniform(0.26, 0.50), rng.integers(5, 10)           # drawn as before, so the places stay where they were
            scrap(az + dx, el + dy, sz, seed * 1000 + len(taken) * 10 + k,
                  opacity=rng.uniform(0.55, 0.95), rough=rng.uniform(1.2, 1.8), density=rng.uniform(0.6, 0.85))


def wisps(az, el, half_az, half_el, slope, seed, strength):
    """high thin cloud.  habit 0: long feathered strands, 1: a soft torn veil, 2: short combed tufts"""
    rng = np.random.default_rng(seed)
    habit = seed % 3
    nx, ny = int(half_az * 2 * PXU), int(half_el * 2 * PXV)
    gx = np.linspace(-1, 1, nx, dtype=np.float32)[None, :]
    gy = np.linspace(-1, 1, ny, dtype=np.float32)[:, None]
    bx = gx * half_az * PXU + 0 * gy
    by = gy * half_el * PXV + 0 * gx

    def noise(sx, sy, ox, oy):
        small = rng.random((int((oy.max() - oy.min()) / sy) + 8, int((ox.max() - ox.min()) / sx) + 8)).astype(np.float32)
        return ndimage.map_coordinates(small, np.array([(oy - oy.min()) / sy + 3, (ox - ox.min()) / sx + 3]), order=3, mode="reflect")

    # warp the plane itself, coarse then fine, and let the strands curl more toward one end
    wx = bx + (noise(220, 150, bx, by) - 0.5) * 90 + (noise(55, 40, bx, by) - 0.5) * 18
    wy = by + (noise(240, 130, bx, by) - 0.5) * 38 + (noise(48, 34, bx, by) - 0.5) * 10
    curl = rng.uniform(-0.00022, 0.00022)
    across = wy - wx * (slope + rng.uniform(-0.24, 0.24)) + curl * wx * wx
    # falling ice hooks the ends of the fibres over, by different amounts along the patch
    across = across + np.clip(noise(210, 90, bx, by) - 0.45, 0, 1) * (np.clip(gx, -1, 1) ** 2) * (half_el * PXV) * 0.9
    grain = rng.uniform(0.70, 1.55)             # coarse combed sheets next to fine ones
    wx, across = wx / grain, across / grain
    fibre = noise(230, 12, wx, across) * 0.40 + noise(105, 6.5, wx, across) * 0.36 + noise(46, 4.2, wx, across) * 0.24
    broad = noise(310, 52, wx, across) * 0.60 + noise(120, 27, wx, across) * 0.40
    body = np.clip((broad - 0.28) / 0.34, 0, 1)
    strands = np.clip((fibre - 0.43) / 0.22, 0, 1)
    breaks = 0.25 + 0.75 * np.clip((noise(85, 15, wx, across) - 0.34) / 0.32, 0, 1)     # no thread runs on unbroken
    if habit == 0:                              # long threads out of a faint sheet
        m = body * (0.34 * np.clip(fibre * 2.0 - 0.5, 0, 1) + 0.66 * strands * breaks)
    elif habit == 1:                            # a thin veil, only faintly combed
        m = body * (0.36 + 0.55 * np.clip((fibre - 0.40) / 0.30, 0, 1)) * 0.72
    else:                                       # separate tufts, each a short brush of fibres
        m = strands * breaks * np.clip((noise(75, 34, wx, across) - 0.38) / 0.26, 0, 1) * 0.82
    # it evaporates unevenly: whole stretches thin to nothing
    m = m * (1.0 - 0.60 * np.clip((noise(150, 62, bx, by) - 0.55) / 0.22, 0, 1))
    wx = wx * grain
    patch = noise(190, 105, wx, wy) * 0.68 + noise(62, 38, wx, wy) * 0.32
    m *= np.clip((patch - 0.32) / 0.30, 0, 1) * (0.55 + 0.85 * noise(34, 22, wx, wy))
    m *= np.clip(1 - (gx ** 2 + gy ** 2), 0, 1) ** 0.6 * strength
    cols = (int(round((az % (2 * np.pi)) * PXU)) - (np.arange(nx) - nx // 2)) % W
    rows = int(round(el * PXV)) + np.arange(ny) - ny // 2
    keep = (rows >= 0) & (rows < H)
    rr, cc = np.ix_(rows[keep], cols)
    thin[rr, cc] = 1 - (1 - thin[rr, cc]) * (1 - np.clip(m[keep], 0, 1))


# ---- south view, after the user's picture (the camera looks at azimuth -1.77; screen right = smaller azimuth,
#      and +x inside a cloud is screen right) ----
tower(-1.82, 0.078, 0.41, 0.345, 3, shape=[(0.20, 0.40, 0.24), (0.34, 0.34, 0.22),
                                           (-0.80, 0.16, 0.15), (-0.56, 0.36, 0.22), (-0.38, 0.40, 0.18), (-0.16, 0.30, 0.24),
                                           (0.06, 0.46, 0.22), (0.24, 0.66, 0.22), (0.34, 0.80, 0.20), (0.46, 0.56, 0.20),
                                           (0.66, 0.34, 0.17), (0.88, 0.24, 0.10), (0.02, 0.16, 0.30), (0.40, 0.18, 0.26),
                                           (-0.44, 0.12, 0.22), (0.72, 0.12, 0.16)])
tower(-1.05, 0.078, 0.125, 0.145, 61)
tower(-1.27, 0.078, 0.095, 0.100, 62)
tower(-2.62, 0.078, 0.15, 0.190, 23)
# ---- north view (azimuth 1.57) and the rest of the compass ----
tower(2.12, 0.078, 0.32, 0.32, 11)
tower(0.58, 0.078, 0.20, 0.18, 19)
tower(3.50, 0.078, 0.28, 0.20, 31)
tower(-0.30, 0.078, 0.18, 0.15, 43)
tower(1.22, 0.078, 0.14, 0.12, 51)
tower(4.30, 0.078, 0.22, 0.17, 53)

# middle-sized heaps stepping down in size away from each great cloud, so big and small belong together
rng = np.random.default_rng(277)
for centre, half in [(-1.82, 0.41), (-1.05, 0.125), (-2.62, 0.15), (2.12, 0.32), (0.58, 0.20), (3.50, 0.28), (-0.30, 0.18)]:
    for side in (-1, 1):
        step_out = half * 0.78
        for k, scale in enumerate((0.095, 0.062)):
            if rng.random() < 0.30:
                continue
            sz = scale * rng.uniform(0.75, 1.3)
            puffs(centre + side * (step_out + sz * rng.uniform(0.2, 0.9)), 0.078 + rng.uniform(-0.012, 0.026), sz,
                  sz * rng.uniform(0.38, 0.62), int(rng.integers(1, 10 ** 6)), count=8, rough=1.2, aloof=0.6)
            step_out += sz * rng.uniform(1.3, 1.9)

# far layer: low, flat, joined banks sinking into the horizon haze
rng = np.random.default_rng(7077)
az = 0.0
while az < 2 * np.pi:
    half = rng.uniform(0.07, 0.17)
    puffs(az, rng.uniform(0.040, 0.075), half, half * rng.uniform(0.30, 0.50), int(az * 1000) + 7000, count=9,
          opacity=rng.uniform(0.7, 0.95), distant=True)
    az += half * rng.uniform(0.7, 1.5)

weather_scatter(41, 17, middle_clouds(88, 11))

# high cirrus: one wind over the whole sky, so neighbouring streaks run the same way
for a, e, ha, he, seed, strength in [(-2.17, 0.55, 0.32, 0.075, 1, 1.0), (-2.45, 0.41, 0.36, 0.070, 2, 0.9), (-1.92, 0.65, 0.34, 0.060, 3, 0.75),
                                     (-1.50, 0.60, 0.30, 0.055, 12, 0.5), (1.35, 0.52, 0.50, 0.090, 6, 0.85), (0.85, 0.35, 0.45, 0.060, 8, 0.6),
                                     (2.75, 0.36, 0.40, 0.060, 7, 0.6), (0.0, 0.62, 0.70, 0.095, 9, 0.6), (3.2, 0.58, 0.70, 0.095, 10, 0.6),
                                     (4.3, 0.37, 0.45, 0.065, 11, 0.6)]:
    wisps(a, e, ha, he, 0.28 * np.cos(a + 1.9), seed, strength)
# broad, barely-there veils so the high layer is not only strokes of one weight
for a, e, ha, he, seed, strength in [(-0.9, 0.50, 0.60, 0.11, 22, 0.34), (2.1, 0.62, 0.75, 0.10, 25, 0.30), (3.9, 0.47, 0.55, 0.09, 28, 0.38)]:
    wisps(a, e, ha, he, 0.28 * np.cos(a + 1.9), seed, strength)

fade = np.clip((EL_MAX - (np.arange(H) / PXV)) / 0.10, 0, 1)[:, None]      # nothing hard at the top edge
cover *= fade
thin *= fade
far *= np.clip(1 - (np.arange(H) / PXV - 0.11) / 0.06, 0, 1)[:, None]
# the far bank has no hard edges: smeared sideways into the haze, denser low down
far = ndimage.gaussian_filter(far, (4.0, 11.0), mode=("nearest", "wrap"))
far *= np.clip(1.15 - (np.arange(H) / PXV - 0.035) / 0.07, 0.35, 1)[:, None]
# carry the light values out past the edges, so filtering does not draw dark fringes round the clouds
near = ndimage.distance_transform_edt(cover < 0.02, return_distances=False, return_indices=True)
lit = lit[:, near[0], near[1]]
haze = haze[near[0], near[1]]
rgba = np.dstack([ndimage.gaussian_filter(lit[0], 0.6), ndimage.gaussian_filter(lit[1], 0.6), ndimage.gaussian_filter(lit[2], 0.6), cover])
Image.fromarray((np.clip(rgba[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).save(OUT)
layers = np.dstack([thin, far, ndimage.gaussian_filter(haze, 2.0)])
Image.fromarray((np.clip(layers[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).resize((W // 2, H // 2), Image.LANCZOS).save(OUT_LAYERS)
rgb = np.dstack([0.5 * lit[0] + 0.5 * lit[2], cover, thin, far])      # preview: sun high on the right

# preview of the south and north views on a plain blue
def srgb(code):
    return np.array([int(code[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


sky = np.array([30, 110, 215], np.float32) / 255
v = rgb[..., 0:1]
body = srgb("7FA4DA") + 0 * v
for colour, a, b in (("C7DAEF", 0.20, 0.45), ("E8F0FA", 0.45, 0.68), ("FFF8E9", 0.68, 0.90)):
    t = np.clip((v - a) / (b - a), 0, 1)
    body = body + (srgb(colour) - body) * (t * t * (3 - 2 * t))
pic = sky + (1 - sky) * rgb[..., 2:3] * 0.85
pic = pic + (srgb("C5DCEB") - pic) * rgb[..., 3:4] * 0.8
pic = pic + (body - pic) * rgb[..., 1:2]
sheet = []
for centre in (-1.77, 1.57):
    cols = (int((centre % (2 * np.pi)) * PXU) - (np.arange(2150) - 1075)) % W
    sheet.append(pic[:int(0.66 * PXV)][::-1][:, cols])
Image.fromarray((np.clip(np.vstack(sheet), 0, 1) * 255).astype(np.uint8)).resize((1600, int(1600 / 2150 * sheet[0].shape[0] * 2))).save("tools/world_review/component_12_sky/cloud_preview.jpg", quality=92)
band = cover[int(0.05 * PXV):int(0.50 * PXV)]
print("cover 3-29 deg: cumulus %.0f%%, with far bank %.0f%%" % (100 * band.mean(), 100 * (1 - (1 - band) * (1 - far[int(0.05 * PXV):int(0.50 * PXV)])).mean()))
print("ok")
