"""R7.7 P1/P2: perioral Basis rebuilt and fused into Suiyue_Body (experiment; never touches Assets).
input: R7.2 FBX. Deletes the R7.2 lip grid (outer/roll/lining rows) and the skin inside a larger irregular replacement region, builds a new
annular patch (strips from the existing cavity ring through the lip rim out to a ring G_o on the skin) and bridges G_o to the real skin hole
boundary with a triangle strip. args: in.fbx out.blend [A B_up B_lo]"""
import sys, math, bpy, bmesh, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index("--")+1:]; src,outb=a[0],a[1]
A_R=float(a[2]) if len(a)>2 else 40.0; BU=float(a[3]) if len(a)>3 else 13.0; BL=float(a[4]) if len(a)>4 else 17.0
GAP=2.5
EARS=int(__import__('os').environ.get('P1_EARS','4'))
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src,use_anim=False)
b=bpy.data.objects["Suiyue_Body"]; me=b.data; Mw=b.matrix_world; Mi=Mw.inverted()
ZC=1.4887
bm=bmesh.new(); bm.from_mesh(me); uvl=bm.loops.layers.uv.active; dl=bm.verts.layers.deform.active; shl=list(bm.verts.layers.shape.values()); il=bm.verts.layers.int.new('isnew'); prl=bm.verts.layers.int.new('prole'); pcl=bm.faces.layers.int.new('pcol'); prw=bm.faces.layers.int.new('prow')
print("SHAPELAYERS",len(shl),"deform",dl is not None)
def blk(f):
    u=f.loops[0][uvl].uv; px,py=u.x*4096,(1-u.y)*4096
    if 2176<=px<=2368 and 1760<=py<=1840: return "lip"
    if 1264<=px<1284 and 160<=py<=224: return "cav"
    if 1284<=px<1304 and 160<=py<=224: return "teeth"
    if 1316<=px<1328 and 160<=py<=224: return "tongue"
    return None
def wc(f): return Mw@f.calc_center_median()
lip=[f for f in bm.faces if blk(f)=="lip" and f.material_index==0 and abs(wc(f).x)<.06 and wc(f).y<-.05 and 1.40<wc(f).z<1.52]
print("LIPFACES",len(lip))
# reference surface = the R7.2 front surface (skin + old lip grid) before anything is deleted; used for position, normal and UV of the new rows
ref_faces=[f for f in bm.faces if f.material_index==0 and blk(f) in (None,"lip") and abs(wc(f).x)<.10 and wc(f).y<-.02 and 1.36<wc(f).z<1.62]
Pw={v.index:(Mw@v.co) for v in bm.verts}
ref_vids=sorted({v.index for f in ref_faces for v in f.verts}); remap={vi:i for i,vi in enumerate(ref_vids)}
ref_loops=[[(remap[v.index]) for v in f.verts] for f in ref_faces]
bvh=BVHTree.FromPolygons([tuple(Pw[vi]) for vi in ref_vids],[tuple(l) for l in ref_loops],all_triangles=False)
ref_uv=[[l[uvl].uv.copy() for l in f.loops] for f in ref_faces]; ref_pos=[[Pw[v.index].copy() for v in f.verts] for f in ref_faces]
from mathutils.interpolate import poly_3d_calc
SMK=float(__import__('os').environ.get('P1_SMK','0.0'))*1e-3
def ysm(x,z):
    ys=[]
    for dx in (-SMK,0,SMK):
        for dz in (-SMK,0,SMK):
            h=bvh.ray_cast(Vector((x+dx,-.30,z+dz)),Vector((0,1,0)),.5)
            if h[0] is not None: ys.append(h[0].y)
    return sum(ys)/len(ys) if ys else None
def ref_hit(x,z):
    h=bvh.ray_cast(Vector((x,-.30,z)),Vector((0,1,0)),.5)
    if h[0] is None: return None
    loc,nrm,fi,_=h; w=poly_3d_calc(ref_pos[fi],loc)
    uv=sum((u*wi for u,wi in zip(ref_uv[fi],w)),Vector((0,0)))
    return loc,nrm,uv
# ---- inner loop L_c: lip-set boundary edges towards the cavity
lipset=set(lip)
Ec=[e for e in {e for f in lip for e in f.edges} if sum(1 for f in e.link_faces if f in lipset)==1 and any(blk(f)=="cav" for f in e.link_faces)]
def order_loop(edges):
    adj={}
    for e in edges:
        for v in e.verts: adj.setdefault(v,[]).append(e)
    start=next(iter(adj)); prev=None; cur=start; seq=[start]
    for _ in range(len(edges)+2):
        nxt=None
        for e in adj[cur]:
            if e is prev: continue
            nxt=e; break
        if nxt is None: break
        prev=nxt; cur=nxt.other_vert(cur)
        if cur is start: break
        seq.append(cur)
    return seq
Lc=order_loop(Ec)
_p=[Mw@v.co for v in Lc]; _i0=min(range(len(Lc)),key=lambda i:(round(_p[i].x,5),-_p[i].z))
Lc=Lc[_i0:]+Lc[:_i0]
if (Mw@Lc[1].co).z>(Mw@Lc[0].co).z: Lc=[Lc[0]]+Lc[1:][::-1]
print("LC",len(Lc),"edges",len(Ec))
# cavity-side face winding at each L_c edge (to orient the new lining the opposite way)
# ---- delete old lip grid + skin in replacement region
def inR(p,s=0.0):
    x=p.x/((A_R+s)*1e-3); dz=(p.z-ZC)*1e3
    B=(BU if dz>0 else BL)+s
    return (abs(x)**2.4+abs(dz/B)**2.4)<1.0 and p.y<-.03
skin_del=[f for f in bm.faces if blk(f) is None and f not in lipset and (inR(wc(f),GAP) or any(inR(Mw@v.co,GAP) for v in f.verts))]
print("SKINDEL",len(skin_del))
def wk(v): p=Mw@v.co; return (round(p.x/2e-6),round(p.y/2e-6),round(p.z/2e-6))
Lcs=set(Lc)
delkeys=set()
def note_del(faces):
    for f in faces:
        for e in f.edges: delkeys.add(tuple(sorted((wk(e.verts[0]),wk(e.verts[1])))))
note_del(lip+skin_del)
bmesh.ops.delete(bm,geom=lip+skin_del,context="FACES")
bm.verts.ensure_lookup_table(); bm.edges.ensure_lookup_table()
for it in range(14):
    loose=[v for v in bm.verts if not v.link_faces]; bmesh.ops.delete(bm,geom=loose,context="VERTS")
    wkc={v:wk(v) for v in bm.verts if v.is_valid and abs(v.co.x)<.12}
    wedge={}
    for e in bm.edges:
        if e.verts[0] not in wkc or e.verts[1] not in wkc: continue
        if e.verts[0] in Lcs and e.verts[1] in Lcs: continue
        k=tuple(sorted((wkc[e.verts[0]],wkc[e.verts[1]])))
        if k in delkeys: wedge.setdefault(k,[]).append(e)
    Eo=[]
    for k,l in wedge.items():
        if sum(len(e.link_faces) for e in l)==1: Eo.extend([e for e in l if len(e.link_faces)==1])
    adjw={}
    for e in Eo:
        for v in e.verts: adjw.setdefault(wkc[v],[]).append(e)
    bad=[k for k,l in adjw.items() if len(l)!=2]
    print("ITER",it,"edges",len(Eo),"nodes",len(adjw),"bad",len(bad),[ (len(adjw[k]),round(k[0]*2e-3,1),round(k[1]*2e-3,1),round(k[2]*2e-3,1)) for k in bad[:5]])
    if not bad and it>=EARS: break
    badset=set(bad); kill=set()
    for v,k in wkc.items():
        if k in badset:
            for f in v.link_faces:
                if blk(f) is None: kill.add(f)
    if it<EARS:
        eoset=set(Eo); ne=0
        for e in Eo:
            for f in e.link_faces:
                if blk(f) is None and sum(1 for g in f.edges if g in eoset)>=2: kill.add(f); ne+=1
        print("EARS",it,ne)
    note_del(kill); bmesh.ops.delete(bm,geom=list(kill),context="FACES")
    bm.verts.ensure_lookup_table(); bm.edges.ensure_lookup_table()
wk=lambda v,_w=wkc: _w[v] if v in _w else (round((Mw@v.co).x/2e-6),round((Mw@v.co).y/2e-6),round((Mw@v.co).z/2e-6))
# order outer loop (walk by welded key)
start=Eo[0]; used={start}; seq=[(start.verts[0],start.verts[1])]; cur=wk(start.verts[1]); first=wk(start.verts[0])
while cur!=first:
    nxt=[e for e in adjw[cur] if e not in used]
    if not nxt: print("OUTER LOOP BROKEN at",cur); break
    e=nxt[0]; used.add(e)
    va,vb=(e.verts[0],e.verts[1]) if wk(e.verts[0])==cur else (e.verts[1],e.verts[0])
    seq.append((va,vb)); cur=wk(vb)
print("OUTERLOOP edges",len(seq),"of",len(Eo))
rest=[e for e in Eo if e not in used]
if rest:
    P=np.array([tuple(Mw@e.verts[0].co) for e in rest]); print("EXTRALOOP",len(rest),"at x",P[:,0].min()*1e3,P[:,0].max()*1e3,"z",P[:,2].min()*1e3-ZC*1e3,P[:,2].max()*1e3-ZC*1e3,"y",P[:,1].min()*1e3)

# angle helper
def ang(p):
    x=p.x/(A_R*1e-3); dz=(p.z-ZC)*1e3; B=BU if dz>0 else BL
    return math.atan2(dz/B, x)
# order outer loop (walk by welded key)
start=Eo[0]; used={start}; seq=[(start.verts[0],start.verts[1])]; cur=wk(start.verts[1]); first=wk(start.verts[0])
while cur!=first:
    nxt=[e for e in adjw[cur] if e not in used]
    if not nxt: print("OUTER LOOP BROKEN at",cur); break
    e=nxt[0]; used.add(e)
    va,vb=(e.verts[0],e.verts[1]) if wk(e.verts[0])==cur else (e.verts[1],e.verts[0])
    seq.append((va,vb)); cur=wk(vb)
print("OUTERLOOP edges",len(seq),"of",len(Eo))
import pickle
open("p1_dbg.txt","w").write(f"{len(Lc)} {len(seq)}")
# ---- build patch ---------------------------------------------------
# L_c columns in loop order; classify
pc=[Mw@v.co for v in Lc]
xm=max(abs(p.x) for p in pc)
print("LC x range",min(p.x for p in pc),max(p.x for p in pc),"z",min(p.z for p in pc),max(p.z for p in pc),"y",min(p.y for p in pc),max(p.y for p in pc))
side=[]
for p in pc:
    dz=p.z-ZC
    side.append(0 if abs(abs(p.x)-xm)<4e-4 and abs(dz)<2.5e-3 else (1 if dz>0 else -1))
print("SIDES",sum(1 for s in side if s==1),sum(1 for s in side if s==-1),sum(1 for s in side if s==0))
for i,(p,s) in enumerate(zip(pc,side)): print("COL",i,"%.2f %.2f %.2f"%(p.x*1e3,p.y*1e3,(p.z-ZC)*1e3),s)


# ---- radial envelope of the real skin hole boundary (normalised superellipse radius vs angle) -> G_o follows it
def rho_of(p):
    x=p.x/(A_R*1e-3); dz=(p.z-ZC)*1e3; B=BU if dz>0 else BL
    return (abs(x)**2.4+abs(dz/B)**2.4)**(1/2.4)
def phi0(p):
    x=p.x/(A_R*1e-3); dz=(p.z-ZC)*1e3; B=BU if dz>0 else BL
    return math.atan2(dz/B,x)
LO=[(phi0(Mw@va.co),rho_of(Mw@va.co)) for va,vb in seq]
def env_rho(ph,win=.10):
    m=9
    for t,r in LO:
        d=abs((t-ph+math.pi)%(2*math.pi)-math.pi)
        if d<win and r<m: m=r
    return m

LIN_THK=float(__import__('os').environ.get('P1_THK','1.0'))*1e-3
def outer_y_at(c,z):
    pts=c["O"]
    for i in range(len(pts)-1):
        z0=pts[i][0].z; z1=pts[i+1][0].z
        if (z0-z)*(z1-z)<=0 and z0!=z1:
            t=(z-z0)/(z1-z0); return pts[i][0].y+(pts[i+1][0].y-pts[i][0].y)*t
    return pts[-1][0].y if abs(pts[-1][0].z-z)<abs(pts[0][0].z-z) else pts[0][0].y
# ---------------- strips
import mathutils
Nc=len(Lc); N_LIN=int(__import__('os').environ.get('P1_NLIN','5')); LIN_BACK=float(__import__('os').environ.get('P1_LINBACK','2.2'))*1e-3
S_OUT=[0,.05,.11,.18,.27,.38,.52,.70,.85,1.0]
def thetaR(u,sd): 
    th=math.pi*u; c=math.cos(th); sn=math.sin(th)
    return -A_R*1e-3*math.copysign(abs(c)**(2/2.4),c), ZC+sd*(BU if sd>0 else BL)*1e-3*abs(sn)**(2/2.4)
cols=[]
for j,(v,p,sd) in enumerate(zip(Lc,pc,side)):
    u=math.acos(max(-1,min(1,-p.x/xm)))/math.pi
    cols.append(dict(j=j,v=v,p=p,sd=sd,u=u))
# rim z: slit ZC, upper/lower +-0.12 mm; corner columns 0
RIMUP=float(__import__("os").environ.get("P1_RIMUP","0.55"))*1e-3
RIMLO=float(__import__("os").environ.get("P1_RIMLO","0"))*1e-3
def rim_z(sd,x=0.0):
    t=min(1,max(0,(abs(x)/19.9e-3-0.45)/0.45)); w=1-t*t*(3-2*t)
    return ZC-RIMUP*w if sd>0 else ZC-RIMLO*w
newv={}   # key -> BMVert
def mkv(key,co,uv,donor):
    if key in newv: return newv[key]
    nv=bm.verts.new(Mi@co)
    for sl in shl: nv[sl]=nv.co.copy()
    if dl is not None:
        nv[dl].clear()
        for gk,gw in donor[dl].items(): nv[dl][gk]=gw
    nv[il]=1; nv.hide=False
    nv[prl]=(1 if key[0]=='lin' else (4 if (key[0]=='out' and key[2]==0) else (2 if key[0]=='out' else 3)))
    newv[key]=(nv,uv); return newv[key]
bm.verts.index_update()
# canonical key per column outer part: columns sharing a corner (|x|~xm, side 0) merge
def ckey(c):
    if c["sd"]==0: return ("corner", 1 if c["p"].x>0 else -1)
    return ("col",c["j"])
strip=[]  # per column: list of (vert,uv) from L_c to G_o
nan=0
def donor_for(p):
    best=None;bd=9
    for v in near_donors:
        if not v.is_valid: continue
        d=((Mw@v.co)-p).length
        if d<bd: bd=d;best=v
    return best
near_donors=[v for _,vb in seq for v in (vb,)]+Lc
for c in cols:
    u=c["u"]; sd=c["sd"]; xR,zR=thetaR(u,sd if sd!=0 else 1)
    if sd==0: zR=ZC
    ph=phi0(Vector((xR,0,zR))); c["rho"]=env_rho(ph)
for it in range(4):
    r=[c["rho"] for c in cols]
    for i,c in enumerate(cols): c["rho"]=(r[i-1]+2*r[i]+r[(i+1)%len(cols)])/4
for c in cols:
    key=ckey(c); sd=c["sd"]; u=c["u"]
    xr=c["p"].x; zr=rim_z(sd,xr)
    xR,zR=thetaR(u,sd if sd!=0 else 1)
    if sd==0: zR=ZC
    sc_=max(.6,c['rho']-2.0/A_R)
    xR=xR*sc_; zR=ZC+(zR-ZC)*sc_
    # rim point on the R7.2 front surface
    hit=ref_hit(xr,zr+(0.4e-3 if sd>=0 else -0.4e-3))
    if hit is None: print("NOHIT rim",c["j"]); hit=ref_hit(xr,ZC)
    h2=ref_hit(xr,zr-(0.4e-3 if sd>=0 else -0.4e-3))
    yrim=(hit[0].y+h2[0].y)/2 if h2 is not None else hit[0].y; uvrim=hit[2]
    rim=Vector((xr,yrim,zr))
    ptsO=[]
    for si,sv in enumerate(S_OUT):
        x=rim.x+(xR-rim.x)*sv; z=rim.z+(zR-rim.z)*sv
        h=ref_hit(x,z)
        if h is None: y=rim.y; uv=uvrim
        else:
            y=ysm(x,z); uv=h[2]
            if y is None: y=h[0].y
        if si==0: y=yrim; uv=uvrim
        ptsO.append((Vector((x,y,z)),uv))
    c["rim"]=rim; c["O"]=ptsO; c["uvrim"]=uvrim
for c in cols:
    p=c["p"]; v=c["v"]; rim=c["rim"]; 
    row=[(v,None)]
    for t in range(1,N_LIN):
        e=t/N_LIN
        yo=outer_y_at(c,p.z)
        Cc=Vector((p.x+(rim.x-p.x)*.15,min(max(rim.y+LIN_BACK*max(.15,math.sin(math.pi*c["u"]))**.8,yo+LIN_THK),p.y),p.z))
        wq=abs(p.x)/xm; wC=min(1,max(0,(wq-.78)/.17)); wC=wC*wC*(3-2*wC)
        Cc=Cc*(1-wC)+((p+rim)*.5)*wC
        co=p*(1-e)**2+Cc*(2*(1-e)*e)+rim*(e*e)
        uv=Vector(v.link_loops[0][uvl].uv)*(1-e)+c["uvrim"]*e
        d=donor_for(co); row.append(mkv(("lin",c["j"],t),co,uv,d))
    key=ckey(c)
    for si,(co,uv) in enumerate(c["O"]):
        d=donor_for(co); row.append(mkv(("out",key,si),co,uv,d))
    strip.append(row)
for jj in range(0,9):
    print("STRIPDUMP",jj,cols[jj]["sd"],[("%.1f,%.1f,%.1f"%((Mw@r[0].co).x*1e3,(Mw@r[0].co).y*1e3,((Mw@r[0].co).z-ZC)*1e3)) for r in strip[jj][:11]])
print("STRIPS",len(strip),"verts/strip",len(strip[0]),"new verts",len(newv))
# diagnostics: where the cavity ring front L_c is in front of the outer lip surface (lining would have to go backwards)
viol=[]
for c in cols:
    yo=outer_y_at(c,c['p'].z); d=(c['p'].y)-(yo+LIN_THK)   # p.y more negative than yo+THK => L_c in front of outer surface
    if d<0: viol.append((c['j'],round(d*1e3,2)))
print("LC_VIOL",len(viol),viol)
# ---------------- faces
newfaces=[]
def addface(vs,uvs,grp,tag=(-1,-1)):
    vs2=[]; uv2=[]
    for v,u in zip(vs,uvs):
        if vs2 and v is vs2[-1]: continue
        vs2.append(v); uv2.append(u)
    if len(vs2)>1 and vs2[0] is vs2[-1]: vs2.pop(); uv2.pop()
    if len(set(vs2))<3: return None
    try: f=bm.faces.new(vs2)
    except ValueError: return None
    f.material_index=0; f[pcl]=tag[0]; f[prw]=tag[1]
    for l,u in zip(f.loops,uv2): l[uvl].uv=u
    newfaces.append((f,grp)); return f
def vt(item): return item[0] if isinstance(item,tuple) and not isinstance(item[0],bmesh.types.BMVert) is False else item
def V(it): return it[0]
def UVof(it,k):
    v,uv=it
    if uv is not None: return uv
    return Vector(v.link_loops[0][uvl].uv)
for i in range(Nc):
    r0=strip[i]; r1=strip[(i+1)%Nc]
    for k in range(len(r0)-1):
        vs=[V(r0[k]),V(r0[k+1]),V(r1[k+1]),V(r1[k])]
        uvs=[UVof(r0[k],k),UVof(r0[k+1],k),UVof(r1[k+1],k),UVof(r1[k],k)]
        addface(vs,uvs,"strip",(i,k))
print("STRIPFACES",len(newfaces))
# ---------------- bridge G_o -> L_o : constrained Delaunay triangulation of the annulus with Steiner points
import mathutils.geometry as mg
# 1. weld the UV-seam duplicates on the skin hole boundary (positions are identical; Blender keeps UVs per loop)
Lv=[]; tmap={}
n_=len(seq)
for i in range(n_):
    va,vb=seq[i]; na=seq[(i+1)%n_][0]
    Lv.append(va)
    if vb is not na and vb.is_valid and na.is_valid and vb not in tmap and na not in tmap: tmap[vb]=na
tmap={k:v for k,v in tmap.items() if k is not v and v not in tmap}
if tmap: bmesh.ops.weld_verts(bm,targetmap=tmap)
Lv=[tmap.get(v,v) if v in tmap else v for v in Lv]
Lv=[v for v in Lv if v.is_valid]
seenv=set(); Lv2=[]
for v in Lv:
    if v not in seenv: seenv.add(v); Lv2.append(v)
Lv=Lv2
NSM=int(__import__('os').environ.get('P1_LSMOOTH','4'))
for it in range(NSM):
    pos=[Mw@v.co for v in Lv]; nl_=len(Lv); upd=[]
    for i,v in enumerate(Lv):
        p=pos[i]
        if (p.z-ZC)*1e3<7.0 or abs(p.x)>0.012: continue
        a=pos[(i-1)%nl_]; b=pos[(i+1)%nl_]
        q=(a+b)*.5; x=p.x*.5+q.x*.5; z=p.z*.5+q.z*.5
        y=ysm(x,z)
        if y is None: y=p.y*.5+q.y*.5
        upd.append((v,Vector((x,y,z))))
    for v,q in upd: v.co=Mi@q
print("LSMOOTH iterations",NSM)
print("WELDED seam pairs",len(tmap),"L_o unique verts",len(Lv))
# G ring (ordered by angle) with their stored uv
Gcols=[]; seen=set()
for i,c in enumerate(cols):
    k=ckey(c)
    if k in seen: continue
    seen.add(k); Gcols.append((strip[i][-1],c))
def phi_of(p):
    x=p.x/(A_R*1e-3); dz=(p.z-ZC)*1e3; B=BU if dz>0 else BL
    return math.atan2(dz/B,x)
Gcols.sort(key=lambda g:phi_of(Mw@g[0][0].co))
Gv=[g[0][0] for g in Gcols]; Guv=[g[0][1] for g in Gcols]
P2=[]; pv=[]; kind=[]
for v in Lv: p=Mw@v.co; P2.append((p.x*1e3,p.z*1e3)); pv.append(v); kind.append("L")
for v in Gv: p=Mw@v.co; P2.append((p.x*1e3,p.z*1e3)); pv.append(v); kind.append("G")
nL=len(Lv); nG=len(Gv)
def poly_idx(lo,hi): return list(range(lo,hi))
def pip(pt,poly):
    x,y=pt; c=False; n=len(poly)
    for i in range(n):
        x1,y1=poly[i]; x2,y2=poly[(i+1)%n]
        if (y1>y)!=(y2>y) and x<(x2-x1)*(y-y1)/(y2-y1+1e-18)+x1: c=not c
    return c
def seg_d(p,a,b):
    ax,ay=a;bx,by=b;px,py=p; dx,dy=bx-ax,by-ay; t=max(0,min(1,((px-ax)*dx+(py-ay)*dy)/(dx*dx+dy*dy+1e-18))); return math.hypot(px-ax-t*dx,py-ay-t*dy)
def Ldist(pt): return min(seg_d(pt,P2[i],P2[(i+1)%nL]) for i in range(nL))
nfix=0
for gi in range(nG):
    k=nL+gi; pt=P2[k]; tries=0
    while (not pip(pt,P2[:nL]) or Ldist(pt)<0.6) and tries<60:
        pt=(pt[0]*0.985,(pt[1]-ZC*1e3)*0.985+ZC*1e3); tries+=1
    if tries:
        P2[k]=pt; nfix+=1
        v=Gv[gi]; x,z=pt[0]*1e-3,pt[1]*1e-3; y=ysm(x,z)
        if y is None: y=(Mw@v.co).y
        v.co=Mi@Vector((x,y,z))
print("GRING pulled inside L polygon:",nfix)
# order L ring by angle too (walk order is already cyclic; polygon for pip)
Lpoly=[P2[i] for i in range(nL)]; Gpoly=[P2[nL+i] for i in range(nG)]
pts=list(P2)
def run_cdt(pts):
    edges=[(i,(i+1)%nL) for i in range(nL)]+[(nL+i,nL+(i+1)%nG) for i in range(nG)]
    r=mg.delaunay_2d_cdt(pts,edges,[],0,1e-5)
    vo,eo,fo,ov,oe,of=r
    keep=[]
    for f in fo:
        if len(f)!=3: continue
        c=tuple(sum(vo[i][k] for i in f)/3 for k in (0,1))
        if pip(c,Lpoly) and not pip(c,Gpoly): keep.append(f)
    return vo,eo,keep,ov,oe,of
pts=list(P2)
def circum(a,b,c):
    ax,ay=a;bx,by=b;cx,cy=c; d=2*(ax*(by-cy)+bx*(cy-ay)+cx*(ay-by))
    if abs(d)<1e-12: return None
    ux=((ax*ax+ay*ay)*(by-cy)+(bx*bx+by*by)*(cy-ay)+(cx*cx+cy*cy)*(ay-by))/d
    uy=((ax*ax+ay*ay)*(cx-bx)+(bx*bx+by*by)*(ax-cx)+(cx*cx+cy*cy)*(bx-ax))/d
    return (ux,uy)
def tri_minang(a,b,c):
    def ang(p,q,r):
        u=(q[0]-p[0],q[1]-p[1]); w=(r[0]-p[0],r[1]-p[1]); n1=math.hypot(*u); n2=math.hypot(*w)
        if n1*n2<1e-12: return 0
        return math.degrees(math.acos(max(-1,min(1,(u[0]*w[0]+u[1]*w[1])/(n1*n2)))))
    return min(ang(a,b,c),ang(b,c,a),ang(c,a,b))
MINANG=float(__import__('os').environ.get('P1_MINANG','24')); MAXP=int(__import__('os').environ.get('P1_REFINE','14'))
for ps in range(MAXP):
    vo,eo,fo,ov,oe,of=run_cdt(pts)
    bad=[]
    for f in fo:
        if len(f)!=3: continue
        a_,b_,c_=[vo[i] for i in f]; m=tri_minang(a_,b_,c_)
        if m<MINANG: bad.append((m,f))
    bad.sort(key=lambda t:t[0]); added=0; taken=[]
    for m,f in bad:
        a_,b_,c_=[tuple(vo[i]) for i in f]; cc=circum(a_,b_,c_)
        if cc is None: continue
        if not pip(cc,Lpoly) or pip(cc,Gpoly): cc=((a_[0]+b_[0]+c_[0])/3,(a_[1]+b_[1]+c_[1])/3)
        if any(math.hypot(cc[0]-q[0],cc[1]-q[1])<.55 for q in pts) or any(math.hypot(cc[0]-q[0],cc[1]-q[1])<1.6 for q in taken): continue
        pts.append(cc); taken.append(cc); added+=1
    print("CDT pass",ps,"tris",sum(1 for f in fo if len(f)==3),"bad",len(bad),"added",added)
    if added==0: break
vo,eo,fo,ov,oe,of=run_cdt(pts)
# 2. vertices for steiner points
stv={}
def get_v(idx_out):
    src=ov[idx_out]
    if src: 
        k=src[0]
        if k<nL+nG: return pv[k],None
        if k in stv: return stv[k]
        x,z=pts[k][0]*1e-3,pts[k][1]*1e-3
        y=ysm(x,z); h=ref_hit(x,z)
        if y is None: y=h[0].y if h else -.075
        uv=h[2] if h else Vector((0,0))
        d=donor_for(Vector((x,y,z))); nvv,_=mkv(("st",k),Vector((x,y,z)),uv,d); stv[k]=(nvv,uv); return stv[k]
    # no source (CDT-inserted point): create
    x,z=vo[idx_out][0]*1e-3,vo[idx_out][1]*1e-3
    key=("cdt",idx_out)
    y=ysm(x,z); h=ref_hit(x,z)
    if y is None: y=h[0].y if h else -.075
    uv=h[2] if h else Vector((0,0)); d=donor_for(Vector((x,y,z))); nvv,_=mkv(key,Vector((x,y,z)),uv,d); return nvv,uv
ntri=0
for f in fo:
    if len(f)!=3: continue
    vs=[];uvs=[]
    for i in f:
        v,uv=get_v(i)
        if uv is None:
            p=Mw@v.co; h=ref_hit(p.x,p.z); uv=h[2] if h else Vector(v.link_loops[0][uvl].uv)
        vs.append(v); uvs.append(uv)
    if len(set(vs))<3: continue
    addface(vs,uvs,"bridge"); ntri+=1
print("BRIDGE tris",ntri,"G",nG,"L",nL)
stl=[nvv for k,(nvv,_) in newv.items() if isinstance(k,tuple) and k and k[0] in ("st","cdt")]
for it in range(int(__import__('os').environ.get('P1_RELAX','12'))):
    tgt=[]
    for v in stl:
        nb=[e.other_vert(v) for e in v.link_edges]
        if not nb: continue
        pw=Mw@v.co; cx=sum((Mw@n.co).x for n in nb)/len(nb); cz=sum((Mw@n.co).z for n in nb)/len(nb)
        tgt.append((v,cx,cz))
    for v,cx,cz in tgt:
        pw=Mw@v.co; x=pw.x*.4+cx*.6; z=pw.z*.4+cz*.6
        y=ysm(x,z)
        if y is None: y=pw.y
        v.co=Mw.inverted()@Vector((x,y,z))
print("RELAXED",len(stl))
# ---------------- orientation: compare with the reference surface normal
def orient(grp_name):
    fs=[f for f,g in newfaces if g==grp_name and f.is_valid]
    pos=neg=0
    for f in fs:
        c=Mw@f.calc_center_median(); h=ref_hit(c.x,c.z)
        if h is None: continue
        n=(Mw.to_3x3()@f.normal)
        if n.dot(h[1])>0: pos+=1
        else: neg+=1
    print("ORIENT",grp_name,"agree",pos,"disagree",neg); return pos,neg
bm.normal_update()
res={g:orient(g) for g in ("strip","bridge")}




# ---------------- teeth clearance for the lining (the teeth are NOT moved; the lining rows are pushed in front of them)
teeth_faces=[f for f in bm.faces if blk(f)=="teeth"]
TV={v.index:Mw@v.co for f in teeth_faces for v in f.verts}
tk=sorted(TV); tmap={k:i for i,k in enumerate(tk)}
tbvh=BVHTree.FromPolygons([tuple(TV[k]) for k in tk],[tuple(tmap[v.index] for v in f.verts) for f in teeth_faces],all_triangles=False)
CLR=float(__import__('os').environ.get('P1_CLEAR','0.5'))*1e-3
def clamp_teeth(v):
    p=Mw@v.co; h=tbvh.ray_cast(Vector((p.x,-.30,p.z)),Vector((0,1,0)),.5)
    if h[0] is not None and p.y>h[0].y-CLR:
        p.y=h[0].y-CLR; v.co=Mi@p; return True
    return False
# ---------------- smooth the new interior rows (Laplacian, pinned: cavity ring L_c, outer ring G_o, rim z)
free=[]; rimv=set(); linv=[]
for key,(nv,uv) in newv.items():
    if key[0]=="lin": linv.append(nv)
    elif key[0]=="out" and key[2]<len(S_OUT)-1:
        free.append(nv)
        if key[2]==0: rimv.add(nv)
SMP=int(__import__("os").environ.get("P1_SMOOTH","3"))
for it in range(SMP):
    newpos={}
    for v in free:
        nb=[e.other_vert(v) for e in v.link_edges]
        if not nb: continue
        pw=Mw@v.co; avg=sum((Mw@n.co for n in nb),Vector((0,0,0)))/len(nb)
        p=pw*.5+avg*.5
        if v in rimv: p.z=pw.z
        newpos[v]=p
    for v,p in newpos.items(): v.co=Mi@p
    for v in free+linv:
        if v not in rimv: clamp_teeth(v)
# ---------------- lip volume (geometry, not texture): vermilion bulge on the outer rows, fades to zero toward the commissure
BU_UP=float(__import__('os').environ.get('P1_BULGE_UP','0.8'))*1e-3; BU_LO=float(__import__('os').environ.get('P1_BULGE_LO','1.2'))*1e-3
for key,(nvv,_u) in newv.items():
    if key[0]!="out" or key[2]>=len(S_OUT)-1: continue
    p=Mw@nvv.co; dz=(p.z-ZC)*1e3
    wx=max(0.0,1-(abs(p.x)/(A_R*1e-3*0.62))**2)
    if dz>=0: amp=BU_UP; z0=2.8; sg=2.2
    else: amp=BU_LO; z0=-3.6; sg=2.8
    if wx<=0: continue
    b=amp*wx*math.exp(-((dz-z0)/sg)**2)
    if b>1e-6: p.y-=b; nvv.co=Mi@p
# ---------------- lining must stay behind the NEW outer lip surface (thickness tapers to a thin edge at the commissure)
THK_MIN=float(__import__('os').environ.get('P1_THKMIN','0.3'))*1e-3
linset=set(linv)
tipcols={c['j'] for c in cols if c['sd']==0}
colkey={c["j"]:ckey(c) for c in cols}
outv={}; linc={}
for key,(nv,uv) in newv.items():
    if key[0]=="out": outv.setdefault(key[1],[]).append((key[2],nv))
    if key[0]=="lin": linc.setdefault(key[1],[]).append((key[2],nv))
ncol=len(cols); STEP=float(__import__('os').environ.get('P1_FWD','0.25'))*1e-3
fwd={c["j"]:0.0 for c in cols}
for it in range(int(__import__('os').environ.get('P1_FWDIT','0'))):
    lf=[f for f,g in newfaces if f.is_valid and g=="strip" and f[prw]<5]
    lvs=sorted({v.index for f in lf for v in f.verts}); lm={k:i for i,k in enumerate(lvs)}
    bm.verts.ensure_lookup_table()
    lbv=BVHTree.FromPolygons([tuple(Mw@bm.verts[k].co) for k in lvs],[tuple(lm[v.index] for v in f.verts) for f in lf],all_triangles=False)
    hit=lbv.overlap(tbvh); bad=sorted({f[pcl] for f,_ in [(lf[a_],0) for a_,_b in hit]})
    if not bad: print("TEETHFWD done at pass",it); break
    grow=set()
    for j in bad:
        for dj in (-1,0,1): grow.add((j+dj)%ncol)
    for j in grow:
        fwd[j]+=STEP
        for t,nv in linc.get(j,[]):
            if t>=1:
                p=Mw@nv.co; p.y-=STEP*min(1.0,t/2.0); nv.co=Mi@p
        for si,nv in outv.get(colkey[j],[]):
            w=max(0.0,1-si/5.0)
            if w>0:
                p=Mw@nv.co; p.y-=STEP*w; nv.co=Mi@p
    print("TEETHFWD pass",it,"overlap pairs",len(hit),"cols",bad if it in (0,39) else len(bad), "rows",sorted({lf[a_][prw] for a_,_b in hit}) if it in (0,39) else "")
XC=float(__import__('os').environ.get('P1_XCLAMP','14'))*1e-3
totf={}; CAPF=float(__import__('os').environ.get('P1_CAPF','1.5'))*1e-3
for it in range(8):
    ofs=[f for f,g in newfaces if f.is_valid and g=="strip" and f[prw]>=5]
    ovs=sorted({v.index for f in ofs for v in f.verts}); om_={k:i for i,k in enumerate(ovs)}
    bm.verts.ensure_lookup_table()
    obv=BVHTree.FromPolygons([tuple(Mw@bm.verts[k].co) for k in ovs],[tuple(om_[v.index] for v in f.verts) for f in ofs],all_triangles=False)
    moved=0; D={}
    for key_,(v,_uv) in [(k,x) for k,x in newv.items() if k[0]=="lin"]:
        p=Mw@v.co
        if abs(p.x)<XC: continue
        h=obv.ray_cast(Vector((p.x,-.30,p.z)),Vector((0,1,0)),.5)
        if h[0] is None: continue
        thk=max(THK_MIN,LIN_THK*min(1.0,abs(p.z-ZC)/1.5e-3))
        lim=cols[key_[1]]["p"].y-0.1e-3
        tgt=h[0].y+thk
        if p.y<tgt:
            p.y=min(tgt,lim); v.co=Mi@p; moved+=1
            if tgt>lim: ck=colkey[key_[1]]; D[ck]=max(D.get(ck,0),tgt-lim)
    uniq=[]
    for c in cols:
        k=colkey[c["j"]]
        if k not in uniq: uniq.append(k)
    for _ in range(3):
        D2={}
        for i,k in enumerate(uniq):
            n=[D.get(uniq[(i-1)%len(uniq)],0),D.get(k,0),D.get(uniq[(i+1)%len(uniq)],0)]
            D2[k]=max(D.get(k,0),(n[0]+2*n[1]+n[2])/4)
        D=D2
    sh=0
    for k,dv in D.items():
        dv=min(dv,CAPF-totf.get(k,0.0))
        if dv<=1e-6: continue
        totf[k]=totf.get(k,0.0)+dv
        for si,nv in outv.get(k,[]):
            w=max(0.0,1-si/5.0)
            if w>0: p=Mw@nv.co; p.y-=dv*w; nv.co=Mi@p; sh+=1
    print("CORNERCLAMP pass",it,"moved",moved,"outer shifted",sh,"max fwd mm %.2f"%(max(D.values(),default=0)*1e3))
    if moved==0: break
print("FWD total max mm %.2f"%(max(fwd.values())*1e3),"cols moved",sum(1 for x in fwd.values() if x>0))
# ---------------- commissure: tip lining of the two corner columns is eased forward (value from the P1.4 per-face report)
TIPFWD=float(__import__('os').environ.get('P1_TIPFWD','0.3'))*1e-3
if TIPFWD>0:
    for key_,(v,_u) in newv.items():
        if key_[0]=="lin" and key_[1] in tipcols and key_[2]>=1:
            p=Mw@v.co; p.x+=(1 if p.x>0 else -1)*TIPFWD*min(1.0,key_[2]/2.0); v.co=Mi@p
CAVBACK=float(__import__('os').environ.get('P1_CAVBACK','0.6'))*1e-3
if CAVBACK>0:
    lck={(round((Mw@v.co).x/2e-6),round((Mw@v.co).y/2e-6),round((Mw@v.co).z/2e-6)) for v in Lcs}
    movedc=0
    for f in bm.faces:
        if blk(f)!="cav": continue
        for v in f.verts:
            p=Mw@v.co
            if abs(p.x)>19.0e-3 and (round(p.x/2e-6),round(p.y/2e-6),round(p.z/2e-6)) not in lck and not v[il]:
                p.y+=CAVBACK; v.co=Mi@p; movedc+=1
    print("CAVBACK moved",movedc)
for v in free+linv:
    for sl in shl: v[sl]=v.co.copy()
for gname in ("strip","bridge"):
    if res[gname][1]>res[gname][0]:
        bmesh.ops.reverse_faces(bm,faces=[f for f,g in newfaces if f.is_valid and g==gname]); print("FLIPPED",gname)
bm.normal_update()
nf=[f for f,g in newfaces if f.is_valid]
nfs=set(nf)
inc=0; nm=0; bnd=0; edges={e for f in nf for e in f.edges}
for e in edges:
    lf=e.link_faces
    if len(lf)>2: nm+=1
    elif len(lf)==2:
        l1=lf[0].loops; 
        a0=[l for l in lf[0].loops if l.edge is e][0]; a1=[l for l in lf[1].loops if l.edge is e][0]
        if a0.vert is a1.vert: inc+=1
    else: bnd+=1
print("CHECK new faces",len(nf),"inconsistent-edge",inc,"nonmanifold",nm,"open",bnd)
deg=[f for f in nf if f.calc_area()<1e-10]; print("CHECK degenerate",len(deg))
# open edges among new faces: where
for e in edges:
    if len(e.link_faces)==1:
        p=(Mw@e.verts[0].co); print("OPENEDGE %.1f %.1f %.1f"%(p.x*1e3,p.y*1e3,(p.z-ZC)*1e3), "Lc" if e.verts[0] in Lcs and e.verts[1] in Lcs else "", "inseq" if any(e.verts[0] in (va,vb) for va,vb in seq) else "notseq", "newv0" if e.verts[0] in [x[0] for x in newv.values()] else "", len(e.verts[0].link_faces), len(e.verts[1].link_faces))
print('NEWVERTS',len(newv))
# ---------------- UV: a face must not span UV islands (smeared texture). Corners farther than SPAN px from the median corner are snapped to the nearest in-island corner.
SPAN=float(__import__('os').environ.get('P1_UVSPAN','48'))/4096.0
nspan=0; nflat=0
for f,g in newfaces:
    if not f.is_valid: continue
    uvs=[Vector(l[uvl].uv) for l in f.loops]
    if max((a-b).length for a in uvs for b in uvs)<=SPAN: continue
    nspan+=1
    med=Vector((sorted(u.x for u in uvs)[len(uvs)//2],sorted(u.y for u in uvs)[len(uvs)//2]))
    best=min(uvs,key=lambda u:(u-med).length)
    for l,u in zip(f.loops,uvs):
        if (u-best).length>SPAN: l[uvl].uv=best.copy(); nflat+=1
print("UVSPAN faces spanning islands",nspan,"corners snapped",nflat)
# outer rows far from the lip carry skin colour: map them to the skin UV of the nearest ring vertex so no rectangular lip-colour patch leaks outward
ROWSKIN=int(__import__('os').environ.get('P1_ROWSKIN','9'))
nfset=set(f for f,g in newfaces if f.is_valid)
skinuv=[]
for v in Lv:
    if not v.is_valid: continue
    for l in v.link_loops:
        if l.face not in nfset:
            skinuv.append((Mw@v.co,Vector(l[uvl].uv))); break
nskin=0
for f,g in newfaces:
    if not f.is_valid or g!="strip" or f[prw]<ROWSKIN: continue
    c=Mw@f.calc_center_median()
    p,u=min(skinuv,key=lambda t:(t[0]-c).length)
    for l in f.loops: l[uvl].uv=u.copy()
    nskin+=1
print("ROWSKIN faces set to skin uv",nskin,"of",len(skinuv),"ring uv samples")
bm.to_mesh(me)
import numpy as np
me.update()
nv_=len(me.vertices); isn=np.zeros(nv_,np.int32); me.attributes['isnew'].data.foreach_get('value',isn)
npoly=len(me.polygons); nl=len(me.loops)
lv=np.zeros(nl,np.int32); me.loops.foreach_get('vertex_index',lv)
ls=np.zeros(npoly,np.int32); me.polygons.foreach_get('loop_start',ls); lt=np.zeros(npoly,np.int32); me.polygons.foreach_get('loop_total',lt)
lp=np.repeat(np.arange(npoly),lt)
pn=np.zeros(npoly*3,np.float32); me.polygons.foreach_get('normal',pn); pn=pn.reshape(-1,3)
pa=np.zeros(npoly,np.float32); me.polygons.foreach_get('area',pa)
newp=np.zeros(npoly,bool); np.logical_or.at(newp,lp,isn[lv]==1)
cn=np.zeros(nl*3,np.float32); me.corner_normals.foreach_get('vector',cn); cn=cn.reshape(-1,3).copy()
# old-face normal at vertex (average of existing corner normals of old faces), else geometric from all faces
old_acc=np.zeros((nv_,3)); old_cnt=np.zeros(nv_)
om=~newp[lp]
np.add.at(old_acc,lv[om],cn[om]); np.add.at(old_cnt,lv[om],1)
geo=np.zeros((nv_,3)); np.add.at(geo,lv,pn[lp]*pa[lp][:,None])
vn=np.where(old_cnt[:,None]>0,old_acc/np.maximum(old_cnt,1)[:,None],geo)
vn/=np.maximum(np.linalg.norm(vn,axis=1),1e-12)[:,None]
nm_=newp[lp]; cn[nm_]=vn[lv[nm_]]
for p in me.polygons:
    if newp[p.index]: p.use_smooth=True
me.normals_split_custom_set(cn.astype(np.float32).tolist())
print("NORMALS set for",int(nm_.sum()),"new loops")
bpy.ops.wm.save_as_mainfile(filepath=outb)
bm.free()
