"""G2 P0: frame-by-frame port of SuiyueFaceController.LateUpdate with the G2c coordinator and the T2 blink. This is an isolated EDIT-MODE SIMULATION of the controller logic (same formulas, dt-driven), NOT a Play Mode run.
Per frame: blinkTimer += dt; b = T2(timer);  smooth = Lerp(smooth, request, 1-exp(-8 dt))  (as the controller does for every non-Blink shape);  final = smooth * (1 - smoothstep(0.45, 0.92, b/100)) (coordinator, AFTER the smoothing,
never written back to request or smooth)."""
import csv, json, math, random
clip = lambda x: min(max(x, 0.0), 1.0)
smoother = lambda x: (lambda t: t ** 3 * (t * (6 * t - 15) + 10))(clip(x))
sstep = lambda a, c, x: (lambda t: t * t * (3 - 2 * t))(clip((x - a) / (c - a)))
def T2(ms):
    c, h, o = 70.0, 15.0, 135.0
    if ms <= 0 or ms >= c + h + o: return 0.0
    if ms <= c: return 100 * smoother(ms / c)
    if ms <= c + h: return 100.0
    return 100 * (1 - smoother(((ms - c - h) / o) ** 0.7))
TOTAL = 220.0; LERP = 8.0
def coord(b, e): return e * (1 - sstep(0.45, 0.92, b / 100.0))
def dts(kind, seed=1, dur=700.0):
    out = []; t = 0.0; rnd = random.Random(seed)
    while t < dur:
        if kind == "jitter": d = rnd.choice([8.3, 11, 16.7, 16.7, 16.7, 22, 33.3, 41.7]) + (60 if abs(t - 100) < 17 else 0)
        else: d = 1000.0 / kind
        out.append(d); t += d
    return out
def run(scn, kind, tag=""):
    """scn: dict(req=lambda t_ms -> request, blinks=[start ms], s0=initial smoothed value)."""
    timer = -1.0; smooth = scn["s0"]; t = 0.0; rows = []; starts = sorted(scn["blinks"]); si = 0; prev_final = None
    for d in dts(kind):
        t += d
        while si < len(starts) and starts[si] <= t - d + 1e-9: timer = 0.0; si += 1          # BlinkOnce() before this LateUpdate
        b = 0.0
        if timer >= 0:
            timer += d
            if timer <= TOTAL: b = T2(timer)
            else: timer = -1.0
        req = scn["req"](t - d)                                                              # request as set at the start of the frame
        smooth = smooth + (req - smooth) * (1 - math.exp(-LERP * d / 1000.0))
        fin = coord(b, smooth)
        rows.append(dict(t=round(t, 2), dt=round(d, 2), blink=round(b, 3), req=round(req, 3), smooth=round(smooth, 3), final=round(fin, 3), jump=round(0 if prev_final is None else fin - prev_final, 3)))
        prev_final = fin
    return rows
SC = {
    "fix0":   dict(req=lambda t: 0.0,  blinks=[0], s0=0.0),  "fix50": dict(req=lambda t: 50.0, blinks=[0], s0=50.0),
    "fix85":  dict(req=lambda t: 85.0, blinks=[0], s0=85.0), "fix100": dict(req=lambda t: 100.0, blinks=[0], s0=100.0),
    "rise35": dict(req=lambda t: 85.0 if t >= 35 else 0.0, blinks=[0], s0=0.0),            # Surprised requested during the closing phase
    "drop130": dict(req=lambda t: 0.0 if t >= 130 else 85.0, blinks=[0], s0=85.0),         # released during the opening phase
    "cancel50": dict(req=lambda t: 0.0 if t >= 50 else 85.0, blinks=[0], s0=85.0),         # Surprised cancelled during the closing phase
    "double": dict(req=lambda t: 85.0, blinks=[0, 300], s0=85.0),
    "restart150": dict(req=lambda t: 85.0, blinks=[0, 150], s0=85.0),                      # BlinkOnce() while a blink is running restarts the timer (existing controller behaviour)
}
FPS = [20, 30, 60, 120, "jitter"]
summary = {}
for sn, sc in SC.items():
    for k in FPS:
        rows = run(sc, k); key = f"{sn}@{k}"
        with open(f"tools/SuiyueHairV2/e12g2/logs/{key.replace('@', '_')}.csv", "w", newline="") as f: w = csv.DictWriter(f, rows[0].keys()); w.writeheader(); w.writerows(rows)
        full = sum(1 for r in rows if r["blink"] >= 92); peak = max(r["blink"] for r in rows)
        over = max(r["final"] - r["smooth"] for r in rows)                                    # must be <= 0
        # largest frame-to-frame jump of the final weight that the coordinator ADDS beyond what the smoothed request alone would change by
        extra = max(abs(r["jump"]) for r in rows)
        tail = rows[-1]; blink_end = next((r["t"] for r in rows if r["t"] > 40 and r["blink"] == 0.0 and r["t"] >= 220 and (sn != "double" or r["t"] > 520) and (sn != "restart150" or r["t"] > 370)), None)
        rec_t = next((r["t"] for r in rows if blink_end and r["t"] >= blink_end and abs(r["final"] - r["smooth"]) < 0.5), None)
        summary[key] = dict(peak_blink=peak, full_close_frames=full, max_final_over_smooth=round(over, 4), max_frame_jump=extra, end_final=tail["final"], end_smooth=tail["smooth"], end_req=tail["req"], recovered=abs(tail["final"] - tail["smooth"]) < 0.01, recover_lag_ms=None if rec_t is None or blink_end is None else round(rec_t - blink_end, 1))
json.dump(summary, open("tools/SuiyueHairV2/e12g2/sim_summary.json", "w"), indent=1)
for k, v in summary.items(): print(k, v)
