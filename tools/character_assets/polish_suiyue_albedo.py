"""
Polish Suiyue_Albedo.png (8192x8192 lossless RGB) from pristine backup:
1. Clean stray red-brown / dark speck artifacts on the white bra shoulder straps (Image 13).
2. Sharpen the eye/lash/brow UV islands & remove greyish hair-smudge bleed on outer eye skin (Image 12).
3. Keep 100% of original 8192x8192 resolution and all other body/hair/skin texels untouched.

Run via:
  python tools/character_assets/polish_suiyue_albedo.py
"""

import gc
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.getcwd())
RAW_ALBEDO = os.path.join(ROOT, "tools", "character_assets", "work_suiyue_backup", "Suiyue_Albedo_raw.png")
UV_REGIONS = os.path.join(ROOT, "tools", "character_assets", "work_suiyue_backup", "uv_regions.npz")
UV_FACE_CLEANUP = os.path.join(ROOT, "tools", "character_assets", "work_suiyue_backup", "uv_face_cleanup.npz")
UV_HAIR_SUBMESH = os.path.join(ROOT, "tools", "character_assets", "work_suiyue_backup", "uv_hair_submesh.npz")
UV_BODY_CLEANUP = os.path.join(ROOT, "tools", "character_assets", "work_suiyue_backup", "uv_body_cleanup.npz")
UV_FACE_REDO = os.path.join(ROOT, "tools", "character_assets", "work_suiyue_backup", "uv_face_redo.npz")
OUT_ALBEDO = os.path.join(ROOT, "Assets", "Models", "Characters", "Suiyue", "Textures", "Suiyue_Albedo.png")
OUT_HAIR_ALBEDO = os.path.join(ROOT, "Assets", "Models", "Characters", "Suiyue", "Textures", "Suiyue_Hair_Albedo.png")
RAW_HAIR_V2_ALBEDO = os.path.join(
    ROOT,
    "tools",
    "character_assets",
    "hair_meshy_v2",
    "Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_fbx",
    "Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri.png",
)
OUT_HAIR_V2_ALBEDO = os.path.join(ROOT, "Assets", "Models", "Characters", "Suiyue", "Textures", "Suiyue_Hair_V2_Albedo.png")


def rasterize_tris(tris, w, h, dilate_px=3):
    mask_img = Image.new("L", (w, h), 0)
    draw = ImageDraw.Draw(mask_img)
    for tri in tris:
        pts = [(float(u) * w, (1.0 - float(v)) * h) for u, v in tri]
        draw.polygon(pts, fill=255)
    if dilate_px > 0:
        mask_img = mask_img.filter(ImageFilter.MaxFilter(dilate_px * 2 + 1))
    return np.asarray(mask_img) > 127


def compute_lum(arr):
    out = np.empty(arr.shape[:2], dtype=np.float32)
    np.multiply(arr[:, :, 0], 0.299, out=out)
    out += arr[:, :, 1] * np.float32(0.587)
    out += arr[:, :, 2] * np.float32(0.114)
    return out


def box_mean(arr_f32, k):
    """Fast separable box filter via single-buffer integral image on 2D float32 array."""
    pad = k // 2
    h, w = arr_f32.shape
    cs = np.zeros((h + 2 * pad + 1, w + 2 * pad + 1), dtype=np.float64)
    cs[1:, 1:] = np.pad(arr_f32, ((pad, pad), (pad, pad)), mode="edge")
    np.cumsum(cs, axis=0, out=cs)
    np.cumsum(cs, axis=1, out=cs)
    out = ((cs[k : k + h, k : k + w] - cs[:h, k : k + w] - cs[k : k + h, :w] + cs[:h, :w]) / float(k * k)).astype(np.float32)
    del cs
    return out


def main():
    if not os.path.exists(RAW_ALBEDO):
        raise FileNotFoundError(f"Missing raw albedo backup: {RAW_ALBEDO}")
    if not os.path.exists(UV_REGIONS):
        raise FileNotFoundError(f"Missing UV regions file: {UV_REGIONS}")

    img = Image.open(RAW_ALBEDO).convert("RGB")
    w, h = img.size
    print(f"[Albedo] Loaded {RAW_ALBEDO} ({w}x{h})")

    data = np.load(UV_REGIONS)
    bra_mask = rasterize_tris(data["bra_tris"], w, h, dilate_px=3)
    eye_mask = rasterize_tris(data["eye_tris"], w, h, dilate_px=4)
    print(f"[Masks] bra_px={int(bra_mask.sum())}, eye_px={int(eye_mask.sum())}")

    arr = np.asarray(img, dtype=np.float32).copy()
    del img
    R, G, B = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    # 1. Clean stray red-brown / dark specks ON the white bra/panty straps & fabric
    # White underwear pixels: bright & neutral (B > 180 and R - B < 22)
    is_white_strap = (B > 180.0) & ((R - B) < 22.0)
    lum = compute_lum(arr)
    is_uw_white_init = (R > 180.0) & (G > 178.0) & (B > 178.0) & ((R - B) < 22.0)
    is_uw_skin_init = (R > 190.0) & (G > 148.0) & (B > 130.0) & ((R - B) > 15.0)
    uw_w_frac_25 = box_mean(is_uw_white_init.astype(np.float32), 25)
    uw_s_frac_25 = box_mean(is_uw_skin_init.astype(np.float32), 25)

    # Specks on straps/fabric: inside white underwear (uw_w_frac_25 > 0.28, uw_s_frac_25 < 0.25), dark or reddish
    bra_speck = (uw_w_frac_25 > 0.28) & (uw_s_frac_25 < 0.25) & ((lum < 189.0) | ((R - B) > 14.0))
    n_bra_speck = int(bra_speck.sum())
    if n_bra_speck > 0:
        w_f = is_uw_white_init.astype(np.float32)
        w_sum_raw = box_mean(w_f, 25)
        ok_bra = bra_speck & (w_sum_raw > 0.05)
        w_sum = np.maximum(w_sum_raw, 1e-4)
        for c in range(3):
            c_mean = box_mean(arr[:, :, c] * w_f, 25) / w_sum
            arr[ok_bra, c] = c_mean[ok_bra]
        del w_f, w_sum_raw, ok_bra, w_sum, c_mean
    print(f"[Bra] Cleaned stray strap specks: {n_bra_speck} px")

    # 1b. Gently lift grey AO border pixels (`lum < 195`) at the boundary between white underwear & skin
    R, G, B = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    lum = compute_lum(arr)
    is_uw_white = (R > 180.0) & (G > 178.0) & (B > 178.0) & ((R - B) < 22.0)
    is_uw_skin = (R > 190.0) & (G > 148.0) & (B > 130.0) & ((R - B) > 15.0)
    uw_w_frac = box_mean(is_uw_white.astype(np.float32), 21)
    uw_s_frac = box_mean(is_uw_skin.astype(np.float32), 21)
    ao_seam = (uw_w_frac > 0.04) & (uw_s_frac > 0.04) & (lum < 195.0)
    n_ao = int(ao_seam.sum())
    if n_ao > 0:
        valid_edge = (lum >= 195.0).astype(np.float32)
        ve_sum = box_mean(valid_edge, 21)
        ok_ao = ao_seam & (ve_sum > 0.05)
        ve_safe = np.maximum(ve_sum, 1e-4)
        for c in range(3):
            c_mean = box_mean(arr[:, :, c] * valid_edge, 21) / ve_safe
            arr[ok_ao, c] = c_mean[ok_ao]
        del valid_edge, ve_sum, ok_ao, ve_safe, c_mean
    print(f"[UnderwearSeam] Lifted dark/grey AO outline pixels: {n_ao} px")

    # 1c. Lift thin interior dark stitch/crease lines & warm-brown shadow specks inside white underwear
    R, G, B = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    lum = compute_lum(arr)
    uw_crease = (uw_w_frac > 0.35) & (uw_s_frac < 0.20) & (lum < 188.0)
    n_cr = int(uw_crease.sum())
    if n_cr > 0:
        valid_white = (lum >= 189.0).astype(np.float32)
        vw_sum_raw = box_mean(valid_white, 21)
        ok_cr = uw_crease & (vw_sum_raw > 0.05)
        vw_sum = np.maximum(vw_sum_raw, 1e-4)
        for c in range(3):
            c_mean = box_mean(arr[:, :, c] * valid_white, 21) / vw_sum
            arr[ok_cr, c] = arr[ok_cr, c] * 0.05 + c_mean[ok_cr] * 0.95
        del valid_white, vw_sum_raw, ok_cr, vw_sum, c_mean
    print(f"[UnderwearCrease] Lifted interior dark crease pixels: {n_cr} px")

    # Safety buffer around all white underwear so thigh homogenization NEVER touches lower panty edges
    uw_protect = box_mean(is_uw_white.astype(np.float32), 25) > 0.01

    # 1d. Body-skin salt-and-pepper despeckle for chest/collarbone/shoulder/neck dark dots
    face_protect = eye_mask.copy()
    if os.path.exists(UV_BODY_CLEANUP):
        bc_prot = np.load(UV_BODY_CLEANUP)
        if "face_cheek_cleanup_tris" in bc_prot and len(bc_prot["face_cheek_cleanup_tris"]) > 0:
            face_protect |= rasterize_tris(bc_prot["face_cheek_cleanup_tris"], w, h, dilate_px=4)
    hair_protect = np.zeros((h, w), dtype=bool)
    if os.path.exists(UV_HAIR_SUBMESH):
        hs_prot = np.load(UV_HAIR_SUBMESH)
        if "hair_submesh_tris" in hs_prot and len(hs_prot["hair_submesh_tris"]) > 0:
            hair_protect = rasterize_tris(hs_prot["hair_submesh_tris"], w, h, dilate_px=10)
    R, G, B = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    lum = compute_lum(arr)
    is_clean_skin = (R > 190.0) & (G > 148.0) & (B > 130.0) & ((R - B) > 15.0) & (lum > 165.0)
    cs_f = is_clean_skin.astype(np.float32)
    cs_frac = box_mean(cs_f, 25)
    cs_lum = box_mean(lum * cs_f, 25) / np.maximum(cs_frac, 1e-4)
    skin_speck = (~face_protect) & (~uw_protect) & (~hair_protect) & (cs_frac > 0.74) & (lum < cs_lum - 7.5)
    n_ss = int(skin_speck.sum())
    if n_ss > 0:
        cs_safe = np.maximum(cs_frac, 1e-4)
        for c in range(3):
            c_mean = box_mean(arr[:, :, c] * cs_f, 25) / cs_safe
            arr[skin_speck, c] = c_mean[skin_speck]
        del cs_safe, c_mean
    print(f"[BodyDespeckle] Cleaned isolated dark skin specks: {n_ss} px")
    del bra_mask, is_white_strap, is_uw_white_init, is_uw_skin_init, uw_w_frac_25, uw_s_frac_25, bra_speck
    del uw_w_frac, uw_s_frac, ao_seam, uw_crease, face_protect, hair_protect, is_clean_skin, cs_f, cs_frac, cs_lum, skin_speck
    del is_uw_white, is_uw_skin, lum
    gc.collect()

    # 2b. Thigh homogenization + upper chest cleanup (100% original bra/panty preserved!)
    if os.path.exists(UV_BODY_CLEANUP):
        bc = np.load(UV_BODY_CLEANUP)
        thigh_m = rasterize_tris(bc["thigh_skin_tris"], w, h, dilate_px=4) & (~uw_protect)

        # Homogenize thigh skin (eliminate baked studio hotspot & bruise on front-right thigh)
        R, G, B = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
        lum = compute_lum(arr)
        valid_thigh = thigh_m & (R > 194.0) & (R < 232.0) & (G > 154.0) & (B > 138.0) & ((R - B) > 14.0) & (lum <= 206.0)
        vt_f = valid_thigh.astype(np.float32)
        vt_sum = np.maximum(box_mean(vt_f, 151), 1e-4)
        local_lum = box_mean(lum * vt_f, 151) / vt_sum
        thigh_smudge = (
            thigh_m
            & (vt_sum > 0.12)
            & ((R < 192.0) | (lum < 170.0) | (lum > local_lum + 5.5) | (lum > 208.0))
        )
        n_ts = int(thigh_smudge.sum())
        thigh_feather = np.where(thigh_m & (vt_sum > 0.12), box_mean(thigh_m.astype(np.float32), 15), 0.0)
        for c in range(3):
            c_mean = box_mean(arr[:, :, c] * vt_f, 151) / vt_sum
            arr[:, :, c] = np.where(thigh_smudge, c_mean, arr[:, :, c] * (1.0 - 0.82 * thigh_feather) + c_mean * (0.82 * thigh_feather))
        print(f"[Thigh] Cleaned {n_ts} outlier px + homogenized thigh skin ({int(thigh_m.sum())} px)")
        del thigh_m, valid_thigh, vt_f, vt_sum, local_lum, thigh_smudge, thigh_feather, lum, c_mean
        gc.collect()

        # Clean 2 dark painted hair-tip marks on upper chest above bra
        if "upper_chest_tris" in bc and len(bc["upper_chest_tris"]) > 0:
            chest_m = rasterize_tris(bc["upper_chest_tris"], w, h, dilate_px=4)
            R, G, B = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
            lum = compute_lum(arr)
            is_uw_white_now = (R > 180.0) & (G > 178.0) & (B > 178.0) & ((R - B) < 22.0)
            valid_cskin = chest_m & (~is_uw_white_now) & (R > 190.0) & (G > 148.0) & (B > 130.0) & ((R - B) > 15.0)
            vc_f = valid_cskin.astype(np.float32)
            vc_sum_raw = box_mean(vc_f, 101)
            chest_speck = chest_m & (~is_uw_white_now) & (vc_sum_raw > 0.05) & ((lum < 186.0) | ((R - B) < 14.0))
            n_cs = int(chest_speck.sum())
            if n_cs > 0:
                vc_safe = np.maximum(vc_sum_raw, 1e-4)
                for c in range(3):
                    c_mean = box_mean(arr[:, :, c] * vc_f, 101) / vc_safe
                    arr[chest_speck, c] = c_mean[chest_speck]
                del vc_safe, c_mean
            print(f"[UpperChest] Cleaned painted hair tips: {n_cs} px")
            del chest_m, is_uw_white_now, valid_cskin, vc_f, vc_sum_raw, chest_speck, lum
            gc.collect()

    # 2c. Full 8K symmetrical violet-eyed anime face redo via barycentric (u,v) -> (x,z) projection
    paint_anime_face_redo(arr, w, h)

    final_arr = np.clip(arr, 0, 255).astype(np.uint8)
    Image.fromarray(final_arr, mode="RGB").save(OUT_ALBEDO, format="PNG", compress_level=4)
    print(f"[Save] Wrote polished 8K albedo -> {OUT_ALBEDO} ({os.path.getsize(OUT_ALBEDO)/(1024*1024):.2f} MB)")
    del arr, final_arr, eye_mask, uw_protect
    gc.collect()

    # 4. Optimize Hair V2 4K albedo to rich deep plum-violet (preserving vivid red bow)
    polish_hair_v2_albedo()


def paint_anime_face_redo(arr, w, h):
    """Paint a razor-sharp, 100% symmetrical violet-eyed anime face onto arr via barycentric UV->XZ projection."""
    if not os.path.exists(UV_FACE_REDO):
        print("[FaceRedo] uv_face_redo.npz not found, skipping")
        return
    fr = np.load(UV_FACE_REDO)
    uv_tris = fr["face_redo_uv"]
    xz_tris = fr["face_redo_xz"]
    if len(uv_tris) == 0:
        print("[FaceRedo] Empty face_redo_uv, skipping")
        return

    px_u = uv_tris[:, :, 0] * float(w)
    px_v = (1.0 - uv_tris[:, :, 1]) * float(h)
    u0 = max(0, int(np.floor(px_u.min())) - 8)
    u1 = min(w, int(np.ceil(px_u.max())) + 8)
    v0 = max(0, int(np.floor(px_v.min())) - 8)
    v1 = min(h, int(np.ceil(px_v.max())) + 8)
    sh, sw = v1 - v0, u1 - u0

    wx_map = np.zeros((sh, sw), dtype=np.float32)
    wz_map = np.zeros((sh, sw), dtype=np.float32)
    face_valid = np.zeros((sh, sw), dtype=bool)

    for ti in range(len(uv_tris)):
        ua, va = float(px_u[ti, 0]) - u0, float(px_v[ti, 0]) - v0
        ub, vb = float(px_u[ti, 1]) - u0, float(px_v[ti, 1]) - v0
        uc, vc = float(px_u[ti, 2]) - u0, float(px_v[ti, 2]) - v0
        if max(ua, ub, uc) - min(ua, ub, uc) > 2000 or max(va, vb, vc) - min(va, vb, vc) > 2000:
            continue
        denom = (vb - vc) * (ua - uc) + (uc - ub) * (va - vc)
        if abs(denom) < 1e-6:
            continue
        x0 = max(0, int(np.floor(min(ua, ub, uc))) - 2)
        x1 = min(sw, int(np.ceil(max(ua, ub, uc))) + 3)
        y0 = max(0, int(np.floor(min(va, vb, vc))) - 2)
        y1 = min(sh, int(np.ceil(max(va, vb, vc))) + 3)
        if x1 <= x0 or y1 <= y0:
            continue

        gx, gy = np.meshgrid(np.arange(x0, x1, dtype=np.float32) + 0.5, np.arange(y0, y1, dtype=np.float32) + 0.5)
        w1 = ((vb - vc) * (gx - uc) + (uc - ub) * (gy - vc)) / denom
        w2 = ((vc - va) * (gx - uc) + (ua - uc) * (gy - vc)) / denom
        w3 = 1.0 - w1 - w2
        # Slight -0.02 margin seals sub-pixel UV seams cleanly
        inside = (w1 >= -0.02) & (w2 >= -0.02) & (w3 >= -0.02)
        if not inside.any():
            continue

        xa, za = float(xz_tris[ti, 0, 0]), float(xz_tris[ti, 0, 1])
        xb, zb = float(xz_tris[ti, 1, 0]), float(xz_tris[ti, 1, 1])
        xc, zc = float(xz_tris[ti, 2, 0]), float(xz_tris[ti, 2, 1])
        wx_sub = wx_map[y0:y1, x0:x1]
        wz_sub = wz_map[y0:y1, x0:x1]
        fv_sub = face_valid[y0:y1, x0:x1]
        wx_sub[inside] = (w1 * xa + w2 * xb + w3 * xc)[inside]
        wz_sub[inside] = (w1 * za + w2 * zb + w3 * zc)[inside]
        fv_sub[inside] = True

    # Operate strictly on 1D face_valid pixels (~300k px) so RAM stays < 20MB even if UV islands span the 8K sheet
    ys, xs = np.nonzero(face_valid)
    if len(ys) == 0:
        print("[FaceRedo] No valid face pixels rasterized, skipping")
        return
    wx = wx_map[ys, xs].astype(np.float32)
    wz = wz_map[ys, xs].astype(np.float32)
    del wx_map, wz_map, face_valid

    sub_px = arr[ys + v0, xs + u0].copy()
    sub_lum = 0.299 * sub_px[:, 0] + 0.587 * sub_px[:, 1] + 0.114 * sub_px[:, 2]
    skin_samp = (
        (wz >= 1.395)
        & (wz <= 1.445)
        & (np.abs(wx - 0.004) < 0.050)
        & (sub_lum > 180.0)
        & ((sub_px[:, 0] - sub_px[:, 2]) > 18.0)
    )
    if skin_samp.sum() > 50:
        sR = max(216.0, float(np.percentile(sub_px[skin_samp, 0], 75)))
        sG = max(180.0, float(np.percentile(sub_px[skin_samp, 1], 75)))
        sB = max(166.0, float(np.percentile(sub_px[skin_samp, 2], 75)))
    else:
        sR, sG, sB = 224.0, 188.0, 173.0

    canvas = np.zeros((len(ys), 3), dtype=np.float32)
    canvas[:, 0] = sR
    canvas[:, 1] = sG
    canvas[:, 2] = sB

    cx = 0.004
    ax = np.abs(wx - cx)

    def blend_layer(mask_f, rgb):
        a = np.clip(mask_f, 0.0, 1.0).astype(np.float32)[:, None]
        col = np.array(rgb, dtype=np.float32)[None, :]
        canvas[:] = canvas * (1.0 - a) + col * a

    # 1. Soft rosy cheek blush
    d_blush = np.sqrt(((ax - 0.044) / 0.018) ** 2 + ((wz - 1.438) / 0.010) ** 2)
    blend_layer(0.20 * (np.clip(1.0 - d_blush, 0.0, 1.0) ** 1.5), (232.0, 162.0, 156.0))

    # 2. Symmetrical violet-amethyst anime eyes (centered at cx +- 0.040, z = 1.458)
    ex = ax - 0.040
    ez = wz - 1.458
    rz_eye = np.where(ez >= 0.0, 0.0140, 0.0116).astype(np.float32)
    d_eye = np.sqrt((ex / 0.0185) ** 2 + (ez / rz_eye) ** 2)
    eye_inside = np.clip((1.0 - d_eye) * 32.0, 0.0, 1.0).astype(np.float32)

    sclera_rgb = np.array([244.0, 240.0, 243.0], dtype=np.float32)[None, :]
    lav_sh = np.array([188.0, 176.0, 204.0], dtype=np.float32)[None, :]
    upper_sh = np.clip((ez - 0.004) / 0.009, 0.0, 1.0).astype(np.float32)[:, None] * 0.14
    sclera_col = sclera_rgb * (1.0 - upper_sh) + lav_sh * upper_sh
    canvas[:] = canvas * (1.0 - eye_inside[:, None]) + sclera_col * eye_inside[:, None]

    # Iris (rx=0.0108, rz=0.0118)
    d_iris = np.sqrt((ex / 0.0108) ** 2 + ((ez + 0.0004) / 0.0118) ** 2)
    iris_mask = (eye_inside * np.clip((1.0 - d_iris) * 36.0, 0.0, 1.0)).astype(np.float32)
    t_vert = np.clip((0.011 - ez) / 0.022, 0.0, 1.0).astype(np.float32)
    iris_r = 68.0 * (1.0 - t_vert) + 178.0 * (t_vert ** 1.3)
    iris_g = 42.0 * (1.0 - t_vert) + 134.0 * (t_vert ** 1.3)
    iris_b = 94.0 * (1.0 - t_vert) + 210.0 * (t_vert ** 1.3)
    limbal = np.clip((d_iris - 0.74) / 0.24, 0.0, 1.0).astype(np.float32)
    iris_r = iris_r * (1.0 - 0.68 * limbal) + 36.0 * (0.68 * limbal)
    iris_g = iris_g * (1.0 - 0.68 * limbal) + 22.0 * (0.68 * limbal)
    iris_b = iris_b * (1.0 - 0.68 * limbal) + 50.0 * (0.68 * limbal)
    iris_col = np.stack([iris_r, iris_g, iris_b], axis=-1)
    canvas[:] = canvas * (1.0 - iris_mask[:, None]) + iris_col * iris_mask[:, None]

    # Crisp dark-violet pupil
    d_pupil = np.sqrt((ex / 0.0044) ** 2 + ((ez + 0.0003) / 0.0052) ** 2)
    blend_layer(iris_mask * np.clip((1.0 - d_pupil) * 28.0, 0.0, 1.0), (22.0, 14.0, 34.0))

    # Twin bright specular catchlights
    for eye_sign in (-1.0, 1.0):
        ecx = cx + eye_sign * 0.040
        dx_hl1 = (wx - (ecx - 0.0038)) / 0.0028
        dz_hl1 = (wz - (1.458 + 0.0040)) / 0.0026
        hl1 = eye_inside * np.clip((1.0 - np.sqrt(dx_hl1 ** 2 + dz_hl1 ** 2)) * 20.0, 0.0, 1.0)
        blend_layer(hl1, (255.0, 252.0, 255.0))

        dx_hl2 = (wx - (ecx + 0.0036)) / 0.0014
        dz_hl2 = (wz - (1.458 - 0.0044)) / 0.0014
        hl2 = eye_inside * np.clip((1.0 - np.sqrt(dx_hl2 ** 2 + dz_hl2 ** 2)) * 20.0, 0.0, 1.0)
        blend_layer(hl2, (255.0, 250.0, 255.0))

    # Upper eyelash arch & delicate outer wing
    lash_arch_z = 0.0140 * np.sqrt(np.maximum(0.0, 1.0 - (ex / 0.0195) ** 2))
    lash_dist = np.abs(ez - lash_arch_z)
    lash_thick = np.where(ex > 0.008, 0.0024, 0.0017)
    upper_lash = np.clip((1.0 - lash_dist / lash_thick) * 2.5, 0.0, 1.0) * (ez > -0.002) * (np.abs(ex) < 0.0205)
    blend_layer(upper_lash, (26.0, 18.0, 30.0))

    # Thin double-eyelid crease above eye
    crease_z = 0.0176 * np.sqrt(np.maximum(0.0, 1.0 - (ex / 0.0175) ** 2))
    crease_line = np.clip((1.0 - np.abs(ez - crease_z) / 0.0009) * 2.0, 0.0, 1.0) * (ez > 0.005) * (np.abs(ex) < 0.0170)
    blend_layer(0.55 * crease_line, (168.0, 122.0, 112.0))

    # Soft thin lower lash accent
    low_z = -0.0116 * np.sqrt(np.maximum(0.0, 1.0 - (ex / 0.0170) ** 2))
    low_lash = np.clip((1.0 - np.abs(ez - low_z) / 0.0008) * 2.0, 0.0, 1.0) * (ez < -0.004) * (np.abs(ex) < 0.0145)
    blend_layer(0.50 * low_lash, (68.0, 48.0, 62.0))

    # 3. Symmetrical delicate arched eyebrows at z = 1.484
    bx = ax - 0.040
    brow_curve = 1.484 + 0.0032 * np.cos(np.clip(bx / 0.018, -1.0, 1.0) * (np.pi * 0.5)) - 0.0015 * np.maximum(0.0, bx / 0.018)
    brow_mask = np.clip((1.0 - np.abs(wz - brow_curve) / 0.0014) * 2.2, 0.0, 1.0) * (np.abs(bx) < 0.0175)
    blend_layer(0.85 * brow_mask, (64.0, 46.0, 58.0))

    # 4. Subtle warm-peach nose accent at z = 1.425
    d_nose = np.sqrt((ax / 0.0020) ** 2 + ((wz - 1.425) / 0.0026) ** 2)
    blend_layer(0.35 * np.clip(1.0 - d_nose, 0.0, 1.0), (194.0, 148.0, 136.0))

    # 5. Clean gentle warm-coral anime smile aligned to actual 3D lip crease at z = 1.403
    mx_t = np.clip(ax / 0.0135, 0.0, 1.0)
    mouth_curve = 1.4025 + 0.0020 * (mx_t ** 2)
    mouth_mask = np.clip((1.0 - np.abs(wz - mouth_curve) / 0.00085) * 2.2, 0.0, 1.0) * (ax < 0.0135)
    blend_layer(0.85 * mouth_mask, (204.0, 130.0, 122.0))

    # Soft radial feather at outer face perimeter so jaw/neck/ears blend seamlessly
    r_face = np.sqrt(((wx - cx) / 0.092) ** 2 + ((wz - 1.460) / 0.078) ** 2)
    face_alpha = np.clip((1.0 - r_face) / 0.18, 0.0, 1.0).astype(np.float32)[:, None]
    arr[ys + v0, xs + u0] = sub_px * (1.0 - face_alpha) + canvas * face_alpha
    print(f"[FaceRedo] Painted symmetrical 8K anime face ({len(ys)} px, skin=({sR:.0f},{sG:.0f},{sB:.0f}))")


def polish_hair_v2_albedo():
    """Deepen Hair V2 4K albedo from dusty grey-lavender to rich plum-violet while keeping the red bow vivid."""
    if not os.path.exists(RAW_HAIR_V2_ALBEDO):
        print(f"[HairV2Color] Raw Hair V2 albedo not found: {RAW_HAIR_V2_ALBEDO}")
        return
    h_img = Image.open(RAW_HAIR_V2_ALBEDO).convert("RGB")
    arr = np.asarray(h_img, dtype=np.float32)
    del h_img
    R, G, B = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    # Preserve vivid crimson red bow untouched
    is_bow = (R > 105.0) & (G < 72.0) & (B < 72.0) & ((R - G) > 38.0)
    hair_m = ~is_bow

    # Rich deep plum-violet grading (gamma contrast + cool plum channel balance)
    norm = np.clip(arr / 255.0, 0.0, 1.0)
    graded = (norm ** 1.14) * 255.0
    scale = np.array([0.62, 0.54, 0.68], dtype=np.float32)[None, None, :]
    graded = np.clip(graded * scale, 0.0, 255.0)

    arr[hair_m] = graded[hair_m]
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGB").save(OUT_HAIR_V2_ALBEDO, format="PNG", compress_level=4)
    print(f"[HairV2Color] Saved rich plum-violet 4K hair albedo -> {OUT_HAIR_V2_ALBEDO} ({os.path.getsize(OUT_HAIR_V2_ALBEDO)/(1024*1024):.2f} MB)")


if __name__ == "__main__":
    main()
