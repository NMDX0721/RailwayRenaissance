"""Bake only exterior textiles. Meters from actual fitted mesh. RGB color and linear data kept separate."""
from math import sin,cos,pi,sqrt
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
from collections import Counter
import bpy,bmesh,numpy as np,json,zlib,struct

LABELS=('coverallDyed','coverallFold','coverallPatched','coverallLining','coverallBinding',
        'coverallThread','scarfDyed','scarfBacking','scarfBinding')
N=1024
MAPS=('WF_Zhang_Laundry_D.png','WF_Zhang_Laundry_AO.png')
PHI=pi*(3.-sqrt(5.))
COTTON,SCARF='CottonTwill','ScarfWeave'
FLAT={'coverallBinding':(.28,.015), 'coverallThread':(.419,.015), 'coverallLining':(.57,.015),
      'scarfBinding':(.819,.656)}
SWATCH=dict(coverallBinding=(.621,.480,.343,.939),coverallThread=(.661,.523,.384,.952),
           coverallLining=(.482,.385,.287,.761),scarfBinding=(.493,.226,.253,.941))

def pack_png(path,rgb):
    def chunk(k,data):
        return struct.pack('!I',len(data))+k+data+struct.pack('!I',zlib.crc32(k+data))
    h,w,_=rgb.shape
    # The sRGB distinction is stored by the target engine's importer; do not add ICC conversions.
    data=b"".join(b"\0"+rgb[i].tobytes() for i in range(h-1,-1,-1))
    file=b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('!2I5B',w,h,8,2,0,0,0))
    path.write_bytes(file+chunk(b'IDAT',zlib.compress(data,6))+chunk(b'IEND',b''))

def classify(mesh,tiles):
    out={};t=mesh.uv_layers[0].data
    for p in mesh.polygons:
        xy=sum((t[i].uv for i in p.loop_indices), V((0,0)))/len(p.loop_indices)
        x,y=2048*xy.x,2048*(1.-xy.y)
        for k in LABELS:
            a,b,w,h=tiles[k]
            if a<=x<a+w and b<=y<b+h:
                out[p.index]=k
                break
    return out

def cotton_unwrap(obj,group):
    mesh=obj.data; old=[x.uv.copy() for x in mesh.uv_layers[0].data]
    snapshot=[(tuple(p.vertices),tuple(p.loop_indices)) for p in mesh.polygons]
    for o in bpy.context.selected_objects:o.select_set(False)
    obj.select_set(True);bpy.context.view_layer.objects.active=obj
    settings=bpy.context.tool_settings
    if hasattr(settings,'use_uv_select_sync'):settings.use_uv_select_sync=False
    settings.mesh_select_mode=(False,False,True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='DESELECT')
    bm=bmesh.from_edit_mesh(mesh)
    bm.faces.ensure_lookup_table()
    for j in group:bm.faces[j].select_set(True)
    bm.select_flush_mode()
    bmesh.update_edit_mesh(mesh,loop_triangles=False,destructive=False)
    bpy.ops.uv.smart_project(angle_limit=1.008,island_margin=.013,area_weight=.3,
                             correct_aspect=False,scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    new=[x.uv.copy() for x in mesh.uv_layers[0].data]
    for p in mesh.polygons:
        if snapshot[p.index]!=(tuple(p.vertices),tuple(p.loop_indices)):
            raise RuntimeError('UV operation changed mesh topology')
    for i,xy in enumerate(old):mesh.uv_layers[0].data[i].uv=xy
    coord={i:new[i] for j in group for i in mesh.polygons[j].loop_indices}
    xx=np.array([p.x for p in coord.values()]);yy=np.array([p.y for p in coord.values()])
    lo=np.array([xx.min(),yy.min()]);span=np.array([np.ptp(xx),np.ptp(yy)])
    if np.min(span)<.3:raise RuntimeError('UV unwrap failed')
    for i,xy in coord.items():mesh.uv_layers[0].data[i].uv=(
        .018+.6560*(xy.x-lo[0])/span[0],.102+.877*(xy.y-lo[1])/span[1])

def scarf_unwrap(obj,group,tiles):
    mesh=obj.data;t=mesh.uv_layers[0].data
    offsets={'scarfDyed':(.693,.019,.288,.622),'scarfBacking':(.693,.678,.288,.301)}
    for j,k in group.items():
        if k in FLAT:continue
        a,b,w,h=tiles[k];u,v,sw,sh=offsets[k]
        for i in mesh.polygons[j].loop_indices:
            old=t[i].uv.copy()
            t[i].uv=(u+sw*((old.x*2048-a-3)/(w-6)),v+sh*((old.y*2048-(2048-b-h+3))/(h-6)))

def uv_conflicts(mesh,ids):
    mesh.calc_loop_triangles()
    U=np.array([v.uv[:] for v in mesh.uv_layers[0].data])
    seen=np.full((N,N),-1,np.int32);faces={}
    for q in mesh.loop_triangles:
        j=q.polygon_index
        if j not in ids or ids[j] in FLAT:continue
        uv=U[list(q.loops)]
        a,b=uv[1]-uv[0],uv[2]-uv[0]
        det=a[0]*b[1]-a[1]*b[0]
        if abs(det)<2e-10:continue
        lo,hi=np.maximum(0,np.floor(uv.min(axis=0)*N-.51)).astype(int),np.minimum(N-1,np.ceil(uv.max(axis=0)*N-.49)).astype(int)
        x,y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1))
        u=(x+.5)/N-uv[0,0];v=(y+.5)/N-uv[0,1]
        s=(b[1]*u-b[0]*v)/det;t=(a[0]*v-a[1]*u)/det; w=1-s-t
        mask=(s>.010)&(t>.010)&(w>.010)
        X,Y=x[mask],y[mask];owners=seen[Y,X]
        for p in np.unique(owners[(owners>=0)&(owners!=j)]):
            pair=tuple(sorted((int(p),j)))
            faces[pair]=faces.get(pair,0)+np.sum(owners==p)
        seen[Y,X]=j
    return faces

def repair_charts(mesh,ids):
    first=uv_conflicts(mesh,ids); todo=set()
    for (a,b),n in sorted(first.items(),key=lambda p:-p[1]):
        if a in todo or b in todo:continue
        if not(ids[a].startswith('coverall') and ids[b].startswith('coverall')):
            raise RuntimeError('Unexpected scarf chart conflict')
        # A sharp projected lip folded onto another atlas face. Move only the smaller
        # offender to its own reserved tile; the analytic fabric pattern remains coherent.
        i=min(a,b,key=lambda j:mesh.polygons[j].area)
        todo.add(i)
    if len(todo)>30:raise RuntimeError(f'Unexpected projected UV clusters {len(todo)}')
    data=mesh.uv_layers[0].data
    for x,j in enumerate(sorted(todo)):
        p=mesh.polygons[j];n=p.normal.normalized();P=[mesh.vertices[i].co for i in p.vertices]
        direction=(max((w-P[0] for w in P),key=lambda v:v.length)).normalized()
        V0=n.cross(direction).normalized()
        uv=np.array([(w.dot(direction),w.dot(V0)) for w in P])
        d=np.ptp(uv,axis=0)
        off=np.array((.018+.043*(x%15),.030+.034*(x//15)))
        uv=(uv-uv.min(axis=0))*(.027/max(.00001,np.max(d)))
        for i,xy in zip(p.loop_indices,uv):data[i].uv=tuple(off+xy)
    done=uv_conflicts(mesh,ids)
    print('LAUNDRY_UV_PROJECT_FIX',{str(k):int(v) for k,v in first.items()},'charts',len(todo),'remaining',done,flush=True)
    if done:raise RuntimeError('Projected fabric faces still share interior pixels')

def visibility(mesh,ids):
    allv=[p.co.copy() for p in mesh.vertices]
    tree=BVHTree.FromPolygons(allv,[tuple(p.vertices) for p in mesh.polygons],all_triangles=False,epsilon=.00004)
    labels={mesh.loops[i].vertex_index for j in ids for i in mesh.polygons[j].loop_indices}
    out=np.ones(len(allv),np.float32)
    # One neighbor-only indirect occlusion bake on actual garment V11 surface.
    for j in labels:
        n=mesh.vertices[j].normal.copy()
        if n.length_squared<.9:continue
        n.normalize();t=n.cross(V((0,0,1)) if abs(n.z)<.93 else V((0,1,0))).normalized();b=n.cross(t)
        origin=allv[j]+n*.0026
        s=0.
        for i in range(24):
            q=(i+.50)/24.;a=PHI*i+.60
            d=(n*sqrt(1-q)+sqrt(q)*(t*cos(a)+b*sin(a))).normalized()
            hit=tree.ray_cast(origin,d,.077)
            if hit[0] is not None:s+=(1.-hit[3]/.077)**1.82
        out[j]=max(.46,1-.60*s/24)
    # Average over real neighboring surface vertices, not over unrelated packed UV islands.
    neighbors={i:[] for i in labels}
    for e in mesh.edges:
        i,j=e.vertices
        if i in neighbors and j in neighbors:
            neighbors[i].append(j)
            neighbors[j].append(i)
    for _ in range(2):
        src=out.copy()
        for i,ns in neighbors.items():
            if ns:out[i]=.61*src[i]+.39*float(np.mean(src[ns]))
    return out

def local(pos):
    q=pos-np.array((-3.73,-3.44,2.345))
    return q[:,0]*.949+q[:,1]*.306, -q[:,0]*.306+q[:,1]*.949, q[:,2]

def dye(pos,facing,vis,k):
    x,y,z=local(pos);cotton=k[0]=='c'
    slow=(.51*np.sin(11.2*x+6.8*z+1.40*np.sin(13.1*z-14*y))
          +.31*np.sin(26*x-17.9*z+36*y+1.4*np.cos(9.5*z-11.4*x))
          +.18*np.sin(53*x+27.1*z+12.6*y+1.15*np.sin(13.0*x+19*z)))
    base=(.675,.493,.308) if cotton else (.541,.256,.269)
    pct={'coverallDyed':1.,'coverallFold':.992,'coverallPatched':.984,
         'scarfDyed':1.,'scarfBacking':.975}[k]
    fiber=np.sin(747*x+295*z+37*y+1.5*np.sin(62*z-39*y))*np.cos(513*z-208*x)
    filtered=.043*slow+.0139*fiber
    if cotton:
        # Isolated sun/abrasion areas survive at gaming distance without painting the pants a different color.
        grade=(.047*np.exp(-((z+.83-.41*x)/.145)**2-((x+.105)/.096)**2)
              +.036*np.exp(-((z+.343+.96*x)/.097)**2-((x-.24)/.079)**2)
              +.030*np.exp(-((z+.474+.63*x)/.105)**2-((x+.22)/.112)**2)
              -.064*np.exp(-((z+1.230+.058*np.sin(18*x))/.148)**2)
              -.044*np.exp(-((z+.32)/.086)**2-((x+.158)/.079)**2))
    else:
        grade=.038*np.exp(-((z+.61+.21*x)/.29)**2) -.064*np.exp(-((z+.38)/.18)**2-((x+.08)/.13)**2)
    # Diffuse skylight form from the actual curled geometry, low-frequency and
    # fixed to the cloth. It coheres under a sided light or under the roof shade,
    # without drawing high-contrast fake shadows or altering any Unity lights.
    ambient=np.clip(.30*facing[:,0]-.665*facing[:,1]+.718*facing[:,2],-.90,1.)
    edge=(.111 if cotton else .153)*(ambient-.54)+.033*np.clip(facing[:,2],0,1)
    shaded=.063*(vis-1.)
    f=(pct+grade+filtered+edge+shaded)[:,None]
    slightly_faded=np.maximum(grade,0)[:,None]*np.array((-.10,.054,.130))
    return np.clip(np.array(base)[None,:]*f+slightly_faded,0,1)

def bake_maps(mesh,ids,out):
    mesh.calc_loop_triangles()
    uv=np.array([v.uv[:] for v in mesh.uv_layers[0].data])
    vert=np.array([v.co[:] for v in mesh.vertices])
    vn=np.array([v.normal[:] for v in mesh.vertices])
    aoV=visibility(mesh,ids)
    occ=np.zeros((N,N),np.uint8);core=np.zeros((N,N),bool)
    maps=np.zeros((N,N,4),np.float32)
    covered=Counter();overlap=Counter();degenerate=Counter()
    for q in mesh.loop_triangles:
        k=ids.get(q.polygon_index)
        if k is None or k in FLAT:continue
        u=uv[list(q.loops)]
        a,b=(u[1]-u[0],u[2]-u[0])
        det=a[0]*b[1]-a[1]*b[0]
        if abs(det)<2e-10:degenerate[k]+=1;continue
        l,h=np.maximum(0,np.floor(u.min(axis=0)*N-.51)).astype(int),np.minimum(N-1,np.ceil(u.max(axis=0)*N-.49)).astype(int)
        x,y=np.meshgrid(np.arange(l[0],h[0]+1),np.arange(l[1],h[1]+1))
        U=(x+.5)/N-u[0,0];W=(y+.5)/N-u[0,1]
        s=(b[1]*U-b[0]*W)/det;t=(a[0]*W-a[1]*U)/det
        w=1-s-t
        mask=(s>=-1e-6)&(t>=-1e-6)&(w>=-1e-6)
        if not np.any(mask):continue
        X,Y=x[mask],y[mask]
        tight=np.minimum(np.minimum(s[mask],t[mask]),w[mask])>.052
        hits=(core[Y,X] & tight).sum()
        if hits: overlap[k]+=int(hits)
        core[Y,X] |= tight
        vv=list(q.vertices);P=vert[vv]
        weights=np.stack((w[mask],s[mask],t[mask]),axis=1)
        p=weights @ P
        normals=weights @ vn[vv]
        normals/=np.maximum(.0001,np.sqrt((normals**2).sum(axis=1)))[:,None]
        vis=weights @ aoV[vv]
        tint=dye(p,normals,vis,k)
        maps[Y,X,:]=np.column_stack((tint,vis))
        occ[Y,X]=1
        covered[k]+=len(X)
    for k,point in FLAT.items():
        x,y=map(lambda p:round(p*N),point)
        a=SWATCH[k]
        maps[y-4:y+5,x-10:x+11]=np.array((*a[:3],a[3]))
        occ[y-4:y+5,x-10:x+11]=1
    for _ in range(8):
        old=occ.copy()
        for step,side in ((1,0),(-1,0),(1,1),(-1,1)):
            shifted=np.roll(old,step,axis=side)
            fill=(occ==0)&(shifted>0)
            if side==0:fill[0 if step==1 else -1,:]=False
            else:fill[:,0 if step==1 else -1]=False
            if not np.any(fill):continue
            pos=np.where(fill)
            y=pos[0]-step if side==0 else pos[0];x=pos[1]-step if side==1 else pos[1]
            maps[pos]=maps[y,x];occ[fill]=1
    maps[occ==0,:]=np.array((.562,.406,.324,1.))
    files=[maps[:,:,:3],np.repeat(maps[:,:,3,None],3,axis=2)]
    for name,a in zip(MAPS,files):
        pack_png(out/name,np.ascontiguousarray(np.rint(np.clip(a,0,1)*255).astype(np.uint8)))
    stats=dict(covered=dict(covered),interior_overlap_texels=dict(overlap),
               nearly_degenerate_triangles=dict(degenerate),
               ao_vertex_range=[float(aoV.min()),float(aoV.max())],
               face_audit=dict(Counter(ids.values())),texture_dimensions=N)
    (out/'LaundryBake_QA.json').write_text(json.dumps(stats,indent=2),encoding='utf8')
    print('LAUNDRY_ATLAS_QA',json.dumps(stats),flush=True)
    if sum(covered.values())<65536 or sum(overlap.values())>70:
        raise RuntimeError(f'Ambiguous cloth bake chart or not enough effective pixels. {covered=} {overlap=}')

def define_materials(out,root):
    imgs=[]
    for i,fn in enumerate(MAPS):
        t=bpy.data.images.load(str(out/fn),check_existing=True)
        t.colorspace_settings.name='Non-Color' if i else 'sRGB'
        t.name=fn[:-4];t.pack();t.filepath='//'+fn
        imgs.append(t)
    for key,rough,spec in [(COTTON,.912,0.),(SCARF,.943,0.)]:
        mat=root[key];mat.use_nodes=True
        tree=mat.node_tree;n=tree.nodes;ln=tree.links
        bs=n.get('Principled BSDF')
        for x in list(n):
            if x not in [bs,n.get('Material Output')]:n.remove(x)
        for arm,(txt,name,at) in enumerate(zip(imgs,['Base sRGB','Contact AO linear'],
                                                  [(-520,300),(-520,-80)])):
            te=n.new('ShaderNodeTexImage');te.label=name;te.image=txt;te.location=at
            if arm==0:ln.new(te.outputs['Color'],bs.inputs['Base Color'])
        bs.inputs['Roughness'].default_value=rough
        bs.inputs['Specular IOR Level'].default_value=spec
        bs.inputs['Metallic'].default_value=0.
        bs.inputs['Sheen Weight'].default_value=0.
        bs.inputs['Sheen Roughness'].default_value=.62
        mat.diffuse_color=(.612,.474,.365,1) if key==COTTON else (.49,.244,.274,1)

def bake(obj,out,tiles,materials):
    obj.data.update();ids=classify(obj.data,tiles)
    if len(ids)<2500:raise RuntimeError('Cloth existing UV identification too small')
    cotton={i:k for i,k in ids.items() if k.startswith('coverall')}
    scarf={i:k for i,k in ids.items() if k.startswith('scarf')}
    cotton_unwrap(obj,{i:k for i,k in cotton.items() if k not in FLAT})
    scarf_unwrap(obj,scarf,tiles)
    for i,k in ids.items():
        if k in FLAT:
            for e in obj.data.polygons[i].loop_indices:obj.data.uv_layers[0].data[e].uv=FLAT[k]
    for key,indices in [(COTTON,cotton),(SCARF,scarf)]:
        obj.data.materials.append(materials[key])
        slot=len(obj.data.materials)-1
        for i in indices:obj.data.polygons[i].material_index=slot
    repair_charts(obj.data,ids)
    bake_maps(obj.data,ids,out)
    define_materials(out,materials)
