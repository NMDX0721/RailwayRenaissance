"""H2: true open boundaries of the left-eye skin (position-welded, so UV seams are not counted), and where they are."""
import sys; sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
from layers import *
from PIL import Image, ImageDraw
m = classify(load("F2"))
P = (m["states"]["W0_B0"] - EC) * 1000; w = m["weld"]; n = w.max() + 1
W = np.zeros((n, 3)); W[w] = P
skin = np.nonzero(m["sub"] == 0)[0]
edges = {}
for t in skin:
    a, b, c = w[m["tri"][t]]
    if len({a, b, c}) < 3: continue
    for u, v in ((a, b), (b, c), (c, a)): edges.setdefault((min(u, v), max(u, v)), []).append((t, u, v))
bnd = {e: l for e, l in edges.items() if len(l) == 1}
nonm = {e: l for e, l in edges.items() if len(l) > 2}
near = lambda u, r=24: np.linalg.norm(W[u][:2]) < r
bn = [e for e in bnd if near(e[0]) and near(e[1])]
print("welded verts", n, "boundary edges near eye", len(bn), "non-manifold", sum(1 for e in nonm if near(e[0])))
# undirected chains of boundary edges (paths end at branch vertices)
adj = {}
for u, v in bn: adj.setdefault(u, set()).add(v); adj.setdefault(v, set()).add(u)
used = set(); loops = []
def walk(s, v):
    path = [s, v]; used.add(frozenset((s, v)))
    while len(adj[path[-1]]) == 2:
        x = [q for q in adj[path[-1]] if frozenset((path[-1], q)) not in used]
        if not x: break
        used.add(frozenset((path[-1], x[0]))); path.append(x[0])
    return path
for s0 in [u for u in adj if len(adj[u]) != 2] + list(adj):
    for v in list(adj[s0]):
        if frozenset((s0, v)) not in used: loops.append(walk(s0, v))
loops.sort(key=len, reverse=True)
isl = {}
for t in skin:
    for u in w[m["tri"][t]]: isl[u] = int(m["isl"][t])
for i, L in enumerate(loops):
    q = W[L]
    print(f"loop {i}: {len(L)-1} edges closed={L[0]==L[-1]} island {isl[L[0]]} x {q[:,0].min():.1f}..{q[:,0].max():.1f} y {q[:,1].min():.1f}..{q[:,1].max():.1f} z {q[:,2].min():.1f}..{q[:,2].max():.1f}")
np.save("Library/E12H1/h2_loops.npy", np.array(loops, dtype=object), allow_pickle=True)
# picture: front and outer-45 wire of skin around the eye with loops coloured
cols = [(230,0,0),(0,140,0),(0,0,230),(230,130,0),(150,0,200),(0,160,170),(200,0,120),(100,100,0)]
def draw(yaw, fn, scale=40, cx=-6.0, cy=0.0, size=(1500, 1100)):
    a = math.radians(yaw)
    def pr(p): x = p[0]*math.cos(a) + p[2]*math.sin(a); return (size[0]/2 + (x - cx)*scale, size[1]/2 - (p[1]-cy)*scale)
    im = Image.new("RGB", size, (255,255,255)); d = ImageDraw.Draw(im)
    for t in skin:
        q = W[w[m["tri"][t]]]
        if np.linalg.norm(q.mean(0)[:2]) < 24: d.polygon([pr(p) for p in q], outline=(205,205,205))
    for i, L in enumerate(loops):
        pts = [pr(W[u]) for u in L]; d.line(pts, fill=cols[i % 8], width=4)
        d.text(pts[0], str(i), fill=cols[i % 8])
        for j in range(0, len(L), 5): d.text((pts[j][0]+3, pts[j][1]-10), f"{i}.{j}", fill=(0,0,0))
    im.save(fn)
draw(0, "Library/E12H1/h2_bnd_front.png"); draw(45, "Library/E12H1/h2_bnd_45.png")
