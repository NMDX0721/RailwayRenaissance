"""Write a copy of the source FBX with new control-point positions and matching normals."""
import sys, os, numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import fbxio
def vertex_normals(V,F):
    fn=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]])
    N=np.zeros_like(V)
    for k in range(3): np.add.at(N,F[:,k],fn)
    # area-weighted per control point, no welding: this reproduces Meshy's stored normals (cos >= 0.97)
    return N/(np.linalg.norm(N,axis=1,keepdims=True)+1e-20)
def write(src,dst,Vnew,F,moved_eps=1e-7):
    doc=fbxio.read(src)
    obj=fbxio.find(doc['top'],'Objects')
    geo=[k for k,_ in obj.kids if k.name==b'Geometry'][0]
    vnode=[k for k,_ in geo.kids if k.name==b'Vertices'][0]
    V0=fbxio.decode(vnode.props[0]).reshape(-1,3)
    assert V0.shape==Vnew.shape
    vnode.props[0]=fbxio.encode(Vnew.ravel(),'d')
    ln=[k for k,_ in geo.kids if k.name==b'LayerElementNormal'][0]
    nn=[k for k,_ in ln.kids if k.name==b'Normals'][0]
    N0=fbxio.decode(nn.props[0]).reshape(-1,3)
    assert N0.shape==V0.shape, 'expected ByVertice normals'
    moved=np.linalg.norm(Vnew-V0,axis=1)>moved_eps
    # recompute only around moved vertices; elsewhere keep Meshy's normals exactly
    near=np.zeros(len(V0),bool); fm=moved[F].any(1); near[F[fm].ravel()]=True
    Nn=vertex_normals(Vnew,F)
    N=N0.copy(); N[near]=Nn[near]
    nn.props[0]=fbxio.encode(N.ravel(),'d')
    fbxio.write(doc,dst)
    return moved.sum(),near.sum()
