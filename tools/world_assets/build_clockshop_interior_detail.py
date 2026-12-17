"""Chapter I Act III: clock shop prop kit. Unity-local xyz, in metres. Does not author room collisions."""
from pathlib import Path
from collections import defaultdict
from mathutils import Vector
import bpy, math, sys, random, json
from math import sqrt, cos, sin, pi, tau
run_args=sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
OUT=Path(run_args[0]) if run_args else Path(__file__).parent
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(2051)
spec={
"Muslin":("E0D9BF",0.0,.82),"Hem":("B5AB93",0,.85),
"Brass":("BF9958",.47,.36),"Tarnish":("796343",.31,.59),
"Steel":("929391",.51,.38),"BlueSteel":("495457",.36,.42),
"RimBlack":("373839",.22,.49),"WaxedOak":("735440",.05,.54),
"OldHandle":("753833",.07,.58),"GreenGlass":("2C6D55",.09,.25),
"VitreousLip":("568674",.05,.28),"Opal":("F3C991",.0,.54),
"ClockGlass":("DCDDD0",.0,.13),"GlassDark":("9EADAB",0,.23),
"TableOak":("84684F",.01,.64),"TableEdge":("75593F",.01,.65),
"FloorOak":("8C755A",0,.69),"FloorTrim":("7B604B",0,.71),
"RoofBoard":("7B6751",0,.85),"RoofBeam":("615040",0,.78),"IvoryLining":("D0C5A1",.0,.57),"SignOak":("896947",.0,.90),"CarveShade":("47342D",0,.95),"VermilionCut":("B74631",0,.94)
}
parts=defaultdict(lambda:[[],[],[],[]])
def cs(h):return tuple(int(h[i:i+2],16)/255 for i in (0,2,4))
def tolinear(v): return (v/12.92) if v<.04045 else ((v+.055)/1.055)**2.4
def put(q):x,y,z=q;return (-x,-z,y)
def face(gr,mt,pts,tone=1.,uv=None):
    v,f,sh,mask=parts[gr+"__"+mt];off=len(v);v.extend(map(put,pts))
    f.append(tuple(reversed(range(off,off+len(pts)))))
    s=(tone,)*len(pts) if isinstance(tone,(float,int)) else tone
    sh.append(tuple(reversed(s)))
    mask.append(tuple(reversed(uv if uv is not None else [(x,y+z) for x,y,z in pts])))
def box(gr,mt,x,y,z,w,h,d,t=1.,yaw=0):
    X=-w/2;xX=w/2;Y=-h/2;yy=h/2;Z=-d/2;zz=d/2
    a=math.radians(yaw)
    def b(p):u,v,k=p;return (x+u*cos(a)+k*sin(a),y+v,z-u*sin(a)+k*cos(a))
    for pts in [[(X,Y,Z),(X,yy,Z),(xX,yy,Z),(xX,Y,Z)],
       [(xX,Y,zz),(xX,yy,zz),(X,yy,zz),(X,Y,zz)],[(X,Y,zz),(X,yy,zz),(X,yy,Z),(X,Y,Z)],
       [(xX,Y,Z),(xX,yy,Z),(xX,yy,zz),(xX,Y,zz)],[(X,yy,Z),(X,yy,zz),(xX,yy,zz),(xX,yy,Z)],
       [(X,Y,zz),(X,Y,Z),(xX,Y,Z),(xX,Y,zz)]]:
        face(gr,mt,tuple(map(b,pts)),t)
def py(x,z,r,y,t,rx=1,rz=1):
    return (x+r*rx*cos(t),y,z+r*rz*sin(t))
def yring(gr,mt,x,z,r0,r1,y0,y1,steps=40,tone=1,rx=1,rz=1):
    """Annular upward plane, may slope outward."""
    for i in range(steps):
        a,b=i*tau/steps,(i+1)*tau/steps
        q=(py(x,z,r0,y0,a,rx,rz),py(x,z,r0,y0,b,rx,rz),py(x,z,r1,y1,b,rx,rz),py(x,z,r1,y1,a,rx,rz))
        face(gr,mt,(q[0],q[2],q[3]) if r0<0.00001 else q,tone)
def wall(gr,mt,x,z,r0,r1,y0,y1,steps=40,tone=1,rx=1,rz=1,inner=False):
    for i in range(steps):
        a,b=i*tau/steps,(i+1)*tau/steps
        q=(py(x,z,r0,y0,a,rx,rz),py(x,z,r1,y1,a,rx,rz),py(x,z,r1,y1,b,rx,rz),py(x,z,r0,y0,b,rx,rz))
        face(gr,mt,tuple(reversed(q)) if inner else q,tone)
def tube(gr,mt,x,z,r,y,h,steps=20,tone=.96,bevel=.001):
    d=min(bevel,r*.28,h*.27)
    wall(gr,mt,x,z,r,r,y,y+h-d,steps,tone)
    wall(gr,mt,x,z,r,r-d,y+h-d,y+h,steps,tone*1.04)
    yring(gr,mt,x,z,0,r-d,y+h,y+h,steps,tone)
def rod(gr,mt,p0,p1,r,steps=10,tone=.95):
    v0=Vector(p0);v1=Vector(p1);a=(v1-v0).normalized()
    b=a.cross(Vector((0,0,1))) if abs(a.z)<.9 else a.cross(Vector((1,0,0)))
    b.normalize(); c=a.cross(b)
    for j in range(steps):
        t0,t1=j*tau/steps,(j+1)*tau/steps
        e0=b*cos(t0)*r+c*sin(t0)*r;e1=b*cos(t1)*r+c*sin(t1)*r
        face(gr,mt,[tuple(v0+e0),tuple(v0+e1),tuple(v1+e1),tuple(v1+e0)],tone)
def screw(gr,x,z,y,r=.005,angle=0):
    tube(gr,"Steel",x,z,r,y,.003,12,.86,.00057)
    box(gr,"BlueSteel",x,y+.0034,z,r*1.43,.00065,r*.20,.52,angle)
def gear(gr,x,z,y,r,teeth,metal="Brass",phase=.1):
    n=4*teeth;y0=y;y1=y+.0064;rHole=max(.0024,r*.236);base=r*.834
    for i in range(n):
        a0,a1=phase+i*tau/n,phase+(i+1)*tau/n
        hr0=r*(.86 if i%4 in (0,3) else 1.0);hr1=r*(.86 if (i+1)%4 in (0,3) else 1.0)
        def pt(s,y0,a):return (x+s*cos(a),y0,z+s*sin(a))
        tone=.82+.115*abs(cos(a0))
        if (i//4)%max(1,teeth//5)==0:
            face(gr,metal,[pt(rHole,y1,a0),pt(rHole,y1,a1),pt(base,y1,a1),pt(base,y1,a0)],.86)
        face(gr,metal,[pt(base,y1,a0),pt(base,y1,a1),pt(hr1,y1,a1),pt(hr0,y1,a0)],tone)
        face(gr,metal,[pt(hr0,y0,a0),pt(hr0,y1,a0),pt(hr1,y1,a1),pt(hr1,y0,a1)],tone*.83)
        face(gr,metal,[pt(base,y1,a0),pt(base,y0,a0),pt(base,y0,a1),pt(base,y1,a1)],tone*.76)
    yring(gr,metal,x,z,rHole*.56,rHole*1.21,y1,y1,28,.86)
    tube(gr,"BlueSteel",x,z,rHole*.40,y1,.011,14,.8)
    tube(gr,"Steel",x,z,rHole*.20,y1+.009,.006,11,.90)

# Bench bundle: washed muslin rests slightly off square with folded corner and hems.
B="Bench"
xmin,xmax=-.636,.477
zlo,zhi=-.352,.275
def cloth_y(x,z):
    return .8875+.0036*sin(x*23.9+z*4.7)*cos(z*14.8)+.005*math.exp(-((x-.34)**2+(z+.20)**2)/.015)
NX,NZ=29,22
def cloth_pt(i,j):
    s=i/NX;t=j/NZ
    x=xmin+(xmax-xmin)*s+.012*sin(t*5.2)*(2*s-1)-.112*s**22*(1-t)**8
    z=zlo+(zhi-zlo)*t+.012*sin(s*6.2)*(2*t-1)+.063*s**18*(1-t)**8
    return x,cloth_y(x,z),z
for i in range(NX):
    for j in range(NZ):
        q=[cloth_pt(i,j),cloth_pt(i,j+1),cloth_pt(i+1,j+1),cloth_pt(i+1,j)]
        t=tuple(.89+.045*sin(x*19.8+z*8.4)+.025*cos(z*46.) for x,y,z in q)
        face(B,"Muslin",q,t,[(x*42,z*42) for x,y,z in q])
    for j,dirn in ((0,1),(NZ,-1)):
        x,y,z=cloth_pt(i,j);p=(x,y+.0011,z+dirn*.003)
        xx,yy,zz=cloth_pt(i+1,j)
        rod(B,"Hem",p,(xx,yy+.0011,zz+dirn*.003),.00185,5,.86)
for j in range(NZ):
    for i,dirn in ((0,1),(NX,-1)):
        x,y,z=cloth_pt(i,j);xx,yy,zz=cloth_pt(i,j+1)
        rod(B,"Hem",(x+dirn*.006,y+.001,z),(xx+dirn*.006,yy+.001,zz),.00165,5,.88)
# Clock movement: base and three exposed posts, stepped bridge and worn pinions.
cx,cz=-.205,-.037
for x,z in ((-.312,-.098),(-.108,-.101),(-.306,.029),(-.112,.037)):
    tube(B,"Tarnish",x,z,.0137,.893,.023,15,.89,.001)
    screw(B,x,z,.940,.0058,17+rng.random()*90)
wall(B,"Tarnish",cx,cz,.119,.119,.910,.916,54,.86,1.04,.802)
wall(B,"Brass",cx,cz,.119,.115,.916,.922,54,.91,1.04,.802)
yring(B,"Brass",cx,cz,.014,.115,.921,.921,54,.92,1.04,.802)
for x,z,r,y,nteeth in ((-.234,-.056,.069,.941,40),(-.164,.020,.043,.952,29),(-.103,-.029,.035,.931,25)):
    gear(B,x,z,y,r,nteeth,phase=r*90)
# Two narrow pull-out bridges and the adjustment screw, all physically seated on the hardware.
for x,z,y,w,d,ang in ((-.256,-.099,.938,.143,.018,-7),(-.170,.041,.938,.133,.013,12)):
    box(B,"Brass",x,y,z,w,.010,d,.88,ang)
    box(B,"Tarnish",x,y-.005,z-.008,w*.94,.005,.003,.86,ang)
tube(B,"BlueSteel",-.231,-.056,.0105,.951,.012,18,.92)
screw(B,-.231,-.056,.966,.008,34)
gear(B,.030,.091,.897,.033,27,"Tarnish",.1)
gear(B,.124,.048,.896,.027,19,"Brass",.3)
# Detached balance coil, tiny tension shims and three screws sit in an ordered row.
for j in range(57):
    def spin(k):
        a=k*.24
        return (.105+(.0035+.00027*k)*cos(a),.902+.00004*k,.150+(.0035+.00027*k)*sin(a))
    rod(B,"BlueSteel",spin(j),spin(j+1),.00084,5,.78)
for j,(x,z) in enumerate(((.017,.194),(.064,.197),(.118,.200),(.167,.201),(.214,.204))):
    if j==1 or j==3:
        yring(B,"Tarnish",x,z,.0028,.0097,.8955,.8955,18,.86)
    else:screw(B,x,z,.894,.0056,32*j)
# Tweezer pair and one screwdriver the watchmaker put down, angled towards the work rather than repeated upright.
y=.910
for s in (-1,1):
    v=[(.201,y+s*.005,-.227),(.257,y+s*.009,-.202),(.301,y+s*.012,-.188),(.385,y+s*.002,-.174)]
    for k in range(3):rod(B,"Steel",v[k],v[k+1],(.0031,.0023,.00125)[k],9,.85)
rod(B,"BlueSteel",(.203,.907,-.227),(.203,.916,-.226),.0032,9,.82)
rod(B,"OldHandle",(-.067,.902,-.280),(.047,.903,-.263),.0118,12,.82)
rod(B,"Tarnish",(.047,.903,-.263),(.066,.903,-.260),.0086,14,.84)
rod(B,"Steel",(.060,.903,-.261),(.146,.902,-.243),.003,10,.95)
box(B,"Steel",.147,.902,-.244,.011,.0028,.008,.81,-14)
# Open loupe: band, casing and the dark tinted lens inside, not a solid golden cylinder.
lx,lz=-.513,-.180
for mat,r0,r1,y0,y1 in (("Tarnish",.058,.055,.889,.902),("Brass",.055,.038,.902,.967),
                      ("BlueSteel",.038,.040,.967,.973),("RimBlack",.040,.039,.973,.978)):
    wall(B,mat,lx,lz,r0,r1,y0,y1,44,.88)
yring(B,"RimBlack",lx,lz,.030,.039,.971,.978,42,.87)
yring(B,"GlassDark",lx,lz,0,.030,.974,.971,44,.80)
# One open green cased-glass desk lamp, with the actual opal source visible inside its lip.
# No detached glow plane; wooden desk shield sees a local down-and-forward spot in Unity.
L="Light";lx,lz=-.32,.023
profile=((1.00,1.424),(.994,1.432),(.977,1.445),(.943,1.459),(.884,1.474),
         (.795,1.491),(.681,1.509),(.525,1.528),(.332,1.543),(.163,1.551))
for k,((r0,y0),(r1,y1)) in enumerate(zip(profile,profile[1:])):
    tone=.822+.108*(k/(len(profile)-2))
    wall(L,"GreenGlass",lx,lz,r0,r1,y0,y1,96,tone,rx=.252,rz=.162)
    wall(L,"VitreousLip",lx,lz,r0-.033,r1-.028,y0-.006,y1-.008,96,.72,rx=.252,rz=.162,inner=True)
wall(L,"VitreousLip",lx,lz,1.0,1.0,1.417,1.424,96,.87,rx=.252,rz=.162)
yring(L,"IvoryLining",lx,lz,.960,1.0,1.417,1.417,96,.73,rx=.252,rz=.162)
# The lower shade projects into an actual softly cased rim/light lining, with matte rounded opal bulb.
for r0,r1,y0,y1 in ((.00,.015,1.413,1.417),(.015,.022,1.417,1.423),
                    (.022,.024,1.423,1.436),(.024,.021,1.436,1.452),
                    (.021,.014,1.452,1.464)):
    r0=max(.001,r0)
    wall(L,"Opal",lx,lz-.026,r0,r1,y0,y1,32,.88)
yring(L,"Opal",lx,lz-.026,0,.014,1.463,1.463,32,.84)
tube(L,"Tarnish",lx,lz,.036,1.543,.039,32,.76)
tube(L,"Brass",lx,lz,.023,1.570,.023,30,.79)
for x in (-.479,-.158):
    box(L,"Tarnish",x,1.439,lz,.016,.037,.022,.74)

# The arm slots into the top of the green shade; ground it in a low, weighted brass base.
fx,fz=-.708,.177
for radius,y,hh,mat in ((.145,.885,.012,"Tarnish"),(.142,.897,.015,"Brass"),
                        (.126,.910,.010,"Tarnish"),(.090,.917,.009,"Brass"),
                        (.036,.920,.021,"Tarnish")):
    tube(L,mat,fx,fz,radius,y,hh,54,.81,.003)
curve=[(-.708,.931,.177),(-.708,1.06,.177),(-.708,1.24,.174),(-.707,1.392,.165),
       (-.699,1.470,.151),(-.679,1.524,.134),(-.642,1.561,.103),(-.587,1.579,.076),
       (-.511,1.587,.045),(-.437,1.584,.025),(-.374,1.580,.021),(-.322,1.577,.023)]
for j,(p,q) in enumerate(zip(curve,curve[1:])):
    rod(L,"Brass",p,q,.01553-.00043*j,18,.76+.068*cos(j*.39))
    if j>2:
        # Tiny collar rounds the join between consecutive pipe segments, not an unsupported separate gear.
        tube(L,"Brass",p[0],p[2],.0144-.00029*j,p[1]-.005,.010,20,.77,.001)
for yp in (.947,1.011):
    tube(L,"Tarnish",-.708,.176,.025,yp,.018,34,.79,.003)
# Cloth-sheathed cord hugs the back of the workbench and leaves over the rear edge.
cord=[(-.810,.897,.254),(-.848,.887,.267),(-.884,.886,.303),(-.811,.885,.341),
      (-.747,.885,.363),(-.681,.883,.403),(-.657,.858,.418)]
for p,q in zip(cord,cord[1:]):rod(L,"RimBlack",p,q,.0034,9,.71)



# Context-preserving old worktop: actual boards, narrow eased edges, support apron.
T="Table"
edge_z=-.411
def woodtop(x,z):
    # Shallow hand-planed variation in metres, preserving original 0.883 m top.
    return .8828-.00048*cos(x*3.2)*(sin(z*6.7)**2)-.00033*sin(x*14.1+z*9)
def table_edge(z,x):
    # A hand-planed front lip is still flat enough to work on. Leave its small dents and unequal wear.
    if z<-.406:
        knots=[(-1.119,.018),(-1.099,.008),(-.89,.002),(-.68,.004),(-.49,.007),(-.30,.012),
               (-.17,.010),(-.01,.014),(.12,.011),(.29,.006),(.58,.004),(.74,.007),
               (.90,.011),(1.085,.008),(1.119,.015)]
        xx=x
        for (u,p),(v,q) in zip(knots,knots[1:]):
            if xx<=v:
                f=max(0.,min(1.,(xx-u)/(v-u)))
                return z+(1-f)*p+f*q
        return z+.015
    return (z-.005*abs(x/1.119)**12) if z>.406 else (z+.0017*sin(2.1*x+z*.9))
sx=[-1.119,-1.099,-.89,-.65,-.48,-.28,-.07,.10,.31,.59,.76,.92,1.089,1.119]
for idx,(z0,z1) in enumerate(zip((-.410,-.218,-.009,.199),(-.219,-.010,.198,.410))):
    for i in range(len(sx)-1):
        x0,x1=sx[i],sx[i+1]
        def p(x,z):
            z=table_edge(z,x)
            return (x,woodtop(x,z),z)
        q=(p(x0,z0),p(x0,z1),p(x1,z1),p(x1,z0))
        # Middle bright activity band and different old boards, not digitally repeated identical stripes.
        base=(.81,.90,.86,.77)[idx]
        tones=tuple(base+.082*math.exp(-((x+.17)**2+(z+.10)**2)/.20)+.021*sin(x*9+idx) for x,y,z in q)
        face(T,"TableOak",q,tones,[(x,z) for x,y,z in q])
        if idx in (0,3):
            aa,bb=(q[0],q[3]) if idx==0 else (q[2],q[1])
            shift=-1 if idx==0 else 1
            def out(p,dy,dz):return (p[0],p[1]+dy,p[2]+dz)
            a=out(aa,-.0048,shift*.0037);b=out(bb,-.0048,shift*.0037)
            aa2=out(a,-.0197,0);bb2=out(b,-.0197,0)
            a3=out(aa2,-.017,shift*.000)
            b3=out(bb2,-.017,shift*.000)
            grit=.88 if idx==3 else .74+.22*math.exp(-(sum([x0,x1])*.5+.10)**2/.25)
            face(T,"TableEdge",(aa,bb,b,a),grit,[(u,v) for u,v,w in (aa,bb,b,a)])
            face(T,"TableEdge",(a,b,bb2,aa2),grit*.81,[(u,v) for u,v,w in (a,b,bb2,aa2)])
            face(T,"TableEdge",(aa2,bb2,b3,a3),grit*.75,[(u,v) for u,v,w in (aa2,bb2,b3,a3)])
    for x in (-1.119,1.119):
        x0=x+(.0005 if x>0 else -.0005)
        y0=.839;y1=woodtop(x,z0)
        a=(x0,y0,table_edge(z0,x));b=(x0,y1,table_edge(z0,x))
        c=(x0,y1,table_edge(z1,x));d=(x0,y0,table_edge(z1,x))
        pts=(a,b,c,d) if x>0 else (d,c,b,a)
        face(T,"TableEdge",pts,.75,[(w,v) for u,v,w in pts])
# Backing sits below the real seams so a one-millimetre joint never samples black void.
face(T,"TableEdge",[(-1.116,.8798,-.407),(-1.116,.8798,.406),(1.116,.8798,.406),(1.116,.8798,-.407)],.84,
     [(-1.116,-.407),(-1.116,.406),(1.116,.406),(1.116,-.407)])
# The shallower front apron carries the top instead of keeping a single oversized plank.
box(T,"TableEdge",0,.819,-.366,2.116,.045,.070,.67)
box(T,"TableEdge",0,.819,.347,2.13,.048,.068,.74)
for xi in (-1.048,1.048):box(T,"TableEdge",xi,.814,0,.06,.055,.704,.72)
# Old screw mark and lip rubbed by wrist, kept only where the worker actually reaches.
for j in range(4):
    x=-.39+rng.random()*.34;z=-.348+rng.random()*.083
    y=woodtop(x,z)+.0004
    rod(T,"TableEdge",(x,y,z),(x+rng.uniform(.012,.041),y,z+rng.uniform(-.003,.003)),.00031,5,.78+.10*rng.random())

# Retain the old room timber RNG state after retiring seven drawn scratches.
for _ in range(35): rng.random()

# The wooden shop floor, same +0.000 visual plane and original player collision slab.
F="Floor"
def plank_tone(x,z,i):
    walkway=math.exp(-((x-.61)/1.069)**2)*min(1,.60+(.35*math.exp(-(z+.29)**2/1.7)))
    oldgray=.73+.035*sin(i*1.88)+.028*sin(z*1.9+i)
    return oldgray+.10*walkway
widths=[]
left=-3.20
while left<3.195:
    w=min(3.20-left,rng.uniform(.176,.274))
    if w<.065 and widths:
        widths[-1]=(widths[-1][0],3.20);break
    widths.append((left,left+w));left+=w
for i,(xl,xr) in enumerate(widths):
    zcuts=[-.325]
    cursor=-.325+(i*1.37%1.62)+1.118
    while cursor<4.52:
        zcuts.append(cursor);cursor+=rng.uniform(.95,2.17)
    zcuts.append(4.525)
    for k,(zl,zr) in enumerate(zip(zcuts,zcuts[1:])):
        z0=zl+(.0019 if k else 0);z1=zr-.0010
        if z1<=z0:continue
        X=xl+.0012;XX=xr-.0012
        mid=(z0+z1)*.5
        for a,b in ((z0,mid),(mid,z1)):
            q=[(X,-.0007,a),(X,-.0007,b),(XX,-.0007,b),(XX,-.0007,a)]
            face(F,"FloorOak",q,tuple(plank_tone(x,z,i) for x,y,z in q),[(z+(i%3)*.243,x) for x,y,z in q])
        if k:
            face(F,"FloorTrim",[(XX,-.009,z0),(X,-.009,z0),(X,-.0007,z0),(XX,-.0007,z0)],.66,
                 [(x,z) for x,y,z in [(XX,-.009,z0),(X,-.009,z0),(X,-.0007,z0),(XX,-.0007,z0)]])
        if z0<.89 and -.26<xl<2.35 and i%4==0:
            for j in range(2):
                x=(xl+xr)/2+rng.uniform(-.043,.043);z=.08+rng.uniform(-.16,.18)
                rod(F,"FloorTrim",(x,.00015,z),(x+.009,.00015,z+.058+rng.uniform(0,.033)),.0008,5,.69)
# Low-fit shoe moulding closes wall feet while never narrowing the doorway or walkway.
for sign in (-1,1):
    box(F,"FloorTrim",sign*3.099,.028,2.095,.044,.058,4.818,.76)
box(F,"FloorTrim",-.859,.029,4.398,4.362,.057,.047,.71)
# Small grain-aligned transition leaf joins original stone/board threshold, no raised tripping edge.
face(F,"FloorOak",[(.159,.001,-.324),(.159,.001,-.229),(3.122,.001,-.229),(3.122,.001,-.324)],.87,
     [(-.324,.159),(-.229,.159),(-.229,3.122),(-.324,3.122)])

# Soffit physically closing to the existing eaves. No extrusion past the adjacent street set.
R="Roof"
def underside(z):
    return 3.415+(3.793-3.415)*min(1.,max(0.,(z+.344)/(2.13+.344) if z<2.13 else (4.56-z)/(4.56-2.13)))
def beam_x(gr,mt,x,z0,z1,w,h,offs=.0,tone=.9):
    y0,y1=underside(z0)+offs,underside(z1)+offs
    xx=x-w*.5;XX=x+w*.5
    q0=(xx,y0-h,z0);q1=(XX,y0-h,z0);q2=(XX,y1-h,z1);q3=(xx,y1-h,z1)
    q4=(xx,y0,z0);q5=(XX,y0,z0);q6=(XX,y1,z1);q7=(xx,y1,z1)
    for pts in [(q0,q1,q2,q3),(q4,q7,q6,q5),(q4,q5,q1,q0),(q7,q3,q2,q6),(q0,q3,q7,q4),(q5,q6,q2,q1)]:
        face(gr,mt,pts,tone,[(z,x+y) for x,y,z in pts])
# Underside boards rather than a brown sheet: four framed runs, tight irregular edge seams.
x=-3.205
while x<3.199:
    end=min(3.20,x+rng.uniform(.181,.301))
    if end-x<.025:break
    t=.74+.079*rng.random()
    for za,zb in ((-.347,2.131),(2.130,4.559)):
        q=[(x+.0012,underside(za),za),(end-.0012,underside(za),za),
           (end-.0012,underside(zb),zb),(x+.0012,underside(zb),zb)]
        face(R,"RoofBoard",q,t,[(z,w) for w,y,z in q])
    x=end
# Thin colored dark boards on top of the joints stop any light leaks between slightly offset panel runs.
for za,zb in ((-.348,2.13),(2.13,4.559)):
    q=[(-3.203,underside(za)+.026,za),(3.202,underside(za)+.026,za),
       (3.202,underside(zb)+.026,zb),(-3.203,underside(zb)+.026,zb)]
    face(R,"RoofBoard",q,.64,[(z,x) for x,y,z in q])
# Through ties on the existing wall plates and seven support rafters into the ridge.
for j,z in enumerate((-.234,1.18,2.12,3.44,4.431)):
    y=(3.352 if z in (-.234,4.431) else 3.434 if j!=2 else 3.566)
    box(R,"RoofBeam",0,y,z,6.34,.170,.188,.67+.08*(j%3))
for k,x in enumerate((-2.79,-1.94,-1.02,-.13,.86,1.82,2.77)):
    for z0,z1 in ((-.331,2.13),(2.13,4.542)):
        beam_x(R,"RoofBeam",x,z0,z1,.094,.083,-.016,.75+.05*cos(k))
for z in (.77,2.13,3.41):
    box(R,"RoofBeam",0,underside(z)-.037,z,6.36,.089,.111,.65)
for x in (-3.149,3.149):
    sign=1 if x>0 else -1
    # Close triangular edges behind the purlin ends; no fake glossy daylight strip above the walls.
    q=[(x,3.391,-.347),(x,3.794,2.13),(x,3.391,4.558)]
    face(R,"RoofBoard",q if sign<0 else tuple(reversed(q)),.70,[(z,y) for x,y,z in (q if sign<0 else reversed(q))])
    box(R,"RoofBeam",x,3.391,2.114,.085,.121,4.905,.71)
# Front old rail, tied back to the transom and closed above at the roof seat, not an extra outer façade.
box(R,"RoofBeam",0,3.414,-.311,6.381,.104,.137,.76)
for x in (-2.77,-1.91,-1.04,-.12,.86,1.81,2.77):
    for z in (-.224,4.431):
        rod(R,"RoofBoard",(x,3.277,z),(x,3.299,z),.0085,9,.72)



def zp(r,z,ang): return (r*cos(ang),r*sin(ang),z)
def zband(gr,mt,r0,r1,z0,z1,steps,tone=1,flip=False): 
    for i in range(steps):
        a,b=i*tau/steps,(i+1)*tau/steps
        q=[zp(r0,z0,a),zp(r0,z0,b),zp(r1,z1,b),zp(r1,z1,a)]
        if r0<0.00001:q.pop(1)
        face(gr,mt,tuple(reversed(q)) if flip else q,tone,[(x,y) for x,y,z in (reversed(q) if flip else q)])
def clock_case(g,r,front,inner,palette,steps,gap):
    # Start flush with the pre-existing dial but avoid its numbers, pointer arbor and face.
    zOuter=front-.011;zBottom=front-.037;zFront=front-.071;zInset=front-.084
    o=r*1.044
    p0,p1,p2=palette
    zband(g,p0,o-.004,o,zOuter,zBottom,steps,.87,True)
    zband(g,p0,o,o*.977,zBottom,zFront,steps,.92,True)
    zband(g,p1,o*.977,inner+.010,zFront,zInset,steps,.90,True)
    zband(g,p2,inner+.01,inner,zInset,zInset+.005,steps,.72,True)
    # Only thin depth-tested glass. UV is signed-radius XY for the eccentric surface glint.
    rad=inner+.002
    N=steps
    zs=front-gap
    k=rad*.68
    zband(g,"ClockGlass",0,k,zs-.0027,zs-.0018,N,.88)
    zband(g,"ClockGlass",k,rad,zs-.0018,zs,N,.92)
    anchors={"Station":"StationRef","Tin":"TinRef","Wood":"WoodRef"}
    # Tiny fasteners remain outside the largest face/tick.
    for ang in ((-.65,pi+.59) if g!="Station" else (.68,3.70,5.36)):
        q=zp(o-.009,zFront-.0017,ang)
        box(g,"Steel",*q,.0074,.0074,.0041,.77,-5)
clock_case("Station",.465,-.098,.425,("RimBlack","Steel","Tarnish"),96,.086)
clock_case("Tin",.192,-.098,.171,("BlueSteel","Steel","RimBlack"),62,.078)
clock_case("Wood",.192,-.17,.173,("WaxedOak","Tarnish","Brass"),64,.079)
# Three thin contact streaks mark the staff's grip, not painted readable marks or extra wall items.
for j in range(7):
    aa=4.22+.105*j
    p=zp(.4723,-.171,aa);q=zp(.476,-.169,aa+.018)
    rod("Station","Steel",p,q,.00085,5,.61+.026*j)

# Hand-lettered shop lintel; four Traditional glyphs drawn separately in pen-and-chisel coordinates.
# Pair per point is x / downward y; third value is instantaneous stroke half-width.
# These authored strokes, not an OS typeface, are the reproducible source.
import bmesh
from mathutils.bvhtree import BVHTree
SIGN_HAND=[
    ("鐘",(-.405,.002,.214,.175,-2.4),[
        [(29,9,2.2),(26,17,3.7),(19,27,3.2),(10,34,2.0),(5,38,.8)],
        [(30,11,1.9),(36,17,2.5),(41,23,2.8),(46,27,1.3)],
        [(14,38,1.5),(25,37,2.1),(39,34,2.5)],
        [(9,51,1.4),(23,50,2.5),(43,46,2.8)],
        [(26,38,2.5),(26,59,2.7),(24,88,2.9)],
        [(13,62,1.8),(17,67,2.3),(20,75,2.1)],
        [(38,58,2.6),(34,65,2.1),(29,71,.9)],
        [(8,91,1.8),(26,88,2.9),(44,82,2.6)],
        [(71,7,1.4),(75,12,3.0),(77,17,2.0)],
        [(53,22,1.4),(69,22,2.4),(92,18,2.8)],
        [(60,27,1.3),(63,30,2.2),(67,35,2.0)],
        [(85,26,2.6),(82,31,2.1),(78,36,1.2)],
        [(49,40,1.7),(70,39,2.7),(96,36,3.0)],
        [(55,46,2.2),(56,60,2.8),(56,72,2.1)],
        [(56,46,2.1),(72,45,2.3),(91,43,3.0),(89,57,2.5),(88,70,2.1)],
        [(57,57,1.4),(69,57,2.0),(88,55,2.4)],
        [(56,71,1.6),(70,70,2.0),(87,67,2.1)],
        [(73,45,2.0),(73,58,2.8),(73,77,2.3),(72,89,2.9)],
        [(54,82,1.3),(70,82,2.4),(92,79,2.3)],
        [(47,94,1.7),(66,93,2.5),(83,92,2.9),(98,90,2.6)],
    ]),
    ("錶",(-.144,-.005,.208,.172,1.1),[
        [(29,8,2.0),(27,17,3.4),(21,25,3.0),(11,32,2.0),(6,35,.75)],
        [(30,11,1.8),(34,16,2.1),(41,22,2.7),(47,24,1.5)],
        [(14,36,1.4),(23,36,2.1),(40,32,2.8)],
        [(8,49,1.3),(28,47,2.5),(43,45,2.8)],
        [(27,36,2.3),(28,58,3.1),(26,86,2.5)],
        [(14,59,1.4),(17,64,2.2),(20,71,1.6)],
        [(39,55,2.8),(35,61,2.0),(31,68,.75)],
        [(8,88,2.0),(28,84,2.7),(44,78,2.6)],
        [(52,27,1.3),(68,24,2.3),(92,20,2.6)],
        [(56,37,1.6),(70,36,2.4),(90,32,2.5)],
        [(49,50,1.8),(70,48,2.6),(97,43,2.9)],
        [(73,11,2.9),(73,28,3.2),(72,47,2.3)],
        [(73,49,2.6),(68,58,3.1),(60,67,2.5),(49,75,1.0)],
        [(63,64,2.2),(65,78,2.7),(64,93,3.8),(75,88,2.7),(81,82,1.3)],
        [(90,58,2.4),(84,64,2.1),(78,68,1.2)],
        [(75,56,1.2),(78,69,2.3),(86,81,3.0),(97,91,3.5)],
    ]),
    ("修",(.124,.003,.193,.159,-1.5),[
        [(35,8,2.2),(32,20,3.8),(26,29,3.4),(17,40,2.4),(7,49,.95)],
        [(26,32,2.5),(25,52,3.0),(25,72,2.7),(23,94,2.1)],
        [(43,27,2.5),(42,47,2.9),(41,67,1.7)],
        [(67,9,2.1),(64,18,3.3),(60,26,3.0),(53,35,1.2)],
        [(62,26,1.6),(78,24,2.5),(95,20,3.1)],
        [(83,24,2.7),(80,34,3.2),(73,43,3.1),(62,51,2.3),(50,56,1.0)],
        [(58,31,1.4),(65,41,2.4),(78,51,3.4),(96,56,2.4)],
        [(71,51,1.9),(67,58,3.1),(56,66,2.1),(50,69,.9)],
        [(83,58,2.4),(77,67,3.1),(63,76,2.2),(53,79,1.0)],
        [(93,68,2.3),(85,79,3.4),(73,87,2.8),(59,93,2.0),(49,96,1.0)],
    ]),
    ("理",(.377,-.008,.193,.165,1.65),[
        [(9,23,1.7),(26,20,2.4),(43,17,3.0)],
        [(12,48,1.6),(25,45,2.5),(40,42,2.6)],
        [(26,20,2.4),(26,40,2.8),(25,60,2.6),(23,75,2.9)],
        [(7,81,2.0),(24,75,3.0),(43,68,2.5)],
        [(52,20,2.2),(55,38,2.7),(55,57,2.4)],
        [(54,21,2.0),(71,19,2.4),(92,17,3.1),(91,33,2.6),(89,54,2.2)],
        [(56,38,1.6),(72,37,2.3),(91,34,2.0)],
        [(55,56,1.5),(72,54,2.5),(88,52,2.0)],
        [(72,20,2.2),(74,38,2.8),(74,62,2.9),(73,87,2.5)],
        [(55,71,1.7),(72,69,2.5),(91,66,2.7)],
        [(47,92,1.9),(64,90,2.2),(81,90,3.0),(97,87,2.5)],
    ]),
]
# The four quick, independent guide strokes were transferred from the craftsman's mark.
# Preserve the Traditional radicals, but give each character a different slant and finish.
_quick=[
 ((-.412,.010,.205,.181,-3.5),{
    0:[(29,9,1.8),(27,16,4.0),(21,25,3.4),(13,33,2.6),(4,38,.7)],
    1:[(30,12,1.5),(37,18,2.7),(44,24,2.5),(48,25,.8)],
    2:[(14,38,1.1),(26,37,2.1),(34,35,2.6),(40,35,1.6)],
    3:[(10,51,1.2),(22,48,2.2),(36,47,2.5),(44,44,2.0)],
    4:[(26,38,2.0),(27,52,2.6),(25,72,3.5),(23,89,2.1)],
    7:[(7,91,1.7),(23,88,2.7),(34,85,3.0),(45,80,1.55)],
    8:[(71,7,1.75),(75,10,2.9),(78,16,1.7)],
    12:[(48,41,1.3),(62,40,2.7),(81,39,2.2),(97,34,2.0)],
    19:[(46,94,1.5),(65,94,2.7),(78,92,3.1),(88,90,2.5),(98,88,1.7)]}),
 ((-.144,-.009,.211,.164,1.9),{
    0:[(29,8,1.3),(28,15,3.4),(22,23,3.3),(14,31,2.4),(5,34,.75)],
    1:[(30,12,1.9),(37,19,2.6),(43,22,2.9),(49,23,.95)],
    7:[(7,88,1.55),(24,85,2.7),(35,81,2.9),(45,76,1.4)],
    8:[(52,27,1.1),(66,24,2.3),(83,23,2.7),(92,20,1.45)],
    10:[(48,50,1.35),(62,47,2.5),(81,47,2.8),(97,43,1.6)],
    12:[(72,49,2.7),(68,56,3.1),(61,65,2.4),(54,71,2.0),(48,74,.8)],
    13:[(64,64,2.0),(65,77,2.7),(64,92,3.6),(75,86,2.4),(81,81,1.2)],
    15:[(76,55,1.35),(78,65,2.2),(83,76,3.6),(91,84,3.3),(98,90,1.8)]}),
 ((.126,.010,.180,.169,-2.35),{
    0:[(37,8,2.0),(33,19,3.9),(26,30,3.1),(18,40,2.25),(8,47,.78)],
    1:[(26,32,2.6),(26,50,3.2),(24,69,2.8),(23,88,2.3),(22,95,1.2)],
    2:[(44,27,1.75),(43,43,2.8),(42,59,2.45),(40,68,1.4)],
    5:[(83,23,2.8),(80,34,3.3),(74,42,3.1),(63,51,2.0),(50,57,.8)],
    7:[(73,50,1.6),(69,57,2.9),(59,64,2.4),(51,67,.8)],
    8:[(84,58,1.95),(79,66,3.0),(69,73,2.55),(59,77,1.45),(52,79,.72)],
    9:[(95,68,2.0),(90,76,3.5),(82,84,3.0),(72,90,2.4),(57,94,1.6),(48,95,.70)]}),
 ((.379,-.015,.184,.159,2.4),{
    0:[(8,23,1.5),(24,20,2.5),(34,20,2.75),(42,16,1.5)],
    1:[(10,48,1.5),(25,46,2.3),(40,42,1.9)],
    2:[(25,20,2.2),(26,37,2.7),(24,57,2.6),(22,76,1.4)],
    3:[(7,82,1.4),(20,76,2.8),(35,73,2.5),(44,68,1.0)],
    4:[(51,20,1.8),(54,34,2.7),(55,49,2.5),(55,57,1.3)],
    5:[(53,21,1.5),(71,18,2.3),(91,16,3.4),(92,28,2.7),(89,44,2.5),(88,55,1.7)],
    10:[(46,93,1.2),(61,90,2.2),(78,90,3.15),(90,88,2.7),(98,84,1.4)]}),
]
SIGN_HAND=[(glyph,_quick[i][0],[_quick[i][1].get(k,run) for k,run in enumerate(lines)])
           for i,(glyph,layout,lines) in enumerate(SIGN_HAND)]
assert "".join(g[0] for g in SIGN_HAND)=="鐘錶修理"
# A thick reused lintel board, still 1.589 by .392 m at the installation stops.
# Most of the outline is quietly unequal, with just a few old softened chips; not a repeating cut.
perimeter=[
 (-.7945,-.169),(-.792,-.181),(-.783,-.189),(-.760,-.194),(-.701,-.195),
 (-.574,-.194),(-.461,-.190),(-.388,-.190),(-.362,-.184),(-.348,-.183),
 (-.333,-.190),(-.286,-.193),(-.140,-.196),(.038,-.194),(.226,-.195),
 (.411,-.192),(.547,-.192),(.583,-.188),(.610,-.183),(.633,-.189),
 (.672,-.192),(.749,-.194),(.775,-.190),(.788,-.181),(.7945,-.165),
 (.793,-.074),(.791,-.018),(.787,-.009),(.787,.001),(.792,.011),
 (.7945,.029),(.793,.120),(.791,.170),(.783,.184),(.765,.193),
 (.714,.196),(.582,.193),(.380,.191),(.233,.189),(.159,.189),(.126,.191),
 (.073,.194),(-.107,.194),(-.289,.195),(-.383,.193),(-.452,.195),
 (-.592,.192),(-.724,.194),(-.766,.190),(-.790,.179),(-.7945,.162),
 (-.793,.065),(-.7945,-.018),(-.792,-.099)]
layers=((-0.041,.995,.978),(-0.037,.999,.992),(-0.030,1.,1.),
         (.031,1.,1.),(.037,.998,.990),(.041,.994,.974))
k=len(perimeter);frame=[]
for y,sx,sz in layers:
    frame.extend((x*sx,y,z*sz) for x,z in perimeter)
ply=[tuple(range(k)),tuple(reversed([(len(layers)-1)*k+j for j in range(k)]))]
for lev in range(len(layers)-1):
    for j in range(k):
        nxt=(j+1)%k
        ply.append((lev*k+j,lev*k+nxt,(lev+1)*k+nxt,(lev+1)*k+j))
plate=bpy.data.meshes.new("Gently dished lintel oak continuous solid")
plate.from_pydata(frame,[],ply);plate.update()
bm=bmesh.new();bm.from_mesh(plate);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
assert all(e.is_manifold for e in bm.edges)
bm.to_mesh(plate);bm.free()
plaque=bpy.data.objects.new("Eased oak lintel sign",plate);bpy.context.collection.objects.link(plaque)
bpy.context.view_layer.objects.active=plaque
surface=.041
proof=[]


def sign_pt(g,p,depth):
    cx,cz,gx,gz,angle=g
    theta=math.radians(angle)
    u=(p.x-50)*gx*.01
    v=(50-p.y)*gz*.01
    # Mesh group is attached in the original mirror-compensated convention below.
    return (-(cx+u*cos(theta)-v*sin(theta)),depth,cz+u*sin(theta)+v*cos(theta))

def build_chisel(g,nodes,gidx,sidx):
    nodes=[(Vector((x,y)),w) for x,y,w in nodes]
    verts=[];faces=[];N=len(nodes)
    for layer in range(4):
      for j,(p,rad) in enumerate(nodes):
        old=(p-nodes[j-1][0]).normalized() if j else (nodes[1][0]-p).normalized()
        new=(nodes[j+1][0]-p).normalized() if j<N-1 else old
        nor=Vector((-(old.y+new.y), old.x+new.x)).normalized()
        miter=max(.71,abs(nor.dot(Vector((-new.y,new.x)))))
        amount=rad/miter
        # Individual cuts widen, narrow and lean; they do not go down vertically from a stamped face.
        phase=sidx*2.138+gidx*.838+j*.737
        lean=.12*sin(phase+.410)
        bite=.00451+.0030*(.5+.5*sin(phase))+.00041*(rad/3.8)
        rub=.00166+.00039*cos(phase+.25)
        collar=(1.12,1.0,.70+.075*sin(phase+.16),.43+.085*cos(phase))[layer]
        dep=(surface+.0091,surface-.00017,surface-rub,surface-bite)[layer]
        for h in (-1,1):
            offset=h*amount*collar*(1+h*.075*cos(phase))+(lean if layer>=2 else 0)
            verts.append(sign_pt(g,p+nor*offset,dep+(h*.00038*sin(phase+.63) if layer==3 else 0)))
    def pair(layer,step,side):return layer*N*2+step*2+side
    for i in range(N-1):
        for lev in (0,3):
            faces.append((pair(lev,i,0),pair(lev,i+1,0),pair(lev,i+1,1),pair(lev,i,1)))
        for lev in (0,1,2):
          for side in (0,1):
            faces.append((pair(lev,i,side),pair(lev+1,i,side),pair(lev+1,i+1,side),pair(lev,i+1,side)))
    for i in (0,N-1):
      for lev in (0,1,2):
        faces.append((pair(lev,i,0),pair(lev,i,1),pair(lev+1,i,1),pair(lev+1,i,0)))
    mesh=bpy.data.meshes.new("Blade slice")
    mesh.from_pydata(verts,[],faces);mesh.update()
    bm=bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges),("Bad tool",gidx,sidx)
    bm.to_mesh(mesh);bm.free()
    ob=bpy.data.objects.new("Chisel pass",mesh);bpy.context.collection.objects.link(ob)
    return ob,[sign_pt(g,(p+q)*.5,surface+.011) for ((p,_),(q,_)) in zip(nodes,nodes[1:])]

for gi,(glyph,layout,runs) in enumerate(SIGN_HAND):
    checks=[]
    for ti,line in enumerate(runs):
        tool,samples=build_chisel(layout,line,gi,ti);checks.extend(samples)
        bpy.context.view_layer.objects.active=plaque
        cut=plaque.modifiers.new(f"{glyph}:{ti+1:02d} skew-edged chisel","BOOLEAN")
        cut.operation="DIFFERENCE";cut.solver="EXACT";cut.object=tool
        bpy.ops.object.modifier_apply(modifier=cut.name)
        toolmesh=tool.data;bpy.data.objects.remove(tool,do_unlink=True);bpy.data.meshes.remove(toolmesh)
    proof.append((glyph,checks))

plaque.data.update()
bm=bmesh.new();bm.from_mesh(plaque.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
manifold_count=sum(e.is_manifold for e in bm.edges)
assert manifold_count==len(bm.edges),("Non-manifold engraved wood",manifold_count,len(bm.edges))
tree=BVHTree.FromBMesh(bm)
for glyph,checks in proof:
    depths=[]
    for co in checks:
        location,normal,index,dist=tree.ray_cast(Vector(co),Vector((0,-1,0)),.03)
        assert location is not None
        depths.append(surface-location.y)
    hit=[v for v in depths if v>.00380]
    assert len(hit)>=len(checks)*.90,("Weak carving amid real cuts",glyph,len(hit),len(checks))
    print(f"WF_CLOCK_HANDCUT {glyph} ray hits {len(hit)}/{len(checks)}, centre depth {min(hit)*1000:.2f}..{max(hit)*1000:.2f}mm",flush=True)
# Curve the complete plate and its cutouts together after cutting. The original attachment axes stay
# at 0; under the nails the change is only ~2.5 mm. Added edge ease is part of this same watertight mesh.
bmesh.ops.triangulate(bm,faces=list(bm.faces))
for vert in bm.verts:
    x,y,z=vert.co
    vert.co.y=y+.00146*sin(x*4.7-.31)+.00118*cos(z*12.6+x*1.95)-.00116
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
assert all(e.is_manifold for e in bm.edges), "Plate no longer closed after shaping"
bm.to_mesh(plaque.data);bm.free();plaque.data.update()

# Build local mapping along the hand-drawn runs. Each pigment face follows ONE stroke, with a
# stable seed per stroke. Longer bristle grain in the shader follows the gesture, not board axes.
brush_segments=[]
for gi,(glyph,layout,runs) in enumerate(SIGN_HAND):
    for si,line in enumerate(runs):
        path=[(Vector((x,z)),w) for x,z,w in line]
        lengths=[(x[0]-y[0]).length for x,y in zip(path,path[1:])]
        total=sum(lengths); beginning=0
        for seglen,((u,ra),(v,rb)) in zip(lengths,zip(path,path[1:])):
            a=sign_pt(layout,u,0)
            b=sign_pt(layout,v,0)
            q=Vector((a[0],a[2]));v2=Vector((b[0],b[2]))-q
            width=(ra+rb)*.5*(layout[2]+layout[3])*.005
            brush_segments.append((q,v2,beginning/total,seglen/total,width,gi*22+si+2))
            beginning+=seglen
def brush_space(p,seg=None):
    if seg is None:
        def grade(s):
            q,d,a,b,w,i=s; delta=p-q
            t=max(0.,min(1.,delta.dot(d)/d.length_squared))
            return (delta-d*t).length_squared/(w*w)
        return min(brush_segments,key=grade)
    q,d,a,b,w,i=seg;delta=p-q
    t=max(0.,min(1.,delta.dot(d)/d.length_squared))
    lateral=(d.x*delta.y-d.y*delta.x)/(d.length*w)
    return (i+max(.002,min(.998,a+b*t)),lateral)
def shaped_surface(u,w):
    return surface+.00146*sin(u*4.7-.31)+.00118*cos(w*12.6+u*1.95)-.00116

grooves=0
area=painted_area=old_glow_area=0.0
shade_by_glyph=[0,0,0,0]
for pol in plaque.data.polygons:
    verts=[tuple(plaque.data.vertices[v].co) for v in pol.vertices]
    u,v,w=pol.center
    depths=[shaped_surface(vi[0],vi[2])-vi[1] for vi in verts]
    shallow,bottom=min(depths),max(depths)
    mid=shaped_surface(u,w)-v
    # Ordinary top surface stays wood, including triangulated very shallow board warp.
    inc=(0.000118<bottom<.0097 and mid>-.00008 and abs(u)<.61 and abs(w)<.11)
    rough=(sin(u*59.65+w*43.06)+.44*cos(w*91.3-u*30.7)+.18*sin(u*172.+w*149.))
    # Real pigment creeps down the upper chute with a broken edge. The tread of the groove is dark
    # raw wood; gaps in the wet brush are encoded microscopically, not modelled as overlapping strips.
    ink=inc and .00012<mid<.00272 and shallow<.00182 and .00066<bottom<.00417 and rough>-.90
    can_glow=ink and .00013<mid<.00198 and shallow<.0014 and .00069<bottom<.00248 and rough>-.64
    col="SignOak"
    tone=.93
    if inc:
       grooves+=1
       area+=pol.area
       col="CarveShade"
       tone=.873+.039*sin(u*13.7+w*18.5)
    if ink:
       col="VermilionCut"
       tone=.857+.074*sin(u*35.72+w*22.15)+.024*rough
       if can_glow:
           old_glow_area+=pol.area
           tone=.830+.076*sin(u*35.72+w*22.15)+.038*rough
       painted_area+=pol.area
       k=min(range(4),key=lambda j:abs(-u-SIGN_HAND[j][1][0]))
       shade_by_glyph[k]+=1
    q=[(-a,c,-b) for a,b,c in reversed(verts)]
    if ink:
        direction=brush_space(Vector((u,w)))
        uv=[brush_space(Vector((a,c)),direction) for a,b,c in reversed(verts)]
        if not can_glow:uv=[(a,b+8.) for a,b in uv] # lifted bristles register albedo, not night emission.
    else:
        uv=[(a,b) for a,b,c in q]
    face("Sign",col,q,tone,uv)
assert grooves>=150 and all(k>8 for k in shade_by_glyph),("Relief or pigmented chisel-edge did not survive",grooves,shade_by_glyph)
assert .08<old_glow_area/area<.20
assert .060<painted_area/area<.48,("Vermilion should live only along some bevel faces",painted_area/area)
print(f"WF_CLOCK_VERMILION_SOLID {manifold_count} manifold edges, inset faces {grooves}, true upper-bevel pigment by glyph {shade_by_glyph}, {painted_area/area:.2%} of carved surface; {old_glow_area/area:.2%} carry previous low-emission profile, extensions are color only.",flush=True)
bpy.data.objects.remove(plaque,do_unlink=True)



mm={}
for k,(srgb,metal,rough) in spec.items():
    m=bpy.data.materials.new(k);m.use_nodes=True
    c=tuple(tolinear(t) for t in cs(srgb));m.diffuse_color=(*c,.13 if k=="ClockGlass" else 1)
    s=m.node_tree.nodes.get("Principled BSDF");s.inputs["Base Color"].default_value=(*c,1)
    s.inputs["Metallic"].default_value=metal;s.inputs["Roughness"].default_value=rough
    if k in ("GreenGlass","VitreousLip"):s.inputs["Coat Weight"].default_value=.22
    if k=="ClockGlass":
        s.inputs["Alpha"].default_value=.055
        s.inputs["Roughness"].default_value=.17
    if k=="Opal":
        s.inputs["Emission Color"].default_value=(*c,1);s.inputs["Emission Strength"].default_value=.27
    mm[k]=m

for name,(v,f,s,u) in parts.items():
    if not v:continue
    smooth=name in {"Light__GreenGlass","Light__VitreousLip","Light__Opal"}
    if smooth:
        unique={}; ids=[]; verts=[]
        for a in v:
            k=tuple(round(x,6) for x in a)
            if k not in unique:unique[k]=len(verts);verts.append(a)
            ids.append(unique[k])
        v=verts;f=[tuple(ids[i] for i in ff) for ff in f]
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(v,[],f);mesh.update()
    if smooth:
        for pp in mesh.polygons:pp.use_smooth=True
    color=mesh.color_attributes.new(name="Wear",type="BYTE_COLOR",domain="CORNER")
    uv=mesh.uv_layers.new(name="Basis")
    for p,d,zz in zip(mesh.polygons,s,u):
        for li,t,tt in zip(p.loop_indices,d,zz):
            q=min(1,max(.36,t));color.data[li].color=(q,min(1,q*.992),min(1,q*.977),1);uv.data[li].uv=tt
    obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj)
    mesh.materials.append(mm[name.split("__")[1]]);obj.select_set(True)
    bpy.context.view_layer.objects.active=obj
for name,q in {"DeskTop":(.424,.883,3.74),"BenchPlane":(0,.883,0),"StationFace":(0,0,-.098)}.items():
    o=bpy.data.objects.new("ClockDetail_"+name,None);bpy.context.collection.objects.link(o)
    o.location=put(q);o.select_set(True)
fbx=OUT/"WF_ClockShopFineProps.fbx"
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={"MESH","EMPTY"},
    axis_forward="-Z",axis_up="Y",apply_unit_scale=True,apply_scale_options="FBX_SCALE_ALL",
    bake_space_transform=True,colors_type="SRGB",use_mesh_modifiers=True,mesh_smooth_type="FACE",
    path_mode="STRIP",embed_textures=False,add_leaf_bones=False,bake_anim=False)
stats={n:sum(len(q)-2 for q in u[1]) for n,u in parts.items()}
assert len(stats)<51 and sum(stats.values())<41500
(OUT/"WF_ClockShopFineProps.geometry.json").write_text(json.dumps({"triangles":stats,"total":sum(stats.values()),
                                                    "anchors":{"DeskTop":[.424,.883,3.74]}},indent=2),encoding="utf-8")
# Stage in edit-friendly local assembly positions; FBX groups are still relative to original pickup points.
for ob in bpy.context.scene.objects:
    if ob.type=="MESH":
        group=ob.name.split("__")[0]
        if group in ('Floor','Roof','Sign'):ob.hide_render=True
        if group in ("Station","Tin","Wood"):
            ob.location=put({"Station":(1.35,.62,.04),"Tin":(2.06,.42,.04),"Wood":(2.59,.42,.04)}[group])
sc=bpy.context.scene
world=bpy.data.worlds.new("Workshop slate");world.use_nodes=True
world.node_tree.nodes.get("Background").inputs[0].default_value=(.41,.42,.49,1);world.node_tree.nodes.get("Background").inputs[1].default_value=.55;sc.world=world
def camera(name,p,q,lens):
    d=bpy.data.cameras.new(name);ob=bpy.data.objects.new(name,d);sc.collection.objects.link(ob)
    ob.location=put(p);ob.rotation_euler=(Vector(put(q))-ob.location).to_track_quat("-Z","Y").to_euler()
    d.lens=lens;return ob
def light(name,p,q,size,energy,c):
    d=bpy.data.lights.new(name,"AREA");ob=bpy.data.objects.new(name,d);sc.collection.objects.link(ob);ob.location=put(p)
    ob.rotation_euler=(Vector(put(q))-ob.location).to_track_quat("-Z","Y").to_euler()
    d.size=size;d.energy=energy;d.color=c
sc.camera=camera("Workbench close, artist",(.66,1.55,-1.15),(-.08,1.05,-.02),52)
camera("Interchangeable clock rims",(1.66,1.14,-1.83),(1.88,.55,0),41)
light("Warm task source",(-.32,1.418,.003),(-.205,.890,-.037),.21,14,(1,.86,.61))
light("Door blue",(.51,1.75,-1.25),(0,.89,0),.84,34,(.65,.79,1))
light("Ambient kicker",(1.86,1.55,-.44),(1.55,.52,.04),.8,27,(1,.84,.68))
sc.render.engine="BLENDER_EEVEE";sc.render.resolution_x=1152;sc.render.resolution_y=720;sc.render.resolution_percentage=100
sc.view_settings.view_transform="AgX"
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"WF_ClockShopFineProps.blend"))
if "--preview" in run_args:
    sc.render.filepath=str(OUT/"Desk_Artist_Check.png")
    bpy.ops.render.render(write_still=True)
print(f"WF_CLOCK_INTERIOR_MODEL_OK {len(stats)} material groups, {sum(stats.values())} triangles, {fbx.stat().st_size} bytes")

