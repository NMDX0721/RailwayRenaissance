"""Zhang mechanic's home, workshop and detached yellow hand trolley.
Usage: blender -b --factory-startup --python-exit-code 1 --python build_zhang_workshop.py -- --out <scratch>
Builds original editable meshes, atlas-mapped FBX models and collider manifest.
+X west +Y south +Z up in metres. Main wall centre on grade. North faces the siding.
"""
from pathlib import Path
import os,sys,math,random,argparse,json,shutil
from math import sin,cos,pi,tau,atan2
from collections import defaultdict
import bpy
import bmesh
from mathutils import Vector as V, Euler, Matrix
from mathutils.geometry import delaunay_2d_cdt
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree
HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE))
from zhang_palette import tiles,uv
from bake_laundry_pbr import bake as bake_laundry_surfaces
P=argparse.ArgumentParser()
P.add_argument('--out',type=Path,default=HERE/'out');P.add_argument('--texture',type=Path)
P.add_argument('--rest',choices=('hanger','clips','fold'),default='hanger')
P.add_argument('--proof',action='store_true');P.add_argument('--camera',default='Exterior,Interior,Cutaway,Handcar')
P.add_argument('--spp',type=int,default=18);P.add_argument('--width',type=int,default=1344)
cli=P.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
cli.out=cli.out.resolve();cli.out.mkdir(exist_ok=True,parents=True)
p=cli.texture or cli.out/'WF_Zhang_Surface.png'
if not p.exists():p=HERE.parents[2]/'Assets/Models/World/ZhangWorkshop/WF_Zhang_Surface.png'
p=p.resolve();assert p.exists(),p
if p!=cli.out/p.name:shutil.copyfile(p,cli.out/p.name)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
S=bpy.context.scene;S.unit_settings.system='METRIC';S.unit_settings.scale_length=1.
im=bpy.data.images.load(str(p));im.name='WF_Zhang_Surface';im.pack();im.filepath='//WF_Zhang_Surface.png'
R=random.Random(721326);rng=R.uniform;choice=R.choice
O=V((0,0,0));X=V((1,0,0));Y=V((0,1,0));Z=V((0,0,1))
def surface(name,metal,rough,alpha=1.,glow=0):
    m=bpy.data.materials.new('WF_Zhang_'+name)
    if not m.use_nodes:m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF');tex=m.node_tree.nodes.new('ShaderNodeTexImage')
    tex.image=im;tex.location=(-430,260)
    m.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
    bs.inputs['Roughness'].default_value=rough;bs.inputs['Metallic'].default_value=metal;bs.inputs['Alpha'].default_value=alpha
    if glow:
        m.node_tree.links.new(tex.outputs['Color'],bs.inputs['Emission Color'])
        bs.inputs['Emission Strength'].default_value=glow
    return m
MAT={'Body':surface('Body',0,.79),'Metal':surface('Metal',.49,.34),'Glass':surface('Glass',.08,.095,.067),'CoalFire':surface('CoalFire',.01,.63,1,3.4),'Light':surface('Light',0,.66,1,4.1)}
MAT['CottonTwill']=surface('CottonTwill',0,.912)
MAT['ScarfWeave']=surface('ScarfWeave',0,.941)
def kind(k):
    if k in ('iron','tinD','tin','steel','silver','soot','brass','chrome','alum','pipe','matMet','machine','stove','locker','stove','door','cart','greenP','cartL','olive','castIron','heated','blackIron','replacementTin','machineWear','steelTrack'):return 'Metal'
    if k=='glass':return 'Glass'
    if k=='bright':return 'Light'
    if k in ('fire','flame','fireD'):return 'CoalFire'
    return 'Body'
objects=[];boxes=[];names={}
def group(label,origin=(0,0,0)):
    global g
    g={'name':label,'p':[],'f':[],'uv':[],'slots':[],'ids':[],'smooth':[],'origin':V(origin)}
    names[label]=g
def col(label,xyz,size):boxes.append(dict(id=label,center=[round(c,6)for c in xyz],size=[round(c,6)for c in size]))
def emit(ps,faces,k,tex=None,smooth=False):
    index=len(g['p']);g['p'].extend([V(p)-g['origin'] for p in ps]);name=kind(k)
    if name not in g['slots']:g['slots'].append(name)
    idx=g['slots'].index(name)
    for i,f in enumerate(faces):
        g['f'].append(tuple(j+index for j in f));g['ids'].append(idx);g['smooth'].append(smooth)
        tv=tex(i,f)if callable(tex) else tex
        if tv:g['uv'].extend([uv(k,*pair) for pair in tv])
        else:g['uv'].extend([uv(k)]*len(f))
quad=((0,0),(1,0),(1,1),(0,1))
def panel(points,k,t=quad,smooth=False):emit(points,[tuple(range(len(points)))],k,t,smooth)
def orientation(r):
    if r is None:return Matrix.Identity(3)
    if isinstance(r,Matrix):return r
    return Euler(r,'XYZ').to_matrix()
def box(c,s,k='iron',r=None,b=0,tex=False):
    c=V(c);d=.5*V(s);M=orientation(r)
    if b<.0001:
        ps=[c+M@V((i*d.x,j*d.y,l*d.z)) for i,j,l in ((-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1))]
        faces=[(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7),(0,3,2,1)]
        emit(ps,faces,k,quad if tex else None)
        return
    b=min(*(.72*d),b)
    ps=[];fs=[];ix={}
    for x in (-1,1):
        for y in (-1,1):
            for z in (-1,1):
                a=(x,y,z)
                for i in range(3):
                    t=V([a[j]*(d[j]-(b if j!=i else 0)) for j in range(3)])
                    ix[a,i]=len(ps);ps.append(c+M@t)
                fs.append([ix[a,i] for i in range(3)][::(x*y*z)])
    for i in range(3):
        j=(i+1)%3;l=(i+2)%3
        def coord(x,y,z):
            a=[0,0,0];a[i]=x;a[j]=y;a[l]=z
            return tuple(a)
        for x in (-1,1):
            fs.append([ix[coord(x,y,z),i] for y,z in [(-1,-1),(1,-1),(1,1),(-1,1)]][::x])
            for y in (-1,1):
                A=coord(x,y,-1);B=coord(x,y,1)
                fs.append([ix[A,i],ix[A,j],ix[B,j],ix[B,i]][::(x*y)])
    emit(ps,fs,k,(lambda i,f:quad if tex and i>=8 and (i-8)%3==0 else None))
def basis(axis):
    n=V(axis).normalized();u=n.cross(Z if abs(n.z)<.92 else Y).normalized()
    return u,n.cross(u)
def rod(a,b,r,k='iron',n=12,r2=None,smooth=True,caps=True):
    a=V(a);b=V(b);t=b-a
    if t.length<.00001:return
    u,v=basis(t);r2=r if r2 is None else r2
    ps=[c+(u*cos(i*tau/n)+v*sin(i*tau/n))*rad for c,rad in ((a,r),(b,r2)) for i in range(n)]
    emit(ps,[(i,(i+1)%n,(i+1)%n+n,i+n)for i in range(n)],k,None,smooth)
    if caps:emit(ps,[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))],k)
def disc(c,r,h,k='iron',n=16,r2=None,axis=Z):rod(V(c)-V(axis)*h*.5,V(c)+V(axis)*h*.5,r,k,n,r2)
def ring(c,rad,r,k='iron',axis=Z,n=18,m=6,lo=0,hi=tau):
    c=V(c);u,v=basis(axis);w=V(axis).normalized()
    ps=[];fs=[]
    for i in range(n+1):
        t=lo+(hi-lo)*i/n;q=u*cos(t)+v*sin(t)
        for j in range(m):
            s=tau*j/m;ps.append(c+q*(rad+r*cos(s))+w*(r*sin(s)))
            if i:fs.append(((i-1)*m+j,i*m+j,i*m+(j+1)%m,(i-1)*m+(j+1)%m))
    emit(ps,fs,k,None,True)
def ball(c,s,k,n=11,m=6,rot=None):
    c=V(c);M=orientation(rot);s=V(s) if isinstance(s,(list,tuple,V)) else V((s,s,s))
    ps=[];fs=[]
    for i in range(m+1):
        w=-pi*.5+pi*(.003+.994*i/m)
        for j in range(n):
            t=tau*j/n;ps.append(c+M@V((s.x*cos(w)*cos(t),s.y*cos(w)*sin(t),s.z*sin(w))))
            if i:fs.append(((i-1)*n+j,(i-1)*n+(j+1)%n,i*n+(j+1)%n,i*n+j))
    fs.extend([list(range(n-1,-1,-1)),list(range(m*n,(m+1)*n))]);emit(ps,fs,k,None,True)
def tube(ps,r,k='iron',n=7):
    p=[V(u)for u in ps];verts=[];faces=[];u=None
    for i,c in enumerate(p):
        z=(p[min(i+1,len(p)-1)]-p[max(i-1,0)]).normalized()
        if u is None:u,v=basis(z)
        else:
            u=(u-z*u.dot(z)).normalized();v=z.cross(u)
        for j in range(n):
            t=tau*j/n;verts.append(c+(u*cos(t)+v*sin(t))*r)
            if i:faces.append(((i-1)*n+j,(i-1)*n+(j+1)%n,i*n+(j+1)%n,i*n+j))
    emit(verts,faces,k,None,True)
def bar(a,b,w,t,k='iron'):
    v=V(b)-V(a);rot=v.to_track_quat('Z','Y').to_matrix()
    box((V(a)+V(b))*.5,(w,t,v.length),k,rot)
def sheet(fn,n,m,k,flip=False,smooth=False):
    ps=[];fs=[]
    for i in range(m+1):
        for j in range(n+1):
            ps.append(fn(j/n,i/m))
            if i and j:
                t=len(ps)-1;fs.append((t-n-2,t-n-1,t,t-1)[::(-1 if flip else 1)])
    emit(ps,fs,k,lambda i,f:[(q%(n+1)/n,(q//(n+1))/m) for q in f],smooth)
def bolt(c,normal=-Y,r=.014,k='silver'):rod(c,V(c)+normal*.012,r,k,6,smooth=False)
def arc(c,u,v,r,lo,hi,n=14):return [V(c)+r*(V(u)*cos(t)+V(v)*sin(t))for t in (lo+(hi-lo)*i/n for i in range(n+1))]
def hang(a,b,drop,n=13):
    return [V(a).lerp(V(b),i/n)-Z*(sin(i*pi/n)*drop) for i in range(n+1)]
def crack(points,material='plinth'):
    for t,s in zip(points,points[1:]):
        a=V(t);b=V(s);u=(b-a).cross(Y).normalized()
        panel([a-u*.015,b-u*.016,b+u*.018,a+u*.016],material)

# The floor is 225 mm over grade. Openings are voids, not painted cards.
W,D,F,H,PITCH=4.8,2.8,.225,3.15,.3375
FD=.64;DH=2.40;LH=-2.15;RH=2.93
def wall(name,origin,U,N,w,openings,gable=False):
    group(name);origin=V(origin)
    def p(t,z,j=0):return origin+U*t+N*j+Z*z
    def segment(l,h,b,t,code):
        if h<=l or t<=b:return
        a=p((l+h)/2,(t+b)/2,-.105);s=(h-l,.21,t-b)if abs(U.x)>.5 else (.21,h-l,t-b)
        box(a,s,'limeedge')
        for k,d in [('brick',.002),('lime',-.212)]:
            tile=lambda u,z:((u+w)/(2*w),(z+.28)/(H+.28))
            points=[p(l,b,d),p(h,b,d),p(h,t,d),p(l,t,d)]
            tvec=[tile(l,b),tile(h,b),tile(h,t),tile(l,t)]
            idx=1 if U.cross(Z).dot(N)*(1 if d>0 else -1)>0 else -1
            frontMat='northMortar' if name=='01_North_Masonry' and k=='brick' else k
            panel(points[::idx],frontMat,tvec[::idx])
        if code:col(name+code,a,s)
    xs=sorted(set([-w,w]+[t for o in openings for t in o[:2]]))
    for i,(l,h)in enumerate(zip(xs,xs[1:])):
        hole=next((o for o in openings if o[0]<=l and o[1]>=h),None)
        if hole:
            segment(l,h,-.28,hole[2],None);segment(l,h,hole[3],H,None)
            if hole[2]>.5:col(name+'_'+str(i),p((l+h)/2,(H-.28)/2,-.105),(h-l,.21,H+.28) if abs(U.x)>.5 else (.21,h-l,H+.28))
            else:col(name+'_header',p((l+h)/2,(hole[3]+H)/2,-.105),(h-l,.21,H-hole[3]))
        else:segment(l,h,-.28,H,'_'+str(i))
        if not hole or hole[2]>.5:
            box(p((l+h)/2,.103,.008),(h-l,.038,.718)if abs(U.x)>.5 else(.038,h-l,.718),'baseCourse',tex=True)
    if gable:
        for k,d in [('brick',.004),('lime',-.215)]:
            seq=1 if U.cross(Z).dot(N)*(1 if d>0 else -1)>0 else -1
            panel([p(-w,H-.002,d),p(w,H-.002,d),p(0,H+.945,d)][::seq],k,[(0,0),(1,0),(.5,.38)][::seq])
        for s in (1,-1):bar(p(s*w,H,-.109),p(0,H+.945,-.109),.20,.08,'oak')
def opening(x,w=1.28):return (x-w*.5,x+w*.5,1.015,2.349)
wall('01_North_Masonry',(0,-D,0),X,-Y,W,[opening(LH),(FD-.615,FD+.615,F,DH),opening(RH)])
def northBrickRelief():
    """Real laid courses, with mortar visible behind open joints and spalled corners.
    Decoration only. Original opening/collision/foundation dimensions are unchanged.
    """
    mix=random.Random(286843)
    windowCuts=[opening(LH),(FD-.615,FD+.615,F,DH),opening(RH)]
    # Three modest, interrupted repairs follow the local bond instead of paint strokes.
    scars=[
        [(1.08,1.696,.023),(1.24,1.766,.048),(1.43,1.841,.046),(1.54,1.954,.019),(1.69,2.029,.012),
         (1.89,2.113,.041),(2.01,2.107,.054),(2.14,2.052,.054),(2.27,1.938,.029),(2.42,1.747,.018),
         (2.57,1.617,.031),(2.67,1.594,.038),(2.82,1.667,.017)],
        [(.46,3.929,.021),(.60,4.043,.059),(.70,4.14,.048),(.78,4.103,.019),(.90,4.077,.032),
         (1.00,4.17,.049),(1.11,4.231,.034),(1.27,4.176,.012)],
        [(.91,-2.609,.022),(.997,-2.562,.029),(1.10,-2.598,.011)]]
    feet=.427
    course=.091
    total=0
    def split(ranges,cl,cr):
        out=[]
        for a,b in ranges:
            if a<cl: out.append((a,min(b,cl)))
            if b>cr: out.append((max(a,cr),b))
        return [(a,b) for a,b in out if b-a>.023]
    def solid_brick(a,b,z0,z1,ix,lev,depth,weak):
        nonlocal total
        width=b-a;hh=z1-z0;total+=1
        rough=mix.random()
        # A colder band below the sill and darker damp first courses around the crock.
        footwet=max(0.,1.-(z0-.443)/.48)*(1.13+.26*cos(ix*.39+1.3))
        smoke=max(0.,1.-abs((a+b)*.5-3.313)*4.)*max(0.,1.-abs(z0-2.508)*3.1)
        swatch=5 if rough<footwet*.32 else 4 if rough<footwet*.64+smoke*.3 else int(mix.random()*5)
        if math.sin(lev*.63+ix*.16)> .93 and mix.random()<.48:swatch=2
        if weak and swatch<3:swatch+=1
        k='northBrick'+str(swatch)
        left=a+.0046;right=b-.0046
        y=-D-.003
        if right-left<.012: return
        z0+=mix.uniform(-.0011,.0011);z1+=mix.uniform(-.0011,.0011)
        j=.0008*math.sin(ix*.7+lev)
        # Only a small fraction have real spalled corners. Broad areas remain calm.
        chopped=weak or mix.random()<.113
        if chopped:
            d=min(width*.10,mix.uniform(.006,.020))
            e=min(hh*.15,mix.uniform(.004,.012))
            c=[(left+d,z0),(right-d*.49,z0+j),(right,z0+e),(right-.0004,z1-e*.82),
               (right-d*.76,z1),(left+d*.86,z1-j),(left+.0003,z1-e*1.24),(left,z0+e*.76)]
        else:
            c=[(left,z0),(right,z0+j),(right,z1),(left,z1-j)]
        n=len(c);s=.003+(mix.random()-.5)*.0076
        first=[(x,y,h)for x,h in c]
        # Stagger the slightly proud outer faces along the wall, never along the collider.
        proud=[(x+(mix.random()-.5)*.0017,y-depth-s+(mix.random()-.5)*.0015,h)for x,h in c]
        uvf=[(max(0,min(1,(x-a)/width)), max(0,min(1,(h-z0)/hh)))for x,h in c]
        emit(first+proud,[tuple(range(n,n*2))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],k,
             lambda i,f:uvf if i==0 else [(0.03,.06),(.91,.06),(.91,.14),(.03,.14)])
    for lev in range(int((H-feet)/course)+2):
        zz=feet+lev*course
        low=zz+.0043+(mix.random()-.5)*.0020
        high=min(H-.011,zz+course-.0055+(mix.random()-.5)*.0018)
        if high-low<.029:continue
        x=-W-(.126 if lev%2 else .002)+(mix.random()-.5)*.018
        ix=0
        repairs=[]
        for kk,path in enumerate(scars):
            z=(zz+min(zz+course,H))*.5
            for (z1,x1,w1),(z2,x2,w2) in zip(path,path[1:]):
                if z1<=z<z2:
                    t=(z-z1)/(z2-z1);mid=(1-t)*x1+t*x2+mix.uniform(-.007,.007)
                    v=(w1+(w2-w1)*t)*mix.uniform(.75,1.24)
                    if (kk==0 and lev%6 in(1,))or (kk==1 and lev%5==4):v*=.34
                    repairs.append((mid-v,mid+v,kk))
                    break
        while x<W:
            step=mix.uniform(.241,.282)
            if mix.random()<.051:step*=mix.uniform(.6,.88)
            ax=max(-W,x);bx=min(W,x+step);x+=step;ix+=1
            clear=[(ax,bx)] if bx-ax>.023 else []
            for c,d,e,f in windowCuts:
                if high>e-.012 and low<f+.012:clear=split(clear,c-.006,d+.006)
            for a,b in clear:
                candidates=[(a,b)]
                for l,r,idx in repairs:
                    if b<l+.002 or a>r-.002:continue
                    h0=max(a,l);h1=min(b,r)
                    candidates=split(candidates,l,r)
                    if h1-h0>.019 and lev%7!=2:
                        hm=(h0+h1)*.5
                        pts=[(h0,-D-.007,low+.0023),(hm,-D-.014,low),(h1,-D-.009,low+.006),
                             (h1+.001,-D-.008,high-.007),(hm,-D-.015,high+.002),(h0+.002,-D-.007,high-.005)]
                        panel(pts,'repairTint',[(.02,.1),(.55,.02),(.95,.14),(.96,.82),(.41,.97),(.03,.86)],True)
                        if lev%4==0 and h1-h0>.028:
                            aa=hm-.24*(h1-h0);bb=hm+.10*(h1-h0)
                            panel([(aa,-D-.016,low+.004),(hm,-D-.018,low+.009),(bb,-D-.016,high-.009),(aa+.003,-D-.017,high-.007)],'northMortar')
                for p0,p1 in candidates:
                    weak=(abs(p0-a)>.015 or abs(p1-b)>.015 or
                          (lev in (1,2,3,10) and (abs((p0+p1)*.5-.05)<.37 or abs((p0+p1)*.5+2.53)<.18)))
                    solid_brick(p0,p1,low,high,ix,lev,mix.uniform(.0058,.0174),weak)
    print("NORTH LAID BRICKS",total,flush=True)
northBrickRelief()
wall('02_South_Masonry',(0,D,0),X,Y,W,[(FD-.49,FD+.49,F,2.32)])
wall('03_East_Masonry',(-W,0,0),Y,-X,D-.21,[opening(-1.44,1.32)],True)
wall('04_West_Masonry',(W,0,0),Y,X,D-.21,[opening(.81,1.32)],True)
group('05_Foundation')
box((0,0,(-.28+F)/2),(9.22,5.25,.28+F),'concrete',tex=True);col('Floor',(0,0,F-.125),(9.60,5.60,.25))
for i in range(-2,3):
    for j in range(-1,2):
        box((i*1.834,j*1.72,F+.001),(1.832,1.718,.006),'concrete',(0,0,choice([0,pi])),tex=True)
box((FD,-D-.041,F-.046),(1.716,.122,.092),'board',tex=True)
for j in range(4):
    h=F if j<2 else F*.5;t=-D-.177-.221*j
    box((FD,t,h*.5),(1.72 if j<2 else 1.9,.217,h),'board',b=.006,tex=True)
    for x in (FD-.645,FD+.645):bolt((x,t,h),Z,.016,'iron')
for j in range(2):col('Landing'+str(j),(FD,-D-.244-j*.444,F*.5 if j==0 else F*.25),(1.72 if j==0 else 1.9,.49,F if j==0 else F*.5))
# Scuffed nosings, end grain splits and stone toes stay within the original porch
# envelope. Decorative pieces have no collisions; the measured risers remain.
Rsettle=random.Random(65341)
for j in range(4):
    h=F if j<2 else F*.50;t=-D-.177-.221*j
    width=1.72 if j<2 else 1.90
    for d in (-1,1):
        x=FD+d*(width*.5+.0012)
        panel([(x,t-.1075,.014),(x,t+.106,.014),(x,t+.106,h-.011),(x,t-.1075,h-.011)][::d],
            'stepEnd',quad)
        for k in range(2):
            x0=FD+d*(width*.5-.092-k*.071);z0=h-.0021
            bar((x0,t-.096,z0),(x0+d*(.023+k*.034),t-.098,z0),.0034,.0037,'brown')
    for k in range(9 if j%2==0 else 5):
        u=Rsettle.uniform(-.58,.58);v=Rsettle.uniform(-.078,.069)
        ln=Rsettle.uniform(.024,.143)
        c=V((FD+u,t+v,h+.00115));dy=Rsettle.uniform(-.009,.009)
        panel([c,c+V((ln,dy,0)),c+V((ln-.012,dy+.0015,0)),c+V((.008,.0038,0))],Rsettle.choice(['pine','oak','paperEdge']))
for x0,y0,bb in [(.07,-3.712,.115),(1.183,-3.715,.116),(1.681,-3.646,.155),(2.114,-3.591,.128),(-.702,-3.706,.116),(-2.515,-3.664,.15)]:
    c=V((x0,y0,.023));q=Rsettle.uniform(-.6,.4)
    box(c,(bb*1.22,.087,.065),'mortarPatch',(0,0,q),.011,True)
    for k in range(3):
        x=x0+Rsettle.uniform(-.09,.09);y=y0+Rsettle.uniform(-.068,.039)
        ball((x,y,.020),(Rsettle.uniform(.01,.026),Rsettle.uniform(.009,.031),.014),
            Rsettle.choice(['stepEnd','limeedge','brickD']),7,4,(.1,.22,Rsettle.random()*5))

def window(name,base,U,N,w,pipe=False):
    group(name);base=V(base);h=1.334;bt=1.015
    def wd(u,z,v,sz,k,bt=.002):box(base+U*u+N*v+Z*z,sz if abs(U.x)>.5 else(sz[1],sz[0],sz[2]),k,b=bt,tex=k=='plinth')
    for z in [bt-.054,bt+h+.062]:wd(0,z,.035,(w+.206,.33,.131),'plinth',.008)
    for j in range(4):
        t=j/3
        wd((t-.5)*w,bt+h*.5,-.06,(.061 if j in (0,3) else .036,.088,h),'iron')
        wd(0,bt+t*h,-.066,(w,.084,.061 if j in (0,3) else .035),'iron')
    for i in range(3):
        for j in range(3):
            u=w*((i+.5)/3-.5);z=bt+h*((j+.5)/3)
            if pipe and i==j==2:
                wd(u,z,-.069,(w/3-.029,.043,h/3-.022),'tinD')
                for dx in (-.145,.145):
                    for dz in (-.144,.144):bolt(base+U*(u+dx)+N*(-.046)+Z*(z+dz),N,.015,'steel')
            else:wd(u,z,-.066,(w/3-.029,.005,h/3-.023),'glass',0)
    wd(w/6,1.628,-.01,(.037,.05,.144),'brass')
    wd(w/6+.036,1.622,.031,(.116,.037,.033),'brass')
window('06_North_LatheWindow',(LH,-D,0),X,-Y,1.28)
window('07_North_StoveWindow',(RH,-D,0),X,-Y,1.28,True)
window('08_East_Window',(-W,-1.44,0),Y,-X,1.32)
window('09_West_BedWindow',(W,.81,0),Y,X,1.32)
group('10_North_DoorJamb')
for x in [FD-.582,FD+.582]:
    c=(x,-D+.095,(F+DH)/2);s=(.067,.22,DH-F);box(c,s,'iron');col('DoorJamb_'+('W' if x>FD else 'E'),c,s)
c=(FD,-D+.092,DH-.04);s=(1.24,.215,.08);col('DoorFrameHeader',c,s);box(c,s,'iron')
box((FD,-D-.017,DH+.08),(1.48,.245,.142),'plinth',tex=True)
box((FD,-D+.11,F-.012),(1.21,.277,.03),'tinD')
for z in [.59,2.075]:
    box((FD+.634,-D-.038,z),(.113,.036,.232),'tin',b=.004)
    rod((FD+.565,-D-.07,z-.14),(FD+.565,-D-.07,z+.14),.033,'silver')
    for h in [-.077,.077]:bolt((FD+.642,-D-.059,z+h),-Y,.016,'iron')
hinge=V((FD+.565,-D-.07,F))
group('11_Hinged_Green_Door',hinge)
box((FD,-D+.012,(F+DH-.078)*.5),(1.09,.05,DH-F-.081),'door',b=.008,tex=True)
col('Leaf_closed',(FD,-D+.012,1.2725),(1.09,.052,2.095))
for z in [.59,2.075]:
    box((FD+.42,-D-.038,z),(.282,.036,.082),'tin',b=.009)
    for i in range(3):bolt((FD+.32+.081*i,-D-.06,z),-Y,.014,'iron')
for side in [-1,1]:
    y=-D+(.055 if side>0 else -.029)
    box((FD,y,1.31),(1.067,.027,.116),'green',b=.003)
    for j in range(8):bolt((FD-.47+.135*j,y+side*.012,1.313),Y*side,.012,'brass')
    box((FD-.417,y,1.15),(.086,.036,.247),'brass',b=.006)
    disc((FD-.417,y+side*.04,1.176),.028,.10,'tin',12,axis=Y)
    rod((FD-.417,y+side*.086,1.176),(FD-.272,y+side*.086,1.176),.019,'steel')
    disc((FD-.417,y+side*.02,1.08),.018,.016,'black',10,axis=Y)
# Welded hinge straps and a narrow contact seal: rotates with the existing green leaf.
for s in (-1,1):
    y=-D+(.043 if s>0 else -.017)
    for z0 in (.592,2.072):
        for j in range(9):
            x=FD+.306+.023*j
            rod((x-.008,y+s*.005,z0-.052+.002*cos(j*2)),(x+.007,y+s*.005,z0-.052),.0048,'heated',5,.0036)
        bar((FD+.293,y,z0-.045),(FD+.579,y,z0-.045),.0039,.007,'castIron')
    for j in range(4):
        z=.897+j*.048;bar((FD-.482,y,z),(FD-.462,y,z+.043),.004,.004,'rustD')

group('12_Rear_Service_Door')
box((FD,D-.117,1.271),(.978,.078,2.092),'green',b=.008);col('RearClosed',(FD,D-.11,1.271),(.984,.21,2.092))
for i in (-1,1):
    box((FD+i*.468,D-.143,1.271),(.078,.163,2.105),'iron')
for h in [.271,1.055,1.365,1.931,2.274]:box((FD,D-.164,h),(.96,.083,.052),'iron')
for i in range(3):
    for j in range(2):box((FD+.269*(i-1),D-.173,1.505+j*.259),(.241,.042,.227),'navy')
disc((FD-.33,D-.224,1.063),.042,.073,'brass',axis=Y)
group('13_Cement_Repairs')
# Coarse fill was composited as a drawn stripe in the earlier blockout. Here the
# upper mends live in the masonry itself. Keep just a few broken corners below it.
for s in (-1,1):
    for i in range(3):
        x=s*(4.751-i*.041);z=.188+i*.107
        panel([(x-.058,-D-.024,z-.005),(x+.071,-D-.025,z),(x+.053,-D-.024,z+.031),(x-.036,-D-.024,z+.021)],
              'northMortar')
# A thin wedge of real setting compound where the original sill meets the old wall.
for x,z,width in [(-2.46,.973,.208),(-1.683,.965,.154),(2.51,.97,.179),(3.261,.970,.119)]:
    box((x,-D-.008,z),(width,.014,.016),'repairTint',b=.004,tex=True)
# Deep two-slope roof, wave profile runs from ridge to gutter.
def wave(x):return .036*cos(x*tau/.179)
def corr(a,b,v,w,k='roof',delta=0,thickness=.05):
    n=max(8,int((b-a)/.179*5))
    def f(t,s):
        x=a+(b-a)*t;y=v+(w-v)*s
        return V((x,y,H+.992-abs(y)*PITCH+wave(x)+delta))
    sheet(f,n,1,k,False,True)
    if thickness:
        sheet(lambda u,v:f(u,v)-Z*thickness,n,1,'darkRoof',True,True)
        for j in (0,1):sheet(lambda u,t:f(u,j)-Z*thickness*(1-t),n,1,k,j==1)
        for j in (0,1):sheet(lambda u,t:f(j,u)-Z*thickness*(1-t),1,1,k,j==0)
group('14_Corrugated_Roof')
for j in (0,1):
    for i in (0,1,2,3,4):
        x=-5.108+2.0432*i
        corr(x,x+2.0432,0 if j else -3.22,3.22 if j else 0,'roof' if i!=3 else 'darkRoof',.004*(i%2))
for x0,x1,y0,y1 in [(-4.503,-2.73,-3.15,-1.33),(1.241,3.516,-3.11,-1.806)]:
    mid=(y1+y0)*.50
    # Lower and upper pieces share the same rolled gauge but have separate visible lap toes.
    corr(x0,x1,y0,mid+.15,'replacementTin',.039,.010)
    corr(x0,x1,mid+.018,y1,'replacementTin',.057,.009)
    for x,y in ((x0+.27,y0+.32),(x1-.28,y1-.16)):
        z=H+.992+PITCH*y+.125
        box((x,y,z),(.278,.153,.103),'brickR',(atan2(PITCH,1),0,rng(-.16,.16)),.009)
        box((x+.004,y-.002,z-.041),(.279,.155,.019),'brickD',(atan2(PITCH,1),0,0),.004)
    for y in (y0+.105,mid+.096,y1-.114):
        for j in range(4):
            x=x0+.17+j*(x1-x0-.31)/3
            z=H+.992+PITCH*y+.054+wave(x)+(0 if y<mid else .017)
            disc((x,y,z),.013,.006,'heated',8)
            bolt((x,y,z+.004),Z,.009,'tinD')
for j in range(22):
    x=-5.11+j*.464
    rod((x,0,4.127),(x+.478,0,4.127),.118,'roof',10,.095)
    rod((x+.002,0,4.127),(x+.028,0,4.127),.125,'plinth',10)
group('15_Trusses')
for i in range(7):
    x=-4.47+i*1.49
    bar((x,-2.75,3.003),(x,2.75,3.003),.083,.087,'iron')
    bar((x,-2.717,3.043),(x,0,4.004),.09,.104,'rust')
    bar((x,0,4.004),(x,2.717,3.043),.09,.104,'rust')
    for s in (-1,1):
        for n in range(3):
            y=.87*s*n;q=.87*s*(n+1)
            bar((x,y,3.02),(x,q,3.978-abs(q)*PITCH),.058,.056,'rust')
            bar((x,y,3.02),(x,y,3.978-abs(y)*PITCH),.056,.06,'rust')
        box((x,2.224*s,3.031),(.109,.33,.138),'tinD')
        for ty in (-.093,.093):bolt((x+.057,2.224*s+ty,3.036),X,.018)
for y in range(-4,5):box((0,y*.72,4.015-abs(y*.72)*PITCH),(9.99,.109,.106),'oak')
for x in range(-6,7):
    for m in (-1,1):
        box((x*.746,m*2.956,3.074),(.102,.608,.107),'oak',(-m*atan2(PITCH,1),0,0))
group('16_Solar_Module')
T=Euler((.421,0,0)).to_matrix()
def solar(x,y,z):return V((-.762,-1.619,3.875))+T@V((x,y,z))
box(solar(0,0,0),(1.99,1.01,.064),'tin',T,b=.014)
panel([solar(x,y,.034)for x,y in [(-.961,-.48),(.961,-.48),(.961,.48),(-.961,.48)]],'solar')
for x in (-.762,.762):
    for y in (-.33,.33):
        p=solar(x,y,-.018)
        bar((p.x,p.y,H+.99+PITCH*p.y-.02),p,.06,.065,'iron')
tube([solar(.777,-.274,-.025),(.077,-1.997,3.491),(.031,-3.142,3.134),(.036,-3.279,3.022),(.034,-3.239,2.907),(.132,-2.856,2.802),(.342,-2.837,2.728),(.64,-2.839,2.728),(.638,-2.821,2.535)],.014,'black')

group('17_Clay_Water_Crock')
def pot(z):return V((1.877,-3.214,z))
for a0,b0,r0,r1,k in [(0,.065,.219,.228,'pot'),(.065,.669,.228,.363,'clay'),(.669,.712,.363,.36,'pot'),(.712,.846,.36,.251,'clay'),(.846,.874,.251,.324,'pot')]:
    rod(pot(a0),pot(b0),r0,k,22,r1)
for t,r in [(.04,.224),(.695,.36),(.865,.319)]:ring(pot(t),r,.019,'pot',Z,24)
for i in range(-5,6):
    x=.06*i
    box(pot(.897)+X*x,(.058,2*math.sqrt(.342**2-x**2),.044),choice(['sand','pine','cord']),b=.005)
ball(pot(.97),(.139,.141,.103),'mortarPatch',10,5)
for dx,yy,q in [(-.174,-.07,.22),(.151,-.083,-.048),(.012,.16,-.075)]:
    box(pot(.019)+V((dx,yy,0)),(.118,.143,.052),'stepEnd',(0,0,q),.007,True)
ring(pot(.071),.239,.008,'pot',Z,26,5)
col('Crock',pot(.55),(.75,.75,1.1))
group('18_Coal_LeanTo')
for x in (-2.574,-.658):
    for j in range(4):box((x,-3.156,.085+j*.17),(.132,.648,.166),'brick',tex=True)
for i in range(9):
    for j in range(4):
        x=-2.42+.2*i
        disc((x,-3.37,.081+.156*j),.107,.151,choice(['coal','coalD','soot']),10)
        if j==3 or (i%3==2 and j==2):
            zz=.157+.156*j
            for t in range(7):
                boreAngle=t*tau/6
                disc((x+cos(boreAngle)*.053*(t<6),-3.37+sin(boreAngle)*.053*(t<6),zz),.0112,.0026,'black',8)
            ring((x,-3.37,zz-.003),.100,.004,'char',Z,15,5)
for i in range(2):
    sheet(lambda u,t:(-2.671+2.109*u,-3.69+t*.902,.705+wave(-2.671+u*2.109)+t*.18-.04*i),72,1,'darkRoof',i==1,True)
sheet(lambda u,t:(-2.671+2.109*u,-3.69,.665+wave(-2.671+u*2.109)+.04*t),72,1,'darkRoof')
col('Coal',(-1.616,-3.202,.423),(2.073,.759,.846))
group('19_Outdoor_Rail')
box((-.637,-2.871,2.284),(1.374,.096,.119),'oak',b=.007)
for i in range(4):
    x=-1.154+i*.319
    tube([(x,-2.854,2.284),(x,-2.931,2.248),(x,-2.984,2.152),(x,-3.016,2.176)],.011,'iron')
    bolt((x,-2.921,2.284),-Y,.019)
for i in range(4):ring((-1.154,-2.989+i*.022,1.983),.264+i*.012,.012,'cable',Y,23)
tube([(-1.28,-2.961,1.71),(-1.089,-2.964,1.601),(-1.05,-2.994,1.533)],.013,'yellow')
def spanner(p,u,v,length,material='steel',r=.037):
    t=V(p);end=t-V(v)*length;n=V(u).cross(v).normalized()
    bar(t-V(v)*r,end+V(v)*r,r*.66,r*.274,material)
    ring(t,r,r*.258,material,n,12,5)
    tube(arc(end,u,v,r*1.29,-.904,4.02,12),r*.342,material,5)
spanner((-.538,-2.986,2.15),X,Z,.559,'silver',.056)
for dx in (0,.069):
    box((-.307+dx,-2.99,2.027),(.108,.072,.179),'linen',(0,-.13,0),.027)
    for i in range(4):
        x=-.341+i*.027+dx
        rod((x,-3,2.),(x+.011,-3.003,1.866+abs(i-1)*.013),.013,'linen',6,.0095)
    ball((-.26+dx,-3.009,1.998),(.031,.033,.066),'linen',7,4,(0,-.51,0))
group('20_Laundry')
box((-4.684,-3.752,1.303),(.124,.139,2.606),'board',b=.009,tex=True)
col('Post',(-4.684,-3.752,1.30),(.155,.157,2.60))
box((-2.263,-2.91,2.591),(.086,.266,.103),'oak')
def line(t):return V((-4.684,-3.752,2.505)).lerp(V((-2.263,-2.91,2.592)),t)-Z*(sin(pi*t)*.22)
tube([line(i/26)for i in range(27)],.009,'cord',6)
# Keep the legacy seed cascade for unchanged items modelled later.
for _i in range(6):rng(-.241,.241)
def garment(at,scale=1,model='cloth'):
    c=V(at);v=.35
    T=Euler((0,0,v)).to_matrix()
    def f(x,y,z):return c+T@V((x*scale,y*scale,z*scale))
    tube([f(0,0,0),f(.022,0,.04),f(.037,0,.023),f(0,0,-.06),f(-.213,0,-.156),f(.208,0,-.155),f(0,0,-.061)],.011,'tinD')
    def garmentmesh(u,t):
        r=.184+.054*t+.011*sin(7*t)
        return f((u-.5)*r*2,-.041+.019*sin(u*tau*3+t*1.712),-.593+t*.459+.013*sin(7*u-3*t))
    sheet(garmentmesh,14,8,model,False,True)
    sheet(lambda u,t:garmentmesh(u,t)+Y*.067,14,8,model,True,True)
    for d in (-1,1):
        rod(f(.17*d,0,-.169),f(.284*d,.005,-.548),.08,model,9,.054)
        rod(f(.279*d,.005,-.52),f(.291*d,.005,-.565),.059,'belt',8,.047)
        box(f(.105*d,-.058,-.315),(.126*scale,.022,.129*scale),model,(0,.03,v),.009)
        box(f(.105*d,-.076,-.25),(.13*scale,.025,.042*scale),'jacket',(0,.03,v),.005)
        panel([f(.09*d,-.085,-.103),f(.15*d,-.111,-.22),f(.012*d,-.106,-.189)],'jacket',None)
    tube([f(.014,-.063,-.142),f(.018,-.074,-.331),f(.015,-.059,-.564)],.008,'belt')
    return f

# The coverall and scarf share the same old line and their two original supports.
# Scaled cloth lofts are built from open sewn edges, not capped tubes or blocks.
def clothSkin(fn,n,m,k,inward=False,uvbox=(0,0,1,1)):
    # Exactly one ring of normals near the cut seam (avoid duplicated hard normals).
    ps=[fn(j/n,i/m) for i in range(m+1) for j in range(n)]
    ix=lambda r,t:r*n+t%n
    fs=[];uvs=[]
    a,b,w,h=uvbox
    for v in range(m):
        for u in range(n):
            face=[ix(v,u),ix(v,u+1),ix(v+1,u+1),ix(v+1,u)]
            uv0=[(a+w*u/n,b+h*v/m),(a+w*(u+1)/n,b+h*v/m),
                 (a+w*(u+1)/n,b+h*(v+1)/m),(a+w*u/n,b+h*(v+1)/m)]
            if not inward:face=face[::-1];uv0=uv0[::-1]
            fs.append(face);uvs.append(uv0)
    emit(ps,fs,k,lambda i,j:uvs[i],True)
def cMix(knots,t):
    for (x,a),(y,b) in zip(knots,knots[1:]):
        if x<=t<=y:
            k=(t-x)/(y-x);k=k*k*(3-2*k)
            return a+(b-a)*k
    return knots[-1][1]
def clothSign(a,p):
    return math.copysign(abs(a)**p,a)

# In V10 the shape field is whole-garment (not a patch on the sleeve). It keeps
# the pinned hanger/rail, then lets the empty chest, back and loose limbs collapse.
def gravityFit(point,center,M,mode):
    x,y,z=M.transposed()@(point-center)
    D=max(0.,-z);v=min(1.,D/1.38)
    def ease(a,b,t):
        s=max(0.,min(1.,(t-a)/(b-a)));return s*s*(3-2*s)
    off=ease(.119,.425,D)
    F=sin(v*pi*.82)**1.14
    # Splayed limbs are squeezed toward the load line, without losing true
    # thickness or doubling up selected face colours along the shoulder seam.
    reach=ease(.133,.346,abs(x))
    side=math.copysign(1.,x)
    x1=x*(1.-off*.054+.008*sin(D*9.1)*F)-side*off*.048*reach
    x1+=off*(.025*sin(3.8*v+.6)-.011*sin(8.1*v))+.014*v*v
    x1+=.0103*ease(.81,1.29,D)*sin(x*9.6+.6)*sin(D*6.19)
    # Broad compression ridge is guided by the pinned shoulder/crotch, is shared
    # by front/back and all sewn accessories, and never artificially inflates them.
    grain1=sin((x+.012*cos(D*8.4))*29.+.78*sin(D*4.32)+.2*D)
    grain2=sin(x*46.+D*5.82+.4*sin(6.0*D))
    innerRelax=.30+.14*reach+.10*math.exp(-((D-.164)/.114)**2)
    innerRelax+=.03*sin(x*13.+D*2.97)*F
    V0=ease(.395,.91,D)
    nearKnee=math.exp(-((D-(.989 if x<0 else 1.115))/.132)**2)
    about=x-.026*math.sin(D*6.74)
    # There is no starched sleeve; a few longer bending creases run into the
    # front fly and down the uneven knee, not a stack of equal waves.
    slack=.012*math.sin(about*41.+D*9.2)*nearKnee*V0
    curve=off*(.0126*grain1+.0037*grain2)*F+slack
    flare=.018*V0*side*math.sin(D*8.2+x*11.0)
    bend=.021*off*sin(D*4.5)-.023*v*v+.014*v*x*3.15
    y1=y*(1.+(innerRelax-1)*ease(.107,.295,D))+bend+curve+flare
    # The long side falls into a genuine anisotropic diagonal: no perfect
    # horizontal shoulder line or straight belt front to back.
    z1=z-.033*off*x*3.95+v*.012*sin(x*14.5+.6)+.006*F*cos(D*10.1+x*19.4)
    if mode=='clips':
        # Comparison only. Narrow upper folds are pulled around two pegs on
        # the same line; the cloth is not stretched back onto an invisible torso.
        neckDrop=.044*math.exp(-(x/.109)**2)*(1-off)
        z1+=.156 + .012*x*3.37-neckDrop
        x1*=.977-.048*off
        y1*=.78
        y1-=.011*off*sin(D*3.7)
    if mode=='fold':
        mid=z+.472+x*.046
        # Fold the upper body and trouser portions to opposite sides of the
        # original line. This is a comparison only; no hanger in this variant.
        t=math.tanh(mid/.066)
        z1=.0105-(math.sqrt(mid*mid+.00108)-.032863)+x*.026
        y1=.077*t + y*(.091+.238*abs(t)**.78) + .010*t*sin(D*6.2+x*11.3)
        x1=x*(.895+.032*sin(D*4.3))-.030*ease(.025,.47,abs(mid))
    return center+M@V((x1,y1,z1))
def hangCoverall(position):
    c=V(position);M=Euler((.014,-.018,.312)).to_matrix()
    def f(x,y,z):return c+M@V((x,y,z))
    def nudge(p,x=0,y=0,z=0):return p+M@V((x,y,z))
    # The shallow worn wooden hanger bears the shoulder weight; the wire hook clips over the physical line.
    if cli.rest=="hanger":
        tube([f(x,y,z)for x,y,z in [(.001,-.013,-.070),(.001,-.023,-.007),(.008,-.022,.014),
              (.018,-.005,.024),(.018,.014,.014),(.008,.020,-.009),(.008,.019,-.043)]],.0049,'tinD',6)
        for d in (-1,1):
            bar(f(.008,.006,-.087),f(.168*d,.005,-.166+(.007 if d>0 else -.004)),.026,.014,'oak')
    fitStart=len(g['p'])
    Wt=[(0,.083),(.058,.107),(.142,.184),(.21,.205),(.32,.198),(.50,.176),(.64,.174),(.79,.181),(.94,.186),(1,.188)]
    Yt=[(0,.047),(.16,.067),(.32,.061),(.51,.063),(.69,.053),(.83,.055),(1,.071)]
    def bias(t):return -.011*sin(t*4.6)+.020*t
    def body(t,p):
        a=tau*(t%1.)+pi*.5;w=cMix(Wt,p);r=cMix(Yt,p)
        # A few low, continuous folds pull from hanger ends to cap and pinch into the worn waist.
        amp=sin(pi*p)**.7
        fold=(.011*sin(3*a-3.9*p)+.009*cos(5*a+6.5*p)+.0035*sin(8*a-18*p))*amp
        ease=.014*sin(a+1.6)*(1-p)**2 - .010*sin(a*2+2.3)*p
        collarDrop=.044*max(0.0,-sin(a))**7*(1-p)**7
        z=-.107-p*.610+ease-collarDrop
        x=bias(p)+(w+fold*.39)*cos(a)
        y=.005*p+(.017*sin(a*2+1.7)*p+.0045*p*p)+(r+fold)*clothSign(sin(a),.66)
        return f(x,y,z)

    # Shoulder sections come from the torso's own surface and share real welded edge
    # loops with the rotated bellows of each sleeve. No sleeve clips into a solid body.
    cols,rows=32,22
    armholes={-1:(3,8,5,11),1:(3,8,21,27)}
    def torVertex(row,col):return body((col%cols)/cols,row/rows)
    torV=[torVertex(row,col)for row in range(rows+1)for col in range(cols)]
    torF=[];torUV=[]
    idx=lambda r,j:r*cols+j%cols
    for row in range(rows):
        for col in range(cols):
            if any(r0<=row<r1 and j0<=col<j1 for r0,r1,j0,j1 in armholes.values()):continue
            torF.append((idx(row,col),idx(row+1,col),idx(row+1,col+1),idx(row,col+1)))
            torUV.append([(col/cols,row/rows),(col/cols,(row+1)/rows),((col+1)/cols,(row+1)/rows),((col+1)/cols,row/rows)])
    start=len(g['p'])
    emit(torV,torF,'coverallDyed',lambda i,_:torUV[i],True)
    seamWeld=list(range(start,len(g['p'])))
    def sewnEdge(sign):
        r0,r1,j0,j1=armholes[sign]
        rc=[(r0,j) for j in range(j0,j1)]+[(row,j1) for row in range(r0,r1)]
        rc +=[(r1,j) for j in range(j1,j0,-1)]+[(row,j0) for row in range(r1,r0,-1)]
        return [torVertex(row,j) for row,j in rc]
    hollow_checks=[]
    def sewSleeve(d):
        ring=sewnEdge(d);n=len(ring)
        inv=M.transposed();around=[inv@(v-c) for v in ring]
        pinCenter=sum(around,V((0,0,0)))/n
        # One arm creases inward at the elbow. The other hangs subtly farther forward and longer.
        guide=(
            [pinCenter,V((-.263,-.022,-.330)),V((-.275,-.039,-.467)),
             V((-.267,-.028,-.606)),V((-.269,-.019,-.697))]
            if d<0 else
            [pinCenter,V((.231,.026,-.340)),V((.264,.010,-.480)),
             V((.263,-.011,-.584)),V((.279,-.021,-.664))]
        )
        stamps=(0,.228,.508,.788,1.)
        def location(t):
            for i in range(len(stamps)-1):
                k1,k2=stamps[i],stamps[i+1]
                if not k1<=t<=k2:continue
                a,b=guide[i],guide[i+1];span=k2-k1
                k=(t-k1)/span
                m0=(b-guide[max(0,i-1)])/(k2-stamps[max(0,i-1)])
                m1=(guide[min(i+2,4)]-a)/(stamps[min(i+2,4)]-k1)
                return a*(2*k*k*k-3*k*k+1)+m0*span*(k*k*k-2*k*k+k)+b*(-2*k*k*k+3*k*k)+m1*span*(k*k*k-k*k)
            return guide[-1]
        def frame(t):
            center=location(t)
            tangent=(location(min(1,t+.006))-location(max(0,t-.006))).normalized()
            A=(Y-tangent*tangent.dot(Y)).normalized()
            B=tangent.cross(A).normalized()
            return center,A,B,tangent
        startCenter,A0,B0,_=frame(0)
        angles=[atan2((p-pinCenter).dot(B0),(p-pinCenter).dot(A0))for p in around]
        for j in range(1,n):
            while angles[j]-angles[j-1]>pi:angles[j]-=tau
            while angles[j]-angles[j-1]<-pi:angles[j]+=tau
        direction=1 if angles[-1]-angles[0]>0 else -1
        phases=[angles[0]+direction*tau*j/n+
            max(-.24,min(.24,angles[j]-(angles[0]+direction*tau*j/n)))*.59 for j in range(n)]
        def local(t,j,inner=0):
            if t<.000001 and inner==0:return around[j]
            center,A,B,T=frame(t)
            a=phases[j]+(.094 if d<0 else -.128)*sin(t*pi*.8)
            # Heavy cotton transitions from a round upper arm to a soft, flattened cuff;
            # compression is concentrated near the elbow and oriented around the inward bend.
            e=math.exp(-((t-(.53 if d<0 else .61))/.128)**2)
            bearing=.87+.35*d
            foldPhase=sin(14.7*t-a*1.38+.31*d)
            inward=max(0,cos(a-bearing))**2.1
            sat=sin(pi*t)**.65
            fold=.0051*sin(3*a+9.2*t)*sat+.0033*cos(5*a-6.8*t)*sat
            fold+=e*(.0085*foldPhase*inward-.009*inward+.005*cos(a*3.0+t*21.7))
            r=(.068-.022*t+fold)*.94
            q=(.074-.030*t+fold*.83)*(1-.138*t)
            dy=(r-max(0,inner))*clothSign(cos(a),.84)
            dz=(q-max(0,inner))*clothSign(sin(a),.75)
            cloth=center+A*dy+B*dz+T*(t*t*.010*sin(a*1.87+d*.59)+.004*sin(a*3+8*t)*e)
            if t<.288:
                u=t/.288;mix=u*u*(3-2*u)
                seed=around[j]+(center-startCenter)*(.78+.22*u)
                if inner>0:
                    dp=around[j]-pinCenter
                    seed-= (dp - T*dp.dot(T)).normalized()*inner
                return seed.lerp(cloth,mix)
            return cloth
        q=(0,.042,.091,.148,.218,.295,.373,.450,.520,.595,.661,.738,.809,.877,.930,.967,1)
        os=[c+M@local(t,j)for t in q for j in range(n)]
        fs=[];tuv=[]
        i=lambda j,k:j*n+k%n
        for a in range(len(q)-1):
            for j in range(n):
                fs.append((i(a,j+1),i(a,j),i(a+1,j),i(a+1,j+1)))
                tuv.append([((j+1)/n,.28+.69*q[a]),(j/n,.28+.69*q[a]),
                            (j/n,.28+.69*q[a+1]),((j+1)/n,.28+.69*q[a+1])])
        start=len(g['p'])
        emit(os,fs,'coverallDyed',lambda i,_:tuv[i],True)
        seamWeld.extend(range(start,start+n))
        # Cuff rolls into a real lined tube. The last ring hugs the armhole interior but
        # there is no disk plugging the opening or occupying the sleeve volume.

        layers=[(1,0,0), (1,.048,.0018)]
        layers+= [(t,.085+.078*(1-t)**.84,0) for t in reversed(q[1:]) if t >= .373]
        ins=[]
        for t,depth,offset in layers:
            # Keep the inner sheet strictly within the same outer loft, using the
            # identical loft stations instead of letting an inner straight segment
            # shortcut through the curved elbow. The cuff opening remains unfilled.
            shell=[local(t,j) for j in range(n)]
            center=sum(shell,V((0,0,0)))/n
            tang=frame(t)[3]
            ins.extend([c+M@(v.lerp(center,depth)+tang*offset) for v in shell])
        cuff_c=sum((local(1,j)for j in range(n)),V((0,0,0)))/n
        hollow_checks.append((c+M@cuff_c,M@frame(1)[3]))
        start=len(g['p']);nv=len(ins)
        f_outer=[];f_inside=[]
        for r in range(len(layers)-1):
            for j in range(n):
                ff=(i(r,j+1),i(r,j),i(r+1,j),i(r+1,j+1))
                (f_outer if r<2 else f_inside).append(ff)
        emit(ins,f_outer,'coverallBinding',None,True)
        emit(ins,f_inside,'coverallLining',None,True)
        seamWeld.extend(range(start,start+nv))
        seamWeld.extend(range(start+nv,start+2*nv))
        seamWeld.extend(range(start-len(os)+(len(q)-1)*n,start-len(os)+len(q)*n))
        # Narrow cloth top-stitch only along the sewn cuff, not shiny trim.
        tube([c+M@local(.963,j%n,-.0007) for j in range(n+1)],
             .00084,'coverallThread',4)
    sewSleeve(-1)
    sewSleeve(1)
    # The collar folds into an actual separate dark-lined neck opening.
    clothSkin(lambda u,v:nudge(body(u,.11*v),-.009*cos(tau*u+pi*.5),
                 -.007*sin(tau*u+pi*.5),-.002-.046*v),24,3,'coverallLining',True)
    tube([body(j/32,0)for j in range(33)],.0022,'coverallBinding',5)
    def front(x,t,offset=0):
        a=tau-math.acos(max(-.985,min(.985,(x-bias(t))/cMix(Wt,t))))
        return nudge(body((a-pi*.5)/tau,t),0,-offset,0)
    # Collared construction; two collar lengths, turned fabric opening and turned-over matte faces.
    for d in (-1,1):
        def point(u,v,d=d):
            x=d*(.020+u*(.064+.032*v))+.004*v
            v0=.046+.077*v+(.067 if d<0 else .053)*sin(u*pi*.63)*v
            return nudge(front(x,v0,.005+.006*sin(pi*u)*v),0,-.002*sin(pi*v),.006*(1-v)-.003*v*v)
        sheet(point,8,6,'coverallFold',d>0,True)
        tube([point(j/15,1)for j in range(16)],.0019,'coverallBinding',5)
    # Subdued chest zipper tape, not a row of shiny buttons. Tiny pull with believable travel.
    def zipline(t):return .010+.009*sin(1.6+3.8*t)
    sheet(lambda u,v:front(zipline(v*.86)+(u-.5)*.016,.139+.852*v,.0137),3,18,'coverallFold',True,True)
    tube([front(zipline(t),.139+.852*t,.0157)for t in (i/32 for i in range(33))],.0014,'coverallBinding',5)
    for t in (.17,.19,.22,.25,.28,.31):
        vv=front(zipline(t),.139+.852*t,.0157)
        rod(vv+M@X*.0017,vv-M@X*.0017,.00080,'coverallButton',5)
    pz=front(zipline(.045),.178,.0173)
    box(pz,(.007,.0045,.012),'coverallButton',M,.0012)
    tube([nudge(pz,-.0035,0,-.006),nudge(pz,-.002,-.003,.007),nudge(pz,.003,-.004,.007),
          nudge(pz,.004,0,-.007)],.0012,'coverallButton',5)
    # Fitted chest patch pockets, stitched reinforcement corners, and flexible flaps.
    for d in (-1,1):
        xp=.106*d;ht=.105 if d<0 else .088
        def pck(u,v,flap=False):
            b=2*u-1
            if flap:
                t=.356+(.066+.017*cos(b*pi*.46))*v+ht*.29
                off=.0081+.0078*sin(pi*u)*sin(v*pi*.79)
                return front(xp+b*.051,t,off)
            t=.380+v*ht*1.55+ht*.04
            return front(xp+b*(.047-.006*v**9),t,.005+.007*sin(pi*u)*sin(pi*v))
        sheet(pck,8,7,'coverallDyed',True,True)
        sheet(lambda u,v:pck(u,v,True),8,4,'coverallPatched',True,True)
        tube([pck(j/12,1,True)for j in range(13)],.00125,'coverallBinding',4)
        for u in (.067,.934):
            tube([nudge(pck(u,v),0,-.0018,0) for v in (j/16 for j in range(4,15))],
                  .00100,'coverallThread',4)
        btn=pck(.48,.765,True)
        rod(nudge(btn,0,-.0039,0),nudge(btn,0,-.0013,0),.0042,'coverallButton',7)
    # Elastic gathers are cloth arcs and shared surface shading, not a hard dark belt.
    for lineV in (.760,.797):
        tube([nudge(body(i/44,lineV),.0011*cos(tau*i/44+pi*.5),.0011*sin(tau*i/44+pi*.5),0)
              for i in range(45)],.0011,'coverallThread',5)

    def joinedCuff(fn):
        n=32
        # The trouser hem shares its 32 outer points with the fold. Give the
        # return exactly the same sampling as the cloth outside it, preventing
        # the straight edge of a low-poly inside band from cutting through curves.
        rs=[(1.,0.,0.),(1.,.048,-.0015),(1.,.092,0.),(.95,.124,0),(.90,.126,0),(.85,.132,0)]
        inner=[]
        for t,shrink,zDrop in rs:
            pts=[fn((j/n+.25)%1,t) for j in range(n)]
            centre=sum(pts,V((0,0,0)))/n
            inner.extend([v.lerp(centre,shrink)+M@V((0,0,zDrop)) for v in pts])
        idx=lambda s,j:s*n+j%n
        lip=[];tubeFaces=[]
        for r in range(len(rs)-1):
            for j in range(n):
                face=(idx(r,j+1),idx(r,j),idx(r+1,j),idx(r+1,j+1))
                (lip if r<2 else tubeFaces).append(face)
        a=len(g['p'])
        emit(inner,lip,'coverallBinding',None,True)
        emit(inner,tubeFaces,'coverallLining',None,True)
        seamWeld.extend(range(a,len(g['p'])))
        tube([fn(j/25,.95)for j in range(26)],.00088,'coverallThread',4)
    for d in (-1,1):
        # Trousers hang almost vertically. One slightly collapsed knee and offset hem break symmetry.
        bendX=.014 if d>0 else -.017
        def leg(t,v,d=d,bendX=bendX):
            theta=tau*t
            cx=d*(.093+.017*v)+.024*sin(pi*v*.88)+bendX*v*v
            cy=.014-.022*v+.028*d*v*v+.017*sin(pi*v*1.47)
            z=-.704-(.640+(.018 if d<0 else -.010))*v
            ax=(.099-.033*v)*(.93+.051*sin(theta*2+v*5.6))
            ay=(.061-.026*v)*(.94+.082*cos(theta*3-v*4.94))
            knee=math.exp(-((v-(.46 if d<0 else .60))/.184)**2)
            fold=(.009*cos(theta*3+6.6*v)+.0036*sin(theta*6-v*6.51))*(.45+.55*knee)
            ax+=fold*.50;ay+=fold
            decompress=max(0.,-d*cos(theta))*.021*(1.-math.exp(-v*8.1))*math.exp(-((v-.195)/.30)**2)
            drape=f(cx+ax*clothSign(cos(theta),.83)+d*decompress,cy+ay*clothSign(sin(theta),.62),
                     z+.013*sin(theta+.3)*v*v+.017*cos(theta)*v*v*d+.005*knee*sin(theta*3))
            if v>=.28:return drape
            # Share the waist's left/right half-ring exactly. From there each remains
            # continuous into its thigh; the two inner half-rings meet at the crotch.
            u=(theta-pi*.5)/tau
            if d*cos(theta)>=0.0:joining=body(u,1.)
            else:
                aft=body(0,1.);fore=body(.5,1.);y01=(sin(theta)+1)*.5
                joining=fore.lerp(aft,y01)+ M@V((0,0,-.112*abs(cos(theta))**1.3))
            t=v/.28;k=t*t*(3-2*t)
            return nudge(joining.lerp(drape,k),0,0,-.172*t*(1-k))
        legseam=len(g['p'])
        clothSkin(lambda t,v:leg((t+.25)%1,v),32,20,'coverallDyed',False,(0,1,1,-.914))
        seamWeld.extend(range(legseam,legseam+32))
        seamWeld.extend(range(legseam+20*32,legseam+21*32))
        joinedCuff(leg)
        # Raised inseam, worn lower hem, and a single side-opening cargo pocket, all low contrast.
        a=.512 if d>0 else .016
        tube([nudge(leg(a+.008*sin(2*i/26),i/26),d*.0008,0,0)for i in range(2,26)],.00103,'coverallBinding',4)
        sector=.885 if d>0 else .615
        sheet(lambda u,v:nudge(leg(sector+(u-.5)*.17,.146+.181*v),.004*d*sin(pi*u),-.005*sin(pi*u),0),
              8,5,'coverallDyed',True,True)
        sheet(lambda u,v:nudge(leg(sector+(u-.5)*.181,.153+.045*v),.005*d*sin(pi*u),-.006*sin(pi*u),0),
              8,3,'coverallPatched',True,True)
        # Restrained wear at the lower left knee: only a tone-matched seam relief follows the fold.
        if d<0:
            for v in (.542,.572):
                tube([nudge(leg(.734+(i/14-.5)*.064+.008*sin(pi*i/14),v+.009*sin(i*.24)),0,-.0008,0)
                      for i in range(15)],.00094,'coverallThread',4)

    g['laundry_weld']=seamWeld
    def fitted(p):return gravityFit(p,c,M,cli.rest)
    loops=[sewnEdge(-1),sewnEdge(1),[torVertex(rows,i) for i in range(cols)]]
    g['laundry_checks']=([[fitted(p)for p in st] for st in loops],
        [(fitted(p),(fitted(p+t*.028)-fitted(p)).normalized()) for p,t in hollow_checks])
    for i in range(fitStart,len(g['p'])):
        g['p'][i]=fitted(g['p'][i]+g['origin'])-g['origin']
    # Measure chest/back together on unchanged exactly comparable rows.
    inverse=M.transposed()
    for r in (.35,.54,.76):
        l=[v for v in [torVertex(rows,i) for i in range(cols)]] if r> .99 else [body(i/cols,r) for i in range(cols)]
        base=[inverse@(v-c) for v in l];done=[inverse@(fitted(v)-c) for v in l]
        delta=lambda x:max(p.y for p in x)-min(p.y for p in x)
        print('DRAPE_DEPTH',cli.rest,r,round(delta(base),6),round(delta(done),6),flush=True)


def pin(t,rot,touches=False):
    p=line(t)
    T=Euler((.22+rot,.09,.321)).to_matrix()
    def rr(x,y,z):return p+T@V((x,y,z))
    for j in (-1,1):
        bar(rr(.004,.014*j,.064),rr(0,.012*j,-.009),.017,.015,'pine')
        box(rr(0,.0127*j,-.007),(.019,.016 if touches else .015,.023),'sand',T,.0031)
    ring(rr(0,0,.037),.0105,.0024,'iron',T@X,11,5)
    rod(rr(-.012,0,.034),rr(.012,0,.034),.0034,'tinD',7)
hangCoverall(line(.391))
if cli.rest=='fold':
    pin(.352,-.025,True);pin(.444,.078,True)
elif cli.rest=='clips':
    pin(.356,-.057,True);pin(.438,.046,True)
for t,a,touches in [(.158,-.06,False),(.292,.028,False),(.666,.035,True),(.762,-.033,True),(.878,-.12,False)]:
    pin(t,a,touches)

# The burgundy scarf is a continuous softer weave crossing the same old line.
# Tube skin is deliberately not used here; rolled edges, two thin faces and fringe define the material.

def scarfBody(u,v,side=0):
    squeeze=sum(math.exp(-((u-q)/.079)**2)for q in (.147,.861))
    b=(u-.5)*2
    p=line(.644+u*.137)
    # The two clips pinch the fold onto the actual line. Creases run downward
    # from those anchors into the two pendulous tips instead of repeating even waves.
    contour=.010*sin(1.65*tau*u+.36)+.0075*cos(3.14*tau*u-.4)+.0047*cos(5.4*tau*u+v*2.83)
    pinch=(.024*math.exp(-((u-.22)/.128)**2)-.014*math.exp(-((u-.53)/.128)**2)+
            .015*math.exp(-((u-.80)/.15)**2))
    if v<.44:
        t=1-v/.44
        y=.013+(.017+contour*.73+.53*pinch)*t+.013*t*t
        z=.010-(.735+.031*sin(tau*.7*u+.4))*t+(.024*sin(4.3*u-3.2*t)+.018*b)*t*t
        x=.018*t+.020*sin(4.2*u+t*.9)*t
    elif v<=.57:
        t=(v-.44)/.13
        y=.013*cos(pi*t);z=.011+.010*(1-.57*squeeze)*sin(pi*t)
        x=.0021*sin(4*u)*sin(pi*t)
    else:
        t=(v-.57)/.43
        y=-.013-(.021+contour+pinch)*t-.023*t*t
        z=.010-(.909+.056*sin(4.65*u+.95))*t+(.037*sin(6.4*u-3.12*t)-.018*b)*t*t
        x=-.024*t+.038*sin(4.9*u+t*2.18)*t*t
    return p+V((x-.042*b*(abs(v-.5)*2)**1.64,y+(.00155*side)*(1.-squeeze*.34),z))
sheet(lambda u,v:scarfBody(u,v,-1),25,30,'scarfDyed',True,True)
sheet(lambda u,v:scarfBody(u,v,1),25,30,'scarfBacking',False,True)
for d in (0,1):
    tube([scarfBody(d,i/40) for i in range(41)],.0021,'scarfBinding',4)
    tube([scarfBody(i/30,.018+.962*d) for i in range(31)],.0019,'scarfBinding',5)
    for j in range(15):
        u=.019+.962*j/14
        p1=scarfBody(u,d);ll=.019+.018*sin(j*1.7+d)**2+.009*sin(j*2.419)**2
        t=.002+.004*cos(j*2.43)
        tube([p1,p1+V((t,-.003 if d else .003,-ll*.37)),
                  p1+V((t*1.92,-.0035 if d else .0035,-ll))],.00114,'scarfBinding',5)
group('21_East_ToolShed',(-7.2,0,0))
sc=V((-7.2,0,0));col('ToolShed',sc+Z*1.185,(2.32,2.92,2.37))
box(sc+Z*1.064,(2.32,2.92,2.335),'brick',tex=True)
box(sc+Z*.095,(2.36,2.952,.48),'baseCourse',tex=True)
for j in (-1,1):
    sheet(lambda u,v:(-8.583+u*2.766,j*1.667*v,2.626-.338*v+.032*cos(u*tau*16)),87,1,'darkRoof',j<0,True)
for side in (-1,1):
    panel([(-7.2+side*1.16,-1.46,2.232),(-7.2+side*1.16,1.46,2.232),(-7.2+side*1.16,0,2.609)],'brick',[(0,0),(.78,0),(.4,.19)])
for j in range(7):box((-8.081+j*.139,-1.481,1.054),(.136,.067,1.841),'board',(0,0,rng(-.011,.011)),.005,True)
for j in (.217,1.794):box((-7.68,-1.543,j),(.989,.057,.123),'oak')
bar((-8.102,-1.572,.227),(-7.227,-1.572,1.766),.071,.058,'pine')
disc((-7.317,-1.593,.948),.029,.064,'silver',axis=Y)
box((-6.648,-1.486,1.484),(.81,.081,.912),'navy')
for i in (-1,0,1):
    box((-6.648+i*.385,-1.551,1.484),(.047,.057,.954),'iron')
    box((-6.648,-1.547,1.484+i*.446),(.825,.057,.047),'iron')
box((-6.648,-1.537,.979),(.934,.237,.109),'plinth',tex=True)
box((-7.672,-1.684,.085),(1.2,.561,.173),'plinth',tex=True)

group('22_Engine_Lathe')
col('Lathe',(-3.675,-.449,.97),(.961,2.15,1.49))
def wheel(c,r,axis=X):
    c=V(c);u,v=basis(axis)
    disc(c,r*.194,r*.55,'silver',10,axis=axis)
    ring(c,r,.013,'silver',axis,17,5)
    for j in range(3):rod(c,c+(u*cos(j*tau/3)+v*sin(j*tau/3))*r,.009,'tin',6)
    p=c+u*r*.94
    rod(p,p+axis*.058,.011,'steel',7);rod(p+axis*.045,p+axis*.101,.016,'iron',7)
for y in (-1.227,.343):
    box((-3.75,y,.298),(.76,.573,.121),'iron',b=.028)
    box((-3.733,y,.634),(.673,.519,.689),'machineWear',b=.048,tex=True)
    box((-3.391,y,.64),(.031,.415,.54),'olive',b=.008)
    box((-3.37,y-.047,.798),(.026,.13,.048),'iron')
    for j in range(3):box((-3.37,y,.437+j*.03),(.018,.23,.011),'forest')
box((-3.741,-.443,.995),(.824,2.155,.135),'iron',b=.023)
for x in (-3.941,-3.709,-3.488):box((x,-.46,1.111),(.073,2.099,.118),'steelTrack',b=.006,tex=True)
rod((-3.333,-1.394,1.118),(-3.333,.525,1.118),.034,'tin')
box((-3.742,-1.197,1.39),(.677,.523,.559),'machine',b=.045,tex=True)
box((-3.39,-1.217,1.407),(.038,.359,.23),'forest',b=.008)
for j in range(3):disc((-3.343,-1.351+j*.126,1.415),.041,.056,['red','olive','red'][j],10,axis=X)
for y,r,k in [(-.922,.17,'tinD'),(-.836,.147,'silver'),(-.758,.152,'iron'),(-.689,.033,'steel')]:
    disc((-3.755,y,1.414),r,.112,k,18,axis=Y)
for j in range(3):
    t=tau*j/3;box((-3.756+.078*cos(t),-.694,1.414+.078*sin(t)),(.097,.066,.038),'tin',(0,-t,0))
rod((-3.755,-.694,1.414),(-3.755,.265,1.414),.036,'alum')
box((-3.701,-.282,1.19),(.673,.32,.136),'olive',b=.015)
box((-3.643,-.28,1.307),(.285,.227,.1),'tinD',b=.01)
box((-3.666,-.281,1.396),(.202,.162,.104),'iron')
for i in (-1,1):
    for j in (-1,1):
        bolt((-3.666+.076*i,-.281+.063*j,1.448),Z,.021)
bar((-3.656,-.281,1.442),(-3.562,-.291,1.619),.022,.022,'steel')
ball((-3.562,-.291,1.619),.032,'red',8,4)
box((-3.76,.357,1.279),(.375,.257,.321),'machine',b=.027,tex=True)
disc((-3.756,.327,1.413),.101,.34,'olive',14,axis=Y)
wheel((-3.755,.535,1.414),.11,Y)
wheel((-3.294,-.211,1.033),.115,X)
wheel((-3.281,-.742,1.136),.068,X)
tube([(-3.933,-1.36,1.61),(-3.94,-1.36,1.794),(-3.923,-1.329,1.907),(-3.923,-1.013,1.911),(-3.871,-.972,1.813)],.014,'pipe')
disc((-3.852,-.971,1.799),.085,.079,'iron',13,.033)
# Worn contact marks on the apron, along the bed ways and around actual controls.
box((-3.367,-1.207,1.427),(.014,.367,.232),'machineWear',b=.011,tex=True)
for j in range(3):
    pt=(-3.332,-1.351+j*.126,1.415)
    ring(pt,.040,.0039,'steel',X,15,6)
    ring((-3.320,pt[1],1.415),.026,.0029,'heated',X,12,5)
for j in range(5):
    y=-1.31+j*.038
    rod((-3.323,y,1.509),(-3.322,y,1.517),.0025,'ivoryDust',7)
box((-3.377,-1.256,1.283),(.014,.191,.039),'steelTrack',b=.0048,tex=True)
for t in (-1,1):bolt((-3.367,-1.256+.081*t,1.284),X,.0081,'tinD')
box((-3.377,-.196,1.008),(.014,.239,.078),'machineWear',b=.009,tex=True)
for i in range(3):
    y=-.29+i*.091
    bolt((-3.359,y,1.030),X,.0092,'blackIron')
# Active chuck has teeth in the clamping jaws and a trace of actual worn steel contact.
for j in range(3):
    a=tau*j/3
    for k in range(4):
        y=-.679+.014*k
        p=V((-3.756+.110*cos(a),y,1.414+.110*sin(a)))
        bar(p-V((.019*sin(a),0,-.019*cos(a))),p+V((.019*sin(a),0,-.019*cos(a))),.0065,.008,'steelTrack')
# Set one temporarily unhooked wrench down where the hand reaches, not on the walking floor.
spanner((-3.446,.424,1.085),X,Y,.191,r=.032,material='steel')
# Quiet folded wiping cloth nested on the ledge beyond the cross slide, not over a control.
def wiping(u,v):
    return (-3.621+.119*u+.007*sin(v*pi),.465+.061*v,.1+1.075+
            .004*sin(u*5.2+v*3)+.006*v**5)
sheet(wiping,19,8,'canvasWorn',False,True)
sheet(lambda u,v:(-3.621+.119*u,v*.063+.465,1.171+.0035*v),16,6,'canvasWorn',True,True)
tube([wiping(i/23,.977)for i in range(24)],.0019,'ivoryDust',5)
# Low chip pan is seated on the lathe's existing bed and gives the swarf a destination.
box((-3.787,-.701,1.068),(.266,.366,.026),'steelTrack',b=.010,tex=True)
for side in (-1,1):
    rod((-3.787+side*.129,-.87,1.090),(-3.787+side*.129,-.532,1.090),.008,'heated',8)
for end in (-1,1):
    rod((-3.914,-.702+end*.178,1.090),(-3.657,-.702+end*.178,1.090),.008,'heated',8)
# An oiler sits on the far base within the actual machine silhouette. Its spout
# points toward the spindle rather than across the doorway.
o=V((-3.972,.421,1.071))
disc(o+Z*.041,.044,.070,'matMet',14,.037)
disc(o+Z*.084,.023,.027,'iron',11)
tube([o+V((.01,-.012,.101)),o+V((.018,-.060,.126)),o+V((.020,-.095,.155)),o+V((.015,-.142,.162))],.0062,'brass',7)
tube([o+V((.027,.017,.047)),o+V((.068,.027,.089)),o+V((.067,.035,.064)),o+V((.047,.030,.040))],.0051,'steel',7)
group('23_Swarf')
def curl(c,ra,phi,s):
    c=V(c)
    def coil(u,v):
        ang=phi+(tau*1.08+s*.18)*u
        r=ra*(.70+.45*u)
        return c+V((r*cos(ang),r*sin(ang),.003+u*.0087+(v-.5)*.0043))
    sheet(coil,10,1,'tinD' if s%3==0 else 'steel',s%2==1,True)
rw=random.Random(71341)
for i in range(41):
    # Reserve the original random draw count so adjacent authored details keep their shape.
    x=rng(-3.336,-2.64);y=rng(-1.517,.66);h=rng(.006,.02);choice(['steel','tin','silver'])
    if i<28:
        curl((-3.789+rw.uniform(-.111,.115),-.703+rw.uniform(-.141,.146),1.087),
             rw.uniform(.007,.020),rw.uniform(.1,6.0),i)
    elif i<38:
        t=rw.uniform(-.13,.12)
        curl((-3.761+t,-.767+rw.uniform(-.107,.093),1.169+.004*cos(i)),
             rw.uniform(.006,.013),rw.uniform(.1,6.0),i)
    else:
        curl((-3.25+rw.uniform(-.024,.030),-.66+rw.uniform(-.17,.368),F+.006),rw.uniform(.006,.014),rw.uniform(.1,6.0),i)
group('24_Drill_Press')
col('Drill',(-3.73,1.346,1.205),(.815,.849,1.96))
box((-3.74,1.345,.62),(.754,.814,.773),'tinD',b=.028)
box((-3.734,1.353,1.044),(.827,.863,.088),'board',b=.013,tex=True)
box((-3.76,1.345,1.147),(.588,.438,.113),'forest',b=.027)
rod((-3.929,1.346,1.186),(-3.929,1.346,2.05),.056,'tin')
disc((-3.615,1.344,1.417),.215,.056,'castIron')
for t in (-1,1):
    rod((-3.629,1.336+t*.078,1.445),(-3.459,1.336+t*.078,1.445),.0083,'steelTrack',7)
box((-3.672,1.394,1.463),(.104,.068,.027),'tinD',b=.006)
bolt((-3.672,1.394,1.482),Z,.008,'heated')
bar((-3.94,1.346,1.349),(-3.613,1.346,1.399),.087,.056,'tinD')
box((-3.774,1.352,1.932),(.581,.282,.21),'machine',b=.051,tex=True)
box((-3.754,1.352,2.091),(.763,.384,.151),'olive',b=.044)
for z,h,r,k in [(1.813,.153,.073,'forest'),(1.719,.103,.041,'iron'),(1.611,.127,.012,'silver')]:disc((-3.581,1.346,z),r,h,k,12)
disc((-3.631,1.166,1.91),.057,.089,'iron',axis=Y)
for i in range(3):
    t=tau*i/3+.369
    p=V((-3.631,1.096,1.91))+(.17*cos(t))*X+(.17*sin(t))*Z
    rod((-3.631,1.14,1.91),p,.012,'steel',7);ball(p,.022,'red',7,4)
group('25_Battery_Cabinet')
col('Battery',(-4.039,-2.062,.475),(.602,.486,.491))
box((-4.039,-2.062,.449),(.574,.437,.426),'forest',b=.025)
box((-4.039,-2.062,.653),(.583,.456,.083),'iron',b=.009)
for d in (-1,1):disc((-4.039,-2.062+d*.139,.71),.039,.064,'red' if d>0 else 'iron')
tube([(-4.039,-1.922,.729),(-4.165,-1.917,.834),(-4.452,-1.889,.822),(-4.539,-1.871,1.064),(-4.59,-1.812,1.242),(-4.86,-1.812,1.242)],.016,'black')
group('26_Pegboard')
box((-4.541,-.095,1.988),(.081,2.84,.998),'iron',b=.021)
for i in range(11):
    c=V((-4.475,-1.38+i*.169,2.342));r=.046-.00193*i;length=.526-i*.027
    spanner(c,Y,Z,length,r=r+.007,material='limeedge')
    if i!=5:spanner(c+X*.033,Y,Z,length,r=r,material='steel')
    else:
        # The corresponding wrench is on the lathe ledge, leaving its pale silhouette in use.
        p=V(c)-X*.024
        rod(p,p+X*.050,.010,'heated',7)
    rod(c-X*.03,c+X*.072,.012,'brass',6)
for i in range(4):
    c=V((-4.445,.516+i*.207,2.013))
    for d in (-1,1):
        rod(c,c+Z*.211+d*Y*.051,.019,'silver',7)
        tube([c,c-Z*.04+d*.058*Y,c-Z*.17+d*.048*Y],.023,'red',7)
    bolt(c,X,.022)
for j in range(2):
    box((-4.474,-.906+.68*j,1.654),(.03,.526,.047),'pine')
    box((-4.448,-1.146+.68*j,1.654),(.09,.112,.198),'tin')
group('27_Divider_Lockers')
col('Lockers',(-.418,.185,1.151),(.692,2.53,1.852))
for i in range(5):
    y=-.824+i*.506
    box((-.418,y,1.151),(.692,.504,1.852),'locker',b=.014,tex=True)
    box((-.064,y,1.175),(.044,.463,1.718),'locker',b=.012,tex=True)
    for j in range(3):box((-.036,y,1.876+j*.028),(.016,.206,.013),'iron')
    box((-.018,y-.146,1.126),(.067,.047,.146),'silver',b=.008)
    box((-.024,y+.053,1.646),(.023,.184,.071),'tinD')
    box((-.011,y+.053,1.646),(.005,.164,.06),'linen')
for j,k in enumerate(['matMet','olive','oak','red']):
    c=V((-.429,-.796+j*.61,2.199-rng(0,.028)))
    box(c,(.489,.492,.185),k,b=.014)
    box(c+Z*.08,(.499,.502,.046),'tin' if j==0 else k,b=.006)
    for d in (-1,1):box(c+V((d*.158,-.251,.046)),(.036,.02,.078),'brass')
    tube([c+V((.25,-.081,.064)),c+V((.283,-.081,.043)),c+V((.283,.085,.043)),c+V((.25,.085,.062))],.012,'tin')
for j in range(4):box((-.418,-1.081,.445+j*.037),(.343,.026,.024),'black')
group('28_Drawing_and_Mirror')
sheet(lambda u,v:(-.652+u*.49,-1.099-.022*(1-v)**4-.023*u**8-.019*(1-u)**6,1.254+v*.651+.013*u),11,10,'paper',False,True)
for i,(u,v)in enumerate([(-.625,1.877),(-.19,1.89),(-.62,1.294)]):disc((u,-1.129,v),.029,.036,['red','blue','brass'][i],10,axis=Y)
disc((-.016,-.741,1.512),.166,.032,'tinD',24,axis=X)
disc((.004,-.741,1.512),.153,.016,'silver',24,axis=X)
ring((.013,-.741,1.512),.153,.016,'brass',X,24)
tube([(-.03,-.825,1.647),(-.031,-.741,1.761),(-.039,-.656,1.647)],.009,'brass')
group('29_Bed_Steel_Frame')
col('Bed',(2.861,1.52,.664),(2.207,1.223,.874))
for s in (-1,1):
    x=2.861+s*1.082;h=.85 if s<0 else 1.125
    tube([(x,.935,F),(x,.935,h-.098),(x,.964,h-.03),(x,1.053,h),(x,1.984,h),(x,2.075,h-.028),(x,2.107,h-.089),(x,2.107,F)],.026,'iron',10)
    for j in range(9):rod((x,1.064+j*.116,.5),(x,1.064+j*.116,h),.013,'pipe',8)
    box((2.861,1.52+s*.579,.483),(2.172,.05,.093),'castIron',b=.01,tex=True)
    for q in (.935,2.107):
        disc((x,q,F+.018),.039,.024,'blackIron',12)
        if q<1.2:ball((x+.002,q-.017,h-.162),(.014,.015,.055),'tinD',7,4)
        bolt((x+.031*s,q+.041,.477),X*s,.011,'silver')
# Mattress has a separate welt and a plain underlayer, instead of a floating quilt against the iron frame.
box((2.861,1.52,.535),(2.11,1.143,.156),'bedLinen',b=.044,tex=True)
for dz in (.485,.573):
    px=[(1.846,.974),(3.877,.974),(3.909,1.012),(3.909,2.027),(3.877,2.068),(1.844,2.068),(1.814,2.027),(1.814,1.012),(1.846,.974)]
    tube([(x,y,dz)for x,y in px],.0048,'ivoryDust',5)
def signp(v,e):return math.copysign(abs(v)**e,v)
def pillow(u,v):
    a=2*tau-tau*u; ang=-pi*.5+pi*(.001+.998*v)
    base=.992*math.cos(ang)
    puff=.018*sin(u*tau*2+.5)*max(0,math.cos(ang))**3
    return (3.648+.258*base*signp(cos(a),.58)+.033*base*sin(a),
            1.521+.444*base*signp(sin(a),.51),
            .690+.096*sin(ang)+puff-.015*base*abs(sin(a))**2)
sheet(pillow,36,12,'bedLinen',True,True)
tube([V(pillow(i/72,.455))+Z*.002 for i in range(73)],.0048,'ivoryDust',6)
# Small off-white cushion compression where the cloth rests; no objects are placed in the walking route.

group('30_Peony_Quilt')
def qbell(x,mu,sig):return math.exp(-((x-mu)/sig)**2)
def quilt(u,v):
    # Tucked at the far edge, hanging lower on the near side; broad padded folds
    # gently sag rather than zig-zag polygonal noise.
    t=2*v-1.;ha=abs(t)
    breadth=.552+.105*ha**4
    xx=1.823+1.601*u+sin(7.63*v+u*.7)*.024+sin(19.12*v)*.008*ha
    yy=1.520+t*breadth+.02*sin(10.2*u)*ha
    roll=qbell(u,.785,.245)*(.055+.012*cos(8*v))+qbell(u,.264,.178)*(.029+.012*sin(7.2*v))
    billow=(.013*sin(16.5*u+3.6*v)+.011*sin(11.7*v+14*u))*max(0,1-ha**4)
    tuck=max(0,(ha-.76)/.24)**2.2*(.18 if t<0 else .113)
    drape=.021*sin(25*v+21*u)*ha**9
    z=.684+roll+billow-tuck+drape-.037*qbell(u,.06,.08)
    return V((xx,yy,z))
sheet(quilt,46,32,'peony',False,True)
def qLower(u,v):
    z=.028+.009*sin(pi*u)*sin(pi*v)
    return quilt(u,v)-Z*z
sheet(qLower,21,16,'quiltBack',True,True)
for j in (0,1):
    sheet(lambda s,t:qLower(j,s).lerp(quilt(j,s),t),32,1,'quiltHem',j==1,True)
    sheet(lambda s,t:qLower(s,j).lerp(quilt(s,j),t),46,1,'quiltHem',j!=1,True)
    tube([quilt(j,i/38)+V((.001,-.001,.0015)) for i in range(39)],.0048,'quiltHem',6)
    tube([quilt(i/48,j)+V((0,0,.001)) for i in range(49)],.005,'quiltHem',6)
    faceU=.009 if j==0 else .991
    faceV=.012 if j==0 else .988
    for k in range(19):
        u=(k+.17)/19;v=(k+.65)/19
        rod(quilt(faceU,u)+Z*.0014,quilt(faceU,u+.019)+Z*.0014,.00128,'quiltThread',5)
        rod(quilt(v,faceV)+Z*.0014,quilt(v+.017,faceV)+Z*.0014,.00128,'quiltThread',5)
# A small compression fold lines the upper foot blanket, without a second bed or new prop.
group('31_Winter_Print_and_PPE')
box((2.02,2.542,2.31),(1.462,.09,.093),'board',tex=True)
for i in range(4):
    tube([(1.453+i*.371,2.502,2.296),(1.454+i*.371,2.389,2.259),(1.455+i*.371,2.367,2.302)],.012,'iron')
garment((1.896,2.397,2.292),1.214,'cloth')
ball((2.551,2.39,2.117),(.162,.113,.22),'hat',13,7,(.214,0,.16))
ring((2.541,2.313,2.121),.162,.019,'sand',Y,16,5)
box((3.365,2.551,1.923),(.793,.041,.863),'oak')
panel([(3,2.527,1.52),(3.727,2.527,1.52),(3.727,2.527,2.33),(3,2.527,2.33)],'winter')
tube([(3.091,2.539,2.344),(3.363,2.577,2.523),(3.663,2.539,2.344)],.007,'cord')

group('32_Stove')
sc=V((3.854,-.27,0))
col('Stove',sc+Z*.77,(.822,.751,1.094))
front=V((-.853,-.522,0)).normalized();side=Z.cross(front);ahead=atan2(front.y,front.x)
def stove(x,y,z):return sc+front*y+side*x+Z*z
T=Euler((0,0,ahead)).to_matrix()
for i in range(4):
    t=tau*(i+.5)/4;u=X*cos(t)+Y*sin(t)
    rod(sc+u*.365+Z*(F+.014),sc+u*.249+Z*.445,.045,'castIron',9,.032)
    box(sc+u*.365+Z*(F+.012),(.058,.069,.023),'blackIron',(0,0,t),.006)
# Curved cast body, actual opening left in the front ring, no orange decal on the case.
rings=[(.383,.326),(.415,.356),(.462,.351),(.502,.332),(.568,.340),(.793,.343),(.890,.346),(.971,.347),(1.098,.348),(1.172,.35),(1.209,.379)]
ns=48
for k in range(len(rings)-1):
    z0,r0=rings[k];z1,r1=rings[k+1]
    for j in range(ns):
        a0=(j-ns//2)*tau/ns;a1=a0+tau/ns
        if k in (4,5,6) and abs((a0+a1)*.5)<.656:continue
        ps=[]
        for a,z,r in [(a0,z0,r0),(a1,z0,r0),(a1,z1,r1),(a0,z1,r1)]:ps.append(stove(sin(a)*r,cos(a)*r,z))
        panel(ps,'castIron',[(j/ns,z0/1.22),((j+1)/ns,z0/1.22),((j+1)/ns,z1/1.22),(j/ns,z1/1.22)],True)
for z,r in ((.423,.355),(.471,.353),(1.099,.353),(1.168,.358),(1.206,.381)):
    ring(sc+Z*z,r,.0185,'blackIron' if z<1 else 'castIron',Z,32,7)
disc(sc+Z*1.227,.411,.052,'castIron',35)
ring(sc+Z*1.246,.388,.0145,'iron',Z,34)
for q in (.26,.314):ring(sc+Z*1.259,q,.007,'iron',Z,33)
# Embossed door frame, slots backed by charcoal not a flat flood of orange.
def arch(width,base,crown,delta=.404):
    return [stove(-width,delta,base)]+[stove(width*cos(t),delta,crown+.057*sin(t)) for t in (pi-pi*i/16 for i in range(17))]+[stove(width,delta,base),stove(-width,delta,base)]
for hi,d0,rr,matname in [(.197,.397,.022,'heated'),(.222,.382,.031,'castIron')]:
    tube(arch(hi,.549,.882,d0),rr,matname,8)
for x in (-.199,.199):
    box(stove(x,.346,.711),(.094,.047,.313),'heated',T,.008)
    for z in (.598,.808):bolt(stove(x,.369,z),front,.011,'tinD')
# Behind view of the grate a deep soot surface and irregular ash/coal silhouette.
box(stove(0,.012,.753),(.029,.467,.445),'black',T,.005)
box(stove(0,.184,.575),(.296,.386,.034),'char',T,.008)
rs=random.Random(33425)
for j in range(12):
    x=rs.uniform(-.144,.144);y=rs.uniform(.17,.282);z=rs.uniform(.588,.645)
    ball(stove(x,y,z),(rs.uniform(.025,.065),rs.uniform(.034,.071),rs.uniform(.018,.04)),rs.choice(['coalD','soot','char','coalRed']),8,4,(0,0,rs.random()*7))
for rsatz in [(-.138,.279,.621,.029),(-.08,.304,.631,.038),(.006,.299,.619,.066),(.091,.295,.665,.026),(.161,.293,.624,.021),(-.036,.247,.688,.011),(.042,.262,.647,.018)]:
    x,y,z,wg=rsatz
    ball(stove(x,y,z),(wg,wg*.53,wg*.50),'fireD',8,4,(0,0,rs.random()*4))
    if z<.648:rod(stove(x-wg*.46,y+.009,z+.01),stove(x+wg*.54,y+.004,z+.024),.007,'flame',7)
for i in range(6):
    x=(i-2.5)*.062;z0=.559;z1=.913+(.02 if i in (2,3) else 0)
    box(stove(x,.396,(z0+z1)*.5),(.026,.017,z1-z0),'iron',T,.003,True)
for h in (.643,.778):
    box(stove(-.234,.359,h),(.035,.069,.071),'castIron',T,.006)
    tube([stove(-.238,.400,h+.012),stove(-.258,.416,h+.012),stove(-.265,.418,h-.038)],.012,'iron',7)
tube([stove(.220,.408,.741),stove(.253,.421,.760),stove(.315,.414,.762)],.0175,'castIron',8)
rod(stove(.266,.418,.765),stove(.322,.413,.767),.020,'blackIron',11)
# Small pressed star on the upper band, geometry simplified for player distance.
ring(stove(0,.354,1.053),.063,.008,'heated',front,15)
for i in range(5):
    q=tau*i/5+pi/2
    rod(stove(0,.361,1.053),stove(cos(q)*.054,.361,1.053+sin(q)*.054),.006,'iron',7)
group('33_Extended_Flue')
px=RH+1.28/3;pz=1.015+1.334*5/6
tube([(4.06,-.422,1.237),(4.06,-.422,1.959),(4.032,-.489,2.071),(3.991,-.619,pz),(px,-2.449,pz),(px,-2.818,pz),(px,-3.178,pz),(px,-3.281,pz+.036),(px,-3.342,pz+.123),(px,-3.352,3.792)],.089,'pipe',14)
for z in (2.398,2.679,3.084,3.616):disc((px,-3.352,z),.101,.027,'iron')
disc((px,-3.352,3.79),.128,.058,'iron')
disc((px,-3.352,3.859),.182,.095,'iron',12,.058)
disc((px,-2.779,pz),.126,.077,'tinD',16,axis=Y)
# Bolted pipe flange and two restrained shadow-coloured tarnish bands.
for i in range(2):
    ring((px,-3.353,2.735+.254*i),.092,.006,'heated',Z,20)
box((px,-2.800,pz),(.255,.037,.254),'castIron',b=.015,tex=True)
for q in [(i,j)for i in (-1,1)for j in (-1,1)]:bolt((px+q[0]*.094,-2.821,pz+q[1]*.089),-Y,.011,'tinD')
group('34_Kettle_and_Roasts')
pc=sc+V((-.104,.043,1.259))
disc(pc+Z*.09,.181,.182,'tin',20,.137);ring(pc+Z*.012,.174,.012,'iron',Z,17)
disc(pc+Z*.19,.139,.032,'silver');disc(pc+Z*.218,.038,.041,'iron')
tube(arc(pc+Z*.114,X,Z,.143,0,pi,14),.016,'iron',8)
rod(pc+V((-.127,.008,.076)),pc+V((-.308,.01,.21)),.069,'silver',11,.026)
box((3.309,.088,.257),(.412,.364,.045),'board',tex=True)
for j in range(3):
    ball((3.186+.114*j,.083,.335),(.056,.079,.051),'orange' if j!=1 else 'pine',8,4,(0,0,rng(-.5,.5)))
group('35_Table_and_Stool')
col('Table',(2.346,-.449,.569),(1.069,.715,.688))
box((2.346,-.449,.882),(1.069,.715,.073),'castIron',b=.014,tex=True)
Rwear=random.Random(591)
for i in range(26):
    x=2.346+Rwear.uniform(-.500,.485);y=-.449+Rwear.uniform(-.339,.314)
    w=Rwear.uniform(.009,.043)
    panel([(x,y,.919),(x+w,y-.009,.919),(x+w-.005,y-.011,.919)],Rwear.choice(['tin','silver','rust']),[(0,0),(1,0),(1,1)])
for x in (1.838,2.854):
    rod((x,-.792,.903),(x,-.108,.903),.007,'tinD',8)
rod((1.840,-.798,.9),(2.855,-.798,.9),.006,'tinD',8)
for dx in (-1,1):
    for dy in (-1,1):
        x=2.346+dx*.447;y=-.449+dy*.286
        rod((x+dx*.03,y+dy*.03,F),(x,y,.86),.027,'iron',8)
    box((2.346,-.449+dx*.286,.817),(.907,.036,.056),'tinD')
    box((2.346+dx*.447,-.449,.817),(.04,.574,.06),'tinD')
col('Stool',(2.302,-1.136,.415),(.399,.399,.38))
base=V((2.302,-1.136,.594))
# Pressed mild-steel seat: actual perforations.
def perforated_round(c,r,holes,depth):
    xy=[];pairs=[]
    def edge(x,y,ra,n):
        ix=len(xy)
        for i in range(n):
            a=tau*i/n
            xy.append(V((x+ra*cos(a),y+ra*sin(a))))
            pairs.append((ix+i,ix+(i+1)%n))
    edge(0,0,r,44)
    for x,y,ra in holes:edge(x,y,ra,10)
    vv,el,ff,*_=delaunay_2d_cdt(xy,pairs,[],1,1e-6)
    faces=[]
    for f in ff:
        m=sum((vv[i] for i in f),V((0.,0.)))/len(f)
        if any((m.x-x)**2+(m.y-y)**2<ra*ra*.98 for x,y,ra in holes):continue
        faces.append(f)
    def uvseat(i,f):return [(vv[j].x/(r*2)+.5,vv[j].y/(r*2)+.5) for j in f]
    emit([c+V((p.x,p.y,depth*.5))for p in vv],faces,'castIron',uvseat)
    emit([c+V((p.x,p.y,-depth*.5))for p in vv],[f[::-1] for f in faces],'blackIron')
    for x,y,ra,n in [(0,0,r,44)]+[(x,y,ra,10) for x,y,ra in holes]:
        p=c+V((x,y,0))
        sheet(lambda u,v:p+V((cos(tau*u)*ra,sin(tau*u)*ra,(v-.5)*depth)),n,1,'castIron',ra<r,True)
    ring(c-Z*depth*.5,r-.008,.008,'heated',Z,34,5)
    ring(c+Z*(depth*.5-.003),r-.002,.003,'tinD',Z,34,5)
holes=[(0,0,.008)]
for count,R,h in [(6,.052,.008),(11,.101,.0078)]:
    for j in range(count):
        holeAngle=tau*j/count+.09
        holes.append((R*cos(holeAngle),R*sin(holeAngle),h))
perforated_round(base,.194,holes,.026)
ring((2.302,-1.136,.363),.151,.016,'iron',Z,16,5)
for j in range(4):
    u=V((cos(j*tau/4),sin(j*tau/4),0));b=V((2.302,-1.136,0))
    rod(b+u*.167+Z*F,b+u*.109+Z*.581,.016,'iron',8)
    ring(b+u*.155+Z*.264,.019,.005,'heated',Z,9,5)
group('36_Thermos_and_Noodles')
# Slipped beneath the back of the radio: one folded discarded newspaper, not lore text.
sheet(lambda u,v:(2.487+.276*u-.042*v,-.711+.202*v-.031*u,.923+.0018*v+.0165*u**7+.008*v**6),16,10,'foldNews',False,True)
sheet(lambda u,v:(2.493+.264*u-.037*v,-.708+.199*v-.027*u,.921+.008*u**7),16,1,'ivoryDust',True)
pc=V((2.392,-.318,.921))
disc(pc+Z*.164,.092,.328,'olive');disc(pc+Z*.349,.096,.062,'silver',14,.068);disc(pc+Z*.394,.068,.059,'tinD')
tube([pc+V((.081,0,.286)),pc+V((.15,0,.28)),pc+V((.166,0,.235)),pc+V((.166,0,.125)),pc+V((.13,0,.115)),pc+V((.078,0,.115))],.013,'olive')
nc=V((2.085,-.581,.92))
disc(nc+Z*.046,.052,.092,'white',20,.123);ring(nc+Z*.091,.121,.007,'blue',Z,22,4)
disc(nc+Z*.093,.11,.004,'noodle')
for i in range(9):
    ring(nc+V((rng(-.018,.016),rng(-.019,.018),.097+i*.0018)),rng(.029,.069),.004,'sand' if i%2 else 'pine',Z,11,4)
for s in (-1,1):rod(nc+V((.023,.033,.106)),nc+V((.188,s*.022,.169)),.004,'brown',6,.006)
box((2.674,-.628,1.014),(.113,.068,.187),'iron',b=.012)
box((2.674,-.663,1.049),(.092,.006,.057),'mint')
for j in range(4):box((2.674,-.665,.955+.012*j),(.079,.005,.005),'tin')
rod((2.699,-.626,1.103),(2.705,-.611,1.225),.006,'tin',7)
# One chipped enamel cup on a folded cloth, beside its thermos and behind the
# bowl. All new silhouettes stay on the existing one-person table collider.
cc=V((2.729,-.293,.924))
clothz=lambda u,v:(2.618+.211*u+.013*sin(pi*v),-.414+.202*v-.006*u,.921+.005*sin(u*6.4)*sin(pi*v)**2+.012*u**7)
sheet(clothz,22,19,'canvasWorn',False,True)
for i in (0,1):
    tube([clothz(i,q/18) for q in range(19)],.00165,'ivoryDust',5)
def cupSkin(r0,z0,r1,z1,material,flip=False):
    sheet(lambda u,v:cc+V((cos(tau*u)*(r0+v*(r1-r0)),sin(tau*u)*(r0+v*(r1-r0)),
        z0+v*(z1-z0))),30,1,material,flip,True)
for q in [(.041,.009,.050,.035,'ivoryDust'),(.050,.035,.053,.089,'white'),(.053,.089,.052,.101,'white')]:cupSkin(*q)
cupSkin(.048,.099,.046,.021,'linen',True)
disc(cc+Z*.020,.046,.007,'brownD',24)
disc(cc+Z*.022,.043,.004,'linen',24)
ring(cc+Z*.1015,.0528,.0034,'blue',Z,29,6)
ring(cc+Z*.0131,.044,.0031,'blue',Z,26,6)
tube([cc+V((.050,.001,.079)),cc+V((.071,.001,.078)),cc+V((.079,.001,.069)),
      cc+V((.081,.001,.056)),cc+V((.069,.001,.042)),cc+V((.049,.001,.036))],.0062,'linen',7)
tube(arc(cc+Z*.102,X,Y,.0529,1.07,1.32,7),.0016,'tinD',5)
for v in (.211,.776):
    tube([V(clothz(i/14,v))+Z*.0017 for i in range(15)],.0011,'flannel',4)
for i,(x,y)in enumerate([(-2.57,-.136),(2.021,.174)]):
    group('37_Lathe_Pendant' if i==0 else '38_Room_Pendant')
    rod((x,y,2.547),(x,y,4.036),.012,'wire')
    disc((x,y,2.544),.078,.099,'pipe');disc((x,y,2.446),.243,.139,'iron',23,.077)
    disc((x,y,2.372),.221,.008,'bright',20);ball((x,y,2.361),(.066,.066,.071),'bright')
def bake(name,markers,prop):
    coll=bpy.data.collections.new(name);S.collection.children.link(coll);obs=[]
    for k,m in names.items():
        if k.startswith('T0')!=prop:continue
        mesh=bpy.data.meshes.new(k);mesh.from_pydata(m['p'],[],m['f']);mesh.update()
        if mesh.validate(verbose=True):raise RuntimeError('Degenerate mesh '+k)
        layer=mesh.uv_layers.new(name='Surface')
        assert len(layer.data)==len(m['uv']),(name,k,len(layer.data),len(m['uv']))
        layer.data.foreach_set('uv',[e for xy in m['uv'] for e in xy])
        for v in m['slots']:mesh.materials.append(MAT[v])
        for f,j,z in zip(mesh.polygons,m['ids'],m['smooth']):f.material_index=j;f.use_smooth=z
        if 'laundry_weld' in m:
            bm=bmesh.new();bm.from_mesh(mesh);bm.verts.ensure_lookup_table()
            initial=len(bm.verts); edges0=len(bm.edges)
            eligible=[bm.verts[i]for i in m['laundry_weld']]
            bmesh.ops.remove_doubles(bm,verts=eligible,dist=.000031)
            bm.normal_update()
            sharedCorners=sum(1 for v in bm.verts if len(v.link_edges)>4 and v.co.z>1.55 and v.co.z<2.16 and v.co.x < -2.87)
            welded=initial-len(bm.verts)
            assert welded >= 82,(welded,sharedCorners)  # per-edge manifold guard below

            arr=list(bm.verts);kd=KDTree(len(arr))
            for i,v in enumerate(arr):kd.insert(v.co,i)
            kd.balance()
            loops,openings=m['laundry_checks']
            edgesOK=0
            for lid,loop in enumerate(loops):
                vids=[kd.find(v-g['origin']) for v in loop]
                assert all(d < .000053 for position,i,d in vids),(k,'seam point')
                for n in range(len(vids)):
                    a,b=arr[vids[n][1]],arr[vids[(n+1)%len(vids)][1]]
                    edge=bm.edges.get((a,b))
                    assert edge and len(edge.link_faces)==2,(k,'open/not manifold sewing edge',lid,n, None if not edge else len(edge.link_faces), tuple(a.co),tuple(b.co), len(a.link_edges),len(b.link_edges))
                    edgesOK+=1
            bvh=BVHTree.FromBMesh(bm)
            for pos,tang in openings:
                hit=bvh.ray_cast(pos-g['origin']+tang*.014,-tang,.047)
                assert hit[0] is None,(k,'cuff throat not open',hit)
            print('LAUNDRY_CONTINUOUS_WELD',welded,sharedCorners,'seam edges',edgesOK,'clear cuff throats',len(openings),flush=True)
            bm.to_mesh(mesh); bm.free(); mesh.update()
            if mesh.validate(verbose=True):raise RuntimeError('Weld created invalid sewing topology')
        node=bpy.data.objects.new(k,mesh);coll.objects.link(node);node.location=m['origin'];obs.append(node)
        if k=='20_Laundry':bake_laundry_surfaces(node,cli.out,tiles,MAT)
    verts=[p+g['origin']for k,g in names.items()if k.startswith('T0')==prop for p in g['p']]
    limits=[(min(p[i]for p in verts),max(p[i]for p in verts)) for i in range(3)]
    data=dict(schema=1,key=name,limits=limits,source_axes='West/South/Up; metres',markers=list(markers),slots=[dict(node=o.name,materials=[m.name for m in o.data.materials]) for o in obs],components=len(obs),tris=sum(len(v.vertices)-2 for o in obs for v in o.data.polygons),boxes=[] if prop else boxes)
    if not prop:
        data.update(doorPivot=tuple(hinge),floor=F,northThreshold=(FD,-D,F),entryClearWidth=1.097,lamps=[
            dict(center=(-2.57,-.136,2.278),range=3.51,intensity=2.80,color=(.913,.946,1.),aim=(-.43,-.12,-1.),outer=126,inner=85,shadow=.52),
            dict(center=(2.021,.174,2.276),range=3.60,intensity=3.10,color=(1.,.838,.697),aim=(.164,.17,-1.),outer=149,inner=95,shadow=0),
            dict(center=(3.515,-.475,.646),range=1.69,intensity=.56,color=(1.,.495,.269),aim=(-.76,-.42,-.73),outer=105,inner=43,shadow=0)])
    print('MODEL',name,data['tris'],data['components'],len(data['boxes']),limits,flush=True)
    (cli.out/(name+'.json')).write_text(json.dumps(data,indent=2),encoding='utf8')
    for k,p in markers.items():
        o=bpy.data.objects.new(k,None);o.location=p;o.empty_display_type='PLAIN_AXES';o.empty_display_size=.13;coll.objects.link(o);obs.append(o)
    for o in bpy.context.selected_objects:o.select_set(False)
    for o in obs:o.select_set(True)
    bpy.context.view_layer.objects.active=obs[0]
    bpy.ops.export_scene.fbx(filepath=str(cli.out/(name+'.fbx')),use_selection=True,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,global_scale=1.,
        apply_scale_options='FBX_SCALE_UNITS',use_space_transform=True,bake_space_transform=True,object_types={'EMPTY','MESH'},
        use_mesh_modifiers=True,use_mesh_edges=False,use_tspace=False,bake_anim=False,path_mode='STRIP',embed_textures=False,add_leaf_bones=False)
    return obs
house=bake('WF_ZhangWorkshop',{'WF_Z_Origin':O,'WF_Z_East':-X,'WF_Z_North':-Y,'WF_Z_Up':Z,'WF_Z_Entry':(FD,-D,F)},False)
# Handcar is a separate non-operational display prop, never builds track.
group('T01_Frame')
box((0,0,.463),(1.815,1.363,.142),'cart',b=.034)
box((0,0,.561),(1.79,1.357,.063),'cartL',b=.025)
for x in (-1,1):
    for y in (-1,1):
        box((x*.919,y*.526,.481),(.076,.164,.065),'iron',b=.009)
        bolt((x*.812,y*.522,.595),Z,.016,'iron')
for y in (-1,1):
    for j in range(10):
        x=-.757+j*.169
        if j%3:box((x,.684*y,.471),(.044,.009,.026),'rust')
        else:bolt((x,.684*y,.458),y*Y,.017,'iron')
group('T02_Iron_Wheels')
for x in (-.523,.523):
    rod((x,-.798,.246),(x,.798,.246),.048,'iron',11)
    for d in (-1,1):
        c=V((x,.718*d,.246))
        disc(c,.237,.092,'iron',21,axis=Y)
        disc(c-.052*d*Y,.258,.024,'tinD',21,axis=Y)
        ring(c+Y*.033*d,.227,.018,'tin',Y,20,5)
        for i in range(6):
            q=c+d*.051*Y
            bar(q,q+.194*(X*cos(tau*i/6)+Z*sin(tau*i/6)),.031,.026,'tinD')
        disc(c+Y*d*.064,.058,.043,'iron',10,axis=Y);disc(c+Y*d*.099,.03,.037,'steel',8,axis=Y)
group('T03_Lever_and_Handles')
for d in [-1,1]:
    bar((d*.314,0,.616),(0,0,1.221),.067,.084,'cart')
    box((d*.292,0,.61),(.189,.159,.044),'cart',b=.013)
rod((0,-.116,1.237),(0,.116,1.237),.048,'iron',9)
bar((-.598,0,1.154),(.598,0,1.32),.052,.053,'cart')
for c in (V((-.598,0,1.154)),V((.598,0,1.32))):
    rod(c-Y*.31,c+Y*.31,.024,'cart')
    for d in (-1,1):rod(c+Y*d*.184,c+Y*d*.325,.029,'black')
tube([(-.787,-.491,.601),(-.787,-.491,.798),(-.787,-.428,.85),(-.787,.43,.85),(-.787,.491,.798),(-.787,.491,.601)],.021,'cartL')
group('T04_Railway_Toolbox')
box((.551,-.264,.711),(.483,.44,.248),'tinD',b=.019)
box((.551,-.264,.821),(.487,.447,.081),'tin',b=.011)
for x in [.378,.724]:
    box((x,-.496,.789),(.043,.022,.1),'iron',b=.007);bolt((x,-.511,.763),-Y,.012,'silver')
tube([(.472,-.254,.865),(.472,-.254,.912),(.633,-.254,.912),(.633,-.254,.865)],.013,'steel')
cart=bake('WF_ZhangHandcar',{'ZC_Center':O,'ZC_East':-X,'ZC_North':-Y,'ZC_Up':Z},True)
for o in cart:o.hide_render=True;o.hide_set(True)
for o in house:o.select_set(False)
S.render.engine='CYCLES';S.cycles.samples=24
bpy.ops.wm.save_as_mainfile(filepath=str(cli.out/'WF_ZhangWorkshop.blend'),compress=True)
if not cli.proof:sys.exit(0)

# Disposable stills only. Nothing below is present in the exported source assets.
S.world=bpy.data.worlds.new('Sundown');S.world.use_nodes=True
bg=S.world.node_tree.nodes['Background'];bg.inputs['Color'].default_value=(.525,.613,.88,1);bg.inputs['Strength'].default_value=.57
def light(name,typ,xyz,w,color,size,dir=None):
    ob=bpy.data.lights.new(name,typ);node=bpy.data.objects.new(name,ob);node.location=xyz;ob.energy=w;ob.color=color
    S.collection.objects.link(node)
    if typ=='AREA':ob.shape='DISK';ob.size=size
    elif typ=='POINT':ob.shadow_soft_size=size
    else:ob.angle=size
    if dir:node.rotation_euler=V(dir).to_track_quat('-Z','Y').to_euler()
    return node
key=light('Dusk','SUN',(0,0,7),3.14,(1.,.602,.295),.17,(-.815,.51,-.53))
fill=light('Open sky','AREA',(-1,-5,8),278,(.55,.705,1.),9,(.0,.7,-1))
La=light('Door spill','AREA',(.276,-2.11,2.43),48,(.68,.76,1.),1.48,(.0,1,-.39))
Lb=light('Buff floor bounce','AREA',(2.525,-1.969,1.28),19,(1.,.593,.268),1.25,(0.,1.,.9))
L1=light('Lathe','POINT',(-2.57,-.136,2.271),169,(1.,.862,.741),.23)
L2=light('Dinner','POINT',(2.021,.174,2.271),102,(1.,.81,.65),.22)
Lf=light('Stove','POINT',(3.515,-.475,.663),14,(1.,.478,.229),.157)
bpy.ops.mesh.primitive_plane_add(size=120,location=(0,0,-.002))
ground=bpy.context.object;m=bpy.data.materials.new('Studio');m.diffuse_color=(.164,.136,.124,1);ground.data.materials.append(m)
S.render.resolution_x=cli.width;S.render.resolution_y=int(cli.width*9/16);S.render.resolution_percentage=100
S.cycles.samples=cli.spp;S.cycles.use_denoising=True;S.cycles.max_bounces=5
S.render.image_settings.file_format='PNG';S.view_settings.view_transform='AgX';S.view_settings.look='AgX - Medium High Contrast'
cam=bpy.data.objects.new('Capture',bpy.data.cameras.new('Camera'));S.collection.objects.link(cam);S.camera=cam
def shot(name,pos,aim,lens,skip=()):
    if name not in cli.camera.split(','):return
    for o in house:o.hide_render=name=='Handcar' or o.name[:2] in skip
    for o in cart:o.hide_render=name!='Handcar'
    for o in (La,Lb,L1,L2,Lf):o.hide_render=name=='Handcar'
    cam.location=pos;cam.rotation_euler=(V(aim)-V(pos)).to_track_quat('-Z','Y').to_euler();cam.data.lens=lens
    S.render.filepath=str(cli.out/(name+'.png'))
    bpy.ops.render.render(write_still=True)
shot('Exterior',(5.39,-12.86,2.308),(-.647,-2.273,1.897),34.54)
shot('Laundry',(-3.698,-7.47,1.747),(-3.52,-3.22,1.678),47.6)
shot('LaundryProfile',(-6.48,-5.12,1.66),(-3.766,-3.40,1.72),47.7)
shot('LaundryStreet',(-7.42,-12.43,1.69),(-1.84,-2.75,1.53),36.9)
shot('SleeveProof',(-3.12,-5.77,1.193),(-3.73,-3.327,1.86),40.7)
shot('LaundryNear',(-3.215,-5.84,1.51),(-3.665,-3.37,1.71),29.6)
shot('WorkshopRest',(-.998,-1.87,1.504),(-3.78,-.33,1.227),25.2)
shot('PersonalDesk',(.808,-1.693,1.54),(2.629,-.34,1.09),31.6)
shot('NorthDetail',(-3.587,-6.93,1.749),(-2.29,-3.31,1.637),27.4)
shot('JambDetail',(2.873,-6.65,1.711),(1.446,-2.91,1.383),31.9)
shot('Cutaway',(6.731,-12.8,12),(-.83,0,.805),38.8,['14','15','16'])
key.hide_render=True;bg.inputs['Strength'].default_value=.165
shot('Detail',(.827,-1.704,1.54),(3.05,.572,1.045),20.6)
shot('Interior',(.334,-5.1,1.728),(0,.61,1.837),19.1,['01','06','07','10','11','13','16','17','18','19','20'])
key.hide_render=False;bg.inputs['Strength'].default_value=.62
shot('Handcar',(2.861,-3.53,1.818),(0,0,.639),45)






