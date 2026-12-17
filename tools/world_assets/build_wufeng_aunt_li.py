# -*- coding: utf-8 -*-
"""雾峰 · 李阿姨家的铁路职工联排。 Coordinates in metres, X across, Y up, Z from lane to track.
Usage: python tools/world_assets/build_aunt_li_print.py OUT_DIR
       blender --background --factory-startup --python tools/world_assets/build_wufeng_aunt_li.py -- OUT_DIR
Offline modelling only. The mesh primitives and FBX colour/axis conventions below are derived
from this project's H01 generator; this generator has no dependencies on H01 scene data, model or materials.
"""
import bpy, math, random, os, json, sys
from math import sin, cos, pi, tau, radians
from mathutils import Vector, Euler, Matrix
from collections import OrderedDict
out=os.path.abspath(sys.argv[sys.argv.index('--')+1])
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
bpy.context.preferences.filepaths.save_version=0
rnd=random.Random(261216)
U=rnd.uniform
pick=rnd.choice
V=Vector
M=OrderedDict()
COL=[]
SMOOTH_FACES={}
angle=math.radians
# Material codes >1 in UV.x; printed matter uses conventional UVs in the first tile.
plain, wood, rust, lime, mud, cloth, net, bulb, stone, tile, shadow, leaf=range(2, 14)
# Surface classes in the existing atlas/vertex-colour material.
old_leaf, dark_iron, step_stone, lapped_steel, cast_enamel=range(24,29)
fired_enamel, dull_metal=30,31
grain='784931'
oak='905f3f'
blackwood='473025'
cut='bc8b56'
dark='29252b'
soot='3a3536'
steel='767675'
chrome='c9c3ad'
brass='ba8748'
roof='4e5064'
blue='4e7991'
olive='777143'
brick='af583d'
blueblack='323c50'
amber='f5b649'
sand='c4ac86'
ox='a54832'
ivory='e7d7b7'
oldwhite='e6d7bd'
charcoal='302c2e'
rubber='27262b'


def color(s):
    if type(s)!=str: return s
    return tuple(int(s[i:i+2], 16)/255 for i in (0, 2, 4))


def tint(c, f): return tuple(max(0, min(1, q*f)) for q in color(c))


def vary(c, f=.1): return tint(c, 1+U(-f, f))



# Smooth only intentional rounded patches; keep plank joints and plaster edges crisp.
# Corner normals are welded per primitive, never by distance alone across the house.
serial=0

def smooth_patch():
    global serial
    serial+=1
    return serial

def ease(t):
    t=max(0.,min(t,1.))
    return t*t*(3.-2.*t)

def blend(a,b,s):
    return a+(b-a)*s

def soft_circ(a,b,r,c,mode=plain,n=14,r2=None,caps=True):
    v,w=V(a),V(b)
    if (v-w).length<1e-5:
        return
    _,u,t=frame(w-v)
    circ=[u*cos(tau*i/n)+t*sin(tau*i/n) for i in range(n)]
    p=[v+r*q for q in circ]
    q=[w+(r if r2 is None else r2)*x for x in circ]
    sg=smooth_patch()
    for j in range(n):
        face((p[j-1],p[j],q[j],q[j-1]),c,mode,sg=sg)
    if caps:
        face(p[::-1],c,mode)
        face(q,c,mode)

def sectional(center,widths,softness,c,mode=wood,rot=0):
    """Model eight beveled sides and a bounded, uneven top; useful at close range."""
    w,h,d=widths
    r=min(softness, .339*min(w,h,d))
    p=V(center)
    orient=axes(rot)
    def ring(y, ew, ed, smooth_corner):
        xy=[(-ew+smooth_corner,-ed),(ew-smooth_corner,-ed),(ew,-ed+smooth_corner),(ew,ed-smooth_corner),(ew-smooth_corner,ed),(-ew+smooth_corner,ed),(-ew,ed-smooth_corner),(-ew,-ed+smooth_corner)]
        return [p+orient@V((a,y,b)) for a,b in xy]
    layers=[ring(-h/2,w/2-r,d/2-r,.37*r),ring(-h/2+r,w/2,d/2,r),ring(h/2-r,w/2,d/2,r),ring(h/2,w/2-r,d/2-r,.37*r)]
    for k,(a,b) in enumerate(zip(layers,layers[1:])):
        for j in range(8):
            shade=1 if k==1 else (1.062 if k==2 else .952)
            face((a[j-1],a[j],b[j],b[j-1]),tint(c,shade),mode)
    face(layers[0][::-1],tint(c,.952),mode)
    face(layers[-1],c,mode)

def hewn_beam(a,b,w,d,c,mode=wood,bevel=.011):
    v,w2=V(a),V(b)
    delta=w2-v
    if delta.length>.0001:
        sectional((v+w2)*.5,(w,delta.length,d),bevel,c,mode,delta.to_track_quat('Y','Z').to_matrix())

def ribbon(points,r,c,mode=cloth,n=7):
    """Continuous cloth seams, wraps and cables with an averaged tangent."""
    if len(points)<2:
        return
    p=[V(q) for q in points]
    rings=[]
    for j,v in enumerate(p):
        axis=(p[min(len(p)-1,j+1)]-p[max(0,j-1)])
        if axis.length<1e-7: axis=V((0,1,0))
        _,u,t=frame(axis)
        rad=r if type(r) in (int,float) else r[j]
        rings.append([v+rad*(u*cos(tau*k/n)+t*sin(tau*k/n)) for k in range(n)])
    sg=smooth_patch()
    for a,b in zip(rings,rings[1:]):
        for j in range(n):
            face((a[j-1],a[j],b[j],b[j-1]),c,mode,sg=sg)


def group(name):
    global vb, fb, cb, tc, sfg
    if name not in M:
        M[name]=([], [], [], [])
        SMOOTH_FACES[name]=[]
    vb, fb, cb, tc=M[name]
    sfg=SMOOTH_FACES[name]


def face(points, c, mode=plain, uv=None, sg=0):
    sfg.append(sg)
    start=len(vb)
    vb.extend(points)
    fb.append(tuple(reversed(range(start, start+len(points)))))
    cb.append(color(c))
    tc.append(uv if uv is not None else [(mode, 0)]*len(points))


def solid(n, x, y, z, w, h, d, yaw=0): COL.append({"id": n, "x": round(x, 4), "y": round(y, 4), "z": round(z, 4), "w": round(w, 4), "h": round(h, 4), "d": round(d, 4), "a": round(yaw, 4)})


def axes(rot):
    if isinstance(rot, Matrix): return rot
    if not isinstance(rot, (list, tuple)): rot=(0, rot, 0)
    return Euler(tuple(radians(a) for a in rot), 'XYZ').to_matrix()


def box(x, y, z, w, h, d, c, mode=plain, rot=0, hit=None):
    v=V((x, y, z))
    r=axes(rot)
    a, b, e=r.col[0]*w*.5, r.col[1]*h*.5, r.col[2]*d*.5
    q=[v-a-b-e, v+a-b-e, v+a+b-e, v-a+b-e, v-a-b+e, v+a-b+e, v+a+b+e, v-a+b+e]
    for t in ((3, 2, 1, 0), (4, 5, 6, 7), (1, 5, 4, 0), (3, 7, 6, 2), (4, 7, 3, 0), (1, 2, 6, 5)): face([q[i] for i in t], c, mode)
    if hit: solid(hit, x, y, z, w, h, d, rot if type(rot) in (int, float) else 0)


def beam(a, b, w, d, c, mode=wood):
    v, w2=V(a), V(b)
    delta=w2-v
    if delta.length<.0001: return
    box(*((v+w2)*.5), w, delta.length, d, c, mode, delta.to_track_quat('Y', 'Z').to_matrix())


def frame(axis):
    a=V(axis).normalized()
    b=a.cross(V((0, 1, 0)) if abs(a.y)<.88 else V((0, 0, 1))).normalized()
    return a, b, a.cross(b)


def cyl(a,b,r,c,mode=plain,n=10,r2=None,caps=True):
    soft_circ(a,b,r,c,mode,n,r2,caps)

def post(x, y, z, r, h, c, mode=plain, n=12, r2=None): cyl((x, y, z), (x, y+h, z), r, c, mode, n, r2)


def tube(points, r, c, mode=plain, n=7):
    for p, q in zip(points, points[1:]): cyl(p, q, r, c, mode, n)


def lathe(x, y, z, profile, c, mode=plain, n=16):
    for (a, b), (d, e) in zip(profile, profile[1:]): cyl((x, y+a, z), (x, y+d, z), b, c, mode, n, e, False)
    post(x, y+profile[-1][0]-.002, z, profile[-1][1], .002, c, mode, n)


def hoop(center, axis, r, t, c, mode=plain, n=16, m=6, s=0, e=tau, scale=1):
    v=V(center)
    sg=smooth_patch()
    a, b, d=frame(axis)
    prev=None
    for i in range(n+1):
        u=s+(e-s)*i/n
        normal=b*cos(u)+d*sin(u)
        pivot=v+r*(b*cos(u)+d*sin(u)*scale)
        q=[pivot+t*(normal*cos(tau*j/m)+a*sin(tau*j/m)) for j in range(m)]
        if prev:
            for j in range(m): face([prev[j-1], q[j-1], q[j], prev[j]], c, mode, sg=sg)
        prev=q


def reflector_shade(center, up, radius, height, paint, n=22):
    # Folded metal, a cream inner reflector and a separately sunk bulb. The
    # local shader's light source and aim use this same mouth center and axis.
    P=V(center)
    a,b,d=frame(up)
    def point(t): return P+a*(t*height)
    for lo,hi,r1,r2 in [(0,.08,.99,1),(.08,.18,1,.955),(.18,.71,.955,.602),
                         (.71,.965,.602,.304),(.965,1,.304,.287)]:
        soft_circ(point(lo),point(hi),r1*radius,paint,cast_enamel,n,r2*radius,False)
    for lo,hi,r1,r2 in [(0,.113,.941,.941),(.113,.65,.941,.575),(.65,.875,.575,.243)]:
        soft_circ(point(lo),point(hi),r1*radius,'ae9b78',fired_enamel,n,r2*radius,False)
    ring_flange(P,a,radius*.999,radius*.938,.0055,'8b846e',dull_metal,n)
    soft_circ(point(.824),point(.977),radius*.225,'5b5447',dull_metal,n,radius*.220)
    B=point(.028)
    oval(B.x,B.y,B.z,radius*.438,radius*.322,radius*.438,'e6d4b3',bulb,14,7)


def oval(x, y, z, w, h, d, c, mode=plain, n=10, lat=6, rot=0):
    sg=smooth_patch()
    center=V((x, y, z))
    r=axes(rot)
    prev=None
    for i in range(lat+1):
        a=pi*(i/lat-.5)
        row=[center+r@V((w*.5*cos(a)*cos(tau*j/n), h*.5*sin(a), d*.5*cos(a)*sin(tau*j/n))) for j in range(n)]
        if prev:
            for j in range(n):
                if i==1: face((prev[j], row[j-1], row[j]), c, mode, sg=sg)
                elif i==lat: face((prev[j-1], row[j], prev[j]), c, mode, sg=sg)
                else: face((prev[j-1], row[j-1], row[j], prev[j]), c, mode, sg=sg)
        prev=row


def patch(x, y, z, w, d, c, mode=shadow, n=13, rough=.12):
    points=[]
    for j in range(n):
        r=1+U(-rough, rough)
        points.append((x+cos(tau*j/n)*w*.5*r, y, z+sin(tau*j/n)*d*.5*r))
    for j in range(n): face([(x, y, z), points[j], points[j-1]], c, mode)


def printcard(idx, center, right, up, c='ffffff', s0=0, s1=1, t0=0, t1=1):
    # right and up as seen by reader. Each cell has 3px bleed for mip safety.
    p=V(center)
    u=V(right)*.5
    v=V(up)*.5
    i=idx%4
    j=idx//4
    def atlas(s, t): return ((i+.007+.986*s)/4, (3-j+.007+.986*t)/4)
    face([p-u-v, p+u-v, p+u+v, p-u+v], c, uv=[atlas(s0, t0), atlas(s1, t0), atlas(s1, t1), atlas(s0, t1)])


def panel(i, x, y, z, w, h, which='front', c='ffffff'):
    right={'front': (w, 0, 0), 'back': (-w, 0, 0), 'right': (0, 0, w), 'left': (0, 0, -w)}
    printcard(i, (x, y, z), right[which], (0, h, 0), c)


def fabric(func, n, m, c, mode=cloth, atlas=-1):
    sg=smooth_patch()
    for i in range(n):
        for j in range(m):
            coords=[(i/n, j/m), ((i+1)/n, j/m), ((i+1)/n, (j+1)/m), (i/n, (j+1)/m)]
            uv=[((atlas%4+.006+.988*u)/4, (3-atlas//4+.006+.988*v)/4) for u, v in coords] if atlas>=0 else None
            if mode==net: uv=[(20+u,v) for u,v in coords]
            face([func(u, v) for u, v in coords], c, mode, uv, sg=sg)


def ring_flange(mid, axis, ro, ri, half, color0, code=19, n=20):
    v=V(mid);a,u,t=frame(axis)
    n=min(n,13 if ro<.045 else (16 if ro<.120 else 21))
    C=[u*cos(tau*j/n)+t*sin(tau*j/n) for j in range(n)]
    shape=lambda d,r:[v+d*a+q*r for q in C]
    A=shape(-half,ro); B=shape(half,ro); U0=shape(-half,ri); U1=shape(half,ri)
    # Make the bore open rather than painting a black disk over its surface.
    outer=smooth_patch(); inner=smooth_patch()
    for j in range(n):
        k=j-1
        face((A[k],A[j],B[j],B[k]),tint(color0,.79),code,sg=outer)
        face((U0[k],U1[k],U1[j],U0[j]),tint(color0,.55),code,sg=inner)
        face((B[k],B[j],U1[j],U1[k]),color0,code)
        face((A[k],U0[k],U0[j],A[j]),tint(color0,.92),code)


# -------------------------------------------------------------------------------
# House-specific materials. UV0.x=2.. n for local physical finishes, or atlas UV.
masonry,paver,limed,metal,pine,enamel,cement,mirror,porcelain,rope,calico = range(32,43)
entry_paint, threshold_wear, working_wood, fittings, well_lime, well_leaf = range(44,50)
umber='875039';walnut='73442f';nut='976041';honey='ae714c';trim='e6d3b6';pearl='f4e7d2'
plaster='e3cfc7';wainscot='8399af';skirt='70676b';graphite='37343a';ink='1f2631'
navy='293357';cobalt='3a5691';sienna='b2573d';iron='443f3f';steel='a49c88';brass='c89953'
bay=5.68;D=-1.65;F=3.13;P=6.12;B=9.34;inX=2.736;hi=2.86;Gate=.83
def soft(x,y,z,w,h,d,c=oak,mode=wood,r=.01,rot=0):
    sectional((x,y,z),(w,h,d),r,c,mode,rot)
def wire(pts,s,col,m=metal,n=5):
    ribbon(pts,s,col,m,n)
def curved(a,b,ctrl,r,c,m=metal,n=8):
    a,b,ctrl=V(a),V(b),V(ctrl)
    wire([a*(1-t/n)**2+ctrl*(2*t/n*(1-t/n))+b*(t/n)**2 for t in range(n+1)],r,c,m)
def link(a,b,r,c,m=metal,n=7):cyl(a,b,r,c,m,n,caps=False)
def br(a,b,w,d,c,m=wood):beam(a,b,w,d,c,m)
def strip(name,x0,x1,z0,z1,y0,y1,col,mode=lime,contact=True):
    box((x0+x1)*.5,(y0+y1)*.5,(z0+z1)*.5,x1-x0,y1-y0,z1-z0,col,mode,hit=name if contact else None)
def disk(x,y,z,r,d,c,code=metal,n=10):
    cyl((x,y,z+d*.5),(x,y,z-d*.5),r,c,code,n)
def knob(x,y,z,r=.014,c=brass):
    disk(x,y,z,r,r*.76,c,metal)
def bridge(pts,c,m=plain):
    for l,r in zip(pts,pts[1:]):face((l[0],l[1],r[1],r[0]),c,m)
def sethinges(x,y,z,sz=1):
    for yo in (.28,1.89):
        for j in range(3):post(x,y+yo+j*.036,z,.013*sz,.032,'524440',metal,8)
def bevelplate(x,y,z,w,h,d,c,mode=metal,rad=.02):
    soft(x,y,z,w,d,h,c,mode,rad,(90,0,0))
def axispos(x,z,ang=0):
    a=axes(ang);return lambda i,y,k:V((x,y,z))+a@V((i,0,k))
def wall_with_openings(label,front,left,right,holes,outer=True):
    tint1='b65b42' if outer else 'd6bfb3';mode=masonry if outer else lime
    z0,z1=front-.09,front+.09
    def piece(a,b,y,Y):
        if b-a<.001 or Y-y<.001:return
        strip(label,a,b,z0,z1,y,Y,tint1,mode)
    start=left
    for x,w,s,t in sorted(holes):
        piece(start,x-w*.5,0,hi);piece(x-w*.5,x+w*.5,0,s);piece(x-w*.5,x+w*.5,t,hi)
        start=x+w*.5
    piece(start,right,0,hi)
def skin(x1,x2,z1,z2,bot=0,top=hi):
    for y0,y1,co in ((.02,.123,skirt),(.123,1.02,wainscot),(1.02,hi,plaster)):
        y0=max(bot,y0);y1=min(top,y1)
        if y1-y0>0:strip('Lime',x1,x2,z1,z2,y0,y1,co,lime,False)
def wall_skin(z,l,r,holes):
    p0=l
    for x,w,s,t in sorted(holes):
        skin(p0,x-w/2,z-.006,z+.006)
        if s>0:skin(x-w/2,x+w/2,z-.006,z+.006,0,s)
        skin(x-w/2,x+w/2,z-.006,z+.006,t)
        p0=x+w/2
    skin(p0,r,z-.006,z+.006)
def arch(x,w,h):
    pieces=int(w/.139);step=w/pieces
    def e(u):return .094*(1-u*u)
    for j in range(pieces):
        a=(j+.5)*2/pieces-1
        box(x+w*.5*a,h+e(a)+.068,F-.109,step*.966,.144,.050,vary('cc6748',.118),tile,(0,0,-a*13))
    br((x-w*.47,h-.012,F-.118),(x+w*.47,h-.012,F-.118),.039,.057,'91563a',wood)
def exterior_architecture():
    group('01_PartyWalls_ThreeUnits')
    # Physical grade pad. The trailing edge remains one metre clear of the platform.
    box(0,-.33,4.85,17.32,.624,9.34,'978270',stone,hit='Foundation')
    box(0,-.044,1.66,5.72,.088,2.96,'bd775c',paver,hit='Yard')
    for side in (-1,1):
        box(side*5.745,-.072,1.66,5.83,.12,2.96,'938259',mud,hit='Garden')
        if side>0:
            box(side*5.68,1.421,6.21,4.016,2.842,6.13,'a3533b',masonry)
        else:
            box(-6.492,1.421,6.21,2.392,2.842,6.13,'a3533b',masonry)
            box(-4.099,1.421,3.344,2.418,2.842,.374,'a3533b',masonry)
            box(-4.10,1.421,7.558,2.412,2.842,3.43,'a3533b',masonry)
        solid('SealedUnit',side*5.68,1.42,6.22,5.56,2.84,6.28)
        for z in (F,B):box(side*5.68,1.43,z,5.68,hi,.18,'bb5c3f',masonry)
        x=side*8.50
        box(x,1.422,6.23,.17,2.843,6.46,'a65540',masonry)
        face([(x+.085*side,hi-.025,F-.09),(x+.085*side,4.13,6.23),(x+.085*side,hi-.025,B+.09)],'a75540',masonry)
        box(side*5.68,.112,F-.100,5.70,.215,.115,'756b61',stone)
    # Break in the dark stepped plinth for the real entrance.
    for a,b in [(-2.84,D-.60),(D+.60,2.84)]:box((a+b)/2,.108,F-.123,b-a,.212,.078,'89725f',stone)
    aperture=[(D,1.11,0,2.365),(.84,1.61,.902,2.23)]
    wall_with_openings('Front',F,-2.84,2.84,aperture)
    wall_skin(F+.094,-inX,inX,aperture)
    rear=[(.38,1.54,.902,2.47)]
    wall_with_openings('Rear',B,-2.84,2.84,rear)
    wall_skin(B-.094,-inX,inX,rear)
    wall_with_openings('RoomDivision',P,-inX,inX,[(1.174,1.45,0,2.36)],False)
    wall_skin(P-.094,-inX,inX,[(1.174,1.45,0,2.36)])
    wall_skin(P+.094,-inX,inX,[(1.174,1.45,0,2.36)])
    box(2.829,1.43,6.2,.18,hi,6.3,sienna,masonry,hit='PartyWallEast')
    skin(2.727,2.743,F+.07,B-.07)
    # A short high-sided air-well behind the sealed bay; no window opens into an occupied room.
    for zi,zj,b,t in [(F+.069,3.62,0,hi),(3.62,5.29,0,.909),(3.62,5.29,2.422,hi),(5.29,B-.07,0,hi)]:
        strip('PartyWallWest',-2.92,-2.734,zi,zj,b,t,sienna,masonry)
        skin(-2.743,-2.725,zi,zj,b,t)
    solid('SewingWindow',-2.801,1.616,4.45,.078,1.57,1.71)
    box(0,-.038,6.25,5.54,.14,6.14,'a59890',cement,hit='HallAndBedroomFloor')
    box(0,2.86,6.25,5.6,.118,6.31,'d9caba',lime,hit='Ceiling')
    for pc in (-1.74,-.05,1.64):box(pc,2.792,6.23,.062,.031,6.16,'c1ad9e',limed)
    for x,w,h in [(D,1.21,2.364),(.84,1.75,2.238)]:
        arch(x,w,h)
        for side in (-bay,bay):arch(x+side,w,h)
    # Heel stones, threshold and a two-centimetre step for small avatars.
    soft(D,.006,2.89,1.286,.024,.452,'d8bfa3',threshold_wear,.009)
    solid('ThresholdStone',D,.008,2.95,1.266,.020,.546)
    soft(D,.025,F,1.094,.012,.188,'b68a5d',working_wood)
    # The repainted timber lip sits in the stone; use shallow grooves, not step-blocking decorations.
    for j in range(7):
        u=(j-3)*.102+.012*sin(j*21.59)
        h=.0019+.0008*cos(j*19.221)
        a=D+u
        face(((a-.038,.0184,2.818),(a+.002,.0187,2.904),
              (a+.047,.0184,2.978),(a-.012,.0185,2.895)),tint('ab957d',.953+h*12),threshold_wear)
    for x in (-.925,1.40):
        box(x,.018,F-.33,.025,.014,.03,'b68a71',stone)
    for i in range(21):box(-2.756+i*.275,.009,.23,.268,.034,.135,vary('af967e',.095),stone)
def well_leaf_shape(base,delta,width,c,tilt):
    p=V(base); d=V(delta)
    across=V((.23*sin(tilt),-.59*d.z,.59*d.y)).normalized()*width
    belly=p+d*.54+V((.014,0,0))
    a=[(0,0),(.17,.44),(.35,.82),(.49,.73),(.66,.61),(.83,.35),
       (1,0),(.79,-.32),(.65,-.69),(.44,-.81),(.27,-.64),(.12,-.28)]
    rim=[p+d*t+across*w+V((.006*w*w-.021*abs(w)+.009*sin(t*pi),0,0)) for t,w in a]
    sg=smooth_patch()
    for j in range(len(rim)):
        face((belly,rim[j-1],rim[j]),tint(c,1.+(.075 if j>6 else -.029)),well_leaf,sg=sg)
    link(p+V((.016,0,0)),p+d*.751+V((.012,0,0)),.00165,tint(c,1.16),well_leaf,4)

def west_airwell():
    # Interior-only recess inside the closed western bay. The old facade and
    # rail-facing elevation are not moved. Stand/seated rays read three depths:
    # near wooden jamb / trained vine, open air, recessed lime over old brick.
    group('28_WestLightwell')
    box(-4.09,-.012,4.665,2.498,.058,2.001,'7b7465',step_stone)
    # Two different-aged sections meet at the rear return, with the wall set
    # back a whole metre past the near leaves instead of directly behind glass.
    box(-5.28,1.445,4.223,.097,2.918,1.381,'afa391',well_lime)
    box(-5.34,1.652,5.324,.128,3.348,.912,'bba991',well_lime)
    box(-5.21,.267,4.223,.053,.489,1.386,'837965',masonry)
    box(-5.25,.198,5.331,.064,.361,.918,'a28a70',masonry)
    soft(-5.218,1.039,4.216,.095,.033,1.322,'a09279',stone,.012)
    box(-5.28,2.923,4.221,.171,.058,1.396,'a29988',stone)
    box(-5.33,3.322,5.324,.205,.063,.93,'9a9382',stone)
    box(-4.14,1.43,3.555,2.504,2.861,.107,'b5a489',well_lime)
    box(-4.171,1.58,5.776,2.516,3.231,.083,'a69a82',well_lime)
    # Gentle inside depth edge. This jamb belongs to the vacant unit, not a
    # curtain edge or a fake silhouette painted on the glazing.
    soft(-5.153,1.327,4.882,.181,2.685,.137,'988b73',well_lime,.018)
    br((-3.439,.026,5.511),(-3.493,2.938,5.431),.047,.058,'6f5541',pine)
    br((-3.533,2.715,5.434),(-3.546,2.799,4.813),.036,.046,'76624d',pine)
    seed=random.Random(192613)
    u=seed.uniform
    for zz in (3.77,4.09,4.44,4.842,5.221,5.56):
        soft(-4.444+u(-.089,.036),.015,zz,.404,.032,.276,'9b9179',stone,.006,u(-8.7,8.7))
    for i,(xx,zz,wide) in enumerate(((-3.511,5.375,.46),(-4.943,4.807,.51),(-4.872,3.864,.37))):
        soft(xx,.059,zz,wide,.107,.53,'766f51',mud,.014)
        for j in range(7 if i else 5):
            a=u(0,tau)
            l=u(.155,.319)
            q=V((xx+u(-.06,.06),.085,zz+u(-.078,.078)))
            well_leaf_shape(q,(cos(a)*l,u(.08,.241),sin(a)*l),u(.027,.05),seed.choice(['69764d','64744e','798459']),u(.2,1.0))

    for j,(x0,z0,h,sx,sz) in enumerate(((-3.608,5.39,3.11,-.121,-.804),
          (-4.963,3.90,2.79,.104,.496),(-4.842,5.226,3.33,.292,-.722))):
        def stem(t):
            return V((x0+sx*t+.113*sin(4.21*t+j),.072+h*t,z0+sz*t+.121*sin(t*6.21-j*.31)))
        wire([stem(k/23) for k in range(24)],[.010-.007*k/23 for k in range(24)],
             '655639',pine,6)
        for k in range(11):
            t=(k+1.1)/13.15
            a=stem(t)
            side=-1 if (k+j)%2 else 1
            c=a+V((u(-.075,.13),.144,side*u(.072,.171)))
            b=a+V((u(-.171,.218),u(.202,.457),side*u(.18,.413)))
            curved(a,b,c,.0031,'725d43',pine,5)
            count=3 if j==0 else (5 if 3<=k<=7 else 3)
            for ii in range(count):
                f=(ii+.78)/(count+.93)
                pos=(1-f)**2*a+2*f*(1-f)*c+f*f*b
                w=u(.033,.084) if j==0 else u(.049,.099)
                vec=(u(-.083,.136),u(.034,.174),side*u(.083,.221))
                well_leaf_shape(pos,vec,w,seed.choice(['646d43','718450','7d8b56','8e9867','5c734a','748553']),u(.2,1.1))

def roof_tiles():
    group('02_TerracottaRoof')
    def tilepoint(x,t,side,y=.0):
        return V((x,2.823+1.37*t+.031*sin(pi*t)-.025*cos(x*.47)+y,6.23+side*(3.391*(1-t))))
    for side in (-1,1):
        rows=10
        for j in range(rows):
            p=.304
            for i in range(57):
                x0=-8.66+i*p
                tone=pick(['ac5740','b05b41','bf6c49','a3573b','b66345','ab6040'])
                low=j/rows+U(-.0035,.0025)
                high=low+.103
                # The profile is a shallow pan and a raised rolled-over seam.
                curve=[(0,.009),(.18,0),(.52,.002),(.70,.019),(.806,.043),(.915,.036),(1,.009)]
                over_slot=side<0 and 12<=i<=18 and 3<=j<=7
                # Keep tile continuity from the street, leaving a narrow cross-vented opening under the lift.
                # Like a retained patch of roof over a lightwell, its ends do not project past the ridge/eave.
                rise=.213 if over_slot else 0.
                if over_slot:tone=tint(tone,.958)
                f=lambda x,y:tilepoint(x0+x*p,low,side,y+.034+rise)
                g=lambda x,y:tilepoint(x0+x*p,high,side,y+rise)
                front=[f(a,b) for a,b in curve]
                top=[g(a,b) for a,b in curve]
                for k in range(1,len(curve)):
                    face((front[k-1],front[k],top[k],top[k-1]),tint(tone,[.909,.97,1.08,1.09,1.,.88][k-1]),tile)
                    face((front[k-1],front[k],front[k]+V((0,-.024,0)),front[k-1]+V((0,-.024,0))),tint(tone,.65),tile)
        # Keep the eave and ridge unbroken; pierce only the recessed west lightwell's roof.
        x0,x1,t0,t1=-5.013,-2.884,.296,.801
        strips=[(-8.66,8.66,0,1)] if side>0 else [(-8.66,x0,0,1),(x1,8.66,0,1),(x0,x1,0,t0),(x0,x1,t1,1)]
        for l,r,a,b in strips:
            face([tilepoint(l,a,side,-.057),tilepoint(r,a,side,-.057),
                  tilepoint(r,b,side,-.057),tilepoint(l,b,side,-.057)],'714332',wood)
        if side<0:
            for l,r,a,b in ((x0,x0,t0,t1),(x1,x1,t0,t1),(x0,x1,t0,t0),(x0,x1,t1,t1)):
                br(tilepoint(l,a,side,.037),tilepoint(r,b,side,.037),.059,.058,'777873',metal)
                br(tilepoint(l,a,side,.187),tilepoint(r,b,side,.187),.075,.065,'795e4d',wood)
            for x in (x0+.039,x1-.031):
                for t in (t0+.052,t1-.058):
                    br(tilepoint(x,t,side,-.112),tilepoint(x,t,side,.237),.073,.073,'766051',wood)
            # Only a few cleats; neither the ridge nor the eave face is cut.
            for t in (t0+.078,(t0+t1)*.5,t1-.09):
                br(tilepoint(x0,t,side,.190),tilepoint(x1,t,side,.190),.073,.061,'765746',wood)
        br(tilepoint(-8.65,0,side,-.050),tilepoint(8.65,0,side,-.050),.09,.11,'714331')
        for x in (-8.515,-2.84,2.84,8.515):
            for j in range(9):
                a=tilepoint(x,j/9,side,.10);b=tilepoint(x,(j+.998)/9,side,.102)
                br(a,b,.166,.153,vary('c8af92',.052),stone)
            soft(x,2.754,6.23+side*3.29,.204,.226,.247,'b69b80',stone)
            soft(x,2.593,6.23+side*3.183,.15,.204,.18,'997a62',stone)
        for j in range(49):
            x=j*.35-8.40;br(tilepoint(x,-.011,side,-.084),tilepoint(x,.11,side,-.098),.069,.077,'714432')
    for j in range(47):
        x=-8.69+.368*j
        cyl((x,4.215,6.23),(x+.37,4.215,6.23),.082,vary('ce6744',.08),tile,9,.071)
    for x in (-3.83,.441,5.19):
        box(x,4.268,5.922,.489,.664,.473,'b9553e',masonry)
        for y,di,co in ((4.601,.557,'9f422a'),(4.636,.583,'d26c48')):soft(x,y,5.922,di,.049,di,co,tile)
        box(x,4.662,5.922,.372,.013,.342,'4b3836',stone)
def shutter(x,w,s,t):
    z=F-.143
    h=t-s
    for u in (-1,1):box(x+u*(w/2+.012),s+h/2,z,.084,h+.083,.088,'563f35',wood)
    box(x,t-.015,z,w+.12,.10,.091,'56463c',wood)
    count=math.ceil(w/.172)
    for i in range(count):
        box(x-w*.5+(i+.5)*w/count,s+h*.5,z+U(-.006,.006),w/count-.006,h,.044,vary('605245',.155),pine)
    if s>.4:soft(x,s-.017,z-.024,w+.23,.13,.271,'ceb299',stone)
    for j in range(3):
        slope=pick([.19,-.23,.21]) if s else [-.39,.39,-.22][j]
        y=s+h*([.18,.52,.85][j] if s else [.50,.51,.27][j])
        if s==0 and j==2 and x>0:continue
        a=V((x-w*.56+U(-.038,.04),y-.5*w*slope,z-.057-j*.039))
        b=V((x+w*.56+U(-.043,.025),y+.5*w*slope,z-.06-j*.039))
        a1=(b-a)
        rz=math.degrees(math.atan2(a1.y,a1.x))
        p=(a+b)*.5
        soft(*p,a1.length,.171,.036,vary('997057',.11),wood,.008,(0,0,rz))
        for k in (.056,.153,.87,.952):
            point=a.lerp(b,k)+V((0,U(-.047,.047),-.020))
            knob(*point,.012,iron)
        for k in range(6):
            sw=U(.042,.56);t=U(-.067,.067)
            line0=a.lerp(b,sw)+V((0,t,-.0198))
            line1=a.lerp(b,sw+U(.02,.26))+V((0,t+.001,-.0198))
            face((line0,line1,line0+V((0,.006,0))),pick(['75533f','b78c64']),wood)
def glazing(x,z,w,y0,y1,side=False,transom=False):
    # A single thin sheet per opening, fitted *inside* the original wooden rebates.
    # PaintAndPrint contains per-pane 0..1 UVs so glass ageing respects the edges.
    p=axispos(x,z,-90 if side else 0)
    h=y1-y0;mid=(y0+y1)*.5
    if transom:
        cols=[(-w*.5,-w/6-.008),(-w/6+.008,w/6-.008),(w/6+.008,w*.5)]
        rows=[(y0,y1)]
    else:
        cuts=[(-w*.5+.025,-.242*w-.007),(-.242*w+.007,-.028),
               (.028,.242*w-.007),(.242*w+.007,w*.5-.025)]
        cols=cuts
        rows=[(y0+.026,mid-.037),(mid-.015,mid+.237*h-.014),(mid+.237*h+.014,y1-.022)]
    group('29_ClearGlazing')
    for i,(u,v) in enumerate(cols):
        for j,(l,t) in enumerate(rows):
            age=((i*37+j*19+int((x+9)*81))%97)/97
            face([p(u,l,.017),p(v,l,.017),p(v,t,.017),p(u,t,.017)],
                 (.17+.79*age,.37+(len(rows)-1-j)*.13,.53),uv=[(0.,0.),(1.,0.),(1.,1.),(0.,1.)])
    group('03_OldWhiteJoinery')

def window(x,z,w,y0,y1,side=False,lace=True):
    p=axispos(x,z,-90 if side else 0);rot=-90 if side else 0
    h=y1-y0;mid=(y1+y0)*.5
    def sl(u,y,v,W,H,D,col=trim):soft(*p(u,y,v),W,H,D,col,limed,.006,rot)
    for sign in (-1,1):
        sl(sign*w*.5,mid,0,.08,h+.088,.196)
        sl(.242*w*sign,mid,.014,.032,h-.021,.053)
        sl(0,mid+sign*h*.49,0,w+.118,.081,.197)
    sl(0,mid,0,.067,h,.102)
    sl(0,mid+h*.237,0,w,.042,.075);sl(0,mid-.025,0,w,.035,.074)
    sl(0,y0-.038,0,w+.263,.116,.356,'d6b998')
    a=p(.016,mid+.041,.064);b=p(-.019,mid-.033,.068)
    link(a,b,.012,brass)
    if not side:solid('Glass',x,mid,z,w,h,.046)
    glazing(x,z,w,y0,y1,side)
    if not lace:return
    group('16_LaceWindowsAndTable')
    q=-1 if z>8 or side else 1
    # Cafe curtains below the meeting rail with gathered looping ribbon and a scalloped hem.
    dist=q*.143
    link(p(-w*.52,mid+.036,dist),p(w*.52,mid+.036,dist),.011,brass)
    for sign in (-1,1):
        def body(u,v):
            drape=.038*sin(u*5*tau+.2)+.009*cos(u*10*tau+.4)
            hem=.033*cos(4*tau*u)
            return p(sign*(.029+(w*.472+.028*v)*u),mid-.017-v*(h*.399+hem),dist+drape*q+q*.023*v)
        fabric(body,40,7,'e0d3bd',cloth,10)
        for j in range(8):
            a=body((j+.5)/8,0)
            bb=a.copy();bb.y=mid+.047;wire([a,bb],.010,'e8d5bd',cloth)
        wire([body(t/38,1) for t in range(39)],.005,'f0dec8',cloth)
    group('03_OldWhiteJoinery')
def doorframe(x,z,w,yTop,transom=False):
    for sign in (-1,1):
        soft(x+sign*(w/2),.031+yTop/2,z,.078,yTop+.054,.223,trim,limed)
        soft(x+sign*(w/2+.043),.031+yTop/2,z-.119,.051,yTop+.062,.026,'c5ab8b',limed)
    soft(x,yTop,z,w+.17,.086,.245,trim,limed)
    if transom:
        soft(x,2.068,z,w,.07,.123,trim,limed)
        for s in (-1,1):box(x+s*w/6,2.201,z,.032,.254,.068,trim,limed)
def doorleaf(x,z,w,start=False):
    finish=entry_paint if start else limed
    for j in range(8):
        a=x-w*.5+(j+.5)*(w/8)
        box(a,1.033,z,w/8-.0027,1.991,.052,vary('ead8bf',.039 if start else .052),finish)
        for k in range(2):
            u=U(.006,.029);height=U(.016,.145)
            t=a+U(-.041,.041)
            if not start:face(((t-u,.039,z-.027),(t+u,.039,z-.027),(t,.039+height,z-.027)),'aa7d52',pine)
    for sign in (-1,1):
        soft(x+sign*(w*.5-.047),1.04,z,.09,1.996,.071,trim,finish)
        soft(x,1.031+sign*.955,z,w,.093,.081,trim,finish)
    soft(x,1.052,z,w,.106,.083,'decaad',finish)
    if not start:sethinges(x-w*.5,.037,z+.036)
    else:
        hinge=x-w*.5+.006
        for y in (.277,1.876):
            bevelplate(hinge+.040,y,z+.036,.087,.107,.012,'514b42',fittings,.008)
            for o in (-1,1):
                disk(hinge+.067,y+o*.034,z+.045,.0066,.0033,'8c7f66',fittings,10)
                soft(hinge+.067,y+o*.034,z+.047,.010,.0014,.0008,'51413b',fittings,.00022,(0,0,o*33))
            post(hinge,y+.060,z+.044,.011,.019,'8e7c5f',fittings,10)
            for j in range(3):post(hinge,y-.029+.034*j,z+.044,.0117,.0313,'544e47',fittings,11)
            post(hinge,y-.061,z+.044,.011,.020,'72624f',fittings,10)
    metalx=x+w*.5-.127
    for sign in (-1,1):
        bevelplate(metalx,.967,z+sign*.044,.064,.155,.022,'816038',fittings)
        wire([(metalx,1.012,z+sign*.050),(metalx,1.014,z+sign*.103),
              (metalx-.029,1.015,z+sign*.109),(metalx-.116,1.016,z+sign*.105),
              (metalx-.142,1.019,z+sign*.096)],.012,'ad8753',fittings,9)
        disk(metalx,.935,z+sign*.06,.012,.006,'9c8057',fittings)
        soft(metalx,.933,z+sign*.064,.006,.014,.002,'483e38',fittings,.002)
        if start:
            for k in (-1,1):disk(metalx,.968+k*.057,z+sign*.058,.0049,.002,'bd9e72',fittings,8)
    if start:
        # Small latch tongue on the moving edge; flush with the existing leaf's contact shape.
        soft(x+w*.5-.008,1.002,z,.022,.051,.022,'685344',fittings,.004)
        soft(x+w*.5-.009,1.001,z,.019,.024,.020,'a98657',fittings,.003)
    if start:solid('EntryLeaf',x,1.026,z,w,1.989,.077)
def architecture():
    exterior_architecture()
    roof_tiles()
    group('03_OldWhiteJoinery')
    for side in (-bay,bay):
        shutter(side+D,1.125,0,2.30)
        shutter(side+.84,1.49,.929,2.252)
        for j in range(6):box(side+.35+j*.186,1.60,B+.109,.182,1.35,.066,vary('786350'),pine)
        for j in (-1,1):box(side+.81,1.59+j*.373,B+.151,1.345,.154,.035,'9a795a',wood,(0,0,11*j))
    window(.84,F,1.61,.902,2.23)
    window(.38,B,1.54,.902,2.47)
    window(-2.700,4.455,1.67,.909,2.422,True)
    doorframe(D,F,1.11,2.365,True)
    # Fixed mortise strike, local to this occupied entry.
    xx=D+.532
    for yy in (.933,1.073):
        soft(xx,yy,F-.004,.011,.035,.067,'716555',fittings,.003)
        cyl((xx-.007,yy,F-.010),(xx-.012,yy,F-.010),.0044,'9d825f',fittings,8)
    for zz in (F-.032,F+.021):soft(xx,1.003,zz,.012,.104,.013,'6b5645',fittings,.003)
    soft(xx+.004,1.003,F-.004,.009,.074,.049,'49392f',fittings,.003)
    doorframe(1.174,P,1.45,2.36)
    doorframe(-.802,P-.159,1.114,2.391,True)
    box(-.802,2.209,P-.174,1.035,.236,.04,'787477',enamel)
    for u in (-.186,.186):box(-.802+u,2.211,P-.196,.027,.254,.053,trim,limed)
    glazing(D,F+.044,1.042,2.11,2.326,False,True)
    doorleaf(-.802,P-.190,1.022)
    group('04_FrontLeaf')
    doorleaf(D,F-.009,1.018,True)


def fence_one(start,end,high= .863,gate=False):
    a=V((start[0],0,start[1]));b=V((end[0],0,end[1]))
    axis=b-a;L=axis.length;axis.normalize()
    n=max(1,int(L/(.083 if gate else .116)))
    for j in range(n):
        at=a.lerp(b,(j+.5)/n)
        h=high+U(-.048,.038);tone=vary(pick(['c89354','cfa364','b7854e','cfad69']),.075)
        tip=at+V((U(-.012,.012),h,U(-.012,.012)))
        r=U(.022,.030)
        cyl(at,tip,r,tone,pine,6,r*.94,False)
        post(tip.x,h-.005,tip.z,r*.954,.005,'e2be78',pine,6)
        for k in range(2):
            t=(k+.5)/2+U(-.071,.062)
            cyl(at.lerp(tip,t),at.lerp(tip,t+.014),r*1.075,tint(tone,.80),pine,6,caps=False)
    for h in (.20,.724):
        o=V((.032*axis.z,h,-.032*axis.x));link(a+o,b+o,.035,'dcae64',pine)
    span=1 if gate else max(1,int(L//.99))
    for j in range(span+1):
        q=a.lerp(b,j/span)
        post(q.x,0,q.z,.051,high+.061,'c49656',pine,8)
        for yy in (.20,.724):
            for dy in (-.021,.009,.023):hoop((q.x,yy+dy,q.z),(0,1,0),.065,.009,'8d6140',rope,8,4)
    if gate:
        link(a+V((.022,.223,-.040)),b+V((-.022,.706,-.040)),.035,'e2b872',pine)
        for y in (.194,.73):
            box(a.x+.084,y,a.z-.065,.203,.037,.013,'644d38',metal)
            knob(a.x+.148,y,a.z-.076,.011,iron)
        wire([(b.x-.08,.761,b.z-.069),(b.x-.063,.683,b.z-.12),(b.x+.119,.684,b.z-.129),(b.x+.137,.759,b.z-.08)],.009,iron)
    solid('GardenLeaf' if gate else 'Bamboo',(a.x+b.x)*.5,.426,(a.z+b.z)*.5,abs(a.x-b.x)+.085,.852,abs(a.z-b.z)+.085)
def chalk():
    # Stuttering chalk edges follow individual paver setts.
    def stroke(points):
        for k in range(len(points)-1):
            a,b=points[k:k+2];steps=max(2,int(math.dist(a,b)/.043))
            def q(t):return V((.098+a[0]+(b[0]-a[0])*t,.0024,.775+a[1]+(b[1]-a[1])*t))
            v=q(1)-q(0);rad=V((v.z,0,-v.x)).normalized()
            e=[]
            for i in range(steps+1):
                p=q(i/steps)+rad*U(-.005,.005)
                e.append((p+rad*U(.007,.014),p-rad*U(.005,.012)))
            bridge(e,vary('f8ead2',.043),plain)
    for i in range(5):
        z=i*.313;w=.338 if i%2 else .174
        stroke([(-w,z),(w,z),(w,z+.313),(-w,z+.313),(-w,z)])
        if i%2:stroke([(0,z),(0,z+.313)])
    stroke([(.372*cos(i*pi/22),1.57+.294*sin(i*pi/22)) for i in range(23)])
    stroke([(-.37,1.57),(.37,1.57)])
    stroke([(-.054,.196),(0,.244),(0,.089),(-.043,.091),(.056,.091)])
    stroke([(-.238,.520),(-.187,.557),(-.115,.529),(-.215,.397),(-.108,.397)])
    stroke([(.113,.539),(.207,.544),(.146,.482),(.225,.423),(.178,.388),(.102,.396)])
def yard():
    group('05_BambooTieAndChalk')
    fence_one((-2.775,.452),(-2.775,3.07))
    fence_one((2.775,.452),(2.775,3.07))
    fence_one((-2.775,.452),(Gate-.07,.452))
    fence_one((Gate+1.208,.452),(2.775,.452))
    chalk()
    group('06_GardenLeaf')
    fence_one((Gate,.438),(Gate+1.143,.438),.804,True)
    group('05_BambooTieAndChalk')
    for x in (-2.659,2.52):
        post(x,0,2.411,.028,2.786,'8d7758',pine,9)
        for y in (.045,2.626):post(x,y,2.411,.044,.042,'686053',metal,7)
        link((x,2.554,2.411),(x,2.762,3.023),.013,'b59c6f')
        solid('LinePole',x,1.345,2.411,.073,2.69,.073)
    wire([(x,cord_y(x),2.409+.009*sin(2*x)) for x in [-2.648+i*.258 for i in range(21)]],.007,'6e6355',rope)
    # Pitted painted postal box with a rain cap, a recessed slot and a lock.
    soft(-2.444,1.27,2.944,.341,.391,.196,'9c9c70',rust)
    soft(-2.444,1.475,2.938,.399,.059,.247,'898965',rust,.007,(10,0,0))
    box(-2.444,1.368,2.837,.225,.038,.014,'3f352d',metal)
    box(-2.444,1.398,2.83,.252,.015,.047,'b58a52',rust)
    knob(-2.444,1.278,2.836,.023,'654a33')
    for i in range(16):
        x=-2.455+U(-.119,.117);y=1.101+U(0,.045);s=U(.008,.025)
        face(((x-s,y,2.845),(x+s,y,2.845),(x,y+U(.007,.060),2.845)),'93563c',rust)
def cord_y(x):return 2.566+.026*x*x
def hanging(x,z,y,style,sc=1,fold=.0,turn=0):
    # Tailored front and back panels, separate sleeves, rolled stand collar and a real hanger.
    p=axispos(x,z,turn)
    def xyz(u,v,d=0):return p(sc*u,y-sc*v,sc*d)
    C=['444c6a','415f92','ead6bd','f2dfc3'][style]
    white=style in (2,3)
    f=style==1
    w=.244 if not white else .235
    bodyH=.823 if not white else .770
    def cloth_point(u,v,k=-1):
        raw=u*2-1
        W=w*(.925+.096*sin(v*pi)-(.063 if f else .008)*v)
        uf=raw*W+.015*sin(4.7*v+fold)*v
        vy=.114+.094*abs(raw)**1.8
        sy=vy+(bodyH-vy)*v+.014*v*sin(10*u+fold)
        drape=.010*sin(17*u+fold+.61*v)+.007*sin(32*u+v)
        return xyz(uf,sy,k*(.031+.024*cos(raw*1.45))+.013*sin(u*7.83+v*.72+fold)+drape*(.34+v)-v*v*.018)
    wire([xyz(.01,-.005),xyz(.024,-.033),xyz(-.011,-.039),xyz(-.033,-.017),xyz(-.029,.016),xyz(.005,.052),xyz(.005,.095)],.006,brass)
    for sign in (-1,1):
        link(xyz(.004,.082),xyz(.229*sign,.187),.013,'ad7647',wood,6)
    link(xyz(-.219,.187),xyz(.219,.187),.007,'9a6c45',wood)
    for k in (-1,1):
        for j in range(10):
            for i in range(14):
                pts=[cloth_point(q/14,r/10,k) for q,r in ((i,j),(i+1,j),(i+1,j+1),(i,j+1))]
                co='f0e4d5' if f and j<3 else C
                factor=.957+.056*sin(i*1.99+fold)
                face(pts,tint(co,factor),cloth)
    for j in (0,1):
        bridge([(cloth_point(i/14,j,-1),cloth_point(i/14,j,1)) for i in range(15)],tint(C,.82),cloth)
    for i in (0,1):
        bridge([(cloth_point(i,j/10,-1),cloth_point(i,j/10,1)) for j in range(11)],tint(C,.75),cloth)
    for sign in (-1,1):
        def sleeve(u,v):
            phi=u*tau
            r=(.070+.011*sin(5*v)-.013*v+.002*cos(5*phi))
            return xyz(sign*(.213+.104*math.sin(1.7*v)+r*cos(phi))+.017*v*sin(fold),.168+.591*v+.049*cos(phi)*(1-v),.006+r*.8*sin(phi)-.024*v*v)
        for j in range(11):
            col=('f0e8d8' if j<3 or j==4 else C) if f else C
            for i in range(8):
                pts=[sleeve(q/8,r/11) for q,r in ((i,j),(i+1,j),(i+1,j+1),(i,j+1))]
                face(pts,tint(col,.92 if j in (9,10) else 1),cloth)
        face([sleeve(u/8,1) for u in range(8)],tint(C,.62),cloth)
        wire([sleeve(i/9,.921) for i in range(10)],.006,trim if style==0 else tint(C,.75),cloth)
    edge='d5be9e' if white else tint(C,.58)
    collar='324978' if f else C
    for s0 in (-1,1):
        a=xyz(s0*.008,.155,-.093);b=xyz(s0*.090,.084,-.008);t=xyz(s0*.129,.190,-.089)
        face([a,b,t],tint(collar,.94),cloth)
        face([b,xyz(s0*.058,.054,.025),xyz(0,.076,.047),xyz(0,.104,-.008),a],tint(collar,.81),cloth)
        wire([a,t,b],.004,edge,cloth,4)
    if f:
        for k in (-1,1):
            for l,r,col in [(.157,.301,'f2e9db'),(.301,.354,cobalt),(.354,.409,'eee5db')]:
                pts=[]
                for i in range(15):
                    u=i/14
                    def band(v):
                        q=cloth_point(u,v,k)
                        return q+axes(turn)@V((0,sc*.149*abs(2*u-1)-.105*sc,sc*k*.018))
                    pts.append((band(l),band(r)))
                bridge(pts,col,cloth)
    if style==0:
        for s0 in (-1,1):
            for v in (.33,.600):
                W=.122
                p1=xyz(.127*s0,v,-.092);p2=p1+V((0,-.127*sc,0))
                soft(*((p1+p2)*.5),W*sc,.127*sc,.020*sc,tint(C,.91),cloth,.008,turn)
                box(*p1,.138*sc,.031*sc,.026*sc,tint(C,1.18),cloth,turn)
                knob(*(p1+V((0,0,-.015))),.008*sc)
    wire([xyz(.003,.154,-.091),xyz(.003,.511,-.090),xyz(.012,.810 if not white else .752,-.094)],.005,edge,cloth,4)
    if not f:
        for j in range(5):knob(*xyz(.007,.223+j*.109,-.102),.009*sc,trim if white else brass)
def laundry():
    group('07_LaundryRail')
    hanging(-.919,2.41,cord_y(-.919),0,1.025,.56,4)
    hanging(-.094,2.407,cord_y(-.094),1,.967,2.38,-1)
    hanging(1.397,2.406,cord_y(1.397),3,.954,4.2,-6)
    x=.594;y=cord_y(x)
    soft(x,y-.067,2.412,.474,.077,.087,'344a82',cloth)
    for s in (-1,1):
        def trouser(u,v):
            a=u*tau
            r=.110-.033*v+.003*sin(22*v)
            return (x+s*(.106+.025*v+r*cos(a)+.006*sin(5*v)),y-.097-v*.87+.010*cos(7*u),2.409+.062*sin(a)+.017*cos(2.6*v+2*s)+.007*cos(5*a))
        fabric(trouser,11,11,navy,cloth)
        for off in (.007,.029):
            wire([V(trouser((.985-off) if s>0 else (.52+off),j/11))+V((.002*s,0,-.007)) for j in range(12)],.007,'e9e1ce',cloth)
        soft(x+s*.190,y-.043,2.369,.021,.135,.024,honey,wood,.004,(0,0,7*s))
        knob(x+s*.19,y-.039,2.352,.009)
    # Only the reachable envelope is blocked. A child-sized passage ends below the cloth.
    solid('Jackets',.223,2.133,2.416,3.011,.762,.161)
    solid('Trousers',.594,2.065,2.416,.461,.956,.161)
def safety_bicycle():
    group('08_Bicycle_WireWheels')
    # Front wheel towards the left, leaning slightly against the right bamboo run.
    p=axispos(1.973,2.122,37)
    tire='342e2b';frameBlue='253348';chrom='bfb9a8'
    def rod(a,b,r=.017,col=frameBlue):link(p(*a),p(*b),r,col)
    for s in (-1,1):
        x=s*.549;q=p(x,.368,0);ax=axes(37)@V((0,0,1))
        hoop(q,ax,.341,.022,tire,plain,32,7)
        hoop(q,ax,.314,.009,chrom,metal,28,5)
        rod((x,.368,-.059),(x,.368,.059),.031,steel)
        for i in range(22):
            a=tau*i/22;rod((x,.368,(-1)**i*.039),(x+.31*cos(a),.368+.31*sin(a),0),.00245,'b2afa4')
        for o in (-.026,.026):
            points=[p(x+.376*cos(i*pi/18),.368+.376*sin(i*pi/18),o) for i in range(2,18)]
            wire(points,.018,frameBlue)
        for o in (-.031,.031):
            rod((x,.368,o),(x-.34,.511,o),.0053,steel)
    for a,b in [((.025,.328,0),(.196,.886,0)),((-.368,.938,0),(.196,.847,0)),((-.399,.836,0),(.026,.328,0)),((-.407,.802,0),(-.326,1.014,0))]:
        rod(a,b,.023)
    for s in (-1,1):
        for a,b in [((.549,.368,.046*s),(.032,.334,.046*s)),((.549,.368,.046*s),(.191,.820,.014*s)),((-.549,.368,.047*s),(-.402,.809,.017*s))]:rod(a,b,.014)
        rod((.549,.37,.047*s),(.709,.795,.066*s),.007,chrom)
        rod((.195,.830,.037*s),(.769,.798,.066*s),.008,chrom)
    for u in range(6):rod((.368+.077*u,.798,-.071),(.368+.077*u,.798,.071),.006,chrome)
    soft(*p(.193,.931,0),.251,.063,.152,'77412c',plain,.025,37)
    rod((.181,.905,0),(.18,.839,0),.025,chrom)
    rod((-.346,.946,0),(-.31,1.087,0),.013,chrom)
    for s in (-1,1):
        wire([p(-.31,1.082,0),p(-.342,1.102,.135*s),p(-.303,1.121,.219*s),p(-.212,1.108,.247*s)],.014,chrom)
        rod((-.255,1.111,.24*s),(-.143,1.103,.25*s),.021,tire)
        curved(p(-.234,1.11,.218*s),p(-.432,.711,.02*s),p(-.765,1.091,.22*s),.0042,graphite)
        rod((.029,.327,s*.071),(.028+.121*s,.327+.091*s,s*.078),.009,chrom)
        box(*p(.029+.132*s,.327+.099*s,s*.118),.066,.028,.106,graphite,metal,37)
    ax=axes(37)@V((0,0,1))
    hoop(p(.029,.328,-.067),ax,.097,.009,steel,metal,20,5)
    for a in range(5):rod((.029,.328,-.064),(.029+.093*cos(a*tau/5),.328+.093*sin(a*tau/5),-.067),.006,steel)
    for q in (-1,1):rod((.029,.328+.094*q,-.063),(.550,.368+.046*q,-.063),.0045,'685040')
    rod((.185,.328,-.04),(.235,.008,-.194),.011,'958e79')
    oval(*p(-.299,1.148,.186),.069,.046,.063,brass,metal,9,4)
    solid('Bicycle',1.973,.536,2.122,1.844,1.072,.45,37)


def leafblade(o,step,width,col,ivy=False):
    o=V(o);a=V(step)
    b=V((a.y,-a.x,U(-.03,.03))).normalized()*width
    mid=o+a*.46+V((0,.006,-.012));tip=o+a
    if ivy:
        sides=[o-b*.38-a*.057,o-b*.8+a*.061,o-b*.67+a*.251,mid-b*1.07-a*.050,mid-b*.49+a*.075,tip]
        for k in range(2):
            if k:sides=[v+2*b*(t) for v,t in zip(sides,[.38,.8,.67,1.07,.49,0])]
            for a1,b1 in zip([o]+sides,sides):
                face((a1,b1,mid),tint(col,1-.108*k),leaf)
    else:
        for s0 in (-1,1):
            face((o,mid+b*s0,mid),tint(col,.96+.1*s0),leaf)
            face((mid,mid+b*s0,tip),tint(col,.94+.07*s0),leaf)
def flowers(p,k,rosebud=True):
    p=V(p);r=(.058 if rosebud else .02)*k
    n=7 if rosebud else 5
    for j in range(n):
        a=tau*j/n+.4
        o=p+r*V((cos(a)*.55,sin(a)*.44,-.32))
        co=pick(['d94854','f57678','d95e65','f68984']) if rosebud else pick(['ffdf82','fdf4dd','f4c656'])
        if rosebud:oval(*o,.95*r,.86*r,.81*r,co,cloth,5,3,(0,0,a*57))
        else:
            face((p,o+r*V((cos(a-.54),sin(a-.54),-.2)),o+r*V((cos(a+.54),sin(a+.54),-.2))),co,leaf)
    oval(*(p+V((0,0,-r*.689))),r*.663,r*.55,r*.438,'ffd472',leaf,5,3)
def pot(x,z,k=1,herbs=False):
    lathe(x,.026,z,[(0,.153*k),(.042*k,.177*k),(.209*k,.217*k),(.237*k,.236*k),(.245*k,.211*k)],'efdfbf',porcelain,17)
    hoop((x,.262*k,z),(0,1,0),.228*k,.012,'6c4d3b',metal,19,5)
    post(x,.269*k,z,.210*k,.011,'574535',mud,17)
    panel(4,x,.154*k,z-.212*k,.206*k,.105*k)
    solid('EnamelPlanter',x,.133*k,z,.447*k,.27*k,.437*k)
    for j in range(25 if herbs else 6):
        a=j*2.39996
        b=V((x+.085*k*cos(a),.262*k,z+.09*k*sin(a)))
        t=b+V((cos(a)*U(.041,.155)*k,U(.255,.531)*k,sin(a)*U(.055,.143)*k))
        if herbs:
            ctrl=b.lerp(t,.52)+V((0,U(.03,.13),0))
            bridge([ (b-V((.015,0,0)),b+V((.015,0,0))),(ctrl-V((.012,0,0)),ctrl+V((.012,0,0))),(t,t+V((.001,0,0))) ],vary('687831',.34),leaf)
        else:
            link(b,t,.0045,'56632c',leaf,4)
            for q in (.24,.36,.5,.73,.83):
                vec=V((cos(a+q*12)*.101,.049,sin(a+q*12)*.074))*k
                leafblade(b.lerp(t,q),vec,.041*k,pick(['526531','718435','98a341','546732']))
            if j%3!=1:flowers(t,U(.88,1.09)*k)
def plants():
    group('09_EnamelAndRoses')
    pot(-.585,2.753,.984);pot(-.052,2.741,1.05);pot(.506,2.728,.99,True)
    pot(-2.328,.837,1.11)
    group('10_ClimbingIvy')
    for sign in (-1,1):
        for home in (sign*8.19,sign*3.345,sign*5.082):
            end=U(1.34,2.86)
            points=[V((home+sin(q*.53)*.098+sin(q*.18)*.085,q*.065,2.85+.045*sin(q*.23))) for q in range(int(end/.065)+1)]
            wire(points,.012,'606030',leaf,4)
            for p in points:
                if U(0,1)<.26:continue
                vec=V((pick([-1,1])*U(.073,.20),U(-.183,.025),U(-.062,-.026)))
                leafblade(p,vec,U(.040,.099),pick(['798934','7b8a3c','9aab43','7c963d','697733','a6b647']),True)
            # Horizontal runners spread over the eaves and hang down in separate lobes.
            span=1.54 if abs(home)>5.6 else .704
            for way in (-1,1):
                pts=[V((home+way*t*.104,2.886+.08*sin(t*.9)-.081*t*.2,2.739+.049*cos(t*.5))) for t in range(int(span/.104)) if abs(home+way*t*.104)<8.69]
                if len(pts)>1:wire(pts,.009,'776537',leaf,4)
                for t,p in enumerate(pts):
                    end0=p+V((U(-.11,.11),-U(.09,.75),.056))
                    if t%3==1:
                        link(p,end0,.006,'776336',leaf,4)
                        for j in range(5):leafblade(p.lerp(end0,j/5),(U(-.078,.129),-U(.115,.175),-.052),U(.06,.11),vary('789038',.16),True)
                    for m in (-1,1):leafblade(p,(m*U(.078,.197),U(-.154,.153),-.049),.113,vary('93a63f',.23),True)
    group('11_BankAndRelayGarden')
    for sign in (-1,1):
        for j in range(110):
            x=sign*U(2.934,8.46);z=U(.409,2.874)
            cl=.62+.38*math.cos(2.35*x+1.19*z)
            h=max(.165,U(.214,.78)*cl*(.716+.22*z))
            for i in range(8):
                a=tau*i/8+U(-.17,.18);w=U(.008,.024)
                p=V((x+U(-.085,.085),-.021,z+U(-.085,.085)))
                vec=V((math.cos(a),0,math.sin(a)))*h*U(.22,.65)
                r=V((math.sin(a),0,-math.cos(a)))*w
                sy=h*U(.62,1.103)
                m=p+vec*.27+V((0,sy*.709,0));t=p+vec+V((0,sy*(1-.33*cos(a*.5)**2),0))
                tint1=pick(['98a142','7c923d','abac4b','a9ad61','72803c','788341','a6b850'])
                face((p-r,p+r,m+r,m-r),tint(tint1,.74),leaf)
                face((m-r,m+r,t),tint1,leaf)
            if j%6==0:
                p=V((x+U(-.11,.09),h+.112,z))
                link((x,0,z),p,.005,'7b8136',leaf,4);flowers(p,U(.782,1.18),False)
    # A few sett stones mark the overgrown walk to either boarded unit.
    state=rnd.getstate()
    for sign in (-1,1):
        cx=sign*bay+D
        for j in range(7):
            for k in (-1,1):
                soft(cx+k*.202+U(-.035,.035),-.022,.465+.37*j+U(-.031,.031),U(.345,.407),.043,U(.331,.37),vary('af9982',.135),stone,.012,U(-4,4))
        for j in range(83):
            x=sign*U(2.893,8.476);z=U(.42,2.73)
            if abs(x-cx)<.42:continue
            h=.24+(.625+.46*sin(x*3.31-z*3.52))*U(.235,.622)
            for i in range(7):
                a=tau*i/7+U(-.205,.205)
                p=V((x+U(-.089,.089),-.022,z+U(-.096,.096)))
                vec=V((cos(a),0,sin(a)))*h*U(.239,.462)
                r=V((sin(a),0,-cos(a)))*U(.019,.038)
                sy=h*U(.62,1.03)
                c=pick(['8ea148','79943d','859449','adbd49','868f4b','a3b653'])
                m=p+vec*.239+V((0,sy*.671,0));t=p+vec+V((0,sy*U(.465,.946),0))
                face((p-r,p+r,m+r*.691,m-r*.691),tint(c,.738),leaf)
                face((m-r*.691,m+r*.691,t),tint(c,1.18),leaf)
        for j in range(3):
            p=V((sign*U(2.60,2.68),.015,U(.61,2.61)))
            for k in range(8):
                q=p+V((.034*sin(k*1.3),U(.047,.11),.049*cos(k*.221)))
                link(p,q,.004,'7e8b38',leaf,4)
                leafblade(p,(-sign*U(.056,.163),U(-.093,.046),-.044),U(.034,.070),pick(['748438','89a139','97b447']),True)
                p=q
            if j==2:flowers(p,.683)
    rnd.setstate(state)
    # A few loose foliage branches screen the station flank; nothing encroaches onto the platform.
    for start,end in [((-1.93,0,9.663),(-1.10,3.067,9.734)),((1.96,0,9.673),(1.38,2.833,9.73)),((-7.73,0,1.09),(-7.30,4.268,1.341))]:
        stem=V(start);head=V(end)
        scale=1.09 if stem.z<2 else .83
        cyl(stem,head,.075*scale,'674a38',pine,8,.038*scale)
        for j in range(16):
            a=tau*j/16
            at=stem.lerp(head,U(.49,1))
            branch=at+V((U(.41,1.33)*scale*cos(a),U(.1,1.18)*scale,U(-.094,.126)*scale))
            link(at,branch,.019*scale,'614736',pine,5)
            for i in range(12):
                point=branch+V((U(-.213,.19)*scale,U(-.14,.141)*scale,U(-.08,.08)))
                leafblade(point,V((U(-.20,.16),U(-.191,.12),U(.02,.047)))*scale,U(.049,.129)*scale,pick(['7c923f','a6ba48','97a548','9caf50','b7b14b']))
    solid('GardenTree',-7.547,1.15,1.181,.302,2.35,.298)


def drawers(x,y,z,w,h,d,rows):
    soft(x,y+h*.5,z,w,h,d,walnut,wood)
    soft(x,y+h,z,w+.042,.047,d+.038,honey,wood,.012)
    box(x,y+.032,z,w+.019,.052,d+.021,'643c2c',wood)
    for iy,count in enumerate(rows):
        for j in range(count):
            span=(w-.062)/count
            ry=(h-.117)/len(rows)
            a=x+(j+.5-count*.5)*span;b=y+h-.056-(iy+.5)*ry;c=z-d*.5-.011
            soft(a,b,c,span-.008,ry-.009,.032,vary('92583a',.047),wood,.006)
            for s in ((-1,1) if span>.77 else (0,)):
                u=a+s*span*.287
                oval(u,b,c-.023,.078,.037,.043,'c59762',metal,8,4)
                box(u,b-.009,c-.041,.071,.008,.018,'795536',metal)
def chair(x,z,yaw=0,station=True):
    p=axispos(x,z,yaw)
    for s in (-1,1):
        for back in (-1,1):
            q=p(.191*s,.043,.188*back)
            b=p(.183*s,.47,.17*back)
            br(q,b,.038,.04,walnut)
        br(p(.179*s,.465,.173),p(.187*s,.974,.211),.041,.038,walnut)
    soft(*p(0,.464,0),.438,.052,.407,nut,wood,.010,yaw)
    for a in (-1,0,1):br(p(.094*a,.484,.169),p(.095*a,.864,.202),.029,.022,walnut)
    e=[]
    for j in range(9):
        r=(j/8-.5)*.363;Y=.949+.029*cos(r*14)
        e.append((p(r,.853,.194),p(r,Y,.197)))
    bridge(e,honey,wood)
    soft(*p(0,.886,.214),.386,.079,.038,nut,wood,.007,yaw)
    solid('Chair',x,.493,z,.431,.93,.427,yaw)
def volumes(x,y,z,width=.353,count=4,ang=0):
    p=axispos(x,z,ang)
    for i in range(count):
        d=.75*width;h=U(.044,.061)
        c=pick(['6e7063','b87d55','5e6871','a06749','abb098','9e9269','6d7a87'])
        r=ang+U(-7,6)
        co=axes(r)
        for s in (-1,1):box(*p(0,y+h*.5+s*h*.456,0),width,.0058,d,c,cloth,r)
        box(*p(0,y+h*.5,0),width-.009,h-.009,d-.009,vary('e6cca5',.03),plain,r)
        box(*(p(0,y+h*.5,0)+co@V((-width*.487,0,0))),.008,h,d,c,cloth,r)
        if i==count-1:
            for side in (-1,1):
                for k in (-1,1):
                    pos=p(0,y+h+.001,0)+co@V((width*.37*side,0,k*d*.478))
                    box(*pos,.005,.003,d*.067,pearl,rope,r)
        y+=h
    return y
def framephoto():
    group('12_RailwayPortrait')
    x=-2.214;y=1.947;z=6.008;w=.824;h=.633
    box(x,y,z,w,h,.053,'4e3126',wood)
    panel(0,x,y,z-.029,w-.072,h-.072)
    for s in (-1,1):
        soft(x+s*(w*.5-.017),y,z-.042,.05,h,.038,grain,wood,.005)
        soft(x,y+s*(h*.5-.017),z-.042,w,.047,.038,grain,wood,.005)
    # A small letter tucked in the frame.
    a=axispos(x+.287,z-.046)
    box(*a(0,y-.19,0),.186,.104,.005,'ecd1a5',plain,(0,0,-12))
    for s in (-1,1):link(a(.071*s,y-.145-.016*s,-.004),a(0,y-.204,-.004),.002,'925443',plain,4)
    panel(1,-1.616,1.892,5.995,.286,.208)
    # Coats hung on the closed service cupboard, not on the bedroom doorway.
    for a,s,r in [(-1.047,2,.68),(-.553,1,.691),(.086,0,.828)]:
        depth=5.803 if a<0 else 5.906
        knob(a,2.004,depth+.08,.022,iron)
        wire([(a,2.004,depth+.08),(a,1.962,depth+.033),(a,1.973,depth)],.008,iron)
        hanging(a,depth,1.971,s,r,a+2)
    solid('Closet',-.832,1.111,5.902,1.142,2.162,.21)
    solid('PressedUniform',.085,1.582,5.91,.533,.824,.194)
    # The glancing seams and narrow rim of the translucent uniform storage sleeve.
    for side in (-1,1):
        chain=[(.087,1.942,5.892),(.221*side+.087,1.868,5.844),(.306*side+.087,1.803,5.84),
               (.348*side+.087,1.342,5.824),(.363*side+.087,1.252,5.811),(.037*side+.087,1.239,5.822)]
        wire(chain,.0046,'d2cec0',metal,4)
        for a,b in [(1,2),(3,4)]:
            c=V(chain[a]);d=V(chain[b]);q=c.lerp(d,.48)+V((-.028*side,.039,-.006))
            face((c,d,q),'b5b4b3',mirror)
def ticket_press():
    group('13_PunchAndTickets')
    drawers(-2.026,.046,5.733,1.315,1.016,.537,[2,1,1,1,1])
    solid('TicketDesk',-2.026,.553,5.733,1.345,1.055,.601)
    x=-2.389;y=1.087;z=5.695;ir='353439'
    # Die, lever, jaw pivot, and return spring of the old ticket punch.
    soft(x,y+.018,z,.295,.036,.171,ir,metal)
    soft(x-.022,y+.052,z,.215,.032,.125,'665442',metal)
    soft(x+.056,y+.109,z,.110,.125,.109,ir,metal,.022)
    disk(x+.047,y+.171,z,.061,.107,ir,metal,18)
    br((x+.061,y+.17,z),(x-.079,y+.179,z),.049,.074,ir,metal)
    post(x-.082,y+.089,z,.013,.136,steel,metal,10)
    post(x-.082,y+.086,z,.021,.022,iron,metal,10)
    post(x-.082,y+.064,z,.022,.014,brass,metal,10)
    wire([(x-.082+.015*cos(t*.99),y+.103+t*.0011,z+.015*sin(t*.99)) for t in range(42)],.002,graphite,metal,4)
    disk(x-.059,y+.223,z,.033,.104,iron,metal,14)
    knob(x-.063,y+.221,z-.056,.014,brass)
    curved((x-.077,y+.218,z),(x+.108,y+.356,z),(x-.018,y+.349,z),.019,ir)
    oval(x+.124,y+.359,z,.088,.044,.044,'292626',metal,10,4,(0,0,22))
    for a in (-.098,.098):knob(x+a,y+.036,z-.069,.009)
    # Rounded floral tin with a tilted lid and stiff individual ticket bundles.
    X=-1.958;Z=5.653
    soft(X,y+.057,Z,.427,.113,.273,'d7a970',enamel)
    panel(4,X,y+.057,Z-.138,.332,.091)
    for j in (-1,1):box(X,y+.059+j*.048,Z,.436,.012,.282,'9f543b',metal)
    soft(X,y+.218,Z+.159,.414,.273,.034,'bb814e',metal,.012,(18,0,0))
    soft(X,y+.218,Z+.143,.387,.244,.017,'d6b788',enamel,.007,(18,0,0))
    for j in range(4):
        xx=X+(j-1.5)*.099
        for k in range(5):
            yy=y+.134+.007*k
            box(xx,yy,Z,.09,.0069,.214,vary('be8964',.09),plain,(8,0,0))
        printcard(3,(xx,y+.170,Z),(.089,0,0),(0,-.029,.208))
        box(xx,y+.174,Z,.091,.005,.021,'a86d39',rope,(8,0,0))
    x=-1.573;z=5.763
    lathe(x,y,z,[(0,.057),(.012,.065),(.133,.064),(.171,.038),(.208,.040),(.217,.046)],'92a28b',porcelain,10)
    for j in range(29):
        a=j*2.39996
        pt=V((x+.138*cos(a)*U(.4,1.26),y+.341+U(-.09,.105),z+.127*sin(a)))
        link((x,y+.154,z),pt,.0021,'566e37',leaf,4)
        flowers(pt,U(.372,.716),False)
def sewing():
    group('14_TreadleAndBobbins')
    # Table runs along the left lightwell. Machine faces centre.
    X=-2.402;Z=4.532;Y=.827
    soft(X,Y-.029,Z,.574,.059,1.202,nut,working_wood,.017)
    solid('TreadleTable',X,.429,Z,.582,.826,1.202)
    for s in (-1,1):
        b=Z+s*.485
        for t in (-1,1):
            br((X+t*.21,.052,b),(X+t*.155,.790,b),.044,.043,iron,metal)
        br((X-.216,.063,b),(X+.216,.063,b),.034,.056,iron,metal)
        br((X-.192,.337,b),(X+.195,.337,b),.018,.017,iron,metal)
    link((X,.348,Z-.478),(X,.348,Z+.486),.017,ink)
    hoop((X,.394,Z+.420),(0,0,1),.267,.016,graphite,metal,27,5)
    for j in range(8):
        a=tau*j/8;link((X,.394,Z+.420),(X+.256*cos(a),.394+.256*sin(a),Z+.420),.009,iron)
    for k in range(10):box(X+.064,.171,Z-.155+k*.027,.234,.009,.012,'66534a',metal,(0,0,9))
    for s in (-1,1):box(X+.066+.098*s,.171+.015*s,Z-.026,.023,.017,.318,iron,metal,(0,0,9))
    # Decorative cast iron sewing head.
    soft(X,Y+.021,Z,.211,.046,.53,'211f27',metal,.020)
    soft(X,Y+.154,Z+.158,.13,.291,.13,'252226',metal,.021)
    curved((X,Y+.146,Z+.141),(X,Y+.27,Z+.013),(X,Y+.262,Z+.115),.063,ink,metal,7)
    cyl((X,Y+.272,Z+.186),(X,Y+.268,Z-.165),.068,ink,metal,13,.052)
    soft(X,Y+.246,Z-.167,.117,.153,.079,ink,metal,.024)
    for j in (-1,1):
        hoop((X,Y+.268,Z+.250+j*.007),(0,0,1),.079,.009,'7f7465',metal,16,5)
        link((X+.079*j,Y+.264,Z+.25),(X+.242*j,.392,Z+.425),.0035,'653d2c',rope,4)
    for j in range(5):
        a=tau*j/5;link((X,Y+.268,Z+.244),(X+.073*cos(a),Y+.268+.073*sin(a),Z+.245),.006,ink)
    post(X,Y+.329,Z+.059,.011,.090,brass,metal,8)
    post(X,Y+.348,Z+.059,.023,.051,pearl,cloth,8)
    link((X,Y+.397,Z+.059),(X,Y+.333,Z-.184),.0018,pearl,cloth,4)
    post(X,Y+.046,Z-.173,.003,.142,steel,metal,8)
    # Dull needle plate and presser toe, seated against the repaired uniform.
    soft(X,Y+.012,Z-.165,.076,.008,.129,'8a877b',fittings,.005)
    soft(X,Y+.086,Z-.176,.022,.008,.029,'b5a997',fittings,.003,(0,8,0))
    for zz in (Z-.221,Z-.112):
        post(X,Y+.016,zz,.0031,.0039,'504a3a',fittings,8)
    for zz in (Z-.203,Z-.196,Z-.190):
        box(X+.008,Y+.016,zz,.041,.0012,.0014,'645a4c',fittings)
    panel(6,X+.066,Y+.149,Z+.157,.091,.11,'left')
    for s in (-1,1):knob(X+s*.048,Y+.284,Z-.206,.009)
    # The in-progress repair drapes over the near lip, not a flat pasted garment.
    def drape(u,v):
        edge=min(.324,.502*v)
        t=max(0,.502*v-.324)
        return (X+edge-.013-.018*sin(t*21),Y+.068-t*1.07+.012*sin(5*pi*u+2.13*v)+.006*sin(u*26),Z-.199+(u-.5)*(.261+.15*v))
    for j in range(14):
        for k in range(14):
            col='e9dbc3' if j in (3,4,10,11) or k<3 else cobalt
            face([drape(a/14,b/14) for a,b in ((j,k),(j+1,k),(j+1,k+1),(j,k+1))],col,cloth)
    for k in range(12):
        a,b=(k+.055)/12.4,(k+.501)/12.4
        u=.725+.006*sin(k*2.4)
        q0=V(drape(u,a))+V((.002,.002,0))
        q1=V(drape(u+.003,b))+V((.002,.002,0))
        link(q0,q1,.0017,'c8bfae',cloth,4)
    soft(X,Y+.056,Z-.470,.176,.105,.127,honey,wood)
    box(X,Y+.07,Z-.473,.183,.009,.131,brass,metal)
    # Low spool basket.
    ax=X+.124;az=3.706
    lathe(ax,.033,az,[(0,.125),(.212,.153),(.23,.154)],'bd8758',pine,11)
    for i in range(8):hoop((ax,.055+.029*i,az),(0,1,0),.130+.004*i,.009,'d5a466',rope,12,4)
    for i in range(9):
        a=tau*i/9
        x=ax+.098*cos(a);z=az+.098*sin(a)
        post(x,.262,z,.023,.056,pick(['986d61','436286','ebe4c8','df8886']),cloth,8)
        post(x,.315,z,.012,.011,'ae8156',wood,7)
    solid('SpoolBasket',ax,.177,az,.313,.288,.318)
def hall():
    framephoto();ticket_press();sewing()
    group('15_CashbookAndAbacus')
    X=-.336;Z=4.892;Y=.814
    soft(X,Y-.039,Z,1.302,.075,.875,walnut,wood,.020)
    for a in (-1,1):
        for b in (-1,1):soft(X+.558*a,.414,Z+.366*b,.079,.754,.076,nut,wood)
    solid('AccountsTable',X,.423,Z,1.328,.792,.886)
    chair(X-.018,Z-.495,184)
    chair(X+.039,Z+.584,-3)
    group('16_LaceWindowsAndTable')
    def linen(u,v):
        tu=2*u-1;tv=2*v-1;dx=max(0,abs(tu)-.804);dz=max(0,abs(tv)-.729)
        x=.813*tu;z=.601*tv
        x-=math.copysign(dx*.60,tu);z-=math.copysign(dz*.47,tv)
        fold=.018*cos(35*tu+2.3*tv)+.019*cos(30*tv+3*tu)
        return X+x+.042*dz*sin(14*v),Y+.009-math.hypot(dx*.814,dz*.612)+fold*(dx+dz)+.002*sin(11*u+15*v),Z+z+.042*dx*sin(14*u)
    fabric(linen,34,30,'fff1df',cloth,10)
    for side in (0,1):
        wire([linen(side,i/53) for i in range(54)],.005,'e5d5c0',cloth,4)
        wire([linen(i/53,side) for i in range(54)],.005,'e5d5c0',cloth,4)
    group('15_CashbookAndAbacus')
    x=X-.209;z=Z-.176;y=Y+.026
    for s in (-1,1):
        soft(x+.223*s,y+.011,z,.016,.039,.246,'874c2e',wood,.004)
        soft(x,y+.011,z+.124*s,.457,.041,.015,'9d5d39',wood,.005)
    box(x,y+.011,z+.046,.439,.023,.009,honey,wood)
    for i in range(13):
        a=x+(i-6)*.0325
        link((a,y+.012,z-.119),(a,y+.012,z+.12),.0028,'bc854a')
        n=pick([0,0,0,1,2,3])
        for t in range(7):
            zz=z-.104+t*.019+(.053 if t>=5 else .042 if 5-t<=n else 0)
            if t>=5:zz=z+.073+(t-5)*.023
            oval(a,y+.014,zz,.028,.028,.018,vary('74402c',.206),wood,7,4)
    yt=volumes(X-.224,y,Z+.192,.39,3,-4)
    printcard(14,(X-.224,yt+.001,Z+.192),(.37,0,.023),(-.013,0,.263))
    link((X+.131,y,Z-.185),(X+.366,y,Z-.237),.009,ink)
    link((X+.360,y,Z-.234),(X+.39,y,Z-.242),.008,brass)
    x=X+.377;z=Z+.074
    lathe(x,y,z,[(0,.056),(.010,.059),(.136,.063),(.142,.067),(.149,.061),(.159,.056),(.167,.024)],'f3e5ca',porcelain,14)
    hoop((x,y+.142,z),(0,1,0),.065,.005,'323a59',metal,15,5)
    hoop((x+.066,y+.076,z),(0,0,1),.043,.008,ivory,porcelain,12,5)
    panel(4,x,y+.061,z-.063,.082,.067)
    post(x,y+.16,z,.014,.022,trim,porcelain,9)


def bedlinen(x,z,w,d,h,idx,horizontal=False):
    yaw=90 if horizontal else 0;p=axispos(x,z,yaw)
    def coord(u,v):
        a=2*u-1;b=2*v-1
        s=max(0,abs(a)-.80);t=max(0,abs(b)-.905)
        r=math.sqrt(s*s+(1.50*t)**2)
        yy=h+.006*sin(a*9+b*2)+.004*sin(b*13-a*2)-r*1.066
        xx=.62*w*a-math.copysign(s*.441*w,a)
        zz=.551*d*b-math.copysign(t*.373*d,b)
        return p(xx+r*.047*cos(36*v),yy+r*.06*sin(28*a+14*b),zz+r*.113*sin(29*u+v))
    fabric(coord,20,22,'fff7ec',cloth,idx)
    for side in (0,1):
        wire([coord(side,j/21) for j in range(22)],.006,'ecdabe',cloth,4)
        wire([coord(j/20,side) for j in range(21)],.006,'ecdabe',cloth,4)
def padded(x,y,z,w,h,d,atlas,turn=0,co='fff7ed',amp=.015):
    p=axispos(x,z,turn)
    def q(u,v):
        # Superellipse sections with rolled, softly pinched corners.
        a=(u-.5)*tau;b=(v-.5)*pi
        def po(k,r):return math.copysign(abs(k)**r,k)
        vx=w*.5*po(sin(b),.38)
        dr=po(cos(b),.35)
        vy=y+h*.5*po(cos(a),.54)*dr+amp*.42*sin(21*v+4*u)*dr
        vz=d*.5*po(sin(a),.54)*dr+.44*amp*sin(21*v)*dr
        return p(vx,vy,vz)
    fabric(q,14,11,co,cloth,atlas)
    for i in (.25,.75):wire([q(i,j/16) for j in range(17)],.0033,'eadcc5',cloth,4)
def bed(x,z,w,d,h,idx,turn=0):
    p=axispos(x,z,turn)
    for s in (-1,1):
        for t in (-1,1):
            ht=.928 if t>0 else .646
            soft(*p(s*(w*.5-.022),.034+ht*.5,(d*.5+.017)*t),.066,ht,.066,nut,wood,.012,turn)
        soft(*p(0,.858 if s>0 else .604,s*(d*.5+.020)),w-.072,.103,.048,honey,wood,.009,turn)
        for j in range(7):
            br(p((j-3)*w/8,h-.122,s*(d*.5+.021)),p((j-3)*w/8,.857 if s>0 else .606,s*(d*.5+.021)),.031,.031,walnut)
    box(*p(0,.314,0),w,.125,d,grain,wood,turn)
    soft(*p(0,h-.083,0),w-.067,.152,d-.019,'d3bda4',cloth,.042,turn)
    solid('BlueBed' if idx==9 else 'GreenBed',x,.305,z,w+.068,.561,d+.055,turn)
    bedlinen(x,z,w-.065,d-.026,h,idx,turn!=0)
    padded(*p(.034,h+.091,d*.348),min(.78,w*.767),.158,.431,idx,turn)
    return p
def sideclock():
    group('18_AlarmAndSpectacles')
    x=-2.429;z=7.859
    drawers(x,.038,z,.477,.547,.364,[1,1])
    solid('NightStand',x,.311,z,.498,.582,.387)
    a=x+.074;y=.717;b=z+.022
    for s in (-1,1):
        link((a+.05*s,y-.073,b),(a+.077*s,.610,b-.019),.007,brass)
        link((a+.054*s,y+.056,b),(a+.071*s,y+.081,b),.009,graphite)
        oval(a+.070*s,y+.075,b,.075,.048,.065,'705742',metal,10,5,(0,0,-s*31))
    disk(a,y,b,.094,.064,graphite,metal,24)
    disk(a,y,b-.037,.079,.010,'eedcb3',plain,24)
    hoop((a,y,b-.045),(0,0,1),.083,.007,'b89565',metal,22,5)
    for j in range(12):
        q=tau*j/12;link((a+.054*cos(q),y+.054*sin(q),b-.044),(a+.071*cos(q),y+.071*sin(q),b-.044),.0035,graphite,metal,4)
    for h,w in ((.05,-.031),(.057,.008)):link((a,y,b-.05),(a+w,y+h,b-.05),.0039,ink,metal,4)
    for s in (-1,1):
        q=(x+.043*s+.067,.622,z-.099)
        hoop(q,(0,1,0),.036,.003,'47322b',metal,14,5,scale=.77)
        link((q[0]+.035*s,.621,z-.1),(q[0]+.014*s,.62,z+.001),.0028,iron,metal,4)
    link((x+.052,.622,z-.10),(x+.083,.622,z-.10),.003,iron)
    soft(x-.104,.66,z+.017,.155,.094,.141,'cc9d69',wood,.009)
    box(x-.104,.673,z+.017,.162,.008,.143,brass,metal)
def mainbeds():
    group('17_Bedframes')
    # The edges below preserve a continuous aisle from the passage to the reader's chair.
    a=bed(-1.584,6.926,1.322,2.102,.535,9,-90)
    for k in range(3):padded(-1.52,.595+.115*k,6.939,.796,.121,.470,5,U(-6,6),'fff0d8')
    b=bed(2.12,7.954,1.025,2.068,.491,8)
    def openbook(u,v):
        return (2.078+.422*(u-.5)+.035*(v-.5),.528+.027*abs(sin(2*pi*u))+.008*sin(v*4),7.891+.285*(v-.5)-.042*(u-.5))
    soft(2.081,.511,7.89,.449,.023,.299,'92553c',wood,.008,6)
    fabric(openbook,18,4,'fff7ef',plain,7)
    sideclock()
def oldfolding():
    group('19_BagWardrobeAndAlcove')
    x=-1.788;z=8.821
    for end in (-1,1):
        for sign in (-1,1):post(x+end*.857,.035,z+sign*.382,.018,.617,'887460',rust,9)
        a=x+end*.857
        wire([(a,.590,z-.382),(a,.716,z-.375),(a,.778,z-.355),(a,.803,z-.312),(a,.803,z+.318),(a,.786,z+.353),(a,.745,z+.380),(a,.598,z+.382)],.018,'817264',rust)
        for j in (-.221,0,.221):link((a,.394,z+j),(a,.792,z+j),.012,'6a5b51',rust)
    for side in (-1,1):link((x-.855,.383,z+side*.382),(x+.855,.383,z+side*.382),.021,steel,rust)
    soft(x,.421,z,1.713,.121,.75,'beb1a3',cloth,.04)
    def folded(u,v):
        d=v*.976-.493
        return (x+.841*(2*u-1),.489-.898*max(0,abs(d)-.37)+.008*sin(u*41),z+d-math.copysign(max(0,abs(d)-.37)*.82,d))
    fabric(folded,20,14,'c1ada2',cloth)
    cyl((x-.491,.632,z-.291),(x-.491,.632,z+.294),.125,'cfc3ad',cloth,14)
    for a in (-.178,.186):hoop((x-.491,.633,z+a),(0,0,1),.126,.012,'947152',rope,14,5)
    wire([(x-.49+.111*i/23*cos(i*.73),.633+.111*i/23*sin(i*.73),z-.293) for i in range(24)],.005,'9c866f',cloth)
    solid('FoldedIronCot',x,.371,z,1.74,.654,.772)
    # Return wall and a narrow cupboard, old suitcase and a woven basket.
    strip('Partition',-1.079,-.431,8.384,8.495,.03,hi,'d7c9c6',lime)
    skin(-1.082,-.431,8.377,8.385)
    X=-1.807;Z=8.006
    soft(X,1.039,Z,.573,2.003,.494,'835238',wood,.018)
    soft(X,2.041,Z,.625,.063,.557,nut,wood)
    for s in (-1,1):soft(X+.143*s,1.114,Z-.256,.253,1.693,.03,'87573c',wood,.012)
    bevelplate(X+.117,1.298,Z-.283,.193,.895,.027,'8397ad',mirror)
    soft(X+.3,1.158,Z,.038,1.656,.430,nut,wood,.009)
    box(X+.324,1.263,Z,.016,1.123,.321,'9ba4aa',mirror)
    for j in (1.117,1.038):knob(X-.016,j,Z-.298,.015)
    solid('Wardrobe',X,1.046,Z,.678,2.03,.544)
    soft(X-.104,2.186,Z,.334,.215,.336,'5a5646',cloth,.015)
    for s in (-1,1):box(X-.098+s*.105,2.183,Z,.026,.214,.344,'795337',wood)
    box(X-.100,2.196,Z,.337,.016,.351,'b18a57',metal)
    for j in range(11):soft(X+.176,2.097+j*.019,Z+.008,.191,.018,.321,vary('b38654',.118),pine,.005)
    # Cloth towel on a hand-shaped hook by the rack.
    wire([(-2.716,1.917,7.711),(-2.644,1.890,7.710),(-2.627,1.942,7.710)],.008,iron)
    def towel(u,v):
        return (-2.641+.021*sin(18*u),1.939-.474*v-.057*u,7.706+(u-.5)*(.203*v+.031))
    fabric(towel,12,8,'efdcc5',cloth)
    for v in (.78,.85):wire([towel(j/12,v) for j in range(13)],.005,'cf776b',cloth,4)
def study():
    group('20_DeskAndLamp')
    x=.345;z=8.879;y=.829
    soft(x,y-.034,z,1.734,.073,.676,nut,working_wood,.016)
    # A thin worn front lip and shallow apron keep the desk readable against the fabric.
    soft(x-.123,.765,z-.310,1.486,.057,.044,'9b6549',working_wood,.006)
    for i in range(8):
        xx=x-.488+i*.113+.018*sin(i*9.71)
        zz=z-.275+.047*cos(i*11.219)
        face(((xx-.018,.833,zz+.0018),(xx+.022,.833,zz-.0005),
              (xx+.011,.833,zz+.0025)),tint('ba885f',.78+.14*sin(i*8.2)),working_wood)
    drawers(x+.658,.041,z,.388,.714,.584,[1,1,1])
    for s in (-1,1):
        for side in (-1,1):soft(x+.769*s,.415,z+.242*side,.067,.749,.063,walnut,wood,.009)
    for j in (-1,1):
        soft(x-.169+.332*j,.698,z-.228,.647,.146,.124,'8b5337',wood,.007)
        knob(x-.163+.332*j,.691,z-.297,.022)
    solid('StudyDesk',x,.435,z,1.757,.786,.69)
    chair(.232,8.147,179)
    volumes(-.231,.837,z-.048,.324,6,2)
    # Open shoebox of mulberry leaves. Not a flower pot or additional occupants.
    bx=.365;bz=8.846
    box(bx,.851,bz,.481,.034,.285,'ae7846',plain)
    for s in (-1,1):
        box(bx+.237*s,.891,bz,.012,.121,.284,'b98e56',plain)
        box(bx,.891,bz+.141*s,.475,.121,.013,'d4aa72',plain)
    box(bx,.994,bz+.185,.485,.261,.014,'cfaa79',plain,(28,0,0))
    # The folded shoe-box corners and tape patch describe how it is used without more clutter.
    for s in (-1,1):
        for b in (-1,1):
            end=V((bx+s*.229,.935,bz+b*.136))
            stop=end+V((-s*.019,-.017,-b*.015))
            link(end,stop,.004,'ae8458',calico,5)
    p=bx-.112
    face(((p-.046,.928,bz-.1485),(p+.039,.932,bz-.1485),
          (p+.044,.878,bz-.1485),(p-.040,.872,bz-.1485)),'c6ab78',calico)
    disk(bx,.938,bz-.149,.024,.006,'735441',plain)
    for j in range(28):
        target=V((bx+U(-.160,.14),U(.911,.966),bz+U(-.095,.09)))
        leafblade(target,(U(-.083,.108),U(.028,.094),U(-.046,.048)),U(.023,.052),pick(['6b8839','6f8c37','94a640','678130','5b792b']),True)
    # Pencil mug, desk light, its power lead and strain relief.
    X=.994;Z=8.907
    post(.731,.835,8.855,.044,.106,'bb9f7a',enamel,10)
    for j in range(7):
        a=j*2.4
        link((.73,.861,8.86),(.73+.049*cos(a),U(.987,1.054),8.86+.051*sin(a)),.0045,pick([ox,ink,honey,steel]),wood)
    lathe(X,.834,Z,[(0,.115),(.023,.112),(.041,.087),(.046,.047)],'71664c',metal,16)
    wire([(X,.874,Z),(X,.947,Z),(X+.039,1.045,Z),(X+.06,1.108,Z),(X+.05,1.173,Z),(X+.009,1.238,Z),(X-.100,1.294,Z-.01)],.012,'8e7f5a',metal,7)
    reflector_shade((X-.153,1.187,Z-.045),(.399,.833,.209),.115,.136,'687163',16)
    wire([(X+.064,.853,Z),(X+.094,.835,Z+.152),(X+.105,.851,Z+.288),(X+.105,1.087,Z+.332)],.005,'624736')
    for yy in (1.596,1.987):panel(12 if yy>1.9 else 13,2.24,yy,9.232,.621,.35)
    panel(2,1.566,1.634,9.233,.527,.449)
    for xx in (1.334,1.808):
        for yy in (1.432,1.845):box(xx,yy,9.227,.073,.018,.003,'c6a284',plain,(0,0,43 if xx>1.5 else -52))
    soft(-.764,1.767,8.258,.624,.044,.241,nut,wood,.008)
    for xx in (-.552,-.954):br((xx,1.568,8.367),(xx,1.745,8.165),.038,.036,walnut)
    for j in range(8):
        h=U(.239,.387)
        soft(-1.026+j*.041,1.791+h*.5,8.266,.040,h,.183,pick(['875d3c','90695b','575772','8f7744','5f684c']),cloth,.005)
    volumes(-.596,1.792,8.256,.221,3)
    solid('BookShelf',-.764,1.918,8.252,.628,.406,.244)
    group('22_KhakiSatchel')
    X=.235;Y=.614;Z=7.871
    soft(X,Y,Z,.349,.344,.147,'9c7647',calico,.060)
    soft(X,Y+.071,Z-.065,.365,.181,.054,'bc945d',calico,.022)
    for side in (-1,1):
        a=X+.092*side
        wire([(a,.757,Z-.018),(a,.939,Z+.004),(a+.016*side,.978,Z+.05),(a+.017*side,.972,Z+.115),(a,.881,Z+.198),(a,.564,Z+.227)],.017,'ad8653',calico,6)
        soft(a,.602,Z-.103,.031,.146,.015,'95683b',calico,.006)
        for s in (-1,1):
            link((a+.020*s,.583,Z-.119),(a+.020*s,.622,Z-.119),.003,brass)
            link((a-.020,.603+s*.019,Z-.119),(a+.020,.603+s*.019,Z-.119),.003,brass)
        knob(a,.555,Z-.118,.006)
    wire([(X-.075,.783,Z),(X-.064,.815,Z),(X+.052,.815,Z),(X+.070,.779,Z)],.008,'755331',calico)
    solid('CanvasBag',X,.635,Z,.357,.399,.181)
def finish():
    group('23_Fixtures')
    for x,z in ((-.336,4.888),(.375,7.774)):
        post(x,2.505,z,.006,.309,'5f4b3d',metal,7)
        post(x,2.488,z,.033,.075,'746556',metal,9)
        reflector_shade((x,2.395,z),(0,1,0),.128,.103,'71786b',14)
    for i in (-1,1):
        for z in (3.35,5.89,6.39,9.09):
            box(i*2.708,1.082,z,.022,.133,.083,'d9c5a6',limed)
            box(i*2.692,1.080,z,.012,.065,.034,'b79c75',metal)
    for x in (-2.68,2.63):
        box(x,1.419,F+.106,.030,2.661,.014,'ac957c',metal)
    # Junctures between the hallway and bedroom remain through-open.
    for z in (P-.093,P+.093):box(1.177,.036,z,1.374,.008,.016,'987952',metal)
architecture()
prior_rng=rnd.getstate()
west_airwell()
rnd.setstate(prior_rng)
yard()
laundry()
safety_bicycle()
plants()
hall()
mainbeds()
oldfolding()
study()
finish()

def export():
    mat=bpy.data.materials.new("AuntLi_Handpaint")
    mat.use_nodes=True
    tree=mat.node_tree
    nodes=tree.nodes
    attr=nodes.new('ShaderNodeVertexColor')
    attr.layer_name='Paint'
    attr.location=(-951, 324)
    atlas=nodes.new('ShaderNodeTexImage')
    atlas.image=bpy.data.images.load(os.path.join(out, 'AuntLi_Print.png'))
    atlas.image.pack()
    atlas.location=(-911, 42)
    atlas.extension='EXTEND'
    texcoord=nodes.new('ShaderNodeTexCoord')
    texcoord.location=(-1310, -257)
    sep=nodes.new('ShaderNodeSeparateXYZ')
    sep.location=(-1061, -322)
    test=nodes.new('ShaderNodeMath')
    test.operation='LESS_THAN'
    test.inputs[1].default_value=1.018
    test.location=(-685, -273)
    mix=nodes.new('ShaderNodeMixRGB')
    mix.blend_type='MULTIPLY'
    mix.location=(-377, 207)
    tree.links.new(texcoord.outputs['UV'], sep.inputs[0])
    tree.links.new(sep.outputs[0], test.inputs[0])
    tree.links.new(test.outputs[0], mix.inputs[0])
    tree.links.new(attr.outputs[0], mix.inputs[1])
    tree.links.new(atlas.outputs[0], mix.inputs[2])
    tree.links.new(mix.outputs[0], nodes.get('Principled BSDF').inputs['Base Color'])
    # Use the atlas holes only on printed surfaces, never on the untextured colour swatches.
    amix=nodes.new('ShaderNodeMixRGB')
    amix.inputs[1].default_value=(1,1,1,1)
    tree.links.new(test.outputs[0],amix.inputs[0])
    tree.links.new(atlas.outputs['Alpha'],amix.inputs[2])
    tree.links.new(amix.outputs[0],nodes.get('Principled BSDF').inputs['Alpha'])
    mat.surface_render_method='DITHERED'
    matsimple=bpy.data.materials.new("AuntLi_Baked")
    matsimple.diffuse_color=(1, 1, 1, 1)
    glass=bpy.data.materials.new('AuntLi_SingleGlass')
    glass.use_nodes=True
    glass.surface_render_method='DITHERED'
    glass_bsdf=glass.node_tree.nodes.get('Principled BSDF')
    glass_bsdf.inputs['Base Color'].default_value=(.68,.74,.71,1)
    glass_bsdf.inputs['Alpha'].default_value=.105
    glass_bsdf.inputs['Roughness'].default_value=.22
    obs=[]
    tris=0
    # Short-range AO in vertex alpha. Ignore hanging gauze when baking nearby surfaces.
    import mathutils.bvhtree
    allv=[]
    allf=[]
    for key0, (vp, fp, cp, uv0) in M.items():
        if key0.startswith(('16_Lace','29_Clear')): continue
        offset=len(allv)
        allv.extend(vp)
        for f in fp: allf.append(tuple(j+offset for j in f))
    treeAO=mathutils.bvhtree.BVHTree.FromPolygons(allv, allf)
    cache={}
    def occ(point):
        p=V(point)
        key=tuple(round(t, 3) for t in p)
        if key in cache: return cache[key]
        ao=0
        for j in range(12):
            y=(j+.55)/12.5
            t=2.399963*j
            r=math.sqrt(1-y*y)
            d=V((cos(t)*r, y, sin(t)*r))
            dist=treeAO.ray_cast(p+.009*d, d, 1.09)[3]
            if dist is not None: ao+=(1-dist/1.1)
        value=1-.48*min(ao/10, 1)
        cache[key]=value
        return value
    for key, (points, faces, colors, tuv) in M.items():
        me=bpy.data.meshes.new(key)
        me.from_pydata([(-x, -z, y) for x, y, z in points], [], faces)
        me.update()
        groups=SMOOTH_FACES[key]
        sums={}
        kn={}
        for poly,smooth_id in zip(me.polygons,groups):
            if not smooth_id:continue
            poly.use_smooth=True
            weight=math.sqrt(max(poly.area,1.e-8))
            for loop in poly.loop_indices:
                co=me.vertices[me.loops[loop].vertex_index].co
                normal_key=(smooth_id,*(round(float(a),4) for a in co))
                kn[loop]=normal_key
                W=poly.normal*weight
                sums[normal_key]=W if normal_key not in sums else sums[normal_key]+W
        normals=[V((0,0,0)) for _ in me.loops]
        for loop,k in kn.items():
            if sums[k].length_squared>1.e-8:normals[loop]=sums[k].normalized()
        if kn:me.normals_split_custom_set(normals)
        uv=me.uv_layers.new(name='PaintAndPrint')
        coord=me.uv_layers.new(name='AL_LocalXZ')
        uv=me.uv_layers[0]
        attr=me.color_attributes.new(name='Paint', type='BYTE_COLOR', domain='CORNER')
        for j, p in enumerate(me.polygons):
            for k, st in zip(p.loop_indices, reversed(tuv[j])):
                uv.data[k].uv=st
                loc=points[me.loops[k].vertex_index]
                coord.data[k].uv=(loc[0], loc[2])
                attr.data[k].color_srgb=(*colors[j], occ(loc))
        tris+=sum(len(f)-2 for f in faces)
        ob=bpy.data.objects.new(key, me)
        ob.data.materials.append(glass if key.startswith('29_') else mat)
        bpy.context.collection.objects.link(ob)
        ob.select_set(True)
        obs.append(ob)
        print('AL_GROUP', key, len(points), len(faces))
    bpy.context.view_layer.objects.active=obs[0]
    with open(os.path.join(out, 'AuntLi_Contacts.json'), 'w', encoding='utf8') as f: json.dump({'items': COL}, f, ensure_ascii=False, indent=2)
    bpy.context.view_layer.update()
    # Save the editable Blender file with embedded print atlas. Keep FBX textureless; Unity material owns atlas.
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, 'WF_AuntLi.blend'), compress=True)
    # Keep the editable grouped quads above. FBX uses explicit triangles for curved roof and textiles.
    for obj in obs:
        if not obj.name.startswith('29_'): obj.data.materials[0]=matsimple
        if obj.type=='MESH':
            tri=obj.modifiers.new('Unity face splits','TRIANGULATE')
            tri.quad_method='SHORTEST_DIAGONAL'
            tri.ngon_method='BEAUTY'
            tri.min_vertices=4
            tri.keep_custom_normals=True
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, 'WF_AuntLi.fbx'), use_selection=True, axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE', path_mode='STRIP', colors_type='SRGB', add_leaf_bones=False, bake_anim=False)
    print('AL_DONE', len(obs), 'groups', len(COL), 'boxes', tris, 'triangles', flush=True)
export()
