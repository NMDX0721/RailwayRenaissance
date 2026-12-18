"""G3: closure statistics and closing/opening lid-step split, from summary.json and geo.json (both derived from the Play Mode logs)."""
import json
d = json.load(open("tools/SuiyueHairV2/e12g3/summary.json")); g = json.load(open("tools/SuiyueHairV2/e12g3/geo.json"))
f = [(k, v) for k, v in d.items() if k.startswith("t_fix85")]
for gd in (0, 1):
    S = [v for k, v in f if k.endswith(f"_g{gd}")]
    print(f"fix85 timing runs, guard={gd}: {len(S)} runs; min peak {min(v['peak'] for v in S):.1f}; peak<99: {sum(v['peak'] < 99 for v in S)}; peak<92: {sum(v['peak'] < 92 for v in S)}; no frame b>=99: {sum(v['n_ge99'] == 0 for v in S)}")
for fps in (20, 30, 60, 120, 0):
    a = [v for k, v in f if k.startswith(f"t_fix85_{fps}_") and k.endswith("g0")]; b = [v for k, v in f if k.startswith(f"t_fix85_{fps}_") and k.endswith("g1")]
    print(f"  fps {fps if fps else 'jitter'}: plain T2 peak min {min(x['peak'] for x in a):.1f}, frames>=99 {sorted(x['n_ge99'] for x in a)} | guard peak min {min(x['peak'] for x in b):.1f}, extra ms {sorted(round(x['hold_shift'], 1) for x in b)}; dt mean {sum(x['dt_mean'] for x in a) / len(a):.1f} max {max(x['dt_max'] for x in a):.0f} ms")
print("\nplain T2 event times at 60 fps phase 0 (game ms): first b>1 / first b>=99 / last b>=99 / b<1 again")
for scn in ("fix85", "cancel50"):
    v = d[f"t_{scn}_60_p00_g0"]; print(" ", scn, v["t_start"], v["t_closed"], v["t_open_start"], v["t_end"])
bad = [k for k, v in d.items() if not (v["max_final_le_smoothed"] and v["final0_when_b_ge92"] and v["renderer_matches"])]
print("\nruns:", len(d), "; invariant violations (final<=smoothed, final=0 at b>=92, renderer weight == logged):", bad)
print("\nmax per-frame upper-lid vertex step mm (closing = up to Blink peak frame, opening = after):")
for n in ("t_fix85_60_p00_g0", "t_cancel50_60_p00_g0", "t_drop130_60_p00_g0", "t_double_60_p00_g0", "t_fix85_30_p00_g0"):
    x = g[n]; b = x["blink"]; pk = max(range(len(b)), key=lambda i: b[i]); s, s0 = x["step"], x["step_G0"]
    print(f"  {n}: closing G2c {max(s[:pk]):.2f} vs G0 {max(s0[:pk]):.2f} | opening G2c {max(s[pk:]):.2f} vs G0 {max(s0[pk:]):.2f}")
c = g["t_cancel50_60_p00_g0"]; print("\ncancel50@60 rows: t, blink, req, smoothed, final, aperture, aperture without coordinator")
for i in range(len(c["t"])):
    if c["t"][i] <= 260: print(f"  {c['t'][i]:5.0f} {c['blink'][i]:6.1f} {c['req'][i]:4.0f} {c['smooth'][i]:6.1f} {c['final'][i]:6.1f} {c['aperture_t'][i]:6.2f} {c['aperture_G0'][i]:6.2f}")
