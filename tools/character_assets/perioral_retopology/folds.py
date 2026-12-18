import bpy,bmesh,sys
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1])
o=bpy.data.objects["Suiyue_Body"]; Mw=o.matrix_world
bm=bmesh.new(); bm.from_mesh(o.data); il=bm.verts.layers.int['isnew']; bm.normal_update()
n=0
for f in bm.faces:
    if not any(v[il] for v in f.verts): continue
    nb=[e.link_faces for e in f.edges]; 
    for e in f.edges:
        for g in e.link_faces:
            if g is f: continue
            d=f.normal.dot(g.normal)
            if d<0.2:
                c=Mw@f.calc_center_median(); n+=1
                print("FOLD %.2f at %.1f %.1f %.1f tri=%d/%d area=%.3f"%(d,c.x*1e3,c.y*1e3,(c.z-1.4887)*1e3,len(f.verts),len(g.verts),f.calc_area()*1e6))
print("FOLDS",n)
