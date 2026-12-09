import bpy,numpy as np,bmesh,sys,json
a=sys.argv[sys.argv.index("--")+1:]; f=a[0]; XP=float(a[1])/1000; OUTF=a[2]; keys=a[3:]
bpy.ops.wm.open_mainfile(filepath=f)
o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); M=np.array(o.matrix_world.to_3x3()); t=np.array(o.matrix_world.translation); kb=me.shape_keys.key_blocks
def arr(k):
    x=np.zeros(n*3); kb[k].data.foreach_get('co',x); return (x.reshape(-1,3)@M.T)+t
bm=bmesh.new(); bm.from_mesh(me); uvl=bm.loops.layers.uv.active; cls=np.zeros(n,int)
for v in bm.verts:
    for l in v.link_loops:
        px,py=l[uvl].uv.x*4096,(1-l[uvl].uv.y)*4096
        if 1284<=px<1304 and 160<=py<=224: cls[v.index]=2
        elif 1264<=px<1284 and 160<=py<=224: cls[v.index]=1
        elif 1316<=px<1328 and 160<=py<=224: cls[v.index]=3
        if cls[v.index]: break
E=[(e.verts[0].index,e.verts[1].index) for e in bm.edges]
out={}
for k in keys:
    P=arr(k)
    segs=[]
    for a_,b_ in E:
        pa,pb=P[a_],P[b_]
        if (pa[0]>XP)!=(pb[0]>XP) and pa[1]<-.06 and abs(pa[2]-1.4887)<.04:
            s=(XP-pa[0])/(pb[0]-pa[0]); q=pa+s*(pb-pa); segs.append((q[1]*1000,(q[2]-1.4887)*1000,int(max(cls[a_],cls[b_]))))
    out[k]=segs
json.dump(out,open(OUTF,"w")); print("SEC ok",{k:len(v) for k,v in out.items()})
