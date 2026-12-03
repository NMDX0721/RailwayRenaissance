"""Single-source-of-truth 0-to-1 Zhe-Dong DEM generator & top-down engineering blueprint.

Produces:
  1. Unity-ready Terrain data under Assets/Models/World/Terrain/:
       - Wufeng_DEM_1025.raw  (uint16 little-endian, row-major [iz, ix] where iz->+Z, ix->+X)
       - Wufeng_Splat_512.png (RGBA 4-layer geomorphological splatmap, [iz, ix] top-down)
       - Wufeng_Topography_Meta.json (bounds, hydrography polyline, retaining walls, clearance audit)
  2. High-res cartographic top-down + longitudinal profile blueprint for review:
       - tools/world_assets/Wufeng_Topography_Blueprint.png (2048x2340)

Run:
  python tools/world_assets/build_wufeng_topography.py
"""
import json
import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
TER_DIR = ROOT / "Assets" / "Models" / "World" / "Terrain"
FONT_PATH = ROOT / "Assets" / "Resources" / "Fonts" / "MiSans-Semibold.ttf"
BLUEPRINT_PATH = ROOT / "tools" / "world_assets" / "Wufeng_Topography_Blueprint.png"
TER_DIR.mkdir(parents=True, exist_ok=True)

RAIL_DATUM = -1.3612222
Z_ORIGIN = 8.6
RANGE_START = -80.0
SPACING = 0.25

# Exact 14-segment alignment from RailwayCorridorAlignment.ConfigureWufengCorridor()
SEGMENTS = [
    (260.0, 0.0, 0.0, 0.0, "station"),
    (50.0, 0.0, 1.0 / 320.0, 6.0, "corridor"),
    (140.0, 1.0 / 320.0, 1.0 / 320.0, 12.0, "corridor"),
    (120.0, 1.0 / 320.0, 1.0 / 320.0, 0.0, "corridor"),
    (140.0, 1.0 / 320.0, 1.0 / 320.0, -12.0, "corridor"),
    (90.0, 1.0 / 320.0, 0.0, 4.0, "corridor"),
    (220.0, 0.0, 0.0, 0.0, "bridge"),
    (50.0, 0.0, -1.0 / 380.0, 4.0, "corridor"),
    (220.0, -1.0 / 380.0, -1.0 / 380.0, 8.0, "corridor"),
    (50.0, -1.0 / 380.0, 0.0, 2.0, "corridor"),
    (260.0, 0.0, 0.0, 0.0, "station"),
    (60.0, 0.0, 1.0 / 420.0, 2.0, "gorge"),
    (220.0, 1.0 / 420.0, 1.0 / 420.0, 0.0, "gorge"),
    (50.0, 1.0 / 420.0, 0.0, 0.0, "tunnel"),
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
    total_len = 0.0
    for length, k0, k1, grade, kind in SEGMENTS:
        seg_s0.append(cur_s)
        seg_y0.append(cur_y)
        cur_s += length
        cur_y += length * grade * 0.001
        total_len += length
    range_end = RANGE_START + total_len
    count = int(math.ceil(total_len / SPACING)) + 1

    def eval_profile(s):
        c = max(RANGE_START, min(range_end, s))
        idx = 0
        for i in range(len(SEGMENTS)):
            if c >= seg_s0[i]:
                idx = i
        length, k0, k1, grade, kind = SEGMENTS[idx]
        loc = max(0.0, min(length, c - seg_s0[idx]))
        u = loc / length if length > 0 else 0.0
        y = seg_y0[idx] + loc * grade * 0.001
        k = k0 + (k1 - k0) * u
        return y, k, grade, kind

    pos = np.zeros((count, 3), dtype=np.float64)
    fwd = np.zeros((count, 3), dtype=np.float64)
    s_arr = np.zeros(count, dtype=np.float64)
    kinds = []

    x = z = yaw = 0.0
    for i in range(count):
        s = min(range_end, RANGE_START + i * SPACING)
        s_arr[i] = s
        y, k, grade, kind = eval_profile(s)
        kinds.append(kind)
        fx, fy, fz = math.sin(yaw), grade * 0.001, -math.cos(yaw)
        n = math.sqrt(fx * fx + fy * fy + fz * fz)
        pos[i] = (x, y, z)
        fwd[i] = (fx / n, fy / n, fz / n)
        if i + 1 < count:
            step = min(SPACING, range_end - s)
            _, k_mid, _, _ = eval_profile(s + step * 0.5)
            yaw_mid = yaw + k_mid * step * 0.5
            x += math.sin(yaw_mid) * step
            z -= math.cos(yaw_mid) * step
            yaw += k_mid * step

    zero_idx = int(round((0.0 - RANGE_START) / SPACING))
    p0 = pos[zero_idx].copy()
    f0 = fwd[zero_idx].copy()
    yaw0 = math.atan2(f0[0], -f0[2])
    c_inv, s_inv = math.cos(-yaw0), math.sin(-yaw0)
    # Unity Quaternion.Euler(0, -yaw0, 0) rotates XZ: x' = x*c + z*s, z' = -x*s + z*c
    dx = pos[:, 0] - p0[0]
    dz = pos[:, 2] - p0[2]
    pos[:, 0] = dx * c_inv + dz * s_inv
    pos[:, 2] = -dx * s_inv + dz * c_inv + Z_ORIGIN

    fx, fz = fwd[:, 0].copy(), fwd[:, 2].copy()
    fwd[:, 0] = fx * c_inv + fz * s_inv
    fwd[:, 2] = -fx * s_inv + fz * c_inv
    fwd /= np.linalg.norm(fwd, axis=1, keepdims=True)

    # Right = Cross(Forward, Up) = (-fwd_z, 0, fwd_x) normalized
    right = np.stack([-fwd[:, 2], np.zeros(count), fwd[:, 0]], axis=1)
    right /= np.linalg.norm(right, axis=1, keepdims=True)

    return s_arr, pos, fwd, right, kinds


def sample_at(s_val, s_arr, pos, fwd, right):
    idx_f = np.clip((s_val - RANGE_START) / SPACING, 0.0, len(s_arr) - 1.0001)
    i0 = int(idx_f)
    t = idx_f - i0
    p = pos[i0] * (1 - t) + pos[i0 + 1] * t
    f = fwd[i0] * (1 - t) + fwd[i0 + 1] * t
    f /= np.linalg.norm(f)
    r = right[i0] * (1 - t) + right[i0 + 1] * t
    r /= np.linalg.norm(r)
    return p, f, r


# ------------------------------------------------------------------ Vectorized 2D Geomorphology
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
    """Exact closest-point distance & signed lateral offset to a 2D polyline in chunked vectorized NumPy."""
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
        # Signed lateral offset: Cross(segDir, Up) = (-abz, abx)
        cross_dot = bx * (-abz[best]) + bz * abx[best]
        sgn = np.where(cross_dot >= 0.0, 1.0, -1.0)
        out_dist[i0:i1] = dist
        out_lat[i0:i1] = dist * sgn
        if s_pts is not None:
            out_s[i0:i1] = s_pts[best] + (s_pts[best + 1] - s_pts[best]) * bt
        if y_pts is not None:
            out_y[i0:i1] = y_pts[best] + (y_pts[best + 1] - y_pts[best]) * bt

    return out_dist.reshape(shape), out_lat.reshape(shape), out_s.reshape(shape), out_y.reshape(shape)


def build_songxi_river_spline(s_arr, pos, fwd, right):
    """True world-space Songxi mountain river passing straight beneath Songqiao Viaduct (s=825)."""
    p_br, f_br, r_br = sample_at(825.0, s_arr, pos, fwd, right)
    # Tangent along bridge is f_br (approx +X East); river axis spans full 2000m terrain bounds
    u_vals = np.linspace(-1180.0, 1180.0, 181)
    rx = np.zeros_like(u_vals)
    rz = np.zeros_like(u_vals)
    for i, u in enumerate(u_vals):
        # Zero offset at u=0 (exact bridge midpoint s=825); meandering S-bend away from bridge
        bend = (
            48.0 * math.sin(u * 0.0042) * smoothstep(90.0, 280.0, np.array([abs(u)]))[0]
            + (110.0 * smoothstep(220.0, 780.0, np.array([max(0.0, -u)]))[0])  # upstream bends slightly East
            + (95.0 * smoothstep(220.0, 780.0, np.array([max(0.0, u)]))[0])    # downstream turns SE
        )
        p = p_br + r_br * u + f_br * bend
        rx[i] = p[0]
        rz[i] = p[2]
    return rx, rz


def synthesize_dem(wx: np.ndarray, wz: np.ndarray, s_arr, pos, fwd, right, rx, rz):
    """Synthesize both natural pre-cut landscape and railway civil-engineered DEM."""
    # Sparse 12.5m track polyline for exact corridor distance projection
    step_idx = np.arange(0, len(s_arr), 50)
    if step_idx[-1] != len(s_arr) - 1:
        step_idx = np.append(step_idx, len(s_arr) - 1)
    tr_x = pos[step_idx, 0]
    tr_z = pos[step_idx, 2]
    tr_s = s_arr[step_idx]
    tr_y = pos[step_idx, 1]

    dist_tr, lat_tr, proj_s, rail_y = polyline_nearest(wx, wz, tr_x, tr_z, tr_s, tr_y)
    dist_riv, _, _, _ = polyline_nearest(wx, wz, rx, rz)

    # Landmark anchors in world XZ
    p_wuf, _, r_wuf = sample_at(0.0, s_arr, pos, fwd, right)
    p_chashan_pk, _, _ = sample_at(430.0, s_arr, pos, fwd, right)
    _, _, r_curve = sample_at(430.0, s_arr, pos, fwd, right)
    p_chashan_pk = p_chashan_pk + r_curve * 220.0  # Chashan Massif squarely inside the R=320 bend
    p_cs_halt, _, _ = sample_at(1360.0, s_arr, pos, fwd, right)
    p_tun, f_tun, r_tun = sample_at(1800.0, s_arr, pos, fwd, right)

    # 1. Base Zhe-Dong mountain skeleton (natural pre-railway terrain)
    n_macro = fbm_2d(wx * 0.0018 + 3.1, wz * 0.0018 + 7.4, 4, 101)
    n_ridge = ridged_fbm_2d(wx * 0.0026 + 1.7, wz * 0.0026 + 5.9, 4, 202)
    n_detail = fbm_2d(wx * 0.015 + 9.3, wz * 0.015 + 2.2, 3, 303)

    # Gentle rolling baseline datum around -3.5 m rising in distant foothills
    nat_h = -4.2 + 24.0 * (n_macro ** 1.3) + 28.0 * (n_ridge ** 1.6) + (n_detail - 0.5) * 3.8

    # Wufeng East Hill ("雾峰后山"): climbs east of station (+X > 35 m)
    d_wuf_east = np.sqrt(((wx - 210.0) / 210.0) ** 2 + ((wz - 10.0) / 260.0) ** 2)
    wuf_east_peak = 58.0 * np.exp(-d_wuf_east ** 2) * (0.72 + 0.45 * n_ridge)

    # West Foothill Ridge ("西屏岭"): frames western horizon (x < -190 m)
    west_ridge = 52.0 * smoothstep(-130.0, -480.0, wx) * (0.65 + 0.55 * n_ridge)

    # Chashan Tea Mountain Massif ("茶山主峰"): anchors the R=320 hillside curve!
    d_chas_pk = np.sqrt(((wx - p_chashan_pk[0]) / 230.0) ** 2 + ((wz - p_chashan_pk[2]) / 210.0) ** 2)
    chashan_massif = 74.0 * np.exp(-(d_chas_pk ** 1.8)) * (0.78 + 0.36 * n_macro)

    # Chashan Upland Ridge behind Chashan Halt (+Right side, confined safely within dist_tr < 280 m)
    d_cs_east = np.sqrt(((wx - (p_cs_halt[0] + 150.0)) / 240.0) ** 2 + ((wz - (p_cs_halt[2] + 160.0)) / 220.0) ** 2)
    cs_upland = 44.0 * np.exp(-(d_cs_east ** 2)) + 11.0 * smoothstep(940.0, 1280.0, proj_s) * (1.0 - smoothstep(60.0, 180.0, dist_tr))

    # Laoyaxia Granite Gorge & Massif ("老鸦峰"): purely world-space coordinates (ZERO proj_s Voronoi seam!)
    p_gorge, f_gorge, r_gorge = sample_at(1660.0, s_arr, pos, fwd, right)
    along_tun = (wx - p_tun[0]) * f_tun[0] + (wz - p_tun[2]) * f_tun[2]
    across_tun = np.abs((wx - p_tun[0]) * r_tun[0] + (wz - p_tun[2]) * r_tun[2])
    # Smooth canyon envelope starting around s=1520 in world XZ toward +f_gorge and sweeping through p_tun
    along_gorge = (wx - p_gorge[0]) * f_gorge[0] + (wz - p_gorge[2]) * f_gorge[2]
    across_gorge = np.abs((wx - p_gorge[0]) * r_gorge[0] + (wz - p_gorge[2]) * r_gorge[2])
    gorge_corridor_env = smoothstep(-140.0, 90.0, along_gorge) * np.exp(-(across_gorge / 340.0) ** 2)
    gorge_wall_lat = np.minimum(across_tun, np.where(dist_tr < 140.0, np.abs(lat_tr), across_tun))
    gorge_flanks = (
        66.0
        * gorge_corridor_env
        * smoothstep(4.5, 48.0, gorge_wall_lat)
        * (0.75 + 0.45 * ridged_fbm_2d(wx * 0.009, wz * 0.009, 3, 505))
    )
    laoya_mountain = (
        92.0
        * smoothstep(-10.0, 95.0, along_tun)
        * np.exp(-(across_tun / 340.0) ** 2)
        * (0.82 + 0.32 * n_ridge)
    )

    # Distant outer horizon mountain ring (> 320 m from track)
    outer_rim = 76.0 * smoothstep(290.0, 680.0, dist_tr) * (0.58 + 0.65 * n_ridge)

    nat_h = nat_h + wuf_east_peak + west_ridge + chashan_massif + cs_upland + gorge_flanks + laoya_mountain + outer_rim

    # 2. Alluvial Valley Lowland & Songxi River Gorge Carving (natural drainage!)
    # Wufeng alluvial basin pocket around (0, 8.6)
    d_basin = np.sqrt(((wx + 12.0) / 145.0) ** 2 + ((wz + 25.0) / 200.0) ** 2)
    basin_carve = np.exp(-(d_basin ** 2))
    nat_h = nat_h * (1.0 - 0.78 * basin_carve) + (RAIL_DATUM - 1.2 + (n_detail - 0.5) * 1.4) * (0.78 * basin_carve)

    # Open northwest valley outside Chashan curve (lat < -15, confined safely within dist_tr < 160 m)
    nw_valley = (
        smoothstep(-8.0, -45.0, lat_tr)
        * smoothstep(190.0, 310.0, proj_s)
        * (1.0 - smoothstep(620.0, 725.0, proj_s))
        * (1.0 - smoothstep(80.0, 180.0, dist_tr))
    )
    nat_h = nat_h - 14.0 * nw_valley

    # Songxi River Valley & Cobble Stream Bed: continuous U-trough + inner stream bed!
    # Water surface at Songqiao (s=825) is at rail_y_br - 10.65 (approx -10.8 m).
    p_br, f_br, r_br = sample_at(825.0, s_arr, pos, fwd, right)
    river_water_y = float(p_br[1]) - 10.65
    riv_u = (wx - p_br[0]) * r_br[0] + (wz - p_br[2]) * r_br[2]
    riv_bed_target = river_water_y - 1.85 - 0.0025 * riv_u

    # Wide gorge slopes spanning full bridge length (half-width ~88m) so abutments at s=760 & 890 descend smoothly
    valley_blend = 1.0 - smoothstep(16.0, 92.0, dist_riv)
    channel_blend = 1.0 - smoothstep(6.5, 16.0, dist_riv)
    valley_profile = riv_bed_target + 11.4 * smoothstep(12.0, 78.0, dist_riv)
    nat_h = nat_h * (1.0 - 0.94 * valley_blend) + valley_profile * (0.94 * valley_blend)
    nat_h = nat_h * (1.0 - channel_blend) + (riv_bed_target + (n_detail - 0.5) * 0.45) * channel_blend

    # Save pure pre-railway natural elevation before civil earthworks
    raw_natural = nat_h.copy()

    # 3. Railway Civil-Engineering Subgrade Integration (Cut/Fill + Viaduct Exclusion + Tunnel Overburden)
    eng_h = nat_h.copy()

    # Bridge pass-through: keep approach cuts exact up to abutment piers s=760 & s=890
    on_bridge = smoothstep(759.0, 766.0, proj_s) * (1.0 - smoothstep(884.0, 891.0, proj_s))
    # Tunnel bore exclusion (s > 1802 -> terrain forms OVER the tunnel portal, not sliced open!)
    in_tunnel = smoothstep(1799.0, 1806.0, proj_s) * (1.0 - smoothstep(1842.0, 1860.0, proj_s)) * (1.0 - smoothstep(35.0, 95.0, dist_tr))
    # Station flat yard pockets
    wuf_yard = (1.0 - smoothstep(16.0, 32.0, np.abs(lat_tr))) * smoothstep(-75.0, -55.0, proj_s) * (1.0 - smoothstep(155.0, 180.0, proj_s))
    # Siding pocket at Wufeng west (-65..115, lat -12..+2)
    siding_zone = (
        smoothstep(-70.0, -55.0, proj_s)
        * (1.0 - smoothstep(105.0, 120.0, proj_s))
        * smoothstep(-11.5, -7.8, lat_tr)
        * (1.0 - smoothstep(-0.5, 2.5, lat_tr))
    )

    subgrade_y = rail_y - 0.62
    shoulder_blend = (1.0 - smoothstep(3.2, 20.0, np.abs(lat_tr))) * (1.0 - on_bridge) * (1.0 - in_tunnel)

    # Smooth cut/fill daylight transition around the track
    eng_h = eng_h * (1.0 - shoulder_blend) + subgrade_y * shoulder_blend

    # Bridge valley clearance envelope (s=755..895): ensure ground clears all 5 viaduct arches cleanly!
    br_t = np.clip((proj_s - 760.0) / 130.0, 0.0, 1.0)
    arch_clearance_y = rail_y - 0.65 - 10.6 * np.sin(br_t * np.pi) ** 1.15
    br_window = smoothstep(754.0, 762.0, proj_s) * (1.0 - smoothstep(888.0, 896.0, proj_s)) * (1.0 - smoothstep(4.5, 22.0, np.abs(lat_tr)))
    eng_h = np.where(br_window > 0.01, np.minimum(eng_h, arch_clearance_y + (1.0 - br_window) * 14.0), eng_h)
    # Wufeng station yard terrace (flat village floor around cottages & depot shed)
    yard_blend = wuf_yard * (1.0 - in_tunnel) * 0.92
    eng_h = eng_h * (1.0 - yard_blend) + (RAIL_DATUM - 0.56) * yard_blend
    # Siding shelf
    eng_h = np.minimum(eng_h, subgrade_y + 0.04 * (1.0 - siding_zone) + 100.0 * (1.0 - siding_zone))
    # Hard subgrade safety clamp anywhere within 3.0m of rails (off-bridge, pre-tunnel)
    strict_mask = (np.abs(lat_tr) <= 3.05) & (proj_s >= -78.0) & (proj_s <= 1800.0) & ((proj_s < 756.0) | (proj_s > 894.0))
    eng_h = np.where(strict_mask, np.minimum(eng_h, rail_y - 0.60), eng_h)

    # Extra safety clamp at tunnel entrance mouth (s = 1790..1800.5) so mouth never plugs with grass
    mouth_mask = (np.abs(lat_tr) <= 3.6) & (proj_s >= 1785.0) & (proj_s <= 1801.0)
    eng_h = np.where(mouth_mask, rail_y - 0.60, eng_h)

    # 4. Compute Slope & 4-Layer Splatmap (R=Meadow, G=TeaLoam, B=GorgeRock, A=River/SubgradeGravel)
    cell_m = float(abs(wx[0, 1] - wx[0, 0]))
    dz_h, dx_h = np.gradient(eng_h, cell_m, cell_m)
    slope_deg = np.rad2deg(np.arctan(np.sqrt(dx_h * dx_h + dz_h * dz_h)))

    w_rock = smoothstep(23.0, 34.0, slope_deg) + 0.65 * gorge_corridor_env * smoothstep(4.2, 11.0, gorge_wall_lat) * (1.0 - smoothstep(60.0, 140.0, across_gorge))
    w_rock = np.clip(w_rock, 0.0, 1.0)

    w_gravel = np.maximum(
        (1.0 - smoothstep(2.4, 5.2, np.abs(lat_tr))) * (1.0 - on_bridge) * (1.0 - in_tunnel) * (1.0 - smoothstep(1800.0, 1815.0, proj_s)),
        1.0 - smoothstep(5.5, 15.5, dist_riv),
    )
    w_gravel = np.clip(w_gravel * (1.0 - 0.65 * w_rock), 0.0, 1.0)

    tea_curve_band = (
        smoothstep(220.0, 300.0, proj_s)
        * (1.0 - smoothstep(560.0, 660.0, proj_s))
        * smoothstep(7.0, 14.0, lat_tr)
        * (1.0 - smoothstep(28.0, 42.0, lat_tr))
        * (1.0 - smoothstep(45.0, 75.0, dist_tr))
    )
    w_tea = np.clip(smoothstep(6.0, 16.0, slope_deg) * (1.0 - w_rock) * (1.0 - w_gravel) + 0.75 * tea_curve_band, 0.0, 1.0)
    w_grass = np.maximum(0.05, 1.0 - np.clip(w_rock + w_gravel + w_tea, 0.0, 0.95))

    w_sum = w_grass + w_tea + w_rock + w_gravel
    splat = np.stack([w_grass / w_sum, w_tea / w_sum, w_rock / w_sum, w_gravel / w_sum], axis=-1)

    return raw_natural, eng_h, splat, dist_tr, lat_tr, proj_s, dist_riv, river_water_y


# ------------------------------------------------------------------ Cartographic Blueprint Rendering
def hillshade(dem: np.ndarray, cell_m: float, azimuth_deg: float = 315.0, altitude_deg: float = 42.0) -> np.ndarray:
    dz, dx = np.gradient(dem, cell_m, cell_m)
    slope = np.arctan(np.sqrt(dx * dx + dz * dz))
    aspect = np.arctan2(-dx, dz)
    az = math.radians(azimuth_deg)
    alt = math.radians(altitude_deg)
    shaded = np.sin(alt) * np.cos(slope) + np.cos(alt) * np.sin(slope) * np.cos(az - aspect)
    return np.clip(0.55 + 0.55 * shaded, 0.25, 1.15)


def hypsometric_rgb(elev: np.ndarray) -> np.ndarray:
    stops = np.array([-18.0, -4.0, 4.0, 16.0, 36.0, 62.0, 95.0, 140.0])
    cols = np.array([
        [52, 86, 62],    # river valley bottom
        [82, 118, 72],   # meadow green
        [106, 134, 74],  # gentle tea foothills
        [142, 152, 88],  # upland slopes
        [170, 156, 114], # high ridge ochre
        [164, 150, 134], # rocky cliff
        [182, 174, 166], # upper granite crag
        [214, 210, 204], # peak crest
    ], dtype=np.float64)
    flat = elev.ravel()
    rgb = np.empty((flat.shape[0], 3), dtype=np.float64)
    for c in range(3):
        rgb[:, c] = np.interp(flat, stops, cols[:, c])
    return rgb.reshape(elev.shape + (3,))


def render_blueprint(dem_1025, splat_1025, raw_1025, dist_riv_1025, ox, oz, size_m, base_y, height_scale, s_arr, pos, fwd, right, rx, rz, river_water_y):
    map_w, map_h = 2048, 1920
    prof_h = 420
    total_h = map_h + prof_h

    # Resample 1025x1025 DEM cleanly onto blueprint view window covering main corridor + full mountain context
    # Row 0 = oz (North / -Z UP on page), Row H-1 = oz + size_m (South / +Z DOWN on page)
    cell_m = size_m / map_w
    canvas = Image.new("RGB", (map_w, total_h), (20, 24, 28))

    def w2px(wx, wz):
        px = (wx - ox) / size_m * map_w
        py = (wz - oz) / size_m * map_h
        return (px, py)

    elev_north_up = np.asarray(Image.fromarray(dem_1025.astype(np.float32), mode="F").resize((map_w, map_h), Image.BILINEAR), dtype=np.float64)
    hs = hillshade(elev_north_up, cell_m)
    rgb = hypsometric_rgb(elev_north_up) * hs[..., None]
    riv_nu = np.asarray(Image.fromarray(dist_riv_1025.astype(np.float32), mode="F").resize((map_w, map_h), Image.BILINEAR))
    riv_w_m = (riv_nu < 8.5) & (elev_north_up < river_water_y + 1.2)
    riv_b_m = (riv_nu >= 8.5) & (riv_nu < 15.0) & (elev_north_up < river_water_y + 3.0)
    rgb[riv_b_m] = rgb[riv_b_m] * 0.52 + np.array([152, 148, 136]) * 0.48
    rgb[riv_w_m] = np.array([52, 146, 192]) * (0.85 + 0.15 * hs[riv_w_m, None])
    c5 = np.floor(elev_north_up / 5.0)
    c20 = np.floor(elev_north_up / 20.0)
    e5 = (np.abs(np.diff(c5, axis=0, prepend=c5[:1, :])) > 0) | (np.abs(np.diff(c5, axis=1, prepend=c5[:, :1])) > 0)
    e20 = (np.abs(np.diff(c20, axis=0, prepend=c20[:1, :])) > 0) | (np.abs(np.diff(c20, axis=1, prepend=c20[:, :1])) > 0)
    rgb[e5] = rgb[e5] * 0.78 + np.array([42, 36, 28]) * 0.22
    rgb[e20] = rgb[e20] * 0.42 + np.array([28, 22, 16]) * 0.58
    canvas.paste(Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8)), (0, 0))
    draw = ImageDraw.Draw(canvas)

    # Draw subtle 200 m coordinate grid
    for gx in range(int(math.ceil(ox / 200.0) * 200), int(ox + size_m), 200):
        px, _ = w2px(gx, oz)
        draw.line([(px, 0), (px, map_h)], fill=(255, 255, 255, 32) if False else (90, 98, 92), width=1)
    for gz in range(int(math.ceil(oz / 200.0) * 200), int(oz + size_m), 200):
        _, py = w2px(ox, gz)
        draw.line([(0, py), (map_w, py)], fill=(90, 98, 92), width=1)

    # Tea terrace hatched green bands (Wufeng east hill & Chashan inner curve)
    for s in range(-45, 52, 10):
        p, _, r = sample_at(s, s_arr, pos, fwd, right)
        f_v = fwd_2d(s, s_arr, fwd)
        for tier in (14, 19, 24):
            a_pt = p + r * tier
            b_pt = p + f_v * 8.0 + r * tier
            draw.line([w2px(a_pt[0], a_pt[2]), w2px(b_pt[0], b_pt[2])], fill=(46, 128, 52), width=3)
    for s in range(240, 520, 12):
        p, f, r = sample_at(s, s_arr, pos, fwd, right)
        for tier in (12, 17, 22, 27):
            p0 = p + r * tier
            p1 = p + r * tier + f * 9.0
            draw.line([w2px(p0[0], p0[2]), w2px(p1[0], p1[2])], fill=(52, 152, 58), width=3)

    # Village road crossing at s=115
    p_cr, _, r_cr = sample_at(115.0, s_arr, pos, fwd, right)
    c_l = p_cr - r_cr * 55.0
    c_r = p_cr + r_cr * 55.0
    draw.line([w2px(c_l[0], c_l[2]), w2px(c_r[0], c_r[2])], fill=(110, 106, 98), width=5)

    # Wufeng West Siding (-55..105, lat=-4.8)
    sid_pts = []
    for s in np.linspace(-55.0, 105.0, 60):
        p, _, r = sample_at(s, s_arr, pos, fwd, right)
        if s < -55.0 + 26.0:
            u = (s - (-55.0)) / 26.0
            off = -4.8 * (u * u * (3 - 2 * u))
        elif s > 105.0 - 26.0:
            u = (105.0 - s) / 26.0
            off = -4.8 * (u * u * (3 - 2 * u))
        else:
            off = -4.8
        q = p + r * off
        sid_pts.append(w2px(q[0], q[2]))
    draw.line(sid_pts, fill=(245, 224, 120), width=4)

    # Mainline railway color-coded by civil type
    for s0, s1, col, width, dashed in [
        (-80.0, 180.0, (240, 245, 250), 6, False),     # Wufeng basin & station
        (180.0, 760.0, (255, 182, 68), 7, False),      # Chashan bench-cut & retaining walls
        (760.0, 890.0, (230, 68, 56), 10, False),      # Songqiao 5-arch stone viaduct
        (890.0, 1260.0, (255, 182, 68), 6, False),     # Upland climb
        (1260.0, 1520.0, (240, 245, 250), 6, False),   # Chashan Halt
        (1520.0, 1800.0, (238, 120, 72), 6, False),    # Laoyaxia gorge
        (1800.0, 1850.0, (255, 92, 92), 5, True),      # Tunnel bore inside mountain
    ]:
        pts = []
        for s in np.linspace(s0, s1, max(4, int((s1 - s0) / 8))):
            p, _, _ = sample_at(s, s_arr, pos, fwd, right)
            pts.append(w2px(p[0], p[2]))
        if dashed:
            for k in range(0, len(pts) - 1, 2):
                draw.line([pts[k], pts[k + 1]], fill=col, width=width)
        else:
            draw.line(pts, fill=col, width=width)

    # Station platform rectangles (Wufeng & Chashan)
    for st_s, st_len, color in [(0.0, 110.0, (82, 165, 245)), (1360.0, 65.0, (82, 165, 245))]:
        p, f, r = sample_at(st_s, s_arr, pos, fwd, right)
        c1 = w2px(*(p + r * 3.8 + f * (st_len * 0.5))[0:3:2])
        c2 = w2px(*(p + r * 3.8 - f * (st_len * 0.5))[0:3:2])
        draw.line([c1, c2], fill=color, width=10)

    # Kilometer chainage ticks
    f_lbl = load_font(22)
    f_peak = load_font(24)
    f_title = load_font(34)
    f_sub = load_font(20)

    def halo_text(xy, text, font, fill=(250, 252, 255), halo=(16, 20, 24), anchor="lm"):
        for dx, dy in [(-2, 0), (2, 0), (0, -2), (0, 2), (-1, -1), (1, 1)]:
            draw.text((xy[0] + dx, xy[1] + dy), text, font=font, fill=halo, anchor=anchor)
        draw.text(xy, text, font=font, fill=fill, anchor=anchor)

    for km_s in (0, 300, 600, 825, 1100, 1360, 1600, 1800):
        p, _, _ = sample_at(km_s, s_arr, pos, fwd, right)
        px, py = w2px(p[0], p[2])
        draw.ellipse([px - 6, py - 6, px + 6, py + 6], fill=(255, 245, 160), outline=(25, 25, 25), width=2)

    # Carefully placed non-overlapping Chinese geographic + civil labels
    p0, _, _ = sample_at(0.0, s_arr, pos, fwd, right)
    wuf_px = w2px(p0[0], p0[2])
    halo_text((wuf_px[0] + 22, wuf_px[1] + 6), "雾峰村站 K0+000", f_lbl, (240, 248, 255))
    halo_text((wuf_px[0] + 22, wuf_px[1] + 32), "(+55cm站台 / 樱花茶田)", f_sub, (220, 236, 248))
    halo_text((wuf_px[0] - 24, wuf_px[1] - 32), "西侧会让线 & 老陈车棚", f_lbl, (255, 232, 145), anchor="rm")
    p115, _, _ = sample_at(115.0, s_arr, pos, fwd, right)
    halo_text((w2px(p115[0], p115[2])[0] + 28, w2px(p115[0], p115[2])[1] - 6), "平交道口 & 村落 K0+115", f_lbl, (235, 238, 242))

    p380, _, r380 = sample_at(380.0, s_arr, pos, fwd, right)
    p380_px = w2px(p380[0], p380[2])
    halo_text((p380_px[0] - 18, p380_px[1] - 58), "茶山盘山弯坡 R320", f_lbl, (255, 205, 108), anchor="mm")
    halo_text((p380_px[0] - 18, p380_px[1] - 34), "(半挖半填 + 石砌挡墙)", f_sub, (255, 215, 138), anchor="mm")

    p_br, _, r_br = sample_at(825.0, s_arr, pos, fwd, right)
    br_px = w2px(p_br[0], p_br[2])
    halo_text((br_px[0], br_px[1] - 38), "松桥五孔石拱高架桥 K0+760~890", f_lbl, (255, 145, 130), anchor="mb")
    halo_text((br_px[0] + 55, br_px[1] + 110), "松 溪 (连续山涧河谷)", f_lbl, (135, 218, 255), anchor="lm")

    p_cs, _, _ = sample_at(1360.0, s_arr, pos, fwd, right)
    cs_px = w2px(p_cs[0], p_cs[2])
    halo_text((cs_px[0] - 22, cs_px[1] - 26), "茶山乘降所 K1+360", f_lbl, (215, 240, 255), anchor="rm")

    p_tun, _, _ = sample_at(1800.0, s_arr, pos, fwd, right)
    tun_px = w2px(p_tun[0], p_tun[2])
    halo_text((tun_px[0] - 24, tun_px[1] + 28), "老鸦峡石砌隧道 K1+800", f_lbl, (255, 155, 140), anchor="rt")

    # Geographic mountain massif labels (strictly inside viewport, zero overlap)
    halo_text(w2px(265, -75), "▲ 雾峰后山 (+68 m)", f_peak, (238, 222, 185), anchor="mm")
    halo_text(w2px(ox + 160, -190), "▲ 西屏岭 (+72 m)", f_peak, (238, 222, 185), anchor="lm")
    _, _, r_ch = sample_at(430.0, s_arr, pos, fwd, right)
    p_ch_pk = sample_at(430.0, s_arr, pos, fwd, right)[0] + r_ch * 220.0
    halo_text(w2px(p_ch_pk[0], p_ch_pk[2]), "▲ 茶山主峰 (+105 m 茶山背山)", f_peak, (242, 226, 178), anchor="mm")
    halo_text(w2px(p_tun[0] + 85, p_tun[2] + 95), "▲ 老鸦峰断崖 (+100 m 隧道山体)", f_peak, (245, 218, 195), anchor="mm")

    # Future expansion arrows
    halo_text((w2px(0, 115)[0], w2px(0, 115)[1] + 28), "↓ 往县城方向（后续走廊扩建预留）", f_sub, (185, 228, 255), anchor="mt")
    halo_text((tun_px[0] + 18, tun_px[1] - 34), "老鸦峡深山矿区方向（后续扩建）→", f_sub, (185, 228, 255), anchor="lb")

    # Header banner & legend bar
    draw.rectangle([0, 0, map_w, 92], fill=(16, 20, 26))
    draw.text((32, 28), "雾峰—茶山—松桥—老鸦峡  0→1 俯视地形与铁路工程蓝图 (Wufeng Corridor DEM V2)", font=f_title, fill=(246, 248, 250), anchor="lm")
    draw.text((32, 68), "单源真值 DEM：2000m×2000m (1025×1025) · 5m/20m等高线 · 盘山半挖半填 + 松溪河谷 + 老鸦峡隧道山体 · 上北(-Z)下南(+Z) 左西(-X)右东(+X)", font=f_sub, fill=(178, 195, 212), anchor="lm")

    # Scale bar (200m) + North arrow bottom-left of map
    px_per_m = map_w / size_m
    sb_len = 200.0 * px_per_m
    draw.rectangle([28, map_h - 86, 480, map_h - 22], fill=(18, 22, 28))
    draw.line([(48, map_h - 46), (48 + sb_len, map_h - 46)], fill=(245, 245, 245), width=5)
    draw.text((48, map_h - 68), "0 m", font=f_sub, fill=(230, 235, 240))
    draw.text((48 + sb_len, map_h - 68), "200 m", font=f_sub, fill=(230, 235, 240))
    draw.text((340, map_h - 60), "N ↑ (-Z)", font=f_lbl, fill=(255, 220, 130))

    # ---------------- Bottom Panel: Longitudinal Civil Engineering Profile (s = -80..1850 m) ----------------
    py0 = map_h
    draw.rectangle([0, py0, map_w, total_h], fill=(22, 26, 32))
    draw.line([(0, py0), (map_w, py0)], fill=(120, 140, 160), width=3)
    draw.text((36, py0 + 26), "铁路纵断面与挖填净空剖面图 (Longitudinal Profile: Rail vs Natural Ground vs Engineered Subgrade)", font=f_lbl, fill=(240, 244, 248), anchor="lm")

    px_l, px_r = 90, map_w - 50
    gy_top, gy_bot = py0 + 62, total_h - 54
    min_e, max_e = -18.0, 52.0

    def p2g(s_val, elev_val):
        gx = px_l + (s_val - (-80.0)) / (1850.0 - (-80.0)) * (px_r - px_l)
        clamped = max(min_e, min(max_e, elev_val))
        gy = gy_bot - (clamped - min_e) / (max_e - min_e) * (gy_bot - gy_top)
        return (gx, gy)

    # Elevation grid lines
    for ev in (-15, 0, 15, 30, 45):
        _, gy = p2g(0, ev)
        draw.line([(px_l, gy), (px_r, gy)], fill=(45, 52, 62), width=1)
        draw.text((px_l - 10, gy), f"{ev:+d}m", font=load_font(16), fill=(155, 168, 182), anchor="rm")

    # Sample longitudinal curves across dem_1025 and raw_1025
    ss_line = np.linspace(-80.0, 1850.0, 387)
    pts_rail, pts_nat, pts_eng = [], [], []
    n_grid = dem_1025.shape[0]
    for s in ss_line:
        p, _, _ = sample_at(s, s_arr, pos, fwd, right)
        ix = int(np.clip((p[0] - ox) / size_m * (n_grid - 1), 0, n_grid - 1))
        iz = int(np.clip((p[2] - oz) / size_m * (n_grid - 1), 0, n_grid - 1))
        pts_rail.append(p2g(s, p[1]))
        pts_nat.append(p2g(s, float(raw_1025[iz, ix])))
        pts_eng.append(p2g(s, float(dem_1025[iz, ix])))

    draw.line(pts_nat, fill=(118, 185, 118), width=3)   # Pre-cut natural ground
    draw.line(pts_eng, fill=(235, 172, 82), width=3)    # Engineered subgrade / river bed
    draw.line(pts_rail, fill=(255, 255, 255), width=4)  # Rail elevation

    # Chainage markers & profile legend
    for ks in (0, 200, 400, 600, 825, 1000, 1200, 1360, 1600, 1800):
        gx, _ = p2g(ks, min_e)
        draw.line([(gx, gy_top), (gx, gy_bot)], fill=(52, 60, 72), width=1)
        draw.text((gx, gy_bot + 18), f"K{ks // 1000}+{ks % 1000:03d}", font=load_font(16), fill=(180, 195, 210), anchor="mt")

    draw.text((px_r - 20, py0 + 26), "白线: 轨面高程   橙线: 工程成型地面/桥下松溪河床   绿线: 开挖前自然地形(含老鸦峰洞顶山体)", font=load_font(18), fill=(215, 224, 232), anchor="rm")

    canvas.save(BLUEPRINT_PATH)


def fwd_2d(s_val, s_arr, fwd):
    idx = int(np.clip((s_val - RANGE_START) / SPACING, 0, len(s_arr) - 1))
    return fwd[idx]


def main():
    s_arr, pos, fwd, right, kinds = build_alignment()
    min_x, max_x = float(pos[:, 0].min()), float(pos[:, 0].max())
    min_z, max_z = float(pos[:, 2].min()), float(pos[:, 2].max())
    cx, cz = 0.5 * (min_x + max_x), 0.5 * (min_z + max_z)

    # 2000m x 2000m square world domain covering full corridor + 380m mountain horizon margin
    size_m = 2000.0
    ox = cx - size_m * 0.5
    oz = cz - size_m * 0.5
    base_y = -45.0
    height_scale = 260.0

    rx, rz = build_songxi_river_spline(s_arr, pos, fwd, right)

    # Check minimum distance from river outside [755, 895] to track to guarantee zero second crossing!
    step_idx = np.arange(0, len(s_arr), 40)
    mask_out = (s_arr[step_idx] < 755.0) | (s_arr[step_idx] > 895.0)
    d_riv_tr, _, _, _ = polyline_nearest(pos[step_idx[mask_out], 0], pos[step_idx[mask_out], 2], rx, rz)
    min_riv_sep = float(d_riv_tr.min())

    # Generate 1025x1025 DEM
    n = 1025
    xs = np.linspace(ox, ox + size_m, n)
    zs = np.linspace(oz, oz + size_m, n)
    wx, wz = np.meshgrid(xs, zs)  # shape (1025, 1025) = [iz, ix]

    raw_1025, dem_1025, splat_1025, dist_tr_1025, lat_tr_1025, proj_s_1025, dist_riv_1025, water_y = synthesize_dem(
        wx, wz, s_arr, pos, fwd, right, rx, rz
    )

    # Subgrade clearance audit on off-bridge track samples
    min_subgrade_clear = 999.0
    for s in np.arange(-70.0, 1796.0, 5.0):
        if 756.0 <= s <= 894.0:
            continue
        p, _, _ = sample_at(s, s_arr, pos, fwd, right)
        ix = int(np.clip((p[0] - ox) / size_m * (n - 1), 0, n - 1))
        iz = int(np.clip((p[2] - oz) / size_m * (n - 1), 0, n - 1))
        min_subgrade_clear = min(min_subgrade_clear, float(p[1] - dem_1025[iz, ix]))

    p_br, _, _ = sample_at(825.0, s_arr, pos, fwd, right)
    bx = int(np.clip((p_br[0] - ox) / size_m * (n - 1), 0, n - 1))
    bz = int(np.clip((p_br[2] - oz) / size_m * (n - 1), 0, n - 1))
    bridge_clear = float(p_br[1] - dem_1025[bz, bx])

    # Export uint16 little-endian RAW heightmap [iz, ix] normalized to [0, 1] over [base_y, base_y + height_scale]
    norm_h = np.clip((dem_1025 - base_y) / height_scale, 0.0, 1.0)
    raw_u16 = np.round(norm_h * 65535.0).astype("<u2")
    raw_u16.tofile(TER_DIR / "Wufeng_DEM_1025.raw")

    # Export 512x512 RGBA splatmap [iz, ix]
    splat_rgba = np.clip(splat_1025 * 255.0, 0, 255).astype(np.uint8)
    Image.fromarray(splat_rgba, mode="RGBA").resize((512, 512), Image.BILINEAR).save(TER_DIR / "Wufeng_Splat_512.png")

    meta = {
        "resolution": n,
        "splatResolution": 512,
        "originX": ox,
        "originZ": oz,
        "sizeX": size_m,
        "sizeZ": size_m,
        "baseY": base_y,
        "heightScale": height_scale,
        "songxiWaterY": water_y,
        "minRiverTrackSeparationM": min_riv_sep,
        "minOffBridgeClearanceM": min_subgrade_clear,
        "songqiaoCenterClearanceM": bridge_clear,
        "riverCenterlineXZ": [[float(rx[i]), float(rz[i])] for i in range(0, len(rx), 3)],
    }
    (TER_DIR / "Wufeng_Topography_Meta.json").write_text(json.dumps(meta, indent=2), encoding="utf-8")

    render_blueprint(dem_1025, splat_1025, raw_1025, dist_riv_1025, ox, oz, size_m, base_y, height_scale, s_arr, pos, fwd, right, rx, rz, water_y)

    print(
        f"WUFENG_TOPOGRAPHY_OK minElev={dem_1025.min():.2f} maxElev={dem_1025.max():.2f} "
        f"minSubgradeClear={min_subgrade_clear:.2f}m bridgeClear={bridge_clear:.2f}m minRiverTrackSep={min_riv_sep:.1f}m"
    )


if __name__ == "__main__":
    main()
