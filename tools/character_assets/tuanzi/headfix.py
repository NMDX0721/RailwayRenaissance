"""Remove the fringe and mouth that Meshy mirrored onto the back of the head.
Vertex moves only. Behind the head the skull is a height field in z, so the patch is
pressed onto a smooth surface z = zref(x, y) fitted to the plain fur around it, then
relaxed sideways so the collapsed curls spread out evenly."""
import numpy as np
def vcolor(V,F,UV,FU,tex):
    H,W=tex.shape[:2]; vu=np.zeros((len(V),2)); vu[F.ravel()]=UV[FU.ravel()]
    px=np.clip((vu[:,0]%1)*W,0,W-1).astype(int); py=np.clip((1-vu[:,1]%1)*H,0,H-1).astype(int)
    return tex[py,px].astype(float)
def welded(V,F):
    key,inv=np.unique(np.round(V,7),axis=0,return_inverse=True); inv=inv.ravel()
    G=inv[F]; e=np.concatenate([G[:,[0,1]],G[:,[1,2]],G[:,[2,0]]]); e=np.sort(e,1)
    e=e[e[:,0]!=e[:,1]]; e=np.unique(e,axis=0)
    return inv,len(key),e
def smooth(x,a,b):
    t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def basis(x,y,deg=4):
    return np.stack([(x**(2*i))*(y**j) for i in range(deg//2+1) for j in range(deg+1-2*i)],1)  # even in x: symmetric
Y0,Y1,XW=1.0,1.47,0.31
def apply(V,F,UV,FU,tex,relax=40):
    inv,n,E=welded(V,F)
    P=np.zeros((n,3)); P[inv]=V
    col=np.zeros((n,3)); col[inv]=vcolor(V,F,UV,FU,tex); r,g,b=col.T
    brown=(r-b>70)&(g<r*0.62)
    x,y,z=P.T
    back=(z<-0.08)&(y>0.95)&(y<1.5)&(np.abs(x)<0.42)
    mouthbox=(np.abs(x)<0.16)&(y>1.0)&(y<1.2)
    fitset=back&~brown&~mouthbox&~((np.abs(x)<0.37)&(y>1.12)&(y<1.47))
    yn=(y-1.25)/0.25
    k,*_=np.linalg.lstsq(basis(x[fitset],yn[fitset]),z[fitset],rcond=None)
    zref=lambda xx,yy: basis(xx,(yy-1.25)/0.25)@k
    # patch weight: 1 inside the back panel, easing to 0 over a margin
    xr=np.interp(y,[1.0,1.1,1.22,1.36,1.47],[0.30,0.36,0.375,0.32,0.26])
    wx=1-smooth(np.abs(x)-xr,-0.05,0.02)
    wy=smooth(y,Y0-0.02,Y0+0.06)*(1-smooth(y,Y1-0.05,Y1+0.02))
    wz=smooth(-z,0.06,0.14)
    w=wx*wy*wz
    act=np.where(w>0)[0]
    Q=P.copy()
    Q[act,2]=z[act]+(zref(x[act],y[act])-z[act])*w[act]
    # sideways relaxation inside the panel
    deg=np.bincount(E.ravel(),minlength=n).astype(float)
    inner=np.where(w>0.98)[0]
    for _ in range(relax):
        acc=np.zeros((n,2)); np.add.at(acc,E[:,0],Q[E[:,1],:2]); np.add.at(acc,E[:,1],Q[E[:,0],:2])
        lap=acc/np.maximum(deg,1)[:,None]
        Q[inner,:2]=0.5*Q[inner,:2]+0.5*lap[inner]
        Q[inner,2]=zref(Q[inner,0],Q[inner,1])
    rms=np.sqrt(np.mean((zref(x[fitset],y[fitset])-z[fitset])**2))
    return Q[inv],dict(w=w[inv],count=len(act),rms=rms)
