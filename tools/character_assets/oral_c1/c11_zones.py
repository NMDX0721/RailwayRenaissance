# R8-C1.1 steps 2+3b: (1) are the lining triangles that still touch crowns near the ring visible from the acceptance cameras?
# (2) zoning of the old oral bag (inheritable / must replace / duplicated / rear interface) and an old-vs-new space comparison in an experimental copy.
# usage: blender -b --factory-startup -P c11_zones.py -- outdir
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
cands = CD.make_all(sc, env)
bag = cands['ORIG']['bag']
R = {'seam_visibility': {}, 'old_bag_zones': {}, 'old_vs_new_space': {}}


def cam_pos(yaw):
    y = math.radians(yaw)
    return mc + VIS.DIST * np.array([-math.sin(y), -math.cos(y), 0.0])


def tri_cent(V, T):
    return V[T].mean(1)


# ---------------------------------------------------------------- 1. seam visibility
for n in ('R03A', 'A', 'B', 'C35'):
    c = cands[n]
    T = c['T']
    R['seam_visibility'][n] = {}
    for lv in (0, 25, 50, 75, 100):
        V = c['V0'] * (1 - lv / 100.0) + c['V1'] * lv / 100.0
        e = env.get(lv)
        s = e['surf']
        scene = {k: s[k] for k in ('skin', 'teeth_u', 'teeth_l', 'gum_u', 'gum_l')}
        scene['p_vest'] = (V, T)
        Vp, Tp, ids = VIS.pack(sc, scene)
        bv = C.bvh(Vp, Tp)
        cen = tri_cent(V, T)
        gd = bag.dist[T].mean(1) / MM
        zone = gd < 4.0
        crown_bv = [e['crown'][k] for k in ('teeth_u', 'teeth_l', 'gum_u_visible', 'gum_l_visible')]
        pen = np.zeros(len(T), bool)
        zi = np.where(zone)[0]
        sub = C.bvh(V, T[zi])
        for cb in crown_bv:
            for a, _ in sub.overlap(cb):
                pen[zi[a]] = True
        row = {'zone_tris': int(zone.sum()), 'penetrating_tris_in_zone': int(pen.sum())}
        for vn, yaw in (('front', 0), ('q45', 45)):
            pos = cam_pos(yaw)
            vis = np.zeros(len(T), bool)
            for i in zi:
                d = cen[i] - pos
                dist = np.linalg.norm(d)
                d /= dist
                h = bv.ray_cast(Vector(pos), Vector(d), dist - 0.00002)
                vis[i] = h[0] is None
            row[vn] = {'visible_zone_tris': int(vis[zi].sum()), 'visible_and_penetrating': int((vis & pen).sum()),
                       'visible_by_geodesic_band_mm': {f'{a}-{a + 1}': int((vis & (gd >= a) & (gd < a + 1)).sum()) for a in range(4)},
                       'visible_x_range_mm': [round(float(cen[vis, 0].min() / MM), 1), round(float(cen[vis, 0].max() / MM), 1)] if vis.any() else None}
        R['seam_visibility'][n][str(lv)] = row
    print('ZONE seam', n, {lv: (v['penetrating_tris_in_zone'], v['front']['visible_and_penetrating'], v['q45']['visible_and_penetrating']) for lv, v in R['seam_visibility'][n].items()}, flush=True)

# ---------------------------------------------------------------- 2. old bag zones
cen_arch = np.array([0.0, sc.teeth['Suiyue_Teeth_Upper'][0]['c'][1] * 0 + -0.0475, 0.0])
tu = {t['fdi']: t for t in sc.teeth['Suiyue_Teeth_Upper']}
cen_arch[1] = tu[16]['c'][1] + 0.004
backy = bag.V0[:, 1].max()
for lv, Vb in ((0, bag.V0), (100, bag.V1)):
    e = env.get(lv)
    crowns = [e['crown'][k] for k in ('teeth_u', 'teeth_l', 'gum_u_visible', 'gum_l_visible')]
    zone = np.full(len(Vb), 'inside_arch_duplicated', dtype=object)
    ins = np.zeros(len(Vb), bool)
    for i, p in enumerate(Vb):
        if any(L.inside_closed(cb, p) for cb in crowns):
            ins[i] = True
    rad = lambda p: math.hypot(p[0] - cen_arch[0], p[1] - cen_arch[1])
    for i, p in enumerate(Vb):
        best = None
        for cb in crowns:
            loc, nn, _, d = cb.find_nearest(Vector(p))
            if best is None or d < best[0]:
                best = (d, loc)
        outside_arch = rad(p) > rad(best[1]) + 0.2 * MM and p[1] < cen_arch[1] + 0.012
        if ins[i]:
            zone[i] = 'must_replace_embedded_in_crowns'
        elif bag.dist[i] < 3.0 * MM:
            zone[i] = 'seam_zone_geodesic_lt_3mm'
        elif p[1] > backy - 8 * MM:
            zone[i] = 'rear_interface_zone'
        elif outside_arch:
            zone[i] = 'inheritable_vestibule_lining'
    T = bag.T
    Vt = Vb[T]
    area = np.linalg.norm(np.cross(Vt[:, 1] - Vt[:, 0], Vt[:, 2] - Vt[:, 0]), axis=1) / 2
    ztri = np.array([max(set(zone[t]), key=list(zone[t]).count) for t in T])
    R['old_bag_zones'][str(lv)] = {z: dict(vertices=int((zone == z).sum()), area_mm2=round(float(area[ztri == z].sum() / MM / MM), 1)) for z in sorted(set(zone))}
    R['old_bag_zones'][str(lv)]['_total_area_mm2'] = round(float(area.sum() / MM / MM), 1)
    np.savez_compressed(os.path.join(out, f'old_bag_zone_A{lv:03d}.npz'), V=Vb, T=T, zone=zone.astype(str))
    print('ZONE bag', lv, R['old_bag_zones'][str(lv)], flush=True)

# ---------------------------------------------------------------- 3. old-vs-new space (experimental copy only; frozen oral assets are not touched)
c = cands['C35']
W, H = 480, 270
for lv in (50, 100):
    row = {}
    def vstate(label, parts):
        s = sc.surfaces(lv)
        keep = {k: s[k] for k in ('skin', 'teeth_u', 'teeth_l', 'gum_u', 'gum_l', 'tongue')}
        for k, v in parts.items():
            keep[k] = v
        return keep
    Vc = c['V0'] * (1 - lv / 100.0) + c['V1'] * lv / 100.0
    z = np.load(os.path.join(out, f'old_bag_zone_A{lv:03d}.npz' if lv == 100 else 'old_bag_zone_A000.npz'), allow_pickle=True)
    Vo = bag.V0 * (1 - lv / 100.0) + bag.V1 * lv / 100.0
    zv = np.load(os.path.join(out, 'old_bag_zone_A100.npz'), allow_pickle=True)['zone']
    dup_tris = np.array([all(zv[v] in ('inside_arch_duplicated', 'rear_interface_zone') for v in t) for t in bag.T])
    states = {'old oral bag (frozen A3, reference)': {'cav': (Vo, bag.T)},
              'C35 lining only': {'p_vest': (Vc, c['T'])},
              'C35 lining + old bag duplicated zone kept (inside arch / rear)': {'p_vest': (Vc, c['T']), 'cav': (Vo, bag.T[dup_tris])},
              'C35 lining + old bag disabled (experimental copy) + 03-A palate/floor/soft/oropharynx proxies': None}
    for label, parts in states.items():
        if parts is None:
            full = P.state_surfaces(sc, lv, 'Full')
            parts = {k: full[k] for k in full if k.startswith('p_') and k not in ('p_vest',)}
            parts['p_vest'] = (Vc, c['T'])
        surf = vstate(label, parts)
        sr = {}
        for vn, yaw in (('front', 0), ('q45', 45)):
            img, depth = VIS.render_ids(sc, surf, mc, yaw, W, H)
            st = VIS.stats(img, depth)
            sr[vn] = {k: st[k] for k in ('aperture_px', 'mucosa_px', 'mucosa_deep_px', 'tongue_px', 'posterior_teeth_px', 'teeth_lower_px', 'leak_skin_backface_px', 'leak_mucosa_backface_px', 'leak_hole_px')}
        row[label] = sr
        print('ZONE space', lv, label[:40], {v: (sr[v]['mucosa_px'], sr[v]['leak_hole_px'], sr[v]['posterior_teeth_px']) for v in sr}, flush=True)
    R['old_vs_new_space'][f'A{lv}'] = row
json.dump(R, open(os.path.join(out, 'seam_and_old_bag.json'), 'w'), indent=1)
print('ZONE done')
