"""WuFeng Act III town-front kit, authored in real metres; no corridor transformation."""
from __future__ import annotations
import bpy, hashlib, json, math, random, sys
from pathlib import Path
from mathutils import Vector
from collections import defaultdict

HERE=Path(__file__).parent
ARGS=sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
OUT=Path(ARGS[0]) if ARGS else HERE
OUT.mkdir(parents=True,exist_ok=True)
rng=random.Random(27051951)
bpy.ops.wm.read_factory_settings(use_empty=True)

# sRGB palettes; shared unit scale. Weather variation is low-amplitude linear vertex colour.
C={
 "RoadStone":"777C80", "Gutter":"636B72", "AshLime":"C5BAA0", "LilacLime":"A4A09A",
 "RiverStone":"7C7872", "OldBrick":"885F55", "Slate":"4D5F6D", "TarredWood":"604A3F",
 "PolishedWood":"997957", "Iron":"676E70", "Leaf":"4F6551", "OchreLime":"AE9A79",
 "WarmLens":"BC9A68", "ShadowBlue":"434955", "BottleGreen":"4C655E"
}
CHART=[(-5.48,-.0715),(-4.48,-.0720),(-4.28,-.107),(-3.25,-.080),(-2.25,-.093),
       (-1.64,-.114),(-1.46,-.108),(-1.35,-.070),(-.37,0.0),(-.285,0.0)]
LEFT,RIGHT=-8.6,8.6
ARRIVAL=(6.12,-.087,-2.73)
RETURN=(6.92,-.087,-2.86)
PORT=(1.28,0.0,-.31)
WEST_LIMIT_Z, EAST_LIMIT_Z=-2.89,-2.61

def grade(z):
    for (z0,y0),(z1,y1) in zip(CHART,CHART[1:]):
        if z<=z1:
            return y0+(y1-y0)*max(0.,min(1.,(z-z0)/(z1-z0)))
    return CHART[-1][1]

def layer(n, variation=.12):
    return max(.62,min(1.11,1+rng.uniform(-variation,variation)+(n-.5)*.12))

def lin(s):
    return ((s+.055)/1.055)**2.4 if s>.04045 else s/12.92

def col(t):
    rgb=tuple(int(t[i:i+2],16)/255 for i in (0,2,4))
    return tuple(lin(q) for q in rgb)

M={}
S=defaultdict(lambda:[[],[],[],[],False])
for k,h in C.items():
    m=bpy.data.materials.new("TownClock_"+k); m.use_nodes=True
    val=col(h)
    m.diffuse_color=(*val,1)
    bsdf=m.node_tree.nodes.get("Principled BSDF")
    vcol=m.node_tree.nodes.new("ShaderNodeVertexColor")
    vcol.layer_name="Weather"
    mix=m.node_tree.nodes.new("ShaderNodeMixRGB")
    mix.blend_type="MULTIPLY";mix.inputs[0].default_value=1;mix.inputs[1].default_value=(*val,1)
    links=m.node_tree.links
    links.new(vcol.outputs["Color"],mix.inputs[2])
    links.new(mix.outputs[0],bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value=.73 if k not in ("WarmLens","Iron") else .51
    if k=="WarmLens":
        bsdf.inputs["Emission Color"].default_value=(*val,1)
        bsdf.inputs["Emission Strength"].default_value=.19
    M[k]=m

# Points below are Unity local XYZ (+z into shop). Face order is authored as outward
# positive normal in XYZ; source->Blender flips determinant, so reverse for Blender.
def face(k, pts, tone=1.0, uv=None, group=None):
    v,f,u,g,_=S[group or k]
    i=len(v);v.extend((-x,-z,y) for x,y,z in pts)
    f.append(tuple(reversed(range(i,i+len(pts)))))
    u.append(tuple(reversed(uv if uv is not None else [(x*.66,max(z,y)*.66) for x,y,z in pts])))
    tn=(tone,)*len(pts) if isinstance(tone,(float,int)) else tone
    g.append(tuple(reversed(tn)))

def box(k,x,y,z,w,h,d,t=1.,group=None):
    X=x-w/2; xx=x+w/2;Y=y-h/2;yy=y+h/2;Z=z-d/2;zz=z+d/2
    face(k,[(X,Y,Z),(X,yy,Z),(xx,yy,Z),(xx,Y,Z)],t,[(X,Y),(X,yy),(xx,yy),(xx,Y)],group)
    face(k,[(xx,Y,zz),(xx,yy,zz),(X,yy,zz),(X,Y,zz)],t*.95,[(xx,Y),(xx,yy),(X,yy),(X,Y)],group)
    face(k,[(X,Y,zz),(X,yy,zz),(X,yy,Z),(X,Y,Z)],t*.87,[(zz,Y),(zz,yy),(Z,yy),(Z,Y)],group)
    face(k,[(xx,Y,Z),(xx,yy,Z),(xx,yy,zz),(xx,Y,zz)],t*.98,[(Z,Y),(Z,yy),(zz,yy),(zz,Y)],group)
    face(k,[(X,yy,Z),(X,yy,zz),(xx,yy,zz),(xx,yy,Z)],t*1.02,[(X,Z),(X,zz),(xx,zz),(xx,Z)],group)
    face(k,[(X,Y,zz),(X,Y,Z),(xx,Y,Z),(xx,Y,zz)],t*.8,[(X,zz),(X,Z),(xx,Z),(xx,zz)],group)

def quad_floor(k,x0,x1,z0,z1,ofs,t,group=None):
    q=((x0,grade(z0)+ofs,z0),(x0,grade(z1)+ofs,z1),(x1,grade(z1)+ofs,z1),(x1,grade(z0)+ofs,z0))
    face(k,q,t,[(x,z) for x,y,z in q],group)

# Ground: heavy native stone, not checkerboard; two purposes get two stone sizes.
for (z0,_),(z1,_) in zip(CHART,CHART[1:]):
    quad_floor("Gutter" if -1.645<=z0<=-1.36 else "RoadStone",LEFT,RIGHT,z0,z1,-.012,.79)
def cleft_stamp(x0,x1,z0,z1,n,sclass):
    d=min(.044,(z1-z0)*.17)
    pts=[(x0+d,z0),(x1-d,z0+.004),(x1,z0+d),(x1-.004,z1-d*.85),
         (x1-d*1.3,z1),(x0+d,z1-.002),(x0,z1-d),(x0+.004,z0+d*1.12)]
    rgb=layer(n,.095)
    middle=(x0+x1)/2
    def tint(xx,zz):
        # Timber awning shadows from the actual side of the roof, broken along the lane.
        porch=max(0,1-abs(zz+.51)/1.07)*(1 if abs(middle)<3.25 else .65)
        return rgb*(1-.17*porch)+(.02 if .34<xx<2.8 and -.9<zz<-.36 else 0.)+.027*math.sin(xx*.9+zz*1.3)
    # Hand-split stone tops with subdued shade across each slab.
    ring=[(x,grade(z)+rng.uniform(-.002,.004),z) for x,z in pts]
    face(sclass,tuple(reversed(ring)),tuple(tint(x,z) for x,y,z in reversed(ring)),[(x,z) for x,y,z in reversed(ring)])
    for i in range(len(ring)):
        a,b=ring[i],ring[(i+1)%len(ring)]
        aa=(a[0],a[1]-.010,a[2]);bb=(b[0],b[1]-.010,b[2])
        face(sclass,(a,b,bb,aa),rgb*.72,[(a[0],a[2]),(b[0],b[2]),(b[0],b[2]+.03),(a[0],a[2]+.03)])

for row,(z0,z1) in enumerate(zip((-5.44,-5.01,-4.64,-4.27,-3.89,-3.43,-3.09,-2.73,-2.31,-1.95,-1.67,-1.35,-1.01,-.65),
                                 (-5.03,-4.662,-4.28,-3.90,-3.45,-3.10,-2.75,-2.33,-1.97,-1.68,-1.52,-1.025,-.666,-.385))):
    lo=LEFT
    while lo<RIGHT-.04:
        hi=min(RIGHT,lo+rng.uniform(.41,.90) if z0>-1.37 or z0<-4.60 else lo+rng.uniform(.26,.63))
        if hi-lo>.075:
            cleft_stamp(lo+.007,hi-.011,z0+.007,z1-.006,rng.random(),"RiverStone" if z0>-1.37 or z0<-4.60 else "RoadStone")
        lo=hi
# Gutter blocks and a few slit-drains, not painted streaks. Stable 1.15m path kept clear.
for x in (-6.3,-2.52,3.16,6.82):
    box("Iron",x,grade(-1.55)+.004,-1.55,.39,.017,.123,.64)
    for j in range(6):
        box("ShadowBlue",x-.15+j*.061,grade(-1.55)+.014,-1.55,.018,.004,.096,.75)
# Continuous stone threshold below the open half of the legacy shutter; authored on walk profile.
quad_floor("PolishedWood",.14,3.165,-.385,-.285,.002,.86)
quad_floor("RiverStone",.10,3.185,-.592,-.386,.001,.90)
box("TarredWood",.107,1.16,-.353,.107,2.324,.101,.72)
box("TarredWood",3.149,1.16,-.353,.093,2.324,.141,.78)
box("Iron",.124,.145,-.409,.116,.134,.024,.68)
box("Iron",3.15,.152,-.449,.105,.134,.02,.62)

def patina(k,x,ground,z,width,top,side):
    """Darkened base and two fine biased washes, never repetitive rectangular dirt."""
    outward=float(side)
    for i in range(20):
        x1=x-width/2+rng.uniform(.03,width-.12)
        h=ground+rng.uniform(.07,.47)
        w=min(width*.13,rng.uniform(.11,.46))
        if x1+w>x+width/2-.01: continue
        z1=z+outward*.003
        q=[(x1,ground+.025,z1),(x1-.027,h-.023,z1),(x1+w*.38,h,z1),(x1+w*.87,h-.055,z1),(x1+w,ground+.016,z1)]
        if side>0:q.reverse()
        face(k,q,rng.uniform(.77,.88),[(q0[0],q0[1]) for q0 in q])
    # Coursed riverstone plinth, rounded blocks omitted where already shaded at ground.
    for course in range(2):
        lo=x-width/2
        while lo<x+width/2-.085:
            hi=min(x+width/2,lo+rng.uniform(.26,.51))
            if hi-lo>.07:
                box("RiverStone",(hi+lo)/2,ground+.05+course*.087,z+side*.035,hi-lo-.012,.080,.07,layer(.44,.11))
            lo=hi

def facade(cx,w,y,top,z,sgn,k,number):
    box(k,cx,(top+y)/2,z-.22*sgn,w,top-y,.44,1.)
    patina(k,cx,y,z,w,top,sgn)
    # Uneven patched shoulders, leaving older red brick visible at just one shared seam.
    edge=cx+(.46 if number%2 else -.46)*w
    for j in range(8):
        zz=z+.004*sgn
        yy=y+.24+j*.075
        box("OldBrick",edge+.012*math.sin(j*1.77),yy,zz,.094+rng.random()*.12,.051,.008,layer(.46,.12))
    beam=cx-.38*w
    box("TarredWood",beam,(top+y)/2,z+.014*sgn,.135,top-y,.123,.81)
    # Two different shutter patterns; no names or invented shops.
    for j in range(2):
        px=cx+(-.237 if j==0 else .248)*w
        wy=y+(.96 if j==0 and number%2==1 else 1.57)
        hh=1.60 if j==0 and number%2==1 else 1.08
        ww=min(w*.347,1.13 if j==0 else .98)
        box("TarredWood",px,wy,z+.035*sgn,ww+.11,hh+.10,.115,.75)
        for n in range(4):
            box("PolishedWood" if j==0 else "TarredWood",px+ww*(n-1.5)*.242,wy,z+.103*sgn,ww*.225,hh-.087,.045,layer(.37,.12))
        for sign in (-1,1):
            box("Iron",px+sign*(ww*.44),wy-hh*.23,z+.133*sgn,.103,.065,.032,.64)
        box("RiverStone",px,wy-hh/2-.035,z+.081*sgn,ww+.155,.09,.17,.91)
    return top

def roof(cx,w,z_e,z_r,y_e,y_r,sgn,detail=True):
    x0=cx-w/2; x1=cx+w/2
    q=[(x0,y_e,z_e),(x0,y_r,z_r),(x1,y_r,z_r),(x1,y_e,z_e)]
    if sgn>0:q.reverse()
    face("Slate",q,.96,[(x,z) for x,y,z in q])
    lower=[(x,y-.083,z) for x,y,z in q]
    face("TarredWood",list(reversed(lower)),.83,[(x,z) for x,y,z in reversed(lower)])
    for i,(a,b) in enumerate(zip(q,q[1:]+q[:1])):
        la=lower[i];lb=lower[(i+1)%len(q)]
        face("Slate",(b,a,la,lb),.78,[(b[0],b[2]),(a[0],a[2]),(la[0],la[2]+.07),(lb[0],lb[2]+.07)])
    box("TarredWood",cx,y_e-.035,z_e,w+.055,.124,.117,.88)
    box("Slate",cx,y_r-.013,z_r,w+.039,.085,.142,.98)
    if detail:
        for j in range(math.ceil(w/.123)):
            x=x0+.058+j*.12
            if x+.041>=x1:break
            sag=rng.uniform(-.012,.011)
            xx=x+rng.uniform(-.013,.013)
            # Visible drainage ribs hint at curved tile without narratively new modern kit.
            q=[(x-.018,y_e+.012+sag,z_e),(xx-.019,y_r+.013,z_r),(xx+.022,y_r+.034,z_r),(x+.025,y_e+.047+sag,z_e)]
            if sgn>0:q.reverse()
            face("Slate",q,layer(.43,.13),[(x,z) for x,y,z in q])
    for j in range(math.floor(w/.46)):
        x=x0+.23+j*.46
        box("PolishedWood",x,y_e-.131,z_e-.155*sgn,.073,.085,.365,layer(.46,.1))

def seat_roof(cx,w,wall_z,wall_top,eave_z,ridge_z,eave_y,ridge_y,k):
    # Close the top course at the actual underside, don't leave a daylight slit behind the rafters.
    val=eave_y+(ridge_y-eave_y)*abs(wall_z-eave_z)/abs(ridge_z-eave_z)-.075
    h=max(.049,val-wall_top+.033)
    box(k,cx,wall_top+h*.5-.014,wall_z+.13*math.copysign(1,ridge_z-eave_z),w,h,.26,.84)
def short_gable(x,end,z0,z1,y0,ycap,kind):
    cx=(z0+z1)/2
    a=(x,y0-.02,z0);b=(x,ycap,cx);c=(x,y0-.02,z1)
    seq=(a,b,c) if end>0 else (c,b,a)
    face(kind,seq,.83,[(z,y) for x,y,z in seq])

# Shop's own modest cap and opening that accurately overlays the retained original interior.
box("TarredWood",0,2.445,-.367,6.424,.105,.143,.82)
box("OchreLime",0,2.965,-.365,6.42,.78,.15,.86)
box("TarredWood",0,3.375,-.365,6.45,.13,.166,.70)
box("TarredWood",0,3.470,-.32,6.442,.109,.270,.73)
roof(0,6.77,-1.015,2.13,3.52,4.29,-1)
roof(0,6.77,4.66,2.13,3.52,4.29,1)
seat_roof(0,6.41,-.365,3.454,-1.015,2.13,3.52,4.29,"TarredWood")
# Only shop cap extensions outside the doorway, never cover the walk aperture.
for sign in (-1,1):
    box("RiverStone",sign*3.219,.215,-.404,.126,.43,.19,.87)
    box("TarredWood",sign*3.20,1.94,-.40,.119,2.98,.128,.76)
# Post and awning lantern at the open-half jamb; no overlarge decorative logo.
box("Iron",2.708,2.383,-.592,.037,.037,.412,.66)
box("Iron",2.708,2.289,-.767,.036,.194,.037,.70)
box("TarredWood",2.708,2.204,-.767,.143,.034,.133,.72)
box("WarmLens",2.708,2.13,-.765,.094,.112,.087,.91)
for xx in (2.663,2.753):
    box("Iron",xx,2.129,-.817,.011,.119,.014,.67)
box("Iron",2.708,2.057,-.765,.143,.023,.14,.71)

facade(-5.91,5.18,-.027,3.07,-.257,-1,"LilacLime",1)
roof(-5.91,5.37,-.827,1.25,3.19,4.01,-1)
roof(-5.91,5.37,3.36,1.25,3.17,4.01,1)
seat_roof(-5.91,5.18,-.257,3.07,-.827,1.25,3.19,4.01,"LilacLime")
facade(5.90,5.25,-.009,3.22,-.272,-1,"OchreLime",2)
roof(5.90,5.38,-.922,1.46,3.29,4.11,-1)
roof(5.90,5.38,3.65,1.46,3.25,4.11,1)
seat_roof(5.90,5.25,-.272,3.22,-.922,1.46,3.29,4.11,"OchreLime")

# Opposite side recalls town lane scale; low stone courses and different envelope/roof heights.
for i,(x,w,top,z,k) in enumerate(((-6.19,4.87,3.42,-4.82,"AshLime"),
                                  (-1.84,3.70,2.96,-5.12,"LilacLime"),
                                  (2.11,4.13,3.36,-4.86,"AshLime"),
                                  (6.45,4.45,2.87,-5.13,"OchreLime"))):
    facade(x,w,-.081,top,z,1,k,i+3)
    roof(x,w+.14,z+.57,z-1.6,top+.077,top+.82,1)
    roof(x,w+.14,z-3.73,z-1.6,top+.039,top+.82,-1)
    seat_roof(x,w,z,top,z+.57,z-1.6,top+.077,top+.82,k)
# Different actual street ends, bounded by existing-looking permanent masonry rather than invisible walls.
for x,span,k in ((-8.49,3.96,"RiverStone"),(8.49,3.62,"OchreLime")):
    center=-2.53
    box(k,x,1.181,center,.23,2.45,span,.83)
    box("Slate",x,2.436,center,.34,.093,span+.12,.87)
    for h in range(3):
        box("RiverStone",x+(.10 if x<0 else -.10),.04+h*.164,center,.09,.141,span+.025,layer(.47,.11))
# Visible return corner stonework and a worn plank service gate, behind the playable lane.
for x,z,d in ((-8.51,-4.72,1.36),(8.51,-4.63,1.68)):
    box("RiverStone",x,.565,z,.25,1.30,d,.81)
    box("Slate",x,1.230,z,.31,.085,d+.033,.82)
for side in (-1,1):
    gx=8.35*side
    cz=-2.68 if side<0 else -3.17
    box("TarredWood",gx,1.09,cz,.12,2.18,1.27,.76)
    for k in range(7):
        zz=cz-.507+.167*k
        box("PolishedWood",(8.281+.005*math.sin(k))*side,1.04,zz,.042,2.0,.151,layer(.28,.17))
    for y in (.40,1.70):
        box("Iron",8.251*side,y,cz,.040,.077,1.159,.63)
    box("Iron",8.207*side,1.093,cz+.378,.083,.097,.048,.69)
# Over and behind the short return wall, show the street continuing around its building.
for x,y,z,w,d in ((-9.93,1.66,-2.27,1.13,3.68),(9.95,1.84,-3.47,1.13,3.12)):
    box("LilacLime",x,y,z,w,2*y+.08,d,.79)
    roof(x,w+.36,z-d*.60,z,2*y+.075,2*y+.49,-1)
    roof(x,w+.36,z+d*.60,z,2*y+.075,2*y+.49,1)
    short_gable(x-math.copysign(w*.501,x),-math.copysign(1,x),z-d*.59,z+d*.59,2*y+.04,2*y+.486,"LilacLime")
# Tiny kept traces: stone drains and modest household wear, not litter.
box("BottleGreen",3.58,.256,-.416,.076,.174,.081,.77)
box("RiverStone",3.79,.215,-.584,.529,.46,.465,.88)
box("Iron",3.79,.45,-.584,.452,.042,.374,.63)
box("RiverStone",-3.75,.014,-.415,.58,.062,.437,.87)
for i in range(7):
    box("Leaf",-4.25+math.sin(i*2.2)*.11,.16+i*.018,-.478+math.cos(i)*.08,.061,.057,.016,.76)
for j,(x,z) in enumerate(((-7.72,-4.24),(4.32,-.52),(6.69,-4.34))):
    box("RiverStone",x,grade(z)+.125,z,.29,.25,.235,.81)
    box("Leaf",x,grade(z)+.238,z,.233,.025,.169,.77)
    for i in range(11):
        px=x+rng.uniform(-.10,.10); pz=z+rng.uniform(-.071,.071);
        h=rng.uniform(.08,.197); yy=grade(z)+.234
        face("Leaf",[(px,yy,pz),(px+.058,yy+h*.65,pz+.009),(px+.077,yy+h,pz+.023),(px+.021,yy+h*.58,pz+.027)],layer(.46,.17))
        face("Leaf",[(px+.021,yy+h*.58,pz+.027),(px+.077,yy+h,pz+.023),(px+.058,yy+h*.65,pz+.009),(px,yy,pz)],layer(.46,.17))

# Scale-reproducible assembly survives FBX round trip; artist may edit each coloured bucket.
for k,(verts,faces,uvs,tones,_) in S.items():
    mesh=bpy.data.meshes.new("TownClock_"+k)
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    uv=mesh.uv_layers.new(name="Metres")
    weather=mesh.color_attributes.new(name="Weather",type="BYTE_COLOR",domain="CORNER")
    for p,pair,shades in zip(mesh.polygons,uvs,tones):
        for li,st,q in zip(p.loop_indices,pair,shades):
            uv.data[li].uv=st
            c=max(0.,min(1.,q*.89))
            weather.data[li].color=(c,c*.991,c*.976,1)
    obj=bpy.data.objects.new("TownClock_"+k,mesh); bpy.context.collection.objects.link(obj)
    mesh.materials.append(M[k])
    obj.select_set(True)
    bpy.context.view_layer.objects.active=obj

def anchor(name,p):
    ob=bpy.data.objects.new(name,None);bpy.context.collection.objects.link(ob)
    x,y,z=p;ob.location=(-x,-z,y);ob.empty_display_type="ARROWS";ob.empty_display_size=.30
    ob.select_set(True)

anchor("TownClock_Arrival",ARRIVAL)
anchor("TownClock_Return",RETURN)
anchor("TownClock_ShopThreshold",PORT)

fbx=OUT/"WF_ClockTownFront.fbx"
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={"MESH","EMPTY"},
    axis_forward="-Z",axis_up="Y",apply_unit_scale=True,apply_scale_options="FBX_SCALE_ALL",
    bake_space_transform=True,colors_type="SRGB",use_mesh_modifiers=True,mesh_smooth_type="FACE",
    path_mode="STRIP",embed_textures=False,add_leaf_bones=False,bake_anim=False)
counts={k:sum(len(f)-2 for f in b[1]) for k,b in S.items()}
if set(counts)!=set(C): raise AssertionError("Unused palette entries: "+str(set(C)-set(counts)))
total=sum(counts.values())
if total>34500: raise AssertionError(f"Unnecessary geometry: {total}")
(OUT/"WF_ClockTownFront.geometry.json").write_text(json.dumps({
    "units":"m", "UnityLocalBoundsXZ":[LEFT,RIGHT,CHART[0][0],CHART[-1][0]], "GroundProfile":CHART,
    "anchors":{"arrival":ARRIVAL,"return":RETURN,"threshold":PORT}, "triangles":counts,
    "triangleCount":total,"fbxSHA256":hashlib.sha256(fbx.read_bytes()).hexdigest()},indent=2),encoding="utf-8")
# Editable asset first; editorial review cameras are not part of the FBX or authoring geometry.
def equiv(x,y,z): return (-x,-z,y)
sc=bpy.context.scene
world=bpy.data.worlds.new("Town twilight")
world.use_nodes=True
world.node_tree.nodes.get("Background").inputs[0].default_value=(.42,.52,.75,1)
world.node_tree.nodes.get("Background").inputs[1].default_value=.47
sc.world=world
def light(name,kind,p,q,energy,c,size):
    d=bpy.data.lights.new(name,kind);ob=bpy.data.objects.new(name,d);sc.collection.objects.link(ob)
    ob.location=equiv(*p);ob.rotation_euler=(Vector(equiv(*q))-ob.location).to_track_quat("-Z","Y").to_euler()
    d.energy=energy;d.color=c
    if kind=="AREA":d.shape="DISK";d.size=size
    return ob
light("Blue sky bounce","AREA",(-3,8,-3),(.8,0,-1),1250,(.69,.80,1),10)
light("Last sunlight","AREA",(7,5,-4),(-2,1,0),500,(1,.86,.64),7)
light("Warm inside - review only","AREA",(1.5,2.2,.46),(1.6,.5,-2),95,(1,.70,.42),2)
def camera(name,p,q,lens):
    d=bpy.data.cameras.new(name);ob=bpy.data.objects.new(name,d);sc.collection.objects.link(ob)
    ob.location=equiv(*p);ob.rotation_euler=(Vector(equiv(*q))-ob.location).to_track_quat("-Z","Y").to_euler()
    d.lens=lens;return ob
sc.camera=camera("Arrival, player height",(6.12,1.45,-2.73),(1.10,1.27,-.62),30)
camera("Lane, player height",(-5.3,1.47,-2.52),(1.7,1.35,-1.12),29)
sc.render.engine="BLENDER_EEVEE"
sc.render.resolution_x=1280;sc.render.resolution_y=720;sc.render.resolution_percentage=100
sc.view_settings.view_transform="AgX"
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"WF_ClockTownFront.blend"))
if "--render-review" in ARGS:
    sc.render.filepath=str(OUT/"Blender_TownExterior_Review.png")
    bpy.ops.render.render(write_still=True)
print(f"WF_CLOCK_TOWN_ART_OK {len(counts)} meshes, {total} tris, {fbx.stat().st_size} FBX bytes",flush=True)

