"""灌木套件快速预览（Blender Workbench，仅看形体与层次，颜色是示意）：把 build_wufeng_shrub.py 的五种形态排成一排渲染成 PNG。
用法：SHRUB_PREVIEW=输出.png blender --background --python tools/world_assets/preview_wufeng_shrub.py
环境变量 SHRUB_LOD=0|1|2 选细节级，SHRUB_VIEW=front|top|low 选机位。"""
import math
import os
import runpy
import sys
from pathlib import Path

import bpy
from mathutils import Vector

src = Path(__file__).with_name("build_wufeng_shrub.py").read_text(encoding="utf-8").replace("\nmain()\n", "\n")
ns = {"__file__": str(Path(__file__).with_name("build_wufeng_shrub.py")), "__name__": "shrub"}
exec(compile(src, "build_wufeng_shrub.py", "exec"), ns)

bpy.ops.wm.read_factory_settings(use_empty=True)
lod = int(os.environ.get("SHRUB_LOD", "0"))
view = os.environ.get("SHRUB_VIEW", "front")
order = [("c", 0), ("c", 1), ("o", 0), ("o", 1), ("d", 0), ("d", 1), ("g", 0), ("g", 1), ("f", 0), ("f", 1)]
row = int(os.environ.get("SHRUB_ROW", "-1"))
if row >= 0:
    order = [order[i] for i in range(len(order)) if i // 5 == row]
seeds = {(k, v): s for k, v, s in ns["VARIANTS"]}
for i, (k, v) in enumerate(order):
    sh = ns["Shrub"](ns["spec_for"](k, v), seeds[(k, v)])
    ob = sh.build(lod).object(f"p{k}{v}")
    ob.location = Vector(((i % 5) * 2.2 - 4.4, 0 if row >= 0 else (i // 5) * 2.2 - 1.0, 0))
    print(k, v, len(sh.sites), "leaves", len(sh.flowers), "flowers", sum(len(p.vertices) - 2 for p in ob.data.polygons), "tris", "h=%.2f" % sh.top)
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sc.render.resolution_x, sc.render.resolution_y = 2400, 900
sh_ = sc.display.shading
sh_.light = "STUDIO"
sh_.color_type = "VERTEX"
sh_.show_cavity = False
sc.world = bpy.data.worlds.new("w")
sc.world.color = (0.55, 0.7, 0.85)
floor = bpy.data.objects.new("floor", bpy.data.meshes.new("floor"))
floor.data.from_pydata([(-9, -6, 0), (9, -6, 0), (9, 6, 0), (-9, 6, 0)], [], [(0, 1, 2, 3)])
floor.data.update()
cl = floor.data.color_attributes.new(name="Preview", type="FLOAT_COLOR", domain="CORNER")
for d in cl.data:
    d.color = (0.38, 0.30, 0.20, 1)
sc.collection.objects.link(floor)
cam = bpy.data.cameras.new("cam")
cam.lens = 30
co = bpy.data.objects.new("cam", cam)
sc.collection.objects.link(co)
sc.camera = co
if view == "top":
    co.location = Vector((0, 0.3, 16)); co.rotation_euler = (0, 0, 0)
elif view == "low":
    co.location = Vector((0, -12.0, 0.45)); co.rotation_euler = (math.radians(89), 0, 0)
else:
    co.location = Vector((0, -9.0, 1.1)); co.rotation_euler = (math.radians(86), 0, 0)
sc.render.filepath = os.environ["SHRUB_PREVIEW"]
bpy.ops.render.render(write_still=True)
print("PREVIEW_OK")
