"""H2-B2: rim spec for the extended candidate. Takes H2-B1's rim.txt unchanged and extends the paired rings along the
welded open boundaries: upper lid +1 column (x -7.1 -> -4.8 mm; the next original rim vertex would be at -1.3, outside
the approved ~-4 mm), lower lid +4 columns (x -7.8 -> -3.6 mm). Writes rim_b2.txt. Needs the H1 export (Library/E12H1)."""
import sys, io, contextlib
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
g = {}
with contextlib.redirect_stdout(io.StringIO()):
    exec(open("tools/SuiyueHairV2/e12h2/boundary.py").read().split("# picture:")[0], g)
np, L, W, w, m, skin = g["np"], g["loops"], g["W"], g["w"], g["m"], g["skin"]

def unity(u, island):
    for t in skin:
        if int(m["isl"][t]) == island:
            for k in m["tri"][t]:
                if w[k] == u: return int(m["ids"][k])
    raise SystemExit(f"w{u} not on island {island}")

# (name, back welded vertex = loop/index on island 2, front welded vertex = loop/index on island 0)
upper = [("U1", L[4][19], L[5][11])]
lower = [("E1", L[3][18], L[1][28]), ("E2", L[3][19], L[1][29]), ("E3", L[3][20], L[1][30]), ("E4", L[3][21], L[1][31])]
lines = open("tools/SuiyueHairV2/e12h2/rim.txt").read().splitlines()
v = [l for l in lines if l.startswith("V ")]; fill = [l for l in lines if l.startswith("FILL ")]
wall = next(l for l in lines if l.startswith("WALL ")).split()[1:]
back = next(l for l in lines if l.startswith("BACK ")).split()[1:]
for name, bu, fu in upper + lower:
    b, f = unity(bu, 2), unity(fu, 0); off = W[fu] - W[bu]
    assert abs(off[0]) < 0.05 and abs(off[1]) < 0.05 and 1.4 < off[2] < 1.8, (name, off)     # same XY, front sheet 1.6 mm ahead
    v += [f"V F{name} {f} {f}:1.000000", f"V B{name} {b} {b}:1.000000"]
    print(name, "back", b, W[bu].round(2), "front", f, "offset", off.round(2))
wall = [f"F{n}" for n, *_ in upper] + wall + [f"F{n}" for n, *_ in lower]
back = [f"B{n}" for n, *_ in upper] + back + [f"B{n}" for n, *_ in lower]
open("tools/SuiyueHairV2/e12h2b/rim_b2.txt", "w").write("\n".join(v + ["WALL " + " ".join(wall), "BACK " + " ".join(back)] + fill) + "\n")
