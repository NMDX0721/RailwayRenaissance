"""Blender 5.2 -b --factory-startup -P tools/character_assets/prepare_xingning.py -- body.zip hair.zip"""
from pathlib import Path
import sys
import zipfile

import bpy
import bmesh
import numpy as np
from mathutils import Vector

source = Path("Library/XN").resolve()
output = Path("Assets/Models/Characters/Xingning").resolve()
for folder in (source, output):
    folder.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
body_zip, hair_zip = sys.argv[sys.argv.index("--")+1:]
for label, archive in (("Body", body_zip), ("Hair", hair_zip)):
    with zipfile.ZipFile(archive) as z:
        for entry in z.namelist():
            if entry.endswith("character_mixamo.fbx"):
                path = source / "BodyBase.fbx"
            elif entry.endswith(".fbx"):
                path = output / "Motion.fbx" if label == "Body" else source / "Hair.fbx"
            elif entry.endswith("_normal.png"):
                path = output / (label+"Normal.png")
            elif entry.endswith(("animation.png", "tri.png")):
                path = output / (label+".png")
            else:
                continue
            path.write_bytes(z.read(entry))

def load(name):
    bpy.ops.import_scene.fbx(filepath=str(source / (name+".fbx")), use_anim=False)
    mesh, = [o for o in bpy.context.selected_objects if o.type == "MESH"]
    mesh.name = mesh.data.name = name
    mesh.data.materials.clear()
    mesh.data.materials.append(bpy.data.materials.new(name))
    return mesh

def unit(v):
    return v/np.linalg.norm(v)

def smooth(a):
    t = np.clip(a, 0, 1)
    return t*t*(3-2*t)

# Anatomical axes in the tilted bind pose, origin between the eyes.
X = unit(np.array([1, -.13, .27]))
Z = unit(np.cross(X, [.14, 1, -.25]))
R = np.array([X, np.cross(Z, X), Z])
C = np.array([.011, -.064, 1.535])
body = load("BodyBase")
rig, = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
assert len(body.data.vertices) == 172790 and len(rig.data.bones) == 24
p = np.array([body.matrix_world @ v.co for v in body.data.vertices])
# In the source pose the right hand is next to the hip. Separate the
# forearm from the pelvis before retargeting, blending back at the armpit.
px, py, height = p.T
seam = np.interp(height, [.72,.86,.95,1.05,1.15,1.22],
                 [-.19,-.19,-.16,-.109,-.07,-.072])
amount = smooth((1.25-height)/.055)*smooth((height-.69)/.04)
right = {g.index for g in body.vertex_groups if "Right" in g.name and
         any(part in g.name for part in ("Arm","Hand","Shoulder"))}
for i in np.flatnonzero((amount>0) & (px<.1)):
    v = body.data.vertices[int(i)]
    keep_arm = px[i] < seam[i]
    weights = {g.group:g.weight for g in v.groups}
    total = sum(w for j,w in weights.items() if (j in right) == keep_arm)
    if total < .001 or total > .99999:
        continue
    for j,w in weights.items():
        factor = 1-amount[i]+(amount[i]/total if (j in right) == keep_arm else 0)
        body.vertex_groups[j].add([int(i)], float(w*factor), "REPLACE")
# The folded left elbow neighbours the ribcage. Redistribute leaked arm
# influence to the upper spine, with a graded transition over the shoulder.
chest = body.vertex_groups["mixamorig:Spine2"]
boundary = np.interp(height, [1.09,1.13,1.19,1.25,1.32],
                     [.194,.157,.151,.16,.148])
boundary += .035*smooth((-py-.005)/.047)*smooth((height-1.17)/.07)
width = .004+.032*smooth((height-1.185)/.092)
torso = smooth((boundary+width-px)/(2*width))*smooth((1.365-height)/.085)
for i in np.flatnonzero((px>0)&(height>1.02)&(torso>0)):
    v = body.data.vertices[int(i)]
    moved = 0.
    for g in v.groups:
        group = body.vertex_groups[g.group]
        if group.name in ("mixamorig:LeftArm","mixamorig:LeftForeArm","mixamorig:LeftHand"):
            moved += g.weight*torso[i]
            group.add([int(i)], float(g.weight*(1-torso[i])), "REPLACE")
    if moved:
        chest.add([int(i)], float(moved), "ADD")

# Remove opposite-thigh influence and distribute hip flexion over the seat.
groups = body.vertex_groups
hips,left,right_leg = [groups["mixamorig:"+n].index for n in ("Hips","LeftUpLeg","RightUpLeg")]
for i in np.flatnonzero((height>.66)&(height<1.12)):
    v = body.data.vertices[int(i)]
    w = {g.group:g.weight for g in v.groups}
    mass = sum(w.get(k,0) for k in (hips,left,right_leg))
    if mass < .01:
        continue
    rear = smooth((py[i]+.06)/.16)
    pelvis = smooth((height[i]-.810-.028*rear)/(.228+.046*rear))
    centre = np.exp(-((px[i]-.031)/.058)**2)
    panel = smooth((height[i]-.79)/.104)*smooth((.065-py[i])/.092)
    pelvis += (1-pelvis)*panel*(.18+.59*centre)
    span = .009+.065*smooth((height[i]-.755)/.145)
    share = smooth(.5+(px[i]-.032)/(2*span))
    for k,frac in ((hips,pelvis),(left,(1-pelvis)*share),(right_leg,(1-pelvis)*(1-share))):
        groups[k].add([int(i)],float(mass*frac),"REPLACE")

# Relax weights along the surface, including duplicated UV seam vertices.
edges = np.empty(2*len(body.data.edges),dtype=np.int32)
body.data.edges.foreach_get("vertices",edges)
_,idx = np.unique(p.round(5),axis=0,return_inverse=True)
idx = idx.ravel()
arm_band = smooth((height-.79)/.105)*smooth((1.42-height)/.07)
active = np.flatnonzero(arm_band>0)
weight = np.zeros((len(p),len(groups)))
for i in active:
    for g in body.data.vertices[int(i)].groups:
        weight[i,g.group] = g.weight
a,b = edges.reshape(-1,2).T
sel = (arm_band[a]>0)&(arm_band[b]>0)
src,dst = np.r_[a[sel],b[sel]],idx[np.r_[b[sel],a[sel]]]
for j in np.flatnonzero(weight.sum(0)):
    values = weight[:,j]
    degree = np.maximum(1,np.bincount(dst,minlength=len(p))[idx[active]])
    for _ in range(55):
        avg = np.bincount(dst,values[src],minlength=len(p))[idx[active]]/degree
        values[active] += .65*arm_band[active]*(avg-values[active])
for i in active:
    i = int(i)
    keep = weight[i].argsort()[-4:]
    total = weight[i,keep].sum()
    if total < .01:
        continue
    for k in [g.group for g in body.data.vertices[i].groups if g.group not in keep]:
        groups[k].remove([i])
    for k in keep:
        groups[int(k)].add([i],float(weight[i,k]/total),"REPLACE")

x, y, z = ((p-C) @ R.T).T
front = smooth((.048-y)/.033)
def shader_mask(obj, red, green, blue=0):
    colors = obj.data.color_attributes.new(name="Mask", type="FLOAT_COLOR", domain="POINT")
    rgba = np.zeros((len(obj.data.vertices), 4), dtype='f')
    rgba[:,0], rgba[:,1], rgba[:,3] = red, green, 1
    rgba[:,2] = blue
    colors.data.foreach_set("color", rgba.ravel())

# Lock facial landmarks to the same rigid frame as the hair. Fade at the jaw.
lock = smooth((z+.043+.062*smooth((.087-y)/.057))/.023)*smooth((.157-abs(x))/.04)
ear_lock = smooth((abs(x)-.042)/.021)*smooth((.135-abs(x))/.022)*smooth((z+.066)/.024)
lock = np.maximum(lock,ear_lock)
head_group = body.vertex_groups["mixamorig:Head"]
for i in np.flatnonzero(lock>0):
    i = int(i)
    v = body.data.vertices[i]
    if not any(body.vertex_groups[g.group].name in ("mixamorig:Head","headfront","mixamorig:Neck") for g in v.groups):
        continue
    for g in list(v.groups):
        body.vertex_groups[g.group].add([i], g.weight*(1-lock[i]), "REPLACE")
    head_group.add([i], lock[i], "ADD")
warmth = front*np.exp(-((abs(x+.002)-.056)/.022)**2-((z+.029)/.012)**2)
shader_mask(body, lock, 0, warmth)
# Fit the remeshed lip crease to the surrounding skin in depth. Leave the
# outline in the facial chart so it stays continuous at oblique angles.
lip_patch = smooth((.033-y)/.005)*smooth((.037-abs(x))/.013)*smooth((.023-abs(z+.064))/.011)
fit = lip_patch>.45
terms = np.stack((np.ones_like(x), x, z, x*x, z*z, x*z), axis=1)
surface = terms @ np.linalg.lstsq(terms[fit], y[fit], rcond=None)[0]
local_y = body.matrix_world.inverted().to_3x3() @ Vector(R[1])
for i in np.flatnonzero(lip_patch>0):
    body.data.vertices[int(i)].co += local_y * float(lip_patch[i]*(surface[i]-y[i]))
body.data.update()
basis = body.shape_key_add(name="Basis", from_mix=False)
def shape(name, dz, dx=0, dy=0):
    key = body.shape_key_add(name=name, from_mix=False)
    delta = np.outer(dz, Z) + np.outer(np.broadcast_to(dx,x.shape), X)
    delta += np.outer(np.broadcast_to(dy,x.shape), R[1])
    local = np.array(body.matrix_world.inverted().to_3x3())
    for i in np.flatnonzero(np.linalg.norm(delta, axis=1) > 1e-6):
        key.data[i].co = basis.data[i].co + Vector(local @ delta[i])

u = abs(x+.002)
eye = front*smooth((.093-u)/.014)*smooth((u-.012)/.012)
line = .21*(u-.05) - .004 - .04*x
lid = z-line
# Collapse the textured cornea in depth as well as height. The brow sits
# only a few millimetres above the upper lash at the inner corner.
top = np.interp(x, [-.09,-.07,-.05,-.03,-.015,.02,.04,.06,.08],
                [.020,.016,.011,.005,0,.001,.008,.011,.013])
bottom = -.019+.32*np.maximum(0,u-.049)
mask = (smooth((.094-u)/.012)*smooth((u-.006)/.011)*smooth((.055-y)/.022)
        *smooth((top+.007-z)/.006)*smooth((z-bottom+.009)/.008))
depth = np.zeros_like(y)
for sign in (-1,1):
    sample = (sign*x>.012)&(sign*x<.09)&(abs(lid)<.004)&(y<.046)
    depth[sign*x>0] = np.polyval(np.polyfit(x[sample],y[sample],3), x[sign*x>0])
lash = .0022*smooth((z-top+.008)/.007)
shape("Blink", (line-.005+lash+.018*(z-line)-z)*mask, dy=(depth-y)*mask)
# Centres of the two painted brow strips, measured on this atlas. Keep
# the dark upper lash and brow on separate falloffs, especially near the nose.
ridge = np.interp(x,[-.081,-.064,-.052,-.040,-.032, .018,.030,.042,.054,.066,.081],
                     [.029,.028,.023,.017,.014, .013,.018,.021,.024,.025,.023])
brow = eye*np.exp(-((z-ridge)/.009)**2)*smooth((z-top-.002)/.006)
inside = 1-smooth((u-.027)/.038)
soft_brow = front*smooth((.095-u)/.018)*smooth((u-.005)/.012)
soft_brow *= np.exp(-((z-ridge)/.013)**2)*smooth((z-top-.001)/.009)
shape("Concern", soft_brow*(.013*inside-.002)+.001*eye*np.exp(-(lid/.015)**2))
cheek = front*np.exp(-((u-.052)/.024)**2-((z+.028)/.018)**2)
lower = eye*np.exp(-((lid+.011)/.010)**2)
upper = eye*np.exp(-((lid-.011)/.010)**2)
shape("Joy", .0015*lower+.002*cheek+.003*brow*(x<0),dy=-.001*cheek)
# Keep the iris round as the aperture grows. The centre and lid margin
# have different falloffs because the iris is painted on the eyelid mesh.
iris_x = x-np.where(x>0,.043,-.044)
iris = front*np.exp(-(iris_x/.018)**4-((z+.004)/.017)**4)
shape("Surprise", .005*brow+.0043*upper-.0025*lower, dx=.135*iris*iris_x)
shape("Focus", brow*(.002-.007*inside)-.0035*upper+.0008*lower)
shape("Question", brow*(.002+.006*(x<0))+.0026*upper-.001*lower)
# UV2 is a continuous facial chart across the albedo seams. Keep all
# non-face triangles above the lip band, including the back of the head.
chart = np.stack((.5+x/.10, .5+(z+.066)/.10), axis=1).clip(0,1)
uv = body.data.uv_layers.new(name="Mouth", do_init=False)
indices = np.empty(len(body.data.loops), dtype=np.int32)
body.data.loops.foreach_get("vertex_index", indices)
coords = np.stack((.5+x/.10,.5+(z+.066)/.10),axis=1)[indices].reshape(-1,3,2)
coords[y[indices].reshape(-1,3).mean(axis=1)>.04] = 0
uv.uv.foreach_set("vector", coords.astype('f').ravel())
mouth = smooth((.044-y)/.012)*np.exp(-((z+.064)/.023)**2-(x/.036)**4)
shape("Smile", mouth*(x*x*9+.0005), mouth*x*.09)
shape("Frown", -mouth*x*x*5)
jaw_give = front*smooth((.060-u)/.033)*smooth((-.059-z)/.028)*smooth((z+.131)/.023)
shape("Grin", -.006*jaw_give+.002*cheek,dy=-.001*cheek)
shape("Speak", -.004*mouth*smooth((-.063-z)/.012))
seat = smooth((py-.046)/.080)*smooth((.217-abs(px-.035))/.072)*np.exp(-((height-.915)/.087)**2)
seat_delta = np.outer(seat,[0,-.033,.022])
shape("Seated",seat_delta@Z,seat_delta@X,seat_delta@R[1])

# The torso twists in this bind pose. Transfer only weight belonging to
# the parent so sitting and arm movement retain their original influences.
regions = {
    "Chest_L": ("Spine1", (.130,-.116,1.255), (.068,.059,.084)),
    "Chest_R": ("Spine1", (.000,-.150,1.254), (.068,.059,.084)),
    "Glute_L": ("Hips", (.114,.144,.93), (.081,.067,.094)),
    "Glute_R": ("Hips", (-.044,.123,.93), (.081,.067,.094)),
}
for name,(parent,centre,radii) in regions.items():
    source_group = body.vertex_groups["mixamorig:"+parent]
    target = body.vertex_groups.new(name=name)
    distance = np.linalg.norm((p-centre)/radii,axis=1)
    # Retain the outer seam and the existing non-torso influences.
    if parent=="Hips":
        influence = .83*smooth((1-distance)/.83)
    else:
        # The garment shares the skin mesh. Fade into the band, bridge
        # and shoulder straps without splitting vertices at the trim.
        across = (p-[.065,-.133,1.255]) @ [.967,.253,0]
        cup = smooth((p[:,2]-1.194)/.034)*smooth((1.327-p[:,2])/.045)
        cup *= smooth((abs(across)-.009)/.034)
        influence = smooth((1-distance)/.61)*(.33+.65*cup)
    count = 0
    for i in np.flatnonzero(influence>.005):
        i = int(i)
        weights = {g.group:g.weight for g in body.data.vertices[i].groups if g.weight>0}
        amount = weights.get(source_group.index,0)*influence[i]
        if amount < .002:
            continue
        weights[source_group.index] -= amount
        weights[target.index] = amount
        kept = sorted(weights, key=weights.get, reverse=True)[:4]
        if target.index not in kept:
            continue
        total = sum(weights[k] for k in kept)
        for k,w in weights.items():
            if k in kept:
                body.vertex_groups[k].add([i], float(w/total), "REPLACE")
            else:
                body.vertex_groups[k].remove([i])
        count += 1
    print(name, count, "weighted vertices")
    assert count > 100

hair = load("Hair")
assert len(hair.data.vertices) == 149980
# The source mesh includes a mannequin face fused into the bob. Flood
# from the chin through the inner shell, leaving the outer curls intact.
bm = bmesh.new()
bm.from_mesh(hair.data)
unseen = set(bm.verts)
clips, debris = set(), []
while unseen:
    island = [unseen.pop()]
    for v in island:
        for edge in v.link_edges:
            w = edge.other_vert(v)
            if w in unseen:
                unseen.remove(w)
                island.append(w)
    if len(island) in (309,329):
        clips.update(island)
    elif len(island) < 300:
        debris.extend(island)
assert len(clips)==638 and len(bm.verts)-len(debris)==147617+638
bmesh.ops.delete(bm,geom=debris,context="VERTS")
coords = {v:hair.matrix_world @ v.co for v in bm.verts}
def flood(seed, allowed):
    queue = [seed]
    seen = set(queue)
    for v in queue:
        for edge in v.link_edges:
            w = edge.other_vert(v)
            if w not in seen and allowed(*coords[w]):
                seen.add(w)
                queue.append(w)
    return seen

def inner_shell(x,y,z):
    return (abs(x)<.36 and -.609 < y < .137 and z<-.095 and
            (abs(x)<.238 or y<-.25 or z>-.59))
seed = min(bm.verts,key=lambda v:(coords[v]-Vector((0,-.5,-.6))).length_squared)
dummy = flood(seed,inner_shell)
assert len(dummy)>400
bmesh.ops.delete(bm,geom=list(dummy),context="VERTS")
# Separate the fused loop at the saddle, then grow a single free curl.
peak = max(bm.verts,key=lambda v:coords[v].z)
tuft = flood(peak,lambda x,y,z:z>(.39 if x<-.32 and y<-.24 else .512))
assert len(tuft)==3356
rim = {e for v in tuft for f in v.link_faces for e in f.edges
       if all(p not in tuft for p in e.verts)}
bmesh.ops.delete(bm, geom=list(tuft), context="VERTS")
holes = [e for e in rim if e.is_valid and e.is_boundary]
patches = bmesh.ops.holes_fill(bm, edges=holes, sides=0)["faces"]
assert not any(e.is_boundary for e in holes)
uv_layer = bm.loops.layers.uv.active
for face in patches:
    for corner in face.loops:
        corner[uv_layer].uv = (2040/4096, 1-769/4096)
bmesh.ops.triangulate(bm, faces=patches)

# A swept oval, with a free tip and a slightly forward curl. Use the same
# brown atlas patch across the section, away from UV borders and clips.
# Grow from the middle of the whorl and open outwards.
control = np.array([[-.022,-.145,.427],[-.012,-.124,.638],
                    [-.203,-.194,.792],[-.339,-.307,.737],
                    [-.475,-.42,.682],[-.511,-.527,.538],[-.31,-.373,.504]])
def crown_point(t):
    j = 0 if t < .5 else 3
    a,b,c,d = control[j:j+4]
    s = t*2 - j/3
    return (1-s)**3*a+3*s*(1-s)**2*b+3*s*s*(1-s)*c+s**3*d

inverse = hair.matrix_world.inverted()
strand = {}
rings = []
for t in np.linspace(0,1,81):
    axis = unit(crown_point(t+.0001)-crown_point(t-.0001))
    wide = unit(np.cross(axis,[0,1,0]))
    deep = np.cross(axis,wide)
    radius = .00038 + (.022+.013*np.sin(np.pi*t)**2)*(1-t**4)**1.25
    row = []
    for theta in np.arange(12)*np.pi/6:
        offset = wide*np.cos(theta)+.62*deep*np.sin(theta)
        v = bm.verts.new(inverse @ Vector(crown_point(t)+radius*offset))
        strand[v] = (t,theta)
        row.append(v)
    rings.append(row)
# Trace the curved grain of a brown lock in the source 4096 atlas.
# Use the same chart for the tangent normal and albedo on both sides.
def strand_uv(t, across, width, phase=0):
    u = 389 + 336*t + 14*phase
    v = 2965 - .00028*(u-578)**2 + width*across + 4*phase
    return (u/4096,1-v/4096)
def strand_face(verts):
    face = bm.faces.new(verts)
    face.smooth = True
    for corner in face.loops:
        t,theta = strand[corner.vert]
        corner[uv_layer].uv = strand_uv(t,np.cos(theta),14)
for lower,upper in zip(rings,rings[1:]):
    for i in range(12):
        strand_face([lower[i-1],lower[i],upper[i],upper[i-1]])
strand_face(rings[0][::-1])
strand_face(rings[-1])

bm.verts.index_update()
clip_mask = np.array([v in clips for v in bm.verts])
top_mask = np.array([v in strand for v in bm.verts])
crown_t = np.array([strand.get(v,(0,0))[0] for v in bm.verts])
print("Hair source retained",len(bm.verts),"mannequin",len(dummy),"debris",len(debris))
bm.to_mesh(hair.data)
bm.free()
h = np.array([hair.matrix_world @ v.co for v in hair.data.vertices])
x,y,z = h.T

# Connected falloff confines adjustments to the swept side locks.
# Smoothing the displacement (not positions) preserves sculpted ridges.
edges = np.empty(len(hair.data.edges)*2,dtype=np.int32)
hair.data.edges.foreach_get("vertices",edges)
u,v = edges.reshape(-1,2).T
src,dst = np.r_[u,v],np.r_[v,u]
degree = np.maximum(np.bincount(dst,minlength=len(h)),1)
def feather(field,passes=18):
    for _ in range(passes):
        field = .4*field+.6*np.bincount(dst,field[src],minlength=len(h))/degree
    field[clip_mask|top_mask]=0
    return field
fringe = feather(smooth((.48-abs(x))/.25)*smooth((-y-.435)/.164))
centre = np.exp(-((x+.047)/.196)**2)
fall = smooth((.14-z)/.34)
sides = feather(smooth((abs(x)-.177)/.226)*smooth((.15-z)/.676)*smooth((.70-y)/.72),32)
nape = feather(smooth((-.36-z)/.43))
# The cheek-to-temple transition is shorter than the rear layer.
temple = feather(smooth((abs(x)-.189)/.21)*smooth((-y-.35)/.167)*smooth((.126-z)/.392),26)
under = feather(smooth((-.265-z)/.32)*smooth((.453-abs(x))/.171)*smooth((.39-y)/.41),24)
cheek = feather(smooth((abs(x)-.26)/.16)*smooth((-y-.17)/.235)*smooth((-.17-z)/.24))
y += .049*smooth((-y-.05)/.32)+.016*fringe*fall+.473*sides+.295*under-.139*temple
z += .145*sides+.049*nape-(.151*centre+.019)*fall*fringe+.068*cheek
x += np.sign(x)*temple*.074
x *= 1-.114*nape
# Smoothly fold the inward-facing edge behind the ear.
rim = feather(smooth((abs(x)-.284)/.145)*smooth((.75-abs(x))/.115)*smooth((-.164-z)/.205)*smooth((.37-y)/.33),26)
y += rim*.174
z += rim*.045
# Lift the low wisps just above the eyelash on the unpinned side.
wisp = feather(smooth((-.095-x)/.11)*smooth((.436+x)/.11)*smooth((-y-.352)/.188)*smooth((-.165-z)/.16))
z += .052*wisp
y -= .062*wisp

y += .086*nape*smooth((.28-abs(x))/.14)
z += .037*nape*smooth((.28-abs(x))/.14)
y -= .082*nape*smooth((y-.33)/.31)

# Comb the original mesh around the skull. Smooth only the displacement
# masks across neighbouring faces so the sculpted grooves remain intact.
back = feather(smooth((y-.025)/.41)*smooth((.51-z)/.255),36)
high = feather(smooth((z+.37)/.27)*smooth((.515-z)/.204)*smooth((y+.295)/.49),28)
low = feather(smooth((-.065-z)/.38)*smooth((z+.826)/.198)*smooth((y+.10)/.52))
# Vary the direction across the crown. The centre drifts towards the
# pinned side, while the outer locks curl back over the lower layer.
azimuth = np.arctan2(x,y)
arc = feather(smooth((.50-z)/.725)*smooth((z+.86)/.55),32)
twist = back*arc*(.121+.256*np.cos(3.24*azimuth+.52+z*1.49))
# Turn the long tips on the opposite side back across the middle.
reverse = smooth((-x+.07)/.44)*smooth((.78-abs(x))/.26)*smooth((z+.71)/.4)
twist -= back*(.115+.124*reverse)*smooth((.113-z)/.56)
twist += back*.282*np.cos(2.7*azimuth+.48)*smooth((.22-z)/.49)*smooth((z+.69)/.42)
twist *= 1-.62*smooth((abs(x)-.62)/.206)
x[:],y[:] = x*np.cos(twist)+y*np.sin(twist),y*np.cos(twist)-x*np.sin(twist)
x *= 1+.081*high+.02*low
y += .059*high+.007*low
z += .053*high+.035*low*np.sin(6*x+.68)
z += back*.041*smooth((.065-z)/.332)*np.sin(7*x+1.43)*smooth((z+.77)/.35)

# Lift the side silhouette over the ears while keeping the free ends.
lift = feather(smooth((abs(x)-.472)/.223)*smooth((.41-z)/.23)*smooth((z+.69)/.348))
z += lift*(.062+.029*np.sin(6*y+1.8*x))
y += .062*lift
# Lower the parted fringe, keeping the longest centre tip clear of the eyes.
part = feather(smooth((-y-.42)/.185)*smooth((.17-z)/.37)*smooth((.445-abs(x))/.145))
z -= part*(.071*smooth((abs(x)-.036)/.101)+.012)
x += .063*part*smooth((.144-x)/.11)
z += .049*part*smooth((-.123-x)/.14)

# Keep the outer fringe clear of the eyebrow on the unpinned side.
brow_tip = feather(smooth((-.095-x)/.093)*smooth((.49+x)/.098)*
                   smooth((-y-.318)/.137)*smooth((-.112-z)/.169),26)
z += .116*brow_tip
y += .021*brow_tip
# Tuck the two protruding outer hooks into the swept layer.
hook = feather(smooth((abs(x)-.68)/.26)*smooth((.31-z)/.25)*smooth((z+.64)/.28),22)
x *= 1-.137*hook
y += .039*hook
# Remap the existing tips around the occiput. Keep the natural grooves
# continuous from the whorl and take the point off the low rear corner.
hem = feather(smooth((y-.11)/.36)*smooth((-.435-z)/.31),22)
z += hem*(.024+.047*smooth((-.04-x)/.36)+.012*np.sin(18*x))
y -= .047*hem
# Fan out the lower side curls behind the ears.
x *= 1+.04*feather(smooth((abs(x)-.31)/.22)*smooth((.63-abs(x))/.14)*smooth((-.24-z)/.34)*smooth((y-.03)/.25))
# Additional locks and lining are
# appended after the retained source, in the fitted head coordinate system.
bm = bmesh.new()
bm.from_mesh(hair.data)
uv_layer = bm.loops.layers.uv.active
extra, patch_uv = [], {}
def join_face(verts):
    face = bm.faces.new(verts)
    face.smooth = True
    for loop in face.loops:
        loop[uv_layer].uv = patch_uv[loop.vert]

def inset(points,width,normal,depth=.32):
    a,b,c,d = np.array(points)
    last = []
    for t in np.linspace(0,1,26):
        s = 1-t
        centre = a*s**3+3*b*s*s*t+3*c*s*t*t+d*t**3
        axis = unit((b-a)*s*s+2*(c-b)*s*t+(d-c)*t*t)
        wide = unit(np.cross(axis,normal))
        deep = np.cross(axis,wide)
        radius = .0005 + width*(.41+.59*smooth(t/.31))*(1-t**3.5)**1.19
        row = []
        for theta in np.arange(16)*np.pi/8:
            u = np.cos(theta)
            # Shallow flutes follow the growth direction and fade into the ends.
            groove = np.exp(-((u-.27+.14*t)/.15)**2)+.66*np.exp(-((u+.48-.07*t)/.14)**2)
            ridge = 1-.37*groove*np.sin(np.pi*t)**.5
            pt = centre + radius*(wide*u+depth*ridge*deep*np.sin(theta))
            v = bm.verts.new(Vector(pt))
            extra.append(pt)
            patch_uv[v] = strand_uv(t,np.cos(theta),min(24,8+width*225),np.sin(a[0]*57))
            row.append(v)
        if last:
            for i in range(len(row)):
                join_face([last[i-1],last[i],row[i],row[i-1]])
        else:
            join_face(row[::-1])
        last = row
    join_face(last)

# Forehead backing follows the two sides of the part.
inset([(.027,-.44,.29),(.123,-.662,.093),(.183,-.643,-.178),(.048,-.599,-.36)],.087,[0,-1,0])
inset([(-.089,-.434,.312),(-.271,-.635,.048),(-.211,-.611,-.199),(-.073,-.572,-.337)],.076,[0,-1,0])
inset([(.105,-.466,.252),(.295,-.665,.089),(.275,-.595,-.193),(.342,-.491,-.291)],.061,[0,-1,0])

fringe_count = len(extra)
loose = []
temple = []
for sign in (-1,1):
    def side_lock(path,width):
        start = len(extra)
        inset([(sign*x,y,z) for x,y,z in path],width,[sign,-.47,0])
        if width in (.016,.021):
            temple.extend(range(start,len(extra)))
        elif width <= .023:
            loose.extend(range(start,len(extra)))
    side_lock([(.121,-.215,.42),(.484,-.401,.293),(.691,-.011,-.09),(.70,.321,-.052)],.035)
    side_lock([(.265,-.36,.247),(.511,-.44,.116),(.676,-.096,-.235),(.713,.22,-.133)],.023)
    # The backing spans both tapered tips behind the temple. Keep the
    # narrow leading strand outside the backing and below the clip.
    side_lock([(.407,-.324,.058),(.517,-.206,-.045),(.524,.032,-.188),(.472,.217,-.235)],.079)
    side_lock([(.387,-.415,.053),(.541,-.343,-.116),(.581,-.073,-.191),(.524,.084,-.231)],.021)
    side_lock([(.349,-.39,.133),(.524,-.287,-.062),(.592,-.119,-.164),(.546,.052,-.182)],.016)
    side_lock([(.16,-.513,.17),(.325,-.602,.039),(.45,-.417,-.172),(.535,.021,-.242)],.053)
    side_lock([(.331,-.43,.067),(.484,-.39,-.089),(.543,-.186,-.235),(.521,.136,-.268)],.06)
    side_lock([(.388,-.408,.056),(.522,-.315,-.073),(.551,-.052,-.159),(.526,.202,-.254)],.079)
    side_lock([(.205,-.511,.218),(.464,-.489,.035),(.541,-.202,-.325),(.397,-.286,-.477)],.049)
    side_lock([(.349,-.403,.091),(.519,-.319,-.087),(.547,-.054,-.42),(.432,-.181,-.521)],.023)
    side_lock([(.208,-.506,.209),(.381,-.504,.065),(.468,-.255,-.152),(.505,.113,-.224)],.072)
    side_lock([(.408,.139,-.156),(.493,.369,-.267),(.458,.345,-.553),(.314,.181,-.617)],.045)
    side_lock([(.482,.117,-.201),(.51,.236,-.36),(.473,.268,-.525),(.349,.095,-.635)],.032)
    side_lock([(.347,.225,-.197),(.497,.408,-.344),(.447,.403,-.603),(.281,.31,-.698)],.052)
# A recessed, scalloped lining seals the view through the nape.
for inner in (False,True):
    last = []
    for t in np.linspace(0,1,19):
        row = []
        for a in np.linspace(-1.46,1.46,55):
            radius = .443-.155*t*t-(.012 if inner else 0)
            pt = [radius*np.sin(a),.148+radius*np.cos(a),-.141-.373*t+.007*t*t*np.cos(9*a+.6)]
            v = bm.verts.new(Vector(pt))
            extra.append(pt)
            patch_uv[v] = strand_uv(t,np.cos(23*a),22)
            row.append(v)
        if last:
            for i in range(1,len(row)):
                quad = [last[i-1],last[i],row[i],row[i-1]]
                join_face(quad[::-1] if inner else quad)
        last = row
bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4])
bm.verts.index_update()
bm.to_mesh(hair.data)
bm.free()
source_count = len(h)
h = np.vstack((h,extra))
x,y,z = h.T
crown_t,fringe,clip_mask,top_mask = [np.pad(arr,(0,len(extra))) for arr in (crown_t,fringe,clip_mask,top_mask)]

fringe[source_count:source_count+fringe_count] = 1
shader_mask(hair, 0, 1)

# Cancel the sculpt's static roll in bind space, preserving animation.
angle = np.deg2rad(13.4)
turn = np.array([[np.cos(angle),0,np.sin(angle)],[0,1,0],[-np.sin(angle),0,np.cos(angle)]])
yaw = np.deg2rad(6.)
turn = np.array([[np.cos(yaw),-np.sin(yaw),0],[np.sin(yaw),np.cos(yaw),0],[0,0,1]]) @ turn
pivot = np.array([.027,-.022,1.491])
def upright(points):
    return (points-pivot) @ turn.T + pivot
blend = np.maximum(lock,smooth((height-1.38)/.095)*smooth((.177-abs(px))/.045))
matrix = np.array(body.matrix_world)
inverse_body = np.linalg.inv(matrix[:3,:3])
lx,ly,lz = ((p-C) @ R.T).T
# Ease the jaw into the neck over a broad region. Avoid pinching the cheek
# against the ear when the neck moves relative to the rigid facial skin.
jaw = smooth((ly-.061)/.069)*smooth((.211-ly)/.054)
jaw *= smooth((-.008-lz)/.061)*smooth((lz+.125)/.051)*smooth((abs(lx)-.021)/.042)
ear_base = smooth((abs(lx)-.048)/.047)*smooth((ly-.051)/.054)*smooth((.177-ly)/.048)
ear_base *= smooth((lz+.078)/.052)*smooth((.064-lz)/.057)
contour = np.outer(-(.005*jaw+.004*ear_base)*np.sign(lx),X)+np.outer(.002*jaw,Z)
under_ear = np.exp(-((abs(lx)-.054)/.024)**2-((ly-.134)/.024)**2-((lz+.039)/.018)**2)
contour += np.outer(-.007*under_ear*np.sign(lx),X)+np.outer(.003*under_ear,Z)
for key in body.data.shape_keys.key_blocks:
    coords = np.empty((len(p),3),dtype='f')
    key.data.foreach_get("co",coords.ravel())
    pos = coords @ matrix[:3,:3].T + matrix[:3,3]
    coords += ((upright(pos+contour)-pos)*blend[:,None]) @ inverse_body.T
    key.data.foreach_set("co",coords.ravel())
    if key==basis:
        body.data.vertices.foreach_set("co",coords.ravel())
world = upright((h*[.193,.221,.232]+[.005,.09,.09]) @ R + C)

# One continuous lip surface. Shape keys move the same rows in every
# expression. Seat the ridges on the actual deformed facial triangles.
from mathutils.bvhtree import BVHTree
# Sample the corrected Basis in the same metric frame as the hair.
skin = np.empty((len(p),3),dtype='f')
basis.data.foreach_get("co",skin.ravel())
skin = skin @ matrix[:3,:3].T + matrix[:3,3]
tris = np.array([tuple(f.vertices) for f in body.data.polygons])
surface = BVHTree.FromPolygons(skin.tolist(),tris[skin[tris,2].min(1)>1.23].tolist(),all_triangles=True)
def clearance(pt):
    hit,n,_,d = surface.find_nearest(pt,.055)
    if hit is None:
        return .055
    return d if n.dot(Vector(pt)-hit)>=0 else -d

skin_gap = np.fromiter(map(clearance,world),float)
# Head-local swept neck envelope fitted to Run and Inspect, in bind metres.
# Round the transition into the jaw and preserve separation between layers.
frame = np.array(rig.matrix_world @ rig.data.bones["mixamorig:Head"].matrix_local)
axes = frame[:3,:3]/np.linalg.norm(frame[:3,:3],axis=0)
hx,hy,hz = ((world-frame[:3,3])@axes).T
nape = smooth((-hy-.015)/.04)*smooth((-hz-.055)/.032)*smooth((.102-abs(hx))/.05)
depth = .101-.59*hy-.032*(hx/.068)**2
lift = nape*np.maximum(0,depth+hz+.009)*.89
world -= np.outer(lift,axes[:,2])
jaw_edge = smooth((.033-abs(hy+.009))/.023)*smooth((.035-abs(hz+.083))/.022)
world += np.outer(.003*jaw_edge*np.sign(hx)*smooth((abs(hx)-.035)/.019),axes[:,0])
ear = smooth((abs(hx)-.068)/.022)*smooth((.13-abs(hx))/.023)
ear *= smooth((.06-abs(hy-.035))/.027)*smooth((.055-abs(hz+.066))/.026)
lip_mesh = bpy.data.meshes.new("Lips")
lips = bpy.data.objects.new("Lips",lip_mesh)
bpy.context.collection.objects.link(lips)
faces = np.array([tuple(f.vertices) for f in body.data.polygons])
faces = faces[(chart[faces,0].mean(1)>.15)&(chart[faces,0].mean(1)<.85)&
              (chart[faces,1].mean(1)>.21)&(chart[faces,1].mean(1)<.79)]
rows = np.linspace(0,1,13)
def mouth_points(key,spread,lift,opening,skew=0):
    coords = np.empty((len(p),3),dtype='f')
    body.data.shape_keys.key_blocks[key].data.foreach_get("co",coords.ravel())
    pts = coords @ matrix[:3,:3].T + matrix[:3,3]
    surface = BVHTree.FromPolygons(pts.tolist(),faces.tolist(),all_triangles=True)
    out = []
    direction = Vector(turn@R[1])
    for t in np.linspace(-1,1,65):
        taper = max(.012,1-t*t)**(.59 if key=="Grin" else .74)
        for r in rows:
            arc = lift*(.77*t*t+.23*t**4)+skew*t*(.45+.55*t*t)
            upper_share = .105 if key=="Grin" else .23
            dz = (-.058 if key=="Grin" else -.066) + arc + taper*(r-.5)*.00158
            dz += opening*(r*upper_share*taper - (1-r)*taper**.89*(1-upper_share))
            point = upright(np.array([t*spread,-.05,dz])@R+C)
            hit = surface.ray_cast(Vector(point),direction,.11)[0]
            if hit is None:
                raise ValueError("Lip outside face chart")
            out.append(hit-direction*(.00072+.00052*abs(2*r-1)))
    return out
quads = [(i,i+13,i+14,i+1) for i in range(64*13) if i%13!=12]
lip_mesh.from_pydata(mouth_points("Basis",.014,.0005,0),[],quads)
lip_mesh.materials.append(bpy.data.materials.new("Lip"))
lip_uv = lip_mesh.uv_layers.new(name="Lip")
for loop in lip_mesh.loops:
    col,row = divmod(loop.vertex_index,13)
    lip_uv.data[loop.index].uv = (col/64,row/12)
lips.shape_key_add(name="Basis",from_mix=False)
for key,spread,lift,gap in [("Smile",.018,.0063,0),("Frown",.011,.0001,0),("Grin",.021,.0038,.025),
                            ("Speak",.014,.0005,.013),("Round",.005,.0002,0)]:
    shape_key = lips.shape_key_add(name=key,from_mix=False)
    for v,point in zip(shape_key.data,mouth_points("Basis" if key=="Round" else key,spread,lift,gap,-.0023 if key=="Smile" else 0)):
        v.co = point
lips.parent = rig
lips.matrix_parent_inverse = rig.matrix_world.inverted()
lips.modifiers.new("Armature","ARMATURE").object = rig
lips.vertex_groups.new(name="mixamorig:Head").add(list(range(len(lip_mesh.vertices))),1,"REPLACE")
hair.matrix_world.identity()
hair.data.vertices.foreach_set("co", world.astype('f').ravel())
hair.data.update()
# Relax noisy remesh normals along connected strands only. Retain the
# original silhouette and avoid blending across the metal hair clips.
edges = np.empty(len(hair.data.edges)*2, dtype=np.int32)
hair.data.edges.foreach_get("vertices", edges)
a,b = edges.reshape(-1,2).T
src, dst = np.r_[a,b], np.r_[b,a]
degree = np.maximum(1,np.bincount(dst,minlength=len(h)))
def relax(values,steps):
    for _ in range(steps):
        values = .4*values+.6*np.bincount(dst,values[src],minlength=len(h))/degree
    return values
normals = np.array([v.normal[:] for v in hair.data.vertices])
for _ in range(5):
    avg = np.stack([np.bincount(dst, normals[src,j], minlength=len(h)) for j in range(3)],axis=1)
    avg /= np.maximum(np.linalg.norm(avg, axis=1, keepdims=True), 1e-6)
    normals = .48*normals+.52*avg
    normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-6)
hair.data.normals_split_custom_set_from_vertices(normals.tolist())
hair.parent = rig
hair.matrix_parent_inverse = rig.matrix_world.inverted()
hair.modifiers.new("Armature", "ARMATURE").object = rig
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
bones = rig.data.edit_bones
for name,(parent,centre,_) in regions.items():
    bone = bones.new(name)
    bone.parent = bones["mixamorig:"+parent]
    anchor = Vector(centre)
    bone.head = rig.matrix_world.inverted() @ (anchor+Vector((0,.04 if parent=="Spine1" else -.04,0)))
    bone.tail = rig.matrix_world.inverted() @ anchor
head = "mixamorig:Head"
weights = {}
remaining = np.ones(len(h))
def chain(label, points, mask, split):
    parent = bones[head]
    amount = remaining*mask
    remaining[:] -= amount
    # Give the outer layer a flexible upper section. The crown and the
    # two fringe chains keep their original, close-fitting pivots.
    upper = label.startswith(("Front_", "Back_"))
    if upper:
        first = np.array(points[0])
        points = [first*[.54,.68,0]+[0,.026,.167], *points]
        below = smooth((.145-z)/.355)
        shares = (1-below,below*(1-split),below*split)
    else:
        shares = (1-split,split)
    for j, fraction in enumerate(shares):
        b = bones.new("Hair_"+label+"_0"+str(j if upper else j+1))
        b.parent = parent
        parent = b
        def point(i):
            return rig.matrix_world.inverted() @ Vector(upright(np.array(points[i]) @ R + C))
        b.head, b.tail = point(j), point(j+1)
        weights[b.name] = amount*fraction

chain("Crown_L", [crown_point(t)*[.193,.221,.232]+[.005,.09,.09] for t in (.11,.49,.84)],
      smooth((crown_t-.12)/.31), smooth((crown_t-.44)/.42))
strand_x = x.copy()
strand_x[clip_mask|top_mask] = 0
# Spread the occipital mass over two lateral pivots and a centre pivot.
# Blend in scalp coordinates so neighbouring locks share motion at seams.
back_weight = smooth((y-.035)/.343)*smooth((.358-z)/.373)
back_weight[clip_mask|top_mask] = 0
centre_share = 1-smooth((abs(x)-.065)/.386)
split = smooth((-.112-z)/.49)
# Follow two oblique ridges on each half of the bob. The narrow, detached
# temple strands keep their own guide across the full length of each lock.
azimuth = np.arctan2(abs(x),y)
shell = smooth((np.hypot(x,y)-.435)/.155)*smooth((.29-z)/.38)
shell[clip_mask|top_mask] = 0
outer = relax(shell*np.exp(-((azimuth-.74-.34*z)/.19)**2),4)
fly = relax(shell*np.exp(-((azimuth-1.52-.47*z)/.18)**2),4)
fly[source_count+np.array(loose)] = smooth((.26-z[source_count+np.array(loose)])/.36)
tip = np.zeros(len(h))
tip[source_count+np.array(temple)] = smooth((.15-z[source_count+np.array(temple)])/.28)
overlap = relax(shell*np.exp(-((azimuth-1.13+.31*z)/.16)**2),4)
for side,s in (("L",1),("R",-1)):
    region = (s*x>0)&~clip_mask&~top_mask
    chain("Back_Outer_"+side,[(s*.106,.122,.125),(s*.138,.159,.041),(s*.12,.137,-.04)],
          overlap*region,split)
    chain("Front_Temple_"+side,[(s*.087,-.009,.121),(s*.11,.037,.081),(s*.10,.078,.027)],
          tip*region,smooth((.07-z)/.26))
    chain("Back_"+side*2,[(s*.09,.165,.107),(s*.114,.212,.042),(s*.098,.19,-.046)],
          outer*region,split)
    chain("Front_Fly_"+side,[(s*.122,.038,.11),(s*.144,.063,.038),(s*.141,.082,-.043)],
          fly*region,smooth((.016-z)/.42))
for side, sign in (("L",1),("R",-1)):
    chain("Back_"+side, [(sign*.081,.146,.114),(sign*.104,.193,.031),(sign*.085,.161,-.052)],
          back_weight*(1-centre_share)*(sign*x>0),split)
# chain() consumes the remaining weight, so compensate for both side shares.
centre_mask = back_weight*centre_share/np.maximum(1-back_weight*(1-centre_share),1e-7)
chain("Back_C",[(0,.17,.112),(0,.222,.029),(0,.181,-.054)],centre_mask,split)


for side, s in (("L",1),("R",-1)):
    chain("Fringe_XN_"+side, [(s*.044,-.05,.106),(s*.05,-.055,.071),(s*.05,-.05,.035)],
          smooth((s*strand_x+.03)/.11)*fringe*smooth((.213-z)/.366), smooth((-z-.06)/.22))
    chain("Front_"+side, [(s*.12,.065,.09),(s*.139,.072,.014),(s*.134,.076,-.067)],
          smooth((s*strand_x-.19)/.28)*smooth((.336-z)/.392), smooth((-z-.15)/.37))
# Keep buried roots anchored. Reserve extra clearance where the neck
# moves relative to the head and the lower links accumulate deflection.
free = smooth((skin_gap-.005-.012*nape-.009*ear)/(.036+.024*nape))
free *= (1-.96*ear)*(1-.94*nape)
free = np.minimum(free,relax(free,4))
free[top_mask] = 1
for values in weights.values():
    values *= free
weights[head] = 1-(1-remaining)*free
# Match the four-weight Unity import budget explicitly.
table = np.stack(list(weights.values()),axis=1)
drop = np.argsort(table,axis=1)[:,:-4]
np.put_along_axis(table,drop,0,axis=1)
table /= table.sum(axis=1,keepdims=True)
assert np.isfinite(table).all() and np.allclose(table[clip_mask,-1],1)
weights = dict(zip(weights,table.T))
bpy.ops.object.mode_set(mode="OBJECT")
for name, values in weights.items():
    group = hair.vertex_groups.new(name=name)
    for i in np.flatnonzero(values>.00001):
        group.add([int(i)], float(values[i]), "REPLACE")
sys.path.insert(0,str(Path(__file__).resolve().parent))
from xingning_garments import split_garments
split_garments(body,rig,output/"Body.png")
from bind_xingning_fingers import bind_digits
bind_digits(body,rig)
# Keep a portable, editable inspection file with packed source albedos.
for obj,label in ((body,"Body"),(hair,"Hair")):
    mat = obj.data.materials[0]
    mat.use_nodes = True
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(str(output/(label+".png")))
    tex.image.pack()
    mat.node_tree.links.new(tex.outputs["Color"],mat.node_tree.nodes.get("Principled BSDF").inputs["Base Color"])
    tex.location = (-460,300)
lip_mat = lip_mesh.materials[0]
lip_mat.diffuse_color = (.152,.044,.037,1)
for img in list(bpy.data.images):
    if not img.users:
        bpy.data.images.remove(img)
bpy.ops.wm.save_as_mainfile(filepath=str(source/"Xingning.blend"),compress=True)
bpy.ops.export_scene.fbx(filepath=str(output/"Xingning.fbx"), object_types={"ARMATURE","MESH"},
                         use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
                         add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
