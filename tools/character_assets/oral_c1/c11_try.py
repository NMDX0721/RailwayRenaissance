import sys, os, json, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P, c11_lining as L
sc = S.Scene(); env = L.Env(sc)
t0 = time.time()
bag = L.Bag(sc)
lin = P.build_lining(sc)
cands = {'R03A': dict(V0=lin['V0'], V1=lin['V1'], T=lin['T'], junction=lin['junction'], bag=bag, info={})}
for m in (sys.argv[sys.argv.index('--') + 1:] or ['A', 'B', 'C']):
    cands[m] = L.build(sc, env, m); print('BUILT', m, round(time.time() - t0), {k: v for k, v in cands[m]['info'].items() if k not in ('ring_shift_mm', 'ring_shift_mm_A100', 'ring_unresolved')}, flush=True)
for n, c in cands.items():
    for lv in (0, 25, 50, 75, 100):
        r = L.evaluate(c, env, lv)
        print('EVAL', n, lv, 'pen ring/other', r['pen_ring_zone'], r['pen_other'], 'skincross', r['skin_cross_other'], 'out', r['outside_skin_vertices'], r['outside_skin_max_mm'],
              'flipA0', r['flipped_vs_A0'], 'flipOrig', r['flipped_vs_original_bag'], 'edge', r['edge_ratio_max'], r['edges_over_2x'], 'bnd2skin', r['boundary_to_skin_mm'], flush=True)
