"""H2: evidence boards from the Unity renders (real materials): F2 vs H2 outer corner, backing on/off, leak pass."""
import sys
sys.path.insert(0, "tools/SuiyueHairV2/e12h1"); sys.path.insert(0, "tools/SuiyueHairV2/e12h2")
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from analyze import corner_box, SH
F = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 15); B = "tools/SuiyueHairV2/e12h2/boards/"
def box(yaw, w=250, h=330):
    m = corner_box(yaw); ys, xs = np.nonzero(m); cx, cy = (xs.min() + xs.max()) // 2, (ys.min() + ys.max()) // 2
    # keep the crop on the drawn face when the corner sits on the silhouette
    cx = int(np.clip(cx, w // 2, 700 - w // 2)); cy = int(np.clip(cy, h // 2, 700 - h // 2)); return (cx - w // 2, cy - h // 2, cx + w // 2, cy + h // 2)
def cell(name, yaw, scale=1.0):
    im = Image.open(f"{SH}/{name}.png").convert("RGB").crop(box(yaw)); return im.resize((int(im.width * scale), int(im.height * scale)), Image.LANCZOS)
def board(rows, cols, fn, title, scale=1.0):
    """rows: (label, state, yaw); cols: (label, prefix)"""
    W, H = int(250 * scale), int(330 * scale); left = 130; cv = Image.new("RGB", (left + W * len(cols) + 4 * len(cols), 52 + (H + 4) * len(rows)), "white"); d = ImageDraw.Draw(cv)
    d.text((8, 4), title, fill="black", font=F)
    for j, (cl, _) in enumerate(cols): d.text((left + j * (W + 4) + 6, 28), cl, fill=(150, 20, 110), font=F)
    for i, (rl, s, y) in enumerate(rows):
        d.text((6, 52 + i * (H + 4) + H // 2 - 20), rl.replace("|", "\n"), fill="black", font=F)
        for j, (_, p) in enumerate(cols): cv.paste(cell(f"{p}_{s}_y{y}", y, scale), (left + j * (W + 4), 52 + i * (H + 4)))
    cv.save(B + fn, quality=92)
real = [("F2（现基线）", "F2"), ("H2-B1", "H2"), ("H2-B1 关 Backing", "H2nb"), ("F2 关 Backing", "F2nb")]
board([("正面|睁眼", "W0_B0", 0), ("外侧45°|睁眼", "W0_B0", 45), ("外侧75°|睁眼", "W0_B0", 75), ("内侧45°|睁眼", "W0_B0", -45), ("内侧60°|睁眼", "W0_B0", -60)], real, "corner_open.jpg", "睁眼：外眼角（实际材质）")
board([("正面|瞪眼85", "W85_B0", 0), ("外侧45°|瞪眼100", "W100_B0", 45), ("内侧45°|瞪眼85", "W85_B0", -45), ("内侧45°|瞪眼100", "W100_B0", -45), ("外侧75°|瞪眼85", "W85_B0", 75)], real, "corner_wide.jpg", "瞪眼（Eye_Wide，经 G2c）：外眼角")
board([(f"{n}|{lab}", f"W0_B{b}", y) for b, lab in ((50, "Blink50"), (75, "Blink75"), (100, "Blink100")) for n, y in (("正面", 0), ("外侧45°", 45), ("内侧45°", -45))], real[:3], "corner_blink.jpg", "半闭到全闭：外眼角", 0.8)
board([("内侧45°|睁眼", "W0_B0", -45), ("内侧45°|瞪眼85", "W85_B0", -45), ("内侧60°|睁眼", "W0_B0", -60), ("内侧45°|Blink50", "W0_B50", -45), ("外侧45°|瞪眼100", "W100_B0", 45)],
      [("F2", "leak_F2"), ("H2-B1", "leak_H2"), ("H2-B1 无裙边", "leak_H2ns"), ("H2-B1 关 Backing", "leak_H2nb")], "leaks.jpg", "漏缝检测（关闭剔除）：红 = 视线第一个碰到的是某个面的背面")
board([("正面|Smile44+B100", "Smile44_B100", 0), ("正面|Smile44+B50", "Smile44_B50", 0), ("外侧45°|Smile44+B50", "Smile44_B50", 45), ("正面|MouthA+B0", "MouthA80_B0", 0), ("正面|MouthA+B100", "MouthA80_B100", 0)], real[:2], "combos.jpg", "Eye_Smile / Mouth_A 与 Blink 组合")
