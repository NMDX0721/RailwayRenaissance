import numpy as np
import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
import json,math
exec(open("D:/Unity Project/RailwayRenaissance/Library/HairV2/v223_polys.py").read())
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
bpy.ops.wm.open_mainfile(filepath=OUT_+"HairV2_V223.blend")
g=bpy.data.objects; body,hair,v21,cap=g["Suiyue_Body"],g["Suiyue_Hair"],g["Hair_V21"],g["CapV223"]
for o in bpy.data.objects:
    if o.type in("MESH","CURVE") and o not in (body,v21): o.hide_render=True
sk,_=world_bvh(body); hv,_=world_bvh(v21)
SCV=0.14;W=800;T0=Vector((0,0.03,1.575)); d,right,up=basis(-90); S=2; R=12
d45=Vector((math.sin(math.radians(-45))*math.cos(math.radians(10)),-math.cos(math.radians(-45))*math.cos(math.radians(10)),math.sin(math.radians(10))))
SEEDS={"P1":(600,382),"P2":(415,392),"P3":(790,279)}
def mk(T):
    org=lambda px,py: T+d*0.6+right*((px/W-0.5)*SCV)+up*((0.5-py/W)*SCV)
    return org
def box_blur(mask,r):
    out=set(); cand=set()
    for (x,y) in mask:
        for dx in range(-r,r+1,S):
            for dy in range(-r,r+1,S): cand.add((x+dx,y+dy))
    n=((2*r//S)+1)**2
    for (x,y) in cand:
        c=sum(((x+dx,y+dy) in mask) for dx in range(-r,r+1,S) for dy in range(-r,r+1,S))
        if c*2>=n: out.add((x,y))
    return out
def build(name,seed,shift):
    T=T0+right*shift[0]+up*shift[1]; org=mk(T)
    sx=seed[0]-shift[0]/SCV*W; sy=seed[1]+shift[1]/SCV*W
    x0,x1,y0,y1=int(sx-170),int(sx+300),int(sy-60),int(sy+80)
    info={}
    def probe(px,py):
        o=org(px,py); a=sk.ray_cast(o,-d,2.0); b=hv.ray_cast(o,-d,2.0)
        return (a[3] if a[0] is not None else None,b[3] if b[0] is not None else None)
    for py in range(y0,y1,S):
        for px in range(x0,x1,S): info[(px,py)]=probe(px,py)
    exp={k for k,(ts,th) in info.items() if ts is not None and (th is None or th>=ts-1e-5)}
    seedk=min(exp,key=lambda k:(k[0]-sx)**2+(k[1]-sy)**2); comp={seedk}; st=[seedk]
    while st:
        p=st.pop()
        for dx,dy in((S,0),(-S,0),(0,S),(0,-S)):
            q=(p[0]+dx,p[1]+dy)
            if q in exp and q not in comp: comp.add(q); st.append(q)
    # smooth mask: closing then domain
    cl=set(comp)
    for _ in range(3):
        cl=box_blur(cl,S*2)|cl  # grow
    dom0=set(comp)
    for (px,py) in comp:
        for dx in range(-R,R+1,S):
            for dy in range(-R,R+1,S):
                if dx*dx+dy*dy<=R*R: dom0.add((px+dx,py+dy))
    dom=box_blur(dom0,8)|comp
    for q in dom:
        if q not in info: info[q]=probe(*q)
    known={}
    for q in dom:
        ts,th=info[q]
        if q in comp: continue
        if th is not None and ts is not None: known[q]=min(th+0.0015,ts-0.0008)
        elif th is not None: known[q]=th+0.0015
    fld={q:known.get(q) for q in dom}; unk=[q for q in dom if fld[q] is None]
    mk_=np.mean(list(known.values()))
    for q in unk: fld[q]=mk_
    for it in range(500):
        for q in unk:
            vals=[fld.get((q[0]+dx,q[1]+dy)) for dx,dy in((S,0),(-S,0),(0,S),(0,-S))]; vals=[v for v in vals if v is not None]
            fld[q]=sum(vals)/len(vals)
    G=2*S; pts={}; verts=[]
    for q in sorted(dom):
        if (q[0]-x0)%G or (q[1]-y0)%G: continue
        ts=info[q][0]; tt=fld[q]
        if ts is not None: tt=min(tt,ts-0.0008)
        pts[q]=len(verts); verts.append(org(*q)+(-d)*tt)
    faces=[]
    for q,i in pts.items():
        a=(q[0]+G,q[1]);b=(q[0]+G,q[1]+G);c=(q[0],q[1]+G)
        if a in pts and b in pts and c in pts: faces.append((i,pts[c],pts[b],pts[a]))
    me=bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in verts],[],faces); me.update()
    ob=bpy.data.objects.new(name,me); bpy.context.scene.collection.objects.link(ob)
    bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    for _ in range(6):
        for v in bm.verts:
            nb=[e.other_vert(v) for e in v.link_edges]
            if nb: v.co=0.4*v.co+0.6*sum((n.co for n in nb),Vector())/len(nb)
    if (sum((f.normal for f in bm.faces),Vector())).dot(d)<0: bmesh.ops.reverse_faces(bm,faces=bm.faces)
    bm.to_mesh(me); mod=ob.modifiers.new("s","SOLIDIFY"); mod.thickness=0.0018; mod.offset=-1
    bpy.context.view_layer.objects.active=ob; bpy.ops.object.modifier_apply(modifier="s")
    return ob,comp,dom,org,info
def paint(o,c):
    m=bpy.data.materials.new("p"); m.diffuse_color=(*c,1); o.data.materials.clear(); o.data.materials.append(m)
paint(body,(.86,.72,.64)); PUR=(.30,.21,.36); paint(v21,PUR)
sc=bpy.context.scene; cam=setup_render(800,800); sc.display.shading.color_type="MATERIAL"
SHIFT={"P1":(0,0),"P2":(0,0),"P3":(0.060,0.020)}
patches={}; RES={}
def render_set(tag,upto):
    ob=patches[tag][0]; Tc=sum((ob.matrix_world@v.co for v in ob.data.vertices),Vector())/len(ob.data.vertices)
    for diag in (0,1):
        for vname,show in (("A",[]),("C",upto)):
            v21.hide_render=False; paint(v21,PUR)
            for k,(o,*_) in patches.items(): o.hide_render=k not in show; paint(o,(.9,.15,.15) if diag else PUR)
            for n,(y,p) in {"L":(-90,5),"l45":(-45,10)}.items(): shoot(cam,Tc,0.10,y,p,OUT_+f"V225_{tag}_{'diag' if diag else 'pur'}_{vname}_{n}.png")
    v21.hide_render=True
    for k,(o,*_) in patches.items(): o.hide_render=(k!=tag); paint(o,(.6,.6,.62))
    for n,(y,p) in {"L":(-90,5),"l45":(-45,10),"top":(-90,60)}.items(): shoot(cam,Tc,0.06,y,p,OUT_+f"V225_{tag}_alone_{n}.png")
    v21.hide_render=False
order=["P1","P2","P3"]
for k in order:
    ob,comp,dom,org,info=build("Patch225_"+k,SEEDS[k],SHIFT[k]); patches[k]=(ob,comp,dom,org,info)
    # stats
    pt=world_bvh(ob)[0]; skp=sk; Mw=ob.matrix_world
    def probe2(px,py): 
        o=org(px,py); a=sk.ray_cast(o,-d,2.0); b=hv.ray_cast(o,-d,2.0); return o,(a[3] if a[0] is not None else None),(b[3] if b[0] is not None else None),a[0]
    ea=ec=0; vis45a=vis45c=0; tot45=0
    for q in comp:
        o,ts,th,hp=probe2(*q); fh=th is not None and th<ts-1e-5
        h=pt.ray_cast(o,-d,2.0); fx=h[0] is not None and h[3]<ts-1e-5
        ea+= not fh; ec+= not(fh or fx)
        p=hp+Vector(sk.ray_cast(o,-d,2.0)[1])*0.0008; hh=hv.ray_cast(p,d45,1.0)[0] is None
        tot45+=1; vis45a+=hh
        if hh: vis45c+= (pt.ray_cast(p,d45,1.0)[0] is None)
    oa=oc=0
    for py in range(250,560,4):
        for px in range(250,800,4):
            if (px//S*S,py//S*S) in dom: continue
            o,ts,th,_=probe2(px,py)
            if ts is None: continue
            fh=th is not None and th<ts-1e-5; h=pt.ray_cast(o,-d,2.0); fx=h[0] is not None and h[3]<ts-1e-5
            oa+= not fh; oc+= not(fh or fx)
    pen=cop=0
    for v in ob.data.vertices:
        p=Mw@v.co; loc,n,i,dd=sk.find_nearest(p,0.03)
        if loc:
            s=(p-loc).dot(n)
            if s<0.0003: cop+=1
            if s<0: pen+=1
    RES[k]=dict(slit_px=len(comp)*S*S//S//S if False else len(comp),slit_area_px_at_step=len(comp),exposed_A=ea,exposed_C=ec,exposed45_A=vis45a,exposed45_C=vis45c,pts45=tot45,outside_A=oa,outside_C=oc,
        verts=len(ob.data.vertices),tris=len(ob.data.polygons),below_skin=pen,near_skin_lt0p3mm=cop,hair_overlap_pairs=len(pt.overlap(hv)),skin_overlap_pairs=len(pt.overlap(sk)))
    print("RES",k,json.dumps(RES[k]))
    render_set(k,order[:order.index(k)+1])
# overall
for k,(o,*_) in patches.items(): o.hide_render=False; paint(o,PUR)
TcA=Vector((-0.09,0.03,1.57))
for diag in (0,1):
    for vname in "AC":
        for k,(o,*_) in patches.items(): o.hide_render=(vname=="A"); paint(o,(.9,.15,.15) if diag else PUR)
        for n,(y,p) in {"L":(-90,5),"l45":(-45,10)}.items(): shoot(cam,TcA,0.24,y,p,OUT_+f"V225_all_{'diag' if diag else 'pur'}_{vname}_{n}.png")
json.dump(RES,open(OUT_+"v225_stats.json","w"),indent=1)
bpy.ops.wm.save_as_mainfile(filepath=OUT_+"HairV2_V225.blend")
