import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c42_common import *
b = Base(); W, T = b.W, b.T
out = {}
for lv in (0, 100):
    V = b.lerp(b.R0, b.R1, lv)
    d = defects(b, V, lv, crown=False)
    cp = V[W.ring[36]]
    cen = V[T].mean(1)
    sel = np.where(np.linalg.norm(cen - cp, axis=1) < 7 * MM)[0]
    pair = {x for p in d['pairs'] for x in p}
    fold = {x for p in d['folds'] for x in p}
    flip = set(d['flips'])
    out[f'tri{lv}'] = (V[T[sel]] - cp) / MM
    out[f'n{lv}'] = d['n'][sel]
    out[f'pair{lv}'] = np.array([i in pair for i in sel])
    out[f'fold{lv}'] = np.array([i in fold for i in sel])
    out[f'flip{lv}'] = np.array([i in flip for i in sel])
    out[f'ringv{lv}'] = np.array([[int(v in set(W.ring)) for v in T[i]] for i in sel])
np.savez('C:/Users/Oe_Lee/AppData/Local/Temp/claude/s/673609102265/scratchpad/corner_left.npz', **out)
print('DB5 saved', len(sel))
