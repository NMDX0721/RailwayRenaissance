"""Screening helper: build a candidate with design.py (F2PAR env overrides), map the displacement onto the dump vertices and count eyeball area / new intersections."""
import sys, os, json, subprocess
exec(open("tools/SuiyueHairV2/e12f2/lib2.py", encoding="utf-8").read())
def build(par, tag="E12F2"):
    env = dict(os.environ); env["F2PAR"] = json.dumps(par)
    out = subprocess.run(["python", "-I", "tools/SuiyueHairV2/e11/design.py", "0.65", "0.8", tag], env=env, capture_output=True, text=True).stdout
    z = np.load("Library/E11/f2_delta.npz"); d = np.zeros((NV, 3))
    for k, i in enumerate(z["ids"]):
        j = ix.get(int(i), -1)
        if j >= 0: d[j] = z["d"][k]
    return d, [l for l in out.splitlines() if l.startswith("F2:")]
def areas(d, ws=(50, 75, 90, 95, 97, 98, 99, 100)):
    row = {}
    for vn, yaw in VIEWS2.items(): row[vn] = [round(eye_stats(pose(P_D0 + d, w), yaw)[0], 2) for w in ws]
    return row
if __name__ == "__main__":
    for tag, par in json.loads(sys.argv[1]).items():
        d, info = build(par); print(tag, info)
        print("   moved", int((np.linalg.norm(d, axis=1) > 0.05).sum()), "max", np.linalg.norm(d, axis=1).max().round(2))
        for vn, r in areas(d).items(): print("   ", vn, r)
