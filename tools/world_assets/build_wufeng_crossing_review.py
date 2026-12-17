# -*- coding: utf-8 -*-
"""Rebuild the editor-only Wufeng No. 1 crossing kit. No project assets are overwritten.
python build_wufeng_crossing_review.py --labels <output directory> [CJK bold font]
blender -b --factory-startup -P build_wufeng_crossing_review.py -- <same directory>
Geometry in metres, rail datum at y=0; +X = right, -Z = increasing chainage.
The approach is modelled facing +Z (road user at +Z); its pair is rotated, never mirrored.
"""
import os
import sys
from pathlib import Path

# Atlas regions (exclusive upper right), separated by bleed. Source art is typeset here.
REGION = {
    "name":(23,22,664,160),
    "signal":(26,189,256,309), "approach":(280,189,510,309), "occupied":(534,189,764,309),
    "hold":(26,336,256,456), "fault":(280,336,510,456), "kiloplate":(554,341,845,447),
    "warning":(16,509,551,635), "number":(568,509,1008,635),
    "plates":(16,654,517,786), "aspect":(532,654,806,786), "lever":(817,654,900,711),
    "stop":(16,803,220,1007)
}

def labels(out, font_path):
    from PIL import Image, ImageFont, ImageDraw
    pic=Image.new("RGB",(1024,1024),"#484740")
    d=ImageDraw.Draw(pic)
    # Alpha is etching on the actual cabinet steel, or pigment glow mask on the stop disk. Never opacity.
    relief=Image.new("L",pic.size,255)
    m=ImageDraw.Draw(relief)
    linen,coal,sienna,cream,teal="#f1e7cf","#292c31","#a62d19","#eae0bd","#285053"
    def panel(k,color,border):
        x,y,r,b=REGION[k]
        d.rectangle((x-5,y-5,r+5,b+5), fill=color)
        d.rounded_rectangle((x+6,y+6,r-6,b-6),radius=8,outline=border,width=4)
    def write(x,y,s,pt,color,etched=False,luminous=False):
        f=ImageFont.truetype(font_path,pt)
        a,b,r,h=d.textbbox((0,0),s,font=f)
        pos=(round(x-(a+r)/2),round(y-(b+h)/2))
        d.text(pos,s,fill=color,font=f)
        if etched or luminous:
            m.text(pos,s,fill=0 if luminous else 46,font=f)
    # Dark enamel engraving, not a supersized diagram. Read from the road with ordinary contrast.
    panel("name","#313731","#ada595")
    write(344,88,"道口控制箱",99,"#d8d1b9",etched=True)
    for key,x,y,s in (("signal",141,249,"臂板"),("approach",395,249,"接近"),
                      ("occupied",649,249,"占用"),("hold",141,395,"保持"),("fault",395,395,"故障")):
        panel(key,"#323a34","#323a34")
        write(x,y,s,79,"#e6ddc7",etched=True)
    panel("kiloplate","#a5a295","#545449")
    write(699,391,"K0+185",65,"#2c2e2a",etched=True)
    panel("warning",sienna,linen)
    write(281,572,"红灯停步",85,linen)
    panel("number",teal,linen)
    write(789,572,"K0+185",84,linen)
    panel("plates",cream,coal)
    write(266,721,"雾峰工区 · 01",63,coal)
    panel("aspect",coal,linen)
    write(669,720,"雾 1",81,linen)
    panel("lever",cream,coal)
    write(858,681,"手柄",34,coal)

    # The border is the fired inner ring of a round sign; mesh, not texture alpha, cuts its silhouette.
    d.ellipse((5,792,231,1018),fill="#a82820")
    d.ellipse((16,803,220,1007),fill="#98241b")
    d.ellipse((27,814,209,996),outline="#f0e7d2",width=4)
    write(118,905,"停",126,"#f2ecde",luminous=True)

    from PIL import ImageFilter
    pic.putalpha(relief.filter(ImageFilter.GaussianBlur(.67)))
    pic.save(out / "WF_Crossing_Print.png", optimize=True)


if "--labels" in sys.argv:
    ii=sys.argv.index("--labels")
    path=Path(sys.argv[ii+1]).resolve()
    path.mkdir(parents=True,exist_ok=True)
    font=sys.argv[ii+2] if len(sys.argv)>ii+2 else Path(__file__).resolve().parents[2]/"Assets/Resources/Fonts/MiSans-Semibold.ttf"
    labels(path,str(font))
    raise SystemExit

import bpy
import math
import random
from math import sin,cos,tau,pi
from mathutils import Vector as V, Matrix
out=Path(sys.argv[sys.argv.index("--")+1]).resolve()
assert (out/"WF_Crossing_Print.png").exists(), "Run the --labels step first."
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system="METRIC"
bpy.context.preferences.filepaths.save_version=0
rng=random.Random(185)
pick=rng.choice
u=rng.uniform
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
steel="455057"; dark="263238"; rubber="23262a"; pale="efe5c9"; white="f8efd8"
blue="486d72"; blue2="577f82"; mint="739a92"; ox="9b4e30"; red="be3926"
hot="e94324"; rust="815246"; brass="b58c50"; gold="d99e41"; gleam="bbc0b5"
stone="a39782"; soil="856e53"; sand="b59f81"; wood="926b4e"; bark="624734"
PAINT, STEEL, STONE, TIMBER, TARMAC, EARTH, GRASS, GLOW_A, GLOW_B, ASPECT, NEAR, OCCUPIED, HOLD, INVALID, REFLECT, WORN, SIGNLIGHT, SEM_GLASS, CAB_PAINT, CAB_METAL, CAB_FOLD, CAB_GRIP, CAB_SEAL, CAB_TASK_LENS, BOOM_BAND, BOOM_TAPE = range(2,28)
parts={}
total=0
def rgb(c):
    return tuple(int(c[k:k+2],16)/255 for k in (0,2,4)) if isinstance(c,str) else c

def tint(c,f):
    return tuple(min(1,max(0,k*f)) for k in rgb(c))

def part(key):
    global points, faces, cols, uv
    points=[]; faces=[]; cols=[]; uv=[]
    parts[key]=(points,faces,cols,uv)

def face(p, c, kind=PAINT, coords=None):
    i=len(points)
    points.extend(p)
    faces.append(tuple(range(i+len(p)-1,i-1,-1)))
    cols.append(rgb(c))
    uv.append(coords if coords else ((float(kind),0),)*len(p))

def quad(a,b,c,d,tint,kind=PAINT):
    face((a,b,c,d),tint,kind)

def belt(a,b,c,kind=PAINT):
    # Rings wind counter-clockwise about the extrusion axis.
    for j in range(len(a)):
        quad(a[j-1],a[j],b[j],b[j-1],c,kind)

def beam(a,b,w,h,c,kind=PAINT,bevel=0.,up=Y):
    """Sweep a chamfered section along a vector. w perpendicular to up; h aligned with up."""
    a,b=V(a),V(b)
    f=(b-a).normalized()
    if abs(f.dot(up))>.99:up=Z
    left=up.cross(f).normalized()
    top=f.cross(left).normalized()
    w,h=w/2,h/2
    bvl=min(bevel,w*.7,h*.7)
    if bvl>0:
        coords=[(-w+bvl,-h),(w-bvl,-h),(w,-h+bvl),(w,h-bvl),(w-bvl,h),(-w+bvl,h),(-w,h-bvl),(-w,-h+bvl)]
    else:
        coords=[(-w,-h),(w,-h),(w,h),(-w,h)]
    delta=[left*x+top*y for x,y in coords]
    p=[a+d for d in delta];q=[b+d for d in delta]
    belt(p,q,c,kind)
    face(p[::-1],c,kind);face(q,c,kind)

def box(center,whd,c,kind=PAINT,b=.0,rot=0.):
    v=V(center);w,h,d=whd
    if not rot:
        beam(v-Z*d*.5,v+Z*d*.5,w,h,c,kind,b);return
    a=X*cos(rot)+Y*sin(rot)
    beam(v-a*w*.5,v+a*w*.5,d,h,c,kind,b,up=-X*sin(rot)+Y*cos(rot))

def ring(n,r,along=Z,start=0):
    f=along.normalized()
    p=(Y if abs(f.y)<.98 else Z).cross(f).normalized()
    q=f.cross(p)
    return [(p*cos(tau*j/n+start)+q*sin(tau*j/n+start))*r for j in range(n)]

def tube(a,b,r,c,kind=STEEL,n=12,end=None,cap=True):
    a,b=V(a),V(b)
    rim=ring(n,1,b-a)
    p=[a+s*r for s in rim];q=[b+s*(end if end!=None else r) for s in rim]
    belt(p,q,c,kind)
    if cap:
        face(p[::-1],c,kind); face(q,c,kind)

def line(seq,r,c,kind=STEEL,n=8):
    for a,b in zip(seq,seq[1:]):tube(a,b,r,c,kind,n)

def screw(x,y,z,r=.012,c=gleam):
    tube((x,y,z),(x,y,z+r*.42),r*1.4,dark,n=10)
    tube((x,y,z+r*.36),(x,y,z+r),r,c,n=6)

def label(name,p,w,h):
    x,y,z=V(p)
    l,t,r,b=REGION[name]
    # The approach is seen from +Z. Screen right therefore points to -X.
    coords=[(l,t),(r,t),(r,b),(l,b)]
    face(((x+w/2,y+h/2,z),(x-w/2,y+h/2,z),(x-w/2,y-h/2,z),(x+w/2,y-h/2,z)),
         "ffffff",coords=[(a/1024.,1-bb/1024.) for a,bb in coords])

def round_stop(x,y):
    """The enamel face is the solid pressed header of a steel dish, not a billboard."""
    n=48
    r=.218
    def contour(z,rad):
        return [(x+a.x,y+a.y,z) for a in ring(n,rad)]
    back=contour(.046,r-.007)
    rim=contour(.052,r)
    crown=contour(.062,r)
    inner=contour(.068,r-.006)
    face(back[::-1],"626a66",STEEL)
    belt(back,rim,"545956",STEEL)
    belt(rim,crown,"a1a093",STEEL)
    belt(crown,inner,"781f1b",PAINT)
    # Manufacture attaches the face to the returned rim. There is no extra floating plane.
    l,t,ri,b=REGION["stop"]
    uv=[((l+(ri-l)*(.5-.5*(p[0]-x)/(r-.006)))/1024,
         1-(t+(b-t)*(.5-.5*(p[1]-y)/(r-.006)))/1024) for p in inner]
    face(inner,"ffffff",coords=uv)
    for yy in (-.104,.104):
        # Two slotted retaining clips pass around the square boom; rubbing surfaces exposed.
        box((x,y+yy*.50,.041),(.126,.027,.047),"676960",STEEL,.006)
        beam((x,y+yy*.58,.019),(x,y+yy,.047),.068,.016,"575f5a",STEEL,.005,up=Z)
    for xx,s in ((-.145,-1),(.145,1)):
        box((x+xx,y,-.0475),(.056,.193,.017),"676b61",STEEL,.004)
        for yy in (-.065,.065):
            tube((x+xx,y+yy,-.055),(x+xx,y+yy,-.067),.012,dark,STEEL,n=8)
    for yy in (-.149,.149):
        tube((x,y+yy,.067),(x,y+yy,.0715),.010,"633f34",STEEL,n=10)
        tube((x,y+yy,.071),(x,y+yy,.075),.0075,"a59780",STEEL,n=10)

def plaque(name,x,y,z,w,h,bg=steel,screws=True):
    box((x,y,z),(w+.014,h+.015,.028),bg,STEEL,.008)
    label(name,(x,y,z+.015),w,h)
    if screws:
        for sign in (-1,1):screw(x+sign*(w/2-.026),y,z+.014,.007)

def visor(x,y,z,r,reach):
    # Rolled sheet hood, open underside. The original aspect glass stays visible.
    def band(rad,d):
        return [V((x+rad*cos(a),y+rad*sin(a),z+d*(.48+.52*max(0,sin(a)))))
          for a in [(-.13+1.26*j/20)*pi for j in range(21)]]
    base=band(r,0); tip=band(r,reach)
    outer=band(r+.009,reach)
    for j in range(1,len(base)):
        quad(base[j-1],base[j],tip[j],tip[j-1],dark,STEEL)
        quad(outer[j-1],outer[j],tip[j],tip[j-1],tint(steel,1.21),STEEL)

def lens(x,y,z,r,sag,kind,n=28,cat="451817"):
    """Single convex face with normalised optical coordinates in the FBX Emulsion UVs.
    Groove normals and optics are in the shader, not modeled as micro triangles."""
    def point(rad,j):
        theta=tau*j/n
        uv=(rad*cos(theta),rad*sin(theta))
        return ((x+r*uv[0],y+r*uv[1],z+sag*(1-rad*rad)),(kind+.43*uv[0],.5+.5*uv[1]))
    outer=[point(1.,j) for j in range(n)]
    for rad in (.86,.63,.37,.16):
        inner=[point(rad,j) for j in range(n)]
        for j in range(n):
            f=(outer[j-1],outer[j],inner[j],inner[j-1])
            face([p[0] for p in f],cat,kind,[p[1] for p in f])
        outer=inner
    center=point(0,0)
    for j in range(n):
        f=(outer[j-1],outer[j],center)
        face([p[0] for p in f],cat,kind,[p[1] for p in f])


def lamp(x,y,z,kind):
    tube((x,y,z-.17),(x,y,z-.115),.113,steel,n=16,end=.179)
    tube((x,y,z-.115),(x,y,z),.178,dark,n=24)
    tube((x,y,z-.045),(x,y,z-.03),.204,gleam,n=24)
    tube((x,y,z-.029),(x,y,z-.011),.196,rubber,n=24)
    # Hydroseal lip and narrow compression gasket rather than an exposed glowing button.
    tube((x,y,z-.010),(x,y,z+.011),.145,steel,n=28,end=.139)
    tube((x,y,z+.010),(x,y,z+.031),.138,"352d28",STEEL,n=28,end=.133)
    tube((x,y,z+.029),(x,y,z+.034),.130,rubber,PAINT,n=28,end=.125)
    lens(x,y,z+.035,.127,.040,kind,n=32)
    for angle in (0,pi*.5,pi,pi*1.5):screw(x+.155*cos(angle),y+.155*sin(angle),z-.01,.007)
    visor(x,y,z+.012,.143,.192)

def crossbuck(x,y,z):
    for sign in (-1,1):
        angle=sign*.587
        spine=X*cos(angle)+Y*sin(angle)
        mid=V((x,y,z+.022*sign))
        box(mid,(1.32,.165,.036),pale,PAINT,.009,angle)
        for tip in (-1,1):
            p=mid+spine*(tip*.555)
            box(p,(.168,.167,.038),red,REFLECT,.005,angle)
            box(mid+spine*(tip*.413),(.028,.167,.039),red,REFLECT,.003,angle)
            screw(*(mid+spine*(tip*.188)+Z*.018),.008)
    screw(x,y,z+.04,.021)


def grit(x,y,z,w,d,count):
    for i in range(count):
        px,pz=x+u(-w,w),z+u(-d,d)
        r=u(.012,.058);h=u(.014,.057)
        c=tint(pick([sand,stone,bark,steel,"98856c"]),u(.78,1.06))
        tube((px,y-.014,pz),(px-.008,y+h,pz+.008),r,c,STONE,n=5,end=r*.55)

def weeds(x,y,z,count):
    # Pressed down along the maintenance path, left tall at its margins.
    for j in range(count):
        a=tau*j/count+u(-.3,.3)
        dir=V((sin(a),0,cos(a)))
        up=Y*u(.095,.34)
        r=V((x,y,z))+dir*u(0,.13)
        bend=dir*u(.02,.154)
        k=r+up*.61+bend*.28
        p=dir.cross(Y)*u(.007,.018)
        color=pick(["73793e","96993e","738343","919854","c2a35b"])
        quad(r-p,r+p,k+p*.7,k-p*.7,tint(color,.73),GRASS)
        face((k-p*.7,k+p*.7,r+up+bend),color,GRASS)

def half_approach():
    part("Approach")
    # Local X is cross-road, Z is distance outwards from the track. Reuse the same mesh on both sides.
    # Pair of old gate motors, lamp stalks, a timber retaining strip, grates and a telegraph-conduit stub.
    x,z=3.13,3.38
    box((x,-.282,z),(.824,.826,.798),stone,STONE,.035)
    box((x,.116,z),(.861,.098,.826),tint(stone,1.13),STONE,.024)
    box((x,.198,z),(.624,.09,.577),dark,STEEL,.02)
    for xx in (x-.26,x+.26):
        for zz in (z-.215,z+.215):
            tube((xx,.245,zz),(xx,.29,zz),.026,gleam,n=6)
    box((x,.645,z),(.48,.852,.476),blue,PAINT,.041)
    box((x,.678,z+.246),(.411,.71,.026),dark,STEEL,.02)
    box((x,.678,z+.267),(.394,.679,.032),blue2,PAINT,.019)
    for j in range(6):
        box((x,.417+j*.036,z+.289),(.302,.016,.014),dark,STEEL,.005)
        box((x,.425+j*.036,z+.299),(.308,.013,.021),mint,STEEL,.003)
    plaque("plates",x,.729,z+.298,.335,.084,steel,False)
    box((x,.918,z+.294),(.197,.04,.045),brass,STEEL,.01)
    for xx in (-1,1):
        for yy in (.38,.965):screw(x+.17*xx,yy,z+.285,.01)
        box((x+.251*xx,.65,z),(.031,.719,.39),tint(blue,.82),PAINT,.006)
    box((x,1.087,z),(.549,.318,.538),blue2,STEEL,.066)
    box((x,1.239,z),(.563,.054,.554),mint,STEEL,.013)
    for off,rad,c in ((.245,.169,dark),(.28,.143,gleam),(.311,.115,ox),(.327,.069,brass)):
        tube((x,1.093,z+off),(x,1.093,z+off+.05),rad,c,n=18)
    # Two smooth metal conduits between the pedestal, the warning mast and ground sleeve.
    for off in (-.112,.072):
        xx=x+off
        line([(xx,.44,z-.20),(xx,.39,z-.34),(xx,.19,z-.39),(xx,-.025,z-.46)],.023,rubber)
        tube((xx,.19,z-.39),(xx,.215,z-.385),.03,gleam,n=10)
    # Main visible flasher. Faces the approaching motorist, not along the railway.
    x,z=3.16,4.94
    box((x,-.305,z),(.61,.756,.62),stone,STONE,.027)
    tube((x,.067,z),(x,.218,z),.212,steel,n=12,end=.136)
    tube((x,.198,z),(x,3.573,z),.076,steel,n=18,end=.058)
    for j in range(6):
        tube((x,.268+j*.2,z),(x,.471+j*.2,z),.082,softred if j%2==0 else pale,PAINT,n=14)
    for y in (1.53,1.842,2.354,2.583,3.102,3.49):
        tube((x,y,z),(x,y+.055,z),.089,dark,n=12)
    for sign in (-1,1):
        xx=x+sign*.266
        beam((x,2.287,z),(xx,2.462,z),.044,.046,steel,STEEL,.005)
        lamp(xx,2.49,z+.229,GLOW_A if sign<0 else GLOW_B)
    box((x,2.468,z),(.774,.066,.086),dark,STEEL,.014)
    crossbuck(x,3.208,z+.104)
    # Bell bonnet and striker vent.
    tube((x,3.576,z),(x,3.603,z),.152,dark,n=16)
    tube((x,3.616,z),(x,3.721,z),.148,brass,n=16,end=.071)
    tube((x,3.721,z),(x,3.743,z),.072,brass,n=16,end=.021)
    tube((x,3.743,z),(x,3.783,z),.018,steel,n=8)
    plaque("warning",x,1.921,z+.104,.774,.182)
    plaque("number",x,1.666,z+.098,.589,.164)
    line([(x+.068,.41,z),(x+.097,1.78,z-.071),(x+.081,2.343,z-.063),(x-.11,2.46,z-.025)],.012,rubber)
    for yy in (.413,.928,1.443,1.958):
        box((x+.089,yy,z-.049),(.042,.022,.065),gleam,STEEL,.003)
    # A low concrete rest catches the far end of the barrier.
    x,z=-2.965,3.777
    box((x,-.378,z),(.433,.83,.435),stone,STONE,.023)
    tube((x,.029,z),(x,.991,z),.061,steel,n=12)
    for j in range(4):
        tube((x,.175+j*.193,z),(x,.368+j*.193,z),.066,pale if j%2 else red,REFLECT,n=12)
    box((x,.992,z),(.208,.075,.219),dark,STEEL,.014)
    box((x,1.038,z),(.149,.04,.163),rubber,STEEL,.005)
    # Remnant of the old timber edge rail, flattened ends kept out of the road.
    for k in (-1,1):
        for j,zz in enumerate([6.12,7.87,9.63] if k<0 else [8.15,9.91]):
            xx=k*(2.978+u(-.013,.013))
            box((xx,.002,zz),(.175,1.37,.16),stone,STONE,.019)
            box((xx,.574,zz),(.177,.146,.162),pale,PAINT,.005)
            box((xx,.625,zz),(.18,.083,.167),red,REFLECT,.005)
            box((xx,.687,zz),(.194,.052,.176),tint(stone,1.1),STONE,.004)
            if j:
                beam((xx-.048*k,.343,zz-1.755),(xx-.048*k,.351,zz),.115,.144,wood,TIMBER,.012)
                for off in (0,.055):box((xx-.048*k,.35,zz+off),(.147,.175,.03),steel,STEEL,.008)
        # A gravel shoulder with an earth apron down to the measured ground, no floating slab.
        samples=[2.11,2.53,3.04,3.68,4.38,5.38,6.01,7.09,8.11,9.32,10.31,11.3,12.65,14.12,15.57,16.85,17.7,18.48,18.59]
        prev=None
        for step,zz in enumerate(samples):
            # R=18.6 stays clear of the separate village walk's landing R=18.7.
            # After the guard, narrow the toe toward the three existing houses.
            fade=min(1,max(.0,(18.59-zz)*.17),max(.08,(zz-2.03)/.9))
            y=-.025-u(0,.009)
            width=2.694+(.64+u(-.055,.061))*fade
            strip=[(k*2.675,-.024,zz),
                   (k*(width-.036*fade),y-.037,zz),
                   (k*(width+.340*fade),y-.244,zz),
                   (k*(width+u(.89,1.18)*fade),-.785+.032*max(0,zz-7),zz)]
            if prev:
                for j in range(3):
                    c=tint([sand,soil,"776b3d"][j],u(.88,1.064))
                    quad(prev[j],prev[j+1],strip[j+1],strip[j],c,EARTH)
            prev=strip
            if fade>.72:
                grit(2.826*k,-.056,zz,.108,.319,8)
                weeds((width-.067)*k,-.076,zz-.126,9)
                weeds((width+.115)*k,-.165,zz+.279,7)
                # Distinct clumps rather than a repeating hedge. Roots bury in the slope.
                if step in (3,4,7,10,11):
                    weeds((width+.33)*k,-.352,zz-.191,17)
                    weeds((width+.47)*k,-.405,zz+.011,14)
                    weeds((width+.65)*k,-.521,zz-.062,10)
                elif step in (5,8):
                    for i in range(8):
                        xo=u(.09,.46)
                        cy=-.073-xo*.60
                        xx=(width+xo)*k
                        zc=zz+u(-.42,.37)
                        rr=u(.051,.139)
                        tube((xx,cy-.11,zc),(xx+.026,cy+rr*.65,zc-.017),rr,tint(stone,u(.67,1.18)),STONE,n=5,end=.73*rr)
            elif .18<fade and zz>12:
                weeds((width-.048)*k,-.087,zz,14)
        for j in range(9):
            zz=2.687+j*.87
            box((2.677*k,-.083,zz),(.173,.121,.852),tint(stone,u(.812,1.015)),STONE,.011)
        # Pair of drain grilles, bearing slab top remains unobstructed.
        for q in [5.45,9.26]:
            xx=k*2.458
            box((xx,-.023,q),(.223,.021,.738),dark,STEEL,.003)
            for j in range(12):
                box((xx,-.011,q-.334+j*.061),(.212,.011,.022),tint(steel,u(.924,1.23)),STEEL,.003)
            for ss in (-1,1):
                box((xx+.112*ss,-.009,q),(.018,.011,.729),steel,STEEL)
    # Modest road markings. A worn white stop bar and a short faded ochre centre guide.
    for sign in (-1,1):
        x=sign*1.243
        box((x,-.017,5.631),(2.432,.003,.242),pale,WORN)
        for i in range(3):
            box((sign*2.269,-.017,6.58+1.53*i),(.083,.003,1.20),pale,WORN)
        for j in range(4):
            x=sign*(1.223+.171*j)
            box((x,-.017,4.37),(.089,.003,.84),gold,WORN)
    for j in range(3):
        box((0,-.017,6.86+1.69*j),(.095,.003,1.25),gold,WORN)
    for j in range(5):
        xx=-2.17+j*1.10
        box((xx,-.017,2.595),(.681,.003,.089),gold,WORN)

def boom():
    part("Boom")
    # Origin is the real pivot. x=-6.10 is the rest; both travel directions use the same local hinge.
    beam((.438,0,0),(-6.133,0,0),.072,.078,dark,STEEL,.009)
    for j in range(14):
        a=.011-j*.44
        h=.135-.00375*j
        beam((a,0,0),(a-.44,0,0),.085,h,red if j%2==0 else white,BOOM_BAND,.008)
        if j%2==0 and j>1:
            for side in (-1,1):
                box((a-.21,.002,side*.045),(.162,.033,.006),white,BOOM_TAPE,.002)
    for at in (-.357,-2.629,-4.834):
        box((at,0,0),(.092,.14 if at>-.5 else .115,.111),steel,STEEL,.007)
        screw(at,0,.057,.009)
    for zz in (-.057,.057):
        box((.054,0,zz),(.832,.166,.03),steel,STEEL,.012)
        box((.439,0,zz),(.477,.263,.049),blue,STEEL,.018)
        for xx in (-.287,-.152,.25,.42,.608):screw(xx,0,zz+.022,.02)
    tube((0,0,-.101),(0,0,.105),.118,dark,n=20)
    tube((0,0,.105),(0,0,.123),.079,brass,n=14)
    tube((0,0,.122),(0,0,.154),.045,gleam,n=6)
    tube((-6.156,0,0),(-6.109,0,0),.057,rubber,n=10)
    # The other approach is rotated as a whole. Both round plates face their own incoming lane.
    round_stop(-3.126,.006)


def deck():
    part("Deck")
    # Existing road contact at -20 mm, rail heads centred on ±0.750 with 65 mm caps.
    # The unmodified deck collider stays continuous. Neither flangeway reaches the rail head.
    for side in (-1,1):
        box((side*.666,-.018,0),(.095,.003,5.391),rubber,STEEL)
        box((side*.62,-.012,0),(.03,.014,5.403),steel,STEEL,.003)
        box((side*.795,-.018,0),(.021,.003,5.393),dark,STEEL)
        for j in range(5):
            x=side*(.953+j*.288)
            y=-.009-.001*j
            for k in (-1,1):
                z=1.342*k
                box((x,y-.023,z),(.279,.046,2.668),tint(wood,u(.77,1.067)),TIMBER,.007)
                for dz in (-1.19,1.19):
                    tube((x,y-.004,z+dz),(x,y+.002,z+dz),.028,dark,STEEL,n=8)
                    tube((x,y+.002,z+dz),(x,y+.005,z+dz),.014,gleam,STEEL,n=6)
        for z in (-2.639,-.081,.081,2.639):
            box((side*1.527,-.006,z),(1.423,.007,.056),steel,STEEL,.002)
        box((side*2.254,-.013,0),(.041,.008,5.379),tint(steel,1.223),STEEL,.002)
    for i in range(4):
        for j in range(3):
            x=-.45+i*.3;z=(j-1)*1.8
            box((x,-.028,z),(.295,.044,1.789),tint("827160",u(.81,1.14)),TIMBER,.008)
            for zz in (-.758,.758):
                tube((x,-.011,z+zz),(x,-.003,z+zz),.033,dark,n=8)
                tube((x,-.003,z+zz),(x,-.001,z+zz),.017,gleam,n=6)
            for off in (-.083,.083):
                box((x+off,-.005,z),(.008,.002,1.757),bark,TIMBER)
    for dz in (-1,1):
        for i in range(3):
            x=(i-1)*1.54
            for j in range(3):
                k=x+(j-1)*.48
                if abs(abs(k)-.75)<.13:continue
                box((k,-.093,dz*2.72),(.461,.139,.06),tint(bark,u(.88,1.08)),TIMBER,.01)
    # Slab shoulders under the panel ends, feathering into the existing ballast.
    for side in (-1,1):
        for k in (-1,1):
            a=[(k*1.13,-.021,side*2.67),(k*1.14,-.381,side*3.23),(k*2.37,-.428,side*3.46),(k*2.37,-.025,side*2.675)]
            face(a,"90836c",STONE)
            for j in range(15):
                x=u(1.21,2.30)*k
                z=u(2.75,3.11)
                y=-.034-(z-2.67)*.58
                r=u(.046,.131)
                tube((x,y-.11,side*z),(x+.017,y+.045,side*z-.018*side),r,tint(stone,u(.68,.96)),STONE,n=5,end=.6*r)

def cabinet():
    part("Console")
    # Cold-rolled sheet and a small cast meter strip. All dimensions are art, not equipment plans.
    shell="728077"; door="7f8c81"; folded="626d64"; shade="434c46"
    trim="a8aba0"; worn="939286"; dull="83867a"; oxide="716656"; darkseal="282c2a"
    box((0,-.282,0),(1.492,.785,.776),"8a8170",STONE,.027)
    box((0,.102,0),(1.522,.135,.813),"a09980",STONE,.018)
    box((0,.198,0),(1.319,.078,.675),"3d443c",CAB_METAL,.012)
    # A squared, folded envelope. Overlaps are kept at the drip seam and panel edges.
    box((0,.954,-.025),(1.254,1.452,.616),shell,CAB_PAINT,.019)
    for x in (-.618,.618):
        box((x,.921,.038),(.034,1.391,.574),folded,CAB_PAINT,.009)
        box((x,.943,.298),(.032,1.40,.065),shade,CAB_FOLD,.005)
        box((x,.413,-.05),(.046,.094,.274),folded,CAB_PAINT,.008)
        for y in (.358,1.619):
            tube((x,y,.264),(x,y,.311),.014,dull,CAB_METAL,n=8)
    # Folded visor and drip gap. A small shielded service lamp sits under the centre.
    beam((0,1.766,-.352),(0,1.732,.433),1.298,.042,folded,CAB_PAINT,.009)
    box((0,1.713,.422),(1.297,.048,.039),folded,CAB_FOLD,.008)
    box((0,1.680,.382),(1.238,.025,.054),darkseal,CAB_SEAL,.005)
    for x in (-.591,.591):
        beam((x,1.497,.283),(x,1.690,.408),.027,.031,shade,CAB_METAL,.003)
    # Compact service light, not another signal. A folded steel bracket touches the visor
    # and a deep lower shade throws its warm-white glow toward the door rather than the road.
    box((.024,1.680,.383),(.184,.032,.116),"414747",CAB_FOLD,.009)
    box((.024,1.658,.409),(.169,.031,.085),"353a39",CAB_METAL,.006)
    box((.024,1.6425,.408),(.145,.007,.063),darkseal,CAB_SEAL,.004)
    box((.024,1.638,.410),(.121,.004,.046),"b9b3a5",CAB_TASK_LENS,.002)
    box((.024,1.648,.447),(.169,.022,.021),"49514b",CAB_FOLD,.003)
    for x in (-.064,.112):
        box((x,1.674,.386),(.024,.038,.10),"62675b",CAB_FOLD,.003)
        tube((x,1.664,.445),(x,1.664,.449),.006,trim,CAB_GRIP,n=8)
    line([(-.057,1.669,.356),(-.088,1.646,.346),(-.119,1.645,.328),
          (-.155,1.655,.297),(-.191,1.655,.276)],.006,darkseal,CAB_SEAL,n=6)
    # Small riveted nameplate on the fixed upper flange; separate stamped chainage.
    def coated_plate(name,x,y,back,w,h,thickness,c,rivets=True):
        # A metal blank sits in its receiving face, with a pressed bevel and actual front face.
        # The ink/recess maps only to that sheet face; there is no separate decal geometry.
        knee=min(.0035,h*.074)
        outer=[(-w/2+knee,-h/2),(w/2-knee,-h/2),(w/2,-h/2+knee),(w/2,h/2-knee),
               (w/2-knee,h/2),(-w/2+knee,h/2),(-w/2,h/2-knee),(-w/2,-h/2+knee)]
        rim=[(x+a,y+b,back) for a,b in outer]
        shoulder=[(x+a,y+b,back+thickness*.58) for a,b in outer]
        sw=1-.0027/w; sh=1-.0027/h
        top=[(x+a*sw,y+b*sh,back+thickness) for a,b in outer]
        face(rim[::-1],c,CAB_SEAL)
        belt(rim,shoulder,c,CAB_METAL)
        belt(shoulder,top,worn,CAB_FOLD)
        l,t,r,bt=REGION[name]
        uvs=[((l+(x+w/2-a)/w*(r-l))/1024.,1-(t+(y+h/2-b)/h*(bt-t))/1024.) for a,b,z in top]
        face(top,"ffffff",coords=uvs)
        if rivets:
            for sign in (-1,1):
                sx=x+sign*(w*.5-.009);sy=y+sign*(h*.5-.008)
                z=back+thickness
                tube((sx,sy,z-.001),(sx,sy,z+.0011),.0038,darkseal,CAB_METAL,n=9)
                tube((sx,sy,z+.0008),(sx,sy,z+.0029),.0027,trim,CAB_GRIP,n=9,end=.0023)
    header_front=-.025+.616*.5
    # Back overlaps parent sheet by 0.6 mm so that labels never float above it.
    coated_plate("name",.052,1.555,header_front-.0006,.58,.111,.0044,"454c42")
    coated_plate("kiloplate",-.432,1.555,header_front-.0006,.242,.071,.0038,"796f5d")
    # Recessed annunciator in two fields: repeaters above, two local flags below.
    box((0,1.245,.302),(1.112,.451,.035),darkseal,CAB_METAL,.015)
    box((0,1.245,.324),(1.076,.420,.028),"424941",CAB_PAINT,.012)
    for x in (-.510,.510):
        for y in (1.075,1.421):
            tube((x,y,.339),(x,y,.357),.013,worn,CAB_METAL,n=8)
        for y in (1.06,1.44):
            box((x,y,.335),(.034,.011,.022),dull,CAB_METAL,.002)
    box((0,1.201,.341),(.942,.006,.007),"8e9181",CAB_METAL,.002)
    def jewel(x,y,kind,legend,isLocal=False):
        r=.027 if isLocal else .030
        tube((x,y,.340),(x,y,.350),r+.021,darkseal,CAB_METAL,n=16)
        tube((x,y,.350),(x,y,.365),r+.014,"8b8170",CAB_METAL,n=20,end=r+.007)
        tube((x,y,.364),(x,y,.373),r+.004,darkseal,CAB_METAL,n=20,end=r-.001)
        lens(x,y,.374,r,.009 if isLocal else .010,kind,n=18,cat="551f18")
        # These smaller engraved strips sit directly against the instrument panel's fixed fascia.
        coated_plate(legend,x,y-.079,.324+.028*.5-.0005,.142,.046,.0037,"4c5044",False)
    for x,k,tag in ((.327,ASPECT,"signal"),(0,NEAR,"approach"),(-.327,OCCUPIED,"occupied")):
        jewel(x,1.361,k,tag)
    for x,k,tag in ((.226,HOLD,"hold"),(-.228,INVALID,"fault")):
        jewel(x,1.142,k,tag,True)
    # Pressed access door with one long hinge, a recessed turn latch and a pull handle.
    box((0,.606,.307),(1.16,.808,.034),darkseal,CAB_SEAL,.012)
    box((0,.606,.329),(1.125,.774,.032),door,CAB_PAINT,.016)
    # Pressed front flange: broad face stays matte, a 2 mm rolled lip shows a narrow sky highlight.
    for x in (-.550,.550):
        beam((x,.257,.344),(x,.955,.344),.010,.011,folded,CAB_FOLD,.0027)
    for y in (.229,.984):
        beam((-.536,y,.341),(.536,y,.341),.010,.010,folded,CAB_FOLD,.0023)
    for x in (-.50,.50):
        for y in (.257,.950):tube((x,y,.344),(x,y,.356),.012,dull,CAB_GRIP,n=8)
    beam((.559,.249,.352),(.559,.961,.352),.031,.031,shade,CAB_METAL,.003)
    for y,h in ((.285,.141),(.436,.141),(.587,.141),(.738,.141)):
        tube((.568,y,.354),(.568,y+h,.354),.018,trim if y==.436 else folded,CAB_METAL,n=12)
    for y in (.275,.589,.890):
        tube((.569,y,.349),(.569,y+.028,.349),.022,worn,CAB_GRIP,n=10)
    # The handle has worn nickel on the face of the draw, not orange plastic.
    x=-.348
    for y in (.557,.782):
        box((x,y,.358),(.087,.042,.035),shade,CAB_METAL,.005)
        beam((x,y,.366),(x,y,.424),.033,.028,dull,CAB_METAL,.005)
    beam((x,.542,.431),(x,.797,.431),.035,.033,trim,CAB_GRIP,.006)

    tube((x-.086,.655,.347),(x-.086,.655,.370),.032,shade,CAB_METAL,n=16,end=.029)
    tube((x-.086,.655,.37),(x-.086,.655,.375),.021,worn,CAB_GRIP,n=12)
    box((x-.086,.655,.376),(.023,.003,.003),darkseal,CAB_METAL)
    # Hooded vent slots, external conduit gland and feet fixed to the plinth.
    for x in (-.17,.081,.332):
        for j in range(4):
            y=.322+j*.037
            box((x,y,.348),(.156,.017,.016),darkseal,CAB_METAL,.003)
            box((x,y+.009,.356),(.169,.013,.035),folded,CAB_PAINT,.004)
    for x in (-.48,.48):
        for z in (-.229,.247):
            box((x,.215,z),(.162,.048,.144),dull,CAB_METAL,.006)
            tube((x,.235,z),(x,.266,z),.022,worn,CAB_METAL,n=6)
    for x,z in ((-.625,-.131),(.625,-.078)):
        side=1 if x>0 else -1
        line([(x,.428,z),(x+.068*side,.353,z),(x+.094*side,.220,z),(x+.094*side,-.028,z)],.026,"3b4340",CAB_METAL)
        box((x+.066*side,.324,z),(.073,.033,.086),dull,CAB_METAL,.005)
    # Worn plinth edge is set into the road shoulder; the original contact plane stays unchanged.
    for j in range(4):
        box((-.635+j*.419,-.318,.523),(.409,.601,.484),tint("9e957d",u(.91,1.08)),STONE,.014)
    # Small chips at the lower edge, around the latch, and where paint meets the hinge.
    # These are irregular, local patches rather than uniform rust dots across the whole case.
    for px,py,count,spread in ((-.355,.709,11,.108),(.520,.599,8,.122),(.392,.229,6,.115),(-.503,.226,7,.090)):
        for j in range(count):
            x=px+u(-spread,spread)
            y=min(.963,max(.225,py+u(-spread*.43,spread*.43)))
            r=u(.002,.010)
            if abs(x)>.545:continue
            z=.345+(.008 if y<.246 else .004)
            # Short irregular edge chips only; no repeated rectangular 'stickers'.
            d0=u(.0,.9)
            n=5 if j%3 else 6
            pts=[]
            for q in range(n):
                a=tau*q/n+d0;rx=r*u(.70,1.10)
                pts.append((x+rx*cos(a),y+rx*.48*sin(a),z))
            face(pts,pick([worn,oxide,"716e62",dull]),CAB_FOLD)



def semaphore():
    part("SignalDress")
    # Built around the existing semaphore. The preview's optical inset sits over the
    # original lens renderer; native signal lamp, arm, and aspect binding are untouched.
    # The moving arm sweeps to the left in local X with its pivot at (0, 4.72, .11).
    box((0,-.006,0),(.697,.708,.639),stone,STONE,.02)
    box((0,.389,0),(.582,.076,.576),dark,STEEL,.01)
    for x in (-.239,.239):
        for z in (-.238,.238):tube((x,.426,z),(x,.476,z),.027,brass,n=6)
    for y in (.53,1.032,1.921,2.36,2.738,3.798,4.061,5.31):
        tube((0,y,0),(0,y+.052,0),.111,gleam,n=14)
        beam((0,y+.02,0),(.235,y+.02,0),.033,.036,steel,STEEL)
    for j in range(5):
        tube((0,.565+j*.235,0),(0,.798+j*.235,0),.105,softred if j%2 else pale,PAINT,n=14)
    for side in (-1,1):
        tube((side*.106,.47,-.06),(side*.106,4.29,-.06),.013,tint(steel,.77),n=6)
    plaque("aspect",0,3.307,.167,.512,.247,dark)
    # Cast rain hood, snap ring, rubber seal and stepped optical insert.
    # Lens front is no farther forward than its native 0.350 m protrusion.
    # Crimped rear shell covers the unworn white paint on the old rectangular front plate.
    box((0,4.30,.267),(.281,.322,.027),"58615a",STEEL,.011)
    visor(0,4.3,.277,.151,.244)
    tube((0,4.3,.278),(0,4.3,.287),.131,steel,n=28,end=.126)
    tube((0,4.3,.284),(0,4.3,.293),.127,"918469",STEEL,n=28,end=.115)
    tube((0,4.3,.291),(0,4.3,.300),.112,rubber,PAINT,n=28,end=.108)
    lens(0,4.3,.300,.109,.039,SEM_GLASS,n=32)
    for a in (0,pi):
        screw(.121*cos(a),4.3,.261,.013)
    tube((0,5.44,0),(0,5.5,0),.084,brass,n=16,end=.034)
    for x in (-.198,.189):
        tube((x,.405,.103),(x,.999,.103),.025,steel,n=8)
    box((0,.812,.152),(.428,.511,.156),blue,STEEL,.024)
    box((0,.805,.231),(.396,.455,.037),mint,PAINT,.016)
    plaque("lever",0,.926,.264,.18,.128,dark,False)
    tube((0,.714,.242),(0,.714,.303),.08,steel,n=14)
    beam((0,.714,.295),(-.126,.656,.306),.045,.026,brass,STEEL,.004)
    tube((-.126,.656,.304),(-.126,.656,.372),.032,dark,n=10)
    for xx in (-.152,.152):
        for yy in (.642,.981):screw(xx,yy,.251,.011)

def export():
    atlas=bpy.data.images.load(str(out/"WF_Crossing_Print.png"))
    atlas.pack()
    mat=bpy.data.materials.new("WufengCrossing_Colour")
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    shader=nodes.get("Principled BSDF")
    col=nodes.new("ShaderNodeVertexColor");col.layer_name="Paint";col.location=(-558,441)
    tex=nodes.new("ShaderNodeTexImage");tex.image=atlas;tex.extension="CLIP";tex.location=(-595,26)
    blend=nodes.new("ShaderNodeMixRGB");blend.location=(-280,385)
    links=mat.node_tree.links
    # Atlas alpha holds engraving or pigment masks; atlas selection uses the UV lane, never Alpha.
    coord=nodes.new("ShaderNodeUVMap");coord.uv_map="Emulsion";coord.location=(-1021,220)
    split=nodes.new("ShaderNodeSeparateXYZ");split.location=(-837,237)
    printed=nodes.new("ShaderNodeMath");printed.operation="LESS_THAN";printed.inputs[1].default_value=1.01
    printed.location=(-622,229)
    links.new(coord.outputs["UV"],split.inputs[0]);links.new(coord.outputs["UV"],tex.inputs["Vector"])
    links.new(split.outputs["X"],printed.inputs[0]);links.new(printed.outputs[0],blend.inputs[0])
    links.new(col.outputs["Color"],blend.inputs[1])
    links.new(tex.outputs["Color"],blend.inputs[2]);links.new(blend.outputs[0],shader.inputs["Base Color"])
    tris=0
    for key,(v,fs,cs,uvs) in parts.items():
        me=bpy.data.meshes.new(key)
        me.from_pydata([(-x,-z,y) for x,y,z in v],[],fs)
        me.update()
        if me.validate(verbose=False):raise RuntimeError("Invalid mesh "+key)
        uvs0=me.uv_layers.new(name="Emulsion")
        attr=me.color_attributes.new(name="Paint",type="BYTE_COLOR",domain="CORNER")
        for i,p in enumerate(me.polygons):
            for j,st in zip(p.loop_indices,reversed(uvs[i])):
                uvs0.data[j].uv=st
                attr.data[j].color_srgb=(*cs[i],1.)
        me.materials.append(mat)
        ob=bpy.data.objects.new(key,me)
        bpy.context.scene.collection.objects.link(ob)
        ob.select_set(True)
        tris+=sum(len(p)-2 for p in fs)
        print("C185_PART",key,len(v),"vertices",sum(len(p)-2 for p in fs),"triangles")
    bpy.ops.wm.save_as_mainfile(filepath=str(out/"WF_Crossing_Review.blend"),compress=True)
    bpy.ops.export_scene.fbx(filepath=str(out/"WF_Crossing_Review.fbx"),use_selection=True,axis_forward="-Z",axis_up="Y",
        apply_unit_scale=True,apply_scale_options="FBX_SCALE_ALL",bake_space_transform=True,object_types={"MESH"},
        use_mesh_modifiers=True,mesh_smooth_type="FACE",path_mode="STRIP",colors_type="SRGB",add_leaf_bones=False,bake_anim=False)
    print("C185_BLENDER_OK",tris,"source triangles")
softred="ad3826"
half_approach()
boom()
deck()
cabinet()
semaphore()
export()

