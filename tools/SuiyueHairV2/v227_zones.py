import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np, json
from common import *
from mathutils.kdtree import KDTree
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
body,hair=load(); bpy.data.objects.remove(hair,do_unlink=True)
me=body.data; n=len(me.vertices); Bw=np.array(body.matrix_world)
a=np.empty(n*3,np.float32); me.vertices.foreach_get("co",a); W=(a.reshape(n,3)@Bw[:3,:3].T)+Bw[:3,3]
m=np.load(OUT_+"v227_m_Blink.npy")
col=np.tile(np.array([.82,.82,.84,1.0]),(n,1)); R={}
COL={"helix":(.95,.55,.1),"inner":(.2,.4,.9),"lobe":(.2,.7,.3),"root":(.95,.85,.1),"above":(.9,.15,.15)}
for side,sg in (("x<0 (char right)",-1),("x>0 (char left)",1)):
    box=np.where((np.abs(W[:,0])>0.06)&(W[:,0]*sg>0)&(W[:,1]>-0.03)&(W[:,1]<0.09)&(W[:,2]>1.44)&(W[:,2]<1.64))[0]
    y=W[box,1];z=W[box,2];ax=np.abs(W[box,0]); keep=np.ones(len(box),bool)
    for _ in range(5):
        A=np.c_[np.ones(len(box)),y,z,y*y,y*z,z*z]; c=np.linalg.lstsq(A[keep],ax[keep],rcond=None)[0]; r=ax-A@c; keep=r<0.002
    rel=r*1000
    # ear = relief>1.5mm vertices inside ear window, largest blob via kd flood
    win=(ax>0.078)&(y>0)&(y<0.06)&(z>1.47)&(z<1.56)&(rel>1.5)
    E=box[win]; cy=W[E,1].mean(); cz=W[E,2].mean(); zmin=W[E,2].min(); zmax=W[E,2].max(); h=zmax-zmin
    # ear outline = ellipse around rim-relief verts (concha is depressed, so relief alone misses it)
    ry=(W[E,1].max()-W[E,1].min())/2*1.05; rz=(zmax-zmin)/2*1.05; cy=(W[E,1].max()+W[E,1].min())/2; cz=(zmax+zmin)/2
    nd=np.sqrt(((W[box,1]-cy)/ry)**2+((W[box,2]-cz)/rz)**2)
    zone={}
    for j,i in enumerate(box):
        if W[i,0]*sg<0 or abs(W[i,0])<0.07: continue
        if nd[j]<=1.0:
            zl=(W[i,2]-zmin)/(zmax-zmin)
            if zl<0.28: zone[i]="lobe"
            elif rel[j]>1.5 and nd[j]>0.6: zone[i]="helix"
            else: zone[i]="inner"
        elif nd[j]<=1.0+0.007/min(ry,rz): zone[i]="root"
        elif W[i,2]>zmax-0.004 and W[i,2]<zmax+0.03 and abs(W[i,1]-cy)<0.04 and nd[j]>1.0: zone[i]="above"
    cnt={}
    for i,zn in zone.items(): col[i,:3]=COL[zn]; cnt[zn]=cnt.get(zn,0)+1
    R[side]=dict(ear_height_mm=round(float(h)*1000,1),counts=cnt,blink_affected_in_any_zone=int(sum(1 for i in zone if m[i]>0.05)))
    print("Z",side,json.dumps(R[side]))
json.dump(R,open(OUT_+"v227_ear_zones.json","w"),indent=1)
ca=me.color_attributes.new("z","FLOAT_COLOR","POINT"); ca.data.foreach_set("color",col.ravel().tolist()); me.color_attributes.active_color=ca
sc=bpy.context.scene; cam=setup_render(800,800); sc.display.shading.color_type="VERTEX"
for s,yaw,x in (("L",-90,-0.088),("R",90,0.088)): shoot(cam,Vector((x,0.03,1.55)),0.12,yaw,0,OUT_+f"V227_zones_{s}.png"); shoot(cam,Vector((x,0.03,1.55)),0.12,yaw,40,OUT_+f"V227_zones_{s}_top.png")
