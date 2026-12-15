# Geometric visibility (ID) masks by ray casting from the acceptance cameras. usage: blender -b --factory-startup -P c1_visibility.py -- outdir
import sys, os, json, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P
from mathutils import Vector

W, H, FOV, DIST = 960, 540, 7.0, 0.4
MUCOSA = ['cav', 'p_vest', 'p_palate', 'p_soft', 'p_floor', 'p_oroph']
# ids: 0 none, 1 skin, 2 skin back face, 3 mucosa, 4 tongue, 5 gum_u, 6 gum_l, 7 mucosa seen from its back, 11..47 tooth FDI
STATES = ['Baseline', 'Vestibule', 'Full']


def camera(sc):
    U = sc.oral['Suiyue_Teeth_Upper'].base
    L = sc.oral['Suiyue_Teeth_Lower'].base
    uc = U[np.abs(U[:, 0]) < 0.0025]
    return np.array([0.0, (uc[:, 1].min() + U[:, 1].max()) / 2, (U[:, 2].max() + L[:, 2].min()) / 2])


def pack(sc, surf):
    V, T, ids, off = [], [], [], 0
    fdi = {}
    for jaw, key in (('Suiyue_Teeth_Upper', 'teeth_u'), ('Suiyue_Teeth_Lower', 'teeth_l')):
        lab = np.zeros(len(sc.oral[jaw].base), int)
        for t in sc.teeth[jaw]:
            lab[t['verts']] = t['fdi']
        fdi[key] = lab
    for k, (v, t) in surf.items():
        if k in fdi:
            i = fdi[k][t[:, 0]]
        else:
            i = np.full(len(t), 1 if k == 'skin' else 3 if k in MUCOSA else 4 if k in ('tongue', 'p_tongue') else 5 if k == 'gum_u' else 6)
        used, inv = np.unique(t, return_inverse=True)
        V.append(v[used])
        T.append(inv.reshape(-1, 3) + off)
        off += len(used)
        ids.append(i)
    return np.vstack(V), np.vstack(T), np.concatenate(ids)


def render_ids(sc, surf, mc, yaw, w=W, h=H):
    V, T, ids = pack(sc, surf)
    bv = C.bvh(V, T)
    y = math.radians(yaw)
    pos = mc + DIST * np.array([-math.sin(y), -math.cos(y), 0.0])
    f = (mc - pos) / DIST
    r = np.cross(f, (0, 0, 1))
    r /= np.linalg.norm(r)
    u = np.cross(r, f)
    th = math.tan(math.radians(FOV) / 2)
    img = np.zeros((h, w), np.uint8)
    depth = np.zeros((h, w), np.float32)
    o = Vector(pos)
    xs = ((np.arange(w) + 0.5) / w * 2 - 1) * th * w / h
    ys = (1 - (np.arange(h) + 0.5) / h * 2) * th
    for j in range(h):
        base = f + u * ys[j]
        for i in range(w):
            d = Vector(base + r * xs[i])
            d.normalize()
            loc, nrm, fi, dist = bv.ray_cast(o, d, 1.0)
            if loc is None:
                continue
            k = int(ids[fi])
            if k in (1, 3) and nrm.dot(d) > 0:
                k = 2 if k == 1 else 7
            img[j, i] = k
            depth[j, i] = loc.y * 1000
    return img, depth


def enclosed_holes(img):
    """no-hit pixels not connected to the image border"""
    empty = img == 0
    seen = np.zeros_like(empty)
    stack = [(j, i) for j in range(img.shape[0]) for i in (0, img.shape[1] - 1) if empty[j, i]]
    stack += [(j, i) for i in range(img.shape[1]) for j in (0, img.shape[0] - 1) if empty[j, i]]
    for p in stack:
        seen[p] = True
    while stack:
        j, i = stack.pop()
        for a, b in ((j + 1, i), (j - 1, i), (j, i + 1), (j, i - 1)):
            if 0 <= a < img.shape[0] and 0 <= b < img.shape[1] and empty[a, b] and not seen[a, b]:
                seen[a, b] = True
                stack.append((a, b))
    return empty & ~seen


def stats(img, depth):
    n = {int(k): int(v) for k, v in zip(*np.unique(img, return_counts=True))}
    teeth = {k: v for k, v in n.items() if k >= 11}
    holes = int(enclosed_holes(img).sum())
    mucosa = n.get(3, 0) + n.get(7, 0)
    inner = sum(teeth.values()) + mucosa + n.get(4, 0) + n.get(5, 0) + n.get(6, 0) + n.get(2, 0) + holes
    deep = int(((img == 3) & (depth > -55)).sum())
    s = dict(aperture_px=inner, teeth_upper_px=sum(v for k, v in teeth.items() if k < 30), teeth_lower_px=sum(v for k, v in teeth.items() if k >= 30),
             posterior_teeth_px=sum(v for k, v in teeth.items() if k % 10 >= 4), molar_px=sum(v for k, v in teeth.items() if k % 10 >= 6),
             gum_upper_px=n.get(5, 0), gum_lower_px=n.get(6, 0), mucosa_px=mucosa, mucosa_deep_px=deep, tongue_px=n.get(4, 0),
             leak_skin_backface_px=n.get(2, 0), leak_mucosa_backface_px=n.get(7, 0), leak_hole_px=holes,
             per_tooth_px=dict(sorted(teeth.items())))
    s['share_of_aperture'] = {k[:-3]: round(v / inner, 4) if inner else 0 for k, v in s.items() if k.endswith('_px') and k != 'aperture_px' and not isinstance(v, dict)}
    s['aperture_share_of_frame'] = round(inner / img.size, 5)
    return s


if __name__ == '__main__':
    out = sys.argv[sys.argv.index('--') + 1]
    os.makedirs(out, exist_ok=True)
    sc = S.Scene()
    mc = camera(sc)
    R = {'camera': dict(target_mm=np.round(mc * 1000, 3).tolist(), vertical_fov_deg=FOV, distance_m=DIST, yaws_deg={'front': 0, 'q45': 45},
                        note='yaw rotates the camera towards the character right (-X, Blender). Mask resolution %dx%d.' % (W, H)),
         'results': {}}
    for st in STATES:
        for lv in C.LEVELS:
            surf = P.state_surfaces(sc, lv, st)
            for vn, yaw in (('front', 0), ('q45', 45)):
                img, depth = render_ids(sc, surf, mc, yaw)
                np.savez_compressed(os.path.join(out, f'{st}_{vn}_A{lv:03d}.npz'), id=img)
                R['results'].setdefault(st, {}).setdefault(vn, {})[lv] = stats(img, depth)
        print('VIS done', st, flush=True)
    json.dump(R, open(os.path.join(out, 'visibility.json'), 'w'), indent=1)
    print('VIS mc', R['camera']['target_mm'])
    for vn in ('front', 'q45'):
        for lv in (25, 50, 75, 100):
            for st in STATES:
                s = R['results'][st][vn][lv]
                print('VIS', vn, lv, f'{st:9s}', 'ap', s['aperture_px'], 'tU', s['teeth_upper_px'], 'tL', s['teeth_lower_px'], 'post', s['posterior_teeth_px'], 'molar', s['molar_px'],
                      'gU', s['gum_upper_px'], 'gL', s['gum_lower_px'], 'muc', s['mucosa_px'], 'deep', s['mucosa_deep_px'], 'tong', s['tongue_px'],
                      'leak', s['leak_skin_backface_px'], s['leak_mucosa_backface_px'], s['leak_hole_px'])
