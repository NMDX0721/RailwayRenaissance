import bpy
from mathutils import Vector
def get_ear(body):
    # simple, documented ear definition: lateral skin verts of the ear region (auricle + canal recess), world space
    Bw=body.matrix_world; out=[]
    for v in body.data.vertices:
        p=Bw@v.co
        if abs(p.x)>0.078 and 0.0<p.y<0.06 and 1.47<p.z<1.56: out.append(p.copy())
    return out
