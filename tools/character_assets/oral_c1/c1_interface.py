# Machine readable 03-A interface + proxy performance baseline. usage: blender -b --factory-startup -P c1_interface.py -- outdir
import sys, os, json, collections, subprocess, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P

out = sys.argv[sys.argv.index('--') + 1]
sc = S.Scene()
parts = P.build(sc)
MM = 0.001
r = lambda a: np.round(np.asarray(a) / MM, 3).tolist()


def ordered_loop(T):
    ec = collections.Counter(tuple(sorted(e)) for a, b, c in T for e in ((a, b), (b, c), (c, a)))
    adj = collections.defaultdict(list)
    for (a, b), n in ec.items():
        if n == 1:
            adj[a].append(b)
            adj[b].append(a)
    start = min(adj)
    loop, prev, cur = [start], None, start
    while True:
        nxt = [v for v in adj[cur] if v != prev and v != start and v not in loop]
        if not nxt:
            break
        prev, cur = cur, nxt[0]
        loop.append(cur)
    return loop


V0, V1, T, _, _ = P.original_part(sc, 'cav')
ring = ordered_loop(T)
curves = P.interface_curves()
rig = P.jaw_rigid()
pal, soft, floor, port = parts['p_palate'], parts['p_soft'], parts['p_floor'], parts['p_oroph']
NP = port['port_ring']
sweep = json.load(open(os.path.join(out, 'sweep_0_100.json')))['states']['Full']['summary']


def iface(name, pts, owner, direction, lap, note, a100=None, v2='independent', sampled_from='frozen asset'):
    d = dict(id=name, points_mm_A000=r(pts), direction=direction, motion_owner=owner, allowed_overlap=lap, mouth_A_v2_dependency=v2,
             sampled_from=sampled_from, note=note)
    if a100 is not None:
        d['points_mm_A100'] = r(a100)
    return d


I = {
    'interface_version': '03A-0.1 (research draft, NOT frozen)',
    'frozen_baseline': {'tag': 'suiyue_dentition_frozen_v1', 'commit': '5339cca64bc563926230ebc9d296bb22d9e1782d', 'fbx': 'Assets/Models/Characters/Suiyue/T1/Suiyue_R8_T1.fbx',
                        'fbx_sha256': C.FBX_SHA, 'mouth': 'R8-A3 (eca4f5781)', 'dentition_interface': 'docs/for-ai/r8_t2_2/interface.json'},
    'coordinate_space': {'frame': 'Blender world', 'up': '+Z', 'face_forward': '-Y', 'character_left': '+X', 'units': 'mm in this file',
                         'occlusal_plane_z_mm': C.Z0 * 1000, 'unity_conversion': 'unity(x,y,z) = (-x, z, -y) / 1000', 'parent_bone': 'mixamorig:Head (all values in bind pose)'},
    'mouth_A': {'interpolation': 'linear between A000 and A100', 'jaw_rigid_source': 'interface.json objects.Suiyue_Gum_Lower.mouth_A_rigid'},
    'dependency_rule': 'Anything marked mouth_A_v2_dependency != independent is a SAMPLE of the current A3 mouth and must be re-sampled from the body mesh / shape key when Mouth_A V2 exists. It is not a permanent structural constraint of the oral interior.',
    'interfaces': [
        iface('lip_junction_ring', V0[ring], 'body (A3 lips, shape key)', 'normal into the cavity (+Y at front)', 'none: lining shares these vertices',
              'closed loop, %d vertices of the original oral bag where it meets the perioral skin. Lower arc currently sits inside the lower incisor / gum envelope (baseline defect).' % len(ring),
              a100=V1[ring], v2='resample'),
        iface('upper_gum_vestibular_base', curves['Upper']['outer_vestibule_q4'], 'fixed', 'outward / +Z', 'lining may overlap the gum base zone (loop points 4-6)', '17 reference points from the frozen dentition'),
        iface('upper_gum_palatal_base', curves['Upper']['inner_floor_q4'], 'fixed', 'towards the midline', 'palate edge 0.3-0.6 mm inside the gum base', 'hard palate seam; measured max gap %.3f mm' % sweep['separation_max_mm_and_level']['p_palate_seam_to_gum_u_mm'][0]),
        iface('lower_gum_vestibular_base', curves['Lower']['outer_vestibule_q4'], 'jaw', 'outward / -Z', 'lining may overlap the gum base zone', '17 reference points', a100=rig(curves['Lower']['outer_vestibule_q4'])),
        iface('lower_gum_lingual_base', curves['Lower']['inner_floor_q4'], 'jaw', 'towards the midline', 'floor edge 0.3 mm inside the gum base', 'mouth floor seam; measured max gap %.3f mm' % sweep['separation_max_mm_and_level']['p_floor_seam_to_gum_l_mm'][0],
              a100=rig(curves['Lower']['inner_floor_q4'])),
        iface('hard_soft_palate_line', soft['V0'][:17], 'fixed (soft palate side becomes independent in 03-B)', '+Y', 'shared edge', 'proxy position, to be redesigned in 03-B', sampled_from='03-A proxy'),
        iface('oropharynx_port_ring', port['V0'][:NP], 'transition (floor side follows jaw up to 0.5)', '+Y, open ring, never capped by this module', 'collar may overlap lining, soft palate and floor',
              'future pharynx module attaches here; proxy shape only', a100=port['V1'][:NP], v2='motion weights to be re-validated', sampled_from='03-A proxy'),
    ],
    'motion_zones': {
        'fixed': {'parts': ['hard palate', 'upper vestibule near the upper gum'], 'evidence': 'palate proxy: 0 penetration / flips / stretch over A 0..100'},
        'jaw_attached': {'parts': ['mouth floor (front 2/3)', 'lower vestibule near the lower gum'], 'evidence': 'floor proxy follows mouth_A_rigid: edge ratio 0.80..1.05, seam gap 0.3 mm'},
        'transition': {'parts': ['cheek / corner lining', 'port collar'], 'evidence': 'lining proxy needs deformation: edge ratio up to %.2f, %d flipped tris at A100 - not solved by pushing the old bag' % (sweep['parts']['p_vest']['edge_ratio_max'][0], sweep['parts']['p_vest']['flipped_tris'][0])},
        'independent': {'parts': ['tongue', 'soft palate'], 'evidence': 'tongue proxy driven by jaw weight 1.0 (tip) .. 0.35 (root) without penetration; soft palate static this round'}},
    'allowed_design_overlaps': sorted(k for k, v in sweep['between_parts'].items() if v['kind'] == 'design_lap') + ['any oral part | gum base zone (loop points 4,5,6)'],
    'allowed_deformation_zones': {'lining': 'farther than 2.5 mm from lip_junction_ring', 'floor': 'all but the gum seam', 'tongue': 'all', 'soft_palate': 'all but the hard palate line',
                                  'hard_palate': 'none', 'port_ring': 'ring keeps its topology; shape may follow floor / tongue root'},
    'space_bounds_mm': {'source': 'space_measurements.json (original bag) and proxy bounds below',
                        'lining_proxy_A000': [r(parts['p_vest']['V0'].min(0)), r(parts['p_vest']['V0'].max(0))],
                        'lining_proxy_A100': [r(parts['p_vest']['V1'].min(0)), r(parts['p_vest']['V1'].max(0))]},
}
json.dump(I, open(os.path.join(out, 'interface_03a.json'), 'w'), indent=1)

orig = {k: P.original_part(sc, k) for k in ('cav', 'tongue')}
perf = {'note': 'baseline only; proxies carry no LOD and set no budget', 'original': {k: {'vertices_welded': len(v[0]), 'triangles': len(v[2]), 'material': 'shares body material slot 0', 'renderers': 0} for k, v in orig.items()},
        'proxies': {n: {'vertices': len(p['V0']), 'triangles': len(p['T']), 'material_slots': 1, 'renderers': 1,
                        'blendshapes': int(np.abs(p['V1'] - p['V0']).max() > 1e-7), 'ownership': p['ownership']} for n, p in parts.items()},
        'unity_ms_per_frame': 'see unity_cost.txt (indicative CPU-side camera.Render + 1 px readback, 1920x1080; the three states differ by less than the run-to-run noise)'}
perf['proxy_totals'] = {k: sum(v[k] for v in perf['proxies'].values()) for k in ('vertices', 'triangles', 'material_slots', 'renderers', 'blendshapes')}
json.dump(perf, open(os.path.join(out, 'performance_baseline.json'), 'w'), indent=1)
print('IF ring', len(ring), 'totals', perf['proxy_totals'], 'orig tris', {k: v['triangles'] for k, v in perf['original'].items()})
