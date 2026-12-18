import sys,numpy as np, matplotlib; matplotlib.use("Agg"); import matplotlib.pyplot as plt
from matplotlib.collections import LineCollection
new,old,out=sys.argv[1:4]
A=np.load(new); B=np.load(old); ZC=1.4887
col={0:"#9a8a80",1:"#d08090",2:"#7a3a8a",3:"#222222",4:"#c8509a",5:"#2a7fd0"}
fig,ax=plt.subplots(1,4,figsize=(22,6))
for i,k in enumerate(("x0.0","x8.0","x14.0","x20.0")):
    for d,ls,alpha in ((B[k],"--",.9),(A[k],"-",1)):
        if len(d)==0: continue
        segs=[[(-s[0]*1e3,(s[1]-ZC)*1e3),(-s[2]*1e3,(s[3]-ZC)*1e3)] for s in d]
        c=[("#555555" if ls=="--" else col[int(s[4])]) for s in d]
        ax[i].add_collection(LineCollection(segs,colors=c,linewidths=1.3 if ls=="-" else .8,linestyles=ls))
    ax[i].set_xlim(55,100); ax[i].set_ylim(-28,28); ax[i].set_aspect("equal"); ax[i].set_title(k+" mm  (dashed = R7.2, blue = new patch)"); ax[i].grid(alpha=.2)
fig.tight_layout(); fig.savefig(out,dpi=70)
