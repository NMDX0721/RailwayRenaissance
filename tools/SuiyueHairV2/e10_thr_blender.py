# EyeLab E1.0-A: tiny FBX to test which BlendShape deltas Unity's importer keeps (isolated lab asset)
import bpy, bmesh, sys
out = sys.argv[sys.argv.index("--")+1]; K = float(sys.argv[sys.argv.index("--")+2])   # K = mesh size multiplier (deltas keep absolute size)
bpy.ops.wm.read_factory_settings(use_empty=True)
mesh = bpy.data.meshes.new("T"); obj = bpy.data.objects.new("T", mesh); bpy.context.collection.objects.link(obj)
# 12 separate small triangles far apart so nothing welds; vertex 0 of each moves by its delta (Blender units == metres)
ds = [0.00005, 0.0001, 0.0002, 0.0005, 0.0008, 0.0009, 0.00095, 0.00099, 0.00101, 0.0011, 0.002, 0.005]
verts=[]; faces=[]
for i,_ in enumerate(ds):
    b=len(verts); verts += [(K*i*0.1,0,0),(K*(i*0.1+0.05),0,0),(K*i*0.1,K*0.05,0)]; faces.append((b,b+1,b+2))
mesh.from_pydata(verts,[],faces); mesh.update()
obj.shape_key_add(name="Basis"); sk=obj.shape_key_add(name="T")
for i,d in enumerate(ds): sk.data[3*i].co.z += d
bpy.ops.export_scene.fbx(filepath=out, use_selection=False, add_leaf_bones=False, bake_anim=False, object_types={'MESH'})
print("exported", out)
