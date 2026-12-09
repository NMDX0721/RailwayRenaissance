import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
import json,math
from mathutils.kdtree import KDTree
bpy.ops.wm.open_mainfile(filepath=OUT+"HairV2_V222.blend")
g=bpy.data.objects; body,hair,v21,capold=g["Suiyue_Body"],g["Suiyue_Hair"],g["Hair_V21"],g["HairCap_V22"]
variants={"V21 only":None,"V2.2 old cap":capold,"V2.2.2 t=2.8mm":g["HairCap_V222_t28"],"V2.2.2 t=6mm":g["HairCap_V222_t60"]}
cam=json.load(open(OUT+"e221_cam.json")); T0=Vector(cam["T0"]); SCALE=cam["scale"]
BOX={"L":((-0.115,-0.055),(-0.04,0.09),(1.545,1.585)),"R":((0.055,0.115),(-0.04,0.09),(1.545,1.585))}
def inbox(p,b): return all(b[i][0]<=p[i]<=b[i][1] for i in range(3))
sk_t,sk_b=world_bvh(body); hv_t,hv_b=world_bvh(v21)
from earlib import get_ear
ear=get_ear(body)
ekd=KDTree(len(ear)); [ekd.insert(p,i) for i,p in enumerate(ear)]; ekd.balance()
EARM=0.007
N=360; R={"fixed_window_box":BOX,"ear_margin_mm":EARM*1000,"rows":{}}
rays={}
for side,yaw in cam["sides"].items():
    r=math.radians(yaw); p_=math.radians(10); d=Vector((math.sin(r)*math.cos(p_),-math.cos(r)*math.cos(p_),math.sin(p_)))
    q=(-d).to_track_quat('-Z','Y'); right=q@Vector((1,0,0)); up=q@Vector((0,1,0)); L=[]
    for iy in range(N):
        for ix in range(N):
            u=(ix+.5)/N-.5; v=.5-(iy+.5)/N; o=T0+d*.6+right*(u*SCALE)+up*(v*SCALE); hs=sk_t.ray_cast(o,-d,2.0)
            if hs[0] is None or not inbox(hs[0],BOX[side]): continue
            L.append((o,hs[3],hs[0].copy(),ekd.find(hs[0])[2]>EARM))
    rays[side]=(d,L)
for name,cap in variants.items():
    ct=world_bvh(cap)[0] if cap else None; row={}
    for side,(d,L) in rays.items():
        w=len(L); ex=0; an_w=0; an_ex=0; capfront=0
        for o,ds,hp,anom in L:
            h=hv_t.ray_cast(o,-d,2.0); fv=h[0] is not None and h[3]<ds-1e-5
            fc=False
            if ct is not None:
                hc=ct.ray_cast(o,-d,2.0); fc=hc[0] is not None and hc[3]<ds-1e-5
            if fc: capfront+=1
            vis=not(fv or fc)
            if vis: ex+=1
            if anom:
                an_w+=1
                if vis: an_ex+=1
        row[side]=dict(window=w,exposed=ex,exposed_pct=round(100*ex/w,1),anomaly_mask_px=an_w,anomaly_exposed=an_ex,anomaly_pct=round(100*an_ex/max(an_w,1),1),cap_in_front=capfront)
    # geometry safety
    if cap:
        cd=cap.data; cw=[cap.matrix_world@v.co for v in cd.vertices]
        pen=0;cop=0;near_ear=0;face=0;prot=0
        for p in cw:
            loc,n,i,dd=sk_t.find_nearest(p,0.02)
            if loc:
                s=(p-loc).dot(n)
                if s<-0.0001: pen+=1
            hl,hn,hi,hd=hv_t.find_nearest(p,0.02)
            if hl and hd<0.0003: cop+=1
            if ekd.find(p)[2]<0.006: near_ear+=1
            if p.y<-0.065 and p.z<1.66: face+=1
        # cap vs outer hair intersections
        b=bmesh.new(); b.from_mesh(cd); b.transform(cap.matrix_world); bmesh.ops.triangulate(b,faces=b.faces[:]); ctree=BVHTree.FromBMesh(b); ov=len(ctree.overlap(hv_t)); b.free()
        row["geom"]=dict(verts=len(cd.vertices),tris=sum(len(pl.vertices)-2 for pl in cd.polygons),skin_penetrating_verts=pen,near_coplanar_hair_lt0p3mm=cop,verts_within_6mm_of_ear=near_ear,verts_in_face_zone=face,cap_vs_outer_hair_intersecting_pairs=ov,max_gap_to_skin_mm=None)
    R["rows"][name]=row; print("ROW",name,json.dumps({k:(v if k!="geom" else v) for k,v in row.items()}))
json.dump(R,open(OUT+"v222_stats.json","w"),indent=1)
