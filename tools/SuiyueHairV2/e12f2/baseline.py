import json
exec(open("tools/SuiyueHairV2/e12f2/lib2.py", encoding="utf-8").read())
res = {}
for vn, yaw in VIEWS2.items():
    row = []
    for w in range(80, 101):
        a, em, Zs, Is = eye_stats(pose(P_D0, w), yaw); lab, n = ndimage.label(em); comps = sorted([float(x) * PX * PX for x in ndimage.sum(em, lab, range(1, n + 1))], reverse=True) if n else []
        row.append((w, round(a, 3), n)); 
    res[vn] = row; print(vn, row)
json.dump(res, open("tools/SuiyueHairV2/e12f2/baseline_D0.json", "w"))
