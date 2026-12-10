"""E0.4-B3: per-vertex piece id / eye-material flag / sheet flag (Blender vertex order) for the Unity diagnostics."""
import numpy as np
src=open("D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/v241_section.py").read().split("R=(W[:,0]>0.003)")[0]
exec(src)
uv=np.zeros((n,2),np.float32); lv=np.empty(len(me.loops),np.int32); me.loops.foreach_get('vertex_index',lv); u_=np.empty(len(me.loops)*2,np.float32); me.uv_layers[0].data.foreach_get('uv',u_); uv[lv]=u_.reshape(-1,2)
sheet=np.zeros(n,np.uint8); sid=[i for i in set(isl.tolist()) if (isl==i).sum()==360 and W[isl==i,0].mean()>0][0]; sheet[isl==sid]=1
np.savez("D:/Unity Project/RailwayRenaissance/Library/HairV2/E04D/labels.npz",isl=isl.astype(np.int32),s1=s1.astype(np.uint8),sheet=sheet,uv=uv,tm=tm,tri=tri)
isl.astype("<i4").tofile(D0+"/../E04D/isl.bin"); s1.astype("u1").tofile(D0+"/../E04D/s1.bin"); sheet.tofile(D0+"/../E04D/sheet.bin")
print("LABELS sheet id",sid,"count",int(sheet.sum()),"slot1 verts",int(s1.sum()))
