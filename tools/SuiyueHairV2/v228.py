import sys,os; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np, json, math, bpy, bmesh
from mathutils import Vector
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
FBX=os.environ["FBXP"]; TAG=os.environ["TAG"]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=FBX,use_anim=False)
body=bpy.data.objects["Suiyue_Body"]; me=body.data; n=len(me.vertices); Bw=np.array(body.matrix_world)
KB=me.shape_keys.key_blocks
def arr(kb):
    a=np.empty(n*3,np.float32); kb.data.foreach_get("co",a); return (a.reshape(n,3)@Bw[:3,:3].T)+Bw[:3,3]
W=arr(KB[0]); D={k:arr(KB[k])-W for k in ("Blink","Blink_L","Blink_R")}
M={k:np.linalg.norm(v,axis=1)*1000 for k,v in D.items()}
R={"fbx":FBX,"verts":n}
# islands
bm=bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
isl=-np.ones(n,int); ni=0
for v in bm.verts:
    if isl[v.index]>=0: continue
    st=[v]; isl[v.index]=ni
    while st:
        x=st.pop()
        for e in x.link_edges:
            o=e.other_vert(x)
            if isl[o.index]<0: isl[o.index]=ni; st.append(o)
    ni+=1
# slot per vertex (first face)
slot=np.zeros(n,int)
for f in bm.faces:
    for v in f.verts: slot[v.index]=f.material_index
# 4. Blink vs L+R
diff=np.linalg.norm(D["Blink"]-D["Blink_L"]-D["Blink_R"],axis=1)*1000
aff=M["Blink"]>0.05
R["blink_vs_LplusR"]=dict(verts_blink_gt0p05=int(aff.sum()),max_err_mm=round(float(diff.max()),4),err_gt0p01mm=int((diff>0.01).sum()),err_gt0p1mm=int((diff>0.1).sum()),
    overlap_L_and_R_verts=int(((M["Blink_L"]>0.05)&(M["Blink_R"]>0.05)).sum()),L_only=int(((M["Blink_L"]>0.05)&(M["Blink_R"]<=0.05)).sum()),R_only=int(((M["Blink_R"]>0.05)&(M["Blink_L"]<=0.05)).sum()))
# 1. mouth
mouth=np.where((W[:,1]<-0.04)&(W[:,2]<1.52)&(W[:,2]>1.40)&(np.abs(W[:,0])<0.05))[0]
mm=mouth[M["Blink"][mouth]>0.05]
def stat(idx,key): 
    m=M[key][idx]; return dict(verts=len(idx),mean_mm=round(float(m.mean()),3),p99_mm=round(float(np.percentile(m,99)),3),max_mm=round(float(m.max()),3),mean_vec_mm=[round(float(c)*1000,3) for c in D[key][idx].mean(0)]) if len(idx) else dict(verts=0)
R["mouth"]={"region_verts":int(len(mouth)),"affected_by_blink":stat(mm,"Blink"),"by_island":{},"slots":{str(s):int((slot[mm]==s).sum()) for s in np.unique(slot[mm])} if len(mm) else {},"index_ge_220956":int((mm>=220956).sum())}
for il in np.unique(isl[mm]) if len(mm) else []:
    idx=mm[isl[mm]==il]; R["mouth"]["by_island"][str(int(il))]=dict(island_size=int((isl==il).sum()),**stat(idx,"Blink"))
for k in ("Blink_L","Blink_R"): R["mouth"][k]=stat(mouth[M[k][mouth]>0.05],k)
# cosine of mouth delta vs other keys
cos={}
if len(mm):
    v0=D["Blink"][mm].ravel()
    for kn in [k.name for k in KB][1:]:
        if kn.startswith("Blink"): continue
        d=arr(KB[kn])-W; v1=d[mm].ravel()
        if np.linalg.norm(v1)>1e-7: cos[kn]=round(float(v0@v1/np.linalg.norm(v0)/np.linalg.norm(v1)),3)
R["mouth"]["cos_vs_other_keys"]=cos
# ratio blink lip delta to lid delta (is it a fixed fraction?)
# 2/3. edges & faces stretch at w100
P0=W; P1=W+D["Blink"]
spike=set(); edge_rows=[]
for e in bm.edges:
    a,b=e.verts[0].index,e.verts[1].index; L0=np.linalg.norm(P0[a]-P0[b])*1000+1e-6
    dd=np.linalg.norm(D["Blink"][a]-D["Blink"][b])*1000; g=dd/L0
    if g>2.5 and max(M["Blink"][a],M["Blink"][b])>3: spike.add(a); spike.add(b); edge_rows.append((a,b,g,L0,dd))
R["spike_edges"]=len(edge_rows); R["spike_verts"]=len(spike)
# face stretch
fl=0; st=[]; 
for f in bm.faces:
    i=[v.index for v in f.verts]
    if len(i)!=3: continue
    a0=np.cross(P0[i[1]]-P0[i[0]],P0[i[2]]-P0[i[0]]); a1=np.cross(P1[i[1]]-P1[i[0]],P1[i[2]]-P1[i[0]])
    A0=np.linalg.norm(a0)/2; A1=np.linalg.norm(a1)/2
    if A0<1e-10: continue
    e1=max(np.linalg.norm(P1[i[1]]-P1[i[0]]),np.linalg.norm(P1[i[2]]-P1[i[1]]),np.linalg.norm(P1[i[0]]-P1[i[2]]))
    asp=e1*e1/(2*A1+1e-12)
    st.append((f.index,A1/A0,asp,float(a0@a1)<0,max(M["Blink"][j] for j in i),min(M["Blink"][j] for j in i),f.material_index,int(isl[i[0]])))
st=np.array([(s[0],s[1],s[2],s[3],s[4],s[5],s[6],s[7]) for s in st],float)
mov=st[:,4]>0.3
R["faces_moving"]=int(mov.sum())
R["area_ratio_gt3"]=int(((st[:,1]>3)&mov).sum()); R["area_ratio_gt10"]=int(((st[:,1]>10)&mov).sum())
R["aspect_gt30_at_w100"]=int(((st[:,2]>30)&mov).sum()); R["flipped_at_w100"]=int(((st[:,3]>0)&mov).sum())
R["faces_spanning_lid_to_static"]=int(((st[:,4]>10)&(st[:,5]<1)).sum())
# spike faces by island/slot
from collections import Counter
sf=(st[:,2]>30)&mov
R["aspect_gt30_by_island_slot"]={f"isl{int(a)}_slot{int(b)}":c for (a,b),c in Counter(zip(st[sf,7],st[sf,6])).most_common(12)}
# temple: verts with m>2mm and far from eye box
cx=np.clip(np.abs(W[:,0]),0.015,0.075); cy=np.clip(W[:,1],-0.085,-0.035); cz=np.clip(W[:,2],1.545,1.64)
dbox=np.sqrt((np.abs(W[:,0])-cx)**2+(W[:,1]-cy)**2+(W[:,2]-cz)**2)*1000
far=(M["Blink"]>1.0)&(dbox>12)
R["far_from_eye_gt12mm_moving_gt1mm"]=dict(verts=int(far.sum()),max_mm=round(float(M["Blink"][far].max()),2) if far.any() else 0,islands={str(int(k)):int(v) for k,v in Counter(isl[far]).most_common(8)},slots={str(int(k)):int(v) for k,v in Counter(slot[far]).most_common()})
tv=np.where(far&(np.abs(W[:,0])>0.065))[0]
R["temple_tail"]=dict(verts=int(len(tv)),max_mm=round(float(M["Blink"][tv].max()),2) if len(tv) else 0,spike_among=int(sum(1 for v in tv if v in spike)),bbox=[[round(float(c),3) for c in W[tv].min(0)],[round(float(c),3) for c in W[tv].max(0)]] if len(tv) else None)
# zones
Z=np.full(n,3)  # 3 gray
inlid=(dbox<=3)
green=(M["Blink"]>=3)&inlid&np.array([i not in spike for i in range(n)])
yellow=(M["Blink"]>0.5)&~green
red=np.zeros(n,bool)
for i in spike:
    if dbox[i]>3 or True: red[i]=True
red|=(M["Blink"]>1.0)&(dbox>12)
red&=(M["Blink"]>0.5)
Z[yellow]=1; Z[green]=0; Z[red]=2; Z[M["Blink"]<=0.05]=4   # 4 = unaffected (not drawn)
R["zones"]={"green":int((Z==0).sum()),"yellow":int((Z==1).sum()),"red":int((Z==2).sum()),"gray_unclassified_small":int(((Z==3)&(M["Blink"]>0.05)).sum())}
R["zones_by_slot_red"]={str(int(k)):int(v) for k,v in Counter(slot[Z==2]).most_common()}
R["red_by_island"]={str(int(k)):int(v) for k,v in Counter(isl[Z==2]).most_common(8)}
json.dump(R,open(OUT_+f"v228_{TAG}.json","w"),indent=1,default=float)
print("E01",TAG,json.dumps({k:R[k] for k in ("blink_vs_LplusR","spike_edges","spike_verts","faces_moving","area_ratio_gt3","area_ratio_gt10","aspect_gt30_at_w100","flipped_at_w100","faces_spanning_lid_to_static","far_from_eye_gt12mm_moving_gt1mm","temple_tail","zones","red_by_island","zones_by_slot_red")},default=float))
print("E01MOUTH",TAG,json.dumps(R["mouth"],default=float)[:1800])
np.save(OUT_+f"v228_Z_{TAG}.npy",Z)
if TAG=="head":
    # zone render
    col=np.tile(np.array([.82,.82,.84,1.0]),(n,1)); pal={0:(.2,.7,.3),1:(.95,.85,.1),2:(.9,.15,.15),3:(.5,.5,.5)}
    for i in range(n):
        if Z[i]!=4: col[i,:3]=pal[int(Z[i])]
    ca=me.color_attributes.new("z","FLOAT_COLOR","POINT"); ca.data.foreach_set("color",col.ravel().tolist()); me.color_attributes.active_color=ca
    from common import setup_render,shoot
    for o in bpy.data.objects:
        if o.type=="MESH" and o is not body: o.hide_render=True
    sc=bpy.context.scene; cam=setup_render(700,700); sc.display.shading.color_type="VERTEX"
    for w in (0,1.0):
        KB["Blink"].value=w
        for nm,(y,T,s) in {"F":(0,Vector((0,-0.05,1.56)),0.20),"L":(-90,Vector((-0.07,-0.03,1.56)),0.16),"R":(90,Vector((0.07,-0.03,1.56)),0.16)}.items(): shoot(cam,T,s,y,0,OUT_+f"V228_zone_w{int(w*100)}_{nm}.png")
    KB["Blink"].value=1.0
    # mouth lips close-up diff
    sc.display.shading.color_type="MATERIAL"
    m_=bpy.data.materials.new("g"); m_.diffuse_color=(.82,.82,.84,1); me.materials.clear(); me.materials.append(m_)
    for w in (0,1.0):
        KB["Blink"].value=w; shoot(cam,Vector((0,-0.07,1.47)),0.09,0,0,OUT_+f"V228_mouth_w{int(w*100)}.png")
    # lid strips closeup w100 flat vs smooth to separate shading vs geometry
    KB["Blink"].value=1.0
    for p in me.polygons: p.use_smooth=False
    shoot(cam,Vector((-0.045,-0.07,1.565)),0.07,0,0,OUT_+"V228_lid_flat_w100.png")
    for p in me.polygons: p.use_smooth=True
    shoot(cam,Vector((-0.045,-0.07,1.565)),0.07,0,0,OUT_+"V228_lid_smooth_w100.png")
