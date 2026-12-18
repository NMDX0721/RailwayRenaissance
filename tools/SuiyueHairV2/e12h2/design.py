"""H2-B1 design: explicit front/back correspondence for the outer-corner end wall of the LEFT eye.
Writes tools/SuiyueHairV2/e12h2/rim.txt (read by SuiyueEyeLabH2.cs):
  V <name> <uvSrcVertex> <src:coef> ...     new vertex = linear combination of F2 vertices (positions, normals, all blendshape deltas)
  WALL <front names...> / BACK <back names...>   paired rings, upper-inner -> outer corner -> lower-inner
  FILL <a> <b> <c>                            missing faces of the front sheet (names or vertex indices)
Vertex indices are Unity indices of the F2 mesh (original skin vertices)."""
import sys; sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
exec(open("tools/SuiyueHairV2/e12h2/boundary.py").read().split("# picture:")[0])
from PIL import Image
S = m["states"]; rest = P
def unity_of(u, island):
    """Unity vertex for a welded vertex, taken from the boundary triangle of that island (keeps the right UV chart)"""
    for e, l in bnd.items():
        if u in e and int(m["isl"][l[0][0]]) == island:
            for k in m["tri"][l[0][0]]:
                if w[k] == u: return int(m["ids"][k])
    for t in skin:
        if int(m["isl"][t]) == island:
            for k in m["tri"][t]:
                if w[k] == u: return int(m["ids"][k])
    raise SystemExit(f"w{u} not on island {island}")
L = lambda loop, j: loops[loop][j]
# back sheet (island 2) rim: clean and complete. front twin on island 0 given as welded ids of loops 1/5.
back  = [L(4,18),L(4,17),L(4,16),L(4,15),L(4,14),L(4,13),L(4,12),L(4,11),L(4,10),L(4,9),L(4,8),L(4,7),L(4,6),L(4,5),L(4,4),L(4,3),L(4,2),L(4,1),
         L(3,5),L(3,6),L(3,7),L(3,8),L(3,9),L(3,10),L(3,11),L(3,12),L(3,13),L(3,14),L(3,15),L(3,16),L(3,17)]
twin  = [L(5,10),L(5,9),L(5,8),L(5,7),L(5,6),L(5,5),L(5,4),L(5,3),L(5,2),None,None,None,None,L(1,3),L(1,4),L(1,5),L(1,6),L(1,8),
         L(1,13),L(1,14),L(1,15),L(1,16),L(1,18),L(1,19),L(1,20),L(1,21),L(1,22),None,L(1,25),L(1,26),L(1,27)]
W2 = W
def chord(bu, a, b):      # front point on the straight front-sheet edge a-b, at the XY of back vertex bu
    d = W2[b][:2] - W2[a][:2]; t = float(np.clip((W2[bu][:2] - W2[a][:2]) @ d / (d @ d), 0, 1)); return t
lines = []; fnames = []; bnames = []
pos = {}
def add(name, uvsrc, combo):
    lines.append(f"V {name} {uvsrc} " + " ".join(f"{i}:{c:.6f}" for i, c in combo))
    return name
for i, (bu, fu) in enumerate(zip(back, twin)):
    b = unity_of(bu, 2); bnames.append(add(f"B{i}", b, [(b, 1)]))
    if fu is not None:
        f = unity_of(fu, 0); fnames.append(add(f"F{i}", f, [(f, 1)]))
    elif i in (9, 10, 11, 12):                       # upper corner: the front edge is the straight chord 5.0-5.2 (B9) or 5.0-1.3 (B10..B12)
        a, c = (L(5,2), L(5,0)) if i == 9 else (L(1,3), L(5,0)); t = chord(bu, c, a)
        ia, ic = unity_of(a, 0), unity_of(c, 0); fnames.append(add(f"F{i}", ic if t < .5 else ia, [(ic, 1 - t), (ia, t)]))
    else:                                            # lower notch (back 3.14): front twin = back vertex + the front-back offset of its two neighbours
        p13, p15 = unity_of(L(3,13), 2), unity_of(L(3,15), 2); f13, f15 = unity_of(L(1,22), 0), unity_of(L(1,25), 0)
        fnames.append(add(f"F{i}", f13, [(b, 1), (f13, .5), (p13, -.5), (f15, .5), (p15, -.5)]))
u = lambda loop, j: str(unity_of(L(loop, j), 0))
fill = []
# lower notch of the front sheet (1.22-1.23-1.24-1.25), sliver 1.16-1.17-1.18
fill += [("F26", u(1,23), "F27"), ("F27", u(1,23), u(1,24)), ("F27", u(1,24), "F28")]
fill += [("F21", u(1,17), "F22")]
# upper corner notch between 5.0, the 1.1 spur and 1.3
fill += [(u(5,0), u(1,1), "F13")]
# upper notch above the lash (D4b): the front sheet lacks (5.0, 5.1, 5.2), the back sheet has it; and the tip of the corner spur
fill += [(u(5,0), u(5,1), u(5,2)), (u(1,1), u(1,2), u(1,3))]
lines.append("WALL " + " ".join(fnames)); lines.append("BACK " + " ".join(bnames))
lines += [f"FILL {a} {b} {c}" for a, b, c in fill]
open("tools/SuiyueHairV2/e12h2/rim.txt", "w").write("\n".join(lines) + "\n")
# audit: front-back offset, UV chart coherence and albedo colour along the rim
tex = np.array(Image.open("Library/E12H1/tex_F2_0_BaseMap.png").convert("RGB")); H, Wd = tex.shape[:2]
uvmap = {int(i): m["uv"][k] for k, i in enumerate(m["ids"])}; posmap = {int(i): P[k] for k, i in enumerate(m["ids"])}
def col(v): x, y = uvmap[v]; return tex[min(H - 1, int((1 - y % 1) * H)), min(Wd - 1, int((x % 1) * Wd))]
for i, (bu, fu) in enumerate(zip(back, twin)):
    b = unity_of(bu, 2); f = unity_of(fu, 0) if fu is not None else None
    off = posmap[f] - posmap[b] if f is not None else None
    print(i, b, f, "off", None if off is None else off.round(1), "uvF", None if f is None else uvmap[f].round(3), col(f) if f is not None else "", "uvB", uvmap[b].round(3), col(b))
