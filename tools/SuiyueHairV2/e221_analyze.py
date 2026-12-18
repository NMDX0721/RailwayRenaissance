import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
import json,math
body,hair,v21,cap=open_assets()
cam=json.load(open(OUT+"e221_cam.json")); T0=Vector(cam["T0"]); SCALE=cam["scale"]
B_sk=world_bvh(body); B_o=world_bvh(hair); B_v=world_bvh(v21); B_c=world_bvh(cap)
BOX={"L":((-0.115,-0.055),(-0.04,0.09),(1.545,1.585)),"R":((0.055,0.115),(-0.04,0.09),(1.545,1.585))}
def inbox(p,b): return all(b[i][0]<=p[i]<=b[i][1] for i in range(3))
R={"window_box_world_m":BOX,"note":"window fixed in world space; skin hit points inside box define the pixel set; not tuned"}
N=360
for side,yaw in cam["sides"].items():
    r=math.radians(yaw); p_=math.radians(10); d=Vector((math.sin(r)*math.cos(p_),-math.cos(r)*math.cos(p_),math.sin(p_)))
    q=(T0-(T0+d*.6)).normalized().to_track_quat('-Z','Y'); right=q@Vector((1,0,0)); up=q@Vector((0,1,0))
    cnt=dict(window=0,A=0,B=0,C=0,cap_front_in_window=0); gap_pts=[]; capd=[]
    for iy in range(N):
        for ix in range(N):
            u=(ix+.5)/N-.5; v=.5-(iy+.5)/N
            o=T0+d*.6+right*(u*SCALE)+up*(v*SCALE)*1.0
            hs=B_sk[0].ray_cast(o,-d,2.0)
            if hs[0] is None or not inbox(hs[0],BOX[side]): continue
            cnt["window"]+=1; ds=hs[3]
            def front(bv):
                h=bv[0].ray_cast(o,-d,2.0); return h[0] is not None and h[3]<ds-1e-5
            fo,fv,fc=front(B_o),front(B_v),front(B_c)
            if not fo: cnt["A"]+=1
            if not fv: cnt["B"]+=1
            if not(fv or fc): cnt["C"]+=1; gap_pts.append(hs[0].copy())
            if fc: cnt["cap_front_in_window"]+=1
    R[side]=cnt
    # cap relation
    if gap_pts:
        P=np.array([g[:] for g in gap_pts]); cen=Vector(P.mean(0)); R[side]["gap_centroid_world"]=[round(x,4) for x in cen]
        R[side]["gap_z_range"]=[round(float(P[:,2].min()),4),round(float(P[:,2].max()),4)]
        R[side]["gap_elev_deg_from_headcentre"]=[round(math.degrees(math.atan2(P[:,2].min()-1.60,0.09)),1),round(math.degrees(math.atan2(P[:,2].max()-1.60,0.09)),1)]
        dm=[]
        for g in gap_pts[::25]:
            c=B_c[0].find_nearest(g); dm.append(c[3])
        R[side]["gap_to_nearest_cap_mm"]=[round(min(dm)*1000,1),round(float(np.median(dm))*1000,1)]
    cz=np.array([(cap.matrix_world@v.co).z for v in cap.data.vertices]); R["cap_z_min_max"]=[round(float(cz.min()),4),round(float(cz.max()),4)]
    # sections: 3 planes containing view direction (horizontal) and Z, at 3 screen-horizontal offsets across the gap
    dh=Vector((d.x,d.y,0)).normalized(); nrm=dh.cross(Vector((0,0,1))).normalized()
    ctr=cen if gap_pts else T0; SEC={}
    for k,off in enumerate((-0.025,0.0,0.025)):
        P0=ctr+nrm*off; SEC[k]=dict(off=off,lines={})
        for name,o in (("skin",body),("outer hair V2.1",v21),("cap",cap)):
            dg=bpy.context.evaluated_depsgraph_get(); m=o.evaluated_get(dg).to_mesh(); m.transform(o.matrix_world)
            b=bmesh.new(); b.from_mesh(m); res=bmesh.ops.bisect_plane(b,geom=b.verts[:]+b.edges[:]+b.faces[:],plane_co=P0,plane_no=nrm,clear_inner=False,clear_outer=False)
            SEC[k]["lines"][name]=[[((e.verts[0].co-P0).dot(dh),e.verts[0].co.z,(e.verts[1].co-P0).dot(dh),e.verts[1].co.z)] for e in res["geom_cut"] if isinstance(e,bmesh.types.BMEdge)]
            b.free()
    json.dump(SEC,open(OUT+f"e221_sec_{side}.json","w"))
json.dump(R,open(OUT+"e221_quant.json","w"),indent=1); print("QUANT",json.dumps(R))
# skin penetration inside window by cap and by hair
sk=B_sk[0]; pen={}
for n,o in (("cap",cap),("V21",v21)):
    c=0;tot=0
    for v in o.data.vertices:
        p=o.matrix_world@v.co
        if any(inbox(p,BOX[s]) for s in BOX):
            tot+=1; loc,nn,i,dd=sk.find_nearest(p,0.02)
            if loc and (p-loc).dot(nn)<-0.0003: c+=1
    pen[n]=dict(verts_in_window=tot,below_skin=c)
print("PEN",json.dumps(pen)); R["penetration_in_window"]=pen; json.dump(R,open(OUT+"e221_quant.json","w"),indent=1)
