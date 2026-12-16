"""G2: per-frame lid motion produced by the coordinator (Unity-skinned F2 dump, exact linear model) and restore timing, from the simulation logs."""
import csv, json
exec(open("tools/SuiyueHairV2/e12g1/lib3.py", encoding="utf-8").read())
R0 = G["M_B0_W0"]; dB = G["M_B100_W0"] - R0; dW = G["M_B0_W100"] - R0
out = {}
for sn in ("fix85", "rise35", "drop130", "cancel50", "double", "restart150"):
    for fps in ("30", "60", "120", "jitter"):
        rows = list(csv.DictReader(open(f"tools/SuiyueHairV2/e12g2/logs/{sn}_{fps}.csv"))); b = np.array([float(r["blink"]) for r in rows]); sm = np.array([float(r["smooth"]) for r in rows]); fin = np.array([float(r["final"]) for r in rows])
        def step(e): P = [b[i] / 100 * dB + e[i] / 100 * dW for i in range(len(b))]; return np.array([np.linalg.norm(P[i] - P[i - 1], axis=1).max() for i in range(1, len(b))])
        sG2c, sG0, sBl = step(fin), step(sm), step(np.zeros_like(sm))
        # restore: first time after the blink peak at which final reaches 95 % of the smoothed value (ignored when smooth < 2)
        pk = int(np.argmax(b)); t = np.array([float(r["t"]) for r in rows]); rest = None
        for i in range(pk, len(b)):
            if sm[i] > 2 and fin[i] >= 0.95 * sm[i] and b[i] < 45: rest = t[i] - t[pk]; break
        out[f"{sn}@{fps}"] = dict(max_lid_step_G2c_mm=round(float(sG2c.max()), 2), max_lid_step_G0_mm=round(float(sG0.max()), 2), max_lid_step_blinkonly_mm=round(float(sBl.max()), 2), ratio_vs_blinkonly=round(float(sG2c.max() / sBl.max()), 3), ratio_vs_G0=round(float(sG2c.max() / sG0.max()), 3), restore_after_peak_ms=None if rest is None else round(float(rest), 1), final_le_smooth=bool((fin <= sm + 1e-6).all()), final_zero_when_b_ge_92=bool((fin[b >= 92] == 0).all()), full99_frames=int((b >= 99).sum()))
        print(sn, fps, out[f"{sn}@{fps}"])
json.dump(out, open("tools/SuiyueHairV2/e12g2/dyn2.json", "w"), indent=1)
