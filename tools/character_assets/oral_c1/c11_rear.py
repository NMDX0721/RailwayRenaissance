# R8-C1.1 step 3: rear-tooth visibility diagnosis. Which part of the lip opening does each visible posterior-tooth ray pass, and which factor
# (lip opening width, arch position, lining) changes the visible posterior tooth area. No blocking geometry is added.
# usage: blender -b --factory-startup -P c11_rear.py -- outdir
import sys, os, json, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P, c1_visibility as VIS, c11_lining as L, c11_cands as CD
from mathutils import Vector

MM = 0.001
out = sys.argv[sys.argv.index('--') + 1]
os.makedirs(out, exist_ok=True)
sc = S.Scene()
env = L.Env(sc)
mc = VIS.camera(sc)
W, H = 480, 270
cands = CD.make_all(sc, env)
bag = cands['ORIG']['bag']
ring_ids = [v for v in bag.B]


def width_field(V, k):
    wx = 1 - P.smooth01((np.abs(V[:, 0]) - 24 * MM) / (16 * MM))
    wz = 1 - P.smooth01((np.abs(V[:, 2] - mc[2]) - 12 * MM) / (13 * MM))
    wy = 1 - P.smooth01((V[:, 1] + 0.055) / 0.02)
    o = V.copy()
    o[:, 0] *= 1 + (k - 1) * wx * wz * wy
    return o


def camera_rays(yaw):
    y = math.radians(yaw)
    pos = mc + VIS.DIST * np.array([-math.sin(y), -math.cos(y), 0.0])
    f = (mc - pos) / VIS.DIST
    r = np.cross(f, (0, 0, 1))
    r /= np.linalg.norm(r)
    u = np.cross(r, f)
    th = math.tan(math.radians(VIS.FOV) / 2)
    xs = ((np.arange(W) + 0.5) / W * 2 - 1) * th * W / H
    ys = (1 - (np.arange(H) + 0.5) / H * 2) * th
    return pos, f, r, u, xs, ys


def render(surf, yaw):
    V, T, ids = VIS.pack(sc, surf)
    bv = C.bvh(V, T)
    pos, f, r, u, xs, ys = camera_rays(yaw)
    img = np.zeros((H, W), np.uint8)
    hit = np.zeros((H, W, 3), np.float32)
    o = Vector(pos)
    for j in range(H):
        base = f + u * ys[j]
        for i in range(W):
            d = Vector(base + r * xs[i])
            d.normalize()
            loc, nrm, fi, dist = bv.ray_cast(o, d, 1.0)
            if loc is None:
                continue
            k = int(ids[fi])
            if k in (1, 3) and nrm.dot(d) > 0:
                k = 2 if k == 1 else 7
            img[j, i] = k
            hit[j, i] = loc
    return img, hit, pos


def posterior(img):
    return (img >= 11) & (img < 30) & (img % 10 >= 4)


def seg_of(p, c):
    a = math.degrees(math.atan2(p[2] - c[2], p[0] - c[0]))
    if 35 <= a <= 145:
        return 'upper_lip_edge'
    if -145 <= a <= -35:
        return 'lower_lip_edge'
    return 'corner_left(+x)' if abs(a) < 35 else 'corner_right(-x)'


def base_surf(level, k=1.0, dy=0.0, lining=None):
    s = sc.surfaces(level)
    if k != 1.0:
        V, T = s['skin']
        s['skin'] = (width_field(V, k), T)
    if dy:
        for key in ('teeth_u', 'teeth_l', 'gum_u', 'gum_l'):
            V, T = s[key]
            s[key] = (V + np.array([0, dy, 0]), T)
    if lining is None:
        if k != 1.0:
            V, T = s['cav']
            s['cav'] = (width_field(V, k), T)
    else:
        c = cands[lining]
        s.pop('cav')
        V = c['V0'] * (1 - level / 100.0) + c['V1'] * level / 100.0
        s['p_vest'] = (width_field(V, k) if k != 1.0 else V, c['T'])
    return s


res = {'camera': 'acceptance camera (front, 45 deg), diagnostic resolution %dx%d' % (W, H), 'entry': {}, 'factorial': {}}
# ---- entry analysis: baseline, A=50 / 100, front and 45 deg
for lv in (50, 100):
    ringpts = (bag.V0 * (1 - lv / 100.0) + bag.V1 * lv / 100.0)[ring_ids]
    rc = ringpts.mean(0)
    for vn, yaw in (('front', 0), ('q45', 45)):
        img, hit, pos = render(base_surf(lv), yaw)
        np.savez_compressed(os.path.join(out, f'rear_entry_A{lv:03d}_{vn}.npz'), id=img)
        m = posterior(img)
        per = {}
        for (j, i) in zip(*np.where(m)):
            q = hit[j, i].astype(float)
            d = q - pos
            L_ = np.linalg.norm(d)
            d /= L_
            t = np.clip((ringpts - pos) @ d, 0, L_)
            dist = np.linalg.norm(ringpts - (pos + t[:, None] * d), axis=1)
            k = int(np.argmin(dist))
            tooth = int(img[j, i])
            e = per.setdefault(tooth, dict(px=0, clearance=[], seg={}, entry_x=[]))
            e['px'] += 1
            e['clearance'].append(float(dist[k]) / MM)
            sg = seg_of(ringpts[k], rc)
            e['seg'][sg] = e['seg'].get(sg, 0) + 1
            ty = (rc[1] - pos[1]) / d[1] if abs(d[1]) > 1e-9 else 0
            e['entry_x'].append(float((pos + ty * d)[0]) / MM)
        res['entry'][f'A{lv}_{vn}'] = {str(t): dict(px=e['px'], clearance_to_lip_edge_mm_median=round(float(np.median(e['clearance'])), 2), clearance_min=round(float(min(e['clearance'])), 2),
                                                    lip_edge_segment_px=e['seg'], ray_x_at_lip_plane_mm=[round(float(np.min(e['entry_x'])), 1), round(float(np.median(e['entry_x'])), 1), round(float(np.max(e['entry_x'])), 1)])
                                       for t, e in sorted(per.items())}
        print('REAR entry', lv, vn, {t: (v['px'], v['lip_edge_segment_px']) for t, v in res['entry'][f'A{lv}_{vn}'].items()}, flush=True)
# ---- factorial ablation (posterior upper teeth px)
for lv in (50, 100):
    for vn, yaw in (('front', 0), ('q45', 45)):
        for k in (1.0, 0.8):
            for dy in (0.0, 0.003):
                for lining in (None, 'C35'):
                    img, hit, pos = render(base_surf(lv, k, dy, lining), yaw)
                    n = {int(a): int(b) for a, b in zip(*np.unique(img, return_counts=True))}
                    post = sum(v for t, v in n.items() if 11 <= t < 30 and t % 10 >= 4)
                    mol = sum(v for t, v in n.items() if 11 <= t < 30 and t % 10 >= 6)
                    ap = sum(v for t, v in n.items() if t >= 2)
                    key = f'A{lv}_{vn}|lip_width_k={k}|arch_shift_back_mm={dy / MM:g}|lining={lining or "original bag"}'
                    res['factorial'][key] = dict(posterior_px=post, molar_px=mol, aperture_px=ap, posterior_share_of_aperture=round(post / ap, 4) if ap else 0)
                    print('REAR fac', key, res['factorial'][key], flush=True)
json.dump(res, open(os.path.join(out, 'rear_teeth_diagnosis.json'), 'w'), indent=1)
print('REAR done')
