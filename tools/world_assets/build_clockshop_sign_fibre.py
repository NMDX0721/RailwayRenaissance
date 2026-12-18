"""Original linear data for the Zhou clock shop plank; no external image or asset.
RGBA = wood face fibre, its shallow relief, radial end grain, dry-bristle pigment.
Usage: python build_clockshop_sign_fibre.py destination.png
"""
from pathlib import Path
import sys
import numpy as np
from PIL import Image

W,H=1024,256
rng=np.random.default_rng(2051)
X,Y=np.meshgrid(np.linspace(0,1,W,dtype=np.float32),np.linspace(1,0,H,dtype=np.float32))
DX=X-.842; DY=Y-.755
bulge=np.exp(-((DX/.145)**2))*((DY/(.062+abs(DY)))*np.exp(-((DY/.212)**2)))
S=Y + .022*X + .021*np.sin(5.08*X+.44*Y) + .013*np.sin(13.4*X+Y*1.92) + .044*bulge
D=np.zeros_like(X); F=np.zeros_like(X)
q=-.101
while q<1.128:
    gap=float(rng.uniform(.009,.032)); theta=float(rng.uniform(-3.2,3.2))
    center=q+.0023*np.sin(X*8.6+theta)+.0022*np.sin(X*15.9+theta*.72)
    z=(S-center)/gap
    late=np.exp(-((z/.102)**2))*float(rng.uniform(.28,.74))
    transition=np.exp(-(((z-.095)/.268)**2))*float(rng.uniform(.08,.27))
    strength=(.66+.34*np.sin(X*(float(rng.uniform(2.2,9.3)))+theta)**2)
    D+=(late+.52*transition)*strength
    F+=late*.69-transition*.28; q+=gap
for _ in range(142):
    c,cy=rng.uniform(-.035,1.05,2)
    a=float(rng.uniform(.025,.275));w=float(rng.uniform(.0012,.0046))
    local=cy+float(rng.uniform(-.021,.020))*(X-c)+.0015*np.sin((X-c)*19.8+cy*6)
    across=(S-local)/w; along=(X-c)/a
    band=np.exp(-across**2)*np.clip(1-along**2,0.,1.)**(.65+float(rng.uniform(0,.5)))
    D+=band*float(rng.uniform(.055,.27))
    F+=band*float(rng.uniform(.13,.32))
tiny_knot=np.exp(-((DX/.021)**2)-((DY/.018)**2))
pore_spray=.19*np.sin(S*1123.+np.sin(X*22.)*1.45)*(.28+.72*np.sin(X*24.+S*21.)**2)
face=np.clip(.66-.35*D-.105*tiny_knot+.059*np.cos(S*9.8+X*1.3)+.016*pore_spray,.13,.88)
micro=np.clip(.60-.54*F-.080*tiny_knot+.04*pore_spray,.06,.92)

# Annual rings in the thickness × height cross-section; bulk trunk centre lies outside the plank.
radius=np.sqrt(((X+.58)*.30)**2+((Y+.49)*.96)**2)+.005*np.sin(Y*19.5+X*5.1)
end=np.full_like(X,.579)
q=.40
while q<1.62:
    gap=float(rng.uniform(.017,.044));z=(radius-q)/gap
    late=np.exp(-((z/.149)**2))
    large_vessels=.66+.34*np.sin(X*float(rng.uniform(22,66))+q*7)**2
    end-=late*float(rng.uniform(.12,.42))*large_vessels
    end+=np.exp(-(((z-.149)/.385)**2))*float(rng.uniform(.03,.115))
    q+=gap
for _ in range(34):
    da,db=rng.uniform(0,1,2)
    along=(Y-db)/float(rng.uniform(.032,.24))
    cross=(X-da-(Y-db)*float(rng.uniform(.03,.43)))/float(rng.uniform(.0017,.008))
    end-=.081*np.exp(-cross**2)*np.clip(1-along**2,0,1)**1.2
end=np.clip(end,.11,.78)

# Each fibre opens and tapers along its length; Unity maps X to the actual stroke a->b.
ink=.62+.13*np.exp(-((X-.19)/.25)**2)-.032*X+.016*np.cos(3.1*Y+5.4*X)
for _ in range(93):
    cy,x0=rng.uniform(0,1,2)
    length=float(rng.uniform(.075,.76))
    widened=float(rng.uniform(.0012,.0105))
    slant=float(rng.uniform(-.007,.011))
    xx=(X-x0)/length
    yy=(Y-cy-slant*(X-x0)-.0026*np.sin(9.*X+cy*5.))/widened
    bristle=np.exp(-yy**2)*np.clip(1-xx**2,0,1)**(.72+float(rng.uniform(0,.33)))
    ink+=bristle*float(rng.uniform(-.265,.056))*(.58+.42*X)
ink=np.clip(ink,.18,.88)
dest=Path(sys.argv[1])
dest.parent.mkdir(parents=True,exist_ok=True)
mask=np.clip(np.stack([face,micro,end,ink],axis=2)*255+.5,0,255).astype(np.uint8)
Image.fromarray(mask,"RGBA").save(dest,optimize=True)
assert mask.shape==(256,1024,4)
print(dest.name,mask.shape,dest.stat().st_size,np.percentile(mask,(5,50,95),axis=(0,1)).tolist())

