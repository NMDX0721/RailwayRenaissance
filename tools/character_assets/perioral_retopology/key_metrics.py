import bpy,sys,numpy as np
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1])
o=bpy.data.objects["Suiyue_Body"]; me=o.data; sk=me.shape_keys.key_blocks
n=len(me.vertices); isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn); new=isn==1
basis=np.zeros(n*3); sk['Basis'].data.foreach_get('co',basis); basis=basis.reshape(-1,3)
polys=[tuple(p.vertices) for p in me.polygons]; sel=[p for p in polys if any(new[v] for v in p)]
# also faces touching the new region (one ring) for seam stretch
nb=set(i for p in sel for i in p); ring=[p for p in polys if any(v in nb for v in p)]
for kn in ("Mouth_A","Mouth_I","Mouth_U","Mouth_E","Mouth_O","Mouth_Smile","Mouth_Sad","Mouth_Pout"):
    k=np.zeros(n*3); sk[kn].data.foreach_get('co',k); co=k.reshape(-1,3)
    fl=0; ws=1.0; wsr=1.0
    for grp,store in ((sel,'a'),(ring,'b')):
        f2=0; w2=1.0
        for p in grp:
            v=co[list(p)]; b=basis[list(p)]
            if np.cross(v[1]-v[0],v[2]-v[0])@np.cross(b[1]-b[0],b[2]-b[0])<0: f2+=1
            for i in range(len(p)):
                l0=np.linalg.norm(b[(i+1)%len(p)]-b[i]); l1=np.linalg.norm(v[(i+1)%len(p)]-v[i])
                if l0>2e-4: w2=max(w2,l1/l0)
        if store=='a': fl=f2; ws=w2
        else: wsr=w2; flr=f2
    print("KM",kn,"new-face flips",fl,"max stretch",round(ws,2),"| incl. one-ring seam flips",flr,"stretch",round(wsr,2))
