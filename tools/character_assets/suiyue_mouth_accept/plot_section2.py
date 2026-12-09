import json, sys, matplotlib; matplotlib.use("Agg"); import matplotlib.pyplot as plt
from matplotlib.collections import LineCollection, PolyCollection
d = json.load(open(sys.argv[1])); pre = sys.argv[2]
C = {"skin": "#b08a7a", "lip": "#d0505a", "cavity": "#5a1a2a", "teeth": "#c8a000", "tongue": "#e07090"}
poses = list(d)
for xs in ("0.014", "0.02"):
    fig, ax = plt.subplots(1, len(poses), figsize=(4*len(poses), 4.6))
    for a, p in zip(ax, poses):
        for pt in C:
            L = [s for t, s in d[p]["segs"][xs] if t == pt]
            a.add_collection(LineCollection([[(-y*1000, z*1000) for y, z in s] for s in L], colors=C[pt], linewidths=1.2))
        a.set_xlim(55, 95); a.set_ylim(1462, 1508); a.set_aspect("equal"); a.set_title(f"{p}  x={xs}"); a.grid(alpha=.3)
        a.set_xlabel("forward (mm)")
    fig.tight_layout(); fig.savefig(f"{pre}_section_x{xs}.png", dpi=90); plt.close(fig)
for p in ("rest", "A"):
    fig, ax = plt.subplots(1, 2, figsize=(13, 6))
    for pt in ("lip", "cavity", "teeth", "tongue"):
        W = [w for w in d[p]["wire"] if w[0] == pt]
        ax[0].add_collection(PolyCollection([[(x*1000, z*1000) for x, z in w[1]] for w in W], facecolors="none", edgecolors=C[pt], linewidths=.4))
        ax[1].add_collection(PolyCollection([[(-y*1000, z*1000) for y, z in w[2]] for w in W], facecolors="none", edgecolors=C[pt], linewidths=.4))
    ax[0].set_xlim(-26, 26); ax[0].set_ylim(1468, 1500); ax[0].set_title(f"{p} front wire (lip red, cavity dark, teeth yellow, tongue pink)")
    ax[1].set_xlim(25, 95); ax[1].set_ylim(1462, 1508); ax[1].set_title(f"{p} side wire")
    for a in ax: a.set_aspect("equal")
    fig.tight_layout(); fig.savefig(f"{pre}_wire_{p}.png", dpi=90); plt.close(fig)
print("ok")
