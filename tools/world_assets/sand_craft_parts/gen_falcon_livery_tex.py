"""
Generate 2048x2048 police livery texture for WF_SandShuttle_Falcon body:
UV convention (seam hidden along ventral bottom centerline):
  u = (y + 2.95) / 5.90        -> 0: tail, 1: nose
  v = 0.5 + atan2(x, z-cz)/2pi -> 0.5: dorsal top, 0.75: right(+X), 0.25: left(-X), 0/1: belly
PIL coordinates: px = u * W, py = (1 - v) * H.
"""

import math
import os
from PIL import Image, ImageDraw, ImageFont

OUT_PATH = r"D:\Unity Project\RailwayRenaissance\Assets\Resources\Models\World\Textures\Falcon\Falcon_Body_Livery_Albedo.png"
W, H = 2048, 2048

WHITE = (238, 241, 245, 255)
NAVY = (14, 32, 66, 255)
NAVY_DARK = (9, 20, 44, 255)
GOLD = (224, 174, 54, 255)
PANEL_LINE = (205, 212, 222, 255)


def load_font(path, size):
    try:
        return ImageFont.truetype(path, size)
    except Exception:
        return ImageFont.load_default()


def draw_shield_badge(size=220):
    """Draw a crisp gold-rimmed police shield badge with 5-point star."""
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = size * 0.5, size * 0.5
    # Outer gold shield polygon
    outer = [
        (cx - size * 0.38, cy - size * 0.36),
        (cx,               cy - size * 0.44),
        (cx + size * 0.38, cy - size * 0.36),
        (cx + size * 0.36, cy + size * 0.06),
        (cx + size * 0.20, cy + size * 0.30),
        (cx,               cy + size * 0.44),
        (cx - size * 0.20, cy + size * 0.30),
        (cx - size * 0.36, cy + size * 0.06),
    ]
    d.polygon(outer, fill=GOLD)
    # Inner navy shield
    inner = [(cx + (x - cx) * 0.84, cy + (y - cy) * 0.84) for (x, y) in outer]
    d.polygon(inner, fill=NAVY)
    # 5-point white star in center
    pts = []
    r_out, r_in = size * 0.19, size * 0.078
    for i in range(10):
        ang = -math.pi * 0.5 + i * math.pi / 5.0
        r = r_out if i % 2 == 0 else r_in
        pts.append((cx + r * math.cos(ang), cy + r * math.sin(ang)))
    d.polygon(pts, fill=WHITE)
    return im


def make_side_decal(font_cn, font_en):
    """Create readable left-to-right side door livery decal (transparent background)."""
    dw, dh = 760, 220
    im = Image.new("RGBA", (dw, dh), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    badge = draw_shield_badge(150)
    im.paste(badge, (10, 35), badge)
    d.text((178, 32), "交安警察", font=font_cn, fill=NAVY)
    d.text((180, 120), "POLICE  04", font=font_en, fill=NAVY_DARK)
    # Subtle gold accent bar under title
    d.rectangle((180, 108, 490, 114), fill=GOLD)
    return im


def main():
    os.makedirs(os.path.dirname(OUT_PATH), exist_ok=True)
    img = Image.new("RGBA", (W, H), WHITE)
    draw = ImageDraw.Draw(img)

    font_cn = load_font(r"C:\Windows\Fonts\msyhbd.ttc", 68)
    font_cn_hood = load_font(r"C:\Windows\Fonts\msyhbd.ttc", 78)
    font_en = load_font(r"C:\Windows\Fonts\arialbd.ttf", 44)

    def u_to_x(u):
        return int(round(u * W))

    def v_to_y(v):
        return int(round((1.0 - v) * H))

    # 1. Dark navy belly & lower skirt sweeping cleanly upward toward nose & tail
    # Belly region: v in [0, 0.16] and [0.84, 1.0] -> py in [1720, 2048] and [0, 328]
    draw.rectangle((0, 0, W, v_to_y(0.845)), fill=NAVY)
    draw.rectangle((0, v_to_y(0.155), W, H), fill=NAVY)

    # 2. Classic two-tone navy waist band + gold pinstripes on both flanks
    for v_center, sign in ((0.805, -1), (0.195, 1)):
        y_top = v_to_y(v_center + 0.026)
        y_bot = v_to_y(v_center - 0.026)
        draw.rectangle((u_to_x(0.10), y_top, u_to_x(0.88), y_bot), fill=NAVY)
        if sign < 0:
            draw.rectangle((u_to_x(0.10), y_bot + 4, u_to_x(0.88), y_bot + 12), fill=GOLD)
            b_y0, b_y1 = y_top - 28, y_top
        else:
            draw.rectangle((u_to_x(0.10), y_top - 12, u_to_x(0.88), y_top - 4), fill=GOLD)
            b_y0, b_y1 = y_bot, y_bot + 28

        n_blocks = 16
        x0, x1 = u_to_x(0.18), u_to_x(0.82)
        bw = (x1 - x0) / n_blocks
        for bi in range(n_blocks):
            col = NAVY if bi % 2 == 0 else WHITE
            draw.rectangle((int(x0 + bi * bw), b_y0, int(x0 + (bi + 1) * bw), b_y1), fill=col)

    # 3. Wide bold navy hood panel on nose (u = 0.74..0.95, v = 0.375..0.625 -> 0.415..0.585)
    hood_poly = [
        (u_to_x(0.74), v_to_y(0.625)),
        (u_to_x(0.95), v_to_y(0.585)),
        (u_to_x(0.95), v_to_y(0.415)),
        (u_to_x(0.74), v_to_y(0.375)),
    ]
    draw.polygon(hood_poly, fill=NAVY)
    draw.line([hood_poly[0], hood_poly[1]], fill=GOLD, width=10)
    draw.line([hood_poly[3], hood_poly[2]], fill=GOLD, width=10)

    # Hood badge + "警察" compensated for 1.65x cylindrical UV aspect ratio so it reads bold & broad
    hood_stamp = Image.new("RGBA", (320, 340), (0, 0, 0, 0))
    hd = ImageDraw.Draw(hood_stamp)
    hb = draw_shield_badge(190)
    hood_stamp.paste(hb, (65, 8), hb)
    hd.text((66, 208), "警 察", font=font_cn_hood, fill=WHITE)
    hood_rot = hood_stamp.rotate(-90, expand=True).transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    hood_scaled = hood_rot.resize((hood_rot.width, int(hood_rot.height * 1.55)), Image.Resampling.LANCZOS)
    img.paste(hood_scaled, (u_to_x(0.845) - hood_scaled.width // 2, v_to_y(0.50) - hood_scaled.height // 2), hood_scaled)

    # 4. Left & Right door decals positioned cleanly ahead of stub wing root & door handle (u = 0.73)
    decal = make_side_decal(font_cn, font_en)
    decal = decal.resize((int(decal.width * 0.58), int(decal.height * 0.86)), Image.Resampling.LANCZOS)
    decal_l = decal.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    img.paste(decal_l, (u_to_x(0.73) - decal_l.width // 2, v_to_y(0.242) - decal_l.height // 2), decal_l)
    decal_r = decal.rotate(180, expand=True).transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    img.paste(decal_r, (u_to_x(0.73) - decal_r.width // 2, v_to_y(0.758) - decal_r.height // 2), decal_r)

    # 5. Subtle fuselage panel seam lines for industrial realism
    for u_seam in (0.28, 0.45, 0.72):
        xs = u_to_x(u_seam)
        draw.line([(xs, v_to_y(0.83)), (xs, v_to_y(0.17))], fill=PANEL_LINE, width=3)

    img.save(OUT_PATH, "PNG")
    print(f"FALCON_LIVERY_TEX_OK {W}x{H} path={OUT_PATH}")


if __name__ == "__main__":
    main()
