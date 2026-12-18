"""由 lod_sequence.csv 计算真实 pop：自动序列在切换帧的变化 − 固定 LOD（切换前那一级）序列在同一帧的变化。用法：python lod_pop.py r5_lod"""
import csv, sys, collections
d = sys.argv[1]
rows = list(csv.DictReader(open(f"{d}/lod_sequence.csv")))
seq = collections.defaultdict(dict)
for r in rows:
    seq[(r["proto"], r["seq"])][int(r["frame"])] = r
out = ["proto,frame,switch,auto_dCov_pct,fixed_dCov_pct,pop_cov_pct,pop_luma_rel_pct"]
for proto in sorted({k[0] for k in seq}):
    a = seq[(proto, "auto")]
    fr = sorted(a)
    for i in range(1, len(fr)):
        f, p = fr[i], fr[i - 1]
        la, lb = int(a[p]["lod"]), int(a[f]["lod"])
        if la == lb:
            continue
        fx = seq.get((proto, f"fixed{la}"), {}).get(f)
        if fx is None:
            continue
        dc_auto = abs(float(a[f]["covDeltaPct"]))
        dc_fix = abs(float(fx["covDeltaPct"]))
        lum_prev = float(a[p]["luma"]) or 1e-6
        dl = (float(a[f]["dLuma"]) - float(fx["dLuma"])) / lum_prev * 100
        out.append(f"{proto},{f},{la}->{lb},{dc_auto:.1f},{dc_fix:.1f},{abs(dc_auto - dc_fix):.1f},{dl:.1f}")
open(f"{d}/lod_pop.csv", "w").write("\n".join(out) + "\n")
print("\n".join(out))
