"""E0.4-B1: what produces the big dark wedges / vertical creases at 100%? Read-only analysis on the step2 blend."""
import json,numpy as np,bpy
from collections import Counter
RES={}
for LAB,PATH in (("baseline_E02B","D:/Unity Project/RailwayRenaissance/Library/HairV2/E02B/Suiyue_E02B.blend"),("step1","D:/Unity Project/RailwayRenaissance/Library/HairV2/E04B/Suiyue_E04B1_step1.blend"),("step2","D:/Unity Project/RailwayRenaissance/Library/HairV2/E04B/Suiyue_E04B1_step2.blend")):
  bpy.ops.wm.open_mainfile(filepath=PATH)
  ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks
  Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
  def arr(k):
      a=np.empty(n*3,np.float32); KB[k].data.foreach_get("co",a); return a.reshape(n,3).copy()
  B=arr("Basis"); W=B@Mw.T+T; D=(arr("Blink")-B)@Mw.T*1000
  cx=np.clip(np.abs(W[:,0]),0.015,0.075); cy=np.clip(W[:,1],-0.085,-0.035); cz=np.clip(W[:,2],1.545,1.64)
  dbox=np.sqrt((np.abs(W[:,0])-cx)**2+(W[:,1]-cy)**2+(W[:,2]-cz)**2)*1000
  me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
  tp=np.empty(len(me.loop_triangles),np.int32); me.loop_triangles.foreach_get("polygon_index",tp)
  pm=np.empty(len(me.polygons),np.int32); me.polygons.foreach_get("material_index",pm); tm=pm[tp]
  CL=json.load(open("D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e04b1/classification.json"))
  cmap={}
  for g in CL:
      for m in g["members"]: cmap[m["v"]]=g["cls"]
  P0=W*1000; P1=P0+D
  def area(P): return np.linalg.norm(np.cross(P[tri[:,1]]-P[tri[:,0]],P[tri[:,2]]-P[tri[:,0]]),axis=1)/2
  A0=area(P0); A1=area(P1)
  reg=(dbox[tri]<=14).any(1)&(tm==0)&(A0>1e-6)
  shear=np.max([np.linalg.norm(D[tri[:,a]]-D[tri[:,b]],axis=1) for a,b in ((0,1),(1,2),(2,0))],axis=0)
  rat=A1/np.maximum(A0,1e-9)
  big=np.where(reg&((rat>8)|(shear>6)))[0]
  print("region faces",int(reg.sum()),"faces with area x>8 or vertex-delta shear>6mm:",len(big))
  touch=np.array([any(int(v) in cmap for v in tri[f]) for f in big]); cls_=[ ",".join(sorted({cmap[int(v)] for v in tri[f] if int(v) in cmap})) for f in big]
  print("of those: touching a coincident-group vertex:",int(touch.sum()),Counter(cls_))
  # edge-level: shear edges (>6mm delta jump along an edge) classified by whether the endpoints are coincident-group members or interior of one piece
  E=np.unique(np.sort(np.vstack([tri[:,[0,1]],tri[:,[1,2]],tri[:,[2,0]]]),1),axis=0)
  ok=(dbox[E[:,0]]<=14)|(dbox[E[:,1]]<=14)
  j=np.linalg.norm(D[E[:,0]]-D[E[:,1]],axis=1)
  sh=np.where(ok&(j>6))[0]
  inG=np.array([(int(a) in cmap) or (int(b) in cmap) for a,b in E[sh]])
  print("edges with delta jump >6mm near the eye:",len(sh),"| touching a coincident-group vertex:",int(inG.sum()),"| purely inside a piece:",int((~inG).sum()))
  big_e=np.where(ok&(j>6))[0]
  mid=(W[E[big_e,0]]+W[E[big_e,1]])/2*1000
  print("shear-edge midpoints x/y/z mm percentiles:",[np.round(np.percentile(mid[:,i],[5,50,95]),1).tolist() for i in range(3)])
  mov=np.array([min(np.linalg.norm(D[a]),np.linalg.norm(D[b])) for a,b in E[big_e]])
  print("shear edges whose lesser end is static (<0.1mm) i.e. static-to-moving mask edge:",int((mov<0.1).sum()),"of",len(big_e))
  RES[LAB]=dict(region_faces=int(reg.sum()),faces_big=int(len(big)),faces_touching_group=int(touch.sum()),shear_edges=int(len(sh)),shear_edges_touching_group=int(inG.sum()),shear_edges_inside_piece=int((~inG).sum()),
    shear_edges_static_to_moving=int((mov<0.1).sum()),threshold_mm=6)

json.dump(RES,open("D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e04b1/wedge_source.json","w"),indent=1)
print("RES",RES)
