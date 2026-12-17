"""Repaint Zhang house surface atlas; offline NumPy + Pillow only, no source photos."""
from pathlib import Path
import numpy as np,random,math,sys
from PIL import Image,ImageDraw
from zhang_palette import tiles,palette
R=random.Random(710427)
rng=np.random.default_rng(710427)
img=Image.new('RGB',(2048,2048))
for k,s in palette.items():
    x,y,w,h=tiles[k];img.paste('#'+s,(x,y,x+w,y+h))
def noise(n,m=None):
    a=Image.fromarray(rng.standard_normal((max(2,h//(m or n)),max(2,w//n))).astype('float32'))
    return np.asarray(a.resize((w,h),Image.Resampling.BICUBIC))
def rgb(s):return np.array(list(bytes.fromhex(s)),float)
def tint(s,n):return rgb(s)+n[...,None]
def finish(q):img.paste(q if isinstance(q,Image.Image) else Image.fromarray(np.maximum(0,np.minimum(255,q)).astype('uint8')),(x,y))
for k,s in [('brick','ae5138'),('lime','d5c1a4'),('concrete','a2988e'),('plinth','9b8b7d'),('roof','8a8890'),('darkRoof','767782'),('door','3c4e44'),('board','925636'),('cloth','ce882e'),('machine','7c834a'),('locker','707b7d'),('peony','ad2e25')]:
    x,y,w,h=tiles[k]
    Y,X=np.indices((h,w));n=noise(45)*6+noise(10)*3+noise(2)*2+noise(1)*2
    a=tint(s,n);edge=np.minimum(np.minimum(X,w-1-X),np.minimum(Y,h-1-Y))
    if k in ('lime','brick'):
        j=np.floor((Y+noise(36)*.44)/16).astype('int32');v=(Y+.3+noise(25)*.41)%16
        u=(X+19*(j%2)+noise(37)*.59)%38
        b=tint('a15443',rng.normal(0,6,(34,29))[j,(X+19*(j%2))//38]+n+np.where((u<2)|(v<2),12,0))
        seam=np.minimum(u,v)<.99
        b[seam]=tint('857267',n*.58)[seam]
        b[v>14.5]-=16
        if k=='brick':a=b
        else:
            decay=noise(42)+noise(11)*.58+noise(3)*.39+noise(1)*.14+np.exp(-edge/45)*1.04
            # Damp at the bottom and a few contiguous worn plaster islands reveal real courses, not flecks.
            decay+=np.exp(-(h-1-Y)/83)*.57+noise(115)*.18
            # Plaster thins to dusty terra cotta instead of a hard noisy mask.
            soft=np.clip((decay-1.81)/.56,0,1)
            substrate=b*.72+30
            a=a*(1-soft[...,None])+substrate*soft[...,None]
            damp=np.exp(-((h-1-Y)/64)**2)*np.clip(.54+noise(87)*.22,0,.9)
            a*=1-.13*damp[...,None]
            a-=np.exp(-(h-1-Y)/88)[...,None]*25
    if k=='brick':
        sc=1.2+noise(65,11)*1.12+noise(27,14)*.45
        ac=a[...,0]
        # Keep the warmer individual bricks, add patchy stone-dust and rain streaks.
        weather=np.maximum(noise(38)*.39+noise(12)*.52+noise(5)*.26-.48,0)
        a[...,0]-=ac*.044+weather*15
        a[...,1]+=weather*13
        a[...,2]+=weather*11
        a-=((sc+np.exp(-Y/36)*3.5+np.exp(-(h-1-Y)/33)*4.0)[...,None])
    if k in ('door','machine','locker'):
        b=noise(28)*.6+noise(7)*.41+noise(3)*.32+noise(1)*.22+np.exp(-edge/16)*.98
        a[b>1.63]=rgb('543c2e');a[b>1.79]=tint('a25b35',n*1.1)[b>1.79]
        a+=noise(4,23)[...,None]*2
    if k in ('roof','darkRoof'):
        a+=noise(12,60)[...,None]*6
        a[...,0]+=np.maximum(noise(19,110)+noise(5)*.37-1.65,0)*19
    if k=='board':
        a+=noise(54,3)[...,None]*6+noise(21,1)[...,None]*3
    if k=='cloth':
        a+=np.sin(X*.17+noise(23)*.93)[...,None]*9+noise(4,22)[...,None]*4
    if k=='peony':
        q=Image.fromarray(a.astype('uint8'));d=ImageDraw.Draw(q)
        for j in range(29):
            u,v=R.randrange(w),R.randrange(h);sc=R.uniform(.55,1.15)
            for i in range(7):
                t=i*math.tau/7+R.uniform(-.3,.3);r=R.uniform(14,33)*sc
                dx,dy=math.cos(t),math.sin(t)
                d.polygon([(u,v),(u+dx*r*.68-dy*9,v+dy*r*.68+dx*9),(u+dx*r*1.63,v+dy*r*1.63),(u+dx*r*.68+dy*7,v+dy*r*.68-dx*7)],R.choice(['#839b31','#648145','#a49937','#91a74a']))
            for rr,cs in [(15,['#d95359','#fa9896','#f19a77']),(9,['#f2bab9','#f68b85','#fbce97']),(3,['#dcb53e'])]:
                for i in range(8):
                    t=i*math.tau/8;r=rr*sc;p=u+math.cos(t)*r*.77;l=v+math.sin(t)*r*.77
                    d.ellipse((p-r*.66,l-r*.57,p+r*.66,l+r*.57),R.choice(cs))
        a=q
    finish(a)
for k in ('paper','winter','solar'):
    x,y,w,h=tiles[k];a=Image.fromarray(tint('e8d8b5',noise(3)*1.4+noise(16)*4).astype('uint8'));d=ImageDraw.Draw(a)
    if k=='solar':
        d.rectangle((0,0,w,h),'#94a6b6')
        for i in range(10):
            for j in range(6):
                x0=4+(w-6)*i/10;y0=4+(h-6)*j/6
                d.rounded_rectangle((x0,y0,x0+73,y0+60),4,R.choice(['#283c64','#354770','#293e69','#30436a','#304d75']))
                for r in (17,38,57):d.line((x0+r,y0,x0+r,y0+60),'#50698b',1)
    if k=='paper':
        ink='#505c68';d.rectangle((14,15,w-15,h-14),outline='#75685e')
        d.rectangle((55,73,212,119),outline=ink,width=2);d.rectangle((202,53,259,119),outline=ink,width=2);d.rectangle((197,48,266,55),outline=ink,width=2)
        d.rectangle((218,66,248,86),outline=ink,width=2);d.rectangle((75,53,87,73),outline=ink,width=2);d.rectangle((71,50,90,54),outline=ink,width=2)
        d.rectangle((36,119,271,129),outline=ink,width=2);d.line((30,157,284,157),ink,2)
        for i,rad in enumerate((10,17,17,17,10)):
            xx=59+44*i
            for rr in (rad,rad*.63,3):d.ellipse((xx-rr,139-rr,xx+rr,139+rr),outline=ink)
        for rr in (65,56,48,16,8):d.ellipse((96-rr,251-rr,96+rr,251+rr),outline=ink,width=2)
        for j in range(15):
            t=math.tau*j/15;d.line((96+math.cos(t)*17,251+math.sin(t)*17,96+math.cos(t)*48,251+math.sin(t)*48),ink,2)
        for j in range(3):d.rectangle((181+j*11,206+j*9,275-j*11,274-j*9),outline=ink,width=1)
        for j in range(6):d.line((177,286+j*8,R.randrange(219,291),286+j*8),ink)
        for j in range(2):d.line((23,39+j*6,139,39+j*6),ink)
    if k=='winter':
        d.rectangle((9,9,w-9,259),'#454f69')
        for z in range(3):
            for j in range(12):
                u=R.randint(10,w-35);t=R.randint(35,139)
                d.polygon([(u,14),(u+5,9),(u+11,9),(u+R.randint(10,24),203),(u-3,190)],R.choice(['#aa9e94','#888491','#dcccb6']))
                d.line((u+8,t+20,u-14,t-41),'#c2b09f',3)
            d.polygon([(9,257),(11,169+z*22),(145,154+z*35),(227,182+z*27),(w-10,142+z*26),(w-10,259)],['#7f839b','#bfb7ad','#e4d2b9'][z])
        for j in range(20):
            u=R.randint(28,w-76);d.line((u,215,u+42,252),'#919198',4)
        for i in range(7):
            for j in range(5):
                u=31+45*i;t=279+18*j;d.line((u,t,u+17,t),['#57504b','#b04339'][i==6],2)
    finish(a)
# --- V2: originally drawn folk bedding and one-person utility finishes ----------
# The exterior atlas tiles/mats outside the changes below stay pixel-identical.
R2=random.Random(685732)
def warm_gradient(c1,c2,t):
    r=rgb(c1)*(1-t)+rgb(c2)*t
    return tuple(int(v) for v in r)
def cv(t):return math.cos(t),math.sin(t)
def blossom(d,x,y,r,a,style,rng):
    petal_set=[('763230','ef96a1','c55c71','efb7a7','daa466'),('6d292f','df817d','af4d55','e8aea2','d9a163'),('77352f','e99a8c','b9585e','ebba9b','d5a360')]
    shadow,edge,body,lit,seed=petal_set[style%len(petal_set)]
    def petal(t,le,wi,root,rot):
        dc,ds=cv(t);pc,ps=(-ds,dc);px=x+dc*r*root;py=y+ds*r*root
        points=[]
        for i in range(24):
            w=math.tau*i/24;C,S=cv(w);l=(.5+.5*C)
            rim=1+.09*math.sin(3*w+rot)+.05*math.cos(7*w+rot)
            points.append((px+dc*(le*l)+pc*wi*S*rim,py+ds*(le*l)+ps*wi*S*rim))
        return points
    for tier,rs,ss,num in [(0,1.0,.205,9),(1,.80,.164,8),(2,.55,.127,7),(3,.37,.094,6)]:
        for i in range(num):
            t=a+math.tau*i/num+R2.uniform(-.12,.12)+tier*.32
            pts=petal(t,r*rs,r*ss,R2.uniform(-.12,-.04),i*1.78+tier)
            d.polygon(pts,fill=warm_gradient(body,edge,R2.uniform(.04,.58)+tier*.07),outline='#'+shadow,width=1)
            if r>=14:d.line(pts[2:9],fill=warm_gradient(edge,lit,.51),width=1)
            px=x+math.cos(t)*r*(.27-.049*tier);py=y+math.sin(t)*r*(.27-.049*tier)
            d.line((px,py,x+math.cos(t+.1)*r*(rs-.17),y+math.sin(t+.1)*r*(rs-.17)),fill=warm_gradient(body,shadow,.27),width=1)
    for i in range(14):
        t=i*math.tau/14;px=x+math.cos(t)*r*.15;py=y+math.sin(t)*r*.124
        d.ellipse((px-1,py-.8,px+1,py+.8),fill='#'+seed)
def leaf(d,x,y,r,t,idx):
    dx,dy=cv(t);px,py=-dy,dx
    points=[(x-r*.15*dx,y-r*.15*dy)]
    for s in [(-1,range(1,10)),(1,range(9,0,-1))]:
        for j in s[1]:
            l=j*.1;taper=math.sin(l*math.pi)**.8*(.22+(.05 if j%2 else .0))
            points.append((x+r*dx*l+r*px*taper*s[0],y+r*dy*l+r*py*taper*s[0]))
        if s[0]<0:points.append((x+r*dx,y+r*dy))
    d.polygon(points,fill=['#536341','#6c713c','#727345','#728153'][idx%4],outline='#434936',width=1)
    d.line((x,y,x+r*.92*dx,y+r*.92*dy),fill='#889368',width=1)
    for j in range(1,5):
        o=j*.15;dx0=x+r*dx*o;dy0=y+r*dy*o
        xx=x+r*dx*(o+.10);yy=y+r*dy*(o+.10)
        d.line((dx0,dy0,xx+r*px*.125,yy+r*py*.125),fill='#8b7e59',width=1)
        d.line((dx0,dy0,xx-r*px*.125,yy-r*py*.125),fill='#867953',width=1)
x,y,w,h=tiles['peony'];Y,X=np.indices((h,w))
weave=(np.sin(X*math.tau/3.7)+np.sin(Y*math.tau/2.6)*.7)
ground=tint('8b263b',noise(69)*3.5+noise(16)*2+noise(4)*.7+weave*.7)
q=Image.fromarray(np.uint8(np.clip(ground,0,255)));d=ImageDraw.Draw(q)
# Do not tile a tiny noisy flower. An offset arrangement of one large bloom and two
# smaller companion bud shapes per branch reads as printed cloth from across the room.
for col,row in [(0,0),(1,0),(2,0),(3,0),(0,1),(1,1),(2,1),(3,1),(0,2),(1,2),(2,2),(3,2),(0,3),(1,3),(2,3),(3,3),(0,4),(1,4),(2,4),(3,4)]:
    cx=col*103-16+(row%2)*34+R2.uniform(-8,8)
    cy=row*115+R2.uniform(7,33);r=R2.uniform(21,29)
    t=R2.uniform(0,math.tau)
    pe=(cx+37*math.cos(t+.9),cy+43*math.sin(t+.9))
    d.line([(cx,cy),(cx+13*math.cos(t),cy+11*math.sin(t)),pe],fill='#82744e',width=2)
    for j in range(6):
        tt=t+j*1.17;d0=R2.uniform(9,19)
        leaf(d,cx+math.cos(tt)*d0,cy+math.sin(tt)*d0,R2.uniform(17,27),tt+R2.uniform(-.6,.6),j+row)
    leaf(d,*pe,R2.uniform(14,20),t+.38,col+row)
    blossom(d,*pe,r*.53,t+.42,(col+row)%3,R2)
    blossom(d,cx,cy,r,t,(col-row)%3,R2)
# Fading, the top strand of thread, and narrow bias-tape borders; seams are subtle.
def edgefade(c):
    return max(0,min(1,c))
ary=np.asarray(q).astype('float32')
ary+=np.sin((X+Y*.9)*.028)[...,None]*1.5+(np.sin(X*2.2)+np.sin(Y*2.75))[...,None]*1.8
for diag in (X*.80+Y,Y-X*.80):
    dist=np.abs((diag+31)%76-38)
    ridge=np.exp(-dist**2*.31)
    stitch=np.maximum(0,np.sin(X*1.15))
    ary+=((ridge*stitch*6-ridge*1.5)[...,None])
ed=np.minimum.reduce((X,w-1-X,Y,h-1-Y))
ary[ed<8]=tint('81383f',(noise(11)*3+weave*1.2))[ed<8]
ary[(ed>=5)&(ed<7)&(((X+Y)//3)%2==0)]=rgb('ba8874')
finish(ary)

for tile,color in [('bedLinen','c5ad98'),('castIron','343339'),('stepEnd','82705f'),('foldNews','c0aa89'),('replacementTin','818690'),('mortarPatch','897b6d')]:
    x,y,w,h=tiles[tile];Y,X=np.indices((h,w))
    n=noise(32)*4+noise(6)*2+noise(1)*.7
    a=tint(color,n)
    if tile=='bedLinen':
        a+=np.sin(X*1.95)[...,None]*1.3+np.sin(Y*2.14)[...,None]*1.04
        seam=np.minimum(np.minimum(X,w-1-X),np.minimum(Y,h-1-Y))
        a-=np.exp(-(seam/14))[...,None]*9
        a[(seam==12)&((X+Y)%5<3)]+=10
    if tile=='castIron':
        edge=np.minimum(np.minimum(X,w-1-X),np.minimum(Y,h-1-Y))
        a+=np.exp(-edge/11)[...,None]*8
        flecks=noise(17)*.49+noise(6)*.44+noise(2)*.33+np.exp(-edge/12)
        q=(flecks>1.38)
        a[q]=tint('63443a',n*1.13)[q]
        for xx,yy,l,dy in [(R2.randrange(12,w-16),R2.randrange(12,h-11),R2.randrange(3,24),R2.choice((-1,1)))for _ in range(40)]:
            j=np.arange(l);jj=yy+(j//5)*dy;ii=np.minimum(w-1,xx+j)
            a[jj,ii]+=R2.uniform(6,24)
    if tile=='stepEnd':
        a+=noise(29,4)[...,None]*4+np.sin(X*.35+noise(38)*.4)[...,None]*2
    if tile=='replacementTin':
        a+=noise(7,43)[...,None]*4+noise(20,31)[...,None]*7
        a[...,0]+=np.maximum(noise(4,41)+noise(5)*.3-1.78,0)*15
    if tile=='mortarPatch':
        decay=noise(22)*.63+noise(6)*.49+noise(2)*.36
        a[decay>1.0]-=6;a[decay>1.24]-=6
        a[decay<-.96]+=7
    if tile=='foldNews':
        q=Image.fromarray(np.uint8(np.clip(a,0,255)));d=ImageDraw.Draw(q)
        d.line((18,28,w-19,28),fill='#6d6256',width=2)
        d.line((18,35,w-19,35),fill='#888073',width=1)
        for bx in (24,151,278):
            for y0 in range(48,h-8,9):
                xx=bx
                while xx<bx+89:
                    g=R2.randrange(3,7);d.line((xx,y0,xx+g,y0),fill=R2.choice(['#777064','#8d8475','#9c917d']))
                    if R2.randrange(2):d.line((xx+1,y0-3,xx+1,y0),fill='#847c70')
                    xx+=R2.randrange(7,11)
        a=np.asarray(q)
    finish(a)


# Brick-face swatches have no painted mortar: seams are actual setbacks in the mesh.
for j,s in enumerate(('a25b4c','a85f50','a0594b','a15d4f','98564b','8f564c')):
    x,y,w,h=tiles['northBrick'+str(j)]
    Y,X=np.indices((h,w));N=noise(61)*4.5+noise(17)*3.4+noise(5)*2.1+noise(2)*1.7
    edge=np.minimum(np.minimum(X,w-1-X),np.minimum(Y,h-1-Y))
    pit=np.maximum(noise(4)*.53+noise(2)*.33-1.05,0)
    ridges=(np.sin(Y*.43+noise(18)*.63)*.6+noise(80,7)*1.35)
    a=tint(s,N-7.8*pit+ridges+np.exp(-edge/7)*4.8)
    a+=np.exp(-Y/6)[...,None]*3.5
    a-=np.exp(-(h-Y)/8)[...,None]*5.5
    finish(a)
x,y,w,h=tiles['northMortar'];Y,X=np.indices((h,w))
n=noise(51)*4+noise(15)*2.3+noise(4)*2.4+noise(1)*1.4
q=tint('8e7669',n*.65)
open_pore=noise(5)*.34+noise(2)*.36+noise(1)*.34
q[open_pore>.71]-=5
finish(q)
for k,s in [('coverallDyed','af7e3d'),('scarfDyed','872e3b')]:
    # Reproduce the legacy RNG order before the unchanged V7 repair tiles.
    x,y,w,h=(1280,1984,384,64) if k=='coverallDyed' else (1664,1984,384,64)
    Y,X=np.indices((h,w))
    fibers=(np.sin(X*2.43)*1.3+np.sin(Y*1.62)*1.5)
    stripes=1.4*np.sin(X*.036+noise(53)*2.4)
    a=tint(s,noise(42)*2.4+noise(14)*2.6+noise(3)*1.36+fibers+stripes)
    if k=='scarfDyed':
        bands=np.exp(-((Y-9)**2)/13)+np.exp(-((Y-(h-10))**2)/13)
        a-=bands[...,None]*10
    finish(a)


# The plinth and repair mortar share the brick's subdued warm ground hue;
# mechanical wear is concentrated at contact locations rather than all faces.
for k,s in [('repairTint','997568'),('baseCourse','998376'),('machineWear','737a54'),
            ('steelTrack','999c94'),('canvasWorn','b4a389')]:
    x,y,w,h=tiles[k];Y,X=np.indices((h,w))
    n=noise(40)*3+noise(9)*2.0+noise(2)*1.2+.7*np.sin(X*2.8)
    c=tint(s,n)
    if k=='repairTint':
        debris=np.clip(noise(24)*.43+noise(5)*.31+.11,0,.38)
        c=c*(1-debris[...,None])+tint('9c594b',n*.42)*debris[...,None]
    if k=='baseCourse':
        wet=np.power(Y/(h-1),2.5)*(.67+.19*noise(43)+.065*noise(6))
        c=c*(1-np.clip(wet,0,.91)[...,None]*.247)
        c-=np.clip(noise(43,8)+noise(4)*.27-.78,0,1.1)[...,None]*8*np.exp(-np.square((h-Y)/21))[...,None]
    if k=='machineWear':
        wear=np.clip(.46+noise(12)*.30+noise(3)*.24,0,.83)
        edge=np.minimum.reduce((X,w-1-X,Y,h-1-Y))
        wear*=np.exp(-edge/13)
        c=c*(1-wear[...,None])+tint('635e52',n*.6)*wear[...,None]
        for i in range(12):
            x0=R2.randrange(12,w-33);y0=R2.randrange(11,h-9);l=R2.randrange(6,27)
            c[y0,x0:x0+l]+=R2.uniform(8,25)
    if k=='steelTrack':
        c+=(noise(48,1)*2+noise(7,44)*2.6)[...,None]
        line=np.clip(noise(10,79)*.28+noise(2,12)*.12,0,.45)
        c=c*(1-line[...,None])+tint('4d504b',n*.62)*line[...,None]
    if k=='canvasWorn':
        c+=(np.sin(X*1.82)+np.cos(Y*2.61))[...,None]*1.4
        c*=1-(np.exp(-((Y-8)**2)/9)+np.exp(-((h-Y-6)**2)/9))[...,None]*.16
        c*=1-np.clip(noise(28)*.30+noise(6)*.17-.45,0,.6)[...,None]*.25
    finish(c)


# Weathered utility cotton retains a diagonal weave; softened woven scarf is
# intentionally smoother in the distance and shows the irregular selvedge close.
for k,s in [('coverallDyed','9f7d4a'),('coverallFold','9b7745'),('coverallPatched','a37e48'),
      ('coverallLining','63533c'),('coverallBinding','84673f'),('coverallThread','aa8b55'),
      ('coverallButton','6f5941'),('scarfDyed','8d4950'),('scarfBacking','784749'),('scarfBinding','744045')]:
    x,y,w,h=tiles[k];Y,X=np.indices((h,w))
    if k.startswith('coverall'):
        woven=.87*np.sin(1.91*X-2.49*Y)+.42*np.cos(1.39*X)+.45*np.sin(1.28*Y)
        field=noise(79)*1.17+noise(18)*2.51+noise(5)*1.52+noise(1)*.61
        wear=np.clip(noise(17)*.43+noise(4)*.29-.11,0,.65)*4
        # Restrained raw cotton patches, emerging only around contact stitching/folds.
        out=tint(s,woven+field+wear)
        if k!='coverallDyed':out+=np.exp(-(Y-4)**2/25)[...,None]*rgb('090806')*.30
        if k in ('coverallFold','coverallPatched'):
            seam=np.exp(-((Y-53.)/3.)**2)
            out+=(seam*(1.1+3.2*(.5+.5*np.sin(X*1.2))))[...,None]
        if k=='coverallDyed':
            oil=np.maximum(noise(9,5)*.62+noise(3)*.38-.64,0)
            out-=oil[...,None]*rgb('0b0906')*.52
    else:
        pile=.87*np.sin(Y*1.57)+.84*np.cos(X*2.63)+.53*np.sin(.29*X+.36*Y)
        broad=noise(38)*2.3+noise(11)*1.7+noise(4)*1.31+noise(1)*.6
        sel=np.exp(-((X-7.)/3.4)**2)+np.exp(-((X-w+7.)/3.4)**2)
        ends=np.exp(-((Y-7.)/3.4)**2)+np.exp(-((Y-h+7.)/3.4)**2)
        out=tint(s,pile+broad-3.7*sel-2.2*ends)
        out+=((ends*.91+sel*.53)*(1.0+1.81*np.cos(X*1.9)))[...,None]
    finish(out)

target=Path(sys.argv[1] if len(sys.argv)>1 else 'WF_Zhang_Surface.png')
img.save(target)
print(target,target.stat().st_size)

