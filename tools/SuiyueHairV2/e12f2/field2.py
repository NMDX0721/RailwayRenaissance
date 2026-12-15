"""E1.2-F2: outer-canthus closure refinement of the LOWER lid's closed target (single Blink target, everything else of D0 untouched).
The displacement acts on lower-lid skin only (both stacked shell layers). It is the product of
  perp   - falls with geodesic distance over the skin from the lower-lid margin (1 up to G0, 0 at G1; smootherstep),
  along  - rises from 0 at the true outer hinge corner (geodesic distance A0..A1 from it, so the corner stays still) and falls to 0 at A2..A3,
  side   - 0 on the far side of the corner (signed distance along the margin tangent at the hinge), so nothing around the temple side moves.
Direction: a small vertical lift DY (+y) of the lower lid's closed target (final: 0.8 mm). Depth-only variants (DZF/DZB, toward the viewer) were screened first and
left residual slivers, and adding depth on top of the lift changed nothing measurable, so the final candidate keeps DZF = DZB = 0 (the parameters stay for the record;
the back shell layer, which owns the margin triangles, has to stay behind the static backing patch that sits 0.4 mm in front of it).
Closed-pose distance to the hinge (dc) restricts the zone: weight rises 0 -> 1 between 4.0 and 5.5 mm and falls between 9 and 13 mm, because lifting the lid edge nearer
the corner pushes the front shell layer through the upper-lid end-wall layers (visible skin-skin crossings).
Nothing is selected by a coordinate box: membership is 'lower-lid skin', distances are geodesic along the real skin (e12e/field.py)."""
import sys, os, json, numpy as np
sys.path.insert(0, "D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e12e")
import field
HINGE_ID = 188011
PAR = dict(DY=0.8, DZF=0.0, DZB=0.0, G0=1.0, G1=6.0, A0=0.4, A1=2.0, A2=30.0, A3=40.0, S0=0.0, S1=1.5, C0=4.0, C1=5.5, C2=9.0, C3=13.0)
if os.environ.get('F2PAR'): PAR.update(json.loads(os.environ['F2PAR']))     # screening only; the committed candidate uses the defaults above
sm5 = lambda t: (lambda u: u * u * u * (u * (6 * u - 15) + 10))(np.clip(t, 0, 1))
def delta(P0, T, cls, lower, ids, isl, P1, margin_tri_class=3, par=PAR):
    n = len(P0); src = np.zeros(n, bool); src[np.unique(T[cls == margin_tri_class, :3])] = True; src &= lower
    hv = np.where(ids == HINGE_ID)[0][0]; hing = np.zeros(n, bool); hing[hv] = True
    Gm = field.weights(P0, T, cls, src, par["G0"], par["G1"])[1]; Gh = field.weights(P0, T, cls, hing, par["G0"], par["G1"])[1]
    perp = 1 - sm5((Gm - par["G0"]) / (par["G1"] - par["G0"])); along = sm5((Gh - par["A0"]) / (par["A1"] - par["A0"])) * (1 - sm5((Gh - par["A2"]) / (par["A3"] - par["A2"])))
    cand = np.where(src & (np.linalg.norm(P0 - P0[hv], axis=1) > 0.3))[0]; nxt = cand[np.argmin(np.linalg.norm(P0[cand] - P0[hv], axis=1))]
    t = P0[nxt] - P0[hv]; t /= np.linalg.norm(t); side = sm5((((P0 - P0[hv]) @ t) - par["S0"]) / (par["S1"] - par["S0"]))
    dc = np.linalg.norm(P1 - P1[hv], axis=1)                                   # distance to the (fixed) hinge in the closed pose
    closed = sm5((dc - par['C0']) / (par['C1'] - par['C0'])) * (1 - sm5((dc - par['C2']) / (par['C3'] - par['C2'])))
    w = perp * along * side * closed * lower
    back = np.isin(isl, np.unique(isl[src])); d = np.zeros((n, 3)); d[:, 1] = par["DY"] * w; d[:, 2] = np.where(back, par["DZB"], par["DZF"]) * w
    return d, w
