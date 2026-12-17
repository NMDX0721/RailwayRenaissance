import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c11_lining as L
sc = S.Scene(); env = L.Env(sc)
for rep in (True,):
    for cl in (1.2,):
        for ramp in (0.35, 0.5, 0.7):
            L.CLEAR_LAT = cl * 0.001
            c = L.build(sc, env, 'C', repaired=rep, seam_ramp=ramp)
            if rep and cl == 1.2 and ramp == 0.35:
                print('SPEC', c['info']['hypothetical_A3_ring_repair'])
            out = []
            for lv in (0, 50, 100):
                r = L.evaluate(c, env, lv)
                out.append((lv, r['pen_ring_zone'], r['pen_other'], r['pen_other_unforced'], r['skin_cross_other'], r['outside_skin_vertices'], r['flipped_vs_A0'], r['edge_ratio_max'], r['edges_over_2x']))
            print('SWP repaired', rep, 'clear_lat', cl, 'ramp', ramp, 'push', c['info']['max_push_mm'], out, flush=True)
