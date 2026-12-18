import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
import json,math
body,hair,v21,cap=open_assets()
cam=json.load(open(OUT+"e221_cam.json")); T0=Vector(cam["T0"]); SCALE=cam["scale"]
BOX={"L":((-0.115,-0.055),(-0.04,0.09),(1.545,1.585)),"R":((0.055,0.115),(-0.04,0.09),(1.545,1.585))}
def inbox(p,b): return all(b[i][0]<=p[i]<=b[i][1] for i in range(3))
sk=world_bvh(body)[0]; res={}
import mathutils
MW0=v21.matrix_world.copy()
def setdz(dz): v21.matrix_world=mathutils.Matrix.Translation((0,0,-dz))@MW0; bpy.context.view_layer.update()
N=200
for dz in (0,0.005,0.010,0.015,0.020):
    setdz(dz)
    bv=world_bvh(v21)[0]; row={}
    for side,yaw in cam["sides"].items():
        r=math.radians(yaw); p_=math.radians(10); d=Vector((math.sin(r)*math.cos(p_),-math.cos(r)*math.cos(p_),math.sin(p_)))
        q=(-d).to_track_quat('-Z','Y'); right=q@Vector((1,0,0)); up=q@Vector((0,1,0)); w=0;ex=0
        for iy in range(N):
            for ix in range(N):
                u=(ix+.5)/N-.5; v=.5-(iy+.5)/N; o=T0+d*.6+right*(u*SCALE)+up*(v*SCALE)
                hs=sk.ray_cast(o,-d,2.0)
                if hs[0] is None or not inbox(hs[0],BOX[side]): continue
                w+=1; h=bv.ray_cast(o,-d,2.0)
                if not(h[0] is not None and h[3]<hs[3]-1e-5): ex+=1
        row[side]=dict(window=w,exposed=ex,pct=round(100*ex/max(w,1),1))
    # eye/forehead occlusion: skin pixels from the front within face box (x +-0.05, z 1.58..1.66, y<-0.07) that become hidden
    cnt=0;hid=0
    for iy in range(120):
        for ix in range(120):
            o=Vector((-0.05+0.1*ix/119,-0.4,1.575+0.09*iy/119)); hs=sk.ray_cast(o,Vector((0,1,0)),1.0)
            if hs[0] is None or hs[0].y>-0.06: continue
            cnt+=1; h=bv.ray_cast(o,Vector((0,1,0)),1.0)
            if h[0] is not None and h[3]<hs[3]-1e-5: hid+=1
    row["front_face_box_hidden_by_hair_pct"]=round(100*hid/max(cnt,1),1)
    # lowest hair z / bow z
    zs=[(v21.matrix_world@v.co).z for v in v21.data.vertices]; row["hair_min_z"]=round(min(zs),3); row["bbox_z_check"]=round(max(zs),3)
    res[f"down_{int(dz*1000)}mm"]=row; print("ROW",dz,json.dumps(row))
json.dump(res,open(OUT+"e221_shift.json","w"),indent=1)
# renders: fc and l45 at 0/10/20
setdz(0)
for o in bpy.data.objects:
    if o.type=="MESH" and o not in (body,hair,v21,cap): o.hide_render=True
hair.hide_render=True; cap.hide_render=True
def paint(o,c):
    m=bpy.data.materials.new("p_"+o.name); m.diffuse_color=c; o.data.materials.clear(); o.data.materials.append(m)
paint(body,(.85,.68,.6,1)); paint(v21,(.30,.21,.36,1))
sc=bpy.context.scene; cm=setup_render(800,800); sc.display.shading.color_type="MATERIAL"
for dz in (0,0.010,0.020):
    setdz(dz)
    for vn,(y,p) in {"fc":(0,8),"L":(-80,10)}.items(): shoot(cm,Vector((0,0.017,1.60)),0.30 if vn=="fc" else 0.2,y,p,OUT+f"E221_shift_{int(dz*1000)}_{vn}.png")
