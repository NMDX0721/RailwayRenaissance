# -*- coding: utf-8 -*-
"""Old Li's roadside home. Blender 5.2; dimensions in metres. +Z faces the railway.
Usage: blender --background --factory-startup --python tools/world_assets/build_wufeng_li_repair.py -- OUT_DIR
Builds editable grouped meshes and deterministic FBX. No scene or Unity setting writes."""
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
rnd=random.Random(260716)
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
SMOOTH={}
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
    r=min(softness, .42*min(w,h,d))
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


def rectwall(name, x1, x2, z1, z2, y0, y1, c, mode=lime, hit=True):
    box((x1+x2)/2, (y0+y1)/2, (z1+z2)/2, x2-x1, y1-y0, z2-z1, c, mode, hit=name if hit else None)


def randomblocks(x1, x2, y, z, h, d, colors, base=.38):
    x=x1
    while x<x2-.03:
        width=min(U(.7, 1.27)*base, x2-x)
        if width<.022: break
        box(x+width*.5, y+U(-.008, .008), z+U(-.009, .009), width-.015, h*U(.93, 1.07), d, vary(pick(colors)), stone, rot=(0, U(-2, 2), U(-2, 2)))
        x+=width



def arcroof(x,y,z,w,d,rise,col,n,rows):
    # Edge is laid by hand: uneven gutter courses and long gently sagged eaves
    # under real curved half-rounds, with mortar joints rather than corrugation.
    for side in [-1,1]:
        for i in range(n):
            pitch=w/n
            cx=x-w*.5+(i+.5)*pitch
            here=(cx-x)/w
            sway=.024*sin(i*.849)+.019*cos(i*.483)
            shade=1+.101*sin(i*.377+side*.3)+.05*cos(i*2.291)
            for j in range(rows):
                p0=j/rows
                p1=min(1.0,(j+1)/rows+.008)
                offset=.0085*sin(i*1.37+j*.733)+.0064*sin(i*2.47+j*2.99)
                vary_z=.034*sin(i*.582+side*.37)+.017*cos(i*1.07)
                c0=tint(vary(col,.115),shade)
                def point(v,t):
                    bow=.087*(here**2-.175)*4
                    height=y+rise*(1-v)+.051*sin(pi*t)+.018*(j%2)+.082*(v-.56)**2+bow*v+sway*.541
                    height+=offset*(.38+.37*v)+.009*sin(t*pi*3.)*ease(v)
                    zz=min(9.047,z+side*(v*d*.5+vary_z*v**3+.021*v**5*sin(t*pi)))
                    return (cx+pitch*(t-.5)*1.063+.013*sin(j*.813+i*.477)*sin(t*pi),height,zz)
                smooth=smooth_patch()
                for k in range(5):
                    a,b=k/5,(k+1)/5
                    face((point(p0,a),point(p1,a),point(p1,b),point(p0,b)),c0,tile,sg=smooth)
                    u0=V(point(p1,a));v0=V(point(p1,b))
                    dv=V((0,.021+.0048*cos(i*1.3),0))
                    face((u0,v0,v0-dv,u0-dv),tint(c0,.64),tile)
        Q=[]
        for j in range(10):
            t=j/9
            Q.append((x-w*.488+t*w*.976,y-.079+sin(t*8.)*.023,z+side*(d*.5-.134)+.028*sin(t*19.4)))
        for a,b in zip(Q,Q[1:]):
            hewn_beam(a,b,.115,.123,blackwood,bevel=.011)
        for xx in [x-w*.5+.13,x+w*.5-.13]:
            hewn_beam((xx,y-.09,z+side*d*.5),(xx,y+rise-.056,z),.109,.134,vary(blackwood),bevel=.012)
        for i in range(17):
            xx=x-.47*w+i*(.94*w/16)
            z0=z+side*(d*.5-.057+U(-.055,.048))
            hewn_beam((xx,y-.152+U(-.024,.038),z0),(xx+U(-.048,.042),y+rise-.127,z),
                      U(.079,.092),U(.095,.108),vary(grain),bevel=.008)
        for i in range(10):
            u=(i+.5)/10
            box(x,y+rise*(1-u)-.068,z+side*d*.5*u,w-.20,.064,d*.0507*math.hypot(1,2*rise/d),
                vary(soot),tile,(math.degrees(math.atan(2*rise/d))*side,0,0))
    for i in range(23):
        xx=x-w*.5+i*w/23
        yy=y+rise+.065+.014*sin(i*.61)+.008*cos(i*1.28)
        zz=z+.014*cos(i*.92)
        soft_circ((xx,yy,zz),(xx+w/23+.008,yy+.009*sin(i),zz+.004*cos(i)),.101,
                  vary('665f6a',.148),tile,15,.086)


def gable(x, front, back, height, rise, c):
    mid=(front+back)/2
    for offset in (-.081, .081):
        face([(x+offset, height, front), (x+offset, height, back), (x+offset, height+rise, mid)], c, lime)
    for z in (front, back): beam((x, height, z), (x, height+rise, mid), .18, .135, blackwood)


def framewindow(x, z, sill, w, h, back=False, open=False):
    sign=1 if back else -1
    for q in [-1, 1]: box(x+w*.5*q, sill+h*.5, z, .088, h+.15, .235, grain, wood)
    for yy in [sill, sill+h]: box(x, yy, z, w+.14, .09, .235, grain, wood)
    box(x, sill-.035, z, w+.24, .067, .425, oak, wood)
    if not open:
        for i in range(1, 4): box(x+w*(i/4-.5), sill+h/2, z, .044, h, .055, oak, wood)
        for i in (1, 2): box(x, sill+h*i/3, z, w, .046, .05, oak, wood)
        for q in range(4):
            for j in range(3):
                if (q, j)==(2, 1): continue
                box(x+w*((q+.5)/4-.5), sill+h*(j+.5)/3, z+.033, w/4-.031, h/3-.033, .011, vary('526371', .184), plain)
    else:
        for q in [-1, 1]:
            cx=x+q*(w*.5-.072)
            cz=z-.31
            for xx in (-.021, .021): box(cx+xx, sill+h*.5, cz, .031, h-.026, .56, blueblack, wood)
            for yy in [sill+.04, sill+.36, sill+.68, sill+h-.04]: box(cx, yy, cz, .105, .045, .575, grain, wood)
            for zz in [cz-.26, cz+.26]: box(cx, sill+h*.5, zz, .10, h, .064, grain, wood)


def roofWall():
    group('01_Adobe_Shell')
    # House exterior [-6.08, 1.00] x [4.28, 8.56]; front opens toward path.
    F=4.28
    B=8.56
    T=2.87
    for i, (a, b, lo, hi) in enumerate([(-6.08, -4.62, 0, T), (-4.62, -3.18, 0, .92), (-4.62, -3.18, 2.07, T), (-3.18, -.725, 0, T), (-.725, .725, 2.19, T), (.725, 1.0, 0, T)]):
        rectwall('Front%02d'%i, a, b, F-.082, F+.082, lo, hi, vary('e7d7bf', .023))
    for i, (a, b, lo, hi) in enumerate([(-6.08, -4.99, 0, T), (-4.99, -3.54, 0, .94), (-4.99, -3.54, 2.10, T), (-3.54, 1, 0, T)]):
        rectwall('Rear%02d'%i, a, b, B-.082, B+.082, lo, hi, vary('dbbc92', .02))
    for i, x in enumerate((-6.0, .92)):
        rectwall('Gable%02d'%i, x-.083, x+.083, F+.082, B-.082, 0, T, 'd9bc91')
        gable(x, F-.08, B+.08, 2.8, 1.03, 'e1c59c')
    for a, b, lo, hi in [(4.36, 6.82, 0, T), (6.82, 8.04, 2.12, T), (8.04, 8.48, 0, T)]:
        rectwall('RoomDivider', -2.98, -2.82, a, b, lo, hi, 'b3845a', mud)
    for z in [6.84, 8.02]: box(-2.90, 1.064, z, .192, 2.13, .081, grain, wood)
    box(-2.90, 2.115, 7.43, .204, .11, 1.25, grain, wood)
    gable(-2.9, F, B, 2.78, 1.04, 'c8af8d')
    # One level of finished earthen flooring; colliders are supplied by H01 prefab.
    box(-2.54, -.004, 6.42, 7.08, .026, 4.40, 'ad8056', mud)
    for a, b in [(-6.06, -.724), (.724, .997)]:
        for j in (0, 1): randomblocks(a, b, .10+.171*j, 4.174, .174, .092, ['796859', '97816f', 'a8957f', '7f7169'])
    for x in [-5.95, -2.9, .908]:
        for z in (4.403, 8.429): box(x, 1.46, z, .131, 2.92, .134, grain, wood)
        box(x, 2.77, 6.42, .154, .165, 4.3, blackwood, wood)
    for z in [4.3, 8.54]: box(-2.52, 2.782, z, 7.21, .154, .2, grain, wood)
    for dz in [-1.23, 0, 1.23]:
        box(-2.53, 3.647-abs(dz)*.365, 6.42+dz, 7.72, .165, .147, blackwood, wood)
    framewindow(-3.9, 4.279, .92, 1.44, 1.15)
    framewindow(-4.265, 8.56, .94, 1.45, 1.16, True, True)
    # Stone door threshold & open leaf. Door clear width 1.32 m.
    for x in [-.703, .703]: sectional((x,1.115,F),(.107,2.235,.246),.008,'795337',old_leaf)
    for y in [.017, 2.176]:
        sectional((0,y,F),(1.438,.027 if y<1 else .117,.238),.005,oak,step_stone if y<1 else old_leaf)
    for i in range(6):
        x=-.56+.224*i
        threshold_flag(x,i,vary('bda88c'))
    for i in range(6): worn_leaf_board( .723,4.436+i*.106,.058,.102,vary('7e5138'),i)
    for i in range(6): worn_leaf_board(-.692,4.439+i*.105,.056,.102,vary('7c4e33'),i+11)
    for y in [.204, .962, 1.981]: box(-.657, y, 4.706, .028, .083, .647, oak, 32)
    # Riveted hinge straps only exist in dwelling_hardware, not doubled here.
    solid('LeftLeaf', -.681, 1.079, 4.70, .093, 2.15, .654)
    for y in [.205, 1.04, 1.98]: box(.692, y, 4.702, .047, .091, .642, oak, 32)
    solid('Leaf', .72, 1.09, 4.693, .083, 2.17, .661)
    for x in [-.872, .872]:
        box(x, 1.289, 4.181, .305, 1.74, .021, ox, plain)
        panel(1 if x<0 else 2, x, 1.289, 4.168, .303, 1.737)
    box(0, 2.458, 4.169, 1.684, .376, .041, grain, wood)
    panel(0, 0, 2.458, 4.144, 1.666, .365)
    for x in [-.727, .727]: post(x, 2.573, 4.134, .014, .034, brass)
    group('02_Round_Tile_Roof')
    arcroof(-2.54, 2.716, 6.42, 7.69, 5.158, 1.152, roof, 35, 11)


def crock(x, y, z, s=1, col='6a392b', lid=True):
    lathe(x, y, z, [(a*s, b*s) for a, b in [(0, .25), (.09, .29), (.55, .39), (.68, .34), (.75, .27), (.79, .292), (.83, .291)]], col, plain, 18)
    for h, r in [(.09, .295), (.442, .37), (.665, .346), (.807, .29)]:
        hoop((x, y+h*s, z), (0, 1, 0), r*s, .012*s, dark, plain, 18, 4)
    if lid:
        post(x, y+.83*s, z, .306*s, .038*s, oak, wood, 14)
        box(x, y+.887*s, z, .22*s, .044*s, .066*s, grain, wood, -24)
    else: post(x, y+.831*s, z, .265*s, .005, blackwood)


def corrugated(x1, x2, z1, z2, y1, y2, col, holes=(), pitch=.172):
    n=round((x2-x1)/pitch)
    for k in range(n):
        col1=vary(col, .107)
        for j in range(8):
            if (k, j) in holes: continue
            light=1 if j%2 else .989
            v0=j/8
            v1=(j+1)/8
            def pt(u, v):
                return x1+(x2-x1)*(k+u)/n, y1+(y2-y1)*v+.034*cos(tau*u)+.003*sin(k*1.3), z1+(z2-z1)*v+.037*cos(k*.418+v*.4)*(1-v)**5+.019*sin(k*1.89+u*3)*(1-v)**12
            for l in range(4):
                a, b=l/4, (l+1)/4
                face([pt(a, v0), pt(a, v1), pt(b, v1), pt(b, v0)], tint(col1, light), rust)
                if j==0 or (k, j-1) in holes:
                    p=V(pt(a, v0))
                    q=V(pt(b, v0))
                    h=V((0, .013, 0))
                    face((p, q, q-h, p-h), tint(col, .62), rust)


def weather(x1, x2, z, head, count, c):
    for _ in range(count):
        x=U(x1, x2)
        size=U(.035, .13)
        h=head-U(.08, .28)
        face([(x, h, z), (x+size, h+U(-.08, .06), z), (x+size*.62, h-U(.042, .18), z), (x-size*.24, h-.038, z)], vary(c), mud)



def roughstone(x,y,z,w,h,d,c,turn=0,mode=stone,flat=False):
    """Broken eight-to-ten-sided stone with shallow tapered arrises."""
    theta=radians(turn)
    def orient(a,b):
        return (a*cos(theta)-b*sin(theta),a*sin(theta)+b*cos(theta))
    n=pick((6,7,8))
    pts=[]
    for i in range(n):
        g=tau*(i+U(-.19,.19))/n
        a,b=cos(g),sin(g)
        e=max(abs(a)**(1.3 if flat else 2.7),abs(b)**(1.3 if flat else 2.7))**.4
        dx,dz=orient(a*w*U(.43,.54)/e,b*d*U(.43,.54)/e)
        pts.append((dx,dz,U(-.21,.21)))
    rows=[]
    for t,s in ([(0,.924),(.69,1),(1,.84)] if max(w,h,d)<.435 else [(0,.845),(.21,1),(.77,.972),(1,.81)]):
        rows.append([(x+a*s,y-h*.5+h*(t+j*.55),z+b*s) for a,b,j in pts])
    for i,(p,q) in enumerate(zip(rows,rows[1:])):
        for j in range(n):
            face((p[j-1],p[j],q[j],q[j-1]),vary(tint(c,[.85,.94,1.04][i]),.105),mode)
    top=rows[-1];mid=(x+U(-.072,.072)*w,y+h*.49,z+U(-.1,.1)*d)
    for j in range(n):
        face((top[j-1],top[j],mid),vary(c,.072),mode)
    face(rows[0][::-1],tint(c,.81),mode)

def wall(x1,x2,z,h,side=False):
    # A single lime-mud core with a wandering top: failure dips are continuous,
    # not a row of independently extruded cubes. The gate piers carry the return.
    def pt(u,y,d):
        return (z-d,y,u) if side else (u,y,z+d)
    def top(u):
        t=(u-x1)/(x2-x1)
        lost=max(0,1-abs(t-.34)*7.2)
        lost2=max(0,1-abs(t-.82)*8.4)
        return h*(.813+.043*sin(t*37)+.035*sin(t*83+.8))-.131*lost-.084*lost2
    n=max(6,round((x2-x1)/.151))
    rows=[]
    for j in range(n+1):
        u=blend(x1,x2,j/n)
        near=-.127+.012*sin(u*8.3)+.008*cos(u*31.7)
        far=.127+.018*sin(u*9.5)+.011*cos(u*18)
        y=top(u)
        rows.append([pt(u,-.056,near-.007),pt(u,.237+.023*sin(u*7),near-.008),
                     pt(u,y-.065,near),pt(u,y,near+.04),pt(u-.009,y+sin(u*16)*.020,far-.032),
                     pt(u,y-.041,far),pt(u,-.058,far+.013)])
    for j,(a,b) in enumerate(zip(rows,rows[1:])):
        for k in range(7):
            t=(k+1)%7
            c=vary('b6987a' if k in (0,1,4,5) else 'af9270',.039)
            face((a[k],b[k],b[t],a[t]),c,14)
        if j==0:
            face(a,'b79c83',14)
        if j==len(rows)-2:
            face(b[::-1],'b79c83',14)
    x=x1+.027
    while x<x2-.090:
        w=min(U(.147,.323),x2-x-.03)
        center=x+w*.49
        y=top(center)
        # Omit clusters, not alternating teeth, leaving exposed mortar shoulder.
        if U(0,1)>.30+.14*sin(center*2.3):
            depth=U(.10,.174);offset=U(-.063,.062)
            xx,yy,zz=pt(center,y+U(-.018,.039),offset)
            roughstone(xx,yy,zz,depth if side else w,U(.055,.111),w if side else depth,
                       vary(pick(['946e54','9d7b66','a3876e','a58d78','8b624f']),.11),U(-15,16))
        x+=w+U(.013,.064)
    # Sparse fields of broken clay faces show through washed-away lime.
    for _ in range(round((x2-x1)*4.7)):
        q=U(x1+.05,x2-.06)
        y=top(q)-U(.095,.266)
        d=-1 if U(0,1)>.32 else 1
        w=U(.058,.213);h0=U(.033,.071)
        P=pt(q,y,d*.131)
        roughstone(*P,.027 if side else w,h0,w if side else .027,
                   pick(['b1815d','966953','a77d56','99836d']),U(-7,8))
    for j in range(round((x2-x1)*2.4)):
        u=U(x1+.043,x2-.054)
        yy=.041 if j%4 else .052
        xx,_,zz=pt(u,yy,U(.161,.216)*(1 if j%3 else -1))
        if side: xx=max(-7.061,min(6.356,xx))
        roughstone(xx,yy,zz,U(.057,.15),U(.036,.104),U(.068,.123),
                   vary('978172',.243),U(0,250),flat=True)
    # Keep the original invisible obstruction contract. Every opening and route
    # retains the exact previous walk/gate widths regardless of cosmetic damage.
    solid('WallSide' if side else 'WallFront',z if side else (x1+x2)*.5,h*.46,(x1+x2)*.5 if side else z,.28 if side else x2-x1,h*.92,x2-x1 if side else .28)


def stump(x, y, z, w, h, d, c=wood):
    box(x, y+h*.5, z, w, h, d, oak, c)


def yard():
    group('03_Swept_Earth_and_Gate')
    box(-.35, -.014, 4.613, 13.595, .033, 8.852, 'b9a58c', 16)
    wall(-7.04, -2.519, .512, .644)
    wall(1.16, 6.31, .496, .571)
    wall(.49, 4.26, -6.935, .74, True)
    wall(.49, 2.61, 6.204, .68, True)

    for q in [-1,1]:
        a=1.173*q
        solid('Gatepost',a,.475,.505,.295,.95,.328)
        sectional((a,.475,.505),(.282,.97,.305),.016,'a68e75',14,rot=(0,q*3,q*1.5))
        for j in range(4):
            roughstone(a+q*.017,.17+j*.158,.379+.018*(j%2),.238,U(.058,.142),.061,
                       vary(pick(['7e7262','967963','a98e72']),.093),U(-3,4))
        roughstone(a,.965,.508,.341,.083,.361,'a29784',q*11,flat=True)

    paver_rng=rnd.getstate()
    # Scuffed soil winding into the porch. Only the stones at the wet end near
    # the door are large; the rest have sunk flush or disappeared into dirt.
    for i,(x,z,w,d,a) in enumerate([(-.247,.545,.48,.301,12),(.234,.763,.417,.268,-9),
                                   (-.043,1.211,.594,.374,6),(-.212,1.963,.485,.348,-13),
                                   (.237,2.192,.419,.337,21),(.031,2.748,.656,.381,-8),
                                   (-.219,3.186,.501,.413,19),(.293,3.401,.483,.388,5),
                                   (-.111,3.662,.592,.342,-15)]):
        roughstone(x,-.010,z,w,.041,d,vary(pick(['9c8c7a','ab9a85','ada18b','9d9291']),.10),a,flat=True)
    for z in [0.237, .845, 1.40, 1.77, 2.39, 2.88, 3.17, 3.72]:
        for _ in range(4):
            x=pick([-1,1])*U(.445,.71)
            w=U(.024,.126)
            roughstone(x,-.007,z+U(-.127,.131),w,U(.009,.029),w*U(.56,.79),vary('918572',.113),U(0,77),flat=True)
    rnd.setstate(paver_rng)


    for _ in range(93):
        x=U(-6.83, 6.06)
        z=U(.39, 4.04)
        if abs(x)<.8: continue
        r=U(.024, .115)
        patch(x, .004+U(0, .0009), z, r*1.36, r, vary(pick(['896347', 'dfb77c', 'a58968'])), mud, 6)
    for _ in range(34):
        x=U(-5.93, -1.39)
        z=U(.97, 3.45)
        s=U(.044, .137)
        patch(x, .005, z, s*1.36, s*.67, pick(['bca65d', 'a88945', 'bd792e', '8a823a']), leaf, 5)
    # Dense grass around the foot of the wall but not through the public gate.
    for _ in range(207):
        x=U(-6.85, 6.22)
        if abs(x)<1.44: continue
        z=U(.211, .369) if rnd.random()<.55 else U(.639, .829)
        if _%4==0: x, z=U(-6.802, -5.91), U(.59, 4.06)
        for j in range(6):
            a=U(0, tau)
            w=U(.009, .043)
            t=U(.05, .21)
            h=U(.058, .225)
            face([(x-w*sin(a), .003, z+w*cos(a)), (x+w*sin(a), .003, z-w*cos(a)), (x+t*cos(a), h, z+t*sin(a))], vary(pick(['7f963d', '99b143', 'a1b95a', '69693a', '577240'])), leaf)
    group('04_Procession_Kennel_and_Leash')
    x=-1.945
    z=.774
    patch(x, .006, z, 1.704, 1.197, '84603e')
    box(x, .055, z, 1.19, .12, .933, grain, wood)
    for q in [-1, 1]:
        for j in range(4): box(x+.501*q, .176+.138*j, z, .053, .13, .872, vary(oak), wood)
        box(x+.36*q, .383, z-.415, .224, .552, .049, grain, wood)
        box(x+.243*q, .382, z-.441, .046, .54, .031, cut, wood)
    for j in range(5): box(x, .174+.115*j, z+.403, 1.021, .109, .044, vary(grain), wood)
    for q in [-1, 1]:
        for j in range(6):
            a=x+q*(j+.5)*.107
            box(a, 1.016-(j+.5)*.061, z, .13, .039, 1.082, vary('938780'), rust, (0, 0, -q*29))
            cyl((a, 1.041-(j+.5)*.061, z-.558), (a, 1.041-(j+.5)*.061, z+.547), .021, vary('997763'), rust, 7)
        for j in range(4):
            box(x+q*(.295+.069*j), .367, z-.456, .062, .583, .03, vary(oak), wood)
        beam((x, 1.026, z-.515), (x+.663*q, .641, z-.515), .081, .086, grain)
        face([(x, .679, z-.419), (x+.558*q, .679, z-.419), (x, 1.013, z-.419)], vary(oak), wood)
    for j in range(4):
        a=x-.186+j*.125
        box(a, .127, z-.192, .123, .019, .479, vary(cut), wood)
    box(x, .394, z+.349, .988, .541, .063, '3a261c', wood)
    for j in range(7):
        box(x-.449+.15*j, .068, z-.474, .146, .081, .082, vary('806e55'), stone)
    for y in [.64, .695]: box(x, y, z-.416, 1.075, .053, .057, oak, wood)
    solid('Kennel', x, .35, z, 1.184, .706, .967)
    lathe(-1.405, .007, 1.827, [(0, .088), (.092, .152), (.106, .152)], '979993', plain, 16)
    post(-1.405, .111, 1.827, .134, .003, '564130')
    # Linked lead is coiled, not attached to an invented dog.
    post(-1.36, .003, .281, .047, .845, '705138', wood)
    for j in range(29):
        t=j/28
        hoop((-1.36-.132*t, .794*(1-t)**2+.044, .281-.081*sin(pi*t)), (0, j%2, 1-j%2), .022, .0045, steel, plain, 7, 4)
    group('05_Split_Firewood_Store')
    # A tiny return shed, not a second residence.
    for x in [-6.889, -5.89]:
        box(x, .809, 3.583, .105, 1.618, .112, grain, wood)
    for k in range(7): box(-6.934, .724, 3.511+k*.137, .076, 1.448, .129, vary(grain), wood)
    corrugated(-7.108, -5.662, 3.35, 4.21, 1.61, 1.93, '6f736e', pitch=.15)
    for j in range(4):
        for i in range(8-j):
            x=-5.54+i*.237+j*.101
            y=.127+j*.203
            z=3.508+U(-.056, .016)
            r=U(.097, .132)
            cyl((x, y, z+.032), (x+.035, y+.041, 4.111), r, vary(blackwood), wood, 8)
            cyl((x, y, z), (x, y, z+.037), r*.914, vary(cut), wood, 8)
            cyl((x, y, z-.005), (x, y, z+.001), r*.354, vary(oak), wood, 7)
    solid('Woodpile', -4.69, .425, 3.765, 1.948, .85, .694)
    solid('SideShed', -6.44, .806, 3.797, 1.18, 1.612, .769)
    # One capped cistern and cups on the sill.
    crock(-2.209, .004, 3.697, 1.018)
    solid('Crock', -2.209, .41, 3.697, .746, .82, .736)
    for i in [0, 1]:
        post(-4.316+.174*i, .918, 4.127, .066, .099, ivory, plain, 10, .075)
    group('06_Thresher_Bamboo_Chair_and_Greens')
    x=-3.254
    z=1.436
    def P(a, b, c): return (x+a, b, z+c)
    for q in [-1, 1]:
        a=.319*q
        for c in [-.359, .43]:
            cyl(P(a, .01, c), P(a, .406, c*.52), .03, 'd5a45f', wood)
        tube([P(a, .896, -.556), P(a, .351, -.168), P(a, .327, .328), P(a, .292, .541)], .036, cut, wood)
        tube([P(a, .563, -.296), P(a, .58, .269), P(a, .341, .347)], .029, 'd6a760', wood)
        for h in [.211, .336]: cyl(P(a, h, -.282), P(a, h, .342), .019, oak, wood)
    for k in range(11):
        a=-.27+k*.054
        tube([P(a, .891, -.554), P(a, .356, -.166), P(a, .33, .329), P(a, .291, .524)], .021, vary('d5ab66'), wood, 6)
    for h, c in [(.88, -.558), (.35, -.17), (.296, .512)]: cyl(P(-.337, h, c), P(.337, h, c), .033, oak, wood)
    solid('BambooSeat', x, .35, z, .678, .697, 1.064)
    x=-3.407
    z=2.76
    post(x, .009, z, .686, .028, 'be8f4b', wood, 22)
    for r in [.22, .405, .515, .684]: hoop((x, .066, z), (0, 1, 0), r, .014, cut, wood, 22, 5)
    for _ in range(75):
        u=U(0, tau)
        r=U(.052, .575)
        a=x+r*cos(u)
        b=z+r*sin(u)
        q=U(0, tau)
        h=U(.053, .09)
        face([(a-.117*cos(q), h, b-.117*sin(q)), (a-.049*sin(q), h+.017, b+.049*cos(q)), (a+.147*cos(q), h+.025, b+.147*sin(q)), (a+.043*sin(q), h+.006, b-.043*cos(q))], vary(pick(['638640', '8eab3c', '7f9642', '497439', 'a4ac3e'])), leaf)
    group('07_Chillies_and_Maize')
    for i, x in enumerate([-5.45, -5.152, -4.792, -2.867, -2.564, -1.383]):
        z=3.934
        h=U(2.356, 2.498)
        cyl((x, 2.7, z), (x, h-.619, z), .007, cut)
        for j in range(4):
            for k in range(3):
                a=tau*k/3+j*2.16
                v=V((x+.048*cos(a), h-j*.118, z+.044*sin(a)))
                if i in [2, 3, 4]:
                    end=v+V((.093*cos(a), -.232, .078*sin(a)))
                    cyl(v, end, .048, vary('e6a32c'), plain, 8, .032)
                    for t in [.2, .45, .7]: hoop(v.lerp(end, t), end-v, .045-t*.013, .005, 'ffd476', plain, 7, 3)
                    cyl(v, v+V((.087*cos(a), .097, .078*sin(a))), .029, vary('b3a04f'), leaf, 6, .003)
                else:
                    b=v+V((.049*cos(a), -.087, .074*sin(a)))
                    cyl(v, b, .022, vary('d43a18'), plain, 7, .029)
                    cyl(b, b+V((.014*cos(a), -.104, .019*sin(a))), .031, vary('a92116'), plain, 6, .002)
    group('08_Persimmon_Tree')
    x=-5.042
    z=2.213
    patch(x, .008, z, 1.39, 1.211, '88623f')
    for k in range(6):
        a=k*tau/6
        cyl((x, .226, z), (x+.507*cos(a), .009, z+.463*sin(a)), .089, '644335', wood, 8, .018)
    trunk=[(x, .0, z), (x+.122, 1.086, z+.044), (x-.096, 1.934, z+.034), (x+.333, 2.871, z-.043), (x+.151, 3.922, z+.113), (x+.667, 4.824, z+.343)]
    for j, (a, b) in enumerate(zip(trunk, trunk[1:])): cyl(a, b, .197-j*.034, vary('674432'), wood, 10, .164-j*.032)
    solid('Persimmon', x, .96, z, .39, 1.926, .443)
    for k in range(14):
        a=tau*k/14+.541
        k0=2+(k%3)
        v=V(trunk[k0])
        f=V((1.35*cos(a), .951+U(-.239, .413), 1.118*sin(a)))
        q=v+f*.53+V((0, -.229, 0))
        b=v+f
        cyl(v, q, .079, blackwood, wood, 8, .046)
        cyl(q, b, .047, grain, wood, 8, .021)
        for m in range(5):
            v1=q.lerp(b, m*.235)
            v2=v1+V((U(-.516, .54), U(.227, .706), U(-.504, .514)))
            cyl(v1, v2, .018, blackwood, wood, 6, .005)
            for _ in range(11 if m>=1 else 7):
                p=v2+V((U(-.304, .287), U(-.198, .226), U(-.35, .35)))
                r=U(.043, .106)
                t=U(0, tau)
                axe=V((r*cos(t), U(-.062, .062), r*sin(t)))
                sd=V((-.583*r*sin(t), U(-.07, .052), .583*r*cos(t)))
                face([p-axe, p+sd, p+axe, p-sd], vary(pick(['829643', '90a34a', 'a1ab56', 'a6b35d', '6d8549', '78934a'])), leaf)
    group('09_Foragers')
    for x, z, s, sgn in [(-3.96, 1.86, .93, 1), (-5.87, 2.68, 1.15, -1), (4.97, 1.5, .83, -1)]:
        c=pick(['955020', 'bd6c31', 'edc783'])
        patch(x, .006, z, .36, .23, '88613e')
        for q in [-1, 1]:
            cyl((x+q*.036, .008, z+q*.041), (x, .128*s, z+q*.036), .012, brass, plain, 6)
        oval(x, .212*s, z, .379*s, .246*s, .21*s, c, plain, 8, 5, rot=(0, 0, sgn*8))
        oval(x+sgn*.163*s, .319*s, z, .149*s, .181*s, .124*s, 'c47635', plain, 8, 4)
        oval(x+sgn*.164*s, .417*s, z, .08*s, .064*s, .038*s, 'c33524', plain, 7, 4)
        cyl((x+sgn*.217*s, .312*s, z), (x+sgn*.294*s, .303*s, z), .024, amber, plain, 6, .002)
        for q in [-1, 1]:
            oval(x+sgn*.191*s, .337*s, z+.054*q*s, .026, .026, .019, dark, plain, 6, 4)
            oval(x-.015, .214*s, z+.082*q*s, .22*s, .147*s, .075*s, tint(c, .76), plain, 8, 4)
        for q in range(3): oval(x-.171*sgn*s, .299*s, z+.044*(q-1), .209*s, .066*s, .092*s, blueblack, plain, 7, 4, (0, 0, -sgn*(39+q*9)))



def wheel(x,y,z,r,axis=0,spoke=True,tread=False,pressed_hub=False):
    # Tyre shoulders roll toward sidewall. The tread is recessed, never made
    # from sticking-out cubes or hard-edged miniature teeth.
    a=V((1,0,0) if axis==0 else ((0,1,0) if axis==1 else (0,0,1)))
    v=V((x,y,z))
    _,u,t=frame(a)
    shoulder=[(-.192,.678),(-.225,.738),(-.227,.824),(-.204,.914),(-.144,.978),(-.071,.995),(.0,1.),(.071,.995),(.144,.978),(.204,.914),(.227,.824),(.225,.738),(.192,.678)]
    points=[]
    n=28 if pressed_hub else (37 if spoke else 26)
    for along,rad in shoulder:
        points.append([v + r*(a*along+rad*(u*cos(tau*j/n)+t*sin(tau*j/n))) for j in range(n)])
    smooth=smooth_patch()
    for k,(p,q) in enumerate(zip(points,points[1:]+points[:1])):
        c=['3c3937','393632','32302f','2f2e2d','393530','3d3933'][min(k,abs(len(points)-k-1),5)]
        for j in range(n):
            face((p[j-1],p[j],q[j],q[j-1]),c,15,sg=smooth)
    if tread:
        for j in range(25):
            seed=j*tau/25
            for side in [-1,1]:
                def tpt(vv,gg):
                    return v+r*(a*vv+(.999-.16*vv*vv)*(u*cos(gg)+t*sin(gg)))
                p1=tpt(side*.128,seed-.036);p2=tpt(side*.117,seed+.033)
                p3=tpt(side*.019,seed-.022);p4=tpt(side*.014,seed-.079)
                face((p1,p2,p3,p4),'252524',15,sg=smooth)
        for side in [-1,1]:
            hoop(v+a*(side*.227*r),a,r*.793,.0045,'292928',15,40,6)
            hoop(v+a*(side*.220*r),a,r*.822,.0028,'53504d',15,34,5)
    if pressed_hub:
        # The driven rear rim is stamped sheet, not a second motorcycle
        # wheel. Stepped centres and five accessible lugs, less geometry.
        for direction in [-1,1]:
            C=v+a*(direction*.125*r)
            z0=direction*a
            ring_flange(C,a,r*.668,r*.570,r*.029,'858074',19,20)
            soft_circ(C-z0*(r*.049),C+z0*(r*.013),r*.597,'716d64',19,23,r*.559)
            soft_circ(C+z0*(r*.013),C+z0*(r*.084),r*.291,'8f897b',19,18,r*.252)
            ring_flange(C+z0*(r*.090),a,r*.239,r*.151,r*.017,'655a4b',19,17)
            for j in range(5):
                b=tau*j/5
                A=C+r*.344*(u*cos(b)+t*sin(b))
                bolt(A+z0*(r*.023),A+z0*(r*.059),r*.045,'777161')
    elif spoke:
        for q in [-1,1]:
            K=v+a*(q*.119*r)
            hoop(K,a,r*.664,.012,'a39d8c',plain,37,7)
            hoop(K-a*q*.016,a,r*.691,.010,'716c66',rust,33,6)
        cyl(v-a*.198*r,v+a*.198*r,r*.193,'796f63',rust,23)
        cyl(v-a*.247*r,v+a*.247*r,r*.09,'a9a396',plain,12)
        for j in range(16):
            g=tau*j/16
            start=v+a*r*.108*(-1)**j+r*.153*(cos(g+.193)*u+sin(g+.193)*t)
            finish=v+r*.665*(cos(g)*u+sin(g)*t)
            soft_circ(start,finish,.0029,'a9a095',plain,6)


def drum(x, y, z, r, h, c):
    post(x, y, z, r, h, c, rust, 14)
    for f in [.022, .334, .686, .978]: hoop((x, y+h*f, z), (0, 1, 0), r, .013, soot, rust, 14, 4)
    post(x+r*.54, y+h, z, .042, .02, steel)
    box(x, y+.53*h, z-r-.002, .156, .172, .009, 'd1b077', rust)



def motor(x,y,z,s,axis=0):
    # Cast crankcase and a fin stack, two tilted rocker covers,
    # separate spoked pulley, intake tube, and cloth-wrapped leads.
    def pt(a,b,c):
        return x+a*s,y+b*s,z+c*s
    def qbox(a,b,c,w,h,d,tone,rot=0,bv=.012,code=rust):
        sectional(pt(a,b,c),(w*s,h*s,d*s),s*bv,tone,code,rot)
    def roundtip(a,b,r,c,mode=rust,n=16,r2=None):
        soft_circ(pt(*a),pt(*b),r*s,c,mode,n,r*s if r2 is None else r2*s)
    qbox(0,.168,-.006,.407,.263,.362,'7e786d',(0,9,0),.044)
    qbox(-.072,.314,.068,.278,.315,.298,'6a6357',(0,-8,9),.029)
    for k in range(7):
        qbox(-.063+.0058*k,.270+.038*k,.061,.281-.009*k,.013,.315-.006*k,
             vary('85817a',.145),rot=(0,-8,8),bv=.0042)
    qbox(-.032,.547,.046,.255,.086,.278,'68605a',(0,0,10),.025)
    roundtip((.028,.478,-.086),(.121,.457,-.149),.064,'8c877a',n=18,r2=.045)
    roundtip((.121,.457,-.145),(.193,.352,-.190),.043,'675f54',n=16,r2=.055)
    for side in [-1,1]:
        roundtip((side*.187,.163,.017),(side*.243,.163,.017),.132,
                 '7c776e',n=20,r2=.114)
        roundtip((side*.243,.166,.014),(side*.277,.166,.014),.078,'8d8578',n=17,r2=.058)
        for j in range(5):
            a=tau*j/5
            dy=.171+.092*sin(a); dz=.017+.092*cos(a)
            roundtip((side*.238,dy,dz),(side*.264,dy,dz),.011,'a7a095',plain,6)
    roundtip((.018,.177,-.181),(.018,.177,-.230),.116,'645848',n=21)
    hoop(pt(.018,.177,-.231),(0,0,1),.102*s,.011*s,'937862',rust,22,7)
    roundtip((.018,.177,-.230),(.018,.177,-.262),.041,'494442',plain,11)
    for j in range(6):
        g=tau*j/6
        a=.018+.087*cos(g);b=.177+.087*sin(g)
        hewn_beam(pt(.018,.177,-.234),pt(a,b,-.234),.016*s,.01*s,'9a8572',rust,.002)
    for j in range(2):
        a=-.103+.117*j
        roundtip((a,.583,.041),(a+.014,.614,.035),.020,'a09a85',plain,10)
        roundtip((a+.014,.614,.035),(a+.027,.648,.015),.013,'ded4b0',plain,9)
        ribbon([pt(a+.027,.649,.015),pt(a+.074,.661,-.046),pt(a+.179,.611,-.064),
                pt(a+.205,.458,-.046),pt(a+.279,.346,-.062)],.0087*s,'383434',15,7)
    for a in [-.16,.16]:
        qbox(a,.036,0,.137,.056,.401,'6b5548',0,.017)
    roundtip((-.12,.323,-.169),(-.12,.321,-.227),.033,'5d493e',plain,12)


def stands(x, z):
    box(x, .561, z, 1.39, .109, .139, oak, wood)
    for q in [-1, 1]:
        for t in [-1, 1]: beam((x+q*.59, .014, z+t*.207), (x+q*.504, .545, z+t*.057), .073, .078, grain)
        box(x+q*.56, .241, z, .108, .065, .307, cut, wood)


def deterministic_details(f,seed):
    """Keep original decoration on every untouched surface byte-for-byte."""
    old_seed=rnd.getstate()
    rnd.seed(seed)
    try:f()
    finally:rnd.setstate(old_seed)

def geom_marker():
    return [(buf,len(buf)) for buf in (vb,fb,cb,tc,sfg)]

def discard_entries(marker):
    for buf,begin in marker:del buf[begin:]

def workshop():
    group('10_Shop_Tin_and_Timber')
    box(3.774,-.012,4.936,4.965,.043,5.122,'a09685',16)
    old_floor_noise=geom_marker()
    for j in range(36):
        x=U(1.61, 5.96)
        z=U(2.65, 6.991)
        s=U(.047, .438)
        patch(x, .0103+U(0, .0015), z, s*1.48, s, vary(pick(['5b4b3b', '645546', '6d5840', '4b433b'])), shadow, 12, .32)
    discard_entries(old_floor_noise)
    deterministic_details(garage_floor_wear,32140)
    for q in [1.345, 6.101]:
        for z in [2.628, 4.963, 7.309]:
            h=2.72+.112*(z-2.5)
            box(q, h*.5, z, .157, h, .159, vary('5a3822'), wood, hit='WorkshopPost')
            box(q, .122, z, .218, .244, .22, '776358', stone)
        beam((q, 2.652, 2.322), (q, 3.237, 7.59), .154, .139, blackwood)
        for z in [2.645, 7.279]:
            f=1 if z<3 else -1
            beam((q, 2.078+.096*(z-2.65), z), (q, 2.609+.093*(z-2.65), z+f*.77), .088, .11, oak)
    for j in range(6):
        z=2.5+j*.993
        box(3.784, 2.742+.112*(z-2.5), z, 4.988, .123, .114, vary(grain), wood)
    for x in [2.53, 3.692, 4.921]: beam((x, 2.681, 2.43), (x, 3.236, 7.531), .099, .123, grain)
    corrugated(1.261, 6.339, 2.252, 7.579, 2.79, 3.395, '9a8e7d', [(1, 2), (5, 1), (7, 4), (8, 4), (8, 5), (11, 0), (13, 2), (18, 5), (18, 4), (19, 4), (23, 3), (26, 6), (27, 6), (28, 7)], pitch=.175)
    for j in range(5):
        x=1.796+j*1.037
        box(x, 2.864, 2.437, .287, .095, .187, vary('9d624b'), stone, (0, U(-13, 12), 0))
    # Rear partition assembled from old door planks, shallow corrugated panels.
    rectwall('HalfWall', 1.34, 6.15, 7.248, 7.39, 0, 1.125, 'b2845f', mud)
    for j in range(20):
        x=1.481+j*.238
        box(x, 2.104, 7.329, .233, 2.013, .085, vary(pick(['73624a', '594231', '886039', '685241'])), wood)
    for y in [1.15, 2.409, 2.998]: box(3.762, y, 7.255, 4.783, .086, .114, grain, wood)
    solid('RearCladding', 3.774, 2.11, 7.329, 4.749, 2.09, .082)
    for q in [1, 6]:
        x=1.351 if q==1 else 6.104
        rectwall('ShopLower', x-.074, x+.074, 2.64, 7.34, 0, .898, 'bc8b5e', mud)
        for j in range(25):
            z=2.724+j*.184
            if q==1 and 4<=j<=12: continue
            h=2.629+.112*(z-2.434)
            box(x, (h+.891)*.5, z, .082, h-.891, .185, vary(pick(['8a6b54', '927c64', '756552', '977f65'])), rust)
            box(x-.043 if q==6 else x+.043, (h+.891)*.5, z, .034, h-.891, .036, '795845', rust)
        for y in [.931, 2.394]: box(x, y, 4.961, .151, .105, 4.744, grain, wood)
        solid('ShopCladding', x, 1.755, 4.976, .092, 1.78, 4.649)
    # Left lattice, openings for daylight.
    for j in range(6): box(1.35, 1.697, 3.355+j*.32, .105, 1.492, .044, grain, wood)
    for j in [1.41, 1.91]: box(1.35, j, 4.15, .083, .046, 1.66, oak, wood)
    for j in range(5):
        wheel(1.822+U(-.018, .018), .128+j*.184, 4.838, .315, 1, False)
    solid('TyreStack', 1.831, .478, 4.833, .604, .955, .619)

    group('11_Workshop_Blue_Tricycle')
    x=2.846
    frame_col='527489'
    patch(x,.013,4.341,1.44,2.848,'635448',shadow,25,.097)
    for z in [4.347,5.372]:
        stands(x,z)
    wheel(x,.36,3.213,.35,0,True,True)
    for q in [-1,1]:
        a=x+q*.133
        soft_circ((a,.36,3.213),(a,1.294,3.528),.027,'ada997',plain,15)
        soft_circ((a,.365,3.216),(a,.767,3.349),.038,frame_col,17,13,.032)
        hoop((a,.769,3.35),(.01,1,.27),.030,.0068,'5e5045',rust,14,6)
        hewn_beam((x+q*.105,.819,3.429),(x+q*.178,.588,4.051),.061,.073,frame_col,17,.012)
        sectional((x+q*.323,.667,5.053),(.088,.111,1.918),.012,frame_col,17)
        sectional((x+q*.596,.712,5.007),(.075,.063,1.818),.007,'4d6c7d',17)
        ribbon([(x+q*.276,.651,4.068),(x+q*.290,.987,4.168),(x+q*.283,1.301,4.213),
                (x+q*.279,1.487,4.230)],.027,frame_col,17,11)
        soft_circ((x+q*.284,1.299,3.529),(x+q*.405,1.305,3.557),.022,'413c37',15,12)
        ribbon([(x+q*.319,1.282,3.513),(x+q*.372,1.396,3.458),(x+q*.517,1.520,3.434)],
               .008,'88867b',plain,9)
        oval(x+q*.523,1.527,3.432,.105,.073,.038,'77736a',plain,18,10,rot=q*20)
        soft_circ((x,.84,3.486),(x+q*.19,.84,3.486),.026,'717a7c',rust,10)
    for z in [4.243,4.761,5.371,5.882]:
        sectional((x,.644,z),(1.318,.093,.082),.012,frame_col,17)
    sectional((x,.956,3.908),(.671,.108,.441),.041,'4a443c',15,rot=(5,0,-3))
    oval(x,1.015,3.910,.706,.131,.451,'45423c',15,27,14,rot=(5,0,-3))
    hoop((x,1.016,3.901),(0,1,0),.29,.0072,'6d6253',cloth,32,6,scale=.704)
    sectional((x,1.267,4.152),(.672,.269,.085),.032,'554e42',15,(13,0,-2))
    # Keep the back of the seat open. The ref's thin bent frame doesn't read
    # like a roof slab; a canvas canopy hasn't been installed.
    ribbon([(x-.379,.865,4.231),(x-.401,1.332,4.252),(x-.393,1.544,4.212),(x-.318,1.59,4.182),
            (x+.302,1.584,4.181),(x+.385,1.539,4.213),(x+.401,1.331,4.248),(x+.392,.857,4.213)],
           .022,'778480',rust,12)
    ribbon([(x-.38,1.3,3.551),(x-.148,1.28,3.506),(x+.153,1.282,3.5),(x+.39,1.3,3.551)],.0144,'99998e',plain,11)
    soft_circ((x,.913,3.435),(x,.919,3.196),.119,'5f7d89',17,24,.106)
    oval(x,.916,3.184,.202,.205,.063,'d6c59f',plain,25,13)
    hoop((x,.916,3.190),(0,0,1),.108,.0125,'a8a69b',plain,28,8)
    # Beaded mudguard, rolled over the front tyre instead of a hard blue strip.
    def fender(u,v):
        a=(u-.525)*pi*1.17
        out=.402+.021*cos((v-.5)*pi)-.016*ease((abs(v-.5)-.39)/.11)
        return (x+(v-.5)*(.215+.041*cos(pi*u)),.363+out*cos(a),3.211+out*sin(a))
    fabric(fender,28,10,'5f7c8a',17)
    for q in [0,1]:
        ribbon([fender(j/28,q) for j in range(29)],.0068,'70828a',17,7)
    soft_circ((x-.781,.472,5.355),(x+.781,.472,5.355),.033,'716d62',rust,15)
    # Far wheel remains suspended; near wheel stays removed beside the pump.
    wheel(x-.65,.469,5.354,.296,0,False,True,True)
    soft_circ((x+.648,.475,5.354),(x+.742,.475,5.354),.146,'594f42',rust,20,.139)
    soft_circ((x+.739,.475,5.354),(x+.788,.475,5.354),.071,'918778',rust,13)
    for i in range(5):
        a=tau*i/5
        y=.475+.103*cos(a);z=5.354+.103*sin(a)
        soft_circ((x+.745,y,z),(x+.774,y,z),.0119,'9b8b73',rust,9)
    for i in range(4):
        a=x-.24+.17*i
        ribbon([(a,.748,4.402),(a+.137,.824,4.737),(a+.105,.734,4.997),
                (a-.045,.553,5.224),(a+.062,.628,5.451)],.008,vary('483a31'),15,8)
    solid('FrontWheelAndFork',x,.513,3.298,.319,1.03,.879)
    solid('TrikeSeat',x,.732,3.937,.743,.961,.649)
    solid('Steering',x,1.291,3.52,.825,.13,.139)
    solid('CabBackRail',x,1.326,4.18,.842,.528,.133)
    solid('FrameOnStands',x,.472,5.063,1.571,.936,1.94)
    group('12_Mounted_Cargo_Bed_and_Lift')
    # One repair state, seen from every angle: rear bed is still mounted to the
    # suspended frame; the engine and near rear wheel are out. No duplicate bed.
    def bedfloor(u,v):
        return (x+1.329*(u-.5),.785+.014*sin(v*15)*sin(pi*u)+.015*sin(pi*v),4.224+1.645*v)
    fabric(bedfloor,14,19,'667f88',17)
    for q in [-1,1]:
        side=x+q*.665
        def board(u,v):
            y=.797+v*.315
            vz=4.23+1.643*u
            bow=.015*sin(v*pi)+.012*sin(pi*u)+.008*sin(u*11+v*3)
            return (side+q*bow,y+.008*sin(u*16)*v,vz)
        fabric(board,23,7,'607c87' if q>0 else '557280',17)
        for y in [.815,.971,1.103]:
            ribbon([(side+q*.009,y+.011*sin(j/12*pi)+.006*sin(j),4.225+1.648*j/12) for j in range(13)],.0116,'789097',17,7)
        for z in [4.263,4.795,5.397,5.842]:
            soft_circ((side+q*.026,.776,z),(side+q*.027,1.328,z+U(-.014,.015)),.0194,'647d84',17,10,.0173)
            for y in [.86,1.074]:
                soft_circ((side+q*.028,y,z),(side+q*.044,y,z),.011,'9b9484',rust,8)
        ribbon([(side,1.134,4.256),(side,1.313,4.253),(side+q*.006,1.337,4.317),
                (side+q*.009,1.321,5.779),(side+q*.006,1.307,5.857),(side,1.132,5.861)],.019,'697f83',17,11)
    for z in [4.257,5.86]:
        back=(z>5)
        sectional((x,.945,z),(1.312,.266,.041),.012,'597586',17)
        for y in [1.093,.816]:
            hewn_beam((x-.645,y,z),(x+.645,y+.006,z),.029,.027,'739099',17,.005)
        if back:
            for q in [-1,1]:
                sectional((x+q*.552,.885,z+.028),(.103,.051,.025),.007,'924b3c',rust)
                hewn_beam((x+q*.293,.854,z+.025),(x+q*.293,1.072,z+.028),.023,.027,'567280',17,.005)
    solid('MountedBed',x,1.05,5.04,1.382,.58,1.709)
    wheel(4.726,.077,2.616,.296,1,False,True,True)


    group('13_Engine_Sack_and_Drips')
    x=4.763
    z=4.113
    old_sack_shadow=geom_marker()
    patch(x, .013, z, 1.070, .912, '574435')
    discard_entries(old_sack_shadow)
    fabric(lambda u, v:(x+(u-.5)*.987+.12*(v-.5), .025+.008*sin(24*u+7*v), z+(v-.5)*.72+.04*sin(u*6)), 9, 7, 'b49d6b')
    motor(x,.026,z,.943)
    solid('Engine', x, .342, z, .669, .661, .557)
    old_sockets=geom_marker()
    lathe(4.791, .014, 3.427, [(0, .159), (.084, .204), (.093, .209)], '8a8172', plain, 14)
    post(4.791, .109, 3.427, .194, .004, '3f3834')
    for _ in range(14):
        xx=4.791+U(-.121, .121)
        zz=3.427+U(-.095, .095)
        post(xx, .114, zz, .022, U(.009, .038), vary(steel), plain, 6)
    discard_entries(old_sockets)
    deterministic_details(removed_engine_service,32141)
    # Pump, tube and corrugated oil cans
    x=1.397
    z=2.371
    box(x, .042, z, .301, .057, .107, soot, rust)
    post(x, .049, z, .043, .479, brick, rust)
    post(x, .522, z, .014, .257, chrome)
    cyl((x-.121, .779, z), (x+.118, .779, z), .022, blackwood, wood, 7)
    tube([(x, .096, z), (x+.134, .197, z-.076), (x+.238, .119, z-.173), (x+.207, .018, z-.37), (x+.084, .018, z-.39)], .014, rubber)
    solid('FootPump', x, .4, z, .244, .788, .092)
    solid('SpareTyre', 4.726, .09, 2.616, .637, .175, .637)
    drum(5.775, .011, 5.45, .254, .749, '477494')
    drum(5.662, .011, 6.043, .232, .65, 'aa5439')
    solid('Cans', 5.711, .394, 5.761, .581, .789, 1.246)
    group('14_Vise_Tool_Rack_and_Lamp')
    for x in [2.011, 3.754, 5.511]:
        for z in [6.46, 7.071]: box(x, .386, z, .076, .778, .076, grain, wood)
    box(3.742, .813, 6.761, 3.801, .094, .784, oak, wood)
    box(3.742, .864, 6.761, 3.818, .013, .789, '938b81', 23)
    solid('Bench', 3.741, .43, 6.756, 3.815, .86, .784)
    for j in range(5): drum(2.358+j*.544, .011, 6.723, .201, .557, pick(['576e71','856152','847b61','756350']))
    for j in range(5):
        x=2.179+j*.411
        box(x, 1.036, 6.941, .392, .31, .352, vary('bc8b56'), wood)
        box(x, 1.085, 6.762, .192, .072, .009, ivory)
    # Retire the former identical rack and box-built vise. Preserve its RNG
    # draw count so finish colours on neighbouring shelves do not shift.
    for j in range(10):
        U(-.079,.063)
        U(.191,.417)
    deterministic_details(garage_bench_details,32142)
    box(4.691, 2.037, 7.209, 1.892, .076, .091, grain, wood)
    box(4.687, 2.318, 7.029, 2.502, .067, .407, oak, wood)
    for j in range(6):
        x=3.696+j*.408
        h=U(.198, .431)
        box(x, 2.349+h*.5, 7.021, .383, h, .35, vary(pick(['996038', 'bd945f', 'd3a36f'])), wood)
        box(x, 2.402, 6.842, .291, .071, .01, vary('e0c59e'))
        box(x-.123, 2.387+h*.5, 6.837, .033, h-.073, .019, '6a4d3c')
    for j in range(3):
        z=5.396+j*.351
        hoop((5.965, 2.559, z), (1, 0, 0), .136, .023, steel, rust, 12, 5)
        post(5.972, 2.541, z, .032, .068, steel, rust, 7)
    old_scatter=geom_marker()
    for j in range(18):
        x=4.846+U(-.367, .366)
        z=3.728+U(-.4, .31)
        if x<4.557: continue
        post(x, .013, z, .019, .022, vary(steel), plain, 6)
        post(x, .033, z, .009, .028, vary(chrome), plain, 5)
    discard_entries(old_scatter)
    for z in [2.963, 3.337, 5.515]:
        box(1.381, 1.186, z, .049, 1.557, .072, grain, wood)
    for t in [-1, 1]:
        z=6.417+.211*t
        beam((5.864, .597, z), (5.851, 1.943, z+.227), .031, .024, oak)

    for j in [0, 1, 2]:
        x=1.86+j*.617
        hoop((x, 1.804, 7.072), (0, 0, 1), .242, .054, rubber, plain, 18, 6)
        hoop((x+.089, 1.672, 7.021), (0, 0, 1), .156, .01, '504531', plain, 18, 4, scale=1.62)
        panel(9 if j%2==0 else 10, x, 2.392, 7.18, .413, .135)
    for j in range(26): hoop((3.435, 2.325-j*.044, 7.036), (j%2, 0, 1-j%2), .025, .005, steel, plain, 8, 4, scale=1.33)
    panel(8, 6.027, 1.669, 5.874, 1.302, .916, 'left')
    box(6.043, 1.669, 5.874, .024, .999, 1.38, blackwood, wood)
    for i in range(2):
        hoop((6.009, 1.675, 3.589+i*.693), (1, 0, 0), .274, .059, rubber, plain, 19, 6)
        panel(9 if i else 10, 6.026, 2.189, 3.589+i*.693, .422, .145, 'left')
    ribbon([(5.381,.877,6.872),(5.379,1.285,6.872),(5.237,1.591,6.792),(4.982,1.619,6.691),
            (4.872,1.584,6.644),(4.827,1.506,6.620)],.016,'776f60',dull_metal,9)
    sectional((5.38,.885,6.871),(.147,.019,.129),.008,'615c53',dark_iron)
    reflector_shade((4.758,1.381,6.607),(.482,.871,.094),.166,.143,'516457',20)




# Service hardware kept in the same metered scene groups and collision envelopes.
def bolt(a,b,r=.010,c='8e8475'):
    soft_circ(a,b,r,c,19,6)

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

def plate_outline(pts, p, orient, thickness, col, mode=19, bevel=.004, seal=True):
    """Pressed or forged flat shapes from a local 2D outline, with a real bevel."""
    P=V(p)
    ax=V(orient[0]);ay=V(orient[1]);depth=V(orient[2]).normalized()
    cx=sum(a for a,b in pts)/len(pts);cy=sum(b for a,b in pts)/len(pts)
    thick=thickness*.5
    def loop(y,cut):
        out=[]
        for a,b in pts:
            d=V((a-cx,b-cy))
            d0=min(.4,cut/max(d.length,1e-6))
            ra=blend(a,cx,d0);rb=blend(b,cy,d0)
            out.append(P+ax*ra+ay*rb+depth*y)
        return out
    rings=[loop(-thick,.22*bevel),loop(thick-bevel,0),loop(thick,.61*bevel)]
    n=len(pts)
    for m,(a,b) in enumerate(zip(rings,rings[1:])):
        for j in range(n):
            face((a[j-1],a[j],b[j],b[j-1]),tint(col,[.83,1.04][m]),mode)
    if seal:
        face(rings[0][::-1],tint(col,.71),mode)
        face(rings[-1],col,mode)
    
def shop_vise(x,y,z,turn=-8):
    P=V((x,y,z));R=axes(turn)
    def Q(a,b,c):return P+R@V((a,b,c))
    def solid_detail(a,b,c,w,h,d,k,code=cast_enamel,q=.012):
        sectional(Q(a,b,c),(w,h,d),q,k,code,R)
    body='486068'; darkPaint='3e4348'; raw='a19b8d'
    soft_circ(Q(0,.006,0),Q(0,.049,0),.114,darkPaint,cast_enamel,24,.103)
    ring_flange(Q(0,.028,0),(0,1,0),.119,.105,.012,'6e6961',19,24)
    for j in [-1,1]:
        for n in [-1,1]:
            a=.104*j;c=.067*n
            solid_detail(a,.019,c,.064,.038,.073,body,cast_enamel,.008)
            bolt(Q(a,.041,c),Q(a,.052,c),.012,'91897b')
    solid_detail(.044,.063,0,.196,.068,.135,darkPaint,cast_enamel,.018)
    solid_detail(.056,.112,0,.125,.112,.105,body,cast_enamel,.017)
    solid_detail(.073,.154,0,.116,.096,.155,body,cast_enamel,.013)
    # Bevels, fixed jaw and wear where the silver inserts actually meet.
    solid_detail(.075,.205,0,.115,.025,.151,raw,lapped_steel,.005)
    for a in [0,.004]:
        solid_detail(.026+a,.208,0,.013,.027,.153,'877e75',lapped_steel,.002)
        solid_detail(-.052-a,.208,0,.011,.027,.153,'77746a',lapped_steel,.002)
    solid_detail(-.105,.156,0,.132,.101,.147,'415961',cast_enamel,.018)
    solid_detail(-.099,.206,0,.114,.022,.148,'a99d8a',lapped_steel,.006)
    solid_detail(-.107,.109,0,.112,.064,.103,'47555e',cast_enamel,.014)
    solid_detail(-.047,.09,0,.202,.044,.056,'85837a',lapped_steel,.009)
    for q in [-1,1]:
        for j in [0,1]:
            bolt(Q(.015,.204,(.034+.029*j)*q),Q(.019,.204,(.034+.029*j)*q),.0042,'655d50')
    # Front spindle and ball-ended sliding handle, caught mid-turn.
    soft_circ(Q(-.155,.108,0),Q(-.218,.108,0),.019,'82796c',lapped_steel,14,.017)
    soft_circ(Q(-.211,.108,0),Q(-.245,.108,0),.028,'6e6961',19,14,.023)
    A=Q(-.231,.036,-.052);B=Q(-.229,.195,.046)
    soft_circ(A,B,.0086,'a9a192',lapped_steel,12)
    for v in [A,B]:
        oval(v.x,v.y,v.z,.025,.025,.025,'948775',19,10,6)
    # A real loose rear-hub retainer is held between two jaws. The hub itself
    # remains on the raised trike. The thin surfaces catch a quiet rim light.
    axis=R@V((0,0,1))
    ret=Q(-.014,.243,.002)
    ring_flange(ret,axis,.035,.020,.022,'a19987',lapped_steel,22)
    ring_flange(ret+axis*.017,axis,.038,.021,.006,'8e7765',19,22)
    for t in range(4):
        a=t*tau/4
        V0=Q(-.014+.028*cos(a),.243+.028*sin(a),.025)
        bolt(V0,V0+axis*.004,.0045,'686055')
    # Simple filed marks on clamp insert, not lines on floating geometry.
    for q in [-1,1]:
        for j in range(9):
            s=-.068+.017*j
            a=.018 if q>0 else -.048
            soft_circ(Q(a,.222,s),Q(a+.006,.222,s+.005),.00085,'47443f',19,5)

def rag_on_bench(x,y,z,w,d,turn,tone):
    P=V((x,y,z));M=axes(turn)
    def cloth_fold(u,v):
        a=(u-.5)*w+.012*sin(6.*v+3.*u)
        b=(v-.5)*d+.014*sin(8.3*u+4.6*v)
        c=.004+.014*sin(4.7*u+6.3*v)**2+.015*ease((u-.67)/.33)*sin(pi*v)
        return P+M@V((a,c,b))
    fabric(cloth_fold,15,12,tone,cloth)
    ribbon([cloth_fold(u/16,0) for u in range(17)],.0038,'6e695a',cloth,5)
    ribbon([cloth_fold(1,v/16) for v in range(17)],.0038,'6e695a',cloth,5)

def brushed_spanner(x,y,z,L,roll,wall=True,ring=True,c='938b7e'):
    p=V((x,y,z))
    if wall:
        a=V((cos(roll),-sin(roll),0));b=V((sin(roll),cos(roll),0));n=V((0,0,-1))
    else:
        a=V((cos(roll),0,-sin(roll)));b=V((sin(roll),0,cos(roll)));n=V((0,1,0))
    g=min(.041,.143*L)
    P=[(-.50,-.04),(-.62,-.23),(-.85,-.26),(-.89,-.42),(-.79,-.58),(-.68,-.66),(-.50,-.66),
       (-.39,-.49),(-.27,-.38),(-.15,-.35),(.27,-.35),(.39,-.42),(.56,-.64),(.78,-.67),
       (.87,-.59),(.94,-.41),(.87,-.23),(.69,-.19),(.56,-.038),(.29,-.025)]
    pts=[(u*g,v*g) for u,v in P]
    plate_outline(pts,p-b*(L*.92),(a,b,n),.012,c,19,.002)
    B=p-b*(L*.924)
    A=p-b*.011
    hewn_beam(A,B,g*.61,.013,c,19,.003)
    if ring:
        ring_flange(p,n,g*.716,g*.483,.0063,c,19,12)
    else:
        soft_circ(p-n*.004,p+n*.006,g*.48,'8e8476',19,9)
    # A small flat forging mark pressed into the handle, no fake machine text.
    for i in range(2):
        v=p-b*(L*.438+.012*i)+n*.009
        soft_circ(v-a*.005,v+a*.006,.001,'6b635b',19,6)

def box_tin_open(x,y,z,turn,w,d,h,tone):
    P=V((x,y,z));M=axes(turn)
    def Q(a,b,c):return P+M@V((a,b,c))
    sectional(Q(0,.007,0),(w,.013,d),.005,tone,4,M)
    for q in [-1,1]:
        sectional(Q(q*(w*.5-.008),h*.5,0),(.013,h,d),.004,tint(tone,1.05),4,M)
        sectional(Q(0,h*.5,q*(d*.5-.007)),(w,h,.012),.004,tint(tone,.98),4,M)

def paint_trace(x,y,z,w,d,tone,rot=0,intensity=1,n=14):
    # Feathered rough surface pass shares the underlying stone/noise coordinates.
    # Vertex alpha stays reserved for BVH AO, radial opacity rides in UV0.y.
    V0=V((x,y,z));M=axes(rot);rings=[]
    spikes=[U(.73,1.18) for _ in range(n)]
    for rad,mask in [(.46,.95),(.70,.62),(1,0)]:
        ring=[]
        for i in range(n):
            a=tau*i/n;v=spikes[i]*rad
            ring.append(V0+M@V((w*.5*v*cos(a),y*.001*rad,d*.5*v*sin(a))))
        rings.append((ring,mask*intensity))
    for (a,am),(b,bm) in zip(rings,rings[1:]):
        for j in range(n):
            k=j-1
            face((a[k],a[j],b[j],b[k]),tone,uv=[(21,am),(21,am),(21,bm),(21,bm)])
    for j in range(n):
        a,m=rings[0]
        face((V0,a[j-1],a[j]),tone,uv=[(21,intensity),(21,m),(21,m)])



def garage_floor_wear():
    floorColor='a09685'
    # The grime follows the workshop activity: a lift bay, the removed engine
    # and the apron where a hand pump actually sits. The walking lane stays clear.
    for x,z,w,d,angle,strength in [
        (2.819,5.301,1.41,.74,-9,.67),(3.327,5.344,.631,.531,-17,.49),
        (4.823,4.087,1.381,.973,13,.83),(4.88,3.672,.481,.241,-29,.55),
        (4.618,3.501,.353,.204,34,.44),(4.720,2.654,.683,.629,0,.46),
        (1.576,2.527,.436,.423,-29,.29),(5.677,5.757,.830,1.101,2,.58),
        (3.866,6.049,.321,.526,-11,.43),(4.302,6.115,.368,.491,16,.36),
    ]:
        paint_trace(x,.0102+.00036*U(0,1),z,w,d,floorColor,angle,strength,13)
    for x,z,sgn in [(3.899,5.683,1),(3.762,5.943,-1),(4.164,6.039,1),(4.333,6.289,-1)]:
        # Heel and ball, not a repeated giant sole decal in the walking route.
        a=-11+sgn*12
        paint_trace(x,.0107,z,.093,.127,floorColor,a,.43,9)
        paint_trace(x+.029*sgn,.0108,z+.114,.107,.143,floorColor,a,.38,9)
        for j in range(3):
            paint_trace(x+.029*sgn,.011+.00011*j,z-.024+j*.024,.084,.012,floorColor,a,.27,8)

def garage_bench_details():
    group('14_Vise_Tool_Rack_and_Lamp')
    # Iron sole and lugs sit flush on real metal facing at y=.8705.
    shop_vise(4.302,.8708,6.532)
    # Fewer labels and objects; the clean side of the same rag has rail sockets,
    # working tools and the narrow tin containing the removed hardware.
    rag_on_bench(4.95,.873,6.704,.413,.267,13,'7d7465')
    brushed_spanner(5.039,.907,6.682,.199,-1.66,False,True,'938c7e')
    box_tin_open(5.397,.872,6.617,7,.279,.162,.054,'817562')
    for u,v in [(-.086,-.035),(-.037,-.045),(.039,-.006),(.081,-.027)]:
        x=5.397+u;z=6.617+v
        ring_flange((x,.888,z),(0,1,0),.013,.006,.0041,'8e826f',19,13)
        if u>0:bolt((x,.885,z),(x+.037,.889,z+.022),.0066,'7a7268')
    for x,z in [(4.88,6.684),(4.901,6.718),(4.853,6.751)]:
        ring_flange((x,.895,z),(0,1,0),.013,.007,.008,'8c897b',19,13)
    # Drawer has a thumb-shaped quarter-elliptical lip; top is a replaced sheet
    # of dull steel. Burnishing and black marks concentrate near the vise.
    for x,z,w,d in [(4.307,6.561,.651,.279),(4.566,6.64,.305,.314),(5.151,6.743,.284,.209)]:
        paint_trace(x,.872+U(0,.0005),z,w,d,'938b81',-17,.45,13)
    for j in range(7):
        t=U(0,1);x=4.07+U(0,.42);z=6.395+U(0,.185)
        soft_circ((x,.8724,z),(x+.055+U(-.014,.02),.8734,z+.014),.0011,'9e988b',19,5)
    for x in [2.092,2.527,2.959,3.379,3.816]:
        # Stabilising wear nails in older planks.
        for q in [-1,1]:
            bolt((x,.772,6.361),(x,.772,6.355),.0062,'62594d')
    # Size changes and one vacant hook below the shelf. Both shapes are
    # forged with real openings rather than stamped silhouettes or Y blocks.
    rack=[(3.895,1.898,.222,-.061),(4.096,1.918,.278,.053),(4.273,1.876,.201,-.104),
          (4.481,1.926,.31,.103),(4.689,1.895,.262,-.036),(4.911,1.903,0,0),
          (5.132,1.874,.312,-.106),(5.372,1.896,.207,.039),(5.57,1.877,.261,.094)]
    for i,(x,y,L,rot) in enumerate(rack):
        # Forged bent peg through wooden block and eye of correct size.
        z=7.167-U(0,.009)
        ribbon([(x,2.034,7.184),(x,2.034,z-.044),(x,y-.012,z-.045),
                (x+.013,y+.001,z-.092)],.0046,'787165',19,7)
        if L>0:
            brushed_spanner(x,y,z-.086,L,rot,True,True,
                            ['938e82','827c70','9c9285','888275'][i%4])
        else:
            # Tool removed to the bench at this location. A small bare patch
            # on the wood is all that remains.
            panelCenter=(x,y-.082,7.249)
            plate_outline([(-.037,.043),(-.023,-.066),(.016,-.091),(.027,.048)],
                        panelCenter,((1,0,0),(0,1,0),(0,0,-1)),.003,'715a49',wood,.0008)
    # Folder corner with three small mechanical notes punched in, no new
    # printed numbers or texture atlas on owner signage.
    for x,h in [(2.122,1.134),(3.247,1.117)]:
        p=(x,h,6.753)
        plate_outline([(-.052,-.025),(.050,-.023),(.054,.022),(-.049,.026)],
                     p,((1,0,0),(0,1,0),(0,0,-1)),.004,'c1aa80',cloth,.0011)
        for r in range(3):
            z=6.749; y=h-.011+.010*r
            ribbon([(x-.038,y,z),(x-.024,y+.002,z),(x-.011,y-.001,z),
                    (x+.009,y+.001,z),(x+.030-.010*r,y,z)],.00086,'796754',plain,4)

def removed_engine_service():
    group('13_Engine_Sack_and_Drips')
    # Exact old service position and contact envelope. Parts are segregated
    # into a low open metal pan on the cloth, not scattered into the aisle.
    x=4.791;z=3.43
    box_tin_open(x,.0103,z,-12,.322,.25,.030,'80796a')
    R=axes(-12);P=V((x,.025,z))
    for a,b,l in [(-.100,-.07,.049),(-.050,-.034,.046),(.027,-.059,.053),(.064,-.033,.037),(-.041,.054,.037)]:
        Q=P+R@V((a,.011,b))
        soft_circ(Q+R@V((-.012,0,0)),Q+R@V((l,0,.013)),.0056,'818274',19,8)
        bolt(Q+R@V((-.015,.002,-.003)),Q+R@V((-.028,.002,-.006)),.010,'7c7162')
    for a,b in [(.095,.041),(.081,.069),(.009,.064)]:
        t=P+R@V((a,.009,b))
        ring_flange(t,(0,1,0),.018,.0079,.0039,'968877',19,12)
    # A 12 mm spanner at rest on the edge of the parts tray.
    brushed_spanner(4.881,.044,3.438,.151,1.19,False,True,'8b8173')



def threshold_flag(x,k,c):
    # A set of hand-cut flat stones, reusing the old exact collision slab.
    # Matching but imperfect edges leave only shallow dirt-packed seams.
    left=x-.112+.016*sin((k+.1)*3.6)
    right=x+.112+.016*sin((k+1.1)*3.6)
    p0=3.847+.018*sin((k+.11)*3.4)
    p1=3.847+.018*sin((k+1.11)*3.4)
    pts=[(left+.019,p0+.003),(right-.014,p1+.003),(right-.004,p1+.019),
         (right+.007*cos(k*3.6),4.035),(right-.002,4.177),
         (left+.002,4.182),(left+.004*cos((k-1)*3.6),4.038),
         (left+.004,p0+.023)]
    P=V(((left+right)*.5,0,4.024))
    def ring(mult,y):
        return [((a-P.x)*mult+P.x,y+.0029*sin(i*2.73+k*1.89),(b-P.z)*mult+P.z)
                for i,(a,b) in enumerate(pts)]
    C=ring(1,-.007); D=ring(1,.018); F=ring(.948,.0275)
    for i in range(8):
        face((C[i-1],C[i],D[i],D[i-1]),tint(c,.69),step_stone)
        face((D[i-1],D[i],F[i],F[i-1]),tint(c,.853),step_stone)
        face((F[i-1],F[i],(P.x,.029,P.z)),tint(c,.99+.012*sin(i*2.7)),step_stone)
    face(C[::-1],tint(c,.67),step_stone)


def worn_leaf_board(x,z,w,d,c,k):
    # Same outer extents as the old boards, with a 2-6 mm irregular heel and
    # beveled corners matching the wear at the old lime/wood threshold.
    y0=.010+.0041*(1+sin(k*4.98))
    y1=2.1535
    def rim(y, ww, dd, cut, twist):
        coords=[(-ww+cut,-dd),(ww-cut,-dd),(ww,-dd+cut),(ww,dd-cut),
                (ww-cut,dd),(-ww+cut,dd),(-ww,dd-cut),(-ww,-dd+cut)]
        return [(x+ax+.0012*twist, y+.0029*twist*ax/max(.019,ww), z+az) for ax,az in coords]
    rings=[rim(y0,w*.5-.0027,d*.5-.0046,.0039,sin(k*4.79)),
           rim(y0+.069,w*.5,d*.5,.0028,0),
           rim(y1,w*.5,d*.5,.0027,0)]
    for j,(u,v) in enumerate(zip(rings,rings[1:])):
        for i in range(8):
            face((u[i-1],u[i],v[i],v[i-1]),tint(c,.88 if j==0 else 1),old_leaf)
    face(rings[0][::-1],tint(c,.83),old_leaf)
    face(rings[-1],tint(c,.99),old_leaf)


def hanging_pull(q,y,z):
    # A closed forged eye riveted through the backplate. The ring hangs from
    # its uppermost end and can rest within the existing open-leaf collision.
    base=(.647 if q<0 else .669)*q
    n=V((-q,0,0))
    P=V((base,y,z))
    eye=P+n*.018+V((0,.037,.002))
    soft_circ(P+V((0,.051,-.001)),eye+V((0,.011,0)),.012,'817263',dark_iron,10)
    hoop(eye,(0,0,1),.014,.0048,'73695d',dark_iron,12,5)
    center=P+n*.025+V((0,-.006,.002))
    axis=V((q*.997,.081*q,.038))
    a,b,d=frame(axis)
    steps=19
    sg=smooth_patch()
    prev=None
    for j in range(steps+1):
        u=tau*j/steps
        turn=b*cos(u)+d*sin(u)
        node=center+.041*(b*cos(u)*.86+d*sin(u))
        thick=.0063*(1+.13*sin(4*u))
        joint=[node+thick*(turn*cos(tau*k/5)+a*sin(tau*k/5)) for k in range(5)]
        if prev:
            # The lower palm arc is cleaner, not bright gold or a neon outline.
            factor=ease((y+.014-node.y)/.057)
            col=tuple(blend(A,B,factor) for A,B in zip(color('675c53'),color('a79d87')))
            for k in range(5):
                face((prev[k-1],joint[k-1],joint[k],prev[k]),col,dark_iron,sg=sg)
        prev=joint


def dwelling_hardware():
    group("26_Threshold_Rafter_Loom_and_Stones")
    # Pivot passes through alternately riveted knuckles. Every strap meets the
    # fixed jamb or open leaf; no handles projects past the old collision jamb.
    for q in [-1,1]:
        X=.657*q
        for y in [.244,1.929]:
            pivot=V((X,y,4.415))
            n=V((-q,0,0))
            for j in range(4):
                Q=pivot+V((0,.029*(j-1.5),0))
                soft_circ(Q+V((0,-.0128,0)),Q+V((0,.0128,0)),.0142,'746a61',dark_iron,13)
            soft_circ(pivot+V((0,-.066,0)),pivot+V((0,.065,0)),.0055,'989384',19,10)
            for o in [-1,1]:
                bolt(pivot+V((0,.065*o,0)),pivot+V((0,.074*o,0)),.0109,'847a6b')
            # Thin hammered iron flange with three riveted mounting positions.
            plate_outline([(-.123,-.030),(.005,-.032),(.008,.033),(-.101,.033),(-.127,.024)],
                (X+q*.005,y,4.395),((0,0,1),(0,1,0),n),.013,'64564b',dark_iron,.003)
            plate_outline([(0,-.038),(.199,-.031),(.262,-.016),(.284,0),(.268,.017),(.196,.030),(0,.036)],
                (X+q*.006,y,4.414),((0,0,1),(0,1,0),n),.014,'62564b',dark_iron,.0027)
            for off in [-.081,-.031,.037,.112,.212]:
                c=V((X-.005*q,y+.006*cos(off*67),4.414+off))
                soft_circ(c,c+n*.007,.0083,'8e8578' if off>0 else '756e63',19,9,.0068)
        # The cast keyplate has a back-seat and a tiny slotted key opening.
        y=1.002;Z=4.927
        plate_outline([(-.042,-.080),(.039,-.080),(.052,-.061),(.052,.055),(.034,.075),
                       (-.035,.075),(-.052,.056),(-.052,-.059)],
                       ((.647 if q<0 else .669)*q,y,Z),((0,0,1),(0,1,0),(-q,0,0)),.012,'65574d',dark_iron,.0024)
        a=(.647 if q<0 else .669)*q
        for t in [-.059,.057]:
            bolt((a-.006*q,y+t,Z-.018),(a-.014*q,y+t,Z-.018),.0066,'887c6a')
        cyl((a-.006*q,.958,Z+.019),(a-.012*q,.958,Z+.019),.0086,'292725',plain,12)
        sectional((a-.013*q,.948,Z+.019),(.009,.025,.0078),.002,'2e2b28',plain)
        hanging_pull(q,y,Z)
    # Sunk repaired threshold ends, wood pegged to stone instead of floating.
    for q in [-1,1]:
        a=q*.644;z=4.210
        roughstone(a,.043,z,.144,.09,.304,'8b8375',q*13)
        sectional((a,.075,4.284),(.079,.105,.152),.014,'80705f',wood)
        bolt((a,.121,4.261),(a,.127,4.261),.0093,'746a5a')
    # Visible patina on the existing center stones is in the local paint;
    # no repeated raised stripes on the walked surface.
    # Missing yard gate gets evidence, not a new blocking gate: rusted strap
    # remnants on an old repaired pier, and a modest keeper loop opposite.
    for i,(y,z0) in enumerate([(.239,.489),(.707,.505)]):
        P=(-1.030,y,z0)
        plate_outline([(-.058,-.057),(.053,-.061),(.061,.032),(.036,.052),(-.058,.049)],P,
                       ((0,0,1),(0,1,0),(1,0,0)),.012,'5c4f46',dark_iron,.004)
        for z in [z0-.036,z0+.039]:
            bolt((-1.021,y+.022,z),(-1.012,y+.022,z),.0078,'796d61')
        soft_circ((-1.013,y-.041,z0-.009),(-1.013,y+.019,z0-.009),
                  .012 if i else .011,'6a5d50',dark_iron,10)
        soft_circ((-1.013,y+.019,z0-.009),(-1.013,y+.028,z0-.009),
                  .0079,'8a7c67',dark_iron,9,.0065)
    sectional((1.029,.599,.459),(.029,.086,.071),.006,'625749',dark_iron)
    for y in [.574,.626]:
        bolt((1.012,y,.479),(1.007,y,.479),.0075,'807564')
    hoop((1.002,.596,.456),(0,0,1),.023,.0067,'716558',dark_iron,15,5,scale=.80)

def tin_train():
    group('22_Window_Toy_Steam_Locomotive')
    x=-4.246;y=.951;z=8.395
    def Q(a,b,c):return (x+a,y+b,z+c)
    hotTyre='46403a';grey='928579';bluePaint='476679';red='87473a'
    # Braced shelf with fully rounded corners. Small bits of wear are where
    # the toy's steel wheel flange and brass buffer have rubbed on the wood.
    sectional((x,.945,z),(.629,.026,.157),.009,'865f42',wood)
    for p in [-.213,-.146,.041,.143]:
        ribbon([Q(p-.015,.009,-.072),Q(p-.004,.010,-.032),Q(p+.001,.010,.048)],.0019,'a17f59',wood,5)
    sectional(Q(0,.069,0),(.521,.030,.119),.0066,red,17)
    for q in [-1,1]:
        ymid=[(-.214,.024,.022),(-.150,.028,.026),(-.068,.045,.043),(.039,.045,.043),(.146,.044,.042)]
        for i,(a,b,r) in enumerate(ymid):
            soft_circ(Q(a,b,q*.046),Q(a,b,q*.075),r,hotTyre,19,16,r*.971)
            ring_flange(Q(a,b,q*.078),(0,0,1),r*.885,r*.665,.0034,'87706a',19,14)
            soft_circ(Q(a,b,q*.075),Q(a,b,q*.079),r*.31,red,17,16)
            if i>=2:
                for j in range(6 if q<0 else 4):
                    g=tau*j/(6 if q<0 else 4)+.11
                    soft_circ(Q(a+(r*.23)*cos(g),b+(r*.23)*sin(g),q*.077),
                              Q(a+r*.735*cos(g),b+r*.735*sin(g),q*.077),.0017,'977664',19,5)
                bolt(Q(a-.006,b-.008,q*.082),Q(a-.006,b-.008,q*.089),.0045,grey)
        hewn_beam(Q(-.074,.038,q*.086),Q(.145,.037,q*.086),.0068,.0061,'ad9885',19,.0017)
        hewn_beam(Q(-.071,.042,q*.087),Q(-.195,.069,q*.077),.0057,.0059,'8e8279',19,.0015)
        # Working covers for the buffer rod and tiny engraved gas lines.
        soft_circ(Q(-.212,.070,q*.087),Q(-.169,.070,q*.088),.0083,grey,19,11)
        ribbon([Q(-.217,.102,q*.061),Q(-.167,.136,q*.062),Q(.025,.137,q*.062),Q(.079,.147,q*.063)],
               .0021,'9d876a',19,5)
    soft_circ(Q(-.207,.137,0),Q(.092,.137,0),.061,bluePaint,17,21,.058)
    for a in [-.166,.014,.081]:
        ring_flange(Q(a,.136,0),(1,0,0),.0639,.0571,.0035,'9c7e62',19,22)
    soft_circ(Q(-.235,.135,0),Q(-.196,.136,0),.0498,'4c4946',19,23,.060)
    soft_circ(Q(-.242,.135,0),Q(-.233,.135,0),.0381,'626057',19,20)
    oval(x-.248,y+.135,z,.013,.069,.069,'58544a',19,21,8)
    bolt(Q(-.253,.137,-.021),Q(-.256,.137,-.021),.0033,'a89b84')
    for j in range(10):
        a=tau*j/10
        bolt(Q(-.236,.135+.045*cos(a),.045*sin(a)),Q(-.239,.135+.045*cos(a),.045*sin(a)),.00175,'897d68')
    lathe(x-.158,y+.183,z,[(0,.025),(.029,.019),(.062,.021),(.071,.032),(.081,.033)],
          '514a43',19,14)
    ring_flange(Q(-.158,.265,0),(0,1,0),.032,.023,.004,'736257',19,18)
    lathe(x-.019,y+.190,z,[(0,.021),(.017,.018),(.027,.013),(.029,.005)],'b49a6d',19,20)
    for q in [-1,1]:
        C=q*.063
        # Cut-out cab windows; the four pressed frame sides leave a real
        # opening. Folded cream lining gives a tinplate, not plastic, finish.
        for a,w in [(.078,.022),(.202,.023)]:
            sectional(Q(a,.174,C),(w,.150,.012),.0038,bluePaint,17)
        for b,h in [(.111,.029),(.224,.038)]:
            sectional(Q(.140,b,C),(.134,h,.012),.0033,bluePaint,17)
        for a,b in [(.096,.137),(.195,.132),(.082,.210),(.204,.220)]:
            bolt(Q(a,b,q*.068),Q(a,b,q*.071),.0019,'9d8969')
        for b in [.141,.207]:
            hewn_beam(Q(.089,b,C+q*.007),Q(.191,b,C+q*.007),.0028,.0030,'a9977b',19,.0009)
    sectional(Q(.135,.111,0),(.165,.032,.116),.0037,'4c463e',17)
    sectional(Q(.19,.155,0),(.051,.056,.096),.0046,'5b5046',19)
    def cover(u,v):
        az=(v-.5)*.164
        return Q(.137+(u-.5)*.185,.248+.018*cos(pi*(v-.5))-.006*sin(pi*u)**3,az)
    fabric(cover,8,7,'434849',19)
    for u in [0,1]:
        ribbon([cover(u,j/14) for j in range(15)],.0038,'656057',19,6)
    for q in [-1,1]:
        soft_circ(Q(-.245,.073,q*.037),Q(-.270,.073,q*.037),.0079,'8d7c65',19,10)
        ring_flange(Q(-.269,.073,q*.037),(1,0,0),.011,.0044,.004,'6d5a4c',19,11)
    # Faint unpolished brass wind-up key laid within the toy's own footprint.
    hoop(Q(.242,.016,.045),(0,1,0),.015,.0029,'9a886c',19,14,5,s=.11,e=5.88,scale=.62)

def bedside_details():
    group('23_Lamp_Thermos_and_Torch')
    # Bedside cabinet follows the existing support and drawer fronts; worn
    # feet, escutcheons, cable descent and lamp switch make it grounded.
    for h in [.223,.356,.489]:
        a=-5.13; z=6.704
        plate_outline([(-.062,-.020),(.058,-.020),(.072,-.011),(.070,.014),(.052,.019),(-.053,.020),(-.072,.009),(-.070,-.011)],
                      (a,h,z),((0,0,1),(0,1,0),(1,0,0)),.0137,'87745c',19,.0028)
        for d in [-.064,.062]:
            bolt((a+.007,h,z+d),(a+.014,h,z+d),.0049,'a2937b')
        ribbon([(a+.012,h,z-.040),(a+.036,h-.021,z-.022),(a+.047,h-.029,z),
                (a+.037,h-.021,z+.024),(a+.012,h,z+.040)],.0068,'a18861',19,9)
    # The lamp is plugged by a flexible visible lead behind the nightstand.
    ribbon([(-5.715,.631,6.868),(-5.769,.628,6.875),(-5.842,.609,6.849),(-5.883,.517,6.783),
            (-5.874,.391,6.768),(-5.879,.204,6.758),(-5.884,.137,6.704),
            (-5.914,.129,6.496),(-5.909,.277,6.392)],.0042,'464239',15,8)
    sectional((-5.899,.274,6.375),(.039,.099,.066),.009,'897965',19)
    sectional((-5.667,.657,6.831),(.027,.010,.028),.004,'8c7c61',19)
    # Circular wipe marks support the worn thermos, without floating clutter.
    for w in [.078,.084]:
        hoop((-5.665,.616,6.499),(0,1,0),w,.0017,'8f7255',wood,24,5,s=.02,e=4.5)


def sill_hardware():
    group('26_Threshold_Rafter_Loom_and_Stones')
    for q in [-1,1]:
        x=-4.265+q*.650
        for y in [1.128,1.879]:
            z=8.490
            P=V((x-q*.017,y,z))
            soft_circ(P+V((0,-.037,0)),P+V((0,.037,0)),.0103,'716e62',19,12)
            for o in [-1,1]:
                bolt(P+V((0,.035*o,0)),P+V((0,.044*o,0)),.0074,'908576')
            plate_outline([(-.11,-.029),(.014,-.029),(.018,.026),(-.10,.025)],
                          (P.x+q*.005,y,z),((0,0,1),(0,1,0),(-q,0,0)),.009,'787063',4,.0019)
            for t in [-.073,-.025]:
                bolt((P.x-q*.002,y+.002,z+t),(P.x-q*.006,y+.002,z+t),.0049,'8b8372')
        x=x+.052*q
        for h,z2 in [(1.452,8.066),(1.520,8.069)]:
            soft_circ((x-.011*q,h,z2),(x+.003*q,h,z2),.0112,'7d7364',19,10)
        ribbon([(x,1.452,8.066),(x+.025*q,1.460,8.109),(x+.025*q,1.512,8.109),
                (x,1.520,8.069)],.0059,'918473',19,9)


def table(x,y,z,w,d,h,c=oak,legs=.064):
    # Square workshop joinery, polished corner radii and small shifts at joints.
    body=vary(c,.041)
    darkcoat=(c=='684331')
    mode=18 if darkcoat else wood
    for q in [-1,1]:
        for f in [-1,1]:
            # Slightly splayed feet. Rounded arrises read as worn hardwood,
            # without shrinking the actual functional footprint.
            x0=x+q*(w/2-.066)
            z0=z+f*(d/2-.066)
            hewn_beam((x0+q*.011,y+.003,z0+f*.009),(x0-q*.015,y+h-.035,z0-f*.016),
                legs,legs*1.07,tint(body,U(.85,1.04)),mode,.009)
            for u in [.096,h-.133]:
                a=x0-q*.004;b=z0-f*.003
                cyc=.0049 if u<.12 else .0066
                soft_circ((a,y+u,b+f*.047),(a,y+u,b+f*.049),cyc,'635143',plain,7)
        sectional((x,y+h-.120,z+q*(d/2-.059)),(w-.084,.118,.043),.007,body,mode)
        sectional((x+q*(w/2-.058),y+h-.121,z),(.047,.109,d-.120),.007,body,mode)
    sectional((x,y+h-.030,z),(w,.061,d),.016,body,mode)
    # Two tiny plank seams, polished by use; no exaggerated giant texture lines.
    if w>.75:
        for q in [-1,1]:
            J=z+d*.163*q
            ribbon([(x-w*.47,y+h+.001,J),(x-w*.25,y+h+.001,J-.007),(x+w*.17,y+h+.001,J+.001),
                    (x+w*.469,y+h+.001,J+.004)],.0017,tint(c,.61),wood,4)

def stool(x,y,z,ang=0):
    # Three shallow seat planks slightly out of square, visible bevel and wear.
    r=axes(ang)
    p=V((x,y,z))
    for a in (-1,1):
        for b in (-1,1):
            hewn_beam(p+r@V((a*U(.168,.184),.009,b*.132)),
                      p+r@V((a*.141,.351,b*.095)),.039,.044,vary(grain,.115),bevel=.006)
        sectional(p+r@V((a*.152,.233,0)),(.037,.038,.206),.004,vary(oak,.092),wood,ang)
        sectional(p+r@V((0,.154,a*.106)),(.312,.038,.036),.005,vary(grain,.078),wood,ang)
    for i in range(3):
        sectional(p+r@V((U(-.005,.006),.351+U(-.002,.003),-.080+.081*i)),
                  (.413,.039,.079),.0085,vary('926850',.074),wood,ang+U(-1.37,1.37))


def interior():
    group('15_Old_Paper_and_Pinned_Timetable')

    # Borrow the reference's large patchwork areas, with hems lifting off the
    # earthen wall and printable fronts only in a minority of the sheets.
    def pasted(ctr,right,up,raised,layer=0):
        center=V(ctr)
        u,v,N=V(right),V(up),V(raised)
        length=u.length; height=v.length
        roll=U(-.085,.085)
        u,v=u+v*(length*roll/height),v-u*(height*roll/length)
        cell=pick([3,4,13,3,4,13])
        lx=U(.012,.34);ly=U(.0,.35)
        rx=U(.649,.998);uy=U(.556,.870)
        if U(0,1)<.147:
            lx*=.44;ly*=.66;rx=1;uy=1
        color0=vary(pick(['c7a77d','cfba95','dbcea5','e3cca6','e3cdad','d1baa0','d5b68a']),.092)
        cx,cy=cell%4,3-cell//4
        # Four edges have tears of different depths and two softened corners.
        n=16
        rs=[(U(-.089,.018),U(-.049,.049)) for i in range(n)]
        for i in range(n):
            a,t=rs[i]
            if i in (2,5,9,13):
                rs[i]=(a*U(1.05,2.7)-U(.005,.057),t)
        g=pick([-1,1])
        lift=U(.008,.047) * (1.+.37*layer)
        def start(i):
            q=i%4 / 4
            if i<4:return (q,0)
            if i<8:return (1,q)
            if i<12:return (1-q,1)
            return (0,1-q)
        rings=[]
        for scale in (.52,1.0):
            rr=[]
            for i in range(n):
                s,t=start(i)
                ret,wig=rs[i]
                s=.5+(s-.5)*scale+(wig if i<4 or 8<=i<12 else (s-.5)*ret)*scale
                t=.5+(t-.5)*scale+(wig if 4<=i<8 or i>=12 else (t-.5)*ret)*scale
                s=max(-.009,min(1.009,s));t=max(-.009,min(1.009,t))
                curl=lift*ease((abs(s-.5)-.33)/.168)*ease((.52-t)/.48)
                curl+=.0034*(1.+sin(s*39+t*23))*scale
                curl+=.003*max(t-.69,0)*sin(14*s+9*t)*(1+3*layer)
                a=center+u*(s-.5)+v*(t-.5)+N*(curl+.0008)
                map_uv=((cx+.012+.976*(lx+s*(rx-lx)))*.25,(cy+.010+.973*(ly+t*(uy-ly)))*.25)
                rr.append((a,map_uv))
            rings.append(rr)
        def polygon(seq,col):
            face([p for p,_ in seq],col,uv=[uv for _,uv in seq])
        for c,d in zip(rings,rings[1:]):
            for j in range(n):
                polygon((c[j-1],d[j-1],d[j],c[j]),tint(color0,1.+.017*sin(j*2.6)))
        polygon(rings[0],color0)
        # Pressed and curling edges use the same sheet; no loose triangular
        # overlays, which read as repeated stickers and can cut through posters.
        rnd.random()
        rnd.random()
    def layer(x,y,z,normal,k):
        if normal[0]:
            pasted((x,y,z),(0,0,normal[0]*U(.458,.695)),(0,U(.429,.698),0),normal,k)
        else:
            pasted((x,y,z),(-normal[2]*U(.457,.71),0,0),(0,U(.421,.664),0),normal,k)
    # Slightly overlapping layers follow clusters, leaving exposed triangles at
    # floor, corners and ceiling. Calendar and timetable read cleanly on top.
    for j in range(5):
        for i in range(8):
            z=4.668+i*.499+U(-.069,.073)
            y=.39+j*.499+U(-.081,.077)
            if not (i in (1,6) and j in (0,4)) and U(0,1)>.13:
                layer(.825-.0018*j-.0019*i,y,z,(-1,0,0),0)
            if i<4 and j<4 and not (i==0 and j==3) and U(0,1)>.19:
                layer(-2.801+.0031*j+.0019*i,y-.023,z,(1,0,0),0)
        for i in range(7):
            x=-2.516+i*.509+U(-.078,.065)
            y=.392+j*.505+U(-.082,.091)
            off=.0029*j+.00113*i
            if i<3 and not (j==0 and i==0) and U(0,1)>.135:
                layer(x,y,4.372+off,(0,0,1),0)
            if (i!=6 or j<3) and U(0,1)>.15:
                layer(x,y,8.469-off,(0,0,-1),0)
    layer(-2.756,1.345,5.293,(1,0,0),1)
    layer(-2.753,1.254,6.126,(1,0,0),1)
    layer(-2.525,2.195,8.420,(0,0,-1),1)


    # Orange calendar, timetable, belt and one corded bare bulb.
    panel(5,-1.798,1.838,4.432, .673, .938, 'back')
    box(-1.798, 2.318, 4.403, .706, .032, .032, oak, wood)
    panel(6,-2.726, 1.847, 6.088, 1.116, .731, 'right')
    for z in [5.568, 6.594]: cyl((-2.733,2.166,z),(-2.711,2.166,z), .017, '895426', plain, 7)
    for q in [-1, 1]:
        post(-2.725,2.194, 6.088+.505*q, .016, .025, brass)
    hoop((.776, 1.697, 5.837), (1, 0, 0), .16, .023, '402f25', wood, 15, 5, scale=2.16)
    tube([(-2.737, 2.736, 4.577), (-2.737, 2.47, 5.431), (-2.737, 2.841, 6.352), (-2.737, 3.45, 6.366), (-1.357, 3.56, 6.372), (-1.357, 2.519, 6.372)], .011, dark, plain, 6)
    post(-1.357, 2.457, 6.372, .061, .127, soot)
    oval(-1.357, 2.366, 6.372, .172, .216, .172, 'ffefad', bulb, 12, 7)
    group('16_Table_Biscuit_Tin_and_Radio')
    x=-1.383
    z=6.224
    patch(x, .011, z, 1.695, 1.387, '81623f')
    table(x, .01, z, 1.201, .928, .782, '684331', .085)
    solid('EightSeatTable', x, .397, z, 1.201, .798, .928)
    for a, b, rot in [(-2.268, 6.104, -71), (-1.255, 5.625, 8), (-1.749, 6.794, -8)]:
        stool(a, .012, b, rot)
        solid('Stool', a, .184, b, .396, .369, .252, rot)
    for _ in range(5): hoop((x+U(-.358, .339), .794, z+U(-.294, .27)), (0, 1, 0), U(.043, .117), .004, '826244', plain, 18, 4)
    for j in range(7):
        a=U(-.53,.44); b=U(-.36,.36)
        patch(x+a,.795,z+b,U(.018,.093),U(.013,.049),vary('9b7655',.071),18,7)

    # Old radio faces the old doorway; second original panel faces the room through a sound grille.
    x=-1.627
    z=6.031
    y=.801
    sectional((x,.939,z),(.407,.263,.142),.018,'805a39',wood)
    box(x, .938, z+.069, .392, .226, .018, blackwood, wood)
    panel(11, x, .937, z+.08, .382, .215, 'back')
    panel(11, x, .937, z-.073, .381, .214)
    tube([(x-.158, 1.063, z), (x-.158, 1.108, z), (x+.141, 1.108, z), (x+.141, 1.063, z)], .011, blackwood)
    cyl((x-.156, 1.062, z-.032), (x-.42, 1.548, z+.043), .006, steel, plain, 6)
    cyl((x-.418, 1.546, z+.042), (x-.566, 1.901, z+.089), .0035, chrome, plain, 6)
    oval(x-.566, 1.902, z+.089, .019, .019, .019, steel, plain, 6, 4)
    x=-1.153
    z=6.048
    lathe(x, .798, z, [(0, .046), (.166, .047), (.202, .02), (.253, .018)], '582e21', plain, 12)
    post(x, .86, z, .048, .078, 'e1c387')
    post(x, 1.048, z, .021, .021, 'a9251c')
    # Hinged aluminium lunch tin, sticks and a round biscuit tin filled with loose screws.
    x=-1.599
    z=6.47
    sectional((x,.843,z),(.296,.094,.183),.018,'a9a798',plain,-8)
    sectional((x,.893,z),(.303,.019,.188),.008,'c3bbab',plain,-8)
    for j in [0, 1]: cyl((x-.11, .912, z+.016*j), (x+.165, .912, z+.046+.018*j), .0057, cut, wood, 6)
    x=-1.101
    z=6.405
    post(x, .797, z, .113, .105, '9e442a', rust, 16)
    post(x, .903, z, .108, .003, soot, plain, 16)
    hoop((x, .902, z), (0, 1, 0), .112, .005, chrome, plain, 15, 4)
    for j in range(18):
        a=U(0, tau)
        r=U(.009, .08)
        xx=x+r*cos(a)
        zz=z+r*sin(a)
        h=U(.909, .941)
        cyl((xx, h, zz), (xx+U(-.019, .018), h+.009, zz+.025), .005, chrome, plain, 6)
        post(xx, h, zz, .01, .011, steel, plain, 6)
    group('17_Red_Motorcycle_on_Carton')
    x=-1.723
    z=4.847
    roughstone(x,.007,z,2.018,.023,.778,'ab8d6d',2,mud,True)
    for i in range(4): box(x-.696+.453*i, .024, z, .012, .003, .708, '80623c', wood, 2)
    for q in [-1, 1]: wheel(x+q*.629, .339, z, .314, 2, True)
    for q in [-1, 1]:
        a=z+q*.119
        cyl((x-.63, .34, a), (x-.374, 1.038, a), .026, chrome, plain, 8)
        cyl((x-.634, .334, a), (x-.51, .677, a), .039, '992b20', rust, 8)
        tube([(x-.439, .821, a), (x-.171, .338, a), (x+.283, .35, a), (x+.509, .765, a), (x-.387, .782, a)], .031, soot, rust)
        cyl((x+.208, .397, a), (x+.639, .34, a), .031, steel, rust, 8)
        cyl((x+.434, .712, a), (x+.609, .336, a), .027, chrome, plain, 7)
        cyl((x-.373, 1.028, z), (x-.328, 1.123, z+.292*q), .018, steel, plain, 7)
        cyl((x-.328, 1.123, z+.213*q), (x-.303, 1.123, z+.345*q), .024, dark, plain, 7)
        tube([(x-.343, 1.121, z+.249*q), (x-.373, 1.328, z+.261*q), (x-.323, 1.37, z+.326*q)], .009, chrome)
        oval(x-.327, 1.37, z+.328*q, .061, .084, .106, '726e66', plain, 8, 5)
    oval(x-.142, .829, z, .609, .274, .339, 'b03e25', rust, 14, 6)
    oval(x+.449, .796, z, .796, .165, .384, '2f2b29', plain, 14, 5)
    box(x+.421, .718, z, .511, .159, .266, 'a33d25', rust)
    box(x+.831, .79, z, .142, .099, .22, 'bc251a')
    motor(x+.015, .235, z, .721)
    tube([(x-.095, .429, z+.106), (x-.099, .23, z+.158), (x+.237, .176, z+.166), (x+.88, .277, z+.183)], .041, steel, rust)
    cyl((x+.249, .193, z+.164), (x+.897, .29, z+.183), .054, chrome, rust, 9)
    cyl((x-.455, .889, z), (x-.586, .889, z), .111, steel, plain, 12)
    cyl((x-.578, .887, z), (x-.601, .887, z), .097, 'f3dea4', plain, 12)
    # Red tank stripe, worn saddle edge, front and rear mudguards.
    for q in [-1, 1]:
        box(x-.129, .861, z+.166*q, .267, .014, .015, 'cba774', plain, (0, 0, 3))
        for j in range(10):
            a=(-.51+j*.095)*pi
            b=a+.097*pi
            def guard(k, n): return (x+q*.629+.374*sin(n), .339+.374*cos(n), z+.091*k)
            face([guard(1, a), guard(-1, a), guard(-1, b), guard(1, b)], '7d392c' if q<0 else dark, rust)
    # Dark open helmet hanging by a strap.
    tube([(x-.309, 1.121, z+.315), (x-.43, 1.037, z+.347), (x-.277, .867, z+.378)], .012, rubber)
    oval(x-.273, .836, z+.349, .289, .296, .26, '395071', plain, 12, 7)
    oval(x-.313, .797, z+.423, .233, .153, .139, '24232a', plain, 10, 5)
    solid('Motorbike', x, .562, z+.043, 1.925, 1.149, .691)
    group('18_Hall_Sideboard_and_Water_Jar')
    x=-.205
    z=8.179
    table(x, .01, z, 1.34, .504, .662, grain, .068)
    box(x, .403, z, 1.29, .396, .441, oak, wood)
    for q in [-1, 1]:
        box(x+.314*q, .422, 7.952, .595, .289, .039, grain, wood)
        a=x+.314*q
        for z0 in [7.944]:
            sectional((a,.429,z0-.013),(.130,.029,.015),.005,'76685a',19)
            ribbon([(a-.050,.432,z0-.028),(a-.029,.418,z0-.044),(a+.027,.418,z0-.045),
                    (a+.052,.433,z0-.029)],.0045,'98846a',19,9)
        for off in [-.269,.269]:
            bolt((a+off,.424,7.929),(a+off,.424,7.923),.0043,'766859')
        for h in [.311,.533]:
            bx=a+q*.285
            soft_circ((bx,h-.023,7.927),(bx,h+.022,7.927),.0072,'796f61',19,11)
    box(x, .971, z, .723, .591, .434, '473e35', wood)
    sectional((x-.047,.967,z-.228),(.561,.448,.034),.012,'3d3f3d',19)
    oval(x-.044,.967,z-.234,.530,.407,.073,'3b4142',22,23,13)
    for yy in [.902,1.033]:
        soft_circ((x+.281,yy,z-.221),(x+.281,yy,z-.266),.030,'7b7363',19,17,.027)
        for j in range(9):
            a=j*tau/9
            dx=.026*cos(a);dy=.026*sin(a)
            soft_circ((x+.281+dx,yy+dy,z-.269),(x+.281+dx,yy+dy,z-.260),
                      .0013,'9b8d74',19,5)
    for j in range(5):
        yy=.975+.013*j
        sectional((x+.280,yy,z-.211),(.083,.0042,.0053),.0009,'5a564b',19)
    ribbon([(x+.244,.773,z+.174),(x+.339,.747,z+.198),(x+.397,.633,z+.203),
            (x+.442,.459,z+.204),(x+.516,.393,z+.212)],
           .0045,'484137',15,7)
    fabric(lambda u, v:(x+1.024*(u-.5), 1.28-.259*max(0, (abs(u-.5)-.353)/.147)-.164*max(0, (.21-v)/.21)+.011*sin(u*32+v*13), z+.688*(v-.5)), 22, 8, 'ffffff', atlas=12)
    for q in [-1, 1]: cyl((x, 1.286, z), (x+q*.372, 1.8, z+.082), .006, steel, plain, 6)
    solid('Sideboard', x, .662, z, 1.34, 1.324, .513)
    crock(-1.463, .01, 8.151, .77, '694832', True)
    solid('WaterJar', -1.463, .342, 8.151, .595, .678, .538)


def chamber():
    group('19_Wooden_Bed_and_Crates')
    x=-4.895
    z=7.726
    patch(x, .011, z, 2.053, 1.45, '67432a')
    for q in [-1, 1]:
        for t in [-1, 1]:
            sectional((x+q*.958,.355,z+t*.535),(.081,.711,.081),.009,grain,wood)
        box(x, .362, z+q*.531, 1.976, .153, .082, oak, wood)
        box(x+q*.956, .372, z, .077, .158, 1.126, oak, wood)
    box(x, .415, z, 1.998, .075, 1.105, blackwood, wood)
    for j in range(5): box(x-.947, .572+j*.09, z, .054, .076, 1.069, vary(grain), wood)
    for j in range(3):
        a=-5.511+j*.604
        b=7.405+U(-.075, .084)
        crates=axes(-3+j*5)
        C=V((a,.037,b))
        sectional(C,(.473,.050,.490),.005,'77573a',wood,-3+j*5)
        for q in [-1,1]:
            sectional(C+crates@V((q*.206,.111,0)),(.043,.188,.496),.006,vary('79583c',.08),wood,crates)
            for m in range(2):
                sectional(C+crates@V((0,.065+m*.094,q*.241)),(.491,.072,.026),
                          .004,vary('835b3b',.09),wood,crates)
        for q in [-1,1]:
            sectional(C+crates@V((q*.189,.089,-.252)),(.037,.175,.032),.003,vary(grain),wood,crates)
        if j==1:
            # Worn deep handle gap and greasy contents visible through it.
            sectional(C+V((.018,.099,.023)),(.32,.148,.348),.028,'443c2f',rust,-11)
        for m in range(3):
            r=U(.043, .076)
            hoop((a+U(-.127, .116), .236, b+U(-.145, .135)), (U(-.48, .59), 1, .411), r, .018, steel, rust, 8, 4)
    solid('Bed', x, .332, z, 2.016, .679, 1.143)
    group('20_Faded_Army_Quilt')

    # A padded and worn quilt, loaded against the frame rather than sitting
    # on top of a completely square block. Its edges roll downward at the seam.
    def bed(u,v):
        dx=(u-.5)*1.914; dz=(v-.5)*1.145
        edge=max(abs(u-.5)*2,abs(v-.5)*2)
        welt=ease((edge-.89)/.11)
        tuft=.021*abs(sin(u*pi*8)*sin(v*pi*5))+.013*sin(u*15+v*12)
        dip=.021*math.exp(-((u-.325)/.16)**2-((v-.60)/.27)**2)
        return (x+dx*(1-.016*sin(v*pi)**4),.556+tuft-dip-.068*welt,z+dz)
    fabric(bed,35,22,'878251')
    def sideQuilt(u,v):
        if u<.25:a,b=u*4,0
        elif u<.5:a,b=1,(u-.25)*4
        elif u<.75:a,b=1-(u-.5)*4,1
        else:a,b=0,1-(u-.75)*4
        px,py,pz=bed(a,b)
        shift=sin(pi*v)*.022
        return px+shift*(a-.5),py-.052*v,pz+shift*(b-.5)
    fabric(sideQuilt,49,4,'6a6947')
    for i in range(1,8):
        ribbon([V(bed(i/8,j/24))+V((0,.003,0)) for j in range(25)],.0017,'9d986a',cloth,5)
    for i in range(1,5):
        ribbon([V(bed(j/31,i/5))+V((0,.003,0)) for j in range(32)],.0017,'a29870',cloth,5)
    ribbon([sideQuilt(j/64,.27) for j in range(65)],.0047,'968b61',cloth,5)

    def pillow(px,pz,w,d,dy,turn,c):
        pivot=V((px,.602+dy,pz));mat=axes(turn)
        def skin(u,v):
            # Rounded rectangle with compressed seams and slumped middle.
            r=(sin(pi*v)**.315);a=tau*u
            sx=math.copysign(abs(cos(a))**.57,cos(a))
            sz=math.copysign(abs(sin(a))**.62,sin(a))
            X=.5*w*r*sx; Z=.5*d*r*sz
            lift=-.038*cos(pi*v)
            if v>.5:lift*=1.9
            lift+=.011*sin(a*12+.7)*r**3-.019*ease((v-.79)/.21)
            return pivot+mat@V((X,lift,Z))
        fabric(skin,28,15,c)
        ribbon([skin(j/40,.48) for j in range(41)],.0065,tint(c,.73),cloth,6)
    pillow(-5.414,7.777,.58,.842,0,-6,'d8bb91')
    # Soft piles of fabric at the foot. Three asymmetric folds curl and drape
    # beyond the near edge, so a spare cover reads as cloth, not a wedge.
    def covers(u,v):
        ridge=sin(u*14.3+v*5.83+.7+.39*sin(v*12.8))
        ridge2=sin(v*17.1+u*8.8)
        edge=ease((.232-v)/.232)*(.147+.037*sin(19*u)) + .039*ease((u-.88)/.12)
        mound= .134*math.exp(-((u-.61)/.38)**2-((v-.57)/.33)**2)
        sag=.038*ridge2*ease((v-.15)/.76) + .032*ridge
        X=-4.782+.874*u+.076*sin(v*13.8+u*2.)+.039*sin(v*7.39)
        Y=.585+.065*sin(pi*u)+mound+.054*ridge**2+sag-edge
        Z=7.047+1.145*v+.026*sin(23*u+8.6*v)+.075*sin(4.7*u+6.1*v)*abs(v-.5)
        a=(X-x)/1.914+.5
        b=(Z-z)/1.145+.5
        # Enforce fabric over mattress and then release over its very edge.
        # This keeps the softly draped hem, with no quilt poking through above.
        inside=min(a,1-a,b,1-b)
        floor=bed(max(0,min(a,1)),max(0,min(b,1)))[1]+.016
        Y+=max(floor-Y,0)*ease((inside+.03)/.033)
        return X,Y,Z
    fabric(covers,35,23,'cdbb95')
    for f in [0,1]:
        ribbon([covers(f,j/38) for j in range(39)],.0067,'a89573',cloth,6)
        ribbon([covers(j/49,f) for j in range(50)],.0056,'aa9978',cloth,6)
    for j in range(2):
        a=.7+.13*j
        def rolled(u,v):
            v1=.211+u*.765
            sx,sy,sz=covers(a,v1)
            g=pi*(v-.5)
            return sx+.083*sin(g),sy+.043*cos(g)-.012*sin(v1*23.4),sz-.014*cos(g)
        fabric(rolled,19,8,pick(['b29f7f','c0a881','c5b398']))


    group('21_Mosquito_Net')

    # Hung from the rafters. Taut ties remain readable against a sagging,
    # translucent net; opening is turned back toward the foot, away from the sill.
    def veil(u,v):
        # Last segment is gathered near the head; hem creases stretch outward.
        x=-5.871+(u-.13)*(.413+.833*v**2+.51*(1-v)**4)+.134*sin(v*3.8+u)
        y=.584+v*1.862+.255*u*ease(v)
        z=7.071+.18*v**4+.054*cos(23*u+v*8)+.059*sin(4*v+u*.8)
        return x,y,z
    def farCloth(u,v):
        x=-5.898+.037*sin(27*u-4*v)+.056*v
        y=.57+1.932*v+.108*u*v
        z=7.129+u*1.11+.055*cos(u*8)*sin(v*3)
        return x,y,z
    def top(u,v):
        return (-5.901+1.956*u,
                2.436+.275*sin(pi*u)-.112*sin(pi*u)*sin(pi*v)+.07*v*sin(pi*u),
                7.079+v*1.152+.036*sin(pi*u)*sin(pi*v))
    def farEnd(u,v):
        x=-5.877+1.902*u
        y=.649+v*1.827+.256*sin(pi*u)*v-.071*sin(u*11)
        z=8.241+.055*sin(33*u+v*3)+.044*sin(v*3.1)-.061*sin(pi*v)
        # Stop before the very center of the opening, leaving the toy visible.
        return (x-.56*u,y,z)
    fabric(veil,32,21,'e2cdb0',net)
    fabric(farCloth,23,17,'d7b994',net)
    fabric(top,29,14,'d8bd95',net)
    fabric(farEnd,24,18,'d7be9c',net)
    def foot(u,v):
        return (-5.86+1.926*u, 2.421+.275*sin(pi*u)-.264*v-.066*sin(u*pi*4)*v,
                7.079+.041*sin(u*44+v)+.021*v*sin(pi*u))
    fabric(foot,32,7,'d9c2a1',net)
    ribbon([veil(1,j/24) for j in range(25)],.0061,'c5a77f',cloth,5)
    ribbon([veil(j/34,.404) for j in range(35)],.009,'9a714d',cloth,7)
    ribbon([foot(j/48,1) for j in range(49)],.004,'cfb089',cloth,5)
    for P,Q in [((-5.907,2.422,7.073),(-5.911,2.831,6.995)),
                ((-3.938,2.421,7.073),(-3.908,2.813,7.005)),
                ((-5.891,2.448,8.225),(-5.919,2.865,8.178)),
                ((-3.936,2.434,8.228),(-3.901,2.799,8.312))]:
        W=V(P).lerp(V(Q),.64);W.x-=.011
        ribbon([P,W,Q],.0039,'997557',cloth,6)
    ribbon([(-4.913,2.709,7.083),(-4.927,2.928,7.143),(-4.918,3.166,7.152)],.0044,'947351',cloth,6)


    deterministic_details(tin_train,32143)
    group('23_Lamp_Thermos_and_Torch')
    x=-5.501
    z=6.704
    table(x, .014, z, .739, .66, .599, '64402e')
    solid('Bedside', x, .313, z, .747, .623, .669)
    box(x, .345, z, .68, .362, .573, '68412b', wood)
    for j in [0, 1, 2]:
        box(x+.343, .223+j*.133, z, .044, .106, .551, oak, wood)
    deterministic_details(bedside_details,32144)
    x=-5.64
    z=6.82
    post(x, .615, z, .107, .031, '485b4a', cast_enamel)
    ribbon([(x,.629,z),(x+.001,.902,z),(x+.044,1.056,z-.043),
            (x+.135,1.137,z-.074),(x+.267,1.131,z-.083),
            (x+.286,1.106,z-.099)],.012,'988465',dull_metal,9)
    reflector_shade((x+.26,.984,z-.094),(.216,.965,-.148),.137,.127,'526958',20)
    x=-5.665
    z=6.499
    # Fire-red enamel over rolled steel; rolled shoulder, discoloured lip
    # and stable base. No brass bands that emit light at night.
    lathe(x,.619,z,[(0,.071),(.011,.074),(.040,.081),(.286,.081),(.305,.076),
                   (.345,.061),(.388,.051),(.395,.052)],'9c483a',fired_enamel,20)
    for h,r,w in [(.013,.080,.009),(.064,.082,.003),(.296,.080,.006),(.392,.054,.009)]:
        ring_flange((x,.619+h,z),(0,1,0),r,r-.0036,w,'827c6d',dull_metal,18)
    lathe(x,1.016,z,[(0,.051),(.010,.052),(.045,.048),(.056,.044)],'8b8476',dull_metal,19)
    ribbon([(x+.054,.93,z),(x+.085,.914,z),(x+.104,.886,z),
            (x+.108,.771,z),(x+.089,.746,z),(x+.065,.743,z)],.010,'824e3b',fired_enamel,10)
    x=-5.285
    z=6.54
    post(x, .618, z, .052, .076, '7e7864', rust, 12)
    post(x, .695, z, .043, .002, soot)
    for j in range(5):
        a=x+U(-.03, .03)
        b=z+U(-.027, .027)
        cyl((a, .698, b), (a+.009, .719+U(0, .022), b+.018), .005, ivory, plain, 5)
    cyl((-5.233, .647, 6.68), (-5.248, .647, 6.891), .027, dark, plain, 8)
    cyl((-5.249, .647, 6.882), (-5.257, .647, 6.937), .03, steel, plain, 9, .045)
    group('24_Chair_Blue_Overalls_and_Trunk')
    x=-5.489
    z=5.791

    # Actual chair rails and seat; coat spans the backrest and sinks onto the
    # seat, with two differently folded sleeves and a turned-out cuff.
    for q in [-1,1]:
        J=z+q*.203
        hewn_beam((x-.237,.015,J),(x-.311,.959,J+q*.012),.041,.046,grain,bevel=.008)
        hewn_beam((x+.209,.013,J+q*.014),(x+.188,.44,J),.046,.051,oak,bevel=.008)
        hewn_beam((x-.247,.436,J),(x+.236,.437,J),.047,.061,oak,bevel=.007)
        hewn_beam((x-.228,.211,J),(x+.207,.214,J),.029,.04,grain,bevel=.006)
    for h in [.63,.777,.919]:
        sectional((x-.24-(h-.517)*.129,h,z),(.032,.077,.456),.009,oak,wood,rot=(0,0,-6))
    for j in range(4):
        sectional((x-.182+j*.131,.446,z),(.129,.047,.473),.008,vary('8b6742',.138),wood)
    def jacket(u,v):
        # u crosses the backrest; v traverses collar, seat and near hem.
        k=(u-.5)*2
        h=(.928-.54*ease((v-.13)/.58)-.119*ease((v-.72)/.28))
        trail=.035*sin(19.2*u+5.12*v)+.019*sin(35*u-13*v)
        ar=.032*cos(u*11+v*8)*ease((v-.36)/.51)
        px=x-.268+.48*ease(v/.86) + trail*.53 + .038*ease(v)
        py=h + trail*(.31+.8*ease(v)) + .041*cos(k*4.72)*(1-v)**2
        pz=z+.235*k*(.851+.166*sin(pi*v)) + .049*sin(v*7.7+u*.48)+ar
        return (px,py,pz)
    # Faded sleeves darker than shoulder, ordinary blue factory cotton.
    fabric(jacket,31,24,'3e6079',cloth)
    for q in [0,1]:
        ribbon([jacket(q,j/37) for j in range(38)],.0055,'314c63',cloth,6)
    for j in range(7):
        q=.16+j*.101
        a,b,c=jacket(.475,q)
        if j in [0,1]:continue
        oval(a+.016,b+.002,c,.024,.018,.019,'726958',plain,11,7)
    def sleeve(side):
        # Tangent tube with a squashed fabric cross-section and changing fold
        # radius (not clothing-shaped pipes hanging rigidly from the torso).
        def center(v):
            px=x-.244+.187*ease(v/.56)+.224*ease((v-.37)/.64)
            py=.863-.398*ease(v/.70)-(.156 if side<0 else .035)*ease((v-.59)/.42)
            pz=z+side*(.216+.092*sin(v*pi*.81)-(.148 if side>0 else -.011)*ease((v-.42)/.58))
            return V((px,py,pz))
        def surf(u,v):
            p=center(v)
            tangent=center(v+.004)-center(v-.004)
            if tangent.length<.001:tangent=V((.32,-.62,0))
            _,a,b=frame(tangent)
            g=tau*u
            r=(.079-(.040 if side>0 else .034)*v)*(1.+.166*cos(v*30.+u*10.)+.14*sin(v*35+u*14))
            curve=a*(r*cos(g))+b*(.574*r*sin(g))
            return p+curve
        fabric(surf,18,19,'36566d' if side<0 else '426780')
        for h in [.069,.899,.944]:
            ribbon([surf(j/27,h) for j in range(28)],.0031,'5d777f',cloth,5)
    for q in [-1,1]:
        sleeve(q)
    # Two cuffs on opposite sides and a scrap of cloth in the hollow of the seat.
    def clothbundle(u,v):
        X=x+.148+(u-.501)*.341+.018*sin(v*8)
        Z=z+(v-.50)*.307+.051*sin(u*4+v*4)
        lift=.036*sin(pi*u)*sin(pi*v)+.018*sin(v*13.4+u*14)
        Y=.503+lift-.149*ease((X-x-.252)/.061)
        # Keep the on-seat folds above the polished wood and hang the free
        # section over its edge rather than interpolating through the chair.
        Y+=max(0,.492-Y)*ease((x+.27-X)/.036)
        return X,Y,Z
    fabric(clothbundle,22,19,'b09a76',cloth)
    ribbon([clothbundle(1,j/21) for j in range(22)],.005,'857456',cloth,4)
    # Jacket placket and an asymmetrically crushed breast pocket.
    def pocket(u,v):
        px,py,pz=jacket(.662+.222*u,.218+.221*v)
        return px+.016+.007*sin(u*pi)*sin(v*pi),py+.001,pz
    fabric(pocket,8,9,'476e86',cloth)
    ribbon([pocket(j/18,.04+.047*sin(j*.35)) for j in range(19)],.0041,'64808a',cloth,5)
    ribbon([V(jacket(.468,j/36))+V((.003,0,0)) for j in range(4,36)],.0052,'3c5264',cloth,5)


    solid('Overalls', x, .53, z, .584, 1.067, .741)
    x=-5.587
    z=4.866
    box(x, .281, z, .607, .535, .826, grain, wood)
    box(x, .559, z, .644, .065, .839, oak, wood)
    for q in [-1, 1]: box(x+.312, .292, z+q*.292, .028, .561, .059, '463f34', rust)
    for k in range(8): box(x, .608+k*.016, z, .331, .016, .457, vary('d6c196'), cloth, U(-14, 16))
    for i in range(3):
        a=x-.136+.127*i
        cyl((a, .767, 4.651), (a+.031, .772, 5.131), .049, vary('d7c9a2'), cloth, 11)
        hoop((a+.012, .77, 4.867), (0, 0, 1), .049, .006, grain, wood, 10, 5)
    solid('Trunk', x, .354, z, .641, .694, .846)
    group('25_Framed_Still_and_Watch')
    box(-5.893, 1.666, 6.196, .038, .39, .512, blackwood, wood)
    panel(7, -5.868, 1.666, 6.196, .446, .323, 'right')
    tube([(-5.875, 1.862, 6.003), (-5.881, 2.013, 6.194), (-5.875, 1.862, 6.408)], .005, grain)
    box(-5.882, 1.607, 5.669, .022, .309, .041, dark, wood)
    cyl((-5.871, 1.617, 5.666), (-5.849, 1.617, 5.666), .046, brass, plain, 12)
    cyl((-5.847, 1.617, 5.666), (-5.84, 1.617, 5.666), .036, ivory, plain, 12)


def details():
    group("26_Threshold_Rafter_Loom_and_Stones")
    # Cracks follow exposed plaster along actual window reveals and corners.
    def crack(x, y, z, step, count=7, width=.012, side=0):
        p=V((x, y, z))
        for k in range(count):
            bend=U(-.052, .061)
            q=p+V((bend if side==0 else 0, -step*U(.57, 1.21), bend if side else 0))
            a=V((width if not side else 0, 0, width if side else 0))
            face([p-a*.41, p+a*.61, q+a*.53, q-a*.42], vary('875839', .138), mud)
            if k in [1, 3] and count>3: crack(q.x, q.y, q.z, step*.63, 3, width*.6, side)
            p=q
    for a, b in [(-5.751, 2.74), (-5.168, 2.197), (-4.704, 1.08), (-3.105, 1.823), (-2.799, .889), (-2.122, 2.584), (-1.593, 1.765)]:
        crack(a, b, 4.194, .094, 6, .012)
    for z, h in [(5.727, 2.599), (5.545, 1.456), (6.945, 2.161), (7.416, 1.674)]: crack(-5.914, h, z, .105, 8, .008, 1)
    for x, h in [(-5.443, 2.69), (-5.165, 1.718), (-3.39, 2.277), (-3.244, .918)]: crack(x, h, 8.474, .073, 8, .009)

    # Tiny flaking edges have thickness by the lintel/base; the broad wall
    # keeps a clean silhouette and the enlarged UV material does the field.
    for j,(cx,cy,rx,ry) in enumerate([(-5.662,.634,.168,.366),(-4.758,.519,.257,.378),
                                     (-3.051,.432,.227,.244),(-1.566,.431,.284,.26),(-.917,2.43,.107,.299)]):
        n=18
        p=[]
        for k in range(n):
            g=k*tau/n
            w=U(.61,1.043)
            p.append(V((cx+rx*cos(g)*w,cy+ry*sin(g)*w,4.196+U(-.0024,.001))))
        o=V((cx,cy,4.195))
        for k in range(n):
            face((o,p[k],p[k-1]),vary('ad9378',.034),14)
            if k%6!=2:
                v0=p[k]+(p[k]-o)*.047+V((0,0,-.0023))
                v1=p[k-1]+(p[k-1]-o)*.061+V((0,0,-.0025))
                face((p[k],p[k-1],v1,v0),'e1d0b6',lime)

    for x in [-5.519, -4.272, -3.048, -1.731, -.392, .766]:
        for z in [4.231, 8.619]:
            f=-1 if z<6 else 1
            box(x, 2.658, z+f*.139, .176, .148, .5, vary(blackwood), wood)
            beam((x, 2.317, z), (x, 2.61, z+f*.284), .075, .079, grain)
    for j in range(4): box(-2.577, 2.668+j*.062, 3.888, .011, .046, .009, '80502d')
    # Bent iron latch, ceramic jam jar and a repaired corner of the threshold.
    for a in [-.866, .866]:
        for h in [.477, 2.088]:
            cyl((a, h, 4.169), (a, h, 4.157), .014, brass, plain, 6)
    lathe(-2.255, .913, 3.745, [(0, .047), (.085, .066), (.124, .041), (.138, .043)], '856749', plain, 12)
    post(-2.255, 1.051, 3.745, .042, .014, grain, wood)
    for x, z in [(-1.299, 3.702), (-1.454, 3.832), (-5.931, 2.814), (1.04, 2.316), (-3.924, .313)]:
        for j in range(7):
            a=tau*j/7
            h=U(.091, .288)
            s=U(.027, .064)
            face([(x-s*sin(a), .007, z+s*cos(a)), (x+s*sin(a), .007, z-s*cos(a)), (x+.134*cos(a), h, z+.134*sin(a))], pick(['7e992d', '669c36', '82993e', '688447']), leaf)
    group('27_Cab_Controls_and_Shop_Tools')
    # Little visual joins, calibrated for a person standing at the hand pump.
    x=2.846
    for q in [-1, 1]:
        cyl((x+q*.434, .888, 4.421), (x+q*.445, .919, 4.019), .027, steel, plain, 8)
        tube([(x+q*.246, 1.301, 3.529), (x+q*.221, 1.226, 3.482), (x+q*.149, 1.126, 3.511), (x+q*.161, .805, 3.549), (x+q*.072, .674, 3.653)], .009, rubber, plain, 6)
        cyl((x+q*.17, .839, 3.394), (x+q*.206, .839, 3.371), .039, amber, plain, 10)
        for j in range(3):
            cyl((x+q*(.278+j*.04), 1.307, 3.569), (x+q*(.278+j*.04), 1.299, 3.531), .007, chrome, plain, 6)
        tube([(x+q*.247, .501, 3.858), (x+q*.334, .505, 3.883), (x+q*.339, .511, 4.099)], .025, soot, plain, 8)
    cyl((x, 1.164, 3.462), (x, 1.188, 3.558), .077, '363c3e', plain, 11)
    cyl((x, 1.189, 3.557), (x, 1.192, 3.566), .063, 'd5c3a3', plain, 11)
    box(x, 1.213, 3.568, .013, .054, .007, 'ac4535', plain, rot=(0, 0, 38))
    # Keep the same RNG draw count as the retired row of loose spark plugs.
    for k in range(8): U(.043,.061)
    # Worn brush, folded rags, and little ceramic tray.
    x=-1.286
    z=6.508
    for _ in range(3):
        a=U(-1.558, -1.392)
        b=U(6.262, 6.298)
        hoop((a, .801, b), (0, 1, 0), .017, .004, steel, plain, 9, 4)
    for j in range(4):
        x=-2.561+.096*j
        box(x, .047, 4.981, .051, .055, .06, vary(soot), rust, rot=U(-17, 16))
    deterministic_details(dwelling_hardware,32145)
    deterministic_details(sill_hardware,32146)
    group('28_Curtain_Hems_and_Patchwork')
    # Keep a few loose stitches, not rigid clothing blocks.

    for i in range(9):
        a=-4.922+.199*sin(i*1.2)
        z=7.289+.088*i
        box(a, .589, z, .024, .003, .005, 'b5ac70', cloth, rot=U(-12, 12))
    # Bent glass sight on the bedside torch and a dog-eared paper spine.
    cyl((-5.257, .647, 6.938), (-5.257, .647, 6.943), .035, 'dac584', plain, 9)
    for i in range(5):
        box(-5.397, .67+i*.012, 4.858, .004, .009, .211, vary('947144'), cloth)
    group('29_Dust_Motes')
    # Thin billboards: custom URP shader projects each strip down the real sun.
    for a, b, c, d in [(2.576, 5.24, .159, 2.029), (2.737, 5.54, .113, 2.27), (3.625, 3.915, .086, 1.795), (4.531, 5.36, .176, 2.157), (5.373, 4.54, .080, 1.683), (5.982, 6.62, .143, 1.974)]:
        y=2.79+.112*(b-2.252)-.029
        face([(a-c, y, b), (a+c, y, b), (a+c*1.39, y-d, b), (a-c*1.39, y-d, b)], 'ffffff', uv=[(0, 0), (1, 0), (1, 1), (0, 1)])


def export():
    mat=bpy.data.materials.new("Li_Watercolour")
    mat.use_nodes=True
    tree=mat.node_tree
    nodes=tree.nodes
    attr=nodes.new('ShaderNodeVertexColor')
    attr.layer_name='Paint'
    attr.location=(-951, 324)
    atlas=nodes.new('ShaderNodeTexImage')
    atlas.image=bpy.data.images.load(os.path.join(out, 'Li_Print.png'))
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
    # The editable Blender source uses transparent gauze in its own viewport;
    # Unity receives the same mesh + normals with a dedicated runtime shader.
    mesh_gauze=mat.copy()
    mesh_gauze.name="Li_Gauze_Preview"
    ns=mesh_gauze.node_tree.nodes
    ins=mesh_gauze.node_tree.links
    fac=ns.new('ShaderNodeMath')
    fac.operation='LESS_THAN'
    fac.inputs[1].default_value=19.0
    ins.new(ns.get('Separate XYZ').outputs[0],fac.inputs[0])
    alpha=ns.new('ShaderNodeMath')
    alpha.operation='MULTIPLY_ADD'
    alpha.inputs[1].default_value=.48
    alpha.inputs[2].default_value=.40
    ins.new(fac.outputs[0],alpha.inputs[0])
    ins.new(alpha.outputs[0],ns.get('Principled BSDF').inputs['Alpha'])
    mesh_gauze.surface_render_method='DITHERED'
    matsimple=bpy.data.materials.new("Li_Repair")
    matsimple.diffuse_color=(1, 1, 1, 1)
    obs=[]
    tris=0
    # Short-range AO in vertex alpha. Ignore hanging gauze when baking nearby surfaces.
    import mathutils.bvhtree
    allv=[]
    allf=[]
    for key0, (vp, fp, cp, uv0) in M.items():
        if key0.startswith('21_'): continue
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
        coord=me.uv_layers.new(name='LiLocalXZ')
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
        ob.data.materials.append(mesh_gauze if key.startswith('21_') else mat)
        bpy.context.collection.objects.link(ob)
        ob.select_set(True)
        obs.append(ob)
        print('LI_GROUP', key, len(points), len(faces))
    bpy.context.view_layer.objects.active=obs[0]
    with open(os.path.join(out, 'Li_Contacts.json'), 'w', encoding='utf8') as f: json.dump({'items': COL}, f, ensure_ascii=False, indent=2)
    bpy.context.view_layer.update()
    # Save the editable Blender file with embedded print atlas. Keep FBX textureless; Unity material owns atlas.
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, 'WF_LiRepair.blend'), compress=True)
    # Resolve the two multi-sided yard/trike shapes in Blender before FBX's
    # triangulator can discard their irregular nonplanar faces. The Blender
    # authoring file above retains editable quads and n-gons.
    for obj in obs:
        obj.data.materials[0]=matsimple
        if obj.name.startswith(('03_','11_')):
            tri=obj.modifiers.new('Unity triangulation of profile seams','TRIANGULATE')
            tri.quad_method='SHORTEST_DIAGONAL'
            tri.ngon_method='BEAUTY'
            tri.min_vertices=4
            tri.keep_custom_normals=True
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, 'WF_LiRepair.fbx'), use_selection=True, axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE', path_mode='STRIP', colors_type='SRGB', add_leaf_bones=False, bake_anim=False)
    print('LI_DONE', len(obs), 'groups', len(COL), 'boxes', tris, 'triangles', flush=True)
roofWall()
yard()
workshop()
interior()
chamber()
details()
export()
