"""H2-B2 evidence figures (renders + Unity-posed geometry). python figures.py [renders|lights|geometry]"""
import sys, json, math
sys.path.insert(0, "tools/SuiyueHairV2/e12h1"); sys.path.insert(0, "tools/SuiyueHairV2/e12h2b")
import numpy as np
from PIL import Image, ImageDraw, ImageFont
import lib
from lib import load, EC
from layers import classify
from metrics import box

OUT = "tools/SuiyueHairV2/e12h2b"; B = OUT + "/boards/"; SH = "Library/E12H2B/shots"; LT = "Library/E12H2B/lights"
F = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 15); FS = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 13)
FOUR = [("F2（基线）", "F2"), ("H2-B1（对照）", "B1"), ("H2-B2-0（去裙边）", "B20"), ("H2-B2-4（延长+优化）", "B24")]
ANG = {0: "正面", 45: "外侧45°", 75: "外侧75°", -45: "内侧45°", -55: "内侧55°", -60: "内侧60°", -70: "内侧70°"}

def crop(path, yaw, w=250, h=330):
    m = box(yaw, "wide"); ys, xs = np.nonzero(m); cx = int(np.clip((xs.min() + xs.max()) // 2, w // 2, 700 - w // 2)); cy = int(np.clip((ys.min() + ys.max()) // 2, h // 2, 700 - h // 2))
    return Image.open(path).convert("RGB").crop((cx - w // 2, cy - h // 2, cx + w // 2, cy + h // 2))

def board(fn, title, rows, cols, path, scale=1.0, left=150):
    """rows: (label, state, yaw); cols: (label, variant); path(variant, state, yaw)"""
    W, H = int(250 * scale), int(330 * scale)
    cv = Image.new("RGB", (left + (W + 4) * len(cols), 52 + (H + 4) * len(rows)), "white"); d = ImageDraw.Draw(cv); d.text((8, 4), title, fill="black", font=F)
    for j, (cl, _) in enumerate(cols): d.text((left + j * (W + 4) + 4, 28), cl, fill=(150, 20, 110), font=FS)
    for i, (rl, s, y) in enumerate(rows):
        d.text((6, 52 + i * (H + 4) + H // 2 - 20), rl.replace("|", "\n"), fill="black", font=F)
        for j, (_, v) in enumerate(cols): cv.paste(crop(path(v, s, y), y).resize((W, H), Image.LANCZOS), (left + j * (W + 4), 52 + i * (H + 4)))
    cv.save(B + fn, quality=90)

def R(rows): return [(f"{ANG[y]}|{lab}", s, y) for lab, s, y in rows]

def renders():
    real = lambda v, s, y: f"{SH}/{v}_{s}_y{y}.png"; leak = lambda v, s, y: f"{SH}/leak_{v}_{s}_y{y}.png"
    board("four_open.jpg", "睁眼：四版本同机位（实际材质）", R([("睁眼", "W0_B0", y) for y in (0, 45, 75, -45, -60, -70)]), FOUR, real, 0.85)
    board("four_wide.jpg", "瞪眼（经 G2c）", R([("瞪眼85", "W85_B0", 0), ("瞪眼100", "W100_B0", 45), ("瞪眼100", "W100_B0", -45), ("瞪眼85", "W85_B0", -60)]), FOUR, real, 0.85)
    board("four_half.jpg", "半闭", R([("Blink50", "W0_B50", y) for y in (0, 45, -45, -60)] + [("Blink75", "W0_B75", y) for y in (0, -60)]), FOUR, real, 0.85)
    board("four_closed.jpg", "闭眼与表情组合", R([("Blink100", "W0_B100", 0), ("Blink100", "W0_B100", 45), ("Blink100", "W0_B100", -45), ("Smile+B50", "Smile44_B50", 0), ("Smile+B50", "Smile44_B50", 45)]), FOUR, real, 0.85)
    board("four_leaks.jpg", "诊断像素（关闭剔除）：红 = 视线第一个碰到背面，不等于游戏里看得见的洞",
          R([("睁眼", "W0_B0", -60), ("瞪眼85", "W85_B0", -60), ("Blink50", "W0_B50", -60), ("Blink75", "W0_B75", -60), ("睁眼", "W0_B0", -70), ("Blink50", "W0_B50", -45), ("Blink50", "W0_B50", 45)]), FOUR, leak, 0.85)
    nb = [("H2-B1", "B1"), ("H2-B1 关 Backing", "B1nb"), ("B2-4", "B24"), ("B2-4 关 Backing", "B24nb"), ("F2 关 Backing", "F2nb")]
    board("backing.jpg", "Backing 开/关", R([("睁眼", "W0_B0", -60), ("Blink50", "W0_B50", 0), ("Blink50", "W0_B50", -45), ("Blink75", "W0_B75", 45), ("瞪眼100", "W100_B0", 45)]), nb, real, 0.85)

def lights():
    for s, y in (("W0_B0", -45), ("W0_B0", 45), ("W0_B50", -60), ("W85_B0", 0)):
        rows = [(n, ln, y) for n, ln in (("原灯组", "base"), ("主光在外侧", "outer"), ("主光在内侧", "inner"), ("顶光", "top"), ("底光", "below"))]
        board(f"lights_{s}_y{y}.jpg", f"不同主光方向：{s} {ANG[y]}（实际材质）", rows, FOUR, lambda v, ln, yaw: f"{LT}/{ln}_{v}_{s}_y{yaw}.png", 0.85, 110)

# ---------------------------------------------------------------- geometry figures
COL = {"face": (120, 120, 120), "lid_up": (60, 120, 235), "lid_low": (200, 160, 0), "island": (255, 0, 255), "eyeball": (30, 160, 60), "eye_rest": (20, 90, 40),
       "lash": (240, 120, 0), "backing": (220, 30, 140), "crease": (120, 60, 30), "wall": (220, 20, 20), "fill": (0, 180, 200), "skirt": (130, 0, 170)}
NEW = ("wall", "fill", "skirt")

def geo(n):
    lib.LAB = "Library/E12H2B"; lib.SUB.update({6: "wall", 7: "fill", 8: "skirt"}); return classify(load(n))

def view(P, yaw):
    a = math.radians(yaw)
    return np.stack([P[:, 0] * math.cos(a) + P[:, 2] * math.sin(a), P[:, 1], -P[:, 0] * math.sin(a) + P[:, 2] * math.cos(a)], 1)

def canvas(m, state, yaw, fills, lines=True, size=(520, 820), scale=30, base=None, centre=(-11.0, 0.0)):
    """wireframe of skin + new faces near the outer corner; fills: tri index -> colour"""
    P = (m["states"][state] - EC) * 1000; q = view(P, yaw); T = q[m["tri"]]
    a = math.radians(yaw); cx = centre[0] * math.cos(a) - 3.0 * math.sin(a)
    pr = lambda p: (size[0] / 2 + (p[0] - cx) * scale, size[1] / 2 - (p[1] - centre[1]) * scale)
    im = Image.new("RGB", size, "white"); d = ImageDraw.Draw(im)
    keep = [i for i in range(len(T)) if np.linalg.norm(P[m["tri"][i]].mean(0)[:2] - (-11, 0)) < 20 and m["layer"][i] not in ("lash", "crease", "backing", "eyeball", "eye_rest")]
    for i in sorted(keep, key=lambda i: T[i][:, 2].mean()):
        new = m["layer"][i] in NEW
        d.polygon([pr(p) for p in T[i]], fill=fills.get(i, (base or (255, 210, 210)) if m["layer"][i] == "wall" else (205, 242, 246) if new else (248, 248, 248)), outline=((90, 90, 90) if base else COL[m["layer"][i]]) if new else (185, 185, 185))
    return im, pr, q

def grid(fn, title, cells, cols):
    W, H = cells[0][1].size; rows = (len(cells) + cols - 1) // cols
    cv = Image.new("RGB", (cols * (W + 6), 36 + rows * (H + 26)), "white"); d = ImageDraw.Draw(cv); d.text((8, 4), title, fill="black", font=F)
    for k, (lab, im) in enumerate(cells):
        x, y = (k % cols) * (W + 6), 36 + (k // cols) * (H + 26); d.text((x + 6, y), lab, fill=(150, 20, 110), font=F); cv.paste(im, (x, y + 22))
    cv.save(B + fn)

def section(m, state, y, scale=38, xr=(-21, -2), zr=(-15, 9)):
    P = (m["states"][state] - EC) * 1000; T = P[m["tri"]]
    W, H = int((xr[1] - xr[0]) * scale), int((zr[1] - zr[0]) * scale); im = Image.new("RGB", (W, H), "white"); d = ImageDraw.Draw(im)
    pr = lambda x, z: ((x - xr[0]) * scale, (zr[1] - z) * scale)
    for i in sorted(range(len(T)), key=lambda i: m["layer"][i] in NEW):
        t = T[i]; s = t[:, 1] - y
        if (s > 0).all() or (s < 0).all(): continue
        pts = []
        for a, b in ((0, 1), (1, 2), (2, 0)):
            if (s[a] > 0) != (s[b] > 0):
                q = t[a] + s[a] / (s[a] - s[b]) * (t[b] - t[a]); pts.append(pr(q[0], q[2]))
        if len(pts) == 2: d.line(pts, fill=COL[m["layer"][i]], width=4 if m["layer"][i] in NEW else 2)
    d.rectangle([0, 0, W - 1, H - 1], outline=(180, 180, 180)); d.line([10, H - 12, 10 + scale, H - 12], fill="black", width=3); d.text((12, H - 32), "1 mm", fill="black", font=FS)
    return im

def geometry():
    M = {n: geo(n) for n in ("F2", "B1", "B20", "B24r", "B24")}; J = json.load(open(OUT + "/geometry.json"))
    grid("wireframe.png", "线框（睁眼）：红=内壁 青=补面 紫=裙边",
         [(f"{lab} {ANG[y]}", canvas(M[n], "W0_B0", y, {})[0]) for y in (0, -45, 45) for n, lab in (("B1", "H2-B1"), ("B20", "B2-0"), ("B24", "B2-4"))], 3)
    for yy, fn, t in ((8.0, "section_upper.png", "y=+8 mm（上睑）"), (-12.5, "section_lower.png", "y=−12.5 mm（下睑延长段）"), (0.3, "section_hinge.png", "y=+0.3 mm（铰链高度）")):
        cells = [(f"{lab} {sl}", section(M[n], s, yy)) for n, lab in (("F2", "F2"), ("B1", "H2-B1"), ("B24", "B2-4")) for s, sl in (("W0_B0", "睁眼"), ("W0_B50", "Blink50"), ("W0_B75", "Blink75"), ("W0_B100", "闭眼"))]
        grid(fn, f"水平剖面 {t}：横向 x（左=外侧），纵向深度（上=朝脸外）。蓝=上睑 黄=下睑 绿=眼球盘 粉=Backing 红=内壁", cells, 4)
    # displacement of the new vertices, rest -> Blink 100
    cells = []
    for n, lab in (("B1", "H2-B1"), ("B24", "B2-4")):
        for y in (0, -45):
            m = M[n]; im, pr, _ = canvas(m, "W0_B0", y, {}); d = ImageDraw.Draw(im)
            a = view((m["states"]["W0_B0"] - EC) * 1000, y); b = view((m["states"]["W0_B100"] - EC) * 1000, y)
            for u in np.unique(m["tri"][np.isin(m["layer"], NEW)]):
                mag = float(np.linalg.norm(b[u] - a[u])); c = (int(min(255, mag * 14)), 60, int(max(0, 255 - mag * 14)))
                d.line([pr(a[u]), pr(b[u])], fill=c, width=1); d.ellipse([pr(b[u])[0] - 2, pr(b[u])[1] - 2, pr(b[u])[0] + 2, pr(b[u])[1] + 2], fill=c)
            cells.append((f"{lab} {ANG[y]}", im))
    grid("displacement.png", "新顶点位移（睁眼 → Blink100）：线 = 路径，点 = 闭眼位置；蓝→红 = 0→18 mm", cells, 4)
    # where the closed-eye problems are
    cells = []
    for n, lab in (("B1", "H2-B1"), ("B20", "B2-0"), ("B24r", "B2-4 未优化"), ("B24", "B2-4 优化后")):
        m = M[n]; r = J[n]["W0_B100"]; fills = {}
        rank = {"eyeball": (240, 150, 0), "wall_wall": (240, 150, 0), "own_lid": (240, 150, 0), "other": (240, 150, 0), "backing": (210, 170, 220), "other_lid": (150, 180, 240)}
        order = ["backing", "other_lid", "other", "own_lid", "wall_wall", "eyeball"]
        lay = m["layer"]
        kinds = {}
        for p, q in r["cross_pairs"]:
            if lay[q] in ("eyeball", "eye_rest"): c = "eyeball"
            elif lay[q] == "backing": c = "backing"
            elif lay[q] in NEW: c = "wall_wall"
            elif lay[q] in ("lid_up", "lid_low"):
                dy = ((m["states"]["W0_B100"] - m["states"]["W0_B0"]) * 1000)[m["tri"][p], 1]; mine = "lid_up" if dy.min() < -0.5 else "lid_low"
                c = "own_lid" if mine == lay[q] else "other_lid"
            else: c = "other"
            if p not in kinds or order.index(c) > order.index(kinds[p]): kinds[p] = c
        for p, c in kinds.items(): fills[p] = rank[c]
        for p in r["rotated_tris"]: fills[p] = (200, 0, 180)
        for y in (0, 45):
            im, pr, q = canvas(m, "W0_B100", y, fills, size=(520, 420), scale=42, base=(235, 235, 235), centre=(-15.5, -1.0)); d = ImageDraw.Draw(im)
            for i in r["collapsed_tris"]:
                c = pr(q[m["tri"][i]].mean(0)); d.ellipse([c[0] - 7, c[1] - 7, c[0] + 7, c[1] + 7], outline=(0, 0, 0), width=2)
            cells.append((f"{lab} {ANG[y]}", im))
    grid("closed_problems.png", "全闭：紫红=相对睁眼法线反向 橙=穿插（本侧眼睑/内壁/眼球盘/其他） 蓝=与对侧眼睑重叠 淡紫=与 Backing 圆圈=塌缩面", cells, 4)

if __name__ == "__main__":
    import os
    os.makedirs(B, exist_ok=True)
    for w in sys.argv[1:] or ["renders", "geometry", "lights"]: {"renders": renders, "geometry": geometry, "lights": lights}[w]()
