"""Clean the Meshy albedo: the fringe and mouth Meshy mirrored onto the back of the head -> fur colour.
Regions are chosen on the 3D surface (original source positions) and rasterised into UV space."""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
def uv_mask(UV,FU,faces,size):
    m=Image.new('L',(size,size),0); d=ImageDraw.Draw(m)
    pts=UV[FU[faces]]*[size,-size]+[0,size]
    for tri in pts: d.polygon([tuple(p) for p in tri],fill=255)
    return np.asarray(m)>0
def nblur(img,valid,r):
    """Normalised blur: average of valid texels only, so colours don't leak across UV islands."""
    w=Image.fromarray((valid*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))
    out=np.zeros_like(img,dtype=float)
    wv=np.asarray(w).astype(float)/255
    for c in range(3):
        ch=Image.fromarray(np.clip(img[...,c]*valid,0,255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))
        out[...,c]=np.asarray(ch).astype(float)/255/np.maximum(wv,1e-4)*255
    return out,wv
def lum(a): return a[...,0]*0.3+a[...,1]*0.59+a[...,2]*0.11
def clean(tex,V,F,UV,FU):
    T=tex.astype(float); S=T.shape[0]
    c=V[F].mean(1); x,y,z=c.T
    r,g,b=T[...,0],T[...,1],T[...,2]
    report={}
    # 1) back of head: everything between the ears, under the cap, above the neck
    xr=np.interp(y,[1.0,1.1,1.22,1.33,1.40,1.47],[0.30,0.36,0.375,0.33,0.25,0.2])   # narrows under the ears
    back=(z<-0.06)&(y>0.99)&(y<1.47)&(np.abs(x)<xr)
    M=uv_mask(UV,FU,np.where(back)[0],S)
    brownish=(r-b>55)&(g<r*0.70)
    pinkish=(r>140)&(g<r*0.75)&(b<r*0.75)
    dark=lum(T)<70
    navy=(b>r)
    bad=M&~navy&(brownish|pinkish)
    fur_ok=M&~bad
    fur=np.median(T[fur_ok],0) if fur_ok.any() else np.array([215,180,140.])
    # keep a little of the strand shading so it reads as fur, not a flat patch
    L=lum(T); Lf=np.median(L[fur_ok]) if fur_ok.any() else 180
    shade=np.clip((0.75+0.25*L/np.maximum(np.median(L[bad]),1)),0.8,1.12)
    T[bad]=fur*shade[bad][:,None]
    # leftover tips of the mirrored fringe just outside the panel, beside the ears (brown only)
    tips=(z<-0.02)&(y>1.15)&(y<1.33)&(np.abs(x)<xr+0.07)&~back
    M2=uv_mask(UV,FU,np.where(tips)[0],S)
    bad2=M2&~navy&brownish
    T[bad2]=fur*shade[bad2][:,None]
    report['back_head_texels']=int(bad.sum()+bad2.sum())
    return np.clip(T,0,255).astype(np.uint8),report
