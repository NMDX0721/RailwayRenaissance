import bpy,sys
a=sys.argv[sys.argv.index("--")+1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
o=bpy.data.objects["Suiyue_Body"]; me=o.data; ca=me.color_attributes["Color"]
W=[]
for l in me.loops:
    c=ca.data[l.index].color
    if c[0]>.99 and c[1]>.99 and c[2]>.99: W.append(l.vertex_index)
vs=sorted(set(W)); print("white corners",len(W),"verts",len(vs))
ps=[o.matrix_world@me.vertices[i].co for i in vs]
import math
c=[sum(p[k] for p in ps)/len(ps) for k in range(3)]
print("centroid",[round(x,4) for x in c])
far=[(i,p) for i,p in zip(vs,ps) if math.dist(p,c)>0.08]
print("far from centroid >8cm:",len(far),[ (i,tuple(round(x,3) for x in p)) for i,p in far[:15]])
xs=[p.x for p in ps];ys=[p.y for p in ps];zs=[p.z for p in ps]
print("bbox",min(xs),max(xs),min(ys),max(ys),min(zs),max(zs))
