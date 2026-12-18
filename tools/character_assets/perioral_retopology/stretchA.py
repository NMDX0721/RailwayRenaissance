import bpy,numpy as np,sys
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1]); key=sys.argv[sys.argv.index("--")+2]; val=float(sys.argv[sys.argv.index("--")+3]) if len(sys.argv)>sys.argv.index("--")+3 else 1.0
o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks; M=np.array(o.matrix_world.to_3x3()); t=np.array(o.matrix_world.translation)
def arr(k):
    x=np.zeros(n*3); kb[k].data.foreach_get('co',x); return x.reshape(-1,3)
B=arr('Basis'); A=B+val*(arr(key)-B); pr=np.zeros(n,np.int32); me.attributes['prole'].data.foreach_get('value',pr); isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn)
ed=np.zeros(len(me.edges)*2,np.int32); me.edges.foreach_get('vertices',ed); ed=ed.reshape(-1,2)
lb=np.linalg.norm(B[ed[:,0]]-B[ed[:,1]],axis=1); la=np.linalg.norm(A[ed[:,0]]-A[ed[:,1]],axis=1)
ok=(lb>2e-4)       # ignore sub-0.2mm edges (seam duplicates, sliver noise)
r=np.where(ok,la/np.maximum(lb,1e-9),0)
isnew_e=(isn[ed[:,0]]==1)|(isn[ed[:,1]]==1)
for nm,m in (("new",isnew_e),("all",np.ones(len(ed),bool))):
    idx=np.where(m&ok)[0]; top=idx[np.argsort(-r[idx])[:6]]
    print("STR",nm,"max",r[idx].max().round(2),"n>3",int((r[idx]>3).sum()),"n>2",int((r[idx]>2).sum()))
    for e in top:
        a,b=ed[e]; c=((B[a]+B[b])/2@M.T+t-[0,0,1.4887])*1000
        print("STR  ",nm,round(r[e],2),"lenB mm",round(lb[e]*1000,2),"roles",pr[a],pr[b],"pos mm",c.round(1))

idx=np.where(ok)[0]; top=idx[np.argsort(r[idx])[:8]]
for e in top:
    a,b=ed[e]; c=((B[a]+B[b])/2@M.T+t-[0,0,1.4887])*1000
    print("STR  compress",round(r[e],2),"lenB mm",round(lb[e]*1000,2),"isnew",isn[a],isn[b],"roles",pr[a],pr[b],"pos",c.round(1))
