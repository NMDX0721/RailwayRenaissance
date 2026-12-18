"""G1: time - requested Wide - effective Wide - actual eye aperture curves with the T2 blink (offline, exact linear simulation of the Unity-skinned F2 dump)."""
import json, math
exec(open("tools/SuiyueHairV2/e12g1/matrix.py", encoding="utf-8").read().split("if __name__ ==")[0])
def sstep(a, c, x): t = min(max((x - a) / (c - a), 0.0), 1.0); return t * t * (3 - 2 * t)
CANDS = {"G0": lambda b, e: e, "G1": lambda b, e: e * (1 - b), "G2a": lambda b, e: e * (1 - sstep(0.30, 0.95, b)), "G2b": lambda b, e: e * (1 - sstep(0.55, 1.00, b))}
clip = lambda x: min(max(x, 0.0), 1.0); smoother = lambda x: (lambda t: t ** 3 * (t * (6 * t - 15) + 10))(clip(x))
def T2(t):
    c, h, o = 70, 15, 135
    if t <= 0 or t >= c + h + o: return 0.0
    if t <= c: return 100 * smoother(t / c)
    if t <= c + h: return 100.0
    return 100 * (1 - smoother(((t - c - h) / o) ** 0.7))
CANDS["G2c"] = lambda b, e: e * (1 - sstep(0.45, 0.92, b))
DT = 1000 / 60.0; N = 28
def blink(t, starts): return max(T2(t - s) for s in starts)
def wide_req(scn, t):
    if scn in ("S1", "S4"): return 85.0
    if scn == "S2": return 85.0 * (1 - math.exp(-8 * t / 1000))                   # Surprised requested at blink start; controller lerp, speed 8/s
    if scn == "S3": return 85.0 if t < 100 else 85.0 * math.exp(-8 * (t - 100) / 1000)   # emotion released at 100 ms
SC = {"S1": ("Eye_Wide 85 steady", [0]), "S2": ("Eye_Wide request rises 0->85 (lerp 8/s) at blink start", [0]), "S3": ("Eye_Wide request released 85->0 at 100 ms", [0]), "S4": ("Eye_Wide 85, two blinks 300 ms apart", [0, 300])}
out = {}
for scn, (desc, starts) in SC.items():
    rows = []
    for n in range(N * (2 if scn == "S4" else 1)):
        t = n * DT; b = blink(t, starts); er = wide_req(scn, t); rec = dict(t=round(t, 1), blink=round(b, 2), wide_req=round(er, 2))
        for k, f in CANDS.items():
            ee = f(b / 100, er / 100) * 100; P = state(b, ee); rec[k] = dict(e_eff=round(ee, 2), front=round(eye_stats(P, 0.0)[0], 2), height=round(aperture(P), 2), side=round(eye_stats(P, -85.0)[0], 2))
        rec["blink_only"] = dict(height=round(aperture(state(b, 0)), 2), front=round(eye_stats(state(b, 0), 0.0)[0], 2))
        rows.append(rec)
    out[scn] = dict(desc=desc, rows=rows); print(scn, "done", flush=True)
json.dump(out, open("tools/SuiyueHairV2/e12g1/dyn.json", "w"))
