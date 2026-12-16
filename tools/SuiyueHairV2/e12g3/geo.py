"""G3: geometry-derived numbers from the weights logged in REAL Play Mode (renderer blend-shape weights). Pose = R0 + dB*b/100 + dW*e/100 is exact (G1: 0.0003 mm) so aperture / lid motion are derived, not re-rendered."""
import csv, json
exec(open("tools/SuiyueHairV2/e12g1/matrix.py", encoding="utf-8").read().split("if __name__ ==")[0])
L = lambda n: [{k: float(v) for k, v in r.items()} for r in csv.DictReader(open(f"tools/SuiyueHairV2/e12g3/logs/{n}.csv"))]
out = {}
ap_cache = {}
def ap(b, e):
    k = (round(b, 1), round(e, 1))
    if k not in ap_cache: ap_cache[k] = aperture(state(b, e))
    return ap_cache[k]
for scn in ("fix85", "rise35", "drop130", "cancel50", "double", "repeat150"):
    for fps in (60, 30):
        n = f"t_{scn}_{fps}_p00_g0"; R = L(n); b = [r["rend_blink"] for r in R]; fin = [r["rend_wide"] for r in R]; sm = [r["smoothed_wide"] for r in R]
        P = [state(bb, e) for bb, e in zip(b, fin)]; P0 = [state(bb, e) for bb, e in zip(b, sm)]; Pb = [state(bb, 0) for bb in b]
        step = lambda Q: [float(np.linalg.norm(Q[i] - Q[i - 1], axis=1).max()) for i in range(1, len(Q))]
        s, s0, sb = step(P), step(P0), step(Pb)
        a = [ap(bb, e) for bb, e in zip(b, fin)]; a0 = [ap(bb, e) for bb, e in zip(b, sm)]; abk = [ap(bb, 0) for bb in b]
        # re-glare: after the blink peak, the final Eye_Wide can rise again although the request is 0
        pk = max(range(len(b)), key=lambda i: b[i]); req = [r["req_wide"] for r in R]
        rise = 0.0; rise_at = None; reqzero = False
        for i in range(pk + 1, len(R)):
            if req[i] == 0 and fin[i] > fin[i - 1] + 1e-6: reqzero = True
        # monotonicity of aperture while the blink opens (b decreasing)
        up = [i for i in range(pk + 1, len(R)) if b[i] < b[i - 1] - 1e-6]; dec = sum(1 for i in up if a[i] < a[i - 1] - 0.05)
        out[n] = dict(max_lid_step_mm=round(max(s), 2), max_lid_step_G0_mm=round(max(s0), 2), max_lid_step_blinkonly_mm=round(max(sb), 2),
                      fin_rise_with_request_zero=reqzero, fin_max_after_peak=round(max(fin[pk:]), 1), smooth_max_after_peak=round(max(sm[pk:]), 1),
                      aperture_dec_in_opening=dec, aperture_peak_after_peak=round(max(a[pk:]), 2), aperture_peak_G0=round(max(a0[pk:]), 2), aperture_t=[round(x, 2) for x in a], aperture_G0=[round(x, 2) for x in a0], aperture_blinkonly=[round(x, 2) for x in abk],
                      t=[r["game_ms"] for r in R], blink=b, req=req, smooth=sm, final=fin, step=[round(x, 2) for x in s], step_G0=[round(x, 2) for x in s0])
        print(n, {k: v for k, v in out[n].items() if not isinstance(v, list)}, flush=True)
json.dump(out, open("tools/SuiyueHairV2/e12g3/geo.json", "w"))
