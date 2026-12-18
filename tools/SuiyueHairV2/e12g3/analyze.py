"""G3: statistics from the REAL Play Mode per-frame logs (Library/E12G3/logs -> tools/.../e12g3/logs). One summary row per run."""
import csv, glob, json, os, statistics as st, shutil
SRC = "Library/E12G3/logs/"; DST = "tools/SuiyueHairV2/e12g3/logs/"; os.makedirs(DST, exist_ok=True)
def load(f): return [{k: float(v) for k, v in r.items()} for r in csv.DictReader(open(f))]
out = {}
for f in sorted(glob.glob(SRC + "*.csv")):
    n = os.path.basename(f)[:-4]
    if n.startswith(("smoke", "v_")): continue          # harness checks, not evidence
    shutil.copy(f, DST + n + ".csv")
    R = load(f); b = [r["blink"] for r in R]; t = [r["game_ms"] for r in R]; dt = [r["dt_ms"] for r in R[1:]]
    wall_dt = [R[i]["wall_ms"] - R[i - 1]["wall_ms"] for i in range(1, len(R))]
    first = lambda c: next((r["game_ms"] for r in R if c(r)), None)
    pk = max(range(len(R)), key=lambda i: b[i])
    rec = dict(frames=len(R), peak=round(max(b), 2), n_ge99=sum(x >= 99 for x in b), n_ge92=sum(x >= 92 for x in b),
               dt_mean=round(st.mean(dt), 2), dt_min=round(min(dt), 2), dt_max=round(max(dt), 2), wall_dt_mean=round(st.mean(wall_dt), 2), wall_dt_max=round(max(wall_dt), 2),
               t_start=first(lambda r: r["blink"] > 1), t_closed=first(lambda r: r["blink"] >= 99), t_end=None,
               guard=int(R[-1]["guard"]), hold_shift=round(max(r["hold_shift_ms"] for r in R), 2),
               max_final_le_smoothed=all(r["final_wide"] <= r["smoothed_wide"] + 1e-3 for r in R), final0_when_b_ge92=all(r["final_wide"] < 1e-3 for r in R if r["blink"] >= 92),
               renderer_matches=all(abs(r["rend_blink"] - r["blink"]) < 0.01 and abs(r["rend_wide"] - r["final_wide"]) < 0.01 for r in R))
    after = [r["game_ms"] for r in R[pk:] if r["blink"] < 1]; rec["t_end"] = after[0] if after else None
    # last frame with b>=99 (open start)
    ge = [r["game_ms"] for r in R if r["blink"] >= 99]; rec["t_open_start"] = ge[-1] if ge else None
    out[n] = rec
json.dump(out, open("tools/SuiyueHairV2/e12g3/summary.json", "w"), indent=1)
print(len(out), "runs")
