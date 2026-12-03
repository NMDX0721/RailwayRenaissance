"""1:1 Full-Scale (K-0+120 .. K8+200, 8.32 km) Wufeng->Chashan Topography & Engineering Blueprint.

First phase of the 1:1 23 km multi-tile open-world corridor (2 km x 2 km streaming tiles).
Follows exact canon landmarks from prologue_05_inspection.json:
  - K0+000 (s=0)   : Wufeng Village Station (W1) + West Siding + Laochen Depot Shed
  - K0+185 (s=185) : Village Level Crossing & Basin Cottages
  - K2+100 (s=2100): Deficient-Cant Curve (R=300m, Design 80mm / Actual 50mm, 45 km/h)
  - K3+500 (s=3500): Hillside Seepage Gully + Ditch Check-Stones + Rural Crossing
  - K5+200 (s=5200): Joint Defect Zone + Reinforced Concrete Culvert + Landslide Retaining Wall + Gang Hut
  - K6+000 (s=6000): +12 permil Crest Logging Road Unguarded Crossing (Old Chen turnaround)
  - K8+000 (s=8000): Chashan Station (W2, two-story brick + courtyard well + bamboo chair)

Outputs:
  1. Assets/Models/World/Terrain_8km/Wufeng_8km_Alignment.json
  2. tools/world_assets/Wufeng_8km_Topography_Blueprint.png (2400x2360 cartographic + engineering profile)

Run:
  python tools/world_assets/build_wufeng_8km_topography.py
"""
import json
import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / "Assets" / "Models" / "World" / "Terrain_8km"
FONT_PATH = ROOT / "Assets" / "Resources" / "Fonts" / "MiSans-Semibold.ttf"
BLUEPRINT_PATH = ROOT / "tools" / "world_assets" / "Wufeng_8km_Topography_Blueprint.png"
OUT_DIR.mkdir(parents=True, exist_ok=True)

RAIL_DATUM = -1.3612222
Z_ORIGIN = 8.6
RANGE_START = -120.0
SPACING = 1.0  # 1m exact integration across 8.32 km
TILE_SIZE = 2000.0

# Segments: (length_m, k_start, k_end, grade_start_permille, grade_end_permille, design_cant_mm, actual_cant_mm, speed_kph, kind)
SEGMENTS = [
    (520.0,  0.0,         0.0,         0.0,   0.0,  0,  0, 50, "station"),   # -120..400  Wufeng Station + K0+185 crossing
    (60.0,   0.0,        -1.0 / 520.0, 0.0,   5.0,  0, 40, 55, "corridor"),  # 400..460   Spiral + VC in
    (460.0, -1.0 / 520.0,-1.0 / 520.0, 5.0,   5.0, 45, 45, 55, "corridor"),  # 460..920   R=-520 valley sweep left
    (60.0,  -1.0 / 520.0, 0.0,         5.0,   6.0, 45,  0, 60, "corridor"),  # 920..980   Spiral out
    (300.0,  0.0,         0.0,         6.0,   6.0,  0,  0, 60, "corridor"),  # 980..1280  Straight climb
    (60.0,   0.0,         1.0 / 420.0, 6.0,   4.0,  0, 55, 55, "corridor"),  # 1280..1340 Spiral in
    (360.0,  1.0 / 420.0, 1.0 / 420.0, 4.0,   4.0, 55, 55, 55, "corridor"),  # 1340..1700 R=420 right
    (120.0,  1.0 / 420.0, 0.0,         4.0,   7.0, 55,  0, 55, "corridor"),  # 1700..1820 Spiral out -> transition
    (70.0,   0.0,         1.0 / 300.0, 7.0,   7.0,  0, 50, 45, "corridor"),  # 1820..1890 Spiral into K2+100 curve
    (460.0,  1.0 / 300.0, 1.0 / 300.0, 7.0,   7.0, 80, 50, 45, "cant_def"),  # 1890..2350 K2+100 DEFICIENT CANT (design 80 / actual 50 mm!)
    (70.0,   1.0 / 300.0, 0.0,         7.0,  -3.0, 50,  0, 50, "corridor"),  # 2350..2420 Spiral + VC crest
    (280.0,  0.0,         0.0,        -3.0,  -3.0,  0,  0, 60, "corridor"),  # 2420..2700 Descent toward valley shelf
    (60.0,   0.0,        -1.0 / 480.0,-3.0,   4.0,  0, 45, 55, "corridor"),  # 2700..2760 Spiral + VC sag
    (420.0, -1.0 / 480.0,-1.0 / 480.0, 4.0,   4.0, 45, 45, 55, "corridor"),  # 2760..3180 R=-480 bend left
    (60.0,  -1.0 / 480.0, 0.0,         4.0,   3.0, 45,  0, 50, "corridor"),  # 3180..3240 Spiral out
    (660.0,  0.0,         0.0,         3.0,   3.0,  0,  0, 45, "gully"),     # 3240..3900 K3+500 Seepage Gully + Crossing
    (60.0,   0.0,         1.0 / 380.0, 3.0,   8.0,  0, 60, 55, "corridor"),  # 3900..3960 Spiral + VC climb
    (460.0,  1.0 / 380.0, 1.0 / 380.0, 8.0,   8.0, 60, 60, 55, "corridor"),  # 3960..4420 R=380 bend right
    (60.0,   1.0 / 380.0, 0.0,         8.0,   9.0, 60,  0, 55, "corridor"),  # 4420..4480 Spiral out
    (160.0,  0.0,         0.0,         9.0,   9.0,  0,  0, 55, "corridor"),  # 4480..4640 Straight shelf
    (60.0,   0.0,        -1.0 / 460.0, 9.0,   5.0,  0, 50, 50, "corridor"),  # 4640..4700 Spiral left
    (300.0, -1.0 / 460.0,-1.0 / 460.0, 5.0,   5.0, 50, 50, 50, "corridor"),  # 4700..5000 R=-460 bend left
    (60.0,  -1.0 / 460.0, 0.0,         5.0,   4.0, 50,  0, 50, "corridor"),  # 5000..5060 Spiral out
    (380.0,  0.0,         0.0,         4.0,   4.0,  0,  0, 45, "culvert"),   # 5060..5440 K5+200 Joint Defect + Cement Culvert + Landslide Wall
    (80.0,   0.0,         0.0,         4.0,  12.0,  0,  0, 50, "corridor"),  # 5440..5520 VC sag into +12 permil grade
    (420.0,  0.0,         0.0,        12.0,  12.0,  0,  0, 45, "corridor"),  # 5520..5940 +12 permil mountain climb
    (140.0,  0.0,         0.0,        12.0,  -4.0,  0,  0, 40, "crest"),     # 5940..6080 K6+000 Crest VC + Unguarded Logging Crossing
    (120.0,  0.0,         0.0,        -4.0,  -4.0,  0,  0, 55, "corridor"),  # 6080..6200 Gentle crest descent
    (60.0,   0.0,        -1.0 / 420.0,-4.0,   5.0,  0, 55, 55, "corridor"),  # 6200..6260 Spiral + VC sag
    (360.0, -1.0 / 420.0,-1.0 / 420.0, 5.0,   5.0, 55, 55, 55, "corridor"),  # 6260..6620 R=-420 left
    (60.0,  -1.0 / 420.0, 0.0,         5.0,   7.0, 55,  0, 55, "corridor"),  # 6620..6680 Spiral out
    (120.0,  0.0,         0.0,         7.0,   7.0,  0,  0, 55, "corridor"),  # 6680..6800 Approach to final climb bend
    (60.0,   0.0,         1.0 / 360.0, 7.0,   7.0,  0, 65, 50, "corridor"),  # 6800..6860 Spiral right
    (420.0,  1.0 / 360.0, 1.0 / 360.0, 7.0,   7.0, 65, 65, 50, "corridor"),  # 6860..7280 R=360 tea upland bend
    (80.0,   1.0 / 360.0, 0.0,         7.0,   0.0, 65,  0, 50, "corridor"),  # 7280..7360 Spiral + VC level into Chashan
    (840.0,  0.0,         0.0,         0.0,   0.0,  0,  0, 45, "station"),   # 7360..8200 K8+000 Chashan Station shelf (continues East to K15 Songqiao!)
]


def load_font(size: int) -> ImageFont.FreeTypeFont:
    if FONT_PATH.exists():
        return ImageFont.truetype(str(FONT_PATH), size=size)
    return ImageFont.truetype("C:/Windows/Fonts/msyhbd.ttc", size=size)


def build_alignment():
    seg_s0 = []
    seg_y0 = []
    cur_s = RANGE_START
    cur_y = RAIL_DATUM
    for length, k0, k1, g0, g1, dc, ac, spd, kind in SEGMENTS:
        seg_s0.append(cur_s)
        seg_y0.append(cur_y)
        cur_s += length
        cur_y += length * 0.5 * (g0 + g1) * 0.001
    range_end = cur_s
    count = int(round((range_end - RANGE_START) / SPACING)) + 1

    s_arr = np.linspace(RANGE_START, range_end, count)
    pos = np.zeros((count, 3), dtype=np.float64)
    fwd = np.zeros((count, 3), dtype=np.float64)
    curv = np.zeros(count, dtype=np.float64)
    grade_arr = np.zeros(count, dtype=np.float64)
    cant_des = np.zeros(count, dtype=np.float64)
    cant_act = np.zeros(count, dtype=np.float64)
    kinds = []

    def eval_prof(s_val):
        c = max(RANGE_START, min(range_end, s_val))
        idx = 0
        for i in range(len(SEGMENTS)):
            if c >= seg_s0[i]:
                idx = i
        length, k0, k1, g0, g1, dc, ac, spd, kind = SEGMENTS[idx]
        loc = max(0.0, min(length, c - seg_s0[idx]))
        u = loc / length if length > 0 else 0.0
        g = g0 + (g1 - g0) * u
        y = seg_y0[idx] + loc * 0.5 * (g0 + g) * 0.001
        k = k0 + (k1 - k0) * u
        c_act = ac if abs(k) > 1e-6 else 0.0
        c_des = dc if abs(k) > 1e-6 else 0.0
        if kind == "corridor" and (k0 == 0 or k1 == 0):
            # linear cant run-in/run-out across transition spiral
            t_c = u if k0 == 0 else (1.0 - u)
            c_act = ac * t_c
            c_des = dc * t_c
        return y, k, g, c_des, c_act, kind

    x = z = yaw = 0.0
    for i in range(count):
        s = float(s_arr[i])
        y, k, g, cd, ca, kind = eval_prof(s)
        curv[i] = k
        grade_arr[i] = g
        cant_des[i] = cd
        cant_act[i] = ca
        kinds.append(kind)
        fx, fy, fz = math.sin(yaw), g * 0.001, -math.cos(yaw)
        n = math.sqrt(fx * fx + fy * fy + fz * fz)
        pos[i] = (x, y, z)
        fwd[i] = (fx / n, fy / n, fz / n)
        if i + 1 < count:
            step = SPACING
            _, k_mid, _, _, _, _ = eval_prof(s + step * 0.5)
            yaw_mid = yaw + k_mid * step * 0.5
            x += math.sin(yaw_mid) * step
            z -= math.cos(yaw_mid) * step
            yaw += k_mid * step

    # Anchor s=0 at (0, RailDatum, Z_ORIGIN), tangent (0, 0, -1)
    zero_idx = int(round((0.0 - RANGE_START) / SPACING))
    p0 = pos[zero_idx].copy()
    f0 = fwd[zero_idx].copy()
    yaw0 = math.atan2(f0[0], -f0[2])
    c_inv, s_inv = math.cos(-yaw0), math.sin(-yaw0)
    dx = pos[:, 0] - p0[0]
    dz = pos[:, 2] - p0[2]
    pos[:, 0] = dx * c_inv + dz * s_inv
    pos[:, 2] = -dx * s_inv + dz * c_inv + Z_ORIGIN

    fx, fz = fwd[:, 0].copy(), fwd[:, 2].copy()
    fwd[:, 0] = fx * c_inv + fz * s_inv
    fwd[:, 2] = -fx * s_inv + fz * c_inv
    fwd /= np.linalg.norm(fwd, axis=1, keepdims=True)
    right = np.stack([-fwd[:, 2], np.zeros(count), fwd[:, 0]], axis=1)
    right /= np.linalg.norm(right, axis=1, keepdims=True)

    return s_arr, pos, fwd, right, curv, grade_arr, cant_des, cant_act, kinds


def sample_at(s_val, s_arr, pos, fwd, right):
    idx = int(np.clip(round((s_val - RANGE_START) / SPACING), 0, len(s_arr) - 1))
    return pos[idx], fwd[idx], right[idx]


# ------------------------------------------------------------------ Vectorized Geomorphology
def value_noise_2d(x: np.ndarray, z: np.ndarray, seed: int) -> np.ndarray:
    ix = np.floor(x).astype(np.int64)
    iz = np.floor(z).astype(np.int64)
    fx = x - ix
    fz = z - iz
    ux = fx * fx * (3.0 - 2.0 * fx)
    uz = fz * fz * (3.0 - 2.0 * fz)

    def h2(gx, gz):
        n = (gx * 374761393 + gz * 668265263 + seed * 1442695041) & 0xFFFFFFFF
        n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
        return ((n ^ (n >> 16)) & 0xFFFF) / 65535.0

    a = h2(ix, iz)
    b = h2(ix + 1, iz)
    c = h2(ix, iz + 1)
    d = h2(ix + 1, iz + 1)
    return (a * (1.0 - ux) + b * ux) * (1.0 - uz) + (c * (1.0 - ux) + d * ux) * uz


def fbm_2d(x: np.ndarray, z: np.ndarray, octaves: int, seed: int) -> np.ndarray:
    total = np.zeros_like(x, dtype=np.float64)
    amp = 0.55
    norm = 0.0
    freq = 1.0
    for o in range(octaves):
        total += amp * value_noise_2d(x * freq, z * freq, seed + o * 31)
        norm += amp
        freq *= 2.05
        amp *= 0.5
    return total / norm


def ridged_fbm_2d(x: np.ndarray, z: np.ndarray, octaves: int, seed: int) -> np.ndarray:
    total = np.zeros_like(x, dtype=np.float64)
    amp = 0.55
    norm = 0.0
    freq = 1.0
    for o in range(octaves):
        n = value_noise_2d(x * freq, z * freq, seed + o * 47)
        r = 1.0 - np.abs(n * 2.0 - 1.0)
        total += amp * (r * r)
        norm += amp
        freq *= 2.08
        amp *= 0.5
    return total / norm


def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def polyline_nearest(wx: np.ndarray, wz: np.ndarray, pts_x: np.ndarray, pts_z: np.ndarray, s_pts=None, y_pts=None):
    shape = wx.shape
    fx = wx.ravel()
    fz = wz.ravel()
    n_pts = fx.shape[0]
    ax = pts_x[:-1]
    az = pts_z[:-1]
    abx = pts_x[1:] - ax
    abz = pts_z[1:] - az
    ab_len2 = np.maximum(abx * abx + abz * abz, 1e-8)

    out_dist = np.empty(n_pts, dtype=np.float64)
    out_lat = np.empty(n_pts, dtype=np.float64)
    out_s = np.empty(n_pts, dtype=np.float64)
    out_y = np.empty(n_pts, dtype=np.float64)

    chunk = 65536
    for i0 in range(0, n_pts, chunk):
        i1 = min(n_pts, i0 + chunk)
        px = fx[i0:i1, None] - ax[None, :]
        pz = fz[i0:i1, None] - az[None, :]
        t = np.clip((px * abx[None, :] + pz * abz[None, :]) / ab_len2[None, :], 0.0, 1.0)
        cx = px - abx[None, :] * t
        cz = pz - abz[None, :] * t
        d2 = cx * cx + cz * cz
        best = np.argmin(d2, axis=1)
        rows = np.arange(i1 - i0)
        bt = t[rows, best]
        bx = cx[rows, best]
        bz = cz[rows, best]
        dist = np.sqrt(d2[rows, best])
        cross_dot = bx * (-abz[best]) + bz * abx[best]
        sgn = np.where(cross_dot >= 0.0, 1.0, -1.0)
        out_dist[i0:i1] = dist
        out_lat[i0:i1] = dist * sgn
        if s_pts is not None:
            out_s[i0:i1] = s_pts[best] + (s_pts[best + 1] - s_pts[best]) * bt
        if y_pts is not None:
            out_y[i0:i1] = y_pts[best] + (y_pts[best + 1] - y_pts[best]) * bt

    return out_dist.reshape(shape), out_lat.reshape(shape), out_s.reshape(shape), out_y.reshape(shape)


def build_hydrography(s_arr, pos, fwd, right):
    """Build world-space creeks: K5+200 culvert mountain stream + K3+500 seepage gully + lower valley stream."""
    # 1. K5+200 Cement Culvert Creek: runs from Southern mountain spur straight through s=5200 into NW valley
    p_cul, f_cul, r_cul = sample_at(5200.0, s_arr, pos, fwd, right)
    u_c = np.linspace(-650.0, 950.0, 81)
    cul_x = np.zeros_like(u_c)
    cul_z = np.zeros_like(u_c)
    for i, u in enumerate(u_c):
        # u > 0 is +Right (uphill headwaters), u < 0 is -Right (downstream valley)
        bend = 55.0 * math.sin(u * 0.0055) * smoothstep(45.0, 180.0, np.array([abs(u)]))[0]
        p = p_cul + r_cul * u + f_cul * bend
        cul_x[i], cul_z[i] = p[0], p[2]

    # 2. K3+500 Seepage Gully: drains uphill +Right slope into s=3500 ditch
    p_gul, f_gul, r_gul = sample_at(3500.0, s_arr, pos, fwd, right)
    u_g = np.linspace(-180.0, 420.0, 41)
    gul_x = np.zeros_like(u_g)
    gul_z = np.zeros_like(u_g)
    for i, u in enumerate(u_g):
        bend = 22.0 * math.sin(u * 0.012) * smoothstep(30.0, 120.0, np.array([abs(u)]))[0]
        p = p_gul + r_gul * u + f_gul * bend
        gul_x[i], gul_z[i] = p[0], p[2]

    return (cul_x, cul_z, p_cul), (gul_x, gul_z, p_gul)


def synthesize_dem_8km(wx: np.ndarray, wz: np.ndarray, s_arr, pos, fwd, right, hydro):
    (cul_x, cul_z, p_cul), (gul_x, gul_z, p_gul) = hydro
    step_idx = np.arange(0, len(s_arr), 40)
    if step_idx[-1] != len(s_arr) - 1:
        step_idx = np.append(step_idx, len(s_arr) - 1)
    tr_x, tr_z, tr_s, tr_y = pos[step_idx, 0], pos[step_idx, 2], s_arr[step_idx], pos[step_idx, 1]

    dist_tr, lat_tr, proj_s, rail_y = polyline_nearest(wx, wz, tr_x, tr_z, tr_s, tr_y)
    dist_cul, _, _, _ = polyline_nearest(wx, wz, cul_x, cul_z)
    dist_gul, _, _, _ = polyline_nearest(wx, wz, gul_x, gul_z)

    # Landmark anchors in World XZ
    p0, _, _ = sample_at(0.0, s_arr, pos, fwd, right)
    p2100, _, r2100 = sample_at(2100.0, s_arr, pos, fwd, right)
    p_spur = p2100 + r2100 * 520.0  # Mountain spur set back on +Right uphill of K2+100 bench-cut
    p6000, _, r6000 = sample_at(6000.0, s_arr, pos, fwd, right)
    p8000, _, r8000 = sample_at(8000.0, s_arr, pos, fwd, right)

    # 1. Zhe-Dong mountain skeleton (purely continuous World XZ — zero Voronoi seams!)
    n_macro = fbm_2d(wx * 0.00085 + 3.1, wz * 0.00085 + 7.4, 4, 101)
    n_ridge = ridged_fbm_2d(wx * 0.00125 + 1.7, wz * 0.00125 + 5.9, 4, 202)
    n_detail = fbm_2d(wx * 0.008 + 9.3, wz * 0.008 + 2.2, 3, 303)

    # General gradual upland slope rising roughly toward NE/E along the 8 km line
    baseline = 2.0 + 10.0 * smoothstep(-400.0, 2400.0, wx) + 12.0 * smoothstep(-400.0, -3400.0, wz)
    nat_h = baseline * 0.45 + 30.0 * (n_macro ** 1.25) + 34.0 * (n_ridge ** 1.55) + (n_detail - 0.5) * 4.0

    # Major Named Massifs
    # A. 雾峰后山 (East of Wufeng Station) & 西屏岭 (West Foothills)
    wuf_east = 46.0 * np.exp(-(((wx - 420.0) / 420.0) ** 2 + ((wz - 40.0) / 440.0) ** 2)) * (0.7 + 0.4 * n_ridge)
    west_range = 48.0 * smoothstep(-320.0, -1150.0, wx) * (0.65 + 0.55 * n_ridge)

    # B. K2+100 盘山岭：+Right 上坡山咀半填半挖 + -Right 侧开阔河谷（消除双侧陡崖深槽）
    d_spur = np.sqrt(((wx - p_spur[0]) / 520.0) ** 2 + ((wz - p_spur[2]) / 520.0) ** 2)
    spur_peak = 58.0 * np.exp(-(d_spur ** 1.7)) * (0.78 + 0.36 * n_macro)
    k2_valley_open = -20.0 * smoothstep(12.0, 110.0, -lat_tr) * (1.0 - smoothstep(140.0, 520.0, np.abs(proj_s - 2100.0)))

    # C. 六公里垭口两侧舒缓山脊 (K6+000 Ridge Pass)
    along_6k = (wx - p6000[0]) * (-r6000[2]) + (wz - p6000[2]) * r6000[0]
    across_6k = np.abs((wx - p6000[0]) * r6000[0] + (wz - p6000[2]) * r6000[2])
    pass_ridges = 34.0 * np.exp(-(along_6k / 420.0) ** 2) * smoothstep(38.0, 360.0, across_6k) * (0.75 + 0.4 * n_ridge)

    # D. 茶山高地主峰 (South-East of K8+000 Chashan Station)
    d_cs_pk = np.sqrt(((wx - (p8000[0] + r8000[0] * 480.0)) / 520.0) ** 2 + ((wz - (p8000[2] + r8000[2] * 480.0)) / 520.0) ** 2)
    chashan_pk = 66.0 * np.exp(-(d_cs_pk ** 1.8)) * (0.8 + 0.32 * n_macro)

    # E. Outer distant horizon backdrop (> 480 m from track)
    outer_mt = 48.0 * smoothstep(480.0, 1300.0, dist_tr) * (0.6 + 0.55 * n_ridge)

    nat_h = nat_h + wuf_east + west_range + spur_peak + k2_valley_open + pass_ridges + chashan_pk + outer_mt

    # Basin Pocket at Wufeng (K0) and Upland Shelf at Chashan (K8)
    d_wuf = np.sqrt(((wx + 20.0) / 220.0) ** 2 + ((wz + 60.0) / 280.0) ** 2)
    b_wuf = np.exp(-(d_wuf ** 2))
    nat_h = nat_h * (1.0 - 0.80 * b_wuf) + (RAIL_DATUM - 1.0 + (n_detail - 0.5) * 1.6) * (0.80 * b_wuf)

    d_cs = np.sqrt(((wx - p8000[0]) / 260.0) ** 2 + ((wz - p8000[2]) / 220.0) ** 2)
    b_cs = np.exp(-(d_cs ** 2))
    nat_h = nat_h * (1.0 - 0.70 * b_cs) + (float(p8000[1]) - 0.8 + (n_detail - 0.5) * 2.0) * (0.70 * b_cs)

    # Carve K5+200 Culvert Creek Ravine (natural creek bed passing BELOW track culvert!)
    cul_bed_target = float(p_cul[1]) - 4.2 + 0.014 * ((wx - p_cul[0]) * (cul_x[-1] - cul_x[0]) / 1600.0 + (wz - p_cul[2]) * (cul_z[-1] - cul_z[0]) / 1600.0)
    cul_valley = 1.0 - smoothstep(10.0, 75.0, dist_cul)
    cul_bed = 1.0 - smoothstep(4.0, 11.0, dist_cul)
    nat_h = nat_h * (1.0 - 0.85 * cul_valley) + (cul_bed_target + 8.5 * smoothstep(8.0, 65.0, dist_cul)) * (0.85 * cul_valley)
    nat_h = nat_h * (1.0 - cul_bed) + (cul_bed_target + (n_detail - 0.5) * 0.4) * cul_bed

    # Carve K3+500 Hillside Seepage Gully (shallow erosion draw descending toward crossing)
    gul_mask = 1.0 - smoothstep(6.0, 42.0, dist_gul)
    nat_h = nat_h - 6.5 * gul_mask

    raw_natural = nat_h.copy()

    # 2. Railway Subgrade Carving (with explicit K5+200 Culvert stream dip + wide shoulder blend)
    eng_h = nat_h.copy()
    subgrade_y = rail_y - 0.65
    culvert_cut = 1.0 - smoothstep(2.2, 5.5, np.abs(proj_s - 5200.0))
    shoulder_blend = (1.0 - smoothstep(5.5, 48.0, np.abs(lat_tr))) * (1.0 - smoothstep(65.0, 140.0, dist_tr)) * (1.0 - culvert_cut)
    eng_h = eng_h * (1.0 - shoulder_blend) + subgrade_y * shoulder_blend

    # Ensure Wufeng yard & siding flat pocket (-80..220) + Chashan yard pocket (7900..8120)
    wuf_yard = (1.0 - smoothstep(20.0, 42.0, np.abs(lat_tr))) * smoothstep(-90.0, -50.0, proj_s) * (1.0 - smoothstep(190.0, 230.0, proj_s))
    eng_h = eng_h * (1.0 - wuf_yard * 0.9) + (RAIL_DATUM - 0.56) * (wuf_yard * 0.9)

    cs_yard = (1.0 - smoothstep(12.0, 26.0, np.abs(lat_tr))) * smoothstep(7910.0, 7945.0, proj_s) * (1.0 - smoothstep(8055.0, 8095.0, proj_s))
    eng_h = eng_h * (1.0 - cs_yard * 0.85) + (float(p8000[1]) - 0.56) * (cs_yard * 0.85)

    # Smooth 32-deg (1:1.6) engineering batter cut envelope off-culvert (eliminates vertical stepped cliffs!)
    near_corridor = (dist_tr <= 85.0) & (np.abs(proj_s - 5200.0) > 2.4)
    cut_envelope = subgrade_y + np.maximum(0.0, np.abs(lat_tr) - 5.2) * 0.62
    eng_h = np.where(near_corridor, np.minimum(eng_h, cut_envelope), eng_h)

    # At K5+200 culvert opening (|s-5200|<=2.35, |lat|<=6.0): keep creek trough below culvert floor matching 5m culvert width!
    cul_floor_mask = (np.abs(proj_s - 5200.0) <= 2.35) & (np.abs(lat_tr) <= 6.2)
    eng_h = np.where(cul_floor_mask, np.minimum(eng_h, rail_y - 3.90), eng_h)

    return raw_natural, eng_h, dist_tr, lat_tr, proj_s, dist_cul, dist_gul


def hillshade(dem: np.ndarray, cell_m: float, azimuth_deg: float = 315.0, altitude_deg: float = 42.0) -> np.ndarray:
    dz, dx = np.gradient(dem, cell_m, cell_m)
    slope = np.arctan(np.sqrt(dx * dx + dz * dz))
    aspect = np.arctan2(-dx, dz)
    az = math.radians(azimuth_deg)
    alt = math.radians(altitude_deg)
    shaded = np.sin(alt) * np.cos(slope) + np.cos(alt) * np.sin(slope) * np.cos(az - aspect)
    return np.clip(0.55 + 0.55 * shaded, 0.25, 1.15)


def hypsometric_rgb(elev: np.ndarray) -> np.ndarray:
    stops = np.array([-8.0, 5.0, 22.0, 48.0, 82.0, 120.0, 165.0, 220.0])
    cols = np.array([
        [56, 94, 66],
        [84, 122, 74],
        [114, 138, 78],
        [146, 152, 92],
        [172, 156, 114],
        [168, 154, 138],
        [188, 180, 172],
        [218, 214, 208],
    ], dtype=np.float64)
    flat = elev.ravel()
    rgb = np.empty((flat.shape[0], 3), dtype=np.float64)
    for c in range(3):
        rgb[:, c] = np.interp(flat, stops, cols[:, c])
    return rgb.reshape(elev.shape + (3,))


def compute_active_tiles(pos: np.ndarray):
    """Find 2 km x 2 km world tiles within 850 m of the 8.32 km corridor."""
    # Snap tile grid so (0, 0) is a corner/aligned at 2000m steps: [-2000..0], [0..2000], ...
    min_tx = int(math.floor((pos[:, 0].min() - 750.0) / TILE_SIZE))
    max_tx = int(math.floor((pos[:, 0].max() + 750.0) / TILE_SIZE))
    min_tz = int(math.floor((pos[:, 2].min() - 750.0) / TILE_SIZE))
    max_tz = int(math.floor((pos[:, 2].max() + 750.0) / TILE_SIZE))

    pts_xz = pos[::25, [0, 2]]
    active = []
    for tx in range(min_tx, max_tx + 1):
        for tz in range(min_tz, max_tz + 1):
            x0, x1 = tx * TILE_SIZE, (tx + 1) * TILE_SIZE
            z0, z1 = tz * TILE_SIZE, (tz + 1) * TILE_SIZE
            dx = np.maximum(0.0, np.maximum(x0 - pts_xz[:, 0], pts_xz[:, 0] - x1))
            dz = np.maximum(0.0, np.maximum(z0 - pts_xz[:, 1], pts_xz[:, 1] - z1))
            if float(np.sqrt(dx * dx + dz * dz).min()) <= 780.0:
                active.append({"tx": tx, "tz": tz, "originX": x0, "originZ": z0, "size": TILE_SIZE})
    return active, (min_tx * TILE_SIZE, (max_tx + 1) * TILE_SIZE, min_tz * TILE_SIZE, (max_tz + 1) * TILE_SIZE)


def render_blueprint(dem, raw_dem, dist_cul, dist_gul, ox, oz, span_x, span_z, active_tiles, s_arr, pos, fwd, right, curv, grade_arr, cant_des, cant_act, hydro):
    map_w, map_h = 2400, 1840
    prof_h = 540
    total_h = map_h + prof_h

    # Uniform scale so map preserves 1:1 true geometric aspect ratio (zero distortion!)
    # Fit [ox..ox+span_x, oz..oz+span_z] cleanly inside map_w x (map_h - 100)
    avail_w = map_w - 60.0
    avail_h = map_h - 140.0
    scale = min(avail_w / span_x, avail_h / span_z)
    draw_w = span_x * scale
    draw_h = span_z * scale
    x_off = (map_w - draw_w) * 0.5
    y_off = 100.0 + (avail_h - draw_h) * 0.5

    cell_m = span_x / dem.shape[1]
    hs = hillshade(dem, cell_m)
    rgb = hypsometric_rgb(dem) * hs[..., None]

    # Culvert creek & seepage gully water shading
    creek_m = dist_cul < 9.0
    gully_m = dist_gul < 6.0
    rgb[gully_m] = rgb[gully_m] * 0.55 + np.array([62, 132, 168]) * 0.45
    rgb[creek_m] = np.array([48, 148, 198]) * (0.85 + 0.15 * hs[creek_m, None])

    # 10m minor & 50m major contour lines
    c10 = np.floor(dem / 10.0)
    c50 = np.floor(dem / 50.0)
    e10 = (np.abs(np.diff(c10, axis=0, prepend=c10[:1, :])) > 0) | (np.abs(np.diff(c10, axis=1, prepend=c10[:, :1])) > 0)
    e50 = (np.abs(np.diff(c50, axis=0, prepend=c50[:1, :])) > 0) | (np.abs(np.diff(c50, axis=1, prepend=c50[:, :1])) > 0)
    rgb[e10] = rgb[e10] * 0.80 + np.array([38, 32, 24]) * 0.20
    rgb[e50] = rgb[e50] * 0.45 + np.array([24, 18, 12]) * 0.55

    map_raster = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8)).resize((int(round(draw_w)), int(round(draw_h))), Image.BILINEAR)
    canvas = Image.new("RGB", (map_w, total_h), (18, 22, 27))
    canvas.paste(map_raster, (int(round(x_off)), int(round(y_off))))
    draw = ImageDraw.Draw(canvas)

    def w2px(wx, wz):
        return (x_off + (wx - ox) * scale, y_off + (wz - oz) * scale)

    # 2 km x 2 km Streaming Tile Grid Overlay
    f_tile = load_font(15)
    for t in active_tiles:
        p_tl = w2px(t["originX"], t["originZ"])
        p_br = w2px(t["originX"] + TILE_SIZE, t["originZ"] + TILE_SIZE)
        draw.rectangle([p_tl[0], p_tl[1], p_br[0], p_br[1]], outline=(95, 165, 195), width=2)
        draw.text((p_tl[0] + 10, p_br[1] - 24), f"Tile ({t['tx']}, {t['tz']}) 2km", font=f_tile, fill=(135, 195, 220))

    # Village/logging crossings at K0+185, K3+500, K6+000
    for cs, half_w in [(185.0, 90.0), (3500.0, 110.0), (6000.0, 120.0)]:
        p, _, r = sample_at(cs, s_arr, pos, fwd, right)
        a, b = p - r * half_w, p + r * half_w
        draw.line([w2px(a[0], a[2]), w2px(b[0], b[2])], fill=(155, 146, 130), width=5)

    # Wufeng & Chashan Sidings
    sid_pts = [w2px(*(sample_at(s, s_arr, pos, fwd, right)[0] + sample_at(s, s_arr, pos, fwd, right)[2] * (-5.2))[0:3:2]) for s in np.linspace(-65.0, 145.0, 22)]
    draw.line(sid_pts, fill=(245, 224, 120), width=4)
    cs_sid = [w2px(*(sample_at(s, s_arr, pos, fwd, right)[0] + sample_at(s, s_arr, pos, fwd, right)[2] * (-5.0))[0:3:2]) for s in np.linspace(7920.0, 8100.0, 18)]
    draw.line(cs_sid, fill=(245, 224, 120), width=4)

    # Mainline alignment colored by civil/track regime
    def draw_span(s0, s1, col, w):
        pts = [w2px(sample_at(s, s_arr, pos, fwd, right)[0][0], sample_at(s, s_arr, pos, fwd, right)[0][2]) for s in np.linspace(s0, s1, max(4, int((s1 - s0) / 15)))]
        draw.line(pts, fill=col, width=w)

    draw_span(-120.0, 400.0, (245, 250, 255), 6)      # Wufeng station yard
    draw_span(400.0, 1890.0, (255, 196, 82), 5)       # Foothill climb & cuts
    draw_span(1890.0, 2350.0, (242, 78, 68), 8)       # K2+100 Deficient cant curve!
    draw_span(2350.0, 3900.0, (255, 196, 82), 5)      # K3+500 gully crossing
    draw_span(3900.0, 5060.0, (255, 175, 72), 5)      # Retaining wall shelves
    draw_span(5060.0, 5440.0, (82, 212, 255), 7)      # K5+200 Cement Culvert & Landslide Wall
    draw_span(5440.0, 7360.0, (255, 165, 68), 6)      # +12 permil mountain climb + K6+000 crest
    draw_span(7360.0, 8200.0, (245, 250, 255), 6)     # K8+000 Chashan Station shelf

    # Station platform blue rectangles
    for ss, slen in [(0.0, 120.0), (8000.0, 90.0)]:
        p, f, r = sample_at(ss, s_arr, pos, fwd, right)
        a = p + r * 6.0 + f * (slen * 0.5)
        b = p + r * 6.0 - f * (slen * 0.5)
        draw.line([w2px(a[0], a[2]), w2px(b[0], b[2])], fill=(78, 168, 250), width=10)

    # Kilometer posts K0..K8
    f_lbl = load_font(21)
    f_sub = load_font(18)
    f_title = load_font(34)

    def halo_text(xy, text, font, fill=(250, 252, 255), halo=(14, 18, 22), anchor="lm"):
        for dx, dy in [(-2, 0), (2, 0), (0, -2), (0, 2), (-1, -1), (1, 1)]:
            draw.text((xy[0] + dx, xy[1] + dy), text, font=font, fill=halo, anchor=anchor)
        draw.text(xy, text, font=font, fill=fill, anchor=anchor)

    for km in range(0, 9):
        p, _, _ = sample_at(km * 1000.0, s_arr, pos, fwd, right)
        px, py = w2px(p[0], p[2])
        draw.ellipse([px - 6, py - 6, px + 6, py + 6], fill=(255, 240, 125), outline=(20, 20, 20), width=2)
        if km not in (0, 2, 5, 6, 8):
            halo_text((px + 12, py - 14), f"K{km}", f_sub, (240, 240, 210), anchor="lm")

    # Canon landmark labels (manually spaced for zero overlap)
    def lpt(s_m, lat_m=0.0):
        p, _, r = sample_at(s_m, s_arr, pos, fwd, right)
        q = p + r * lat_m
        return w2px(q[0], q[2])

    halo_text(lpt(0.0, 45.0), "雾1 雾峰村站 K0+000", f_lbl, (195, 232, 255))
    halo_text(lpt(185.0, -55.0), "西侧会让线/老陈车棚 & K0+185村道口", f_sub, (255, 232, 150), anchor="rm")
    halo_text(lpt(2100.0, 65.0), "K2+100 弯道欠超高段 (R300·设80/实50mm·限速45)", f_lbl, (255, 145, 132), anchor="lm")
    k35_px = lpt(3500.0, -55.0)
    halo_text((k35_px[0] - 12, k35_px[1] - 22), "K3+500 冲沟渗水坡 + 村道道口 (三石压沟)", f_lbl, (255, 222, 138), anchor="rb")
    k52_px = lpt(5200.0, 45.0)
    halo_text((k52_px[0], k52_px[1] + 34), "K5+200 接头病害 + 水泥涵洞 + 滑坡挡墙/道班房", f_lbl, (145, 228, 255), anchor="lt")
    k60_px = lpt(6000.0, -45.0)
    halo_text((k60_px[0], k60_px[1] - 42), "K6+000 +12‰浅坡顶无守道口 (老陈巡线折返点)", f_lbl, (255, 205, 120), anchor="mb")
    k80_px = lpt(8000.0, -35.0)
    halo_text((k80_px[0], k80_px[1] - 24), "雾2 茶山站 K8+000 (两层砖房+古井竹椅)", f_lbl, (195, 232, 255), anchor="rb")
    halo_text(lpt(8140.0, 125.0), "Phase 2 → K15+000 雾3 松桥(五孔桥/废弃会让站) → K23 矿区", f_sub, (185, 235, 255), anchor="rt")
    halo_text(lpt(-110.0, 0.0), "↓ 往县城主线接驳方向", f_sub, (185, 235, 255), anchor="mt")

    # Header Banner & Scale Bar
    draw.rectangle([0, 0, map_w, 92], fill=(15, 19, 24))
    draw.text((30, 28), "雾峰线 Phase 1 (K0→K8 真实 1:1 · 8.32 km) 分块地形与铁路全细节工程蓝图", font=f_title, fill=(248, 250, 252), anchor="lm")
    draw.text((30, 68), f"2km×2km 流式网格（激活 {len(active_tiles)} 块）· 正典地标：K0雾1雾峰→K2+100欠超高弯→K3+500冲沟道口→K5+200水泥涵洞→K6+000坡顶便道→K8雾2茶山", font=f_sub, fill=(176, 196, 216), anchor="lm")

    sb_len = 500.0 * scale
    draw.rectangle([28, map_h - 86, 460, map_h - 22], fill=(16, 20, 26))
    draw.line([(48, map_h - 46), (48 + sb_len, map_h - 46)], fill=(245, 245, 245), width=5)
    draw.text((48, map_h - 68), "0 m", font=f_sub, fill=(230, 235, 240))
    draw.text((48 + sb_len, map_h - 68), "500 m", font=f_sub, fill=(230, 235, 240))
    draw.text((310, map_h - 58), "N ↑ (-Z)", font=f_lbl, fill=(255, 220, 130))

    # ---------------- Bottom Panel: 3-Track Engineering Profile (Elevation + Cant/Curve + Grade/Facilities) ----------------
    py0 = map_h
    draw.rectangle([0, py0, map_w, total_h], fill=(20, 24, 30))
    draw.line([(0, py0), (map_w, py0)], fill=(120, 140, 160), width=3)

    px_l, px_r = 105, map_w - 45
    def sx(s_v):
        return px_l + (s_v - RANGE_START) / (s_arr[-1] - RANGE_START) * (px_r - px_l)

    # Track 1: Longitudinal Elevation (py0+35 .. py0+255)
    y1_top, y1_bot = py0 + 36, py0 + 250
    min_e, max_e = -5.0, 95.0
    def ey(e_v):
        c = max(min_e, min(max_e, e_v))
        return y1_bot - (c - min_e) / (max_e - min_e) * (y1_bot - y1_top)

    draw.text((px_l, py0 + 18), "1. 纵断面与竖曲线 (Rail / Natural / Engineered Subgrade)", font=load_font(18), fill=(235, 240, 246), anchor="lm")
    for ev in (0, 25, 50, 75):
        gy = ey(ev)
        draw.line([(px_l, gy), (px_r, gy)], fill=(45, 52, 62), width=1)
        draw.text((px_l - 8, gy), f"{ev:+d}m", font=load_font(15), fill=(155, 168, 182), anchor="rm")

    ss_p = np.linspace(RANGE_START, s_arr[-1], 600)
    pts_r, pts_n, pts_e = [], [], []
    nh, nw = dem.shape
    for s_v in ss_p:
        p, _, _ = sample_at(s_v, s_arr, pos, fwd, right)
        ix = int(np.clip((p[0] - ox) / span_x * (nw - 1), 0, nw - 1))
        iz = int(np.clip((p[2] - oz) / span_z * (nh - 1), 0, nh - 1))
        pts_r.append((sx(s_v), ey(p[1])))
        pts_n.append((sx(s_v), ey(float(raw_dem[iz, ix]))))
        # Exact engineered centerline subgrade (creek passes inside cement box culvert beneath embankment at K5+200)
        sub_y = p[1] - 0.62
        if abs(s_v - 5200.0) < 12.0:
            sub_y = p[1] - 4.2 * (1.0 - abs(s_v - 5200.0) / 12.0)
        pts_e.append((sx(s_v), ey(sub_y)))
    draw.line(pts_n, fill=(108, 178, 108), width=2)
    draw.line(pts_e, fill=(235, 172, 82), width=2)
    draw.line(pts_r, fill=(255, 255, 255), width=3)

    # Track 2: Curvature & Cant Deficiency Strip (py0+275 .. py0+385)
    y2_top, y2_bot = py0 + 278, py0 + 382
    y2_mid = 0.5 * (y2_top + y2_bot)
    draw.text((px_l, py0 + 264), "2. 平面曲率与外轨超高 (实线: 实际超高 mm · 红段: K2+100 欠超高 50/80mm)", font=load_font(17), fill=(235, 240, 246), anchor="lm")
    draw.line([(px_l, y2_mid), (px_r, y2_mid)], fill=(58, 66, 78), width=1)
    pts_c, pts_cd = [], []
    for i in range(0, len(s_arr), 12):
        sgn = 1.0 if curv[i] >= 0 else -1.0
        yc = y2_mid - sgn * (cant_act[i] / 90.0) * 44.0
        yd = y2_mid - sgn * (cant_des[i] / 90.0) * 44.0
        pts_c.append((sx(s_arr[i]), yc))
        pts_cd.append((sx(s_arr[i]), yd))
    draw.line(pts_cd, fill=(235, 92, 82), width=2)
    draw.line(pts_c, fill=(92, 205, 255), width=3)

    # Track 3: Grade & Wayside Facilities Timeline (py0+405 .. total_h-45)
    y3_top, y3_bot = py0 + 412, total_h - 45
    draw.text((px_l, py0 + 398), "3. 坡度与工务标志部署 (鸣笛标/坡度标/限速标/涵洞/挡墙/轨料架/道班房)", font=load_font(17), fill=(235, 240, 246), anchor="lm")
    draw.rectangle([px_l, y3_top, px_r, y3_bot], fill=(28, 34, 42), outline=(65, 76, 88), width=1)
    for km in range(0, 9):
        gx = sx(km * 1000.0)
        draw.line([(gx, y1_top), (gx, y3_bot)], fill=(46, 54, 66), width=1)
        draw.text((gx, y3_bot + 16), f"K{km}+000", font=load_font(16), fill=(195, 208, 222), anchor="mt")

    marks = [
        (0,    "雾1雾峰", (120, 205, 255), 0),
        (185,  "道口",    (235, 235, 235), 1),
        (1890, "限45",    (255, 130, 120), 0),
        (2100, "欠超高",  (255, 110, 100), 1),
        (3250, "鸣",      (255, 220, 120), 0),
        (3500, "冲沟道口",(255, 205, 120), 1),
        (3750, "鸣",      (255, 220, 120), 0),
        (5120, "挡墙",    (220, 185, 135), 0),
        (5220, "涵洞/房", (105, 220, 255), 1),
        (5750, "鸣",      (255, 220, 120), 0),
        (6000, "+12坡顶道口",(255, 185, 100), 1),
        (6250, "鸣",      (255, 220, 120), 0),
        (8000, "雾2茶山", (120, 205, 255), 0),
    ]
    for ms, mlbl, mc, row in marks:
        gx = sx(ms)
        draw.line([(gx, y3_top), (gx, y3_bot)], fill=mc, width=2)
        ty = y3_top + (y3_bot - y3_top) * (0.28 if row == 0 else 0.72)
        draw.text((gx, ty), mlbl, font=load_font(14), fill=mc, anchor="mm")

    canvas.save(BLUEPRINT_PATH)


def main():
    s_arr, pos, fwd, right, curv, grade_arr, cant_des, cant_act, kinds = build_alignment()
    active_tiles, (ox, max_x, oz, max_z) = compute_active_tiles(pos)
    span_x = max_x - ox
    span_z = max_z - oz
    hydro = build_hydrography(s_arr, pos, fwd, right)

    # Preview raster at ~8m per pixel across the full multi-tile domain (fast & accurate for blueprint + clearance audit)
    nx = int(round(span_x / 8.0)) + 1
    nz = int(round(span_z / 8.0)) + 1
    xs = np.linspace(ox, max_x, nx)
    zs = np.linspace(oz, max_z, nz)
    wx, wz = np.meshgrid(xs, zs)

    raw_dem, dem, dist_tr, lat_tr, proj_s, dist_cul, dist_gul = synthesize_dem_8km(wx, wz, s_arr, pos, fwd, right, hydro)

    render_blueprint(dem, raw_dem, dist_cul, dist_gul, ox, oz, span_x, span_z, active_tiles, s_arr, pos, fwd, right, curv, grade_arr, cant_des, cant_act, hydro)

    # Export 10 seamless 2 km x 2 km Unity Terrain tiles (513x513 uint16 RAW + 256x256 RGBA Splat)
    base_y = -20.0
    height_scale = 240.0
    tile_h_res = 513
    tile_s_res = 256
    cell_tile_m = TILE_SIZE / (tile_h_res - 1)
    min_tile_clear = 999.0
    max_slope_deg = 0.0
    halo = 32  # ~125m halo per tile so neighbor slope relaxation matches 100% across tile seams

    def relax_max_slope(h_grid: np.ndarray, cell_m: float, lock_mask: np.ndarray, max_tan: float = 0.66, iters: int = 30) -> np.ndarray:
        """Diffuse cells exceeding tan(33.5 deg)=0.66 using 4-neighbor excess step while preserving track subgrade."""
        out = h_grid.copy()
        for _ in range(iters):
            padded = np.pad(out, 1, mode="edge")
            avg4 = 0.25 * (padded[:-2, 1:-1] + padded[2:, 1:-1] + padded[1:-1, :-2] + padded[1:-1, 2:])
            dz = (padded[2:, 1:-1] - padded[:-2, 1:-1]) / (2.0 * cell_m)
            dx = (padded[1:-1, 2:] - padded[1:-1, :-2]) / (2.0 * cell_m)
            tan_g = np.sqrt(dx * dx + dz * dz)
            w = np.clip((tan_g - max_tan) / np.maximum(tan_g, 1e-4), 0.0, 0.72)
            w = np.where(lock_mask, 0.0, w)
            out = out * (1.0 - w) + avg4 * w
        return out

    for t in active_tiles:
        tx, tz = t["tx"], t["tz"]
        x0, z0 = t["originX"], t["originZ"]
        txs = np.linspace(x0 - halo * cell_tile_m, x0 + TILE_SIZE + halo * cell_tile_m, tile_h_res + 2 * halo)
        tzs = np.linspace(z0 - halo * cell_tile_m, z0 + TILE_SIZE + halo * cell_tile_m, tile_h_res + 2 * halo)
        twx, twz = np.meshgrid(txs, tzs)  # [iz, ix] matching Unity SetHeights
        _, h_dem, h_dtr, h_ltr, h_ps, h_dcul, h_dgul = synthesize_dem_8km(twx, twz, s_arr, pos, fwd, right, hydro)

        lock = (np.abs(h_ltr) <= 4.8) & (h_dtr <= 5.4)
        cul_lock = (np.abs(h_ps - 5200.0) <= 3.0) & (np.abs(h_ltr) <= 6.5)
        h_dem = relax_max_slope(h_dem, cell_tile_m, lock | cul_lock, max_tan=0.66, iters=30)

        sli = slice(halo, halo + tile_h_res)
        t_dem = h_dem[sli, sli]
        t_ltr = h_ltr[sli, sli]
        t_ps = h_ps[sli, sli]
        t_dcul = h_dcul[sli, sli]
        t_dgul = h_dgul[sli, sli]

        norm_h = np.clip((t_dem - base_y) / height_scale, 0.0, 1.0)
        np.round(norm_h * 65535.0).astype("<u2").tofile(OUT_DIR / f"Tile_{tx}_{tz}_DEM.raw")

        # 4-layer splatmap [R=Grass, G=TeaLoam, B=Rock, A=Gravel/Creek]
        # Compute gradient on the halo-padded DEM before slicing so tile borders have identical slope/splat weights!
        dz_full, dx_full = np.gradient(h_dem, cell_tile_m, cell_tile_m)
        dz_h, dx_h = dz_full[sli, sli], dx_full[sli, sli]
        slope_deg = np.rad2deg(np.arctan(np.sqrt(dx_h * dx_h + dz_h * dz_h)))
        non_cul = np.abs(t_ps - 5200.0) > 8.0
        max_slope_deg = max(max_slope_deg, float(slope_deg[non_cul].max()))
        w_rock = np.clip(smoothstep(20.0, 31.0, slope_deg), 0.0, 1.0)
        w_gravel = np.clip(
            np.maximum(1.0 - smoothstep(3.2, 6.0, np.abs(t_ltr)), np.maximum(1.0 - smoothstep(4.5, 11.5, t_dcul), 1.0 - smoothstep(3.0, 7.5, t_dgul))) * (1.0 - 0.65 * w_rock),
            0.0,
            1.0,
        )
        w_tea = np.clip(smoothstep(7.0, 17.0, slope_deg) * (1.0 - w_rock) * (1.0 - w_gravel), 0.0, 1.0)
        w_grass = np.maximum(0.05, 1.0 - np.clip(w_rock + w_gravel + w_tea, 0.0, 0.95))
        w_sum = w_grass + w_tea + w_rock + w_gravel
        splat_rgba = np.clip(np.stack([w_grass / w_sum, w_tea / w_sum, w_rock / w_sum, w_gravel / w_sum], axis=-1) * 255.0, 0, 255).astype(np.uint8)
        # CRITICAL: Resize each channel in "L" mode independently! Resizing "RGBA" directly in Pillow
        # premultiplies by A=0 and zeroes RGB across all hillside grass/forest pixels!
        ch_imgs = [Image.fromarray(splat_rgba[:, :, c], mode="L").resize((tile_s_res, tile_s_res), Image.BILINEAR) for c in range(4)]
        splat_out = np.stack([np.asarray(im, dtype=np.uint8) for im in ch_imgs], axis=-1)
        assert int(splat_out.sum(axis=-1).min()) >= 245, f"Invalid zeroed splat sum on Tile_{tx}_{tz}"
        Image.fromarray(splat_out, mode="RGBA").save(OUT_DIR / f"Tile_{tx}_{tz}_Splat.png")

        # Verify subgrade clearance inside this tile
        for s_chk in np.arange(-80.0, 8160.0, 10.0):
            if abs(s_chk - 5200.0) < 10.0:
                continue
            p_c, _, _ = sample_at(s_chk, s_arr, pos, fwd, right)
            if x0 <= p_c[0] <= x0 + TILE_SIZE and z0 <= p_c[2] <= z0 + TILE_SIZE:
                ix_c = int(np.clip(round((p_c[0] - x0) / TILE_SIZE * (tile_h_res - 1)), 0, tile_h_res - 1))
                iz_c = int(np.clip(round((p_c[2] - z0) / TILE_SIZE * (tile_h_res - 1)), 0, tile_h_res - 1))
                min_tile_clear = min(min_tile_clear, float(p_c[1] - t_dem[iz_c, ix_c]))

    # Export canonical 8.32 km alignment + civil schedule JSON
    p_end, f_end, r_end = sample_at(s_arr[-1], s_arr, pos, fwd, right)
    meta = {
        "rangeStartM": RANGE_START,
        "rangeEndM": float(s_arr[-1]),
        "totalLengthM": float(s_arr[-1] - RANGE_START),
        "tileSizeM": TILE_SIZE,
        "tileHeightRes": tile_h_res,
        "tileSplatRes": tile_s_res,
        "baseY": base_y,
        "heightScale": height_scale,
        "minSubgradeClearM": float(min_tile_clear),
        "activeTiles": active_tiles,
        "bounds": {"minX": ox, "maxX": max_x, "minZ": oz, "maxZ": max_z},
        "elevationRangeM": {"min": float(dem.min()), "max": float(dem.max())},
        "endRailY": float(pos[-1, 1]),
        "endAnchor": {"pos": [float(p_end[0]), float(p_end[1]), float(p_end[2])], "fwd": [float(f_end[0]), float(f_end[1]), float(f_end[2])]},
        "landmarks": [
            {"s": 0.0, "name": "Wufeng Station (W1)", "kind": "station"},
            {"s": 185.0, "name": "Wufeng Village Crossing", "kind": "crossing"},
            {"s": 2100.0, "name": "Deficient Cant Curve R300 (50/80mm)", "kind": "cant_deficient"},
            {"s": 3500.0, "name": "Seepage Gully & Rural Crossing", "kind": "gully_crossing"},
            {"s": 5200.0, "name": "Cement Culvert & Landslide Retaining Wall", "kind": "culvert"},
            {"s": 6000.0, "name": "Crest Logging Crossing (Old Chen Turnaround)", "kind": "crest_crossing"},
            {"s": 8000.0, "name": "Chashan Station (W2)", "kind": "station"},
        ],
    }
    (OUT_DIR / "Wufeng_8km_Alignment.json").write_text(json.dumps(meta, indent=2), encoding="utf-8")

    print(
        f"WUFENG_8KM_TOPO_OK span={RANGE_START:.0f}..{s_arr[-1]:.0f}m tiles={len(active_tiles)} "
        f"minSubgradeClear={min_tile_clear:.2f}m maxSlope={max_slope_deg:.1f}deg domain={span_x:.0f}x{span_z:.0f}m elev={dem.min():.1f}..{dem.max():.1f}m endY={pos[-1,1]:.2f}m"
    )


if __name__ == "__main__":
    main()
