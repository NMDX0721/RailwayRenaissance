import bpy,bmesh,sys
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=r"D:/Unity Project/RailwayRenaissance/Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx",use_anim=False)
for o in bpy.data.objects:
    if o.type=="MESH":
        me=o.data; print("OBJ",o.name,len(me.vertices),len(me.polygons),[m.name if m else None for m in me.materials],round(o.dimensions.z,3))
        if "air" in o.name:
            bm=bmesh.new(); bm.from_mesh(me)
            seen=set(); comps=[]
            for v in bm.verts:
                if v.index in seen: continue
                st=[v]; seen.add(v.index); n=0; mn=[9,9,9]; mx=[-9,-9,-9]
                while st:
                    a=st.pop(); n+=1
                    for i in range(3): mn[i]=min(mn[i],a.co[i]); mx[i]=max(mx[i],a.co[i])
                    for e in a.link_edges:
                        b=e.other_vert(a)
                        if b.index not in seen: seen.add(b.index); st.append(b)
                comps.append((n,[round(x,3) for x in mn],[round(x,3) for x in mx]))
            comps.sort(reverse=True); print("COMPS",len(comps)); [print(c) for c in comps[:25]]
