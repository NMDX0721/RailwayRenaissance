# usage: blender -b -P r8_A.py -- p1m.blend(old keys, pre-B2) r8B2.blend out.blend
# Builds a NEW Mouth_A on the B2 Basis (not a transfer): jaw hinge + upper/lower lip rim contour + corners + lining/vestibule follow.
# All other keys are re-based as Basis_B2 + (old_key - old_Basis) (interim, not final).
import bpy,bmesh,sys,os,math,numpy as np
a=sys.argv[sys.argv.index("--")+1:]; oldf,b2f,dst=a[:3]
E=lambda k,d: float(os.environ.get(k,d))
HL=E("A_HL",8.0)      # lower rim drop at x=0 (mm)
HU=E("A_HU",1.8)      # upper rim lift at x=0
XW=E("A_XW",21.0); EXP=E("A_EXP",.7)
JK=E("A_JK",2.0)      # jaw (teeth/tongue/cavity floor) scale of old displacement
CZ=E("A_CZ",2.2); CX=E("A_CX",.6)   # corner drop / inward tuck
ROLL=E("A_ROLL",.7)   # lower-lip eversion forward (mm)
URL=E("A_URL",.4)     # upper lip back-roll (mm)
ZC=1.4887
bpy.ops.wm.open_mainfile(filepath=oldf)
o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks
def arr(k):
    x=np.zeros(n*3); kb[k].data.foreach_get('co',x); return x.reshape(-1,3)
oldB=arr('Basis'); names=[k.name for k in kb if k.name!='Basis']; Dold={k:arr(k)-oldB for k in names}
bpy.ops.wm.open_mainfile(filepath=b2f)
o=bpy.data.objects["Suiyue_Body"]; me=o.data; Mw=np.array(o.matrix_world.to_3x3()); Mwi=np.linalg.inv(Mw); kb=me.shape_keys.key_blocks
assert len(me.vertices)==n
B=np.zeros(n*3); kb['Basis'].data.foreach_get('co',B); B=B.reshape(-1,3)
off=np.array(o.matrix_world.translation)
W=(B@Mw.T)+off                                  # world positions
# vertex classes by UV block
bm=bmesh.new(); bm.from_mesh(me); uvl=bm.loops.layers.uv.active; cls=np.zeros(n,np.int8)  # 1 cav 2 teeth 3 tongue
for v in bm.verts:
    for l in v.link_loops:
        px,py=l[uvl].uv.x*4096,(1-l[uvl].uv.y)*4096
        if 1264<=px<1284 and 160<=py<=224: cls[v.index]=1
        elif 1284<=px<1304 and 160<=py<=224: cls[v.index]=2
        elif 1316<=px<1328 and 160<=py<=224: cls[v.index]=3
        if cls[v.index]: break
bm.free()

# outer-surface test: first front hit of a ray toward +y must be within 1.5 mm of the vertex (excludes cavity side walls etc.)
from mathutils import Vector as _V
from mathutils.bvhtree import BVHTree as _BVH
def outer_mask(Wpos,polys,cand):
    bv=_BVH.FromPolygons([_V(p) for p in Wpos],polys); m=np.zeros(len(Wpos),bool)
    for i in cand:
        p=Wpos[i]; loc,nrm,idx,dist=bv.ray_cast(_V((p[0],-0.25,p[2])),_V((0,1,0)))
        if loc is not None and abs(loc.y-p[1])<0.0015: m[i]=True
    return m
role=np.zeros(n,np.int32); me.attributes['prole'].data.foreach_get('value',role)
isnew=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isnew)
def ss(t): t=np.clip(t,0,1); return t*t*(3-2*t)
xm=np.abs(W[:,0])*1000; zr=(W[:,2]-ZC)*1000; yy=W[:,1]
Dw=np.zeros((n,3))                               # world-space displacement for A (mm -> m later)
D0=(Dold['Mouth_A']@Mw.T)*1000                   # old displacement, world mm
# --- jaw part: teeth/tongue/cavity floor follow lower jaw, scaled
jaw=np.where(cls>0, ss((1.5-zr)/6.0), 0.0)
Dw=D0*(1+(JK-1)*jaw[:,None]*(cls>0)[:,None])
# --- lip control field (applies to the perioral patch and surrounding skin; old displacement elsewhere)
cand=np.where((xm<36)&(zr>-52)&(zr<28)&(yy<-0.03)&(cls==0))[0]
outer=outer_mask(W,[tuple(p.vertices) for p in me.polygons],cand)
inreg=outer
env=np.clip(1-(xm/XW)**2,0,1)**EXP
low=zr<=0.15
# rim verts (role 4): upper vs lower decided by the lining vertices they connect to (the two rims sit within 0.6 mm in z)
ed=np.zeros(len(me.edges)*2,np.int32); me.edges.foreach_get('vertices',ed); ed=ed.reshape(-1,2)
sgn=np.zeros(n); cnt=np.zeros(n)
for a_,b_ in ed:
    for p_,q_ in ((a_,b_),(b_,a_)):
        if role[p_]==4 and role[q_]==1: sgn[p_]+=np.sign(zr[q_]); cnt[p_]+=1
for it in range(3):   # propagate along the rim loop to rim verts that touch no lining
    for a_,b_ in ed:
        if role[a_]==4 and role[b_]==4:
            if cnt[a_]==0 and cnt[b_]>0: sgn[a_]=sgn[b_]; cnt[a_]=1
            elif cnt[b_]==0 and cnt[a_]>0: sgn[b_]=sgn[a_]; cnt[b_]=1
rimv=(role==4)&(cnt>0)
low=np.where(rimv, sgn<=0, low)
for it in range(2):
    for a_,b_ in ed:
        for p_,q_ in ((a_,b_),(b_,a_)):
            if role[p_]==2 and role[q_]==4 and abs(zr[p_])<1.3: low[p_]=low[q_]
print("RIM upper",int(((role==4)&~low).sum()),"lower",int(((role==4)&low).sum()),"unassigned",int(((role==4)&(cnt==0)).sum()))
dz=np.where(low, -HL*env, HU*env)
# vertical reach: strong near lip, decays toward chin/nose
reach_l=np.where(zr<0, ss((zr+E('A_CHIN0',50.0))/E('A_CHINL',38.0)), 0.0)     # 1 at slit..-12, falls to 0 at -34
reach_u=np.where(zr>=0, ss((26-zr)/18.0), 0.0)
reach=np.where(low,reach_l,reach_u)
dz=dz*reach
# lining/rim keep exact lip travel (role 1 lining,4 rim)
lip=np.isin(role,[1,4])
dz=np.where(lip, np.where(low,-HL*env,HU*env), dz)
# corners: drop and tuck; falls off with distance from corner
gc=np.exp(-(((xm-21.0)/4.0)**2))*np.exp(-((zr/7.0)**2))
dzc=-CZ*gc*np.where(np.isin(role,[1,4]),1.0,E("A_CZO",0.5))
dxc=-np.sign(W[:,0])*CX*gc
# lip volume / roll: lower lip comes forward (neg y), upper lip rolls back
vl=np.exp(-(((zr+6.0)/5.0)**2))*env*(zr<1); vu=np.exp(-(((zr-4.5)/4.0)**2))*env*(zr>-1)
dy=-ROLL*vl+URL*vu
LBK=E("A_LBK",2.0); UFW=E("A_UFW",0.7); UBK=E("A_UBK",0.4)
dy=dy+LBK*reach_l*np.where(low,1,0)*np.clip(1-(xm/E("A_LBKW",19.0))**2,0,1)**1.0     # lower lip + chin travel back along the jaw arc
upper_edge=np.exp(-(((zr-2.5)/3.0)**2))*env*(~low)
dy=dy-UFW*upper_edge*(role!=1)+UBK*upper_edge*(role==1)                   # thicker upper lip edge: outer rows forward, lining back
Dctl=np.stack([dxc, dy, dz+dzc],1)
wpatch=np.where(inreg, 1.0, 0.0)*(ss((36-xm)/12.0))
wpatch=np.where(lip, 1.0, wpatch)
from collections import deque
adj=[[] for _ in range(n)]
for a_,b_ in ed: adj[a_].append(b_); adj[b_].append(a_)
def bfs(src):
    d=np.full(n,-1); q=deque()
    for s_ in src: d[s_]=0; q.append(s_)
    while q:
        u=q.popleft()
        for w_ in adj[u]:
            if d[w_]<0 and (role[w_] in (1,3,4) or cls[w_]==1): d[w_]=d[u]+1; q.append(w_)
    return d
# smooth the ring (role 3, new) displacement against old cavity neighbours: donor values on new ring verts are noisy
Dsm=D0.copy(); R3=np.where(role==3)[0]
for it in range(60):
    for v_ in R3:
        nb=[w_ for w_ in adj[v_] if role[w_]==3 or isnew[w_]==0]
        if nb: Dsm[v_]=Dsm[nb].mean(0)
pass
# lining target = displacement of its nearest ring vertex
src=np.full(n,-1); dd=np.full(n,-1); q=deque()
for s_ in np.where((role==3)|(cls==1))[0]: src[s_]=s_; dd[s_]=0; q.append(s_)
while q:
    u=q.popleft()
    for w_ in adj[u]:
        if dd[w_]<0 and role[w_] in (1,3,4): dd[w_]=dd[u]+1; src[w_]=src[u]; q.append(w_)
D0l=np.where((role==1)[:,None]&(src>=0)[:,None],D0[np.maximum(src,0)],D0)
d_rim=bfs(np.where(role==4)[0]); d_ring=bfs(np.where((role==3)|(cls==1))[0])
m1=(role==1)
tl=np.where(m1&(d_rim>=0)&(d_ring>=0), d_rim/np.maximum(d_rim+d_ring,1), 0.0)
Dctl=Dctl.copy(); Dctl[m1]=(1-tl[m1,None])*Dctl[m1]+tl[m1,None]*D0l[m1]
print("LINING t range",tl[m1].min().round(2),tl[m1].max().round(2),"unreached",int((m1&(d_rim<0)).sum()),int((m1&(d_ring<0)).sum()))

wb=wpatch*ss(env*E("A_WB",3.0))*np.where(lip,1.0,ss(reach*2.0))
# old skin (not part of the patch): wider envelope so the jaw/cheek/chin region fades into the old key smoothly (no creases/shards from a narrow transition)
env2=np.clip(1-(xm/E("A_XW2",31.0))**2,0,1)**EXP
wzs=1.5+E("A_WZK",0.7)*np.clip(xm-14.0,0,None)
lowfr=np.where(xm>E("A_SPL0",15.0), ss(0.5-zr/(2*wzs)), low.astype(float))   # smooth up/low split for skin around the corner (no hard shear across z=0)
reach_lc=ss((zr+E('A_CHIN0',50.0))/E('A_CHINL',38.0)); reach_uc=ss((26-zr)/18.0)
reach2=lowfr*reach_lc+(1-lowfr)*reach_uc
dz2=(-HL*lowfr*env2+HU*(1-lowfr)*env2)*reach2
dy2=LBK*reach_l*np.where(low,1,0)*np.clip(1-(xm/34.0)**2,0,1)**0.5*ss((xm-12.0)/10.0)+LBK*reach_l*np.where(low,1,0)*np.clip(1-(xm/E('A_LBKW',19.0))**2,0,1)*(1-ss((xm-12.0)/10.0))
dy2=dy2-UFW*upper_edge*E('A_UFW2',1.0)
Dctl2=np.stack([dxc*0, dy2, dz2+dzc],1)
newlike=np.isin(role,[1,2,4])
wo=np.where(inreg,1.0,0.0)*ss((E("A_XFADE",40.0)-xm)/10.0)*ss(reach*2.0)
s2=np.maximum(ss((np.abs(zr)-E("A_S2Z0",6.0))/E("A_S2Z1",10.0)),ss((xm-E("A_S2X0",24.0))/E("A_S2XW",8.0)))*(role==2)
Dmix=(1-s2)[:,None]*Dctl+s2[:,None]*Dctl2; wmix=(1-s2)*wb+s2*wo
Dw=np.where((cls==0)[:,None]&newlike[:,None], Dw+wmix[:,None]*(Dmix-Dw), Dw)
Dw=np.where((cls==0)[:,None]&~newlike[:,None], Dw+wo[:,None]*(Dctl2-Dw), Dw)
# vestibule: front part of the cavity (ring + floor/roof right behind it) follows the lip travel so the mucosa is not stretched across a step
ymm=W[:,1]*1000
wy=ss((-62.0-ymm)/14.0)
vest=((cls==1)|(role==3))&(xm<26)
ex=np.where(low, -E("A_ARG",.6)*HL*env, E("A_ARU",.4)*HU*env)*wy
Dw[:,2]=np.where(vest, Dw[:,2]+ex, Dw[:,2])
Dloc=(Dw/1000.0)@Mwi.T
# write keys
for k in names: 
    if k=='Mouth_A': continue
    kb[k].data.foreach_set('co',(B+Dold[k]).ravel())
kb['Mouth_A'].data.foreach_set('co',(B+Dloc).ravel())
me.update()
bpy.ops.wm.save_as_mainfile(filepath=dst); print("RA done")
