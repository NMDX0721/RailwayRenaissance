"""E1.2-E2-A figures: marker ownership map (rest + closed with fixed-vertex trails) on the Unity renders of D0, and 3D track plots (head-local axes). PIL only."""
import json, numpy as np
from PIL import Image, ImageDraw, ImageFont
EC = np.array([-0.0481, 1.5451, 0.0595]); T0 = np.array([-0.050, 1.546, 0.085])
M = json.load(open("tools/SuiyueHairV2/e12e2/diag.json")); font = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
exec(open("tools/SuiyueHairV2/e11/geom.py", encoding="utf-8").read().replace("\nmain()\n", "\n"))
ids, T, cls, S = load("D0")
VIEWS_ = {"F": (T0, 0, 8.0, "chkF", 600), "L45": (T0, 45, 8.0, "chkL45", 600), "Side": (T0, 85, 8.0, "chkSide", 600), "CI": (np.array([-0.032, 1.549, 0.085]), 0, 3.2, "chkCI", 600), "CO": (np.array([-0.064, 1.556, 0.085]), 0, 3.2, "chkCO", 600)}
def project(Pw, view, size):
    t, yaw, fov, _, _ = VIEWS_[view]; a = np.radians(yaw)
    dirv = np.array([-np.sin(a), 0, np.cos(a)]) if False else np.array([np.sin(-a), 0, np.cos(-a)])   # Quaternion.Euler(0,-yaw,0) * forward
    cam = t + dirv * 0.5; fwd = -dirv; up = np.array([0, 1.0, 0]); right = np.cross(up, fwd); right /= np.linalg.norm(right); up2 = np.cross(fwd, right)
    v = Pw - cam; z = v @ fwd; th = np.tan(np.radians(fov / 2))
    return np.stack([size / 2 + (v @ right) / (z * th) * size / 2, size / 2 - (v @ up2) / (z * th) * size / 2], 1)
COL = {"hinge": (255, 0, 255), "upper": (60, 120, 255), "lower": (0, 190, 80), "wall": (255, 150, 0), "lash": (255, 40, 40), "eye": (0, 200, 220)}
def kind(nm): return "hinge" if "hinge_skin" in nm else "upper" if "upper_margin" in nm else "lower" if "lower_margin" in nm else "wall" if ("end_wall" in nm or "E1.2-E1" in nm) else "lash" if "lash" in nm else "eye"
def draw_view(view, state, trails, use_open_pos=False):
    nm_img = f"Library/E12E/shots/D0_{VIEWS_[view][3]}_{state}.png"; im = Image.open(nm_img).convert("RGB"); d = ImageDraw.Draw(im); sz = im.size[0]
    names = [n for n in M["markers"] if not n.startswith("E1.2-E1")]
    for nm in names:
        k = M["markers"][nm]["dump_index"]; kd = kind(nm)
        path = [EC + (S[f"B{p}"][k]) / 1000 for p in range(0, 101, 5)]
        if view in ("CI", "CO") and (("inner" in nm) != (view == "CI")): continue
        pts = project(np.array(path), view, sz)
        if trails: d.line([tuple(p) for p in pts], fill=COL[kd], width=2)
        p = pts[0 if state == "0" else -1]; r = 6 if view in ("CI", "CO") else 4
        d.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], outline=COL[kd], width=2)
    return im
if __name__ == "__main__":
    # ownership map: rest (top) and 100 % with trails (bottom); F, L45, Side overview and the two corner close-ups
    views = ["F", "L45", "Side", "CI", "CO"]; sz = 500
    f = Image.new("RGB", (sz * len(views), sz * 2 + 120), "white"); d = ImageDraw.Draw(f)
    for j, v in enumerate(views):
        for r, (st, tr) in enumerate((("0", False), ("100", True))):
            f.paste(draw_view(v, st, tr).resize((sz, sz), Image.LANCZOS), (j * sz, r * sz))
            d.rectangle([j * sz, r * sz, j * sz + 190, r * sz + 22], fill=(0, 0, 0)); d.text((j * sz + 5, r * sz + 3), f"D0 {v}  Blink {st}%" + ("  + trails" if tr else ""), fill=(255, 255, 0), font=font(15))
    y = sz * 2 + 8
    leg = [("hinge", "skin hinge corner (upper/lower motion cross zero)"), ("upper", "upper margin vertex next to hinge"), ("lower", "lower margin vertex next to hinge"), ("wall", "end-wall top = the point E1.2-D/E1 called 'corner'"), ("lash", "lash ribbon ends (top/bottom row)"), ("eye", "visible eyeball end")]
    for i, (k, t) in enumerate(leg):
        x = 12 + (i % 3) * 820; yy = y + (i // 3) * 30; d.ellipse([x, yy, x + 14, yy + 14], outline=COL[k], width=3); d.text((x + 22, yy - 1), t, fill="black", font=font(18))
    d.text((12, y + 66), "Unity renders of the lab mesh D0, real URP materials, hair off. Circles are FIXED vertices of the lab mesh projected with the render camera; trails = their positions at Blink 0,5,..100 %. Camera: Unity left-handed, screen right = character-left outwards (outer side of this eye).", fill="black", font=font(15))
    f.save("tools/SuiyueHairV2/e12e2/boards/corner_map.jpg", quality=92)
    # 3D tracks in head-local axes
    W, H = 1500, 900; im = Image.new("RGB", (W, H), "white"); d = ImageDraw.Draw(im); ws = np.arange(0, 101, 5)
    mk = [n for n in M["markers"] if "visible_eyeball" not in n and not n.startswith("E1.2-E1 'outer") ]
    comp = ["Right", "Up", "Forward"]
    def panel(x0, y0, w, h, c, xs_label):
        d.rectangle([x0, y0, x0 + w, y0 + h], outline=(180, 180, 180)); lo, hi = (-13, 3) if c == 1 else (-3, 3)
        Y = lambda v: y0 + h - (v - lo) / (hi - lo) * h; X = lambda wv: x0 + wv / 100 * w
        for v in range(int(lo), int(hi) + 1, 1 if c != 1 else 2): d.line([(x0, Y(v)), (x0 + w, Y(v))], fill=(235, 235, 235)); d.text((x0 - 28, Y(v) - 7), f"{v}", fill="black", font=font(12))
        d.text((x0 + 4, y0 + 4), f"head-local {comp[c]} displacement (mm) vs Blink weight", fill="black", font=font(14))
        for nm in mk:
            tr = np.array(M["markers"][nm]["track_head_local_RUF"]); col = COL[kind(nm)]; dash = "outer" in nm
            pts = [(X(w_), Y(v)) for w_, v in zip(ws, tr[:, c])]
            if dash:
                for i in range(0, len(pts) - 1, 2): d.line([pts[i], pts[i + 1]], fill=col, width=3)
            else: d.line(pts, fill=col, width=3)
    for c in range(3): panel(60 + c * 480, 60, 420, 360, c, "")
    d.text((60, 14), "E1.2-E2-A  fixed-marker tracks, D0, Blink 0..100 % (solid = inner end, dashed = outer end; colours as in corner_map.jpg).  Head-local axes from the head bone: Right=(0.995,0.073,-0.065) Up=(-0.065,0.991,0.114) Forward=(0.073,-0.109,0.991)", fill="black", font=font(14))
    # end-wall profile: rest y vs D_y along the margin at both ends
    for j, side in enumerate(("inner", "outer")):
        x0, y0, w, h = 60 + j * 720, 500, 660, 330; pr = np.array(M["end_wall_profile_rest_y_vs_D_y"][side]); d.rectangle([x0, y0, x0 + w, y0 + h], outline=(180, 180, 180))
        lo, hi = -15, 7; Y = lambda v: y0 + h - (v - lo) / (hi - lo) * h; ylo, yhi = -8, 13; X = lambda v: x0 + (v - ylo) / (yhi - ylo) * w
        for v in range(-14, 8, 2): d.line([(x0, Y(v)), (x0 + w, Y(v))], fill=(235, 235, 235)); d.text((x0 - 30, Y(v) - 7), f"{v}", fill="black", font=font(12))
        for v in range(-8, 14, 2): d.text((X(v) - 6, y0 + h + 4), f"{v}", fill="black", font=font(12))
        for yv, dv in pr: d.ellipse([X(yv) - 3, Y(dv) - 3, X(yv) + 3, Y(dv) + 3], fill=(60, 60, 60))
        d.text((x0 + 4, y0 + 4), f"{side} end of the opening: margin vertices, Blink-100 vertical motion (mm, y axis) vs rest height (mm, x axis)", fill="black", font=font(14))
    im.save("tools/SuiyueHairV2/e12e2/boards/corner_tracks.png")
