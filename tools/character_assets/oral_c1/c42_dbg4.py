import sys, os, numpy as np, collections
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.argv = [sys.argv[0], '--', 'docs/for-ai/r8_l2/data']
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'c42_l2a2.py')).read().split("base_tot, _ = score")[0])
V = b.R0
n, area = tri_normals(V, T)
cl = sorted(bad_tris)
left = [i for i in cl if V[T[i]].mean(0)[0] > 0]
cen = V[T].mean(1)
cp = V[W.ring[36]]
# reference outward normal: mean normal of non-cluster tris within 6 mm of the corner vertex
ref = [i for i in range(len(T)) if i not in bad_tris and np.linalg.norm(cen[i] - cp) < 6 * MM and cen[i][0] > 0]
rn = n[ref].mean(0); rn /= np.linalg.norm(rn)
print('DB4 ref normal', np.round(rn, 2).tolist(), 'ref tris', len(ref), 'ref consistency', round(float(np.mean(n[ref] @ rn > 0)), 2))
inv = [i for i in left if n[i] @ rn < 0]
print('DB4 left cluster', len(left), 'inverted vs ref', len(inv))
# connected components of the inverted set via shared vertices
par = {}
def f(x):
    while par.setdefault(x, x) != x:
        par[x] = par[par[x]]; x = par[x]
    return x
for i in inv:
    for v in T[i]:
        par[f(int(v))] = f(int(T[i][0]))
comp = collections.defaultdict(list)
for i in inv:
    comp[f(int(T[i][0]))].append(i)
for k, ts in comp.items():
    c = cen[ts].mean(0)
    print('DB4 inverted component', len(ts), 'tris', 'centre rel corner mm', np.round((c - cp) / MM, 2).tolist(), 'area mm2', round(float(area[ts].sum() / MM / MM), 3), 'mean n', np.round(n[ts].mean(0), 2).tolist())
# neighbours of the inverted set: are there tris around them on the normal side (is it a folded flap or a mesh with a wrong-winding patch)
print('DB4 ring dist of inverted', [round(float(W.dist[T[i]].min() / MM), 1) for i in inv][:20])
# unique vertices of inverted component and their positions relative to non-inverted neighbours
vs = sorted({int(v) for i in inv for v in T[i]})
print('DB4 inverted verts', len(vs), [np.round((V[v] - cp) / MM, 1).tolist() for v in vs][:14])
