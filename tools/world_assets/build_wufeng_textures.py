"""Generate canon baked signage (W1/W2 badges, wayside signals), timetable, and architectural PBR maps."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
TEX_DIR = ROOT / "Assets" / "Models" / "World" / "Textures"
FONT_PATH = ROOT / "Assets" / "Resources" / "Fonts" / "MiSans-Semibold.ttf"
TEX_DIR.mkdir(parents=True, exist_ok=True)


def load_font(size: int) -> ImageFont.FreeTypeFont:
    if FONT_PATH.exists():
        return ImageFont.truetype(str(FONT_PATH), size=size)
    return ImageFont.truetype("C:/Windows/Fonts/msyhbd.ttc", size=size)


def draw_centered_text(draw: ImageDraw.ImageDraw, xy, text: str, font: ImageFont.FreeTypeFont, fill, tracking: float = 0.0):
    if tracking <= 0.0:
        draw.text(xy, text, font=font, fill=fill, anchor="mm")
        return
    widths = [draw.textlength(ch, font=font) for ch in text]
    total_w = sum(widths) + tracking * max(0, len(text) - 1)
    cx = xy[0] - total_w * 0.5
    for i, ch in enumerate(text):
        w = widths[i]
        draw.text((cx + w * 0.5, xy[1]), ch, font=font, fill=fill, anchor="mm")
        cx += w + tracking


def value_noise(n: int, cells: int, rng: np.random.Generator) -> np.ndarray:
    g = rng.random((cells, cells))
    xs = np.linspace(0, cells, n, endpoint=False)
    i0 = np.floor(xs).astype(int) % cells
    i1 = (i0 + 1) % cells
    f = xs - np.floor(xs)
    t = f * f * (3.0 - 2.0 * f)
    return (
        g[np.ix_(i0, i0)] * (1 - t)[:, None] * (1 - t)[None, :]
        + g[np.ix_(i0, i1)] * (1 - t)[:, None] * t[None, :]
        + g[np.ix_(i1, i0)] * t[:, None] * (1 - t)[None, :]
        + g[np.ix_(i1, i1)] * t[:, None] * t[None, :]
    )


def fbm_tile(n: int, base: int, octaves: int, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    tot = np.zeros((n, n), dtype=np.float32)
    amp, norm = 0.55, 0.0
    for o in range(octaves):
        tot += amp * value_noise(n, base * (2 ** o), rng)
        norm += amp
        amp *= 0.5
    return tot / norm


def save_normal(path: Path, h: np.ndarray, strength: float):
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * strength
    nz = np.ones_like(h)
    ln = np.sqrt(dx * dx + dy * dy + nz * nz)
    nrm = np.stack([-dx / ln * 0.5 + 0.5, -dy / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5], axis=-1)
    Image.fromarray(np.clip(nrm * 255.0, 0, 255).astype(np.uint8)).save(path)


def make_canon_station_sign(filename: str, badge_txt: str, main_zh: str, sub_en: str, left_dir: str, right_dir: str, weathered: bool):
    """White-and-railway-blue rural enamel signboard with top-right red oval station badge."""
    w, h = 1024, 384
    img = Image.new("RGB", (w, h), (236, 234, 226))
    draw = ImageDraw.Draw(img)

    # Bottom railway blue band (36% height)
    band_y = 248
    draw.rectangle([0, band_y, w, h], fill=(22, 66, 118))
    draw.line([(0, band_y), (w, band_y)], fill=(18, 46, 82), width=4)

    # Outer steel border
    draw.rounded_rectangle([10, 10, w - 10, h - 10], radius=14, outline=(36, 44, 56), width=8)

    # Top-left stylized winged railway emblem
    em_x, em_y = 78, 72
    draw.polygon([(em_x - 38, em_y - 6), (em_x + 38, em_y - 6), (em_x + 24, em_y + 8), (em_x - 24, em_y + 8)], fill=(26, 72, 130))
    draw.ellipse([em_x - 16, em_y - 16, em_x + 16, em_y + 16], fill=(236, 234, 226), outline=(26, 72, 130), width=4)
    draw.ellipse([em_x - 6, em_y - 6, em_x + 6, em_y + 6], fill=(185, 42, 36))

    # Top-right red oval badge ("雾1" / "雾2")
    bx0, by0, bx1, by1 = w - 156, 30, w - 34, 104
    draw.ellipse([bx0, by0, bx1, by1], fill=(176, 34, 28), outline=(242, 236, 225), width=3)
    draw.text(((bx0 + bx1) * 0.5, (by0 + by1) * 0.5), badge_txt, font=load_font(42), fill=(250, 248, 244), anchor="mm")

    # Station names & directional arrows
    draw_centered_text(draw, (w * 0.5, 102), main_zh, load_font(118), (22, 28, 38), tracking=32.0)
    draw_centered_text(draw, (w * 0.5, 200), sub_en, load_font(40), (36, 48, 64), tracking=3.0)

    f_dir = load_font(38)
    draw.text((46, 316), left_dir, font=f_dir, fill=(242, 246, 250), anchor="lm")
    draw.text((w - 46, 316), right_dir, font=f_dir, fill=(242, 246, 250), anchor="rm")

    # Subtle surface grain & optional chipped/rust weathering (for Chashan)
    arr = np.asarray(img, dtype=np.float32)
    rng = np.random.default_rng(hash(filename) & 0xFFFFFFFF)
    noise = fbm_tile(1024, 16, 4, 71)[:h, :w]
    arr *= (0.95 + 0.08 * noise[..., None])
    if weathered:
        yy, xx = np.mgrid[0:h, 0:w]
        edge_d = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
        rust = np.clip((18.0 - edge_d) / 18.0 + (noise - 0.62) * 1.4, 0.0, 1.0) * (noise > 0.56)
        rust_col = np.array([108.0, 72.0, 48.0])
        arr = arr * (1.0 - 0.55 * rust[..., None]) + rust_col * (0.55 * rust[..., None])
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).save(TEX_DIR / filename)


def make_gable_plaque(filename: str):
    w, h = 512, 256
    img = Image.new("RGB", (w, h), (186, 178, 162))
    draw = ImageDraw.Draw(img)
    draw.rectangle([10, 10, w - 10, h - 10], outline=(76, 72, 66), width=8)
    draw_centered_text(draw, (w * 0.5, h * 0.5), "雾 峰", load_font(124), (34, 34, 38), tracking=22.0)
    arr = np.asarray(img, dtype=np.float32)
    n = fbm_tile(512, 8, 4, 19)[:h, :w]
    arr *= (0.86 + 0.22 * n[..., None])
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).save(TEX_DIR / filename)


def make_timetable(filename: str):
    n = 512
    img = Image.new("RGB", (n, n), (228, 220, 198))
    draw = ImageDraw.Draw(img)
    draw.rectangle([12, 12, n - 12, n - 12], outline=(62, 46, 32), width=12)
    draw.rectangle([30, 30, n - 30, 95], fill=(26, 62, 104))
    draw.text((n * 0.5, 62), "雾峰线运行时刻表", font=load_font(34), fill=(246, 248, 250), anchor="mm")
    rows = [
        ("车次", "雾峰村", "茶山", "矿区"),
        ("101", "06:30", "06:44", "07:12"),
        ("102", "09:15", "09:00", "08:30"),
        ("103", "13:40", "13:54", "14:22"),
        ("104", "17:20", "17:05", "16:35"),
    ]
    y0 = 128
    for i, r in enumerate(rows):
        y = y0 + i * 70
        draw.line([(34, y + 32), (n - 34, y + 32)], fill=(120, 112, 96), width=2)
        col = (28, 30, 34) if i == 0 else (48, 52, 58)
        for j, cell in enumerate(r):
            x = 76 + j * 116
            draw.text((x, y), cell, font=load_font(24), fill=col, anchor="mm")
    img.save(TEX_DIR / filename)


def make_wayside_signs():
    # 1. Whistle sign "鸣" (white diamond/plate with crisp black char)
    w, h = 512, 512
    img = Image.new("RGB", (w, h), (240, 238, 230))
    d = ImageDraw.Draw(img)
    d.rectangle([18, 18, w - 18, h - 18], outline=(24, 26, 30), width=16)
    d.text((w * 0.5, h * 0.5), "鸣", font=load_font(270), fill=(20, 22, 26), anchor="mm")
    img.save(TEX_DIR / "wf_sign_whistle.png")

    # 2. Speed limit 45 km/h
    img = Image.new("RGB", (w, h), (242, 240, 234))
    d = ImageDraw.Draw(img)
    d.ellipse([26, 26, w - 26, h - 26], fill=(244, 242, 236), outline=(196, 34, 28), width=38)
    d.text((w * 0.5, h * 0.5), "45", font=load_font(220), fill=(22, 24, 28), anchor="mm")
    img.save(TEX_DIR / "wf_sign_speed45.png")

    # 3. End speed limit
    img = Image.new("RGB", (w, h), (242, 240, 234))
    d = ImageDraw.Draw(img)
    d.ellipse([26, 26, w - 26, h - 26], fill=(244, 242, 236), outline=(54, 58, 64), width=32)
    d.text((w * 0.5, h * 0.5), "45", font=load_font(200), fill=(110, 114, 120), anchor="mm")
    d.line([(105, h - 105), (w - 105, 105)], fill=(34, 36, 40), width=36)
    img.save(TEX_DIR / "wf_sign_speed_end.png")

    # 4. Grade signs (+12 permil / 420m, +7 permil / 460m)
    for fname, arrow, val, dist_m in [
        ("wf_sign_grade_up12.png", "↑", "12‰", "420m"),
        ("wf_sign_grade_up7.png", "↑", "7‰", "460m"),
    ]:
        iw, ih = 512, 256
        im = Image.new("RGB", (iw, ih), (240, 238, 232))
        dd = ImageDraw.Draw(im)
        dd.rectangle([8, 8, iw - 8, ih - 8], outline=(24, 26, 30), width=10)
        dd.line([(iw * 0.5, 16), (iw * 0.5, ih - 16)], fill=(24, 26, 30), width=6)
        dd.text((iw * 0.25, ih * 0.5), f"{arrow}{val}", font=load_font(78), fill=(20, 22, 26), anchor="mm")
        dd.text((iw * 0.75, ih * 0.5), dist_m, font=load_font(68), fill=(20, 22, 26), anchor="mm")
        im.save(TEX_DIR / fname)

    # 5. Curve element board at K2+100 (deficient cant)
    iw, ih = 512, 256
    im = Image.new("RGB", (iw, ih), (240, 238, 230))
    dd = ImageDraw.Draw(im)
    dd.rectangle([8, 8, iw - 8, ih - 8], outline=(28, 56, 98), width=10)
    dd.text((iw * 0.5, 82), "R=300  l=460m", font=load_font(54), fill=(20, 24, 32), anchor="mm")
    dd.text((iw * 0.5, 174), "超高 50 (设80) mm", font=load_font(46), fill=(182, 34, 28), anchor="mm")
    im.save(TEX_DIR / "wf_sign_curve_k2100.png")


def make_clock_face():
    n = 512
    c = n * 0.5
    img = Image.new("RGB", (n, n), (242, 234, 212))
    yy, xx = np.mgrid[0:n, 0:n]
    rr = np.sqrt((xx - c) ** 2 + (yy - c) ** 2) / c
    shade = np.clip(1.0 - 0.14 * (rr ** 2.2), 0.78, 1.0)[..., None]
    img = Image.fromarray(np.clip(np.asarray(img, dtype=np.float32) * shade, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    d.ellipse([16, 16, n - 16, n - 16], outline=(38, 40, 44), width=8)
    d.ellipse([30, 30, n - 30, n - 30], outline=(85, 76, 62), width=2)
    for m in range(60):
        ang = np.deg2rad(m * 6.0 - 90.0)
        is_hr = (m % 5 == 0)
        r_out, r_in = c - 36, c - (64 if is_hr else 50)
        d.line([(c + np.cos(ang) * r_in, c + np.sin(ang) * r_in), (c + np.cos(ang) * r_out, c + np.sin(ang) * r_out)],
               fill=(30, 32, 36), width=6 if is_hr else 2)
    f_num = load_font(38)
    for h_idx in range(1, 13):
        ang = np.deg2rad(h_idx * 30.0 - 90.0)
        d.text((c + np.cos(ang) * (c - 94), c + np.sin(ang) * (c - 94)), str(h_idx), font=f_num, fill=(28, 30, 34), anchor="mm")
    d.text((c, c + 68), "WUFENG RAILWAY", font=load_font(18), fill=(90, 84, 72), anchor="mm")
    d.ellipse([c - 12, c - 12, c + 12, c + 12], fill=(35, 36, 40))
    img.save(TEX_DIR / "wf_clock_face.png")


def make_architectural_pbr(n: int = 512):
    # 1. Weathered red-and-grey brick masonry (Chashan two-story station & Laochen depot)
    rows, cols = 12, 6
    yy, xx = np.mgrid[0:n, 0:n]
    v = yy / float(n)
    u = xx / float(n)
    ry = np.floor(v * rows).astype(int) % rows
    u_shift = np.where(ry % 2 == 1, 0.5 / cols, 0.0)
    u_sc = np.mod(u + u_shift, 1.0) * cols
    v_sc = v * rows
    rx = np.floor(u_sc).astype(int) % cols
    fu = u_sc - np.floor(u_sc)
    fv = v_sc - np.floor(v_sc)
    mortar = (fu < 0.06) | (fu > 0.94) | (fv < 0.11) | (fv > 0.89)
    rng = np.random.default_rng(1962)
    b_tone = rng.random((rows, cols))
    b_type = rng.random((rows, cols))
    noise = fbm_tile(n, 8, 4, 211)
    brick_h = np.where(mortar, 0.15, 0.55 + 0.25 * np.minimum(np.minimum(fu, 1 - fu) * 8, np.minimum(fv, 1 - fv) * 6)) + 0.18 * noise

    red_c = np.array([0.56, 0.27, 0.20])
    grey_c = np.array([0.42, 0.39, 0.36])
    brick_c = np.where(b_type[ry, rx, None] > 0.26, red_c, grey_c) * (0.78 + 0.36 * b_tone[ry, rx, None])
    mortar_c = np.array([0.52, 0.50, 0.46])
    rgb_brick = np.where(mortar[..., None], mortar_c, brick_c) * (0.85 + 0.26 * noise[..., None])
    Image.fromarray(np.clip(rgb_brick * 255.0, 0, 255).astype(np.uint8)).save(TEX_DIR / "wf_brick_base.png")
    save_normal(TEX_DIR / "wf_brick_nrm.png", brick_h, 4.2)

    # 2. Terracotta clay roof tiles (Wufeng Station hero look)
    wave = 0.5 + 0.5 * np.sin(u * np.pi * 24.0)
    row_v = np.mod(v * 10.0, 1.0)
    lip = np.where(row_v < 0.14, 0.35, 1.0)
    nt = fbm_tile(n, 8, 4, 307)
    ht = wave * 0.55 + (1.0 - row_v) * 0.35 + 0.10 * nt
    c0 = np.array([0.54, 0.25, 0.16])
    c1 = np.array([0.74, 0.37, 0.23])
    rgb_tile = (c0 * (1 - wave[..., None]) + c1 * wave[..., None]) * lip[..., None] * (0.84 + 0.28 * nt[..., None])
    Image.fromarray(np.clip(rgb_tile * 255.0, 0, 255).astype(np.uint8)).save(TEX_DIR / "wf_terracotta_base.png")
    save_normal(TEX_DIR / "wf_terracotta_nrm.png", ht, 4.8)

    # 3. Weathered grey-buff stone masonry blocks (Wufeng Station walls)
    s_rows, s_cols = 7, 4
    s_ry = np.floor(v * s_rows).astype(int) % s_rows
    su_sh = np.where(s_ry % 2 == 1, 0.5 / s_cols, 0.0)
    su_sc = np.mod(u + su_sh, 1.0) * s_cols
    sv_sc = v * s_rows
    s_rx = np.floor(su_sc).astype(int) % s_cols
    sfu, sfv = su_sc - np.floor(su_sc), sv_sc - np.floor(sv_sc)
    smort = (sfu < 0.05) | (sfu > 0.95) | (sfv < 0.08) | (sfv > 0.92)
    st_rng = np.random.default_rng(409)
    st_var = st_rng.random((s_rows, s_cols))
    ns = fbm_tile(n, 10, 4, 419)
    sh = np.where(smort, 0.14, 0.52 + 0.30 * np.minimum(np.minimum(sfu, 1 - sfu) * 8, np.minimum(sfv, 1 - sfv) * 6)) + 0.20 * ns
    sb0 = np.array([0.52, 0.50, 0.45])
    sb1 = np.array([0.66, 0.62, 0.54])
    scol = (sb0 * (1 - st_var[s_ry, s_rx, None]) + sb1 * st_var[s_ry, s_rx, None])
    rgb_stone = np.where(smort[..., None], np.array([0.36, 0.35, 0.32]), scol) * (0.86 + 0.26 * ns[..., None])
    Image.fromarray(np.clip(rgb_stone * 255.0, 0, 255).astype(np.uint8)).save(TEX_DIR / "wf_stone_block_base.png")
    save_normal(TEX_DIR / "wf_stone_block_nrm.png", sh, 4.2)


def make_ballast_and_water(n: int = 512):
    rng = np.random.default_rng(20261128)
    h = np.zeros((n, n), dtype=np.float32)
    tone_var = np.zeros((n, n), dtype=np.float32)
    yy, xx = np.mgrid[0:n, 0:n]
    for cells, weight, seed in [(18, 0.55, 1), (34, 0.32, 2), (68, 0.13, 3)]:
        crng = np.random.default_rng(seed)
        pts = crng.random((cells, cells, 2)) * 0.72 + 0.14
        stone_shade = crng.random((cells, cells))
        gx, gy = xx * (cells / n), yy * (cells / n)
        ix0, iy0 = np.floor(gx).astype(int), np.floor(gy).astype(int)
        best_d2 = np.full((n, n), 1e9, dtype=np.float32)
        best_shade = np.zeros((n, n), dtype=np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                cx, cy = (ix0 + dx) % cells, (iy0 + dy) % cells
                px = (ix0 + dx) + pts[cy, cx, 0]
                py = (iy0 + dy) + pts[cy, cx, 1]
                d2 = (gx - px) ** 2 + (gy - py) ** 2
                mask = d2 < best_d2
                best_d2 = np.where(mask, d2, best_d2)
                best_shade = np.where(mask, stone_shade[cy, cx], best_shade)
        h += np.clip(1.0 - np.sqrt(best_d2) * 1.15, 0.0, 1.0) * weight
        tone_var += best_shade * weight

    micro = value_noise(n, 96, rng)
    height = np.clip(h * 0.82 + micro * 0.18, 0.0, 1.0)
    stone_lum = 0.28 + 0.20 * tone_var + 0.10 * height + 0.05 * micro
    warm = np.where(tone_var[..., None] > 0.56, np.array([1.04, 0.99, 0.92]), np.array([0.92, 0.94, 0.97]))
    Image.fromarray(np.clip(stone_lum[..., None] * warm * 255.0, 0, 255).astype(np.uint8)).save(TEX_DIR / "wf_ballast_base.png")
    save_normal(TEX_DIR / "wf_ballast_nrm.png", height, 4.4)

    # 2. Concrete sleeper texture (cohesive weathered medium-grey concrete, avoids harsh Moire contrast)
    sl_n = fbm_tile(n, 10, 4, 521)
    sl_grain = value_noise(n, 64, np.random.default_rng(523))
    sl_v = yy / float(n)
    edge_hi = np.clip(1.0 - np.abs(sl_v - 0.5) * 0.30, 0.86, 1.02)
    sl_lum = (0.44 + 0.10 * sl_n + 0.05 * sl_grain) * edge_hi
    sl_rgb = np.stack([sl_lum * 0.98, sl_lum * 0.97, sl_lum * 0.94], axis=-1)
    Image.fromarray(np.clip(sl_rgb * 255.0, 0, 255).astype(np.uint8)).save(TEX_DIR / "wf_sleeper_base.png")
    save_normal(TEX_DIR / "wf_sleeper_nrm.png", sl_n * 0.65 + sl_grain * 0.35, 2.6)

    # 3. Steel rail texture (bright brushed silver-steel with subtle longitudinal polish)
    r_streak = value_noise(n, 32, np.random.default_rng(601)) * 0.4 + fbm_tile(n, 6, 3, 607) * 0.6
    r_lum = 0.54 + 0.22 * r_streak
    r_rgb = np.stack([r_lum * 0.96, r_lum * 0.97, r_lum * 1.02], axis=-1)
    Image.fromarray(np.clip(r_rgb * 255.0, 0, 255).astype(np.uint8)).save(TEX_DIR / "wf_rail_base.png")
    save_normal(TEX_DIR / "wf_rail_nrm.png", r_streak, 1.8)

    wrng = np.random.default_rng(7711)
    flow = np.sin((yy / n) * np.pi * 14.0 + value_noise(n, 10, wrng) * 5.0) * 0.15 + value_noise(n, 24, wrng) * 0.55 + value_noise(n, 48, wrng) * 0.30
    save_normal(TEX_DIR / "wf_water_nrm.png", flow, 2.6)


def main():
    make_canon_station_sign("wf_sign_wufeng.png", "雾1", "雾 峰", "Wufeng", "← 县城方向", "茶山 8km →", weathered=False)
    make_canon_station_sign("wf_sign_chashan.png", "雾2", "茶 山", "Chashan", "← 雾峰 8km", "松桥 7km →", weathered=True)
    make_gable_plaque("wf_sign_wufeng_wall.png")
    make_timetable("wf_timetable.png")
    make_wayside_signs()
    make_clock_face()
    make_architectural_pbr()
    make_ballast_and_water()
    print("WUFENG_TEXTURES_OK dir=" + str(TEX_DIR))


if __name__ == "__main__":
    main()
