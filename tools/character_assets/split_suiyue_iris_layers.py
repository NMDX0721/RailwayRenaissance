"""Split Suiyue's eye texture into a base (sclera, lashes, skin) and a movable iris layer for runtime gaze.

usage: python split_suiyue_iris_layers.py <eye_albedo.iris.npy> <out_dir>
Writes Suiyue_Eye_Base.png (RGB), Suiyue_Eye_Iris.png (RGBA) and iris_gaze.json (UV per mm for each tile).
The .npy work file is the one redraw_suiyue_iris.py leaves next to the eye albedo.
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import redraw_suiyue_iris as r  # noqa: E402

work, out_dir = sys.argv[1], Path(sys.argv[2])
data = np.load(work, allow_pickle=True).item()
base = Image.new("RGB", (r.TEX_W, r.TEX_H), (236, 236, 238))
iris = Image.new("RGBA", (r.TEX_W, r.TEX_H), (0, 0, 0, 0))
from PIL import ImageDraw  # noqa: E402

info = {}
for patch in data["patches"]:
    colour, left, z1 = patch["colour"], patch["left"], patch["z1"]
    height, width = colour.shape[:2]
    mask = Image.new("L", (width, height), 0)
    ImageDraw.Draw(mask).polygon([((x - left) * r.FINE, (z1 - z) * r.FINE) for x, z in patch["opening"]], fill=255)
    opening = np.array(mask) > 127
    cx, cz, radius = r.measure(colour, opening, left, z1, patch["guess_x"])
    b_img = r.draw(colour, opening, left, z1, cx, cz, radius, stage="base")
    on_black = r.draw(colour, opening, left, z1, cx, cz, radius, bg=0)
    on_white = r.draw(colour, opening, left, z1, cx, cz, radius, bg=1)
    alpha = np.clip(1 - (on_white - on_black).mean(axis=2), 0, 1)
    rgb = np.clip(on_black / np.maximum(alpha, 1e-3)[..., None], 0, 1)
    tw, th = patch["tile"]
    ox, oy = patch["origin"]
    to8 = lambda a: Image.fromarray(np.clip(a * 255 + .5, 0, 255).astype(np.uint8))
    base.paste(to8(b_img).resize((tw, th), Image.LANCZOS), (ox, oy))
    rgba = np.dstack([rgb, alpha])
    iris.paste(Image.fromarray(np.clip(rgba * 255 + .5, 0, 255).astype(np.uint8), "RGBA").resize((tw, th), Image.LANCZOS), (ox, oy))
    mm_px = tw / ((width / r.FINE) * 1000)               # tile pixels per millimetre
    info[patch["side"]] = {"radius_mm": float(radius * 1000), "uv_per_mm_x": mm_px / r.TEX_W, "uv_per_mm_y": mm_px / r.TEX_H,
                           "origin": [ox, oy], "tile": [tw, th]}
    print(patch["side"], "radius mm", radius * 1000, "px/mm", mm_px)
base.save(out_dir / "Suiyue_Eye_Base.png")
iris.save(out_dir / "Suiyue_Eye_Iris.png")
(out_dir / "iris_gaze.json").write_text(json.dumps(info, indent=2))
