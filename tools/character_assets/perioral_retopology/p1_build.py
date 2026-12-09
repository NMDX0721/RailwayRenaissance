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
bm=bmesh.new(); bm.from_mesh(me); uvl=bm.loops.layers.uv.active; dl=bm.verts.layers.deform.active; shl=list(bm.verts.layers.shape.values()); il=bm.verts.layers.int.new('isnew')
print("SHAPELAYERS",len(shl),"deform",dl is not None)
def blk(f):
    u=f.loops[0][uvl].uv; px,py=u.x*4096,(1-u.y)*4096
    if 2176<=px<=2368 and 1760<=py<=1840: return "lip"
    if 1264<=px<1284 and 160<=py<=224: return "cav"
    if 1284<=px<1304 and 160<=py<=224: return "teeth"
    if 1316<=px<1328 and 160<=py<=224: return "tongue"
    return None
def wc(f): return Mw@f.calc_center_median()
lip=[f for f in bm.faces if blk(f)=="lip" and abs(wc(f).x)<.06 and wc(f).y<-.05 and 1.40<wc(f).z<1.56]
print("LIPFACES",len(lip))
# reference surface = the R7.2 front surface (skin + old lip grid) before anything is deleted; used for position, normal and UV of the new rows
ref_faces=[f for f in bm.faces if blk(f) in (None,"lip") and abs(wc(f).x)<.10 and wc(f).y<-.02 and 1.36<wc(f).z<1.62]
Pw={v.index:(Mw@v.co) for v in bm.verts}
ref_vids=sorted({v.index for f in ref_faces for v in f.verts}); remap={vi:i for i,vi in enumerate(ref_vids)}
ref_loops=[[(remap[v.index]) for v in f.verts] for f in ref_faces]
bvh=BVHTree.FromPolygons([tuple(Pw[vi]) for vi in ref_vids],[tuple(l) for l in ref_loops],all_triangles=False)
ref_uv=[[l[uvl].uv.copy() for l in f.loops] for f in ref_faces]; ref_pos=[[Pw[v.index].copy() for v in f.verts] for f in ref_faces]
from mathutils.interpolate import poly_3d_calc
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
Lc=order_loop(Ec); print("LC",len(Lc),"edges",len(Ec))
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
Nc=len(Lc); N_LIN=int(__import__('os').environ.get('P1_NLIN','5')); LIN_BACK=float(__import__('os').environ.get('P1_LINBACK','1.2'))*1e-3
S_OUT=[0,.05,.11,.18,.27,.38,.52,.70,.85,1.0]
def thetaR(u,sd): 
    th=math.pi*u; c=math.cos(th); sn=math.sin(th)
    return -A_R*1e-3*math.copysign(abs(c)**(2/2.4),c), ZC+sd*(BU if sd>0 else BL)*1e-3*abs(sn)**(2/2.4)
cols=[]
for j,(v,p,sd) in enumerate(zip(Lc,pc,side)):
    u=math.acos(max(-1,min(1,-p.x/xm)))/math.pi
    cols.append(dict(j=j,v=v,p=p,sd=sd,u=u))
# rim z: slit ZC, upper/lower +-0.12 mm; corner columns 0
def rim_z(sd): return ZC
newv={}   # key -> BMVert
def mkv(key,co,uv,donor):
    if key in newv: return newv[key]
    nv=bm.verts.new(Mi@co)
    for sl in shl: nv[sl]=nv.co.copy()
    if dl is not None:
        nv[dl].clear()
        for gk,gw in donor[dl].items(): nv[dl][gk]=gw
    nv[il]=1; nv.hide=False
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
    zr=rim_z(sd); xr=c["p"].x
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
        else: y=h[0].y; uv=h[2]
        if si==0: y=yrim; uv=uvrim
        ptsO.append((Vector((x,y,z)),uv))
    c["rim"]=rim; c["O"]=ptsO; c["uvrim"]=uvrim
for c in cols:
    p=c["p"]; v=c["v"]; rim=c["rim"]; 
    row=[(v,None)]
    for t in range(1,N_LIN):
        e=t/N_LIN
        yo=outer_y_at(c,p.z)
        Cc=Vector((p.x+(rim.x-p.x)*.15,max(rim.y+LIN_BACK*max(.15,math.sin(math.pi*c["u"]))**.8,yo+LIN_THK),p.z))
        co=p*(1-e)**2+Cc*(2*(1-e)*e)+rim*(e*e)
        uv=Vector(v.link_loops[0][uvl].uv)*(1-e)+c["uvrim"]*e
        d=donor_for(co); row.append(mkv(("lin",c["j"],t),co,uv,d))
    key=ckey(c)
    for si,(co,uv) in enumerate(c["O"]):
        d=donor_for(co); row.append(mkv(("out",key,si),co,uv,d))
    strip.append(row)
print("STRIPS",len(strip),"verts/strip",len(strip[0]),"new verts",len(newv))
# ---------------- faces
newfaces=[]
def addface(vs,uvs,grp):
    vs2=[]; uv2=[]
    for v,u in zip(vs,uvs):
        if vs2 and v is vs2[-1]: continue
        vs2.append(v); uv2.append(u)
    if len(vs2)>1 and vs2[0] is vs2[-1]: vs2.pop(); uv2.pop()
    if len(set(vs2))<3: return None
    try: f=bm.faces.new(vs2)
    except ValueError: return None
    f.material_index=0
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
        addface(vs,uvs,"strip")
print("STRIPFACES",len(newfaces))
# ---------------- bridge G_o -> L_o
def phi_of(p):
    x=p.x/(A_R*1e-3); dz=(p.z-ZC)*1e3; B=BU if dz>0 else BL
    return math.atan2(dz/B,x)
Gcols=[]; seen=set()
for i,c in enumerate(cols):
    k=ckey(c)
    if k in seen: continue
    seen.add(k); Gcols.append((strip[i][-1],c))
Gv=[g[0] for g in Gcols]
Gth=[phi_of(Mw@g[0][0].co) for g in Gcols]
Lseq=seq[:]
th0=[phi_of(Mw@va.co) for va,vb in Lseq]
# direction
d=sum(((th0[(i+1)%len(th0)]-th0[i]+math.pi)%(2*math.pi)-math.pi) for i in range(len(th0)))
if d<0: Lseq=[(vb,va) for va,vb in reversed(Lseq)]
th0=[phi_of(Mw@va.co) for va,vb in Lseq]
base=th0[0]
def rel(t): return (t-base)%(2*math.pi)
Lph=[rel(t) for t in th0]; mx=0
for i in range(len(Lph)):
    Lph[i]=max(Lph[i],mx); mx=Lph[i]
Lph.append(2*math.pi)
G=sorted(range(len(Gv)),key=lambda i:rel(Gth[i])); Gv=[Gv[i] for i in G]; Gph=[rel(Gth[i]) for i in G]; Gph.append(2*math.pi)
Gv.append(Gv[0])
i=j=0; ntri=0
while i<len(Gv)-1 or j<len(Lseq):
    advG = i<len(Gv)-1 and (j>=len(Lseq) or Gph[i+1]<=Lph[j+1])
    if advG:
        va=V(Gv[i]); vb=V(Gv[i+1]); vc=Lseq[min(j,len(Lseq)-1)][0] if j<len(Lseq) else Lseq[-1][1]
        addface([va,vb,vc],[UVof(Gv[i],0),UVof(Gv[i+1],0),Vector(vc.link_loops[0][uvl].uv)],"bridge"); i+=1
    else:
        a_,b_=Lseq[j]; va=V(Gv[min(i,len(Gv)-1)])
        addface([va,b_,a_],[UVof(Gv[min(i,len(Gv)-1)],0),Vector(b_.link_loops[0][uvl].uv),Vector(a_.link_loops[0][uvl].uv)],"bridge"); j+=1
    ntri+=1
print("BRIDGE tris",ntri,"G",len(Gv)-1,"L",len(Lseq))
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
SMP=int(__import__("os").environ.get("P1_SMOOTH","10"))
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
bm.to_mesh(me); bpy.ops.wm.save_as_mainfile(filepath=outb)
bm.free()
