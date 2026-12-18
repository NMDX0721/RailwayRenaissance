# R8-L1 step 7: same-camera / same-lighting model renders of A3 (frozen) vs L1 (experimental copy in memory). Workbench engine, flat material colours.
# usage: blender -b --factory-startup -P c41_render.py -- outdir
import sys, os, json, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_geom import *
import c1_visibility as VIS
import bpy
from mathutils import Vector as V3, Matrix

out = sys.argv[sys.argv.index('--') + 1]
shots = os.path.join(os.path.dirname(os.path.abspath(out)), 'shots')
os.makedirs(shots, exist_ok=True)
sc = S.Scene()
W = Weld(sc)
z = np.load(os.path.join(out, 'l1_displacement.npz'))
mc = VIS.camera(sc)
ob = sc.objs['Suiyue_Body']
me = ob.data
M3 = np.array(ob.matrix_world)[:3, :3]
Minv = np.linalg.inv(M3)
kb = me.shape_keys.key_blocks


def mat(name, col):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*col, 1)
    return m


mats = {'skin': mat('skin', (0.86, 0.62, 0.52)), 'cav': mat('cav', (0.55, 0.12, 0.15)), 'tongue': mat('tg', (0.8, 0.3, 0.4)), 'teeth': mat('te', (0.93, 0.92, 0.86)), 'gum': mat('gu', (0.78, 0.34, 0.36)),
        'other': mat('ot', (0.5, 0.5, 0.55))}
# hide everything but the head region
for o in bpy.data.objects:
    if o.type == 'MESH' and o.name not in ['Suiyue_Body', *C.ORAL_OBJS]:
        o.hide_render = True
        o.hide_viewport = True
me.materials.clear()
for k in ('skin', 'cav', 'tongue', 'other'):
    me.materials.append(mats[k])
idx = {'skin': 0, 'lip': 0, 'oldteeth': 0, 'cav': 1, 'tongue': 2}
head = set(sc.head.tolist())
for i, p in enumerate(me.polygons):
    p.material_index = idx.get(sc.cls[i], 0) if i in head else 3
for n, k in (('Suiyue_Teeth_Upper', 'teeth'), ('Suiyue_Teeth_Lower', 'teeth'), ('Suiyue_Gum_Upper', 'gum'), ('Suiyue_Gum_Lower', 'gum')):
    sc.objs[n].data.materials.clear()
    sc.objs[n].data.materials.append(mats[k])
# camera + engine
scn = bpy.context.scene
scn.render.engine = 'BLENDER_WORKBENCH'
scn.render.resolution_x, scn.render.resolution_y = 1280, 720
scn.display.shading.light = 'STUDIO'
scn.display.shading.color_type = 'MATERIAL'
scn.display.shading.show_cavity = False
scn.render.film_transparent = False
bpy.context.scene.world = bpy.data.worlds.new('w')
bpy.context.scene.world.color = (0.92, 0.92, 0.92)
cam_d = bpy.data.cameras.new('cam')
cam_d.sensor_fit = 'VERTICAL'
cam_d.angle_y = math.radians(VIS.FOV)
cam_d.clip_start, cam_d.clip_end = 0.05, 2.0
cam = bpy.data.objects.new('cam', cam_d)
scn.collection.objects.link(cam)
scn.camera = cam


def aim(yaw):
    y = math.radians(yaw)
    pos = mc + VIS.DIST * np.array([-math.sin(y), -math.cos(y), 0.0])
    cam.location = V3(pos)
    cam.rotation_euler = (V3(mc) - V3(pos)).to_track_quat('-Z', 'Y').to_euler()


def apply(d0, d1, sign):
    """sign=+1 apply the L1 patch, -1 remove it"""
    for w in range(len(W.V0)):
        a, b = d0[w] * sign, d1[w] * sign
        if not (np.abs(a).max() > 1e-9 or np.abs(b).max() > 1e-9):
            continue
        l0, l1 = Minv @ a, Minv @ b
        for v in W.groups[w]:
            kb['Basis'].data[v].co += V3(l0)
            me.vertices[v].co += V3(l0)
            for k in kb:
                if k.name == 'Basis':
                    continue
                k.data[v].co += V3(l0 + ((l1 - l0) if k.name == 'Mouth_A' else 0))


def setlevel(lv):
    for o in [ob] + [sc.objs[n] for n in C.ORAL_OBJS]:
        s = o.data.shape_keys
        if s and 'Mouth_A' in s.key_blocks:
            s.key_blocks['Mouth_A'].value = lv / 100.0
    bpy.context.view_layer.update()


VIEWS = [('A000_front', 0, 0), ('A000_q45', 0, 45), ('A025_front', 25, 0), ('A050_front', 50, 0), ('A100_front', 100, 0), ('A050_side', 50, 90)]
for variant, sgn in (('A3', 0), ('L1', 1)):
    if sgn:
        apply(z['d0'], z['d1'], +1)
    for nm, lv, yaw in VIEWS:
        setlevel(lv)
        aim(yaw)
        scn.render.filepath = os.path.join(shots, f'{variant}_{nm}.png')
        bpy.ops.render.render(write_still=True)
        print('RND', variant, nm, flush=True)
print('RND done')
