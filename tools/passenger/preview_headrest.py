"""Quick Blender preview of the seat pair's headrests (front and rear views). Run after build_seat_pair.py:
blender --background tools/passenger/SeatPair.blend --python tools/passenger/preview_headrest.py"""
import bpy
from mathutils import Vector
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'
sc.display.shading.color_type = 'TEXTURE'
tex = bpy.data.images.load(str(ROOT / 'Assets/Art/Materials/Detail/ads/headcloth.png'))
m = bpy.data.materials.get('Head_Print')
m.use_nodes = True
nt = m.node_tree
im = nt.nodes.new('ShaderNodeTexImage'); im.image = tex
nt.links.new(im.outputs['Color'], nt.nodes['Principled BSDF'].inputs['Base Color'])
sc.render.resolution_x, sc.render.resolution_y = 1400, 800
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
bpy.context.collection.objects.link(cam)
sc.camera = cam
sc.world = bpy.data.worlds.new('w'); sc.world.color = (.5, .5, .55)
# Blender frame = (x, -z, y) of Unity authoring frame; seats around x .6-1.075, headrest y 1.17, z .24 (blender y -.24)
for name, loc in (('front', (.84, .55, 1.55)), ('rear', (.84, -1.05, 1.6)), ('side', (1.9, -.24, 1.25))):
    cam.location = loc
    cam.rotation_euler = (Vector((.84, -.24, 1.15)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = 40
    sc.render.filepath = str(ROOT / ('tools/passenger/preview_head_' + name + '.png'))
    bpy.ops.render.render(write_still=True)
