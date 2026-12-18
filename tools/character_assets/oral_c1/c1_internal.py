# Internal diagnostic cameras (Workbench, flat object colours = diagnostic colours, not game materials).
# Real surfaces are shown with their class colour; where a view needs the model opened, the opened half is removed with an
# un-capped bisect and the cut outline is drawn as a bright ORANGE-RED tube labelled "diagnostic cut edge".
# usage: blender -b --factory-startup -P c1_internal.py -- outdir
import sys, os, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P
import bpy, bmesh
from mathutils import Vector

out = os.path.abspath(sys.argv[sys.argv.index('--') + 1])
os.makedirs(out, exist_ok=True)
sc = S.Scene()
COL = {'skin': (.82, .66, .58), 'cav': (.55, .10, .12), 'tongue': (.90, .45, .60), 'teeth_u': (.96, .95, .90), 'teeth_l': (.80, .79, .74),
       'gum_u': (.95, .52, .30), 'gum_l': (.78, .62, .12), 'p_vest': (.16, .44, .86), 'p_palate': (.10, .60, .35), 'p_soft': (.46, .78, .20),
       'p_tongue': (.52, .26, .85), 'p_floor': (.05, .66, .70), 'p_oroph': (.20, .20, .55), 'cut': (1.0, .18, 0.0)}
mm = 0.001
Z0 = C.Z0
# name: (camera mm [x, y, z-Z0], target mm, lens mm, cut (axis, value mm, keep sign) or None, hide classes)
VIEWS = {
    '1_vestibule_left': ((18.9, -63.5, 0.2), (21.0, -50, -0.5), 11, None, []),
    '2_posterior_outer_teeth_right': ((-20.6, -57.0, 0.0), (-19.0, -49, 0.0), 10, None, []),
    '3_hard_palate_from_below': ((0.0, -68, -5.0), (0.0, -56, 11.0), 15, None, ['teeth_l', 'gum_l', 'tongue', 'p_tongue']),
    '4_tongue_space_from_front': ((0.0, -72.5, 2.0), (0.0, -50, -2.0), 17, None, []),
    '5_mouth_floor_from_above': ((0.0, -66, 7.0), (0.0, -56, -10.0), 15, None, ['teeth_u', 'gum_u', 'tongue', 'p_tongue']),
    '6_posterior_interface': ((0.0, -62, 1.0), (0.0, -36, -1.0), 18, None, ['tongue', 'p_tongue']),
    '7_cutaway_sagittal': ((-170.0, -57, 2.0), (0.0, -57, 0.0), 110, ('x', 0.35, 1), []),
    '8_cutaway_coronal_molar': ((0.0, -230, 0.0), (0.0, -59, 0.0), 130, ('y', -59.26, 1), []),
}


def mkobj(name, V, T, cls, cut):
    used, inv = np.unique(T, return_inverse=True)
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in V[used]], [], inv.reshape(-1, 3).tolist())
    me.update()
    edges = []
    if cut:
        ax, val, keep = cut
        ai = 'xyz'.index(ax)
        no = [0, 0, 0]
        no[ai] = 1
        co = [0, 0, 0]
        co[ai] = val * mm
        bm = bmesh.new()
        bm.from_mesh(me)
        r = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_inner=keep > 0, clear_outer=keep < 0)
        edges = [(e.verts[0].co.copy(), e.verts[1].co.copy()) for e in r['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
        bm.to_mesh(me)
        bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.color = (*COL[cls], 1)
    return ob, edges


def tubes(edges, r):
    cu = bpy.data.curves.new('cut', 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = r
    cu.bevel_resolution = 1
    for a, b in edges:
        s = cu.splines.new('POLY')
        s.points.add(1)
        s.points[0].co = (*a, 1)
        s.points[1].co = (*b, 1)
    ob = bpy.data.objects.new('cut_edges', cu)
    bpy.context.scene.collection.objects.link(ob)
    ob.color = (*COL['cut'], 1)
    return ob


frozen = [o for o in bpy.data.objects]
for o in frozen:
    o.hide_render = True
scene = bpy.context.scene
scene.render.engine = 'BLENDER_WORKBENCH'
sh = scene.display.shading
sh.light = 'STUDIO'
sh.color_type = 'OBJECT'
sh.show_cavity = True
sh.show_backface_culling = False
scene.display_settings.display_device = 'sRGB'
scene.view_settings.view_transform = 'Standard'
scene.render.resolution_x, scene.render.resolution_y = 1600, 1200
scene.world = bpy.data.worlds.new('w')
scene.world.color = (.93, .93, .95)
sh.background_type = 'WORLD'
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
scene.collection.objects.link(cam)
scene.camera = cam
cam.data.clip_start = 0.001

for state in ('Baseline', 'Vestibule', 'Full'):
    for lv in (0, 100):
        surf = P.state_surfaces(sc, lv, state)
        for vn, (cp, tg, lens, cut, hide) in VIEWS.items():
            if os.environ.get('C1_VIEWS') and vn[0] not in os.environ['C1_VIEWS']:
                continue
            if lv == 0 and not vn.startswith(('7', '8')):
                continue
            made, ed = [], []
            for k, (V, T) in surf.items():
                if k in hide:
                    continue
                ob, e = mkobj(k, V, T, k, cut)
                made.append(ob)
                ed += e
            if ed:
                made.append(tubes(ed, 0.00009))
            cpos = Vector((cp[0] * mm, cp[1] * mm, Z0 + cp[2] * mm))
            tpos = Vector((tg[0] * mm, tg[1] * mm, Z0 + tg[2] * mm))
            cam.location = cpos
            cam.rotation_euler = (tpos - cpos).to_track_quat('-Z', 'Y').to_euler()
            cam.data.lens = lens
            scene.render.filepath = os.path.join(out, f'{state}_{vn}_A{lv:03d}.png')
            bpy.ops.render.render(write_still=True)
            for ob in made:
                bpy.data.objects.remove(ob)
        print('INT', state, lv, flush=True)
