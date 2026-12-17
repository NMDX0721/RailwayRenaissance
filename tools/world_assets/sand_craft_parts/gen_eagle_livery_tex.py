"""
Generate clean, weathered naval-steel PBR texture set for WF_SandGunship_Eagle ("沙雕号"):
  1) Eagle_Hull_Livery_Albedo.png  (2048x2048: dark naval gunmetal-slate + charcoal chine + muted rust-red waterline + 边防 07)
  2) Eagle_Armor_Albedo.png        (1024x1024: neutral cool-grey welded warship steel plates + subtle oil/dust)
  3) Eagle_Armor_Roughness.png     (1024x1024: matte painted armor vs satin worn steel)
  4) Eagle_Armor_Bump.png          (1024x1024: clean recessed welded plate seams)
"""

import math
import os
import random
from PIL import Image, ImageDraw, ImageFilter, ImageFont

TEX_DIR = r"D:\Unity Project\RailwayRenaissance\Assets\Resources\Models\World\Textures\Eagle"
LIVERY_OUT = os.path.join(TEX_DIR, "Eagle_Hull_Livery_Albedo.png")
ARMOR_ALB_OUT = os.path.join(TEX_DIR, "Eagle_Armor_Albedo.png")
ARMOR_RGH_OUT = os.path.join(TEX_DIR, "Eagle_Armor_Roughness.png")
ARMOR_BMP_OUT = os.path.join(TEX_DIR, "Eagle_Armor_Bump.png")

W, H = 2048, 2048

ARMOR_STEEL_BASE = (228, 232, 234, 255)
HULL_NAVAL_SLATE = (112, 126, 118, 255)
HULL_UPPER_SLAB = (176, 184, 178, 255)
HULL_CHINE_DARK = (72, 82, 78, 255)
WATERLINE_RUST = (156, 44, 36, 255)
RED_STAR = (192, 32, 28, 255)
WHITE_STENCIL = (244, 246, 250, 255)
SUB_GOLD = (232, 184, 64, 255)
SEAM_DARK = (42, 48, 46, 255)


def load_font(path, size):
    try:
        return ImageFont.truetype(path, size)
    except Exception:
        return ImageFont.load_default()


def add_cloudy_weathering(img, seed=42, patch_count=70):
    """Apply subtle cloudy oil/dust mottling (no harsh black scratch dashes)."""
    rng = random.Random(seed)
    w, h = img.size
    ov = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(ov)
    for _ in range(patch_count):
        x = rng.randint(0, w)
        y = rng.randint(0, h)
        r = rng.randint(int(w * 0.04), int(w * 0.14))
        col = (20, 22, 24, rng.randint(8, 18)) if rng.random() < 0.6 else (120, 126, 130, rng.randint(6, 14))
        d.ellipse((x - r, y - r, x + r, y + r), fill=col)
    ov = ov.filter(ImageFilter.GaussianBlur(radius=max(10, w // 48)))
    return Image.alpha_composite(img, ov)


def build_armor_pbr_maps():
    """Build tileable 1024x1024 welded warship steel Albedo, Roughness & Bump maps."""
    sz = 1024
    rng = random.Random(2073)

    alb = Image.new("RGBA", (sz, sz), ARMOR_STEEL_BASE)
    rgh = Image.new("L", (sz, sz), 156)   # ~0.61 satin-matte naval paint
    bmp = Image.new("L", (sz, sz), 128)   # neutral mid-gray height

    da = ImageDraw.Draw(alb)
    dr = ImageDraw.Draw(rgh)
    db = ImageDraw.Draw(bmp)

    # Subtle tonal variation across large asymmetric welded hull plates (bright neutral base for tint multiply)
    plates = [
        (0, 0, sz, 480, (232, 236, 238, 255), 152),
        (0, 480, 580, sz, (222, 226, 228, 255), 162),
        (580, 480, sz, sz, (226, 230, 232, 255), 156),
    ]
    for (x0, y0, x1, y1, col, rv) in plates:
        da.rectangle((x0, y0, x1, y1), fill=col)
        dr.rectangle((x0, y0, x1, y1), fill=rv)

    # Subtle asymmetric 2px welded plate seams
    def seam(p0, p1):
        da.line([p0, p1], fill=(156, 162, 166, 255), width=2)
        db.line([p0, p1], fill=88, width=2)
        dr.line([p0, p1], fill=130, width=2)

    seam((0, 480), (sz, 480))
    seam((360, 0), (360, 480))
    seam((580, 480), (580, sz))

    # Soft cloudy oil/dust roughness variation
    rgh_ov = Image.new("L", (sz, sz), 156)
    dro = ImageDraw.Draw(rgh_ov)
    for _ in range(45):
        x = rng.randint(0, sz)
        y = rng.randint(0, sz)
        r = rng.randint(48, 160)
        dro.ellipse((x - r, y - r, x + r, y + r), fill=rng.randint(122, 188))
    rgh_ov = rgh_ov.filter(ImageFilter.GaussianBlur(radius=24))
    rgh = Image.blend(rgh, rgh_ov, 0.55)

    alb = add_cloudy_weathering(alb, seed=99, patch_count=55)
    bmp = bmp.filter(ImageFilter.GaussianBlur(radius=0.6))

    alb.save(ARMOR_ALB_OUT, "PNG")
    rgh.save(ARMOR_RGH_OUT, "PNG")
    bmp.save(ARMOR_BMP_OUT, "PNG")


def draw_red_star_emblem(size=144):
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = size * 0.5, size * 0.5
    d.ellipse((8, 8, size - 8, size - 8), fill=(26, 30, 34, 255), outline=WHITE_STENCIL, width=4)
    pts = []
    r_out, r_in = size * 0.33, size * 0.135
    for i in range(10):
        ang = -math.pi * 0.5 + i * math.pi / 5.0
        r = r_out if i % 2 == 0 else r_in
        pts.append((cx + r * math.cos(ang), cy + r * math.sin(ang)))
    d.polygon(pts, fill=RED_STAR, outline=WHITE_STENCIL)
    return im


def make_military_decal(font_cn, font_en):
    dw, dh = 620, 188
    im = Image.new("RGBA", (dw, dh), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    star = draw_red_star_emblem(138)
    im.paste(star, (10, 25), star)
    d.text((169, 19), "边防 07", font=font_cn, fill=(24, 28, 30, 200))
    d.text((166, 16), "边防 07", font=font_cn, fill=WHITE_STENCIL)
    d.rectangle((168, 96, 565, 101), fill=SUB_GOLD)
    d.text((172, 110), "BF-07  ARMORED GUNBOAT", font=font_en, fill=(24, 28, 30, 200))
    d.text((170, 108), "BF-07  ARMORED GUNBOAT", font=font_en, fill=SUB_GOLD)
    return im


def build_hull_livery():
    img = Image.new("RGBA", (W, H), HULL_NAVAL_SLATE)
    draw = ImageDraw.Draw(img)

    font_cn = load_font(r"C:\Windows\Fonts\msyhbd.ttc", 68)
    font_en = load_font(r"C:\Windows\Fonts\arialbd.ttf", 28)

    def u_to_x(u):
        return int(round(u * W))

    def v_to_y(v):
        return int(round((1.0 - v) * H))

    # Upper deck/shoulder titanium-slate counter-shading + crisp naval stripe separating upper deck from flank
    draw.rectangle((0, v_to_y(0.64), W, v_to_y(0.36)), fill=HULL_UPPER_SLAB)
    draw.rectangle((0, v_to_y(0.648), W, v_to_y(0.642)), fill=(228, 232, 236, 255))
    draw.rectangle((0, v_to_y(0.358), W, v_to_y(0.352)), fill=(228, 232, 236, 255))

    # Deep charcoal-steel lower chine & V-hull bottom (v < 0.21 and v > 0.79)
    draw.rectangle((0, 0, W, v_to_y(0.79)), fill=HULL_CHINE_DARK)
    draw.rectangle((0, v_to_y(0.21), W, H), fill=HULL_CHINE_DARK)

    # ONE thin muted maritime rust-crimson waterline stripe
    draw.rectangle((0, v_to_y(0.798), W, v_to_y(0.788)), fill=WATERLINE_RUST)
    draw.rectangle((0, v_to_y(0.212), W, v_to_y(0.202)), fill=WATERLINE_RUST)

    # Clean large welded hull plate seams
    for u_seam in (0.18, 0.42, 0.64, 0.86):
        xs = u_to_x(u_seam)
        draw.line([(xs, 0), (xs, H)], fill=SEAM_DARK, width=2)
    for v_seam in (0.24, 0.76):
        ys = v_to_y(v_seam)
        draw.line([(0, ys), (W, ys)], fill=SEAM_DARK, width=2)

    # Single-plane flat-panel placement for Red Star + "边防 07" + "BF-07" (zero crease across face)
    decal = make_military_decal(font_cn, font_en)
    decal = decal.resize((int(decal.width * 0.54), int(decal.height * 0.86)), Image.Resampling.LANCZOS)
    decal_l = decal.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    img.paste(decal_l, (u_to_x(0.725) - decal_l.width // 2, v_to_y(0.293) - decal_l.height // 2), decal_l)
    decal_r = decal.rotate(180, expand=True).transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    img.paste(decal_r, (u_to_x(0.725) - decal_r.width // 2, v_to_y(0.707) - decal_r.height // 2), decal_r)

    img = add_cloudy_weathering(img, seed=2073, patch_count=75)
    img.save(LIVERY_OUT, "PNG")


def main():
    os.makedirs(TEX_DIR, exist_ok=True)
    build_armor_pbr_maps()
    build_hull_livery()
    print(f"EAGLE_PBR_TEX_OK dir={TEX_DIR}")


if __name__ == "__main__":
    main()
