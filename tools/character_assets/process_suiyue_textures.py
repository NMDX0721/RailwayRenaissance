"""
Extract and pack Meshy AI 3D character textures for Suiyue_Base (Unity URP) at FULL original resolution.
Source: E:/统一下载地址/Edge/Meshy_AI_Anime_Character_Rigged_280k_20261201_animated_mixamo_60fps_All_animation.zip
Outputs:
  - tools/character_assets/work_suiyue/{char.fbx, anim.fbx, ...}
  - Assets/Models/Characters/Suiyue/Textures/Suiyue_Albedo.png   (8192x8192 RGB, lossless full detail)
  - Assets/Models/Characters/Suiyue/Textures/Suiyue_Normal.png   (4096x4096 RGB, lossless full detail)
  - Assets/Models/Characters/Suiyue/Textures/Suiyue_MaskMap.png  (4096x4096 RGBA: R=Metallic, G=AO, B=0, A=Smoothness)
"""

import os
import zipfile
import numpy as np
from PIL import Image

ZIP_PATH = r"E:\统一下载地址\Edge\Meshy_AI_Anime_Character_Rigged_280k_20261201_animated_mixamo_60fps_All_animation.zip"
WORK_DIR = r"tools\character_assets\work_suiyue"
OUT_DIR = r"Assets\Models\Characters\Suiyue\Textures"


def extract_short_names():
    os.makedirs(WORK_DIR, exist_ok=True)
    mapping = {}
    with zipfile.ZipFile(ZIP_PATH, "r") as z:
        for info in z.infolist():
            name = os.path.basename(info.filename)
            if not name:
                continue
            if name.endswith("_All_animation.fbx"):
                out_name = "anim.fbx"
            elif name.endswith("_character_mixamo.fbx"):
                out_name = "char.fbx"
            elif name.endswith("_metallic.png"):
                out_name = "metallic.png"
            elif name.endswith("_normal.png"):
                out_name = "normal.png"
            elif name.endswith("_roughness.png"):
                out_name = "roughness.png"
            elif name.endswith(".png"):
                out_name = "albedo.png"
            else:
                continue
            dst = os.path.join(WORK_DIR, out_name)
            with z.open(info) as src, open(dst, "wb") as f:
                f.write(src.read())
            mapping[out_name] = dst
            print(f"Extracted {out_name} ({os.path.getsize(dst) / (1024*1024):.2f} MB)")
    return mapping


def preserve_rgb(src_path, dst_path):
    im = Image.open(src_path).convert("RGB")
    im.save(dst_path, format="PNG")
    print(f"Saved {dst_path}: {im.size} {im.mode} ({os.path.getsize(dst_path)/(1024*1024):.2f} MB)")


def pack_maskmap(metallic_path, roughness_path, dst_path):
    met = Image.open(metallic_path).convert("L")
    rgh = Image.open(roughness_path).convert("L")
    if met.size != rgh.size:
        met = met.resize(rgh.size, Image.Resampling.LANCZOS)

    w, h = rgh.size
    r_arr = np.asarray(met, dtype=np.uint8)
    g_arr = np.full((h, w), 255, dtype=np.uint8)
    b_arr = np.zeros((h, w), dtype=np.uint8)
    a_arr = (255 - np.asarray(rgh, dtype=np.uint8)).astype(np.uint8)

    rgba = np.stack([r_arr, g_arr, b_arr, a_arr], axis=2)
    out_im = Image.fromarray(rgba, mode="RGBA")
    out_im.save(dst_path, format="PNG")
    print(
        f"Saved {dst_path}: {out_im.size} {out_im.mode} "
        f"({os.path.getsize(dst_path)/(1024*1024):.2f} MB) "
        f"R=[{r_arr.min()},{r_arr.max()}] A=[{a_arr.min()},{a_arr.max()}]"
    )


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    files = extract_short_names()
    preserve_rgb(files["albedo.png"], os.path.join(OUT_DIR, "Suiyue_Albedo.png"))
    preserve_rgb(files["normal.png"], os.path.join(OUT_DIR, "Suiyue_Normal.png"))
    pack_maskmap(files["metallic.png"], files["roughness.png"], os.path.join(OUT_DIR, "Suiyue_MaskMap.png"))


if __name__ == "__main__":
    main()
