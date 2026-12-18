import sys, numpy as np, matplotlib; matplotlib.use("Agg"); import matplotlib.pyplot as plt
from matplotlib.collections import PolyCollection
C={0:"#d2b8a4",1:"#3a8fb0",2:"#f0a826",3:"#5a2f66",4:"#f2ece0",5:"#c8509a"}
out=sys.argv[1]; files=sys.argv[2:]
fig,ax=plt.subplots(len(files),3,figsize=(15,4.6*len(files)),squeeze=False)
for r,f in enumerate(files):
    d=np.load(f,allow_pickle=True); polys=d["polys"]; cls=d["cls"]; xs=d["xs"]
    for c,hide in enumerate(((),(1,),(2,))):
        o=np.argsort(-xs); sel=[i for i in o if cls[i] not in hide]
        pc=PolyCollection([[(-y*1000,z*1000) for y,z in polys[i]] for i in sel],facecolors=[C[cls[i]] for i in sel],edgecolors="#00000030",linewidths=.15)
        a=ax[r][c]; a.add_collection(pc); a.set_xlim(55,100); a.set_ylim(1462,1508); a.set_aspect("equal")
        a.set_title(f.replace('.npz','')+("  all" if not hide else "  hide outer lip" if hide==(1,) else "  hide lining"),fontsize=9)
fig.tight_layout(); fig.savefig(out,dpi=80)
