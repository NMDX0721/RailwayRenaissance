# R8-L2 step 3: L2-B local topology repair (faces only; vertex set, vertex indices, UV, skin weights and shape keys untouched): the folded flap
# (inverted triangle component next to each mouth corner) is removed and its hole re-triangulated from the existing boundary vertices.
# usage: blender -b --factory-startup -P c42_l2b.py -- outdir(data)
import sys, os, json, time, collections, itertools, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c42_common import *

out = os.path.abspath(sys.argv[sys.argv.index('--') + 1])
b = Base()
W, T = b.W, b.T
ringset = set(W.ring)
SAMPLE = list(range(0, 101, 5))
cen0 = lambda V: V[T].mean(1)


def inverted_components(V, bad):
    """connected (via shared edges) triangles of `bad` whose mean normal opposes the mean normal of the tris around them"""
    n, area = tri_normals(V, T)
    bad = set(bad)
    em = collections.defaultdict(list)
    for i, t in enumerate(T):
        for a, c in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
            em[tuple(sorted((a, c)))].append(i)
    adj = collections.defaultdict(set)
    for e, ts in em.items():
        for x in ts:
            for y in ts:
                if x != y and x in bad and y in bad:
                    adj[x].add(y)
    seen, comps = set(), []
    for s in sorted(bad):
        if s in seen:
            continue
        st, comp = [s], []
        seen.add(s)
        while st:
            x = st.pop()
            comp.append(x)
            for y in adj[x]:
                if y not in seen:
                    seen.add(y)
                    st.append(y)
        comps.append(comp)
    vt = collections.defaultdict(list)
    for i, t in enumerate(T):
        for v in t:
            vt[int(v)].append(i)
    res = []
    for comp in comps:
        around = {j for i in comp for v in T[i] for j in vt[int(v)]} - set(comp) - bad
        if not around:
            continue
        rn = n[list(around)].mean(0)
        cn = n[comp].mean(0)
        res.append(dict(tris=comp, opposes=bool(np.dot(rn, cn) < 0), dot=round(float(np.dot(rn, cn) / max(np.linalg.norm(rn) * np.linalg.norm(cn), 1e-12)), 2), n_around=len(around)))
    return res


bad = set()
for lv in (0, 25, 50, 75, 100):
    V = b.lerp(b.R0, b.R1, lv)
    d = defects(b, V, lv, crown=False)
    for x, y in d['pairs']:
        bad |= {x, y}
    for x, y in d['folds']:
        bad |= {x, y}
    bad |= set(d['flips'])
flap = set()
info = {}
for lv in (0, 100):
    V = b.lerp(b.R0, b.R1, lv)
    comps = inverted_components(V, bad)
    info[str(lv)] = [dict(size=len(c_['tris']), opposes=c_['opposes'], dot=c_['dot'], x_mm=round(float(V[T[c_['tris']]].mean((0, 1))[0] / MM), 1)) for c_ in comps]
    for c_ in comps:
        if c_['opposes']:
            flap |= set(c_['tris'])
print('L2B inverted components', info, 'flap tris', len(flap), flush=True)


def boundary_loops(tris):
    ec = collections.Counter()
    de = {}
    for i in tris:
        t = T[i]
        for a, c in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
            ec[tuple(sorted((a, c)))] += 1
            de[(a, c)] = i
    nxt = collections.defaultdict(list)
    for (a, c), i in de.items():
        if ec[tuple(sorted((a, c)))] == 1:
            nxt[int(a)].append(int(c))
    loops, used = [], set()
    for s in list(nxt):
        if s in used:
            continue
        loop, cur = [s], s
        used.add(s)
        while True:
            n_ = [x for x in nxt[cur] if x not in used]
            if not n_:
                break
            cur = n_[0]
            used.add(cur)
            loop.append(cur)
        loops.append(loop)
    return loops


def fill_min_area(loop, X0, X1):
    """minimum-area triangulation (DP) of an ordered loop; area summed at both Mouth_A ends"""
    k = len(loop)
    P0, P1 = X0[loop], X1[loop]
    ar = lambda i, j, m: (np.linalg.norm(np.cross(P0[j] - P0[i], P0[m] - P0[i])) + np.linalg.norm(np.cross(P1[j] - P1[i], P1[m] - P1[i]))) / 2
    cost = {}
    choice = {}
    for span in range(2, k):
        for i in range(0, k - span):
            j = i + span
            best = (1e30, None)
            for m in range(i + 1, j):
                c = cost.get((i, m), 0) + cost.get((m, j), 0) + ar(i, m, j)
                if c < best[0]:
                    best = (c, m)
            cost[(i, j)], choice[(i, j)] = best
    tris = []
    st = [(0, k - 1)]
    while st:
        i, j = st.pop()
        if j - i < 2:
            continue
        m = choice[(i, j)]
        tris.append((loop[i], loop[m], loop[j]))
        st += [(i, m), (m, j)]
    return tris


def evaluate_topology(Tn):
    nbse = retopo(b, Tn)
    tot = dict(pairs=0, flips=0, folds=0, crown=0)
    for lv in SAMPLE:
        V = b.lerp(b.R0, b.R1, lv)
        d = defects(nbse, V, lv)
        tot['pairs'] += len(d['pairs']); tot['flips'] += len(d['flips']); tot['folds'] += len(d['folds']); tot['crown'] += sum(len(v) for v in d['crown'].values())
    return tot


print('L2B baseline', evaluate_topology(T), flush=True)
keep = [i for i in range(len(T)) if i not in flap]
loops = boundary_loops(flap)
print('L2B flap boundary loops', [len(l_) for l_ in loops], flush=True)
newtris = []
for lp in loops:
    # orientation of the fill: same winding as the surrounding triangles -> use the loop order (boundary of the removed tris keeps their winding)
    newtris += fill_min_area(lp, b.R0, b.R1)
Tn = np.vstack([T[keep], np.array(newtris)]) if newtris else T[keep]
res = evaluate_topology(Tn)
print('L2B after remove+fill', res, 'removed', len(flap), 'added', len(newtris), flush=True)
json.dump(dict(flap_components=info, flap_tris=sorted(int(i) for i in flap), loops=[[int(v) for v in l_] for l_ in loops], new_tris=[[int(x) for x in t] for t in newtris], result=res), open(os.path.join(out, 'l2b_attempt1.json'), 'w'), indent=1)
