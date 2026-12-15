# Candidate set of R8-C1.1 (shared by the run / export / figure scripts)
import numpy as np
import c1_proxy as P, c11_lining as L


def make_all(sc, env):
    bag = L.Bag(sc)
    lin = P.build_lining(sc)
    cands = {
        'ORIG': dict(V0=bag.V0, V1=bag.V1, T=bag.T, junction=bag.B, bag=bag, info={'note': 'original A3 oral bag, subdivided once (baseline reference, not a candidate)'}),
        'R03A': dict(V0=lin['V0'], V1=lin['V1'], T=lin['T'], junction=lin['junction'], bag=bag, info={'note': '03-A lining proxy (reference)'}),
        'A': L.build(sc, env, 'A'),
        'B': L.build(sc, env, 'B'),
        'C35': L.build(sc, env, 'C', seam_ramp=0.35),
        'C50': L.build(sc, env, 'C', seam_ramp=0.5),
        'C35R': L.build(sc, env, 'C', repaired=True, seam_ramp=0.35),
    }
    for n in ('A', 'B', 'C35', 'C50', 'C35R'):
        cands[n]['name'] = n
    return cands


NOTES = {
    'ORIG': 'original A3 oral bag (baseline reference)',
    'R03A': '03-A lining proxy (reference, rejected as 03-B base)',
    'A': 'A: keep the A3 junction ring, 03-A union push, local re-wiring (edge flips) of the first rows',
    'B': 'B: inner attachment ring 2.5 mm inside the A3 ring; the strip between them is frozen (embedded seam), union push beyond it',
    'C35': 'C: arch-constrained zoned inflation along the tissue normal, bounded gradient 0.35 near the ring, closure loop',
    'C50': 'C with gradient bound 0.50 (less crown penetration, more distortion)',
    'C35R': 'C35 on a HYPOTHETICAL A3 lower-lip ring repair (isolated in memory; diagnostic only)',
}
