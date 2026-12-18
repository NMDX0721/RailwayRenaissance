# shared loader for Library/E11/region.bin (written by SuiyueEyeLabE11Diag)
import struct, numpy as np
from PIL import Image
ROOT="D:/Unity Project/RailwayRenaissance/"
def load(path=ROOT+"Library/E11/region.bin"):
    b=open(path,"rb").read(); p=0
    def i4(n=1):
        nonlocal p; a=np.frombuffer(b,"<i4",n,p); p+=4*n; return a
    def f4(n):
        nonlocal p; a=np.frombuffer(b,"<f4",n,p); p+=4*n; return a
    n=int(i4()[0]); R={}; R["ids"]=i4(n).copy(); R["isl"]=i4(n).copy(); R["uv"]=f4(2*n).reshape(n,2).copy()
    nt=int(i4()[0]); R["tri"]=i4(4*nt).reshape(nt,4).copy(); R["ec"]=f4(3).copy(); S={}
    for _ in range(int(i4()[0])):
        l=b[p]; p+=1; nm=b[p:p+l].decode(); p+=l; S[nm]=[f4(3*n).reshape(n,3).copy() for k in range(3)]   # pos, restN, geoN
    R["S"]=S; return R
def tex(name):
    return np.asarray(Image.open(ROOT+"Assets/Models/Characters/Suiyue/Textures/"+name).convert("RGB")).astype(float)/255
def samples(R,mask,per_mm=3.0):
    """dense barycentric samples on triangles -> (tri index, bary)"""
    P=R["S"]["C0"][0]; T=R["tri"]; ti=[]; bc=[]; rng=np.random.RandomState(1)
    for k in np.where(mask)[0]:
        a,b,c=P[T[k,:3]]; area=np.linalg.norm(np.cross(b-a,c-a))*0.5*1e6; m=max(3,int(area*per_mm*per_mm))
        r1=np.sqrt(rng.rand(m)); r2=rng.rand(m); bc.append(np.stack([1-r1,r1*(1-r2),r1*r2],1)); ti.append(np.full(m,k))
    return np.concatenate(ti),np.concatenate(bc)
