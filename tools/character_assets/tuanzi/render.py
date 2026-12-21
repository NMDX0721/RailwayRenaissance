import numpy as np
from PIL import Image
def roty(a):
    a=np.radians(a); return np.array([[np.cos(a),0,np.sin(a)],[0,1,0],[-np.sin(a),0,np.cos(a)]])
def render(V,F,UV,FU,tex,yaw,res=800,samples=None,shade=True,seed=1,center=None,span=None,density=3.0,bg=255):
    """Point-splat renderer with samples proportional to each triangle's screen area (no see-through holes)."""
    rng=np.random.default_rng(seed)
    R=roty(yaw); Vr=V@R.T
    n=np.cross(Vr[F[:,1]]-Vr[F[:,0]],Vr[F[:,2]]-Vr[F[:,0]])
    if center is None:
        lo,hi=V.min(0),V.max(0); c=(hi+lo)/2; span_=max(hi[1]-lo[1],2*np.abs(V[:,[0,2]]).max())*1.04
    else: c=center; span_=span
    scale=res/span_
    area_px=0.5*np.linalg.norm(n,axis=1)*scale*scale
    nn=n/(np.linalg.norm(n,axis=1,keepdims=True)+1e-20)
    front=nn[:,2]>-0.05
    cnt=np.where(front,np.ceil(area_px*density).astype(int)+1,0)
    cnt=np.minimum(cnt,4000)
    fid=np.repeat(np.arange(len(F)),cnt)
    H,W=(tex.shape[:2] if tex is not None else (1,1))
    zbuf=np.full(res*res,-1e9); img=np.full((res*res,3),float(bg))
    light=np.array([-.35,.45,.82]); light/=np.linalg.norm(light)
    for s0 in range(0,len(fid),6_000_000):
        f=fid[s0:s0+6_000_000]
        b=rng.dirichlet([1,1,1],size=len(f))
        p=(Vr[F[f]]*b[:,:,None]).sum(1)
        x=((p[:,0]-c[0])*scale+res/2); y=(res/2-(p[:,1]-c[1])*scale)
        xi=x.astype(int); yi=y.astype(int); ok=(xi>=0)&(xi<res)&(yi>=0)&(yi<res)
        idx=np.where(ok)[0]; pix=yi[idx]*res+xi[idx]; z=p[idx,2]
        o=np.lexsort((z,pix)); ps=pix[o]; last=np.r_[ps[1:]!=ps[:-1],True]; sel=o[last]
        pp=pix[sel]; zz=z[sel]; better=zz>zbuf[pp]; pp=pp[better]; sel=sel[better]; zbuf[pp]=zz[better]
        k=idx[sel]; fi=f[k]
        if tex is not None:
            uv=(UV[FU[fi]]*b[k][:,:,None]).sum(1)
            px=np.clip((uv[:,0]%1)*W,0,W-1).astype(int); py=np.clip((1-uv[:,1]%1)*H,0,H-1).astype(int)
            col=tex[py,px].astype(float)
        else: col=np.full((len(fi),3),205.0)
        if shade:
            d=np.clip(nn[fi]@light,0,1); col=col*(0.5+0.55*d)[:,None]
        img[pp]=col
    return Image.fromarray(img.reshape(res,res,3).clip(0,255).astype(np.uint8))
def strip(V,F,UV,FU,tex,yaws=(0,35,90,180),res=700,**kw):
    ims=[render(V,F,UV,FU,tex,a,res=res,**kw) for a in yaws]
    cv=Image.new('RGB',(res*len(ims),res),'white')
    for i,im in enumerate(ims): cv.paste(im,(i*res,0))
    return cv
