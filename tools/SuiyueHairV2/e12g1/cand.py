"""G1: weight-coordination candidates (offline, exact linear simulation of the Unity-skinned F2 dump).
G0 direct sum | G1 e_eff = e (1-b) | G2 e_eff = e (1 - smoothstep(a, c, b)); b and e normalised to 0..1."""
import json
exec(open("tools/SuiyueHairV2/e12g1/matrix.py", encoding="utf-8").read().split("if __name__ ==")[0])
def sstep(a, c, x): t = min(max((x - a) / (c - a), 0.0), 1.0); return t * t * (3 - 2 * t)
CANDS = {"G0": lambda b, e: e, "G1": lambda b, e: e * (1 - b), "G2a": lambda b, e: e * (1 - sstep(0.30, 0.95, b)), "G2b": lambda b, e: e * (1 - sstep(0.55, 1.00, b)), "G2c": lambda b, e: e * (1 - sstep(0.45, 0.92, b))}
if __name__ == "__main__":
    out = {}
    for name, f in CANDS.items():
        out[name] = {}
        for b in (50, 75, 85, 90, 95, 100):
            ref = pairset(G[f"M_B{b}_W0"])
            for e in (25, 50, 85, 100):
                ee = f(b / 100.0, e / 100.0) * 100.0; P = state(b, ee)
                m = measure(P, ref, ref); m["e_eff"] = round(ee, 1); out[name][f"{b}|{e}"] = m
                print(name, b, e, "e_eff", round(ee, 1), {k: v for k, v in m.items() if k not in ("lash_y",)}, flush=True)
    json.dump(out, open("tools/SuiyueHairV2/e12g1/matrix_cand.json", "w"))
