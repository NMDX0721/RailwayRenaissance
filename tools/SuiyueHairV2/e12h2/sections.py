"""H2: horizontal sections through the outer corner (x = sideways, z = depth) and wireframes, F2 vs H2, from Unity-posed geometry."""
import sys
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
import numpy as np, math
from PIL import Image, ImageDraw, ImageFont
import lib
lib.LAB = "Library/E12H2"; lib.SUB.update({6: "wall", 7: "fill", 8: "skirt"})
from lib import load, EC
from layers import classify
F = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 15); B = "tools/SuiyueHairV2/e12h2/boards/"
COL = {"face": (120, 120, 120), "lid_up": (60, 120, 235), "lid_low": (200, 160, 0), "island": (255, 0, 255), "eyeball": (30, 160, 60), "eye_rest": (20, 90, 40),
       "lash": (240, 120, 0), "backing": (220, 30, 140), "crease": (120, 60, 30), "wall": (220, 20, 20), "fill": (0, 180, 200), "skirt": (130, 0, 170)}
M = {n: classify(load(n)) for n in ("F2", "H2")}

def section(name, state, y, scale=42, xr=(-21, -7), zr=(-15, 6)):
    m = M[name]; P = (m["states"][state] - EC) * 1000; T = P[m["tri"]]
    W, H = int((xr[1] - xr[0]) * scale), int((zr[1] - zr[0]) * scale); im = Image.new("RGB", (W, H), "white"); d = ImageDraw.Draw(im)
    pr = lambda x, z: ((x - xr[0]) * scale, (zr[1] - z) * scale)                  # front of the face is up
    order = sorted(range(len(T)), key=lambda i: m["layer"][i] in ("wall", "fill", "skirt"))
    for i in order:
        t = T[i]; s = t[:, 1] - y
        if (s > 0).all() or (s < 0).all(): continue
        pts = []
        for a, b in ((0, 1), (1, 2), (2, 0)):
            if (s[a] > 0) != (s[b] > 0):
                u = s[a] / (s[a] - s[b]); q = t[a] + u * (t[b] - t[a]); pts.append(pr(q[0], q[2]))
        if len(pts) == 2: d.line(pts, fill=COL[m["layer"][i]], width=4 if m["layer"][i] in ("wall", "fill", "skirt") else 2)
    d.rectangle([0, 0, W - 1, H - 1], outline=(180, 180, 180)); d.line([10, H - 14, 10 + scale, H - 14], fill="black", width=3); d.text((12, H - 34), "1 mm", fill="black", font=F)
    return im

def sheet(y, fn, title):
    states = [("睁眼", "W0_B0"), ("瞪眼85", "W85_B0"), ("Blink50", "W0_B50"), ("Blink75", "W0_B75"), ("闭眼", "W0_B100")]
    cells = [[section(n, s, y) for _, s in states] for n in ("F2", "H2")]
    W, H = cells[0][0].size; cv = Image.new("RGB", (60 + len(states) * (W + 4), 70 + 2 * (H + 4)), "white"); d = ImageDraw.Draw(cv); d.text((8, 4), title, fill="black", font=F)
    x = 8
    for k, c in (("面部", "face"), ("上睑", "lid_up"), ("下睑", "lid_low"), ("眼球盘", "eyeball"), ("Backing", "backing"), ("睫毛带", "lash"), ("新内壁", "wall"), ("补面", "fill"), ("裙边", "skirt")):
        d.line([x, 34, x + 20, 34], fill=COL[c], width=5); d.text((x + 24, 24), k, fill="black", font=F); x += 100
    for j, (lab, _) in enumerate(states): d.text((60 + j * (W + 4) + 6, 46), lab, fill=(150, 20, 110), font=F)
    for i, n in enumerate(("F2", "H2")):
        d.text((8, 70 + i * (H + 4) + H // 2), n, fill="black", font=F)
        for j in range(len(states)): cv.paste(cells[i][j], (60 + j * (W + 4), 70 + i * (H + 4)))
    cv.save(B + fn)

def wire(name, state, yaw, scale=34, size=(640, 900)):
    m = M[name]; P = (m["states"][state] - EC) * 1000; a = math.radians(yaw)
    q = np.stack([P[:, 0] * math.cos(a) + P[:, 2] * math.sin(a), P[:, 1], -P[:, 0] * math.sin(a) + P[:, 2] * math.cos(a)], 1)
    T = q[m["tri"]]; cx = float(np.array([-13.0 * math.cos(a) - 5.0 * math.sin(a)]).item())
    im = Image.new("RGB", size, "white"); d = ImageDraw.Draw(im)
    keep = [i for i in range(len(T)) if np.linalg.norm(P[m["tri"][i]].mean(0)[:2] - (-13, 0)) < 19 and m["layer"][i] not in ("lash", "crease", "backing", "eyeball", "eye_rest")]
    for i in sorted(keep, key=lambda i: T[i][:, 2].mean()):
        pts = [(size[0] / 2 + (p[0] - cx) * scale, size[1] / 2 - p[1] * scale) for p in T[i]]
        new = m["layer"][i] in ("wall", "fill", "skirt")
        d.polygon(pts, fill={"wall": (255, 200, 200), "fill": (190, 240, 245), "skirt": (228, 200, 240)}.get(m["layer"][i], (248, 248, 248)), outline=COL[m["layer"][i]] if new else (150, 150, 150))
    return im

def wires(fn):
    views = [("正面", 0), ("内侧45°", -45), ("外侧45°", 45)]
    W, H = 640, 900; cv = Image.new("RGB", (len(views) * 2 * (W + 6), H + 30), "white"); d = ImageDraw.Draw(cv)
    for j, (lab, y) in enumerate(views):
        for i, n in enumerate(("F2", "H2")):
            x = (j * 2 + i) * (W + 6); cv.paste(wire(n, "W0_B0", y), (x, 30)); d.text((x + 8, 6), f"{n} {lab}（只画皮肤和新面；红=内壁 青=补面 紫=裙边）", fill="black", font=F)
    cv.resize((cv.width * 2 // 3, cv.height * 2 // 3), Image.LANCZOS).save(B + fn)

sheet(8.0, "section_upper.png", "外眼角水平剖面 y=+8 mm（上角）：横向 = x（左为外侧），纵向 = 深度，上方朝脸外")
sheet(0.3, "section_hinge.png", "外眼角水平剖面 y=+0.3 mm（铰链高度）")
sheet(-6.0, "section_lower.png", "外眼角水平剖面 y=−6 mm（下缘外段）")
wires("wireframe.png")
