import sys,numpy as np, matplotlib; matplotlib.use("Agg"); import matplotlib.pyplot as plt
from matplotlib.collections import PolyCollection
files=sys.argv[2:]; out=sys.argv[1]; ZC=1.4887
col={0:(.80,.77,.74),1:(.85,.62,.64),2:(.55,.35,.60),3:(.95,.93,.88),4:(.8,.4,.65),5:(.55,.75,.92)}
views={"front":(0,0),"45":(-45,0),"90":(-90,0),"up":(0,-25)}
fig,ax=plt.subplots(len(files)*2,4,figsize=(20,5.3*len(files)*2))
L=np.array([.3,-.6,.5]);L/=np.linalg.norm(L)
for r,f in enumerate(files):
    d=np.load(f,allow_pickle=True); polys=d["polys"]; cls=d["cls"]
    for wi,wire in enumerate((False,True)):
        for c,(vn,(yaw,pit)) in enumerate(views.items()):
            ya=np.radians(yaw); pa=np.radians(pit)
            # camera direction (looking from) : front = -y
            Rz=np.array([[np.cos(ya),-np.sin(ya),0],[np.sin(ya),np.cos(ya),0],[0,0,1]])
            Rx=np.array([[1,0,0],[0,np.cos(pa),-np.sin(pa)],[0,np.sin(pa),np.cos(pa)]])
            M=Rx@Rz
            P=[];depth=[];fc=[]
            for pl,k in zip(polys,cls):
                q=(pl-np.array([0,-.078,ZC]))@M.T
                n=np.cross(q[1]-q[0],q[2]-q[0]); nn=np.linalg.norm(n)
                if nn<1e-14: continue
                n/=nn
                if n[1]>0: pass   # keep all, painter order handles hidden
                shade=.55+.45*abs(np.dot(n,(Rx@Rz@L)))
                P.append([(p[0]*1e3,p[2]*1e3) for p in q]); depth.append(-q[:,1].mean())
                base=np.array(col[k]); fc.append(tuple(np.clip(base*shade,0,1)))
            o=np.argsort(np.array(depth))
            pc=PolyCollection([P[i] for i in o],facecolors=[fc[i] for i in o],edgecolors=("#202040" if wire else "none"),linewidths=.35 if wire else 0)
            a=ax[r*2+wi][c]; a.add_collection(pc); a.set_xlim(-32,32); a.set_ylim(-26,26); a.set_aspect("equal"); a.axis("off")
            a.set_title(f"{f.split('_polys')[0]} {'wire' if wire else 'clay'} {vn}",fontsize=9)
fig.tight_layout(); fig.savefig(out,dpi=60)
