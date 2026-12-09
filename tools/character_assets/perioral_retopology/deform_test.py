# harmonic displacement transfer for new perioral vertices + boundary deformation metrics
import bpy,sys,numpy as np,bmesh
a=sys.argv[sys.argv.index("--")+1:]; src=a[0]; dst=a[1]; keys=a[2].split(",")
bpy.ops.wm.open_mainfile(filepath=src)
o=bpy.data.objects["Suiyue_Body"]; me=o.data; sk=me.shape_keys.key_blocks
n=len(me.vertices); isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn); new=isn==1
E=np.zeros(len(me.edges)*2,np.int32); me.edges.foreach_get('vertices',E); E=E.reshape(-1,2)
# weld-by-position adjacency so UV-seam duplicates move together
basis=np.zeros(n*3); sk['Basis'].data.foreach_get('co',basis); basis=basis.reshape(-1,3)
polys=[tuple(p.vertices) for p in me.polygons]
isnewp=np.array([any(new[v] for v in p) for p in polys])
nbr=[[] for _ in range(n)]
for a_,b_ in E: nbr[a_].append(b_); nbr[b_].append(a_)
idx=np.where(new)[0]
def metrics(co):
    flips=0; worst=1.0; 
    for pi,p in enumerate(polys):
        if not isnewp[pi]: continue
        v=np.array([co[i] for i in p]); b=np.array([basis[i] for i in p])
        nn=np.cross(v[1]-v[0],v[2]-v[0]); nb=np.cross(b[1]-b[0],b[2]-b[0])
        if nn@nb<0: flips+=1
        for k in range(len(p)):
            l0=np.linalg.norm(b[(k+1)%len(p)]-b[k]); l1=np.linalg.norm(v[(k+1)%len(p)]-v[k])
            if l0>1e-5: worst=max(worst,l1/l0)
    return flips,worst
for kn in keys:
    k=sk[kn]; co=np.zeros(n*3); k.data.foreach_get('co',co); co=co.reshape(-1,3)
    d=co-basis
    d[new]=0
    pre=metrics(basis+d)
    for it in range(600):
        for i in idx:
            nb=nbr[i]
            if nb: d[i]=np.mean(d[nb],axis=0)
    # old verts' own motion untouched; new get harmonic
    out=basis+d
    for i in idx: k.data[i].co=out[i]
    post=metrics(out)
    mx=np.linalg.norm(d[new],axis=1).max()
    print("DEF",kn,"zero-delta flips/maxstretch",pre,"harmonic flips/maxstretch",post,"max new-vertex disp mm %.2f"%(mx*1e3))
bpy.ops.wm.save_as_mainfile(filepath=dst)
