import sys, bpy, numpy as np
src=sys.argv[sys.argv.index("--")+1]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
b=bpy.data.objects["Suiyue_Body"]; Mw=b.matrix_world; R=Mw.to_3x3(); me=b.data
S=.131e-3
for sgn in (1,-1):
  for (px,py) in ((392,131),(236,316),(50,225)):
    r=[]
    for p in me.polygons:
        c=Mw@p.center
        if c.y>0: continue
        qx=300+sgn*c.x/S; qy=200-(c.z-1.488)/S
        if abs(qx-px)<7 and abs(qy-py)<7: r.append((round(c.x,4),round(c.z,4),round(c.y,4),round((R@p.normal).y,2),round(p.area*1e6,2),max(p.vertices)))
    print("PIX",sgn,(px,py),len(r),sorted(r,key=lambda t:t[2])[:4])
