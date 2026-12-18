"""R7.6 experiment B: stand-alone perioral ring-topology prototype (Basis only, grey clay, no UV / weights / keys).
Two sheets (upper, lower) of quads sharing the corner columns: outer skin rings projected onto the real face surface (so the outermost
ring lies on the skin), lip rings with a vermilion profile, rim row, then a lining that rolls back into the mouth. args: base.fbx out.blend outprefix"""
import sys, math, bpy, bmesh, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index("--")+1:]; src,outblend,pre=a[:3]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
b=bpy.data.objects["Suiyue_Body"]; Mw=b.matrix_world; me=b.data
verts=[Mw@v.co for v in me.vertices]; tris=[]
me.calc_loop_triangles()
for t in me.loop_triangles: tris.append(tuple(t.vertices))
bvh=BVHTree.FromPolygons([tuple(v) for v in verts],tris)
def skin_y(x,z):
    h=bvh.ray_cast(Vector((x,-.30,z)),Vector((0,1,0)),.6)
    return h[0].y if h[0] is not None else -.080
ZC=1.4887; M=32
# (half height b, half width a, protrusion in front of skin) in mm. rim first, then outward
UP=[(0,20,2.6),(2.0,21,3.8),(3.6,22,3.9),(5.2,23,3.0),(6.5,25,1.4),(9,29,.4),(13,34,0),(18,40,0),(23,46,0)]
LO=[(0,20,2.6),(2.2,21,4.0),(4.2,22,4.4),(6.4,23,3.4),(8.4,25,1.8),(11,29,.6),(15,34,0),(20,40,0),(25,46,0)]
# lining rows (back mm, up/down mm, half width) rolling back from the rim into the vestibule
LIN=[(1.4,.9,19.6),(3.4,1.7,18.5),(6.0,1.9,16.5),(8.5,1.3,14.0)]
bm=bmesh.new(); grid={}
def col_x(j,a): return -a*math.cos(math.pi*j/M)
def mk(sgn,rows,tag):
    G=[]
    for k,(bh,aw,pr) in enumerate(rows):
        r=[]
        for j in range(M+1):
            u=j/M; s=math.sin(math.pi*u)**.85
            x=col_x(j,aw*1e-3); z=ZC+sgn*bh*1e-3*s
            if j in (0,M): z=ZC
            y=skin_y(x,z)-pr*1e-3*s**.6
            r.append((x,y,z))
        G.append(r)
    return G
Gu=mk(+1,UP,"u"); Gl=mk(-1,LO,"l")
def lining(G,sgn):
    rim=G[0]; L=[]
    for (bk,ud,aw) in LIN:
        r=[]
        for j in range(M+1):
            u=j/M; s=math.sin(math.pi*u)**.85; x0,y0,z0=rim[j]
            x=col_x(j,aw*1e-3)
            r.append((x,y0+bk*1e-3*(.35+.65*s),z0+sgn*ud*1e-3*s))
        L.append(r)
    return L
Lu=lining(Gu,+1); Ll=lining(Gl,-1)
def addv(p):
    key=tuple(round(c,7) for c in p)
    if key not in grid: grid[key]=bm.verts.new(p)
    return grid[key]
def sheet(rows, flip):
    V=[[addv(p) for p in r] for r in rows]
    for k in range(len(V)-1):
        for j in range(M):
            vs=[V[k][j],V[k][j+1],V[k+1][j+1],V[k+1][j]]
            if len({v.index for v in vs})<4:
                vs=list(dict.fromkeys(vs))
                if len(vs)<3: continue
            if flip: vs=vs[::-1]
            try: bm.faces.new(vs)
            except ValueError: pass
# outward rows of upper sheet ordered boundary->rim->lining so that the sheet is one continuous strip; same for lower
sheet(Gu[::-1]+Lu, False); sheet(Gl[::-1]+Ll, True)
bm.verts.ensure_lookup_table(); bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
# orient outward (towards -y) : majority of outer faces should point to -y
fy=sum(f.normal.y for f in bm.faces if f.calc_center_median().y<-.07)
if fy>0: bmesh.ops.reverse_faces(bm,faces=bm.faces[:])
mp=bpy.data.meshes.new("Perioral_Retopology"); bm.to_mesh(mp)
nq=sum(1 for p in mp.polygons if len(p.vertices)==4)
print("PROTO verts",len(mp.vertices),"faces",len(mp.polygons),"quads",nq,"tris",len(mp.polygons)-nq)
ob=bpy.data.objects.new("Perioral_Retopology",mp); bpy.context.scene.collection.objects.link(ob)
bpy.ops.wm.save_as_mainfile(filepath=outblend)
# --- grey clay renders: prototype alone + sitting in the face (face faces inside the outer ring removed)
bmf=bmesh.new(); bmf.from_mesh(me); bmf.transform(Mw)
kill=[f for f in bmf.faces if (lambda c:(abs(c.x)/.0455)**2+((c.z-ZC)/.0245)**2<1 and c.y<-.05)(f.calc_center_median())]
bmesh.ops.delete(bmf,geom=kill,context="FACES")
mf=bpy.data.meshes.new("face"); bmf.to_mesh(mf); fo=bpy.data.objects.new("face",mf); bpy.context.scene.collection.objects.link(fo)
sc=bpy.context.scene; sc.render.engine="BLENDER_WORKBENCH"; sc.render.resolution_x=900; sc.render.resolution_y=700
sh=sc.display.shading; sh.light="STUDIO"; sh.color_type="MATERIAL"; sh.single_color=(.78,.76,.74)
sc.world=bpy.data.worlds.new("w"); sc.world.color=(.93,.93,.95)
cam=bpy.data.cameras.new("c"); cam.type="ORTHO"; cam.ortho_scale=.13; co=bpy.data.objects.new("c",cam); sc.collection.objects.link(co); sc.camera=co
views={"front":((0,-.4,ZC),(1.5708,0,0)),"v45":((-.28,-.28,ZC),(1.5708,0,-.7854)),"side":((-.4,0,ZC),(1.5708,0,-1.5708)),"up":((0,-.3,ZC-.2),(1.1,0,0))}
for o_ in bpy.data.objects:
    if o_.name not in ('Perioral_Retopology','face','wire','c'): o_.hide_render=True
wo=bpy.data.objects.new('wire',mp); bpy.context.scene.collection.objects.link(wo)
md=wo.modifiers.new('w','WIREFRAME'); md.thickness=.00018; md.use_replace=True
wm=bpy.data.materials.new('wm'); wm.diffuse_color=(.05,.05,.1,1); gm=bpy.data.materials.new('gm'); gm.diffuse_color=(.8,.77,.74,1); mp.materials.append(gm); mp.materials.append(wm)
md.material_offset=1
for show_face in (False,True):
    fo.hide_render=not show_face
    for wire in (False,True):
        sh.show_object_outline=False
        for vn,(loc,rot) in views.items():
            co.location=loc; co.rotation_euler=rot
            wo.hide_render=not wire
            sc.render.filepath=f"{pre}_{'face' if show_face else 'only'}_{'wire' if wire else 'clay'}_{vn}.png"; bpy.ops.render.render(write_still=True)
print("PROTODONE")
