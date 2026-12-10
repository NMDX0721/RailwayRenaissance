"""E1.1-A quantification: painted crease line (texture), sculpted groove (geometry) and stale shading normals, on the left upper lid."""
import sys, numpy as np; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e11")
from lib import *
from PIL import Image, ImageFilter, ImageDraw
R=load(); T=R["tri"]; S=R["S"]; ec=R["ec"]; skin=(T[:,3]!=1)
A=tex("Suiyue_Meshy_Body_Albedo.png"); H,W,_=A.shape
lum=A@np.array([.299,.587,.114])
blur=np.asarray(Image.fromarray((lum*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(12))).astype(float)/255
dark=blur-lum
ti,bc=samples(R,skin,per_mm=5)
uv=(R["uv"][T[ti,:3]]*bc[:,:,None]).sum(1)
px=np.clip((uv[:,0]*W).astype(int),0,W-1); py=np.clip(((1-uv[:,1])*H).astype(int),0,H-1)
P0=(S["C0"][0][T[ti,:3]]*bc[:,:,None]).sum(1)
# painted crease: dark detail 4..14 mm above the eye centre, within the eye width, front layer
rel=(P0-ec)*1000
sel=(dark[py,px]>0.035)&(rel[:,1]>4)&(rel[:,1]<24)&(np.abs(rel[:,0])<24)&(rel[:,2]>-8)
print("painted-line samples",sel.sum(),"y(mm above eye centre) p10/50/90",np.percentile(rel[sel,1],[10,50,90]).round(1),"darkness p50/p90",np.percentile(dark[py,px][sel],[50,90]).round(3))
print("uv bbox of line",uv[sel].min(0).round(4),uv[sel].max(0).round(4),"px",px[sel].min(),px[sel].max(),py[sel].min(),py[sel].max(),"tex",W,H)
def line(name):
    P=(S[name][0][T[ti,:3]]*bc[:,:,None]).sum(1)
    q=(P[sel]-ec)*1000; w=dark[py,px][sel]
    xs=np.arange(-18,18.1,1.0); y=np.array([np.average(q[np.abs(q[:,0]-x)<0.8,1],weights=w[np.abs(q[:,0]-x)<0.8]) if (np.abs(q[:,0]-x)<0.8).sum()>3 else np.nan for x in xs])
    m=~np.isnan(y); c=np.polyfit(xs[m],y[m],3); res=y[m]-np.polyval(c,xs[m])
    return xs,y,res
for n in ("C0","C25","C50","C75","C90","C100"):
    xs,y,res=line(n); print(f"{n:5s} painted-line centre: height range {np.nanmin(y):.1f}..{np.nanmax(y):.1f} mm, deviation from a smooth cubic rms {np.sqrt(np.mean(res**2)):.2f} mm max {np.abs(res).max():.2f} mm")
np.savez(ROOT+"Library/E11/line.npz",ti=ti[sel],bc=bc[sel],w=dark[py,px][sel],uv=uv[sel])
# front height map (z = towards the viewer) and groove depth
def height(name,step=0.4,x0=-26,x1=26,y0=-8,y1=30):
    P=(S[name][0]-ec)*1000; nx=int((x1-x0)/step)+1; ny=int((y1-y0)/step)+1; Z=np.full((ny,nx),-1e9)
    for t in T[skin]:
        a,b,c=P[t[:3]]
        mnx,mxx=min(a[0],b[0],c[0]),max(a[0],b[0],c[0]); mny,mxy=min(a[1],b[1],c[1]),max(a[1],b[1],c[1])
        if mxx<x0 or mnx>x1 or mxy<y0 or mny>y1: continue
        i0,i1=max(0,int(np.ceil((mnx-x0)/step))),min(nx-1,int((mxx-x0)/step)); j0,j1=max(0,int(np.ceil((mny-y0)/step))),min(ny-1,int((mxy-y0)/step))
        if i1<i0 or j1<j0: continue
        X,Y=np.meshgrid(x0+step*np.arange(i0,i1+1),y0+step*np.arange(j0,j1+1))
        d=(b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1])
        if abs(d)<1e-9: continue
        u=((X-a[0])*(c[1]-a[1])-(c[0]-a[0])*(Y-a[1]))/d; v=((b[0]-a[0])*(Y-a[1])-(X-a[0])*(b[1]-a[1]))/d
        ins=(u>=-1e-6)&(v>=-1e-6)&(u+v<=1+1e-6); z=a[2]+u*(b[2]-a[2])+v*(c[2]-a[2])
        sub=Z[j0:j1+1,i0:i1+1]; sub[ins]=np.maximum(sub[ins],z[ins])
    return Z,(x0,y0,step)
for n in ("C0","C50","C100"):
    Z,(x0,y0,st)=height(n)
    out=[]
    for x in (-12,-6,0,6,12):
        i=int((x-x0)/st); col=Z[:,i]; ys=y0+st*np.arange(len(col))
        xl,yl,_=line(n); yc=yl[np.argmin(np.abs(xl-x))]
        m=(ys>yc-5)&(ys<yc+5)&(col>-1e8)
        if m.sum()<8: out.append("n/a"); continue
        c=np.polyfit(ys[m],col[m],2); r=col[m]-np.polyval(c,ys[m]); out.append(f"{r.max()-r.min():.2f}")
    print(f"{n:5s} groove peak-to-valley within +-5 mm of the painted line, x=-12..12: {out} mm")
# stale shading normals: angle between normals Unity shades with (rest) and geometric normals, upper lid
for n in ("C0","C50","C100"):
    P,NR,NG=S[n]; q=(S["C0"][0]-ec)*1000
    m=(q[:,1]>2)&(q[:,1]<22)&(np.abs(q[:,0])<22)&(q[:,2]>-6)
    ang=np.degrees(np.arccos(np.clip((NR[m]*NG[m]).sum(1),-1,1)))
    print(f"{n:5s} upper lid shading-normal error: median {np.median(ang):.1f} deg, p90 {np.percentile(ang,90):.1f} deg")
# section plot
col={0:(90,90,100),1:(220,140,40),2:(220,40,40),3:(40,120,220)}
cw,ch,sc=360,520,13
states=["C0","C50","C100"]; xs=[-10,0,10]
im=Image.new("RGB",(cw*len(states),ch*len(xs)),(248,248,248)); d=ImageDraw.Draw(im)
for r,x in enumerate(xs):
    for k,s in enumerate(states):
        P=(S[s][0]-ec)*1000
        for t in T:
            v=P[t[:3]]; q=v[:,0]-x; pts=[]
            for a in range(3):
                b=(a+1)%3
                if q[a]*q[b]<0: pts.append(v[a]+q[a]/(q[a]-q[b])*(v[b]-v[a]))
            if len(pts)==2:
                f=lambda p:(k*cw+cw*0.55+p[2]*sc, r*ch+ch*0.62-p[1]*sc)
                p1,p2=f(pts[0]),f(pts[1])
                if all(k*cw<=u[0]<(k+1)*cw and r*ch<=u[1]<(r+1)*ch for u in (p1,p2)): d.line([p1,p2],fill=col[int(t[3])],width=2)
        xl,yl,_=line(s); yc=yl[np.argmin(np.abs(xl-x))]
        d.line([(k*cw+cw-40,r*ch+ch*0.62-yc*sc),(k*cw+cw-10,r*ch+ch*0.62-yc*sc)],fill=(150,60,40),width=3)
        d.text((k*cw+6,r*ch+6),f"{s} section x={x}mm (front right) grey skin, blue margin, red 360 sheet, orange eye; brown tick = painted line",fill=(0,0,0))
im.save(ROOT+"tools/SuiyueHairV2/e11/diag_sections.jpg",quality=88)
