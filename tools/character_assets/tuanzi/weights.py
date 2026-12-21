import numpy as np, pickle
def dominant(n,clus):
    names=list(clus); W=np.zeros((n,len(names)),np.float32)
    for j,b in enumerate(names):
        c=clus[b]; W[c['idx'],j]=c['w']
    return names,W
